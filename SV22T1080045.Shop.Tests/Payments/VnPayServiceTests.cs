using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using SV22T1080045.Shop.Payments.VnPay;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace SV22T1080045.Shop.Tests.Payments
{
    public class VnPayServiceTests
    {
        private const string Secret = "test-hash-secret";
        private const string TmnCode = "TESTTMN";

        private static VnPayService CreateService() => new(Options.Create(new VnPayOptions
        {
            TmnCode = TmnCode,
            HashSecret = Secret
        }));

        private static QueryCollection ToQuery(IDictionary<string, string> values)
            => new(values.ToDictionary(
                p => p.Key,
                p => new StringValues(p.Value),
                StringComparer.Ordinal));

        // Ký callback giả lập đúng spec VNPay: sort key, url-encode, HMACSHA512 hex.
        private static string Sign(IEnumerable<KeyValuePair<string, string>> values)
        {
            var data = string.Join("&", values
                .Where(p => !string.IsNullOrWhiteSpace(p.Value))
                .OrderBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => $"{p.Key}={WebUtility.UrlEncode(p.Value)}"));
            using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(Secret));
            return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
        }

        private static Dictionary<string, string> ValidIpnParams()
            => new(StringComparer.Ordinal)
            {
                ["vnp_TmnCode"] = TmnCode,
                ["vnp_Amount"] = "10000000",   // 100.000đ * 100
                ["vnp_ResponseCode"] = "00",
                ["vnp_TransactionStatus"] = "00",
                ["vnp_TransactionNo"] = "14567890",
                ["vnp_BankCode"] = "NCB",
                ["vnp_TxnRef"] = "341",
                ["vnp_PayDate"] = "20261111120000"
            };

        private static QueryCollection SignedQuery(Dictionary<string, string> values, string? hashOverride = null)
        {
            values["vnp_SecureHash"] = hashOverride ?? Sign(values);
            return ToQuery(values);
        }

        [Fact]
        public void ReadIpn_ValidSuccessSignature_ParsesPayment()
        {
            var result = CreateService().ReadIpn(SignedQuery(ValidIpnParams()));

            Assert.True(result.IsValidSignature);
            Assert.True(result.IsSuccess);
            Assert.Equal(341, result.OrderId);
            Assert.Equal(100000m, result.Amount);
            Assert.Equal("14567890", result.TransactionNo);
        }

        [Fact]
        public void ReadIpn_TamperedAmount_InvalidatesSignature()
        {
            var values = ValidIpnParams();
            var query = SignedQuery(values);
            // Client/gateway sửa amount sau khi ký → chữ ký không còn khớp.
            var tampered = values.ToDictionary(p => p.Key, p => p.Key == "vnp_Amount" ? "1" : p.Value);

            var result = CreateService().ReadIpn(ToQuery(tampered));

            Assert.False(result.IsValidSignature);
            Assert.False(result.IsSuccess);
        }

        [Fact]
        public void ReadIpn_WrongSecureHash_Rejected()
        {
            var result = CreateService().ReadIpn(SignedQuery(ValidIpnParams(), hashOverride: "deadbeef"));

            Assert.False(result.IsValidSignature);
            Assert.False(result.IsSuccess);
        }

        [Fact]
        public void ReadIpn_ValidSignatureButFailedCodes_NotSuccess()
        {
            var values = ValidIpnParams();
            values["vnp_ResponseCode"] = "24";
            values["vnp_TransactionStatus"] = "02";

            var result = CreateService().ReadIpn(SignedQuery(values));

            Assert.True(result.IsValidSignature);
            Assert.False(result.IsSuccess);
        }

        [Fact]
        public void ReadIpn_TamperedTxnRef_InvalidatesSignature()
        {
            var values = ValidIpnParams();
            var query = SignedQuery(values);
            // Đổi order reference sau khi ký → chữ ký không còn khớp.
            var tampered = values.ToDictionary(p => p.Key, p => p.Key == "vnp_TxnRef" ? "999" : p.Value);

            var result = CreateService().ReadIpn(ToQuery(tampered));

            Assert.False(result.IsValidSignature);
            Assert.False(result.IsSuccess);
        }

        [Fact]
        public void CreatePaymentUrl_RoundTripsThroughReadReturn()
        {
            var service = CreateService();
            var url = service.CreatePaymentUrl(341, 100000m, "Thanh toan don hang", "127.0.0.1",
                "https://shop.test/Checkout/VnPayReturn", "https://shop.test/Checkout/VnPayIpn");

            var queryString = url[(url.IndexOf('?') + 1)..];
            var result = service.ReadReturn(new QueryCollection(QueryHelpers.ParseQuery(queryString)));

            Assert.True(result.IsValidSignature);
            Assert.Equal(341, result.OrderId);
            Assert.Equal(100000m, result.Amount);
            Assert.False(result.IsSuccess); // chưa có ResponseCode/TransactionStatus
        }
    }
}
