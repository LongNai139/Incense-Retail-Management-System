using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class OrderService : IOrderService
    {
        private readonly IOrderDAL _orderDAL;
        private readonly IVoucherService _voucherService;
        private readonly IInventoryService _inventoryService;
        private readonly ShopDbContext _context;
        private readonly ILogger<OrderService> _logger;

        public OrderService(IOrderDAL orderDAL, IVoucherService voucherService, IInventoryService inventoryService, ShopDbContext context, ILogger<OrderService> logger)
        {
            _orderDAL = orderDAL;
            _voucherService = voucherService;
            _inventoryService = inventoryService;
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Rollback transaction do service SỞ HỮU + detach toàn bộ tracked
        /// entities — database rollback không khôi phục EF Change Tracker,
        /// entity Order/OrderDetail/StockTransaction đã SaveChanges giữa chừng
        /// sẽ không còn trong tracker sau Clear().
        /// </summary>
        private void RollbackOwned(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction)
        {
            transaction.Rollback();
            _context.ChangeTracker.Clear();
        }

        public (int OrderId, string? ErrorMessage) InitOrder(
            string shippingName,
            string shippingPhone,
            string shippingAddress,
            List<CartItem> cart,
            int customerId = 0,
            int paymentMethod = OrderPaymentMethods.Cod,
            string? note = null,
            string? voucherCode = null,
            string? idempotencyKey = null,
            int? partnerId = null,
            int? actorId = null)
        {
            if (cart == null || cart.Count == 0)
                return (0, null);

            // Guard đơn đối tác: PartnerId và PaymentMethod phải đi cùng nhau,
            // đơn Partner không gắn Customer. Kiểm tra sớm trước khi mở transaction.
            var effectivePartnerId = partnerId is > 0 ? partnerId : (int?)null;
            if (effectivePartnerId.HasValue && paymentMethod != OrderPaymentMethods.Partner)
                return (0, "Đơn đối tác phải dùng phương thức thanh toán đối tác.");
            if (!effectivePartnerId.HasValue && paymentMethod == OrderPaymentMethods.Partner)
                return (0, "Phương thức thanh toán đối tác yêu cầu chọn đối tác hợp lệ.");
            if (effectivePartnerId.HasValue && customerId > 0)
                return (0, "Đơn đối tác không gắn khách hàng.");
            var partnerOrderError = effectivePartnerId.HasValue
                ? "Không tạo được đơn đối tác, vui lòng thử lại."
                : null;

            var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

            // Toàn bộ order + details + trừ kho + voucher phải atomic: fail giữa chừng
            // không để lại đơn thiếu chi tiết hay tồn kho lệch.
            // Trừ kho dùng UPDATE có điều kiện (Quantity >= needed) nên không cần
            // serializable — hai checkout tranh món cuối thì kẻ thua bị rollback.
            using var transaction = _context.Database.BeginTransaction();

            try
            {
                // Replay idempotent: cùng checkout key đã tạo đơn → trả lại đơn cũ,
                // không tạo đơn mới, không tăng UsedCount voucher lần nữa.
                if (key != null)
                {
                    var existingId = _context.Orders
                        .Where(o => o.IdempotencyKey == key)
                        .Select(o => o.Id)
                        .FirstOrDefault();
                    if (existingId > 0)
                        return (existingId, null);
                }

                // Đơn đối tác: khóa bản ghi Partner (UPDLOCK, HOLDLOCK) và bắt buộc
                // trạng thái Active — chống race với thao tác Suspend đối tác.
                Partner? partner = null;
                if (effectivePartnerId.HasValue)
                {
                    partner = _context.Partners
                        .FromSqlRaw("SELECT * FROM Partners WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", effectivePartnerId.Value)
                        .AsNoTracking()
                        .FirstOrDefault();
                    if (partner == null || partner.IsDeleted)
                    {
                        RollbackOwned(transaction);
                        return (0, "Đối tác không tồn tại.");
                    }
                    if (!string.Equals(partner.Status, "Active", StringComparison.OrdinalIgnoreCase))
                    {
                        RollbackOwned(transaction);
                        return (0, $"Đối tác {partner.PartnerCode} không ở trạng thái hoạt động.");
                    }
                }

                // Validate sản phẩm/tồn trước khi tạo đơn. Tồn kho (ProductInventories)
                // đã trừ ngay khi đặt hàng nên phản ánh cả các đơn đang chờ — không
                // cần trừ thêm "nhu cầu đơn chờ" như mô hình cũ.
                var requestedItems = cart
                    .GroupBy(i => i.ProductID)
                    .Select(g => new { ProductId = g.Key, Quantity = g.Sum(i => i.Quantity) })
                    .ToList();
                var productIds = requestedItems.Select(i => i.ProductId).ToList();

                var stockByProduct = _context.ProductInventories
                    .Where(i => productIds.Contains(i.ProductId))
                    .Select(i => new { i.ProductId, i.Quantity })
                    .ToList()
                    .ToDictionary(x => x.ProductId, x => x.Quantity);

                var productsById = _context.Products
                    .Where(p => productIds.Contains(p.Id))
                    .Select(p => new
                    {
                        p.Id,
                        p.ProductName,
                        p.IsDeleted,
                        p.SalePrice,
                        p.OriginalPrice,
                        p.DiscountPercent,
                        p.PriceAfterDiscount
                    })
                    .ToList()
                    .ToDictionary(p => p.Id);

                var shortages = new List<string>();
                foreach (var item in requestedItems)
                {
                    if (item.Quantity <= 0)
                    {
                        shortages.Add($"sản phẩm #{item.ProductId} có số lượng không hợp lệ");
                        continue;
                    }
                    if (!productsById.TryGetValue(item.ProductId, out var product) || product.IsDeleted)
                    {
                        shortages.Add($"sản phẩm #{item.ProductId} không còn bán");
                        continue;
                    }

                    var onHand = stockByProduct.GetValueOrDefault(item.ProductId);
                    if (item.Quantity > onHand)
                        shortages.Add($"{product.ProductName} (còn {onHand})");
                }

                if (shortages.Count > 0)
                {
                    RollbackOwned(transaction);
                    _logger.LogWarning("InitOrder: tồn kho không đủ cho giỏ hàng: {Shortages}", string.Join("; ", shortages));
                    return (0, $"Số lượng vượt tồn kho khả dụng: {string.Join("; ", shortages)}. Vui lòng điều chỉnh giỏ hàng.");
                }

                // Giá/tiền luôn lấy lại từ DB tại thời điểm đặt hàng — không tin
                // Price/TotalPrice đang nằm trong session cart (có thể cũ hoặc bị sửa).
                // Đơn đối tác dùng giá sỉ PartnerPrices (giá riêng → giá sỉ mặc định),
                // KHÔNG fallback giá bán lẻ; thiếu giá → từ chối toàn bộ đơn.
                Dictionary<int, decimal> priceByProduct;
                if (effectivePartnerId.HasValue)
                {
                    var partnerPrices = ResolvePartnerPrices(effectivePartnerId.Value, productIds, DateTime.Now);
                    var missingPriceNames = requestedItems
                        .Where(i => !partnerPrices.ContainsKey(i.ProductId))
                        .Select(i => productsById[i.ProductId].ProductName)
                        .ToList();
                    if (missingPriceNames.Count > 0)
                    {
                        RollbackOwned(transaction);
                        _logger.LogWarning("InitOrder: thiếu giá đối tác cho đơn partnerId={PartnerId}: {Products}",
                            effectivePartnerId.Value, string.Join("; ", missingPriceNames));
                        return (0, $"Sản phẩm chưa có giá đối tác hiệu lực: {string.Join(", ", missingPriceNames)}.");
                    }
                    priceByProduct = partnerPrices;
                }
                else
                {
                    priceByProduct = productsById.Values.ToDictionary(
                        p => p.Id,
                        p => ProductPricingRules.GetCustomerPrice(
                            p.SalePrice,
                            p.OriginalPrice,
                            p.DiscountPercent,
                            p.PriceAfterDiscount));
                }
                var pricedItems = requestedItems
                    .Select(i => new
                    {
                        i.ProductId,
                        i.Quantity,
                        UnitPrice = priceByProduct[i.ProductId]
                    })
                    .ToList();
                var total = pricedItems.Sum(i => i.UnitPrice * i.Quantity);

                // ── Xử lý voucher ─────────────────────────────────────────
                // Đơn đối tác không áp dụng voucher bán lẻ (chưa có cơ chế ưu đãi B2B).
                decimal discountAmount = 0;
                int? appliedVoucherId = null;
                string? appliedVoucherCode = null;

                if (!effectivePartnerId.HasValue && !string.IsNullOrWhiteSpace(voucherCode) && _voucherService != null)
                {
                    var result = _voucherService.Apply(voucherCode.Trim(), total);
                    if (result.Success)
                    {
                        discountAmount = result.DiscountAmount;
                        appliedVoucherId = result.Voucher?.Id;
                        appliedVoucherCode = result.Voucher?.Code;
                    }
                    // Voucher không hợp lệ → bỏ qua, không chặn đơn
                }
                // ──────────────────────────────────────────────────────────

                var order = new Order
                {
                    CustomerId = effectivePartnerId.HasValue ? 0 : customerId,
                    PartnerId = effectivePartnerId,
                    OrderDate = DateTime.Now,
                    TotalAmount = total,
                    Status = OrderStatuses.Pending,
                    ShippingName = shippingName.Trim(),
                    ShippingPhone = shippingPhone.Trim(),
                    ShippingAddress = shippingAddress.Trim(),
                    IsDeleted = false,
                    Note = note?.Trim(),
                    PaymentMethod = paymentMethod,
                    // COD và đơn đối tác đều khởi tạo Unpaid; đơn đối tác thu tiền
                    // qua phiếu thu Partner ở phase tài chính riêng.
                    PaymentStatus = paymentMethod == OrderPaymentMethods.Cod || effectivePartnerId.HasValue
                        ? OrderPaymentStatuses.Unpaid
                        : OrderPaymentStatuses.PendingVerification,

                    // Thông tin voucher
                    VoucherId = appliedVoucherId,
                    VoucherCode = appliedVoucherCode,
                    DiscountAmount = discountAmount,
                    FinalAmount = total - discountAmount,
                    IdempotencyKey = key
                };

                var orderID = _orderDAL.AddOrder(order);
                if (orderID <= 0)
                {
                    RollbackOwned(transaction);
                    return (0, null);
                }

                _orderDAL.AddOrderDetails(pricedItems.Select(item => new OrderDetail
                {
                    OrderId = orderID,
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice
                }));

                // Trừ kho NGAY khi đặt hàng (Option B), trong cùng transaction.
                // Idempotent theo ORDER-{id}: retry/double-submit không trừ lần hai.
                // Đơn đối tác ghi người thực hiện = actorId (nhân viên Admin), không phải customerId.
                var (deductOk, deductMessage) = _inventoryService.DeductInventory(
                    orderID, effectivePartnerId.HasValue ? actorId : customerId);
                if (!deductOk)
                {
                    RollbackOwned(transaction);
                    _logger.LogWarning("InitOrder: trừ kho thất bại cho đơn {OrderId}: {Message}", orderID, deductMessage);
                    return (0, $"Không thể đặt hàng: {deductMessage}");
                }

                // Tăng UsedCount trong cùng transaction — nếu voucher vừa hết lượt
                // (race giữa Apply và Use), rollback toàn bộ đơn thay vì để đơn
                // được giảm giá "miễn phí".
                if (appliedVoucherCode != null && !_voucherService!.Use(appliedVoucherCode))
                {
                    RollbackOwned(transaction);
                    _logger.LogWarning("InitOrder: voucher {Code} hết lượt sử dụng giữa chừng, rollback đơn", appliedVoucherCode);
                    return (0, "Mã giảm giá vừa hết lượt sử dụng. Vui lòng đặt lại đơn hoặc bỏ mã giảm giá.");
                }

                // Audit tạo đơn đối tác trong cùng transaction — append-only.
                if (effectivePartnerId.HasValue && partner != null)
                {
                    _context.PartnerAuditLogs.Add(new PartnerAuditLog
                    {
                        PartnerId = effectivePartnerId.Value,
                        ActorId = actorId ?? 0,
                        Action = "Partner.Order.Create",
                        EntityType = "Order",
                        EntityId = orderID,
                        AfterData = JsonSerializer.Serialize(new
                        {
                            OrderId = orderID,
                            PartnerCode = partner.PartnerCode,
                            order.FinalAmount
                        }),
                        Result = "Success",
                        CreatedTime = DateTime.Now
                    });
                }

                transaction.Commit();
                return (orderID, null);
            }
            catch (DbUpdateException ex)
            {
                // Race: request khác cùng key đã commit trước → trả lại đơn đó thay vì lỗi.
                RollbackOwned(transaction);
                if (key != null)
                {
                    var existingId = _context.Orders
                        .Where(o => o.IdempotencyKey == key)
                        .Select(o => o.Id)
                        .FirstOrDefault();
                    if (existingId > 0)
                        return (existingId, null);
                }
                _logger.LogWarning(ex, "InitOrder: DbUpdateException không resolve được idempotency key {Key}", key);
                return (0, partnerOrderError);
            }
            catch (Exception ex)
            {
                RollbackOwned(transaction);
                _logger.LogError(ex, "InitOrder failed: customerId={CustomerId}, partnerId={PartnerId}, paymentMethod={PaymentMethod}, items={ItemCount}",
                    customerId, effectivePartnerId, paymentMethod, cart.Count);
                return (0, partnerOrderError);
            }
        }

        /// <summary>
        /// Giá sỉ hiệu lực tại thời điểm <paramref name="now"/> cho từng sản phẩm:
        /// giá riêng của Partner trước, fallback giá sỉ mặc định (PartnerId NULL).
        /// Chỉ trả sản phẩm CÓ giá — sản phẩm thiếu không xuất hiện trong kết quả.
        /// </summary>
        private Dictionary<int, decimal> ResolvePartnerPrices(int partnerId, IReadOnlyCollection<int> productIds, DateTime now)
        {
            var rows = _context.PartnerPrices.AsNoTracking()
                .Where(p => !p.IsDeleted
                    && productIds.Contains(p.ProductId)
                    && (p.PartnerId == partnerId || p.PartnerId == null)
                    && p.EffectiveFrom <= now
                    && (p.EffectiveTo == null || p.EffectiveTo > now))
                .Select(p => new { p.ProductId, p.PartnerId, p.UnitPrice, p.EffectiveFrom })
                .ToList();

            var result = new Dictionary<int, decimal>();
            foreach (var productId in productIds.Distinct())
            {
                var own = rows.Where(p => p.ProductId == productId && p.PartnerId == partnerId)
                    .OrderByDescending(p => p.EffectiveFrom).FirstOrDefault();
                var fallback = rows.Where(p => p.ProductId == productId && p.PartnerId == null)
                    .OrderByDescending(p => p.EffectiveFrom).FirstOrDefault();
                var price = own ?? fallback;
                if (price != null)
                    result[productId] = price.UnitPrice;
            }
            return result;
        }

        public List<PartnerOrderPriceQuote> GetPartnerPriceQuotes(int partnerId, IReadOnlyCollection<int> productIds)
        {
            if (partnerId <= 0 || productIds == null || productIds.Count == 0)
                return new List<PartnerOrderPriceQuote>();

            var prices = ResolvePartnerPrices(partnerId, productIds, DateTime.Now);
            return productIds.Distinct()
                .Select(id => new PartnerOrderPriceQuote
                {
                    ProductId = id,
                    UnitPrice = prices.TryGetValue(id, out var price) ? price : (decimal?)null
                })
                .ToList();
        }

        public Order? GetOrder(int orderID) => _orderDAL.GetOrder(orderID);

        public List<Order> GetCustomerOrders(int customerId) => _orderDAL.GetList(customerId);

        public List<OrderDetail> GetOrderDetails(int orderID) => _orderDAL.GetOrderDetails(orderID);

        public bool MarkPaymentResult(
            int orderID,
            int paymentStatus,
            string? transactionNo,
            string? bankCode,
            string? responseCode,
            DateTime? paidAt,
            decimal? receivedAmount = null)
        {
            return _orderDAL.UpdatePaymentResult(
                orderID,
                paymentStatus,
                transactionNo,
                bankCode,
                responseCode,
                paidAt,
                receivedAmount);
        }
    }
}
