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
    /// Tài chính đối tác Phase 3: hóa đơn Draft→Confirmed, sổ công nợ,
    /// thanh toán và điều chỉnh/đảo bút toán. Quyền tách theo thao tác.
    /// </summary>
    [Authorize]
    public class PartnerFinanceController : Controller
    {
        private readonly IPartnerFinanceService _finance;
        private readonly IPartnerReturnService _returns;
        private readonly IPartnerService _partnerService;

        public PartnerFinanceController(IPartnerFinanceService finance, IPartnerReturnService returns,
            IPartnerService partnerService)
        {
            _finance = finance;
            _returns = returns;
            _partnerService = partnerService;
        }

        private int ActorId => User.GetUserId() ?? 0;

        // ===== HÓA ĐƠN =====

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerInvoice, PermissionConstants.ManagePartnerInvoice,
            PermissionConstants.ViewPartnerDebt, PermissionConstants.ManageSystem)]
        public IActionResult Invoices(int? partnerId, int? status, DateTime? from, DateTime? to)
        {
            ViewBag.Invoices = _finance.ListInvoices(partnerId, status, from, to);
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.PartnerId = partnerId;
            ViewBag.Status = status;
            ViewBag.From = from;
            ViewBag.To = to;
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerInvoice, PermissionConstants.ManagePartnerInvoice,
            PermissionConstants.ViewPartnerDebt, PermissionConstants.ManageSystem)]
        public IActionResult InvoiceDetail(int id)
        {
            var invoice = _finance.GetInvoice(id);
            if (invoice == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy hóa đơn.";
                return RedirectToAction(nameof(Invoices));
            }
            ViewBag.Invoice = invoice;
            if (invoice.Status == PartnerInvoiceStatuses.Confirmed)
            {
                ViewBag.Outstanding = _finance.GetInvoiceOutstanding(invoice.Id);
                ViewBag.Attributed = invoice.TotalAmount - ViewBag.Outstanding;
                ViewBag.LegacyUnattributed = _finance.GetPartnerUnattributedLegacyAmount(invoice.PartnerId);
            }
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ManagePartnerInvoice, PermissionConstants.ManageSystem)]
        public IActionResult CreateInvoice(int? partnerId)
        {
            ViewBag.Partners = _partnerService.ListActivePartners();
            ViewBag.SelectedPartnerId = partnerId;
            ViewBag.Orders = partnerId is > 0
                ? _finance.ListInvoiceableOrders(partnerId)
                : new List<PartnerInvoiceableOrder>();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManagePartnerInvoice, PermissionConstants.ManageSystem)]
        public IActionResult CreateInvoice(int orderId, string? note)
        {
            var result = _finance.CreateInvoice(orderId, note, ActorId, HttpContext.TraceIdentifier);
            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.Message;
                return RedirectToAction(nameof(CreateInvoice));
            }
            TempData["SuccessMessage"] = result.Message;
            return RedirectToAction(nameof(InvoiceDetail), new { id = result.EntityId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ConfirmPartnerInvoice, PermissionConstants.ManageSystem)]
        public IActionResult ConfirmInvoice(int id)
        {
            var result = _finance.ConfirmInvoice(id, ActorId);
            if (result.Success) TempData["SuccessMessage"] = result.Message;
            else TempData["ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(InvoiceDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManagePartnerInvoice, PermissionConstants.ManageSystem)]
        public IActionResult CancelInvoice(int id, string? reason)
        {
            var result = _finance.CancelInvoice(id, ActorId, reason);
            if (result.Success) TempData["SuccessMessage"] = result.Message;
            else TempData["ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(InvoiceDetail), new { id });
        }

        // ===== CÔNG NỢ / THANH TOÁN / ĐIỀU CHỈNH =====

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerDebt, PermissionConstants.RecordPartnerPayment,
            PermissionConstants.AdjustPartnerDebt, PermissionConstants.ManageSystem)]
        public IActionResult Debt(int? partnerId, int? entryType, DateTime? from, DateTime? to)
        {
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.SelectedPartnerId = partnerId;
            ViewBag.Summary = _finance.GetDebtSummary();
            ViewBag.Entries = partnerId is > 0
                ? _finance.ListDebtEntries(partnerId.Value, entryType, from, to)
                : new List<PartnerDebtEntry>();
            ViewBag.Payments = partnerId is > 0
                ? _finance.ListPayments(partnerId.Value, from, to)
                : new List<PartnerPayment>();
            ViewBag.Outstanding = partnerId is > 0 ? _finance.GetOutstanding(partnerId.Value) : 0m;
            ViewBag.EntryType = entryType;
            ViewBag.From = from;
            ViewBag.To = to;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.RecordPartnerPayment, PermissionConstants.ManageSystem)]
        public IActionResult RecordPayment(int partnerId, decimal amount, int paymentMethod,
            DateTime? paidAt, string? note, string? requestKey)
        {
            var result = _finance.RecordPayment(partnerId, amount, paymentMethod, paidAt, note,
                ActorId, requestKey);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Debt), new { partnerId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.AdjustPartnerDebt, PermissionConstants.ManageSystem)]
        public IActionResult AdjustDebt(int partnerId, decimal amount, string reason)
        {
            var result = _finance.CreateAdjustment(partnerId, amount, reason ?? "",
                ActorId, $"adj-{Guid.NewGuid():N}");
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Debt), new { partnerId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.AdjustPartnerDebt, PermissionConstants.ManageSystem)]
        public IActionResult ReverseEntry(long entryId, int partnerId, string reason)
        {
            var result = _finance.ReverseEntry(entryId, reason ?? "", ActorId, $"rev-{Guid.NewGuid():N}");
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Debt), new { partnerId });
        }

        // ===== PHIẾU THU (PHASE 4) =====

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerReceipt, PermissionConstants.ViewPartnerDebt,
            PermissionConstants.ManageSystem)]
        public IActionResult Receipts(int? partnerId, int? status, DateTime? from, DateTime? to)
        {
            ViewBag.Receipts = _finance.ListReceipts(partnerId, status, from, to);
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.PartnerId = partnerId;
            ViewBag.Status = status;
            ViewBag.From = from;
            ViewBag.To = to;
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerReceipt, PermissionConstants.ViewPartnerDebt,
            PermissionConstants.ManageSystem)]
        public IActionResult ReceiptDetail(int id)
        {
            var receipt = _finance.GetReceipt(id);
            if (receipt == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy phiếu thu.";
                return RedirectToAction(nameof(Receipts));
            }
            ViewBag.Receipt = receipt;
            ViewBag.Unallocated = _finance.GetReceiptUnallocated(id);
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.CreatePartnerReceipt, PermissionConstants.ManageSystem)]
        public IActionResult CreateReceipt(int? partnerId)
        {
            ViewBag.Partners = _partnerService.ListActivePartners();
            ViewBag.SelectedPartnerId = partnerId;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.CreatePartnerReceipt, PermissionConstants.ManageSystem)]
        public IActionResult CreateReceipt(int partnerId, decimal amount, int paymentMethod,
            DateTime? paidAt, string? referenceNo, string? note)
        {
            var result = _finance.CreateReceipt(partnerId, amount, paymentMethod, paidAt,
                referenceNo, note, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return result.Success
                ? RedirectToAction(nameof(ReceiptDetail), new { id = result.EntityId })
                : RedirectToAction(nameof(CreateReceipt), new { partnerId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ConfirmPartnerReceipt, PermissionConstants.ManageSystem)]
        public IActionResult ConfirmReceipt(int id)
        {
            var result = _finance.ConfirmReceipt(id, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ReceiptDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ConfirmPartnerReceipt, PermissionConstants.ManageSystem)]
        public IActionResult RejectReceipt(int id, string reason)
        {
            var result = _finance.RejectReceipt(id, reason ?? "", ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ReceiptDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ConfirmPartnerReceipt, PermissionConstants.ManageSystem)]
        public IActionResult VoidReceipt(int id, string reason)
        {
            var result = _finance.VoidReceipt(id, reason ?? "", ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ReceiptDetail), new { id });
        }

        // ===== PHÂN BỔ =====

        [HttpGet]
        [Permission(PermissionConstants.AllocatePartnerPayment, PermissionConstants.ManageSystem)]
        public IActionResult Allocate(int paymentId)
        {
            var receipt = _finance.GetReceipt(paymentId);
            if (receipt == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy phiếu thu.";
                return RedirectToAction(nameof(Receipts));
            }
            ViewBag.Receipt = receipt;
            ViewBag.Unallocated = _finance.GetReceiptUnallocated(paymentId);
            ViewBag.Invoices = _finance.ListAllocatableInvoices(receipt.PartnerId);
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.AllocatePartnerPayment, PermissionConstants.ManageSystem)]
        public IActionResult Allocate(int paymentId, bool autoAllocate,
            int[]? invoiceIds, decimal[]? amounts)
        {
            List<PartnerAllocationLine>? lines = null;
            if (!autoAllocate && invoiceIds != null && amounts != null)
            {
                lines = invoiceIds.Zip(amounts, (id, amt) => new PartnerAllocationLine
                    { InvoiceId = id, Amount = amt }).ToList();
            }
            var result = _finance.AllocateReceipt(paymentId, lines, autoAllocate,
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return result.Success
                ? RedirectToAction(nameof(ReceiptDetail), new { id = paymentId })
                : RedirectToAction(nameof(Allocate), new { paymentId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.AllocatePartnerPayment, PermissionConstants.ManageSystem)]
        public IActionResult ReverseAllocation(int allocationId, int paymentId, string reason)
        {
            var result = _finance.ReverseAllocation(allocationId, reason ?? "",
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ReceiptDetail), new { id = paymentId });
        }

        // ===== ỨNG TRƯỚC =====

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerReceipt, PermissionConstants.ViewPartnerDebt,
            PermissionConstants.UsePartnerAdvance, PermissionConstants.ManageSystem)]
        public IActionResult Advance(int? partnerId)
        {
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.SelectedPartnerId = partnerId;
            ViewBag.Summaries = _finance.GetAdvanceSummary();
            ViewBag.Lots = partnerId is > 0 ? _finance.ListAdvanceLots(partnerId.Value) : new List<PartnerAdvanceLot>();
            ViewBag.Transactions = partnerId is > 0
                ? _finance.ListAdvanceTransactions(partnerId.Value)
                : new List<PartnerAdvanceTransaction>();
            ViewBag.CreditSummaries = _finance.GetReturnCreditSummary();
            ViewBag.CreditLots = partnerId is > 0 ? _finance.ListCreditLots(partnerId.Value) : new List<PartnerAdvanceLot>();
            ViewBag.CreditTransactions = partnerId is > 0
                ? _finance.ListCreditTransactions(partnerId.Value)
                : new List<PartnerAdvanceTransaction>();
            var creditReturnIds = ViewBag.CreditLots is List<PartnerAdvanceLot> cl
                ? cl.Where(l => l.SourceId.HasValue).Select(l => l.SourceId!.Value).Distinct().ToList()
                : new List<int>();
            ViewBag.ReturnCodes = _returns.ListReturns(partnerId).Where(r => creditReturnIds.Contains(r.Id))
                .ToDictionary(r => r.Id, r => r.ReturnCode);
            ViewBag.Invoices = partnerId is > 0
                ? _finance.ListAllocatableInvoices(partnerId.Value)
                : new List<PartnerAllocatableInvoice>();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.MovePartnerAdvance, PermissionConstants.ManageSystem)]
        public IActionResult MoveToAdvance(int paymentId, decimal amount)
        {
            var receipt = _finance.GetReceipt(paymentId);
            var partnerId = receipt?.PartnerId ?? 0;
            var result = _finance.MoveToAdvance(paymentId, amount,
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ReceiptDetail), new { id = paymentId, partnerId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.UsePartnerAdvance, PermissionConstants.ManageSystem)]
        public IActionResult UseAdvance(int partnerId, int invoiceId, decimal amount, int? lotId)
        {
            var result = _finance.UseAdvance(partnerId, invoiceId, amount, lotId,
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Advance), new { partnerId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.UsePartnerAdvance, PermissionConstants.UsePartnerCredit,
            PermissionConstants.ManageSystem)]
        public IActionResult ReverseAdvanceUsage(int txnId, int partnerId, string reason)
        {
            var result = _finance.ReverseAdvanceUsage(txnId, reason ?? "",
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Advance), new { partnerId });
        }

        /// <summary>Dùng credit (ReturnCredit trước, Advance sau) trả hóa đơn.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.UsePartnerCredit, PermissionConstants.ManageSystem)]
        public IActionResult UsePartnerCredit(int partnerId, int invoiceId, decimal amount, int? lotId)
        {
            var result = _finance.UsePartnerCredit(partnerId, invoiceId, amount, lotId,
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Advance), new { partnerId });
        }

        /// <summary>Đảo credit của lot ReturnCredit — chỉ khi lot chưa sử dụng.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.UsePartnerCredit, PermissionConstants.ManageSystem)]
        public IActionResult ReverseReturnCredit(int lotId, int partnerId, string reason)
        {
            var result = _finance.ReverseReturnCredit(lotId, reason ?? "",
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Advance), new { partnerId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.MovePartnerAdvance, PermissionConstants.ManageSystem)]
        public IActionResult ReverseAdvanceCredit(int lotId, int partnerId, string reason)
        {
            var result = _finance.ReverseAdvanceCredit(lotId, reason ?? "",
                ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Advance), new { partnerId });
        }
    }
}
