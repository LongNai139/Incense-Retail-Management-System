using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SV22T1080045.Shop.DataLayers.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerDebtTransactionIdempotencyIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Customers",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreatedTime",
                value: new DateTime(2026, 11, 5, 12, 3, 1, 729, DateTimeKind.Local).AddTicks(5265));

            // Add unique filtered index for idempotency on Reference
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_CustomerDebtTransactions_Reference' AND object_id = OBJECT_ID('CustomerDebtTransactions'))
                BEGIN
                    CREATE UNIQUE INDEX [UX_CustomerDebtTransactions_Reference]
                    ON [CustomerDebtTransactions] ([Reference])
                    WHERE [Reference] IS NOT NULL AND [IsDeleted] = 0;
                END
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_CustomerDebtTransactions_Reference' AND object_id = OBJECT_ID('CustomerDebtTransactions'))
                BEGIN
                    DROP INDEX [UX_CustomerDebtTransactions_Reference] ON [CustomerDebtTransactions];
                END
            ");

            migrationBuilder.UpdateData(
                table: "Customers",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreatedTime",
                value: new DateTime(2026, 11, 3, 11, 19, 29, 400, DateTimeKind.Local).AddTicks(2757));
        }
    }
}
