using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.Tests.Warehouse
{
    public class CustomerDebtMathTests
    {
        private static CustomerDebt Debt(int id, decimal debtAmount, decimal paidAmount, DateTime dueDate) => new()
        {
            Id = id,
            DebtAmount = debtAmount,
            PaidAmount = paidAmount,
            DueDate = dueDate
        };

        private static CustomerDebtTransaction Tx(int debtId, string type, decimal amount) => new()
        {
            CustomerDebtId = debtId,
            TransactionType = type,
            Amount = amount
        };

        [Fact]
        public void BalanceOf_DebitMinusCredit()
        {
            var txs = new[]
            {
                Tx(1, "DEBIT", 1_000_000m),
                Tx(1, "CREDIT", 800_000m)
            };

            Assert.Equal(200_000m, CustomerDebtMath.BalanceOf(txs));
        }

        [Fact]
        public void OverdueTotal_PartiallyPaid_OnlyRemainingCounts()
        {
            // Nợ 1.000.000 đã trả 800.000, quá hạn → overdue = 200.000 (không phải 1.000.000)
            var debts = new[]
            {
                Debt(1, 1_000_000m, 800_000m, DateTime.Today.AddDays(-5))
            };
            var txByDebt = new Dictionary<int, List<CustomerDebtTransaction>>
            {
                [1] = new List<CustomerDebtTransaction>
                {
                    Tx(1, "DEBIT", 1_000_000m),
                    Tx(1, "CREDIT", 800_000m)
                }
            };

            var total = CustomerDebtMath.OverdueTotal(debts, txByDebt, DateTime.Now);

            Assert.Equal(200_000m, total);
        }

        [Fact]
        public void OverdueTotal_NotYetDue_NotCounted()
        {
            var debts = new[]
            {
                Debt(1, 1_000_000m, 0m, DateTime.Today.AddDays(10))
            };
            var txByDebt = new Dictionary<int, List<CustomerDebtTransaction>>
            {
                [1] = new List<CustomerDebtTransaction> { Tx(1, "DEBIT", 1_000_000m) }
            };

            Assert.Equal(0m, CustomerDebtMath.OverdueTotal(debts, txByDebt, DateTime.Now));
        }

        [Fact]
        public void OverdueTotal_FullyPaidOverdue_Zero()
        {
            var debts = new[]
            {
                Debt(1, 1_000_000m, 1_000_000m, DateTime.Today.AddDays(-5))
            };
            var txByDebt = new Dictionary<int, List<CustomerDebtTransaction>>
            {
                [1] = new List<CustomerDebtTransaction>
                {
                    Tx(1, "DEBIT", 1_000_000m),
                    Tx(1, "CREDIT", 1_000_000m)
                }
            };

            Assert.Equal(0m, CustomerDebtMath.OverdueTotal(debts, txByDebt, DateTime.Now));
        }
    }
}
