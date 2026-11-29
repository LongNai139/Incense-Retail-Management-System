using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface IPartnerService
    {
        // Thông tin Partner
        List<Partner> ListPartners(string? search = null, string? status = null);
        Partner? GetPartner(int id);
        (bool Success, string Message, int Id) CreatePartner(PartnerSaveRequest request, int actorId, string? reason = null);
        (bool Success, string Message) UpdatePartner(PartnerSaveRequest request, int actorId, string? reason = null);
        (bool Success, string Message) ChangePartnerStatus(int id, string status, int actorId, string? reason = null);
        (bool Success, string Message) DeletePartner(int id, int actorId);

        // Bảng giá Partner
        List<PartnerPrice> ListPrices(int? productId = null, int? partnerId = null);
        PartnerPrice? GetPrice(int id);
        (bool Success, string Message, int Id) SetPartnerPrice(int productId, int? partnerId, decimal unitPrice,
            DateTime effectiveFrom, int actorId);
        (bool Success, string Message) DeletePrice(int id, int actorId);

        // Nhật ký audit
        List<PartnerAuditLog> ListAuditLogs(int? partnerId = null, int take = 100);
        List<Product> ListActiveProducts();
        List<Partner> ListActivePartners();
    }
}
