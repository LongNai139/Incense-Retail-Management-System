using SV22T1080045.Shop.Abstractions.Contracts.Products;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models;
using SV22T1080045.Shop.Abstractions.Models.Management;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.Common.Helpers;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class ProductService : IProductService
    {
        private const string ProductImageFolder = "images/products";

        private readonly IProductDAL _productDal;
        private readonly IFileStorageService _fileStorage;

        public ProductService(IProductDAL productDal, IFileStorageService fileStorage)
        {
            _productDal = productDal;
            _fileStorage = fileStorage;
        }

        public ProductListResult ListProductsFiltered(ProductQuery query)
        {
            query.Page = Math.Max(1, query.Page);
            query.PageSize = Math.Max(1, query.PageSize);
            query.SearchValue = query.SearchValue?.Trim();
            query.Origin = query.Origin?.Trim();
            query.UsageTag = query.UsageTag?.Trim();

            if (query.PriceMin.HasValue && query.PriceMax.HasValue && query.PriceMin > query.PriceMax)
                (query.PriceMin, query.PriceMax) = (query.PriceMax, query.PriceMin);

            var result = _productDal.Query(query);
            var totalPages = Math.Max(1, (int)Math.Ceiling(result.TotalCount / (double)query.PageSize));
            if (query.Page > totalPages)
            {
                query.Page = totalPages;
                result = _productDal.Query(query);
            }
            return result;
        }

        public ProductDashboardData GetManagementDashboardData()
        {
            // TỐI ƯU: Query một lần lấy nhiều sản phẩm, sau đó filter trong memory
            // Thay vì 3 query riêng biệt, chỉ cần 1 query với lấy đủ data
            var allProducts = _productDal.Query(new ProductQuery
            {
                SortBy = "newest",
                Page = 1,
                PageSize = 100  // Lấy đủ để filter cho dashboard
            }).Products;

            // Lọc best seller trong bộ nhớ
            var bestSellers = allProducts
                .OrderByDescending(p => p.SoldCount ?? 0)
                .ThenByDescending(p => p.CreatedTime)
                .Take(5)
                .ToList();

            // Lọc sắp hết hàng trong bộ nhớ
            var lowStockProducts = allProducts
                .Where(p =>
                {
                    var qty = p.Inventory?.Quantity ?? 0;
                    var threshold = p.Inventory?.LowStockThreshold ?? 5;
                    return qty > 0 && qty <= threshold;
                })
                .OrderBy(p => p.Inventory?.Quantity ?? 0)
                .ThenBy(p => p.ProductName)
                .Take(5)
                .ToList();

            // Đếm sản phẩm hết hàng trong bộ nhớ
            var outOfStockCount = allProducts.Count(p =>
            {
                var qty = p.Inventory?.Quantity ?? 0;
                return qty <= 0;
            });

            // Calculate category sales từ bestSellers
            var groups = bestSellers.GroupBy(product => product.CategoryId).Select(group => new ProductCategorySalesData
            {
                CategoryId = group.Key,
                Quantity = group.Sum(product => product.SoldCount ?? 0),
                Revenue = group.Sum(product => (product.SoldCount ?? 0) * product.PriceAfterDiscount)
            }).OrderByDescending(item => item.Revenue).ToList();
            var totalRevenue = groups.Sum(item => item.Revenue);
            foreach (var item in groups)
                item.RevenueShare = totalRevenue == 0 ? 0 : item.Revenue / totalRevenue * 100;

            return new ProductDashboardData
            {
                BestSellers = bestSellers,
                LowStockProducts = lowStockProducts,
                OutOfStockCount = outOfStockCount,
                CategoryRevenueTotal = totalRevenue,
                CategorySales = groups
            };
        }

        public int GetNewestPageForProduct(int productId, int pageSize)
            => _productDal.GetNewestPageForProduct(productId, Math.Max(1, pageSize));

        public List<Product> ListProducts(string? searchValue = null, int take = 0, string sortBy = "newest")
            => _productDal.List(searchValue, take, sortBy);

        public List<Product> ListRelatedProducts(int productId, int categoryId, int take = 0)
            => _productDal.ListByCategory(categoryId, productId, take);

        public Product? GetProduct(int id)
            => _productDal.GetById(id);

        public bool DeleteProduct(int id)
            => _productDal.Delete(id);

        public void RecalculateSoldCount(int productId)
            => _productDal.SetSoldCount(productId, _productDal.GetCompletedSoldQuantity(productId));

        public int SaveProduct(ProductSaveRequest request)
        {
            var productName = (request.ProductName ?? string.Empty).Trim();
            ValidateSaveRequest(request, productName);

            if (_productDal.IsNameExists(productName, request.Id))
                throw new InvalidOperationException("Tên sản phẩm đã tồn tại.");

            var existing = request.Id > 0 ? _productDal.GetById(request.Id) : null;
            if (request.Id > 0 && existing == null)
                throw new InvalidOperationException("Sản phẩm không tồn tại hoặc đã bị xóa.");

            var imageUrl = ResolveImageUrl(request.UploadPhoto, request.ExistingImageUrl, existing?.ImageUrl);
            var imageUrl2 = ResolveImageUrl(request.UploadPhoto2, request.ExistingImageUrl2, existing?.ImageUrl2);
            var imageUrl3 = ResolveImageUrl(request.UploadPhoto3, request.ExistingImageUrl3, existing?.ImageUrl3);
            var imageUrl4 = ResolveImageUrl(request.UploadPhoto4, request.ExistingImageUrl4, existing?.ImageUrl4);

            var salePrice = request.SalePrice > 0 ? request.SalePrice : request.OriginalPrice;
            var priceAfterDiscount = CalculatePriceAfterDiscount(salePrice, request.DiscountPercent);

            var product = new Product
            {
                Id = request.Id,
                ProductName = productName,
                UnitId = request.UnitId,
                CategoryId = request.CategoryId,
                ImportPrice = request.ImportPrice,
                SalePrice = salePrice,
                DiscountPercent = request.DiscountPercent,
                OriginalPrice = salePrice,
                PriceAfterDiscount = priceAfterDiscount,
                BurningTime = request.BurningTime?.Trim(),
                Ingredient = request.Ingredient?.Trim(),
                Description = request.Description?.Trim(),
                Origin = request.Origin?.Trim(),
                AgeYear = request.AgeYear?.Trim(),
                OilContent = request.OilContent?.Trim(),
                Length = request.Length?.Trim(),
                Weight = request.Weight?.Trim(),
                UsageTags = request.UsageTags?.Trim(),
                Quantity = existing?.Inventory?.Quantity ?? 0,
                Inventory = new ProductInventory
                {
                    ProductId = request.Id,
                    Quantity = existing?.Inventory?.Quantity ?? 0,
                    LowStockThreshold = request.LowStockThreshold.GetValueOrDefault(5),
                    UpdatedTime = DateTime.Now
                },
                SoldCount = existing?.SoldCount ?? 0,
                Rating = existing?.Rating,
                ReviewCount = existing?.ReviewCount ?? 0,
                ImageUrl = imageUrl,
                ImageUrl2 = imageUrl2,
                ImageUrl3 = imageUrl3,
                ImageUrl4 = imageUrl4,
                CreatedTime = existing?.CreatedTime ?? DateTime.Now,
                IsDeleted = existing?.IsDeleted ?? false
            };

            if (product.Id == 0)
                return _productDal.Add(product);

            _productDal.Update(product);
            return product.Id;
        }

        private void ValidateSaveRequest(ProductSaveRequest request, string productName)
        {
            if (string.IsNullOrWhiteSpace(productName))
                throw new InvalidOperationException("Tên sản phẩm không được để trống.");

            if (request.CategoryId <= 0 || !_productDal.CategoryExists(request.CategoryId))
                throw new InvalidOperationException("Loại hàng không tồn tại.");

            if (request.UnitId <= 0 || !_productDal.UnitExists(request.UnitId))
                throw new InvalidOperationException("Đơn vị tính không tồn tại.");

            if (request.ImportPrice < 0)
                throw new InvalidOperationException("Giá nhập không hợp lệ.");

            if (request.SalePrice < 0 || request.OriginalPrice < 0)
                throw new InvalidOperationException("Giá bán không hợp lệ.");

            if (request.DiscountPercent < 0 || request.DiscountPercent > 100)
                throw new InvalidOperationException("Giảm giá chỉ được trong khoảng 0 đến 100%.");

            if (request.PriceAfterDiscount < 0)
                throw new InvalidOperationException("Giá sau giảm không hợp lệ.");

            // VND nguyên: giá nhập/bán phải là số nguyên — giá lẻ sẽ chảy vào
            // OrderDetail.UnitPrice → FinalAmount → công nợ không tất toán được.
            if (request.ImportPrice != decimal.Truncate(request.ImportPrice)
                || request.SalePrice != decimal.Truncate(request.SalePrice)
                || request.OriginalPrice != decimal.Truncate(request.OriginalPrice))
                throw new InvalidOperationException("Giá sản phẩm phải là số nguyên (VND).");

            if (request.PriceAfterDiscount > 0)
            {
                var salePrice = request.SalePrice > 0 ? request.SalePrice : request.OriginalPrice;
                if (request.PriceAfterDiscount > salePrice)
                    throw new InvalidOperationException("Giá sau giảm không được lớn hơn giá bán.");
            }

            ValidateNonNegative(request.LowStockThreshold, "Ngưỡng sắp hết hàng không hợp lệ.");

            ValidateImageUpload(request.UploadPhoto);
            ValidateImageUpload(request.UploadPhoto2);
            ValidateImageUpload(request.UploadPhoto3);
            ValidateImageUpload(request.UploadPhoto4);
        }

        private static void ValidateNonNegative(int? value, string errorMessage)
        {
            if (value.HasValue && value.Value < 0)
                throw new InvalidOperationException(errorMessage);
        }

        private static decimal CalculatePriceAfterDiscount(decimal salePrice, decimal discountPercent)
            => ProductPricingRules.CalculatePriceAfterDiscount(salePrice, discountPercent);

        private const int MaxImageUploadBytes = 5 * 1024 * 1024;

        private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".gif", ".webp"
        };

        private static void ValidateImageUpload(FileUploadData? upload)
        {
            if (upload == null)
                return;

            if (!upload.HasContent)
                throw new InvalidOperationException("Tệp ảnh tải lên không hợp lệ.");

            if (upload.Content.Length > MaxImageUploadBytes)
                throw new InvalidOperationException("Tệp ảnh vượt quá dung lượng cho phép (5MB).");

            if (string.IsNullOrWhiteSpace(upload.ContentType) ||
                !upload.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Chỉ chấp nhận tải lên tệp ảnh.");
            }

            var extension = Path.GetExtension(upload.FileName);
            if (!AllowedImageExtensions.Contains(extension))
                throw new InvalidOperationException("Chỉ chấp nhận ảnh JPG, PNG, GIF hoặc WebP.");

            if (!HasImageSignature(upload.Content, extension))
                throw new InvalidOperationException("Nội dung tệp không phải ảnh hợp lệ.");
        }

        private static bool HasImageSignature(byte[] content, string extension)
        {
            return extension.ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF,
                ".png" => content.Length >= 8 && content[0] == 0x89 && content[1] == 0x50 && content[2] == 0x4E && content[3] == 0x47,
                ".gif" => content.Length >= 6 &&
                    (content[0] == (byte)'G' && content[1] == (byte)'I' && content[2] == (byte)'F'),
                ".webp" => content.Length >= 12 &&
                    content[0] == (byte)'R' && content[1] == (byte)'I' && content[2] == (byte)'F' && content[3] == (byte)'F' &&
                    content[8] == (byte)'W' && content[9] == (byte)'E' && content[10] == (byte)'B' && content[11] == (byte)'P',
                _ => false
            };
        }

        private string? ResolveImageUrl(FileUploadData? upload, string? existingImageUrl, string? currentImageUrl)
        {
            if (upload?.HasContent == true)
            {
                var storedFileName = _fileStorage.SaveFile(upload, ProductImageFolder);
                var newUrl = ProductImageUrlHelper.Normalize(storedFileName);

                var oldFileName = ProductImageUrlHelper.ExtractFileName(currentImageUrl);
                if (!string.IsNullOrWhiteSpace(oldFileName))
                    _fileStorage.DeleteFile(ProductImageFolder, oldFileName);

                return newUrl;
            }

            if (!string.IsNullOrWhiteSpace(existingImageUrl))
                return ProductImageUrlHelper.Normalize(existingImageUrl);

            return ProductImageUrlHelper.Normalize(currentImageUrl);
        }
    }
}
