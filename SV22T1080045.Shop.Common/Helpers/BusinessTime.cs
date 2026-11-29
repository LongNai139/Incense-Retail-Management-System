namespace SV22T1080045.Shop.Common.Helpers
{
    /// <summary>
    /// Giờ nghiệp vụ thống nhất theo múi giờ Việt Nam (UTC+7).
    /// Mọi chỗ cần "hôm nay/hôm nay lúc này" trong nghiệp vụ phải dùng helper này,
    /// không dùng DateTime.Now/Today/UtcNow trực tiếp.
    /// </summary>
    public static class BusinessTime
    {
        private static readonly TimeZoneInfo VietnamTimeZone = ResolveVietnamTimeZone();

        /// <summary>Hôm nay (00:00) theo giờ Việt Nam.</summary>
        public static DateTime Today => VietnamNow.Date;

        /// <summary>Thời điểm hiện tại theo giờ Việt Nam.</summary>
        public static DateTime Now => VietnamNow;

        /// <summary>Mốc loại trừ "hôm nay trở đi": Today.AddDays(1) — dùng cho điều kiện &lt; mốc.</summary>
        public static DateTime TomorrowExclusive => Today.AddDays(1);

        public static DateTime VietnamNow => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, VietnamTimeZone);

        private static TimeZoneInfo ResolveVietnamTimeZone()
        {
            // Windows dùng "SE Asia Standard Time"; Linux/Docker dùng "Asia/Ho_Chi_Minh".
            try { return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
            try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
            return TimeZoneInfo.CreateCustomTimeZone("UTC+7", TimeSpan.FromHours(7), "UTC+7", "UTC+7");
        }
    }
}
