using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SV22T1080045.Shop.DataLayers.Migrations
{
    /// <inheritdoc />
    public partial class HashPhoneOtpAndWidenCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Index đã được migration trước tạo với tên UX_ trên DB mới;
            // chỉ rename khi DB cũ còn index tên IX_.
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_CustomerDebtTransactions_Reference' AND object_id = OBJECT_ID('CustomerDebtTransactions'))
                    AND NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_CustomerDebtTransactions_Reference' AND object_id = OBJECT_ID('CustomerDebtTransactions'))
                BEGIN
                    EXEC sp_rename N'[CustomerDebtTransactions].[IX_CustomerDebtTransactions_Reference]', N'UX_CustomerDebtTransactions_Reference', N'INDEX';
                END
            ");

            migrationBuilder.AlterColumn<string>(
                name: "OtpCode",
                table: "PhoneOtps",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(6)",
                oldMaxLength: 6);

            migrationBuilder.UpdateData(
                table: "Customers",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "CreatedTime", "Password" },
                values: new object[] { new DateTime(2026, 11, 5, 23, 4, 42, 386, DateTimeKind.Local).AddTicks(1269), "100000.MIiX8v5FOHb+XCfItthdqg==.KiL8wXQZC0cFumud1dddMpkcqYNA51Wj/ZhThfHaYgk=" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_CustomerDebtTransactions_Reference' AND object_id = OBJECT_ID('CustomerDebtTransactions'))
                    AND NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_CustomerDebtTransactions_Reference' AND object_id = OBJECT_ID('CustomerDebtTransactions'))
                BEGIN
                    EXEC sp_rename N'[CustomerDebtTransactions].[UX_CustomerDebtTransactions_Reference]', N'IX_CustomerDebtTransactions_Reference', N'INDEX';
                END
            ");

            migrationBuilder.AlterColumn<string>(
                name: "OtpCode",
                table: "PhoneOtps",
                type: "nvarchar(6)",
                maxLength: 6,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.UpdateData(
                table: "Customers",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "CreatedTime", "Password" },
                values: new object[] { new DateTime(2026, 11, 5, 12, 3, 1, 729, DateTimeKind.Local).AddTicks(5265), "123" });
        }
    }
}
