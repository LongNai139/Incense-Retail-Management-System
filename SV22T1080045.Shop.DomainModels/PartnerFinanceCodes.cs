namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>Hằng số vòng đời hóa đơn đối tác.</summary>
    public static class PartnerInvoiceStatuses
    {
        public const int Draft = 1;
        public const int Confirmed = 2;
        public const int Cancelled = -1;
    }

    /// <summary>Loại bút toán sổ công nợ đối tác. Amount có dấu: + = tăng nợ, − = giảm nợ.</summary>
    public static class PartnerDebtEntryTypes
    {
        /// <summary>Phát sinh khi hóa đơn được xác nhận (công nợ tăng).</summary>
        public const int Invoice = 1;
        /// <summary>Thanh toán công nợ (công nợ giảm).</summary>
        public const int Payment = 2;
        /// <summary>Điều chỉnh thủ công có lý do (dấu tùy chọn).</summary>
        public const int Adjustment = 3;
        /// <summary>Đảo/hoàn tác một bút toán gốc (Amount = −Amount gốc).</summary>
        public const int Reversal = 4;
    }

    /// <summary>Phương thức thanh toán công nợ đối tác.</summary>
    public static class PartnerPaymentMethods
    {
        public const int BankTransfer = 1;
        public const int Cash = 2;
        public const int Other = 3;
    }

    /// <summary>Vòng đời phiếu thu đối tác (Phase 4). Dữ liệu Phase 3 = Confirmed.</summary>
    public static class PartnerReceiptStatuses
    {
        public const int Pending = 1;
        public const int Confirmed = 2;
        public const int Rejected = -1;
        public const int Voided = -2;
    }

    /// <summary>Loại giao dịch sổ ứng trước đối tác.</summary>
    public static class PartnerAdvanceTxnTypes
    {
        /// <summary>MoveToAdvance: + tiền vào lot.</summary>
        public const int Credit = 1;
        /// <summary>UseAdvance: − tiền ra thanh toán hóa đơn.</summary>
        public const int Debit = 2;
        /// <summary>Đảo một giao dịch gốc.</summary>
        public const int Reversal = 3;
    }

    /// <summary>Vòng đời yêu cầu trả hàng Partner (Phase 5).</summary>
    public static class PartnerReturnStatuses
    {
        /// <summary>Nháp — chưa gửi duyệt.</summary>
        public const int Draft = 1;
        /// <summary>Đã gửi, chờ duyệt.</summary>
        public const int Submitted = 2;
        /// <summary>Đã duyệt, chờ nhận hàng.</summary>
        public const int Approved = 3;
        /// <summary>Bị từ chối (trước hoặc sau duyệt).</summary>
        public const int Rejected = -1;
        /// <summary>Đã ghi nhận hàng thực tế nhận, chờ kiểm/chấp nhận.</summary>
        public const int Received = 4;
        /// <summary>Đã kiểm hàng, chốt số lượng Accepted, đã nhập kho phần Accepted.</summary>
        public const int Accepted = 5;
        /// <summary>Đã chốt quyết định tài chính (OffsetDebt / ReturnCredit / Refund).</summary>
        public const int FinancialResolved = 6;
    }

    /// <summary>Phương án tài chính cho hàng trả được chấp nhận (Phase 5).</summary>
    public static class PartnerReturnFinanceDecisions
    {
        public const int None = 0;
        /// <summary>Bù trừ trực tiếp vào công nợ Partner (ledger Adjustment âm).</summary>
        public const int OffsetDebt = 1;
        /// <summary>Tạo credit lot nguồn ReturnCredit, dùng trước Advance.</summary>
        public const int ReturnCredit = 2;
        /// <summary>Tạo yêu cầu hoàn tiền Pending — Phase 6 mới thực thi.</summary>
        public const int Refund = 3;
    }

    /// <summary>Nguồn của credit lot (PartnerAdvanceLots.SourceType).</summary>
    public static class PartnerCreditSources
    {
        /// <summary>Tiền ứng trước từ phiếu thu (MoveToAdvance).</summary>
        public const int Advance = 1;
        /// <summary>Tín dụng từ hàng trả Partner được chấp nhận.</summary>
        public const int ReturnCredit = 2;
    }

    /// <summary>Trạng thái yêu cầu hoàn tiền Partner (Phase 6).</summary>
    public static class PartnerRefundStatuses
    {
        /// <summary>Mới tạo từ quyết định Refund — chưa reserve tiền.</summary>
        public const int Pending = 1;
        /// <summary>Đã duyệt — số tiền đã reserve từ các phiếu thu Confirmed.</summary>
        public const int Approved = 2;
        /// <summary>Đang thực hiện chuyển tiền (đã bắt đầu quy trình ngân hàng).</summary>
        public const int Processing = 3;
        /// <summary>Đã xác nhận hoàn tiền thành công (có execution reference).</summary>
        public const int Succeeded = 4;
        /// <summary>Chuyển tiền thất bại — reservation đã giải phóng, có thể duyệt lại.</summary>
        public const int Failed = 5;
        /// <summary>Yêu cầu bị từ chối.</summary>
        public const int Rejected = -1;
        /// <summary>Yêu cầu bị hủy (từ Pending/Approved/Failed).</summary>
        public const int Cancelled = -2;
        /// <summary>Khoản hoàn đã thành công bị đảo bằng giao dịch ngân hàng ngược có reference.</summary>
        public const int Reversed = -3;
    }

    /// <summary>Loại bản ghi execution hoàn tiền Partner (PartnerRefundExecutions).</summary>
    public static class PartnerRefundExecutionTypes
    {
        /// <summary>Ghi nhận chuyển tiền thành công — kèm reference ngân hàng.</summary>
        public const int Success = 1;
        /// <summary>Ghi nhận chuyển tiền thất bại — kèm lý do.</summary>
        public const int Failure = 2;
        /// <summary>Ghi nhận đảo khoản hoàn (tiền quay lại) — kèm reference thực tế.</summary>
        public const int Reversal = 3;
    }

    /// <summary>Hướng giao dịch trên sao kê ngân hàng (Phase 7).</summary>
    public static class PartnerBankTxnDirections
    {
        /// <summary>Tiền vào — đủ điều kiện đối soát/ghi nhận phiếu thu.</summary>
        public const int Credit = 1;
        /// <summary>Tiền ra — chỉ lưu để tham khảo, không dùng tạo phiếu thu.</summary>
        public const int Debit = 2;
    }

    /// <summary>Trạng thái giao dịch ngân hàng import (Phase 7).</summary>
    public static class PartnerBankTxnStatuses
    {
        /// <summary>Mới import — tiền vào hợp lệ, chưa có gợi ý đủ tin cậy.</summary>
        public const int Imported = 1;
        /// <summary>Có gợi ý Partner/phiếu thu — chờ nhân viên xem xét, chưa ghép.</summary>
        public const int Suggested = 2;
        /// <summary>Đã ghép với PartnerPayment Pending — chờ xác nhận phiếu thu.</summary>
        public const int Matched = 3;
        /// <summary>Đã xác nhận — PartnerPayment liên kết đã Confirmed.</summary>
        public const int Confirmed = 4;
        /// <summary>Nhân viên từ chối — không phải giao dịch thu của Partner.</summary>
        public const int Rejected = -1;
        /// <summary>Giao dịch không dùng được (vd tiền ra) — lưu tham khảo.</summary>
        public const int Invalid = -2;
    }

    /// <summary>Phương thức gợi ý ghép giao dịch ngân hàng (PartnerBankMatchMethods).</summary>
    public static class PartnerBankMatchMethods
    {
        /// <summary>Khớp ReferenceNo/PaymentCode trong nội dung chuyển khoản.</summary>
        public const string Reference = "Reference";
        /// <summary>Khớp mã Partner trong nội dung + số tiền trùng phiếu thu Pending.</summary>
        public const string PartnerCode = "PartnerCode";
        /// <summary>Khớp tên Partner trong nội dung chuyển khoản.</summary>
        public const string PartnerName = "PartnerName";
        /// <summary>Khớp số tiền + thời gian với phiếu thu Pending của Partner tìm được.</summary>
        public const string AmountTime = "AmountTime";
        /// <summary>Nhân viên tự chọn — không phải gợi ý tự động.</summary>
        public const string Manual = "Manual";
    }

    // ================= EMAIL THÔNG BÁO PARTNER (Phase 8) =================

    /// <summary>Loại sự kiện nghiệp vụ phát sinh email (PartnerEmailEventTypes).</summary>
    public static class PartnerEmailEventTypes
    {
        public const string InvoiceConfirmed = "InvoiceConfirmed";
        public const string InvoiceCancelled = "InvoiceCancelled";
        public const string PaymentConfirmed = "PaymentConfirmed";
        public const string PaymentRejected = "PaymentRejected";
        public const string PaymentVoided = "PaymentVoided";
        public const string ReturnApproved = "ReturnApproved";
        public const string ReturnRejected = "ReturnRejected";
        public const string ReturnReceived = "ReturnReceived";
        public const string RefundApproved = "RefundApproved";
        public const string RefundSucceeded = "RefundSucceeded";
        public const string RefundFailed = "RefundFailed";
        public const string BankConfirmed = "BankConfirmed";
    }

    /// <summary>Trạng thái notification email (PartnerEmailStatuses).</summary>
    public static class PartnerEmailStatuses
    {
        /// <summary>Chờ worker gửi.</summary>
        public const int Pending = 1;
        /// <summary>Worker đang gửi (claim atomic).</summary>
        public const int Sending = 2;
        /// <summary>Đã gửi thành công.</summary>
        public const int Sent = 3;
        /// <summary>Lỗi tạm thời — chờ NextAttemptAt để thử lại.</summary>
        public const int RetryScheduled = 4;
        /// <summary>Thất bại vĩnh viễn / hết lượt retry / không có email hợp lệ.</summary>
        public const int Failed = -1;
        /// <summary>Admin hủy — chỉ từ Pending/RetryScheduled.</summary>
        public const int Cancelled = -2;
    }

    /// <summary>Kết quả một lần thử gửi (PartnerEmailAttemptResults).</summary>
    public static class PartnerEmailAttemptResults
    {
        public const int Success = 1;
        /// <summary>Lỗi tạm thời (timeout, SMTP 4xx) — được retry.</summary>
        public const int TemporaryFailure = 2;
        /// <summary>Lỗi vĩnh viễn (email sai, auth/config) — không retry.</summary>
        public const int PermanentFailure = 3;
        /// <summary>Worker gián đoạn giữa chừng — không rõ SMTP đã nhận chưa.</summary>
        public const int Interrupted = 4;
    }
}
