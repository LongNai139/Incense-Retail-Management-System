namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Mã loại biến động sổ công nợ lưu trong CustomerDebtTransactions.TransactionType.
    /// DEBIT = tăng nợ, CREDIT = giảm nợ.
    /// </summary>
    public static class CustomerDebtTransactionTypes
    {
        public const string Debit = "DEBIT";
        public const string Credit = "CREDIT";

        /// <summary>Xóa sổ nợ còn lại (không phải thanh toán) — chỉ giảm ClosedAmount.</summary>
        public const string WriteOff = "WRITEOFF";
    }

    /// <summary>
    /// Mã trạng thái công nợ lưu trong CustomerDebts.Status.
    /// "Overdue" chỉ là trạng thái hiệu lực tính toán (CustomerDebt.EffectiveStatus),
    /// không phải giá trị lưu trong cột Status.
    /// </summary>
    public static class CustomerDebtStatuses
    {
        public const string Pending = "Pending";
        public const string PartiallyPaid = "PartiallyPaid";
        public const string Paid = "Paid";
        public const string Overdue = "Overdue";

        /// <summary>Nợ đã xóa sổ toàn bộ qua WRITEOFF (đơn hủy) — không mở lại được.</summary>
        public const string Cancelled = "Cancelled";
    }

    /// <summary>
    /// Mã trạng thái phiếu thu COD lưu trong CODReceipts.Status.
    /// </summary>
    public static class CODReceiptStatuses
    {
        public const string Pending = "Pending";
        public const string Verified = "Verified";
        public const string Rejected = "Rejected";
        public const string Voided = "Voided";
    }

    /// <summary>
    /// Mã loại và trạng thái ngoại lệ công nợ lưu trong DebtExceptions.
    /// </summary>
    public static class DebtExceptionTypes
    {
        public const string FinalAmountZero = "FINAL_AMOUNT_ZERO";
        public const string FinalAmountNegative = "FINAL_AMOUNT_NEGATIVE";
        public const string PaymentDataInvalid = "PAYMENT_DATA_INVALID";
        public const string ReconciliationMismatch = "RECONCILIATION_MISMATCH";
    }

    public static class DebtExceptionStatuses
    {
        public const string Pending = "Pending";
        public const string Reviewed = "Reviewed";
        public const string Resolved = "Resolved";
    }
}
