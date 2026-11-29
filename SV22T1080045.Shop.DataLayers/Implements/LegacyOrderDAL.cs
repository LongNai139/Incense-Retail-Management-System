using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Legacy;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    /// <summary>
    /// Truy vấn đơn hàng mọi ngày cho workflow quản trị đơn legacy.
    /// Tái sử dụng StockTransactions (ORDER-{id} / ORDER-{id}-RETURN) làm bằng
    /// chứng trừ/hoàn kho — không tạo ledger thứ hai.
    /// </summary>
    public class LegacyOrderDAL : ILegacyOrderDAL
    {
        private readonly ShopDbContext _context;

        public LegacyOrderDAL(ShopDbContext context)
        {
            _context = context;
        }

        public LegacyOrderSearchResult Search(
            string? keyword,
            int? status,
            DateTime? fromDate,
            DateTime? toDate,
            int page,
            int pageSize)
        {
            pageSize = Math.Clamp(pageSize, 1, 100);
            page = Math.Max(1, page);

            var query = _context.Orders.AsNoTracking().Where(o => !o.IsDeleted);

            if (status.HasValue)
                query = query.Where(o => o.Status == status.Value);
            if (fromDate.HasValue)
                query = query.Where(o => o.OrderDate >= fromDate.Value.Date);
            if (toDate.HasValue)
                query = query.Where(o => o.OrderDate < toDate.Value.Date.AddDays(1));

            var normalizedKeyword = keyword?.Trim();
            if (!string.IsNullOrWhiteSpace(normalizedKeyword))
            {
                // Hỗ trợ "TH000123" / "#TH000123" → tra theo Id
                var codeText = normalizedKeyword.StartsWith("#", StringComparison.Ordinal)
                    ? normalizedKeyword[1..]
                    : normalizedKeyword;
                if (codeText.StartsWith("TH", StringComparison.OrdinalIgnoreCase))
                    codeText = codeText[2..];
                var hasOrderId = int.TryParse(codeText.TrimStart('0'), out var orderId) && orderId > 0;

                query = query.Where(o =>
                    (hasOrderId && o.Id == orderId) ||
                    o.ShippingName.Contains(normalizedKeyword) ||
                    o.ShippingPhone.Contains(normalizedKeyword) ||
                    _context.Customers.Any(c => c.Id == o.CustomerId && !c.IsDeleted &&
                        ((c.CustomerName != null && c.CustomerName.Contains(normalizedKeyword)) ||
                         (c.Phone != null && c.Phone.Contains(normalizedKeyword)))));
            }

            var totalCount = query.Count();
            var orders = query
                .OrderByDescending(o => o.OrderDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            var items = BuildListItems(orders);
            return new LegacyOrderSearchResult
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public LegacyOrderDetail? GetDetail(int orderId)
        {
            var order = _context.Orders.AsNoTracking()
                .FirstOrDefault(o => o.Id == orderId && !o.IsDeleted);
            if (order == null)
                return null;

            var item = BuildListItems(new List<DomainModels.Order> { order }).Single();

            var lines = (from d in _context.OrderDetails.AsNoTracking()
                         join p in _context.Products.AsNoTracking() on d.ProductId equals p.Id into pg
                         from p in pg.DefaultIfEmpty()
                         where d.OrderId == orderId
                         select new LegacyOrderItem
                         {
                             ProductName = p != null ? p.ProductName : "",
                             Quantity = d.Quantity,
                             UnitPrice = d.UnitPrice
                         }).ToList();

            var history = (from l in _context.OrderActionLogs.AsNoTracking()
                           join c in _context.Customers.AsNoTracking() on l.OperatorId equals (int?)c.Id into cg
                           from c in cg.DefaultIfEmpty()
                           where l.OrderId == orderId
                           orderby l.CreatedTime descending
                           select new LegacyOrderActionLog
                           {
                               Id = l.Id,
                               Action = l.Action,
                               PreviousStatus = l.PreviousStatus,
                               NewStatus = l.NewStatus,
                               OperatorId = l.OperatorId,
                               OperatorName = c != null ? c.CustomerName : null,
                               Reason = l.Reason,
                               Details = l.Details,
                               CreatedTime = l.CreatedTime
                           }).ToList();

            return new LegacyOrderDetail
            {
                Order = item,
                ShippingName = order.ShippingName,
                ShippingPhone = order.ShippingPhone,
                ShippingAddress = order.ShippingAddress,
                Note = order.Note,
                PaymentTransactionNo = order.PaymentTransactionNo,
                PaidAt = order.PaidAt,
                Items = lines,
                History = history
            };
        }

        private List<LegacyOrderListItem> BuildListItems(List<DomainModels.Order> orders)
        {
            if (orders.Count == 0)
                return new List<LegacyOrderListItem>();

            var orderIds = orders.Select(o => o.Id).ToList();
            var customerIds = orders.Where(o => o.CustomerId > 0).Select(o => o.CustomerId).Distinct().ToList();

            var customers = _context.Customers.AsNoTracking()
                .Where(c => customerIds.Contains(c.Id))
                .ToDictionary(c => c.Id);

            // Cờ trừ/hoàn kho theo StockTransactions (nguồn sự thật duy nhất).
            // ReferenceNumber dạng ORDER-{id} / ORDER-{id}-RETURN → match bằng IN-list.
            var exportRefs = orderIds.Select(id => $"ORDER-{id}").ToList();
            var returnRefs = orderIds.Select(id => $"ORDER-{id}-RETURN").ToList();
            var stockRefs = _context.StockTransactions.AsNoTracking()
                .Where(t => !t.IsDeleted &&
                    (t.TransactionType == StockTransactionTypes.Export || t.TransactionType == StockTransactionTypes.Return) &&
                    ((t.ReferenceNumber != null && exportRefs.Contains(t.ReferenceNumber)) ||
                     (t.ReferenceNumber != null && returnRefs.Contains(t.ReferenceNumber))))
                .Select(t => new { t.ReferenceNumber, t.TransactionType })
                .ToList();

            var deductedIds = new HashSet<int>();
            var restoredIds = new HashSet<int>();
            foreach (var t in stockRefs)
            {
                if (t.ReferenceNumber == null) continue;
                if (t.TransactionType == StockTransactionTypes.Export &&
                    int.TryParse(t.ReferenceNumber.StartsWith("ORDER-") ? t.ReferenceNumber[6..] : "", out var id))
                    deductedIds.Add(id);
                else if (t.TransactionType == StockTransactionTypes.Return &&
                         t.ReferenceNumber.StartsWith("ORDER-") && t.ReferenceNumber.EndsWith("-RETURN") &&
                         int.TryParse(t.ReferenceNumber[6..^7], out var rid))
                    restoredIds.Add(rid);
            }

            var debtRows = _context.CustomerDebts.AsNoTracking()
                .Where(d => !d.IsDeleted && d.OrderId.HasValue && orderIds.Contains(d.OrderId.Value))
                .Select(d => new { OrderId = d.OrderId!.Value, d.DebtAmount, d.PaidAmount, d.ClosedAmount })
                .ToList();
            var debtOrderIds = debtRows.Select(d => d.OrderId).ToHashSet();
            var debts = debtRows
                .GroupBy(d => d.OrderId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.DebtAmount - x.PaidAmount - x.ClosedAmount));

            var codReceipts = _context.CODReceipts.AsNoTracking()
                .Where(r => orderIds.Contains(r.OrderId))
                .Select(r => new { r.OrderId, r.Status })
                .ToList()
                .GroupBy(r => r.OrderId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Status).ToList());

            var itemCounts = _context.OrderDetails.AsNoTracking()
                .Where(d => orderIds.Contains(d.OrderId))
                .GroupBy(d => d.OrderId)
                .Select(g => new { OrderId = g.Key, Qty = g.Sum(x => x.Quantity) })
                .ToDictionary(x => x.OrderId, x => x.Qty);

            return orders.Select(o =>
            {
                var customer = o.CustomerId > 0 ? customers.GetValueOrDefault(o.CustomerId) : null;
                var finalAmount = o.FinalAmount > 0
                    ? o.FinalAmount
                    : Math.Max(0, o.TotalAmount - o.DiscountAmount);
                var debtRemaining = debts.GetValueOrDefault(o.Id);
                var receipts = codReceipts.GetValueOrDefault(o.Id) ?? new List<string>();

                return new LegacyOrderListItem
                {
                    Id = o.Id,
                    OrderCode = $"#TH{o.Id:D6}",
                    OrderDate = o.OrderDate,
                    CustomerName = customer?.CustomerName ?? (!string.IsNullOrWhiteSpace(o.ShippingName) ? o.ShippingName : "Guest"),
                    CustomerPhone = customer?.Phone ?? (!string.IsNullOrWhiteSpace(o.ShippingPhone) ? o.ShippingPhone : ""),
                    IsGuest = o.PartnerId == null && (customer == null || o.CustomerId <= 0),
                    Status = o.Status,
                    PaymentMethod = o.PaymentMethod,
                    PaymentStatus = o.PaymentStatus,
                    FinalAmount = finalAmount,
                    ItemCount = itemCounts.GetValueOrDefault(o.Id),
                    HasDeduction = deductedIds.Contains(o.Id),
                    HasRestoration = restoredIds.Contains(o.Id),
                    HasDebt = debtOrderIds.Contains(o.Id),
                    DebtRemaining = Math.Max(0, debtRemaining),
                    CodPendingCount = receipts.Count(s => s == CODReceiptStatuses.Pending),
                    CodVerifiedCount = receipts.Count(s => s == CODReceiptStatuses.Verified),
                    Warnings = new List<string>()
                };
            }).ToList();
        }
    }
}
