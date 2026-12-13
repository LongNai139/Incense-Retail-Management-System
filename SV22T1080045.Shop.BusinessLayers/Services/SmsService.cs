using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using System.Text;
using System.Text.Json;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class FakeSmsService : ISmsService
    {
        private readonly bool _isDevelopment;
        private bool _warned;

        public FakeSmsService(IHostEnvironment environment)
        {
            _isDevelopment = environment.IsDevelopment();
        }

        public Task<bool> Send(string phone, string message)
        {
            if (_isDevelopment)
            {
                Console.WriteLine($"[DEV-SMS] -> {MaskPhone(phone)}: {message}");
                return Task.FromResult(true);
            }

            // Production thiếu Sms:ApiKey/SecretKey: không gửi được OTP thật,
            // báo thất bại thay vì "giả thành công" và không log OTP ra console.
            if (!_warned)
            {
                _warned = true;
                Console.WriteLine("[SMS] Sms:ApiKey/SecretKey chưa cấu hình — SMS/OTP sẽ thất bại.");
            }
            return Task.FromResult(false);
        }

        internal static string MaskPhone(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone) || phone.Length <= 4)
                return "***";
            return phone[..^4] + "****";
        }
    }

    public class EsmsSmsService : ISmsService
    {
        // eSMS V4 trả CodeResult = "100" khi gửi thành công; mọi HTTP 200 khác
        // (hết tiền, sai khóa, brandname chưa duyệt...) đều là thất bại.
        private const string SuccessCodeResult = "100";
        private const string SendEndpoint = "https://rest.esms.vn/MainService.svc/json/SendMultipleMessage_V4_post_json/";

        private readonly string _apiKey;
        private readonly string _secretKey;
        private readonly bool _sandbox;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<EsmsSmsService>? _logger;

        public EsmsSmsService(string apiKey, string secretKey, IHttpClientFactory httpClientFactory, ILogger<EsmsSmsService>? logger = null, bool sandbox = false)
        {
            _apiKey = apiKey;
            _secretKey = secretKey;
            _sandbox = sandbox;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<bool> Send(string phone, string message)
        {
            var maskedPhone = FakeSmsService.MaskPhone(phone);
            try
            {
                using var http = _httpClientFactory.CreateClient("esms");
                http.Timeout = TimeSpan.FromSeconds(10);

                // Endpoint ..._post_json yêu cầu body JSON (Content-Type:
                // application/json) theo tài liệu eSMS — không phải form-urlencoded.
                var requestJson = JsonSerializer.Serialize(new
                {
                    ApiKey = _apiKey,
                    Content = message,
                    Phone = phone,
                    SecretKey = _secretKey,
                    // eSMS V4 OTP/CSKH yêu cầu SmsType=2; giá trị khác (vd "4")
                    // bị từ chối với CodeResult=118.
                    SmsType = "2",
                    IsUnicode = "0",
                    Sandbox = _sandbox ? "1" : "0"
                });
                using var content = new StringContent(requestJson, Encoding.UTF8, "application/json");

                using var response = await http.PostAsync(SendEndpoint, content);
                var body = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger?.LogWarning("eSMS send failed: HTTP {StatusCode} for phone {Phone}", (int)response.StatusCode, maskedPhone);
                    return false;
                }

                var codeResult = TryReadCodeResult(body);
                if (!string.Equals(codeResult, SuccessCodeResult, StringComparison.Ordinal))
                {
                    _logger?.LogWarning("eSMS send rejected: CodeResult={CodeResult} for phone {Phone}", codeResult ?? "null", maskedPhone);
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "eSMS send error for phone {Phone}", maskedPhone);
                return false;
            }
        }

        private static string? TryReadCodeResult(string body)
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                return doc.RootElement.TryGetProperty("CodeResult", out var el)
                    ? el.ToString()
                    : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
