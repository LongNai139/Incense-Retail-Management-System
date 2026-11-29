namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Loại biến động sổ tín dụng khách hàng (CustomerCreditTransactions.TransactionType).
    /// Amount luôn dương; chiều biến động suy ra từ loại, TRỪ CreditAdjusted
    /// (Amount mang dấu: + tăng, − giảm — dùng cho điều chỉnh đối soát có chứng cứ).
    /// </summary>
    public static class CustomerCreditTransactionTypes
    {
        /// <summary>Tiền chưa phân bổ của phiếu thu ghi nhận vào tín dụng</summary>
        public const string CreditReceived = "CreditReceived";

        /// <summary>Dùng tín dụng thanh toán công nợ</summary>
        public const string CreditUsed = "CreditUsed";

        /// <summary>Hoàn tín dụng khi đảo phiếu thu (G2.3)</summary>
        public const string CreditRestored = "CreditRestored";

        /// <summary>Điều chỉnh có chứng cứ (đối soát), không dùng cho nghiệp vụ thường</summary>
        public const string CreditAdjusted = "CreditAdjusted";
    }

    /// <summary>
    /// Giao dịch sổ tín dụng khách hàng — nguồn authoritative của số dư ứng trước.
    /// Reference duy nhất (index có lọc): CreditReceived = "RCPT-{receiptId}",
    /// CreditUsed = AllocationKey "{requestKey}|P|{debtId}|{seq}".
    /// </summary>
    public class CustomerCreditTransaction
    {
        public int Id { get; set; }

        public int CustomerCreditAccountId { get; set; }
        public int CustomerId { get; set; }

        public string TransactionType { get; set; } = string.Empty;

        /// <summary>Số tiền biến động (dương; CreditAdjusted mang dấu +/−)</summary>
        public decimal Amount { get; set; }

        /// <summary>Số dư account sau giao dịch</summary>
        public decimal BalanceAfter { get; set; }

        /// <summary>Tham chiếu duy nhất của giao dịch</summary>
        public string? Reference { get; set; }

        public string? Description { get; set; }

        /// <summary>Khoản nợ được thanh toán (CreditUsed/CreditRestored)</summary>
        public int? CustomerDebtId { get; set; }

        /// <summary>Link ngược tới CustomerDebtTransactions.CREDIT tương ứng</summary>
        public int? DebtTransactionId { get; set; }

        /// <summary>CreditRestored → CreditUsed gốc được hoàn (per-lot, chống restore trùng)</summary>
        public int? SourceCreditTransactionId { get; set; }

        /// <summary>Phiếu thu nguồn tiền (CreditReceived)</summary>
        public int? ReceiptId { get; set; }

        /// <summary>"{requestKey}|P|{debtId}|{seq}" — duy nhất cho CreditUsed</summary>
        public string? AllocationKey { get; set; }

        public DateTime TransactionDate { get; set; }
        public int? CreatedBy { get; set; }
        public DateTime CreatedTime { get; set; }
        public bool IsDeleted { get; set; }
    }
}
