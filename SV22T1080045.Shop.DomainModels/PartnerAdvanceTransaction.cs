using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Sổ ứng trước append-only: Credit (+) khi MoveToAdvance, Debit (−) khi
    /// UseAdvance vào hóa đơn, Reversal (±) khi đảo giao dịch gốc.
    /// Amount có dấu; số dư lot = SUM(Amount) theo LotId.
    /// </summary>
    [Table("PartnerAdvanceTransactions")]
    public class PartnerAdvanceTransaction
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int LotId { get; set; }

        [Required]
        public int PartnerId { get; set; }

        /// <summary>PartnerAdvanceTxnTypes: Credit | Debit | Reversal</summary>
        [Required]
        public int TxnType { get; set; }

        /// <summary>Có dấu: Credit +, Debit −, Reversal bù dấu giao dịch gốc.</summary>
        public decimal Amount { get; set; }

        /// <summary>PartnerCreditSources — snapshot nguồn của lot tại thời điểm phát sinh.</summary>
        [Required]
        public int SourceType { get; set; } = PartnerCreditSources.Advance;

        /// <summary>Hóa đơn nhận tiền khi Debit/Reversal của Debit.</summary>
        public int? InvoiceId { get; set; }

        /// <summary>Với Reversal: Id giao dịch gốc bị đảo.</summary>
        public int? RelatedTxnId { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }

        public int ActorId { get; set; }
        public DateTime CreatedTime { get; set; } = DateTime.Now;

        public PartnerAdvanceLot? Lot { get; set; }
        public Partner? Partner { get; set; }
    }
}
