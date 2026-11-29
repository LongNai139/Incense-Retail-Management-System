using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Phân bổ một phần tiền của phiếu thu Confirmed vào một hóa đơn Confirmed.
    /// Bất biến sau khi ghi; sai sót đảo qua ReversedAt + bút toán Reversal.
    /// </summary>
    [Table("PartnerPaymentAllocations")]
    public class PartnerPaymentAllocation
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int PaymentId { get; set; }

        [Required]
        public int InvoiceId { get; set; }

        public decimal Amount { get; set; }

        public int ActorId { get; set; }
        public DateTime CreatedTime { get; set; } = DateTime.Now;

        /// <summary>Đã bị đảo — giải phóng lại tiền chưa phân bổ của phiếu thu.</summary>
        public DateTime? ReversedAt { get; set; }
        public int? ReversedBy { get; set; }
        [MaxLength(500)]
        public string? ReversalReason { get; set; }

        public PartnerPayment? Payment { get; set; }
        public PartnerInvoice? Invoice { get; set; }
    }
}
