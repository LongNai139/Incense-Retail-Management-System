namespace SV22T1080045.Shop.Abstractions.Contracts.Partners
{
    /// <summary>Một dòng đã parse từ file sao kê — dùng chung cho preview & import.</summary>
    public class PartnerBankStatementRow
    {
        public int RowNumber { get; set; }
        public DateTime Date { get; set; }
        public decimal Amount { get; set; }
        /// <summary>1=Credit (tiền vào), 2=Debit (tiền ra) — xem PartnerBankTxnDirections.</summary>
        public int Direction { get; set; } = 1;
        public string? Description { get; set; }
        public string? Reference { get; set; }
        public string? Counterparty { get; set; }
        /// <summary>Lỗi parse/validate của dòng (nếu có) — không insert khi có lỗi.</summary>
        public string? Error { get; set; }
    }

    /// <summary>Kết quả parse file — chưa ghi DB.</summary>
    public class PartnerBankParseResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public List<PartnerBankStatementRow> Rows { get; set; } = new();
        public int ErrorCount { get; set; }
        public int CreditCount { get; set; }
        public int DebitCount { get; set; }
    }

    /// <summary>Kết quả import một batch.</summary>
    public class PartnerBankImportResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public int BatchId { get; set; }
        public int TotalRows { get; set; }
        public int ImportedCount { get; set; }
        public int DuplicateCount { get; set; }
        public int ErrorCount { get; set; }
        public List<string> Errors { get; set; } = new();
    }

    /// <summary>Dòng giao dịch cho danh sách đối soát.</summary>
    public class PartnerBankTransactionItem
    {
        public int Id { get; set; }
        public int ImportBatchId { get; set; }
        public string? FileName { get; set; }
        public string AccountIdentifier { get; set; } = "";
        public string? BankReference { get; set; }
        public DateTime TransactionDate { get; set; }
        public decimal Amount { get; set; }
        public int Direction { get; set; }
        public string? Description { get; set; }
        public string? Counterparty { get; set; }
        public int Status { get; set; }
        public string? PartnerName { get; set; }
        public string? PaymentCode { get; set; }
        public string? MatchMethod { get; set; }
        public string? MatchReason { get; set; }
        public string? RejectionReason { get; set; }
    }

    /// <summary>Chi tiết giao dịch + gợi ý + ứng viên ghép thủ công.</summary>
    public class PartnerBankTransactionDetail
    {
        public PartnerBankTransactionItem Item { get; set; } = new();
        public int? SuggestedPartnerId { get; set; }
        public string? SuggestedPartnerName { get; set; }
        public int? SuggestedPaymentId { get; set; }
        public string? SuggestedPaymentCode { get; set; }
        public int? LinkedPaymentStatus { get; set; }
        /// <summary>Các phiếu thu Pending của Partner liên quan (nếu đã xác định Partner).</summary>
        public List<PartnerBankPaymentOption> PendingPayments { get; set; } = new();
    }

    /// <summary>Phiếu thu Pending có thể ghép thủ công.</summary>
    public class PartnerBankPaymentOption
    {
        public int PaymentId { get; set; }
        public string PaymentCode { get; set; } = "";
        public decimal Amount { get; set; }
        public DateTime PaidAt { get; set; }
        public string? ReferenceNo { get; set; }
    }

    /// <summary>Ứng viên Partner/phiếu thu khi tìm ghép thủ công.</summary>
    public class PartnerBankCandidate
    {
        public int PartnerId { get; set; }
        public string PartnerCode { get; set; } = "";
        public string CompanyName { get; set; } = "";
        /// <summary>Phiếu thu Pending khớp (nếu có) — null khi chỉ là gợi ý Partner.</summary>
        public int? PaymentId { get; set; }
        public string? PaymentCode { get; set; }
        public decimal? PaymentAmount { get; set; }
        public string Reason { get; set; } = "";
    }
}
