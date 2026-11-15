using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SV22T1080045.Shop.DataLayers.Migrations
{
    /// <inheritdoc />
    public partial class AddDatabaseIntegrityConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Reconcile actor sentinel và cột tồn kho legacy trước khi thêm ràng buộc.
            migrationBuilder.Sql(@"
UPDATE st
SET st.CreatedBy = NULL
FROM [StockTransactions] st
WHERE st.CreatedBy IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM [Customers] c WHERE c.Id = st.CreatedBy);");

            migrationBuilder.Sql(@"
UPDATE p
SET p.Quantity = pi.Quantity
FROM [Products] p
INNER JOIN [ProductInventories] pi ON pi.ProductId = p.Id
WHERE p.Quantity IS NULL OR p.Quantity <> pi.Quantity;");

            // Bỏ FK/unique constraint trùng lặp; giữ lại các đối tượng mà EF model đang dùng.
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Customers_Group' AND parent_object_id = OBJECT_ID(N'[Customers]'))
    ALTER TABLE [Customers] DROP CONSTRAINT [FK_Customers_Group];");
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Customers_Role' AND parent_object_id = OBJECT_ID(N'[Customers]'))
    ALTER TABLE [Customers] DROP CONSTRAINT [FK_Customers_Role];");
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ__Groups__737584F6D86684A8' AND parent_object_id = OBJECT_ID(N'[Groups]'))
    ALTER TABLE [Groups] DROP CONSTRAINT [UQ__Groups__737584F6D86684A8];");
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ__Permissi__A25C5AA77BDF36E7' AND parent_object_id = OBJECT_ID(N'[Permissions]'))
    ALTER TABLE [Permissions] DROP CONSTRAINT [UQ__Permissi__A25C5AA77BDF36E7];");
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ__Roles__737584F66C20B66A' AND parent_object_id = OBJECT_ID(N'[Roles]'))
    ALTER TABLE [Roles] DROP CONSTRAINT [UQ__Roles__737584F66C20B66A];");

            // Foreign keys còn thiếu. Tất cả dùng NO ACTION để bảo toàn chứng từ/lịch sử.
            AddForeignKeyIfNotExists(migrationBuilder, "FK_Orders_Vouchers_VoucherId", "Orders", "VoucherId", "Vouchers", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_CustomerDebts_Customers_CustomerId", "CustomerDebts", "CustomerId", "Customers", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_StockTransactions_Products_ProductId", "StockTransactions", "ProductId", "Products", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_StockTransactions_OrderDetails_RelatedOrderDetailId", "StockTransactions", "RelatedOrderDetailId", "OrderDetails", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_StockTransactions_Customers_CreatedBy", "StockTransactions", "CreatedBy", "Customers", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_ProductReviews_Customers_CustomerId", "ProductReviews", "CustomerId", "Customers", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_CODReceipts_Customers_CollectedBy", "CODReceipts", "CollectedBy", "Customers", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_CODReceipts_Customers_VerifiedBy", "CODReceipts", "VerifiedBy", "Customers", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_CODReceipts_Customers_RejectedBy", "CODReceipts", "RejectedBy", "Customers", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_CODReceipts_Customers_VoidedBy", "CODReceipts", "VoidedBy", "Customers", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_CustomerDebtTransactions_Customers_CreatedBy", "CustomerDebtTransactions", "CreatedBy", "Customers", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_DebtExceptions_Customers_ReviewedBy", "DebtExceptions", "ReviewedBy", "Customers", "Id");
            AddForeignKeyIfNotExists(migrationBuilder, "FK_OrderActionLogs_Customers_OperatorId", "OrderActionLogs", "OperatorId", "Customers", "Id");

            // CHECK constraints cho giá trị nghiệp vụ đã đối chiếu với code hiện tại.
            AddCheckConstraintIfNotExists(migrationBuilder, "Orders", "CK_Orders_Status_Allowlist", "[Status] IN (-1, 1, 2, 3, 4)");
            AddCheckConstraintIfNotExists(migrationBuilder, "Orders", "CK_Orders_PaymentMethod_Allowlist", "[PaymentMethod] IN (1, 2, 3, 4)");
            AddCheckConstraintIfNotExists(migrationBuilder, "Orders", "CK_Orders_PaymentStatus_Allowlist", "[PaymentStatus] IN (0, 1, 2, 3, 4)");
            AddCheckConstraintIfNotExists(migrationBuilder, "CustomerDebts", "CK_CustomerDebts_Status_Allowlist", "[Status] IN (N'Pending', N'PartiallyPaid', N'Paid', N'Overdue')");
            AddCheckConstraintIfNotExists(migrationBuilder, "CustomerDebts", "CK_CustomerDebts_PaidAmount_Lte_DebtAmount", "[PaidAmount] <= [DebtAmount]");
            AddCheckConstraintIfNotExists(migrationBuilder, "CustomerDebtTransactions", "CK_CustomerDebtTransactions_Amount_NonNegative", "[Amount] >= 0");
            AddCheckConstraintIfNotExists(migrationBuilder, "CustomerDebtTransactions", "CK_CustomerDebtTransactions_BalanceAfter_NonNegative", "[BalanceAfter] >= 0");
            AddCheckConstraintIfNotExists(migrationBuilder, "CustomerDebtTransactions", "CK_CustomerDebtTransactions_Type_Allowlist", "[TransactionType] IN (N'DEBIT', N'CREDIT')");
            AddCheckConstraintIfNotExists(migrationBuilder, "StockTransactions", "CK_StockTransactions_Type_Allowlist", "[TransactionType] IN (N'Import', N'Export', N'Restock', N'Reimport', N'Return', N'Adjustment')");
            AddCheckConstraintIfNotExists(migrationBuilder, "StockTransactions", "CK_StockTransactions_Quantity_Sign", "[Quantity] <> 0 AND ([TransactionType] = N'Adjustment' OR [Quantity] > 0)");
            AddCheckConstraintIfNotExists(migrationBuilder, "StockTransactions", "CK_StockTransactions_UnitPrice_NonNegative", "[UnitPrice] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            DropCheckConstraintIfExists(migrationBuilder, "Orders", "CK_Orders_Status_Allowlist");
            DropCheckConstraintIfExists(migrationBuilder, "Orders", "CK_Orders_PaymentMethod_Allowlist");
            DropCheckConstraintIfExists(migrationBuilder, "Orders", "CK_Orders_PaymentStatus_Allowlist");
            DropCheckConstraintIfExists(migrationBuilder, "CustomerDebts", "CK_CustomerDebts_Status_Allowlist");
            DropCheckConstraintIfExists(migrationBuilder, "CustomerDebts", "CK_CustomerDebts_PaidAmount_Lte_DebtAmount");
            DropCheckConstraintIfExists(migrationBuilder, "CustomerDebtTransactions", "CK_CustomerDebtTransactions_Amount_NonNegative");
            DropCheckConstraintIfExists(migrationBuilder, "CustomerDebtTransactions", "CK_CustomerDebtTransactions_BalanceAfter_NonNegative");
            DropCheckConstraintIfExists(migrationBuilder, "CustomerDebtTransactions", "CK_CustomerDebtTransactions_Type_Allowlist");
            DropCheckConstraintIfExists(migrationBuilder, "StockTransactions", "CK_StockTransactions_Type_Allowlist");
            DropCheckConstraintIfExists(migrationBuilder, "StockTransactions", "CK_StockTransactions_Quantity_Sign");
            DropCheckConstraintIfExists(migrationBuilder, "StockTransactions", "CK_StockTransactions_UnitPrice_NonNegative");

            DropForeignKeyIfExists(migrationBuilder, "Orders", "FK_Orders_Vouchers_VoucherId");
            DropForeignKeyIfExists(migrationBuilder, "CustomerDebts", "FK_CustomerDebts_Customers_CustomerId");
            DropForeignKeyIfExists(migrationBuilder, "StockTransactions", "FK_StockTransactions_Products_ProductId");
            DropForeignKeyIfExists(migrationBuilder, "StockTransactions", "FK_StockTransactions_OrderDetails_RelatedOrderDetailId");
            DropForeignKeyIfExists(migrationBuilder, "StockTransactions", "FK_StockTransactions_Customers_CreatedBy");
            DropForeignKeyIfExists(migrationBuilder, "ProductReviews", "FK_ProductReviews_Customers_CustomerId");
            DropForeignKeyIfExists(migrationBuilder, "CODReceipts", "FK_CODReceipts_Customers_CollectedBy");
            DropForeignKeyIfExists(migrationBuilder, "CODReceipts", "FK_CODReceipts_Customers_VerifiedBy");
            DropForeignKeyIfExists(migrationBuilder, "CODReceipts", "FK_CODReceipts_Customers_RejectedBy");
            DropForeignKeyIfExists(migrationBuilder, "CODReceipts", "FK_CODReceipts_Customers_VoidedBy");
            DropForeignKeyIfExists(migrationBuilder, "CustomerDebtTransactions", "FK_CustomerDebtTransactions_Customers_CreatedBy");
            DropForeignKeyIfExists(migrationBuilder, "DebtExceptions", "FK_DebtExceptions_Customers_ReviewedBy");
            DropForeignKeyIfExists(migrationBuilder, "OrderActionLogs", "FK_OrderActionLogs_Customers_OperatorId");

            // Khôi phục các constraint trùng lặp đã bị loại bỏ (trạng thái trước migration).
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Customers_Group' AND parent_object_id = OBJECT_ID(N'[Customers]'))
    ALTER TABLE [Customers] ADD CONSTRAINT [FK_Customers_Group] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]);");
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Customers_Role' AND parent_object_id = OBJECT_ID(N'[Customers]'))
    ALTER TABLE [Customers] ADD CONSTRAINT [FK_Customers_Role] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]);");
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ__Groups__737584F6D86684A8' AND parent_object_id = OBJECT_ID(N'[Groups]'))
    ALTER TABLE [Groups] ADD CONSTRAINT [UQ__Groups__737584F6D86684A8] UNIQUE ([Name]);");
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ__Permissi__A25C5AA77BDF36E7' AND parent_object_id = OBJECT_ID(N'[Permissions]'))
    ALTER TABLE [Permissions] ADD CONSTRAINT [UQ__Permissi__A25C5AA77BDF36E7] UNIQUE ([Code]);");
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ__Roles__737584F66C20B66A' AND parent_object_id = OBJECT_ID(N'[Roles]'))
    ALTER TABLE [Roles] ADD CONSTRAINT [UQ__Roles__737584F66C20B66A] UNIQUE ([Name]);");
        }

        private static void AddForeignKeyIfNotExists(
            MigrationBuilder migrationBuilder,
            string constraintName,
            string table,
            string column,
            string principalTable,
            string principalColumn)
        {
            migrationBuilder.Sql($@"
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'{constraintName}' AND parent_object_id = OBJECT_ID(N'[{table}]'))
    ALTER TABLE [{table}] ADD CONSTRAINT [{constraintName}] FOREIGN KEY ([{column}]) REFERENCES [{principalTable}] ([{principalColumn}]) ON DELETE NO ACTION;");
        }

        private static void DropForeignKeyIfExists(MigrationBuilder migrationBuilder, string table, string constraintName)
        {
            migrationBuilder.Sql($@"
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'{constraintName}' AND parent_object_id = OBJECT_ID(N'[{table}]'))
    ALTER TABLE [{table}] DROP CONSTRAINT [{constraintName}];");
        }

        private static void AddCheckConstraintIfNotExists(
            MigrationBuilder migrationBuilder,
            string table,
            string constraintName,
            string predicate)
        {
            migrationBuilder.Sql($@"
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'{constraintName}' AND parent_object_id = OBJECT_ID(N'[{table}]'))
    ALTER TABLE [{table}] ADD CONSTRAINT [{constraintName}] CHECK ({predicate});");
        }

        private static void DropCheckConstraintIfExists(MigrationBuilder migrationBuilder, string table, string constraintName)
        {
            migrationBuilder.Sql($@"
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'{constraintName}' AND parent_object_id = OBJECT_ID(N'[{table}]'))
    ALTER TABLE [{table}] DROP CONSTRAINT [{constraintName}];");
        }
    }
}
