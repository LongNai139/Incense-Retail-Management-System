using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;


namespace SV22T1080045.Shop.Admin.Controllers
{
    [Authorize]
    [Permission(PermissionConstants.ViewDebt)]
    public class DebtReportController : Controller
    {
        private readonly ICustomerDebtReportService _reportService;
        private readonly ICustomerDAL _customerDAL;

        public DebtReportController(ICustomerDebtReportService reportService, ICustomerDAL customerDAL)
        {
            _reportService = reportService;
            _customerDAL = customerDAL;
        }

        public IActionResult Index()
        {
            var overview = _reportService.GetDebtOverview();
            return View(overview);
        }

        public IActionResult Summary(DateTime? startDate, DateTime? endDate, int? customerId, string? status)
        {
            if (!DebtReportRules.IsValidDateRange(startDate, endDate))
            {
                TempData["ErrorMessage"] = "Từ ngày không được sau đến ngày.";
                return RedirectToAction(nameof(Summary), new { customerId, status });
            }

            var summary = _reportService.GetDebtSummary(startDate, endDate, customerId, status);
            ViewBag.Customers = _reportService.ListDebtCustomers();
            ViewBag.SelectedCustomerId = customerId;
            ViewBag.SelectedStatus = status;
            ViewBag.StartDate = startDate?.ToString("yyyy-MM-dd");
            ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd");
            return View(summary);
        }

        public IActionResult Ledger(int customerId, DateTime? startDate, DateTime? endDate)
        {
            if (!DebtReportRules.IsValidDateRange(startDate, endDate))
            {
                TempData["ErrorMessage"] = "Từ ngày không được sau đến ngày.";
                return RedirectToAction(nameof(Ledger), new { customerId });
            }

            var customer = _customerDAL.GetById(customerId);
            if (customer == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy khách hàng.";
                return RedirectToAction(nameof(Summary));
            }

            var ledger = _reportService.GetDebtLedger(customerId, startDate, endDate);
            ViewBag.Customer = customer;
            ViewBag.StartDate = startDate?.ToString("yyyy-MM-dd");
            ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd");
            return View(ledger);
        }

        public IActionResult Aging(DateTime? asOfDate, int? customerId)
        {
            var date = (asOfDate ?? DateTime.Today).Date;
            var aging = _reportService.GetDebtAging(date, customerId);
            ViewBag.Customers = _reportService.ListDebtCustomers();
            ViewBag.SelectedCustomerId = customerId;
            ViewBag.AsOfDate = date.ToString("yyyy-MM-dd");
            return View(aging);
        }
    }
}
