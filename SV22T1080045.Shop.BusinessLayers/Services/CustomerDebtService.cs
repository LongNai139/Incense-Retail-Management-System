using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.Models;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class CustomerDebtService : ICustomerDebtService
    {
        private static readonly CultureInfo VndCulture = CultureInfo.GetCultureInfo("vi-VN");

        private readonly IDebtExceptionDAL _debtExceptionDAL;
        private readonly ShopDbContext _context;
        private readonly ILogger<CustomerDebtService> _logger;

        public CustomerDebtService(
            IDebtExceptionDAL debtExceptionDAL,
            ShopDbContext context,
            ILogger<CustomerDebtService> logger)
        {
            _debtExceptionDAL = debtExceptionDAL;
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Rollback transaction do service SỞ HỮU + detach toàn bộ tracked
        /// entities (G2.4 hardening). Database rollback KHÔNG tự khôi phục
        /// EF Change Tracker — entity đã SaveChanges giữa chừng vẫn ở trạng
        /// thái Modified/Added. Sau Clear(), context sạch: caller được phép
        /// tái sử dụng cho thao tác tiếp theo mà không ghi nhầm giá trị cũ.
        /// CHỈ gọi khi ownsTransaction = true; với ambient transaction của
        /// caller, service không rollback và không clear — owner của ambient
        /// transaction phải tự rollback khi operation trả về thất bại.
        /// </summary>
        private void RollbackOwned(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction)
        {
            transaction.Rollback();
            _context.ChangeTracker.Clear();
        }

        public (bool Success, string Message, CustomerDebt? Debt) CompleteCODOrder(
            int orderId,
            int? staffId = null,
            string? idempotencyKey = null)
        {
            using var transaction = _context.Database.BeginTransaction();

            try
            {
                // Lock order bằng UPDLOCK,HOLDLOCK
                var order = _context.Orders
                    .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", orderId)
                    .AsNoTracking()
                    .FirstOrDefault();

                if (order == null)
                    return (false, "Đơn hàng không tồn tại", null);

                if (order.PaymentMethod != OrderPaymentMethods.Cod)
                    return (false, "Đơn hàng không phải COD", null);

                if (order.Status != OrderStatuses.Completed)
                    return (false, "Đơn hàng chưa hoàn thành", null);

                // Guest COD: không tự tạo Customer/debt — ghi exception để
                // nhân viên xử lý thủ công (idempotent theo AddDebtException).
                if (order.CustomerId <= 0)
                {
                    AddDebtException(orderId, DebtExceptionTypes.PaymentDataInvalid,
                        $"Đơn COD khách vãng lai (CustomerId=0) đã hoàn thành nhưng không gắn khách hàng — cần thu tiền thủ công. Người nhận: {order.ShippingName} {order.ShippingPhone}",
                        order.TotalAmount, order.DiscountAmount, order.FinalAmount,
                        order.VoucherId, order.VoucherCode);
                    _context.SaveChanges();
                    transaction.Commit();
                    return (false, "Đơn COD khách vãng lai không gắn khách hàng. Đã ghi ngoại lệ để đối soát.", null);
                }

                // PaymentStatus=Paid chỉ là trạng thái — bằng chứng tiền là CODReceipts
                // đã Verified. Không có phiếu đủ FinalAmount → ngoại lệ đối soát,
                // không âm thầm bỏ qua (UAT L2).
                if (order.PaymentStatus == OrderPaymentStatuses.Paid && order.FinalAmount > 0)
                {
                    var verifiedPaidForStatus = _context.CODReceipts
                        .Where(r => r.OrderId == orderId && r.Status == CODReceiptStatuses.Verified)
                        .Sum(r => (decimal?)r.Amount) ?? 0m;
                    if (verifiedPaidForStatus >= order.FinalAmount)
                    {
                        transaction.Commit();
                        return (true, "Đơn hàng đã thanh toán đủ qua phiếu thu COD đã xác minh. Không tạo công nợ.", null);
                    }

                    AddDebtException(orderId, DebtExceptionTypes.ReconciliationMismatch,
                        $"Đơn COD trạng thái đã thanh toán nhưng thiếu phiếu thu COD đã xác minh (verified={verifiedPaidForStatus}, FinalAmount={order.FinalAmount})",
                        order.TotalAmount, order.DiscountAmount, order.FinalAmount,
                        order.VoucherId, order.VoucherCode);
                    _context.SaveChanges();
                    transaction.Commit();
                    return (false, "Trạng thái đã thanh toán không khớp phiếu thu COD. Đã ghi ngoại lệ đối soát.", null);
                }

                // Failed / PendingVerification: không tạo debt, chờ xác minh
                if (order.PaymentStatus == OrderPaymentStatuses.Failed ||
                    order.PaymentStatus == OrderPaymentStatuses.PendingVerification)
                    return (false, "Đơn hàng đã thanh toán hoặc đang chờ xác minh", null);

                // Kiểm tra nếu CustomerDebt đã tồn tại (đọc trong cùng transaction)
                if (_context.CustomerDebts.Any(d => d.OrderId == orderId && !d.IsDeleted))
                    return (false, "Công nợ cho đơn hàng này đã tồn tại", null);

                // Phòng thủ (F1): đơn completed mà còn phiếu thu Pending — trạng thái
                // không nhất quán (legacy/race) → không tạo debt âm thầm, ghi ngoại lệ.
                var pendingReceiptCount = _context.CODReceipts
                    .Count(r => r.OrderId == orderId && r.Status == CODReceiptStatuses.Pending);
                if (pendingReceiptCount > 0)
                {
                    AddDebtException(orderId, DebtExceptionTypes.ReconciliationMismatch,
                        $"Đơn COD đã hoàn thành nhưng còn {pendingReceiptCount} phiếu thu Pending chưa xử lý — cần đối soát thủ công",
                        order.TotalAmount, order.DiscountAmount, order.FinalAmount,
                        order.VoucherId, order.VoucherCode);
                    _context.SaveChanges();
                    transaction.Commit();
                    return (false, "Đơn hàng còn phiếu thu COD đang chờ xử lý. Đã ghi ngoại lệ đối soát.", null);
                }

                // Kiểm tra FinalAmount
                if (order.FinalAmount < 0)
                {
                    AddDebtException(orderId, DebtExceptionTypes.FinalAmountNegative,
                        $"FinalAmount âm ({order.FinalAmount}) khi hoàn tất đơn COD",
                        order.TotalAmount, order.DiscountAmount, order.FinalAmount,
                        order.VoucherId, order.VoucherCode);
                    _context.SaveChanges();
                    transaction.Commit();
                    return (false, $"FinalAmount âm ({order.FinalAmount}). Đã ghi ngoại lệ.", null);
                }

                if (order.FinalAmount == 0)
                {
                    AddDebtException(orderId, DebtExceptionTypes.FinalAmountZero,
                        "FinalAmount bằng 0 khi hoàn tất đơn COD",
                        order.TotalAmount, order.DiscountAmount, order.FinalAmount,
                        order.VoucherId, order.VoucherCode);
                    _context.SaveChanges();
                    transaction.Commit();
                    return (false, "FinalAmount bằng 0. Đã ghi ngoại lệ.", null);
                }

                // Tính VerifiedPaidAmount từ CODReceipts (đọc trong cùng transaction)
                var verifiedPaidAmount = _context.CODReceipts
                    .Where(r => r.OrderId == orderId && r.Status == CODReceiptStatuses.Verified)
                    .Sum(r => (decimal?)r.Amount) ?? 0m;

                // Kiểm tra không vượt quá FinalAmount
                if (verifiedPaidAmount > order.FinalAmount)
                {
                    AddDebtException(orderId, DebtExceptionTypes.ReconciliationMismatch,
                        $"VerifiedPaidAmount ({verifiedPaidAmount}) vượt FinalAmount ({order.FinalAmount})",
                        order.TotalAmount, order.DiscountAmount, order.FinalAmount,
                        order.VoucherId, order.VoucherCode);
                    _context.SaveChanges();
                    transaction.Commit();
                    return (false, "Tổng tiền xác minh vượt FinalAmount. Đã ghi ngoại lệ.", null);
                }

                // Tính RemainingDebt
                var remainingDebt = order.FinalAmount - verifiedPaidAmount;

                // Nếu remainingDebt = 0, không tạo debt; phiếu COD đã verify là nguồn thu
                if (remainingDebt == 0)
                {
                    MarkCodOrderPaid(orderId);
                    transaction.Commit();
                    return (true, "Đơn hàng đã thanh toán đủ. Không tạo công nợ.", null);
                }

                // Tạo CustomerDebt
                var debt = new CustomerDebt
                {
                    CustomerId = order.CustomerId,
                    OrderId = orderId,
                    OrderCode = OrderStatusLabels.FormatOrderCode(orderId),
                    OrderAmount = order.FinalAmount,
                    DebtAmount = remainingDebt,
                    PaidAmount = 0,
                    PaymentReference = $"COD-{orderId}",
                    DueDate = DateTime.Today.AddDays(30),
                    PaidDate = null,
                    Status = CustomerDebtStatuses.Pending,
                    Notes = "Tự động tạo từ đơn hàng COD",
                    CreatedTime = DateTime.Now,
                    UpdatedTime = null,
                    IsDeleted = false
                };

                _context.CustomerDebts.Add(debt);
                _context.SaveChanges();

                // Tạo opening DEBIT transaction
                _context.CustomerDebtTransactions.Add(new CustomerDebtTransaction
                {
                    CustomerDebtId = debt.Id,
                    OrderId = orderId,
                    TransactionType = CustomerDebtTransactionTypes.Debit,
                    Amount = remainingDebt,
                    BalanceAfter = remainingDebt,
                    Reference = $"ORDER-{orderId}",
                    Description = "Phát sinh từ đơn hàng COD",
                    TransactionDate = DateTime.Now,
                    CreatedTime = DateTime.Now,
                    CreatedBy = staffId,
                    IsDeleted = false
                });
                _context.SaveChanges();

                transaction.Commit();
                return (true, "Tạo công nợ thành công", debt);
            }
            catch (DbUpdateException)
            {
                RollbackOwned(transaction);
                return (false, "Công nợ cho đơn hàng này đã tồn tại hoặc dữ liệu bị trùng", null);
            }
            catch (Exception ex)
            {
                RollbackOwned(transaction);
                return (false, $"Lỗi: {ex.Message}", null);
            }
        }

        public (bool Success, string Message, CustomerDebt? Debt) CreateManualDebt(
            int customerId,
            decimal debtAmount,
            DateTime dueDate,
            string? orderCode = null,
            string? notes = null,
            int? staffId = null,
            string? requestKey = null)
        {
            if (customerId <= 0 || debtAmount <= 0)
                return (false, "Dữ liệu không hợp lệ", null);

            // DueDate bắt buộc và không được trong quá khứ (khớp min của form)
            if (dueDate == default || dueDate.Date < DateTime.Today)
                return (false, "Hạn thanh toán không hợp lệ.", null);

            var key = requestKey?.Trim();
            if (!string.IsNullOrEmpty(key) && key.Length > 100)
                return (false, "Định danh request không hợp lệ", null);
            var fingerprint = string.IsNullOrEmpty(key)
                ? null
                : ComputeManualDebtFingerprint(customerId, debtAmount, dueDate, orderCode, notes);

            using var transaction = _context.Database.BeginTransaction();

            try
            {
                // Idempotency cấp request: requestKey trùng → trả kết quả cũ,
                // không tạo debt thứ hai (double-submit/retry an toàn).
                if (!string.IsNullOrEmpty(key))
                {
                    var existingRequest = _context.FinancialRequests
                        .FirstOrDefault(r => r.RequestKey == key);
                    if (existingRequest != null)
                    {
                        transaction.Commit();
                        return ReplayManualDebtRequest(existingRequest, fingerprint!);
                    }
                }

                var customer = _context.Customers
                    .Include(c => c.RoleEntity)
                    .FirstOrDefault(c => c.Id == customerId && !c.IsDeleted);
                if (customer == null)
                    return (false, "Khách hàng không tồn tại hoặc đã bị xóa.", null);

                var customerRole = customer.RoleEntity?.Name ?? customer.Role;
                if (!string.Equals(customerRole, CustomerRoles.Customer, StringComparison.OrdinalIgnoreCase))
                    return (false, "Chỉ tạo công nợ cho tài khoản khách hàng.", null);

                int? linkedOrderId = null;
                var normalizedOrderCode = orderCode?.Trim();
                if (!string.IsNullOrWhiteSpace(normalizedOrderCode))
                {
                    var orderCodeMatch = System.Text.RegularExpressions.Regex.Match(
                        normalizedOrderCode, @"^#?TH0*(\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (!orderCodeMatch.Success ||
                        !int.TryParse(orderCodeMatch.Groups[1].Value, out var parsedOrderId))
                    {
                        return (false, "Mã đơn hàng không hợp lệ. Dùng định dạng TH{Id} (ví dụ: TH000123).", null);
                    }

                    var linkedOrder = _context.Orders
                        .Where(o => o.Id == parsedOrderId && !o.IsDeleted)
                        .Select(o => new { o.Id, o.CustomerId })
                        .FirstOrDefault();
                    if (linkedOrder == null)
                        return (false, $"Không tìm thấy đơn hàng {normalizedOrderCode}.", null);
                    if (linkedOrder.CustomerId != customerId)
                        return (false, $"Đơn hàng {normalizedOrderCode} không thuộc khách hàng này.", null);
                    if (_context.CustomerDebts.Any(d => d.OrderId == linkedOrder.Id && !d.IsDeleted))
                        return (false, $"Đơn hàng {normalizedOrderCode} đã có công nợ.", null);

                    linkedOrderId = linkedOrder.Id;
                }

                FinancialRequest? finRequest = null;
                if (!string.IsNullOrEmpty(key))
                {
                    finRequest = new FinancialRequest
                    {
                        RequestKey = key,
                        RequestType = "CreateManualDebt",
                        RequestFingerprint = fingerprint!,
                        Status = "Processing",
                        CustomerId = customerId,
                        CreatedBy = staffId,
                        CreatedAt = DateTime.Now
                    };
                    _context.FinancialRequests.Add(finRequest);
                }

                var debt = new CustomerDebt
                {
                    CustomerId = customerId,
                    OrderId = linkedOrderId,
                    OrderCode = orderCode?.Trim(),
                    OrderAmount = debtAmount,
                    DebtAmount = debtAmount,
                    PaidAmount = 0,
                    PaymentReference = null,
                    DueDate = dueDate,
                    PaidDate = null,
                    Status = CustomerDebtStatuses.Pending,
                    Notes = notes?.Trim(),
                    CreatedTime = DateTime.Now,
                    UpdatedTime = null,
                    IsDeleted = false
                };

                _context.CustomerDebts.Add(debt);
                _context.SaveChanges();

                _context.CustomerDebtTransactions.Add(new CustomerDebtTransaction
                {
                    CustomerDebtId = debt.Id,
                    OrderId = linkedOrderId,
                    TransactionType = CustomerDebtTransactionTypes.Debit,
                    Amount = debtAmount,
                    BalanceAfter = debtAmount,
                    Reference = $"MANUAL-{debt.Id}",
                    Description = "Phát sinh từ công nợ thủ công",
                    TransactionDate = DateTime.Now,
                    CreatedTime = DateTime.Now,
                    CreatedBy = staffId,
                    IsDeleted = false
                });

                if (finRequest != null)
                {
                    finRequest.Status = "Completed";
                    finRequest.ResultEntityId = debt.Id;
                    finRequest.CompletedAt = DateTime.Now;
                }
                _context.SaveChanges();

                transaction.Commit();
                return (true, "Tạo công nợ thủ công thành công", debt);
            }
            catch (DbUpdateException)
            {
                RollbackOwned(transaction);
                // Race cùng requestKey: request kia đã commit → replay kết quả của nó
                if (!string.IsNullOrEmpty(key))
                {
                    var committed = _context.FinancialRequests
                        .AsNoTracking()
                        .FirstOrDefault(r => r.RequestKey == key);
                    if (committed != null)
                        return ReplayManualDebtRequest(committed, fingerprint!);
                }
                return (false, "Dữ liệu bị trùng hoặc xung đột, vui lòng thử lại", null);
            }
            catch (Exception ex)
            {
                RollbackOwned(transaction);
                return (false, $"Lỗi: {ex.Message}", null);
            }
        }

        /// <summary>Trả lại kết quả đã xử lý cho request trùng idempotency key (manual debt).</summary>
        private (bool Success, string Message, CustomerDebt? Debt) ReplayManualDebtRequest(
            FinancialRequest stored, string fingerprint)
        {
            if (!string.Equals(stored.RequestFingerprint, fingerprint, StringComparison.Ordinal))
                return (false, "IdempotencyKey đã được dùng với dữ liệu khác", null);
            if (!string.Equals(stored.RequestType, "CreateManualDebt", StringComparison.Ordinal) ||
                stored.ResultEntityId == null)
                return (false, "Yêu cầu đang được xử lý, vui lòng thử lại sau", null);

            var debt = _context.CustomerDebts
                .AsNoTracking()
                .FirstOrDefault(d => d.Id == stored.ResultEntityId.Value && !d.IsDeleted);
            if (debt == null)
                return (false, "Không tìm thấy kết quả của yêu cầu trước", null);
            return (true, "Công nợ đã được ghi nhận trước đó", debt);
        }

        private static string ComputeManualDebtFingerprint(
            int customerId, decimal debtAmount, DateTime dueDate, string? orderCode, string? notes)
        {
            var sb = new StringBuilder();
            sb.Append(customerId).Append('|')
              .Append(debtAmount.ToString(CultureInfo.InvariantCulture)).Append('|')
              .Append(dueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append('|')
              .Append(orderCode?.Trim()).Append('|')
              .Append(notes?.Trim());
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
        }

        public (bool Success, string Message, CustomerDebt? Debt) CreateManualDebtFromOrder(
            int orderId,
            int? staffId = null)
        {
            if (orderId <= 0)
                return (false, "Dữ liệu không hợp lệ", null);

            using var transaction = _context.Database.BeginTransaction();

            try
            {
                var order = _context.Orders
                    .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", orderId)
                    .AsNoTracking()
                    .FirstOrDefault();

                if (order == null || order.IsDeleted)
                    return (false, "Đơn hàng không tồn tại", null);

                if (order.PaymentMethod != OrderPaymentMethods.Cod)
                    return (false, "Đơn hàng không phải COD", null);

                if (order.Status != OrderStatuses.Completed)
                    return (false, "Đơn hàng chưa hoàn thành", null);

                if (order.CustomerId <= 0)
                    return (false, "Đơn hàng không gắn khách hàng", null);

                if (order.PaymentStatus == OrderPaymentStatuses.Paid ||
                    order.PaymentStatus == OrderPaymentStatuses.Failed ||
                    order.PaymentStatus == OrderPaymentStatuses.PendingVerification)
                    return (false, "Đơn hàng đã thanh toán hoặc đang chờ xác minh", null);

                if (_context.CustomerDebts.Any(d => d.OrderId == orderId && !d.IsDeleted))
                    return (false, "Công nợ cho đơn hàng này đã tồn tại", null);

                if (order.FinalAmount <= 0)
                    return (false, "FinalAmount không hợp lệ, không thể tạo công nợ", null);

                // Trừ các phiếu COD đã verify để tránh thu kép (đọc trong cùng transaction)
                var verifiedPaidAmount = _context.CODReceipts
                    .Where(r => r.OrderId == orderId && r.Status == CODReceiptStatuses.Verified)
                    .Sum(r => (decimal?)r.Amount) ?? 0m;
                var remainingDebt = order.FinalAmount - verifiedPaidAmount;

                if (remainingDebt <= 0)
                {
                    MarkCodOrderPaid(orderId);
                    transaction.Commit();
                    return (false, "Đơn hàng đã thanh toán đủ qua phiếu COD, không cần tạo công nợ", null);
                }

                var now = DateTime.Now;
                var debt = new CustomerDebt
                {
                    CustomerId = order.CustomerId,
                    OrderId = orderId,
                    OrderCode = OrderStatusLabels.FormatOrderCode(orderId),
                    OrderAmount = order.FinalAmount,
                    DebtAmount = remainingDebt,
                    PaidAmount = 0,
                    PaymentReference = $"COD-{orderId}",
                    DueDate = DateTime.Today.AddDays(30),
                    PaidDate = null,
                    Status = CustomerDebtStatuses.Pending,
                    Notes = "Tạo thủ công từ đơn hàng COD",
                    CreatedTime = now,
                    UpdatedTime = null,
                    IsDeleted = false
                };

                _context.CustomerDebts.Add(debt);
                _context.SaveChanges();

                _context.CustomerDebtTransactions.Add(new CustomerDebtTransaction
                {
                    CustomerDebtId = debt.Id,
                    OrderId = orderId,
                    TransactionType = CustomerDebtTransactionTypes.Debit,
                    Amount = remainingDebt,
                    BalanceAfter = remainingDebt,
                    Reference = $"ORDER-{orderId}",
                    Description = "Phát sinh từ đơn hàng COD (manual)",
                    TransactionDate = now,
                    CreatedTime = now,
                    CreatedBy = staffId,
                    IsDeleted = false
                });
                _context.SaveChanges();

                transaction.Commit();
                return (true, "Tạo công nợ từ đơn hàng thành công", debt);
            }
            catch (DbUpdateException)
            {
                RollbackOwned(transaction);
                return (false, "Công nợ cho đơn hàng này đã tồn tại hoặc dữ liệu bị trùng", null);
            }
            catch (Exception ex)
            {
                RollbackOwned(transaction);
                return (false, $"Lỗi: {ex.Message}", null);
            }
        }

        public (bool Success, string Message) AdjustDebt(
            int debtId,
            decimal adjustmentAmount,
            string reason,
            int staffId)
        {
            if (adjustmentAmount == 0)
                return (false, "Số tiền điều chỉnh phải khác 0");

            if (string.IsNullOrWhiteSpace(reason))
                return (false, "Lý do điều chỉnh không được để trống");

            using var transaction = _context.Database.BeginTransaction();

            try
            {
                var debt = _context.CustomerDebts
                    .FromSqlRaw("SELECT * FROM CustomerDebts WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", debtId)
                    .FirstOrDefault();

                if (debt == null)
                {
                    RollbackOwned(transaction);
                    return (false, "Công nợ không tồn tại");
                }

                // Khoản nợ đã xóa sổ (WRITEOFF khi hủy đơn) là trạng thái cuối —
                // không được điều chỉnh mở lại.
                if (debt.Status == CustomerDebtStatuses.Cancelled)
                {
                    RollbackOwned(transaction);
                    return (false, "Công nợ đã xóa sổ, không thể điều chỉnh");
                }

                var newDebtAmount = debt.DebtAmount + adjustmentAmount;
                if (newDebtAmount < 0)
                {
                    RollbackOwned(transaction);
                    return (false, "Số nợ không thể âm");
                }

                var balanceAfter = newDebtAmount - debt.PaidAmount - debt.ClosedAmount;
                if (balanceAfter < 0)
                {
                    RollbackOwned(transaction);
                    return (false, "Số dư nợ không thể âm sau điều chỉnh");
                }

                var now = DateTime.Now;
                debt.DebtAmount = newDebtAmount;
                debt.Notes = string.IsNullOrEmpty(debt.Notes)
                    ? $"Điều chỉnh: {reason.Trim()}"
                    : $"{debt.Notes} | Điều chỉnh: {reason.Trim()}";
                debt.Status = balanceAfter == 0
                                  ? (debt.ClosedAmount > 0 ? CustomerDebtStatuses.Cancelled : CustomerDebtStatuses.Paid)
                              : debt.DueDate.Date < now.Date ? CustomerDebtStatuses.Overdue
                              : debt.PaidAmount > 0 ? CustomerDebtStatuses.PartiallyPaid : CustomerDebtStatuses.Pending;
                debt.PaidDate = balanceAfter == 0 ? now : debt.PaidDate;
                debt.UpdatedTime = now;

                _context.CustomerDebtTransactions.Add(new CustomerDebtTransaction
                {
                    CustomerDebtId = debtId,
                    OrderId = debt.OrderId,
                    TransactionType = adjustmentAmount > 0 ? CustomerDebtTransactionTypes.Debit : CustomerDebtTransactionTypes.Credit,
                    Amount = Math.Abs(adjustmentAmount),
                    BalanceAfter = balanceAfter,
                    Reference = $"ADJUST-{Guid.NewGuid():N}",
                    Description = $"Điều chỉnh: {reason.Trim()}",
                    TransactionDate = DateTime.Now,
                    CreatedTime = DateTime.Now,
                    CreatedBy = staffId,
                    IsDeleted = false
                });

                _context.SaveChanges();
                transaction.Commit();
                return (true, "Điều chỉnh công nợ thành công");
            }
            catch (DbUpdateException)
            {
                RollbackOwned(transaction);
                return (false, "Giao dịch điều chỉnh bị trùng, vui lòng thử lại");
            }
            catch (Exception ex)
            {
                RollbackOwned(transaction);
                return (false, $"Lỗi: {ex.Message}");
            }
        }

        /// <summary>
        /// Ghi CREDIT vào sổ công nợ, cập nhật PaidAmount/trạng thái khoản nợ
        /// và đồng bộ PaymentStatus của đơn liên quan.
        /// Bắt buộc gọi trong transaction, SAU KHI debt đã được khóa và đã validate.
        /// </summary>
        private CustomerDebtTransaction ApplyDebtCredit(
            CustomerDebt debt,
            decimal amount,
            string reference,
            string description,
            int? staffId)
        {
            var now = DateTime.Now;
            var remainingBefore = debt.RemainingAmount;
            var balanceAfter = remainingBefore - amount;

            // Liên kết tới đơn chỉ ghi khi đơn thực sự tồn tại — một số khoản nợ
            // legacy/test có OrderId trỏ đơn đã xóa/không tồn tại, gắn thẳng sẽ
            // vi phạm FK CustomerDebtTransactions.OrderId. CustomerDebtId vẫn là
            // liên kết authoritative của giao dịch.
            var linkedOrder = debt.OrderId.HasValue
                ? _context.Orders.FirstOrDefault(o => o.Id == debt.OrderId.Value && !o.IsDeleted)
                : null;

            var transactionRecord = new CustomerDebtTransaction
            {
                CustomerDebtId = debt.Id,
                OrderId = linkedOrder?.Id,
                TransactionType = CustomerDebtTransactionTypes.Credit,
                Amount = amount,
                BalanceAfter = balanceAfter,
                Reference = reference,
                Description = description,
                TransactionDate = now,
                CreatedTime = now,
                CreatedBy = staffId,
                IsDeleted = false
            };
            _context.CustomerDebtTransactions.Add(transactionRecord);

            debt.PaidAmount += amount;
            debt.PaidDate = balanceAfter == 0 ? now : debt.PaidDate;
            debt.Status = balanceAfter == 0 ? CustomerDebtStatuses.Paid :
                          debt.DueDate.Date < now.Date ? CustomerDebtStatuses.Overdue :
                          debt.PaidAmount > 0 ? CustomerDebtStatuses.PartiallyPaid : CustomerDebtStatuses.Pending;
            debt.UpdatedTime = now;

            // Đồng bộ trạng thái thanh toán của đơn liên quan từ mọi nguồn tiền
            if (linkedOrder != null)
                SyncOrderPaymentStatus(linkedOrder, debt, now);

            return transactionRecord;
        }

        /// <summary>
        /// Tính lại Orders.PaymentStatus từ TẤT CẢ nguồn tiền hợp lệ của đơn:
        /// phiếu COD đã Verified + PaidAmount các CustomerDebts cùng OrderId
        /// (khoản nợ đang sửa truyền qua modifiedDebt vì thay đổi chưa SaveChanges)
        /// + PaymentReceivedAmount ghi nhận từ cổng thanh toán.
        /// Paid chỉ khi tổng đã thu ≥ nghĩa vụ (FinalAmount, fallback
        /// TotalAmount − DiscountAmount); PartiallyPaid khi thu một phần;
        /// Unpaid khi chưa thu. Không đụng Failed/PendingVerification.
        /// </summary>
        private void SyncOrderPaymentStatus(Order order, CustomerDebt? modifiedDebt, DateTime now)
        {
            if (order.PaymentStatus == OrderPaymentStatuses.Failed ||
                order.PaymentStatus == OrderPaymentStatuses.PendingVerification)
                return;

            var obligation = order.FinalAmount > 0
                ? order.FinalAmount
                : Math.Max(0m, order.TotalAmount - order.DiscountAmount);
            if (obligation <= 0)
                return;

            var codPaid = _context.CODReceipts
                .Where(r => r.OrderId == order.Id && r.Status == CODReceiptStatuses.Verified)
                .Sum(r => (decimal?)r.Amount) ?? 0m;
            var debtPaid = _context.CustomerDebts
                .Where(d => d.OrderId == order.Id && !d.IsDeleted &&
                            (modifiedDebt == null || d.Id != modifiedDebt.Id))
                .Sum(d => (decimal?)d.PaidAmount) ?? 0m;
            if (modifiedDebt != null)
                debtPaid += modifiedDebt.PaidAmount;
            var paid = codPaid + debtPaid + (order.PaymentReceivedAmount ?? 0m);

            if (paid >= obligation)
            {
                if (order.PaymentStatus != OrderPaymentStatuses.Paid)
                {
                    order.PaymentStatus = OrderPaymentStatuses.Paid;
                    order.PaidAt = now;
                }
            }
            else if (paid > 0)
            {
                if (order.PaymentStatus == OrderPaymentStatuses.Paid)
                    order.PaidAt = null;
                order.PaymentStatus = OrderPaymentStatuses.PartiallyPaid;
            }
            else
            {
                order.PaymentStatus = OrderPaymentStatuses.Unpaid;
                order.PaidAt = null;
            }
        }

        public (bool Success, string Message, CustomerPaymentReceipt? Receipt) CreatePaymentReceipt(
            CreatePaymentReceiptRequest request,
            int staffId)
        {
            if (staffId <= 0)
                return (false, "Không xác định được nhân viên thu", null);
            if (request == null)
                return (false, "Dữ liệu không hợp lệ", null);
            if (string.IsNullOrWhiteSpace(request.RequestKey) || request.RequestKey.Trim().Length > 100)
                return (false, "Thiếu định danh request", null);
            if (request.TotalAmount <= 0 || request.TotalAmount != decimal.Truncate(request.TotalAmount))
                return (false, "Số tiền phiếu thu phải là số nguyên dương (VND)", null);
            if (string.IsNullOrWhiteSpace(request.PaymentMethod))
                return (false, "Phương thức thanh toán không được để trống", null);

            var mode = request.AllocationMode?.Trim();
            if (!string.Equals(mode, CreatePaymentReceiptRequest.ModeFifo, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(mode, CreatePaymentReceiptRequest.ModeManual, StringComparison.OrdinalIgnoreCase))
                return (false, "Chế độ phân bổ không hợp lệ", null);
            var isManual = string.Equals(mode, CreatePaymentReceiptRequest.ModeManual, StringComparison.OrdinalIgnoreCase);

            if (isManual)
            {
                if (request.Allocations == null || request.Allocations.Count == 0)
                    return (false, "Chế độ thủ công phải chọn ít nhất một khoản nợ", null);
                if (request.Allocations.Any(a => a.Amount <= 0 || a.Amount != decimal.Truncate(a.Amount)))
                    return (false, "Số tiền phân bổ phải là số nguyên dương (VND)", null);
                if (request.Allocations.Select(a => a.DebtId).Distinct().Count() != request.Allocations.Count)
                    return (false, "Một khoản nợ chỉ được phân bổ một lần trong phiếu thu", null);
                if (request.Allocations.Sum(a => a.Amount) > request.TotalAmount)
                    return (false, "Tổng phân bổ vượt số tiền phiếu thu", null);
            }

            var requestKey = request.RequestKey.Trim();
            var fingerprint = PaymentReceiptMath.ComputeRequestFingerprint(
                request.CustomerId, request.TotalAmount, request.PaymentMethod,
                request.Reference, request.Description, request.AllocationMode,
                request.Allocations?.Select(a => (a.DebtId, a.Amount)));

            using var transaction = _context.Database.BeginTransaction();
            try
            {
                // Idempotency cấp request: index duy nhất trên RequestKey serialize
                // các request trùng — request sau chờ rồi fail 2627 → đọc lại kết quả.
                var existingRequest = _context.FinancialRequests
                    .FirstOrDefault(r => r.RequestKey == requestKey);
                if (existingRequest != null)
                {
                    transaction.Commit();
                    return ReplayFinancialRequest(existingRequest, fingerprint);
                }

                _context.FinancialRequests.Add(new FinancialRequest
                {
                    RequestKey = requestKey,
                    RequestType = "CreateReceipt",
                    RequestFingerprint = fingerprint,
                    Status = "Processing",
                    CustomerId = request.CustomerId,
                    CreatedBy = staffId,
                    CreatedAt = DateTime.Now
                });

                // Khóa Customers trước (canonical order) + xác thực role khách hàng
                var customerError = LockAndValidateCustomer(request.CustomerId);
                if (customerError != null)
                {
                    RollbackOwned(transaction);
                    return (false, customerError, null);
                }

                // Thứ tự khóa chuẩn: Customers → CreditAccounts → Receipts →
                // Orders → Debts → sổ cái. Account được đảm bảo (UPDLOCK) trước
                // khi khóa orders/debts; customer lock đã serialize mọi luồng
                // tín dụng/công nợ của cùng khách nên không thể deadlock.
                var creditAccount = EnsureCreditAccount(request.CustomerId, staffId);

                // Xác định khoản nợ ứng viên (pre-read để biết OrderId trước khi khóa)
                List<CustomerDebt> candidateDebts;
                if (isManual)
                {
                    var ids = request.Allocations!.Select(a => a.DebtId).ToList();
                    candidateDebts = _context.CustomerDebts
                        .AsNoTracking()
                        .Where(d => ids.Contains(d.Id))
                        .ToList();
                    var foundIds = candidateDebts.Select(d => d.Id).ToHashSet();
                    var missing = ids.FirstOrDefault(id => !foundIds.Contains(id));
                    if (missing != 0 || candidateDebts.Any(d => d.CustomerId != request.CustomerId || d.IsDeleted))
                    {
                        RollbackOwned(transaction);
                        return (false, "Có khoản nợ không tồn tại hoặc không thuộc khách hàng này", null);
                    }
                    if (candidateDebts.Any(d => d.RemainingAmount <= 0))
                    {
                        RollbackOwned(transaction);
                        return (false, "Có khoản nợ đã tất toán, không thể phân bổ", null);
                    }
                }
                else
                {
                    candidateDebts = _context.CustomerDebts
                        .AsNoTracking()
                        .Where(d => d.CustomerId == request.CustomerId && !d.IsDeleted
                            && d.DebtAmount - d.PaidAmount - d.ClosedAmount > 0)
                        .OrderBy(d => d.CreatedTime)
                        .ThenBy(d => d.Id)
                        .ToList();
                }

                // FIFO không có khoản nợ mở vẫn hợp lệ: toàn bộ tiền phiếu thu
                // chuyển vào tín dụng khách hàng (prepayment), không phân bổ.

                // Tạo chứng từ phiếu thu trước khi khóa Orders/Debts (canonical order).
                // Nếu validate phía sau thất bại, transaction rollback sẽ gỡ phiếu thu.
                var now = DateTime.Now;
                var receipt = new CustomerPaymentReceipt
                {
                    ReceiptCode = $"PT{now:yyyyMMddHHmmss}{Guid.NewGuid():N}",
                    CustomerId = request.CustomerId,
                    TotalAmount = request.TotalAmount,
                    PaymentMethod = request.PaymentMethod.Trim(),
                    Reference = request.Reference?.Trim(),
                    Description = request.Description?.Trim(),
                    Status = CustomerPaymentReceiptStatuses.Active,
                    IdempotencyKey = requestKey,
                    RequestFingerprint = fingerprint,
                    CreatedBy = staffId,
                    CreatedAt = now
                };
                _context.CustomerPaymentReceipts.Add(receipt);
                _context.SaveChanges();

                // Khóa Orders theo Id tăng dần trước khi khóa Debts (canonical order)
                foreach (var orderId in candidateDebts.Where(d => d.OrderId.HasValue)
                             .Select(d => d.OrderId!.Value).Distinct().OrderBy(x => x))
                {
                    _context.Orders
                        .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", orderId)
                        .AsNoTracking()
                        .FirstOrDefault();
                }

                // Khóa Debts theo Id tăng dần, đọc lại số dư sau khóa
                var lockedDebts = new List<CustomerDebt>();
                foreach (var debtId in candidateDebts.Select(d => d.Id).Distinct().OrderBy(x => x))
                {
                    var locked = _context.CustomerDebts
                        .FromSqlRaw("SELECT * FROM CustomerDebts WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", debtId)
                        .FirstOrDefault();
                    if (locked == null || locked.CustomerId != request.CustomerId || locked.RemainingAmount <= 0)
                    {
                        RollbackOwned(transaction);
                        return (false, "Khoản nợ không còn đủ điều kiện thanh toán", null);
                    }
                    lockedDebts.Add(locked);
                }

                // Bảo vệ khoản nợ không xác minh được: chỉ nhận tiền khi ledger
                // có DEBIT mở đầu và Σ(DEBIT−CREDIT) khớp số dư còn lại.
                // Manual → từ chối cả phiếu; FIFO → bỏ qua khoản không hợp lệ.
                var verifiableIds = GetLedgerVerifiableDebtIds(lockedDebts);
                List<CustomerDebt> payableDebts;
                if (isManual)
                {
                    var invalidDebt = lockedDebts.FirstOrDefault(d => !verifiableIds.Contains(d.Id));
                    if (invalidDebt != null)
                    {
                        RollbackOwned(transaction);
                        return (false, $"Khoản nợ #{invalidDebt.Id} chưa có lịch sử công nợ hợp lệ, không thể phân bổ", null);
                    }
                    payableDebts = lockedDebts;
                }
                else
                {
                    // FIFO: khoản nợ không xác minh được bị loại khỏi kế hoạch;
                    // nếu không còn khoản hợp lệ thì toàn bộ tiền vào tín dụng.
                    payableDebts = lockedDebts.Where(d => verifiableIds.Contains(d.Id)).ToList();
                }

                // Lập kế hoạch phân bổ trên số dư đã khóa
                var plans = new List<(CustomerDebt Debt, decimal Amount)>();
                if (isManual)
                {
                    foreach (var alloc in request.Allocations!)
                    {
                        var debt = payableDebts.First(d => d.Id == alloc.DebtId);
                        if (alloc.Amount > debt.RemainingAmount)
                        {
                            RollbackOwned(transaction);
                            return (false, $"Số tiền phân bổ vượt số dư còn lại của khoản nợ #{debt.Id}", null);
                        }
                        plans.Add((debt, alloc.Amount));
                    }
                }
                else
                {
                    var debtById = payableDebts.ToDictionary(d => d.Id);
                    foreach (var (debtId, amount) in PaymentReceiptMath.PlanFifo(payableDebts, request.TotalAmount))
                        plans.Add((debtById[debtId], amount));
                }

                // plans rỗng (FIFO không có nợ hợp lệ) → unallocated = TotalAmount
                // → toàn bộ ghi vào tín dụng ở bước dưới.

                var seq = 0;
                foreach (var (debt, amount) in plans)
                {
                    seq++;
                    var allocation = new CustomerReceiptAllocation
                    {
                        ReceiptId = receipt.Id,
                        CustomerDebtId = debt.Id,
                        Amount = amount,
                        AllocationKey = $"{requestKey}|A|{seq}",
                        Status = CustomerReceiptAllocationStatuses.Active,
                        CreatedBy = staffId,
                        CreatedAt = now
                    };
                    _context.CustomerReceiptAllocations.Add(allocation);
                    _context.SaveChanges();

                    var ledger = ApplyDebtCredit(
                        debt, amount, $"ALLOC-{allocation.Id}",
                        $"Phiếu thu {receipt.ReceiptCode}", staffId);
                    allocation.DebtTransaction = ledger;
                    _context.SaveChanges();
                }

                // Phần tiền chưa phân bổ → sổ tín dụng khách hàng (G2.2).
                // Cùng transaction: receipt + allocations + debt ledger + credit
                // ledger + account balance commit hoặc rollback cùng nhau.
                var allocatedTotal = plans.Sum(p => p.Amount);
                var unallocated = request.TotalAmount - allocatedTotal;
                if (unallocated > 0)
                {
                    // Cache lệch ledger: không ghi credit lên số dư sai —
                    // rollback toàn bộ phiếu thu, ghi log để đối soát.
                    var creditLedgerBalance = SumCreditLedgerBalance(creditAccount.Id);
                    if (creditLedgerBalance != creditAccount.Balance)
                    {
                        _logger.LogWarning(
                            "CustomerCreditAccount {AccountId} (CustomerId={CustomerId}) cache={Cache} khác ledger={Ledger} khi ghi credit từ phiếu thu",
                            creditAccount.Id, request.CustomerId, creditAccount.Balance, creditLedgerBalance);
                        RollbackOwned(transaction);
                        return (false, "Số dư tín dụng không khớp sổ cái, cần đối soát trước khi ghi nhận", null);
                    }
                    var balanceAfter = creditAccount.Balance + unallocated;
                    _context.CustomerCreditTransactions.Add(new CustomerCreditTransaction
                    {
                        CustomerCreditAccountId = creditAccount.Id,
                        CustomerId = request.CustomerId,
                        TransactionType = CustomerCreditTransactionTypes.CreditReceived,
                        Amount = unallocated,
                        BalanceAfter = balanceAfter,
                        Reference = $"RCPT-{receipt.Id}",
                        Description = $"Tiền chưa phân bổ của phiếu thu {receipt.ReceiptCode}",
                        ReceiptId = receipt.Id,
                        TransactionDate = now,
                        CreatedTime = now,
                        CreatedBy = staffId,
                        IsDeleted = false
                    });
                    creditAccount.Balance = balanceAfter;
                    creditAccount.UpdatedTime = now;
                }

                var finRequest = _context.FinancialRequests.Local
                    .FirstOrDefault(r => r.RequestKey == requestKey)
                    ?? _context.FinancialRequests.First(r => r.RequestKey == requestKey);
                finRequest.Status = "Completed";
                finRequest.ResultEntityId = receipt.Id;
                finRequest.CompletedAt = DateTime.Now;

                _context.SaveChanges();
                transaction.Commit();
                return (true, "Tạo phiếu thu thành công", receipt);
            }
            catch (DbUpdateException)
            {
                RollbackOwned(transaction);
                // Race cùng RequestKey: request kia đã commit → replay kết quả của nó
                var committed = _context.FinancialRequests
                    .AsNoTracking()
                    .FirstOrDefault(r => r.RequestKey == requestKey);
                if (committed != null)
                    return ReplayFinancialRequest(committed, fingerprint);
                return (false, "Yêu cầu bị trùng, vui lòng thử lại", null);
            }
            catch (Exception ex)
            {
                RollbackOwned(transaction);
                return (false, $"Lỗi: {ex.Message}", null);
            }
        }

        /// <summary>
        /// Trả lại kết quả đã xử lý cho request trùng idempotency key.
        /// Cùng fingerprint → kết quả cũ; khác fingerprint → từ chối.
        /// </summary>
        private (bool Success, string Message, CustomerPaymentReceipt? Receipt) ReplayFinancialRequest(
            FinancialRequest stored, string fingerprint)
        {
            if (!string.Equals(stored.RequestFingerprint, fingerprint, StringComparison.Ordinal))
                return (false, "IdempotencyKey đã được dùng với dữ liệu khác", null);
            if (!string.Equals(stored.RequestType, "CreateReceipt", StringComparison.Ordinal) ||
                stored.ResultEntityId == null)
                return (false, "Yêu cầu đang được xử lý, vui lòng thử lại sau", null);

            var receipt = _context.CustomerPaymentReceipts
                .AsNoTracking()
                .FirstOrDefault(r => r.Id == stored.ResultEntityId.Value);
            if (receipt == null)
                return (false, "Không tìm thấy kết quả của yêu cầu trước", null);
            return (true, "Phiếu thu đã được ghi nhận trước đó", receipt);
        }

        // ==================== Tín dụng khách hàng (G2.2) ====================

        /// <summary>
        /// Dùng số dư tín dụng thanh toán một/nhiều khoản nợ.
        /// Ghi CreditUsed vào sổ tín dụng + CREDIT vào sổ công nợ trong cùng
        /// transaction; AllocationKey "{requestKey}|P|{debtId}|{seq}" là duy nhất.
        /// </summary>
        public (bool Success, string Message, decimal AppliedAmount, int AppliedDebtCount) ApplyCustomerCredit(
            ApplyCustomerCreditRequest request,
            int staffId)
        {
            if (staffId <= 0)
                return (false, "Không xác định được nhân viên thực hiện", 0m, 0);
            if (request == null)
                return (false, "Dữ liệu không hợp lệ", 0m, 0);
            if (string.IsNullOrWhiteSpace(request.RequestKey) || request.RequestKey.Trim().Length > 100)
                return (false, "Thiếu định danh request", 0m, 0);
            if (request.Amount <= 0 || request.Amount != decimal.Truncate(request.Amount))
                return (false, "Số tiền sử dụng phải là số nguyên dương (VND)", 0m, 0);

            var mode = request.AllocationMode?.Trim();
            if (!string.Equals(mode, ApplyCustomerCreditRequest.ModeFifo, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(mode, ApplyCustomerCreditRequest.ModeManual, StringComparison.OrdinalIgnoreCase))
                return (false, "Chế độ phân bổ không hợp lệ", 0m, 0);
            var isManual = string.Equals(mode, ApplyCustomerCreditRequest.ModeManual, StringComparison.OrdinalIgnoreCase);

            if (isManual)
            {
                if (request.Allocations == null || request.Allocations.Count == 0)
                    return (false, "Chế độ thủ công phải chọn ít nhất một khoản nợ", 0m, 0);
                if (request.Allocations.Any(a => a.Amount <= 0 || a.Amount != decimal.Truncate(a.Amount)))
                    return (false, "Số tiền phân bổ phải là số nguyên dương (VND)", 0m, 0);
                if (request.Allocations.Select(a => a.DebtId).Distinct().Count() != request.Allocations.Count)
                    return (false, "Một khoản nợ chỉ được phân bổ một lần", 0m, 0);
                if (request.Allocations.Sum(a => a.Amount) != request.Amount)
                    return (false, "Tổng phân bổ phải bằng số tiền sử dụng tín dụng", 0m, 0);
            }

            var requestKey = request.RequestKey.Trim();
            var fingerprint = PaymentReceiptMath.ComputeRequestFingerprint(
                request.CustomerId, request.Amount, "Credit", null, null,
                request.AllocationMode,
                request.Allocations?.Select(a => (a.DebtId, a.Amount)));

            using var transaction = _context.Database.BeginTransaction();
            try
            {
                var existingRequest = _context.FinancialRequests
                    .FirstOrDefault(r => r.RequestKey == requestKey);
                if (existingRequest != null)
                {
                    transaction.Commit();
                    return ReplayCreditRequest(existingRequest, fingerprint);
                }

                _context.FinancialRequests.Add(new FinancialRequest
                {
                    RequestKey = requestKey,
                    RequestType = "ApplyCredit",
                    RequestFingerprint = fingerprint,
                    Status = "Processing",
                    CustomerId = request.CustomerId,
                    CreatedBy = staffId,
                    CreatedAt = DateTime.Now
                });

                var customerError = LockAndValidateCustomer(request.CustomerId);
                if (customerError != null)
                {
                    RollbackOwned(transaction);
                    return (false, customerError, 0m, 0);
                }

                // Thứ tự khóa chuẩn: Customers → CreditAccounts → Orders → Debts → sổ cái
                var creditAccount = EnsureCreditAccount(request.CustomerId, staffId);

                // Cache phải khớp ledger — sai lệch thì từ chối, không tự sửa.
                var ledgerBalance = SumCreditLedgerBalance(creditAccount.Id);
                if (ledgerBalance != creditAccount.Balance)
                {
                    // Cache lệch ledger: không tự sửa, ghi nhận để đối soát.
                    _logger.LogWarning(
                        "CustomerCreditAccount {AccountId} (CustomerId={CustomerId}) cache={Cache} khác ledger={Ledger}",
                        creditAccount.Id, request.CustomerId, creditAccount.Balance, ledgerBalance);
                    RollbackOwned(transaction);
                    return (false, "Số dư tín dụng không khớp sổ cái, cần đối soát trước khi sử dụng", 0m, 0);
                }
                if (request.Amount > creditAccount.Balance)
                {
                    RollbackOwned(transaction);
                    return (false, "Số tiền vượt số dư tín dụng khả dụng", 0m, 0);
                }

                // Pre-read khoản nợ ứng viên để biết OrderId trước khi khóa
                List<CustomerDebt> candidateDebts;
                if (isManual)
                {
                    var ids = request.Allocations!.Select(a => a.DebtId).ToList();
                    candidateDebts = _context.CustomerDebts
                        .AsNoTracking()
                        .Where(d => ids.Contains(d.Id))
                        .ToList();
                    var foundIds = candidateDebts.Select(d => d.Id).ToHashSet();
                    var missing = ids.FirstOrDefault(id => !foundIds.Contains(id));
                    if (missing != 0 || candidateDebts.Any(d => d.CustomerId != request.CustomerId || d.IsDeleted))
                    {
                        RollbackOwned(transaction);
                        return (false, "Có khoản nợ không tồn tại hoặc không thuộc khách hàng này", 0m, 0);
                    }
                }
                else
                {
                    candidateDebts = _context.CustomerDebts
                        .AsNoTracking()
                        .Where(d => d.CustomerId == request.CustomerId && !d.IsDeleted
                            && d.DebtAmount - d.PaidAmount - d.ClosedAmount > 0)
                        .OrderBy(d => d.CreatedTime)
                        .ThenBy(d => d.Id)
                        .ToList();
                }

                if (candidateDebts.Count == 0)
                {
                    RollbackOwned(transaction);
                    return (false, "Khách hàng không có khoản nợ nào đang mở", 0m, 0);
                }

                foreach (var orderId in candidateDebts.Where(d => d.OrderId.HasValue)
                             .Select(d => d.OrderId!.Value).Distinct().OrderBy(x => x))
                {
                    _context.Orders
                        .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", orderId)
                        .AsNoTracking()
                        .FirstOrDefault();
                }

                var lockedDebts = new List<CustomerDebt>();
                foreach (var debtId in candidateDebts.Select(d => d.Id).Distinct().OrderBy(x => x))
                {
                    var locked = _context.CustomerDebts
                        .FromSqlRaw("SELECT * FROM CustomerDebts WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", debtId)
                        .FirstOrDefault();
                    if (locked == null || locked.CustomerId != request.CustomerId || locked.RemainingAmount <= 0)
                    {
                        RollbackOwned(transaction);
                        return (false, "Khoản nợ không còn đủ điều kiện thanh toán", 0m, 0);
                    }
                    lockedDebts.Add(locked);
                }

                var verifiableIds = GetLedgerVerifiableDebtIds(lockedDebts);
                List<CustomerDebt> payableDebts;
                if (isManual)
                {
                    var invalidDebt = lockedDebts.FirstOrDefault(d => !verifiableIds.Contains(d.Id));
                    if (invalidDebt != null)
                    {
                        RollbackOwned(transaction);
                        return (false, $"Khoản nợ #{invalidDebt.Id} chưa có lịch sử công nợ hợp lệ, không thể thanh toán", 0m, 0);
                    }
                    payableDebts = lockedDebts;
                }
                else
                {
                    payableDebts = lockedDebts.Where(d => verifiableIds.Contains(d.Id)).ToList();
                }

                if (payableDebts.Count == 0)
                {
                    RollbackOwned(transaction);
                    return (false, "Không có khoản nợ hợp lệ để thanh toán", 0m, 0);
                }

                var totalOpen = payableDebts.Sum(d => d.RemainingAmount);
                if (request.Amount > totalOpen)
                {
                    RollbackOwned(transaction);
                    return (false, "Số tiền vượt tổng công nợ còn lại", 0m, 0);
                }

                var plans = new List<(CustomerDebt Debt, decimal Amount)>();
                if (isManual)
                {
                    foreach (var alloc in request.Allocations!)
                    {
                        var debt = payableDebts.First(d => d.Id == alloc.DebtId);
                        if (alloc.Amount > debt.RemainingAmount)
                        {
                            RollbackOwned(transaction);
                            return (false, $"Số tiền phân bổ vượt số dư còn lại của khoản nợ #{debt.Id}", 0m, 0);
                        }
                        plans.Add((debt, alloc.Amount));
                    }
                }
                else
                {
                    var debtById = payableDebts.ToDictionary(d => d.Id);
                    foreach (var (debtId, amount) in PaymentReceiptMath.PlanFifo(payableDebts, request.Amount))
                        plans.Add((debtById[debtId], amount));
                }

                if (plans.Count == 0)
                {
                    RollbackOwned(transaction);
                    return (false, "Không có khoản nợ nào để phân bổ", 0m, 0);
                }

                var now = DateTime.Now;
                var balance = creditAccount.Balance;
                var applied = 0m;
                var seq = 0;
                foreach (var (debt, amount) in plans)
                {
                    seq++;
                    var allocationKey = $"{requestKey}|P|{debt.Id}|{seq}";
                    var creditTxn = new CustomerCreditTransaction
                    {
                        CustomerCreditAccountId = creditAccount.Id,
                        CustomerId = request.CustomerId,
                        TransactionType = CustomerCreditTransactionTypes.CreditUsed,
                        Amount = amount,
                        BalanceAfter = balance - amount,
                        Reference = allocationKey,
                        Description = $"Dùng tín dụng thanh toán công nợ #{debt.Id}",
                        CustomerDebtId = debt.Id,
                        AllocationKey = allocationKey,
                        TransactionDate = now,
                        CreatedTime = now,
                        CreatedBy = staffId,
                        IsDeleted = false
                    };
                    _context.CustomerCreditTransactions.Add(creditTxn);
                    _context.SaveChanges();

                    var debtTxn = ApplyDebtCredit(
                        debt, amount, $"CRD-{creditTxn.Id}",
                        "Thanh toán công nợ bằng tín dụng", staffId);
                    _context.SaveChanges();
                    creditTxn.DebtTransactionId = debtTxn.Id;

                    balance -= amount;
                    applied += amount;
                    _context.SaveChanges();
                }

                creditAccount.Balance = balance;
                creditAccount.UpdatedTime = now;

                var finRequest = _context.FinancialRequests.Local
                    .FirstOrDefault(r => r.RequestKey == requestKey)
                    ?? _context.FinancialRequests.First(r => r.RequestKey == requestKey);
                finRequest.Status = "Completed";
                finRequest.ResultEntityId = creditAccount.Id;
                finRequest.CompletedAt = DateTime.Now;

                _context.SaveChanges();
                transaction.Commit();
                return (true, $"Đã dùng tín dụng thanh toán {applied.ToString("N0", VndCulture)}đ vào {plans.Count} khoản nợ", applied, plans.Count);
            }
            catch (DbUpdateException)
            {
                RollbackOwned(transaction);
                var committed = _context.FinancialRequests
                    .AsNoTracking()
                    .FirstOrDefault(r => r.RequestKey == requestKey);
                if (committed != null)
                    return ReplayCreditRequest(committed, fingerprint);
                return (false, "Yêu cầu bị trùng, vui lòng thử lại", 0m, 0);
            }
            catch (Exception ex)
            {
                RollbackOwned(transaction);
                return (false, $"Lỗi: {ex.Message}", 0m, 0);
            }
        }

        /// <summary>Replay kết quả ApplyCredit: tính lại số đã áp dụng từ sổ tín dụng.</summary>
        private (bool Success, string Message, decimal AppliedAmount, int AppliedDebtCount) ReplayCreditRequest(
            FinancialRequest stored, string fingerprint)
        {
            if (!string.Equals(stored.RequestFingerprint, fingerprint, StringComparison.Ordinal))
                return (false, "IdempotencyKey đã được dùng với dữ liệu khác", 0m, 0);
            if (!string.Equals(stored.RequestType, "ApplyCredit", StringComparison.Ordinal) ||
                stored.ResultEntityId == null)
                return (false, "Yêu cầu đang được xử lý, vui lòng thử lại sau", 0m, 0);

            var prefix = stored.RequestKey + "|P|";
            var rows = _context.CustomerCreditTransactions
                .AsNoTracking()
                .Where(t => t.AllocationKey != null && t.AllocationKey.StartsWith(prefix) && !t.IsDeleted)
                .ToList();
            return (true, "Yêu cầu đã được ghi nhận trước đó",
                rows.Sum(r => r.Amount), rows.Count);
        }

        // ==================== Hủy phiếu thu / đảo bút toán (G2.3) ====================

        /// <summary>
        /// Hủy phiếu thu: đảo toàn bộ allocation (DEBIT bút toán ngược CREDIT gốc)
        /// và phần tiền chưa phân bổ đã ghi vào tín dụng (CreditAdjusted âm).
        /// Không xóa/sửa giao dịch gốc; mọi reversal là transaction mới có reference
        /// duy nhất "VOID-{receiptId}-...". Một transaction duy nhất, idempotent
        /// theo FinancialRequests.RequestType="VoidReceipt".
        /// </summary>
        public (bool Success, string Message) VoidPaymentReceipt(
            VoidPaymentReceiptRequest request,
            int staffId)
        {
            if (staffId <= 0)
                return (false, "Không xác định được nhân viên thực hiện");
            if (request == null)
                return (false, "Dữ liệu không hợp lệ");
            if (request.ReceiptId <= 0)
                return (false, "Phiếu thu không hợp lệ");
            if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 500)
                return (false, "Lý do hủy là bắt buộc (tối đa 500 ký tự)");
            if (string.IsNullOrWhiteSpace(request.RequestKey) || request.RequestKey.Trim().Length > 100)
                return (false, "Thiếu định danh request");

            var reason = request.Reason.Trim();
            var requestKey = request.RequestKey.Trim();
            var fingerprint = ComputeVoidFingerprint(request.ReceiptId, reason);

            // Pre-read chỉ để lấy CustomerId trước khi khóa (canonical order).
            // Không chặn theo Status ở đây: replay idempotency cùng RequestKey phải
            // được xử lý trong transaction; trạng thái thật kiểm lại sau khi lock.
            var receiptInfo = _context.CustomerPaymentReceipts
                .AsNoTracking()
                .Where(r => r.Id == request.ReceiptId)
                .Select(r => new { r.Id, r.CustomerId })
                .FirstOrDefault();
            if (receiptInfo == null)
                return (false, "Phiếu thu không tồn tại");

            using var transaction = _context.Database.BeginTransaction();
            try
            {
                var existingRequest = _context.FinancialRequests
                    .FirstOrDefault(r => r.RequestKey == requestKey);
                if (existingRequest != null)
                {
                    transaction.Commit();
                    return ReplayVoidRequest(existingRequest, fingerprint);
                }

                _context.FinancialRequests.Add(new FinancialRequest
                {
                    RequestKey = requestKey,
                    RequestType = "VoidReceipt",
                    RequestFingerprint = fingerprint,
                    Status = "Processing",
                    CustomerId = receiptInfo.CustomerId,
                    CreatedBy = staffId,
                    CreatedAt = DateTime.Now
                });

                var customerError = LockAndValidateCustomer(receiptInfo.CustomerId);
                if (customerError != null)
                {
                    RollbackOwned(transaction);
                    return (false, customerError);
                }

                // Thứ tự khóa chuẩn: Customers → CreditAccounts → Receipts → Orders → Debts → sổ cái
                var creditAccount = EnsureCreditAccount(receiptInfo.CustomerId, staffId);

                // Khóa phiếu thu (UPDLOCK,HOLDLOCK) — chặn void đồng thời/hai lần.
                var receipt = _context.CustomerPaymentReceipts
                    .FromSqlRaw("SELECT * FROM CustomerPaymentReceipts WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", request.ReceiptId)
                    .FirstOrDefault();
                if (receipt == null || receipt.Status != CustomerPaymentReceiptStatuses.Active)
                {
                    RollbackOwned(transaction);
                    return (false, "Phiếu thu không còn ở trạng thái hiệu lực");
                }

                var allocations = _context.CustomerReceiptAllocations
                    .Where(a => a.ReceiptId == receipt.Id && a.Status == CustomerReceiptAllocationStatuses.Active)
                    .OrderBy(a => a.Id)
                    .ToList();

                // Phần tín dụng phát sinh từ phiếu thu (nếu có) — phải còn nguyên
                // chưa bị sử dụng, nếu không từ chối void (không tự ý âm số dư).
                var creditReceivedRows = _context.CustomerCreditTransactions
                    .Where(t => t.ReceiptId == receipt.Id
                        && t.TransactionType == CustomerCreditTransactionTypes.CreditReceived
                        && !t.IsDeleted)
                    .ToList();
                var creditToReverse = creditReceivedRows.Sum(t => t.Amount);
                if (creditToReverse > 0)
                {
                    var account = creditAccount;
                    if (SumCreditLedgerBalance(account.Id) != account.Balance)
                    {
                        _logger.LogWarning(
                            "CustomerCreditAccount {AccountId} (CustomerId={CustomerId}) cache={Cache} khác ledger={Ledger} khi void phiếu thu {ReceiptId}",
                            account.Id, receipt.CustomerId, account.Balance, SumCreditLedgerBalance(account.Id), receipt.Id);
                        RollbackOwned(transaction);
                        return (false, "Số dư tín dụng không khớp sổ cái, cần đối soát trước khi hủy phiếu thu");
                    }
                    foreach (var row in creditReceivedRows)
                    {
                        var remaining = GetCreditLotRemaining(account.Id, row.Id);
                        if (remaining < row.Amount)
                        {
                            RollbackOwned(transaction);
                            return (false,
                                $"Phần tín dụng {row.Amount.ToString("N0", VndCulture)}đ của phiếu thu đã bị sử dụng {(row.Amount - remaining).ToString("N0", VndCulture)}đ, không thể hủy an toàn. Cần xử lý tín dụng trước.");
                        }
                    }
                }

                // Khóa Orders (asc) rồi Debts (asc) của các allocation — canonical order.
                var debtIds = allocations.Select(a => a.CustomerDebtId).Distinct().OrderBy(x => x).ToList();
                var preDebts = debtIds.Count == 0
                    ? new List<CustomerDebt>()
                    : _context.CustomerDebts.AsNoTracking().Where(d => debtIds.Contains(d.Id)).ToList();
                foreach (var orderId in preDebts.Where(d => d.OrderId.HasValue)
                             .Select(d => d.OrderId!.Value).Distinct().OrderBy(x => x))
                {
                    _context.Orders
                        .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", orderId)
                        .AsNoTracking()
                        .FirstOrDefault();
                }

                var lockedDebts = new Dictionary<int, CustomerDebt>();
                foreach (var debtId in debtIds)
                {
                    var locked = _context.CustomerDebts
                        .FromSqlRaw("SELECT * FROM CustomerDebts WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", debtId)
                        .FirstOrDefault();
                    if (locked == null || locked.CustomerId != receipt.CustomerId)
                    {
                        RollbackOwned(transaction);
                        return (false, $"Khoản nợ #{debtId} không còn hợp lệ để đảo phiếu thu");
                    }
                    lockedDebts[debtId] = locked;
                }

                var now = DateTime.Now;
                var voidRef = $"VOID-{receipt.Id}";

                // 1) Đảo từng allocation: DEBIT ngược CREDIT gốc, không sửa bút toán cũ.
                foreach (var allocation in allocations)
                {
                    var debt = lockedDebts[allocation.CustomerDebtId];
                    var reversal = ApplyDebtReversal(
                        debt, allocation.Amount, $"{voidRef}-A{allocation.Id}",
                        $"Hủy phiếu thu {receipt.ReceiptCode} — đảo phân bổ", staffId);
                    _context.SaveChanges();

                    allocation.Status = CustomerReceiptAllocationStatuses.Reversed;
                    allocation.ReversedAt = now;
                    allocation.ReversedBy = staffId;
                    allocation.ReversalReference = reversal.Reference;
                    _context.SaveChanges();
                }

                // 2) Đảo phần tín dụng: CreditAdjusted âm = chiều tiền ra khỏi credit.
                if (creditToReverse > 0)
                {
                    var account = creditAccount;
                    var balanceAfter = account.Balance - creditToReverse;
                    _context.CustomerCreditTransactions.Add(new CustomerCreditTransaction
                    {
                        CustomerCreditAccountId = account.Id,
                        CustomerId = receipt.CustomerId,
                        TransactionType = CustomerCreditTransactionTypes.CreditAdjusted,
                        Amount = -creditToReverse,
                        BalanceAfter = balanceAfter,
                        Reference = $"{voidRef}-CR",
                        Description = $"Hủy phiếu thu {receipt.ReceiptCode} — thu hồi tiền ứng trước",
                        ReceiptId = receipt.Id,
                        TransactionDate = now,
                        CreatedTime = now,
                        CreatedBy = staffId,
                        IsDeleted = false
                    });
                    account.Balance = balanceAfter;
                    account.UpdatedTime = now;
                }

                // 3) Ghi nhận nghĩa vụ hoàn tiền (Pending) cho phần TIỀN THỰC TẾ
                //    bị đảo: Σ allocation được đảo + phần tín dụng ứng trước bị
                //    thu hồi (trở thành nghĩa vụ tiền mặt). CreditRestored của các
                //    đơn đã hủy trước đó không nằm ở đây — đó là trả lại tín
                //    dụng, không phải tiền mặt. Cap LifetimeReversed được kiểm
                //    trong core dưới cùng receipt lock.
                var cashReversed = allocations.Sum(a => a.Amount) + creditToReverse;
                if (cashReversed > 0)
                {
                    var (oblOk, oblMessage) = CreateRefundObligationCore(
                        receipt, cashReversed, orderId: null, incidentId: null,
                        CustomerRefundObligationSources.ReceiptVoid,
                        reason, $"REFUND-OBL-{receipt.Id}", staffId);
                    if (!oblOk)
                    {
                        RollbackOwned(transaction);
                        return (false, oblMessage);
                    }
                }

                // 4) Đánh dấu phiếu thu đã hủy — giữ nguyên lịch sử.
                receipt.Status = CustomerPaymentReceiptStatuses.Voided;
                receipt.VoidedBy = staffId;
                receipt.VoidedAt = now;
                receipt.VoidReason = reason;
                receipt.UpdatedAt = now;

                var finRequest = _context.FinancialRequests.Local
                    .FirstOrDefault(r => r.RequestKey == requestKey)
                    ?? _context.FinancialRequests.First(r => r.RequestKey == requestKey);
                finRequest.Status = "Completed";
                finRequest.ResultEntityId = receipt.Id;
                finRequest.CompletedAt = DateTime.Now;

                _context.SaveChanges();
                transaction.Commit();
                return (true, "Đã hủy phiếu thu và đảo bút toán");
            }
            catch (DbUpdateException)
            {
                RollbackOwned(transaction);
                var committed = _context.FinancialRequests
                    .AsNoTracking()
                    .FirstOrDefault(r => r.RequestKey == requestKey);
                if (committed != null)
                    return ReplayVoidRequest(committed, fingerprint);
                return (false, "Yêu cầu bị trùng, vui lòng thử lại");
            }
            catch (Exception ex)
            {
                RollbackOwned(transaction);
                return (false, $"Lỗi: {ex.Message}");
            }
        }

        /// <summary>Bút toán DEBIT đảo CREDIT gốc khi hủy phân bổ phiếu thu.</summary>
        private CustomerDebtTransaction ApplyDebtReversal(
            CustomerDebt debt,
            decimal amount,
            string reference,
            string description,
            int staffId)
        {
            var now = DateTime.Now;
            var remainingBefore = debt.RemainingAmount;
            var balanceAfter = remainingBefore + amount;

            var linkedOrder = debt.OrderId.HasValue
                ? _context.Orders.FirstOrDefault(o => o.Id == debt.OrderId.Value && !o.IsDeleted)
                : null;

            var transactionRecord = new CustomerDebtTransaction
            {
                CustomerDebtId = debt.Id,
                OrderId = linkedOrder?.Id,
                TransactionType = CustomerDebtTransactionTypes.Debit,
                Amount = amount,
                BalanceAfter = balanceAfter,
                Reference = reference,
                Description = description,
                TransactionDate = now,
                CreatedTime = now,
                CreatedBy = staffId,
                IsDeleted = false
            };
            _context.CustomerDebtTransactions.Add(transactionRecord);

            debt.PaidAmount -= amount;
            debt.PaidDate = null;
            debt.Status = debt.DueDate.Date < now.Date
                ? CustomerDebtStatuses.Overdue
                : debt.PaidAmount > 0 ? CustomerDebtStatuses.PartiallyPaid : CustomerDebtStatuses.Pending;
            debt.UpdatedTime = now;

            // Tính lại trạng thái đơn từ mọi nguồn tiền (COD verified + các khoản
            // nợ cùng OrderId + PaymentReceivedAmount cổng thanh toán).
            if (linkedOrder != null)
                SyncOrderPaymentStatus(linkedOrder, debt, now);

            return transactionRecord;
        }

        // ==================== G2.4 P1: đảo phân bổ theo đơn / khôi phục tín dụng / xóa sổ nợ ====================

        /// <summary>
        /// Đảo các allocation Active thuộc các khoản nợ của MỘT đơn hàng trên một
        /// phiếu thu — KHÔNG đảo toàn bộ phiếu, không đụng allocation đơn khác.
        /// Receipt được khóa UPDLOCK,HOLDLOCK trước khi đọc allocation; tính toán
        /// reversedAmount là nguồn duy nhất cho Refund Obligation (truyền thẳng
        /// vào CreateRefundObligationCore, không tính lại ở nơi khác).
        /// CreditRestored không phát sinh ở đây — đó là nghiệp vụ riêng
        /// (RestoreCreditUsedForDebts) và không phải tiền mặt.
        /// Có thể chạy trong ambient transaction của caller (P3) hoặc tự mở.
        /// </summary>
        public (bool Success, string Message, decimal ReversedAmount) RevertReceiptAllocationsForOrder(
            int receiptId,
            int orderId,
            int? incidentId,
            string reason,
            int staffId)
        {
            if (receiptId <= 0 || orderId <= 0)
                return (false, "Dữ liệu không hợp lệ", 0m);
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
                return (false, "Lý do là bắt buộc (tối đa 500 ký tự)", 0m);
            reason = reason.Trim();

            var ownsTransaction = _context.Database.CurrentTransaction == null;
            var transaction = _context.Database.CurrentTransaction ?? _context.Database.BeginTransaction();
            try
            {
                // Canonical: Customers trước Receipts. Pre-read chỉ để lấy CustomerId.
                var receiptInfo = _context.CustomerPaymentReceipts
                    .AsNoTracking()
                    .Where(r => r.Id == receiptId)
                    .Select(r => new { r.Id, r.CustomerId })
                    .FirstOrDefault();
                if (receiptInfo == null)
                {
                    if (ownsTransaction) RollbackOwned(transaction);
                    return (false, "Phiếu thu không tồn tại", 0m);
                }
                var customerError = LockAndValidateCustomer(receiptInfo.CustomerId);
                if (customerError != null)
                {
                    if (ownsTransaction) RollbackOwned(transaction);
                    return (false, customerError, 0m);
                }

                // Khóa phiếu thu TRƯỚC khi đọc allocation — mọi tính toán
                // reversedAmount đều dựa trên dữ liệu đã lock trong tx này.
                var receipt = _context.CustomerPaymentReceipts
                    .FromSqlRaw("SELECT * FROM CustomerPaymentReceipts WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", receiptId)
                    .FirstOrDefault();
                if (receipt == null)
                {
                    if (ownsTransaction) RollbackOwned(transaction);
                    return (false, "Phiếu thu không tồn tại", 0m);
                }

                var orderDebtIds = _context.CustomerDebts
                    .AsNoTracking()
                    .Where(d => d.OrderId == orderId && !d.IsDeleted)
                    .Select(d => d.Id)
                    .ToList();
                if (orderDebtIds.Count == 0)
                {
                    if (ownsTransaction) transaction.Commit();
                    return (true, "Đơn hàng không có công nợ", 0m);
                }

                // Khóa Orders (asc) rồi Debts (asc) — canonical order.
                var preDebts = _context.CustomerDebts
                    .AsNoTracking()
                    .Where(d => orderDebtIds.Contains(d.Id))
                    .ToList();
                foreach (var oid in preDebts.Where(d => d.OrderId.HasValue)
                             .Select(d => d.OrderId!.Value).Distinct().OrderBy(x => x))
                {
                    _context.Orders
                        .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", oid)
                        .AsNoTracking()
                        .FirstOrDefault();
                }
                var lockedDebts = new Dictionary<int, CustomerDebt>();
                foreach (var debtId in orderDebtIds.OrderBy(x => x))
                {
                    var locked = _context.CustomerDebts
                        .FromSqlRaw("SELECT * FROM CustomerDebts WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", debtId)
                        .FirstOrDefault();
                    if (locked == null || locked.CustomerId != receipt.CustomerId)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
                        return (false, $"Khoản nợ #{debtId} không còn hợp lệ để đảo phân bổ", 0m);
                    }
                    lockedDebts[debtId] = locked;
                }

                var allocations = _context.CustomerReceiptAllocations
                    .Where(a => a.ReceiptId == receipt.Id
                        && a.Status == CustomerReceiptAllocationStatuses.Active
                        && orderDebtIds.Contains(a.CustomerDebtId))
                    .OrderBy(a => a.Id)
                    .ToList();
                if (allocations.Count == 0)
                {
                    if (ownsTransaction) transaction.Commit();
                    return (true, "Không còn phân bổ hiệu lực cho đơn hàng này", 0m);
                }

                var now = DateTime.Now;
                var prefix = incidentId.HasValue ? $"INC-{incidentId}-A" : $"REV-{receipt.Id}-A";
                var reversedTotal = 0m;
                foreach (var allocation in allocations)
                {
                    var debt = lockedDebts[allocation.CustomerDebtId];
                    var reversal = ApplyDebtReversal(
                        debt, allocation.Amount, $"{prefix}{allocation.Id}",
                        $"Đảo phân bổ phiếu thu {receipt.ReceiptCode} theo đơn hàng", staffId);
                    _context.SaveChanges();

                    allocation.Status = CustomerReceiptAllocationStatuses.Reversed;
                    allocation.ReversedAt = now;
                    allocation.ReversedBy = staffId;
                    allocation.ReversalReference = reversal.Reference;
                    _context.SaveChanges();
                    reversedTotal += allocation.Amount;
                }

                if (reversedTotal > 0)
                {
                    var (oblOk, oblMessage) = CreateRefundObligationCore(
                        receipt, reversedTotal, orderId, incidentId,
                        CustomerRefundObligationSources.OrderCancel,
                        reason, $"REFUND-OBL-{receipt.Id}-O{orderId}", staffId);
                    if (!oblOk)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
                        return (false, oblMessage, 0m);
                    }
                }

                if (ownsTransaction) transaction.Commit();
                return (true, "Đã đảo phân bổ phiếu thu theo đơn hàng", reversedTotal);
            }
            catch (DbUpdateException)
            {
                if (ownsTransaction) RollbackOwned(transaction);
                return (false, "Giao dịch bị trùng hoặc vi phạm ràng buộc, vui lòng thử lại", 0m);
            }
            catch (Exception ex)
            {
                if (ownsTransaction) RollbackOwned(transaction);
                return (false, $"Lỗi: {ex.Message}", 0m);
            }
        }

        /// <summary>
        /// Khôi phục Customer Credit đã dùng (CreditUsed) cho các khoản nợ của một
        /// đơn hàng — per-lot, có kiểm tra toàn vẹn liên kết ledger. Mỗi lot:
        /// RestorableAmount = CreditUsed.Amount − Σ CreditRestored đã link
        /// (SourceCreditTransactionId). Tạo DEBIT đảo CREDIT gốc + CreditRestored
        /// + cập nhật số dư account trong cùng transaction.
        /// KHÔNG tạo Refund Obligation — credit quay về tài khoản khách, không
        /// phải tiền mặt phải hoàn.
        /// </summary>
        public (bool Success, string Message, decimal RestoredAmount) RestoreCreditUsedForDebts(
            int orderId,
            int? incidentId,
            string reason,
            int staffId)
        {
            if (orderId <= 0)
                return (false, "Dữ liệu không hợp lệ", 0m);
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
                return (false, "Lý do là bắt buộc (tối đa 500 ký tự)", 0m);
            reason = reason.Trim();

            var debtRows = _context.CustomerDebts
                .AsNoTracking()
                .Where(d => d.OrderId == orderId && !d.IsDeleted)
                .Select(d => new { d.Id, d.CustomerId })
                .ToList();
            if (debtRows.Count == 0)
                return (true, "Đơn hàng không có công nợ", 0m);
            var customerId = debtRows[0].CustomerId;
            if (debtRows.Any(d => d.CustomerId != customerId))
                return (false, "Các khoản nợ của đơn thuộc nhiều khách hàng — cần đối soát", 0m);

            var ownsTransaction = _context.Database.CurrentTransaction == null;
            var transaction = _context.Database.CurrentTransaction ?? _context.Database.BeginTransaction();
            try
            {
                var customerError = LockAndValidateCustomer(customerId);
                if (customerError != null)
                {
                    if (ownsTransaction) RollbackOwned(transaction);
                    return (false, customerError, 0m);
                }
                var creditAccount = EnsureCreditAccount(customerId, staffId);
                // Cache phải khớp ledger trước khi ghi CreditRestored.
                if (SumCreditLedgerBalance(creditAccount.Id) != creditAccount.Balance)
                {
                    _logger.LogWarning(
                        "CustomerCreditAccount {AccountId} (CustomerId={CustomerId}) cache={Cache} khác ledger={Ledger} khi khôi phục tín dụng",
                        creditAccount.Id, customerId, creditAccount.Balance, SumCreditLedgerBalance(creditAccount.Id));
                    if (ownsTransaction) RollbackOwned(transaction);
                    return (false, "Số dư tín dụng không khớp sổ cái, cần đối soát trước khi khôi phục", 0m);
                }

                var orderDebtIds = debtRows.Select(d => d.Id).OrderBy(x => x).ToList();
                var preDebts = _context.CustomerDebts
                    .AsNoTracking()
                    .Where(d => orderDebtIds.Contains(d.Id))
                    .ToList();
                foreach (var oid in preDebts.Where(d => d.OrderId.HasValue)
                             .Select(d => d.OrderId!.Value).Distinct().OrderBy(x => x))
                {
                    _context.Orders
                        .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", oid)
                        .AsNoTracking()
                        .FirstOrDefault();
                }
                var lockedDebts = new Dictionary<int, CustomerDebt>();
                foreach (var debtId in orderDebtIds)
                {
                    var locked = _context.CustomerDebts
                        .FromSqlRaw("SELECT * FROM CustomerDebts WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", debtId)
                        .FirstOrDefault();
                    if (locked == null || locked.CustomerId != customerId)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
                        return (false, $"Khoản nợ #{debtId} không còn hợp lệ để khôi phục tín dụng", 0m);
                    }
                    lockedDebts[debtId] = locked;
                }

                var creditUsedRows = _context.CustomerCreditTransactions
                    .Where(t => t.CustomerDebtId != null
                        && orderDebtIds.Contains(t.CustomerDebtId.Value)
                        && t.TransactionType == CustomerCreditTransactionTypes.CreditUsed
                        && !t.IsDeleted)
                    .OrderBy(t => t.Id)
                    .ToList();
                if (creditUsedRows.Count == 0)
                {
                    if (ownsTransaction) transaction.Commit();
                    return (true, "Không có tín dụng đã dùng cho đơn hàng này", 0m);
                }

                var prefix = incidentId.HasValue ? $"INC-{incidentId}" : $"REV-ORD{orderId}";
                var restoredTotal = 0m;
                var balance = creditAccount.Balance;
                var now = DateTime.Now;

                foreach (var lot in creditUsedRows)
                {
                    // Toàn vẹn liên kết: CreditUsed phải trỏ đúng CREDIT "CRD-{id}".
                    if (lot.DebtTransactionId == null)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
                        return (false, $"Tín dụng #{lot.Id} thiếu liên kết bút toán công nợ — cần đối soát", 0m);
                    }
                    var debtTxn = _context.CustomerDebtTransactions
                        .FirstOrDefault(t => t.Id == lot.DebtTransactionId.Value && !t.IsDeleted);
                    if (debtTxn == null
                        || debtTxn.TransactionType != CustomerDebtTransactionTypes.Credit
                        || debtTxn.Reference != $"CRD-{lot.Id}"
                        || debtTxn.Amount != lot.Amount
                        || debtTxn.CustomerDebtId != lot.CustomerDebtId)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
                        return (false, $"Liên kết sổ cái không nhất quán cho tín dụng #{lot.Id} — cần đối soát", 0m);
                    }
                    var linkCount = _context.CustomerCreditTransactions
                        .Count(t => t.DebtTransactionId == debtTxn.Id
                            && t.TransactionType == CustomerCreditTransactionTypes.CreditUsed
                            && !t.IsDeleted);
                    if (linkCount != 1)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
                        return (false, $"Bút toán công nợ #{debtTxn.Id} có {linkCount} giao dịch tín dụng liên kết — cần đối soát", 0m);
                    }

                    // RestorableAmount per-lot: gốc trừ các CreditRestored đã link.
                    var restoredSum = _context.CustomerCreditTransactions
                        .Where(t => t.SourceCreditTransactionId == lot.Id
                            && t.TransactionType == CustomerCreditTransactionTypes.CreditRestored
                            && !t.IsDeleted)
                        .Sum(t => (decimal?)t.Amount) ?? 0m;
                    var restorable = lot.Amount - restoredSum;
                    if (restorable <= 0)
                        continue; // đã khôi phục đủ — idempotent

                    var debt = lockedDebts[lot.CustomerDebtId!.Value];
                    var reversal = ApplyDebtReversal(
                        debt, restorable, $"{prefix}-D{debt.Id}-C{lot.Id}",
                        $"Khôi phục tín dụng #{lot.Id} theo đơn hàng", staffId);
                    _context.SaveChanges();

                    balance += restorable;
                    _context.CustomerCreditTransactions.Add(new CustomerCreditTransaction
                    {
                        CustomerCreditAccountId = creditAccount.Id,
                        CustomerId = customerId,
                        TransactionType = CustomerCreditTransactionTypes.CreditRestored,
                        Amount = restorable,
                        BalanceAfter = balance,
                        Reference = $"{prefix}-CR{lot.Id}",
                        Description = $"Hoàn tín dụng đã dùng #{lot.Id} — {reason}",
                        CustomerDebtId = debt.Id,
                        DebtTransactionId = reversal.Id,
                        SourceCreditTransactionId = lot.Id,
                        TransactionDate = now,
                        CreatedTime = now,
                        CreatedBy = staffId,
                        IsDeleted = false
                    });
                    _context.SaveChanges();
                    restoredTotal += restorable;
                }

                creditAccount.Balance = balance;
                creditAccount.UpdatedTime = now;
                _context.SaveChanges();

                if (ownsTransaction) transaction.Commit();
                return (true, "Đã khôi phục tín dụng khách hàng", restoredTotal);
            }
            catch (DbUpdateException)
            {
                if (ownsTransaction) RollbackOwned(transaction);
                return (false, "Giao dịch bị trùng hoặc vi phạm ràng buộc, vui lòng thử lại", 0m);
            }
            catch (Exception ex)
            {
                if (ownsTransaction) RollbackOwned(transaction);
                return (false, $"Lỗi: {ex.Message}", 0m);
            }
        }

        /// <summary>
        /// Xóa sổ phần nợ còn lại của một khoản nợ khi hủy đơn (WRITEOFF).
        /// Chỉ tăng ClosedAmount — KHÔNG đụng PaidAmount, không sửa/xóa ledger cũ.
        /// Bút toán WRITEOFF append-only với reference "INC-CLOSE-{incidentId}-D{debtId}".
        /// Khoản nợ chuyển Status=Cancelled — không thể điều chỉnh mở lại.
        /// </summary>
        public (bool Success, string Message) CloseDebtForCancelledOrder(
            int debtId,
            int incidentId,
            int staffId)
        {
            if (debtId <= 0 || incidentId <= 0)
                return (false, "Dữ liệu không hợp lệ");

            var preDebt = _context.CustomerDebts
                .AsNoTracking()
                .Where(d => d.Id == debtId && !d.IsDeleted)
                .Select(d => new { d.Id, d.CustomerId })
                .FirstOrDefault();
            if (preDebt == null)
                return (false, "Công nợ không tồn tại");

            var ownsTransaction = _context.Database.CurrentTransaction == null;
            var transaction = _context.Database.CurrentTransaction ?? _context.Database.BeginTransaction();
            try
            {
                var customerError = LockAndValidateCustomer(preDebt.CustomerId);
                if (customerError != null)
                {
                    if (ownsTransaction) RollbackOwned(transaction);
                    return (false, customerError);
                }

                var debt = _context.CustomerDebts
                    .FromSqlRaw("SELECT * FROM CustomerDebts WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", debtId)
                    .FirstOrDefault();
                if (debt == null)
                {
                    if (ownsTransaction) RollbackOwned(transaction);
                    return (false, "Công nợ không tồn tại");
                }

                var reference = $"INC-CLOSE-{incidentId}-D{debtId}";
                var alreadyClosed = _context.CustomerDebtTransactions
                    .Any(t => t.Reference == reference && !t.IsDeleted);
                if (alreadyClosed)
                {
                    if (ownsTransaction) transaction.Commit();
                    return (true, "Công nợ đã được xóa sổ trước đó");
                }
                if (debt.Status == CustomerDebtStatuses.Cancelled)
                {
                    if (ownsTransaction) transaction.Commit();
                    return (true, "Công nợ đã xóa sổ trước đó");
                }

                var remaining = debt.RemainingAmount;
                if (remaining <= 0)
                {
                    if (ownsTransaction) transaction.Commit();
                    return (true, "Công nợ không còn dư nợ");
                }

                var now = DateTime.Now;
                _context.CustomerDebtTransactions.Add(new CustomerDebtTransaction
                {
                    CustomerDebtId = debt.Id,
                    OrderId = debt.OrderId,
                    TransactionType = CustomerDebtTransactionTypes.WriteOff,
                    Amount = remaining,
                    BalanceAfter = 0m,
                    Reference = reference,
                    Description = $"Xóa sổ nợ còn lại khi hủy đơn (incident #{incidentId})",
                    TransactionDate = now,
                    CreatedTime = now,
                    CreatedBy = staffId,
                    IsDeleted = false
                });

                debt.ClosedAmount += remaining;
                debt.Status = CustomerDebtStatuses.Cancelled;
                debt.UpdatedTime = now;
                _context.SaveChanges();

                if (ownsTransaction) transaction.Commit();
                return (true, "Đã xóa sổ công nợ");
            }
            catch (DbUpdateException)
            {
                if (ownsTransaction) RollbackOwned(transaction);
                return (false, "Giao dịch bị trùng, vui lòng thử lại");
            }
            catch (Exception ex)
            {
                if (ownsTransaction) RollbackOwned(transaction);
                return (false, $"Lỗi: {ex.Message}");
            }
        }

        /// <summary>
        /// CONTRACT (G2.4): private — chỉ gọi từ các reversal path BÊN TRONG
        /// CustomerDebtService, SAU KHI CustomerPaymentReceipt đã được khóa
        /// UPDLOCK,HOLDLOCK và allocations đã đọc lại trong CÙNG transaction.
        /// <paramref name="amount"/> phải là output của reversal computation
        /// thực hiện sau receipt lock — caller không được truyền số tiền tùy ý
        /// từ nguồn khác; method này KHÔNG tự tính lại reversedAmount.
        /// Bắt buộc ambient transaction; kiểm LifetimeReversed cap dưới cùng
        /// receipt lock trước khi insert.
        /// </summary>
        private (bool Success, string Message) CreateRefundObligationCore(
            CustomerPaymentReceipt receipt,
            decimal amount,
            int? orderId,
            int? incidentId,
            string source,
            string reason,
            string reference,
            int staffId)
        {
            if (_context.Database.CurrentTransaction == null)
                throw new InvalidOperationException(
                    "CreateRefundObligationCore yêu cầu ambient transaction — phải gọi sau receipt lock trong cùng transaction.");
            if (amount <= 0)
                return (true, "Không phát sinh nghĩa vụ hoàn tiền");

            // Idempotent: nghĩa vụ cho (receipt, order) đã tồn tại → không tạo trùng.
            var exists = _context.CustomerRefundObligations
                .Any(o => o.ReceiptId == receipt.Id && o.OrderId == orderId && !o.IsDeleted);
            if (exists)
                return (true, "Nghĩa vụ hoàn tiền đã được ghi nhận trước đó");

            // Đọc lại TotalAmount + LifetimeReversed dưới cùng receipt lock/tx.
            // LifetimeReversed = Σ Amount MỌI status (kể cả Exempted).
            var totalAmount = _context.CustomerPaymentReceipts
                .Where(r => r.Id == receipt.Id)
                .Select(r => r.TotalAmount)
                .FirstOrDefault();
            var lifetimeReversed = _context.CustomerRefundObligations
                .Where(o => o.ReceiptId == receipt.Id && !o.IsDeleted)
                .Sum(o => (decimal?)o.Amount) ?? 0m;

            if (lifetimeReversed + amount > totalAmount)
            {
                _logger.LogWarning(
                    "Refund obligation vượt cap: ReceiptId={ReceiptId} LifetimeReversed={Lifetime} New={New} Total={Total} OrderId={OrderId}",
                    receipt.Id, lifetimeReversed, amount, totalAmount, orderId);
                return (false, "Nghĩa vụ hoàn tiền vượt tổng tiền phiếu thu — cần đối soát trước khi ghi nhận");
            }

            _context.CustomerRefundObligations.Add(new CustomerRefundObligation
            {
                ReceiptId = receipt.Id,
                OrderId = orderId,
                IncidentId = incidentId,
                Source = source,
                CustomerId = receipt.CustomerId,
                Amount = amount,
                PaymentMethod = receipt.PaymentMethod,
                Status = CustomerRefundObligationStatuses.Pending,
                Reason = reason,
                Reference = reference,
                CreatedBy = staffId,
                CreatedAt = DateTime.Now,
                IsDeleted = false
            });
            // Persist trong ambient transaction — caller commit sau khi mọi
            // allocation/debt reversal đã ghi; rollback sẽ gỡ nghĩa vụ này.
            _context.SaveChanges();
            return (true, "Đã ghi nhận nghĩa vụ hoàn tiền");
        }

        /// <summary>
        /// Phần còn lại chưa bị dùng của một lot tín dụng (CreditReceived/CreditRestored/
        /// CreditAdjusted+), theo mô hình FIFO: tiền ra (CreditUsed/CreditAdjusted−)
        /// trừ vào lot cũ nhất trước. Trả về số tiền còn khả dụng của lot.
        /// </summary>
        private decimal GetCreditLotRemaining(int accountId, int txnId)
        {
            var txns = _context.CustomerCreditTransactions
                .AsNoTracking()
                .Where(t => t.CustomerCreditAccountId == accountId && !t.IsDeleted)
                .OrderBy(t => t.Id)
                .ToList();

            var target = txns.FirstOrDefault(t => t.Id == txnId);
            if (target == null)
                return 0m;

            decimal totalOut = 0m;
            foreach (var t in txns)
            {
                var signed = t.TransactionType == CustomerCreditTransactionTypes.CreditUsed
                    ? -t.Amount
                    : t.TransactionType == CustomerCreditTransactionTypes.CreditAdjusted
                        ? t.Amount
                        : t.Amount;
                if (signed < 0) totalOut += -signed;
            }

            // Lot target chỉ bị trừ sau khi mọi lot dương trước nó cạn (FIFO).
            decimal prefixBefore = 0m;
            foreach (var t in txns)
            {
                if (t.Id == txnId) break;
                var s = t.TransactionType == CustomerCreditTransactionTypes.CreditUsed
                    ? -t.Amount
                    : t.TransactionType == CustomerCreditTransactionTypes.CreditAdjusted
                        ? t.Amount
                        : t.Amount;
                if (s > 0) prefixBefore += s;
            }

            return Math.Max(0m, Math.Min(target.Amount, prefixBefore + target.Amount - totalOut));
        }

        private static string ComputeVoidFingerprint(int receiptId, string reason)
        {
            var raw = $"VoidReceipt|{receiptId}|{reason.Trim()}";
            return Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
        }

        /// <summary>Replay kết quả VoidReceipt: cùng fingerprint → báo đã hủy; khác → từ chối.</summary>
        private (bool Success, string Message) ReplayVoidRequest(FinancialRequest stored, string fingerprint)
        {
            if (!string.Equals(stored.RequestFingerprint, fingerprint, StringComparison.Ordinal))
                return (false, "IdempotencyKey đã được dùng với dữ liệu khác");
            if (!string.Equals(stored.RequestType, "VoidReceipt", StringComparison.Ordinal) ||
                stored.ResultEntityId == null)
                return (false, "Yêu cầu đang được xử lý, vui lòng thử lại sau");
            return (true, "Phiếu thu đã được hủy trước đó");
        }

        /// <summary>Số dư tín dụng + ledger để UI/đối soát hiển thị.</summary>
        public CustomerCreditInfo GetCustomerCreditInfo(int customerId)
        {
            var account = _context.CustomerCreditAccounts
                .AsNoTracking()
                .FirstOrDefault(a => a.CustomerId == customerId && !a.IsDeleted);
            var ledgerBalance = account == null ? 0m : SumCreditLedgerBalance(account.Id);
            return new CustomerCreditInfo
            {
                CustomerId = customerId,
                HasAccount = account != null,
                Balance = account?.Balance ?? 0m,
                LedgerBalance = ledgerBalance
            };
        }

        /// <summary>Lịch sử sổ tín dụng của khách, mới nhất trước.</summary>
        public List<CustomerCreditTransaction> ListCustomerCreditTransactions(
            int customerId, int page, int pageSize, out int totalCount)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 200);

            var query = _context.CustomerCreditTransactions
                .AsNoTracking()
                .Where(t => t.CustomerId == customerId && !t.IsDeleted);
            totalCount = query.Count();
            return query.OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.Id)
                .Skip((page - 1) * pageSize).Take(pageSize).ToList();
        }

        /// <summary>
        /// Đối soát cache vs ledger cho toàn bộ account — phục vụ báo cáo/điều chỉnh
        /// có chứng cứ. Không tự sửa số dư.
        /// </summary>
        public List<CustomerCreditMismatch> GetCreditBalanceMismatches()
        {
            var accounts = _context.CustomerCreditAccounts
                .AsNoTracking()
                .Where(a => !a.IsDeleted)
                .ToList();
            if (accounts.Count == 0)
                return new List<CustomerCreditMismatch>();

            var accountIds = accounts.Select(a => a.Id).ToList();
            var ledgerSums = _context.CustomerCreditTransactions
                .AsNoTracking()
                .Where(t => accountIds.Contains(t.CustomerCreditAccountId) && !t.IsDeleted)
                .GroupBy(t => t.CustomerCreditAccountId)
                .Select(g => new
                {
                    AccountId = g.Key,
                    Ledger = g.Sum(t => (decimal?)(t.TransactionType == CustomerCreditTransactionTypes.CreditUsed
                        ? -t.Amount : t.Amount)) ?? 0m
                })
                .ToDictionary(x => x.AccountId, x => x.Ledger);

            return accounts
                .Where(a => (ledgerSums.GetValueOrDefault(a.Id)) != a.Balance)
                .Select(a => new CustomerCreditMismatch
                {
                    CustomerId = a.CustomerId,
                    AccountId = a.Id,
                    Balance = a.Balance,
                    LedgerBalance = ledgerSums.GetValueOrDefault(a.Id)
                })
                .ToList();
        }

        /// <summary>
        /// Khóa Customers (UPDLOCK,HOLDLOCK) và xác thực role khách hàng.
        /// Trả null nếu hợp lệ; caller chịu trách nhiệm rollback khi có lỗi.
        /// </summary>
        private string? LockAndValidateCustomer(int customerId)
        {
            var lockedCustomer = _context.Customers
                .FromSqlRaw("SELECT * FROM Customers WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", customerId)
                .AsNoTracking()
                .FirstOrDefault();
            if (lockedCustomer == null)
                return "Khách hàng không tồn tại";

            var customer = _context.Customers
                .Include(c => c.RoleEntity)
                .FirstOrDefault(c => c.Id == customerId);
            var customerRole = customer?.RoleEntity?.Name ?? customer?.Role;
            if (!string.Equals(customerRole, CustomerRoles.Customer, StringComparison.OrdinalIgnoreCase))
                return "Chỉ thao tác với tài khoản khách hàng";
            return null;
        }

        /// <summary>
        /// Đảm bảo CustomerCreditAccount tồn tại và đang được khóa (UPDLOCK,HOLDLOCK).
        /// Gọi SAU customer lock — cùng khách được serialize nên không race tạo trùng;
        /// index duy nhất CustomerId là rào chắn cuối.
        /// </summary>
        private CustomerCreditAccount EnsureCreditAccount(int customerId, int staffId)
        {
            var account = _context.CustomerCreditAccounts
                .FromSqlRaw("SELECT * FROM CustomerCreditAccounts WITH (UPDLOCK, HOLDLOCK) WHERE CustomerId = {0} AND IsDeleted = 0", customerId)
                .FirstOrDefault();
            if (account != null)
                return account;

            var created = new CustomerCreditAccount
            {
                CustomerId = customerId,
                Balance = 0m,
                CreatedBy = staffId,
                CreatedTime = DateTime.Now,
                IsDeleted = false
            };
            _context.CustomerCreditAccounts.Add(created);
            _context.SaveChanges();
            return created;
        }

        /// <summary>Σ ledger tín dụng: CreditReceived/CreditRestored/Adjusted(+) − CreditUsed.</summary>
        private decimal SumCreditLedgerBalance(int accountId)
        {
            return _context.CustomerCreditTransactions
                .Where(t => t.CustomerCreditAccountId == accountId && !t.IsDeleted)
                .Sum(t => (decimal?)(t.TransactionType == CustomerCreditTransactionTypes.CreditUsed
                    ? -t.Amount : t.Amount)) ?? 0m;
        }

        /// <summary>
        /// Khoản nợ chỉ "xác minh được" khi ledger có DEBIT mở đầu và
        /// Σ(DEBIT−CREDIT) khớp DebtAmount−PaidAmount. Chặn dữ liệu legacy
        /// không có lịch sử (vd: công nợ mồ côi) nhận tiền.
        /// </summary>
        private HashSet<int> GetLedgerVerifiableDebtIds(IEnumerable<CustomerDebt> debts)
        {
            var list = debts.ToList();
            var result = new HashSet<int>();
            if (list.Count == 0)
                return result;

            var ids = list.Select(d => d.Id).ToList();
            var stats = _context.CustomerDebtTransactions
                .AsNoTracking()
                .Where(t => ids.Contains(t.CustomerDebtId) && !t.IsDeleted)
                .GroupBy(t => t.CustomerDebtId)
                .Select(g => new
                {
                    DebtId = g.Key,
                    HasDebit = g.Any(t => t.TransactionType == CustomerDebtTransactionTypes.Debit),
                    Net = g.Sum(t => (decimal?)(t.TransactionType == CustomerDebtTransactionTypes.Debit
                        ? t.Amount : -t.Amount)) ?? 0m
                })
                .ToDictionary(x => x.DebtId);

            foreach (var debt in list)
            {
                if (stats.TryGetValue(debt.Id, out var stat) &&
                    stat.HasDebit &&
                    stat.Net == debt.DebtAmount - debt.PaidAmount - debt.ClosedAmount)
                    result.Add(debt.Id);
            }
            return result;
        }

        public List<CustomerPaymentReceipt> ListPaymentReceipts(
            int? customerId,
            int page,
            int pageSize,
            out int totalCount)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 200);

            var query = _context.CustomerPaymentReceipts.AsNoTracking().AsQueryable();
            if (customerId.HasValue)
                query = query.Where(r => r.CustomerId == customerId.Value);

            var receipts = query.OrderByDescending(r => r.CreatedAt).ToList();

            var customerIds = receipts.Select(r => r.CustomerId).Distinct().ToList();
            var customers = _context.Customers.AsNoTracking()
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.CustomerName })
                .ToDictionary(c => c.Id);
            foreach (var receipt in receipts)
                receipt.CustomerName = customers.GetValueOrDefault(receipt.CustomerId)?.CustomerName;

            totalCount = receipts.Count;
            return receipts.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        }

        public CustomerPaymentReceipt? GetPaymentReceipt(int receiptId)
        {
            var receipt = _context.CustomerPaymentReceipts
                .AsNoTracking()
                .Include(r => r.Allocations)
                .FirstOrDefault(r => r.Id == receiptId);
            if (receipt == null)
                return null;

            var customer = _context.Customers.AsNoTracking()
                .Where(c => c.Id == receipt.CustomerId)
                .Select(c => new { c.CustomerName })
                .FirstOrDefault();
            receipt.CustomerName = customer?.CustomerName;
            return receipt;
        }

        public List<CustomerDebt> ListOpenDebtsForCustomer(int customerId)
        {
            var debts = _context.CustomerDebts
                .AsNoTracking()
                .Where(d => d.CustomerId == customerId && !d.IsDeleted
                    && d.DebtAmount - d.PaidAmount - d.ClosedAmount > 0)
                .OrderBy(d => d.CreatedTime)
                .ThenBy(d => d.Id)
                .ToList();
            // Chỉ hiển thị khoản nợ có ledger xác minh được — khoản legacy
            // không có lịch sử sẽ bị từ chối khi phân bổ nên không đưa vào form.
            var verifiable = GetLedgerVerifiableDebtIds(debts);
            return debts.Where(d => verifiable.Contains(d.Id)).ToList();
        }

        public Dictionary<int, (decimal Total, int Count)> GetReceiptAllocationSummaries(IEnumerable<int> receiptIds)
        {
            var ids = receiptIds.Distinct().ToList();
            if (ids.Count == 0)
                return new Dictionary<int, (decimal, int)>();

            return _context.CustomerReceiptAllocations
                .AsNoTracking()
                .Where(a => ids.Contains(a.ReceiptId) && a.Status == CustomerReceiptAllocationStatuses.Active)
                .GroupBy(a => a.ReceiptId)
                .Select(g => new { ReceiptId = g.Key, Total = g.Sum(a => a.Amount), Count = g.Count() })
                .ToDictionary(x => x.ReceiptId, x => (x.Total, x.Count));
        }

        public List<CustomerDebt> GetDebtsByIds(IEnumerable<int> debtIds)
        {
            var ids = debtIds.Distinct().ToList();
            if (ids.Count == 0)
                return new List<CustomerDebt>();
            return _context.CustomerDebts.AsNoTracking().Where(d => ids.Contains(d.Id)).ToList();
        }

        public (bool Success, string Message) HandleDebtException(
            int exceptionId,
            string? resolutionNotes,
            int reviewedBy)
        {
            if (!DebtException.IsValidResolutionNote(resolutionNotes))
                return (false, $"Ghi chú giải quyết phải có ít nhất {DebtException.MinResolutionNoteLength} ký tự.");

            var exception = _debtExceptionDAL.GetById(exceptionId);
            if (exception == null)
                return (false, "Ngoại lệ không tồn tại");

            if (exception.Status == DebtExceptionStatuses.Resolved)
                return (false, "Ngoại lệ đã được giải quyết");

            exception.Status = DebtExceptionStatuses.Resolved;
            exception.ReviewedBy = reviewedBy;
            exception.ReviewedAt = DateTime.Now;
            exception.ResolutionNotes = resolutionNotes!.Trim();
            exception.UpdatedTime = DateTime.Now;

            if (!_debtExceptionDAL.Update(exception))
                return (false, "Không thể cập nhật ngoại lệ");

            return (true, "Giải quyết ngoại lệ thành công");
        }

        public List<DebtExceptionListItem> GetExceptions(
            int page,
            int pageSize,
            string? status,
            string? exceptionType,
            out int totalCount)
        {
            var items = _debtExceptionDAL.GetExceptionPage(page, pageSize, out totalCount, status, exceptionType);
            foreach (var item in items)
                item.OrderCode ??= OrderStatusLabels.FormatOrderCode(item.OrderId);
            return items;
        }

        public DebtExceptionListItem? GetExceptionDetails(int exceptionId)
        {
            var item = _debtExceptionDAL.GetListItemById(exceptionId);
            if (item != null)
                item.OrderCode ??= OrderStatusLabels.FormatOrderCode(item.OrderId);
            return item;
        }

        public List<DebtException> GetExceptionsByOrder(int orderId)
        {
            return _debtExceptionDAL.GetByOrderId(orderId);
        }

        public List<CustomerDebt> ListDebts(
            int? customerId,
            string? search,
            string? status,
            int page,
            int pageSize,
            out int totalCount,
            out decimal totalRemaining,
            out int overdueCount)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 200);

            var query = _context.CustomerDebts
                .AsNoTracking()
                .Where(d => !d.IsDeleted);

            if (customerId.HasValue)
                query = query.Where(d => d.CustomerId == customerId.Value);

            var debts = query.OrderBy(d => d.DueDate).ToList();

            var customerIds = debts.Select(d => d.CustomerId).Distinct().ToList();
            var customers = _context.Customers
                .AsNoTracking()
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.CustomerName, c.Phone })
                .ToDictionary(c => c.Id);

            foreach (var debt in debts)
            {
                var customer = customers.GetValueOrDefault(debt.CustomerId);
                debt.CustomerName = customer?.CustomerName;
                debt.CustomerPhone = customer?.Phone;
            }

            // Lọc từ khóa/trạng thái hiệu lực trong bộ nhớ: cần tên/SĐT khách và
            // trạng thái "Overdue" tính theo ngày — không phải cột lưu trữ.
            var filtered = debts.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                filtered = filtered.Where(d =>
                    (d.CustomerName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (d.CustomerPhone?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (d.OrderCode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    d.CustomerId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(status))
                filtered = filtered.Where(d => string.Equals(d.EffectiveStatus, status.Trim(), StringComparison.OrdinalIgnoreCase));

            var result = filtered.ToList();

            totalCount = result.Count;
            totalRemaining = result.Sum(d => d.RemainingAmount);
            overdueCount = result.Count(d => d.IsOverdue);

            return result.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        }

        public List<CustomerDebtTransaction> ListDebtTransactions(int debtId)
        {
            return _context.CustomerDebtTransactions
                .AsNoTracking()
                .Where(t => t.CustomerDebtId == debtId && !t.IsDeleted)
                .OrderBy(t => t.TransactionDate)
                .ThenBy(t => t.Id)
                .ToList();
        }

        public CustomerDebt? GetDebtByOrderId(int orderId)
        {
            return _context.CustomerDebts
                .AsNoTracking()
                .FirstOrDefault(d => d.OrderId == orderId && !d.IsDeleted);
        }

        public bool DebtExistsForOrder(int orderId)
        {
            return _context.CustomerDebts.Any(d => d.OrderId == orderId && !d.IsDeleted);
        }

        // CODReceipts đã Verified là nguồn tiền thu authoritative cho đơn COD:
        // khi tổng phiếu đủ FinalAmount thì đơn phải hiển thị đã thanh toán.
        private void MarkCodOrderPaid(int orderId)
        {
            _context.Orders
                .Where(o => o.Id == orderId && !o.IsDeleted && o.PaymentStatus != OrderPaymentStatuses.Paid)
                .ExecuteUpdate(s => s
                    .SetProperty(o => o.PaymentStatus, OrderPaymentStatuses.Paid)
                    .SetProperty(o => o.PaidAt, DateTime.Now));
        }

        private void AddDebtException(
            int orderId,
            string exceptionType,
            string description,
            decimal totalAmount,
            decimal discountAmount,
            decimal finalAmount,
            int? voucherId,
            string? voucherCode)
        {
            // Idempotent: cùng loại ngoại lệ cho một đơn chỉ ghi một lần
            var alreadyFlagged = _context.DebtExceptions.Local
                    .Any(e => e.OrderId == orderId && e.ExceptionType == exceptionType)
                || _context.DebtExceptions
                    .Any(e => e.OrderId == orderId && e.ExceptionType == exceptionType);
            if (alreadyFlagged)
                return;

            _context.DebtExceptions.Add(new DebtException
            {
                OrderId = orderId,
                ExceptionType = exceptionType,
                OrderCode = OrderStatusLabels.FormatOrderCode(orderId),
                TotalAmount = totalAmount,
                DiscountAmount = discountAmount,
                FinalAmount = finalAmount,
                VoucherId = voucherId,
                VoucherCode = voucherCode,
                Description = description,
                DetectedAt = DateTime.Now,
                Status = DebtExceptionStatuses.Pending,
                CreatedTime = DateTime.Now
            });
        }
    }
}
