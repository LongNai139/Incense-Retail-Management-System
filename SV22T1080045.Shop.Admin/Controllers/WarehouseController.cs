using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.Abstractions.Contracts.Warehouse;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;
using SV22T1080045.Shop.Models.ViewModels.Management;
using SV22T1080045.Shop.Models.ViewModels.Warehouse;

namespace SV22T1080045.Shop.Admin.Controllers
{
    [Authorize]
    public class WarehouseController : Controller
    {
        private readonly IWarehouseService _warehouseService;
        private readonly IProductService _productService;
        private readonly IOrderService _orderService;
        private readonly ICustomerDebtService _customerDebtService;
        private readonly IManagementService _managementService;

        public WarehouseController(IWarehouseService warehouseService, IProductService productService, IOrderService orderService, ICustomerDebtService customerDebtService, IManagementService managementService)
        {
            _warehouseService = warehouseService;
            _productService = productService;
            _orderService = orderService;
            _customerDebtService = customerDebtService;
            _managementService = managementService;
        }

        public IActionResult Index(int inventoryPage = 1)
        {
            // Dashboard returns both inventory and customer debt totals, so require both.
            if (!User.HasAllPermissions(PermissionConstants.ViewInventory, PermissionConstants.ViewDebt))
                return Forbid();

            const int inventoryPageSize = 10;
            var currentPage = Math.Max(1, inventoryPage);
            var inventories = _warehouseService.ListStockInventories(currentPage, inventoryPageSize, out var inventoryTotalCount);
            var totalPages = Math.Max(1, (int)Math.Ceiling(inventoryTotalCount / (double)inventoryPageSize));
            if (currentPage > totalPages)
            {
                currentPage = totalPages;
                inventories = _warehouseService.ListStockInventories(currentPage, inventoryPageSize, out inventoryTotalCount);
            }
            var inventorySummary = _warehouseService.GetStockInventorySummary();
            var (lowStockItems, zeroStockItems) = _warehouseService.GetInventoryAlerts(5);
            var fromDate = DateTime.Today.AddDays(-30);
            var toDate = DateTime.Today.AddDays(1).AddTicks(-1);
            var recentTransactions = _warehouseService.ListRecentStockTransactions(8, fromDate, toDate);
            var topExports = _warehouseService.ListTopExportProducts(fromDate, toDate, 5);
            var transactionSummary = _warehouseService.GetStockDashboardData(fromDate, toDate);

            return View(new WarehouseDashboardViewModel
            {
                StockInventories = inventories.Select(item => new WarehouseInventoryRowViewModel
                {
                    ProductId = item.ProductId,
                    ProductName = item.ProductName ?? $"Sản phẩm #{item.ProductId}",
                    CurrentQuantity = item.CurrentQuantity,
                    LowStockThreshold = item.LowStockThreshold,
                    EstimatedValue = item.TotalValue,
                    IsCostMissing = item.CurrentQuantity > 0 && item.AverageCost <= 0,
                    LastUpdated = item.LastUpdated
                }).ToList(),
                LowStockProducts = lowStockItems.Select(item => new WarehouseInventoryRowViewModel
                {
                    ProductId = item.ProductId,
                    ProductName = item.ProductName ?? $"Sản phẩm #{item.ProductId}",
                    CurrentQuantity = item.CurrentQuantity,
                    LowStockThreshold = item.LowStockThreshold,
                    EstimatedValue = item.TotalValue,
                    IsCostMissing = item.CurrentQuantity > 0 && item.AverageCost <= 0,
                    LastUpdated = item.LastUpdated
                }).ToList(),
                OutOfStockProducts = zeroStockItems.Select(item => new WarehouseInventoryRowViewModel
                {
                    ProductId = item.ProductId,
                    ProductName = item.ProductName ?? $"Sản phẩm #{item.ProductId}",
                    CurrentQuantity = item.CurrentQuantity,
                    LowStockThreshold = item.LowStockThreshold,
                    EstimatedValue = item.TotalValue,
                    IsCostMissing = item.CurrentQuantity > 0 && item.AverageCost <= 0,
                    LastUpdated = item.LastUpdated
                }).ToList(),
                RecentTransactions = recentTransactions.Take(8).Select(transaction => new WarehouseTransactionRowViewModel
                {
                    Id = transaction.Id,
                    ProductId = transaction.ProductId,
                    ProductName = transaction.ProductName ?? $"Sản phẩm #{transaction.ProductId}",
                    Quantity = transaction.Quantity,
                    TransactionType = transaction.TransactionType,
                    ReferenceNumber = transaction.ReferenceNumber,
                    TransactionDate = transaction.TransactionDate,
                    CreatedBy = transaction.CreatedBy,
                    CreatedByName = transaction.CreatedByName
                }).ToList(),
                TopExportProducts = topExports.Select(item => new WarehouseTopExportViewModel
                {
                    ProductId = item.ProductId,
                    ProductName = item.ProductName ?? $"Sản phẩm #{item.ProductId}",
                    Quantity = item.Quantity
                }).ToList(),
                LowStockCount = inventorySummary.LowStockCount,
                OutOfStockCount = inventorySummary.OutOfStockCount,
                InventoryValue = inventorySummary.InventoryValue,
                TotalStockQuantity = inventorySummary.TotalQuantity,
                InventoryPage = currentPage,
                InventoryPageSize = inventoryPageSize,
                InventoryTotalCount = inventoryTotalCount,
                InventoryTotalPages = totalPages,
                TransactionCountLast30Days = transactionSummary.TransactionCount,
                ImportCountLast30Days = transactionSummary.ImportCount,
                ExportCountLast30Days = transactionSummary.ExportCount,
                CanImportInventory = User.HasAnyPermission(PermissionConstants.ImportInventory, PermissionConstants.ManageSystem),
                CanExportInventory = User.HasAnyPermission(PermissionConstants.ExportInventory, PermissionConstants.ManageSystem)
            });
        }

        [Permission(PermissionConstants.ViewInventory)]
        public IActionResult StockTransactions(int? productId = null, DateTime? fromDate = null, DateTime? toDate = null, string transactionType = "", string? reference = null, int? reimportOrderId = null, int page = 1, int pageSize = 20)
        {
            var currentPage = Math.Max(1, page);
            var safePageSize = Math.Clamp(pageSize, 5, 100);
            var transactions = _warehouseService.ListStockTransactions(productId ?? 0, fromDate, toDate, transactionType, reference, currentPage, safePageSize, out var totalCount);
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)safePageSize));
            if (currentPage > totalPages)
            {
                currentPage = totalPages;
                transactions = _warehouseService.ListStockTransactions(productId ?? 0, fromDate, toDate, transactionType, reference, currentPage, safePageSize, out totalCount);
            }
            var products = _productService.ListProducts();

            return View(new StockTransactionPageViewModel
            {
                Transactions = transactions.Select(transaction => new StockTransactionRowViewModel
                {
                    Id = transaction.Id,
                    ProductId = transaction.ProductId,
                    ProductName = transaction.ProductName ?? $"Sản phẩm #{transaction.ProductId}",
                    Quantity = transaction.Quantity,
                    TransactionType = transaction.TransactionType,
                    UnitPrice = transaction.UnitPrice,
                    TotalAmount = transaction.TotalAmount,
                    ReferenceNumber = transaction.ReferenceNumber,
                    TransactionDate = transaction.TransactionDate,
                    CreatedBy = transaction.CreatedBy,
                    CreatedByName = transaction.CreatedByName
                }).ToList(),
                ProductId = productId,
                FromDate = fromDate,
                ToDate = toDate,
                TransactionType = transactionType ?? "",
                Reference = reference,
                Page = currentPage,
                PageSize = safePageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                ReimportOrderId = reimportOrderId,
                ReimportLines = reimportOrderId.HasValue
                    ? _warehouseService.ListReimportOrderLines(reimportOrderId.Value).Select(line => new ReimportOrderLineViewModel
                    {
                        OrderDetailId = line.OrderDetailId,
                        ProductId = line.ProductId,
                        ProductName = line.ProductName,
                        ExportedQuantity = line.ExportedQuantity,
                        ReturnedQuantity = line.ReturnedQuantity,
                        ReturnableQuantity = line.ReturnableQuantity,
                        UnitPrice = line.UnitPrice,
                        ImportPrice = line.ImportPrice
                    }).ToList()
                    : new List<ReimportOrderLineViewModel>(),
                AvailableProducts = products.Select(p => new WarehouseOptionViewModel
                {
                    Value = p.Id.ToString(),
                    Text = $"{p.ProductName} (ID: {p.Id})"
                }).ToList()
            });
        }

        [Permission(PermissionConstants.ViewDebt)]
        public IActionResult CustomerDebts(int? customerId = null, string? search = null, string? status = null, int page = 1)
        {
            const int pageSize = 20;
            var debts = _customerDebtService.ListDebts(customerId, search, status, page, pageSize,
                out var totalCount, out var totalRemaining, out var overdueCount);

            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            var currentPage = Math.Min(Math.Max(1, page), totalPages);
            if (currentPage != page)
            {
                debts = _customerDebtService.ListDebts(customerId, search, status, currentPage, pageSize,
                    out _, out _, out _);
            }

            return View(new CustomerDebtPageViewModel
            {
                Debts = debts.Select(debt => new CustomerDebtRowViewModel
                {
                    Id = debt.Id,
                    CustomerId = debt.CustomerId,
                    CustomerName = debt.CustomerName,
                    CustomerPhone = debt.CustomerPhone,
                    OrderCode = debt.OrderCode,
                    DebtAmount = debt.DebtAmount,
                    PaidAmount = debt.PaidAmount,
                    DueDate = debt.DueDate,
                    Status = debt.Status,
                    EffectiveStatus = debt.EffectiveStatus
                }).ToList(),
                Customers = _managementService.ListCustomers()
                    .Where(c => c.Role == CustomerRoles.Customer)
                    .Select(c => new WarehouseOptionViewModel
                    {
                        Value = c.Id.ToString(),
                        Text = $"{c.CustomerName} — {c.Phone}",
                        Selected = customerId == c.Id
                    }).ToList(),
                CustomerId = customerId,
                Search = search,
                Status = status,
                Page = currentPage,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                TotalRemaining = totalRemaining,
                OverdueCount = overdueCount
            });
        }

        /// <summary>Đơn hàng của một khách — nạp động cho ô chọn đơn khi tạo công nợ.</summary>
        [HttpGet]
        [Permission(PermissionConstants.ManageDebt, PermissionConstants.ManageSystem)]
        public IActionResult CustomerOrdersForDebt(int customerId)
        {
            if (customerId <= 0)
                return Json(Array.Empty<object>());

            var orders = _orderService.GetCustomerOrders(customerId)
                .Where(o => !o.IsDeleted)
                .OrderByDescending(o => o.OrderDate)
                .Select(o => new
                {
                    id = o.Id,
                    code = $"TH{o.Id:D6}",
                    date = o.OrderDate.ToString("dd/MM/yyyy"),
                    amount = o.FinalAmount
                })
                .ToList();
            return Json(orders);
        }

        /// <summary>Lịch sử giao dịch sổ cái của một khoản công nợ (modal trên trang công nợ).</summary>
        [HttpGet]
        [Permission(PermissionConstants.ViewDebt)]
        public IActionResult DebtTransactions(int debtId)
        {
            var items = _customerDebtService.ListDebtTransactions(debtId)
                .Select(t => new
                {
                    t.Id,
                    t.TransactionType,
                    t.Amount,
                    t.BalanceAfter,
                    t.Reference,
                    t.Description,
                    TransactionDate = t.TransactionDate.ToString("dd/MM/yyyy HH:mm")
                })
                .ToList();
            return Json(items);
        }

        /// <summary>Tồn kho và giá vốn hiện tại của sản phẩm — phục vụ form thêm giao dịch.</summary>
        [Permission(PermissionConstants.ViewInventory)]
        public IActionResult ProductStockInfo(int productId)
        {
            var inventory = _warehouseService.GetStockInventory(productId);
            var product = _productService.GetProduct(productId);
            return Json(new
            {
                quantity = inventory?.CurrentQuantity ?? 0,
                importPrice = product?.ImportPrice ?? 0
            });
        }

        /// <summary>Tìm đơn hoàn thành còn hàng có thể tái nhập (tối đa 10 kết quả).</summary>
        [Permission(PermissionConstants.ViewInventory)]
        public IActionResult SearchReimportOrders(string? keyword)
        {
            var orders = _warehouseService.SearchReimportOrders(keyword);
            return Json(orders.Select(order => new
            {
                orderId = order.OrderId,
                orderCode = $"#TH{order.OrderId:D6}",
                orderDate = order.OrderDate.ToString("dd/MM/yyyy"),
                customerName = order.CustomerName
            }));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddStockTransaction(StockTransactionInputViewModel input)
        {
            var requiredPermission = input.TransactionType?.Trim().ToLowerInvariant() switch
            {
                "import" or "restock" => PermissionConstants.ImportInventory,
                "export" => PermissionConstants.ExportInventory,
                "adjustment" => PermissionConstants.AdjustInventory,
                _ => null
            };

            if (requiredPermission == null)
                return BadRequest("Loại giao dịch kho không hợp lệ.");

            if (!User.HasAnyPermission(requiredPermission, PermissionConstants.ManageSystem))
                return Forbid();

            if (input.Quantity == 0 || input.UnitPrice < 0 ||
                (!string.Equals(input.TransactionType, nameof(StockTransactionType.Adjustment), StringComparison.OrdinalIgnoreCase) && input.Quantity < 0))
            {
                TempData["ErrorMessage"] = "Số lượng phải lớn hơn 0 và đơn giá không được âm.";
                return RedirectToAction(nameof(StockTransactions));
            }

            int? staffId = User.GetUserId();
            var transactionId = _warehouseService.AddStockTransaction(new StockTransactionRequest
            {
                ProductId = input.ProductId,
                Quantity = input.Quantity,
                TransactionType = input.TransactionType!,
                UnitPrice = input.UnitPrice,
                ReferenceNumber = input.ReferenceNumber,
                Reason = input.Reason,
                TransactionDate = input.TransactionDate,
                CreatedBy = staffId
            }, out var transactionError);
            if (transactionId > 0)
            {
                TempData["SuccessMessage"] = "Đã thêm giao dịch kho thành công.";
            }
            else
            {
                TempData["ErrorMessage"] = string.IsNullOrWhiteSpace(transactionError)
                    ? "Không thể thêm giao dịch kho."
                    : transactionError;
            }
            return RedirectToAction(nameof(StockTransactions));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ImportInventory, PermissionConstants.ManageSystem)]
        public IActionResult AddReimportStockTransaction(ReimportStockInputViewModel input)
        {
            if (input.Quantity <= 0)
            {
                TempData["ErrorMessage"] = "Số lượng phải lớn hơn 0.";
                return RedirectToAction(nameof(StockTransactions), new { reimportOrderId = input.OrderId });
            }

            int? staffId = User.GetUserId();
            var succeeded = _warehouseService.AddReimportTransaction(new ReimportStockRequest
            {
                OrderId = input.OrderId,
                OrderDetailId = input.OrderDetailId,
                Quantity = input.Quantity,
                Reason = input.Reason?.Trim(),
                TransactionDate = input.TransactionDate,
                CreatedBy = staffId
            }, out var error);

            TempData[succeeded ? "SuccessMessage" : "ErrorMessage"] = succeeded
                ? "Đã ghi nhận tái nhập và cập nhật tồn kho."
                : error;
            return RedirectToAction(nameof(StockTransactions), new { reimportOrderId = input.OrderId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManageDebt, PermissionConstants.ManageSystem)]
        public IActionResult AddCustomerDebt(CustomerDebtInputViewModel input)
        {
            int? staffId = User.GetUserId();
            var (success, message, debt) = _customerDebtService.CreateManualDebt(
                input.CustomerId,
                input.DebtAmount,
                input.DueDate,
                input.OrderCode,
                input.Notes,
                staffId);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(CustomerDebts));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ProcessPayment, PermissionConstants.CollectPayment, PermissionConstants.ManageSystem)]
        public IActionResult ProcessPayment(int debtId, decimal paymentAmount, string? paymentReference)
        {
            int? staffId = User.GetUserId();
            var (success, message) = _customerDebtService.ProcessDebtPayment(debtId, paymentAmount, staffId, paymentReference);

            var wantsJson = string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase)
                || Request.Headers["Accept"].ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);
            if (wantsJson)
                return Json(new { success, message });

            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(CustomerDebts));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManageDebt, PermissionConstants.ManageSystem)]
        public IActionResult CreateDebtFromOrder(int orderId)
        {
            // Rule nghiệp vụ (đơn COD đã hoàn thành, gắn khách hàng, chưa thu tiền,
            // chưa có công nợ) được kiểm tra authoritative trong
            // CustomerDebtService.CreateManualDebtFromOrder bên trong transaction.
            var (success, message, debt) = _customerDebtService.CreateManualDebtFromOrder(orderId);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? "Đã tạo công nợ thành công."
                : message;
            return RedirectToAction("Index", "Management");
        }
    }

}
