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

        public (int OrderId, string? ErrorMessage) InitOrder(
            string shippingName,
            string shippingPhone,
            string shippingAddress,
            List<CartItem> cart,
            int customerId = 0,
            int paymentMethod = OrderPaymentMethods.Cod,
            string? note = null,
            string? voucherCode = null,
            string? idempotencyKey = null)
        {
            if (cart == null || cart.Count == 0)
                return (0, null);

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
                    transaction.Rollback();
                    _logger.LogWarning("InitOrder: tồn kho không đủ cho giỏ hàng: {Shortages}", string.Join("; ", shortages));
                    return (0, $"Số lượng vượt tồn kho khả dụng: {string.Join("; ", shortages)}. Vui lòng điều chỉnh giỏ hàng.");
                }

                // Giá/tiền luôn lấy lại từ DB tại thời điểm đặt hàng — không tin
                // Price/TotalPrice đang nằm trong session cart (có thể cũ hoặc bị sửa).
                var priceByProduct = productsById.Values.ToDictionary(
                    p => p.Id,
                    p => ProductPricingRules.GetCustomerPrice(
                        p.SalePrice,
                        p.OriginalPrice,
                        p.DiscountPercent,
                        p.PriceAfterDiscount));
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
                decimal discountAmount = 0;
                int? appliedVoucherId = null;
                string? appliedVoucherCode = null;

                if (!string.IsNullOrWhiteSpace(voucherCode) && _voucherService != null)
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
                    CustomerId = customerId,
                    OrderDate = DateTime.Now,
                    TotalAmount = total,
                    Status = OrderStatuses.Pending,
                    ShippingName = shippingName.Trim(),
                    ShippingPhone = shippingPhone.Trim(),
                    ShippingAddress = shippingAddress.Trim(),
                    IsDeleted = false,
                    Note = note?.Trim(),
                    PaymentMethod = paymentMethod,
                    PaymentStatus = paymentMethod == OrderPaymentMethods.Cod ? OrderPaymentStatuses.Unpaid : OrderPaymentStatuses.PendingVerification,

                    // Voucher
                    VoucherId = appliedVoucherId,
                    VoucherCode = appliedVoucherCode,
                    DiscountAmount = discountAmount,
                    FinalAmount = total - discountAmount,
                    IdempotencyKey = key
                };

                var orderID = _orderDAL.AddOrder(order);
                if (orderID <= 0)
                {
                    transaction.Rollback();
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
                var (deductOk, deductMessage) = _inventoryService.DeductInventory(orderID, customerId);
                if (!deductOk)
                {
                    transaction.Rollback();
                    _logger.LogWarning("InitOrder: trừ kho thất bại cho đơn {OrderId}: {Message}", orderID, deductMessage);
                    return (0, $"Không thể đặt hàng: {deductMessage}");
                }

                // Tăng UsedCount trong cùng transaction — nếu voucher vừa hết lượt
                // (race giữa Apply và Use), rollback toàn bộ đơn thay vì để đơn
                // được giảm giá "miễn phí".
                if (appliedVoucherCode != null && !_voucherService!.Use(appliedVoucherCode))
                {
                    transaction.Rollback();
                    _logger.LogWarning("InitOrder: voucher {Code} hết lượt sử dụng giữa chừng, rollback đơn", appliedVoucherCode);
                    return (0, "Mã giảm giá vừa hết lượt sử dụng. Vui lòng đặt lại đơn hoặc bỏ mã giảm giá.");
                }

                transaction.Commit();
                return (orderID, null);
            }
            catch (DbUpdateException ex)
            {
                // Race: request khác cùng key đã commit trước → trả lại đơn đó thay vì lỗi.
                transaction.Rollback();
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
                return (0, null);
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                _logger.LogError(ex, "InitOrder failed: customerId={CustomerId}, paymentMethod={PaymentMethod}, items={ItemCount}",
                    customerId, paymentMethod, cart.Count);
                return (0, null);
            }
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
