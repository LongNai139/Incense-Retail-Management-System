
using Microsoft.Extensions.Caching.Memory;
using SV22T1080045.Shop.Abstractions;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models;
using SV22T1080045.Shop.BusinessLayers.Interfaces;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class OtpService : IOtpService
    {
        // Chống lạm dụng / mất tiền SMS: tối đa 5 mã/giờ và 10 mã/ngày
        // cho mỗi số điện thoại (mọi mục đích cộng chung).
        private const int MaxSendsPerHour = 5;
        private const int MaxSendsPerDay = 10;
        private static readonly TimeSpan HourWindow = TimeSpan.FromHours(1);
        private static readonly TimeSpan DayWindow = TimeSpan.FromHours(24);

        private readonly IPhoneOtpDAL _phoneOtpDAL;
        private readonly ISmsService _smsService;
        private readonly IMemoryCache _memoryCache;

        public OtpService(IPhoneOtpDAL phoneOtpDAL, ISmsService smsService, IMemoryCache memoryCache)
        {
            _phoneOtpDAL = phoneOtpDAL;
            _smsService = smsService;
            _memoryCache = memoryCache;
        }

        public async Task<bool> Send(string phone, string purpose)
        {
            var normalizedPhone = PhoneNumberHelper.NormalizeVietnameseMobile(phone);
            var code = _phoneOtpDAL.Generate(normalizedPhone, purpose);
            if (code == null)
                return false; // đang trong thời gian chờ gửi lại

            // Quota chỉ tính khi thật sự tạo được mã (không tính lượt bị
            // cooldown 60s chặn). Vượt quota → hủy mã vừa tạo.
            if (!TryConsumeSendQuota(normalizedPhone))
            {
                _phoneOtpDAL.Invalidate(normalizedPhone, purpose);
                return false;
            }
            var message = purpose switch
            {
                OtpPurpose.Login => $"[Tram Huong Shop] Ma dang nhap: {code}. Het han sau 5 phut.",
                OtpPurpose.Register => $"[Tram Huong Shop] Ma dang ky: {code}. Het han sau 5 phut.",
                OtpPurpose.OrderLookup => $"[Tram Huong Shop] Ma tra cuu don hang: {code}. Het han sau 5 phut.",
                OtpPurpose.ForgotPw => $"[Tram Huong Shop] Ma dat lai mat khau: {code}. Het han sau 5 phut.",
                _ => $"[Tram Huong Shop] Ma xac thuc: {code}. Het han sau 5 phut."
            };

            var sent = await _smsService.Send(normalizedPhone, message);
            if (!sent)
            {
                // SMS không gửi được: hủy OTP vừa tạo để mã "ma" không thể được
                // dùng để verify, và không để người dùng bị chặn cooldown 60s.
                _phoneOtpDAL.Invalidate(normalizedPhone, purpose);
            }
            return sent;
        }

        public bool Verify(string phone, string purpose, string code)
        {
            return _phoneOtpDAL.Verify(PhoneNumberHelper.NormalizeVietnameseMobile(phone), purpose, code.Trim());
        }

        private bool TryConsumeSendQuota(string normalizedPhone)
        {
            var hourKey = $"otp_send_hour_{normalizedPhone}";
            var dayKey = $"otp_send_day_{normalizedPhone}";

            var hourCount = _memoryCache.TryGetValue(hourKey, out int h) ? h : 0;
            var dayCount = _memoryCache.TryGetValue(dayKey, out int d) ? d : 0;
            if (hourCount >= MaxSendsPerHour || dayCount >= MaxSendsPerDay)
                return false;

            _memoryCache.Set(hourKey, hourCount + 1, HourWindow);
            _memoryCache.Set(dayKey, dayCount + 1, DayWindow);
            return true;
        }
    }
}
