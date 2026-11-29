using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface IDepartmentService
    {
        List<Department> ListDepartments(bool includeInactive = false);
        List<DepartmentAssignment> ListAssignments(bool activeOnly = true);
        List<Customer> ListAssignableCustomers();

        (bool Success, string Message) SaveDepartment(int id, string code, string name, string? description, bool isActive);
        (bool Success, string Message) AssignDepartment(int customerId, int departmentId, bool isPrimary, int assignedBy);
        (bool Success, string Message) EndAssignment(int assignmentId, int endedBy);

        /// <summary>Mã phòng ban có assignment đang hiệu lực tại thời điểm `at` (mặc định: hiện tại).</summary>
        List<string> GetActiveDepartmentCodes(int customerId, DateTime? at = null);

        /// <summary>Phòng ban (entity) có assignment đang hiệu lực của nhân viên, sắp xếp theo tên.</summary>
        List<Department> GetActiveDepartments(int customerId, DateTime? at = null);

        /// <summary>Kiểm tra nhân viên có assignment active thuộc ít nhất một phòng ban trong `departmentCodes`.</summary>
        bool HasAnyActiveDepartment(int customerId, params string[] departmentCodes);
    }
}
