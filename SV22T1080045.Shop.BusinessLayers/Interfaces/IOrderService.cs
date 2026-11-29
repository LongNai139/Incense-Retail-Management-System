using SV22T1080045.Shop.Abstractions.Models;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface IOrderService
    {
        /// <summary>
        /// Tạo đơn hàng. Trả về (OrderId, ErrorMessage):
        /// OrderId > 0 = thành công; OrderId <= 0 = thất bại, ErrorMessage có thể chứa lý do cụ thể
        /// (ví dụ voucher hết lượt, sản phẩm thiếu giá đối tác), null = lỗi chung.
        /// Đơn đối tác: partnerId > 0 bắt buộc kèm paymentMethod = OrderPaymentMethods.Partner,
        /// CustomerId = 0, giá lấy từ PartnerPrices (không fallback giá lẻ, không voucher).
        /// </summary>
        (int OrderId, string? ErrorMessage) InitOrder(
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
            int? actorId = null);

        /// <summary>
        /// Tra giá sỉ hiệu lực (PartnerPrices) cho danh sách sản phẩm của một Partner —
        /// dùng cho màn hình tạo đơn. UnitPrice = null nghĩa là sản phẩm chưa có giá
        /// riêng lẫn giá sỉ mặc định còn hiệu lực.
        /// </summary>
        List<PartnerOrderPriceQuote> GetPartnerPriceQuotes(int partnerId, IReadOnlyCollection<int> productIds);

        Order? GetOrder(int orderID);
        List<Order> GetCustomerOrders(int customerId);
        List<OrderDetail> GetOrderDetails(int orderID);
        bool MarkPaymentResult(
            int orderID,
            int paymentStatus,
            string? transactionNo,
            string? bankCode,
            string? responseCode,
            DateTime? paidAt,
            decimal? receivedAmount = null);
    }
}
