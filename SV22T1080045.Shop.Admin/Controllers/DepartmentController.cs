using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Admin.Controllers
{
    /// <summary>
    /// Quản lý phòng ban & phân công nhân viên (G0 — Org).
    /// Department không cấp quyền; phân quyền vẫn qua Roles/Permissions.
    /// </summary>
    [Authorize]
    [Permission(PermissionConstants.ManageSystem, PermissionConstants.ManagePermission)]
    public class DepartmentController : Controller
    {
        private readonly IDepartmentService _departmentService;
        private readonly ICustomerDAL _customerDAL;

        public DepartmentController(IDepartmentService departmentService, ICustomerDAL customerDAL)
        {
            _departmentService = departmentService;
            _customerDAL = customerDAL;
        }

        public IActionResult Index()
        {
            var departments = _departmentService.ListDepartments(includeInactive: true);
            var assignments = _departmentService.ListAssignments(activeOnly: false);
            var customers = _departmentService.ListAssignableCustomers();
            var assignmentMap = _departmentService.ListAssignments(activeOnly: true)
                .GroupBy(a => a.CustomerId)
                .ToDictionary(g => g.Key, g => g.Select(a => a.Department?.Name ?? "").ToList());

            ViewBag.Departments = departments;
            ViewBag.Assignments = assignments;
            ViewBag.Customers = customers;
            ViewBag.ActiveDepartmentMap = assignmentMap;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveDepartment(int id, string code, string name, string? description, bool isActive)
        {
            var (success, message) = _departmentService.SaveDepartment(id, code, name, description, isActive);
            if (success) TempData["SuccessMessage"] = message; else TempData["ErrorMessage"] = message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AssignDepartment(int customerId, int departmentId, bool isPrimary)
        {
            var staffId = User.GetUserId() ?? 0;
            var (success, message) = _departmentService.AssignDepartment(customerId, departmentId, isPrimary, staffId);
            if (success) TempData["SuccessMessage"] = message; else TempData["ErrorMessage"] = message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EndAssignment(int assignmentId)
        {
            var staffId = User.GetUserId() ?? 0;
            var (success, message) = _departmentService.EndAssignment(assignmentId, staffId);
            if (success) TempData["SuccessMessage"] = message; else TempData["ErrorMessage"] = message;
            return RedirectToAction(nameof(Index));
        }
    }
}
