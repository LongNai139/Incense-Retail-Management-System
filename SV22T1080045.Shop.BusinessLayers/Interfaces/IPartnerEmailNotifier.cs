using SV22T1080045.Shop.Abstractions.Contracts.Partners;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>
    /// Ghi email notification vào outbox TRONG CÙNG transaction nghiệp vụ đang mở
    /// (dùng chung ShopDbContext của service gọi). Không gửi email, không SaveChanges —
    /// caller chịu trách nhiệm commit. Idempotent theo IdempotencyKey.
    /// </summary>
    public interface IPartnerEmailNotifier
    {
        void Enqueue(string eventType, string entityType, int entityId, int partnerId,
            PartnerEmailPayload payload);
    }
}
