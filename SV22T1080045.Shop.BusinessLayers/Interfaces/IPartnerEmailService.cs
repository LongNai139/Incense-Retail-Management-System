using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>Truy vấn + thao tác Admin trên email notification (Phase 8).</summary>
    public interface IPartnerEmailService
    {
        List<PartnerEmailNotificationItem> ListNotifications(int? status = null,
            int? partnerId = null, string? eventType = null,
            DateTime? from = null, DateTime? to = null);

        PartnerEmailNotificationDetail? GetDetail(int id);

        /// <summary>Retry thủ công notification Failed/Cancelled → Pending ngay lập tức.</summary>
        PartnerEmailActionResult Retry(int id, int actorId);

        /// <summary>Hủy notification Pending/RetryScheduled.</summary>
        PartnerEmailActionResult Cancel(int id, int actorId, string? reason);
    }
}
