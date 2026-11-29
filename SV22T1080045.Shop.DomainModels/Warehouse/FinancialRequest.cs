namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Nhật ký request tài chính — idempotency ở cấp request.
    /// Cùng RequestKey + cùng RequestFingerprint → trả lại kết quả cũ.
    /// Cùng RequestKey + khác fingerprint → từ chối.
    /// </summary>
    public class FinancialRequest
    {
        public int Id { get; set; }

        /// <summary>Định danh request do client sinh, duy nhất</summary>
        public string RequestKey { get; set; } = string.Empty;

        /// <summary>CreateReceipt, ApplyPrepayment, ProcessDebtPayment, ...</summary>
        public string RequestType { get; set; } = string.Empty;

        /// <summary>SHA256 hex của payload nghiệp vụ đã chuẩn hóa (64 ký tự)</summary>
        public string RequestFingerprint { get; set; } = string.Empty;

        /// <summary>Id thực thể kết quả (vd CustomerPaymentReceipts.Id); null nếu chưa gán</summary>
        public int? ResultEntityId { get; set; }

        /// <summary>Trạng thái: Processing, Completed</summary>
        public string Status { get; set; } = "Processing";

        public int? CustomerId { get; set; }

        /// <summary>Đối tác cho request tài chính Partner (Phase 4) — null với Customer.</summary>
        public int? PartnerId { get; set; }

        public int? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
    }
}
