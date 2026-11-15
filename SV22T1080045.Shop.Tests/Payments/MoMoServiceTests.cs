using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using SV22T1080045.Shop.Payments.MoMo;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SV22T1080045.Shop.Tests.Payments
{
    public class MoMoServiceTests
    {
        private const string Secret = "test-momo-secret";
        private const string AccessKey = "test-access-key";
        private const string PartnerCode = "TESTPARTNER";

        private static MoMoService CreateService() => new(Options.Create(new MoMoOptions
        {
            PartnerCode = PartnerCode,
            AccessKey = AccessKey,
            SecretKey = Secret
        }), null!); // IHttpClientFactory không dùng trong ReadReturn/ReadIpnBody

        private static string Sign(IDictionary<string, string> map)
        {
            string Get(string key) => map.TryGetValue(key, out var v) ? v : "";
            var raw =
                $"accessKey={AccessKey}" +
                $"&amount={Get("amount")}" +
                $"&extraData={Get("extraData")}" +
                $"&message={Get("message")}" +
                $"&orderId={Get("orderId")}" +
                $"&orderInfo={Get("orderInfo")}" +
                $"&orderType={Get("orderType")}" +
                $"&partnerCode={Get("partnerCode")}" +
                $"&payType={Get("payType")}" +
                $"&requestId={Get("requestId")}" +
                $"&responseTime={Get("responseTime")}" +
                $"&resultCode={Get("resultCode")}" +
                $"&transId={Get("transId")}";
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Secret));
            return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
        }

        private static Dictionary<string, string> ValidCallback()
            => new(StringComparer.OrdinalIgnoreCase)
            {
                ["accessKey"] = AccessKey,
                ["amount"] = "100000",
                ["extraData"] = "",
                ["message"] = "Thành công",
                ["orderId"] = "TH000341",
                ["orderInfo"] = "Thanh toan TH000341",
                ["orderType"] = "momo_wallet",
                ["partnerCode"] = PartnerCode,
                ["payType"] = "qr",
                ["requestId"] = "341-20261111120000",
                ["responseTime"] = "1731235200000",
                ["resultCode"] = "0",
                ["transId"] = "987654321"
            };

        private static QueryCollection ToQuery(IDictionary<string, string> map)
            => new(QueryHelpers.ParseQuery(string.Join("&",
                map.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"))));

        private static string ToIpnJson(IDictionary<string, string> map)
            => JsonSerializer.Serialize(map.ToDictionary(p => p.Key, p => (object)p.Value));

        [Fact]
        public void ReadReturn_ValidSuccessSignature_ParsesPayment()
        {
            var map = ValidCallback();
            map["signature"] = Sign(map);

            var result = CreateService().ReadReturn(ToQuery(map));

            Assert.True(result.IsValidSignature);
            Assert.True(result.IsSuccess);
            Assert.Equal(341, result.OrderId);
            Assert.Equal(100000m, result.Amount);
            Assert.Equal(987654321, result.TransId);
        }

        [Fact]
        public void ReadIpnBody_ValidSuccessSignature_ParsesPayment()
        {
            var map = ValidCallback();
            map["signature"] = Sign(map);

            var result = CreateService().ReadIpnBody(ToIpnJson(map));

            Assert.True(result.IsValidSignature);
            Assert.True(result.IsSuccess);
            Assert.Equal(341, result.OrderId);
        }

        [Fact]
        public void ReadReturn_TamperedAmount_InvalidatesSignature()
        {
            var map = ValidCallback();
            map["signature"] = Sign(map);
            map["amount"] = "1";

            var result = CreateService().ReadReturn(ToQuery(map));

            Assert.False(result.IsValidSignature);
            Assert.False(result.IsSuccess);
        }

        [Fact]
        public void ReadReturn_WrongPartnerCode_Rejected()
        {
            var map = ValidCallback();
            // Callback ký đúng bằng secret của mình nhưng mang partnerCode khác —
            // mô phỏng callback không thuộc merchant đang cấu hình.
            map["partnerCode"] = "OTHERPARTNER";
            map["signature"] = Sign(map);

            var result = CreateService().ReadReturn(ToQuery(map));

            Assert.False(result.IsValidSignature);
            Assert.False(result.IsSuccess);
        }

        [Fact]
        public void ReadReturn_ValidSignatureButFailedResult_NotSuccess()
        {
            var map = ValidCallback();
            map["resultCode"] = "1006";
            map["message"] = "Transaction refused";
            map["signature"] = Sign(map);

            var result = CreateService().ReadReturn(ToQuery(map));

            Assert.True(result.IsValidSignature);
            Assert.False(result.IsSuccess);
        }
    }
}
