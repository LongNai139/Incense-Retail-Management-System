USE [ShopIncenseDB]
GO

-- =============================================
-- SEED DATA: CUSTOMER DEBTS (CÔNG NỢ KHÁCH HÀNG)
-- =============================================

SET IDENTITY_INSERT [dbo].[CustomerDebts] ON
GO

-- Công nợ khách hàng 1 - Nguyễn Văn A (Đơn hàng chưa thanh toán)
IF NOT EXISTS (SELECT 1 FROM [dbo].[CustomerDebts] WHERE [Id] = 1)
INSERT [dbo].[CustomerDebts] (
    [Id], [CustomerId], [OrderId], [OrderCode], [OrderAmount], [DebtAmount], [PaidAmount],
    [PaymentReference], [DueDate], [PaidDate], [Status], [Notes], [CreatedTime], [UpdatedTime], [IsDeleted]
) VALUES (
    1, 1, 1001, N'ORD-2024-001', CAST(850000.00 AS Decimal(18,2)), CAST(850000.00 AS Decimal(18,2)), CAST(0.00 AS Decimal(18,2)),
    NULL, '2024-11-25', NULL, N'Pending', N'Khách hàng mua nhang trầm cao cấp, chưa thanh toán', '2024-10-25 09:00:00', NULL, 0
)
GO

-- Công nợ khách hàng 1 - Đã thanh toán một phần
IF NOT EXISTS (SELECT 1 FROM [dbo].[CustomerDebts] WHERE [Id] = 2)
INSERT [dbo].[CustomerDebts] (
    [Id], [CustomerId], [OrderId], [OrderCode], [OrderAmount], [DebtAmount], [PaidAmount],
    [PaymentReference], [DueDate], [PaidDate], [Status], [Notes], [CreatedTime], [UpdatedTime], [IsDeleted]
) VALUES (
    2, 1, 1002, N'ORD-2024-002', CAST(2500000.00 AS Decimal(18,2)), CAST(2500000.00 AS Decimal(18,2)), CAST(1500000.00 AS Decimal(18,2)),
    N'BANK-2024-001', '2024-11-10', '2024-10-28', N'PartiallyPaid', N'Đã thanh toán 1.500.000đ, còn lại 1.000.000đ', '2024-10-20 14:30:00', '2024-10-28 10:15:00', 0
)
GO

-- Công nợ khách hàng 2 - Trần Thị B (Đã quá hạn)
IF NOT EXISTS (SELECT 1 FROM [dbo].[CustomerDebts] WHERE [Id] = 3)
INSERT [dbo].[CustomerDebts] (
    [Id], [CustomerId], [OrderId], [OrderCode], [OrderAmount], [DebtAmount], [PaidAmount],
    [PaymentReference], [DueDate], [PaidDate], [Status], [Notes], [CreatedTime], [UpdatedTime], [IsDeleted]
) VALUES (
    3, 2, 1003, N'ORD-2024-003', CAST(1200000.00 AS Decimal(18,2)), CAST(1200000.00 AS Decimal(18,2)), CAST(0.00 AS Decimal(18,2)),
    NULL, '2024-10-15', NULL, N'Overdue', N'Quá hạn thanh toán 10 ngày', '2024-10-01 11:20:00', '2024-10-26 08:00:00', 0
)
GO

-- Công nợ khách hàng 2 - Đã thanh toán đầy đủ
IF NOT EXISTS (SELECT 1 FROM [dbo].[CustomerDebts] WHERE [Id] = 4)
INSERT [dbo].[CustomerDebts] (
    [Id], [CustomerId], [OrderId], [OrderCode], [OrderAmount], [DebtAmount], [PaidAmount],
    [PaymentReference], [DueDate], [PaidDate], [Status], [Notes], [CreatedTime], [UpdatedTime], [IsDeleted]
) VALUES (
    4, 2, 1004, N'ORD-2024-004', CAST(450000.00 AS Decimal(18,2)), CAST(450000.00 AS Decimal(18,2)), CAST(450000.00 AS Decimal(18,2)),
    N'CASH-2024-002', '2024-10-30', '2024-10-20', N'Paid', N'Thanh toán tiền mặt tại cửa hàng', '2024-10-15 16:45:00', '2024-10-20 16:45:00', 0
)
GO

-- Công nợ khách hàng 3 - Lê Văn C (Đơn hàng lớn, nợ dài hạn)
IF NOT EXISTS (SELECT 1 FROM [dbo].[CustomerDebts] WHERE [Id] = 5)
INSERT [dbo].[CustomerDebts] (
    [Id], [CustomerId], [OrderId], [OrderCode], [OrderAmount], [DebtAmount], [PaidAmount],
    [PaymentReference], [DueDate], [PaidDate], [Status], [Notes], [CreatedTime], [UpdatedTime], [IsDeleted]
) VALUES (
    5, 3, 1005, N'ORD-2024-005', CAST(5000000.00 AS Decimal(18,2)), CAST(5000000.00 AS Decimal(18,2)), CAST(2000000.00 AS Decimal(18,2)),
    N'BANK-2024-003', '2024-12-01', '2024-10-25', N'PartiallyPaid', N'Khách hàng đại lý, thanh toán theo đợt', '2024-10-10 09:30:00', '2024-10-25 14:20:00', 0
)
GO

-- Công nợ khách hàng 4 - Phạm Thị D (Đơn hàng mới)
IF NOT EXISTS (SELECT 1 FROM [dbo].[CustomerDebts] WHERE [Id] = 6)
INSERT [dbo].[CustomerDebts] (
    [Id], [CustomerId], [OrderId], [OrderCode], [OrderAmount], [DebtAmount], [PaidAmount],
    [PaymentReference], [DueDate], [PaidDate], [Status], [Notes], [CreatedTime], [UpdatedTime], [IsDeleted]
) VALUES (
    6, 4, 1006, N'ORD-2024-006', CAST(680000.00 AS Decimal(18,2)), CAST(680000.00 AS Decimal(18,2)), CAST(0.00 AS Decimal(18,2)),
    NULL, '2024-11-20', NULL, N'Pending', N'Khách hàng mới, chưa có lịch sử thanh toán', '2024-10-24 10:00:00', NULL, 0
)
GO

-- Công nợ khách hàng 5 - Hồ Văn E (Quá hạn dài)
IF NOT EXISTS (SELECT 1 FROM [dbo].[CustomerDebts] WHERE [Id] = 7)
INSERT [dbo].[CustomerDebts] (
    [Id], [CustomerId], [OrderId], [OrderCode], [OrderAmount], [DebtAmount], [PaidAmount],
    [PaymentReference], [DueDate], [PaidDate], [Status], [Notes], [CreatedTime], [UpdatedTime], [IsDeleted]
) VALUES (
    7, 5, 1007, N'ORD-2024-007', CAST(3200000.00 AS Decimal(18,2)), CAST(3200000.00 AS Decimal(18,2)), CAST(500000.00 AS Decimal(18,2)),
    N'CASH-2024-003', '2024-10-01', '2024-10-10', N'Overdue', N'Quá hạn 24 ngày, cần thu hồi nợ', '2024-09-20 13:15:00', '2024-10-26 09:00:00', 0
)
GO

SET IDENTITY_INSERT [dbo].[CustomerDebts] OFF
GO

-- =============================================
-- SEED DATA: STOCK TRANSACTIONS (GIAO DỊCH KHO)
-- =============================================

SET IDENTITY_INSERT [dbo].[StockTransactions] ON
GO

-- NHẬP KHO (Import) - Nhập trầm hương từ nhà cung cấp
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 1)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    1, 1, 50, N'Import', CAST(300000.00 AS Decimal(18,2)), N'PO-2024-001', N'Nhập vòng trầm hương từ Quảng Nam',
    '2024-10-01', '2024-10-01 08:00:00', 1, 0
)
GO

-- NHẬP KHO - Nhập nhang trầm cao cấp
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 2)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    2, 2, 100, N'Import', CAST(120000.00 AS Decimal(18,2)), N'PO-2024-002', N'Nhập nhang trầm từ Khánh Hòa',
    '2024-10-02', '2024-10-02 09:30:00', 1, 0
)
GO

-- NHẬP KHO - Nhập trầm miếng nguyên khối
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 3)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    3, 3, 20, N'Import', CAST(900000.00 AS Decimal(18,2)), N'PO-2024-003', N'Nhập trầm miếng từ Lào',
    '2024-10-03', '2024-10-03 10:15:00', 1, 0
)
GO

-- NHẬP KHO - Nhập bột trầm hương
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 4)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    4, 4, 70, N'Import', CAST(180000.00 AS Decimal(18,2)), N'PO-2024-004', N'Nhập bột trầm từ Việt Nam',
    '2024-10-04', '2024-10-04 11:00:00', 1, 0
)
GO

-- NHẬP KHO - Nhập dụng cụ đốt trầm
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 5)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    5, 5, 30, N'Import', CAST(250000.00 AS Decimal(18,2)), N'PO-2024-005', N'Nhập lò đốt từ Bát Tràng',
    '2024-10-05', '2024-10-05 14:20:00', 1, 0
)
GO

-- XUẤT KHO (Export) - Bán hàng cho đơn hàng 1001
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 6)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    6, 1, 2, N'Export', CAST(450000.00 AS Decimal(18,2)), N'ORD-2024-001', N'Xuất bán cho khách Nguyễn Văn A',
    '2024-10-10', '2024-10-10 15:30:00', 2, 0
)
GO

-- XUẤT KHO - Bán hàng cho đơn hàng 1002
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 7)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    7, 2, 5, N'Export', CAST(180000.00 AS Decimal(18,2)), N'ORD-2024-002', N'Xuất bán cho khách Nguyễn Văn A',
    '2024-10-15', '2024-10-15 16:00:00', 2, 0
)
GO

-- XUẤT KHO - Bán hàng cho đơn hàng 1003
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 8)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    8, 3, 1, N'Export', CAST(1400000.00 AS Decimal(18,2)), N'ORD-2024-003', N'Xuất bán cho khách Trần Thị B',
    '2024-10-18', '2024-10-18 10:45:00', 2, 0
)
GO

-- XUẤT KHO - Bán hàng cho đơn hàng 1004
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 9)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    9, 1, 1, N'Export', CAST(450000.00 AS Decimal(18,2)), N'ORD-2024-004', N'Xuất bán cho khách Trần Thị B',
    '2024-10-20', '2024-10-20 11:30:00', 2, 0
)
GO

-- TÁI NHẬP KHO (Restock) - Khách trả hàng
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 10)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    10, 2, 1, N'Restock', CAST(180000.00 AS Decimal(18,2)), N'RET-2024-001', N'Khách trả do sai sản phẩm',
    '2024-10-22', '2024-10-22 09:00:00', 2, 0
)
GO

-- ĐIỀU CHỈNH KHO (Adjustment) - Kiểm kê và điều chỉnh
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 11)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    11, 4, -5, N'Adjustment', CAST(0.00 AS Decimal(18,2)), N'ADJ-2024-001', N'Kiểm kê phát hiện thiếu hụt',
    '2024-10-23', '2024-10-23 14:00:00', 1, 0
)
GO

-- ĐIỀU CHỈNH KHO - Kiểm kê dư thừa
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 12)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    12, 5, 2, N'Adjustment', CAST(0.00 AS Decimal(18,2)), N'ADJ-2024-002', N'Kiểm kê phát hiện dư thừa',
    '2024-10-24', '2024-10-24 16:30:00', 1, 0
)
GO

-- NHẬP KHO - Nhập nhang trầm không tăm
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 13)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    13, 6, 45, N'Import', CAST(160000.00 AS Decimal(18,2)), N'PO-2024-006', N'Nhập nhang trầm không tăm',
    '2024-10-15', '2024-10-15 08:30:00', 1, 0
)
GO

-- NHẬP KHO - Nhập nụ trầm tháp
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 14)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    14, 8, 64, N'Import', CAST(200000.00 AS Decimal(18,2)), N'PO-2024-007', N'Nhập nụ trầm tháp từ Bình Định',
    '2024-10-16', '2024-10-16 09:45:00', 1, 0
)
GO

-- XUẤT KHO - Bán hàng cho đơn hàng 1005 (Đại lý)
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 15)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    15, 1, 5, N'Export', CAST(400000.00 AS Decimal(18,2)), N'ORD-2024-005', N'Xuất bán cho đại lý Lê Văn C',
    '2024-10-20', '2024-10-20 13:00:00', 2, 0
)
GO

-- XUẤT KHO - Bán hàng cho đơn hàng 1005 (tiếp)
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 16)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    16, 2, 10, N'Export', CAST(160000.00 AS Decimal(18,2)), N'ORD-2024-005', N'Xuất bán cho đại lý Lê Văn C',
    '2024-10-20', '2024-10-20 13:00:00', 2, 0
)
GO

-- XUẤT KHO - Bán hàng cho đơn hàng 1006
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 17)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    17, 8, 2, N'Export', CAST(285000.00 AS Decimal(18,2)), N'ORD-2024-006', N'Xuất bán cho khách Phạm Thị D',
    '2024-10-24', '2024-10-24 10:00:00', 2, 0
)
GO

-- TRẢ HÀNG (Return) - Khách trả lại do lỗi
IF NOT EXISTS (SELECT 1 FROM [dbo].[StockTransactions] WHERE [Id] = 18)
INSERT [dbo].[StockTransactions] (
    [Id], [ProductId], [Quantity], [TransactionType], [UnitPrice], [ReferenceNumber], [Reason],
    [TransactionDate], [CreatedTime], [CreatedBy], [IsDeleted]
) VALUES (
    18, 1, 1, N'Return', CAST(450000.00 AS Decimal(18,2)), N'RET-2024-002', N'Khách trả vòng trầm do gãy',
    '2024-10-25', '2024-10-25 08:00:00', 2, 0
)
GO

SET IDENTITY_INSERT [dbo].[StockTransactions] OFF
GO

PRINT 'Seed data for CustomerDebts and StockTransactions completed successfully!'
GO
