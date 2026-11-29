using Microsoft.AspNetCore.Mvc.Filters;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using System.Security.Claims;

namespace SV22T1080045.Shop.Admin.Extensions.Authorizations
{
    /// <summary>
    /// Kết hợp permission (claims) + phòng ban đang hoạt động (DB, kiểm tra trực tiếp —
    /// không phụ thuộc snapshot cookie). Dùng cho nghiệp vụ nhạy cảm:
    /// [DepartmentPermission(PermissionConstants.ApproveStockDocument, DepartmentCodes.Warehouse, DepartmentCodes.Management)]
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public class DepartmentPermissionAttribute : Attribute, IAsyncAuthorizationFilter
    {
        private readonly string[] _permissions;
        private readonly string[] _departmentCodes;

        public DepartmentPermissionAttribute(string permission, params string[] departmentCodes)
            : this(new[] { permission }, departmentCodes)
        {
        }

        /// <summary>Nhiều permission = OR (giống [Permission]), department vẫn bắt buộc.</summary>
        public DepartmentPermissionAttribute(string[] permissions, params string[] departmentCodes)
        {
            _permissions = permissions;
            _departmentCodes = departmentCodes;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var user = context.HttpContext.User;
            if (user.Identity?.IsAuthenticated != true)
            {
                context.Result = new Microsoft.AspNetCore.Mvc.ChallengeResult();
                return;
            }

            // 1. Permission hiệu lực: user thường kiểm tra trực tiếp DB (cache đã
            // invalidate khi quyền đổi); Admin bypass theo claims.
            var permissionService = context.HttpContext.RequestServices
                .GetService(typeof(IPermissionService)) as IPermissionService;
            var hasPermission = permissionService != null
                ? user.HasEffectivePermission(permissionService, _permissions)
                : user.HasAnyPermission(_permissions);
            if (!hasPermission)
            {
                context.Result = new Microsoft.AspNetCore.Mvc.ForbidResult();
                return;
            }

            // 2. Department từ DB hiện tại — luôn mới, không phụ thuộc cookie cũ.
            // Admin bypass giống HasPermission/HasEffectivePermission: Admin không
            // bị ràng buộc phòng ban (chỉ staff mới cần phân công active). Thiếu
            // bypass này khiến Admin bị Forbid → AccessDenied → redirect về
            // Management/Index → Forbid lặp lại (ERR_TOO_MANY_REDIRECTS).
            if (user.IsAdmin())
            {
                await Task.CompletedTask;
                return;
            }

            var userId = user.GetUserId() ?? 0;
            if (userId <= 0)
            {
                context.Result = new Microsoft.AspNetCore.Mvc.ForbidResult();
                return;
            }

            var departmentService = context.HttpContext.RequestServices
                .GetService(typeof(IDepartmentService)) as IDepartmentService;
            if (departmentService == null || !departmentService.HasAnyActiveDepartment(userId, _departmentCodes))
            {
                context.Result = new Microsoft.AspNetCore.Mvc.ForbidResult();
                return;
            }

            await Task.CompletedTask;
        }
    }
}
