using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Ghi PartnerEmailNotification vào outbox trong CÙNG ShopDbContext/transaction
    /// của service nghiệp vụ gọi — email chỉ được ghi, không gửi, không SaveChanges.
    /// Snapshot RecipientEmail + nội dung tại thời điểm tạo; idempotent theo key.
    /// </summary>
    public class PartnerEmailNotifier : IPartnerEmailNotifier
    {
        private static readonly Regex EmailRegex = new(
            @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

        private readonly ShopDbContext _context;

        public PartnerEmailNotifier(ShopDbContext context) => _context = context;

        public void Enqueue(string eventType, string entityType, int entityId, int partnerId,
            PartnerEmailPayload payload)
        {
            if (string.IsNullOrWhiteSpace(eventType) || string.IsNullOrWhiteSpace(entityType)
                || entityId <= 0 || partnerId <= 0 || payload == null)
                return;

            var prefix = $"{eventType}:{entityType}:{entityId}:";
            // Seq = số notification cùng event/entity đã có + 1 → event lặp hợp lệ
            // (vd refund approve → fail → approve lại) vẫn tạo bản ghi mới,
            // còn replay cùng một lần chuyển trạng thái không tạo trùng.
            var seq = _context.PartnerEmailNotifications.Local
                    .Count(n => n.IdempotencyKey.StartsWith(prefix))
                + _context.PartnerEmailNotifications.AsNoTracking()
                    .Count(n => n.IdempotencyKey.StartsWith(prefix)) + 1;
            var key = $"{prefix}{seq}";

            var partner = _context.Partners.AsNoTracking()
                .Where(p => p.Id == partnerId && !p.IsDeleted)
                .Select(p => new { p.PartnerCode, p.CompanyName, p.Email })
                .FirstOrDefault();
            var partnerCode = partner?.PartnerCode ?? $"#{partnerId}";
            var partnerName = partner?.CompanyName ?? "Đối tác";

            var subject = PartnerEmailTemplate.Subject(eventType, payload, partnerCode);
            var bodyHtml = PartnerEmailTemplate.RenderHtml(eventType, payload,
                partnerCode, partnerName, payload.DetailPath);
            var bodyText = PartnerEmailTemplate.RenderText(eventType, payload, partnerCode, partnerName);

            var recipient = partner?.Email?.Trim();
            var hasValidEmail = !string.IsNullOrWhiteSpace(recipient)
                && recipient.Length <= 256 && EmailRegex.IsMatch(recipient);

            var notification = new PartnerEmailNotification
            {
                PartnerId = partnerId,
                RecipientEmail = hasValidEmail ? recipient : null,
                EventType = eventType,
                EntityType = entityType,
                EntityId = entityId,
                IdempotencyKey = key,
                Subject = subject.Length > 500 ? subject[..500] : subject,
                BodyHtml = bodyHtml,
                BodyText = bodyText,
                Status = hasValidEmail ? PartnerEmailStatuses.Pending : PartnerEmailStatuses.Failed,
                LastError = hasValidEmail ? null : "Đối tác chưa có địa chỉ email hợp lệ.",
                CreatedTime = DateTime.Now,
                UpdatedTime = DateTime.Now
            };
            _context.PartnerEmailNotifications.Add(notification);
        }
    }
}
