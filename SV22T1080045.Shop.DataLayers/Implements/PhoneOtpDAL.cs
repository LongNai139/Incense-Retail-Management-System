using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.DomainModels;
using System.Security.Cryptography;
using System.Text;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    public class PhoneOtpDAL : IPhoneOtpDAL
    {
        private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
        private const int MaxFailCount = 5;

        // Khóa HMAC tối thiểu 32 byte (256-bit) — sinh bằng chuỗi ngẫu nhiên,
        // ví dụ: openssl rand -base64 32. Lưu qua user-secrets / biến môi
        // trường / kho bí mật, KHÔNG commit vào appsettings.
        private const int MinHmacKeyBytes = 32;

        private readonly ShopDbContext _context;
        private readonly byte[]? _hmacKey;

        public PhoneOtpDAL(ShopDbContext context, IConfiguration configuration, IHostEnvironment environment)
        {
            _context = context;
            // OTP chỉ 6 số: hash không khóa (SHA256 trơn) có thể bị brute-force
            // offline nếu lộ DB. Mọi môi trường khác Development bắt buộc
            // Otp:HmacKey đủ mạnh — không âm thầm fallback sang SHA256.
            // Development cho phép trống để tiện code/test (vẫn ưu tiên HMAC
            // khi có key). DI luôn inject đủ 2 tham số — không có đường nào
            // bỏ qua kiểm tra môi trường.
            var key = configuration["Otp:HmacKey"];
            var isDevelopment = environment.IsDevelopment();

            if (string.IsNullOrWhiteSpace(key))
            {
                if (!isDevelopment)
                    throw new InvalidOperationException(
                        "Thiếu cấu hình Otp:HmacKey (tối thiểu 32 byte ngẫu nhiên). " +
                        "OTP sẽ không an toàn nếu chạy không có khóa HMAC.");
                _hmacKey = null;
            }
            else
            {
                var keyBytes = Encoding.UTF8.GetBytes(key.Trim());
                if (keyBytes.Length < MinHmacKeyBytes)
                    throw new InvalidOperationException(
                        $"Otp:HmacKey quá yếu: cần tối thiểu {MinHmacKeyBytes} byte, hiện có {keyBytes.Length} byte.");
                _hmacKey = keyBytes;
            }
        }

        public string? Generate(string phone, string purpose)
        {
            var now = DateTime.Now;

            // Chống spam OTP: tối đa 1 mã / 60s cho mỗi phone+purpose
            var latest = _context.PhoneOtps
                .Where(o => o.Phone == phone && o.Purpose == purpose)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefault();

            if (latest != null && now - latest.CreatedAt < ResendCooldown)
                return null;

            _context.PhoneOtps.RemoveRange(
                _context.PhoneOtps.Where(o => o.Phone == phone && o.Purpose == purpose));

            // 6 chữ số, bảo đảm cả số 0 đầu, dùng CSPRNG
            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

            var otp = new PhoneOtp
            {
                Phone = phone,
                OtpCode = HashCode(phone, purpose, code),
                Purpose = purpose,
                ExpiresAt = now.AddMinutes(5),
                IsUsed = false,
                FailCount = 0,
                CreatedAt = now,
                CreatedTime = now,
                IsDeleted = false
            };

            _context.PhoneOtps.Add(otp);
            _context.SaveChanges();

            return code;
        }

        public bool Verify(string phone, string purpose, string code)
        {
            var otp = _context.PhoneOtps
                .Where(o => o.Phone == phone && o.Purpose == purpose && o.IsUsed == false)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefault();

            if (otp == null) return false;
            if (!otp.IsValid()) return false;

            var expected = HashCode(phone, purpose, code.Trim());
            var actualBytes = Encoding.UTF8.GetBytes(otp.OtpCode);
            var expectedBytes = Encoding.UTF8.GetBytes(expected);

            if (actualBytes.Length != expectedBytes.Length ||
                !CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes))
            {
                otp.FailCount++;
                // Quá số lần thử -> vô hiệu hóa OTP luôn, không chờ hết hạn
                if (otp.FailCount >= MaxFailCount)
                    otp.IsUsed = true;
                _context.SaveChanges();
                return false;
            }

            otp.IsUsed = true;
            _context.SaveChanges();
            return true;
        }

        /// <summary>Xóa OTP đang chờ của phone+purpose (dùng khi gửi SMS thất bại).</summary>
        public void Invalidate(string phone, string purpose)
        {
            _context.PhoneOtps.RemoveRange(
                _context.PhoneOtps.Where(o => o.Phone == phone && o.Purpose == purpose));
            _context.SaveChanges();
        }

        public void CleanupExpired()
        {
            var expired = _context.PhoneOtps
                .Where(o => o.ExpiresAt < DateTime.Now || o.IsUsed == true)
                .ToList();

            _context.PhoneOtps.RemoveRange(expired);
            _context.SaveChanges();
        }

        // Hash OTP trước khi lưu: OTP không còn nằm plaintext trong DB.
        // Salt = phone+purpose nên hash không thể dùng chéo giữa các mục đích.
        // Có Otp:HmacKey → HMACSHA256 (chống brute-force offline); không có →
        // SHA256 trơn như cũ (tương thích dữ liệu OTP đang lưu).
        private string HashCode(string phone, string purpose, string code)
        {
            var payload = Encoding.UTF8.GetBytes($"{phone}|{purpose}|{code}");
            var bytes = _hmacKey != null
                ? HMACSHA256.HashData(_hmacKey, payload)
                : SHA256.HashData(payload);
            return Convert.ToHexString(bytes);
        }
    }
}
