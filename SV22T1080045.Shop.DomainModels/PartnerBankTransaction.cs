using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Giao dịch trên sao kê ngân hàng đã import — Phase 7.
    /// Dữ liệu gốc từ ngân hàng là bất biến; mọi thay đổi ghép/xác nhận
    /// đi qua status + trường Match/Confirm + PartnerAuditLog.
    /// </summary>
    [Table("PartnerBankTransactions")]
    public class PartnerBankTransaction : _BaseEntity
    {
        [Required]
        public int ImportBatchId { get; set; }

        /// <summary>Tài khoản ngân hàng nhận — cùng PartnerPayments dùng khóa chống trùng.</summary>
        [Required, MaxLength(100)]
        public string AccountIdentifier { get; set; } = "";

        /// <summary>Mã giao dịch do ngân hàng cấp (có thể null với sao kê cũ).</summary>
        [MaxLength(100)]
        public string? BankReference { get; set; }

        public DateTime TransactionDate { get; set; }

        /// <summary>Số tiền tuyệt đối; hướng tiền xem Direction.</summary>
        public decimal Amount { get; set; }

        /// <summary>PartnerBankTxnDirections: Credit | Debit.</summary>
        [Required]
        public int Direction { get; set; } = PartnerBankTxnDirections.Credit;

        /// <summary>Nội dung chuyển khoản nguyên bản.</summary>
        [MaxLength(1000)]
        public string? Description { get; set; }

        /// <summary>Thông tin đối tác chuyển tiền nếu sao kê có.</summary>
        [MaxLength(500)]
        public string? Counterparty { get; set; }

        /// <summary>SHA256(account|ref|date|amount|desc) — khóa chống import trùng.</summary>
        [Required, MaxLength(64)]
        public string Fingerprint { get; set; } = "";

        /// <summary>PartnerBankTxnStatuses.</summary>
        [Required]
        public int Status { get; set; } = PartnerBankTxnStatuses.Imported;

        // ---------- Gợi ý tự động (không ràng buộc nghiệp vụ) ----------
        public int? SuggestedPartnerId { get; set; }
        public int? SuggestedPaymentId { get; set; }
        [MaxLength(30)]
        public string? MatchMethod { get; set; }
        [MaxLength(500)]
        public string? MatchReason { get; set; }

        // ---------- Ghép/xác nhận thủ công ----------
        public int? PartnerId { get; set; }
        public int? PartnerPaymentId { get; set; }
        public int? MatchedBy { get; set; }
        public DateTime? MatchedAt { get; set; }
        public int? ConfirmedBy { get; set; }
        public DateTime? ConfirmedAt { get; set; }

        /// <summary>Lý do khi Rejected/Invalid.</summary>
        [MaxLength(500)]
        public string? RejectionReason { get; set; }

        public DateTime? UpdatedTime { get; set; }

        [ForeignKey(nameof(ImportBatchId))]
        public PartnerBankImportBatch? ImportBatch { get; set; }
        [ForeignKey(nameof(PartnerId))]
        public Partner? Partner { get; set; }
        [ForeignKey(nameof(PartnerPaymentId))]
        public PartnerPayment? PartnerPayment { get; set; }
    }
}
