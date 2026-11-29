using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>
    /// Tài chính đối tác Phase 3: hóa đơn (Draft→Confirmed), sổ công nợ
    /// append-only, thanh toán, điều chỉnh và đảo bút toán.
    /// Mọi thao tác ghi đều trong transaction + idempotency + audit.
    /// </summary>
    public interface IPartnerFinanceService
    {
        // ===== Hóa đơn =====
        List<PartnerInvoice> ListInvoices(int? partnerId = null, int? status = null,
            DateTime? from = null, DateTime? to = null);
        PartnerInvoice? GetInvoice(int id);
        /// <summary>Đơn đối tác Completed chưa có hóa đơn còn hiệu lực.</summary>
        List<PartnerInvoiceableOrder> ListInvoiceableOrders(int? partnerId = null);
        PartnerFinanceResult CreateInvoice(int orderId, string? note, int actorId, string? idempotencyKey);
        PartnerFinanceResult ConfirmInvoice(int invoiceId, int actorId);
        PartnerFinanceResult CancelInvoice(int invoiceId, int actorId, string? reason);

        // ===== Công nợ =====
        List<PartnerDebtSummary> GetDebtSummary();
        /// <summary>Số dư hiện tại của một đối tác (SUM bút toán có dấu).</summary>
        decimal GetOutstanding(int partnerId);
        List<PartnerDebtEntry> ListDebtEntries(int partnerId, int? entryType = null,
            DateTime? from = null, DateTime? to = null, int take = 500);
        List<PartnerPayment> ListPayments(int? partnerId = null, DateTime? from = null, DateTime? to = null);
        PartnerFinanceResult RecordPayment(int partnerId, decimal amount, int paymentMethod,
            DateTime? paidAt, string? note, int actorId, string? idempotencyKey);
        PartnerFinanceResult CreateAdjustment(int partnerId, decimal amount, string reason,
            int actorId, string? idempotencyKey);
        /// <summary>Đảo một bút toán Payment/Adjustment — tạo bút toán Reversal liên kết gốc.</summary>
        PartnerFinanceResult ReverseEntry(long entryId, string reason, int actorId, string? idempotencyKey);

        // ===== Phiếu thu (Phase 4) =====
        List<PartnerPayment> ListReceipts(int? partnerId = null, int? status = null,
            DateTime? from = null, DateTime? to = null);
        /// <summary>Phiếu thu kèm allocations + lots ứng trước nguồn từ phiếu này.</summary>
        PartnerPayment? GetReceipt(int id);
        /// <summary>Hóa đơn Confirmed của partner còn số dư phải thu &gt; 0.</summary>
        List<PartnerAllocatableInvoice> ListAllocatableInvoices(int partnerId);
        /// <summary>Số tiền chưa phân bổ của phiếu thu (truy xuất, không cache).</summary>
        decimal GetReceiptUnallocated(int paymentId);
        /// <summary>Số dư còn phải thu của hóa đơn = Total − allocations − advance debits.</summary>
        decimal GetInvoiceOutstanding(int invoiceId);
        /// <summary>
        /// Tổng payment legacy Phase 3 (ReferenceType="Payment") đã giảm công nợ
        /// partner nhưng CHƯA attribution vào hóa đơn cụ thể. Không suy đoán
        /// phân bổ — chỉ để hiển thị minh bạch.
        /// </summary>
        decimal GetPartnerUnattributedLegacyAmount(int partnerId);
        PartnerFinanceResult CreateReceipt(int partnerId, decimal amount, int paymentMethod,
            DateTime? paidAt, string? referenceNo, string? note, int actorId, string? requestKey);
        /// <param name="notifyPartner">false khi caller đã tự gửi email sự kiện (vd đối soát NH) — tránh email kép.</param>
        PartnerFinanceResult ConfirmReceipt(int paymentId, int actorId, string? requestKey,
            bool notifyPartner = true);
        PartnerFinanceResult RejectReceipt(int paymentId, string reason, int actorId, string? requestKey);
        PartnerFinanceResult VoidReceipt(int paymentId, string reason, int actorId, string? requestKey);
        /// <summary>
        /// Phân bổ phiếu thu vào hóa đơn. autoAllocate=true → tự phân bổ
        /// quá hạn trước rồi FIFO theo ngày hóa đơn; false → dùng lines thủ công.
        /// </summary>
        PartnerFinanceResult AllocateReceipt(int paymentId, List<PartnerAllocationLine>? lines,
            bool autoAllocate, int actorId, string? requestKey);

        // ===== Ứng trước (Phase 4) =====
        /// <summary>Số dư ứng trước khả dụng / đã dùng của một partner (null = tất cả).</summary>
        List<PartnerAdvanceSummary> GetAdvanceSummary(int? partnerId = null);
        List<PartnerAdvanceLot> ListAdvanceLots(int partnerId);
        List<PartnerAdvanceTransaction> ListAdvanceTransactions(int partnerId,
            DateTime? from = null, DateTime? to = null, int take = 500);
        PartnerFinanceResult MoveToAdvance(int paymentId, decimal amount, int actorId, string? requestKey);
        /// <summary>Dùng ứng trước trả hóa đơn; lotId null → FIFO các lot cũ nhất (chỉ nguồn Advance).</summary>
        PartnerFinanceResult UseAdvance(int partnerId, int invoiceId, decimal amount,
            int? lotId, int actorId, string? requestKey);
        PartnerFinanceResult ReverseAllocation(int allocationId, string reason, int actorId, string? requestKey);
        /// <summary>Đảo một debit credit (Advance hoặc ReturnCredit) — hoàn lot + phục hồi nợ.</summary>
        PartnerFinanceResult ReverseAdvanceUsage(int txnId, string reason, int actorId, string? requestKey);
        /// <summary>Đảo credit của lot Advance — chỉ khi lot chưa sử dụng đồng nào.</summary>
        PartnerFinanceResult ReverseAdvanceCredit(int lotId, string reason, int actorId, string? requestKey);

        // ===== Credit / ReturnCredit (Phase 5) =====
        /// <summary>Tổng hợp ReturnCredit — tách biệt khỏi Advance.</summary>
        List<PartnerAdvanceSummary> GetReturnCreditSummary(int? partnerId = null);
        /// <summary>Lot ReturnCredit của partner (provenance qua SourceId = PartnerReturnId).</summary>
        List<PartnerAdvanceLot> ListCreditLots(int partnerId);
        /// <summary>Giao dịch của các lot ReturnCredit.</summary>
        List<PartnerAdvanceTransaction> ListCreditTransactions(int partnerId,
            DateTime? from = null, DateTime? to = null, int take = 500);
        /// <summary>
        /// Dùng credit trả hóa đơn: ReturnCredit trước rồi Advance, FIFO trong từng
        /// nguồn. lotId chỉ định → chỉ lot đó. Mỗi debit ghi txn + ledger riêng.
        /// </summary>
        PartnerFinanceResult UsePartnerCredit(int partnerId, int invoiceId, decimal amount,
            int? lotId, int actorId, string? requestKey);
        /// <summary>Đảo credit của lot ReturnCredit — chỉ khi lot chưa sử dụng đồng nào.</summary>
        PartnerFinanceResult ReverseReturnCredit(int lotId, string reason, int actorId, string? requestKey);
    }
}
