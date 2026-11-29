using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Quản lý phòng ban & phân công nhân viên. Department KHÔNG cấp quyền —
    /// chỉ là thuộc tính tổ chức dùng cho authorization theo phòng ban và báo cáo.
    /// </summary>
    public class DepartmentService : IDepartmentService
    {
        private readonly IDepartmentDAL _departmentDAL;
        private readonly IAccountService _accountService;
        private readonly ShopDbContext _context;

        public DepartmentService(IDepartmentDAL departmentDAL, IAccountService accountService, ShopDbContext context)
        {
            _departmentDAL = departmentDAL;
            _accountService = accountService;
            _context = context;
        }

        public List<Department> ListDepartments(bool includeInactive = false)
            => _departmentDAL.ListDepartments(includeInactive);

        public List<DepartmentAssignment> ListAssignments(bool activeOnly = true)
            => _departmentDAL.ListAssignments(activeOnly);

        public List<Customer> ListAssignableCustomers()
            => _departmentDAL.ListBackofficeCustomers()
                .Where(c => _accountService.IsBackofficeRole(_accountService.GetEffectiveRoleName(c)))
                .ToList();

        public (bool Success, string Message) SaveDepartment(int id, string code, string name, string? description, bool isActive)
        {
            code = code?.Trim() ?? "";
            name = name?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
                return (false, "Mã và tên phòng ban không được để trống.");
            if (_departmentDAL.CodeExists(code, id))
                return (false, "Mã phòng ban đã tồn tại.");

            if (id > 0)
            {
                var existing = _departmentDAL.GetDepartment(id);
                if (existing == null)
                    return (false, "Phòng ban không tồn tại.");

                // Phòng ban hệ thống: mã Code được authorization tham chiếu trực tiếp
                // (DepartmentCodes) và IsActive=false sẽ chặn mọi kiểm tra phòng ban —
                // chỉ cho sửa tên/mô tả.
                if (existing.IsSystem &&
                    (!string.Equals(existing.Code, code, StringComparison.OrdinalIgnoreCase) || !isActive))
                    return (false, "Phòng ban hệ thống không thể đổi mã hoặc ngừng hoạt động.");

                existing.Code = code;
                existing.Name = name;
                existing.Description = description?.Trim();
                existing.IsActive = isActive;
                return _departmentDAL.UpdateDepartment(existing)
                    ? (true, "Cập nhật phòng ban thành công.")
                    : (false, "Không thể cập nhật phòng ban.");
            }

            var department = new Department
            {
                Code = code,
                Name = name,
                Description = description?.Trim(),
                IsActive = isActive,
                IsSystem = false
            };
            _departmentDAL.AddDepartment(department);
            return (true, "Tạo phòng ban thành công.");
        }

        public (bool Success, string Message) AssignDepartment(int customerId, int departmentId, bool isPrimary, int assignedBy)
        {
            if (customerId <= 0 || departmentId <= 0 || assignedBy <= 0)
                return (false, "Dữ liệu phân công không hợp lệ.");

            using var transaction = _context.Database.BeginTransaction();
            try
            {
                var customer = _context.Customers
                    .FirstOrDefault(c => c.Id == customerId && !c.IsDeleted);
                if (customer == null)
                    return (false, "Nhân viên không tồn tại.");

                // Chỉ gán cho tài khoản backoffice — dùng nguồn role chuẩn
                // (RoleEntity/RoleId → fallback Role string) giống authentication.
                var roleName = _accountService.GetEffectiveRoleName(customer);
                if (!_accountService.IsBackofficeRole(roleName))
                    return (false, "Chỉ có thể phân công cho tài khoản nhân viên/quản trị.");

                var department = _context.Departments.AsNoTracking()
                    .FirstOrDefault(d => d.Id == departmentId && d.IsActive);
                if (department == null)
                    return (false, "Phòng ban không tồn tại hoặc đã ngừng hoạt động.");

                // Khóa customer row để serialize các lần phân công đồng thời.
                _context.Customers
                    .FromSqlRaw("SELECT * FROM Customers WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", customerId)
                    .AsNoTracking()
                    .FirstOrDefault();

                if (_departmentDAL.GetActiveAssignment(customerId, departmentId) != null)
                    return (false, "Nhân viên đã được phân công vào phòng ban này.");

                var now = DateTime.Now;

                // index duy nhất UX_DepartmentAssignments_Primary kiểm tra ở từng
                // statement: phải clear primary cũ TRƯỚC rồi mới insert primary mới,
                // nếu không INSERT sẽ vi phạm index khi còn primary cũ active.
                if (isPrimary)
                {
                    _departmentDAL.ClearPrimaryFlags(customerId, 0);
                    _context.SaveChanges();
                }

                var assignment = new DepartmentAssignment
                {
                    CustomerId = customerId,
                    DepartmentId = departmentId,
                    IsPrimary = isPrimary,
                    AssignedFrom = now,
                    AssignedTo = null,
                    AssignedBy = assignedBy,
                    EndedBy = null,
                    CreatedTime = now
                };
                _context.DepartmentAssignments.Add(assignment);
                _context.SaveChanges();

                transaction.Commit();
                return (true, $"Đã phân công {customer.CustomerName} vào {department.Name}.");
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return (false, $"Lỗi phân công: {ex.Message}");
            }
        }

        public (bool Success, string Message) EndAssignment(int assignmentId, int endedBy)
        {
            if (assignmentId <= 0 || endedBy <= 0)
                return (false, "Dữ liệu không hợp lệ.");

            // Đọc trước để biết CustomerId, khóa customer row (canonical order:
            // Customer → assignment) rồi đọc lại assignment trong cùng transaction
            // để serialize với AssignDepartment đang chạy đồng thời.
            var customerId = _context.DepartmentAssignments.AsNoTracking()
                .Where(a => a.Id == assignmentId)
                .Select(a => (int?)a.CustomerId)
                .FirstOrDefault();
            if (customerId == null)
                return (false, "Phân công không tồn tại.");

            using var transaction = _context.Database.BeginTransaction();
            try
            {
                _context.Customers
                    .FromSqlRaw("SELECT * FROM Customers WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", customerId.Value)
                    .AsNoTracking()
                    .FirstOrDefault();

                var assignment = _context.DepartmentAssignments
                    .FirstOrDefault(a => a.Id == assignmentId);
                if (assignment == null)
                    return (false, "Phân công không tồn tại.");
                if (assignment.AssignedTo != null)
                    return (false, "Phân công đã kết thúc trước đó.");

                var now = DateTime.Now;
                // Đảm bảo AssignedTo > AssignedFrom kể cả khi hai mốc rơi cùng tick.
                assignment.AssignedTo = now <= assignment.AssignedFrom
                    ? assignment.AssignedFrom.AddTicks(1)
                    : now;
                assignment.EndedBy = endedBy;
                _context.SaveChanges();
                transaction.Commit();
                return (true, "Đã kết thúc phân công.");
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return (false, $"Lỗi kết thúc phân công: {ex.Message}");
            }
        }

        public List<string> GetActiveDepartmentCodes(int customerId, DateTime? at = null)
            => _departmentDAL.GetActiveDepartmentCodes(customerId, at);

        public List<Department> GetActiveDepartments(int customerId, DateTime? at = null)
            => _departmentDAL.GetActiveDepartments(customerId, at);

        public bool HasAnyActiveDepartment(int customerId, params string[] departmentCodes)
        {
            if (customerId <= 0 || departmentCodes.Length == 0)
                return false;

            var codes = _departmentDAL.GetActiveDepartmentCodes(customerId);
            return codes.Any(c => departmentCodes.Contains(c, StringComparer.OrdinalIgnoreCase));
        }
    }
}
