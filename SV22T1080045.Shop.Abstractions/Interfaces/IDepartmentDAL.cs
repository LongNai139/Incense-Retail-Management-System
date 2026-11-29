using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Abstractions.Interfaces
{
    public interface IDepartmentDAL
    {
        List<Department> ListDepartments(bool includeInactive = false);
        Department? GetDepartment(int id);
        Department? GetDepartmentByCode(string code);
        bool CodeExists(string code, int excludeId = 0);
        int AddDepartment(Department department);
        bool UpdateDepartment(Department department);
        bool DeleteDepartment(int id);

        List<DepartmentAssignment> ListAssignments(bool activeOnly = true);
        List<DepartmentAssignment> GetActiveAssignmentsByCustomer(int customerId);
        List<string> GetActiveDepartmentCodes(int customerId, DateTime? at = null);
        List<Department> GetActiveDepartments(int customerId, DateTime? at = null);
        DepartmentAssignment? GetActiveAssignment(int customerId, int departmentId);
        int AddAssignment(DepartmentAssignment assignment);
        void EndActiveAssignments(int customerId, int? exceptDepartmentId, int endedBy, DateTime endedAt);
        void ClearPrimaryFlags(int customerId, int exceptAssignmentId);
        List<Customer> ListBackofficeCustomers();
    }
}
