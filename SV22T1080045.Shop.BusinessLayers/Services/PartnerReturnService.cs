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
    /// Trả hàng đối tác Phase 5.
    /// Vòng đời: Draft → Submitted → Approved|Rejected → Received → Accepted → FinancialResolved.
    /// Số lượng cam kết theo OrderDetail tính từ PartnerReturnLines của các return
    /// chưa kết thúc (Draft..Accepted) — nhiều request đồng thời không vượt giới hạn.
    /// ReturnCredit dùng chung PartnerAdvanceLots/Transactions với SourceType=ReturnCredit
    /// — một sổ credit duy nhất; UsePartnerCredit (PartnerFinanceService) tiêu ReturnCredit trước.
    /// Lock order: Partner → Order → OrderDetails (Id) → Return → Lot — không deadlock với Phase 4.
    /// </summary>
    public class PartnerReturnService : IPartnerReturnService
    {
        private static readonly CultureInfo VndCulture = CultureInfo.GetCultureInfo("vi-VN");

        private readonly ShopDbContext _context;
        private readonly IInventoryService _inventory;
        private readonly IPartnerEmailNotifier? _email;

        public PartnerReturnService(ShopDbContext context, IInventoryService inventory,
            IPartnerEmailNotifier? emailNotifier = null)
        {
            _context = context;
            _inventory = inventory;
            _email = emailNotifier;
        }

        // ================= TRUY VẤN =================

        public List<PartnerReturn> ListReturns(int? partnerId = null, int? status = null,
            DateTime? from = null, DateTime? to = null)
        {
            var q = _context.PartnerReturns.AsNoTracking().AsQueryable();
            if (partnerId is > 0) q = q.Where(r => r.PartnerId == partnerId);
            if (status.HasValue) q = q.Where(r => r.Status == status.Value);
            if (from.HasValue) q = q.Where(r => r.CreatedTime >= from.Value);
            if (to.HasValue) q = q.Where(r => r.CreatedTime < to.Value);
            return q.OrderByDescending(r => r.Id).Take(500).ToList();
        }

        public PartnerReturn? GetReturn(int id) =>
            _context.PartnerReturns.AsNoTracking()
                .Include(r => r.Partner)
                .Include(r => r.Order)
                .Include(r => r.PartnerInvoice)
                .Include(r => r.Lines).ThenInclude(l => l.OrderDetail)
                .FirstOrDefault(r => r.Id == id && !r.IsDeleted);

        public List<PartnerReturnableOrder> ListReturnableOrders(int? partnerId = null)
        {
            var q = _context.Orders.AsNoTracking()
                .Where(o => !o.IsDeleted
                    && o.Status == OrderStatuses.Completed
                    && o.PartnerId != null
                    && o.PaymentMethod == OrderPaymentMethods.Partner);
            if (partnerId is > 0) q = q.Where(o => o.PartnerId == partnerId);
            var orders = q.OrderByDescending(o => o.Id).Take(300).ToList();
            if (orders.Count == 0) return new();

            var orderIds = orders.Select(o => o.Id).ToList();
            var details = _context.OrderDetails.AsNoTracking()
                .Where(d => orderIds.Contains(d.OrderId)).ToList();
            var committed = CommittedQuantities(details.Select(d => d.Id).ToList());

            return orders.Select(o =>
            {
                var lines = details.Where(d => d.OrderId == o.Id).ToList();
                var returnable = lines.Count(d =>
                    d.Quantity - committed.GetValueOrDefault(d.Id) > 0);
                return new PartnerReturnableOrder
                {
                    OrderId = o.Id,
                    OrderDate = o.OrderDate,
                    DeliveredAt = o.DeliveredAt,
                    ShippingName = o.ShippingName ?? "",
                    ItemCount = lines.Sum(d => d.Quantity),
                    TotalAmount = lines.Sum(d => (decimal)d.Quantity * d.UnitPrice),
                    ReturnableLineCount = returnable
                };
            }).Where(x => x.ReturnableLineCount > 0).ToList();
        }

        public List<PartnerReturnableLine> GetOrderReturnableLines(int orderId)
        {
            var details = _context.OrderDetails.AsNoTracking()
                .Include(d => d.Product)
                .Where(d => d.OrderId == orderId).ToList();
            if (details.Count == 0) return new();
            var committed = CommittedQuantities(details.Select(d => d.Id).ToList());
            return details.Select(d => new PartnerReturnableLine
            {
                OrderDetailId = d.Id,
                ProductId = d.ProductId,
                ProductName = string.IsNullOrWhiteSpace(d.ProductName)
                    ? d.Product?.ProductName ?? $"#{d.ProductId}"
                    : d.ProductName,
                OrderedQuantity = d.Quantity,
                CommittedQuantity = committed.GetValueOrDefault(d.Id),
                RemainingQuantity = d.Quantity - committed.GetValueOrDefault(d.Id),
                UnitPrice = d.UnitPrice
            }).OrderBy(l => l.OrderDetailId).ToList();
        }

        public decimal GetAcceptedCreditTotal(int returnId) =>
            _context.PartnerReturnLines.AsNoTracking()
                .Where(l => l.PartnerReturnId == returnId)
                .Sum(l => (decimal?)l.CreditAmount) ?? 0m;

        // ================= VÒNG ĐỜI =================

        public PartnerFinanceResult CreateReturnDraft(int orderId,
            List<PartnerReturnLineInput> lines, string reason, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerFinanceResult.Fail("Lý do trả hàng là bắt buộc.");
            if (lines == null) return PartnerFinanceResult.Fail("Chưa chọn sản phẩm trả.");
            lines = lines.Where(l => l.Quantity > 0).ToList();
            if (lines.Count == 0)
                return PartnerFinanceResult.Fail("Chưa chọn sản phẩm trả.");
            if (lines.Any(l => l.OrderDetailId <= 0 || l.Quantity < 0))
                return PartnerFinanceResult.Fail("Số lượng trả không hợp lệ.");
            if (lines.Select(l => l.OrderDetailId).Distinct().Count() != lines.Count)
                return PartnerFinanceResult.Fail("Mỗi dòng hàng chỉ được nhập một lần.");

            var key = string.IsNullOrWhiteSpace(requestKey) ? $"ret-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerReturnCreate", orderId, reason,
                string.Join(",", lines.OrderBy(l => l.OrderDetailId)
                    .Select(l => $"{l.OrderDetailId}:{l.Quantity}")));
            var orderPartner = _context.Orders.AsNoTracking()
                .Where(o => o.Id == orderId && !o.IsDeleted)
                .Select(o => o.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerReturnCreate", fingerprint, orderPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerReturnCreate", fingerprint, orderPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerReturnCreate", fingerprint, orderPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                var order = LockOrder(orderId);
                if (order == null) return PartnerFinanceResult.Fail("Đơn hàng không tồn tại.");
                if (!IsPartnerOrder(order))
                    return PartnerFinanceResult.Fail("Chỉ tạo trả hàng từ đơn đối tác.");
                if (order.Status != OrderStatuses.Completed)
                    return PartnerFinanceResult.Fail("Chỉ trả hàng từ đơn đã hoàn thành.");
                var partnerId = order.PartnerId!.Value;
                LockPartner(partnerId);

                var detailIds = lines.Select(l => l.OrderDetailId).OrderBy(x => x).ToList();
                var details = LockOrderDetails(detailIds);
                if (details.Count != detailIds.Count)
                    return PartnerFinanceResult.Fail("Có dòng hàng không thuộc đơn này.");
                if (details.Any(d => d.OrderId != orderId))
                    return PartnerFinanceResult.Fail("Có dòng hàng không thuộc đơn này.");

                var committed = CommittedQuantities(detailIds);
                foreach (var input in lines)
                {
                    var detail = details.First(d => d.Id == input.OrderDetailId);
                    var used = committed.GetValueOrDefault(detail.Id);
                    if (used + input.Quantity > detail.Quantity)
                        return PartnerFinanceResult.Fail(
                            $"Sản phẩm dòng #{detail.Id}: yêu cầu {input.Quantity} vượt số lượng còn được trả " +
                            $"({detail.Quantity - used}/{detail.Quantity}).");
                }

                var partnerInvoice = _context.PartnerInvoices.AsNoTracking()
                    .Where(i => i.OrderId == orderId && i.Status == PartnerInvoiceStatuses.Confirmed
                        && !i.IsDeleted)
                    .OrderByDescending(i => i.Id).FirstOrDefault();

                var ret = new PartnerReturn
                {
                    ReturnCode = $"TMP-{Guid.NewGuid():N}"[..30],
                    PartnerId = partnerId,
                    OrderId = orderId,
                    PartnerInvoiceId = partnerInvoice?.Id,
                    Status = PartnerReturnStatuses.Draft,
                    Reason = reason.Trim(),
                    CreatedBy = actorId,
                    CreatedTime = DateTime.Now
                };
                _context.PartnerReturns.Add(ret);
                _context.SaveChanges();
                ret.ReturnCode = $"TRA-{ret.Id:D6}";

                foreach (var input in lines)
                {
                    var detail = details.First(d => d.Id == input.OrderDetailId);
                    _context.PartnerReturnLines.Add(new PartnerReturnLine
                    {
                        PartnerReturnId = ret.Id,
                        OrderDetailId = detail.Id,
                        ProductId = detail.ProductId,
                        RequestedQuantity = input.Quantity,
                        UnitPrice = detail.UnitPrice // snapshot giá gốc đơn hàng
                    });
                }

                _context.PartnerAuditLogs.Add(Audit(partnerId, actorId,
                    "Partner.Return.Create", "PartnerReturn", ret.Id, null,
                    JsonSerializer.Serialize(new { ret.ReturnCode, orderId, lines.Count })));
                CompleteRequest(req, ret.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã tạo yêu cầu trả hàng {ret.ReturnCode}.", ret.Id);
            }
            catch (DbUpdateException)
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                return TryReplayRequest(key, "PartnerReturnCreate", fingerprint, orderPartner ?? 0, actorId)
                    ?? PartnerFinanceResult.Fail("Không tạo được yêu cầu trả hàng, vui lòng thử lại.");
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult SubmitReturn(int returnId, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            return TransitionReturn(returnId, actorId, requestKey, "PartnerReturnSubmit",
                new[] { PartnerReturnStatuses.Draft }, PartnerReturnStatuses.Submitted,
                "Partner.Return.Submit", "Đã gửi yêu cầu trả hàng chờ duyệt.",
                revalidateCommitted: true);
        }

        public PartnerFinanceResult ApproveReturn(int returnId, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"rappr-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerReturnApprove", returnId);
            var retPartner = _context.PartnerReturns.AsNoTracking()
                .Where(r => r.Id == returnId && !r.IsDeleted)
                .Select(r => (int?)r.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerReturnApprove", fingerprint, retPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerReturnApprove", fingerprint, retPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerReturnApprove", fingerprint, retPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }
                if (retPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu trả hàng.");

                LockPartner(retPartner.Value);
                var ret = LockReturn(returnId);
                if (ret == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu trả hàng.");
                if (ret.Status != PartnerReturnStatuses.Submitted)
                    return PartnerFinanceResult.Fail("Chỉ duyệt được yêu cầu đang chờ duyệt.");
                if (ret.CreatedBy == actorId)
                    return PartnerFinanceResult.Fail("Người duyệt phải khác người tạo yêu cầu.");

                ret.Status = PartnerReturnStatuses.Approved;
                ret.UpdatedTime = DateTime.Now;
                _context.PartnerAuditLogs.Add(Audit(ret.PartnerId, actorId,
                    "Partner.Return.Approve", "PartnerReturn", ret.Id, null,
                    JsonSerializer.Serialize(new { ret.ReturnCode })));
                _email?.Enqueue(PartnerEmailEventTypes.ReturnApproved, "PartnerReturn", ret.Id,
                    ret.PartnerId, new PartnerEmailPayload(
                        ret.ReturnCode, null, DateTime.Now,
                        "Đã duyệt", null, $"/PartnerReturn/ReturnDetail/{ret.Id}"));
                CompleteRequest(req, ret.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã duyệt {ret.ReturnCode}.", ret.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult RejectReturn(int returnId, string reason, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerFinanceResult.Fail("Từ chối yêu cầu bắt buộc có lý do.");
            return TransitionReturn(returnId, actorId, requestKey, "PartnerReturnReject",
                new[] { PartnerReturnStatuses.Draft, PartnerReturnStatuses.Submitted },
                PartnerReturnStatuses.Rejected, "Partner.Return.Reject", reason.Trim());
        }

        public PartnerFinanceResult ReceiveReturn(int returnId, List<PartnerReturnReceivedLine> received,
            int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"rrecv-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerReturnReceive", returnId,
                string.Join(",", (received ?? new()).OrderBy(r => r.LineId)
                    .Select(r => $"{r.LineId}:{r.ReceivedQuantity}")));
            var retPartner = _context.PartnerReturns.AsNoTracking()
                .Where(r => r.Id == returnId && !r.IsDeleted)
                .Select(r => (int?)r.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerReturnReceive", fingerprint, retPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerReturnReceive", fingerprint, retPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerReturnReceive", fingerprint, retPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }
                if (retPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu trả hàng.");

                LockPartner(retPartner.Value);
                var ret = LockReturn(returnId);
                if (ret == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu trả hàng.");
                if (ret.Status != PartnerReturnStatuses.Approved)
                    return PartnerFinanceResult.Fail("Chỉ ghi nhận hàng cho yêu cầu đã duyệt.");

                // Revalidate số lượng cam kết sau lock — chặn return khác đã nhận
                // phần số lượng này trong lúc chờ.
                var freshLines = _context.PartnerReturnLines.Where(l => l.PartnerReturnId == ret.Id).ToList();
                var detailIds = freshLines.Select(l => l.OrderDetailId).Distinct().ToList();
                LockOrderAndDetails(ret.OrderId, detailIds);
                var committed = CommittedQuantities(detailIds, excludeReturnId: ret.Id);
                var orderedQty = _context.OrderDetails.AsNoTracking()
                    .Where(d => detailIds.Contains(d.Id))
                    .ToDictionary(d => d.Id, d => d.Quantity);
                var inputMap = (received ?? new()).GroupBy(r => r.LineId)
                    .ToDictionary(g => g.Key, g => g.Sum(r => r.ReceivedQuantity));
                foreach (var line in freshLines)
                {
                    var recvQty = inputMap.GetValueOrDefault(line.Id);
                    if (recvQty < 0 || recvQty > line.RequestedQuantity)
                        return PartnerFinanceResult.Fail(
                            $"Dòng #{line.Id}: số lượng nhận {recvQty} vượt yêu cầu {line.RequestedQuantity}.");
                    // Phần vượt cam kết (nếu return khác chen vào) → chặn nhận.
                    var detailCommitted = committed.GetValueOrDefault(line.OrderDetailId);
                    if (detailCommitted + recvQty > orderedQty.GetValueOrDefault(line.OrderDetailId))
                        return PartnerFinanceResult.Fail(
                            $"Dòng #{line.Id}: số lượng nhận vượt giới hạn còn lại của đơn.");
                    line.ReceivedQuantity = recvQty;
                }

                ret.Status = PartnerReturnStatuses.Received;
                ret.ReceivedBy = actorId;
                ret.ReceivedAt = DateTime.Now;
                ret.UpdatedTime = DateTime.Now;
                _context.PartnerAuditLogs.Add(Audit(ret.PartnerId, actorId,
                    "Partner.Return.Receive", "PartnerReturn", ret.Id, null,
                    JsonSerializer.Serialize(new { ret.ReturnCode, received = inputMap })));
                _email?.Enqueue(PartnerEmailEventTypes.ReturnReceived, "PartnerReturn", ret.Id,
                    ret.PartnerId, new PartnerEmailPayload(
                        ret.ReturnCode, null, DateTime.Now,
                        "Đã tiếp nhận", null, $"/PartnerReturn/ReturnDetail/{ret.Id}"));
                CompleteRequest(req, ret.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã ghi nhận hàng cho {ret.ReturnCode}.", ret.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult AcceptReturn(int returnId, List<PartnerReturnAcceptedLine> accepted,
            int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"racpt-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerReturnAccept", returnId,
                string.Join(",", (accepted ?? new()).OrderBy(r => r.LineId)
                    .Select(r => $"{r.LineId}:{r.AcceptedQuantity}")));
            var retPartner = _context.PartnerReturns.AsNoTracking()
                .Where(r => r.Id == returnId && !r.IsDeleted)
                .Select(r => (int?)r.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerReturnAccept", fingerprint, retPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerReturnAccept", fingerprint, retPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerReturnAccept", fingerprint, retPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }
                if (retPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu trả hàng.");

                LockPartner(retPartner.Value);
                var ret = LockReturn(returnId);
                if (ret == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu trả hàng.");
                if (ret.Status != PartnerReturnStatuses.Received)
                    return PartnerFinanceResult.Fail("Chỉ kiểm hàng cho yêu cầu đã ghi nhận hàng.");

                var inputMap = (accepted ?? new()).GroupBy(r => r.LineId)
                    .ToDictionary(g => g.Key, g => g.Sum(r => r.AcceptedQuantity));
                var freshLines = _context.PartnerReturnLines.Where(l => l.PartnerReturnId == ret.Id).ToList();
                var qtyMap = new Dictionary<int, int>();
                foreach (var line in freshLines)
                {
                    var recvQty = line.ReceivedQuantity ?? 0;
                    var accQty = inputMap.GetValueOrDefault(line.Id);
                    if (accQty < 0 || accQty > recvQty)
                        return PartnerFinanceResult.Fail(
                            $"Dòng #{line.Id}: số lượng chấp nhận {accQty} vượt số lượng nhận {recvQty}.");
                    line.AcceptedQuantity = accQty;
                    line.RejectedQuantity = recvQty - accQty;
                    line.CreditAmount = accQty * line.UnitPrice;
                    if (accQty > 0) qtyMap[line.OrderDetailId] = accQty;
                }
                if (qtyMap.Count == 0)
                    return PartnerFinanceResult.Fail("Không có số lượng nào được chấp nhận nhập kho.");

                // Nhập kho phần Accepted — cùng transaction, idempotent theo
                // tham chiếu ORDER-{orderId}-RETURN-L{detailId}-I{returnId}.
                var (ok, message) = _inventory.ReturnInventoryPartial(
                    ret.OrderId, ret.Id, actorId, qtyMap, $"Nhập kho hàng trả {ret.ReturnCode}");
                if (!ok) return PartnerFinanceResult.Fail($"Nhập kho thất bại: {message}");

                ret.Status = PartnerReturnStatuses.Accepted;
                ret.UpdatedTime = DateTime.Now;
                _context.PartnerAuditLogs.Add(Audit(ret.PartnerId, actorId,
                    "Partner.Return.Accept", "PartnerReturn", ret.Id, null,
                    JsonSerializer.Serialize(new
                    {
                        ret.ReturnCode,
                        total = GetAcceptedCreditTotal(ret.Id),
                        qtyMap
                    })));
                CompleteRequest(req, ret.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã chấp nhận và nhập kho {ret.ReturnCode}.", ret.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult DecideFinance(int returnId, int decision, string? note,
            int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (decision is not (PartnerReturnFinanceDecisions.OffsetDebt
                or PartnerReturnFinanceDecisions.ReturnCredit
                or PartnerReturnFinanceDecisions.Refund))
                return PartnerFinanceResult.Fail("Phương án tài chính không hợp lệ.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"rfin-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerReturnFinance", returnId, decision, note);
            var retPartner = _context.PartnerReturns.AsNoTracking()
                .Where(r => r.Id == returnId && !r.IsDeleted)
                .Select(r => (int?)r.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerReturnFinance", fingerprint, retPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerReturnFinance", fingerprint, retPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerReturnFinance", fingerprint, retPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }
                if (retPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu trả hàng.");

                LockPartner(retPartner.Value);
                var ret = LockReturn(returnId);
                if (ret == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu trả hàng.");
                if (ret.Status != PartnerReturnStatuses.Accepted)
                    return PartnerFinanceResult.Fail("Chỉ chốt tài chính cho yêu cầu đã kiểm hàng.");
                if (ret.FinanceDecision != PartnerReturnFinanceDecisions.None)
                    return PartnerFinanceResult.Fail("Yêu cầu này đã chốt phương án tài chính.");

                var total = GetAcceptedCreditTotal(ret.Id);
                if (total <= 0) return PartnerFinanceResult.Fail("Không có giá trị hàng được chấp nhận.");
                var noteText = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

                switch (decision)
                {
                    case PartnerReturnFinanceDecisions.OffsetDebt:
                    {
                        var outstanding = _context.PartnerDebtEntries.AsNoTracking()
                            .Where(e => e.PartnerId == ret.PartnerId)
                            .Sum(e => (decimal?)e.Amount) ?? 0m;
                        if (outstanding < total)
                            return PartnerFinanceResult.Fail(
                                $"Công nợ còn lại ({outstanding.ToString("N0", VndCulture)}đ) nhỏ hơn giá trị hàng trả ({total.ToString("N0", VndCulture)}đ) — chọn ReturnCredit.");
                        _context.PartnerDebtEntries.Add(new PartnerDebtEntry
                        {
                            PartnerId = ret.PartnerId,
                            EntryType = PartnerDebtEntryTypes.Adjustment,
                            Amount = -total, // giảm nợ
                            ReferenceType = "Return",
                            ReferenceId = ret.Id,
                            Reason = $"Bù trừ hàng trả {ret.ReturnCode}" +
                                (noteText == null ? "" : $": {noteText}"),
                            ActorId = actorId,
                            CreatedTime = DateTime.Now
                        });
                        break;
                    }
                    case PartnerReturnFinanceDecisions.ReturnCredit:
                    {
                        var lot = new PartnerAdvanceLot
                        {
                            PartnerId = ret.PartnerId,
                            SourceType = PartnerCreditSources.ReturnCredit,
                            SourceId = ret.Id,
                            OriginalAmount = total,
                            CreatedBy = actorId,
                            CreatedTime = DateTime.Now
                        };
                        _context.PartnerAdvanceLots.Add(lot);
                        _context.SaveChanges();
                        _context.PartnerAdvanceTransactions.Add(new PartnerAdvanceTransaction
                        {
                            LotId = lot.Id,
                            PartnerId = ret.PartnerId,
                            TxnType = PartnerAdvanceTxnTypes.Credit,
                            SourceType = PartnerCreditSources.ReturnCredit,
                            Amount = total,
                            Reason = $"ReturnCredit {ret.ReturnCode}" +
                                (noteText == null ? "" : $": {noteText}"),
                            ActorId = actorId,
                            CreatedTime = DateTime.Now
                        });
                        break;
                    }
                    case PartnerReturnFinanceDecisions.Refund:
                    {
                        // Phase 5: chỉ tạo yêu cầu Pending — Phase 6 mới thực thi chuyển tiền.
                        _context.PartnerRefundRequests.Add(new PartnerRefundRequest
                        {
                            PartnerReturnId = ret.Id,
                            PartnerId = ret.PartnerId,
                            Amount = total,
                            Status = PartnerRefundStatuses.Pending,
                            Reason = noteText,
                            CreatedBy = actorId,
                            CreatedTime = DateTime.Now
                        });
                        break;
                    }
                }

                ret.FinanceDecision = decision;
                ret.FinanceDecidedBy = actorId;
                ret.FinanceDecidedAt = DateTime.Now;
                ret.FinanceNote = noteText;
                ret.Status = PartnerReturnStatuses.FinancialResolved;
                ret.UpdatedTime = DateTime.Now;

                _context.PartnerAuditLogs.Add(Audit(ret.PartnerId, actorId,
                    "Partner.Return.Finance", "PartnerReturn", ret.Id, null,
                    JsonSerializer.Serialize(new { ret.ReturnCode, decision, total }), noteText));
                CompleteRequest(req, ret.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã chốt tài chính {ret.ReturnCode} ({total.ToString("N0", VndCulture)}đ).", ret.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        // ================= PRIVATE =================

        /// <summary>
        /// Số lượng đã cam kết theo OrderDetail từ các return còn hiệu lực:
        /// Draft/Rejected → 0 (không giữ chỗ);
        /// Submitted/Approved → Requested (cam kết đang chờ nhận);
        /// Received/Accepted/FinancialResolved → Received (số lượng đã thực nhận,
        /// gồm cả phần RejectedQuantity — hàng đã tiếp nhận không trả lại lần nữa).
        /// excludeReturnId: bỏ qua return hiện tại khi revalidate sau lock.
        /// </summary>
        private Dictionary<int, int> CommittedQuantities(List<int> detailIds, int? excludeReturnId = null)
        {
            var result = new Dictionary<int, int>();
            if (detailIds.Count == 0) return result;
            var rows = _context.PartnerReturnLines.AsNoTracking()
                .Where(l => detailIds.Contains(l.OrderDetailId))
                .Join(_context.PartnerReturns.AsNoTracking(),
                    l => l.PartnerReturnId, r => r.Id, (l, r) => new { l, r })
                .Where(x => !x.r.IsDeleted && x.r.Status != PartnerReturnStatuses.Rejected
                    && (!excludeReturnId.HasValue || x.r.Id != excludeReturnId.Value))
                .Select(x => new
                {
                    x.l.OrderDetailId,
                    x.r.Status,
                    x.l.RequestedQuantity,
                    x.l.ReceivedQuantity,
                    x.l.AcceptedQuantity
                })
                .ToList();
            foreach (var g in rows.GroupBy(x => x.OrderDetailId))
            {
                result[g.Key] = g.Sum(x => x.Status switch
                {
                    PartnerReturnStatuses.Submitted or PartnerReturnStatuses.Approved
                        => x.RequestedQuantity,
                    // Đã tiếp nhận: tính theo số lượng THỰC NHẬN — phần RejectedQuantity
                    // đã nhận vẫn chiếm chỗ, không được trả lại lần nữa.
                    PartnerReturnStatuses.Received or PartnerReturnStatuses.Accepted
                        or PartnerReturnStatuses.FinancialResolved
                        => x.ReceivedQuantity ?? 0,
                    _ => 0 // Draft, Rejected
                });
            }
            return result;
        }

        private static bool IsPartnerOrder(Order order) =>
            order.PartnerId is > 0 && order.PaymentMethod == OrderPaymentMethods.Partner;

        /// <summary>Chuyển trạng thái đơn giản Draft/Submitted → target (Submit/Reject).</summary>
        private PartnerFinanceResult TransitionReturn(int returnId, int actorId, string? requestKey,
            string requestType, int[] fromStatuses, int targetStatus, string auditAction, string auditDetail,
            bool revalidateCommitted = false)
        {
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"{requestType[..4].ToLower()}-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint(requestType, returnId, auditDetail);
            var retPartner = _context.PartnerReturns.AsNoTracking()
                .Where(r => r.Id == returnId && !r.IsDeleted)
                .Select(r => (int?)r.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, requestType, fingerprint, retPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, requestType, fingerprint, retPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, requestType, fingerprint, retPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }
                if (retPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu trả hàng.");

                LockPartner(retPartner.Value);
                var ret = LockReturn(returnId);
                if (ret == null) return PartnerFinanceResult.Fail("Không tìm thấy yêu cầu trả hàng.");
                if (!fromStatuses.Contains(ret.Status))
                    return PartnerFinanceResult.Fail("Yêu cầu trả hàng không ở trạng thái cho phép thao tác này.");

                // Submit: Draft chưa giữ commitment → phải chiếm chỗ ngay tại đây,
                // revalidate sau lock để hai submit đồng thời không vượt số lượng.
                if (revalidateCommitted)
                {
                    var submitLines = _context.PartnerReturnLines
                        .Where(l => l.PartnerReturnId == ret.Id).ToList();
                    var submitDetailIds = submitLines.Select(l => l.OrderDetailId).Distinct().ToList();
                    LockOrderAndDetails(ret.OrderId, submitDetailIds);
                    var committed = CommittedQuantities(submitDetailIds, excludeReturnId: ret.Id);
                    var orderedQty = _context.OrderDetails.AsNoTracking()
                        .Where(d => submitDetailIds.Contains(d.Id))
                        .ToDictionary(d => d.Id, d => d.Quantity);
                    foreach (var line in submitLines)
                    {
                        var used = committed.GetValueOrDefault(line.OrderDetailId);
                        if (used + line.RequestedQuantity > orderedQty.GetValueOrDefault(line.OrderDetailId))
                            return PartnerFinanceResult.Fail(
                                $"Sản phẩm dòng #{line.Id}: số lượng trả vượt giới hạn còn lại của đơn.");
                    }
                }

                ret.Status = targetStatus;
                ret.UpdatedTime = DateTime.Now;
                _context.PartnerAuditLogs.Add(Audit(ret.PartnerId, actorId,
                    auditAction, "PartnerReturn", ret.Id, null,
                    JsonSerializer.Serialize(new { ret.ReturnCode, from = fromStatuses, to = targetStatus }), auditDetail));
                if (targetStatus == PartnerReturnStatuses.Rejected)
                    _email?.Enqueue(PartnerEmailEventTypes.ReturnRejected, "PartnerReturn", ret.Id,
                        ret.PartnerId, new PartnerEmailPayload(
                            ret.ReturnCode, null, DateTime.Now,
                            "Đã từ chối", auditDetail, $"/PartnerReturn/ReturnDetail/{ret.Id}"));
                CompleteRequest(req, ret.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã cập nhật {ret.ReturnCode}.", ret.Id);
            }
            catch
            {
                tx.Rollback();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        // ---------- Khóa dòng ----------

        private Partner? LockPartner(int partnerId) =>
            _context.Partners
                .FromSqlRaw("SELECT * FROM Partners WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", partnerId)
                .AsNoTracking().FirstOrDefault();

        private Order? LockOrder(int orderId) =>
            _context.Orders
                .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", orderId)
                .AsNoTracking().FirstOrDefault();

        private List<OrderDetail> LockOrderDetails(List<int> detailIds)
        {
            var result = new List<OrderDetail>();
            foreach (var id in detailIds.OrderBy(x => x))
            {
                var d = _context.OrderDetails
                    .FromSqlRaw("SELECT * FROM OrderDetails WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", id)
                    .AsNoTracking().FirstOrDefault();
                if (d != null) result.Add(d);
            }
            return result;
        }

        private void LockOrderAndDetails(int orderId, List<int> detailIds)
        {
            LockOrder(orderId);
            LockOrderDetails(detailIds);
        }

        private PartnerReturn? LockReturn(int returnId) =>
            _context.PartnerReturns
                .FromSqlRaw("SELECT * FROM PartnerReturns WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", returnId)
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
