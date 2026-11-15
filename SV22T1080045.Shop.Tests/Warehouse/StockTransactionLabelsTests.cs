using SV22T1080045.Shop.Models;

namespace SV22T1080045.Shop.Tests.Warehouse
{
    public class StockTransactionLabelsTests
    {
        [Theory]
        [InlineData("ORDER-362", "#TH000362")]
        [InlineData("ORDER-362-RETURN", "#TH000362 (hủy đơn)")]
        [InlineData("DH-362", "#TH000362")]
        [InlineData("TH000362", "#TH000362")]
        [InlineData("#TH000362", "#TH000362")]
        [InlineData("HD-0001", "HD-0001")]
        [InlineData(null, null)]
        [InlineData("", "")]
        public void FormatReferenceNumber_MapsLegacyCodesToUserOrderCode(string? input, string? expected)
        {
            Assert.Equal(expected, StockTransactionLabels.FormatReferenceNumber(input));
        }

        [Theory]
        [InlineData("Import", "Nhập kho")]
        [InlineData("Export", "Xuất kho")]
        [InlineData("Restock", "Bổ sung tồn kho")]
        [InlineData("Reimport", "Tái nhập hàng trả")]
        [InlineData("Return", "Hoàn kho do hủy đơn")]
        [InlineData("Adjustment", "Điều chỉnh tồn kho")]
        [InlineData("import", "Nhập kho")]
        [InlineData("Unknown", "Unknown")]
        public void GetTransactionTypeText_ReturnsVietnameseLabel(string type, string expected)
        {
            Assert.Equal(expected, StockTransactionLabels.GetTransactionTypeText(type));
        }

        [Theory]
        [InlineData("Export", 5, -5)]
        [InlineData("Export", -5, -5)]
        [InlineData("Import", 5, 5)]
        [InlineData("Reimport", 3, 3)]
        [InlineData("Return", 2, 2)]
        [InlineData("Adjustment", -2, -2)]
        [InlineData("Adjustment", 3, 3)]
        public void GetSignedQuantity_ExportNegativeOthersKeepSign(string type, int quantity, int expected)
        {
            Assert.Equal(expected, StockTransactionLabels.GetSignedQuantity(type, quantity));
        }

        [Fact]
        public void FormatReferenceNumber_OrderReturnDoesNotConfuseWithPlainOrder()
        {
            // ORDER-12-RETURN phải ra mã hủy, không phải #TH000012 trơn.
            Assert.Equal("#TH000012 (hủy đơn)", StockTransactionLabels.FormatReferenceNumber("ORDER-12-RETURN"));
            Assert.Equal("#TH000012", StockTransactionLabels.FormatReferenceNumber("ORDER-12"));
        }
    }
}
