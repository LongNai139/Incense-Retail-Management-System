using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using SV22T1080045.Shop.Abstractions;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace SV22T1080045.Shop.Admin.Extensions.Authorizations
{
    /// <summary>
    /// Các extension method cho authorization
    /// Đọc permission từ claims (được ghi lúc đăng nhập từ database)
    /// </summary>
    public static class AuthorizationExtensions
    {
        /// <summary>
        /// Loại claim chứa danh sách mã quyền, các mã cách nhau bằng dấu phẩy.
        /// Gộp thành một claim để cookie không bị phình to.
        /// </summary>
        public const string PermissionClaimType = "permissions";

        private const char PermissionSeparator = ',';

        /// <summary>
        /// Kiểm tra user có permission cụ thể không
        /// </summary>
        public static bool HasPermission(this ClaimsPrincipal user, string permission)
        {
            if (!IsAuthenticated(user) || string.IsNullOrWhiteSpace(permission))
                return false;

            // Admin có tất cả quyền
            if (IsAdmin(user))
                return true;

            return GetPermissions(user).Contains(permission.Trim(), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Kiểm tra user có ít nhất 1 permission trong danh sách không
        /// </summary>
        public static bool HasAnyPermission(this ClaimsPrincipal user, params string[] permissions)
        {
            if (!IsAuthenticated(user))
                return false;

            // Admin có tất cả quyền
            if (IsAdmin(user))
                return true;

            var owned = GetPermissions(user);
            return permissions.Any(p => !string.IsNullOrWhiteSpace(p)
                && owned.Contains(p.Trim(), StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Kiểm tra user có tất cả permissions trong danh sách không
        /// </summary>
        public static bool HasAllPermissions(this ClaimsPrincipal user, params string[] permissions)
        {
            if (!IsAuthenticated(user))
                return false;

            // Admin có tất cả quyền
            if (IsAdmin(user))
                return true;

            var owned = GetPermissions(user);
            return permissions.All(p => !string.IsNullOrWhiteSpace(p)
                && owned.Contains(p.Trim(), StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Lấy danh sách permissions của user hiện tại (đọc từ claims)
        /// </summary>
        public static string[] GetPermissions(this ClaimsPrincipal user)
        {
            if (!IsAuthenticated(user))
                return Array.Empty<string>();

            return user.FindAll(PermissionClaimType)
                .SelectMany(c => c.Value.Split(PermissionSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        /// <summary>
        /// Tạo claim permissions từ danh sách mã quyền (dùng khi đăng nhập).
        /// </summary>
        public static Claim CreatePermissionClaim(IEnumerable<string> permissionCodes)
        {
            var value = string.Join(PermissionSeparator, permissionCodes.OrderBy(c => c, StringComparer.Ordinal));
            return new Claim(PermissionClaimType, value);
        }

        public const string RoleIdClaimType = "RoleId";
        public const string AuthFingerprintClaimType = "auth_fp";

        public static string ComputeAuthFingerprint(Customer customer, string? roleName, IEnumerable<string> permissionCodes)
        {
            var codes = permissionCodes
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim().ToLowerInvariant())
                .Distinct(StringComparer.Ordinal)
                .OrderBy(c => c, StringComparer.Ordinal);

            var payload = string.Join("|", new[]
            {
                customer.Id.ToString(),
                customer.RoleId?.ToString() ?? "",
                (roleName ?? customer.Role ?? string.Empty).Trim().ToLowerInvariant(),
                (customer.CustomerName ?? string.Empty).Trim().ToLowerInvariant(),
                (customer.Phone ?? string.Empty).Trim(),
                customer.IsDeleted.ToString()
            }.Concat(codes));

            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        public static List<Claim> BuildBackofficeClaims(Customer customer, string? roleName, IEnumerable<string> permissionCodes)
        {
            var effectiveRole = string.IsNullOrWhiteSpace(roleName) ? customer.Role : roleName;
            var codes = permissionCodes
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, customer.Id.ToString()),
                new Claim(ClaimTypes.Name, customer.CustomerName),
                new Claim(ClaimTypes.MobilePhone, customer.Phone),
                new Claim("CustomerId", customer.Id.ToString()),
                new Claim(ClaimTypes.Role, effectiveRole),
                new Claim(RoleIdClaimType, customer.RoleId?.ToString() ?? string.Empty),
                new Claim(AuthStamp.ClaimType, AuthStamp.Create(customer.Password)),
                new Claim(AuthFingerprintClaimType, ComputeAuthFingerprint(customer, effectiveRole, codes))
            };

            if (codes.Count > 0)
                claims.Add(CreatePermissionClaim(codes));

            return claims;
        }

        /// <summary>
        /// Kiểm tra quyền hiệu lực tại thời điểm request:
        /// - Admin: bypass như claims (RoleId + role claim), giữ nguyên ngữ nghĩa cũ.
        /// - User thường: hỏi thẳng IPermissionService — cache được invalidate khi
        ///   quyền/phân quyền đổi nên quyền bị thu hồi có hiệu lực ngay,
        ///   không chờ cookie claims được làm mới.
        /// </summary>
        public static bool HasEffectivePermission(this ClaimsPrincipal user, IPermissionService permissionService, params string[] permissions)
        {
            if (!IsAuthenticated(user) || permissions.Length == 0)
                return false;

            if (IsAdmin(user))
                return true;

            var userId = user.GetUserId();
            if (userId == null || userId <= 0)
                return false;

            return permissions.Any(p => !string.IsNullOrWhiteSpace(p)
                && permissionService.HasPermission(userId.Value, p.Trim()));
        }

        private static bool IsAuthenticated(ClaimsPrincipal? user)
            => user?.Identity?.IsAuthenticated == true;

        // Không dùng user.IsInRole để tránh đệ quy khi user là CustomClaimsPrincipal
        public static bool IsAdmin(this ClaimsPrincipal user)
        {
            var roleId = user.FindFirst(RoleIdClaimType)?.Value;
            return !string.IsNullOrWhiteSpace(roleId) &&
                user.FindAll(ClaimTypes.Role)
                    .Any(c => string.Equals(c.Value, CustomerRoles.Admin, StringComparison.OrdinalIgnoreCase));
        }
    }
}