using Microsoft.Extensions.Caching.Memory;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class CategoryService : ICategoryService
    {
        private const int MaxNameLength = 100;
        private const int MaxDescriptionLength = 500;

        private readonly ICategoryDAL _categoryDal;
        private readonly IMemoryCache _cache;
        private const string CategoriesCacheKey = "AllCategories";
        private readonly TimeSpan _cacheDuration = TimeSpan.FromHours(1);

        public CategoryService(ICategoryDAL categoryDal, IMemoryCache cache)
        {
            _categoryDal = categoryDal;
            _cache = cache;
        }

        public List<Category> ListCategories(int take = 0)
        {
            string cacheKey = take > 0 ? $"{CategoriesCacheKey}_Take{take}" : CategoriesCacheKey;

            return _cache.GetOrCreate(cacheKey, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = _cacheDuration;
                return _categoryDal.ListCategories(take);
            })!;
        }

        public Category? GetById(int id)
            => _categoryDal.GetById(id);

        public (bool Success, string Message, int Id) Add(Category category)
        {
            var error = Validate(category, excludeId: null);
            if (error != null)
                return (false, error, 0);

            var id = _categoryDal.Add(category);
            if (id <= 0)
                return (false, "Không thể thêm danh mục.", 0);

            InvalidateCache();
            return (true, "Thêm danh mục thành công.", id);
        }

        public (bool Success, string Message) Update(Category category)
        {
            if (category.Id <= 0 || _categoryDal.GetById(category.Id) == null)
                return (false, "Danh mục không tồn tại.");

            var error = Validate(category, excludeId: category.Id);
            if (error != null)
                return (false, error);

            var result = _categoryDal.Update(category);
            if (!result)
                return (false, "Không thể cập nhật danh mục.");

            InvalidateCache();
            return (true, "Cập nhật danh mục thành công.");
        }

        public (bool Success, string Message) Delete(int id)
        {
            var inUse = _categoryDal.CountActiveProducts(id);
            if (inUse > 0)
                return (false, $"Không thể xóa danh mục: đang có {inUse} sản phẩm sử dụng. Hãy chuyển sản phẩm sang danh mục khác trước.");

            var result = _categoryDal.Delete(id);
            if (!result)
                return (false, "Không thể xóa danh mục (có thể đã bị xóa hoặc đang được sử dụng).");

            InvalidateCache();
            return (true, "Đã xóa danh mục.");
        }

        private string? Validate(Category category, int? excludeId)
        {
            var name = category.CategoryName?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(name))
                return "Tên danh mục không được để trống.";
            if (name.Length > MaxNameLength)
                return $"Tên danh mục tối đa {MaxNameLength} ký tự.";
            if ((category.Description?.Length ?? 0) > MaxDescriptionLength)
                return $"Mô tả tối đa {MaxDescriptionLength} ký tự.";

            var duplicate = _categoryDal.ListCategories()
                .Any(c => c.Id != excludeId &&
                          string.Equals(c.CategoryName.Trim(), name, StringComparison.OrdinalIgnoreCase));
            if (duplicate)
                return "Tên danh mục đã tồn tại.";

            category.CategoryName = name;
            category.Description = string.IsNullOrWhiteSpace(category.Description) ? null : category.Description.Trim();
            return null;
        }

        public void InvalidateCache()
        {
            _cache.Remove(CategoriesCacheKey);
            _cache.Remove($"{CategoriesCacheKey}_Take10");
            _cache.Remove($"{CategoriesCacheKey}_Take20");
            _cache.Remove($"{CategoriesCacheKey}_Take50");
        }
    }
}
