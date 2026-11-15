using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface ICODReceiptService
    {
        /// <summary>
        /// Tạo phiếu thu COD mới
        /// </summary>
        (bool Success, string Message, CODReceipt? Receipt) CreateReceipt(
            int orderId,
            decimal amount,
            string paymentMethod,
            string? reference,
            string? description,
            string idempotencyKey,
            int collectedBy);

        /// <summary>
        /// Xác minh phiếu thu COD
        /// </summary>
        (bool Success, string Message, CODReceipt? Receipt) VerifyReceipt(
            int receiptId,
            int verifiedBy);

        /// <summary>
        /// Từ chối phiếu thu COD
        /// </summary>
        (bool Success, string Message, CODReceipt? Receipt) RejectReceipt(
            int receiptId,
            string rejectionReason,
            int rejectedBy);

        /// <summary>
        /// Vô hiệu hóa phiếu thu COD
        /// </summary>
        (bool Success, string Message, CODReceipt? Receipt) VoidReceipt(
            int receiptId,
            string voidReason,
            int voidedBy);

        /// <summary>
        /// Lấy danh sách phiếu thu theo đơn hàng
        /// </summary>
        List<CODReceipt> GetReceiptsByOrder(int orderId);

        /// <summary>
        /// Lấy tổng số tiền đã xác minh theo đơn hàng
        /// </summary>
        decimal GetVerifiedTotalByOrder(int orderId);

        /// <summary>
        /// Danh sách phiếu thu gần đây kèm thông tin đơn hàng (cho màn hình quản lý)
        /// </summary>
        List<CODReceiptListItem> GetRecentReceipts(int take = 100, string? status = null);

        /// <summary>
        /// Chi tiết một phiếu thu kèm thông tin đơn hàng
        /// </summary>
        CODReceiptListItem? GetReceiptDetails(int receiptId);
    }
}
