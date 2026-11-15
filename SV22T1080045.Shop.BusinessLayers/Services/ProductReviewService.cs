using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class ProductReviewService : IProductReviewService
    {
        private const int MaxContentLength = 1000;
        private const int MaxNameLength = 100;

        private readonly IProductReviewDAL _reviewDal;
        private readonly IProductDAL _productDal;

        public ProductReviewService(IProductReviewDAL reviewDal, IProductDAL productDal)
        {
            _reviewDal = reviewDal;
            _productDal = productDal;
        }

        public List<ProductReviewItem> GetReviews(int productId, int take = 20)
        {
            return _reviewDal.GetByProduct(productId, take)
                .Select(r => new ProductReviewItem
                {
                    Id = r.Id,
                    CustomerName = string.IsNullOrWhiteSpace(r.CustomerName) ? "Khách hàng" : r.CustomerName,
                    Rating = r.Rating,
                    Content = r.Content,
                    CreatedAt = r.CreatedAt
                })
                .ToList();
        }

        public int GetReviewCount(int productId) => _reviewDal.GetCount(productId);

        public double GetAverageRating(int productId) => _reviewDal.GetAverageRating(productId);

        public int[] GetRatingDistribution(int productId) => _reviewDal.GetRatingDistribution(productId);

        public (bool Success, string Message) AddReview(int productId, int? customerId, string? customerName, int rating, string? content)
        {
            if (rating < 1 || rating > 5)
                return (false, "Đánh giá sao phải từ 1 đến 5.");

            var trimmedContent = content?.Trim() ?? "";
            if (trimmedContent.Length < 3)
                return (false, "Nhận xét cần ít nhất 3 ký tự.");
            if (trimmedContent.Length > MaxContentLength)
                return (false, $"Nhận xét tối đa {MaxContentLength} ký tự.");

            var product = _productDal.GetById(productId);
            if (product == null)
                return (false, "Sản phẩm không tồn tại.");

            var trimmedName = customerName?.Trim();
            if (string.IsNullOrWhiteSpace(trimmedName))
                trimmedName = null;
            else if (trimmedName.Length > MaxNameLength)
                trimmedName = trimmedName[..MaxNameLength];

            _reviewDal.Add(new ProductReview
            {
                ProductId = productId,
                CustomerId = customerId,
                CustomerName = trimmedName,
                Rating = rating,
                Content = trimmedContent
            });

            SyncProductRating(productId);
            return (true, "Cảm ơn bạn đã đánh giá sản phẩm.");
        }

        private void SyncProductRating(int productId)
        {
            var product = _productDal.GetById(productId);
            if (product == null)
                return;

            var count = _reviewDal.GetCount(productId);
            var average = _reviewDal.GetAverageRating(productId);

            product.ReviewCount = count;
            product.Rating = count == 0 ? 0 : (int)Math.Round(average);
            _productDal.Update(product);
        }
    }
}
