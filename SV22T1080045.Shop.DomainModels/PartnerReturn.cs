using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Yêu cầu trả hàng Partner — Draft → Submitted → Approved|Rejected,
    /// sau Approved: Received → Accepted → FinancialResolved.
    /// Một order có thể có nhiều return; số lượng chốt theo dòng ở PartnerReturnLines.
    /// </summary>
    [Table("PartnerReturns")]
    public class PartnerReturn : _BaseEntity
    {
        /// <summary>Mã chứng từ duy nhất TRA-000123 — gán sau khi có Id.</summary>
        [Required, MaxLength(30)]
        public string ReturnCode { get; set; } = "";

        [Required]
        public int PartnerId { get; set; }

        /// <summary>Đơn Partner gốc (bắt buộc, đã Completed + Delivered).</summary>
        [Required]
        public int OrderId { get; set; }

        /// <summary>Hóa đơn Confirmed liên quan nếu có (truy vết, không bắt buộc).</summary>
        public int? PartnerInvoiceId { get; set; }

        /// <summary>PartnerReturnStatuses.</summary>
        [Required]
        public int Status { get; set; } = PartnerReturnStatuses.Draft;

        [Required, MaxLength(500)]
        public string Reason { get; set; } = "";

        // Nhận hàng thực tế
        public int? ReceivedBy { get; set; }
        public DateTime? ReceivedAt { get; set; }

        // Quyết định tài chính
        /// <summary>PartnerReturnFinanceDecisions: None | OffsetDebt | ReturnCredit | Refund.</summary>
        public int FinanceDecision { get; set; } = PartnerReturnFinanceDecisions.None;
        public int? FinanceDecidedBy { get; set; }
        public DateTime? FinanceDecidedAt { get; set; }
        [MaxLength(500)]
        public string? FinanceNote { get; set; }

        public int CreatedBy { get; set; }
        public DateTime? UpdatedTime { get; set; }

        public Partner? Partner { get; set; }
        public Order? Order { get; set; }
        public PartnerInvoice? PartnerInvoice { get; set; }
        public List<PartnerReturnLine> Lines { get; set; } = new();
    }
}
