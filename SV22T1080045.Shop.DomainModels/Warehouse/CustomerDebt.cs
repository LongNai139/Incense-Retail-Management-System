using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    [Table("CustomerDebts")]
    public class CustomerDebt
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string? CustomerName { get; set; } // Tên khách hàng từ join
        [NotMapped]
        public string? CustomerPhone { get; set; } // SĐT khách hàng từ join (không phải cột CSDL)
        
        public int? OrderId { get; set; }
        public string? OrderCode { get; set; } // Lưu mã đơn hàng thay vì reference
        public decimal OrderAmount { get; set; } // Lưu riêng số tiền đơn hàng
        
        public decimal DebtAmount { get; set; }
        public decimal PaidAmount { get; set; }
        /// <summary>Phần nợ đã xóa sổ bằng WRITEOFF — không phải tiền đã thu.</summary>
        public decimal ClosedAmount { get; set; }
        public decimal RemainingAmount => DebtAmount - PaidAmount - ClosedAmount;
        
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

        // Thuộc tính điều hướng tới các giao dịch
        public virtual ICollection<CustomerDebtTransaction> Transactions { get; set; } = new List<CustomerDebtTransaction>();
    }
}