using SV22T1080045.Shop.Abstractions.Contracts.Partners;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>
    /// Báo cáo tài chính đối tác Phase 9 — read-only.
    /// Không ghi dữ liệu, không sửa ledger; mọi số liệu suy ra từ nguồn có thẩm quyền:
    /// Orders.InvoicedAt (doanh thu), PartnerDebtEntries (công nợ),
    /// PartnerPayments/Allocations/AdvanceLots/AdvanceTransactions (tiền),
    /// PartnerRefundRequests/Sources/Executions (hoàn tiền),
    /// PartnerBankTransactions (đối soát NH).
    /// </summary>
    public interface IPartnerReportService
    {
        /// <summary>Doanh thu đối tác theo InvoicedAt — cùng rule RevenueReportDAL,
        /// chỉ lấy đơn có PartnerId. groupBy: day | month | year (điền kỳ 0).</summary>
        PartnerRevenueReport GetRevenue(DateTime? from, DateTime? toExclusive,
            int? partnerId, string groupBy);

        /// <summary>Công nợ: dư nợ sổ cái, còn phải thu hóa đơn, legacy chưa gán, điều chỉnh.</summary>
        PartnerDebtReport GetDebt(int? partnerId, DateTime? invoiceFrom, DateTime? invoiceToExclusive);

        /// <summary>Phiếu thu theo trạng thái + phân bổ/ứng trước/ReturnCredit/refund.</summary>
        PartnerReceiptReport GetReceipts(int? partnerId, DateTime? from, DateTime? toExclusive);

        /// <summary>Tổng hợp giao dịch ngân hàng import theo trạng thái + liên kết phiếu thu.</summary>
        PartnerBankReport GetBank(DateTime? from, DateTime? toExclusive,
            string? account, int? partnerId);

        /// <summary>Đối chiếu read-only — phát hiện bản ghi bất thường, không tự sửa.</summary>
        PartnerReconciliationReport GetReconciliation();
    }
}
