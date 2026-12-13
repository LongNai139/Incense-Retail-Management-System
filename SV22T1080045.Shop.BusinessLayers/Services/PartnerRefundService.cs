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
    /// Hoàn tiền Partner Phase 6.
    /// Nguồn tiền duy nhất được hoàn: PartnerPayments Status=Confirmed,
    /// trừ phần đã phân bổ vào hóa đơn, đã chuyển ứng trước, đã post sổ kiểu
    /// Phase 3 (ReferenceType="Payment") và đã reserve/hoàn cho refund khác.
    /// ReturnCredit/Advance/công nợ/pending/reversed KHÔNG phải nguồn hoàn.
    /// Reserve ghi PartnerRefundSources (provenance từng phiếu thu);
    /// execution ghi PartnerRefundExecutions append-only — không tạo
    /// PartnerPayment giả, không ghi PartnerDebtEntries.
    /// Lock order: Partner → RefundRequest — serialize với mọi mutation finance
    /// khác của cùng partner (chúng đều lock Partner đầu tiên).
    /// </summary>
    public class PartnerRefundService : IPartnerRefundService
    {
        private static readonly CultureInfo VndCulture = CultureInfo.GetCultureInfo("vi-VN");

        private readonly ShopDbContext _context;
        private readonly IPartnerEmailNotifier? _email;

        public PartnerRefundService(ShopDbContext context, IPartnerEmailNotifier? emailNotifier = null)
        {
            _context = context;
            _email = emailNotifier;
        }

        // ================= TRUY VẤN =================

        public List<PartnerRefundRequest> ListRefunds(int? partnerId = null, int? status = null)
        {
            var q = _context.PartnerRefundRequests.AsNoTracking()
                .Include(r => r.PartnerReturn).Include(r => r.Partner).AsQueryable();
            if (partnerId is > 0) q = q.Where(r => r.PartnerId == partnerId);
            if (status.HasValue) q = q.Where(r => r.Status == status.Value);
            return q.OrderByDescending(r => r.Id).Take(300).ToList();
        }

        public PartnerRefundDetail? GetRefundDetail(int id)
        {
            var r = _context.PartnerRefundRequests.AsNoTracking()
                .Include(x => x.PartnerReturn)
                .Include(x => x.Partner)
                .Include(x => x.Sources).ThenInclude(s => s.Payment)
                .Include(x => x.Executions)
                .FirstOrDefault(x => x.Id == id);
            if (r == null) return null;
            return new PartnerRefundDetail
            {
                Id = r.Id,
                ReturnCode = r.PartnerReturn?.ReturnCode ?? "",
                ReturnId = r.PartnerReturnId,
                PartnerId = r.PartnerId,
                PartnerName = r.Partner?.CompanyName ?? $"#{r.PartnerId}",
                Amount = r.Amount,
                Status = r.Status,
                Reason = r.Reason,
                StatusReason = r.StatusReason,
                CreatedBy = r.CreatedBy,
                CreatedTime = r.CreatedTime,
                ApprovedBy = r.ApprovedBy,
                ApprovedAt = r.ApprovedAt,
                UpdatedTime = r.UpdatedTime,
                Sources = r.Sources.OrderBy(s => s.Id).Select(s => new PartnerRefundSourceInfo
                {
                    PaymentId = s.PaymentId,
                    PaymentCode = s.Payment?.PaymentCode ?? $"#{s.PaymentId}",
                    Amount = s.Amount
                }).ToList(),
                Executions = r.Executions.OrderBy(e => e.Id).Select(e => new PartnerRefundExecutionInfo
                {
                    Id = e.Id,
                    ExecutionType = e.ExecutionType,
                    Amount = e.Amount,
                    ReferenceNo = e.ReferenceNo,
                    Note = e.Note,
                    ActorId = e.ActorId,
                    CreatedTime = e.CreatedTime
                }).ToList(),
                RefundableBalance = GetRefundableBalance(r.PartnerId)
            };
        }

        /// <summary>
        /// Tính refundable theo từng phiếu thu Confirmed của partner:
        /// refundable = Amount − allocations(hiệu lực) − advance lots(hiệu lực)
        /// − legacy applied (ReferenceType="Payment") − refund reserve/đã hoàn.
        /// </summary>
        private List<PartnerRefundablePayment> ComputeRefundable(int partnerId)
        {
            var payments = _context.PartnerPayments.AsNoTracking()
                .Where(p => p.PartnerId == partnerId && !p.IsDeleted
                    && p.Status == PartnerReceiptStatuses.Confirmed)
                .OrderBy(p => p.Id).ToList();
            if (payments.Count == 0) return new();
            var paymentIds = payments.Select(p => p.Id).ToList();

            var allocated = _context.PartnerPaymentAllocations.AsNoTracking()
                .Where(a => paymentIds.Contains(a.PaymentId) && a.ReversedAt == null)
                .GroupBy(a => a.PaymentId)
                .Select(g => new { PaymentId = g.Key, Sum = g.Sum(a => a.Amount) })
                .ToDictionary(x => x.PaymentId, x => x.Sum);
            var toAdvance = _context.PartnerAdvanceLots.AsNoTracking()
                .Where(l => l.PaymentId != null && paymentIds.Contains(l.PaymentId.Value)
                    && l.ReversedAt == null)
                .GroupBy(l => l.PaymentId!.Value)
                .Select(g => new { PaymentId = g.Key, Sum = g.Sum(l => l.OriginalAmount) })
                .ToDictionary(x => x.PaymentId, x => x.Sum);
            var paymentIdsLong = paymentIds.Select(x => (long)x).ToList();
            var legacyApplied = _context.PartnerDebtEntries.AsNoTracking()
                .Where(e => (e.EntryType == PartnerDebtEntryTypes.Payment
                        || e.EntryType == PartnerDebtEntryTypes.Reversal)
                    && e.ReferenceType == "Payment"
                    && paymentIdsLong.Contains(e.ReferenceId))
                .GroupBy(e => (int)e.ReferenceId)
                .Select(g => new { PaymentId = g.Key, Sum = g.Sum(e => -e.Amount) })
                .ToDictionary(x => x.PaymentId, x => x.Sum);
            var refundUsed = _context.PartnerRefundSources.AsNoTracking()
                .Where(s => paymentIds.Contains(s.PaymentId))
                .Join(_context.PartnerRefundRequests.AsNoTracking(),
                    s => s.RefundRequestId, r => r.Id, (s, r) => new { s, r })
                .Where(x => x.r.Status == PartnerRefundStatuses.Approved
                    || x.r.Status == PartnerRefundStatuses.Processing
                    || x.r.Status == PartnerRefundStatuses.Succeeded)
                .GroupBy(x => x.s.PaymentId)
                .Select(g => new { PaymentId = g.Key, Sum = g.Sum(x => x.s.Amount) })
                .ToDictionary(x => x.PaymentId, x => x.Sum);

            return payments.Select(p =>
            {
                var alloc = allocated.GetValueOrDefault(p.Id);
                var adv = toAdvance.GetValueOrDefault(p.Id);
                var leg = legacyApplied.GetValueOrDefault(p.Id);
                var used = refundUsed.GetValueOrDefault(p.Id);
                var refundable = p.Amount - alloc - adv - leg - used;
                return new PartnerRefundablePayment
                {
                    PaymentId = p.Id,
                    PaymentCode = p.PaymentCode,
                    PaidAt = p.PaidAt,
                    Amount = p.Amount,
                    AllocatedAmount = alloc,
                    AdvanceAmount = adv,
                    LegacyAppliedAmount = leg,
                    RefundUsedAmount = used,
                    RefundableAmount = refundable > 0 ? refundable : 0m
                };
            }).ToList();
        }

        public List<PartnerRefundablePayment> ListRefundablePayments(int partnerId) =>
            ComputeRefundable(partnerId);

        public decimal GetRefundableBalance(int partnerId) =>
            ComputeRefundable(partnerId).Sum(p => p.RefundableAmount);

        // ================= VÒNG ĐỜI =================

        public PartnerFinanceResult ApproveRefund(int refundId, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"raprf-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerRefundApprove", refundId);
            var refundPartner = _context.PartnerRefundRequests.AsNoTracking()
                .Where(r => r.Id == refundId)
                .Select(r => (int?)r.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerRefundApprove", fingerprint, refundPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerRefundApprove", fingerprint, refundPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerRefundApprove", fingerprint, refundPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }
                if (refundPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu hoàn tiền.");

                LockPartner(refundPartner.Value);
                var refund = LockRefund(refundId);
                if (refund == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu hoàn tiền.");
                if (refund.Status is not (PartnerRefundStatuses.Pending or PartnerRefundStatuses.Failed))
                    return PartnerFinanceResult.Fail("Chỉ duyệt được yêu cầu đang chờ xử lý.");
                if (refund.CreatedBy == actorId)
                    return PartnerFinanceResult.Fail("Người duyệt phải khác người tạo yêu cầu.");

                // Reserve nguồn tiền FIFO theo phiếu thu — revalidate sau lock.
                var sources = ComputeRefundable(refund.PartnerId)
                    .Where(p => p.RefundableAmount > 0).ToList();
                var remaining = refund.Amount;
                var picked = new List<(int PaymentId, decimal Amount)>();
                foreach (var p in sources)
                {
                    if (remaining <= 0) break;
                    var take = Math.Min(p.RefundableAmount, remaining);
                    picked.Add((p.PaymentId, take));
                    remaining -= take;
                }
                if (remaining > 0)
                    return PartnerFinanceResult.Fail(
                        $"Nguồn tiền khả dụng không đủ: còn thiếu {remaining.ToString("N0", VndCulture)}đ. " +
                        "Cần xử lý thủ công hoặc điều chỉnh yêu cầu.");

                foreach (var (paymentId, amount) in picked)
                {
                    _context.PartnerRefundSources.Add(new PartnerRefundSource
                    {
                        RefundRequestId = refund.Id,
                        PaymentId = paymentId,
                        Amount = amount,
                        CreatedTime = DateTime.Now
                    });
                }

                refund.Status = PartnerRefundStatuses.Approved;
                refund.ApprovedBy = actorId;
                refund.ApprovedAt = DateTime.Now;
                refund.StatusReason = null;
                refund.UpdatedTime = DateTime.Now;
                _context.PartnerAuditLogs.Add(Audit(refund.PartnerId, actorId,
                    "Partner.Refund.Approve", "PartnerRefundRequest", refund.Id, null,
                    JsonSerializer.Serialize(new
                    {
                        refund.Id,
                        refund.Amount,
                        sources = picked.Select(p => new { p.PaymentId, p.Amount })
                    })));
                _email?.Enqueue(PartnerEmailEventTypes.RefundApproved, "PartnerRefundRequest", refund.Id,
                    refund.PartnerId, RefundPayload(refund, "Đã duyệt", null));
                CompleteRequest(req, refund.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã duyệt yêu cầu hoàn {refund.Amount.ToString("N0", VndCulture)}đ.", refund.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult RejectRefund(int refundId, string reason, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerFinanceResult.Fail("Từ chối yêu cầu bắt buộc có lý do.");
            return TransitionRefund(refundId, actorId, requestKey, "PartnerRefundReject",
                new[] { PartnerRefundStatuses.Pending, PartnerRefundStatuses.Approved, PartnerRefundStatuses.Failed },
                PartnerRefundStatuses.Rejected, "Partner.Refund.Reject", reason.Trim());
        }

        public PartnerFinanceResult CancelRefund(int refundId, string reason, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerFinanceResult.Fail("Hủy yêu cầu bắt buộc có lý do.");
            return TransitionRefund(refundId, actorId, requestKey, "PartnerRefundCancel",
                new[] { PartnerRefundStatuses.Pending, PartnerRefundStatuses.Approved, PartnerRefundStatuses.Failed },
                PartnerRefundStatuses.Cancelled, "Partner.Refund.Cancel", reason.Trim());
        }

        public PartnerFinanceResult StartProcessing(int refundId, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            return TransitionRefund(refundId, actorId, requestKey, "PartnerRefundStart",
                new[] { PartnerRefundStatuses.Approved }, PartnerRefundStatuses.Processing,
                "Partner.Refund.Start", "Đã bắt đầu chuyển tiền hoàn.");
        }

        public PartnerFinanceResult RecordRefundResult(int refundId, bool success,
            string? referenceNo, string? note, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"rexec-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerRefundResult", refundId, success, referenceNo, note);
            var refundPartner = _context.PartnerRefundRequests.AsNoTracking()
                .Where(r => r.Id == refundId)
                .Select(r => (int?)r.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerRefundResult", fingerprint, refundPartner ?? 0, actorId);
            if (replay != null) return replay;

            if (success && string.IsNullOrWhiteSpace(referenceNo))
                return PartnerFinanceResult.Fail("Hoàn tiền thành công bắt buộc có mã giao dịch tham chiếu.");
            if (!success && string.IsNullOrWhiteSpace(note))
                return PartnerFinanceResult.Fail("Ghi nhận thất bại bắt buộc có lý do.");

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerRefundResult", fingerprint, refundPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerRefundResult", fingerprint, refundPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }
                if (refundPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu hoàn tiền.");

                LockPartner(refundPartner.Value);
                var refund = LockRefund(refundId);
                if (refund == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu hoàn tiền.");
                if (refund.Status is not (PartnerRefundStatuses.Approved or PartnerRefundStatuses.Processing))
                    return PartnerFinanceResult.Fail("Chỉ ghi nhận kết quả cho yêu cầu đã duyệt/đang xử lý.");

                var now = DateTime.Now;
                var noteText = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
                if (success)
                {
                    refund.Status = PartnerRefundStatuses.Succeeded;
                    refund.StatusReason = null;
                    // Sources giữ nguyên — trở thành actual refunded, provenance còn truy xuất.
                }
                else
                {
                    refund.Status = PartnerRefundStatuses.Failed;
                    refund.StatusReason = noteText;
                    // Giải phóng reservation — tiền quay lại pool refundable.
                    var held = _context.PartnerRefundSources.Where(s => s.RefundRequestId == refund.Id);
                    _context.PartnerRefundSources.RemoveRange(held);
                }
                refund.UpdatedTime = now;

                _context.PartnerRefundExecutions.Add(new PartnerRefundExecution
                {
                    RefundRequestId = refund.Id,
                    ExecutionType = success
                        ? PartnerRefundExecutionTypes.Success
                        : PartnerRefundExecutionTypes.Failure,
                    Amount = refund.Amount,
                    ReferenceNo = string.IsNullOrWhiteSpace(referenceNo) ? null : referenceNo.Trim(),
                    Note = noteText,
                    ActorId = actorId,
                    CreatedTime = now
                });

                _context.PartnerAuditLogs.Add(Audit(refund.PartnerId, actorId,
                    success ? "Partner.Refund.Succeed" : "Partner.Refund.Fail",
                    "PartnerRefundRequest", refund.Id, null,
                    JsonSerializer.Serialize(new
                    {
                        refund.Id, refund.Amount, referenceNo, success
                    }), noteText));
                _email?.Enqueue(
                    success ? PartnerEmailEventTypes.RefundSucceeded : PartnerEmailEventTypes.RefundFailed,
                    "PartnerRefundRequest", refund.Id, refund.PartnerId,
                    RefundPayload(refund, success ? "Thành công" : "Thất bại",
                        success ? referenceNo : noteText));
                CompleteRequest(req, refund.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok(
                    success ? $"Đã ghi nhận hoàn tiền {refund.Amount.ToString("N0", VndCulture)}đ." : $"Đã ghi nhận thất bại: {refund.Amount.ToString("N0", VndCulture)}đ.",
                    refund.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult ReverseRefund(int refundId, string referenceNo, string reason,
            int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(referenceNo))
                return PartnerFinanceResult.Fail("Đảo khoản hoàn bắt buộc có mã giao dịch tham chiếu thực tế.");
            if (string.IsNullOrWhiteSpace(reason))
                return PartnerFinanceResult.Fail("Đảo khoản hoàn bắt buộc có lý do.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"rrev-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerRefundReverse", refundId, referenceNo, reason);
            var refundPartner = _context.PartnerRefundRequests.AsNoTracking()
                .Where(r => r.Id == refundId)
                .Select(r => (int?)r.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerRefundReverse", fingerprint, refundPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerRefundReverse", fingerprint, refundPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerRefundReverse", fingerprint, refundPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }
                if (refundPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu hoàn tiền.");

                LockPartner(refundPartner.Value);
                var refund = LockRefund(refundId);
                if (refund == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu hoàn tiền.");
                if (refund.Status != PartnerRefundStatuses.Succeeded)
                    return PartnerFinanceResult.Fail("Chỉ đảo được khoản hoàn đã thành công.");

                var now = DateTime.Now;
                refund.Status = PartnerRefundStatuses.Reversed;
                refund.StatusReason = reason.Trim();
                refund.UpdatedTime = now;
                _context.PartnerRefundExecutions.Add(new PartnerRefundExecution
                {
                    RefundRequestId = refund.Id,
                    ExecutionType = PartnerRefundExecutionTypes.Reversal,
                    Amount = refund.Amount,
                    ReferenceNo = referenceNo.Trim(),
                    Note = reason.Trim(),
                    ActorId = actorId,
                    CreatedTime = now
                });
                _context.PartnerAuditLogs.Add(Audit(refund.PartnerId, actorId,
                    "Partner.Refund.Reverse", "PartnerRefundRequest", refund.Id, null,
                    JsonSerializer.Serialize(new { refund.Id, refund.Amount, referenceNo }), reason.Trim()));
                CompleteRequest(req, refund.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã đảo khoản hoàn {refund.Amount.ToString("N0", VndCulture)}đ.", refund.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        // ================= PRIVATE =================

        /// <summary>Chuyển trạng thái refund đơn giản (Reject/Cancel/StartProcessing).</summary>
        private PartnerFinanceResult TransitionRefund(int refundId, int actorId, string? requestKey,
            string requestType, int[] fromStatuses, int targetStatus, string auditAction, string auditDetail)
        {
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"{requestType[..4].ToLower()}-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint(requestType, refundId, auditDetail);
            var refundPartner = _context.PartnerRefundRequests.AsNoTracking()
                .Where(r => r.Id == refundId)
                .Select(r => (int?)r.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, requestType, fingerprint, refundPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, requestType, fingerprint, refundPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, requestType, fingerprint, refundPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }
                if (refundPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu hoàn tiền.");

                LockPartner(refundPartner.Value);
                var refund = LockRefund(refundId);
                if (refund == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu hoàn tiền.");
                if (!fromStatuses.Contains(refund.Status))
                    return PartnerFinanceResult.Fail("Yêu cầu hoàn tiền không ở trạng thái cho phép thao tác này.");

                // Giải phóng reservation khi chuyển sang trạng thái kết thúc
                // (Rejected/Cancelled). Processing vẫn giữ tiền đang chuyển.
                if (targetStatus is PartnerRefundStatuses.Rejected or PartnerRefundStatuses.Cancelled)
                {
                    var held = _context.PartnerRefundSources.Where(s => s.RefundRequestId == refund.Id);
                    _context.PartnerRefundSources.RemoveRange(held);
                }

                refund.Status = targetStatus;
                refund.StatusReason = auditDetail;
                refund.UpdatedTime = DateTime.Now;
                _context.PartnerAuditLogs.Add(Audit(refund.PartnerId, actorId,
                    auditAction, "PartnerRefundRequest", refund.Id, null,
                    JsonSerializer.Serialize(new { refund.Id, refund.Amount, to = targetStatus }), auditDetail));
                CompleteRequest(req, refund.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã cập nhật yêu cầu hoàn {refund.Amount.ToString("N0", VndCulture)}đ.", refund.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        // ---------- Khóa ----------

        private Partner? LockPartner(int partnerId) =>
            _context.Partners
                .FromSqlRaw("SELECT * FROM Partners WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", partnerId)
                .AsNoTracking().FirstOrDefault();

        private PartnerRefundRequest? LockRefund(int refundId) =>
            _context.PartnerRefundRequests
                .FromSqlRaw("SELECT * FROM PartnerRefundRequests WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", refundId)
                .FirstOrDefault();

        // ---------- FinancialRequest (idempotency cấp request) ----------

        private static string Fingerprint(string requestType, params object?[] parts)
        {
            var raw = requestType + "|" + string.Join("|", parts.Select(p => p?.ToString() ?? ""));
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
        }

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

        private static PartnerEmailPayload RefundPayload(PartnerRefundRequest refund,
            string statusText, string? note) =>
            new($"YCTH-{refund.Id:D6}", refund.Amount, DateTime.Now,
                statusText, note, $"/PartnerRefund/RefundDetail/{refund.Id}");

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
