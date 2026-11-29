using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Sổ cái công nợ đối tác — append-only, mỗi dòng một bút toán có dấu.
    /// Số dư = SUM(Amount) theo PartnerId; không ghi đè, không xóa.
    /// Reversal tham chiếu bút toán gốc qua RelatedEntryId.
    /// </summary>
    [Table("PartnerDebtEntries")]
    public class PartnerDebtEntry
    {
        [Key]
        public long Id { get; set; }

        [Required]
        public int PartnerId { get; set; }

        /// <summary>PartnerDebtEntryTypes: Invoice | Payment | Adjustment | Reversal</summary>
        [Required]
        public int EntryType { get; set; }

        /// <summary>Có dấu: + tăng nợ, − giảm nợ.</summary>
        public decimal Amount { get; set; }

        /// <summary>"Invoice" | "Payment" | "Adjustment" — loại chứng từ nguồn.</summary>
        [Required, MaxLength(20)]
        public string ReferenceType { get; set; } = "";

        /// <summary>Id chứng từ nguồn (PartnerInvoice.Id / PartnerPayment.Id / chính entry điều chỉnh).</summary>
        public long ReferenceId { get; set; }

        /// <summary>Bắt buộc với Adjustment/Reversal.</summary>
        [MaxLength(500)]
        public string? Reason { get; set; }

        /// <summary>Nhân viên thực hiện (FK→Customers).</summary>
        public int ActorId { get; set; }

        /// <summary>Với Reversal: Id bút toán gốc bị đảo.</summary>
        public long? RelatedEntryId { get; set; }

        /// <summary>Khóa idempotency — duy nhất.</summary>
        [MaxLength(100)]
        public string? IdempotencyKey { get; set; }

        public DateTime CreatedTime { get; set; } = DateTime.Now;

        public Partner? Partner { get; set; }
    }
}
