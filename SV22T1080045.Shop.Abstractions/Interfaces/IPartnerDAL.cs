using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Abstractions.Interfaces
{
    public interface IPartnerDAL
    {
        // Thông tin Partner
        List<Partner> ListPartners(string? search = null, string? status = null);
        Partner? GetPartnerById(int id);
        Partner? GetPartnerByCode(string partnerCode);
        Partner? GetPartnerByTaxCode(string taxCode);
        int AddPartner(Partner partner);
        bool UpdatePartner(Partner partner);
        bool PartnerCodeExists(string partnerCode, int excludeId);
        /// <summary>Trả về PartnerCode tiếp theo dạng PP0001… (tự sinh khi tạo mới).</summary>
        string GetNextPartnerCode();
        bool TaxCodeExists(string taxCode, int excludeId);

        // Bảng giá Partner
        List<PartnerPrice> ListPrices(int? productId = null, int? partnerId = null);
        PartnerPrice? GetPriceById(int id);
        /// <summary>Đọc giá kèm UPDLOCK/HOLDLOCK trong transaction — chống overlap race.</summary>
        List<PartnerPrice> ListPricesForUpdate(int productId, int? partnerId);
        int AddPrice(PartnerPrice price);
        bool UpdatePrice(PartnerPrice price);
        bool SoftDeletePrice(int id);

        // Nhật ký audit
        void AddAuditLog(PartnerAuditLog log);
        List<PartnerAuditLog> ListAuditLogs(int? partnerId = null, int take = 100);

        // Tra cứu
        bool ProductExists(int productId);
        List<Product> ListActiveProducts();
    }
}
