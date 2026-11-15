using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    public class ProductReviewDAL : IProductReviewDAL
    {
        private readonly ShopDbContext _context;

        public ProductReviewDAL(ShopDbContext context)
        {
            _context = context;
        }

        public int Add(ProductReview review)
        {
            _context.ProductReviews.Add(review);
            _context.SaveChanges();
            return review.Id;
        }

        public List<ProductReview> GetByProduct(int productId, int take = 50)
        {
            return _context.ProductReviews
                .Where(r => r.ProductId == productId && !r.IsDeleted)
                .OrderByDescending(r => r.CreatedAt)
                .Take(take)
                .ToList();
        }

        public int GetCount(int productId)
        {
            return _context.ProductReviews
                .Count(r => r.ProductId == productId && !r.IsDeleted);
        }

        public double GetAverageRating(int productId)
        {
            var ratings = _context.ProductReviews
                .Where(r => r.ProductId == productId && !r.IsDeleted)
                .Select(r => r.Rating)
                .ToList();

            return ratings.Count == 0 ? 0 : ratings.Average();
        }

        public int[] GetRatingDistribution(int productId)
        {
            var distribution = new int[6]; // index 1..5
            var counts = _context.ProductReviews
                .Where(r => r.ProductId == productId && !r.IsDeleted)
                .GroupBy(r => r.Rating)
                .Select(g => new { Star = g.Key, Count = g.Count() })
                .ToList();

            foreach (var item in counts)
            {
                if (item.Star >= 1 && item.Star <= 5)
                    distribution[item.Star] = item.Count;
            }

            return distribution;
        }
    }
}
