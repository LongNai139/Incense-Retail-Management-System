using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SV22T1080045.Shop.BusinessLayers.Interfaces;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Sender qua SMTP cấu hình Email:Smtp:* (host/port/username/password/from).
    /// Credential chỉ đọc từ configuration — không hardcode, không log.
    /// </summary>
    public class SmtpEmailSender : IEmailSender
    {
        private readonly string _host;
        private readonly int _port;
        private readonly bool _enableSsl;
        private readonly string? _username;
        private readonly string? _password;
        private readonly string _fromAddress;
        private readonly string _fromName;
        private readonly int _timeoutMs;
        private readonly ILogger<SmtpEmailSender>? _logger;

        public SmtpEmailSender(string host, int port, bool enableSsl,
            string? username, string? password, string fromAddress, string fromName,
            int timeoutMs = 30000, ILogger<SmtpEmailSender>? logger = null)
        {
            _host = host;
            _port = port;
            _enableSsl = enableSsl;
            _username = username;
            _password = password;
            _fromAddress = fromAddress;
            _fromName = fromName;
            _timeoutMs = timeoutMs;
            _logger = logger;
        }

        public async Task<EmailSendResult> SendAsync(string to, string subject,
            string htmlBody, string textBody, CancellationToken cancellationToken = default)
        {
            try
            {
                using var message = new MailMessage
                {
                    From = new MailAddress(_fromAddress, _fromName),
                    Subject = subject,
                    Body = textBody,
                    IsBodyHtml = false
                };
                message.To.Add(to);
                var alt = new AlternateView(
                    new MemoryStream(System.Text.Encoding.UTF8.GetBytes(htmlBody)), "text/html");
                message.AlternateViews.Add(alt);

                using var client = new SmtpClient(_host, _port)
                {
                    EnableSsl = _enableSsl,
                    Timeout = _timeoutMs,
                    DeliveryMethod = SmtpDeliveryMethod.Network
                };
                if (!string.IsNullOrWhiteSpace(_username))
                    client.Credentials = new NetworkCredential(_username, _password);

                await client.SendMailAsync(message, cancellationToken);
                return EmailSendResult.Ok();
            }
            catch (OperationCanceledException) { throw; }
            catch (SmtpFailedRecipientException ex)
            {
                _logger?.LogWarning("Email recipient rejected: {Error}", ex.Message);
                return EmailSendResult.PermanentFail($"Người nhận bị từ chối: {Trunc(ex.Message)}");
            }
            catch (SmtpException ex)
            {
                var permanent = ex.StatusCode is SmtpStatusCode.MailboxUnavailable
                    or SmtpStatusCode.MailboxNameNotAllowed
                    or SmtpStatusCode.UserNotLocalTryAlternatePath
                    or SmtpStatusCode.InsufficientStorage
                    or SmtpStatusCode.ExceededStorageAllocation
                    or SmtpStatusCode.MailboxBusy
                    or SmtpStatusCode.TransactionFailed;
                _logger?.LogWarning("SMTP send failed ({Status}): {Error}", ex.StatusCode, Trunc(ex.Message));
                return permanent
                    ? EmailSendResult.PermanentFail($"SMTP từ chối: {Trunc(ex.Message)}")
                    : EmailSendResult.TemporaryFail($"SMTP lỗi tạm thời: {Trunc(ex.Message)}");
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("Email send error: {Error}", Trunc(ex.Message));
                // Lỗi mạng/timeout không phân loại rõ → coi là tạm thời để retry.
                return EmailSendResult.TemporaryFail($"Lỗi kết nối: {Trunc(ex.Message)}");
            }
        }

        private static string Trunc(string s) => s.Length > 300 ? s[..300] : s;
    }

    /// <summary>
    /// Sender ghi log thay vì gửi thật — dùng cho Development/smoke.
    /// Development: trả Success (email "đã gửi" vào log, không gửi thật).
    /// Môi trường khác: trả PermanentFail để notification Failed rõ ràng,
    /// tránh đánh dấu Sent khi chưa có SMTP thật.
    /// </summary>
    public class LogEmailSender : IEmailSender
    {
        private readonly bool _isDevelopment;
        private readonly ILogger<LogEmailSender>? _logger;
        private bool _warned;

        public LogEmailSender(IHostEnvironment environment, ILogger<LogEmailSender>? logger = null)
        {
            _isDevelopment = environment.IsDevelopment();
            _logger = logger;
        }

        public Task<EmailSendResult> SendAsync(string to, string subject,
            string htmlBody, string textBody, CancellationToken cancellationToken = default)
        {
            var masked = MaskEmail(to);
            if (_isDevelopment)
            {
                _logger?.LogInformation("[DEV-EMAIL] -> {To}: {Subject}", masked, subject);
                return Task.FromResult(EmailSendResult.Ok());
            }
            if (!_warned)
            {
                _warned = true;
                _logger?.LogWarning("Email:Smtp chưa cấu hình — email Partner sẽ thất bại trên môi trường này.");
            }
            return Task.FromResult(EmailSendResult.PermanentFail(
                "Chưa cấu hình Email:Smtp — không gửi được email thật."));
        }

        internal static string MaskEmail(string email)
        {
            var at = email.IndexOf('@');
            if (at <= 1) return "***";
            return email[..Math.Min(2, at)] + "***" + email[at..];
        }
    }
}
