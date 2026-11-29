using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>Dòng chi tiết hóa đơn đối tác — snapshot từ OrderDetail + tên sản phẩm.</summary>
    [Table("PartnerInvoiceDetails")]
    public class PartnerInvoiceDetail
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int InvoiceId { get; set; }

        public int ProductId { get; set; }

        [Required, MaxLength(200)]
        public string ProductName { get; set; } = "";

        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }

        [ForeignKey("InvoiceId")]
        public virtual PartnerInvoice? Invoice { get; set; }
    }
}
