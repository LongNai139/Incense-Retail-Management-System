namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Outbox email thông báo Partner — Phase 8.
    /// Ghi cùng transaction với nghiệp vụ phát sinh sự kiện; worker gửi bất đồng bộ.
    /// </summary>
    public class PartnerEmailNotification : _BaseEntity
    {
        /// <summary>Partner nhận email — null nếu không xác định được.</summary>
        public int? PartnerId { get; set; }

        /// <summary>Email người nhận snapshot tại thời điểm tạo — không đổi khi Partner đổi email.</summary>
        public string? RecipientEmail { get; set; }

        /// <summary>Loại sự kiện (xem PartnerEmailEventTypes).</summary>
        public string EventType { get; set; } = "";

        /// <summary>Loại thực thể nghiệp vụ: PartnerInvoice/PartnerPayment/PartnerReturn/PartnerRefundRequest/PartnerBankTransaction.</summary>
        public string EntityType { get; set; } = "";

        public int EntityId { get; set; }

        /// <summary>Khóa chống trùng: EventType:EntityType:EntityId:Seq — duy nhất.</summary>
        public string IdempotencyKey { get; set; } = "";

        public string Subject { get; set; } = "";

        /// <summary>Body HTML đã render snapshot tại thời điểm tạo.</summary>
        public string BodyHtml { get; set; } = "";

        /// <summary>Nội dung plain-text (bản dự phòng khi không dùng được HTML).</summary>
        public string BodyText { get; set; } = "";

        /// <summary>Trạng thái (xem PartnerEmailStatuses).</summary>
        public int Status { get; set; } = PartnerEmailStatuses.Pending;

        public int AttemptCount { get; set; }
        public int MaxAttempts { get; set; } = 5;

        /// <summary>Lần gửi tự động tiếp theo (RetryScheduled).</summary>
        public DateTime? NextAttemptAt { get; set; }
        public DateTime? LastAttemptAt { get; set; }
        public DateTime? SentAt { get; set; }

        /// <summary>Lỗi gần nhất (rút gọn, không chứa credential).</summary>
        public string? LastError { get; set; }

        public DateTime? UpdatedTime { get; set; }

        public Partner? Partner { get; set; }
        public List<PartnerEmailNotificationAttempt> Attempts { get; set; } = new();
    }
}
