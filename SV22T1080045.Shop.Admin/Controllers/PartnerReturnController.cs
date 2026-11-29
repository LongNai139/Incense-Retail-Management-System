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
    /// Trả hàng đối tác Phase 5: yêu cầu → duyệt → nhận/kiểm → nhập kho
    /// phần Accepted → quyết định tài chính (OffsetDebt / ReturnCredit / Refund).
    /// Quyền tách theo thao tác; maker-checker ở ApproveReturn.
    /// </summary>
    [Authorize]
    public class PartnerReturnController : Controller
    {
        private readonly IPartnerReturnService _returns;
        private readonly IPartnerService _partnerService;

        public PartnerReturnController(IPartnerReturnService returns, IPartnerService partnerService)
        {
            _returns = returns;
            _partnerService = partnerService;
        }

        private int ActorId => User.GetUserId() ?? 0;

        // ===== DANH SÁCH / CHI TIẾT =====

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerReturn, PermissionConstants.ManageSystem)]
        public IActionResult Returns(int? partnerId, int? status, DateTime? from, DateTime? to)
        {
            ViewBag.Returns = _returns.ListReturns(partnerId, status, from, to);
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.PartnerId = partnerId;
            ViewBag.Status = status;
            ViewBag.From = from;
            ViewBag.To = to;
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerReturn, PermissionConstants.ManageSystem)]
        public IActionResult ReturnDetail(int id)
        {
            var ret = _returns.GetReturn(id);
            if (ret == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy yêu cầu trả hàng.";
                return RedirectToAction(nameof(Returns));
            }
            ViewBag.Return = ret;
            ViewBag.CreditTotal = _returns.GetAcceptedCreditTotal(id);
            return View();
        }

        // ===== TẠO YÊU CẦU =====

        [HttpGet]
        [Permission(PermissionConstants.ManagePartnerReturn, PermissionConstants.ManageSystem)]
        public IActionResult CreateReturn(int? partnerId, int? orderId)
        {
            ViewBag.Partners = _partnerService.ListActivePartners();
            ViewBag.SelectedPartnerId = partnerId;
            ViewBag.Orders = partnerId is > 0
                ? _returns.ListReturnableOrders(partnerId)
                : new List<PartnerReturnableOrder>();
            ViewBag.Lines = orderId is > 0 ? _returns.GetOrderReturnableLines(orderId.Value) : new List<PartnerReturnableLine>();
            ViewBag.SelectedOrderId = orderId;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManagePartnerReturn, PermissionConstants.ManageSystem)]
        public IActionResult CreateReturn(int orderId, string reason,
            int[]? orderDetailIds, int[]? quantities)
        {
            var lines = new List<PartnerReturnLineInput>();
            if (orderDetailIds != null && quantities != null)
            {
                for (var i = 0; i < orderDetailIds.Length && i < quantities.Length; i++)
                    lines.Add(new PartnerReturnLineInput
                    { OrderDetailId = orderDetailIds[i], Quantity = quantities[i] });
            }
            var result = _returns.CreateReturnDraft(orderId, lines, reason ?? "",
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return result.Success
                ? RedirectToAction(nameof(ReturnDetail), new { id = result.EntityId })
                : RedirectToAction(nameof(CreateReturn), new { orderId });
        }

        // ===== CHUYỂN TRẠNG THÁI =====

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManagePartnerReturn, PermissionConstants.ManageSystem)]
        public IActionResult SubmitReturn(int id)
        {
            var result = _returns.SubmitReturn(id, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ReturnDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ApprovePartnerReturn, PermissionConstants.ManageSystem)]
        public IActionResult ApproveReturn(int id)
        {
            var result = _returns.ApproveReturn(id, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ReturnDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ApprovePartnerReturn, PermissionConstants.ManageSystem)]
        public IActionResult RejectReturn(int id, string reason)
        {
            var result = _returns.RejectReturn(id, reason ?? "", ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ReturnDetail), new { id });
        }

        // ===== NHẬN / KIỂM HÀNG =====

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ReceivePartnerReturn, PermissionConstants.ManageSystem)]
        public IActionResult ReceiveReturn(int id, Dictionary<int, int>? received)
        {
            var lines = (received ?? new Dictionary<int, int>())
                .Select(kv => new PartnerReturnReceivedLine { LineId = kv.Key, ReceivedQuantity = kv.Value })
                .ToList();
            var result = _returns.ReceiveReturn(id, lines, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ReturnDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ReceivePartnerReturn, PermissionConstants.ManageSystem)]
        public IActionResult AcceptReturn(int id, Dictionary<int, int>? accepted)
        {
            var lines = (accepted ?? new Dictionary<int, int>())
                .Select(kv => new PartnerReturnAcceptedLine { LineId = kv.Key, AcceptedQuantity = kv.Value })
                .ToList();
            var result = _returns.AcceptReturn(id, lines, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ReturnDetail), new { id });
        }

        // ===== TÀI CHÍNH =====

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.DecidePartnerReturnFinance, PermissionConstants.ManageSystem)]
        public IActionResult DecideFinance(int id, int decision, string? note)
        {
            var result = _returns.DecideFinance(id, decision, note,
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ReturnDetail), new { id });
        }
    }
}
