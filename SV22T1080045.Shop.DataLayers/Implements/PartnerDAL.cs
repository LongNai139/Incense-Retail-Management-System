using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    public class PartnerDAL : IPartnerDAL
    {
        private readonly ShopDbContext _context;

        public PartnerDAL(ShopDbContext context)
        {
            _context = context;
        }

        // ===== Partner =====

        public List<Partner> ListPartners(string? search = null, string? status = null)
        {
            var query = _context.Partners.AsNoTracking().Where(p => !p.IsDeleted);

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(p => p.Status == status);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim();
                query = query.Where(p =>
                    p.PartnerCode.Contains(s) ||
                    p.CompanyName.Contains(s) ||
                    (p.Phone != null && p.Phone.Contains(s)) ||
                    (p.TaxCode != null && p.TaxCode.Contains(s)));
            }

            return query.OrderBy(p => p.PartnerCode).ToList();
        }

        public Partner? GetPartnerById(int id)
        {
            return _context.Partners.AsNoTracking()
                .FirstOrDefault(p => p.Id == id && !p.IsDeleted);
        }

        public Partner? GetPartnerByCode(string partnerCode)
        {
            return _context.Partners.AsNoTracking()
                .FirstOrDefault(p => p.PartnerCode == partnerCode && !p.IsDeleted);
        }

        public Partner? GetPartnerByTaxCode(string taxCode)
        {
            return _context.Partners.AsNoTracking()
                .FirstOrDefault(p => p.TaxCode == taxCode && !p.IsDeleted);
        }

        public int AddPartner(Partner partner)
        {
            _context.Partners.Add(partner);
            _context.SaveChanges();
            return partner.Id;
        }

        public bool UpdatePartner(Partner partner)
        {
            // Nếu context đang track một instance khác cùng Id (vd vừa Add xong),
            // copy giá trị sang instance đó thay vì Update() gây identity conflict.
            var tracked = _context.Partners.Local.FirstOrDefault(p => p.Id == partner.Id);
            if (tracked != null && !ReferenceEquals(tracked, partner))
            {
                _context.Entry(tracked).CurrentValues.SetValues(partner);
                tracked.UpdatedTime = DateTime.Now;
            }
            else
            {
                _context.Partners.Update(partner);
                partner.UpdatedTime = DateTime.Now;
            }
            return _context.SaveChanges() > 0;
        }

        public bool PartnerCodeExists(string partnerCode, int excludeId)
        {
            return _context.Partners.Any(p =>
                p.PartnerCode == partnerCode && !p.IsDeleted && p.Id != excludeId);
        }

        public string GetNextPartnerCode()
        {
            var codes = _context.Partners.AsNoTracking()
                .Where(p => !p.IsDeleted && p.PartnerCode.StartsWith("PP"))
                .Select(p => p.PartnerCode)
                .ToList();

            var max = 0;
            foreach (var code in codes)
            {
                if (int.TryParse(code[2..], out var n) && n > max)
                    max = n;
            }
            return $"PP{(max + 1):D4}";
        }

        public bool TaxCodeExists(string taxCode, int excludeId)
        {
            return _context.Partners.Any(p =>
                p.TaxCode == taxCode && !p.IsDeleted && p.Id != excludeId);
        }

        // ===== PartnerPrice =====

        public List<PartnerPrice> ListPrices(int? productId = null, int? partnerId = null)
        {
            var query = _context.PartnerPrices.AsNoTracking()
                .Where(p => !p.IsDeleted)
                .Include(p => p.Product)
                .Include(p => p.Partner)
                .AsQueryable();

            if (productId.HasValue)
                query = query.Where(p => p.ProductId == productId.Value);
            if (partnerId.HasValue)
                query = query.Where(p => p.PartnerId == partnerId.Value);

            return query.OrderByDescending(p => p.EffectiveFrom).ToList();
        }

        public PartnerPrice? GetPriceById(int id)
        {
            return _context.PartnerPrices.AsNoTracking()
                .Include(p => p.Product)
                .Include(p => p.Partner)
                .FirstOrDefault(p => p.Id == id && !p.IsDeleted);
        }

        public List<PartnerPrice> ListPricesForUpdate(int productId, int? partnerId)
        {
            // UPDLOCK + HOLDLOCK giữ khóa range đến hết transaction — serialize các lần set giá đồng thời.
            var sql = $@"SELECT * FROM PartnerPrices WITH (UPDLOCK, HOLDLOCK)
                        WHERE ProductId = {productId} AND IsDeleted = 0
                          AND {(partnerId.HasValue ? $"PartnerId = {partnerId.Value}" : "PartnerId IS NULL")}";
            return _context.PartnerPrices.FromSqlRaw(sql).ToList();
        }

        public int AddPrice(PartnerPrice price)
        {
            _context.PartnerPrices.Add(price);
            _context.SaveChanges();
            return price.Id;
        }

        public bool UpdatePrice(PartnerPrice price)
        {
            var tracked = _context.PartnerPrices.Local.FirstOrDefault(p => p.Id == price.Id);
            if (tracked != null && !ReferenceEquals(tracked, price))
            {
                _context.Entry(tracked).CurrentValues.SetValues(price);
                tracked.UpdatedTime = DateTime.Now;
            }
            else
            {
                _context.PartnerPrices.Update(price);
                price.UpdatedTime = DateTime.Now;
            }
            return _context.SaveChanges() > 0;
        }

        public bool SoftDeletePrice(int id)
        {
            var price = _context.PartnerPrices.FirstOrDefault(p => p.Id == id && !p.IsDeleted);
            if (price == null)
                return false;
            price.IsDeleted = true;
            price.UpdatedTime = DateTime.Now;
            return _context.SaveChanges() > 0;
        }

        // ===== NHẬT KÝ =====

        public void AddAuditLog(PartnerAuditLog log)
        {
            _context.PartnerAuditLogs.Add(log);
            _context.SaveChanges();
        }

        public List<PartnerAuditLog> ListAuditLogs(int? partnerId = null, int take = 100)
        {
            var query = _context.PartnerAuditLogs.AsNoTracking().AsQueryable();
            if (partnerId.HasValue)
                query = query.Where(l => l.PartnerId == partnerId.Value);
            return query.OrderByDescending(l => l.CreatedTime).Take(take).ToList();
        }

        // ===== TRA CỨU =====

        public bool ProductExists(int productId)
        {
            return _context.Products.Any(p => p.Id == productId && !p.IsDeleted);
        }

        public List<Product> ListActiveProducts()
        {
            return _context.Products.AsNoTracking()
                .Where(p => !p.IsDeleted)
                .OrderBy(p => p.ProductName)
                .ToList();
        }
    }
}
