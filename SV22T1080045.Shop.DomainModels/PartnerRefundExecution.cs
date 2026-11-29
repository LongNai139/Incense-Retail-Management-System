using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Bản ghi execution hoàn tiền Partner (Phase 6) — append-only.
    /// Mỗi lần ghi nhận kết quả chuyển tiền thực tế (thành công/thất bại)
    /// hoặc đảo khoản hoàn đều là một dòng riêng, có reference và actor.
    /// </summary>
    [Table("PartnerRefundExecutions")]
    public class PartnerRefundExecution
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int RefundRequestId { get; set; }

        /// <summary>PartnerRefundExecutionTypes: Success=1, Failure=2, Reversal=3.</summary>
        [Required]
        public int ExecutionType { get; set; }

        /// <summary>Số tiền của lần execution này (Success/Reversal = Amount request).</summary>
        public decimal Amount { get; set; }

        /// <summary>Mã giao dịch ngân hàng/tham chiếu chuyển tiền thực tế.</summary>
        [MaxLength(100)]
        public string? ReferenceNo { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }

        public int ActorId { get; set; }
        public DateTime CreatedTime { get; set; } = DateTime.Now;

        public PartnerRefundRequest? RefundRequest { get; set; }
    }
}
