using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Bảng giá Partner — PartnerId NULL = giá sỉ mặc định; NOT NULL = override.
    /// Khoảng hiệu lực [EffectiveFrom, EffectiveTo) — EffectiveTo exclusive, NULL = hiện hành.
    /// Thiết kế: PARTNER_TECHNICAL_DESIGN.md §3.2.
    /// </summary>
    [Table("PartnerPrices")]
    public class PartnerPrice
    {
        [Key]
        public int Id { get; set; }

        public int ProductId { get; set; }

        /// <summary>NULL = giá sỉ mặc định cho mọi Partner</summary>
        public int? PartnerId { get; set; }

        public decimal UnitPrice { get; set; }

        /// <summary>EffectiveFrom bao gồm mốc này.</summary>
        public DateTime EffectiveFrom { get; set; }

        /// <summary>EffectiveTo không bao gồm mốc này; NULL = hiện hành.</summary>
        public DateTime? EffectiveTo { get; set; }

        public int CreatedBy { get; set; }
        public DateTime CreatedTime { get; set; } = DateTime.Now;
        public DateTime? UpdatedTime { get; set; }
        public bool IsDeleted { get; set; } = false;

        public Product? Product { get; set; }
        public Partner? Partner { get; set; }
    }
}
