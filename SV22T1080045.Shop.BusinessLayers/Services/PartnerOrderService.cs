using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions;
using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.Abstractions.Models;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.Models;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Tạo đơn đối tác (bán sỉ) — Phase 2. Chỉ dựng dữ liệu form và chuyển tiếp
    /// sang OrderService.InitOrder; mọi quy tắc giá/trạng thái/transaction nằm ở đó.
    /// </summary>
    public class PartnerOrderService : IPartnerOrderService
    {
        private readonly IOrderService _orderService;
        private readonly IPartnerService _partnerService;
        private readonly ShopDbContext _context;

        public PartnerOrderService(IOrderService orderService, IPartnerService partnerService, ShopDbContext context)
        {
            _orderService = orderService;
            _partnerService = partnerService;
            _context = context;
        }

        public PartnerOrderFormData? GetFormData(int partnerId)
        {
            var partner = _partnerService.GetPartner(partnerId);
            if (partner == null || !string.Equals(partner.Status, "Active", StringComparison.OrdinalIgnoreCase))
                return null;

            var products = _context.Products.AsNoTracking()
                .Where(p => !p.IsDeleted)
                .OrderBy(p => p.ProductName)
                .Select(p => new
                {
                    p.Id,
                    p.ProductName,
                    Stock = p.Inventory != null ? p.Inventory.Quantity : 0,
                    UnitName = p.Unit != null ? p.Unit.UnitName : null
                })
                .ToList();

            var quotes = _orderService
                .GetPartnerPriceQuotes(partnerId, products.Select(p => p.Id).ToList())
                .ToDictionary(q => q.ProductId);

            return new PartnerOrderFormData
            {
                Partner = partner,
                Lines = products.Select(p => new PartnerOrderFormLine
                {
                    ProductId = p.Id,
                    ProductName = p.ProductName,
                    UnitName = p.UnitName,
                    StockQuantity = p.Stock,
                    UnitPrice = quotes.TryGetValue(p.Id, out var q) ? q.UnitPrice : null
                }).ToList()
            };
        }

        public (bool Success, string Message, int OrderId) CreateOrder(PartnerOrderSubmitInput input, int actorId)
        {
            if (actorId <= 0)
                return (false, "Không xác định được người thực hiện.", 0);
            if (input == null || input.PartnerId <= 0)
                return (false, "Đối tác không hợp lệ.", 0);

            var partner = _partnerService.GetPartner(input.PartnerId);
            if (partner == null)
                return (false, "Đối tác không tồn tại.", 0);

            var items = (input.Items ?? new List<PartnerOrderItemInput>())
                .Where(i => i != null && i.ProductId > 0 && i.Quantity > 0)
                .GroupBy(i => i.ProductId)
                .Select(g => new CartItem
                {
                    ProductID = g.Key,
                    Quantity = g.Sum(i => i.Quantity)
                })
                .ToList();
            if (items.Count == 0)
                return (false, "Chưa chọn sản phẩm nào.", 0);

            // Thông tin giao hàng mặc định lấy từ hồ sơ đối tác khi form bỏ trống.
            var shippingName = string.IsNullOrWhiteSpace(input.ShippingName) ? partner.CompanyName : input.ShippingName;
            var shippingPhone = string.IsNullOrWhiteSpace(input.ShippingPhone)
                ? PhoneNumberHelper.NormalizeVietnameseMobile(partner.Phone ?? "")
                : PhoneNumberHelper.NormalizeVietnameseMobile(input.ShippingPhone);
            var shippingAddress = string.IsNullOrWhiteSpace(input.ShippingAddress)
                ? partner.Address ?? ""
                : input.ShippingAddress;

            var (orderId, error) = _orderService.InitOrder(
                shippingName,
                shippingPhone,
                shippingAddress,
                items,
                customerId: 0,
                paymentMethod: OrderPaymentMethods.Partner,
                note: input.Note,
                voucherCode: null,
                idempotencyKey: input.IdempotencyKey,
                partnerId: input.PartnerId,
                actorId: actorId);

            if (orderId <= 0)
                return (false, error ?? "Không tạo được đơn đối tác.", 0);

            return (true, $"Đã tạo đơn đối tác {OrderStatusLabels.FormatOrderCode(orderId)}.", orderId);
        }
    }
}
