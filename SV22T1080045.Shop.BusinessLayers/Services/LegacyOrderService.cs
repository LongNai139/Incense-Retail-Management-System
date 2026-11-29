using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Legacy;
using SV22T1080045.Shop.Abstractions.Models.Staff;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Workflow đơn legacy: tái sử dụng IStaffService cho mọi chuyển trạng thái
    /// (cùng rule forward-only, trừ/hoàn kho idempotent) và ILegacyOrderDAL cho
    /// truy vấn liên ngày. Mọi hành động consequential đều để lại OrderActionLog.
    /// </summary>
    public class LegacyOrderService : ILegacyOrderService
    {
        private readonly ILegacyOrderDAL _legacyOrderDAL;
        private readonly IStaffService _staffService;
        private readonly ShopDbContext _context;

        public LegacyOrderService(ILegacyOrderDAL legacyOrderDAL, IStaffService staffService, ShopDbContext context)
        {
            _legacyOrderDAL = legacyOrderDAL;
            _staffService = staffService;
            _context = context;
        }

        public LegacyOrderSearchResult Search(string? keyword, int? status, DateTime? fromDate, DateTime? toDate, int page, int pageSize)
        {
            var result = _legacyOrderDAL.Search(keyword, status, fromDate, toDate, page, pageSize);
            foreach (var item in result.Items)
                item.Warnings = BuildWarnings(item);
            return result;
        }

        public LegacyOrderDetail? GetDetail(int orderId)
        {
            var detail = _legacyOrderDAL.GetDetail(orderId);
            if (detail == null)
                return null;
            detail.Warnings = BuildWarnings(detail.Order);
            return detail;
        }

        public StaffOperationResult FlagForManualReview(int orderId, int? operatorId, string note)
        {
            var order = _context.Orders.AsNoTracking().FirstOrDefault(o => o.Id == orderId && !o.IsDeleted);
            if (order == null)
                return new StaffOperationResult { Message = "Không tìm thấy đơn hàng." };

            _context.OrderActionLogs.Add(new OrderActionLog
            {
                OrderId = orderId,
                Action = LegacyOrderAuditActions.FlagReview,
                PreviousStatus = order.Status,
                NewStatus = order.Status,
                OperatorId = operatorId,
                Reason = string.IsNullOrWhiteSpace(note) ? "Đánh dấu cần đối soát thủ công" : note.Trim(),
                Details = BuildSnapshot(order),
                CreatedTime = DateTime.Now
            });
            _context.SaveChanges();

            return new StaffOperationResult { Success = true, Message = $"Đã đánh dấu #{orderId:D6} cần đối soát thủ công." };
        }

        public StaffOperationResult UpdateStatus(int orderId, int newStatus, int? operatorId, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return new StaffOperationResult { Message = "Vui lòng nhập lý do xử lý đơn legacy." };
            return _staffService.UpdateLegacyOrderStatus(orderId, newStatus, operatorId, reason.Trim());
        }

        public StaffOperationResult Cancel(int orderId, int? operatorId, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return new StaffOperationResult { Message = "Vui lòng nhập lý do hủy đơn legacy." };
            return _staffService.CancelLegacyOrder(orderId, operatorId, reason.Trim());
        }

        /// <summary>
        /// Cảnh báo đối soát: chỉ báo khi dữ liệu lịch sử MÂU THUẪN hoặc thiếu
        /// bằng chứng — không tự ý trừ/hoàn kho cho đơn cũ.
        /// </summary>
        internal static List<string> BuildWarnings(LegacyOrderListItem o)
        {
            var warnings = new List<string>();

            if (o.Status == OrderStatuses.Completed && !o.HasDeduction)
                warnings.Add("Đơn hoàn thành nhưng không có ghi nhận trừ kho — cần đối soát thủ công.");

            if (o.Status == OrderStatuses.Cancelled && o.HasDeduction && !o.HasRestoration)
                warnings.Add("Đơn đã hủy, đã trừ kho nhưng chưa ghi nhận hoàn kho — cần đối soát thủ công.");

            if (o.Status >= OrderStatuses.Pending && o.Status <= OrderStatuses.Delivering && o.HasDeduction && o.HasRestoration)
                warnings.Add("Đơn đang xử lý nhưng kho đã được hoàn — trạng thái kho/đơn không nhất quán.");

            if (o.Status == OrderStatuses.Cancelled && o.HasDebt)
                warnings.Add("Đơn đã hủy nhưng vẫn còn hồ sơ công nợ — cần rà soát nợ.");

            if (o.Status == OrderStatuses.Completed && o.PaymentMethod == OrderPaymentMethods.Cod && o.CodPendingCount > 0)
                warnings.Add("Đơn COD hoàn thành còn phiếu thu đang chờ xác minh.");

            if (o.Status == OrderStatuses.Completed && o.CodVerifiedCount == 0 && o.PaymentMethod == OrderPaymentMethods.Cod && o.PaymentStatus != OrderPaymentStatuses.Paid)
                warnings.Add("Đơn COD hoàn thành chưa có phiếu thu được xác minh — kiểm tra công nợ.");

            return warnings;
        }

        private string BuildSnapshot(Order order)
        {
            var deducted = _context.StockTransactions
                .Any(t => !t.IsDeleted && t.ReferenceNumber == $"ORDER-{order.Id}" && t.TransactionType == nameof(StockTransactionType.Export));
            var restored = _context.StockTransactions
                .Any(t => !t.IsDeleted && t.ReferenceNumber == $"ORDER-{order.Id}-RETURN" && t.TransactionType == nameof(StockTransactionType.Return));
            var debt = _context.CustomerDebts
                .Where(d => !d.IsDeleted && d.OrderId == order.Id)
                .Select(d => new { d.DebtAmount, d.PaidAmount, d.ClosedAmount })
                .ToList();
            var debtInfo = debt.Count == 0
                ? "none"
                : string.Join(";", debt.Select(d => $"{d.DebtAmount - d.PaidAmount - d.ClosedAmount}"));
            var codCount = _context.CODReceipts.Count(r => r.OrderId == order.Id);

            return $"PaymentMethod={order.PaymentMethod};PaymentStatus={order.PaymentStatus};" +
                   $"Deducted={deducted};Restored={restored};Debt={debtInfo};CodReceipts={codCount}";
        }
    }
}
