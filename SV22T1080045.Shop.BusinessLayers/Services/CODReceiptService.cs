using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.Models;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class CODReceiptService : ICODReceiptService
    {
        private readonly ICODReceiptDAL _codReceiptDAL;
        private readonly ICustomerDebtService _customerDebtService;
        private readonly IDebtExceptionDAL _debtExceptionDAL;
        private readonly ShopDbContext _context;

        public CODReceiptService(
            ICODReceiptDAL codReceiptDAL,
            ICustomerDebtService customerDebtService,
            IDebtExceptionDAL debtExceptionDAL,
            ShopDbContext context)
        {
            _codReceiptDAL = codReceiptDAL;
            _customerDebtService = customerDebtService;
            _debtExceptionDAL = debtExceptionDAL;
            _context = context;
        }

        public (bool Success, string Message, CODReceipt? Receipt) CreateReceipt(
            int orderId,
            decimal amount,
            string paymentMethod,
            string? reference,
            string? description,
            string idempotencyKey,
            int collectedBy)
        {
            if (collectedBy <= 0)
                return (false, "Không xác định được nhân viên thu", null);

            // Kiểm tra dữ liệu đầu vào
            if (amount <= 0 || amount != decimal.Truncate(amount))
                return (false, "Số tiền phải là số nguyên dương (VND)", null);

            if (string.IsNullOrWhiteSpace(paymentMethod))
                return (false, "Phương thức thanh toán không được để trống", null);

            if (string.IsNullOrWhiteSpace(idempotencyKey))
                return (false, "IdempotencyKey không được để trống", null);

            // Kiểm tra idempotency
            var existingReceipt = _codReceiptDAL.GetByOrderIdAndIdempotencyKey(orderId, idempotencyKey);
            if (existingReceipt != null)
                return (true, "Phiếu thu đã tồn tại (idempotent)", existingReceipt);

            // Khóa row Orders (UPDLOCK,HOLDLOCK) trong transaction — serialize với
            // hoàn thành đơn (StaffService), VerifyReceipt và CompleteCODOrder để
            // tránh phiếu Pending mồ côi khi đơn vừa được complete (F1).
            using var transaction = _context.Database.BeginTransaction();
            try
            {
                var order = _context.Orders
                    .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", orderId)
                    .AsNoTracking()
                    .FirstOrDefault();

                if (order == null)
                {
                    transaction.Rollback();
                    return (false, "Đơn hàng không tồn tại", null);
                }

                if (order.PaymentMethod != OrderPaymentMethods.Cod)
                {
                    transaction.Rollback();
                    return (false, "Đơn hàng không phải COD", null);
                }

                if (order.Status == OrderStatuses.Cancelled)
                {
                    transaction.Rollback();
                    return (false, "Đơn hàng đã bị hủy", null);
                }

                // Đơn đã hoàn thành: phiếu thu phải được xử lý trước khi complete;
                // tạo phiếu lúc này sẽ mồ côi vì công nợ đã chốt (F1).
                if (order.Status == OrderStatuses.Completed)
                {
                    transaction.Rollback();
                    return (false, "Đơn hàng đã hoàn thành. Không thể tạo phiếu thu COD — vui lòng thu tiền qua màn hình công nợ.", null);
                }

                // Không cho tạo receipt nếu CustomerDebt đã tồn tại
                if (_customerDebtService.DebtExistsForOrder(orderId))
                {
                    transaction.Rollback();
                    return (false, "Công nợ cho đơn hàng này đã được tạo. Vui lòng thanh toán qua màn hình công nợ.", null);
                }

                // Kiểm tra FinalAmount
                if (order.FinalAmount <= 0)
                {
                    // Tạo exception cho FinalAmount = 0 hoặc âm
                    var exception = new DebtException
                    {
                        OrderId = orderId,
                        ExceptionType = order.FinalAmount < 0 ? DebtExceptionTypes.FinalAmountNegative : DebtExceptionTypes.FinalAmountZero,
                        OrderCode = OrderStatusLabels.FormatOrderCode(orderId),
                        TotalAmount = order.TotalAmount,
                        DiscountAmount = order.DiscountAmount,
                        FinalAmount = order.FinalAmount,
                        VoucherId = order.VoucherId,
                        VoucherCode = order.VoucherCode,
                        Description = $"FinalAmount = {order.FinalAmount} khi tạo COD receipt",
                        DetectedAt = DateTime.Now,
                        Status = CODReceiptStatuses.Pending,
                        CreatedTime = DateTime.Now
                    };
                    _debtExceptionDAL.Add(exception);
                    transaction.Commit();
                    return (false, $"FinalAmount không hợp lệ ({order.FinalAmount}). Đã ghi ngoại lệ.", null);
                }

                // Tạo receipt Pending
                var receipt = new CODReceipt
                {
                    OrderId = orderId,
                    ReceiptCode = $"COD{DateTime.Now:yyyyMMddHHmmss}{Guid.NewGuid():N}",
                    Amount = amount,
                    PaymentMethod = paymentMethod.Trim(),
                    Status = CODReceiptStatuses.Pending,
                    Reference = reference?.Trim(),
                    Description = description?.Trim(),
                    CollectedBy = collectedBy,
                    CollectedAt = DateTime.Now,
                    IdempotencyKey = idempotencyKey.Trim(),
                    CreatedTime = DateTime.Now,
                    UpdatedTime = null,
                    RowVersion = Array.Empty<byte>()
                };

                int receiptId;
                try
                {
                    receiptId = _codReceiptDAL.Add(receipt);
                }
                catch (SqlException ex) when (ex.Number is 2601 or 2627)
                {
                    // Race: request khác cùng (OrderId, IdempotencyKey) đã insert trước
                    // (check-then-insert ở trên không chặn được) → trả lại phiếu đã tồn tại.
                    transaction.Rollback();
                    var existing = _codReceiptDAL.GetByOrderIdAndIdempotencyKey(orderId, idempotencyKey.Trim());
                    if (existing != null)
                        return (true, "Phiếu thu đã tồn tại (idempotent)", existing);
                    return (false, "Không thể tạo phiếu thu do xung đột dữ liệu", null);
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    return (false, $"Lỗi tạo phiếu thu: {ex.Message}", null);
                }

                if (receiptId <= 0)
                {
                    transaction.Rollback();
                    return (false, "Không thể tạo phiếu thu", null);
                }

                transaction.Commit();
                receipt.Id = receiptId;
                return (true, "Tạo phiếu thu thành công", receipt);
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi tạo phiếu thu: {ex.Message}", null);
            }
        }

        public (bool Success, string Message, CODReceipt? Receipt) VerifyReceipt(int receiptId, int verifiedBy)
        {
            if (verifiedBy <= 0)
                return (false, "Không xác định được nhân viên xác minh", null);

            var receipt = _codReceiptDAL.GetById(receiptId);
            if (receipt == null)
                return (false, "Phiếu thu không tồn tại", null);

            if (receipt.Status != CODReceiptStatuses.Pending)
                return (false, $"Phiếu thu đã ở trạng thái {receipt.Status}", null);

            // Maker-checker (Q3): người thu không được tự xác minh phiếu của mình
            if (receipt.CollectedBy == verifiedBy)
                return (false, "Người thu không được tự xác minh phiếu thu của mình", null);

            // Serialize theo OrderId: khóa row Orders (UPDLOCK, HOLDLOCK) trong transaction,
            // sau đó đọc lại receipt + tổng Verified trong cùng transaction.
            // Hai nhân viên verify đồng thời sẽ xếp hàng trên khóa này → tổng không vượt FinalAmount.
            using var transaction = _context.Database.BeginTransaction();
            try
            {
                var lockedOrder = _context.Orders
                    .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", receipt.OrderId)
                    .FirstOrDefault();

                if (lockedOrder == null || lockedOrder.IsDeleted)
                {
                    transaction.Rollback();
                    return (false, "Đơn hàng không tồn tại", null);
                }

                if (lockedOrder.Status == OrderStatuses.Cancelled)
                {
                    transaction.Rollback();
                    return (false, "Đơn hàng đã bị hủy", null);
                }

                // Đọc lại receipt trong transaction — có thể vừa bị người khác verify/reject
                var freshReceipt = _codReceiptDAL.GetById(receiptId);
                if (freshReceipt == null)
                {
                    transaction.Rollback();
                    return (false, "Phiếu thu không tồn tại", null);
                }
                if (freshReceipt.Status != CODReceiptStatuses.Pending)
                {
                    transaction.Rollback();
                    return (false, $"Phiếu thu đã ở trạng thái {freshReceipt.Status}", null);
                }
                if (freshReceipt.CollectedBy == verifiedBy)
                {
                    transaction.Rollback();
                    return (false, "Người thu không được tự xác minh phiếu thu của mình", null);
                }

                // Không cho verify nếu CustomerDebt đã tồn tại (đọc trong cùng transaction)
                if (_customerDebtService.DebtExistsForOrder(receipt.OrderId))
                {
                    transaction.Rollback();
                    return (false, "Công nợ cho đơn hàng này đã được tạo", null);
                }

                // Kiểm tra FinalAmount
                if (lockedOrder.FinalAmount <= 0)
                {
                    transaction.Rollback();
                    var exception = new DebtException
                    {
                        OrderId = lockedOrder.Id,
                        ExceptionType = lockedOrder.FinalAmount < 0 ? DebtExceptionTypes.FinalAmountNegative : DebtExceptionTypes.FinalAmountZero,
                        OrderCode = OrderStatusLabels.FormatOrderCode(lockedOrder.Id),
                        TotalAmount = lockedOrder.TotalAmount,
                        DiscountAmount = lockedOrder.DiscountAmount,
                        FinalAmount = lockedOrder.FinalAmount,
                        VoucherId = lockedOrder.VoucherId,
                        VoucherCode = lockedOrder.VoucherCode,
                        Description = $"FinalAmount = {lockedOrder.FinalAmount} khi verify COD receipt",
                        DetectedAt = DateTime.Now,
                        Status = CODReceiptStatuses.Pending,
                        CreatedTime = DateTime.Now
                    };
                    _debtExceptionDAL.Add(exception);
                    return (false, $"FinalAmount không hợp lệ ({lockedOrder.FinalAmount}). Đã ghi ngoại lệ.", null);
                }

                // Tính tổng verified hiện tại TRONG transaction (sau khi giữ khóa Order)
                var currentVerified = _codReceiptDAL.GetVerifiedTotalByOrderId(receipt.OrderId);

                // Kiểm tra không vượt quá FinalAmount
                if (currentVerified + freshReceipt.Amount > lockedOrder.FinalAmount)
                {
                    transaction.Rollback();
                    var exception = new DebtException
                    {
                        OrderId = lockedOrder.Id,
                        ExceptionType = DebtExceptionTypes.ReconciliationMismatch,
                        OrderCode = OrderStatusLabels.FormatOrderCode(lockedOrder.Id),
                        TotalAmount = lockedOrder.TotalAmount,
                        DiscountAmount = lockedOrder.DiscountAmount,
                        FinalAmount = lockedOrder.FinalAmount,
                        VoucherId = lockedOrder.VoucherId,
                        VoucherCode = lockedOrder.VoucherCode,
                        Description = $"Verified total ({currentVerified + freshReceipt.Amount}) vượt FinalAmount ({lockedOrder.FinalAmount})",
                        DetectedAt = DateTime.Now,
                        Status = CODReceiptStatuses.Pending,
                        CreatedTime = DateTime.Now
                    };
                    _debtExceptionDAL.Add(exception);
                    return (false, $"Tổng số tiền xác minh vượt FinalAmount. Đã ghi ngoại lệ.", null);
                }

                // Cập nhật receipt thành Verified (RowVersion từ bản đọc trong transaction)
                freshReceipt.Status = CODReceiptStatuses.Verified;
                freshReceipt.VerifiedBy = verifiedBy;
                freshReceipt.VerifiedAt = DateTime.Now;
                freshReceipt.UpdatedTime = DateTime.Now;

                if (!_codReceiptDAL.Update(freshReceipt))
                {
                    transaction.Rollback();
                    return (false, "Không thể cập nhật phiếu thu", null);
                }

                transaction.Commit();
                return (true, "Xác minh phiếu thu thành công", freshReceipt);
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return (false, $"Lỗi xác minh phiếu thu: {ex.Message}", null);
            }
        }

        public (bool Success, string Message, CODReceipt? Receipt) RejectReceipt(int receiptId, string rejectionReason, int rejectedBy)
        {
            if (rejectedBy <= 0)
                return (false, "Không xác định được nhân viên từ chối", null);

            if (string.IsNullOrWhiteSpace(rejectionReason))
                return (false, "Lý do từ chối không được để trống", null);

            var receipt = _codReceiptDAL.GetById(receiptId);
            if (receipt == null)
                return (false, "Phiếu thu không tồn tại", null);

            if (receipt.Status != CODReceiptStatuses.Pending)
                return (false, $"Phiếu thu đã ở trạng thái {receipt.Status}", null);

            receipt.Status = CODReceiptStatuses.Rejected;
            receipt.RejectedBy = rejectedBy;
            receipt.RejectedAt = DateTime.Now;
            receipt.RejectionReason = rejectionReason.Trim();
            receipt.UpdatedTime = DateTime.Now;

            if (!_codReceiptDAL.Update(receipt))
                return (false, "Không thể cập nhật phiếu thu", null);

            return (true, "Từ chối phiếu thu thành công", receipt);
        }

        public (bool Success, string Message, CODReceipt? Receipt) VoidReceipt(int receiptId, string voidReason, int voidedBy)
        {
            if (voidedBy <= 0)
                return (false, "Không xác định được nhân viên vô hiệu hóa", null);

            if (string.IsNullOrWhiteSpace(voidReason))
                return (false, "Lý do vô hiệu hóa không được để trống", null);

            var receipt = _codReceiptDAL.GetById(receiptId);
            if (receipt == null)
                return (false, "Phiếu thu không tồn tại", null);

            if (receipt.Status != CODReceiptStatuses.Verified)
                return (false, "Chỉ có thể vô hiệu hóa phiếu đã xác minh", null);

            // Cùng nguyên tắc maker-checker (Q3): người thu không được tự xóa bằng chứng
            // phiếu đã verified do mình thu — void phải do người khác thực hiện.
            if (receipt.CollectedBy == voidedBy)
                return (false, "Người thu không được tự vô hiệu hóa phiếu thu của mình", null);

            // Kiểm tra nếu CustomerDebt đã được tạo từ receipt này
            if (_customerDebtService.DebtExistsForOrder(receipt.OrderId))
                return (false, "Công nợ đã được tạo từ phiếu thu này. Không thể vô hiệu hóa tự do.", null);

            receipt.Status = CODReceiptStatuses.Voided;
            receipt.VoidedBy = voidedBy;
            receipt.VoidedAt = DateTime.Now;
            receipt.VoidReason = voidReason.Trim();
            receipt.UpdatedTime = DateTime.Now;

            if (!_codReceiptDAL.Update(receipt))
                return (false, "Không thể cập nhật phiếu thu", null);

            return (true, "Vô hiệu hóa phiếu thu thành công", receipt);
        }

        public List<CODReceipt> GetReceiptsByOrder(int orderId)
        {
            return _codReceiptDAL.GetByOrderId(orderId);
        }

        public decimal GetVerifiedTotalByOrder(int orderId)
        {
            return _codReceiptDAL.GetVerifiedTotalByOrderId(orderId);
        }

        public List<CODReceiptListItem> GetRecentReceipts(int take = 100, string? status = null)
        {
            var items = _codReceiptDAL.GetRecentListItems(Math.Clamp(take, 1, 500), status);
            foreach (var item in items)
                item.OrderCode = OrderStatusLabels.FormatOrderCode(item.OrderId);
            return items;
        }

        public CODReceiptListItem? GetReceiptDetails(int receiptId)
        {
            var item = _codReceiptDAL.GetListItemById(receiptId);
            if (item != null)
                item.OrderCode = OrderStatusLabels.FormatOrderCode(item.OrderId);
            return item;
        }
    }
}
