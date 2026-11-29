using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Admin.Controllers
{
    /// <summary>
    /// Báo cáo tài chính đối tác Phase 9 — read-only, không ghi dữ liệu.
    /// 5 khu vực: Doanh thu / Công nợ / Phiếu thu & số dư / Đối soát NH / Đối chiếu ngoại lệ.
    /// </summary>
    [Authorize]
    public class PartnerReportController : Controller
    {
        private readonly IPartnerReportService _reports;
        private readonly IPartnerService _partnerService;

        public PartnerReportController(IPartnerReportService reports, IPartnerService partnerService)
        {
            _reports = reports;
            _partnerService = partnerService;
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerReport, PermissionConstants.ManageSystem)]
        public IActionResult Revenue(DateTime? from, DateTime? to, int? partnerId, string? groupBy)
        {
            ViewBag.Report = _reports.GetRevenue(from, to, partnerId, groupBy ?? "day");
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.From = from;
            ViewBag.To = to;
            ViewBag.PartnerId = partnerId;
            ViewBag.GroupBy = groupBy ?? "day";
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerReport, PermissionConstants.ManageSystem)]
        public IActionResult Debt(int? partnerId, DateTime? invoiceFrom, DateTime? invoiceTo)
        {
            ViewBag.Report = _reports.GetDebt(partnerId, invoiceFrom, invoiceTo);
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.PartnerId = partnerId;
            ViewBag.InvoiceFrom = invoiceFrom;
            ViewBag.InvoiceTo = invoiceTo;
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerReport, PermissionConstants.ManageSystem)]
        public IActionResult Receipts(int? partnerId, DateTime? from, DateTime? to)
        {
            ViewBag.Report = _reports.GetReceipts(partnerId, from, to);
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.PartnerId = partnerId;
            ViewBag.From = from;
            ViewBag.To = to;
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerReport, PermissionConstants.ManageSystem)]
        public IActionResult Bank(DateTime? from, DateTime? to, string? account, int? partnerId)
        {
            ViewBag.Report = _reports.GetBank(from, to, account, partnerId);
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.From = from;
            ViewBag.To = to;
            ViewBag.Account = account;
            ViewBag.PartnerId = partnerId;
            ViewBag.Accounts = ViewBag.Report.Accounts;
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerReport, PermissionConstants.ManageSystem)]
        public IActionResult Reconciliation()
        {
            ViewBag.Report = _reports.GetReconciliation();
            return View();
        }
    }
}
