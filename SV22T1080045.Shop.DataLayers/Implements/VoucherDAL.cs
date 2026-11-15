using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    public class VoucherDAL : IVoucherDAL
    {
        private readonly ShopDbContext _context;

        public VoucherDAL(ShopDbContext context)
        {
            _context = context;
        }

        public Voucher? GetByCode(string code)
        {
            var normalizedCode = code.Trim().ToUpper();
            return _context.Vouchers
                .FirstOrDefault(v => v.Code == normalizedCode && v.IsActive == true);
        }

        public bool Use(string code)
        {
            var normalizedCode = code.Trim().ToUpper();

            // Tăng UsedCount nguyên tử: chỉ thành công khi voucher còn hiệu lực,
            // chưa hết hạn và chưa vượt MaxUsage — chống race vượt lượt dùng.
            // ExpiresAt là ngày cuối cùng được dùng → so theo ngày, không theo thời điểm.
            var rows = _context.Vouchers
                .Where(v => v.Code == normalizedCode
                    && v.IsActive == true
                    && (v.ExpiresAt == null || v.ExpiresAt >= DateTime.Today)
                    && (v.MaxUsage == null || v.UsedCount < v.MaxUsage.Value))
                .ExecuteUpdate(s => s.SetProperty(v => v.UsedCount, v => v.UsedCount + 1));

            return rows > 0;
        }

        public int Add(Voucher v)
        {
            v.Code = v.Code.Trim().ToUpper();
            v.UsedCount = 0;
            v.IsActive = true;
            v.CreatedTime = DateTime.Now;
            v.IsDeleted = false;

            _context.Vouchers.Add(v);
            _context.SaveChanges();
            return v.Id;
        }

        public bool Update(Voucher v)
        {
            v.Code = v.Code.Trim().ToUpper();
            var existing = _context.Vouchers.FirstOrDefault(voucher => voucher.Id == v.Id);
            if (existing == null)
                return false;

            _context.Entry(existing).CurrentValues.SetValues(v);
            return _context.SaveChanges() > 0;
        }

        public bool Delete(int id)
        {
            var voucher = _context.Vouchers.FirstOrDefault(v => v.Id == id);
            if (voucher == null)
                return false;

            voucher.IsActive = false;
            return _context.SaveChanges() > 0;
        }
    }
}
