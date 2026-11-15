using Microsoft.Extensions.Caching.Memory;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class UnitService : IUnitService
    {
        private const int MaxNameLength = 50;

        private readonly IUnitDAL _unitDal;
        private readonly IMemoryCache _cache;
        private const string UnitsCacheKey = "AllUnits";
        private readonly TimeSpan _cacheDuration = TimeSpan.FromHours(1);

        public UnitService(IUnitDAL unitDal, IMemoryCache cache)
        {
            _unitDal = unitDal;
            _cache = cache;
        }

        public List<Unit> ListUnits(int take = 0)
        {
            string cacheKey = take > 0 ? $"{UnitsCacheKey}_Take{take}" : UnitsCacheKey;

            return _cache.GetOrCreate(cacheKey, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = _cacheDuration;
                return _unitDal.ListUnits(take);
            })!;
        }

        public Unit? GetById(int id)
            => _unitDal.GetById(id);

        public (bool Success, string Message, int Id) Add(Unit unit)
        {
            var error = Validate(unit, excludeId: null);
            if (error != null)
                return (false, error, 0);

            var id = _unitDal.Add(unit);
            if (id <= 0)
                return (false, "Không thể thêm đơn vị tính.", 0);

            InvalidateCache();
            return (true, "Thêm đơn vị tính thành công.", id);
        }

        public (bool Success, string Message) Update(Unit unit)
        {
            if (unit.Id <= 0 || _unitDal.GetById(unit.Id) == null)
                return (false, "Đơn vị tính không tồn tại.");

            var error = Validate(unit, excludeId: unit.Id);
            if (error != null)
                return (false, error);

            var result = _unitDal.Update(unit);
            if (!result)
                return (false, "Không thể cập nhật đơn vị tính.");

            InvalidateCache();
            return (true, "Cập nhật đơn vị tính thành công.");
        }

        public (bool Success, string Message) Delete(int id)
        {
            var inUse = _unitDal.CountActiveProducts(id);
            if (inUse > 0)
                return (false, $"Không thể xóa đơn vị tính: đang có {inUse} sản phẩm sử dụng. Hãy chuyển sản phẩm sang đơn vị khác trước.");

            var result = _unitDal.Delete(id);
            if (!result)
                return (false, "Không thể xóa đơn vị tính (có thể đã bị xóa hoặc đang được sử dụng).");

            InvalidateCache();
            return (true, "Đã xóa đơn vị tính.");
        }

        private string? Validate(Unit unit, int? excludeId)
        {
            var name = unit.UnitName?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(name))
                return "Tên đơn vị tính không được để trống.";
            if (name.Length > MaxNameLength)
                return $"Tên đơn vị tính tối đa {MaxNameLength} ký tự.";

            var duplicate = _unitDal.ListUnits()
                .Any(u => u.Id != excludeId &&
                          string.Equals(u.UnitName.Trim(), name, StringComparison.OrdinalIgnoreCase));
            if (duplicate)
                return "Tên đơn vị tính đã tồn tại.";

            unit.UnitName = name;
            return null;
        }

        public void InvalidateCache()
        {
            _cache.Remove(UnitsCacheKey);
            _cache.Remove($"{UnitsCacheKey}_Take10");
            _cache.Remove($"{UnitsCacheKey}_Take20");
            _cache.Remove($"{UnitsCacheKey}_Take50");
        }
    }
}
