using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Dòng hàng trả — tách biệt Requested / Received / Accepted / Rejected.
    /// UnitPrice snapshot từ OrderDetail.UnitPrice tại thời điểm tạo return.
    /// CreditAmount = AcceptedQuantity × UnitPrice (chốt khi Accept).
    /// </summary>
    [Table("PartnerReturnLines")]
    public class PartnerReturnLine
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int PartnerReturnId { get; set; }

        /// <summary>OrderDetail gốc — dùng cho cumulative quantity check.</summary>
        [Required]
        public int OrderDetailId { get; set; }

        [Required]
        public int ProductId { get; set; }

        public int RequestedQuantity { get; set; }
        public int? ReceivedQuantity { get; set; }
        public int? AcceptedQuantity { get; set; }
        public int? RejectedQuantity { get; set; }

        /// <summary>Giá bán snapshot tại thời điểm đặt hàng.</summary>
        public decimal UnitPrice { get; set; }

        /// <summary>Giá trị được chấp nhận = AcceptedQuantity × UnitPrice.</summary>
        public decimal? CreditAmount { get; set; }

        public PartnerReturn? PartnerReturn { get; set; }
        public OrderDetail? OrderDetail { get; set; }
        public Product? Product { get; set; }
    }
}
