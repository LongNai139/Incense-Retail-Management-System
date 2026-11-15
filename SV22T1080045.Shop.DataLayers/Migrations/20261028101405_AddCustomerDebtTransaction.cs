using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SV22T1080045.Shop.DataLayers.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerDebtTransaction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ===== Cột mới trên Customers (chỉ thêm nếu chưa có) =====
            migrationBuilder.Sql(@"IF COL_LENGTH(N'Customers', N'GroupId') IS NULL ALTER TABLE [Customers] ADD [GroupId] int NULL;");
            migrationBuilder.Sql(@"IF COL_LENGTH(N'Customers', N'RoleId') IS NULL ALTER TABLE [Customers] ADD [RoleId] int NULL;");

            // ===== Tables (chỉ tạo nếu chưa có) =====
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Groups]', N'U') IS NULL
CREATE TABLE [Groups] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(100) NOT NULL,
    [Description] nvarchar(500) NULL,
    [IsSystem] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Groups] PRIMARY KEY ([Id])
);");

            migrationBuilder.Sql(@"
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
);");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Permissions]', N'U') IS NULL
CREATE TABLE [Permissions] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(100) NOT NULL,
    [DisplayName] nvarchar(100) NOT NULL,
    [Description] nvarchar(500) NULL,
    [Module] nvarchar(50) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Permissions] PRIMARY KEY ([Id])
);");

            migrationBuilder.Sql(@"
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
);");

            migrationBuilder.Sql(@"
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
);");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[RoleGroups]', N'U') IS NULL
CREATE TABLE [RoleGroups] (
    [GroupId] int NOT NULL,
    [RoleId] int NOT NULL,
    CONSTRAINT [PK_RoleGroups] PRIMARY KEY ([GroupId], [RoleId]),
    CONSTRAINT [FK_RoleGroups_Groups_GroupId] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_RoleGroups_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE
);");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[RolePermissions]', N'U') IS NULL
CREATE TABLE [RolePermissions] (
    [RoleId] int NOT NULL,
    [PermissionId] int NOT NULL,
    [GrantedAt] datetime2 NOT NULL,
    [GrantedBy] int NULL,
    CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([RoleId], [PermissionId]),
    CONSTRAINT [FK_RolePermissions_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_RolePermissions_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE
);");

            // ===== Seed =====
            migrationBuilder.UpdateData(
                table: "Customers",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "CreatedTime", "GroupId", "RoleId" },
                values: new object[] { new DateTime(2026, 10, 28, 17, 14, 4, 46, DateTimeKind.Local).AddTicks(3969), null, null });

            // ===== Indexes (chỉ tạo nếu chưa có) =====
            CreateIndexIfNotExists(migrationBuilder, "IX_Customers_GroupId", "Customers", "[GroupId]");
            CreateIndexIfNotExists(migrationBuilder, "IX_Customers_RoleId", "Customers", "[RoleId]");
            CreateIndexIfNotExists(migrationBuilder, "IX_CustomerDebts_CustomerId_OrderId", "CustomerDebts",
                "[CustomerId], [OrderId]", unique: true, filter: "[OrderId] IS NOT NULL");
            CreateIndexIfNotExists(migrationBuilder, "IX_CustomerDebtTransactions_CreatedTime", "CustomerDebtTransactions", "[CreatedTime]");
            CreateIndexIfNotExists(migrationBuilder, "IX_CustomerDebtTransactions_CustomerDebtId", "CustomerDebtTransactions", "[CustomerDebtId]");
            CreateIndexIfNotExists(migrationBuilder, "IX_CustomerDebtTransactions_OrderId", "CustomerDebtTransactions", "[OrderId]");
            CreateIndexIfNotExists(migrationBuilder, "IX_CustomerDebtTransactions_TransactionDate", "CustomerDebtTransactions", "[TransactionDate]");
            CreateIndexIfNotExists(migrationBuilder, "IX_Groups_Name", "Groups", "[Name]", unique: true);
            CreateIndexIfNotExists(migrationBuilder, "IX_Permissions_Code", "Permissions", "[Code]", unique: true);
            CreateIndexIfNotExists(migrationBuilder, "IX_Permissions_Module", "Permissions", "[Module]");
            CreateIndexIfNotExists(migrationBuilder, "IX_RoleGroups_RoleId", "RoleGroups", "[RoleId]");
            CreateIndexIfNotExists(migrationBuilder, "IX_RolePermissions_PermissionId", "RolePermissions", "[PermissionId]");
            CreateIndexIfNotExists(migrationBuilder, "IX_Roles_Name", "Roles", "[Name]", unique: true);
            CreateIndexIfNotExists(migrationBuilder, "IX_UserPermissions_ExpiresAt", "UserPermissions", "[ExpiresAt]");
            CreateIndexIfNotExists(migrationBuilder, "IX_UserPermissions_PermissionId", "UserPermissions", "[PermissionId]");

            // ===== Foreign keys trên Customers (chỉ tạo nếu chưa có) =====
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Customers_Groups_GroupId')
    ALTER TABLE [Customers] ADD CONSTRAINT [FK_Customers_Groups_GroupId] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]);");

            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Customers_Roles_RoleId')
    ALTER TABLE [Customers] ADD CONSTRAINT [FK_Customers_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Customers_Groups_GroupId",
                table: "Customers");

            migrationBuilder.DropForeignKey(
                name: "FK_Customers_Roles_RoleId",
                table: "Customers");

            migrationBuilder.DropTable(
                name: "CustomerDebtTransactions");

            migrationBuilder.DropTable(
                name: "RoleGroups");

            migrationBuilder.DropTable(
                name: "RolePermissions");

            migrationBuilder.DropTable(
                name: "UserPermissions");

            migrationBuilder.DropTable(
                name: "Groups");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "Permissions");

            migrationBuilder.DropIndex(
                name: "IX_Customers_GroupId",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_Customers_RoleId",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_CustomerDebts_CustomerId_OrderId",
                table: "CustomerDebts");

            migrationBuilder.DropColumn(
                name: "GroupId",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "RoleId",
                table: "Customers");

            migrationBuilder.UpdateData(
                table: "Customers",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreatedTime",
                value: new DateTime(2026, 10, 8, 18, 37, 58, 288, DateTimeKind.Local).AddTicks(9350));
        }

        private static void CreateIndexIfNotExists(
            MigrationBuilder mb, string indexName, string table, string columns,
            bool unique = false, string filter = null)
        {
            var uniq = unique ? "UNIQUE " : "";
            var where = string.IsNullOrEmpty(filter) ? "" : " WHERE " + filter;

            mb.Sql($@"
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'{indexName}' AND object_id = OBJECT_ID(N'[{table}]'))
    EXEC(N'CREATE {uniq}INDEX [{indexName}] ON [{table}] ({columns}){where}');");
        }
    }
}