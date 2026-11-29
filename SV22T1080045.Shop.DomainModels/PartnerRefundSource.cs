using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Nguồn tiền reserve cho một refund request (Phase 6).
    /// Mỗi dòng trỏ tới một PartnerPayment (phiếu thu Confirmed) và số tiền
    /// được giữ cho refund này — truy xuất provenance từng đồng.
    /// Chỉ tồn tại khi request ở Approved/Processing/Succeeded;
    /// bị xóa khi reservation được giải phóng (Reject/Cancel/Failed).
    /// </summary>
    [Table("PartnerRefundSources")]
    public class PartnerRefundSource
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int RefundRequestId { get; set; }

        [Required]
        public int PaymentId { get; set; }

        /// <summary>Số tiền reserve từ phiếu thu này cho refund.</summary>
        public decimal Amount { get; set; }

        public DateTime CreatedTime { get; set; } = DateTime.Now;

        public PartnerRefundRequest? RefundRequest { get; set; }
        public PartnerPayment? Payment { get; set; }
    }
}
