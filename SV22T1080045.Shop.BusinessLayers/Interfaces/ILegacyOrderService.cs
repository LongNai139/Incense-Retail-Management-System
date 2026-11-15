using SV22T1080045.Shop.Abstractions.Models.Legacy;
using SV22T1080045.Shop.Abstractions.Models.Staff;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>
    /// Workflow quản trị đơn legacy (PR-4): tìm/kiểm tra đơn ngoài cửa sổ
    /// ngày của luồng Staff, thực hiện chuyển trạng thái/hủy có audit.
    /// </summary>
    public interface ILegacyOrderService
    {
        LegacyOrderSearchResult Search(string? keyword, int? status, DateTime? fromDate, DateTime? toDate, int page, int pageSize);
        LegacyOrderDetail? GetDetail(int orderId);

        /// <summary>Đánh dấu đơn cần đối soát thủ công — ghi OrderActionLog.</summary>
        StaffOperationResult FlagForManualReview(int orderId, int? operatorId, string note);

        /// <summary>Chuyển trạng thái đơn legacy (forward-only, mọi ngày) + audit.</summary>
        StaffOperationResult UpdateStatus(int orderId, int newStatus, int? operatorId, string reason);

        /// <summary>Hủy đơn legacy + hoàn kho nếu đã trừ + audit.</summary>
        StaffOperationResult Cancel(int orderId, int? operatorId, string reason);
    }
}
