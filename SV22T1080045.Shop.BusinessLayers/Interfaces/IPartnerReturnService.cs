using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>
    /// Trả hàng đối tác Phase 5: yêu cầu trả → duyệt → nhận/kiểm → nhập kho
    /// phần Accepted → quyết định tài chính (OffsetDebt / ReturnCredit / Refund).
    /// ReturnCredit dùng chung bảng PartnerAdvanceLots/Transactions với
    /// SourceType=ReturnCredit — một sổ credit duy nhất, không trộn Advance.
    /// Mọi thao tác ghi đều trong transaction + idempotency + audit.
    /// </summary>
    public interface IPartnerReturnService
    {
        // ===== Truy vấn =====
        List<PartnerReturn> ListReturns(int? partnerId = null, int? status = null,
            DateTime? from = null, DateTime? to = null);
        /// <summary>Return kèm Lines → OrderDetail (tên SP, giá gốc).</summary>
        PartnerReturn? GetReturn(int id);
        /// <summary>Đơn đối tác Completed có dòng còn được trả.</summary>
        List<PartnerReturnableOrder> ListReturnableOrders(int? partnerId = null);
        /// <summary>Các dòng của đơn kèm số lượng đã cam kết / còn được trả.</summary>
        List<PartnerReturnableLine> GetOrderReturnableLines(int orderId);
        /// <summary>Tổng giá trị Accepted (CreditAmount) của return — 0 nếu chưa accept.</summary>
        decimal GetAcceptedCreditTotal(int returnId);

        // ===== Vòng đời =====
        PartnerFinanceResult CreateReturnDraft(int orderId, List<PartnerReturnLineInput> lines,
            string reason, int actorId, string? requestKey);
        PartnerFinanceResult SubmitReturn(int returnId, int actorId, string? requestKey);
        /// <summary>Duyệt yêu cầu — maker-checker: người duyệt khác người tạo.</summary>
        PartnerFinanceResult ApproveReturn(int returnId, int actorId, string? requestKey);
        /// <summary>Từ chối — cho phép từ Draft hoặc Submitted.</summary>
        PartnerFinanceResult RejectReturn(int returnId, string reason, int actorId, string? requestKey);
        /// <summary>Ghi nhận hàng thực tế nhận (Approved → Received).</summary>
        PartnerFinanceResult ReceiveReturn(int returnId, List<PartnerReturnReceivedLine> received,
            int actorId, string? requestKey);
        /// <summary>
        /// Kiểm hàng + chốt Accepted → nhập kho phần Accepted qua
        /// InventoryService.ReturnInventoryPartial trong cùng transaction (Received → Accepted).
        /// </summary>
        PartnerFinanceResult AcceptReturn(int returnId, List<PartnerReturnAcceptedLine> accepted,
            int actorId, string? requestKey);
        /// <summary>
        /// Chốt phương án tài chính cho phần Accepted (Accepted → FinancialResolved):
        /// OffsetDebt | ReturnCredit | Refund (chỉ tạo yêu cầu Pending).
        /// </summary>
        PartnerFinanceResult DecideFinance(int returnId, int decision, string? note,
            int actorId, string? requestKey);
    }
}
