using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using System.Security.Claims;

namespace SV22T1080045.Shop.Controllers
{
    public class ReviewController : Controller
    {
        private readonly IProductReviewService _reviewService;

        public ReviewController(IProductReviewService reviewService)
        {
            _reviewService = reviewService;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Add(int productId, int rating, string? content, string? customerName)
        {
            var customerId = GetCurrentCustomerId();
            if (customerId <= 0)
                return Json(new { success = false, message = "Vui lòng đăng nhập để gửi đánh giá." });

            var (success, message) = _reviewService.AddReview(
                productId,
                customerId,
                customerName,
                rating,
                content);

            return Json(new { success, message });
        }

        private int GetCurrentCustomerId()
        {
            var claim = User.FindFirst("CustomerId") ?? User.FindFirst(ClaimTypes.NameIdentifier);
            return claim != null && int.TryParse(claim.Value, out var id) ? id : 0;
        }
    }
}
