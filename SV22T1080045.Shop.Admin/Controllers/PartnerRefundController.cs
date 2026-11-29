using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Admin.Controllers
{
    /// <summary>
    /// Hoàn tiền đối tác Phase 6: duyệt → reserve nguồn tiền thực nhận →
    /// ghi nhận execution (thành công/thất bại) → đảo khi có giao dịch ngược.
    /// Quyền tách theo thao tác; maker-checker ở ApproveRefund.
    /// </summary>
    [Authorize]
    public class PartnerRefundController : Controller
    {
        private readonly IPartnerRefundService _refunds;
        private readonly IPartnerService _partnerService;

        public PartnerRefundController(IPartnerRefundService refunds, IPartnerService partnerService)
        {
            _refunds = refunds;
            _partnerService = partnerService;
        }

        private int ActorId => User.GetUserId() ?? 0;

        // ===== DANH SÁCH / CHI TIẾT =====

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerRefund, PermissionConstants.ManageSystem)]
        public IActionResult Refunds(int? partnerId, int? status)
        {
            ViewBag.Refunds = _refunds.ListRefunds(partnerId, status);
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.PartnerId = partnerId;
            ViewBag.Status = status;
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerRefund, PermissionConstants.ManageSystem)]
        public IActionResult RefundDetail(int id)
        {
            var detail = _refunds.GetRefundDetail(id);
            if (detail == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy yêu cầu hoàn tiền.";
                return RedirectToAction(nameof(Refunds));
            }
            ViewBag.Detail = detail;
            ViewBag.RefundablePayments = _refunds.ListRefundablePayments(detail.PartnerId);
            return View();
        }

        // ===== DUYỆT / TỪ CHỐI / HỦY =====

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ApprovePartnerRefund, PermissionConstants.ManageSystem)]
        public IActionResult ApproveRefund(int id)
        {
            var result = _refunds.ApproveRefund(id, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(RefundDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ApprovePartnerRefund, PermissionConstants.ManageSystem)]
        public IActionResult RejectRefund(int id, string reason)
        {
            var result = _refunds.RejectRefund(id, reason ?? "", ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(RefundDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ApprovePartnerRefund, PermissionConstants.ManageSystem)]
        public IActionResult CancelRefund(int id, string reason)
        {
            var result = _refunds.CancelRefund(id, reason ?? "", ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(RefundDetail), new { id });
        }

        // ===== THỰC HIỆN =====

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ExecutePartnerRefund, PermissionConstants.ManageSystem)]
        public IActionResult StartProcessing(int id)
        {
            var result = _refunds.StartProcessing(id, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(RefundDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ExecutePartnerRefund, PermissionConstants.ManageSystem)]
        public IActionResult RecordRefundResult(int id, bool success, string? referenceNo, string? note)
        {
            var result = _refunds.RecordRefundResult(id, success, referenceNo, note,
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(RefundDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ReversePartnerRefund, PermissionConstants.ManageSystem)]
        public IActionResult ReverseRefund(int id, string referenceNo, string reason)
        {
            var result = _refunds.ReverseRefund(id, referenceNo ?? "", reason ?? "",
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(RefundDetail), new { id });
        }
    }
}
