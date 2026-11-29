namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Trạng thái phân bổ phiếu thu vào khoản nợ
    /// </summary>
    public static class CustomerReceiptAllocationStatuses
    {
        public const string Active = "Active";
        public const string Reversed = "Reversed";
    }

    /// <summary>
    /// Quan hệ giữa phiếu thu và khoản nợ được thanh toán.
    /// AllocationKey = "{requestKey}|A|{seq}" — duy nhất, chống ghi trùng.
    /// Mỗi allocation Active tương ứng một giao dịch CREDIT trong
    /// CustomerDebtTransactions với Reference = "ALLOC-{Id}".
    /// </summary>
    public class CustomerReceiptAllocation
    {
        public int Id { get; set; }
        public int ReceiptId { get; set; }
        public int CustomerDebtId { get; set; }

        public decimal Amount { get; set; }

        /// <summary>"{requestKey}|A|{seq}" — duy nhất</summary>
        public string AllocationKey { get; set; } = string.Empty;

        /// <summary>Link tới CustomerDebtTransactions (CREDIT) đã ghi</summary>
        public int? DebtTransactionId { get; set; }

        /// <summary>Active, Reversed (đảo ở G2.3)</summary>
        public string Status { get; set; } = CustomerReceiptAllocationStatuses.Active;

        public int CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReversedAt { get; set; }
        public int? ReversedBy { get; set; }
        public string? ReversalReference { get; set; }

        // Thuộc tính điều hướng
        public virtual CustomerPaymentReceipt Receipt { get; set; } = null!;
        public virtual CustomerDebt CustomerDebt { get; set; } = null!;
        public virtual CustomerDebtTransaction? DebtTransaction { get; set; }
    }
}
