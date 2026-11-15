IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260109121322_InitialCreate'
)
BEGIN
    CREATE TABLE [Categories] (
        [Id] int NOT NULL IDENTITY,
        [CategoryName] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NULL,
        [ImageUrl] nvarchar(max) NULL,
        [CreatedTime] datetime2 NOT NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260109121322_InitialCreate'
)
BEGIN
    CREATE TABLE [Customers] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(max) NOT NULL,
        [PhoneNumber] nvarchar(max) NOT NULL,
        [Address] nvarchar(max) NULL,
        [Email] nvarchar(max) NULL,
        [PasswordHash] nvarchar(max) NULL,
        [Role] nvarchar(max) NOT NULL,
        [CreatedTime] datetime2 NOT NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_Customers] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260109121322_InitialCreate'
)
BEGIN
    CREATE TABLE [Orders] (
        [Id] int NOT NULL IDENTITY,
        [CustomerId] int NOT NULL,
        [OrderDate] datetime2 NOT NULL,
        [TotalAmount] decimal(18,2) NOT NULL,
        [Status] int NOT NULL,
        [ShippingName] nvarchar(max) NOT NULL,
        [ShippingPhone] nvarchar(max) NOT NULL,
        [ShippingAddress] nvarchar(max) NOT NULL,
        [CreatedTime] datetime2 NOT NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_Orders] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260109121322_InitialCreate'
)
BEGIN
    CREATE TABLE [Products] (
        [Id] int NOT NULL IDENTITY,
        [ProductName] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NULL,
        [Ingredient] nvarchar(max) NULL,
        [BurningTime] nvarchar(max) NULL,
        [OriginalPrice] decimal(18,2) NOT NULL,
        [PriceAfterDiscount] decimal(18,2) NOT NULL,
        [ImageUrl] nvarchar(max) NULL,
        [CategoryId] int NOT NULL,
        [UnitId] int NOT NULL,
        [CreatedTime] datetime2 NOT NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_Products] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260109121322_InitialCreate'
)
BEGIN
    CREATE TABLE [Units] (
        [Id] int NOT NULL IDENTITY,
        [UnitName] nvarchar(max) NOT NULL,
        [CreatedTime] datetime2 NOT NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_Units] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260109121322_InitialCreate'
)
BEGIN
    CREATE TABLE [OrderDetails] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [ProductId] int NOT NULL,
        [Quantity] int NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_OrderDetails] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OrderDetails_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_OrderDetails_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260109121322_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Address', N'CreatedTime', N'Email', N'FullName', N'IsDeleted', N'PasswordHash', N'PhoneNumber', N'Role') AND [object_id] = OBJECT_ID(N'[Customers]'))
        SET IDENTITY_INSERT [Customers] ON;
    EXEC(N'INSERT INTO [Customers] ([Id], [Address], [CreatedTime], [Email], [FullName], [IsDeleted], [PasswordHash], [PhoneNumber], [Role])
    VALUES (1, N''Cửa hàng Hương Trầm'', ''2026-01-09T19:13:21.4064480+07:00'', NULL, N''Quản trị viên'', CAST(0 AS bit), N''123'', N''0909123456'', N''Admin'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Address', N'CreatedTime', N'Email', N'FullName', N'IsDeleted', N'PasswordHash', N'PhoneNumber', N'Role') AND [object_id] = OBJECT_ID(N'[Customers]'))
        SET IDENTITY_INSERT [Customers] OFF;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260109121322_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderDetails_OrderId] ON [OrderDetails] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260109121322_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderDetails_ProductId] ON [OrderDetails] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260109121322_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260109121322_InitialCreate', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    EXEC sp_rename N'[Customers].[PhoneNumber]', N'Phone', N'COLUMN';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    EXEC sp_rename N'[Customers].[PasswordHash]', N'Password', N'COLUMN';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    EXEC sp_rename N'[Customers].[FullName]', N'CustomerName', N'COLUMN';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    CREATE TABLE [GuestOrders] (
        [OrderId] int NOT NULL,
        [PhoneHash] nvarchar(64) NOT NULL,
        [PhoneLastFour] nvarchar(4) NOT NULL,
        [ConvertedCustomerId] int NULL,
        [CreatedAt] datetime2 NOT NULL,
        [Id] int NOT NULL,
        [CreatedTime] datetime2 NOT NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_GuestOrders] PRIMARY KEY ([OrderId]),
        CONSTRAINT [FK_GuestOrders_Customers_ConvertedCustomerId] FOREIGN KEY ([ConvertedCustomerId]) REFERENCES [Customers] ([Id]),
        CONSTRAINT [FK_GuestOrders_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    CREATE TABLE [PhoneOtps] (
        [Id] int NOT NULL IDENTITY,
        [Phone] nvarchar(15) NOT NULL,
        [OtpCode] nvarchar(6) NOT NULL,
        [Purpose] nvarchar(20) NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [IsUsed] bit NOT NULL,
        [FailCount] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [CreatedTime] datetime2 NOT NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_PhoneOtps] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    CREATE TABLE [Vouchers] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(50) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [DiscountType] int NOT NULL,
        [DiscountValue] decimal(18,2) NOT NULL,
        [MaxDiscount] decimal(18,2) NULL,
        [MinOrderAmount] decimal(18,2) NOT NULL,
        [ExpiresAt] datetime2 NULL,
        [MaxUsage] int NULL,
        [UsedCount] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedTime] datetime2 NOT NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_Vouchers] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-04-16T12:39:57.9564784+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    CREATE INDEX [IX_GuestOrders_ConvertedCustomerId] ON [GuestOrders] ([ConvertedCustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    CREATE INDEX [IX_GuestOrders_PhoneHash] ON [GuestOrders] ([PhoneHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    CREATE INDEX [IX_PhoneOtps_Phone_Purpose] ON [PhoneOtps] ([Phone], [Purpose]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Vouchers_Code] ON [Vouchers] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260416053958_SyncSchemaForAuthOtpCheckout'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260416053958_SyncSchemaForAuthOtpCheckout', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418035315_AddProductElement'
)
BEGIN
    ALTER TABLE [Products] ADD [ImageUrl2] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418035315_AddProductElement'
)
BEGIN
    ALTER TABLE [Products] ADD [ImageUrl3] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418035315_AddProductElement'
)
BEGIN
    ALTER TABLE [Products] ADD [ImageUrl4] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418035315_AddProductElement'
)
BEGIN
    ALTER TABLE [Products] ADD [Origin] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418035315_AddProductElement'
)
BEGIN
    ALTER TABLE [Products] ADD [Quantity] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418035315_AddProductElement'
)
BEGIN
    ALTER TABLE [Products] ADD [Rating] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418035315_AddProductElement'
)
BEGIN
    ALTER TABLE [Products] ADD [ReviewCount] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418035315_AddProductElement'
)
BEGIN
    ALTER TABLE [Products] ADD [SoldCount] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418035315_AddProductElement'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-04-18T10:53:14.8144585+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418035315_AddProductElement'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260418035315_AddProductElement', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418044047_AddProductElemnetP2'
)
BEGIN
    ALTER TABLE [Products] ADD [AgeYear] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418044047_AddProductElemnetP2'
)
BEGIN
    ALTER TABLE [Products] ADD [Length] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418044047_AddProductElemnetP2'
)
BEGIN
    ALTER TABLE [Products] ADD [OilContent] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418044047_AddProductElemnetP2'
)
BEGIN
    ALTER TABLE [Products] ADD [UsageTags] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418044047_AddProductElemnetP2'
)
BEGIN
    ALTER TABLE [Products] ADD [Weight] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418044047_AddProductElemnetP2'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-04-18T11:40:47.0551563+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260418044047_AddProductElemnetP2'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260418044047_AddProductElemnetP2', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260529024442_ThemVoucherChoBangOrder'
)
BEGIN
    ALTER TABLE [Orders] ADD [DiscountAmount] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260529024442_ThemVoucherChoBangOrder'
)
BEGIN
    ALTER TABLE [Orders] ADD [FinalAmount] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260529024442_ThemVoucherChoBangOrder'
)
BEGIN
    ALTER TABLE [Orders] ADD [VoucherCode] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260529024442_ThemVoucherChoBangOrder'
)
BEGIN
    ALTER TABLE [Orders] ADD [VoucherId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260529024442_ThemVoucherChoBangOrder'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-05-29T09:44:42.5800105+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260529024442_ThemVoucherChoBangOrder'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260529024442_ThemVoucherChoBangOrder', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260530102005_AddProductPricingAndInventory'
)
BEGIN
    ALTER TABLE [Products] ADD [DiscountPercent] decimal(5,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260530102005_AddProductPricingAndInventory'
)
BEGIN
    ALTER TABLE [Products] ADD [ImportPrice] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260530102005_AddProductPricingAndInventory'
)
BEGIN
    ALTER TABLE [Products] ADD [SalePrice] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260530102005_AddProductPricingAndInventory'
)
BEGIN
    CREATE TABLE [ProductInventories] (
        [ProductId] int NOT NULL,
        [Quantity] int NOT NULL DEFAULT 0,
        [LowStockThreshold] int NOT NULL DEFAULT 5,
        [UpdatedTime] datetime2 NOT NULL DEFAULT (GETDATE()),
        CONSTRAINT [PK_ProductInventories] PRIMARY KEY ([ProductId]),
        CONSTRAINT [FK_ProductInventories_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260530102005_AddProductPricingAndInventory'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-05-30T17:20:04.7326644+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260530102005_AddProductPricingAndInventory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260530102005_AddProductPricingAndInventory', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260923094207_AddWarehouseTransactionsAndDebts'
)
BEGIN
    CREATE TABLE [CustomerDebts] (
        [Id] int NOT NULL IDENTITY,
        [CustomerId] int NOT NULL,
        [OrderId] int NULL,
        [OrderCode] nvarchar(50) NULL,
        [OrderAmount] decimal(18,2) NOT NULL,
        [DebtAmount] decimal(18,2) NOT NULL,
        [PaidAmount] decimal(18,2) NOT NULL,
        [PaymentReference] nvarchar(100) NULL,
        [DueDate] datetime2 NOT NULL,
        [PaidDate] datetime2 NULL,
        [Status] nvarchar(50) NOT NULL,
        [Notes] nvarchar(500) NULL,
        [CreatedTime] datetime2 NOT NULL,
        [UpdatedTime] datetime2 NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_CustomerDebts] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260923094207_AddWarehouseTransactionsAndDebts'
)
BEGIN
    CREATE TABLE [StockTransactions] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [Quantity] int NOT NULL,
        [TransactionType] nvarchar(50) NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        [ReferenceNumber] nvarchar(100) NULL,
        [Reason] nvarchar(500) NULL,
        [TransactionDate] datetime2 NOT NULL,
        [CreatedTime] datetime2 NOT NULL,
        [CreatedBy] int NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_StockTransactions] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260923094207_AddWarehouseTransactionsAndDebts'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-09-23T16:42:06.7620670+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260923094207_AddWarehouseTransactionsAndDebts'
)
BEGIN
    CREATE INDEX [IX_CustomerDebts_CustomerId] ON [CustomerDebts] ([CustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260923094207_AddWarehouseTransactionsAndDebts'
)
BEGIN
    CREATE INDEX [IX_CustomerDebts_DueDate] ON [CustomerDebts] ([DueDate]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260923094207_AddWarehouseTransactionsAndDebts'
)
BEGIN
    CREATE INDEX [IX_CustomerDebts_Status] ON [CustomerDebts] ([Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260923094207_AddWarehouseTransactionsAndDebts'
)
BEGIN
    CREATE INDEX [IX_StockTransactions_ProductId] ON [StockTransactions] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260923094207_AddWarehouseTransactionsAndDebts'
)
BEGIN
    CREATE INDEX [IX_StockTransactions_TransactionDate] ON [StockTransactions] ([TransactionDate]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260923094207_AddWarehouseTransactionsAndDebts'
)
BEGIN
    CREATE INDEX [IX_StockTransactions_TransactionType] ON [StockTransactions] ([TransactionType]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260923094207_AddWarehouseTransactionsAndDebts'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260923094207_AddWarehouseTransactionsAndDebts', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008113759_AddCustomerPhoneIndex'
)
BEGIN
    ALTER TABLE [StockTransactions] ADD [ProductName] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008113759_AddCustomerPhoneIndex'
)
BEGIN
    DECLARE @var0 sysname;
    SELECT @var0 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Customers]') AND [c].[name] = N'Phone');
    IF @var0 IS NOT NULL EXEC(N'ALTER TABLE [Customers] DROP CONSTRAINT [' + @var0 + '];');
    ALTER TABLE [Customers] ALTER COLUMN [Phone] nvarchar(450) NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008113759_AddCustomerPhoneIndex'
)
BEGIN
    ALTER TABLE [CustomerDebts] ADD [CustomerName] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008113759_AddCustomerPhoneIndex'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-10-08T18:37:58.2889350+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008113759_AddCustomerPhoneIndex'
)
BEGIN
    CREATE INDEX [IX_Customers_Phone] ON [Customers] ([Phone]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008113759_AddCustomerPhoneIndex'
)
BEGIN
    CREATE INDEX [IX_Customers_Phone_IsDeleted] ON [Customers] ([Phone], [IsDeleted]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008113759_AddCustomerPhoneIndex'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261008113759_AddCustomerPhoneIndex', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016120000_AddStockReimportLineReference'
)
BEGIN
    ALTER TABLE [StockTransactions] ADD [RelatedOrderDetailId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016120000_AddStockReimportLineReference'
)
BEGIN
    CREATE INDEX [IX_StockTransactions_RelatedOrderDetailId] ON [StockTransactions] ([RelatedOrderDetailId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016120000_AddStockReimportLineReference'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261016120000_AddStockReimportLineReference', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF COL_LENGTH(N'Customers', N'GroupId') IS NULL ALTER TABLE [Customers] ADD [GroupId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF COL_LENGTH(N'Customers', N'RoleId') IS NULL ALTER TABLE [Customers] ADD [RoleId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF OBJECT_ID(N'[Groups]', N'U') IS NULL
    CREATE TABLE [Groups] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NULL,
        [IsSystem] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Groups] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF OBJECT_ID(N'[Roles]', N'U') IS NULL
    CREATE TABLE [Roles] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(50) NOT NULL,
        [DisplayName] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NULL,
        [IsSystem] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF OBJECT_ID(N'[Permissions]', N'U') IS NULL
    CREATE TABLE [Permissions] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(100) NOT NULL,
        [DisplayName] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NULL,
        [Module] nvarchar(50) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Permissions] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF OBJECT_ID(N'[CustomerDebtTransactions]', N'U') IS NULL
    CREATE TABLE [CustomerDebtTransactions] (
        [Id] int NOT NULL IDENTITY,
        [CustomerDebtId] int NOT NULL,
        [OrderId] int NULL,
        [TransactionType] nvarchar(20) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [BalanceAfter] decimal(18,2) NOT NULL,
        [Reference] nvarchar(100) NULL,
        [Description] nvarchar(500) NULL,
        [TransactionDate] datetime2 NOT NULL,
        [CreatedTime] datetime2 NOT NULL,
        [CreatedBy] int NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_CustomerDebtTransactions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerDebtTransactions_CustomerDebts_CustomerDebtId] FOREIGN KEY ([CustomerDebtId]) REFERENCES [CustomerDebts] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_CustomerDebtTransactions_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF OBJECT_ID(N'[UserPermissions]', N'U') IS NULL
    CREATE TABLE [UserPermissions] (
        [UserId] int NOT NULL,
        [PermissionId] int NOT NULL,
        [IsGranted] bit NOT NULL,
        [GrantedAt] datetime2 NOT NULL,
        [GrantedBy] int NULL,
        [ExpiresAt] datetime2 NULL,
        CONSTRAINT [PK_UserPermissions] PRIMARY KEY ([UserId], [PermissionId]),
        CONSTRAINT [FK_UserPermissions_Customers_UserId] FOREIGN KEY ([UserId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_UserPermissions_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF OBJECT_ID(N'[RoleGroups]', N'U') IS NULL
    CREATE TABLE [RoleGroups] (
        [GroupId] int NOT NULL,
        [RoleId] int NOT NULL,
        CONSTRAINT [PK_RoleGroups] PRIMARY KEY ([GroupId], [RoleId]),
        CONSTRAINT [FK_RoleGroups_Groups_GroupId] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_RoleGroups_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF OBJECT_ID(N'[RolePermissions]', N'U') IS NULL
    CREATE TABLE [RolePermissions] (
        [RoleId] int NOT NULL,
        [PermissionId] int NOT NULL,
        [GrantedAt] datetime2 NOT NULL,
        [GrantedBy] int NULL,
        CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([RoleId], [PermissionId]),
        CONSTRAINT [FK_RolePermissions_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_RolePermissions_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-10-28T17:14:04.0463969+07:00'', [GroupId] = NULL, [RoleId] = NULL
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Customers_GroupId' AND object_id = OBJECT_ID(N'[Customers]'))
        EXEC(N'CREATE INDEX [IX_Customers_GroupId] ON [Customers] ([GroupId])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Customers_RoleId' AND object_id = OBJECT_ID(N'[Customers]'))
        EXEC(N'CREATE INDEX [IX_Customers_RoleId] ON [Customers] ([RoleId])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerDebts_CustomerId_OrderId' AND object_id = OBJECT_ID(N'[CustomerDebts]'))
        EXEC(N'CREATE UNIQUE INDEX [IX_CustomerDebts_CustomerId_OrderId] ON [CustomerDebts] ([CustomerId], [OrderId]) WHERE [OrderId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerDebtTransactions_CreatedTime' AND object_id = OBJECT_ID(N'[CustomerDebtTransactions]'))
        EXEC(N'CREATE INDEX [IX_CustomerDebtTransactions_CreatedTime] ON [CustomerDebtTransactions] ([CreatedTime])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerDebtTransactions_CustomerDebtId' AND object_id = OBJECT_ID(N'[CustomerDebtTransactions]'))
        EXEC(N'CREATE INDEX [IX_CustomerDebtTransactions_CustomerDebtId] ON [CustomerDebtTransactions] ([CustomerDebtId])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerDebtTransactions_OrderId' AND object_id = OBJECT_ID(N'[CustomerDebtTransactions]'))
        EXEC(N'CREATE INDEX [IX_CustomerDebtTransactions_OrderId] ON [CustomerDebtTransactions] ([OrderId])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerDebtTransactions_TransactionDate' AND object_id = OBJECT_ID(N'[CustomerDebtTransactions]'))
        EXEC(N'CREATE INDEX [IX_CustomerDebtTransactions_TransactionDate] ON [CustomerDebtTransactions] ([TransactionDate])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Groups_Name' AND object_id = OBJECT_ID(N'[Groups]'))
        EXEC(N'CREATE UNIQUE INDEX [IX_Groups_Name] ON [Groups] ([Name])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Permissions_Code' AND object_id = OBJECT_ID(N'[Permissions]'))
        EXEC(N'CREATE UNIQUE INDEX [IX_Permissions_Code] ON [Permissions] ([Code])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Permissions_Module' AND object_id = OBJECT_ID(N'[Permissions]'))
        EXEC(N'CREATE INDEX [IX_Permissions_Module] ON [Permissions] ([Module])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RoleGroups_RoleId' AND object_id = OBJECT_ID(N'[RoleGroups]'))
        EXEC(N'CREATE INDEX [IX_RoleGroups_RoleId] ON [RoleGroups] ([RoleId])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RolePermissions_PermissionId' AND object_id = OBJECT_ID(N'[RolePermissions]'))
        EXEC(N'CREATE INDEX [IX_RolePermissions_PermissionId] ON [RolePermissions] ([PermissionId])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Roles_Name' AND object_id = OBJECT_ID(N'[Roles]'))
        EXEC(N'CREATE UNIQUE INDEX [IX_Roles_Name] ON [Roles] ([Name])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_UserPermissions_ExpiresAt' AND object_id = OBJECT_ID(N'[UserPermissions]'))
        EXEC(N'CREATE INDEX [IX_UserPermissions_ExpiresAt] ON [UserPermissions] ([ExpiresAt])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_UserPermissions_PermissionId' AND object_id = OBJECT_ID(N'[UserPermissions]'))
        EXEC(N'CREATE INDEX [IX_UserPermissions_PermissionId] ON [UserPermissions] ([PermissionId])');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Customers_Groups_GroupId')
        ALTER TABLE [Customers] ADD CONSTRAINT [FK_Customers_Groups_GroupId] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Customers_Roles_RoleId')
        ALTER TABLE [Customers] ADD CONSTRAINT [FK_Customers_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261028101405_AddCustomerDebtTransaction'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261028101405_AddCustomerDebtTransaction', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    CREATE TABLE [CODReceipts] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [ReceiptCode] nvarchar(50) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [PaymentMethod] nvarchar(30) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Reference] nvarchar(100) NULL,
        [Description] nvarchar(500) NULL,
        [CollectedBy] int NOT NULL,
        [CollectedAt] datetime2 NOT NULL,
        [VerifiedBy] int NULL,
        [VerifiedAt] datetime2 NULL,
        [RejectedBy] int NULL,
        [RejectedAt] datetime2 NULL,
        [RejectionReason] nvarchar(500) NULL,
        [VoidedBy] int NULL,
        [VoidedAt] datetime2 NULL,
        [VoidReason] nvarchar(500) NULL,
        [IdempotencyKey] nvarchar(100) NOT NULL,
        [CreatedTime] datetime2 NOT NULL,
        [UpdatedTime] datetime2 NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CODReceipts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CODReceipts_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    CREATE TABLE [DebtExceptions] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [ExceptionType] nvarchar(40) NOT NULL,
        [OrderCode] nvarchar(50) NULL,
        [TotalAmount] decimal(18,2) NOT NULL,
        [DiscountAmount] decimal(18,2) NOT NULL,
        [FinalAmount] decimal(18,2) NOT NULL,
        [VoucherId] int NULL,
        [VoucherCode] nvarchar(50) NULL,
        [Description] nvarchar(1000) NOT NULL,
        [DetectedAt] datetime2 NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ReviewedBy] int NULL,
        [ReviewedAt] datetime2 NULL,
        [ResolutionNotes] nvarchar(1000) NULL,
        [CreatedTime] datetime2 NOT NULL,
        [UpdatedTime] datetime2 NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_DebtExceptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DebtExceptions_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-11-03T11:19:29.4002757+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CODReceipts_OrderId_IdempotencyKey] ON [CODReceipts] ([OrderId], [IdempotencyKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    CREATE INDEX [IX_CODReceipts_OrderId_Status] ON [CODReceipts] ([OrderId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CODReceipts_ReceiptCode] ON [CODReceipts] ([ReceiptCode]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    EXEC(N'ALTER TABLE [CODReceipts] ADD CONSTRAINT [CK_CODReceipts_Amount_Positive] CHECK ([Amount] > 0)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    EXEC(N'ALTER TABLE [CODReceipts] ADD CONSTRAINT [CK_CODReceipts_Status_Allowlist] CHECK ([Status] IN (''Pending'', ''Verified'', ''Rejected'', ''Voided''))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_DebtExceptions_OrderId_ExceptionType] ON [DebtExceptions] ([OrderId], [ExceptionType]) WHERE [Status] IN (''Pending'',''Reviewed'')');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    CREATE INDEX [IX_DebtExceptions_OrderId_ExceptionType_Status] ON [DebtExceptions] ([OrderId], [ExceptionType], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    EXEC(N'ALTER TABLE [DebtExceptions] ADD CONSTRAINT [CK_DebtExceptions_Status_Allowlist] CHECK ([Status] IN (''Pending'', ''Reviewed'', ''Resolved''))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103041930_AddCODReceiptsAndDebtExceptions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261103041930_AddCODReceiptsAndDebtExceptions', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261105050302_AddCustomerDebtTransactionIdempotencyIndex'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-11-05T12:03:01.7295265+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261105050302_AddCustomerDebtTransactionIdempotencyIndex'
)
BEGIN
                    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_CustomerDebtTransactions_Reference' AND object_id = OBJECT_ID('CustomerDebtTransactions'))
                    BEGIN
                        CREATE UNIQUE INDEX [UX_CustomerDebtTransactions_Reference]
                        ON [CustomerDebtTransactions] ([Reference])
                        WHERE [Reference] IS NOT NULL AND [IsDeleted] = 0;
                    END
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261105050302_AddCustomerDebtTransactionIdempotencyIndex'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261105050302_AddCustomerDebtTransactionIdempotencyIndex', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261105160443_HashPhoneOtpAndWidenCode'
)
BEGIN
                    IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_CustomerDebtTransactions_Reference' AND object_id = OBJECT_ID('CustomerDebtTransactions'))
                        AND NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_CustomerDebtTransactions_Reference' AND object_id = OBJECT_ID('CustomerDebtTransactions'))
                    BEGIN
                        EXEC sp_rename N'[CustomerDebtTransactions].[IX_CustomerDebtTransactions_Reference]', N'UX_CustomerDebtTransactions_Reference', N'INDEX';
                    END
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261105160443_HashPhoneOtpAndWidenCode'
)
BEGIN
    DECLARE @var1 sysname;
    SELECT @var1 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[PhoneOtps]') AND [c].[name] = N'OtpCode');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [PhoneOtps] DROP CONSTRAINT [' + @var1 + '];');
    ALTER TABLE [PhoneOtps] ALTER COLUMN [OtpCode] nvarchar(64) NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261105160443_HashPhoneOtpAndWidenCode'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-11-05T23:04:42.3861269+07:00'', [Password] = N''100000.MIiX8v5FOHb+XCfItthdqg==.KiL8wXQZC0cFumud1dddMpkcqYNA51Wj/ZhThfHaYgk=''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261105160443_HashPhoneOtpAndWidenCode'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261105160443_HashPhoneOtpAndWidenCode', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106011351_AddOrderIdempotencyKey'
)
BEGIN
    ALTER TABLE [Orders] ADD [IdempotencyKey] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106011351_AddOrderIdempotencyKey'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-11-06T08:13:50.6690366+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106011351_AddOrderIdempotencyKey'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Orders_IdempotencyKey] ON [Orders] ([IdempotencyKey]) WHERE [IdempotencyKey] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106011351_AddOrderIdempotencyKey'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261106011351_AddOrderIdempotencyKey', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106011811_AddOrderPaymentReceivedAmount'
)
BEGIN
    ALTER TABLE [Orders] ADD [PaymentReceivedAmount] decimal(18,2) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106011811_AddOrderPaymentReceivedAmount'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-11-06T08:18:10.4307989+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106011811_AddOrderPaymentReceivedAmount'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261106011811_AddOrderPaymentReceivedAmount', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261107163015_AddProductReviews'
)
BEGIN
    CREATE TABLE [ProductReviews] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [CustomerId] int NULL,
        [CustomerName] nvarchar(100) NULL,
        [Rating] int NOT NULL,
        [Content] nvarchar(1000) NOT NULL,
        [CreatedAt] datetime2 NOT NULL DEFAULT (GETDATE()),
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_ProductReviews] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductReviews_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261107163015_AddProductReviews'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-11-07T23:30:14.0659701+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261107163015_AddProductReviews'
)
BEGIN
    CREATE INDEX [IX_ProductReviews_ProductId] ON [ProductReviews] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261107163015_AddProductReviews'
)
BEGIN
    CREATE INDEX [IX_ProductReviews_ProductId_IsDeleted] ON [ProductReviews] ([ProductId], [IsDeleted]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261107163015_AddProductReviews'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261107163015_AddProductReviews', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110151502_AddQueryPerformanceIndexes'
)
BEGIN
    CREATE INDEX [IX_Orders_Status_OrderDate] ON [Orders] ([Status], [OrderDate]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110151502_AddQueryPerformanceIndexes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110151502_AddQueryPerformanceIndexes', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110162324_AddOrderActionLogs'
)
BEGIN
    CREATE TABLE [OrderActionLogs] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [Action] nvarchar(40) NOT NULL,
        [PreviousStatus] int NULL,
        [NewStatus] int NULL,
        [OperatorId] int NULL,
        [Reason] nvarchar(500) NULL,
        [Details] nvarchar(1000) NULL,
        [CreatedTime] datetime2 NOT NULL,
        CONSTRAINT [PK_OrderActionLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OrderActionLogs_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110162324_AddOrderActionLogs'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-11-10T23:23:23.4710050+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110162324_AddOrderActionLogs'
)
BEGIN
    CREATE INDEX [IX_OrderActionLogs_CreatedTime] ON [OrderActionLogs] ([CreatedTime]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110162324_AddOrderActionLogs'
)
BEGIN
    CREATE INDEX [IX_OrderActionLogs_OrderId] ON [OrderActionLogs] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110162324_AddOrderActionLogs'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110162324_AddOrderActionLogs', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110170450_AddLoginTickets'
)
BEGIN
    CREATE TABLE [LoginTickets] (
        [Id] int NOT NULL IDENTITY,
        [TicketHash] nvarchar(64) NOT NULL,
        [CustomerId] int NOT NULL,
        [Purpose] nvarchar(40) NOT NULL,
        [ReturnUrl] nvarchar(200) NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [ConsumedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_LoginTickets] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110170450_AddLoginTickets'
)
BEGIN
    EXEC(N'UPDATE [Customers] SET [CreatedTime] = ''2026-11-11T00:04:49.1987660+07:00''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110170450_AddLoginTickets'
)
BEGIN
    CREATE INDEX [IX_LoginTickets_ExpiresAt] ON [LoginTickets] ([ExpiresAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110170450_AddLoginTickets'
)
BEGIN
    CREATE UNIQUE INDEX [IX_LoginTickets_TicketHash] ON [LoginTickets] ([TicketHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110170450_AddLoginTickets'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110170450_AddLoginTickets', N'8.0.0');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    UPDATE st
    SET st.CreatedBy = NULL
    FROM [StockTransactions] st
    WHERE st.CreatedBy IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM [Customers] c WHERE c.Id = st.CreatedBy);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    UPDATE p
    SET p.Quantity = pi.Quantity
    FROM [Products] p
    INNER JOIN [ProductInventories] pi ON pi.ProductId = p.Id
    WHERE p.Quantity IS NULL OR p.Quantity <> pi.Quantity;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Customers_Group' AND parent_object_id = OBJECT_ID(N'[Customers]'))
        ALTER TABLE [Customers] DROP CONSTRAINT [FK_Customers_Group];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Customers_Role' AND parent_object_id = OBJECT_ID(N'[Customers]'))
        ALTER TABLE [Customers] DROP CONSTRAINT [FK_Customers_Role];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ__Groups__737584F6D86684A8' AND parent_object_id = OBJECT_ID(N'[Groups]'))
        ALTER TABLE [Groups] DROP CONSTRAINT [UQ__Groups__737584F6D86684A8];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ__Permissi__A25C5AA77BDF36E7' AND parent_object_id = OBJECT_ID(N'[Permissions]'))
        ALTER TABLE [Permissions] DROP CONSTRAINT [UQ__Permissi__A25C5AA77BDF36E7];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ__Roles__737584F66C20B66A' AND parent_object_id = OBJECT_ID(N'[Roles]'))
        ALTER TABLE [Roles] DROP CONSTRAINT [UQ__Roles__737584F66C20B66A];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Orders_Vouchers_VoucherId' AND parent_object_id = OBJECT_ID(N'[Orders]'))
        ALTER TABLE [Orders] ADD CONSTRAINT [FK_Orders_Vouchers_VoucherId] FOREIGN KEY ([VoucherId]) REFERENCES [Vouchers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_CustomerDebts_Customers_CustomerId' AND parent_object_id = OBJECT_ID(N'[CustomerDebts]'))
        ALTER TABLE [CustomerDebts] ADD CONSTRAINT [FK_CustomerDebts_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockTransactions_Products_ProductId' AND parent_object_id = OBJECT_ID(N'[StockTransactions]'))
        ALTER TABLE [StockTransactions] ADD CONSTRAINT [FK_StockTransactions_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockTransactions_OrderDetails_RelatedOrderDetailId' AND parent_object_id = OBJECT_ID(N'[StockTransactions]'))
        ALTER TABLE [StockTransactions] ADD CONSTRAINT [FK_StockTransactions_OrderDetails_RelatedOrderDetailId] FOREIGN KEY ([RelatedOrderDetailId]) REFERENCES [OrderDetails] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockTransactions_Customers_CreatedBy' AND parent_object_id = OBJECT_ID(N'[StockTransactions]'))
        ALTER TABLE [StockTransactions] ADD CONSTRAINT [FK_StockTransactions_Customers_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ProductReviews_Customers_CustomerId' AND parent_object_id = OBJECT_ID(N'[ProductReviews]'))
        ALTER TABLE [ProductReviews] ADD CONSTRAINT [FK_ProductReviews_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_CODReceipts_Customers_CollectedBy' AND parent_object_id = OBJECT_ID(N'[CODReceipts]'))
        ALTER TABLE [CODReceipts] ADD CONSTRAINT [FK_CODReceipts_Customers_CollectedBy] FOREIGN KEY ([CollectedBy]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_CODReceipts_Customers_VerifiedBy' AND parent_object_id = OBJECT_ID(N'[CODReceipts]'))
        ALTER TABLE [CODReceipts] ADD CONSTRAINT [FK_CODReceipts_Customers_VerifiedBy] FOREIGN KEY ([VerifiedBy]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_CODReceipts_Customers_RejectedBy' AND parent_object_id = OBJECT_ID(N'[CODReceipts]'))
        ALTER TABLE [CODReceipts] ADD CONSTRAINT [FK_CODReceipts_Customers_RejectedBy] FOREIGN KEY ([RejectedBy]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_CODReceipts_Customers_VoidedBy' AND parent_object_id = OBJECT_ID(N'[CODReceipts]'))
        ALTER TABLE [CODReceipts] ADD CONSTRAINT [FK_CODReceipts_Customers_VoidedBy] FOREIGN KEY ([VoidedBy]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_CustomerDebtTransactions_Customers_CreatedBy' AND parent_object_id = OBJECT_ID(N'[CustomerDebtTransactions]'))
        ALTER TABLE [CustomerDebtTransactions] ADD CONSTRAINT [FK_CustomerDebtTransactions_Customers_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_DebtExceptions_Customers_ReviewedBy' AND parent_object_id = OBJECT_ID(N'[DebtExceptions]'))
        ALTER TABLE [DebtExceptions] ADD CONSTRAINT [FK_DebtExceptions_Customers_ReviewedBy] FOREIGN KEY ([ReviewedBy]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_OrderActionLogs_Customers_OperatorId' AND parent_object_id = OBJECT_ID(N'[OrderActionLogs]'))
        ALTER TABLE [OrderActionLogs] ADD CONSTRAINT [FK_OrderActionLogs_Customers_OperatorId] FOREIGN KEY ([OperatorId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Orders_Status_Allowlist' AND parent_object_id = OBJECT_ID(N'[Orders]'))
        ALTER TABLE [Orders] ADD CONSTRAINT [CK_Orders_Status_Allowlist] CHECK ([Status] IN (-1, 1, 2, 3, 4));
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Orders_PaymentMethod_Allowlist' AND parent_object_id = OBJECT_ID(N'[Orders]'))
        ALTER TABLE [Orders] ADD CONSTRAINT [CK_Orders_PaymentMethod_Allowlist] CHECK ([PaymentMethod] IN (1, 2, 3, 4));
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Orders_PaymentStatus_Allowlist' AND parent_object_id = OBJECT_ID(N'[Orders]'))
        ALTER TABLE [Orders] ADD CONSTRAINT [CK_Orders_PaymentStatus_Allowlist] CHECK ([PaymentStatus] IN (0, 1, 2, 3, 4));
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_CustomerDebts_Status_Allowlist' AND parent_object_id = OBJECT_ID(N'[CustomerDebts]'))
        ALTER TABLE [CustomerDebts] ADD CONSTRAINT [CK_CustomerDebts_Status_Allowlist] CHECK ([Status] IN (N'Pending', N'PartiallyPaid', N'Paid', N'Overdue'));
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_CustomerDebts_PaidAmount_Lte_DebtAmount' AND parent_object_id = OBJECT_ID(N'[CustomerDebts]'))
        ALTER TABLE [CustomerDebts] ADD CONSTRAINT [CK_CustomerDebts_PaidAmount_Lte_DebtAmount] CHECK ([PaidAmount] <= [DebtAmount]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_CustomerDebtTransactions_Amount_NonNegative' AND parent_object_id = OBJECT_ID(N'[CustomerDebtTransactions]'))
        ALTER TABLE [CustomerDebtTransactions] ADD CONSTRAINT [CK_CustomerDebtTransactions_Amount_NonNegative] CHECK ([Amount] >= 0);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_CustomerDebtTransactions_BalanceAfter_NonNegative' AND parent_object_id = OBJECT_ID(N'[CustomerDebtTransactions]'))
        ALTER TABLE [CustomerDebtTransactions] ADD CONSTRAINT [CK_CustomerDebtTransactions_BalanceAfter_NonNegative] CHECK ([BalanceAfter] >= 0);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_CustomerDebtTransactions_Type_Allowlist' AND parent_object_id = OBJECT_ID(N'[CustomerDebtTransactions]'))
        ALTER TABLE [CustomerDebtTransactions] ADD CONSTRAINT [CK_CustomerDebtTransactions_Type_Allowlist] CHECK ([TransactionType] IN (N'DEBIT', N'CREDIT'));
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_StockTransactions_Type_Allowlist' AND parent_object_id = OBJECT_ID(N'[StockTransactions]'))
        ALTER TABLE [StockTransactions] ADD CONSTRAINT [CK_StockTransactions_Type_Allowlist] CHECK ([TransactionType] IN (N'Import', N'Export', N'Restock', N'Reimport', N'Return', N'Adjustment'));
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_StockTransactions_Quantity_Sign' AND parent_object_id = OBJECT_ID(N'[StockTransactions]'))
        ALTER TABLE [StockTransactions] ADD CONSTRAINT [CK_StockTransactions_Quantity_Sign] CHECK ([Quantity] <> 0 AND ([TransactionType] = N'Adjustment' OR [Quantity] > 0));
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_StockTransactions_UnitPrice_NonNegative' AND parent_object_id = OBJECT_ID(N'[StockTransactions]'))
        ALTER TABLE [StockTransactions] ADD CONSTRAINT [CK_StockTransactions_UnitPrice_NonNegative] CHECK ([UnitPrice] >= 0);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111033403_AddDatabaseIntegrityConstraints'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261111033403_AddDatabaseIntegrityConstraints', N'8.0.0');
END;
GO

COMMIT;
GO

