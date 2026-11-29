namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>Kết quả một lần gửi email.</summary>
    public sealed record EmailSendResult(bool Success, bool Permanent, string? Error)
    {
        public static EmailSendResult Ok() => new(true, false, null);
        public static EmailSendResult TemporaryFail(string error) => new(false, false, error);
        public static EmailSendResult PermanentFail(string error) => new(false, true, error);
    }

    /// <summary>
    /// Sender email tối thiểu cho outbox Partner — Phase 8.
    /// Không chứa credential trong kết quả/log.
    /// </summary>
    public interface IEmailSender
    {
        Task<EmailSendResult> SendAsync(string to, string subject,
            string htmlBody, string textBody, CancellationToken cancellationToken = default);
    }
}
