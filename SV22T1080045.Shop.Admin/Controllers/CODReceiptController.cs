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
    /// Quản lý phiếu thu COD: ghi nhận, xác minh, từ chối, vô hiệu hóa.
    /// Maker-checker (Q3): người thu không được tự xác minh — enforce ở service layer.
    /// </summary>
    [Authorize]
    public class CODReceiptController : Controller
    {
        private readonly ICODReceiptService _codReceiptService;
        private readonly IOrderService _orderService;

        public CODReceiptController(ICODReceiptService codReceiptService, IOrderService orderService)
        {
            _codReceiptService = codReceiptService;
            _orderService = orderService;
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewCODReceipt, PermissionConstants.ViewDebt, PermissionConstants.ManageSystem)]
        public IActionResult Index(string? status)
        {
            var receipts = _codReceiptService.GetRecentReceipts(200, status);
            ViewBag.SelectedStatus = status;
            ViewBag.Statuses = new[] { CODReceiptStatuses.Pending, CODReceiptStatuses.Verified, CODReceiptStatuses.Rejected, CODReceiptStatuses.Voided };
            return View(receipts);
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewCODReceipt, PermissionConstants.ViewDebt, PermissionConstants.ManageSystem)]
        public IActionResult Details(int id)
        {
            var item = _codReceiptService.GetReceiptDetails(id);
            if (item == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy phiếu thu.";
                return RedirectToAction(nameof(Index));
            }

            var orderReceipts = _codReceiptService.GetReceiptsByOrder(item.OrderId);
            ViewBag.SiblingReceipts = orderReceipts;
            ViewBag.CanVerify = User.HasAnyPermission(PermissionConstants.VerifyCODReceipt, PermissionConstants.ManageSystem);
            ViewBag.CanReject = User.HasAnyPermission(PermissionConstants.RejectCODReceipt, PermissionConstants.ManageSystem);
            ViewBag.CanVoid = User.HasAnyPermission(PermissionConstants.VoidCODReceipt, PermissionConstants.ManageSystem);
            ViewBag.CanCollect = User.HasAnyPermission(PermissionConstants.CollectCODReceipt, PermissionConstants.ManageSystem);
            return View(item);
        }

        [HttpGet]
        [Permission(PermissionConstants.CollectCODReceipt, PermissionConstants.ManageSystem)]
        public IActionResult Create(int? orderId)
        {
            if (!orderId.HasValue || orderId.Value <= 0)
            {
                // Chưa chọn đơn — hiển thị form nhập mã đơn
                ViewBag.Order = null;
                return View();
            }

            var order = _orderService.GetOrder(orderId.Value);
            if (order == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Order = order;
            ViewBag.IdempotencyKey = Guid.NewGuid().ToString("N");
            var verifiedTotal = _codReceiptService.GetVerifiedTotalByOrder(orderId.Value);
            ViewBag.VerifiedTotal = verifiedTotal;
            ViewBag.SuggestedAmount = Math.Max(0m, order.FinalAmount - verifiedTotal);
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.CollectCODReceipt, PermissionConstants.ManageSystem)]
        public IActionResult Create(int orderId, decimal amount, string paymentMethod, string? reference, string? description, string idempotencyKey)
        {
            var staffId = User.GetUserId() ?? 0;
            if (staffId <= 0)
            {
                TempData["ErrorMessage"] = "Không xác định được nhân viên thu. Vui lòng đăng nhập lại.";
                return RedirectToAction(nameof(Index));
            }

            var (success, message, receipt) = _codReceiptService.CreateReceipt(
                orderId, amount, paymentMethod, reference, description, idempotencyKey, staffId);

            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return receipt != null
                ? RedirectToAction(nameof(Details), new { id = receipt.Id })
                : RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.VerifyCODReceipt, PermissionConstants.ManageSystem)]
        public IActionResult Verify(int id)
        {
            var staffId = User.GetUserId() ?? 0;
            if (staffId <= 0)
            {
                TempData["ErrorMessage"] = "Không xác định được nhân viên xác minh. Vui lòng đăng nhập lại.";
                return RedirectToAction(nameof(Index));
            }

            var (success, message, _) = _codReceiptService.VerifyReceipt(id, staffId);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.RejectCODReceipt, PermissionConstants.ManageSystem)]
        public IActionResult Reject(int id, string rejectionReason)
        {
            var staffId = User.GetUserId() ?? 0;
            if (staffId <= 0)
            {
                TempData["ErrorMessage"] = "Không xác định được nhân viên từ chối. Vui lòng đăng nhập lại.";
                return RedirectToAction(nameof(Index));
            }

            var (success, message, _) = _codReceiptService.RejectReceipt(id, rejectionReason, staffId);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.VoidCODReceipt, PermissionConstants.ManageSystem)]
        public IActionResult Void(int id, string voidReason)
        {
            var staffId = User.GetUserId() ?? 0;
            if (staffId <= 0)
            {
                TempData["ErrorMessage"] = "Không xác định được nhân viên vô hiệu hóa. Vui lòng đăng nhập lại.";
                return RedirectToAction(nameof(Index));
            }

            var (success, message, _) = _codReceiptService.VoidReceipt(id, voidReason, staffId);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(Details), new { id });
        }

    }
}
