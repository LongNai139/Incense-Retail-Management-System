using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.Abstractions.Contracts.Warehouse;
using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;
using SV22T1080045.Shop.Models;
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
            // Dashboard trả về cả tổng tồn kho lẫn công nợ khách hàng nên yêu cầu cả hai quyền.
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
                    ClosedAmount = debt.ClosedAmount,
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
                OverdueCount = overdueCount,
                CanCollect = CanCollectPayment()
            });
        }

        /// <summary>Finance + CollectPayment — cùng rule với [DepartmentPermission] trên endpoint thu tiền.</summary>
        private bool CanCollectPayment()
        {
            var permissionService = HttpContext.RequestServices
                .GetService(typeof(IPermissionService)) as IPermissionService;
            var hasPermission = permissionService != null
                ? User.HasEffectivePermission(permissionService, PermissionConstants.CollectPayment)
                : User.HasAnyPermission(PermissionConstants.CollectPayment);
            if (!hasPermission)
                return false;

            var departmentService = HttpContext.RequestServices
                .GetService(typeof(IDepartmentService)) as IDepartmentService;
            var userId = User.GetUserId() ?? 0;
            return departmentService != null && userId > 0 &&
                departmentService.HasAnyActiveDepartment(userId, DepartmentCodes.Finance);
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
                    code = OrderStatusLabels.FormatOrderCode(o.Id),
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

        // ==================== Phiếu thu khách hàng (G2.1) ====================

        /// <summary>Danh sách phiếu thu + form tạo phiếu thu.</summary>
        [HttpGet]
        [DepartmentPermission(PermissionConstants.ViewDebt, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult PaymentReceipts(int? customerId = null, int page = 1)
        {
            const int pageSize = 20;
            var receipts = _customerDebtService.ListPaymentReceipts(customerId, page, pageSize, out var totalCount);
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            var currentPage = Math.Min(Math.Max(1, page), totalPages);
            if (currentPage != page)
                receipts = _customerDebtService.ListPaymentReceipts(customerId, currentPage, pageSize, out _);

            var summaries = _customerDebtService.GetReceiptAllocationSummaries(receipts.Select(r => r.Id));

            return View(new PaymentReceiptPageViewModel
            {
                Receipts = receipts.Select(r => new PaymentReceiptRowViewModel
                {
                    Id = r.Id,
                    ReceiptCode = r.ReceiptCode,
                    CustomerId = r.CustomerId,
                    CustomerName = r.CustomerName,
                    TotalAmount = r.TotalAmount,
                    AllocatedAmount = summaries.GetValueOrDefault(r.Id).Total,
                    PaymentMethod = r.PaymentMethod,
                    Reference = r.Reference,
                    Status = r.Status,
                    AllocationCount = summaries.GetValueOrDefault(r.Id).Count,
                    CreatedAt = r.CreatedAt,
                    CreatedBy = r.CreatedBy,
                    VoidedBy = r.VoidedBy,
                    VoidedAt = r.VoidedAt,
                    VoidReason = r.VoidReason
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
                Page = currentPage,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                CanCollect = CanCollectPayment(),
                CanVoid = CanVoidReceipt()
            });
        }

        /// <summary>Tạo phiếu thu — Finance + CollectPayment, idempotent theo RequestKey.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [DepartmentPermission(PermissionConstants.CollectPayment, DepartmentCodes.Finance)]
        public IActionResult CreatePaymentReceipt([FromBody] PaymentReceiptInputViewModel input)
        {
            int staffId = User.GetUserId() ?? 0;
            var request = new CreatePaymentReceiptRequest
            {
                CustomerId = input.CustomerId,
                TotalAmount = input.TotalAmount,
                PaymentMethod = input.PaymentMethod ?? string.Empty,
                Reference = input.Reference,
                Description = input.Description,
                AllocationMode = input.AllocationMode,
                RequestKey = input.RequestKey,
                Allocations = (input.Allocations ?? new List<ReceiptAllocationInputViewModel>())
                    .Select(a => new ReceiptAllocationInput { DebtId = a.DebtId, Amount = a.Amount })
                    .ToList()
            };

            var (success, message, receipt) = _customerDebtService.CreatePaymentReceipt(request, staffId);

            var wantsJson = string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase)
                || Request.Headers["Accept"].ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);
            if (wantsJson)
                return Json(new { success, message, receiptId = receipt?.Id, receiptCode = receipt?.ReceiptCode });

            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(PaymentReceipts), new { customerId = input.CustomerId });
        }

        /// <summary>Các khoản nợ đang mở của khách — phục vụ form phân bổ thủ công.</summary>
        [HttpGet]
        [DepartmentPermission(PermissionConstants.ViewDebt, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult CustomerOpenDebts(int customerId)
        {
            var debts = _customerDebtService.ListOpenDebtsForCustomer(customerId)
                .Select(d => new
                {
                    debtId = d.Id,
                    orderCode = d.OrderCode ?? (d.OrderId is int debtOrderId ? OrderStatusLabels.FormatOrderCode(debtOrderId) : "TH"),
                    remaining = d.RemainingAmount,
                    dueDate = d.DueDate.ToString("dd/MM/yyyy")
                })
                .ToList();
            return Json(debts);
        }

        /// <summary>Chi tiết phiếu thu: thông tin phiếu + từng allocation vào khoản nợ.</summary>
        [HttpGet]
        [DepartmentPermission(PermissionConstants.ViewDebt, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult ReceiptDetails(int receiptId)
        {
            var receipt = _customerDebtService.GetPaymentReceipt(receiptId);
            if (receipt == null)
                return NotFound();

            var debtIds = receipt.Allocations.Select(a => a.CustomerDebtId).Distinct().ToList();
            var debts = _customerDebtService.GetDebtsByIds(debtIds)
                .ToDictionary(d => d.Id);

            return Json(new
            {
                receipt.ReceiptCode,
                receipt.CustomerName,
                receipt.TotalAmount,
                receipt.PaymentMethod,
                receipt.Reference,
                receipt.Description,
                receipt.Status,
                receipt.CreatedAt,
                receipt.VoidedAt,
                receipt.VoidReason,
                allocations = receipt.Allocations
                    .OrderBy(a => a.Id)
                    .Select(a =>
                    {
                        var debt = debts.GetValueOrDefault(a.CustomerDebtId);
                        return new
                        {
                            a.Id,
                            a.Amount,
                            a.Status,
                            a.AllocationKey,
                            orderCode = debt?.OrderCode ?? (debt?.OrderId is int debtOrderId ? OrderStatusLabels.FormatOrderCode(debtOrderId) : "—"),
                            debtRemaining = debt?.RemainingAmount ?? 0m
                        };
                    })
            });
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
                orderCode = "#" + OrderStatusLabels.FormatOrderCode(order.OrderId),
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
                staffId,
                input.RequestKey);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(CustomerDebts));
        }

        /// <summary>
        /// Thu tiền một khoản nợ — canonical flow G2: tạo CustomerPaymentReceipt
        /// (manual allocation) thay vì ghi ledger trực tiếp. Finance + CollectPayment.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [DepartmentPermission(PermissionConstants.CollectPayment, DepartmentCodes.Finance)]
        public IActionResult ProcessPayment(int debtId, decimal paymentAmount, string? paymentReference,
            string? paymentMethod, string? requestKey)
        {
            int staffId = User.GetUserId() ?? 0;
            var debt = _customerDebtService.GetDebtsByIds(new[] { debtId }).FirstOrDefault();
            if (debt == null)
            {
                var wantsJsonEarly = IsAjaxRequest();
                if (wantsJsonEarly)
                    return Json(new { success = false, message = "Công nợ không tồn tại" });
                TempData["ErrorMessage"] = "Công nợ không tồn tại";
                return RedirectToAction(nameof(CustomerDebts));
            }

            // RequestKey do client sinh mỗi lần mở modal; thiếu thì suy ra từ
            // paymentReference (duy nhất mỗi lần render) để vẫn idempotent.
            var key = !string.IsNullOrWhiteSpace(requestKey) ? requestKey.Trim()
                : !string.IsNullOrWhiteSpace(paymentReference) ? $"WH-{paymentReference.Trim()}"
                : $"WH-{debtId}-{Guid.NewGuid():N}";

            var (success, message, _) = _customerDebtService.CreatePaymentReceipt(
                new CreatePaymentReceiptRequest
                {
                    CustomerId = debt.CustomerId,
                    TotalAmount = paymentAmount,
                    PaymentMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Cash" : paymentMethod.Trim(),
                    Reference = paymentReference,
                    Description = $"Thu công nợ #{debtId}",
                    AllocationMode = CreatePaymentReceiptRequest.ModeManual,
                    RequestKey = key,
                    Allocations = new List<ReceiptAllocationInput>
                    {
                        new() { DebtId = debtId, Amount = paymentAmount }
                    }
                }, staffId);

            if (IsAjaxRequest())
                return Json(new { success, message });

            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(CustomerDebts));
        }

        /// <summary>ManageDebt + Finance/Management — quyền hủy phiếu thu (đảo bút toán tài chính).</summary>
        private bool CanVoidReceipt()
        {
            var permissionService = HttpContext.RequestServices
                .GetService(typeof(IPermissionService)) as IPermissionService;
            var hasPermission = permissionService != null
                ? User.HasEffectivePermission(permissionService, PermissionConstants.ManageDebt)
                : User.HasAnyPermission(PermissionConstants.ManageDebt);
            if (!hasPermission)
                return false;

            var departmentService = HttpContext.RequestServices
                .GetService(typeof(IDepartmentService)) as IDepartmentService;
            var userId = User.GetUserId() ?? 0;
            return departmentService != null && userId > 0 &&
                departmentService.HasAnyActiveDepartment(userId, DepartmentCodes.Finance, DepartmentCodes.Management);
        }

        private bool IsAjaxRequest() =>
            string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase)
            || Request.Headers["Accept"].ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);

        // ==================== Tín dụng khách hàng (G2.2) ====================

        /// <summary>Số dư tín dụng + ledger đối chiếu của một khách.</summary>
        [HttpGet]
        [DepartmentPermission(PermissionConstants.ViewDebt, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult CustomerCreditInfo(int customerId)
        {
            var info = _customerDebtService.GetCustomerCreditInfo(customerId);
            return Json(new
            {
                info.HasAccount,
                info.Balance,
                info.LedgerBalance,
                info.IsConsistent
            });
        }

        /// <summary>Lịch sử sổ tín dụng của khách (phân trang).</summary>
        [HttpGet]
        [DepartmentPermission(PermissionConstants.ViewDebt, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult CustomerCreditHistory(int customerId, int page = 1)
        {
            var items = _customerDebtService.ListCustomerCreditTransactions(customerId, page, 50, out var totalCount);
            return Json(new
            {
                totalCount,
                items = items.Select(t => new
                {
                    t.Id,
                    t.TransactionType,
                    t.Amount,
                    t.BalanceAfter,
                    t.Reference,
                    t.Description,
                    t.CustomerDebtId,
                    TransactionDate = t.TransactionDate.ToString("dd/MM/yyyy HH:mm")
                })
            });
        }

        /// <summary>Dùng tín dụng thanh toán công nợ — Finance + CollectPayment, idempotent theo RequestKey.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [DepartmentPermission(PermissionConstants.CollectPayment, DepartmentCodes.Finance)]
        public IActionResult ApplyCustomerCredit([FromBody] CreditApplyInputViewModel input)
        {
            int staffId = User.GetUserId() ?? 0;
            var request = new ApplyCustomerCreditRequest
            {
                CustomerId = input.CustomerId,
                Amount = input.Amount,
                AllocationMode = input.AllocationMode,
                RequestKey = input.RequestKey,
                Allocations = (input.Allocations ?? new List<ReceiptAllocationInputViewModel>())
                    .Select(a => new ReceiptAllocationInput { DebtId = a.DebtId, Amount = a.Amount })
                    .ToList()
            };

            var (success, message, applied, count) = _customerDebtService.ApplyCustomerCredit(request, staffId);
            return Json(new { success, message, appliedAmount = applied, appliedCount = count });
        }

        /// <summary>Hủy phiếu thu + đảo bút toán — ManageDebt + Finance/Management, idempotent theo RequestKey.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [DepartmentPermission(PermissionConstants.ManageDebt, DepartmentCodes.Finance, DepartmentCodes.Management)]
        public IActionResult VoidPaymentReceipt([FromBody] VoidReceiptInputViewModel? input)
        {
            if (input == null)
                return Json(new { success = false, message = "Dữ liệu không hợp lệ" });
            int staffId = User.GetUserId() ?? 0;
            var (success, message) = _customerDebtService.VoidPaymentReceipt(
                new VoidPaymentReceiptRequest
                {
                    ReceiptId = input.ReceiptId,
                    Reason = input.Reason ?? string.Empty,
                    RequestKey = input.RequestKey
                },
                staffId);
            return Json(new { success, message });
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
