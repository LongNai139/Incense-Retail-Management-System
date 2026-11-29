namespace SV22T1080045.Shop.Abstractions.Models
{
    /// <summary>
    /// Model tổng hợp công nợ theo khách hàng
    /// </summary>
    public class CustomerDebtSummaryModel
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public decimal OpeningBalance { get; set; } // Dư nợ đầu kỳ
        public decimal DebitAmount { get; set; } // Phát sinh tăng
        public decimal CreditAmount { get; set; } // Phát sinh giảm
        public decimal PaidAmount { get; set; } // Số đã thanh toán
        public decimal WriteOffAmount { get; set; } // Số đã xóa sổ (WRITEOFF — không phải tiền thu)
        public decimal ClosingBalance { get; set; } // Dư nợ cuối kỳ
        public decimal OverdueAmount { get; set; } // Nợ quá hạn
        public string Status { get; set; } = string.Empty; // Pending, PartiallyPaid, Paid, Overdue
    }

    /// <summary>
    /// Model báo cáo tuổi nợ
    /// </summary>
    public class CustomerDebtAgingModel
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public decimal CurrentBalance { get; set; } // Tổng nợ hiện tại
        public decimal NotDue { get; set; } // Chưa đến hạn
        public decimal Overdue1To30 { get; set; } // Quá hạn 1-30 ngày
        public decimal Overdue31To60 { get; set; } // Quá hạn 31-60 ngày
        public decimal OverdueOver60 { get; set; } // Quá hạn >60 ngày
    }

    /// <summary>
    /// Model tổng quan công nợ
    /// </summary>
    public class DebtOverviewModel
    {
        public int TotalCustomers { get; set; }
        public int CustomersWithDebt { get; set; }
        public decimal TotalDebt { get; set; }
        public decimal TotalPaid { get; set; }
        public decimal TotalWriteOff { get; set; }
        public decimal TotalOverdue { get; set; }
        public decimal TotalCurrentBalance { get; set; }
    }
}
