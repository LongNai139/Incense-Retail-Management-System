using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Tài chính đối tác Phase 3. Sổ công nợ append-only: mọi phát sinh/thanh toán/
    /// điều chỉnh/đảo đều là PartnerDebtEntry có dấu — số dư = SUM(Amount).
    /// Khóa bản ghi Partners (UPDLOCK, HOLDLOCK) trong transaction để serialize
    /// các thao tác tiền trên cùng một đối tác.
    /// </summary>
    public class PartnerFinanceService : IPartnerFinanceService
    {
        private static readonly CultureInfo VndCulture = CultureInfo.GetCultureInfo("vi-VN");

        private readonly ShopDbContext _context;
        private readonly IPartnerEmailNotifier? _email;

        public PartnerFinanceService(ShopDbContext context, IPartnerEmailNotifier? emailNotifier = null)
        {
            _context = context;
            _email = emailNotifier;
        }

        // ================= HÓA ĐƠN =================

        public List<PartnerInvoice> ListInvoices(int? partnerId = null, int? status = null,
            DateTime? from = null, DateTime? to = null)
        {
            var q = _context.PartnerInvoices.AsNoTracking()
                .Include(i => i.Partner)
                .Include(i => i.Order)
                .Where(i => !i.IsDeleted);
            if (partnerId is > 0) q = q.Where(i => i.PartnerId == partnerId);
            if (status.HasValue) q = q.Where(i => i.Status == status.Value);
            if (from.HasValue) q = q.Where(i => i.InvoiceDate >= from.Value);
            if (to.HasValue) q = q.Where(i => i.InvoiceDate < to.Value);
            return q.OrderByDescending(i => i.Id).Take(500).ToList();
        }

        public PartnerInvoice? GetInvoice(int id) =>
            _context.PartnerInvoices.AsNoTracking()
                .Include(i => i.Partner)
                .Include(i => i.Order)
                .Include(i => i.Details)
                .FirstOrDefault(i => i.Id == id && !i.IsDeleted);

        public List<PartnerInvoiceableOrder> ListInvoiceableOrders(int? partnerId = null)
        {
            var invoicedOrderIds = _context.PartnerInvoices.AsNoTracking()
                .Where(i => !i.IsDeleted && i.Status != PartnerInvoiceStatuses.Cancelled)
                .Select(i => i.OrderId);
            var q = _context.Orders.AsNoTracking()
                .Where(o => !o.IsDeleted
                    && o.PartnerId != null
                    && o.Status == OrderStatuses.Completed
                    && o.DeliveredAt != null
                    && !invoicedOrderIds.Contains(o.Id));
            if (partnerId is > 0) q = q.Where(o => o.PartnerId == partnerId);
            return q.OrderByDescending(o => o.Id).Take(200)
                .Select(o => new PartnerInvoiceableOrder
                {
                    OrderId = o.Id,
                    OrderDate = o.OrderDate,
                    DeliveredAt = o.DeliveredAt,
                    ShippingName = o.ShippingName,
                    TotalAmount = o.FinalAmount,
                    ItemCount = o.OrderDetails.Sum(d => d.Quantity)
                }).ToList();
        }

        public PartnerFinanceResult CreateInvoice(int orderId, string? note, int actorId, string? idempotencyKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

            // Idempotent: trả kết quả đã tạo trước đó nếu request lặp
            if (key != null)
            {
                var dup = _context.PartnerInvoices.AsNoTracking()
                    .Where(i => i.IdempotencyKey == key && !i.IsDeleted)
                    .Select(i => i.Id).FirstOrDefault();
                if (dup > 0) return PartnerFinanceResult.Ok("Hóa đơn đã được tạo trước đó.", dup);
            }

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var order = _context.Orders
                    .Include(o => o.OrderDetails)
                    .FirstOrDefault(o => o.Id == orderId && !o.IsDeleted);
                if (order == null || order.PartnerId == null)
                    return PartnerFinanceResult.Fail("Đơn hàng không tồn tại hoặc không thuộc đối tác.");
                if (order.Status != OrderStatuses.Completed || order.DeliveredAt == null)
                    return PartnerFinanceResult.Fail("Chỉ lập hóa đơn cho đơn đã giao đủ (Hoàn thành).");

                var exists = _context.PartnerInvoices.Any(i => i.OrderId == orderId
                    && !i.IsDeleted && i.Status != PartnerInvoiceStatuses.Cancelled);
                if (exists)
                    return PartnerFinanceResult.Fail("Đơn hàng này đã có hóa đơn.");

                var productIds = order.OrderDetails.Select(d => d.ProductId).Distinct().ToList();
                var names = _context.Products.AsNoTracking()
                    .Where(p => productIds.Contains(p.Id))
                    .ToDictionary(p => p.Id, p => p.ProductName);

                var invoice = new PartnerInvoice
                {
                    InvoiceCode = $"TMP-{Guid.NewGuid():N}"[..30],
                    PartnerId = order.PartnerId.Value,
                    OrderId = orderId,
                    Status = PartnerInvoiceStatuses.Draft,
                    InvoiceDate = DateTime.Now,
                    TotalAmount = order.FinalAmount,
                    Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                    IdempotencyKey = key,
                    CreatedBy = actorId,
                    CreatedTime = DateTime.Now
                };
                invoice.Details = order.OrderDetails.Select(d => new PartnerInvoiceDetail
                {
                    ProductId = d.ProductId,
                    ProductName = names.GetValueOrDefault(d.ProductId, $"SP#{d.ProductId}"),
                    Quantity = d.Quantity,
                    UnitPrice = d.UnitPrice,
                    LineTotal = d.Quantity * d.UnitPrice
                }).ToList();

                _context.PartnerInvoices.Add(invoice);
                _context.SaveChanges();

                invoice.InvoiceCode = $"PINV-{invoice.Id:D6}";
                invoice.UpdatedTime = DateTime.Now;

                _context.PartnerAuditLogs.Add(Audit(invoice.PartnerId, actorId,
                    "Partner.Invoice.Create", "PartnerInvoice", invoice.Id, null,
                    JsonSerializer.Serialize(new { invoice.InvoiceCode, invoice.OrderId, invoice.TotalAmount })));
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã tạo hóa đơn nháp {invoice.InvoiceCode}.", invoice.Id);
            }
            catch (DbUpdateException)
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                // Race: cùng OrderId hoặc cùng IdempotencyKey đã commit → trả bản ghi hiện có.
                if (key != null)
                {
                    var dup = _context.PartnerInvoices.AsNoTracking()
                        .Where(i => i.IdempotencyKey == key && !i.IsDeleted)
                        .Select(i => i.Id).FirstOrDefault();
                    if (dup > 0) return PartnerFinanceResult.Ok("Hóa đơn đã được tạo trước đó.", dup);
                }
                return PartnerFinanceResult.Fail("Không tạo được hóa đơn, vui lòng thử lại.");
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult ConfirmInvoice(int invoiceId, int actorId)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            using var tx = _context.Database.BeginTransaction();
            try
            {
                // Khóa dòng hóa đơn — chống xác nhận kép đồng thời.
                var invoice = _context.PartnerInvoices
                    .FromSqlRaw("SELECT * FROM PartnerInvoices WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", invoiceId)
                    .Include(i => i.Partner)
                    .FirstOrDefault();
                if (invoice == null) return PartnerFinanceResult.Fail("Không tìm thấy hóa đơn.");
                if (invoice.Status == PartnerInvoiceStatuses.Confirmed)
                    return PartnerFinanceResult.Ok($"Hóa đơn {invoice.InvoiceCode} đã được xác nhận trước đó.", invoice.Id);
                if (invoice.Status != PartnerInvoiceStatuses.Draft)
                    return PartnerFinanceResult.Fail("Chỉ xác nhận được hóa đơn nháp.");

                invoice.Status = PartnerInvoiceStatuses.Confirmed;
                invoice.ConfirmedAt = DateTime.Now;
                invoice.ConfirmedBy = actorId;
                invoice.UpdatedTime = DateTime.Now;

                // Phát sinh công nợ đúng một lần — idempotency key gắn với invoice.
                _context.PartnerDebtEntries.Add(new PartnerDebtEntry
                {
                    PartnerId = invoice.PartnerId,
                    EntryType = PartnerDebtEntryTypes.Invoice,
                    Amount = invoice.TotalAmount,
                    ReferenceType = "Invoice",
                    ReferenceId = invoice.Id,
                    ActorId = actorId,
                    IdempotencyKey = $"inv-confirm-{invoice.Id}",
                    CreatedTime = DateTime.Now
                });

                _context.PartnerAuditLogs.Add(Audit(invoice.PartnerId, actorId,
                    "Partner.Invoice.Confirm", "PartnerInvoice", invoice.Id, null,
                    JsonSerializer.Serialize(new { invoice.InvoiceCode, invoice.TotalAmount })));
                _email?.Enqueue(PartnerEmailEventTypes.InvoiceConfirmed, "PartnerInvoice", invoice.Id,
                    invoice.PartnerId, new PartnerEmailPayload(
                        invoice.InvoiceCode, invoice.TotalAmount, DateTime.Now,
                        "Đã xác nhận", null, $"/PartnerFinance/InvoiceDetail/{invoice.Id}"));
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã xác nhận hóa đơn {invoice.InvoiceCode} — phát sinh công nợ {invoice.TotalAmount.ToString("N0", VndCulture)}đ.", invoice.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult CancelInvoice(int invoiceId, int actorId, string? reason)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            using var tx = _context.Database.BeginTransaction();
            try
            {
                var invoice = _context.PartnerInvoices
                    .FromSqlRaw("SELECT * FROM PartnerInvoices WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", invoiceId)
                    .FirstOrDefault();
                if (invoice == null) return PartnerFinanceResult.Fail("Không tìm thấy hóa đơn.");
                if (invoice.Status == PartnerInvoiceStatuses.Cancelled)
                    return PartnerFinanceResult.Ok($"Hóa đơn {invoice.InvoiceCode} đã hủy trước đó.", invoice.Id);
                if (invoice.Status != PartnerInvoiceStatuses.Draft)
                    return PartnerFinanceResult.Fail("Chỉ hủy được hóa đơn nháp — hóa đơn đã xác nhận phải xử lý bằng đảo bút toán.");

                invoice.Status = PartnerInvoiceStatuses.Cancelled;
                invoice.CancelledAt = DateTime.Now;
                invoice.CancelledBy = actorId;
                invoice.UpdatedTime = DateTime.Now;
                _context.PartnerAuditLogs.Add(Audit(invoice.PartnerId, actorId,
                    "Partner.Invoice.Cancel", "PartnerInvoice", invoice.Id, null,
                    JsonSerializer.Serialize(new { invoice.InvoiceCode }), reason));
                _email?.Enqueue(PartnerEmailEventTypes.InvoiceCancelled, "PartnerInvoice", invoice.Id,
                    invoice.PartnerId, new PartnerEmailPayload(
                        invoice.InvoiceCode, invoice.TotalAmount, DateTime.Now,
                        "Đã hủy", reason, $"/PartnerFinance/InvoiceDetail/{invoice.Id}"));
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã hủy hóa đơn nháp {invoice.InvoiceCode}.", invoice.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        // ================= CÔNG NỢ =================

        public List<PartnerDebtSummary> GetDebtSummary()
        {
            return _context.PartnerDebtEntries.AsNoTracking()
                .GroupBy(e => e.PartnerId)
                .Select(g => new PartnerDebtSummary
                {
                    PartnerId = g.Key,
                    Outstanding = g.Sum(e => e.Amount)
                })
                .ToList()
                .Select(s =>
                {
                    var p = _context.Partners.AsNoTracking().FirstOrDefault(x => x.Id == s.PartnerId);
                    s.PartnerCode = p?.PartnerCode ?? "";
                    s.CompanyName = p?.CompanyName ?? "";
                    return s;
                })
                .OrderByDescending(s => s.Outstanding)
                .ToList();
        }

        public decimal GetOutstanding(int partnerId) =>
            _context.PartnerDebtEntries.AsNoTracking()
                .Where(e => e.PartnerId == partnerId)
                .Sum(e => (decimal?)e.Amount) ?? 0m;

        public List<PartnerDebtEntry> ListDebtEntries(int partnerId, int? entryType = null,
            DateTime? from = null, DateTime? to = null, int take = 500)
        {
            var q = _context.PartnerDebtEntries.AsNoTracking()
                .Where(e => e.PartnerId == partnerId);
            if (entryType.HasValue) q = q.Where(e => e.EntryType == entryType.Value);
            if (from.HasValue) q = q.Where(e => e.CreatedTime >= from.Value);
            if (to.HasValue) q = q.Where(e => e.CreatedTime < to.Value);
            return q.OrderByDescending(e => e.Id).Take(take).ToList();
        }

        public List<PartnerPayment> ListPayments(int? partnerId = null, DateTime? from = null, DateTime? to = null)
        {
            var q = _context.PartnerPayments.AsNoTracking()
                .Include(p => p.Partner)
                .Where(p => !p.IsDeleted);
            if (partnerId is > 0) q = q.Where(p => p.PartnerId == partnerId);
            if (from.HasValue) q = q.Where(p => p.PaidAt >= from.Value);
            if (to.HasValue) q = q.Where(p => p.PaidAt < to.Value);
            return q.OrderByDescending(p => p.Id).Take(500).ToList();
        }

        /// <summary>
        /// Ghi nhận thanh toán: idempotency cấp request qua FinancialRequests
        /// (cùng key + cùng payload → replay; cùng key khác payload → từ chối),
        /// khóa Partner (UPDLOCK) → tính dư nợ trong cùng transaction →
        /// chặn vượt dư → insert PartnerPayment + bút toán âm.
        /// </summary>
        public PartnerFinanceResult RecordPayment(int partnerId, decimal amount, int paymentMethod,
            DateTime? paidAt, string? note, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (amount <= 0) return PartnerFinanceResult.Fail("Số tiền thanh toán phải lớn hơn 0.");
            if (amount != decimal.Truncate(amount)) return PartnerFinanceResult.Fail("Số tiền thanh toán phải là số nguyên (VND).");
            if (paymentMethod is not (PartnerPaymentMethods.BankTransfer or PartnerPaymentMethods.Cash or PartnerPaymentMethods.Other))
                return PartnerFinanceResult.Fail("Phương thức thanh toán không hợp lệ.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"pay-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerPaymentRecord", partnerId, amount, paymentMethod, paidAt, note);
            var replay = TryReplayRequest(key, "PartnerPaymentRecord", fingerprint, partnerId, actorId);
            if (replay != null) return replay;

            var paidAtValue = paidAt ?? DateTime.Now;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerPaymentRecord", fingerprint, partnerId, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerPaymentRecord", fingerprint, partnerId, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                var partner = LockPartner(partnerId);
                if (partner == null) return PartnerFinanceResult.Fail("Đối tác không tồn tại.");

                var outstanding = _context.PartnerDebtEntries
                    .Where(e => e.PartnerId == partnerId)
                    .Sum(e => (decimal?)e.Amount) ?? 0m;
                if (amount > outstanding)
                    return PartnerFinanceResult.Fail($"Số tiền vượt dư nợ hiện tại ({outstanding.ToString("N0", VndCulture)}đ).");

                var payment = new PartnerPayment
                {
                    PaymentCode = $"TMP-{Guid.NewGuid():N}"[..30],
                    PartnerId = partnerId,
                    Amount = amount,
                    PaymentMethod = paymentMethod,
                    PaidAt = paidAtValue,
                    Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                    Status = PartnerReceiptStatuses.Confirmed,
                    ConfirmedAt = DateTime.Now,
                    ConfirmedBy = actorId,
                    UpdatedTime = DateTime.Now,
                    IdempotencyKey = Trunc($"pay-{key}", 100),
                    CreatedBy = actorId,
                    CreatedTime = DateTime.Now
                };
                _context.PartnerPayments.Add(payment);
                _context.SaveChanges();
                payment.PaymentCode = $"PT-{payment.Id:D6}";

                _context.PartnerDebtEntries.Add(new PartnerDebtEntry
                {
                    PartnerId = partnerId,
                    EntryType = PartnerDebtEntryTypes.Payment,
                    Amount = -amount,
                    ReferenceType = "Payment",
                    ReferenceId = payment.Id,
                    ActorId = actorId,
                    IdempotencyKey = $"pay-{payment.Id}",
                    CreatedTime = DateTime.Now
                });

                _context.PartnerAuditLogs.Add(Audit(partnerId, actorId,
                    "Partner.Payment.Create", "PartnerPayment", payment.Id, null,
                    JsonSerializer.Serialize(new { payment.PaymentCode, payment.Amount, payment.PaymentMethod })));
                CompleteRequest(req, payment.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã ghi nhận thanh toán {payment.PaymentCode} — {amount.ToString("N0", VndCulture)}đ.", payment.Id);
            }
            catch (DbUpdateException)
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                return TryReplayRequest(key, "PartnerPaymentRecord", fingerprint, partnerId, actorId)
                    ?? PartnerFinanceResult.Fail("Không ghi nhận được thanh toán, vui lòng thử lại.");
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>
        /// Điều chỉnh công nợ có dấu: amount > 0 tăng nợ, amount &lt; 0 giảm nợ.
        /// Giảm nợ không được làm số dư âm. Reason bắt buộc.
        /// </summary>
        public PartnerFinanceResult CreateAdjustment(int partnerId, decimal amount, string reason,
            int actorId, string? idempotencyKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (amount == 0) return PartnerFinanceResult.Fail("Giá trị điều chỉnh phải khác 0.");
            // Điều chỉnh có dấu nhưng trị tuyệt đối vẫn phải nguyên VND.
            if (amount != decimal.Truncate(amount)) return PartnerFinanceResult.Fail("Giá trị điều chỉnh phải là số nguyên (VND).");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerFinanceResult.Fail("Điều chỉnh bắt buộc có lý do.");
            var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var partner = LockPartner(partnerId);
                if (partner == null) return PartnerFinanceResult.Fail("Đối tác không tồn tại.");

                var outstanding = _context.PartnerDebtEntries
                    .Where(e => e.PartnerId == partnerId)
                    .Sum(e => (decimal?)e.Amount) ?? 0m;
                if (outstanding + amount < 0)
                    return PartnerFinanceResult.Fail($"Điều chỉnh vượt quá dư nợ hiện tại ({outstanding.ToString("N0", VndCulture)}đ).");

                var entry = new PartnerDebtEntry
                {
                    PartnerId = partnerId,
                    EntryType = PartnerDebtEntryTypes.Adjustment,
                    Amount = amount,
                    ReferenceType = "Adjustment",
                    ReferenceId = 0,
                    Reason = reason.Trim(),
                    ActorId = actorId,
                    IdempotencyKey = key,
                    CreatedTime = DateTime.Now
                };
                _context.PartnerDebtEntries.Add(entry);
                _context.PartnerAuditLogs.Add(Audit(partnerId, actorId,
                    "Partner.Debt.Adjust", "PartnerDebtEntry", (int)0, null,
                    JsonSerializer.Serialize(new { amount, reason = reason.Trim(), outstandingBefore = outstanding, outstandingAfter = outstanding + amount }),
                    reason.Trim()));
                _context.SaveChanges();
                entry.ReferenceId = entry.Id;
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã ghi điều chỉnh {amount:+#;-#;0}đ cho đối tác.", (int)entry.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>
        /// Đảo bút toán Payment/Adjustment: tạo entry Reversal = −Amount gốc,
        /// RelatedEntryId trỏ về gốc; chặn đảo trùng và đảo bút toán Invoice.
        /// </summary>
        public PartnerFinanceResult ReverseEntry(long entryId, string reason, int actorId, string? idempotencyKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerFinanceResult.Fail("Đảo giao dịch bắt buộc có lý do.");
            var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var original = _context.PartnerDebtEntries
                    .FirstOrDefault(e => e.Id == entryId);
                if (original == null) return PartnerFinanceResult.Fail("Không tìm thấy bút toán gốc.");
                if (original.EntryType == PartnerDebtEntryTypes.Reversal)
                    return PartnerFinanceResult.Fail("Không thể đảo một bút toán đảo.");
                if (original.EntryType == PartnerDebtEntryTypes.Invoice)
                    return PartnerFinanceResult.Fail("Bút toán hóa đơn không đảo trực tiếp — hủy/xác nhận lại hóa đơn theo nghiệp vụ.");

                var alreadyReversed = _context.PartnerDebtEntries.Any(e =>
                    e.RelatedEntryId == original.Id && e.EntryType == PartnerDebtEntryTypes.Reversal);
                if (alreadyReversed)
                    return PartnerFinanceResult.Fail("Bút toán này đã được đảo trước đó.");

                var partner = LockPartner(original.PartnerId);
                if (partner == null) return PartnerFinanceResult.Fail("Đối tác không tồn tại.");

                var outstanding = _context.PartnerDebtEntries
                    .Where(e => e.PartnerId == original.PartnerId)
                    .Sum(e => (decimal?)e.Amount) ?? 0m;
                // Đảo bút toán dương (đảo payment âm → cộng nợ) luôn hợp lệ;
                // đảo bút toán âm (reversal của payment) có thể làm nợ vượt — chặn nếu âm.
                if (outstanding - original.Amount < 0)
                    return PartnerFinanceResult.Fail($"Đảo giao dịch vượt quá dư nợ hiện tại ({outstanding.ToString("N0", VndCulture)}đ).");

                var reversal = new PartnerDebtEntry
                {
                    PartnerId = original.PartnerId,
                    EntryType = PartnerDebtEntryTypes.Reversal,
                    Amount = -original.Amount,
                    ReferenceType = original.ReferenceType,
                    ReferenceId = original.ReferenceId,
                    Reason = reason.Trim(),
                    ActorId = actorId,
                    RelatedEntryId = original.Id,
                    IdempotencyKey = key,
                    CreatedTime = DateTime.Now
                };
                _context.PartnerDebtEntries.Add(reversal);
                _context.PartnerAuditLogs.Add(Audit(original.PartnerId, actorId,
                    "Partner.Debt.Reverse", "PartnerDebtEntry", (int)original.Id, null,
                    JsonSerializer.Serialize(new { originalId = original.Id, original.Amount, reversalAmount = reversal.Amount }),
                    reason.Trim()));
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok("Đã đảo bút toán.", (int)reversal.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        // ================= PHIẾU THU (PHASE 4) =================

        public List<PartnerPayment> ListReceipts(int? partnerId = null, int? status = null,
            DateTime? from = null, DateTime? to = null)
        {
            var q = _context.PartnerPayments.AsNoTracking()
                .Include(p => p.Partner)
                .Where(p => !p.IsDeleted);
            if (partnerId is > 0) q = q.Where(p => p.PartnerId == partnerId);
            if (status.HasValue) q = q.Where(p => p.Status == status.Value);
            if (from.HasValue) q = q.Where(p => p.PaidAt >= from.Value);
            if (to.HasValue) q = q.Where(p => p.PaidAt < to.Value);
            return q.OrderByDescending(p => p.Id).Take(500).ToList();
        }

        public PartnerPayment? GetReceipt(int id) =>
            _context.PartnerPayments.AsNoTracking()
                .Include(p => p.Partner)
                .Include(p => p.Allocations).ThenInclude(a => a.Invoice)
                .FirstOrDefault(p => p.Id == id && !p.IsDeleted);

        public List<PartnerAllocatableInvoice> ListAllocatableInvoices(int partnerId)
        {
            var partner = _context.Partners.AsNoTracking().FirstOrDefault(p => p.Id == partnerId);
            var termDays = partner?.PaymentTermDays;
            var now = DateTime.Now;
            return _context.PartnerInvoices.AsNoTracking()
                .Where(i => i.PartnerId == partnerId && !i.IsDeleted
                    && i.Status == PartnerInvoiceStatuses.Confirmed)
                .OrderBy(i => i.InvoiceDate).ToList()
                .Select(i =>
                {
                    var due = termDays.HasValue ? i.InvoiceDate.AddDays(termDays.Value) : (DateTime?)null;
                    return new PartnerAllocatableInvoice
                    {
                        InvoiceId = i.Id,
                        InvoiceCode = i.InvoiceCode,
                        InvoiceDate = i.InvoiceDate,
                        IsOverdue = due.HasValue && due.Value < now,
                        TotalAmount = i.TotalAmount,
                        Outstanding = GetInvoiceOutstanding(i.Id)
                    };
                })
                .Where(x => x.Outstanding > 0)
                .OrderByDescending(x => x.IsOverdue).ThenBy(x => x.InvoiceDate)
                .ToList();
        }

        /// <summary>
        /// Số tiền chưa phân bổ của phiếu thu = Amount
        /// − allocations còn hiệu lực − lots ứng trước nguồn từ phiếu này
        /// − phần đã post thẳng vào sổ công nợ kiểu Phase 3 (ReferenceType="Payment").
        /// Tính trực tiếp, không cache.
        /// </summary>
        public decimal GetReceiptUnallocated(int paymentId)
        {
            var p = _context.PartnerPayments.AsNoTracking()
                .FirstOrDefault(x => x.Id == paymentId && !x.IsDeleted);
            if (p == null) return 0m;
            var allocated = _context.PartnerPaymentAllocations.AsNoTracking()
                .Where(a => a.PaymentId == paymentId && a.ReversedAt == null)
                .Sum(a => (decimal?)a.Amount) ?? 0m;
            var toAdvance = _context.PartnerAdvanceLots.AsNoTracking()
                .Where(l => l.PaymentId == paymentId && l.ReversedAt == null)
                .Sum(l => (decimal?)l.OriginalAmount) ?? 0m;
            var legacyApplied = _context.PartnerDebtEntries.AsNoTracking()
                .Where(e => (e.EntryType == PartnerDebtEntryTypes.Payment
                        || e.EntryType == PartnerDebtEntryTypes.Reversal)
                    && e.ReferenceType == "Payment" && e.ReferenceId == paymentId)
                .Sum(e => -(decimal?)e.Amount) ?? 0m;
            // Tiền đang reserve cho refund (Approved/Processing) hoặc đã hoàn (Succeeded)
            // không còn được phân bổ/chuyển ứng trước.
            var refundReserved = _context.PartnerRefundSources.AsNoTracking()
                .Where(s => s.PaymentId == paymentId)
                .Join(_context.PartnerRefundRequests.AsNoTracking(),
                    s => s.RefundRequestId, r => r.Id, (s, r) => new { s, r })
                .Where(x => x.r.Status == PartnerRefundStatuses.Approved
                    || x.r.Status == PartnerRefundStatuses.Processing
                    || x.r.Status == PartnerRefundStatuses.Succeeded)
                .Sum(x => (decimal?)x.s.Amount) ?? 0m;
            return p.Amount - allocated - toAdvance - legacyApplied - refundReserved;
        }

        /// <summary>
        /// Số dư còn phải thu của hóa đơn Confirmed =
        /// TotalAmount − allocations còn hiệu lực − advance debits chưa bị đảo.
        /// </summary>
        public decimal GetInvoiceOutstanding(int invoiceId)
        {
            var inv = _context.PartnerInvoices.AsNoTracking()
                .FirstOrDefault(i => i.Id == invoiceId && !i.IsDeleted);
            if (inv == null || inv.Status != PartnerInvoiceStatuses.Confirmed) return 0m;
            var allocated = _context.PartnerPaymentAllocations.AsNoTracking()
                .Where(a => a.InvoiceId == invoiceId && a.ReversedAt == null)
                .Sum(a => (decimal?)a.Amount) ?? 0m;
            var advanceUsed = _context.PartnerAdvanceTransactions.AsNoTracking()
                .Where(t => t.InvoiceId == invoiceId
                    && t.TxnType == PartnerAdvanceTxnTypes.Debit
                    && !_context.PartnerAdvanceTransactions.Any(r =>
                        r.RelatedTxnId == t.Id && r.TxnType == PartnerAdvanceTxnTypes.Reversal))
                .Sum(t => -t.Amount);
            return inv.TotalAmount - allocated - advanceUsed;
        }

        public decimal GetPartnerUnattributedLegacyAmount(int partnerId) =>
            _context.PartnerDebtEntries.AsNoTracking()
                .Where(e => e.PartnerId == partnerId
                    && (e.EntryType == PartnerDebtEntryTypes.Payment
                        || e.EntryType == PartnerDebtEntryTypes.Reversal)
                    && e.ReferenceType == "Payment")
                .Sum(e => -(decimal?)e.Amount) ?? 0m;

        public PartnerFinanceResult CreateReceipt(int partnerId, decimal amount, int paymentMethod,
            DateTime? paidAt, string? referenceNo, string? note, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (amount <= 0) return PartnerFinanceResult.Fail("Số tiền phiếu thu phải lớn hơn 0.");
            if (amount != decimal.Truncate(amount)) return PartnerFinanceResult.Fail("Số tiền phiếu thu phải là số nguyên (VND).");
            if (paymentMethod is not (PartnerPaymentMethods.BankTransfer or PartnerPaymentMethods.Cash or PartnerPaymentMethods.Other))
                return PartnerFinanceResult.Fail("Phương thức thanh toán không hợp lệ.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"rcpt-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerReceiptCreate", partnerId, amount, paymentMethod,
                paidAt, referenceNo, note);
            var replay = TryReplayRequest(key, "PartnerReceiptCreate", fingerprint, partnerId, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerReceiptCreate", fingerprint, partnerId, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerReceiptCreate", fingerprint, partnerId, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                var partner = LockPartner(partnerId);
                if (partner == null) return PartnerFinanceResult.Fail("Đối tác không tồn tại.");

                var payment = new PartnerPayment
                {
                    PaymentCode = $"TMP-{Guid.NewGuid():N}"[..30],
                    PartnerId = partnerId,
                    Amount = amount,
                    PaymentMethod = paymentMethod,
                    PaidAt = paidAt ?? DateTime.Now,
                    ReferenceNo = string.IsNullOrWhiteSpace(referenceNo) ? null : referenceNo.Trim(),
                    Status = PartnerReceiptStatuses.Pending,
                    Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                    IdempotencyKey = Trunc($"rcpt-{key}", 100),
                    CreatedBy = actorId,
                    CreatedTime = DateTime.Now
                };
                _context.PartnerPayments.Add(payment);
                _context.SaveChanges();
                payment.PaymentCode = $"PT-{payment.Id:D6}";
                payment.UpdatedTime = DateTime.Now;

                _context.PartnerAuditLogs.Add(Audit(partnerId, actorId,
                    "Partner.Receipt.Create", "PartnerPayment", payment.Id, null,
                    JsonSerializer.Serialize(new { payment.PaymentCode, payment.Amount, payment.ReferenceNo })));
                CompleteRequest(req, payment.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã tạo phiếu thu nháp {payment.PaymentCode} — chờ xác nhận.", payment.Id);
            }
            catch (DbUpdateException)
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                return TryReplayRequest(key, "PartnerReceiptCreate", fingerprint, partnerId, actorId)
                    ?? PartnerFinanceResult.Fail("Không tạo được phiếu thu, vui lòng thử lại.");
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult ConfirmReceipt(int paymentId, int actorId, string? requestKey,
            bool notifyPartner = true)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"rcptcf-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerReceiptConfirm", paymentId);
            var replay = TryReplayRequest(key, "PartnerReceiptConfirm", fingerprint, 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerReceiptConfirm", fingerprint, 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerReceiptConfirm", fingerprint, 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                var partnerId = _context.PartnerPayments.AsNoTracking()
                    .Where(p => p.Id == paymentId && !p.IsDeleted).Select(p => (int?)p.PartnerId).FirstOrDefault();
                if (partnerId == null) return PartnerFinanceResult.Fail("Không tìm thấy phiếu thu.");
                LockPartner(partnerId.Value);

                var payment = LockPayment(paymentId);
                if (payment == null) return PartnerFinanceResult.Fail("Không tìm thấy phiếu thu.");
                if (payment.Status == PartnerReceiptStatuses.Confirmed)
                {
                    CompleteRequest(req, payment.Id);
                    _context.SaveChanges();
                    tx.Commit();
                    return PartnerFinanceResult.Ok($"Phiếu thu {payment.PaymentCode} đã xác nhận trước đó.", payment.Id);
                }
                if (payment.Status != PartnerReceiptStatuses.Pending)
                    return PartnerFinanceResult.Fail("Chỉ xác nhận được phiếu thu đang chờ.");

                payment.Status = PartnerReceiptStatuses.Confirmed;
                payment.ConfirmedAt = DateTime.Now;
                payment.ConfirmedBy = actorId;
                payment.UpdatedTime = DateTime.Now;
                _context.PartnerAuditLogs.Add(Audit(payment.PartnerId, actorId,
                    "Partner.Receipt.Confirm", "PartnerPayment", payment.Id, null,
                    JsonSerializer.Serialize(new { payment.PaymentCode, payment.Amount })));
                if (notifyPartner)
                    _email?.Enqueue(PartnerEmailEventTypes.PaymentConfirmed, "PartnerPayment", payment.Id,
                        payment.PartnerId, new PartnerEmailPayload(
                            payment.PaymentCode, payment.Amount, DateTime.Now,
                            "Đã xác nhận", payment.ReferenceNo, $"/PartnerFinance/ReceiptDetail/{payment.Id}"));
                CompleteRequest(req, payment.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã xác nhận phiếu thu {payment.PaymentCode}.", payment.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult RejectReceipt(int paymentId, string reason, int actorId, string? requestKey)
            => ClosePendingReceipt(paymentId, PartnerReceiptStatuses.Rejected, reason, actorId, requestKey, "Reject");

        public PartnerFinanceResult VoidReceipt(int paymentId, string reason, int actorId, string? requestKey)
            => ClosePendingReceipt(paymentId, PartnerReceiptStatuses.Voided, reason, actorId, requestKey, "Void");

        private PartnerFinanceResult ClosePendingReceipt(int paymentId, int targetStatus, string reason,
            int actorId, string? requestKey, string action)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerFinanceResult.Fail("Bắt buộc có lý do.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"rcpt{action.ToLower()}-{Guid.NewGuid():N}" : requestKey.Trim();
            var type = $"PartnerReceipt{action}";
            var fingerprint = Fingerprint(type, paymentId, reason);
            var replay = TryReplayRequest(key, type, fingerprint, 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, type, fingerprint, 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, type, fingerprint, 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                var partnerId = _context.PartnerPayments.AsNoTracking()
                    .Where(p => p.Id == paymentId && !p.IsDeleted).Select(p => (int?)p.PartnerId).FirstOrDefault();
                if (partnerId == null) return PartnerFinanceResult.Fail("Không tìm thấy phiếu thu.");
                LockPartner(partnerId.Value);

                var payment = LockPayment(paymentId);
                if (payment == null) return PartnerFinanceResult.Fail("Không tìm thấy phiếu thu.");
                if (payment.Status == targetStatus)
                {
                    CompleteRequest(req, payment.Id);
                    _context.SaveChanges();
                    tx.Commit();
                    return PartnerFinanceResult.Ok($"Phiếu thu {payment.PaymentCode} đã {action.ToLower()} trước đó.", payment.Id);
                }
                if (payment.Status != PartnerReceiptStatuses.Pending)
                    return PartnerFinanceResult.Fail("Chỉ xử lý được phiếu thu đang chờ xác nhận.");

                payment.Status = targetStatus;
                payment.StatusReason = reason.Trim();
                payment.UpdatedTime = DateTime.Now;
                _context.PartnerAuditLogs.Add(Audit(payment.PartnerId, actorId,
                    $"Partner.Receipt.{action}", "PartnerPayment", payment.Id, null,
                    JsonSerializer.Serialize(new { payment.PaymentCode }), reason.Trim()));
                _email?.Enqueue(
                    action == "Reject" ? PartnerEmailEventTypes.PaymentRejected : PartnerEmailEventTypes.PaymentVoided,
                    "PartnerPayment", payment.Id, payment.PartnerId, new PartnerEmailPayload(
                        payment.PaymentCode, payment.Amount, DateTime.Now,
                        action == "Reject" ? "Đã từ chối" : "Đã hủy",
                        reason.Trim(), $"/PartnerFinance/ReceiptDetail/{payment.Id}"));
                CompleteRequest(req, payment.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã {action.ToLower()} phiếu thu {payment.PaymentCode}.", payment.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>
        /// Phân bổ phiếu thu Confirmed vào hóa đơn Confirmed. Khóa canonical:
        /// Partner → Receipt → Invoice(s) (theo Id). Revalidate mọi số dư sau lock.
        /// </summary>
        public PartnerFinanceResult AllocateReceipt(int paymentId, List<PartnerAllocationLine>? lines,
            bool autoAllocate, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"alloc-{Guid.NewGuid():N}" : requestKey.Trim();
            var linesKey = autoAllocate ? "auto" : string.Join(";", (lines ?? new())
                .OrderBy(l => l.InvoiceId).Select(l => $"{l.InvoiceId}:{l.Amount}"));
            var fingerprint = Fingerprint("PartnerAllocate", paymentId, autoAllocate, linesKey);
            var paymentPartner = _context.PartnerPayments.AsNoTracking()
                .Where(p => p.Id == paymentId && !p.IsDeleted).Select(p => (int?)p.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerAllocate", fingerprint, paymentPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerAllocate", fingerprint, paymentPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerAllocate", fingerprint, paymentPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                if (paymentPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy phiếu thu.");
                LockPartner(paymentPartner.Value);
                var payment = LockPayment(paymentId);
                if (payment == null) return PartnerFinanceResult.Fail("Không tìm thấy phiếu thu.");
                if (payment.Status != PartnerReceiptStatuses.Confirmed)
                    return PartnerFinanceResult.Fail("Chỉ phân bổ được phiếu thu đã xác nhận.");

                var unallocated = GetReceiptUnallocated(paymentId);
                if (unallocated <= 0)
                    return PartnerFinanceResult.Fail("Phiếu thu không còn tiền chưa phân bổ.");

                // Xây dựng danh sách phân bổ hiệu lực
                List<(int InvoiceId, decimal Amount)> plan;
                if (autoAllocate)
                {
                    plan = BuildAutoAllocation(payment.PartnerId, unallocated);
                    if (plan.Count == 0)
                        return PartnerFinanceResult.Fail("Không có hóa đơn nào còn số dư phải thu.");
                }
                else
                {
                    var manual = (lines ?? new List<PartnerAllocationLine>())
                        .Where(l => l.Amount > 0).ToList();
                    if (manual.Count == 0) return PartnerFinanceResult.Fail("Chưa chọn hóa đơn/phân bổ.");
                    if (manual.Select(l => l.InvoiceId).Distinct().Count() != manual.Count)
                        return PartnerFinanceResult.Fail("Mỗi hóa đơn chỉ được phân bổ một lần trong một lần thao tác.");
                    if (manual.Sum(l => l.Amount) > unallocated)
                        return PartnerFinanceResult.Fail($"Tổng phân bổ vượt tiền chưa phân bổ ({unallocated.ToString("N0", VndCulture)}đ).");
                    plan = manual.Select(l => (l.InvoiceId, l.Amount)).ToList();
                }

                // VND nguyên: mọi dòng phân bổ (manual lẫn auto) phải là số nguyên —
                // dữ liệu legacy lẻ không được ghi thêm phân bổ lẻ.
                if (plan.Any(p => p.Amount != decimal.Truncate(p.Amount)))
                    return PartnerFinanceResult.Fail("Số tiền phân bổ phải là số nguyên (VND).");

                // Khóa các hóa đơn liên quan theo thứ tự Id rồi revalidate
                var invoiceIds = plan.Select(p => p.InvoiceId).Distinct().OrderBy(x => x).ToList();
                var lockedInvoices = invoiceIds.Select(LockInvoice).ToList();
                if (lockedInvoices.Any(i => i == null))
                    return PartnerFinanceResult.Fail("Có hóa đơn không tồn tại.");
                if (lockedInvoices.Any(i => i!.PartnerId != payment.PartnerId
                        || i.Status != PartnerInvoiceStatuses.Confirmed))
                    return PartnerFinanceResult.Fail("Chỉ phân bổ vào hóa đơn đã xác nhận của cùng đối tác.");

                // Tổng phân bổ không vượt dư nợ sổ cái của đối tác (kể cả payment legacy Phase 3).
                var planTotal = plan.Sum(p => p.Amount);
                var partnerOutstanding = GetOutstanding(payment.PartnerId);
                if (planTotal > partnerOutstanding)
                    return PartnerFinanceResult.Fail(
                        $"Tổng phân bổ vượt dư nợ đối tác ({partnerOutstanding.ToString("N0", VndCulture)}đ).");

                var applied = new List<int>();
                foreach (var (invoiceId, amount) in plan)
                {
                    var outstanding = GetInvoiceOutstanding(invoiceId);
                    if (amount > outstanding)
                        return PartnerFinanceResult.Fail(
                            $"Hóa đơn #{invoiceId} chỉ còn phải thu {outstanding.ToString("N0", VndCulture)}đ.");

                    var allocation = new PartnerPaymentAllocation
                    {
                        PaymentId = paymentId,
                        InvoiceId = invoiceId,
                        Amount = amount,
                        ActorId = actorId,
                        CreatedTime = DateTime.Now
                    };
                    _context.PartnerPaymentAllocations.Add(allocation);
                    _context.SaveChanges(); // lấy Id cho ReferenceId

                    _context.PartnerDebtEntries.Add(new PartnerDebtEntry
                    {
                        PartnerId = payment.PartnerId,
                        EntryType = PartnerDebtEntryTypes.Payment,
                        Amount = -amount,
                        ReferenceType = "Allocation",
                        ReferenceId = allocation.Id,
                        ActorId = actorId,
                        CreatedTime = DateTime.Now
                    });
                    applied.Add(allocation.Id);
                }

                _context.PartnerAuditLogs.Add(Audit(payment.PartnerId, actorId,
                    "Partner.Receipt.Allocate", "PartnerPayment", paymentId, null,
                    JsonSerializer.Serialize(new { payment.PaymentCode, autoAllocate, lines = plan })));
                CompleteRequest(req, paymentId);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok(
                    $"Đã phân bổ {plan.Sum(p => p.Amount).ToString("N0", VndCulture)}đ từ phiếu thu {payment.PaymentCode} vào {plan.Count} hóa đơn.", paymentId);
            }
            catch (DbUpdateException)
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                return TryReplayRequest(key, "PartnerAllocate", fingerprint, paymentPartner ?? 0, actorId)
                    ?? PartnerFinanceResult.Fail("Không phân bổ được, vui lòng thử lại.");
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        // ================= ỨNG TRƯỚC (PHASE 4) =================

        public List<PartnerAdvanceSummary> GetAdvanceSummary(int? partnerId = null) =>
            GetCreditSummaryCore(partnerId, PartnerCreditSources.Advance);

        /// <summary>Tổng hợp ReturnCredit (Phase 5) — tách biệt khỏi Advance.</summary>
        public List<PartnerAdvanceSummary> GetReturnCreditSummary(int? partnerId = null) =>
            GetCreditSummaryCore(partnerId, PartnerCreditSources.ReturnCredit);

        private List<PartnerAdvanceSummary> GetCreditSummaryCore(int? partnerId, int sourceType)
        {
            var q = _context.PartnerAdvanceTransactions.AsNoTracking()
                .Where(t => t.SourceType == sourceType);
            if (partnerId is > 0) q = q.Where(t => t.PartnerId == partnerId);
            var perPartner = q.GroupBy(t => t.PartnerId)
                .Select(g => new { PartnerId = g.Key, Net = g.Sum(t => t.Amount) })
                .ToList();
            var lotCounts = _context.PartnerAdvanceLots.AsNoTracking()
                .Where(l => l.ReversedAt == null && l.SourceType == sourceType)
                .GroupBy(l => l.PartnerId).Select(g => new { g.Key, Count = g.Count() }).ToList();
            var used = _context.PartnerAdvanceTransactions.AsNoTracking()
                .Where(t => t.SourceType == sourceType && t.TxnType == PartnerAdvanceTxnTypes.Debit)
                .GroupBy(t => t.PartnerId).Select(g => new { g.Key, Sum = g.Sum(t => -t.Amount) }).ToList();
            if (partnerId is > 0) { perPartner = perPartner.Where(x => x.PartnerId == partnerId).ToList(); }

            return perPartner.Select(x =>
            {
                var p = _context.Partners.AsNoTracking().FirstOrDefault(pp => pp.Id == x.PartnerId);
                var usedAmt = used.FirstOrDefault(u => u.Key == x.PartnerId)?.Sum ?? 0m;
                return new PartnerAdvanceSummary
                {
                    PartnerId = x.PartnerId,
                    PartnerCode = p?.PartnerCode ?? "",
                    CompanyName = p?.CompanyName ?? "",
                    Available = x.Net,
                    Used = usedAmt,
                    LotCount = lotCounts.FirstOrDefault(l => l.Key == x.PartnerId)?.Count ?? 0
                };
            }).OrderByDescending(s => s.Available).ToList();
        }

        public List<PartnerAdvanceLot> ListAdvanceLots(int partnerId) =>
            _context.PartnerAdvanceLots.AsNoTracking()
                .Include(l => l.Payment)
                .Where(l => l.PartnerId == partnerId && l.SourceType == PartnerCreditSources.Advance)
                .OrderByDescending(l => l.Id).Take(200).ToList();

        /// <summary>Lot ReturnCredit của partner (Phase 5) — kèm nguồn return qua SourceId.</summary>
        public List<PartnerAdvanceLot> ListCreditLots(int partnerId) =>
            _context.PartnerAdvanceLots.AsNoTracking()
                .Where(l => l.PartnerId == partnerId && l.SourceType == PartnerCreditSources.ReturnCredit)
                .OrderByDescending(l => l.Id).Take(200).ToList();

        public List<PartnerAdvanceTransaction> ListAdvanceTransactions(int partnerId,
            DateTime? from = null, DateTime? to = null, int take = 500) =>
            ListCreditTransactionsCore(partnerId, PartnerCreditSources.Advance, from, to, take);

        /// <summary>Giao dịch của các lot ReturnCredit.</summary>
        public List<PartnerAdvanceTransaction> ListCreditTransactions(int partnerId,
            DateTime? from = null, DateTime? to = null, int take = 500) =>
            ListCreditTransactionsCore(partnerId, PartnerCreditSources.ReturnCredit, from, to, take);

        private List<PartnerAdvanceTransaction> ListCreditTransactionsCore(int partnerId,
            int sourceType, DateTime? from, DateTime? to, int take)
        {
            var q = _context.PartnerAdvanceTransactions.AsNoTracking()
                .Where(t => t.PartnerId == partnerId && t.SourceType == sourceType);
            if (from.HasValue) q = q.Where(t => t.CreatedTime >= from.Value);
            if (to.HasValue) q = q.Where(t => t.CreatedTime < to.Value);
            return q.OrderByDescending(t => t.Id).Take(take).ToList();
        }

        /// <summary>Chuyển phần tiền chưa phân bổ của phiếu thu Confirmed sang lot ứng trước.</summary>
        public PartnerFinanceResult MoveToAdvance(int paymentId, decimal amount, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (amount <= 0) return PartnerFinanceResult.Fail("Số tiền chuyển phải lớn hơn 0.");
            if (amount != decimal.Truncate(amount)) return PartnerFinanceResult.Fail("Số tiền chuyển phải là số nguyên (VND).");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"adv-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerAdvanceMove", paymentId, amount);
            var paymentPartner = _context.PartnerPayments.AsNoTracking()
                .Where(p => p.Id == paymentId && !p.IsDeleted).Select(p => (int?)p.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerAdvanceMove", fingerprint, paymentPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerAdvanceMove", fingerprint, paymentPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerAdvanceMove", fingerprint, paymentPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }
                if (paymentPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy phiếu thu.");

                LockPartner(paymentPartner.Value);
                var payment = LockPayment(paymentId);
                if (payment == null) return PartnerFinanceResult.Fail("Không tìm thấy phiếu thu.");
                if (payment.Status != PartnerReceiptStatuses.Confirmed)
                    return PartnerFinanceResult.Fail("Chỉ chuyển được từ phiếu thu đã xác nhận.");

                var unallocated = GetReceiptUnallocated(paymentId);
                if (amount > unallocated)
                    return PartnerFinanceResult.Fail($"Vượt tiền chưa phân bổ ({unallocated.ToString("N0", VndCulture)}đ).");

                var lot = new PartnerAdvanceLot
                {
                    PartnerId = payment.PartnerId,
                    SourceType = PartnerCreditSources.Advance,
                    SourceId = paymentId,
                    PaymentId = paymentId,
                    OriginalAmount = amount,
                    CreatedBy = actorId,
                    CreatedTime = DateTime.Now
                };
                _context.PartnerAdvanceLots.Add(lot);
                _context.SaveChanges();

                var credit = new PartnerAdvanceTransaction
                {
                    LotId = lot.Id,
                    PartnerId = payment.PartnerId,
                    TxnType = PartnerAdvanceTxnTypes.Credit,
                    SourceType = PartnerCreditSources.Advance,
                    Amount = amount,
                    Reason = "Chuyển tiền chưa phân bổ sang ứng trước",
                    ActorId = actorId,
                    CreatedTime = DateTime.Now
                };
                _context.PartnerAdvanceTransactions.Add(credit);
                _context.PartnerAuditLogs.Add(Audit(payment.PartnerId, actorId,
                    "Partner.Advance.Move", "PartnerAdvanceLot", lot.Id, null,
                    JsonSerializer.Serialize(new { payment.PaymentCode, lot.OriginalAmount })));
                CompleteRequest(req, lot.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã chuyển {amount.ToString("N0", VndCulture)}đ sang ứng trước.", lot.Id);
            }
            catch (DbUpdateException)
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                return TryReplayRequest(key, "PartnerAdvanceMove", fingerprint, paymentPartner ?? 0, actorId)
                    ?? PartnerFinanceResult.Fail("Không chuyển được, vui lòng thử lại.");
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>
        /// Dùng ứng trước trả hóa đơn. Khóa: Partner → Invoice → Lots (theo Id).
        /// lotId null → trừ FIFO các lot cũ nhất có số dư.
        /// </summary>
        public PartnerFinanceResult UseAdvance(int partnerId, int invoiceId, decimal amount,
            int? lotId, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (amount <= 0) return PartnerFinanceResult.Fail("Số tiền sử dụng phải lớn hơn 0.");
            if (amount != decimal.Truncate(amount)) return PartnerFinanceResult.Fail("Số tiền sử dụng phải là số nguyên (VND).");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"advu-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerAdvanceUse", partnerId, invoiceId, amount, lotId);
            var replay = TryReplayRequest(key, "PartnerAdvanceUse", fingerprint, partnerId, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerAdvanceUse", fingerprint, partnerId, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerAdvanceUse", fingerprint, partnerId, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                LockPartner(partnerId);
                var invoice = LockInvoice(invoiceId);
                if (invoice == null) return PartnerFinanceResult.Fail("Không tìm thấy hóa đơn.");
                if (invoice.PartnerId != partnerId || invoice.Status != PartnerInvoiceStatuses.Confirmed)
                    return PartnerFinanceResult.Fail("Chỉ dùng ứng trước cho hóa đơn đã xác nhận của đối tác.");

                var outstanding = GetInvoiceOutstanding(invoiceId);
                if (amount > outstanding)
                    return PartnerFinanceResult.Fail($"Vượt số dư phải thu của hóa đơn ({outstanding.ToString("N0", VndCulture)}đ).");
                var partnerOutstanding = GetOutstanding(partnerId);
                if (amount > partnerOutstanding)
                    return PartnerFinanceResult.Fail($"Vượt dư nợ đối tác ({partnerOutstanding.ToString("N0", VndCulture)}đ).");

                // Chọn lot: chỉ định hoặc FIFO cũ nhất trước — CHỈ lot Advance.
                var lotQuery = _context.PartnerAdvanceLots.AsNoTracking()
                    .Where(l => l.PartnerId == partnerId && l.ReversedAt == null
                        && l.SourceType == PartnerCreditSources.Advance);
                if (lotId.HasValue) lotQuery = lotQuery.Where(l => l.Id == lotId.Value);
                var lotIds = lotQuery.OrderBy(l => l.Id).Select(l => l.Id).ToList();
                if (lotIds.Count == 0) return PartnerFinanceResult.Fail("Đối tác không có số dư ứng trước.");

                var lockedLots = lotIds.Select(LockLot).ToList();
                if (lockedLots.Any(l => l == null)) return PartnerFinanceResult.Fail("Không tìm thấy lot ứng trước.");

                var remaining = new Dictionary<int, decimal>();
                foreach (var lot in lockedLots)
                    remaining[lot!.Id] = LotRemaining(lot.Id);

                var need = amount;
                var debits = new List<(int LotId, decimal Amount)>();
                foreach (var lot in lockedLots)
                {
                    if (need <= 0) break;
                    var avail = remaining[lot!.Id];
                    if (avail <= 0) continue;
                    var take = Math.Min(avail, need);
                    debits.Add((lot.Id, take));
                    need -= take;
                }
                if (need > 0)
                    return PartnerFinanceResult.Fail($"Số dư ứng trước khả dụng không đủ (thiếu {need.ToString("N0", VndCulture)}đ).");

                var firstTxnId = 0;
                foreach (var (lid, amt) in debits)
                {
                    var txn = new PartnerAdvanceTransaction
                    {
                        LotId = lid,
                        PartnerId = partnerId,
                        TxnType = PartnerAdvanceTxnTypes.Debit,
                        SourceType = PartnerCreditSources.Advance,
                        Amount = -amt,
                        InvoiceId = invoiceId,
                        Reason = $"Dùng ứng trước trả {invoice.InvoiceCode}",
                        ActorId = actorId,
                        CreatedTime = DateTime.Now
                    };
                    _context.PartnerAdvanceTransactions.Add(txn);
                    _context.SaveChanges();
                    if (firstTxnId == 0) firstTxnId = txn.Id;

                    _context.PartnerDebtEntries.Add(new PartnerDebtEntry
                    {
                        PartnerId = partnerId,
                        EntryType = PartnerDebtEntryTypes.Payment,
                        Amount = -amt,
                        ReferenceType = "Advance",
                        ReferenceId = txn.Id,
                        ActorId = actorId,
                        CreatedTime = DateTime.Now
                    });
                }

                _context.PartnerAuditLogs.Add(Audit(partnerId, actorId,
                    "Partner.Advance.Use", "PartnerInvoice", invoiceId, null,
                    JsonSerializer.Serialize(new { invoice.InvoiceCode, amount, debits })));
                CompleteRequest(req, firstTxnId);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã dùng {amount.ToString("N0", VndCulture)}đ ứng trước trả {invoice.InvoiceCode}.", firstTxnId);
            }
            catch (DbUpdateException)
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                return TryReplayRequest(key, "PartnerAdvanceUse", fingerprint, partnerId, actorId)
                    ?? PartnerFinanceResult.Fail("Không sử dụng được, vui lòng thử lại.");
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>
        /// Dùng credit (Phase 5) trả hóa đơn: ReturnCredit trước, Advance sau;
        /// FIFO theo Id trong từng nguồn. lotId chỉ định → chỉ dùng lot đó
        /// (phải thuộc partner, chưa đảo). Mỗi debit ghi txn + ledger riêng
        /// theo nguồn lot — provenance đầy đủ.
        /// </summary>
        public PartnerFinanceResult UsePartnerCredit(int partnerId, int invoiceId, decimal amount,
            int? lotId, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (amount <= 0) return PartnerFinanceResult.Fail("Số tiền sử dụng phải lớn hơn 0.");
            if (amount != decimal.Truncate(amount)) return PartnerFinanceResult.Fail("Số tiền sử dụng phải là số nguyên (VND).");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"cred-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerCreditUse", partnerId, invoiceId, amount, lotId);
            var replay = TryReplayRequest(key, "PartnerCreditUse", fingerprint, partnerId, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerCreditUse", fingerprint, partnerId, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerCreditUse", fingerprint, partnerId, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                LockPartner(partnerId);
                var invoice = LockInvoice(invoiceId);
                if (invoice == null) return PartnerFinanceResult.Fail("Không tìm thấy hóa đơn.");
                if (invoice.PartnerId != partnerId || invoice.Status != PartnerInvoiceStatuses.Confirmed)
                    return PartnerFinanceResult.Fail("Chỉ dùng credit cho hóa đơn đã xác nhận của đối tác.");

                var outstanding = GetInvoiceOutstanding(invoiceId);
                if (amount > outstanding)
                    return PartnerFinanceResult.Fail($"Vượt số dư phải thu của hóa đơn ({outstanding.ToString("N0", VndCulture)}đ).");
                var partnerOutstanding = GetOutstanding(partnerId);
                if (amount > partnerOutstanding)
                    return PartnerFinanceResult.Fail($"Vượt dư nợ đối tác ({partnerOutstanding.ToString("N0", VndCulture)}đ).");

                // lotId chỉ định: một lot bất kỳ nguồn; ngược lại ReturnCredit FIFO trước, Advance sau.
                IQueryable<PartnerAdvanceLot> lotQuery = _context.PartnerAdvanceLots.AsNoTracking()
                    .Where(l => l.PartnerId == partnerId && l.ReversedAt == null);
                if (lotId.HasValue)
                {
                    lotQuery = lotQuery.Where(l => l.Id == lotId.Value);
                }
                else
                {
                    // ReturnCredit (SourceType=2) trước, Advance (1) sau; FIFO theo Id.
                    lotQuery = lotQuery.OrderByDescending(l => l.SourceType).ThenBy(l => l.Id);
                }
                var lotIds = lotQuery.Select(l => l.Id).ToList();
                if (lotIds.Count == 0) return PartnerFinanceResult.Fail("Đối tác không có số dư credit.");

                var lockedLots = lotIds.Select(LockLot).ToList();
                if (lockedLots.Any(l => l == null)) return PartnerFinanceResult.Fail("Không tìm thấy lot credit.");

                var remaining = new Dictionary<int, decimal>();
                foreach (var lot in lockedLots)
                    remaining[lot!.Id] = LotRemaining(lot.Id);

                var need = amount;
                var debits = new List<(int LotId, int SourceType, decimal Amount)>();
                foreach (var lot in lockedLots)
                {
                    if (need <= 0) break;
                    var avail = remaining[lot!.Id];
                    if (avail <= 0) continue;
                    var take = Math.Min(avail, need);
                    debits.Add((lot.Id, lot.SourceType, take));
                    need -= take;
                }
                if (need > 0)
                    return PartnerFinanceResult.Fail($"Số dư credit khả dụng không đủ (thiếu {need.ToString("N0", VndCulture)}đ).");

                var firstTxnId = 0;
                foreach (var (lid, sourceType, amt) in debits)
                {
                    var sourceName = sourceType == PartnerCreditSources.ReturnCredit ? "ReturnCredit" : "ứng trước";
                    var txn = new PartnerAdvanceTransaction
                    {
                        LotId = lid,
                        PartnerId = partnerId,
                        TxnType = PartnerAdvanceTxnTypes.Debit,
                        SourceType = sourceType,
                        Amount = -amt,
                        InvoiceId = invoiceId,
                        Reason = $"Dùng {sourceName} trả {invoice.InvoiceCode}",
                        ActorId = actorId,
                        CreatedTime = DateTime.Now
                    };
                    _context.PartnerAdvanceTransactions.Add(txn);
                    _context.SaveChanges();
                    if (firstTxnId == 0) firstTxnId = txn.Id;

                    _context.PartnerDebtEntries.Add(new PartnerDebtEntry
                    {
                        PartnerId = partnerId,
                        EntryType = PartnerDebtEntryTypes.Payment,
                        Amount = -amt,
                        ReferenceType = "Credit",
                        ReferenceId = txn.Id,
                        ActorId = actorId,
                        CreatedTime = DateTime.Now
                    });
                }

                _context.PartnerAuditLogs.Add(Audit(partnerId, actorId,
                    "Partner.Credit.Use", "PartnerInvoice", invoiceId, null,
                    JsonSerializer.Serialize(new { invoice.InvoiceCode, amount, debits })));
                CompleteRequest(req, firstTxnId);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã dùng {amount.ToString("N0", VndCulture)}đ credit trả {invoice.InvoiceCode}.", firstTxnId);
            }
            catch (DbUpdateException)
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                return TryReplayRequest(key, "PartnerCreditUse", fingerprint, partnerId, actorId)
                    ?? PartnerFinanceResult.Fail("Không sử dụng được, vui lòng thử lại.");
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>Đảo một allocation — giải phóng tiền phiếu thu + phục hồi nợ hóa đơn.</summary>
        public PartnerFinanceResult ReverseAllocation(int allocationId, string reason, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerFinanceResult.Fail("Đảo giao dịch bắt buộc có lý do.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"ralloc-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerAllocationReverse", allocationId, reason);
            var allocPartner = _context.PartnerPaymentAllocations.AsNoTracking()
                .Where(a => a.Id == allocationId)
                .Select(a => (int?)_context.PartnerPayments.Where(p => p.Id == a.PaymentId)
                    .Select(p => p.PartnerId).FirstOrDefault()).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerAllocationReverse", fingerprint, allocPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerAllocationReverse", fingerprint, allocPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerAllocationReverse", fingerprint, allocPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                var allocation = _context.PartnerPaymentAllocations.FirstOrDefault(a => a.Id == allocationId);
                if (allocation == null) return PartnerFinanceResult.Fail("Không tìm thấy phân bổ.");
                var payment = _context.PartnerPayments.FirstOrDefault(p => p.Id == allocation.PaymentId);
                if (payment == null) return PartnerFinanceResult.Fail("Không tìm thấy phiếu thu.");
                if (allocPartner == null) return PartnerFinanceResult.Fail("Không xác định được đối tác.");

                LockPartner(allocPartner.Value);
                LockPayment(allocation.PaymentId);
                var fresh = _context.PartnerPaymentAllocations.First(a => a.Id == allocationId);
                if (fresh.ReversedAt != null)
                    return PartnerFinanceResult.Fail("Phân bổ này đã được đảo trước đó.");

                var originalEntry = _context.PartnerDebtEntries
                    .Where(e => e.EntryType == PartnerDebtEntryTypes.Payment
                        && e.ReferenceType == "Allocation" && e.ReferenceId == allocationId)
                    .OrderByDescending(e => e.Id).FirstOrDefault();

                _context.PartnerDebtEntries.Add(new PartnerDebtEntry
                {
                    PartnerId = payment.PartnerId,
                    EntryType = PartnerDebtEntryTypes.Reversal,
                    Amount = allocation.Amount, // + phục hồi nợ
                    ReferenceType = "Allocation",
                    ReferenceId = allocationId,
                    Reason = reason.Trim(),
                    ActorId = actorId,
                    RelatedEntryId = originalEntry?.Id,
                    CreatedTime = DateTime.Now
                });
                fresh.ReversedAt = DateTime.Now;
                fresh.ReversedBy = actorId;
                fresh.ReversalReason = reason.Trim();

                _context.PartnerAuditLogs.Add(Audit(payment.PartnerId, actorId,
                    "Partner.Allocation.Reverse", "PartnerPaymentAllocation", allocationId, null,
                    JsonSerializer.Serialize(new { allocation.Amount, allocation.InvoiceId }), reason.Trim()));
                CompleteRequest(req, allocationId);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok("Đã đảo phân bổ — tiền trở lại chưa phân bổ của phiếu thu.", allocationId);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>Đảo một debit ứng trước — hoàn tiền về lot + phục hồi nợ hóa đơn.</summary>
        public PartnerFinanceResult ReverseAdvanceUsage(int txnId, string reason, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerFinanceResult.Fail("Đảo giao dịch bắt buộc có lý do.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"radvu-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerAdvanceUsageReverse", txnId, reason);
            var txnPartner = _context.PartnerAdvanceTransactions.AsNoTracking()
                .Where(t => t.Id == txnId).Select(t => (int?)t.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerAdvanceUsageReverse", fingerprint, txnPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerAdvanceUsageReverse", fingerprint, txnPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerAdvanceUsageReverse", fingerprint, txnPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                var original = _context.PartnerAdvanceTransactions.FirstOrDefault(t => t.Id == txnId);
                if (original == null) return PartnerFinanceResult.Fail("Không tìm thấy giao dịch ứng trước.");
                if (original.TxnType != PartnerAdvanceTxnTypes.Debit)
                    return PartnerFinanceResult.Fail("Chỉ đảo được giao dịch sử dụng ứng trước.");
                if (txnPartner == null) return PartnerFinanceResult.Fail("Không xác định được đối tác.");

                var alreadyReversed = _context.PartnerAdvanceTransactions.Any(t =>
                    t.RelatedTxnId == original.Id && t.TxnType == PartnerAdvanceTxnTypes.Reversal);
                if (alreadyReversed) return PartnerFinanceResult.Fail("Giao dịch này đã được đảo trước đó.");

                LockPartner(txnPartner.Value);
                LockLot(original.LotId);
                if (original.InvoiceId.HasValue) LockInvoice(original.InvoiceId.Value);

                var reversal = new PartnerAdvanceTransaction
                {
                    LotId = original.LotId,
                    PartnerId = original.PartnerId,
                    TxnType = PartnerAdvanceTxnTypes.Reversal,
                    SourceType = original.SourceType,
                    Amount = -original.Amount, // + hoàn về lot
                    InvoiceId = original.InvoiceId,
                    RelatedTxnId = original.Id,
                    Reason = reason.Trim(),
                    ActorId = actorId,
                    CreatedTime = DateTime.Now
                };
                _context.PartnerAdvanceTransactions.Add(reversal);
                _context.SaveChanges();

                var originalEntry = _context.PartnerDebtEntries
                    .Where(e => e.EntryType == PartnerDebtEntryTypes.Payment
                        && (e.ReferenceType == "Advance" || e.ReferenceType == "Credit")
                        && e.ReferenceId == original.Id)
                    .OrderByDescending(e => e.Id).FirstOrDefault();
                _context.PartnerDebtEntries.Add(new PartnerDebtEntry
                {
                    PartnerId = original.PartnerId,
                    EntryType = PartnerDebtEntryTypes.Reversal,
                    Amount = -original.Amount, // + phục hồi nợ hóa đơn
                    ReferenceType = originalEntry?.ReferenceType ?? "Advance",
                    ReferenceId = original.Id,
                    Reason = reason.Trim(),
                    ActorId = actorId,
                    RelatedEntryId = originalEntry?.Id,
                    CreatedTime = DateTime.Now
                });

                _context.PartnerAuditLogs.Add(Audit(original.PartnerId, actorId,
                    "Partner.Advance.Reverse", "PartnerAdvanceTransaction", txnId, null,
                    JsonSerializer.Serialize(new { original.Amount, original.InvoiceId }), reason.Trim()));
                CompleteRequest(req, reversal.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok("Đã đảo giao dịch sử dụng ứng trước.", reversal.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>Đảo credit của lot Advance — chỉ khi lot chưa sử dụng đồng nào.</summary>
        public PartnerFinanceResult ReverseAdvanceCredit(int lotId, string reason, int actorId, string? requestKey) =>
            ReverseCreditLotCore(lotId, PartnerCreditSources.Advance, reason, actorId, requestKey,
                "PartnerAdvanceCreditReverse", "Partner.Advance.CreditReverse");

        /// <summary>Đảo credit của lot ReturnCredit — chỉ khi lot chưa sử dụng đồng nào.</summary>
        public PartnerFinanceResult ReverseReturnCredit(int lotId, string reason, int actorId, string? requestKey) =>
            ReverseCreditLotCore(lotId, PartnerCreditSources.ReturnCredit, reason, actorId, requestKey,
                "PartnerReturnCreditReverse", "Partner.ReturnCredit.Reverse");

        private PartnerFinanceResult ReverseCreditLotCore(int lotId, int expectedSource,
            string reason, int actorId, string? requestKey, string requestType, string auditAction)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerFinanceResult.Fail("Đảo giao dịch bắt buộc có lý do.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"radvc-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint(requestType, lotId, reason);
            var lotPartner = _context.PartnerAdvanceLots.AsNoTracking()
                .Where(l => l.Id == lotId).Select(l => (int?)l.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, requestType, fingerprint, lotPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, requestType, fingerprint, lotPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, requestType, fingerprint, lotPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                var lot = _context.PartnerAdvanceLots.FirstOrDefault(l => l.Id == lotId);
                if (lot == null) return PartnerFinanceResult.Fail("Không tìm thấy lot credit.");
                if (lotPartner == null) return PartnerFinanceResult.Fail("Không xác định được đối tác.");

                LockPartner(lotPartner.Value);
                var lockedLot = LockLot(lotId);
                if (lockedLot == null) return PartnerFinanceResult.Fail("Không tìm thấy lot credit.");
                if (lockedLot.SourceType != expectedSource)
                    return PartnerFinanceResult.Fail("Lot không thuộc nguồn credit tương ứng.");
                if (lockedLot.ReversedAt != null)
                    return PartnerFinanceResult.Fail("Lot này đã được đảo trước đó.");

                var used = _context.PartnerAdvanceTransactions
                    .Where(t => t.LotId == lotId && t.TxnType != PartnerAdvanceTxnTypes.Credit)
                    .Sum(t => (decimal?)t.Amount) ?? 0m;
                if (used != 0)
                    return PartnerFinanceResult.Fail("Lot đã phát sinh sử dụng — phải đảo các giao dịch sử dụng trước.");

                var creditTxn = _context.PartnerAdvanceTransactions
                    .Where(t => t.LotId == lotId && t.TxnType == PartnerAdvanceTxnTypes.Credit)
                    .OrderByDescending(t => t.Id).FirstOrDefault();
                if (creditTxn == null) return PartnerFinanceResult.Fail("Lot không có giao dịch credit gốc.");

                var reversal = new PartnerAdvanceTransaction
                {
                    LotId = lotId,
                    PartnerId = lot.PartnerId,
                    TxnType = PartnerAdvanceTxnTypes.Reversal,
                    SourceType = expectedSource,
                    Amount = -creditTxn.Amount,
                    RelatedTxnId = creditTxn.Id,
                    Reason = reason.Trim(),
                    ActorId = actorId,
                    CreatedTime = DateTime.Now
                };
                _context.PartnerAdvanceTransactions.Add(reversal);
                lockedLot.ReversedAt = DateTime.Now;
                lockedLot.ReversedBy = actorId;
                lockedLot.ReversalReason = reason.Trim();

                _context.PartnerAuditLogs.Add(Audit(lot.PartnerId, actorId,
                    auditAction, "PartnerAdvanceLot", lotId, null,
                    JsonSerializer.Serialize(new { lot.OriginalAmount, lockedLot.PaymentId, lockedLot.SourceId }), reason.Trim()));
                CompleteRequest(req, lotId);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok("Đã đảo credit của lot — số dư trở về 0.", lotId);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        // ================= PRIVATE =================

        // ---------- FinancialRequest (idempotency cấp request) ----------

        private static string Trunc(string s, int max) => s.Length <= max ? s : s[..max];

        private static string Fingerprint(string requestType, params object?[] parts)
        {
            var raw = requestType + "|" + string.Join("|", parts.Select(p => p?.ToString() ?? ""));
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
        }

        /// <summary>Trả null nếu request mới; trả result nếu request đã tồn tại.</summary>
        private PartnerFinanceResult? TryReplayRequest(string? requestKey, string requestType,
            string fingerprint, int partnerId, int actorId)
        {
            var existing = _context.FinancialRequests.AsNoTracking()
                .FirstOrDefault(r => r.RequestKey == requestKey);
            if (existing == null) return null;
            if (existing.RequestFingerprint != fingerprint)
                return PartnerFinanceResult.Fail("Khóa yêu cầu đã được dùng với nội dung khác.");
            if (existing.Status == "Completed")
                return PartnerFinanceResult.Ok("Yêu cầu đã được xử lý trước đó.", existing.ResultEntityId ?? 0);
            return PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
        }

        /// <summary>Thêm request Processing trong transaction hiện tại; null = trùng khóa (duy nhất race).</summary>
        private FinancialRequest? BeginRequest(string requestKey, string requestType,
            string fingerprint, int partnerId, int actorId)
        {
            try
            {
                var req = new FinancialRequest
                {
                    RequestKey = requestKey,
                    RequestType = requestType,
                    RequestFingerprint = fingerprint,
                    Status = "Processing",
                    PartnerId = partnerId > 0 ? partnerId : null,
                    CreatedBy = actorId,
                    CreatedAt = DateTime.Now
                };
                _context.FinancialRequests.Add(req);
                _context.SaveChanges();
                return req;
            }
            catch (DbUpdateException)
            {
                _context.ChangeTracker.Clear();
                return null;
            }
        }

        private void CompleteRequest(FinancialRequest req, int resultEntityId)
        {
            req.Status = "Completed";
            req.ResultEntityId = resultEntityId;
            req.CompletedAt = DateTime.Now;
        }

        // ---------- Khóa dòng & tính toán ----------

        private Partner? LockPartner(int partnerId) =>
            _context.Partners
                .FromSqlRaw("SELECT * FROM Partners WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", partnerId)
                .AsNoTracking().FirstOrDefault();

        private PartnerPayment? LockPayment(int paymentId) =>
            _context.PartnerPayments
                .FromSqlRaw("SELECT * FROM PartnerPayments WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", paymentId)
                .FirstOrDefault();

        private PartnerInvoice? LockInvoice(int invoiceId) =>
            _context.PartnerInvoices
                .FromSqlRaw("SELECT * FROM PartnerInvoices WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", invoiceId)
                .FirstOrDefault();

        private PartnerAdvanceLot? LockLot(int lotId) =>
            _context.PartnerAdvanceLots
                .FromSqlRaw("SELECT * FROM PartnerAdvanceLots WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", lotId)
                .FirstOrDefault();

        /// <summary>Số dư còn lại của lot = SUM(Amount các txn), đã gồm credit gốc.</summary>
        private decimal LotRemaining(int lotId) =>
            _context.PartnerAdvanceTransactions.AsNoTracking()
                .Where(t => t.LotId == lotId)
                .Sum(t => (decimal?)t.Amount) ?? 0m;

        /// <summary>Tự phân bổ: quá hạn trước, sau đó FIFO theo ngày hóa đơn.</summary>
        private List<(int InvoiceId, decimal Amount)> BuildAutoAllocation(int partnerId, decimal unallocated)
        {
            var plan = new List<(int, decimal)>();
            var remaining = unallocated;
            foreach (var inv in ListAllocatableInvoices(partnerId))
            {
                if (remaining <= 0) break;
                var take = Math.Min(inv.Outstanding, remaining);
                if (take <= 0) continue;
                plan.Add((inv.InvoiceId, take));
                remaining -= take;
            }
            return plan;
        }

        private static PartnerAuditLog Audit(int partnerId, int actorId, string action,
            string entityType, int entityId, string? before, string? after, string? reason = null) =>
            new()
            {
                PartnerId = partnerId,
                ActorId = actorId,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                BeforeData = before,
                AfterData = after,
                Reason = reason,
                Result = "Success",
                CreatedTime = DateTime.Now
            };
    }
}
