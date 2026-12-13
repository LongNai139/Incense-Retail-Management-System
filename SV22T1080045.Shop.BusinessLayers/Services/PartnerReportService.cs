using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.Common.Helpers;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Báo cáo tài chính đối tác Phase 9 — read-only.
    /// Doanh thu tái dùng IRevenueReportDAL.GetDeliveredOrders (rule InvoicedAt
    /// của toàn hệ thống, không đếm kép qua hóa đơn vì chỉ đếm Orders).
    /// Các số dư tiền/công nợ dùng đúng thành phần của các hàm authoritative
    /// trong PartnerFinanceService (GetReceiptUnallocated, GetInvoiceOutstanding,
    /// GetCreditSummaryCore) — gom batch thay vì gọi từng phiếu.
    /// </summary>
    public class PartnerReportService : IPartnerReportService
    {
        private static readonly CultureInfo VndCulture = CultureInfo.GetCultureInfo("vi-VN");

        private const int MaxOrders = 500;
        private const decimal Epsilon = 0.5m;

        private readonly ShopDbContext _context;
        private readonly IRevenueReportDAL _revenueDal;

        public PartnerReportService(ShopDbContext context, IRevenueReportDAL revenueDal)
        {
            _context = context;
            _revenueDal = revenueDal;
        }

        // ================= BÁO CÁO A — DOANH THU =================

        public PartnerRevenueReport GetRevenue(DateTime? from, DateTime? toExclusive,
            int? partnerId, string groupBy)
        {
            var start = (from ?? BusinessTime.Today).Date;
            var end = toExclusive?.Date ?? BusinessTime.TomorrowExclusive.Date;
            if (end <= start) end = start.AddDays(1);
            var asOf = BusinessTime.TomorrowExclusive;
            var mode = groupBy is "month" or "year" ? groupBy : "day";

            var orders = _revenueDal.GetDeliveredOrders(start, end, asOf)
                .Where(o => o.PartnerId != null)
                .Where(o => !partnerId.HasValue || o.PartnerId == partnerId.Value)
                .OrderBy(o => o.InvoicedAt)
                .ToList();

            var partners = _context.Partners.AsNoTracking()
                .Where(p => !p.IsDeleted)
                .ToDictionary(p => p.Id, p => p);

            var report = new PartnerRevenueReport
            {
                From = start,
                ToExclusive = end,
                GroupBy = mode,
                PartnerId = partnerId,
                TotalRevenue = orders.Sum(o => o.TotalAmount),
                TotalOrderCount = orders.Count,
                Orders = orders.Take(MaxOrders).Select(o => new PartnerRevenueOrderRow
                {
                    OrderId = o.OrderId,
                    OrderDate = o.OrderDate,
                    InvoicedAt = o.InvoicedAt,
                    PartnerId = o.PartnerId,
                    PartnerCode = o.PartnerId.HasValue && partners.TryGetValue(o.PartnerId.Value, out var pp) ? pp.PartnerCode : "",
                    PartnerName = o.CustomerName,
                    TotalAmount = o.TotalAmount
                }).ToList()
            };

            report.ByPartner = orders
                .GroupBy(o => o.PartnerId!.Value)
                .Select(g =>
                {
                    partners.TryGetValue(g.Key, out var p);
                    return new PartnerRevenuePartnerRow
                    {
                        PartnerId = g.Key,
                        PartnerCode = p?.PartnerCode ?? "",
                        PartnerName = p?.CompanyName ?? g.First().CustomerName,
                        OrderCount = g.Count(),
                        Revenue = g.Sum(o => o.TotalAmount)
                    };
                })
                .OrderByDescending(r => r.Revenue).ToList();

            // Điền đủ các kỳ trong khoảng — ngày/tháng/năm không có đơn vẫn hiện 0.
            var buckets = new List<PartnerRevenueBucket>();
            if (mode == "day")
            {
                for (var d = start; d < end; d = d.AddDays(1))
                {
                    var dayOrders = orders.Where(o => o.InvoicedAt!.Value.Date == d).ToList();
                    buckets.Add(new PartnerRevenueBucket
                    {
                        PeriodStart = d,
                        Label = d.ToString("dd/MM/yyyy"),
                        Revenue = dayOrders.Sum(o => o.TotalAmount),
                        OrderCount = dayOrders.Count
                    });
                }
            }
            else if (mode == "month")
            {
                for (var m = new DateTime(start.Year, start.Month, 1); m < end; m = m.AddMonths(1))
                {
                    var mEnd = m.AddMonths(1);
                    var monthOrders = orders.Where(o => o.InvoicedAt >= m && o.InvoicedAt < mEnd).ToList();
                    buckets.Add(new PartnerRevenueBucket
                    {
                        PeriodStart = m,
                        Label = $"Tháng {m:MM/yyyy}",
                        Revenue = monthOrders.Sum(o => o.TotalAmount),
                        OrderCount = monthOrders.Count
                    });
                }
            }
            else
            {
                for (var y = start.Year; y <= end.AddDays(-1).Year; y++)
                {
                    var yStart = new DateTime(y, 1, 1);
                    var yEnd = new DateTime(y + 1, 1, 1);
                    var yearOrders = orders.Where(o => o.InvoicedAt >= yStart && o.InvoicedAt < yEnd).ToList();
                    buckets.Add(new PartnerRevenueBucket
                    {
                        PeriodStart = yStart,
                        Label = $"Năm {y}",
                        Revenue = yearOrders.Sum(o => o.TotalAmount),
                        OrderCount = yearOrders.Count
                    });
                }
            }
            report.Buckets = buckets;
            return report;
        }

        // ================= BÁO CÁO B — CÔNG NỢ =================

        public PartnerDebtReport GetDebt(int? partnerId, DateTime? invoiceFrom, DateTime? invoiceToExclusive)
        {
            var invFrom = invoiceFrom?.Date;
            var invTo = invoiceToExclusive?.Date;

            var partners = _context.Partners.AsNoTracking()
                .Where(p => !p.IsDeleted && (!partnerId.HasValue || p.Id == partnerId.Value))
                .ToList();
            var partnerIds = partners.Select(p => p.Id).ToList();
            if (partnerIds.Count == 0)
                return new PartnerDebtReport { PartnerId = partnerId };

            // Sổ cái: SUM(Amount) toàn bộ bút toán — reversal đã là entry âm nên net đúng.
            var ledger = _context.PartnerDebtEntries.AsNoTracking()
                .Where(e => partnerIds.Contains(e.PartnerId))
                .GroupBy(e => e.PartnerId)
                .Select(g => new { PartnerId = g.Key, Outstanding = g.Sum(e => e.Amount) })
                .ToDictionary(x => x.PartnerId, x => x.Outstanding);

            // Legacy chưa gán: Payment/Reversal với ReferenceType="Payment" → −SUM = số đã thu.
            var legacy = _context.PartnerDebtEntries.AsNoTracking()
                .Where(e => partnerIds.Contains(e.PartnerId)
                    && (e.EntryType == PartnerDebtEntryTypes.Payment
                        || e.EntryType == PartnerDebtEntryTypes.Reversal)
                    && e.ReferenceType == "Payment")
                .GroupBy(e => e.PartnerId)
                .Select(g => new { PartnerId = g.Key, Amount = g.Sum(e => -e.Amount) })
                .ToDictionary(x => x.PartnerId, x => x.Amount);

            // Điều chỉnh ròng: ReferenceType="Adjustment" gồm cả reversal của adjustment
            // (reversal copy ReferenceType của gốc).
            var adjustments = _context.PartnerDebtEntries.AsNoTracking()
                .Where(e => partnerIds.Contains(e.PartnerId) && e.ReferenceType == "Adjustment")
                .GroupBy(e => e.PartnerId)
                .Select(g => new { PartnerId = g.Key, Amount = g.Sum(e => e.Amount) })
                .ToDictionary(x => x.PartnerId, x => x.Amount);

            // Hóa đơn: outstanding per invoice = TotalAmount − allocations còn hiệu lực
            // − advance/credit debits chưa bị đảo (đúng GetInvoiceOutstanding).
            var invQ = _context.PartnerInvoices.AsNoTracking()
                .Where(i => partnerIds.Contains(i.PartnerId) && !i.IsDeleted
                    && i.Status == PartnerInvoiceStatuses.Confirmed);
            if (invFrom.HasValue) invQ = invQ.Where(i => i.InvoiceDate >= invFrom.Value);
            if (invTo.HasValue) invQ = invQ.Where(i => i.InvoiceDate < invTo.Value);
            var invoices = invQ.Select(i => new { i.Id, i.PartnerId, i.TotalAmount }).ToList();
            var invIds = invoices.Select(i => i.Id).ToList();

            var allocByInv = invIds.Count == 0
                ? new Dictionary<int, decimal>()
                : _context.PartnerPaymentAllocations.AsNoTracking()
                    .Where(a => invIds.Contains(a.InvoiceId) && a.ReversedAt == null)
                    .GroupBy(a => a.InvoiceId)
                    .Select(g => new { InvoiceId = g.Key, Amount = g.Sum(a => a.Amount) })
                    .ToDictionary(x => x.InvoiceId, x => x.Amount);

            // Debit advance/credit theo hóa đơn + tập reversal để loại debit đã đảo.
            var debitTxns = _context.PartnerAdvanceTransactions.AsNoTracking()
                    .Where(t => t.InvoiceId != null && invIds.Contains(t.InvoiceId.Value)
                        && (t.TxnType == PartnerAdvanceTxnTypes.Debit
                            || t.TxnType == PartnerAdvanceTxnTypes.Reversal))
                    .Select(t => new { t.Id, t.InvoiceId, t.TxnType, t.Amount, t.RelatedTxnId })
                    .ToList();
            var reversedDebitIds = debitTxns
                .Where(t => t.TxnType == PartnerAdvanceTxnTypes.Reversal && t.RelatedTxnId != null)
                .Select(t => t.RelatedTxnId!.Value).ToHashSet();
            var debitByInv = debitTxns
                .Where(t => t.TxnType == PartnerAdvanceTxnTypes.Debit
                    && t.InvoiceId.HasValue && !reversedDebitIds.Contains(t.Id))
                .GroupBy(t => t.InvoiceId!.Value)
                .Select(g => new { InvoiceId = g.Key, Amount = g.Sum(t => -t.Amount) })
                .ToDictionary(x => x.InvoiceId, x => x.Amount);

            var invOutByPartner = invoices
                .GroupBy(i => i.PartnerId)
                .Select(g => new
                {
                    PartnerId = g.Key,
                    Outstanding = g.Sum(i =>
                        i.TotalAmount
                        - (allocByInv.TryGetValue(i.Id, out var a) ? a : 0m)
                        - (debitByInv.TryGetValue(i.Id, out var d) ? d : 0m))
                })
                .ToDictionary(x => x.PartnerId, x => x.Outstanding);

            var invCount = invoices.GroupBy(i => i.PartnerId)
                .ToDictionary(g => g.Key, g => g.Count());
            var draftCount = _context.PartnerInvoices.AsNoTracking()
                .Where(i => partnerIds.Contains(i.PartnerId) && !i.IsDeleted
                    && i.Status == PartnerInvoiceStatuses.Draft)
                .GroupBy(i => i.PartnerId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionary(x => x.Key, x => x.Count);

            var rows = partners.Select(p =>
            {
                var l = ledger.GetValueOrDefault(p.Id);
                var invOut = invOutByPartner.GetValueOrDefault(p.Id);
                var u = legacy.GetValueOrDefault(p.Id);
                var adj = adjustments.GetValueOrDefault(p.Id);
                return new PartnerDebtReportRow
                {
                    PartnerId = p.Id,
                    PartnerCode = p.PartnerCode,
                    PartnerName = p.CompanyName,
                    LedgerOutstanding = l,
                    InvoiceOutstanding = invOut,
                    UnattributedLegacy = u,
                    AdjustmentsNet = adj,
                    ConfirmedInvoiceCount = invCount.GetValueOrDefault(p.Id),
                    DraftInvoiceCount = draftCount.GetValueOrDefault(p.Id),
                    // L = I − U + A  →  diff = L − I + U − A
                    // Chỉ có nghĩa khi không lọc kỳ hóa đơn (ledger/legacy/adjustment là số dư hiện tại).
                    ReconciliationDiff = invFrom.HasValue || invTo.HasValue
                        ? null
                        : l - invOut + u - adj
                };
            }).OrderByDescending(r => Math.Abs(r.LedgerOutstanding)).ToList();

            return new PartnerDebtReport
            {
                PartnerId = partnerId,
                InvoiceFrom = invFrom,
                InvoiceToExclusive = invTo,
                Rows = rows,
                TotalLedgerOutstanding = rows.Sum(r => r.LedgerOutstanding),
                TotalInvoiceOutstanding = rows.Sum(r => r.InvoiceOutstanding),
                TotalUnattributedLegacy = rows.Sum(r => r.UnattributedLegacy)
            };
        }

        // ================= BÁO CÁO C — PHIẾU THU & SỐ DƯ =================

        public PartnerReceiptReport GetReceipts(int? partnerId, DateTime? from, DateTime? toExclusive)
        {
            var start = from?.Date;
            var end = toExclusive?.Date;

            var payQ = _context.PartnerPayments.AsNoTracking()
                .Where(p => !p.IsDeleted);
            if (partnerId is > 0) payQ = payQ.Where(p => p.PartnerId == partnerId.Value);
            if (start.HasValue) payQ = payQ.Where(p => p.PaidAt >= start.Value);
            if (end.HasValue) payQ = payQ.Where(p => p.PaidAt < end.Value);
            var payments = payQ.Select(p => new
            {
                p.Id, p.PartnerId, p.Amount, p.Status, p.PaymentCode
            }).ToList();
            var payIds = payments.Select(p => p.Id).ToList();
            var partnerIds = payments.Select(p => p.PartnerId).Distinct().ToList();
            // Partner không có phiếu thu trong kỳ vẫn cần hàng Advance/ReturnCredit/refund.
            var extraPartnerIds = _context.PartnerAdvanceTransactions.AsNoTracking()
                .Where(t => !partnerId.HasValue || t.PartnerId == partnerId.Value)
                .Select(t => t.PartnerId).Distinct().ToList();
            partnerIds = partnerIds.Union(extraPartnerIds).ToList();

            // Thành phần unallocated — đúng công thức GetReceiptUnallocated,
            // nhưng gom batch trên tập phiếu thu Confirmed của báo cáo.
            var confirmedIds = payments.Where(p => p.Status == PartnerReceiptStatuses.Confirmed)
                .Select(p => p.Id).ToList();

            var allocByPay = confirmedIds.Count == 0
                ? new Dictionary<int, decimal>()
                : _context.PartnerPaymentAllocations.AsNoTracking()
                    .Where(a => confirmedIds.Contains(a.PaymentId) && a.ReversedAt == null)
                    .GroupBy(a => a.PaymentId)
                    .Select(g => new { PaymentId = g.Key, Amount = g.Sum(a => a.Amount) })
                    .ToDictionary(x => x.PaymentId, x => x.Amount);

            var lotsByPay = confirmedIds.Count == 0
                ? new Dictionary<int, decimal>()
                : _context.PartnerAdvanceLots.AsNoTracking()
                    .Where(l => l.PaymentId != null && confirmedIds.Contains(l.PaymentId.Value)
                        && l.ReversedAt == null)
                    .GroupBy(l => l.PaymentId!.Value)
                    .Select(g => new { PaymentId = g.Key, Amount = g.Sum(l => l.OriginalAmount) })
                    .ToDictionary(x => x.PaymentId, x => x.Amount);

            var legacyByPay = confirmedIds.Count == 0
                ? new Dictionary<int, decimal>()
                : _context.PartnerDebtEntries.AsNoTracking()
                    .Where(e => (e.EntryType == PartnerDebtEntryTypes.Payment
                            || e.EntryType == PartnerDebtEntryTypes.Reversal)
                        && e.ReferenceType == "Payment" && confirmedIds.Contains((int)e.ReferenceId))
                    .GroupBy(e => (int)e.ReferenceId)
                    .Select(g => new { PaymentId = g.Key, Amount = g.Sum(e => -e.Amount) })
                    .ToDictionary(x => x.PaymentId, x => x.Amount);

            var refundReservedByPay = confirmedIds.Count == 0
                ? new Dictionary<int, decimal>()
                : _context.PartnerRefundSources.AsNoTracking()
                    .Where(s => confirmedIds.Contains(s.PaymentId))
                    .Join(_context.PartnerRefundRequests.AsNoTracking(),
                        s => s.RefundRequestId, r => r.Id, (s, r) => new { s, r })
                    .Where(x => x.r.Status == PartnerRefundStatuses.Approved
                        || x.r.Status == PartnerRefundStatuses.Processing
                        || x.r.Status == PartnerRefundStatuses.Succeeded)
                    .GroupBy(x => x.s.PaymentId)
                    .Select(g => new { PaymentId = g.Key, Amount = g.Sum(x => x.s.Amount) })
                    .ToDictionary(x => x.PaymentId, x => x.Amount);

            // Refund theo partner: completed = execution Success của request Succeeded;
            // reserved = sources của request Approved/Processing.
            var refundQ = _context.PartnerRefundRequests.AsNoTracking();
            if (partnerId is > 0) refundQ = refundQ.Where(r => r.PartnerId == partnerId.Value);
            var refunds = refundQ.Select(r => new { r.Id, r.PartnerId, r.Status, r.Amount }).ToList();
            var refundIds = refunds.Select(r => r.Id).ToList();

            var execByRefund = refundIds.Count == 0
                ? new Dictionary<int, decimal>()
                : _context.PartnerRefundExecutions.AsNoTracking()
                    .Where(e => refundIds.Contains(e.RefundRequestId)
                        && e.ExecutionType == PartnerRefundExecutionTypes.Success)
                    .GroupBy(e => e.RefundRequestId)
                    .Select(g => new { RefundId = g.Key, Amount = g.Sum(e => e.Amount) })
                    .ToDictionary(x => x.RefundId, x => x.Amount);

            var reservedByRefund = refundIds.Count == 0
                ? new Dictionary<int, decimal>()
                : _context.PartnerRefundSources.AsNoTracking()
                    .Where(s => refundIds.Contains(s.RefundRequestId))
                    .Join(_context.PartnerRefundRequests.AsNoTracking(),
                        s => s.RefundRequestId, r => r.Id, (s, r) => new { s, r })
                    .Where(x => x.r.Status == PartnerRefundStatuses.Approved
                        || x.r.Status == PartnerRefundStatuses.Processing)
                    .GroupBy(x => x.s.RefundRequestId)
                    .Select(g => new { RefundId = g.Key, Amount = g.Sum(x => x.s.Amount) })
                    .ToDictionary(x => x.RefundId, x => x.Amount);

            // Advance / ReturnCredit: Available = SUM(Amount mọi txn của sourceType)
            // — đúng GetCreditSummaryCore.
            var creditNet = _context.PartnerAdvanceTransactions.AsNoTracking()
                .Where(t => partnerIds.Contains(t.PartnerId))
                .GroupBy(t => new { t.PartnerId, t.SourceType })
                .Select(g => new { g.Key.PartnerId, g.Key.SourceType, Net = g.Sum(t => t.Amount) })
                .ToList();

            var partners = _context.Partners.AsNoTracking()
                .Where(p => !p.IsDeleted && partnerIds.Contains(p.Id))
                .ToDictionary(p => p.Id, p => p);

            var rows = partnerIds.Select(pid =>
            {
                var pays = payments.Where(p => p.PartnerId == pid).ToList();
                var confirmed = pays.Where(p => p.Status == PartnerReceiptStatuses.Confirmed).ToList();
                var pending = pays.Where(p => p.Status == PartnerReceiptStatuses.Pending).ToList();
                var rejected = pays.Where(p => p.Status == PartnerReceiptStatuses.Rejected).ToList();
                var voided = pays.Where(p => p.Status == PartnerReceiptStatuses.Voided).ToList();

                decimal SumComp(Func<int, decimal> f) => confirmed.Sum(p => f(p.Id));
                var allocated = SumComp(id => allocByPay.GetValueOrDefault(id));
                var movedToAdv = SumComp(id => lotsByPay.GetValueOrDefault(id));
                var legacyApplied = SumComp(id => legacyByPay.GetValueOrDefault(id));
                var refundReserved = SumComp(id => refundReservedByPay.GetValueOrDefault(id));
                var confirmedAmount = confirmed.Sum(p => p.Amount);

                var rfs = refunds.Where(r => r.PartnerId == pid).ToList();
                var refundDone = rfs.Where(r => r.Status == PartnerRefundStatuses.Succeeded)
                    .Sum(r => execByRefund.GetValueOrDefault(r.Id));
                var refundDoneCount = rfs.Count(r => r.Status == PartnerRefundStatuses.Succeeded
                    && execByRefund.ContainsKey(r.Id));
                var refundRes = rfs.Where(r => r.Status == PartnerRefundStatuses.Approved
                        || r.Status == PartnerRefundStatuses.Processing)
                    .Sum(r => reservedByRefund.GetValueOrDefault(r.Id));
                var refundResCount = rfs.Count(r => r.Status == PartnerRefundStatuses.Approved
                    || r.Status == PartnerRefundStatuses.Processing);

                partners.TryGetValue(pid, out var partner);
                return new PartnerReceiptReportRow
                {
                    PartnerId = pid,
                    PartnerCode = partner?.PartnerCode ?? "",
                    PartnerName = partner?.CompanyName ?? "",
                    ConfirmedCount = confirmed.Count,
                    ConfirmedAmount = confirmedAmount,
                    PendingCount = pending.Count,
                    PendingAmount = pending.Sum(p => p.Amount),
                    RejectedCount = rejected.Count,
                    RejectedAmount = rejected.Sum(p => p.Amount),
                    VoidedCount = voided.Count,
                    VoidedAmount = voided.Sum(p => p.Amount),
                    AllocatedAmount = allocated,
                    MovedToAdvanceAmount = movedToAdv,
                    RefundReservedAmount = refundReserved,
                    LegacyAppliedAmount = legacyApplied,
                    UnallocatedAmount = confirmedAmount - allocated - movedToAdv
                        - legacyApplied - refundReserved,
                    AdvanceAvailable = creditNet
                        .Where(c => c.PartnerId == pid && c.SourceType == PartnerCreditSources.Advance)
                        .Sum(c => c.Net),
                    ReturnCreditAvailable = creditNet
                        .Where(c => c.PartnerId == pid && c.SourceType == PartnerCreditSources.ReturnCredit)
                        .Sum(c => c.Net),
                    RefundCompletedAmount = refundDone,
                    RefundCompletedCount = refundDoneCount,
                    RefundReservedRequestAmount = refundRes,
                    RefundReservedRequestCount = refundResCount
                };
            }).OrderByDescending(r => r.ConfirmedAmount).ToList();

            return new PartnerReceiptReport { PartnerId = partnerId, From = start, ToExclusive = end, Rows = rows };
        }

        // ================= BÁO CÁO D — ĐỐI SOÁT NGÂN HÀNG =================

        public PartnerBankReport GetBank(DateTime? from, DateTime? toExclusive,
            string? account, int? partnerId)
        {
            var start = from?.Date;
            var end = toExclusive?.Date;

            var q = _context.PartnerBankTransactions.AsNoTracking()
                .Where(t => !t.IsDeleted);
            if (start.HasValue) q = q.Where(t => t.TransactionDate >= start.Value);
            if (end.HasValue) q = q.Where(t => t.TransactionDate < end.Value);
            if (!string.IsNullOrWhiteSpace(account)) q = q.Where(t => t.AccountIdentifier == account.Trim());
            if (partnerId is > 0) q = q.Where(t => t.PartnerId == partnerId.Value);

            var txns = q.Select(t => new
            {
                t.Id, t.Status, t.Amount, t.Direction, t.TransactionDate,
                t.BankReference, t.PartnerId, t.PartnerPaymentId, t.AccountIdentifier
            }).ToList();

            string StatusLabel(int s) => s switch
            {
                PartnerBankTxnStatuses.Imported => "Chờ xử lý",
                PartnerBankTxnStatuses.Suggested => "Có gợi ý",
                PartnerBankTxnStatuses.Matched => "Đã ghép",
                PartnerBankTxnStatuses.Confirmed => "Đã xác nhận",
                PartnerBankTxnStatuses.Rejected => "Đã từ chối",
                PartnerBankTxnStatuses.Invalid => "Không hợp lệ",
                _ => $"#{s}"
            };

            var buckets = txns.GroupBy(t => t.Status)
                .Select(g => new PartnerBankStatusBucket
                {
                    Status = g.Key,
                    StatusLabel = StatusLabel(g.Key),
                    Count = g.Count(),
                    Amount = g.Sum(t => t.Amount)
                }).OrderBy(b => b.Status).ToList();

            var linkedIds = txns.Where(t => t.PartnerPaymentId != null)
                .Select(t => t.PartnerPaymentId!.Value).Distinct().ToList();
            var payments = linkedIds.Count == 0
                ? new Dictionary<int, (string? PaymentCode, int Status, int PartnerId)>()
                : _context.PartnerPayments.AsNoTracking()
                    .Where(p => linkedIds.Contains(p.Id))
                    .Select(p => new { p.Id, p.PaymentCode, p.Status, p.PartnerId })
                    .ToDictionary(x => x.Id, x => (PaymentCode: (string?)x.PaymentCode, Status: x.Status, PartnerId: x.PartnerId));
            var partners = _context.Partners.AsNoTracking()
                .Where(p => !p.IsDeleted)
                .ToDictionary(p => p.Id, p => p.PartnerCode);

            var linked = txns.Where(t => t.PartnerPaymentId != null)
                .OrderByDescending(t => t.TransactionDate).Take(MaxOrders)
                .Select(t =>
                {
                    payments.TryGetValue(t.PartnerPaymentId!.Value, out var pay);
                    return new PartnerBankLinkedPaymentRow
                    {
                        TransactionId = t.Id,
                        BankReference = t.BankReference,
                        TransactionDate = t.TransactionDate,
                        Amount = t.Amount,
                        PartnerId = t.PartnerId,
                        PartnerCode = t.PartnerId.HasValue && partners.TryGetValue(t.PartnerId.Value, out var pc) ? pc : null,
                        PaymentId = t.PartnerPaymentId,
                        PaymentCode = pay.PaymentCode,
                        PaymentStatus = pay.Status
                    };
                }).ToList();

            return new PartnerBankReport
            {
                From = start,
                ToExclusive = end,
                Account = account,
                PartnerId = partnerId,
                Buckets = buckets,
                Accounts = _context.PartnerBankTransactions.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.AccountIdentifier != null)
                    .Select(t => t.AccountIdentifier!).Distinct().OrderBy(a => a).ToList(),
                TotalCount = txns.Count,
                TotalAmount = txns.Sum(t => t.Amount),
                LinkedPayments = linked
            };
        }

        // ================= BÁO CÁO E — ĐỐI CHIẾU / NGOẠI LỆ =================

        public PartnerReconciliationReport GetReconciliation()
        {
            var exceptions = new List<PartnerReconciliationException>();
            var partners = _context.Partners.AsNoTracking()
                .Where(p => !p.IsDeleted)
                .ToDictionary(p => p.Id, p => p.PartnerCode);

            string? PCode(int? pid) => pid.HasValue && partners.TryGetValue(pid.Value, out var c) ? c : null;

            void Add(string check, string label, string entityType, long entityId,
                int? partnerId, string reference, string description, decimal? amount = null) =>
                exceptions.Add(new PartnerReconciliationException
                {
                    Check = check, CheckLabel = label, EntityType = entityType, EntityId = entityId,
                    PartnerId = partnerId, PartnerCode = PCode(partnerId),
                    Reference = reference, Description = description, Amount = amount
                });

            // ---- 1. Bank Confirmed phải liên kết phiếu thu Confirmed cùng Partner ----
            var confirmedTxns = _context.PartnerBankTransactions.AsNoTracking()
                .Where(t => !t.IsDeleted && t.Status == PartnerBankTxnStatuses.Confirmed
                    && t.Direction == PartnerBankTxnDirections.Credit)
                .Select(t => new { t.Id, t.BankReference, t.PartnerId, t.PartnerPaymentId, t.Amount })
                .ToList();
            var payIds = confirmedTxns.Where(t => t.PartnerPaymentId != null)
                .Select(t => t.PartnerPaymentId!.Value).Distinct().ToList();
            var pays = payIds.Count == 0
                ? new Dictionary<int, (string? PaymentCode, int Status, int PartnerId)>()
                : _context.PartnerPayments.AsNoTracking()
                    .Where(p => payIds.Contains(p.Id))
                    .ToDictionary(p => p.Id, p => (PaymentCode: (string?)p.PaymentCode, Status: p.Status, PartnerId: p.PartnerId));
            foreach (var t in confirmedTxns)
            {
                if (t.PartnerPaymentId == null)
                {
                    Add("BankLink", "GD ngân hàng xác nhận thiếu phiếu thu", "PartnerBankTransaction",
                        t.Id, t.PartnerId, t.BankReference ?? $"#{t.Id}",
                        "Giao dịch đã Confirmed nhưng không liên kết PartnerPayment.", t.Amount);
                    continue;
                }
                if (!pays.TryGetValue(t.PartnerPaymentId.Value, out var pay))
                {
                    Add("BankLink", "GD ngân hàng trỏ phiếu thu không tồn tại", "PartnerBankTransaction",
                        t.Id, t.PartnerId, t.BankReference ?? $"#{t.Id}",
                        $"PartnerPaymentId={t.PartnerPaymentId} không còn tồn tại.", t.Amount);
                }
                else if (pay.Status != PartnerReceiptStatuses.Confirmed)
                {
                    Add("BankLink", "Phiếu thu liên kết không còn Confirmed", "PartnerBankTransaction",
                        t.Id, t.PartnerId, t.BankReference ?? $"#{t.Id}",
                        $"Phiếu thu #{t.PartnerPaymentId} đang ở trạng thái {pay.Status}, không phải Confirmed.", t.Amount);
                }
                else if (t.PartnerId.HasValue && pay.PartnerId != t.PartnerId.Value)
                {
                    Add("BankLink", "Phiếu thu liên kết khác Partner", "PartnerBankTransaction",
                        t.Id, t.PartnerId, t.BankReference ?? $"#{t.Id}",
                        $"Phiếu thu #{t.PartnerPaymentId} thuộc Partner #{pay.PartnerId}, giao dịch ghi Partner #{t.PartnerId}.", t.Amount);
                }
            }

            // ---- 2. Allocation còn hiệu lực phải trỏ phiếu thu + hóa đơn tồn tại, cùng Partner ----
            var activeAllocs = _context.PartnerPaymentAllocations.AsNoTracking()
                .Where(a => a.ReversedAt == null)
                .Select(a => new { a.Id, a.PaymentId, a.InvoiceId, a.Amount }).ToList();
            var allocPayIds = activeAllocs.Select(a => a.PaymentId).Distinct().ToList();
            var allocInvIds = activeAllocs.Select(a => a.InvoiceId).Distinct().ToList();
            var allocPays = allocPayIds.Count == 0
                ? new Dictionary<int, int>()
                : _context.PartnerPayments.AsNoTracking()
                    .Where(p => allocPayIds.Contains(p.Id))
                    .ToDictionary(p => p.Id, p => p.PartnerId);
            var allocInvs = allocInvIds.Count == 0
                ? new Dictionary<int, int>()
                : _context.PartnerInvoices.AsNoTracking()
                    .Where(i => allocInvIds.Contains(i.Id))
                    .ToDictionary(i => i.Id, i => i.PartnerId);
            foreach (var a in activeAllocs)
            {
                var payOk = allocPays.TryGetValue(a.PaymentId, out var payPid);
                var invOk = allocInvs.TryGetValue(a.InvoiceId, out var invPid);
                if (!payOk || !invOk)
                {
                    Add("OrphanAllocation", "Phân bổ trỏ bản ghi không tồn tại", "PartnerPaymentAllocation",
                        a.Id, payOk ? payPid : (invOk ? invPid : null), $"Alloc#{a.Id}",
                        $"PaymentId={a.PaymentId} {(payOk ? "" : "không tồn tại")} ; InvoiceId={a.InvoiceId} {(invOk ? "" : "không tồn tại")}.", a.Amount);
                }
                else if (payPid != invPid)
                {
                    Add("OrphanAllocation", "Phân bổ khác Partner", "PartnerPaymentAllocation",
                        a.Id, payPid, $"Alloc#{a.Id}",
                        $"Phiếu thu thuộc Partner #{payPid} nhưng hóa đơn #{a.InvoiceId} thuộc Partner #{invPid}.", a.Amount);
                }
            }

            // ---- 3. Lot Advance/ReturnCredit: số dư không âm; lot đã đảo phải về ~0 ----
            var lots = _context.PartnerAdvanceLots.AsNoTracking()
                .Select(l => new { l.Id, l.PartnerId, l.SourceType, l.OriginalAmount, l.ReversedAt, l.PaymentId })
                .ToList();
            var lotIds = lots.Select(l => l.Id).ToList();
            var txnByLot = lotIds.Count == 0
                ? new Dictionary<int, decimal>()
                : _context.PartnerAdvanceTransactions.AsNoTracking()
                    .Where(t => lotIds.Contains(t.LotId))
                    .GroupBy(t => t.LotId)
                    .Select(g => new { LotId = g.Key, Net = g.Sum(t => t.Amount) })
                    .ToDictionary(x => x.LotId, x => x.Net);
            foreach (var l in lots)
            {
                var net = txnByLot.GetValueOrDefault(l.Id);
                var sourceName = l.SourceType == PartnerCreditSources.ReturnCredit ? "ReturnCredit" : "Advance";
                if (l.ReversedAt == null && net < -Epsilon)
                {
                    Add("LotBalance", $"Lot {sourceName} âm", "PartnerAdvanceLot", l.Id, l.PartnerId,
                        $"Lot#{l.Id}", $"Số dư lot ({net.ToString("N0", VndCulture)}đ) âm — không hợp lệ.", net);
                }
                if (l.ReversedAt != null && net > Epsilon)
                {
                    Add("LotBalance", $"Lot {sourceName} đã đảo còn dư", "PartnerAdvanceLot", l.Id, l.PartnerId,
                        $"Lot#{l.Id}", $"Lot đã đảo nhưng số dư còn {net.ToString("N0", VndCulture)}đ — reversal chưa đủ.", net);
                }
                // Lot Advance phải gắn phiếu thu tồn tại; ReturnCredit không dùng PaymentId.
                if (l.SourceType == PartnerCreditSources.Advance && l.PaymentId != null)
                {
                    var payExists = _context.PartnerPayments.AsNoTracking()
                        .Any(p => p.Id == l.PaymentId.Value);
                    if (!payExists)
                        Add("OrphanLot", "Lot ứng trước trỏ phiếu thu không tồn tại", "PartnerAdvanceLot",
                            l.Id, l.PartnerId, $"Lot#{l.Id}",
                            $"PaymentId={l.PaymentId} không tồn tại.", l.OriginalAmount);
                }
            }

            // ---- 4. Refund: trạng thái ↔ execution/source tương ứng ----
            var refunds = _context.PartnerRefundRequests.AsNoTracking()
                .Select(r => new { r.Id, r.PartnerId, r.Amount, r.Status }).ToList();
            var refundIds = refunds.Select(r => r.Id).ToList();
            var execs = refundIds.Count == 0
                ? new List<PartnerRefundExecution>()
                : _context.PartnerRefundExecutions.AsNoTracking()
                    .Where(e => refundIds.Contains(e.RefundRequestId)).ToList();
            var execByRefund = execs.GroupBy(e => e.RefundRequestId)
                .ToDictionary(g => g.Key, g => g.ToList());
            var sources = refundIds.Count == 0
                ? new List<PartnerRefundSource>()
                : _context.PartnerRefundSources.AsNoTracking()
                    .Where(s => refundIds.Contains(s.RefundRequestId)).ToList();
            var srcByRefund = sources.GroupBy(s => s.RefundRequestId)
                .ToDictionary(g => g.Key, g => g.ToList());
            var srcPayIds = sources.Select(s => s.PaymentId).Distinct().ToList();
            var srcPays = srcPayIds.Count == 0
                ? new HashSet<int>()
                : _context.PartnerPayments.AsNoTracking()
                    .Where(p => srcPayIds.Contains(p.Id)).Select(p => p.Id).ToHashSet();

            foreach (var r in refunds)
            {
                execByRefund.TryGetValue(r.Id, out var rexecs);
                rexecs ??= new List<PartnerRefundExecution>();
                var successExecs = rexecs.Where(e => e.ExecutionType == PartnerRefundExecutionTypes.Success).ToList();
                var reversalExecs = rexecs.Where(e => e.ExecutionType == PartnerRefundExecutionTypes.Reversal).ToList();

                if (r.Status == PartnerRefundStatuses.Succeeded && successExecs.Count == 0)
                    Add("RefundExec", "Refund Succeeded thiếu execution thành công", "PartnerRefundRequest",
                        r.Id, r.PartnerId, $"Refund#{r.Id}",
                        "Trạng thái Succeeded nhưng không có execution Success.", r.Amount);
                if ((r.Status == PartnerRefundStatuses.Approved || r.Status == PartnerRefundStatuses.Processing)
                    && (!srcByRefund.TryGetValue(r.Id, out var rs) || rs.Count == 0))
                    Add("RefundSource", "Refund đã duyệt thiếu nguồn reserve", "PartnerRefundRequest",
                        r.Id, r.PartnerId, $"Refund#{r.Id}",
                        "Trạng thái Approved/Processing nhưng không có PartnerRefundSource.", r.Amount);
                if (r.Status == PartnerRefundStatuses.Reversed && reversalExecs.Count == 0)
                    Add("RefundExec", "Refund Reversed thiếu execution đảo", "PartnerRefundRequest",
                        r.Id, r.PartnerId, $"Refund#{r.Id}",
                        "Trạng thái Reversed nhưng không có execution Reversal.", r.Amount);
            }
            foreach (var s in sources)
            {
                if (!srcPays.Contains(s.PaymentId))
                    Add("OrphanRefundSource", "Refund source trỏ phiếu thu không tồn tại",
                        "PartnerRefundSource", s.Id, null, $"RefundSource#{s.Id}",
                        $"RefundRequestId={s.RefundRequestId}, PaymentId={s.PaymentId} không tồn tại.", s.Amount);
            }

            // ---- 5. Sổ cái so với số suy ra theo partner (công nợ hóa đơn − legacy + điều chỉnh) ----
            var allPartnerIds = partners.Keys.ToList();
            var debtRows = GetDebt(null, null, null).Rows;
            foreach (var row in debtRows.Where(r => Math.Abs(r.ReconciliationDiff.GetValueOrDefault()) > Epsilon))
            {
                Add("LedgerMismatch", "Sổ cái lệch tổng hóa đơn + legacy + điều chỉnh",
                    "Partner", row.PartnerId, row.PartnerId, row.PartnerCode,
                    $"Ledger={row.LedgerOutstanding.ToString("N0", VndCulture)}đ, Invoice={row.InvoiceOutstanding.ToString("N0", VndCulture)}đ, " +
                    $"Legacy={row.UnattributedLegacy.ToString("N0", VndCulture)}đ, Adj={row.AdjustmentsNet.ToString("N0", VndCulture)}đ, chênh {row.ReconciliationDiff.GetValueOrDefault().ToString("N0", VndCulture)}đ.",
                    row.ReconciliationDiff);
            }

            // ---- 6. Phiếu thu Confirmed bị phân bổ vượt số tiền ----
            var confirmedPays = _context.PartnerPayments.AsNoTracking()
                .Where(p => !p.IsDeleted && p.Status == PartnerReceiptStatuses.Confirmed)
                .Select(p => new { p.Id, p.PartnerId, p.Amount, p.PaymentCode }).ToList();
            var cpIds = confirmedPays.Select(p => p.Id).ToList();
            if (cpIds.Count > 0)
            {
                var allocSum = _context.PartnerPaymentAllocations.AsNoTracking()
                    .Where(a => cpIds.Contains(a.PaymentId) && a.ReversedAt == null)
                    .GroupBy(a => a.PaymentId)
                    .Select(g => new { PaymentId = g.Key, Amount = g.Sum(a => a.Amount) })
                    .ToDictionary(x => x.PaymentId, x => x.Amount);
                var lotSum = _context.PartnerAdvanceLots.AsNoTracking()
                    .Where(l => l.PaymentId != null && cpIds.Contains(l.PaymentId.Value) && l.ReversedAt == null)
                    .GroupBy(l => l.PaymentId!.Value)
                    .Select(g => new { PaymentId = g.Key, Amount = g.Sum(l => l.OriginalAmount) })
                    .ToDictionary(x => x.PaymentId, x => x.Amount);
                var legSum = _context.PartnerDebtEntries.AsNoTracking()
                    .Where(e => (e.EntryType == PartnerDebtEntryTypes.Payment
                            || e.EntryType == PartnerDebtEntryTypes.Reversal)
                        && e.ReferenceType == "Payment" && cpIds.Contains((int)e.ReferenceId))
                    .GroupBy(e => (int)e.ReferenceId)
                    .Select(g => new { PaymentId = g.Key, Amount = g.Sum(e => -e.Amount) })
                    .ToDictionary(x => x.PaymentId, x => x.Amount);
                var resSum = _context.PartnerRefundSources.AsNoTracking()
                    .Where(s => cpIds.Contains(s.PaymentId))
                    .Join(_context.PartnerRefundRequests.AsNoTracking(),
                        s => s.RefundRequestId, r => r.Id, (s, r) => new { s, r })
                    .Where(x => x.r.Status == PartnerRefundStatuses.Approved
                        || x.r.Status == PartnerRefundStatuses.Processing
                        || x.r.Status == PartnerRefundStatuses.Succeeded)
                    .GroupBy(x => x.s.PaymentId)
                    .Select(g => new { PaymentId = g.Key, Amount = g.Sum(x => x.s.Amount) })
                    .ToDictionary(x => x.PaymentId, x => x.Amount);

                foreach (var p in confirmedPays)
                {
                    var used = allocSum.GetValueOrDefault(p.Id) + lotSum.GetValueOrDefault(p.Id)
                        + legSum.GetValueOrDefault(p.Id) + resSum.GetValueOrDefault(p.Id);
                    var unalloc = p.Amount - used;
                    if (unalloc < -Epsilon)
                        Add("ReceiptOverAllocated", "Phiếu thu phân bổ vượt số tiền",
                            "PartnerPayment", p.Id, p.PartnerId, p.PaymentCode,
                            $"Confirmed {p.Amount.ToString("N0", VndCulture)}đ nhưng đã dùng {used.ToString("N0", VndCulture)}đ — unallocated {unalloc.ToString("N0", VndCulture)}đ.", unalloc);
                }
            }

            // ---- 7. Hóa đơn Confirmed có outstanding âm (phân bổ vượt) ----
            var confirmedInvs = _context.PartnerInvoices.AsNoTracking()
                .Where(i => !i.IsDeleted && i.Status == PartnerInvoiceStatuses.Confirmed)
                .Select(i => new { i.Id, i.PartnerId, i.InvoiceCode, i.TotalAmount }).ToList();
            var ciIds = confirmedInvs.Select(i => i.Id).ToList();
            if (ciIds.Count > 0)
            {
                var invAlloc = _context.PartnerPaymentAllocations.AsNoTracking()
                    .Where(a => ciIds.Contains(a.InvoiceId) && a.ReversedAt == null)
                    .GroupBy(a => a.InvoiceId)
                    .Select(g => new { InvoiceId = g.Key, Amount = g.Sum(a => a.Amount) })
                    .ToDictionary(x => x.InvoiceId, x => x.Amount);
                var invDebits = _context.PartnerAdvanceTransactions.AsNoTracking()
                    .Where(t => t.InvoiceId != null && ciIds.Contains(t.InvoiceId.Value)
                        && (t.TxnType == PartnerAdvanceTxnTypes.Debit
                            || t.TxnType == PartnerAdvanceTxnTypes.Reversal))
                    .Select(t => new { t.Id, t.InvoiceId, t.TxnType, t.Amount, t.RelatedTxnId })
                    .ToList();
                var invReversed = invDebits.Where(t => t.TxnType == PartnerAdvanceTxnTypes.Reversal
                        && t.RelatedTxnId != null).Select(t => t.RelatedTxnId!.Value).ToHashSet();
                var invDebit = invDebits.Where(t => t.TxnType == PartnerAdvanceTxnTypes.Debit
                        && t.InvoiceId.HasValue && !invReversed.Contains(t.Id))
                    .GroupBy(t => t.InvoiceId!.Value)
                    .Select(g => new { InvoiceId = g.Key, Amount = g.Sum(t => -t.Amount) })
                    .ToDictionary(x => x.InvoiceId, x => x.Amount);

                foreach (var inv in confirmedInvs)
                {
                    var outstanding = inv.TotalAmount
                        - invAlloc.GetValueOrDefault(inv.Id) - invDebit.GetValueOrDefault(inv.Id);
                    if (outstanding < -Epsilon)
                        Add("InvoiceOverAllocated", "Hóa đơn phân bổ vượt tổng tiền",
                            "PartnerInvoice", inv.Id, inv.PartnerId, inv.InvoiceCode,
                            $"Total {inv.TotalAmount.ToString("N0", VndCulture)}đ nhưng đã phân bổ/dùng {(inv.TotalAmount - outstanding).ToString("N0", VndCulture)}đ — outstanding {outstanding.ToString("N0", VndCulture)}đ.", outstanding);
                }
            }

            // Sắp xếp: exception theo Partner trước, rồi theo loại check.
            return new PartnerReconciliationReport
            {
                CheckedPartnerCount = allPartnerIds.Count,
                Exceptions = exceptions
                    .OrderBy(e => e.PartnerId ?? int.MaxValue)
                    .ThenBy(e => e.Check).ThenBy(e => e.EntityId)
                    .ToList()
            };
        }
    }
}
