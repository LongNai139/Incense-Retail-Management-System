using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Nhật ký thao tác Partner — append-only, ghi mọi mutation quan trọng.
    /// Thiết kế: PARTNER_TECHNICAL_DESIGN.md §3.11.
    /// </summary>
    [Table("PartnerAuditLogs")]
    public class PartnerAuditLog
    {
        [Key]
        public long Id { get; set; }

        public int? PartnerId { get; set; }

        /// <summary>Nhân viên thực hiện (FK→Customers)</summary>
        public int ActorId { get; set; }

        /// <summary>ví dụ 'Partner.Create','Partner.Update','Partner.Price.Update'</summary>
        [Required, MaxLength(50)]
        public string Action { get; set; } = "";

        [Required, MaxLength(50)]
        public string EntityType { get; set; } = "";

        public int EntityId { get; set; }

        /// <summary>JSON snapshot trước thay đổi</summary>
        public string? BeforeData { get; set; }

        /// <summary>JSON snapshot sau thay đổi</summary>
        public string? AfterData { get; set; }

        /// <summary>Bắt buộc cho adjust/override/reversal/resend</summary>
        [MaxLength(500)]
        public string? Reason { get; set; }

        /// <summary>Success | Failed</summary>
        [Required, MaxLength(20)]
        public string Result { get; set; } = "Success";

        public DateTime CreatedTime { get; set; } = DateTime.Now;
    }
}
