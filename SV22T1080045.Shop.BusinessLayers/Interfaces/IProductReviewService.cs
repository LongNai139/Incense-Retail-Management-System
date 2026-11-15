using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public class ProductReviewItem
    {
        public int Id { get; set; }
        public string CustomerName { get; set; } = "";
        public int Rating { get; set; }
        public string Content { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    public interface IProductReviewService
    {
        List<ProductReviewItem> GetReviews(int productId, int take = 20);
        int GetReviewCount(int productId);
        double GetAverageRating(int productId);
        int[] GetRatingDistribution(int productId);
        (bool Success, string Message) AddReview(int productId, int? customerId, string? customerName, int rating, string? content);
    }
}
