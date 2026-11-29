namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Tài khoản tín dụng khách hàng — số dư tiền khách đã nộp nhưng chưa
    /// phân bổ vào công nợ (ứng trước). Balance chỉ là cache tổng hợp;
    /// nguồn authoritative là CustomerCreditTransactions.
    /// </summary>
    public class CustomerCreditAccount
    {
        public int Id { get; set; }

        /// <summary>Khách hàng sở hữu — duy nhất, một account / khách</summary>
        public int CustomerId { get; set; }

        /// <summary>Số dư hiện tại (cache — phải khớp Σ ledger)</summary>
        public decimal Balance { get; set; }

        public int CreatedBy { get; set; }
        public DateTime CreatedTime { get; set; }
        public DateTime? UpdatedTime { get; set; }
        public bool IsDeleted { get; set; }
    }
}
