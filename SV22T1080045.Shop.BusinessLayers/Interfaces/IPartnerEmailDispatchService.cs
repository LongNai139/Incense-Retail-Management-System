namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>
    /// Worker-facing: claim notification đến hạn và gửi qua IEmailSender.
    /// Claim atomic tại DB; gửi ngoài transaction; cập nhật kết quả sau khi gửi.
    /// </summary>
    public interface IPartnerEmailDispatchService
    {
        /// <summary>Xử lý một batch notification đến hạn. Trả về số email đã xử lý.</summary>
        Task<int> DispatchDueAsync(int batchSize, CancellationToken cancellationToken);
    }
}
