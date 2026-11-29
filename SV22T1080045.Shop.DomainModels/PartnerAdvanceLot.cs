using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Lot ứng trước — mỗi lần MoveToAdvance tạo một lot với nguồn phiếu thu riêng.
    /// Số dư khả dụng = SUM(PartnerAdvanceTransactions.Amount) của lot (append-only).
    /// </summary>
    [Table("PartnerAdvanceLots")]
    public class PartnerAdvanceLot
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int PartnerId { get; set; }

        /// <summary>PartnerCreditSources: Advance=1 | ReturnCredit=2.</summary>
        [Required]
        public int SourceType { get; set; } = PartnerCreditSources.Advance;

        /// <summary>ID chứng từ nguồn: PartnerPaymentId (Advance) hoặc PartnerReturnId (ReturnCredit).</summary>
        public int? SourceId { get; set; }

        /// <summary>Phiếu thu nguồn đã Confirmed — chỉ có khi SourceType=Advance.</summary>
        public int? PaymentId { get; set; }

        public decimal OriginalAmount { get; set; }

        public int CreatedBy { get; set; }
        public DateTime CreatedTime { get; set; } = DateTime.Now;

        /// <summary>Credit của lot đã bị đảo (chỉ khi lot chưa dùng đồng nào).</summary>
        public DateTime? ReversedAt { get; set; }
        public int? ReversedBy { get; set; }
        [MaxLength(500)]
        public string? ReversalReason { get; set; }

        public Partner? Partner { get; set; }
        public PartnerPayment? Payment { get; set; }
    }
}
