using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;
using SV22T1080045.Shop.DataLayers;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    public class CustomerDebtReportDAL : ICustomerDebtReportDAL
    {
        private readonly ShopDbContext _context;

        public CustomerDebtReportDAL(ShopDbContext context)
        {
            _context = context;
        }

        public List<CustomerDebtSummaryModel> GetDebtSummary(DateTime? startDate, DateTime? endDate, int? customerId = null, string? status = null)
        {
            var query = _context.CustomerDebts
                .AsNoTracking()
                .Where(d => !d.IsDeleted);

            if (customerId.HasValue)
                query = query.Where(d => d.CustomerId == customerId.Value);

            if (startDate.HasValue)
                query = query.Where(d => d.CreatedTime >= startDate.Value);

            // endDate là ngày kết thúc BAO GỒM — quy về đầu ngày hôm sau (exclusive)
            if (endDate.HasValue)
                query = query.Where(d => d.CreatedTime < endDate.Value.Date.AddDays(1));

            var debts = query.ToList();

            var customerIds = debts.Select(d => d.CustomerId).Distinct().ToList();
            var customers = _context.Customers
                .AsNoTracking()
                .Where(c => customerIds.Contains(c.Id))
                .ToDictionary(c => c.Id);

            var periodStart = startDate ?? DateTime.MinValue;
            var periodEndExclusive = endDate.HasValue ? endDate.Value.Date.AddDays(1) : DateTime.MaxValue;

            var result = debts.GroupBy(d => d.CustomerId).Select(group =>
            {
                var debtIds = group.Select(d => d.Id).ToList();
                var transactions = _context.CustomerDebtTransactions
                    .AsNoTracking()
                    .Where(t => debtIds.Contains(t.CustomerDebtId) && !t.IsDeleted)
                    .ToList();

                var openingBalance = transactions
                    .Where(t => t.TransactionDate < periodStart)
                    .Sum(t => t.TransactionType == CustomerDebtTransactionTypes.Debit ? t.Amount : -t.Amount);

                var debitAmount = transactions
                    .Where(t => t.TransactionDate >= periodStart &&
                                t.TransactionDate < periodEndExclusive &&
                                t.TransactionType == CustomerDebtTransactionTypes.Debit)
                    .Sum(t => t.Amount);

                var creditAmount = transactions
                    .Where(t => t.TransactionDate >= periodStart &&
                                t.TransactionDate < periodEndExclusive &&
                                t.TransactionType == CustomerDebtTransactionTypes.Credit)
                    .Sum(t => t.Amount);

                // WRITEOFF (xóa sổ) giảm dư nợ nhưng KHÔNG phải tiền đã thu —
                // tách riêng khỏi CreditAmount/PaidAmount.
                var writeoffAmount = transactions
                    .Where(t => t.TransactionDate >= periodStart &&
                                t.TransactionDate < periodEndExclusive &&
                                t.TransactionType == CustomerDebtTransactionTypes.WriteOff)
                    .Sum(t => t.Amount);

                // CREDIT thanh toán có Reference dạng PAY-*/PAYUI-*; CREDIT điều chỉnh dùng ADJUST-*
                var paidAmount = transactions
                    .Where(t => t.TransactionType == CustomerDebtTransactionTypes.Credit && t.Reference != null && t.Reference.StartsWith("PAY"))
                    .Sum(t => t.Amount);

                var closingBalance = openingBalance + debitAmount - creditAmount - writeoffAmount;

                // Nợ quá hạn: cộng closing balance của từng khoản nợ đã quá hạn
                var overdueAmount = 0m;
                foreach (var debt in group)
                {
                    // So sánh ngày: khoản đến hạn trong hôm nay chưa quá hạn.
                    if (debt.DueDate.Date >= DateTime.Today)
                        continue;

                    var debtTransactions = transactions.Where(t => t.CustomerDebtId == debt.Id).ToList();
                    var debtOpening = debtTransactions
                        .Where(t => t.TransactionDate < periodStart)
                        .Sum(t => t.TransactionType == CustomerDebtTransactionTypes.Debit ? t.Amount : -t.Amount);
                    var debtDebit = debtTransactions
                        .Where(t => t.TransactionDate >= periodStart &&
                                    t.TransactionDate < periodEndExclusive &&
                                    t.TransactionType == CustomerDebtTransactionTypes.Debit)
                        .Sum(t => t.Amount);
                    var debtCredit = debtTransactions
                        .Where(t => t.TransactionDate >= periodStart &&
                                    t.TransactionDate < periodEndExclusive &&
                                    t.TransactionType == CustomerDebtTransactionTypes.Credit)
                        .Sum(t => t.Amount);
                    var debtWriteoff = debtTransactions
                        .Where(t => t.TransactionDate >= periodStart &&
                                    t.TransactionDate < periodEndExclusive &&
                                    t.TransactionType == CustomerDebtTransactionTypes.WriteOff)
                        .Sum(t => t.Amount);
                    overdueAmount += debtOpening + debtDebit - debtCredit - debtWriteoff;
                }

                var debtStatus = CustomerDebtStatuses.Pending;
                if (closingBalance <= 0)
                    debtStatus = CustomerDebtStatuses.Paid;
                else if (overdueAmount > 0)
                    debtStatus = CustomerDebtStatuses.Overdue;
                else if (paidAmount > 0)
                    debtStatus = CustomerDebtStatuses.PartiallyPaid;

                if (!string.IsNullOrEmpty(status) && debtStatus != status)
                    return null;

                var representative = group.OrderByDescending(d => d.CreatedTime).First();
                var customer = customers.GetValueOrDefault(group.Key);
                return new CustomerDebtSummaryModel
                {
                    CustomerId = group.Key,
                    CustomerName = !string.IsNullOrWhiteSpace(representative.CustomerName) ? representative.CustomerName! : (customer?.CustomerName ?? ""),
                    CustomerPhone = customer?.Phone ?? "",
                    OpeningBalance = openingBalance,
                    DebitAmount = debitAmount,
                    CreditAmount = creditAmount,
                    PaidAmount = paidAmount,
                    WriteOffAmount = writeoffAmount,
                    ClosingBalance = closingBalance,
                    OverdueAmount = overdueAmount,
                    Status = debtStatus
                };
            }).OfType<CustomerDebtSummaryModel>().ToList();

            return result;
        }

        public List<CustomerDebtTransaction> GetDebtLedger(int customerId, DateTime? startDate = null, DateTime? endDate = null)
        {
            var debtIds = _context.CustomerDebts
                .AsNoTracking()
                .Where(d => d.CustomerId == customerId && !d.IsDeleted)
                .Select(d => d.Id)
                .ToList();

            var query = _context.CustomerDebtTransactions
                .AsNoTracking()
                .Where(t => debtIds.Contains(t.CustomerDebtId) && !t.IsDeleted);

            if (startDate.HasValue)
                query = query.Where(t => t.TransactionDate >= startDate.Value);

            // endDate bao gồm trọn ngày cuối
            if (endDate.HasValue)
                query = query.Where(t => t.TransactionDate < endDate.Value.Date.AddDays(1));

            return query
                .OrderBy(t => t.TransactionDate)
                .ThenBy(t => t.CreatedTime)
                .ToList();
        }

        public List<CustomerDebtAgingModel> GetDebtAging(DateTime asOfDate, int? customerId = null)
        {
            var query = _context.CustomerDebts
                .AsNoTracking()
                .Where(d => !d.IsDeleted);

            if (customerId.HasValue)
                query = query.Where(d => d.CustomerId == customerId.Value);

            var debts = query.ToList();

            var customerIds = debts.Select(d => d.CustomerId).Distinct().ToList();
            var customers = _context.Customers
                .AsNoTracking()
                .Where(c => customerIds.Contains(c.Id))
                .ToDictionary(c => c.Id);

            var result = debts.GroupBy(d => d.CustomerId).Select(group =>
            {
                var debtIds = group.Select(d => d.Id).ToList();
                var transactions = _context.CustomerDebtTransactions
                    .AsNoTracking()
                    .Where(t => debtIds.Contains(t.CustomerDebtId) && !t.IsDeleted)
                    .ToList();

                var currentBalance = transactions
                    .Sum(t => t.TransactionType == CustomerDebtTransactionTypes.Debit ? t.Amount : -t.Amount);

                var notDue = 0m;
                var overdue1To30 = 0m;
                var overdue31To60 = 0m;
                var overdueOver60 = 0m;

                foreach (var debt in group)
                {
                    var debtBalance = transactions
                        .Where(t => t.CustomerDebtId == debt.Id)
                        .Sum(t => t.TransactionType == CustomerDebtTransactionTypes.Debit ? t.Amount : -t.Amount);

                    // So sánh tuổi nợ ở mức ngày — asOfDate có thể mang giờ.
                    var bucket = DebtReportRules.AgingBucketIndex(asOfDate, debt.DueDate);

                    if (bucket == 0)
                        notDue += debtBalance;
                    else if (bucket == 1)
                        overdue1To30 += debtBalance;
                    else if (bucket == 2)
                        overdue31To60 += debtBalance;
                    else
                        overdueOver60 += debtBalance;
                }

                var representative = group.OrderByDescending(d => d.CreatedTime).First();
                var customer = customers.GetValueOrDefault(group.Key);
                return new CustomerDebtAgingModel
                {
                    CustomerId = group.Key,
                    CustomerName = !string.IsNullOrWhiteSpace(representative.CustomerName) ? representative.CustomerName! : (customer?.CustomerName ?? ""),
                    CustomerPhone = customer?.Phone ?? "",
                    CurrentBalance = currentBalance,
                    NotDue = notDue,
                    Overdue1To30 = overdue1To30,
                    Overdue31To60 = overdue31To60,
                    OverdueOver60 = overdueOver60
                };
            }).ToList();

            return result;
        }

        public DebtOverviewModel GetDebtOverview(DateTime? startDate = null, DateTime? endDate = null)
        {
            var query = _context.CustomerDebts
                .AsNoTracking()
                .Where(d => !d.IsDeleted);

            if (startDate.HasValue)
                query = query.Where(d => d.CreatedTime >= startDate.Value);

            // endDate bao gồm trọn ngày cuối
            if (endDate.HasValue)
                query = query.Where(d => d.CreatedTime < endDate.Value.Date.AddDays(1));

            var debts = query.ToList();

            var totalCustomers = debts.Select(d => d.CustomerId).Distinct().Count();
            var customersWithDebt = debts.Where(d => d.DebtAmount > 0).Select(d => d.CustomerId).Distinct().Count();

            var debtIds = debts.Select(d => d.Id).ToList();
            var transactions = _context.CustomerDebtTransactions
                .AsNoTracking()
                .Where(t => debtIds.Contains(t.CustomerDebtId) && !t.IsDeleted)
                .ToList();

            var totalDebt = transactions.Where(t => t.TransactionType == CustomerDebtTransactionTypes.Debit).Sum(t => t.Amount);
            var totalPaid = transactions.Where(t => t.TransactionType == CustomerDebtTransactionTypes.Credit).Sum(t => t.Amount);
            var totalWriteOff = transactions.Where(t => t.TransactionType == CustomerDebtTransactionTypes.WriteOff).Sum(t => t.Amount);
            var totalCurrentBalance = totalDebt - totalPaid - totalWriteOff;

            // Nợ quá hạn = tổng SỐ DƯ CÒN LẠI (ledger DEBIT−CREDIT) của các khoản
            // đã quá hạn — không phải DebtAmount gốc, để khoản đã trả một phần
            // chỉ tính phần thiếu.
            var transactionsByDebt = transactions
                .GroupBy(t => t.CustomerDebtId)
                .ToDictionary(g => g.Key, g => g.ToList());
            var totalOverdue = CustomerDebtMath.OverdueTotal(debts, transactionsByDebt, DateTime.Now);

            return new DebtOverviewModel
            {
                TotalCustomers = totalCustomers,
                CustomersWithDebt = customersWithDebt,
                TotalDebt = totalDebt,
                TotalPaid = totalPaid,
                TotalWriteOff = totalWriteOff,
                TotalOverdue = totalOverdue,
                TotalCurrentBalance = totalCurrentBalance
            };
        }

        public List<Customer> ListDebtCustomers()
        {
            var debtCustomerIds = _context.CustomerDebts
                .AsNoTracking()
                .Where(d => !d.IsDeleted)
                .Select(d => d.CustomerId)
                .Distinct()
                .ToList();

            var customers = _context.Customers
                .AsNoTracking()
                .Where(c => !c.IsDeleted && debtCustomerIds.Contains(c.Id))
                .OrderBy(c => c.CustomerName)
                .Select(c => new Customer
                {
                    Id = c.Id,
                    CustomerName = c.CustomerName,
                    Phone = c.Phone
                })
                .ToList();

            // Khoản nợ có CustomerId không còn bản ghi Customers (xóa/không join được)
            // vẫn phải lọc được — thêm mục giữ chỗ theo Id.
            var knownIds = customers.Select(c => c.Id).ToHashSet();
            foreach (var id in debtCustomerIds.Where(id => !knownIds.Contains(id)).OrderBy(id => id))
            {
                customers.Add(new Customer { Id = id, CustomerName = $"Khách #{id}", Phone = "" });
            }

            return customers;
        }
    }
}
