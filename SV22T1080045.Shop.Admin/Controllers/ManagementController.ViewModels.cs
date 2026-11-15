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
        private ManagementDashboardViewModel BuildDashboardModel(
            string revenuePeriod = "day",
            DateTime? revenueDate = null)
        {
            var dashboardData = _productService.GetManagementDashboardData();
            var categories = _categoryService.ListCategories();

            var selectedRevenueDate = (revenueDate ?? DateTime.Today).Date;
            var revenueData = _revenueReportService.GetRevenueReport(revenuePeriod, selectedRevenueDate);
            var recentOrders = ToManagementOrders(_managementService.ListRecentOrders(10));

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
                BestRevenuePoint = ToRevenuePoints(revenueData.RevenuePoints).OrderByDescending(point => point.Revenue).FirstOrDefault(),
                RevenuePeriod = revenueData.Period,
                RevenueDate = selectedRevenueDate,
                RevenueRangeStart = revenueData.StartDate,
                RevenueRangeEnd = revenueData.EndDate,
                RevenueSummary = ToManagementSummary(revenueData.Summary),
                RevenuePoints = ToRevenuePoints(revenueData.RevenuePoints),
                RecentOrders = recentOrders,
                OrderStatusGroups = BuildOrderStatusGroups(recentOrders)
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
            var selectedReportDate = (reportDate ?? DateTime.Today).Date;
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
                CustomerName = row.CustomerName,
                Phone = row.Phone,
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
                Revenue = row.Revenue,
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
