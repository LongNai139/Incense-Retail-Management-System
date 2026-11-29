using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Hồ sơ đối tác (Partner) — thực thể độc lập, KHÔNG phải Customer.
    /// Thiết kế: PARTNER_TECHNICAL_DESIGN.md §3.1.
    /// </summary>
    [Table("Partners")]
    public class Partner
    {
        [Key]
        public int Id { get; set; }

        /// <summary>Mã đối tác duy nhất, vd PP0001</summary>
        [Required, MaxLength(20)]
        public string PartnerCode { get; set; } = "";

        [Required, MaxLength(200)]
        public string CompanyName { get; set; } = "";

        /// <summary>Mã số thuế — duy nhất khi có giá trị</summary>
        [MaxLength(20)]
        public string? TaxCode { get; set; }

        [MaxLength(100)]
        public string? ContactName { get; set; }

        [MaxLength(20)]
        public string? Phone { get; set; }

        [MaxLength(200)]
        public string? Email { get; set; }

        /// <summary>Gate duy nhất cho gửi email (BRD §10.1.4)</summary>
        public bool EmailVerified { get; set; } = false;

        public DateTime? EmailVerifiedAt { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        /// <summary>Active | Suspended | Closed</summary>
        [Required, MaxLength(20)]
        public string Status { get; set; } = "Active";

        /// <summary>Hạn mức công nợ; NULL = không giới hạn (D2 — BUSINESS DECISION REQUIRED)</summary>
        public decimal? CreditLimit { get; set; }

        /// <summary>Số ngày thanh toán; NULL = dùng mặc định công ty (D1 — BUSINESS DECISION REQUIRED)</summary>
        public int? PaymentTermDays { get; set; }

        /// <summary>Prepaid | Cod | Postpaid — có thể override per-order</summary>
        [Required, MaxLength(20)]
        public string DefaultPaymentArrangement { get; set; } = "Postpaid";

        [MaxLength(1000)]
        public string? Notes { get; set; }

        public int CreatedBy { get; set; }
        public DateTime CreatedTime { get; set; } = DateTime.Now;
        public DateTime? UpdatedTime { get; set; }
        public bool IsDeleted { get; set; } = false;
    }
}
