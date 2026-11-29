namespace SV22T1080045.Shop.Abstractions.Contracts.Partners
{
    /// <summary>Dữ liệu nghiệp vụ đưa vào template email — snapshot tại thời điểm tạo.</summary>
    public sealed record PartnerEmailPayload(
        string EntityCode,
        decimal? Amount,
        DateTime EventDate,
        string StatusText,
        string? Note,
        string? DetailPath);

    /// <summary>Item danh sách notification cho Admin.</summary>
    public class PartnerEmailNotificationItem
    {
        public int Id { get; set; }
        public int? PartnerId { get; set; }
        public string? PartnerCode { get; set; }
        public string? PartnerName { get; set; }
        public string? RecipientEmail { get; set; }
        public string EventType { get; set; } = "";
        public string EventTypeLabel { get; set; } = "";
        public string EntityType { get; set; } = "";
        public int EntityId { get; set; }
        public string Subject { get; set; } = "";
        public int Status { get; set; }
        public int AttemptCount { get; set; }
        public int MaxAttempts { get; set; }
        public DateTime? NextAttemptAt { get; set; }
        public DateTime? LastAttemptAt { get; set; }
        public DateTime? SentAt { get; set; }
        public string? LastError { get; set; }
        public DateTime CreatedTime { get; set; }
    }

    /// <summary>Chi tiết notification + lịch sử gửi.</summary>
    public class PartnerEmailNotificationDetail
    {
        public PartnerEmailNotificationItem Item { get; set; } = new();
        public string IdempotencyKey { get; set; } = "";
        public string BodyHtml { get; set; } = "";
        public string BodyText { get; set; } = "";
        public List<PartnerEmailAttemptItem> Attempts { get; set; } = new();
    }

    public class PartnerEmailAttemptItem
    {
        public int AttemptNo { get; set; }
        public int Result { get; set; }
        public string? Error { get; set; }
        public DateTime CreatedTime { get; set; }
    }

    /// <summary>Kết quả tác vụ admin trên notification.</summary>
    public class PartnerEmailActionResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";

        public static PartnerEmailActionResult Ok(string msg) => new() { Success = true, Message = msg };
        public static PartnerEmailActionResult Fail(string msg) => new() { Success = false, Message = msg };
    }
}
