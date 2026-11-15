using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Abstractions.Interfaces
{
    public interface IProductReviewDAL
    {
        int Add(ProductReview review);
        List<ProductReview> GetByProduct(int productId, int take = 50);
        int GetCount(int productId);
        double GetAverageRating(int productId);
        int[] GetRatingDistribution(int productId);
    }
}
