using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Abstractions.Models.Management;
using SV22T1080045.Shop.Abstractions.Models;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.Models.Mappers;
using SV22T1080045.Shop.Models;
using SV22T1080045.Shop.Models.ViewModels.Management;
using SV22T1080045.Shop.Models.ViewModels.Product;
using SV22T1080045.Shop.BusinessLayers;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.Common.Helpers;

namespace SV22T1080045.Shop.Admin.Controllers
{
    [Authorize]
    public partial class ManagementController : Controller
    {
        private const int ProductPageSize = 10;

        private readonly IProductService _productService;
        private readonly ICategoryService _categoryService;
        private readonly IUnitService _unitService;
        private readonly IRevenueReportService _revenueReportService;
        private readonly IManagementService _managementService;
        private readonly ICustomerService _customerService;

        public ManagementController(
            IProductService productService,
            ICategoryService categoryService,
            IUnitService unitService,
            IRevenueReportService revenueReportService,
            IManagementService managementService,
            ICustomerService customerService)
        {
            _productService = productService;
            _categoryService = categoryService;
            _unitService = unitService;
            _revenueReportService = revenueReportService;
            _managementService = managementService;
            _customerService = customerService;
        }

        [ResponseCache(Duration = 30, Location = ResponseCacheLocation.Client, NoStore = false)]
        [DepartmentPermission(new[] { PermissionConstants.ViewReport, PermissionConstants.ViewRevenue, PermissionConstants.ManageSystem }, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult Index()
        {
            return View("Index", BuildDashboardModel());
        }

        public IActionResult Products(
            int? editProductId = null,
            string searchValue = "",
            int? categoryId = null,
            string productStatus = "",
            int productPage = 1,
            int? savedProductId = null,
            string? savedAction = null)
        {
            if (!User.HasAnyPermission(PermissionConstants.ViewProduct, PermissionConstants.ManageSystem))
                return Forbid();

            return View("Products", BuildProductModel(
                editProductId,
                productForm: null,
                searchValue,
                categoryId,
                productStatus,
                productPage,
                savedProductId,
                savedAction));
        }

        [Permission(PermissionConstants.ViewOrder)]
        public IActionResult Orders(int orderPage = 1, int? selectedOrderId = null, int? status = null)
        {
            // Kiểm tra selectedOrderId truyền qua query string
            if (selectedOrderId == null && int.TryParse(Request.Query["selectedOrderId"], out var queryOrderId))
            {
                selectedOrderId = queryOrderId;
            }
            return View("Orders", BuildOrderModel(orderPage, selectedOrderId, status));
        }

        [Permission(PermissionConstants.ViewCustomer)]
        public IActionResult Customers(
            int? selectedCustomerId = null,
            bool showFullCustomerHistory = false,
            int? editCustomerId = null)
        {
            return View("Customers", BuildCustomerModel(selectedCustomerId, showFullCustomerHistory, editCustomerId));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveCustomer(CustomerFormViewModel form)
        {
            var requiredPermission = form.Id > 0 ? PermissionConstants.EditCustomer : PermissionConstants.AddCustomer;
            if (!User.HasAnyPermission(requiredPermission, PermissionConstants.ManageSystem))
                return Forbid();

            var customer = new Customer
            {
                Id = form.Id,
                CustomerName = form.CustomerName,
                Phone = form.Phone,
                Email = form.Email,
                Address = form.Address
            };

            var password = string.IsNullOrWhiteSpace(form.Password) ? null : form.Password.Trim();
            if (password != null && password != form.ConfirmPassword)
            {
                TempData["ErrorMessage"] = "Mật khẩu nhập lại không khớp.";
                return RedirectToAction(nameof(Customers), new { editCustomerId = form.Id > 0 ? form.Id : 0 });
            }

            var (success, message, id) = _customerService.Save(customer, password);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(Customers), new { selectedCustomerId = success ? id : (int?)null, editCustomerId = (int?)null });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.DeleteCustomer, PermissionConstants.ManageSystem)]
        public IActionResult DeleteCustomer(int id)
        {
            var currentUserId = User.GetUserId() ?? 0;
            var (success, message) = _customerService.Delete(id, currentUserId);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(Customers));
        }

        [Permission(PermissionConstants.ManageVoucher, PermissionConstants.CreateVoucher, PermissionConstants.DeleteVoucher)]
        public IActionResult Discounts(
            ManagementVoucherInput? voucherForm = null,
            string? voucherMessage = null)
        {
            return View("Discounts", BuildDiscountModel(voucherForm, voucherMessage));
        }

        [DepartmentPermission(new[] { PermissionConstants.ViewReport, PermissionConstants.ViewRevenue }, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult Reports(
            string reportPeriod = "month",
            DateTime? reportDate = null)
        {
            return View("Reports", BuildReportModel(reportPeriod, reportDate));
        }

        /// <summary>Sổ doanh thu cả năm theo mẫu Excel (ngày xuất hóa đơn) + chi tiết đơn theo ngày.</summary>
        [DepartmentPermission(new[] { PermissionConstants.ViewReport, PermissionConstants.ViewRevenue }, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult RevenueHierarchy(int? year = null, DateTime? date = null)
        {
            return View("RevenueHierarchy", _revenueReportService.GetRevenueLedgerYear(year, date));
        }

        /// <summary>Dashboard tổng hợp doanh thu một năm (KPI + biểu đồ 4 cấp + mục tiêu KPI).</summary>
        [DepartmentPermission(new[] { PermissionConstants.ViewReport, PermissionConstants.ViewRevenue }, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult RevenueDashboard(int? year = null)
        {
            var selectedYear = year is >= 2000 and <= 2100 ? year.Value : BusinessTime.Today.Year;
            return View("RevenueDashboard", _revenueReportService.GetRevenueDashboard(selectedYear));
        }

        /// <summary>Nhập/sửa mục tiêu doanh thu KPI theo tháng/quý/năm.</summary>
        [DepartmentPermission(new[] { PermissionConstants.ViewReport, PermissionConstants.ViewRevenue }, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult RevenueTargets()
        {
            return View(_revenueReportService.GetRevenueTargets());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [DepartmentPermission(new[] { PermissionConstants.AdjustRevenue, PermissionConstants.ManageSystem }, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult SaveRevenueTarget(int periodType, int year, int period, decimal targetAmount, string? note)
        {
            var result = _revenueReportService.SaveRevenueTarget(new RevenueTarget
            {
                PeriodType = periodType,
                Year = year,
                Period = period,
                TargetAmount = targetAmount,
                Note = note
            });
            if (result.Success) TempData["SuccessMessage"] = result.Message;
            else TempData["ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(RevenueTargets));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [DepartmentPermission(new[] { PermissionConstants.AdjustRevenue, PermissionConstants.ManageSystem }, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult DeleteRevenueTarget(int id)
        {
            var result = _revenueReportService.DeleteRevenueTarget(id);
            if (result.Success) TempData["SuccessMessage"] = result.Message;
            else TempData["ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(RevenueTargets));
        }

        /// <summary>Lưu/xóa ghi chú thủ công trên sổ doanh thu theo ngày (cột Ghi chú).</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [DepartmentPermission(new[] { PermissionConstants.ManageDailyNote, PermissionConstants.ManageSystem }, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult SaveRevenueLedgerNote(DateTime date, string? note)
        {
            var result = _revenueReportService.SaveRevenueLedgerNote(date, note, User.GetUserId() ?? 0);
            if (result.Success) TempData["SuccessMessage"] = result.Message;
            else TempData["ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(RevenueHierarchy), new
            {
                year = date.Year,
                date = date.ToString("yyyy-MM-dd")
            });
        }

        /// <summary>Trang tham chiếu component admin — chỉ tồn tại ở môi trường Development.</summary>
        [DepartmentPermission(new[] { PermissionConstants.ManageSystem }, DepartmentCodes.Management)]
        public IActionResult StyleGuide()
        {
            var env = HttpContext.RequestServices.GetService<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>();
            if (env?.IsDevelopment() != true)
                return NotFound();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveProduct(ProductEditViewModel model)
        {
            var requiredPermission = model.Id > 0 ? PermissionConstants.EditProduct : PermissionConstants.AddProduct;
            if (!User.HasAnyPermission(requiredPermission, PermissionConstants.ManageSystem))
                return Forbid();

            if (!ModelState.IsValid)
                return View("Products", BuildProductModel(model.Id > 0 ? model.Id : null, model));

            var saveAction = model.Id > 0 ? "updated" : "created";
            var savedProductId = 0;
            try
            {
                savedProductId = _productService.SaveProduct(model.ToSaveRequest());
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View("Products", BuildProductModel(model.Id > 0 ? model.Id : null, model));
            }

            var productPage = _productService.GetNewestPageForProduct(savedProductId, ProductPageSize);
            var productsUrl = Url.Action(nameof(Products), new { savedProductId, savedAction = saveAction, productPage }) ?? Url.Action(nameof(Products)) ?? "/";
            return Redirect(productsUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.DeleteProduct)]
        public IActionResult DeleteProduct(int productId)
        {
            var result = _productService.DeleteProduct(productId);
            if (!result)
            {
                if (IsAjaxRequest())
                    return Json(new { success = false, message = "Không thể xóa sản phẩm." });
                TempData["ErrorMessage"] = "Không thể xóa sản phẩm.";
                return RedirectToAction(nameof(Products));
            }

            if (IsAjaxRequest())
                return Json(new { success = true, message = "Đã xóa sản phẩm thành công." });

            TempData["SuccessMessage"] = "Đã xóa sản phẩm thành công.";
            return RedirectToAction(nameof(Products));
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewProduct)]
        public IActionResult GetProduct(int id)
        {
            var product = _productService.GetProduct(id);
            if (product == null)
                return Json(new { success = false, message = "Không tìm thấy sản phẩm." });

            return Json(new
            {
                success = true,
                product = new
                {
                    id = product.Id,
                    productName = product.ProductName,
                    categoryId = product.CategoryId,
                    unitId = product.UnitId,
                    importPrice = product.ImportPrice,
                    salePrice = product.SalePrice,
                    discountPercent = product.DiscountPercent,
                    priceAfterDiscount = product.DisplayPrice,
                    quantity = product.DisplayQuantity,
                    lowStockThreshold = product.DisplayLowStockThreshold,
                    soldCount = product.SoldCount,
                    rating = product.Rating,
                    reviewCount = product.ReviewCount,
                    origin = product.Origin,
                    ageYear = product.AgeYear,
                    oilContent = product.OilContent,
                    burningTime = product.BurningTime,
                    length = product.Length,
                    weight = product.Weight,
                    usageTags = product.UsageTags,
                    ingredient = product.Ingredient,
                    description = product.Description,
                    imageUrl = product.ImageUrl,
                    imageUrl2 = product.ImageUrl2,
                    imageUrl3 = product.ImageUrl3,
                    imageUrl4 = product.ImageUrl4
                }
            });
        }

        [Permission(PermissionConstants.ViewProduct)]
        public IActionResult ProductDetails(int id)
        {
            var product = _productService.GetProduct(id);
            if (product == null)
                return RedirectToAction(nameof(Products));

            var categories = _categoryService.ListCategories();
            var units = _unitService.ListUnits();

            return View("ProductDetails", new ProductManagementDetailViewModel
            {
                Product = product.ToEditViewModel(),
                Categories = ToCategoryOptions(categories),
                Units = ToUnitOptions(units)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.CreateVoucher, PermissionConstants.ManageVoucher)]
        public IActionResult SaveVoucher(ManagementVoucherInput model)
        {
            if (!ModelState.IsValid)
                return View("Discounts", BuildDiscountModel(voucherForm: model, voucherMessage: "Khong the tao ma giam gia. Vui long kiem tra lai thong tin."));

            var result = _managementService.CreateVoucher(new Voucher
            {
                Id = model.Id,
                Code = model.Code,
                Description = model.Description,
                DiscountType = (VoucherType)model.DiscountType,
                DiscountValue = model.DiscountValue,
                MaxDiscount = model.MaxDiscount,
                MinOrderAmount = model.MinOrderAmount,
                ExpiresAt = model.ExpiresAt,
                MaxUsage = model.MaxUsage,
                IsActive = model.IsActive
            });

            if (!result.Success)
                return View("Discounts", BuildDiscountModel(voucherForm: model, voucherMessage: result.Message));

            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Discounts));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManageVoucher)]
        public IActionResult ToggleVoucher(int id)
        {
            var result = _managementService.ToggleVoucher(id);
            if (!result.Success || result.Voucher == null)
            {
                if (IsAjaxRequest())
                    return NotFound(new { message = result.Message });

                TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
                return RedirectToAction(nameof(Discounts));
            }

            if (IsAjaxRequest())
            {
                return Json(new
                {
                    result.Voucher.Id,
                    result.Voucher.Code,
                    result.Voucher.IsActive,
                    message = result.Message
                });
            }

            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Discounts));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.DeleteVoucher, PermissionConstants.ManageVoucher)]
        public IActionResult DeleteVoucher(int id)
        {
            var result = _managementService.DeleteVoucher(id);
            if (!result.Success)
            {
                if (IsAjaxRequest())
                    return Json(new { success = false, message = result.Message });

                TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
                return RedirectToAction(nameof(Discounts));
            }

            if (IsAjaxRequest())
                return Json(new { success = true, message = result.Message });

            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Discounts));
        }

        [HttpGet]
        [DepartmentPermission(PermissionConstants.ExportReport, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult ExportRevenueReport(
            string reportPeriod = "month",
            DateTime? reportDate = null,
            DateTime? rangeStart = null,
            DateTime? rangeEnd = null)
        {
            // Link từ Tổng quan truyền khoảng ngày của kỳ đang chọn (end loại trừ).
            if (rangeStart.HasValue && rangeEnd.HasValue)
            {
                var rangeBytes = _revenueReportService.ExportRevenueReportRangeCsv(rangeStart.Value, rangeEnd.Value);
                var rangeFileName = _revenueReportService.BuildRevenueReportRangeFileName(rangeStart.Value, rangeEnd.Value);
                return File(rangeBytes, "text/csv; charset=utf-8", rangeFileName);
            }

            var bytes = _revenueReportService.ExportRevenueReportCsv(reportPeriod, reportDate);
            var fileName = _revenueReportService.BuildRevenueReportFileName(reportPeriod, reportDate);
            return File(bytes, "text/csv; charset=utf-8", fileName);
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewCustomer)]
        public IActionResult CustomerHistory(int selectedCustomerId, bool showFullCustomerHistory = false)
        {
            var customer = ToCustomerRows(_managementService.ListCustomers()).FirstOrDefault(c => c.Id == selectedCustomerId);
            if (customer == null)
                return NotFound();

            var history = ToCustomerHistory(_managementService.ListCustomerHistory(customer.Id, showFullCustomerHistory ? 20 : 3));

            return Json(new
            {
                customer = new
                {
                    customer.Id,
                    customer.CustomerName,
                    customer.OrderCount
                },
                canShowMore = !showFullCustomerHistory && customer.OrderCount > 3,
                history = history.Select(item => new
                {
                    item.OrderId,
                    item.OrderCode,
                    orderDate = item.OrderDate.ToString("dd/MM/yyyy"),
                    item.TotalAmount,
                    statusText = StatusText(item.Status),
                    item.ItemCount,
                    item.ProductNames
                })
            });
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewOrderDetails, PermissionConstants.ViewOrder)]
        public IActionResult OrderDetails(int orderId)
        {
            var data = _managementService.GetOrderDetails(orderId);
            if (data == null)
                return NotFound();

            // PII khách hàng chỉ trả đủ cho Admin/ManageSystem — vai trò khác
            // (kể cả Staff có quyền xem đơn) chỉ nhận giá trị đã mask, mask
            // thực hiện phía server chứ không dựa vào JS.
            var canViewFullPii = User.HasPermission(PermissionConstants.ManageSystem);

            return Json(new
            {
                order = new
                {
                    data.Order.Id,
                    OrderCode = "#" + OrderStatusLabels.FormatOrderCode(data.Order.Id),
                    OrderDate = data.Order.OrderDate.ToString("dd/MM/yyyy HH:mm"),
                    data.Order.TotalAmount,
                    StatusText = StatusText(data.Order.Status),
                    StatusClass = StatusClass(data.Order.Status),
                    data.Order.CustomerName,
                    CustomerPhone = canViewFullPii ? data.Order.CustomerPhone : PiiMask.Phone(data.Order.CustomerPhone),
                    CustomerEmail = canViewFullPii ? data.Order.CustomerEmail : PiiMask.Email(data.Order.CustomerEmail),
                    ShippingAddress = canViewFullPii ? data.Order.ShippingAddress : PiiMask.Address(data.Order.ShippingAddress),
                    data.Order.IsGuest
                },
                details = data.Details
            });
        }
    }
}
