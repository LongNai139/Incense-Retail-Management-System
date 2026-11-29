using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>
    /// Đối soát sao kê ngân hàng Partner — Phase 7.
    /// Import không tự xác nhận; mọi ghép/xác nhận qua PartnerPaymentService hiện có.
    /// </summary>
    public interface IPartnerBankReconciliationService
    {
        /// <summary>Parse file CSV sao kê — không ghi DB (dùng cho preview).</summary>
        PartnerBankParseResult ParseStatement(string csvContent);

        /// <summary>Parse + import một lần (có idempotency theo requestKey).</summary>
        PartnerBankImportResult ImportStatement(string csvContent, string accountIdentifier,
            string fileName, int actorId, string? requestKey);

        /// <summary>Import từ danh sách dòng đã parse (bước confirm sau preview).</summary>
        PartnerBankImportResult ImportRows(List<PartnerBankStatementRow> rows,
            string accountIdentifier, string fileName, int actorId, string? requestKey);

        List<PartnerBankTransactionItem> ListTransactions(int? status = null,
            DateTime? from = null, DateTime? to = null, string? account = null,
            int? partnerId = null);

        PartnerBankTransactionDetail? GetTransactionDetail(int id);

        /// <summary>Tìm ứng viên Partner/phiếu thu cho ghép thủ công.</summary>
        List<PartnerBankCandidate> SearchCandidates(int transactionId, string? term);

        /// <summary>Lịch sử audit của một giao dịch ngân hàng.</summary>
        List<PartnerAuditLog> GetTransactionAudit(int transactionId);

        /// <summary>Ghép giao dịch với PartnerPayment Pending có sẵn.</summary>
        PartnerFinanceResult LinkToPayment(int transactionId, int paymentId,
            int actorId, string? requestKey);

        /// <summary>Tạo PartnerPayment Pending từ giao dịch rồi ghép (2 bước, an toàn).</summary>
        PartnerFinanceResult CreatePaymentAndLink(int transactionId, int partnerId,
            int actorId, string? requestKey);

        /// <summary>Xác nhận: gọi ConfirmReceipt hiện có rồi đánh dấu giao dịch Confirmed.</summary>
        PartnerFinanceResult ConfirmTransaction(int transactionId, int actorId, string? requestKey);

        /// <summary>Từ chối giao dịch — bắt buộc lý do; phiếu thu Pending liên kết cũng bị từ chối.</summary>
        PartnerFinanceResult RejectTransaction(int transactionId, string reason,
            int actorId, string? requestKey);
    }
}
