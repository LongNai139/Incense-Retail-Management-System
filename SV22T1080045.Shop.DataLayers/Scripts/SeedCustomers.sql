USE [ShopIncenseDB]
GO

-- =============================================
-- SEED DATA: CUSTOMERS (KHÁCH HÀNG MẪU)
-- =============================================

SET IDENTITY_INSERT [dbo].[Customers] ON
GO

-- Khách hàng 1 - Nguyễn Văn A
IF NOT EXISTS (SELECT 1 FROM [dbo].[Customers] WHERE [Id] = 1)
INSERT [dbo].[Customers] (
    [Id], [CustomerName], [Phone], [Address], [Email], [Password], [Role], [RoleId], [GroupId],
    [CreatedTime], [IsDeleted]
) VALUES (
    1, N'Nguyễn Văn A', '0901234567', N'123 Đường ABC, Quận 1, TP.HCM', 'nguyenvana@gmail.com', NULL, 'Customer', NULL, NULL,
    '2024-09-01 10:00:00', 0
)
GO

-- Khách hàng 2 - Trần Thị B
IF NOT EXISTS (SELECT 1 FROM [dbo].[Customers] WHERE [Id] = 2)
INSERT [dbo].[Customers] (
    [Id], [CustomerName], [Phone], [Address], [Email], [Password], [Role], [RoleId], [GroupId],
    [CreatedTime], [IsDeleted]
) VALUES (
    2, N'Trần Thị B', '0912345678', N'456 Đường XYZ, Quận 3, TP.HCM', 'tranthib@gmail.com', NULL, 'Customer', NULL, NULL,
    '2024-09-05 14:30:00', 0
)
GO

-- Khách hàng 3 - Lê Văn C (Đại lý)
IF NOT EXISTS (SELECT 1 FROM [dbo].[Customers] WHERE [Id] = 3)
INSERT [dbo].[Customers] (
    [Id], [CustomerName], [Phone], [Address], [Email], [Password], [Role], [RoleId], [GroupId],
    [CreatedTime], [IsDeleted]
) VALUES (
    3, N'Lê Văn C', '0923456789', N'789 Đường DEF, Quận 5, TP.HCM', 'levanc@gmail.com', NULL, 'Customer', NULL, NULL,
    '2024-09-10 09:15:00', 0
)
GO

-- Khách hàng 4 - Phạm Thị D
IF NOT EXISTS (SELECT 1 FROM [dbo].[Customers] WHERE [Id] = 4)
INSERT [dbo].[Customers] (
    [Id], [CustomerName], [Phone], [Address], [Email], [Password], [Role], [RoleId], [GroupId],
    [CreatedTime], [IsDeleted]
) VALUES (
    4, N'Phạm Thị D', '0934567890', N'321 Đường GHI, Quận 7, TP.HCM', 'phamthid@gmail.com', NULL, 'Customer', NULL, NULL,
    '2024-09-15 16:00:00', 0
)
GO

-- Khách hàng 5 - Hồ Văn E
IF NOT EXISTS (SELECT 1 FROM [dbo].[Customers] WHERE [Id] = 5)
INSERT [dbo].[Customers] (
    [Id], [CustomerName], [Phone], [Address], [Email], [Password], [Role], [RoleId], [GroupId],
    [CreatedTime], [IsDeleted]
) VALUES (
    5, N'Hồ Văn E', '0945678901', N'654 Đường JKL, Quận 10, TP.HCM', 'hovane@gmail.com', NULL, 'Customer', NULL, NULL,
    '2024-09-20 11:45:00', 0
)
GO

-- Khách hàng 6 - Vũ Thị F
IF NOT EXISTS (SELECT 1 FROM [dbo].[Customers] WHERE [Id] = 6)
INSERT [dbo].[Customers] (
    [Id], [CustomerName], [Phone], [Address], [Email], [Password], [Role], [RoleId], [GroupId],
    [CreatedTime], [IsDeleted]
) VALUES (
    6, N'Vũ Thị F', '0956789012', N'987 Đường MNO, Quận 11, TP.HCM', 'vuthif@gmail.com', NULL, 'Customer', NULL, NULL,
    '2024-09-25 13:20:00', 0
)
GO

-- Khách hàng 7 - Đỗ Văn G
IF NOT EXISTS (SELECT 1 FROM [dbo].[Customers] WHERE [Id] = 7)
INSERT [dbo].[Customers] (
    [Id], [CustomerName], [Phone], [Address], [Email], [Password], [Role], [RoleId], [GroupId],
    [CreatedTime], [IsDeleted]
) VALUES (
    7, N'Đỗ Văn G', '0967890123', N'147 Đường PQR, Quận 12, TP.HCM', 'dovang@gmail.com', NULL, 'Customer', NULL, NULL,
    '2024-10-01 10:00:00', 0
)
GO

-- Khách hàng 8 - Ngô Thị H
IF NOT EXISTS (SELECT 1 FROM [dbo].[Customers] WHERE [Id] = 8)
INSERT [dbo].[Customers] (
    [Id], [CustomerName], [Phone], [Address], [Email], [Password], [Role], [RoleId], [GroupId],
    [CreatedTime], [IsDeleted]
) VALUES (
    8, N'Ngô Thị H', '0978901234', N'258 Đường STU, Quận Tân Bình, TP.HCM', 'ngothih@gmail.com', NULL, 'Customer', NULL, NULL,
    '2024-10-05 15:30:00', 0
)
GO

-- Khách hàng 9 - Dương Văn I
IF NOT EXISTS (SELECT 1 FROM [dbo].[Customers] WHERE [Id] = 9)
INSERT [dbo].[Customers] (
    [Id], [CustomerName], [Phone], [Address], [Email], [Password], [Role], [RoleId], [GroupId],
    [CreatedTime], [IsDeleted]
) VALUES (
    9, N'Dương Văn I', '0989012345', N'369 Đường VWX, Quận Bình Thạnh, TP.HCM', 'duongvani@gmail.com', NULL, 'Customer', NULL, NULL,
    '2024-10-10 09:00:00', 0
)
GO

-- Khách hàng 10 - Bùi Thị K
IF NOT EXISTS (SELECT 1 FROM [dbo].[Customers] WHERE [Id] = 10)
INSERT [dbo].[Customers] (
    [Id], [CustomerName], [Phone], [Address], [Email], [Password], [Role], [RoleId], [GroupId],
    [CreatedTime], [IsDeleted]
) VALUES (
    10, N'Bùi Thị K', '0990123456', N'741 Đường YZ, Quận Gò Vấp, TP.HCM', 'buithik@gmail.com', NULL, 'Customer', NULL, NULL,
    '2024-10-15 14:00:00', 0
)
GO

SET IDENTITY_INSERT [dbo].[Customers] OFF
GO

PRINT 'Seed data for Customers completed successfully!'
GO
