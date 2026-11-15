-- PR-5 Option B — Inventory reconciliation report (TEST DB: ShopIncenseDB_Test)
-- Phân loại đơn hàng theo trạng thái đối soát kho.
-- "Đã trừ"  = tồn tại StockTransactions Export, ReferenceNumber = 'ORDER-{OrderId}'
-- "Đã hoàn" = tồn tại StockTransactions Return, ReferenceNumber = 'ORDER-{OrderId}-RETURN'
-- Chạy: sqlcmd -S . -d ShopIncenseDB_Test -E -i pr5-reconciliation.sql

SET NOCOUNT ON;

-- 1) Tổng quan: mỗi đơn → trạng thái đơn, đã trừ?, đã hoàn?
SELECT
    o.Status AS OrderStatus,
    COUNT(*) AS OrderCount,
    SUM(CASE WHEN ex.Id IS NOT NULL THEN 1 ELSE 0 END) AS DeductedCount,
    SUM(CASE WHEN rt.Id IS NOT NULL THEN 1 ELSE 0 END) AS RestoredCount,
    SUM(CASE WHEN ex.Id IS NULL THEN 1 ELSE 0 END) AS NotDeductedCount
FROM Orders o
LEFT JOIN StockTransactions ex
    ON ex.ReferenceNumber = 'ORDER-' + CONVERT(varchar(20), o.Id)
   AND ex.TransactionType = 'Export' AND ex.IsDeleted = 0
LEFT JOIN StockTransactions rt
    ON rt.ReferenceNumber = 'ORDER-' + CONVERT(varchar(20), o.Id) + '-RETURN'
   AND rt.TransactionType = 'Return' AND rt.IsDeleted = 0
WHERE o.IsDeleted = 0
GROUP BY o.Status
ORDER BY o.Status;

-- 2) Bất thường: đơn KHÔNG hủy (status <> -1) nhưng đã hoàn kho
SELECT o.Id, o.Status, o.OrderDate
FROM Orders o
WHERE o.IsDeleted = 0 AND o.Status <> -1
  AND EXISTS (SELECT 1 FROM StockTransactions rt
              WHERE rt.ReferenceNumber = 'ORDER-' + CONVERT(varchar(20), o.Id) + '-RETURN'
                AND rt.TransactionType = 'Return' AND rt.IsDeleted = 0);

-- 3) Bất thường: đơn đã hủy (status = -1) đã trừ nhưng CHƯA hoàn kho
SELECT o.Id, o.Status, o.OrderDate
FROM Orders o
WHERE o.IsDeleted = 0 AND o.Status = -1
  AND EXISTS (SELECT 1 FROM StockTransactions ex
              WHERE ex.ReferenceNumber = 'ORDER-' + CONVERT(varchar(20), o.Id)
                AND ex.TransactionType = 'Export' AND ex.IsDeleted = 0)
  AND NOT EXISTS (SELECT 1 FROM StockTransactions rt
              WHERE rt.ReferenceNumber = 'ORDER-' + CONVERT(varchar(20), o.Id) + '-RETURN'
                AND rt.TransactionType = 'Return' AND rt.IsDeleted = 0);

-- 4) Bất thường: đơn hoàn thành (status = 4) chưa từng trừ kho
SELECT o.Id, o.Status, o.OrderDate
FROM Orders o
WHERE o.IsDeleted = 0 AND o.Status = 4
  AND NOT EXISTS (SELECT 1 FROM StockTransactions ex
              WHERE ex.ReferenceNumber = 'ORDER-' + CONVERT(varchar(20), o.Id)
                AND ex.TransactionType = 'Export' AND ex.IsDeleted = 0);

-- 5) Đơn đang chờ (status = 1) chưa trừ — sẽ được trừ khi staff xác nhận (luồng cũ giữ nguyên)
SELECT COUNT(*) AS PendingNotDeducted
FROM Orders o
WHERE o.IsDeleted = 0 AND o.Status = 1
  AND NOT EXISTS (SELECT 1 FROM StockTransactions ex
              WHERE ex.ReferenceNumber = 'ORDER-' + CONVERT(varchar(20), o.Id)
                AND ex.TransactionType = 'Export' AND ex.IsDeleted = 0);

-- 6) Tổng tồn kho trước/sau đối soát (tham chiếu)
SELECT SUM(Quantity) AS TotalOnHand FROM ProductInventories;
