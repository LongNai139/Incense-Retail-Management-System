using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Nhật ký hành động quản trị trên đơn hàng (đặc biệt đơn legacy ngoài
    /// cửa sổ xử lý thông thường). Mỗi hành động consequential phải ghi 1 dòng.
    /// </summary>
    [Table("OrderActionLogs")]
    public class OrderActionLog
    {
        [Key]
        public int Id { get; set; }

        public int OrderId { get; set; }

        /// <summary>Loại hành động: StatusChange, Cancel, FlagReview, ...</summary>
        [MaxLength(40)]
        public string Action { get; set; } = "";

        public int? PreviousStatus { get; set; }
        public int? NewStatus { get; set; }

        /// <summary>Nhân viên/quản trị thực hiện (Customer.Id).</summary>
        public int? OperatorId { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }

        /// <summary>Thông tin đối soát bổ sung (payment/COD/debt/inventory snapshot).</summary>
        [MaxLength(1000)]
        public string? Details { get; set; }

        public DateTime CreatedTime { get; set; } = DateTime.Now;

        [ForeignKey("OrderId")]
        public virtual Order? Order { get; set; }
    }
}
