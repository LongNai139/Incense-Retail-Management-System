using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface ICustomerDebtService
    {
        /// <summary>
        /// Hoàn tất đơn hàng COD và tạo công nợ nếu cần
        /// </summary>
        (bool Success, string Message, CustomerDebt? Debt) CompleteCODOrder(
            int orderId,
            int? staffId = null,
            string? idempotencyKey = null);

        /// <summary>
        /// Tạo công nợ thủ công
        /// </summary>
        (bool Success, string Message, CustomerDebt? Debt) CreateManualDebt(
            int customerId,
            decimal debtAmount,
            DateTime dueDate,
            string? orderCode = null,
            string? notes = null,
            int? staffId = null);

        /// <summary>
        /// Tạo công nợ từ đơn hàng COD (manual override).
        /// Service tự đọc đơn hàng, trừ COD receipts đã verify và kiểm tra PaymentStatus.
        /// </summary>
        (bool Success, string Message, CustomerDebt? Debt) CreateManualDebtFromOrder(
            int orderId,
            int? staffId = null);

        /// <summary>
        /// Điều chỉnh công nợ
        /// </summary>
        (bool Success, string Message) AdjustDebt(
            int debtId,
            decimal adjustmentAmount,
            string reason,
            int staffId);

        /// <summary>
        /// Xử lý thanh toán công nợ
        /// </summary>
        (bool Success, string Message) ProcessDebtPayment(
            int debtId,
            decimal paymentAmount,
            int? staffId = null,
            string? reference = null);

        /// <summary>
        /// Xử lý ngoại lệ công nợ
        /// </summary>
        (bool Success, string Message) HandleDebtException(
            int exceptionId,
            string? resolutionNotes,
            int reviewedBy);

        /// <summary>
        /// Danh sách ngoại lệ công nợ phân trang kèm thông tin đơn hàng (cho màn hình quản lý)
        /// </summary>
        List<DebtExceptionListItem> GetExceptions(
            int page,
            int pageSize,
            string? status,
            string? exceptionType,
            out int totalCount);

        /// <summary>
        /// Chi tiết một ngoại lệ kèm thông tin đơn hàng
        /// </summary>
        DebtExceptionListItem? GetExceptionDetails(int exceptionId);

        /// <summary>
        /// Tất cả ngoại lệ của một đơn hàng (cho màn hình chi tiết)
        /// </summary>
        List<DebtException> GetExceptionsByOrder(int orderId);

        /// <summary>
        /// Danh sách công nợ phân trang, lọc theo khách hàng/từ khóa/trạng thái hiệu lực,
        /// kèm tên và điện thoại khách hàng. totalRemaining/overdueCount tính trên toàn bộ
        /// kết quả đã lọc (trước khi phân trang).
        /// </summary>
        List<CustomerDebt> ListDebts(
            int? customerId,
            string? search,
            string? status,
            int page,
            int pageSize,
            out int totalCount,
            out decimal totalRemaining,
            out int overdueCount);

        /// <summary>
        /// Lịch sử giao dịch (sổ cái) của một khoản công nợ, cũ nhất trước
        /// </summary>
        List<CustomerDebtTransaction> ListDebtTransactions(int debtId);

        /// <summary>
        /// Lấy công nợ theo đơn hàng
        /// </summary>
        CustomerDebt? GetDebtByOrderId(int orderId);

        /// <summary>
        /// Kiểm tra đơn hàng đã có công nợ chưa
        /// </summary>
        bool DebtExistsForOrder(int orderId);
    }
}
