namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>Lịch sử từng lần worker cố gắng gửi một notification.</summary>
    public class PartnerEmailNotificationAttempt
    {
        public int Id { get; set; }
        public int NotificationId { get; set; }

        /// <summary>Số thứ tự lần gửi (1-based, trùng AttemptCount tại thời điểm claim).</summary>
        public int AttemptNo { get; set; }

        /// <summary>Kết quả (xem PartnerEmailAttemptResults).</summary>
        public int Result { get; set; }

        /// <summary>Lỗi rút gọn nếu thất bại — không chứa credential.</summary>
        public string? Error { get; set; }

        public int? DurationMs { get; set; }
        public DateTime CreatedTime { get; set; } = DateTime.Now;

        public PartnerEmailNotification? Notification { get; set; }
    }
}
