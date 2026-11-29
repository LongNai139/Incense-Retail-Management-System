using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Yêu cầu hoàn tiền Partner — Phase 5 chỉ tạo ở trạng thái Pending,
    /// KHÔNG thực hiện chuyển tiền. Phase 6 triển khai refund execution.
    /// </summary>
    [Table("PartnerRefundRequests")]
    public class PartnerRefundRequest
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int PartnerReturnId { get; set; }

        [Required]
        public int PartnerId { get; set; }

        /// <summary>Số tiền đề nghị hoàn (= tổng CreditAmount các dòng Accepted).</summary>
        public decimal Amount { get; set; }

        /// <summary>PartnerRefundStatuses (Phase 6): Pending → Approved → Processing → Succeeded/Failed.</summary>
        [Required]
        public int Status { get; set; } = PartnerRefundStatuses.Pending;

        /// <summary>Ghi chú từ quyết định tài chính của return.</summary>
        [MaxLength(500)]
        public string? Reason { get; set; }

        /// <summary>Lý do khi Reject/Cancel/Failed.</summary>
        [MaxLength(500)]
        public string? StatusReason { get; set; }

        public int? ApprovedBy { get; set; }
        public DateTime? ApprovedAt { get; set; }

        public int CreatedBy { get; set; }
        public DateTime CreatedTime { get; set; } = DateTime.Now;
        public DateTime? UpdatedTime { get; set; }

        public PartnerReturn? PartnerReturn { get; set; }
        public Partner? Partner { get; set; }
        public List<PartnerRefundSource> Sources { get; set; } = new();
        public List<PartnerRefundExecution> Executions { get; set; } = new();
    }
}
