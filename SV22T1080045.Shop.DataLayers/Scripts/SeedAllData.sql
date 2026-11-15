-- =============================================
-- SEED ALL DATA - CHẠY TẤT CẢ DỮ LIỆU MẪU
-- =============================================
-- Thứ tự chạy:
-- 1. SeedCustomers.sql (Khách hàng)
-- 2. SeedProducts_30.sql (Sản phẩm - đã có sẵn)
-- 3. SeedDebtsAndTransactions.sql (Công nợ và giao dịch kho)
-- =============================================

USE [ShopIncenseDB]
GO

PRINT '========================================'
PRINT 'BẮT ĐẦU SEED DỮ LIỆU MẪU'
PRINT '========================================'
GO

-- Bước 1: Seed Khách hàng
PRINT 'Step 1: Seeding Customers...'
:r SeedCustomers.sql
GO

-- Bước 2: Seed Sản phẩm (nếu chưa chạy)
PRINT 'Step 2: Seeding Products...'
:r SeedProducts_30.sql
GO

-- Bước 3: Seed Công nợ và Giao dịch kho
PRINT 'Step 3: Seeding Debts and Stock Transactions...'
:r SeedDebtsAndTransactions.sql
GO

PRINT '========================================'
PRINT 'HOÀN TẤT SEED DỮ LIỆU MẪU!'
PRINT '========================================'
GO

-- Tóm tắt dữ liệu đã seed
PRINT '========================================'
PRINT 'TÓM TẮT DỮ LIỆU ĐÃ SEED:'
PRINT '========================================'
PRINT '- Khách hàng: 10 bản ghi'
PRINT '- Sản phẩm: 30 bản ghi'
PRINT '- Công nợ khách hàng: 7 bản ghi'
PRINT '- Giao dịch kho: 18 bản ghi'
PRINT '========================================'
GO

-- Kiểm tra số lượng bản ghi
SELECT 'Customers' AS TableName, COUNT(*) AS RecordCount FROM Customers WHERE IsDeleted = 0
UNION ALL
SELECT 'Products', COUNT(*) FROM Products WHERE IsDeleted = 0
UNION ALL
SELECT 'CustomerDebts', COUNT(*) FROM CustomerDebts WHERE IsDeleted = 0
UNION ALL
SELECT 'StockTransactions', COUNT(*) FROM StockTransactions WHERE IsDeleted = 0
GO
