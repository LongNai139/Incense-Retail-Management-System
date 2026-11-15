using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.Admin.Controllers
{
    /// <summary>
    /// Quản lý ngoại lệ công nợ: xem danh sách, chi tiết và giải quyết.
    /// Ngoại lệ được hệ thống tự ghi nhận khi phát hiện sai lệch FinalAmount/COD —
    /// UI này chỉ xử lý (resolve), không tạo ngoại lệ thủ công.
    /// </summary>
    [Authorize]
    public class DebtExceptionController : Controller
    {
        private const int PageSize = 20;

        // "Reviewed" không còn luồng nào tạo ra (resolve chuyển thẳng Pending → Resolved)
        // nên không đưa vào bộ lọc; dữ liệu cũ vẫn hiển thị trong "Tất cả".
        private static readonly string[] Statuses = { DebtExceptionStatuses.Pending, DebtExceptionStatuses.Resolved };
        private static readonly string[] ExceptionTypes =
        {
            DebtExceptionTypes.FinalAmountZero,
            DebtExceptionTypes.FinalAmountNegative,
            DebtExceptionTypes.PaymentDataInvalid,
            DebtExceptionTypes.ReconciliationMismatch
        };

        private readonly ICustomerDebtService _customerDebtService;

        public DebtExceptionController(ICustomerDebtService customerDebtService)
        {
            _customerDebtService = customerDebtService;
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewDebtException, PermissionConstants.ViewDebt, PermissionConstants.ManageSystem)]
        public IActionResult Index(string? status, string? exceptionType, int page = 1)
        {
            var exceptions = _customerDebtService.GetExceptions(page, PageSize, status, exceptionType, out var totalCount);
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            var currentPage = Math.Min(Math.Max(1, page), totalPages);
            if (currentPage != page)
            {
                exceptions = _customerDebtService.GetExceptions(currentPage, PageSize, status, exceptionType, out _);
            }

            ViewBag.SelectedStatus = status;
            ViewBag.SelectedType = exceptionType;
            ViewBag.Statuses = Statuses;
            ViewBag.ExceptionTypes = ExceptionTypes;
            ViewBag.Page = currentPage;
            ViewBag.PageSize = PageSize;
            ViewBag.TotalCount = totalCount;
            ViewBag.TotalPages = totalPages;
            return View(exceptions);
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewDebtException, PermissionConstants.ViewDebt, PermissionConstants.ManageSystem)]
        public IActionResult Details(int id)
        {
            var item = _customerDebtService.GetExceptionDetails(id);
            if (item == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy ngoại lệ công nợ.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.SiblingExceptions = _customerDebtService.GetExceptionsByOrder(item.OrderId);
            ViewBag.CanResolve = User.HasAnyPermission(PermissionConstants.ResolveDebtException, PermissionConstants.ManageSystem);
            return View(item);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ResolveDebtException, PermissionConstants.ManageSystem)]
        public IActionResult Resolve(int id, string? resolutionNotes)
        {
            if (!DebtException.IsValidResolutionNote(resolutionNotes))
            {
                TempData["ErrorMessage"] = $"Ghi chú giải quyết phải có ít nhất {DebtException.MinResolutionNoteLength} ký tự.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var staffId = User.GetUserId() ?? 0;
            if (staffId <= 0)
            {
                TempData["ErrorMessage"] = "Không xác định được nhân viên xử lý. Vui lòng đăng nhập lại.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var (success, message) = _customerDebtService.HandleDebtException(id, resolutionNotes, staffId);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(Details), new { id });
        }

    }
}
