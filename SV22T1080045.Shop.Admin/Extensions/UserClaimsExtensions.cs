using System.Security.Claims;

namespace SV22T1080045.Shop.Admin.Extensions
{
    /// <summary>
    /// Đọc định danh người dùng hiện tại từ claims đăng nhập backoffice.
    /// Một nơi duy nhất — controller không tự FindFirst/parse claim nữa.
    /// Trả null khi chưa đăng nhập hoặc claim không hợp lệ.
    /// </summary>
    public static class UserClaimsExtensions
    {
        /// <summary>
        /// Id khách hàng/nhân viên đang đăng nhập (Customers.Id).
        /// Ưu tiên claim "CustomerId", fallback NameIdentifier — cả hai do
        /// BuildBackofficeClaims phát ra với cùng một giá trị.
        /// </summary>
        public static int? GetUserId(this ClaimsPrincipal user)
        {
            var claim = user.FindFirst("CustomerId") ?? user.FindFirst(ClaimTypes.NameIdentifier);
            return claim != null && int.TryParse(claim.Value, out var id) ? id : null;
        }
    }
}
