namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Các phép tính thuần trên sổ cái công nợ — tách ra để unit test được
    /// mà không cần DbContext.
    /// </summary>
    public static class CustomerDebtMath
    {
        /// <summary>Số dư của một khoản nợ tại thời điểm hiện tại = Σ DEBIT − Σ CREDIT.</summary>
        public static decimal BalanceOf(IEnumerable<CustomerDebtTransaction> transactions)
            => transactions.Sum(t => t.TransactionType == CustomerDebtTransactionTypes.Debit ? t.Amount : -t.Amount);

        /// <summary>
        /// Tổng số dư còn lại của các khoản nợ đã quá hạn (Today &gt; DueDate).
        /// Dùng số dư ledger — KHÔNG phải DebtAmount gốc — để khoản đã trả một phần
        /// chỉ tính phần còn thiếu.
        /// </summary>
        public static decimal OverdueTotal(
            IEnumerable<CustomerDebt> debts,
            IReadOnlyDictionary<int, List<CustomerDebtTransaction>> transactionsByDebt,
            DateTime today)
        {
            var overdueIds = debts
                .Where(d => today > d.DueDate)
                .Select(d => d.Id)
                .ToHashSet();

            return transactionsByDebt
                .Where(kv => overdueIds.Contains(kv.Key))
                .Sum(kv => BalanceOf(kv.Value));
        }
    }
}
