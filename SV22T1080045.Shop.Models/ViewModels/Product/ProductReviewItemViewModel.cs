namespace SV22T1080045.Shop.Models.ViewModels.Product
{
    public class ProductReviewItemViewModel
    {
        public int Id { get; set; }
        public string CustomerName { get; set; } = "";
        public int Rating { get; set; }
        public string Content { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }
}
