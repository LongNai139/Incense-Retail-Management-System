using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Worker gửi email outbox Partner — Phase 8.
    /// - Claim atomic bằng UPDATE...OUTPUT (một statement, không giữ transaction khi gọi SMTP).
    /// - Gửi xong mới cập nhật kết quả; lỗi nghiệp vụ không ảnh hưởng (email độc lập).
    /// - Retry tối đa MaxAttempts với backoff 1p/5p/15p/1h/6h.
    /// - Stale Sending (worker chết giữa chừng) → Failed, bắt kiểm tra thủ công —
    ///   không gửi trùng mù khi không biết SMTP đã nhận hay chưa.
    /// </summary>
    public class PartnerEmailDispatchService : IPartnerEmailDispatchService
    {
        /// <summary>Sending quá hạn này coi là worker đã chết → Failed chờ xử lý thủ công.</summary>
        internal static readonly TimeSpan StaleSendingTimeout = TimeSpan.FromMinutes(15);

        /// <summary>Backoff sau lần thất bại thứ N (1-based): 1p → 5p → 15p → 1h → 6h.</summary>
        internal static readonly TimeSpan[] Backoff =
        {
            TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15),
            TimeSpan.FromHours(1), TimeSpan.FromHours(6)
        };

        private readonly ShopDbContext _context;
        private readonly IEmailSender _sender;

        public PartnerEmailDispatchService(ShopDbContext context, IEmailSender sender)
        {
            _context = context;
            _sender = sender;
        }

        public async Task<int> DispatchDueAsync(int batchSize, CancellationToken cancellationToken)
        {
            if (batchSize <= 0) return 0;
            RecoverStaleSending();

            var ids = ClaimDue(batchSize);
            var processed = 0;
            foreach (var id in ids)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await ProcessOneAsync(id, cancellationToken);
                processed++;
            }
            return processed;
        }

        /// <summary>Claim tối đa batchSize notification đến hạn — một UPDATE atomic.</summary>
        private List<int> ClaimDue(int batchSize)
        {
            var now = DateTime.Now;
            var staleBefore = now - StaleSendingTimeout;
            // UPDLOCK/READPAST trong cùng statement: hai worker không claim trùng;
            // READPAST bỏ qua dòng worker khác đang khóa.
            var rows = _context.PartnerEmailNotifications
                .FromSqlInterpolated($@"
                    UPDATE TOP ({batchSize}) PartnerEmailNotifications WITH (UPDLOCK, READPAST, ROWLOCK)
                    SET Status = {PartnerEmailStatuses.Sending},
                        AttemptCount = AttemptCount + 1,
                        LastAttemptAt = {now},
                        UpdatedTime = {now}
                    OUTPUT inserted.*
                    WHERE Status IN ({PartnerEmailStatuses.Pending}, {PartnerEmailStatuses.RetryScheduled})
                      AND (NextAttemptAt IS NULL OR NextAttemptAt <= {now})
                      AND IsDeleted = 0")
                .AsNoTracking()
                .ToList();
            return rows.Select(n => n.Id).ToList();
        }

        /// <summary>Sending bị bỏ lại quá StaleSendingTimeout → Failed (an toàn, không gửi mù).</summary>
        private void RecoverStaleSending()
        {
            var cutoff = DateTime.Now - StaleSendingTimeout;
            var stale = _context.PartnerEmailNotifications
                .Where(n => n.Status == PartnerEmailStatuses.Sending
                    && n.LastAttemptAt != null && n.LastAttemptAt < cutoff)
                .ToList();
            foreach (var n in stale)
            {
                n.Status = PartnerEmailStatuses.Failed;
                n.LastError = "Worker gián đoạn giữa chừng — không xác định được email đã gửi hay chưa. Cần kiểm tra thủ công.";
                n.UpdatedTime = DateTime.Now;
                _context.PartnerEmailNotificationAttempts.Add(new PartnerEmailNotificationAttempt
                {
                    NotificationId = n.Id,
                    AttemptNo = n.AttemptCount,
                    Result = PartnerEmailAttemptResults.Interrupted,
                    Error = "Stale Sending recovery",
                    CreatedTime = DateTime.Now
                });
            }
            if (stale.Count > 0) _context.SaveChanges();
        }

        private async Task ProcessOneAsync(int id, CancellationToken ct)
        {
            var n = _context.PartnerEmailNotifications.AsNoTracking()
                .FirstOrDefault(x => x.Id == id);
            if (n == null || string.IsNullOrWhiteSpace(n.RecipientEmail))
            {
                if (n != null)
                    Finish(id, PartnerEmailStatuses.Failed, null,
                        PartnerEmailAttemptResults.PermanentFailure, "Không có người nhận hợp lệ.");
                return;
            }

            var sw = Stopwatch.StartNew();
            EmailSendResult result;
            try
            {
                result = await _sender.SendAsync(n.RecipientEmail, n.Subject,
                    n.BodyHtml, n.BodyText, ct);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                result = EmailSendResult.TemporaryFail($"Lỗi không xác định: {Trunc(ex.Message)}");
            }
            sw.Stop();

            if (result.Success)
            {
                Finish(id, PartnerEmailStatuses.Sent, DateTime.Now,
                    PartnerEmailAttemptResults.Success, null, (int)sw.ElapsedMilliseconds);
                return;
            }

            var attemptResult = result.Permanent
                ? PartnerEmailAttemptResults.PermanentFailure
                : PartnerEmailAttemptResults.TemporaryFailure;
            var error = Trunc(result.Error ?? "Gửi thất bại.");

            if (result.Permanent)
            {
                Finish(id, PartnerEmailStatuses.Failed, null, attemptResult, error, (int)sw.ElapsedMilliseconds);
                return;
            }

            // Lỗi tạm thời: hết lượt → Failed; còn lượt → RetryScheduled + backoff.
            var current = _context.PartnerEmailNotifications.AsNoTracking()
                .Where(x => x.Id == id).Select(x => new { x.AttemptCount, x.MaxAttempts }).FirstOrDefault();
            if (current == null) return;
            if (current.AttemptCount >= current.MaxAttempts)
            {
                Finish(id, PartnerEmailStatuses.Failed, null, attemptResult,
                    $"Hết {current.MaxAttempts} lần thử. Lỗi gần nhất: {error}", (int)sw.ElapsedMilliseconds);
                return;
            }
            var delay = Backoff[Math.Min(current.AttemptCount - 1, Backoff.Length - 1)];
            var next = DateTime.Now.Add(delay);
            Finish(id, PartnerEmailStatuses.RetryScheduled, null, attemptResult, error,
                (int)sw.ElapsedMilliseconds, next);
        }

        private void Finish(int id, int status, DateTime? sentAt, int attemptResult,
            string? error, int? durationMs = null, DateTime? nextAttemptAt = null)
        {
            var n = _context.PartnerEmailNotifications.FirstOrDefault(x => x.Id == id);
            if (n == null) return;
            n.Status = status;
            if (sentAt.HasValue) n.SentAt = sentAt;
            n.LastError = error;
            n.NextAttemptAt = status == PartnerEmailStatuses.RetryScheduled ? nextAttemptAt : null;
            n.UpdatedTime = DateTime.Now;
            _context.PartnerEmailNotificationAttempts.Add(new PartnerEmailNotificationAttempt
            {
                NotificationId = id,
                AttemptNo = n.AttemptCount,
                Result = attemptResult,
                Error = error,
                DurationMs = durationMs,
                CreatedTime = DateTime.Now
            });
            _context.SaveChanges();
        }

        private static string Trunc(string s) => s.Length > 500 ? s[..500] : s;
    }
}
