using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Truy vấn + thao tác Admin trên PartnerEmailNotification — Phase 8.
    /// Retry/Cancel đều audit; Sent không bị động vào; không sửa nội dung đã Sent.
    /// </summary>
    public class PartnerEmailService : IPartnerEmailService
    {
        private readonly ShopDbContext _context;

        public PartnerEmailService(ShopDbContext context) => _context = context;

        public List<PartnerEmailNotificationItem> ListNotifications(int? status = null,
            int? partnerId = null, string? eventType = null,
            DateTime? from = null, DateTime? to = null)
        {
            var q = _context.PartnerEmailNotifications.AsNoTracking()
                .Include(n => n.Partner)
                .Where(n => !n.IsDeleted);
            if (status.HasValue) q = q.Where(n => n.Status == status.Value);
            if (partnerId is > 0) q = q.Where(n => n.PartnerId == partnerId);
            if (!string.IsNullOrWhiteSpace(eventType)) q = q.Where(n => n.EventType == eventType.Trim());
            if (from.HasValue) q = q.Where(n => n.CreatedTime >= from.Value.Date);
            if (to.HasValue) q = q.Where(n => n.CreatedTime < to.Value.Date.AddDays(1));
            return q.OrderByDescending(n => n.Id).Take(500).ToList()
                .Select(ToItem).ToList();
        }

        public PartnerEmailNotificationDetail? GetDetail(int id)
        {
            var n = _context.PartnerEmailNotifications.AsNoTracking()
                .Include(x => x.Partner)
                .FirstOrDefault(x => x.Id == id && !x.IsDeleted);
            if (n == null) return null;

            var attempts = _context.PartnerEmailNotificationAttempts.AsNoTracking()
                .Where(a => a.NotificationId == id)
                .OrderByDescending(a => a.Id).Take(50).ToList()
                .Select(a => new PartnerEmailAttemptItem
                {
                    AttemptNo = a.AttemptNo, Result = a.Result,
                    Error = a.Error, CreatedTime = a.CreatedTime
                }).ToList();

            return new PartnerEmailNotificationDetail
            {
                Item = ToItem(n),
                IdempotencyKey = n.IdempotencyKey,
                BodyHtml = n.BodyHtml,
                BodyText = n.BodyText,
                Attempts = attempts
            };
        }

        public PartnerEmailActionResult Retry(int id, int actorId)
        {
            if (actorId <= 0) return PartnerEmailActionResult.Fail("Không xác định được người thực hiện.");
            var n = _context.PartnerEmailNotifications.FirstOrDefault(x => x.Id == id && !x.IsDeleted);
            if (n == null) return PartnerEmailActionResult.Fail("Không tìm thấy thông báo.");
            if (n.Status == PartnerEmailStatuses.Sent)
                return PartnerEmailActionResult.Fail("Email đã gửi thành công — không thể gửi lại.");
            if (n.Status is PartnerEmailStatuses.Pending or PartnerEmailStatuses.Sending or PartnerEmailStatuses.RetryScheduled)
                return PartnerEmailActionResult.Fail("Thông báo đang trong hàng đợi — không cần retry.");
            if (string.IsNullOrWhiteSpace(n.RecipientEmail))
                return PartnerEmailActionResult.Fail("Không có email người nhận hợp lệ — cập nhật email Partner trước.");

            n.Status = PartnerEmailStatuses.Pending;
            n.NextAttemptAt = DateTime.Now;
            n.LastError = null;
            n.UpdatedTime = DateTime.Now;
            Audit(n, actorId, "Partner.Email.Retry", $"Retry thủ công (trước đó: AttemptCount={n.AttemptCount})");
            _context.SaveChanges();
            return PartnerEmailActionResult.Ok("Đã đưa thông báo trở lại hàng đợi gửi.");
        }

        public PartnerEmailActionResult Cancel(int id, int actorId, string? reason)
        {
            if (actorId <= 0) return PartnerEmailActionResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerEmailActionResult.Fail("Bắt buộc có lý do hủy.");
            var n = _context.PartnerEmailNotifications.FirstOrDefault(x => x.Id == id && !x.IsDeleted);
            if (n == null) return PartnerEmailActionResult.Fail("Không tìm thấy thông báo.");
            if (n.Status is not (PartnerEmailStatuses.Pending or PartnerEmailStatuses.RetryScheduled))
                return PartnerEmailActionResult.Fail("Chỉ hủy được thông báo đang chờ gửi.");

            n.Status = PartnerEmailStatuses.Cancelled;
            n.NextAttemptAt = null;
            n.UpdatedTime = DateTime.Now;
            Audit(n, actorId, "Partner.Email.Cancel", reason.Trim());
            _context.SaveChanges();
            return PartnerEmailActionResult.Ok("Đã hủy thông báo email.");
        }

        private void Audit(PartnerEmailNotification n, int actorId, string action, string? detail)
        {
            _context.PartnerAuditLogs.Add(new PartnerAuditLog
            {
                PartnerId = n.PartnerId,
                ActorId = actorId,
                Action = action,
                EntityType = "PartnerEmailNotification",
                EntityId = n.Id,
                Reason = detail,
                CreatedTime = DateTime.Now
            });
        }

        private static PartnerEmailNotificationItem ToItem(PartnerEmailNotification n) => new()
        {
            Id = n.Id,
            PartnerId = n.PartnerId,
            PartnerCode = n.Partner?.PartnerCode,
            PartnerName = n.Partner?.CompanyName,
            RecipientEmail = n.RecipientEmail,
            EventType = n.EventType,
            EventTypeLabel = PartnerEmailTemplate.EventLabel(n.EventType),
            EntityType = n.EntityType,
            EntityId = n.EntityId,
            Subject = n.Subject,
            Status = n.Status,
            AttemptCount = n.AttemptCount,
            MaxAttempts = n.MaxAttempts,
            NextAttemptAt = n.NextAttemptAt,
            LastAttemptAt = n.LastAttemptAt,
            SentAt = n.SentAt,
            LastError = n.LastError,
            CreatedTime = n.CreatedTime
        };
    }
}
