using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Staff;
using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.Common.Helpers;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;
using SV22T1080045.Shop.Models;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class StaffService : IStaffService
    {
        private readonly IStaffDAL _staffDAL;
        private readonly ICustomerDebtService _customerDebtService;
        private readonly IOrderService _orderService;
        private readonly IInventoryService _inventoryService;
        private readonly IProductService _productService;
        private readonly ShopDbContext _context;
        private readonly ILogger<StaffService> _logger;

        public StaffService(IStaffDAL staffDAL, ICustomerDebtService customerDebtService, IOrderService orderService, IInventoryService inventoryService, IProductService productService, ShopDbContext context, ILogger<StaffService> logger)
        {
            _staffDAL = staffDAL;
            _customerDebtService = customerDebtService;
            _orderService = orderService;
            _inventoryService = inventoryService;
            _productService = productService;
            _context = context;
            _logger = logger;
        }

        public StaffDashboardData GetDashboardData()
        {
            var now = DateTime.Now;
            var orderData = _staffDAL.GetOrderDashboardData(now);
            var lowStockProducts = _staffDAL.GetLowStockProducts(5, out var lowStockCount);
            return new StaffDashboardData
            {
                TodayOrders = _staffDAL.GetTodayOrders(4, status: 1, orderBefore: now.AddHours(-2)),
                RecentOrders = orderData.RecentOrders,
                PendingTooLongOrders = orderData.PendingTooLongOrders,
                FailedDeliveryOrders = orderData.FailedDeliveryOrders,
                LowStockProducts = lowStockProducts,
                Customers = _staffDAL.GetRecentCustomers(20),
                NewOrdersToday = orderData.NewOrdersToday,
                ProcessingOrders = orderData.ProcessingOrders,
                OrdersToDeliver = orderData.OrdersToDeliver,
                LowStockCount = lowStockCount
            };
        }

        public List<StaffOrderData> GetTodayOrders(int take, string? keyword = null, int? status = null, DateTime? orderBefore = null)
            => _staffDAL.GetTodayOrders(Math.Clamp(take, 1, 500), keyword?.Trim(), status, orderBefore);

        public StaffProductPageData QueryProducts(string? keyword, int page, int pageSize)
        {
            pageSize = Math.Clamp(pageSize, 1, 100);
            return _staffDAL.QueryProducts(keyword?.Trim(), Math.Max(1, page), pageSize);
        }

        public List<StaffCustomerData> GetRecentCustomers(int take) => _staffDAL.GetRecentCustomers(take);

        public StaffOperationResult UpdateOrderStatusWithInventoryCheck(int orderId, int status, int? staffId = null)
            => UpdateStatusCore(orderId, status, staffId, ignoreOrderDate: false, auditAction: null, auditReason: null);

        /// <summary>
        /// Workflow đơn legacy (PR-4): chuyển trạng thái cho đơn MỌI ngày,
        /// vẫn forward-only + trừ kho idempotent, và ghi OrderActionLog trong
        /// cùng transaction với thay đổi trạng thái.
        /// </summary>
        public StaffOperationResult UpdateLegacyOrderStatus(int orderId, int status, int? staffId, string reason)
            => UpdateStatusCore(orderId, status, staffId, ignoreOrderDate: true, auditAction: LegacyOrderAuditActions.StatusChange, auditReason: reason);

        private StaffOperationResult UpdateStatusCore(int orderId, int status, int? staffId, bool ignoreOrderDate, string? auditAction, string? auditReason)
        {
            if (status is < OrderStatuses.Pending or > OrderStatuses.Completed)
            {
                return new StaffOperationResult
                {
                    Message = "Nhân viên chỉ được cập nhật trạng thái từ chờ xử lý đến hoàn thành."
                };
            }

            // Lấy order để kiểm tra PaymentMethod
            var order = _orderService.GetOrder(orderId);
            if (order == null || order.IsDeleted || order.Status == OrderStatuses.Cancelled)
            {
                return new StaffOperationResult { Message = "Đơn hàng không tồn tại hoặc đã bị hủy." };
            }

            // Chỉ cho chuyển tiếp, không cho lùi/giữ nguyên trạng thái
            if (status <= order.Status)
            {
                return new StaffOperationResult
                {
                    Message = $"Không thể chuyển {FormatOrderCode(orderId)} sang trạng thái {StatusText(status)}: đơn hàng đang ở trạng thái {StatusText(order.Status)}."
                };
            }

            // Trừ kho khi rời trạng thái "Chờ xử lý" (1) — NHƯNG chỉ với đơn cũ
            // chưa trừ (tạo trước khi có mô hình trừ-khi-đặt). Đơn mới đã trừ
            // trong InitOrder nên HasDeduction = true → bỏ qua, tránh trừ 2 lần.
            var inventoryChecks = new List<InventoryCheckResult>();
            var needsDeduction = order.Status == OrderStatuses.Pending && status > OrderStatuses.Pending && !_inventoryService.HasDeduction(orderId);
            if (needsDeduction)
            {
                var (isValid, checks) = _inventoryService.CheckInventory(orderId);
                inventoryChecks = checks;

                if (!isValid)
                {
                    var insufficientProducts = checks.Where(c => !c.IsSufficient).ToList();
                    var message = $"Không thể xác nhận đơn {FormatOrderCode(orderId)}: ";
                    message += string.Join(", ", insufficientProducts.Select(c => $"{c.ProductName} (còn {c.AvailableQuantity}, cần {c.RequestedQuantity})"));
                    return new StaffOperationResult
                    {
                        Success = false,
                        Message = message,
                        InventoryChecks = inventoryChecks
                    };
                }
            }

            // Update status + trừ kho trong CÙNG một transaction để tránh trạng thái đã đổi mà kho chưa trừ
            string resultMessage;
            using var transaction = _context.Database.BeginTransaction();
            try
            {
                // Đơn COD chỉ được hoàn thành khi không còn phiếu thu Pending —
                // khóa row Orders (UPDLOCK,HOLDLOCK) để serialize với CreateReceipt/
                // VerifyReceipt/CompleteCODOrder, tránh phiếu Pending mồ côi (F1).
                if (status == OrderStatuses.Completed && order.PaymentMethod == OrderPaymentMethods.Cod)
                {
                    _context.Orders
                        .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", orderId)
                        .AsNoTracking()
                        .FirstOrDefault();

                    var pendingReceiptCount = _context.CODReceipts
                        .Count(r => r.OrderId == orderId && r.Status == CODReceiptStatuses.Pending);
                    if (pendingReceiptCount > 0)
                    {
                        transaction.Rollback();
                        return new StaffOperationResult
                        {
                            Success = false,
                            Message = $"Không thể hoàn thành {FormatOrderCode(orderId)}: còn {pendingReceiptCount} phiếu thu COD đang chờ xử lý. Vui lòng xác minh hoặc từ chối phiếu thu trước."
                        };
                    }
                }

                // Update status bằng StaffDAL (atomic forward-only trong SQL)
                if (!_staffDAL.UpdateOrderStatus(orderId, status, ignoreOrderDate))
                {
                    transaction.Rollback();
                    return new StaffOperationResult
                    {
                        Message = ignoreOrderDate
                            ? "Không cập nhật được đơn: đơn không tồn tại hoặc trạng thái mới không hợp lệ (chỉ được chuyển tiếp, không quay lại bước trước)."
                            : "Không cập nhật được đơn: không tìm thấy đơn hôm nay, hoặc trạng thái mới không hợp lệ (chỉ được chuyển tiếp, không quay lại bước trước)."
                    };
                }

                resultMessage = $"Đã cập nhật {FormatOrderCode(orderId)} sang trạng thái {StatusText(status)}.";

                // Đơn chuyển Hoàn thành = xác nhận giao hàng + xuất hóa đơn:
                // ghi DeliveredAt/InvoicedAt đúng một lần, cùng transaction với đổi status.
                // Doanh thu neo theo InvoicedAt — bắt buộc có giá trị, không cho hoàn thành
                // khi chưa xuất hóa đơn (guard bên dưới rollback nếu vẫn NULL).
                if (status == OrderStatuses.Completed)
                {
                    var completedAt = BusinessTime.Now;
                    _context.Orders
                        .Where(o => o.Id == orderId && (o.DeliveredAt == null || o.InvoicedAt == null))
                        .ExecuteUpdate(s => s
                            .SetProperty(o => o.DeliveredAt, o => o.DeliveredAt ?? completedAt)
                            .SetProperty(o => o.InvoicedAt, o => o.InvoicedAt ?? completedAt)
                            .SetProperty(o => o.DeliveredBy, staffId)
                            .SetProperty(o => o.DeliveredAtIsEstimated, false));

                    var invoicedAt = _context.Orders
                        .Where(o => o.Id == orderId)
                        .Select(o => o.InvoicedAt)
                        .FirstOrDefault();
                    if (invoicedAt == null)
                    {
                        transaction.Rollback();
                        return new StaffOperationResult
                        {
                            Success = false,
                            Message = $"Không thể hoàn thành {FormatOrderCode(orderId)}: đơn chưa có ngày xuất hóa đơn (InvoicedAt)."
                        };
                    }
                }

                // Audit cho workflow legacy — ghi trong CÙNG transaction với đổi status
                if (auditAction != null)
                {
                    _context.OrderActionLogs.Add(new OrderActionLog
                    {
                        OrderId = orderId,
                        Action = auditAction,
                        PreviousStatus = order.Status,
                        NewStatus = status,
                        OperatorId = staffId,
                        Reason = auditReason,
                        Details = BuildAuditDetails(order, needsDeduction),
                        CreatedTime = DateTime.Now
                    });
                }

                // Trừ kho khi rời trạng thái chờ xử lý (1 -> >1), idempotent theo order
                if (needsDeduction)
                {
                    var (deductSuccess, deductMessage) = _inventoryService.DeductInventory(orderId, staffId);
                    if (!deductSuccess)
                    {
                        transaction.Rollback();
                        return new StaffOperationResult
                        {
                            Success = false,
                            Message = $"Không thể trừ kho, trạng thái đơn giữ nguyên: {deductMessage}"
                        };
                    }
                    resultMessage += " Đã trừ kho thành công.";
                }

                transaction.Commit();
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return new StaffOperationResult
                {
                    Success = false,
                    Message = $"Không cập nhật được đơn hàng: {ex.Message}"
                };
            }

            // Đơn chuyển sang Hoàn thành → tính lại SoldCount từ OrderDetails
            // (best-effort sau commit: lỗi thống kê không được chặn đơn hàng).
            if (status == OrderStatuses.Completed)
            {
                try
                {
                    foreach (var productId in _orderService.GetOrderDetails(orderId).Select(d => d.ProductId).Distinct())
                        _productService.RecalculateSoldCount(productId);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Không tính lại được SoldCount cho đơn {OrderId}", orderId);
                }
            }

            // Nếu hoàn tất đơn COD, gọi CustomerDebtService.CompleteCODOrder (transaction riêng)
            if (status == OrderStatuses.Completed && order.PaymentMethod == OrderPaymentMethods.Cod)
            {
                var (debtSuccess, debtMessage, debt) = _customerDebtService.CompleteCODOrder(orderId, staffId);
                resultMessage += $" {debtMessage}";
            }

            return new StaffOperationResult
            {
                Success = true,
                Message = resultMessage,
                InventoryChecks = inventoryChecks
            };
        }

        public StaffOperationResult CancelOrder(int orderId, int? staffId = null)
            => CancelOrderCore(orderId, staffId, auditAction: null, auditReason: null);

        /// <summary>Hủy đơn legacy (mọi ngày) + ghi audit — dùng chung core với CancelOrder.</summary>
        public StaffOperationResult CancelLegacyOrder(int orderId, int? staffId, string reason)
            => CancelOrderCore(orderId, staffId, auditAction: LegacyOrderAuditActions.Cancel, auditReason: reason);

        private StaffOperationResult CancelOrderCore(int orderId, int? staffId, string? auditAction, string? auditReason)
        {
            var order = _orderService.GetOrder(orderId);
            if (order == null || order.IsDeleted)
                return new StaffOperationResult { Message = "Không tìm thấy đơn hàng." };

            if (order.Status == OrderStatuses.Cancelled)
                return new StaffOperationResult { Message = "Đơn hàng đã hủy trước đó." };
            if (order.Status == OrderStatuses.Completed)
                return new StaffOperationResult { Message = "Không thể hủy đơn đã hoàn thành." };
            if (order.Status is < OrderStatuses.Pending or > OrderStatuses.Delivering)
                return new StaffOperationResult { Message = "Trạng thái đơn không hợp lệ để hủy." };

            if (order.PaymentStatus == OrderPaymentStatuses.Paid)
                return new StaffOperationResult
                {
                    Message = "Đơn đã thanh toán — không thể hủy. Vui lòng liên hệ quản lý để xử lý hoàn tiền."
                };

            var debt = _customerDebtService.GetDebtByOrderId(orderId);
            if (debt != null && debt.RemainingAmount > 0)
                return new StaffOperationResult
                {
                    Message = "Đơn đã phát sinh công nợ còn dư — không thể hủy. Vui lòng tất toán công nợ trước."
                };

            // Hoàn kho khi đơn ĐÃ trừ kho (đơn mới trừ lúc đặt kể cả status 1;
            // đơn cũ chỉ trừ khi rời status 1). ReturnInventory idempotent theo
            // ORDER-{id}-RETURN nên không hoàn 2 lần.
            var needsReturn = _inventoryService.HasDeduction(orderId);

            using var transaction = _context.Database.BeginTransaction();
            try
            {
                var rows = _context.Orders
                    .Where(o => o.Id == orderId && o.Status >= OrderStatuses.Pending && o.Status <= OrderStatuses.Delivering)
                    .ExecuteUpdate(s => s.SetProperty(o => o.Status, OrderStatuses.Cancelled));
                if (rows == 0)
                {
                    transaction.Rollback();
                    return new StaffOperationResult
                    {
                        Message = "Không hủy được đơn: đơn vừa được xử lý bởi người khác. Vui lòng tải lại trang."
                    };
                }

                if (auditAction != null)
                {
                    _context.OrderActionLogs.Add(new OrderActionLog
                    {
                        OrderId = orderId,
                        Action = auditAction,
                        PreviousStatus = order.Status,
                        NewStatus = OrderStatuses.Cancelled,
                        OperatorId = staffId,
                        Reason = auditReason,
                        Details = BuildAuditDetails(order, needsReturn),
                        CreatedTime = DateTime.Now
                    });
                }

                if (needsReturn)
                {
                    var (returnOk, returnMessage) = _inventoryService.ReturnInventory(orderId, staffId);
                    if (!returnOk)
                    {
                        transaction.Rollback();
                        return new StaffOperationResult
                        {
                            Success = false,
                            Message = $"Không thể hoàn kho, trạng thái đơn giữ nguyên: {returnMessage}"
                        };
                    }
                }

                transaction.Commit();
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return new StaffOperationResult
                {
                    Success = false,
                    Message = $"Không hủy được đơn hàng: {ex.Message}"
                };
            }

            return new StaffOperationResult
            {
                Success = true,
                Message = $"Đã hủy {FormatOrderCode(orderId)}" +
                    (needsReturn ? " và hoàn kho thành công." : ".")
            };
        }

        public StaffOperationResult ProcessOrderPayment(int orderId, decimal paymentAmount, int? staffId, string reference)
        {
            if (paymentAmount <= 0)
                return new StaffOperationResult { Message = "Số tiền thu phải lớn hơn 0." };

            var debt = _customerDebtService.GetDebtByOrderId(orderId);
            if (debt == null)
                return new StaffOperationResult { Message = "Đơn hàng chưa có khoản phải thu; hãy xác nhận giao hàng thành công trước." };

            // Canonical flow: mọi khoản thu đi qua CustomerPaymentReceipt.
            // paymentReference do view sinh một lần mỗi lần render form — dùng
            // luôn làm RequestKey để retry/double-submit cùng form được idempotent.
            var requestKey = $"STAFF-{reference?.Trim()}";
            var (success, _, _) = _customerDebtService.CreatePaymentReceipt(
                new CreatePaymentReceiptRequest
                {
                    CustomerId = debt.CustomerId,
                    TotalAmount = paymentAmount,
                    PaymentMethod = "Cash",
                    Reference = reference?.Trim(),
                    Description = $"Thu tiền đơn {debt.OrderCode ?? OrderStatusLabels.FormatOrderCode(orderId)}",
                    AllocationMode = CreatePaymentReceiptRequest.ModeManual,
                    RequestKey = requestKey,
                    Allocations = new List<ReceiptAllocationInput>
                    {
                        new() { DebtId = debt.Id, Amount = paymentAmount }
                    }
                },
                staffId ?? 0);
            return new StaffOperationResult
            {
                Success = success,
                Message = success
                    ? $"Đã ghi nhận khoản thu cho đơn {FormatOrderCode(orderId)}."
                    : "Không ghi nhận được khoản thu. Hãy kiểm tra số dư còn nợ và thử lại."
            };
        }

        public bool VerifyQrPayment(int orderId, decimal receivedAmount, string? paymentReference)
        {
            var order = _orderService.GetOrder(orderId);
            var reference = paymentReference?.Trim();
            var validReference = !string.IsNullOrWhiteSpace(reference) &&
                reference.Length <= 100 &&
                ReferenceMatchesOrder(reference, orderId);
            // Chỉ xác nhận khi số tiền thực nhận khớp đúng số phải thu — nút này mang nghĩa "đã nhận đủ tiền".
            var amountMatches = order != null && receivedAmount == order.FinalAmount;
            return order != null && !order.IsDeleted && order.Status != OrderStatuses.Cancelled &&
                order.PaymentMethod == OrderPaymentMethods.QrTransfer &&
                order.PaymentStatus == OrderPaymentStatuses.PendingVerification &&
                validReference && amountMatches &&
                _orderService.MarkPaymentResult(orderId, OrderPaymentStatuses.Paid, reference!, "STAFF-VERIFIED", "0", DateTime.Now, receivedAmount);
        }

        // Nội dung CK phải chứa mã đơn TH{orderId:D6} như QR đã nhúng (addInfo).
        // Cho phép text kèm theo (sao kê NH thường có thêm ghi chú) nhưng ký tự
        // ngay sau mã không được là chữ số — tránh "TH000341" khớp nhầm "TH0003412".
        private static bool ReferenceMatchesOrder(string reference, int orderId)
        {
            var code = OrderStatusLabels.FormatOrderCode(orderId);
            var index = reference.IndexOf(code, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
                return false;
            var end = index + code.Length;
            return end >= reference.Length || !char.IsDigit(reference[end]);
        }

        /// <summary>Snapshot thông tin đối soát gắn vào audit log (không chứa PII thừa).</summary>
        private string BuildAuditDetails(Order order, bool inventoryEvent)
        {
            var deducted = _inventoryService.HasDeduction(order.Id);
            var debt = _customerDebtService.GetDebtByOrderId(order.Id);
            return $"PaymentMethod={order.PaymentMethod};PaymentStatus={order.PaymentStatus};" +
                   $"Deducted={deducted};InventoryEvent={inventoryEvent};" +
                   $"Debt={(debt == null ? "none" : $"{debt.RemainingAmount}")}";
        }

        private static string FormatOrderCode(int orderId) => "#" + OrderStatusLabels.FormatOrderCode(orderId);

        private static string StatusText(int status) => OrderStatusLabels.GetStatusText(status);
    }
}
