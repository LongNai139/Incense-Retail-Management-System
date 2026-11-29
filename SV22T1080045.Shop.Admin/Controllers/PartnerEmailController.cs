using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Admin.Controllers
{
    /// <summary>
    /// Quản lý email thông báo Partner — Phase 8.
    /// Chỉ xem danh sách/chi tiết và retry/cancel; gửi thật do worker nền thực hiện.
    /// </summary>
    [Authorize]
    public class PartnerEmailController : Controller
    {
        private readonly IPartnerEmailService _email;

        public PartnerEmailController(IPartnerEmailService email) => _email = email;

        private int ActorId => User.GetUserId() ?? 0;

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerEmail, PermissionConstants.ManageSystem)]
        public IActionResult Index(int? status, int? partnerId, string? eventType,
            DateTime? from, DateTime? to)
        {
            ViewBag.Notifications = _email.ListNotifications(status, partnerId, eventType, from, to);
            ViewBag.EventTypes = EventTypes();
            ViewBag.Status = status;
            ViewBag.PartnerId = partnerId;
            ViewBag.EventType = eventType;
            ViewBag.From = from;
            ViewBag.To = to;
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerEmail, PermissionConstants.ManageSystem)]
        public IActionResult Detail(int id)
        {
            var detail = _email.GetDetail(id);
            if (detail == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông báo email.";
                return RedirectToAction(nameof(Index));
            }
            return View(detail);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.RetryPartnerEmail, PermissionConstants.ManageSystem)]
        public IActionResult Retry(int id)
        {
            var result = _email.Retry(id, ActorId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Detail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.CancelPartnerEmail, PermissionConstants.ManageSystem)]
        public IActionResult Cancel(int id, string? reason)
        {
            var result = _email.Cancel(id, ActorId, reason);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Detail), new { id });
        }

        private static List<string> EventTypes() => new()
        {
            "InvoiceConfirmed", "InvoiceCancelled", "PaymentConfirmed", "PaymentRejected",
            "PaymentVoided", "ReturnApproved", "ReturnRejected", "ReturnReceived",
            "RefundApproved", "RefundSucceeded", "RefundFailed", "BankConfirmed"
        };
    }
}
