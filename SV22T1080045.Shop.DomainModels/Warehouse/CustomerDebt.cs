using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    [Table("CustomerDebts")]
    public class CustomerDebt
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string? CustomerName { get; set; } // Customer name from join
        [NotMapped]
        public string? CustomerPhone { get; set; } // Customer phone from join (không phải cột CSDL)
        
        public int? OrderId { get; set; }
        public string? OrderCode { get; set; } // Store order code instead of reference
        public decimal OrderAmount { get; set; } // Store order amount separately
        
        public decimal DebtAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingAmount => DebtAmount - PaidAmount;
        
        public string? PaymentReference { get; set; }
        public DateTime DueDate { get; set; }
        public DateTime? PaidDate { get; set; }
        
        public string Status { get; set; } = CustomerDebtStatuses.Pending; // Pending, PartiallyPaid, Paid, Overdue
        public string? Notes { get; set; }
        
        public DateTime CreatedTime { get; set; }
        public DateTime? UpdatedTime { get; set; }
        
        public bool IsDeleted { get; set; }
        
        // Quá hạn là cờ riêng: còn dư nợ và đã qua hạn, kể cả khi đã trả một phần.
        public bool IsOverdue => RemainingAmount > 0 && DueDate.Date < DateTime.Today;

        /// <summary>Trạng thái hiệu lực hiển thị/lọc: quá hạn tính theo ngày, không theo Status lưu trữ.</summary>
        public string EffectiveStatus => IsOverdue ? CustomerDebtStatuses.Overdue : Status;

        // Navigation property for transactions
        public virtual ICollection<CustomerDebtTransaction> Transactions { get; set; } = new List<CustomerDebtTransaction>();
    }
}