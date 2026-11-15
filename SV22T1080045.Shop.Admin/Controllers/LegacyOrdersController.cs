using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.Abstractions.Models.Legacy;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Admin.Controllers
{
    /// <summary>
    /// Workflow quản trị đơn legacy (PR-4): đơn ngoài cửa sổ ngày của luồng
    /// Staff. Tái sử dụng rule chuyển trạng thái/hủy của StaffService; mọi
    /// hành động consequential được ghi OrderActionLogs.
    /// </summary>
    [Authorize]
    public class LegacyOrdersController : Controller
    {
        private const int PageSize = 20;

        private readonly ILegacyOrderService _legacyOrderService;

        public LegacyOrdersController(ILegacyOrderService legacyOrderService)
        {
            _legacyOrderService = legacyOrderService;
        }

        [Permission(PermissionConstants.ViewOrder)]
        public IActionResult Index(
            string? keyword = null,
            int? status = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int page = 1)
        {
            var result = _legacyOrderService.Search(keyword, status, fromDate, toDate, page, PageSize);
            ViewBag.Result = result;
            ViewBag.Keyword = keyword;
            ViewBag.Status = status;
            ViewBag.FromDate = fromDate;
            ViewBag.ToDate = toDate;
            ViewBag.CanViewPii = CanViewFullPii();
            return View();
        }

        [Permission(PermissionConstants.ViewOrder)]
        public IActionResult Detail(int id)
        {
            var detail = _legacyOrderService.GetDetail(id);
            if (detail == null)
                return NotFound();
            ViewBag.CanViewPii = CanViewFullPii();
            return View(detail);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.UpdateOrderStatus)]
        public IActionResult UpdateStatus(int orderId, int status, string reason)
        {
            var result = _legacyOrderService.UpdateStatus(orderId, status, GetOperatorId(), reason);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Detail), new { id = orderId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.CancelOrder)]
        public IActionResult Cancel(int orderId, string reason)
        {
            var result = _legacyOrderService.Cancel(orderId, GetOperatorId(), reason);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Detail), new { id = orderId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.UpdateOrderStatus)]
        public IActionResult FlagReview(int orderId, string note)
        {
            var result = _legacyOrderService.FlagForManualReview(orderId, GetOperatorId(), note);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Detail), new { id = orderId });
        }

        /// <summary>PII khách đầy đủ chỉ cho Admin/ManageSystem — nhất quán với JSON management.</summary>
        private bool CanViewFullPii()
            => User.HasPermission(PermissionConstants.ManageSystem);

        private int? GetOperatorId() => User.GetUserId();
    }
}
