namespace SV22T1080045.Shop.Common.Helpers
{
    public static class ProductImageUrlHelper
    {
        public const string ProductImagesWebRoot = "/images/products";

        public static string? Normalize(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                return null;

            if (imageUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                imageUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return imageUrl;
            }

            var url = imageUrl.StartsWith("/", StringComparison.Ordinal)
                ? imageUrl
                : $"{ProductImagesWebRoot}/{ExtractFileName(imageUrl)}";

            return ResolveLocalImageUrl(url);
        }

        private static string? ResolveLocalImageUrl(string url)
        {
            var wwwroot = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            if (!Directory.Exists(wwwroot))
                return url;

            var relativePath = url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            if (File.Exists(Path.Combine(wwwroot, relativePath)))
                return url;

            var fallback = $"{ProductImagesWebRoot}/no-image.jpg";
            var fallbackPath = Path.Combine(wwwroot, fallback.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(fallbackPath) ? fallback : null;
        }

        public static string? ExtractFileName(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                return null;

            return Path.GetFileName(imageUrl.Replace('\\', '/'));
        }
    }
}
