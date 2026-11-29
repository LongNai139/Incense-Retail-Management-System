using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Staff;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    public class StaffDAL : IStaffDAL
    {
        private const int RecentProductRowLimit = 300;

        private readonly ShopDbContext _context;

        public StaffDAL(ShopDbContext context)
        {
            _context = context;
        }

        public StaffOrderDashboardData GetOrderDashboardData(DateTime now)
        {
            var today = now.Date;
            var tomorrow = today.AddDays(1);
            var orders = _context.Orders.AsNoTracking()
                .Where(order => !order.IsDeleted && order.OrderDate >= today && order.OrderDate < tomorrow);
            return new StaffOrderDashboardData
            {
                NewOrdersToday = orders.Count(order => order.Status == OrderStatuses.Pending),
                ProcessingOrders = orders.Count(order => order.Status == OrderStatuses.Pending || order.Status == OrderStatuses.Preparing),
                OrdersToDeliver = orders.Count(order => order.Status == OrderStatuses.Delivering),
                RecentOrders = GetTodayOrders(8),
                PendingTooLongOrders = GetTodayOrders(5, status: 1, orderBefore: now.AddHours(-2)),
                FailedDeliveryOrders = GetTodayOrders(5, status: -1)
            };
        }

        public List<StaffProductData> GetLowStockProducts(int take, out int totalCount)
        {
            var query = _context.Products.AsNoTracking().Where(p => !p.IsDeleted &&
                (p.Inventory != null ? p.Inventory.Quantity : 0) > 0 &&
                (p.Inventory != null ? p.Inventory.Quantity : 0) <=
                    (p.Inventory != null ? p.Inventory.LowStockThreshold : 5));
            totalCount = query.Count();
            return query.OrderBy(p => p.Inventory != null ? p.Inventory.Quantity : 0)
                .ThenBy(p => p.ProductName).Take(Math.Clamp(take, 0, 100))
                .Select(p => new StaffProductData
                {
                    Id = p.Id,
                    ProductName = p.ProductName,
                    CategoryName = p.Category != null ? p.Category.CategoryName : "Chua phan loai",
                    UnitName = p.Unit != null ? p.Unit.UnitName : "",
                    Quantity = p.Inventory != null ? p.Inventory.Quantity : 0,
                    SoldCount = p.SoldCount ?? 0,
                    PriceAfterDiscount = p.PriceAfterDiscount,
                    Origin = p.Origin
                }).ToList();
        }

        /// <summary>Đơn của NGÀY HÔM NAY (lọc ngay trong SQL), mới nhất trước, kèm danh sách món.</summary>
        public List<StaffOrderData> GetTodayOrders(int take, string? keyword = null, int? status = null, DateTime? orderBefore = null)
        {
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);
            var query = from o in _context.Orders
                        join c in _context.Customers on o.CustomerId equals c.Id into customerGroup
                        from c in customerGroup.DefaultIfEmpty()
                        where !o.IsDeleted &&
                            ((o.OrderDate >= today && o.OrderDate < tomorrow) ||
                             _context.CustomerDebts.Any(d => d.OrderId == o.Id && !d.IsDeleted && d.PaidAmount < d.DebtAmount) ||
                             (o.PaymentMethod == OrderPaymentMethods.QrTransfer && o.PaymentStatus == OrderPaymentStatuses.PendingVerification))
                        select new { Order = o, Customer = c };
            if (status.HasValue)
                query = query.Where(item => item.Order.Status == status.Value);
            if (orderBefore.HasValue)
                query = query.Where(item => item.Order.OrderDate <= orderBefore.Value);
            var normalizedKeyword = keyword?.Trim();
            if (!string.IsNullOrWhiteSpace(normalizedKeyword))
            {
                var orderCode = normalizedKeyword.StartsWith("#TH", StringComparison.OrdinalIgnoreCase)
                    ? normalizedKeyword[3..].TrimStart('0') : normalizedKeyword;
                var hasOrderId = int.TryParse(orderCode, out var orderId);
                query = query.Where(item =>
                    (hasOrderId && item.Order.Id == orderId) ||
                    (item.Customer != null && ((item.Customer.CustomerName != null && item.Customer.CustomerName.Contains(normalizedKeyword)) ||
                        (item.Customer.Phone != null && item.Customer.Phone.Contains(normalizedKeyword)))) ||
                    (item.Order.ShippingName != null && item.Order.ShippingName.Contains(normalizedKeyword)) ||
                    (item.Order.ShippingPhone != null && item.Order.ShippingPhone.Contains(normalizedKeyword)));
            }
            var orders = query.OrderByDescending(item => item.Order.OrderDate)
                          .Take(Math.Clamp(take, 1, 500))
                          .Select(item => new StaffOrderData
                          {
                              Id = item.Order.Id,
                              OrderDate = item.Order.OrderDate,
                              TotalAmount = item.Order.TotalAmount,
                              FinalAmount = item.Order.FinalAmount > 0
                                  ? item.Order.FinalAmount
                                  : Math.Max(0, item.Order.TotalAmount - item.Order.DiscountAmount),
                              Status = item.Order.Status,
                              PaymentMethod = item.Order.PaymentMethod,
                              PaymentStatus = item.Order.PaymentStatus,
                              PaymentTransactionNo = item.Order.PaymentTransactionNo,
                              PaidAt = item.Order.PaidAt,
                              PaidAmount = item.Order.PaymentStatus == OrderPaymentStatuses.Paid
                                  ? (item.Order.FinalAmount > 0 ? item.Order.FinalAmount : Math.Max(0, item.Order.TotalAmount - item.Order.DiscountAmount))
                                  : 0,
                              RemainingAmount = item.Order.PaymentStatus == OrderPaymentStatuses.Paid
                                  ? 0
                                  : (item.Order.FinalAmount > 0 ? item.Order.FinalAmount : Math.Max(0, item.Order.TotalAmount - item.Order.DiscountAmount)),
                              CustomerName = item.Customer != null && !string.IsNullOrWhiteSpace(item.Customer.CustomerName)
                                  ? item.Customer.CustomerName
                                  : (!string.IsNullOrWhiteSpace(item.Order.ShippingName) ? item.Order.ShippingName : "Guest"),
                              CustomerPhone = item.Customer != null && !string.IsNullOrWhiteSpace(item.Customer.Phone)
                                  ? item.Customer.Phone
                                  : (!string.IsNullOrWhiteSpace(item.Order.ShippingPhone) ? item.Order.ShippingPhone : ""),
                              ShippingAddress = item.Order.ShippingAddress,
                              IsGuest = item.Order.PartnerId == null && (item.Customer == null || item.Order.CustomerId <= 0)
                          }).ToList();

            var orderIds = orders.Select(o => o.Id).ToArray();
            if (orderIds.Length > 0)
            {
                var debts = _context.CustomerDebts.AsNoTracking()
                    .Where(d => !d.IsDeleted && d.OrderId.HasValue && orderIds.Contains(d.OrderId.Value))
                    .Select(d => new { d.Id, OrderId = d.OrderId!.Value, d.DebtAmount, d.PaidAmount, d.ClosedAmount })
                    .ToList();
                foreach (var order in orders)
                {
                    var debt = debts.FirstOrDefault(d => d.OrderId == order.Id);
                    if (debt == null)
                        continue;
                    order.CustomerDebtId = debt.Id;
                    order.PaidAmount = debt.PaidAmount;
                    order.RemainingAmount = Math.Max(0, debt.DebtAmount - debt.PaidAmount - debt.ClosedAmount);
                    order.PaymentStatus = order.RemainingAmount <= 0 ? 1 : debt.PaidAmount > 0 ? 3 : 0;
                }
                var debtIds = debts.Select(d => d.Id).ToArray();
                if (debtIds.Length > 0)
                {
                    var history = _context.CustomerDebtTransactions.AsNoTracking()
                        .Where(t => !t.IsDeleted && debtIds.Contains(t.CustomerDebtId))
                        .OrderByDescending(t => t.TransactionDate)
                        .Select(t => new
                        {
                            t.CustomerDebtId,
                            t.TransactionType,
                            t.Amount,
                            t.BalanceAfter,
                            t.Reference,
                            t.Description,
                            t.TransactionDate
                        })
                        .ToList();
                    foreach (var order in orders)
                    {
                        var debt = debts.FirstOrDefault(d => d.OrderId == order.Id);
                        if (debt == null)
                            continue;
                        order.DebtTransactions = history.Where(t => t.CustomerDebtId == debt.Id)
                            .Select(t => new StaffDebtTransactionData
                            {
                                TransactionType = t.TransactionType,
                                Amount = t.Amount,
                                BalanceAfter = t.BalanceAfter,
                                Reference = t.Reference,
                                Description = t.Description,
                                TransactionDate = t.TransactionDate
                            }).ToList();
                    }
                }
            }
            var items = orderIds.Length == 0
                ? new List<StaffOrderItemData>()
                : _context.OrderDetails
                    .Include(d => d.Product)
                    .Where(d => orderIds.Contains(d.OrderId))
                    .Select(d => new StaffOrderItemData
                    {
                        OrderId = d.OrderId,
                        ProductName = d.Product != null ? d.Product.ProductName : "",
                        Quantity = d.Quantity,
                        UnitPrice = d.UnitPrice
                    })
                    .ToList();

            foreach (var order in orders)
            {
                order.Items = items.Where(i => i.OrderId == order.Id).ToList();
                order.ItemCount = order.Items.Sum(i => i.Quantity);
            }

            return orders;
        }

        /// <summary>
        /// Một trang sản phẩm (tìm kiếm, sắp xếp, phân trang đều chạy trong SQL).
        /// Trả về cả số trang thực tế sau khi kẹp (clamp) về khoảng hợp lệ.
        /// </summary>
        public StaffProductPageData QueryProducts(string? keyword, int page, int pageSize)
        {
            if (pageSize < 1)
                pageSize = 12;

            var query = _context.Products
                .AsNoTracking()
                .Where(p => !p.IsDeleted);

            var kw = keyword?.Trim();
            if (!string.IsNullOrEmpty(kw))
            {
                query = query.Where(p =>
                    p.ProductName.Contains(kw) ||
                    (p.Category != null && p.Category.CategoryName.Contains(kw)) ||
                    (p.Origin != null && p.Origin.Contains(kw)));
            }

            var totalCount = query.Count();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            var currentPage = Math.Clamp(page, 1, totalPages);

            var items = query
                .Select(p => new StaffProductData
                {
                    Id = p.Id,
                    ProductName = p.ProductName,
                    CategoryName = p.Category != null ? p.Category.CategoryName : "Chua phan loai",
                    UnitName = p.Unit != null ? p.Unit.UnitName : "",
                    Quantity = p.Inventory != null ? p.Inventory.Quantity : 0,
                    SoldCount = p.SoldCount ?? 0,
                    PriceAfterDiscount = p.PriceAfterDiscount,
                    Origin = p.Origin
                })
                .OrderBy(p => p.Quantity <= 0 ? 0 : p.Quantity < 5 ? 1 : 2)
                .ThenBy(p => p.Quantity)
                .ThenBy(p => p.ProductName)
                .Skip((currentPage - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return new StaffProductPageData { Items = items, TotalCount = totalCount, Page = currentPage, PageSize = pageSize };
        }

        /// <summary>Khách mua gần đây nhất, kèm tối đa 3 sản phẩm gần đây của mỗi người.</summary>
        public List<StaffCustomerData> GetRecentCustomers(int take)
        {
            var customers = (from c in _context.Customers
                             join o in _context.Orders on c.Id equals o.CustomerId into orderGroup
                             from o in orderGroup.DefaultIfEmpty()
                             where !c.IsDeleted &&
                                 ((c.RoleEntity != null && c.RoleEntity.Name == CustomerRoles.Customer) ||
                                  (c.RoleEntity == null && c.Role == CustomerRoles.Customer))
                             group o by new { c.Id, c.CustomerName, c.Phone, c.Email } into g
                             select new StaffCustomerData
                             {
                                 Id = g.Key.Id,
                                 CustomerName = g.Key.CustomerName,
                                 Phone = g.Key.Phone,
                                 Email = g.Key.Email,
                                 OrderCount = g.Count(x => x != null && !x.IsDeleted),
                                 LastOrderDate = g.Where(x => x != null && !x.IsDeleted).Max(x => (DateTime?)x.OrderDate)
                             })
                            .OrderByDescending(c => c.LastOrderDate)
                            .Take(take)
                            .ToList();

            var customerIds = customers.Select(c => c.Id).ToArray();

            // Giới hạn số dòng đọc về (trước đây không giới hạn: khách mua nhiều sẽ kéo cả lịch sử).
            var recentProducts = customerIds.Length == 0
                ? new List<(int CustomerId, string ProductName)>()
                : (from o in _context.Orders
                   join d in _context.OrderDetails on o.Id equals d.OrderId
                   join p in _context.Products on d.ProductId equals p.Id
                   where !o.IsDeleted && customerIds.Contains(o.CustomerId)
                   orderby o.OrderDate descending
                   select new { o.CustomerId, p.ProductName })
                    .Take(RecentProductRowLimit)
                    .AsEnumerable()
                    .Select(x => (x.CustomerId, x.ProductName))
                    .ToList();

            foreach (var customer in customers)
            {
                customer.RecentProducts = recentProducts
                    .Where(p => p.CustomerId == customer.Id)
                    .Select(p => p.ProductName)
                    .Distinct()
                    .Take(3)
                    .ToList();
            }

            return customers;
        }

        public bool UpdateOrderStatus(int orderId, int status, bool ignoreOrderDate = false)
        {
            // Atomic forward-only transition: chỉ cho phép chuyển sang trạng thái lớn hơn.
            // Ngăn lùi trạng thái (trừ kho 2 lần) và race giữa 2 request đồng thời.
            // ignoreOrderDate = true chỉ dùng cho workflow đơn legacy (PR-4);
            // luồng Staff thường vẫn giới hạn đơn trong ngày.
            var query = _context.Orders
                .Where(o => o.Id == orderId
                    && !o.IsDeleted
                    && o.Status < status);
            if (!ignoreOrderDate)
            {
                var today = DateTime.Today;
                var tomorrow = today.AddDays(1);
                query = query.Where(o => o.OrderDate >= today && o.OrderDate < tomorrow);
            }
            return query.ExecuteUpdate(s => s.SetProperty(o => o.Status, status)) > 0;
        }

    }
}
