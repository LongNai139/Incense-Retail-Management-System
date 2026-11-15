using Microsoft.Extensions.Options;
using SV22T1080045.Shop.Payments.VietQr;

namespace SV22T1080045.Shop.Tests.Payments
{
    public class VietQrServiceTests
    {
        private static VietQrService CreateService() => new(Options.Create(new VietQrOptions
        {
            BankId = "970436",
            AccountNumber = "0123456789",
            AccountName = "TEST ACCOUNT"
        }));

        [Fact]
        public void BuildPaymentInfo_EmbedsAmountAndOrderReference()
        {
            var info = CreateService().BuildPaymentInfo(new VietQrPaymentRequest
            {
                OrderId = 341,
                Amount = 100000m,
                TransferContent = "TH000341"
            });

            Assert.Contains("amount=100000", info.QrImageUrl);
            Assert.Contains("addInfo=TH000341", info.QrImageUrl);
            Assert.Equal("TH000341", info.TransferContent);
            Assert.Equal("TH000341", info.OrderCode);
        }

        [Fact]
        public void BuildPaymentInfo_DefaultsTransferContentToOrderCode()
        {
            var info = CreateService().BuildPaymentInfo(new VietQrPaymentRequest
            {
                OrderId = 7,
                Amount = 50000m
            });

            Assert.Equal("TH000007", info.TransferContent);
        }

        [Fact]
        public void BuildPaymentInfo_NonIntegerAmount_Throws()
        {
            var service = CreateService();
            Assert.Throws<InvalidOperationException>(() => service.BuildPaymentInfo(new VietQrPaymentRequest
            {
                OrderId = 1,
                Amount = 100000.5m
            }));
        }

        [Fact]
        public void Unconfigured_Throws()
        {
            var service = new VietQrService(Options.Create(new VietQrOptions()));
            Assert.False(service.IsConfigured);
            Assert.Throws<InvalidOperationException>(() => service.BuildPaymentInfo(new VietQrPaymentRequest
            {
                OrderId = 1,
                Amount = 1000m
            }));
        }
    }
}
