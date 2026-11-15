using SV22T1080045.Shop.Abstractions.Models.Staff;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface IStaffService
    {
        /// <summary>Chỉ dùng cho trang Index (dashboard).</summary>
        StaffDashboardData GetDashboardData();

        List<StaffOrderData> GetTodayOrders(int take, string? keyword = null, int? status = null, DateTime? orderBefore = null);
        StaffProductPageData QueryProducts(string? keyword, int page, int pageSize);
        List<StaffCustomerData> GetRecentCustomers(int take);

        StaffOperationResult UpdateOrderStatusWithInventoryCheck(int orderId, int status, int? staffId = null);
        StaffOperationResult CancelOrder(int orderId, int? staffId = null);

        /// <summary>Workflow đơn legacy: đổi trạng thái đơn mọi ngày (forward-only) + audit.</summary>
        StaffOperationResult UpdateLegacyOrderStatus(int orderId, int status, int? staffId, string reason);

        /// <summary>Hủy đơn legacy (mọi ngày) + audit — tái sử dụng rule của CancelOrder.</summary>
        StaffOperationResult CancelLegacyOrder(int orderId, int? staffId, string reason);
        StaffOperationResult ProcessOrderPayment(int orderId, decimal paymentAmount, int? staffId, string reference);

        /// <summary>
        /// Xác nhận thủ công thanh toán QR/chuyển khoản: chỉ thành công khi đơn
        /// còn chờ xác minh, nội dung CK chứa mã đơn, và số tiền thực nhận khớp
        /// đúng số phải thu. Trả về kết quả MarkPaymentResult.
        /// </summary>
        bool VerifyQrPayment(int orderId, decimal receivedAmount, string? paymentReference);
    }
}
