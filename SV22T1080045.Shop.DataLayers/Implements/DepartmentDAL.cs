using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    public class DepartmentDAL : IDepartmentDAL
    {
        private readonly ShopDbContext _context;

        public DepartmentDAL(ShopDbContext context)
        {
            _context = context;
        }

        public List<Department> ListDepartments(bool includeInactive = false)
        {
            var query = _context.Departments.AsNoTracking().AsQueryable();
            if (!includeInactive)
                query = query.Where(d => d.IsActive);
            return query.OrderBy(d => d.Id).ToList();
        }

        public Department? GetDepartment(int id)
            => _context.Departments.AsNoTracking().FirstOrDefault(d => d.Id == id);

        public Department? GetDepartmentByCode(string code)
            => _context.Departments.AsNoTracking().FirstOrDefault(d => d.Code == code);

        public bool CodeExists(string code, int excludeId = 0)
            => _context.Departments.Any(d => d.Code == code && d.Id != excludeId);

        public int AddDepartment(Department department)
        {
            _context.Departments.Add(department);
            _context.SaveChanges();
            return department.Id;
        }

        public bool UpdateDepartment(Department department)
        {
            var existing = _context.Departments.FirstOrDefault(d => d.Id == department.Id);
            if (existing == null)
                return false;

            existing.Code = department.Code;
            existing.Name = department.Name;
            existing.Description = department.Description;
            existing.IsActive = department.IsActive;
            existing.IsSystem = department.IsSystem;
            _context.SaveChanges();
            return true;
        }

        public bool DeleteDepartment(int id)
        {
            var department = _context.Departments.FirstOrDefault(d => d.Id == id);
            if (department == null || department.IsSystem)
                return false;

            _context.Departments.Remove(department);
            _context.SaveChanges();
            return true;
        }

        public List<DepartmentAssignment> ListAssignments(bool activeOnly = true)
        {
            var query = _context.DepartmentAssignments
                .AsNoTracking()
                .Include(a => a.Customer)
                .Include(a => a.Department)
                .AsQueryable();
            if (activeOnly)
                query = query.Where(a => a.AssignedTo == null);
            return query.OrderByDescending(a => a.AssignedFrom).ToList();
        }

        public List<DepartmentAssignment> GetActiveAssignmentsByCustomer(int customerId)
            => _context.DepartmentAssignments
                .AsNoTracking()
                .Include(a => a.Department)
                .Where(a => a.CustomerId == customerId && a.AssignedTo == null)
                .ToList();

        public List<string> GetActiveDepartmentCodes(int customerId, DateTime? at = null)
        {
            var moment = at ?? DateTime.Now;
            return _context.DepartmentAssignments
                .AsNoTracking()
                .Where(a => a.CustomerId == customerId
                    && a.AssignedFrom <= moment
                    && (a.AssignedTo == null || a.AssignedTo > moment))
                .Join(_context.Departments.Where(d => d.IsActive),
                    a => a.DepartmentId, d => d.Id, (a, d) => d.Code)
                .Distinct()
                .ToList();
        }

        public List<Department> GetActiveDepartments(int customerId, DateTime? at = null)
        {
            var moment = at ?? DateTime.Now;
            return _context.DepartmentAssignments
                .AsNoTracking()
                .Where(a => a.CustomerId == customerId
                    && a.AssignedFrom <= moment
                    && (a.AssignedTo == null || a.AssignedTo > moment))
                .Join(_context.Departments.Where(d => d.IsActive),
                    a => a.DepartmentId, d => d.Id, (a, d) => d)
                .OrderBy(d => d.Name)
                .ToList();
        }

        public DepartmentAssignment? GetActiveAssignment(int customerId, int departmentId)
            => _context.DepartmentAssignments
                .FirstOrDefault(a => a.CustomerId == customerId
                    && a.DepartmentId == departmentId
                    && a.AssignedTo == null);

        public int AddAssignment(DepartmentAssignment assignment)
        {
            _context.DepartmentAssignments.Add(assignment);
            _context.SaveChanges();
            return assignment.Id;
        }

        public void EndActiveAssignments(int customerId, int? exceptDepartmentId, int endedBy, DateTime endedAt)
        {
            var active = _context.DepartmentAssignments
                .Where(a => a.CustomerId == customerId && a.AssignedTo == null);
            if (exceptDepartmentId.HasValue)
                active = active.Where(a => a.DepartmentId != exceptDepartmentId.Value);

            foreach (var a in active)
            {
                a.AssignedTo = endedAt;
                a.EndedBy = endedBy;
            }
        }

        public void ClearPrimaryFlags(int customerId, int exceptAssignmentId)
        {
            var primaries = _context.DepartmentAssignments
                .Where(a => a.CustomerId == customerId && a.IsPrimary && a.AssignedTo == null && a.Id != exceptAssignmentId);
            foreach (var a in primaries)
                a.IsPrimary = false;
        }

        // Pre-filter gần đúng; DepartmentService lọc lại bằng role chuẩn
        // (RoleEntity/RoleId → Roles, fallback Role string) giống authentication.
        public List<Customer> ListBackofficeCustomers()
            => _context.Customers
                .AsNoTracking()
                .Include(c => c.RoleEntity)
                .Where(c => !c.IsDeleted
                    && ((c.RoleEntity != null && c.RoleEntity.Name != CustomerRoles.Customer)
                        || (c.RoleId == null && (c.Role == CustomerRoles.Admin || c.Role == CustomerRoles.Staff))))
                .OrderBy(c => c.CustomerName)
                .ToList();
    }
}
