-- =====================================================================
-- data-invariants.sql — CHECK constraints + UNIQUE phone + product stats
-- Target đã xác minh: ShopIncenseDB_Test (Server=.)
-- Script idempotent: chạy lại nhiều lần không lỗi, không tạo trùng.
-- FAIL rõ ràng nếu còn dữ liệu vi phạm — không âm thầm sửa dữ liệu.
-- =====================================================================
SET NOCOUNT ON;
SET XACT_ABORT ON;

PRINT '== Buoc 0: Kiem tra du lieu vi pham (phai = 0 moi duoc tao constraint) ==';

DECLARE @violations TABLE (CheckName NVARCHAR(60), ViolationCount INT);

INSERT INTO @violations
SELECT 'Products_Prices', COUNT(*) FROM Products
WHERE OriginalPrice < 0 OR PriceAfterDiscount < 0 OR ImportPrice < 0 OR SalePrice < 0
   OR DiscountPercent < 0 OR DiscountPercent > 100 OR (Quantity IS NOT NULL AND Quantity < 0);

INSERT INTO @violations
SELECT 'ProductInventories_Quantity', COUNT(*) FROM ProductInventories WHERE Quantity < 0;

INSERT INTO @violations
SELECT 'OrderDetails_Values', COUNT(*) FROM OrderDetails WHERE Quantity <= 0 OR UnitPrice < 0;

INSERT INTO @violations
SELECT 'Orders_Amounts', COUNT(*) FROM Orders
WHERE TotalAmount < 0 OR DiscountAmount < 0 OR FinalAmount < 0
   OR (PaymentReceivedAmount IS NOT NULL AND PaymentReceivedAmount < 0);

INSERT INTO @violations
SELECT 'CustomerDebts_Amounts', COUNT(*) FROM CustomerDebts WHERE DebtAmount < 0 OR PaidAmount < 0;

INSERT INTO @violations
SELECT 'ProductReviews_Rating', COUNT(*) FROM ProductReviews WHERE Rating < 1 OR Rating > 5;

INSERT INTO @violations
SELECT 'Vouchers_Values', COUNT(*) FROM Vouchers
WHERE DiscountType NOT IN (1, 2)
   OR MinOrderAmount < 0
   OR (MaxDiscount IS NOT NULL AND MaxDiscount < 0)
   OR (DiscountType = 1 AND (DiscountValue <= 0 OR DiscountValue > 100))
   OR (DiscountType = 2 AND DiscountValue < 0);

INSERT INTO @violations
SELECT 'Customers_Phone_Dupes', COUNT(*) FROM (
    SELECT LTRIM(RTRIM(Phone)) AS p
    FROM Customers
    WHERE Phone IS NOT NULL AND LTRIM(RTRIM(Phone)) <> N''
    GROUP BY LTRIM(RTRIM(Phone))
    HAVING COUNT(*) > 1
) d;

DECLARE @bad NVARCHAR(2000) = N'';
SELECT @bad = @bad + CheckName + N'=' + CAST(ViolationCount AS NVARCHAR(10)) + N'; '
FROM @violations WHERE ViolationCount > 0;

IF LEN(@bad) > 0
BEGIN
    DECLARE @msg NVARCHAR(2048) = N'CONSTRAINT BI BO QUA - con du lieu vi pham: ' + @bad;
    THROW 50001, @msg, 1;
END

PRINT '   OK - khong co du lieu vi pham.';

GO
-- =====================================================================
-- Buoc 1: CHECK constraints (chi tao khi chua ton tai)
-- =====================================================================
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Products_Prices_NonNegative' AND parent_object_id = OBJECT_ID('Products'))
    ALTER TABLE Products ADD CONSTRAINT CK_Products_Prices_NonNegative
        CHECK (OriginalPrice >= 0 AND PriceAfterDiscount >= 0 AND ImportPrice >= 0 AND SalePrice >= 0);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Products_DiscountPercent_Range' AND parent_object_id = OBJECT_ID('Products'))
    ALTER TABLE Products ADD CONSTRAINT CK_Products_DiscountPercent_Range
        CHECK (DiscountPercent >= 0 AND DiscountPercent <= 100);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Products_Quantity_NonNegative' AND parent_object_id = OBJECT_ID('Products'))
    ALTER TABLE Products ADD CONSTRAINT CK_Products_Quantity_NonNegative
        CHECK (Quantity IS NULL OR Quantity >= 0);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_ProductInventories_Quantity_NonNegative' AND parent_object_id = OBJECT_ID('ProductInventories'))
    ALTER TABLE ProductInventories ADD CONSTRAINT CK_ProductInventories_Quantity_NonNegative
        CHECK (Quantity >= 0);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_OrderDetails_QuantityPositive_PriceNonNegative' AND parent_object_id = OBJECT_ID('OrderDetails'))
    ALTER TABLE OrderDetails ADD CONSTRAINT CK_OrderDetails_QuantityPositive_PriceNonNegative
        CHECK (Quantity > 0 AND UnitPrice >= 0);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Orders_Amounts_NonNegative' AND parent_object_id = OBJECT_ID('Orders'))
    ALTER TABLE Orders ADD CONSTRAINT CK_Orders_Amounts_NonNegative
        CHECK (TotalAmount >= 0 AND DiscountAmount >= 0 AND FinalAmount >= 0
               AND (PaymentReceivedAmount IS NULL OR PaymentReceivedAmount >= 0));

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_CustomerDebts_Amounts_NonNegative' AND parent_object_id = OBJECT_ID('CustomerDebts'))
    ALTER TABLE CustomerDebts ADD CONSTRAINT CK_CustomerDebts_Amounts_NonNegative
        CHECK (DebtAmount >= 0 AND PaidAmount >= 0);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_ProductReviews_Rating_Range' AND parent_object_id = OBJECT_ID('ProductReviews'))
    ALTER TABLE ProductReviews ADD CONSTRAINT CK_ProductReviews_Rating_Range
        CHECK (Rating BETWEEN 1 AND 5);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Vouchers_Values_Valid' AND parent_object_id = OBJECT_ID('Vouchers'))
    ALTER TABLE Vouchers ADD CONSTRAINT CK_Vouchers_Values_Valid
        CHECK (DiscountType IN (1, 2)
               AND MinOrderAmount >= 0
               AND (MaxDiscount IS NULL OR MaxDiscount >= 0)
               AND ((DiscountType = 1 AND DiscountValue > 0 AND DiscountValue <= 100)
                 OR (DiscountType = 2 AND DiscountValue >= 0)));

COMMIT TRANSACTION;
PRINT '== Buoc 1: CHECK constraints da tao (hoac da ton tai). ==';

GO
-- =====================================================================
-- Buoc 2: UNIQUE phone da normalize (LTRIM/RTRIM, NULL/empty duoc phep)
-- App chuan hoa ve dang 0xxxxxxxxx qua PhoneNumberHelper truoc khi ghi.
-- =====================================================================
-- Computed column danh cho index can QUOTED_IDENTIFIER/ANSI_NULLS ON
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Customers') AND name = 'PhoneNormalized')
    ALTER TABLE Customers ADD PhoneNormalized
        AS (NULLIF(LTRIM(RTRIM(Phone)), N'')) PERSISTED;

-- Customers.Phone la NOT NULL va app bat buoc phone hop le -> khong can
-- filtered index (filter khong duoc tham chieu computed column).
-- NULLIF dua phone rong/khoang trang ve NULL; unique index cho phep toi da
-- 1 dong NULL — dung voi quy tac moi customer deu co phone.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Customers_PhoneNormalized' AND object_id = OBJECT_ID('Customers'))
    CREATE UNIQUE INDEX UX_Customers_PhoneNormalized
        ON Customers(PhoneNormalized);

PRINT '== Buoc 2: UNIQUE index tren phone da normalize. ==';

GO
-- =====================================================================
-- Buoc 3 (tuy chon, chay 1 lan): rebuild thong ke san pham tu nguon su that
--   SoldCount    = SUM(OrderDetails.Quantity) cua don Status=4, chua xoa
--   ReviewCount  = so ProductReviews chua xoa
--   Rating       = ROUND(AVG(Rating)) cua review chua xoa (khop ProductReviewService)
-- Chay lai bat cu luc nao cung an toan (idempotent, deterministic).
-- =====================================================================
UPDATE p
SET SoldCount = ISNULL(s.Sold, 0)
FROM Products p
LEFT JOIN (
    SELECT d.ProductId, SUM(d.Quantity) AS Sold
    FROM OrderDetails d
    JOIN Orders o ON o.Id = d.OrderId
    WHERE o.Status = 4 AND o.IsDeleted = 0
    GROUP BY d.ProductId
) s ON s.ProductId = p.Id
WHERE p.IsDeleted = 0;

UPDATE p
SET ReviewCount = ISNULL(r.Cnt, 0),
    Rating = CASE WHEN ISNULL(r.Cnt, 0) = 0 THEN 0 ELSE CAST(ROUND(r.Avg, 0) AS INT) END
FROM Products p
LEFT JOIN (
    SELECT ProductId, COUNT(*) AS Cnt, AVG(CAST(Rating AS FLOAT)) AS Avg
    FROM ProductReviews
    WHERE IsDeleted = 0
    GROUP BY ProductId
) r ON r.ProductId = p.Id
WHERE p.IsDeleted = 0;

PRINT '== Buoc 3: Da rebuild SoldCount/Rating/ReviewCount tu nguon du lieu. ==';
PRINT '== HOAN TAT data-invariants.sql ==';
GO
