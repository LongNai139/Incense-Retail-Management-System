using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Hóa đơn đối tác — lập từ Partner Order đã giao đủ (Status = Completed).
    /// Snapshot giá/số lượng/thành tiền từ OrderDetails tại thời điểm lập.
    /// Draft → Confirmed (phát sinh công nợ) | Cancelled (chỉ từ Draft).
    /// Thiết kế: PARTNER_TECHNICAL_DESIGN.md — Phase 3.
    /// </summary>
    [Table("PartnerInvoices")]
    public class PartnerInvoice : _BaseEntity
    {
        /// <summary>Mã chứng từ duy nhất, dạng PINV-000123 — gán sau khi có Id.</summary>
        [Required, MaxLength(30)]
        public string InvoiceCode { get; set; } = "";

        [Required]
        public int PartnerId { get; set; }

        /// <summary>Đơn đối tác nguồn — UNIQUE: một đơn chỉ một hóa đơn còn hiệu lực.</summary>
        [Required]
        public int OrderId { get; set; }

        /// <summary>PartnerInvoiceStatuses: Draft | Confirmed | Cancelled</summary>
        [Required]
        public int Status { get; set; } = PartnerInvoiceStatuses.Draft;

        public DateTime InvoiceDate { get; set; } = DateTime.Now;
        public DateTime? ConfirmedAt { get; set; }
        public int? ConfirmedBy { get; set; }
        public DateTime? CancelledAt { get; set; }
        public int? CancelledBy { get; set; }

        /// <summary>Tổng tiền snapshot từ đơn (đã gồm mọi dòng).</summary>
        public decimal TotalAmount { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }

        /// <summary>Khóa idempotency khi tạo — duy nhất.</summary>
        [MaxLength(100)]
        public string? IdempotencyKey { get; set; }

        public int CreatedBy { get; set; }
        public DateTime? UpdatedTime { get; set; }

        public Partner? Partner { get; set; }
        public Order? Order { get; set; }
        public List<PartnerInvoiceDetail> Details { get; set; } = new();
    }
}
