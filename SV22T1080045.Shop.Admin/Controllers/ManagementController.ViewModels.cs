using SV22T1080045.Shop.Abstractions.Models;
using SV22T1080045.Shop.Abstractions.Models.Management;
using SV22T1080045.Shop.Abstractions.Models.Reports;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.Common.Helpers;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.Models;
using SV22T1080045.Shop.Models.Mappers;
using SV22T1080045.Shop.Models.ViewModels.Management;
using SV22T1080045.Shop.Models.ViewModels.Product;

namespace SV22T1080045.Shop.Admin.Controllers
{
    /// <summary>
    /// Phần dựng ViewModel/ánh xạ entity → row model của ManagementController.
    /// Tách file riêng để controller action ngắn gọn; không đổi route/hành vi.
    /// </summary>
    public partial class ManagementController
    {
        /// <summary>
        /// Trang vận hành "Hôm nay shop cần làm gì?": cố định hôm nay (giờ VN,
        /// BusinessTime), không bộ chọn kỳ. Doanh thu ghi nhận theo InvoicedAt,
        /// mọi truy vấn đã chặn ngày tương lai ở tầng service/DAL.
        /// </summary>
        private ManagementDashboardViewModel BuildDashboardModel()
        {
            var dashboardData = _productService.GetManagementDashboardData();
            var categories = _categoryService.ListCategories();

            var today = BusinessTime.Today;
            var revenueData = _revenueReportService.GetRevenueReportForRange(today, today.AddDays(1));

            // Doanh thu theo giờ hôm nay; hôm qua chỉ cộng cùng khung giờ đã trôi qua
            // (cạnh hiện tại), để so sánh công bằng trên cả KPI lẫn biểu đồ.
            var hourlyToday = _revenueReportService.GetHourlyRevenueTotals(today);
            var hourlyYesterday = _revenueReportService.GetHourlyRevenueTotals(today.AddDays(-1));
            var currentHour = BusinessTime.Now.Hour;
            var maxHourRevenue = hourlyToday.Count == 0 ? 0m : hourlyToday.Max(h => h.Revenue);
            var revenuePoints = hourlyToday.Select((h, i) => new RevenuePointViewModel
            {
                Label = $"{h.Hour:00}:00",
                Revenue = h.Revenue,
                OrderCount = h.OrderCount,
                PercentOfMax = maxHourRevenue <= 0 ? 0 : Math.Max(8, h.Revenue / maxHourRevenue * 100),
                CompareRevenue = i <= currentHour ? hourlyYesterday[i].Revenue : null
            }).ToList();
            var yesterdaySameHoursRevenue = hourlyYesterday.Take(currentHour + 1).Sum(h => h.Revenue);

            var revenueSummary = ToManagementSummary(revenueData.Summary);
            revenueSummary.PreviousRevenue = yesterdaySameHoursRevenue;

            var recentOrders = ToManagementOrders(_managementService.ListRecentOrders(5));

            return new ManagementDashboardViewModel
            {
                Categories = categories.Select(c => new ManagementCategoryOptionViewModel { Id = c.Id, CategoryName = c.CategoryName }).ToList(),
                BestSellerProducts = ToManagementProducts(dashboardData.BestSellers),
                LowStockProducts = ToManagementProducts(dashboardData.LowStockProducts),
                OutOfStockCount = dashboardData.OutOfStockCount,
                CategorySales = dashboardData.CategorySales.Select((item, index) => new CategorySalesSummaryViewModel
                {
                    CategoryId = item.CategoryId,
                    CategoryName = categories.FirstOrDefault(c => c.Id == item.CategoryId)?.CategoryName ?? $"Danh mục {item.CategoryId}",
                    Quantity = item.Quantity,
                    Revenue = item.Revenue,
                    RevenueShare = item.RevenueShare,
                    Color = DashboardCategoryColor(index)
                }).ToList(),
                CategorySalesTotalRevenue = dashboardData.CategoryRevenueTotal,
                BestRevenuePoint = revenuePoints.OrderByDescending(point => point.Revenue).FirstOrDefault(),
                RevenuePeriod = "day",
                RevenueDate = today,
                RevenueRangeStart = today,
                RevenueRangeEnd = today.AddDays(1),
                RevenueSummary = revenueSummary,
                RevenuePoints = revenuePoints,
                PeriodYear = today.Year,
                NewOrdersTodayCount = _managementService.CountOrdersCreatedOn(today),
                RecentOrders = recentOrders,
                OrderStatusGroups = BuildOrderStatusGroups(recentOrders),
                PendingOrderCount = _managementService.ListOrdersPaginated(1, 1, OrderStatuses.NeedsProcessing).TotalCount
            };
        }

        private sealed class PeriodSelection
        {
            public string View { get; set; } = "year";
            public int Year { get; set; }
            public int? Quarter { get; set; }
            public int? Month { get; set; }
            public int? Day { get; set; }
            public DateTime Start { get; set; }
            public DateTime End { get; set; }
        }

        /// <summary>
        /// Chuẩn hóa view/year/quarter/month/day → khoảng ngày [Start, End) và trạng thái
        /// hiển thị cho _PeriodSwitcher. Năm không hợp lệ → năm hiện tại; ngày không hợp lệ
        /// → bỏ qua (rơi về cấp trên). Kỳ tương lai vẫn trả khoảng ngày — dữ liệu sẽ = 0.
        /// </summary>
        private static PeriodSelection ResolvePeriodSelection(
            string? view, int? year, int? quarter, int? month, int? day, DateTime today)
        {
            var selYear = year is >= 2000 and <= 2100 ? year.Value : today.Year;
            var level = view switch { "quarter" => 2, "month" => 3, "day" => 4, _ => 1 };

            // "Hôm nay" kẹp trong năm đang xem — làm mặc định cho các cấp sâu
            // khi user mới chọn chế độ (Quý/Tháng/Ngày) mà chưa chọn kỳ cụ thể.
            var clamped = today < new DateTime(selYear, 1, 1) ? new DateTime(selYear, 1, 1)
                : today > new DateTime(selYear, 12, 31) ? new DateTime(selYear, 12, 31)
                : today;

            var selQuarter = quarter is >= 1 and <= 4 ? quarter : (int?)null;
            var selMonth = month is >= 1 and <= 12 ? month : (int?)null;

            // Tháng luôn thuộc một quý — suy ra để breadcrumb/link quý không bị khuyết.
            if (selMonth.HasValue && !selQuarter.HasValue)
                selQuarter = (selMonth.Value - 1) / 3 + 1;

            // Cấp sâu được chọn nhưng thiếu kỳ → điền mặc định thay vì rơi về năm.
            if (level >= 2 && !selQuarter.HasValue)
                selQuarter = selMonth.HasValue ? (selMonth.Value - 1) / 3 + 1 : (clamped.Month - 1) / 3 + 1;
            if (level >= 3 && !selMonth.HasValue)
            {
                var qStart = selQuarter.HasValue ? (selQuarter.Value - 1) * 3 + 1 : 1;
                selMonth = clamped.Month >= qStart && clamped.Month <= qStart + 2
                    ? clamped.Month
                    : qStart;
                selQuarter ??= (selMonth.Value - 1) / 3 + 1;
            }

            int? selDay = null;
            if (selMonth.HasValue && day is >= 1 and <= 31
                && day.Value <= DateTime.DaysInMonth(selYear, selMonth.Value))
            {
                selDay = day;
            }

            var depth = selDay.HasValue ? 4 : selMonth.HasValue ? 3 : selQuarter.HasValue ? 2 : 1;
            var effective = Math.Min(level, depth);

            DateTime start, end;
            switch (effective)
            {
                case 4:
                    start = new DateTime(selYear, selMonth!.Value, selDay!.Value);
                    end = start.AddDays(1);
                    break;
                case 3:
                    start = new DateTime(selYear, selMonth!.Value, 1);
                    end = start.AddMonths(1);
                    break;
                case 2:
                    start = new DateTime(selYear, (selQuarter!.Value - 1) * 3 + 1, 1);
                    end = start.AddMonths(3);
                    break;
                default:
                    start = new DateTime(selYear, 1, 1);
                    end = start.AddYears(1);
                    break;
            }

            return new PeriodSelection
            {
                // View = cấp user đang chọn (segmented highlight); các tham số sâu
                // hơn effective bị cắt để lưới chọn/breadcrumb khớp dữ liệu đang hiển thị.
                View = view switch { "quarter" => "quarter", "month" => "month", "day" => "day", _ => "year" },
                Year = selYear,
                Quarter = effective >= 2 ? selQuarter : null,
                Month = effective >= 3 ? selMonth : null,
                Day = effective == 4 ? selDay : null,
                Start = start,
                End = end
            };
        }

        private ProductManagementViewModel BuildProductModel(
            int? editProductId = null,
            ProductEditViewModel? productForm = null,
            string searchValue = "",
            int? categoryId = null,
            string productStatus = "",
            int productPage = 1,
            int? savedProductId = null,
            string? savedAction = null)
        {
            var categories = _categoryService.ListCategories();
            var units = _unitService.ListUnits();
            var productQuery = new ProductQuery
            {
                SearchValue = searchValue,
                SearchManagementFields = true,
                CategoryId = categoryId is > 0 ? categoryId : null,
                StockStatus = productStatus,
                SortBy = "newest",
                Page = Math.Max(1, productPage),
                PageSize = ProductPageSize
            };
            var productResult = _productService.ListProductsFiltered(productQuery);
            var totalPages = Math.Max(1, (int)Math.Ceiling(productResult.TotalCount / (double)ProductPageSize));
            var currentPage = productQuery.Page;

            productForm ??= BuildProductForm(editProductId, categories.FirstOrDefault()?.Id, units.FirstOrDefault()?.Id);

            return new ProductManagementViewModel
            {
                Categories = ToCategoryOptions(categories),
                Units = ToUnitOptions(units),
                Products = ToManagementProducts(productResult.Products),
                ProductForm = productForm,
                SearchValue = searchValue?.Trim() ?? "",
                CategoryId = categoryId,
                ProductStatus = productStatus?.Trim() ?? "",
                ProductPage = currentPage,
                ProductPageSize = ProductPageSize,
                ProductTotalCount = productResult.TotalCount,
                ProductTotalPages = totalPages,
                LastSavedProductId = savedProductId,
                LastSavedAction = savedAction
            };
        }

        private OrderManagementViewModel BuildOrderModel(int orderPage = 1, int? selectedOrderId = null, int? status = null)
        {
            const int OrderPageSize = 10;
            var currentPage = Math.Max(1, orderPage);
            var (orders, totalCount) = _managementService.ListOrdersPaginated(currentPage, OrderPageSize, status);
            var recentOrders = ToManagementOrders(orders);
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)OrderPageSize));

            return new OrderManagementViewModel
            {
                RecentOrders = recentOrders,
                OrderStatusGroups = BuildOrderStatusGroups(recentOrders),
                OrderPage = currentPage,
                OrderPageSize = OrderPageSize,
                OrderTotalCount = totalCount,
                OrderTotalPages = totalPages,
                SelectedOrderId = selectedOrderId,
                CurrentStatus = status
            };
        }

        private CustomerManagementViewModel BuildCustomerModel(
            int? selectedCustomerId = null,
            bool showFullCustomerHistory = false,
            int? editCustomerId = null)
        {
            var customers = ToCustomerRows(_managementService.ListCustomers());
            var selectedCustomer = selectedCustomerId.HasValue
                ? customers.FirstOrDefault(c => c.Id == selectedCustomerId.Value)
                : customers.FirstOrDefault();

            CustomerFormViewModel? customerForm = null;
            int? editingId = null;
            if (editCustomerId.HasValue)
            {
                editingId = editCustomerId.Value > 0 ? editCustomerId.Value : null;
                var entity = editCustomerId.Value > 0 ? _customerService.GetById(editCustomerId.Value) : null;
                if (editCustomerId.Value <= 0 || entity != null)
                {
                    customerForm = new CustomerFormViewModel
                    {
                        Id = editCustomerId.Value,
                        CustomerName = entity?.CustomerName ?? "",
                        Phone = entity?.Phone ?? "",
                        Email = entity?.Email,
                        Address = entity?.Address
                    };
                }
            }

            return new CustomerManagementViewModel
            {
                Customers = customers,
                SelectedCustomer = selectedCustomer,
                SelectedCustomerHistory = selectedCustomer == null
                    ? new List<CustomerPurchaseHistoryViewModel>()
                    : ToCustomerHistory(_managementService.ListCustomerHistory(selectedCustomer.Id, showFullCustomerHistory ? 20 : 3)),
                ShowFullCustomerHistory = showFullCustomerHistory,
                CustomerForm = customerForm,
                EditingCustomerId = editingId,
                CanAddCustomer = User.HasAnyPermission(PermissionConstants.AddCustomer, PermissionConstants.ManageSystem),
                CanEditCustomer = User.HasAnyPermission(PermissionConstants.EditCustomer, PermissionConstants.ManageSystem),
                CanDeleteCustomer = User.HasAnyPermission(PermissionConstants.DeleteCustomer, PermissionConstants.ManageSystem)
            };
        }

        private DiscountManagementViewModel BuildDiscountModel(
            ManagementVoucherInput? voucherForm = null,
            string? voucherMessage = null)
        {
            return new DiscountManagementViewModel
            {
                VoucherForm = voucherForm ?? new ManagementVoucherInput { ExpiresAt = DateTime.Today.AddMonths(1) },
                Vouchers = ToManagementVouchers(_managementService.ListVouchers(10)),
                VoucherMessage = voucherMessage
            };
        }

        private ReportManagementViewModel BuildReportModel(
            string reportPeriod = "month",
            DateTime? reportDate = null)
        {
            var selectedReportDate = (reportDate ?? BusinessTime.Today).Date;
            var reportData = _revenueReportService.GetRevenueReport(reportPeriod, selectedReportDate);
            var categories = _categoryService.ListCategories();
            var statusCounts = new[] { OrderStatuses.Pending, OrderStatuses.Preparing, OrderStatuses.Delivering, OrderStatuses.Completed, OrderStatuses.Cancelled }
                .Select(status => new { Status = status, Count = reportData.OrderRows.Count(order => order.Status == status) })
                .ToList();
            var totalOrderCount = statusCounts.Sum(item => item.Count);

            return new ReportManagementViewModel
            {
                ReportPeriod = reportPeriod,
                ReportDate = selectedReportDate,
                ReportRangeStart = reportData.StartDate,
                ReportRangeEnd = reportData.EndDate,
                ReportSummary = ToManagementSummary(reportData.Summary),
                ReportRevenuePoints = ToRevenuePoints(reportData.RevenuePoints),
                TotalOrderCount = totalOrderCount,
                OrderStatusBreakdown = statusCounts
                    .Select(item => new ReportOrderStatusViewModel
                    {
                        Status = item.Status,
                        Label = StatusText(item.Status),
                        Count = item.Count,
                        SharePercent = totalOrderCount == 0 ? 0 : (decimal)item.Count / totalOrderCount * 100,
                        Color = ReportStatusColor(item.Status)
                    })
                    .ToList(),
                ProductSalesReports = ToProductSalesReports(reportData.ProductRows),
                TopCustomers = ToCustomerRows(reportData.CustomerRows.Take(5)),
                TopPartners = ToPartnerRows(reportData.PartnerRows.Take(5)),
                Categories = categories.Select(c => new ManagementCategoryOptionViewModel { Id = c.Id, CategoryName = c.CategoryName }).ToList()
            };
        }

        private static string ReportStatusColor(int status) => status switch
        {
            OrderStatuses.Pending => "#d8bd77",
            OrderStatuses.Preparing => "#86a6a0",
            OrderStatuses.Delivering => "#c89461",
            OrderStatuses.Completed => "#8ca875",
            OrderStatuses.Cancelled => "#a75f4d",
            _ => "#aa997b"
        };

        private static List<OrderStatusGroupViewModel> BuildOrderStatusGroups(List<ManagementOrderViewModel> orders)
        {
            return new[] { OrderStatuses.Pending, OrderStatuses.Preparing, OrderStatuses.Delivering, OrderStatuses.Completed, OrderStatuses.Cancelled }
                .Select(status => new OrderStatusGroupViewModel
                {
                    Status = status,
                    StatusText = StatusText(status),
                    StatusClass = StatusClass(status),
                    Orders = orders.Where(o => o.Status == status).Take(4).ToList()
                })
                .ToList();
        }

        private static List<ManagementCategoryOptionViewModel> ToCategoryOptions(IEnumerable<Category> categories)
        {
            return categories.Select(category => new ManagementCategoryOptionViewModel
            {
                Id = category.Id,
                CategoryName = category.CategoryName
            }).ToList();
        }

        private static List<ManagementUnitOptionViewModel> ToUnitOptions(IEnumerable<Unit> units)
        {
            return units.Select(unit => new ManagementUnitOptionViewModel
            {
                Id = unit.Id,
                UnitName = unit.UnitName
            }).ToList();
        }

        private static List<ManagementProductRowViewModel> ToManagementProducts(IEnumerable<SV22T1080045.Shop.DomainModels.Product> products)
        {
            return products.Select(product => new ManagementProductRowViewModel
            {
                Id = product.Id,
                ProductName = product.ProductName,
                UnitId = product.UnitId,
                CategoryId = product.CategoryId,
                ImportPrice = product.ImportPrice,
                SalePrice = product.DisplaySalePrice,
                DiscountPercent = product.DiscountPercent,
                PriceAfterDiscount = product.DisplayPrice,
                Origin = product.Origin,
                OilContent = product.OilContent,
                Quantity = product.DisplayQuantity,
                LowStockThreshold = product.DisplayLowStockThreshold,
                SoldCount = product.SoldCount,
                ImageUrl = ProductImageUrlHelper.Normalize(product.ImageUrl)
            }).ToList();
        }

        private static List<ManagementVoucherViewModel> ToManagementVouchers(IEnumerable<Voucher> vouchers)
        {
            return vouchers.Select(voucher => new ManagementVoucherViewModel
            {
                Id = voucher.Id,
                Code = voucher.Code,
                DiscountType = (ManagementVoucherDiscountType)voucher.DiscountType,
                DiscountValue = voucher.DiscountValue,
                MinOrderAmount = voucher.MinOrderAmount,
                MaxUsage = voucher.MaxUsage,
                UsedCount = voucher.UsedCount,
                IsActive = voucher.IsActive
            }).ToList();
        }

        private static ManagementMetricSummary ToManagementSummary(RevenueReportSummary summary)
        {
            return new ManagementMetricSummary
            {
                Revenue = summary.Revenue,
                TotalRevenue = summary.TotalRevenue,
                PreviousRevenue = summary.PreviousRevenue,
                OrderCount = summary.OrderCount,
                CompletedOrderCount = summary.CompletedOrderCount,
                GuestOrderCount = summary.GuestOrderCount,
                PartnerOrderCount = summary.PartnerOrderCount,
                PartnerRevenue = summary.PartnerRevenue,
                NewCustomerCount = summary.NewCustomerCount
            };
        }

        private static List<RevenuePointViewModel> ToRevenuePoints(IEnumerable<RevenueReportPoint> points)
        {
            return points.Select(point => new RevenuePointViewModel
            {
                Label = point.Label,
                Revenue = point.Revenue,
                OrderCount = point.OrderCount,
                PercentOfMax = point.PercentOfMax
            }).ToList();
        }

        private static List<ManagementOrderViewModel> ToManagementOrders(IEnumerable<ManagementOrderData> rows)
        {
            return rows.Select(row => new ManagementOrderViewModel
            {
                Id = row.Id,
                OrderDate = row.OrderDate,
                TotalAmount = row.TotalAmount,
                Status = row.Status,
                CustomerName = row.CustomerName,
                CustomerPhone = row.CustomerPhone,
                ItemCount = row.ItemCount,
                ProductTypeCount = row.ProductTypeCount,
                IsGuest = row.IsGuest
            }).ToList();
        }

        private static List<CustomerManagementRowViewModel> ToCustomerRows(IEnumerable<CustomerManagementData> rows)
        {
            return rows.Select(row => new CustomerManagementRowViewModel
            {
                Id = row.Id,
                CustomerName = row.CustomerName,
                Phone = row.Phone,
                Email = row.Email,
                Address = row.Address,
                Role = row.Role,
                CreatedTime = row.CreatedTime,
                OrderCount = row.OrderCount,
                TotalSpent = row.TotalSpent,
                LastOrderDate = row.LastOrderDate
            }).ToList();
        }

        private static List<CustomerManagementRowViewModel> ToCustomerRows(IEnumerable<CustomerRevenueReportRow> rows)
        {
            return rows.Select(row => new CustomerManagementRowViewModel
            {
                Id = row.CustomerId,
                CustomerType = row.CustomerType,
                CustomerName = row.CustomerName,
                Phone = row.Phone,
                OrderCount = row.OrderCount,
                TotalSpent = row.Revenue
            }).ToList();
        }

        private static List<CustomerManagementRowViewModel> ToPartnerRows(IEnumerable<PartnerRevenueReportRow> rows)
        {
            return rows.Select(row => new CustomerManagementRowViewModel
            {
                Id = row.PartnerId,
                CustomerType = OrderCustomerTypes.Partner,
                CustomerName = string.IsNullOrWhiteSpace(row.PartnerCode)
                    ? row.PartnerName
                    : $"{row.PartnerCode} — {row.PartnerName}",
                OrderCount = row.OrderCount,
                TotalSpent = row.Revenue
            }).ToList();
        }

        private static List<CustomerPurchaseHistoryViewModel> ToCustomerHistory(IEnumerable<CustomerPurchaseHistoryData> rows)
        {
            return rows.Select(row => new CustomerPurchaseHistoryViewModel
            {
                OrderId = row.OrderId,
                OrderDate = row.OrderDate,
                TotalAmount = row.TotalAmount,
                Status = row.Status,
                ItemCount = row.ItemCount,
                ProductNames = row.ProductNames
            }).ToList();
        }

        private static List<ProductSalesReportViewModel> ToProductSalesReports(IEnumerable<ProductRevenueReportRow> rows)
        {
            return rows.Take(10).Select(row => new ProductSalesReportViewModel
            {
                ProductId = row.ProductId,
                ProductName = row.ProductName,
                Quantity = row.Quantity,
                LineValue = row.LineValue,
                OrderCount = row.OrderCount
            }).ToList();
        }

        private bool IsAjaxRequest()
        {
            return string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
        }

        private static string DashboardCategoryColor(int index) =>
            new[] { "#c9a961", "#8a6d28", "#d4b86a", "#a67c3d", "#b98b36", "#52745b" }[Math.Max(0, index) % 6];

        private ProductEditViewModel BuildProductForm(int? editProductId, int? defaultCategoryId, int? defaultUnitId)
        {
            if (editProductId.HasValue && editProductId.Value > 0)
            {
                var product = _productService.GetProduct(editProductId.Value);
                if (product != null)
                    return product.ToEditViewModel();
            }

            return new ProductEditViewModel
            {
                CategoryId = defaultCategoryId ?? 0,
                UnitId = defaultUnitId ?? 0,
                Quantity = 0,
                LowStockThreshold = 5,
                SoldCount = 0,
                Rating = 5,
                ReviewCount = 0
            };
        }

        public static string StatusText(int status) => OrderStatusLabels.GetStatusText(status);

        public static string StatusClass(int status) => status switch
        {
            OrderStatuses.Pending => "status-pending",
            OrderStatuses.Preparing => "status-ready",
            OrderStatuses.Delivering => "status-shipped",
            OrderStatuses.Completed => "status-done",
            OrderStatuses.Cancelled => "status-cancel",
            _ => "status-ready"
        };
    }
}
