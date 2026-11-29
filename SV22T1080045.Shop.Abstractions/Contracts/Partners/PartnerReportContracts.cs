namespace SV22T1080045.Shop.Abstractions.Contracts.Partners
{
    // ================= BÁO CÁO A — DOANH THU ĐỐI TÁC =================

    /// <summary>Điểm tổng hợp doanh thu theo kỳ (ngày/tháng/năm — ngày không bán vẫn có điểm 0).</summary>
    public class PartnerRevenueBucket
    {
        public DateTime PeriodStart { get; set; }
        public string Label { get; set; } = "";
        public decimal Revenue { get; set; }
        public int OrderCount { get; set; }
    }

    /// <summary>Tổng hợp doanh thu theo một đối tác trong kỳ.</summary>
    public class PartnerRevenuePartnerRow
    {
        public int PartnerId { get; set; }
        public string PartnerCode { get; set; } = "";
        public string PartnerName { get; set; } = "";
        public int OrderCount { get; set; }
        public decimal Revenue { get; set; }
    }

    /// <summary>Đơn hàng đối tác trong kỳ (doanh thu ghi nhận theo InvoicedAt).</summary>
    public class PartnerRevenueOrderRow
    {
        public int OrderId { get; set; }
        public DateTime OrderDate { get; set; }
        public DateTime? InvoicedAt { get; set; }
        public int? PartnerId { get; set; }
        public string PartnerCode { get; set; } = "";
        public string PartnerName { get; set; } = "";
        public decimal TotalAmount { get; set; }
    }

    public class PartnerRevenueReport
    {
        public DateTime From { get; set; }
        /// <summary>Mốc loại trừ (exclusive) — giống convention RevenueReportService.</summary>
        public DateTime ToExclusive { get; set; }
        /// <summary>day | month | year</summary>
        public string GroupBy { get; set; } = "day";
        public int? PartnerId { get; set; }
        public decimal TotalRevenue { get; set; }
        public int TotalOrderCount { get; set; }
        public List<PartnerRevenueBucket> Buckets { get; set; } = new();
        public List<PartnerRevenuePartnerRow> ByPartner { get; set; } = new();
        public List<PartnerRevenueOrderRow> Orders { get; set; } = new();
    }

    // ================= BÁO CÁO B — CÔNG NỢ & HÓA ĐƠN =================

    public class PartnerDebtReportRow
    {
        public int PartnerId { get; set; }
        public string PartnerCode { get; set; } = "";
        public string PartnerName { get; set; } = "";
        /// <summary>Dư nợ theo sổ cái PartnerDebtEntries (đã gồm reversal).</summary>
        public decimal LedgerOutstanding { get; set; }
        /// <summary>Tổng còn phải thu của hóa đơn Confirmed (TotalAmount − phân bổ − advance/credit).</summary>
        public decimal InvoiceOutstanding { get; set; }
        /// <summary>Payment legacy Phase 3 chưa gán hóa đơn (ReferenceType="Payment").</summary>
        public decimal UnattributedLegacy { get; set; }
        /// <summary>Điều chỉnh thủ công ròng (Adjustment + reversal của chúng).</summary>
        public decimal AdjustmentsNet { get; set; }
        public int ConfirmedInvoiceCount { get; set; }
        public int DraftInvoiceCount { get; set; }
        /// <summary>Chênh lệch ledger vs (invoice − legacy + adjustment) — 0 là khớp.
        /// Chỉ tính khi không lọc ngày hóa đơn (ledger/legacy không theo kỳ hóa đơn).</summary>
        public decimal? ReconciliationDiff { get; set; }
    }

    public class PartnerDebtReport
    {
        public int? PartnerId { get; set; }
        public DateTime? InvoiceFrom { get; set; }
        public DateTime? InvoiceToExclusive { get; set; }
        public List<PartnerDebtReportRow> Rows { get; set; } = new();
        public decimal TotalLedgerOutstanding { get; set; }
        public decimal TotalInvoiceOutstanding { get; set; }
        public decimal TotalUnattributedLegacy { get; set; }
    }

    // ================= BÁO CÁO C — PHIẾU THU & SỐ DƯ =================

    public class PartnerReceiptReportRow
    {
        public int PartnerId { get; set; }
        public string PartnerCode { get; set; } = "";
        public string PartnerName { get; set; } = "";
        public int ConfirmedCount { get; set; }
        public decimal ConfirmedAmount { get; set; }
        public int PendingCount { get; set; }
        public decimal PendingAmount { get; set; }
        public int RejectedCount { get; set; }
        public decimal RejectedAmount { get; set; }
        public int VoidedCount { get; set; }
        public decimal VoidedAmount { get; set; }
        /// <summary>Phần phiếu thu Confirmed đã phân bổ vào hóa đơn (allocations còn hiệu lực).</summary>
        public decimal AllocatedAmount { get; set; }
        /// <summary>Phần đã chuyển sang lot ứng trước (Advance).</summary>
        public decimal MovedToAdvanceAmount { get; set; }
        /// <summary>Phần đang reserve/đã hoàn cho refund (Approved/Processing/Succeeded).</summary>
        public decimal RefundReservedAmount { get; set; }
        /// <summary>Legacy payment đã ghi nợ trực tiếp (Phase 3, ReferenceType="Payment").</summary>
        public decimal LegacyAppliedAmount { get; set; }
        /// <summary>Unallocated = ConfirmedAmount − các khoản trên (theo đúng GetReceiptUnallocated).</summary>
        public decimal UnallocatedAmount { get; set; }
        /// <summary>Số dư ứng trước khả dụng (SourceType=Advance, net transactions).</summary>
        public decimal AdvanceAvailable { get; set; }
        /// <summary>Số dư ReturnCredit khả dụng — KHÔNG phải tiền mặt.</summary>
        public decimal ReturnCreditAvailable { get; set; }
        /// <summary>Tổng refund đã hoàn thành (execution Success của request Succeeded).</summary>
        public decimal RefundCompletedAmount { get; set; }
        public int RefundCompletedCount { get; set; }
        /// <summary>Refund đang reserve chờ/đang thực hiện (Approved + Processing).</summary>
        public decimal RefundReservedRequestAmount { get; set; }
        public int RefundReservedRequestCount { get; set; }
    }

    public class PartnerReceiptReport
    {
        public int? PartnerId { get; set; }
        public DateTime? From { get; set; }
        public DateTime? ToExclusive { get; set; }
        public List<PartnerReceiptReportRow> Rows { get; set; } = new();
    }

    // ================= BÁO CÁO D — ĐỐI SOÁT NGÂN HÀNG =================

    public class PartnerBankStatusBucket
    {
        public int Status { get; set; }
        public string StatusLabel { get; set; } = "";
        public int Count { get; set; }
        public decimal Amount { get; set; }
    }

    public class PartnerBankLinkedPaymentRow
    {
        public int TransactionId { get; set; }
        public string? BankReference { get; set; }
        public DateTime TransactionDate { get; set; }
        public decimal Amount { get; set; }
        public int? PartnerId { get; set; }
        public string? PartnerCode { get; set; }
        public int? PaymentId { get; set; }
        public string? PaymentCode { get; set; }
        public int? PaymentStatus { get; set; }
    }

    public class PartnerBankReport
    {
        public DateTime? From { get; set; }
        public DateTime? ToExclusive { get; set; }
        public string? Account { get; set; }
        public int? PartnerId { get; set; }
        public List<PartnerBankStatusBucket> Buckets { get; set; } = new();
        /// <summary>Danh sách tài khoản ngân hàng đã import — phục vụ filter.</summary>
        public List<string> Accounts { get; set; } = new();
        public int TotalCount { get; set; }
        public decimal TotalAmount { get; set; }
        /// <summary>Giao dịch Confirmed có liên kết phiếu thu — provenance, không tính tiền lần hai.</summary>
        public List<PartnerBankLinkedPaymentRow> LinkedPayments { get; set; } = new();
    }

    // ================= BÁO CÁO E — ĐỐI CHIẾU / NGOẠI LỆ =================

    /// <summary>Một điểm bất thường phát hiện bởi đối chiếu read-only.</summary>
    public class PartnerReconciliationException
    {
        /// <summary>Mã check: BankLink | OrphanAllocation | OrphanLot | ...</summary>
        public string Check { get; set; } = "";
        public string CheckLabel { get; set; } = "";
        public string EntityType { get; set; } = "";
        public long EntityId { get; set; }
        public int? PartnerId { get; set; }
        public string? PartnerCode { get; set; }
        public string Reference { get; set; } = "";
        public string Description { get; set; } = "";
        public decimal? Amount { get; set; }
    }

    public class PartnerReconciliationReport
    {
        public int CheckedPartnerCount { get; set; }
        public List<PartnerReconciliationException> Exceptions { get; set; } = new();
    }
}
