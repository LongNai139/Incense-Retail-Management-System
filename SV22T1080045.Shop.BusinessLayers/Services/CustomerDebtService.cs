using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class CustomerDebtService : ICustomerDebtService
    {
        private readonly IDebtExceptionDAL _debtExceptionDAL;
        private readonly ShopDbContext _context;

        public CustomerDebtService(
            IDebtExceptionDAL debtExceptionDAL,
            ShopDbContext context)
        {
            _debtExceptionDAL = debtExceptionDAL;
            _context = context;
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

                if (order.CustomerId <= 0)
                    return (false, "Đơn hàng không gắn khách hàng, không thể tạo công nợ", null);

                // Kiểm tra PaymentStatus - không tạo debt nếu đã thanh toán
                if (order.PaymentStatus == OrderPaymentStatuses.Paid ||
                    order.PaymentStatus == OrderPaymentStatuses.Failed ||
                    order.PaymentStatus == OrderPaymentStatuses.PendingVerification)
                    return (false, "Đơn hàng đã thanh toán hoặc đang chờ xác minh", null);

                // Kiểm tra nếu CustomerDebt đã tồn tại (đọc trong cùng transaction)
                if (_context.CustomerDebts.Any(d => d.OrderId == orderId && !d.IsDeleted))
                    return (false, "Công nợ cho đơn hàng này đã tồn tại", null);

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
                    OrderCode = $"TH{orderId:D6}",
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
                transaction.Rollback();
                return (false, "Công nợ cho đơn hàng này đã tồn tại hoặc dữ liệu bị trùng", null);
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return (false, $"Lỗi: {ex.Message}", null);
            }
        }

        public (bool Success, string Message, CustomerDebt? Debt) CreateManualDebt(
            int customerId,
            decimal debtAmount,
            DateTime dueDate,
            string? orderCode = null,
            string? notes = null,
            int? staffId = null)
        {
            if (customerId <= 0 || debtAmount <= 0)
                return (false, "Dữ liệu không hợp lệ", null);

            using var transaction = _context.Database.BeginTransaction();

            try
            {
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
                _context.SaveChanges();

                transaction.Commit();
                return (true, "Tạo công nợ thủ công thành công", debt);
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return (false, $"Lỗi: {ex.Message}", null);
            }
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
                    OrderCode = $"TH{orderId:D6}",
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
                transaction.Rollback();
                return (false, "Công nợ cho đơn hàng này đã tồn tại hoặc dữ liệu bị trùng", null);
            }
            catch (Exception ex)
            {
                transaction.Rollback();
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
                    transaction.Rollback();
                    return (false, "Công nợ không tồn tại");
                }

                var newDebtAmount = debt.DebtAmount + adjustmentAmount;
                if (newDebtAmount < 0)
                {
                    transaction.Rollback();
                    return (false, "Số nợ không thể âm");
                }

                var balanceAfter = newDebtAmount - debt.PaidAmount;
                if (balanceAfter < 0)
                {
                    transaction.Rollback();
                    return (false, "Số dư nợ không thể âm sau điều chỉnh");
                }

                var now = DateTime.Now;
                debt.DebtAmount = newDebtAmount;
                debt.Notes = string.IsNullOrEmpty(debt.Notes)
                    ? $"Điều chỉnh: {reason.Trim()}"
                    : $"{debt.Notes} | Điều chỉnh: {reason.Trim()}";
                debt.Status = balanceAfter == 0 ? CustomerDebtStatuses.Paid :
                              debt.DueDate.Date < now.Date ? CustomerDebtStatuses.Overdue :
                              debt.PaidAmount > 0 ? CustomerDebtStatuses.PartiallyPaid : CustomerDebtStatuses.Pending;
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
                transaction.Rollback();
                return (false, "Giao dịch điều chỉnh bị trùng, vui lòng thử lại");
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return (false, $"Lỗi: {ex.Message}");
            }
        }

        public (bool Success, string Message) ProcessDebtPayment(
            int debtId,
            decimal paymentAmount,
            int? staffId = null,
            string? reference = null)
        {
            if (paymentAmount <= 0 || paymentAmount != decimal.Truncate(paymentAmount))
                return (false, "Số tiền thanh toán phải là số nguyên dương (VND)");

            reference = string.IsNullOrWhiteSpace(reference) ? $"PAY-{Guid.NewGuid():N}" : reference.Trim();

            using var transaction = _context.Database.BeginTransaction();

            try
            {
                var debt = _context.CustomerDebts
                    .FromSqlRaw("SELECT * FROM CustomerDebts WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", debtId)
                    .FirstOrDefault();

                if (debt == null)
                {
                    transaction.Rollback();
                    return (false, "Công nợ không tồn tại");
                }

                var remainingBefore = debt.RemainingAmount;
                if (paymentAmount > remainingBefore)
                {
                    transaction.Rollback();
                    return (false, "Số tiền thanh toán vượt số dư nợ");
                }

                // Idempotency: cùng debt + reference CREDIT đã ghi nhận thì coi như thành công
                var alreadyApplied = _context.CustomerDebtTransactions
                    .Any(t => t.CustomerDebtId == debtId && t.TransactionType == CustomerDebtTransactionTypes.Credit &&
                              t.Reference == reference && !t.IsDeleted);
                if (alreadyApplied)
                {
                    transaction.Commit();
                    return (true, "Giao dịch đã được ghi nhận trước đó");
                }

                var balanceAfter = remainingBefore - paymentAmount;
                var now = DateTime.Now;

                _context.CustomerDebtTransactions.Add(new CustomerDebtTransaction
                {
                    CustomerDebtId = debtId,
                    OrderId = debt.OrderId,
                    TransactionType = CustomerDebtTransactionTypes.Credit,
                    Amount = paymentAmount,
                    BalanceAfter = balanceAfter,
                    Reference = reference,
                    Description = "Thanh toán công nợ",
                    TransactionDate = now,
                    CreatedTime = now,
                    CreatedBy = staffId,
                    IsDeleted = false
                });

                debt.PaidAmount += paymentAmount;
                debt.PaidDate = balanceAfter == 0 ? now : debt.PaidDate;
                debt.Status = balanceAfter == 0 ? CustomerDebtStatuses.Paid :
                              debt.DueDate.Date < now.Date ? CustomerDebtStatuses.Overdue :
                              debt.PaidAmount > 0 ? CustomerDebtStatuses.PartiallyPaid : CustomerDebtStatuses.Pending;
                debt.UpdatedTime = now;

                // Đồng bộ trạng thái thanh toán của đơn liên quan (port từ WarehouseDAL cũ)
                if (debt.OrderId.HasValue)
                {
                    var order = _context.Orders
                        .FirstOrDefault(o => o.Id == debt.OrderId.Value && !o.IsDeleted);
                    if (order != null)
                    {
                        if (balanceAfter == 0)
                        {
                            order.PaymentStatus = OrderPaymentStatuses.Paid;
                            order.PaidAt = now;
                        }
                        else if (order.PaymentStatus == OrderPaymentStatuses.Unpaid)
                        {
                            order.PaymentStatus = OrderPaymentStatuses.PartiallyPaid;
                        }
                    }
                }

                _context.SaveChanges();
                transaction.Commit();
                return (true, "Thanh toán công nợ thành công");
            }
            catch (DbUpdateException)
            {
                transaction.Rollback();
                return (false, "Giao dịch thanh toán bị trùng, vui lòng thử lại");
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return (false, $"Lỗi: {ex.Message}");
            }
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
                item.OrderCode ??= $"TH{item.OrderId:D6}";
            return items;
        }

        public DebtExceptionListItem? GetExceptionDetails(int exceptionId)
        {
            var item = _debtExceptionDAL.GetListItemById(exceptionId);
            if (item != null)
                item.OrderCode ??= $"TH{item.OrderId:D6}";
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
            _context.DebtExceptions.Add(new DebtException
            {
                OrderId = orderId,
                ExceptionType = exceptionType,
                OrderCode = $"TH{orderId:D6}",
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
