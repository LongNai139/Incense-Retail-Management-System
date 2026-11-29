using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>
    /// Hoàn tiền Partner Phase 6: duyệt → reserve nguồn tiền thực nhận
    /// (phiếu thu Confirmed chưa dùng) → ghi nhận execution → đảo khi cần.
    /// Refund chỉ lấy từ PartnerPayments đã Confirmed trừ phần đã phân bổ,
    /// ứng trước, legacy applied và refund trước đó — không lấy từ
    /// ReturnCredit/Advance/công nợ/pending.
    /// Mọi mutation trong transaction + idempotency (FinancialRequests) + audit.
    /// </summary>
    public interface IPartnerRefundService
    {
        // ===== Truy vấn =====
        List<PartnerRefundRequest> ListRefunds(int? partnerId = null, int? status = null);
        /// <summary>Chi tiết request kèm nguồn reserve, executions và số dư hoàn được của partner.</summary>
        PartnerRefundDetail? GetRefundDetail(int id);
        /// <summary>Các phiếu thu Confirmed của partner kèm phần tiền còn có thể hoàn.</summary>
        List<PartnerRefundablePayment> ListRefundablePayments(int partnerId);
        /// <summary>Tổng tiền còn có thể hoàn của partner (server tính, không tin client).</summary>
        decimal GetRefundableBalance(int partnerId);

        // ===== Vòng đời =====
        /// <summary>
        /// Duyệt (hoặc duyệt lại sau Failed) → reserve nguồn tiền FIFO theo phiếu thu.
        /// Maker-checker: người duyệt khác người tạo. Chặn khi nguồn không đủ.
        /// </summary>
        PartnerFinanceResult ApproveRefund(int refundId, int actorId, string? requestKey);
        /// <summary>Từ chối yêu cầu (Pending/Approved/Failed → Rejected), bắt buộc lý do.</summary>
        PartnerFinanceResult RejectRefund(int refundId, string reason, int actorId, string? requestKey);
        /// <summary>Hủy yêu cầu (Pending/Approved/Failed → Cancelled), bắt buộc lý do.</summary>
        PartnerFinanceResult CancelRefund(int refundId, string reason, int actorId, string? requestKey);
        /// <summary>Đánh dấu đang chuyển tiền (Approved → Processing).</summary>
        PartnerFinanceResult StartProcessing(int refundId, int actorId, string? requestKey);
        /// <summary>
        /// Ghi nhận kết quả chuyển tiền thực tế:
        /// success=true → Succeeded (bắt buộc ReferenceNo); success=false → Failed (giải phóng reserve).
        /// </summary>
        PartnerFinanceResult RecordRefundResult(int refundId, bool success,
            string? referenceNo, string? note, int actorId, string? requestKey);
        /// <summary>
        /// Đảo khoản hoàn đã Succeeded → Reversed. Bắt buộc reference giao dịch
        /// ngân hàng ngược thực tế + lý do. Không đảo bằng cách chỉ đổi status.
        /// </summary>
        PartnerFinanceResult ReverseRefund(int refundId, string referenceNo, string reason,
            int actorId, string? requestKey);
    }
}
