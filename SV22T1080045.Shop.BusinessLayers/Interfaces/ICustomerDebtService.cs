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
            int? staffId = null,
            string? requestKey = null);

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
        /// Tạo phiếu thu khách hàng và phân bổ vào một/nhiều khoản nợ (G2.1).
        /// RequestKey là idempotency key cấp request: cùng key + cùng payload
        /// trả lại phiếu đã tạo; cùng key + payload khác bị từ chối.
        /// </summary>
        (bool Success, string Message, CustomerPaymentReceipt? Receipt) CreatePaymentReceipt(
            CreatePaymentReceiptRequest request,
            int staffId);

        /// <summary>
        /// Danh sách phiếu thu khách hàng, mới nhất trước
        /// </summary>
        List<CustomerPaymentReceipt> ListPaymentReceipts(
            int? customerId,
            int page,
            int pageSize,
            out int totalCount);

        /// <summary>
        /// Chi tiết phiếu thu kèm phân bổ vào các khoản nợ
        /// </summary>
        CustomerPaymentReceipt? GetPaymentReceipt(int receiptId);

        /// <summary>
        /// Các khoản nợ đang mở (còn dư) của một khách — phục vụ form tạo phiếu thu
        /// </summary>
        List<CustomerDebt> ListOpenDebtsForCustomer(int customerId);

        /// <summary>
        /// Tổng tiền và số lượng allocation Active theo từng phiếu thu (1 query, không N+1)
        /// </summary>
        Dictionary<int, (decimal Total, int Count)> GetReceiptAllocationSummaries(IEnumerable<int> receiptIds);

        /// <summary>
        /// Lấy nhiều khoản nợ theo Id (cho màn hình chi tiết phiếu thu)
        /// </summary>
        List<CustomerDebt> GetDebtsByIds(IEnumerable<int> debtIds);

        /// <summary>
        /// Dùng số dư tín dụng thanh toán công nợ (G2.2). RequestKey là
        /// idempotency key cấp request; AllocationKey "{key}|P|{debtId}|{seq}".
        /// </summary>
        (bool Success, string Message, decimal AppliedAmount, int AppliedDebtCount) ApplyCustomerCredit(
            ApplyCustomerCreditRequest request,
            int staffId);

        /// <summary>Số dư tín dụng cache + ledger đối chiếu cho một khách</summary>
        CustomerCreditInfo GetCustomerCreditInfo(int customerId);

        /// <summary>Lịch sử sổ tín dụng của khách, mới nhất trước</summary>
        List<CustomerCreditTransaction> ListCustomerCreditTransactions(
            int customerId, int page, int pageSize, out int totalCount);

        /// <summary>Account có Balance lệch ledger — phục vụ đối soát, không tự sửa</summary>
        List<CustomerCreditMismatch> GetCreditBalanceMismatches();

        /// <summary>
        /// Hủy phiếu thu và đảo bút toán (G2.3): DEBIT ngược mọi allocation,
        /// thu hồi phần tín dụng còn nguyên chưa dùng, đánh dấu Voided.
        /// Không xóa lịch sử; idempotent theo RequestKey.
        /// </summary>
        (bool Success, string Message) VoidPaymentReceipt(
            VoidPaymentReceiptRequest request,
            int staffId);

        /// <summary>
        /// Đảo các allocation Active thuộc các khoản nợ của MỘT đơn hàng trên một
        /// phiếu thu (G2.4 P1) — không đảo toàn bộ phiếu. Receipt khóa
        /// UPDLOCK,HOLDLOCK trước khi đọc; trả về ReversedAmount là nguồn duy
        /// nhất cho Refund Obligation. Chạy được trong ambient transaction.
        /// </summary>
        (bool Success, string Message, decimal ReversedAmount) RevertReceiptAllocationsForOrder(
            int receiptId,
            int orderId,
            int? incidentId,
            string reason,
            int staffId);

        /// <summary>
        /// Khôi phục Customer Credit đã dùng (CreditUsed) cho các khoản nợ của một
        /// đơn hàng (G2.4 P1) — per-lot RestorableAmount, kiểm tra toàn vẹn liên
        /// kết ledger. KHÔNG tạo Refund Obligation (credit không phải tiền mặt).
        /// </summary>
        (bool Success, string Message, decimal RestoredAmount) RestoreCreditUsedForDebts(
            int orderId,
            int? incidentId,
            string reason,
            int staffId);

        /// <summary>
        /// Xóa sổ phần nợ còn lại của một khoản nợ khi hủy đơn (G2.4 P1) —
        /// WRITEOFF append-only, chỉ tăng ClosedAmount, Status=Cancelled.
        /// </summary>
        (bool Success, string Message) CloseDebtForCancelledOrder(
            int debtId,
            int incidentId,
            int staffId);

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
