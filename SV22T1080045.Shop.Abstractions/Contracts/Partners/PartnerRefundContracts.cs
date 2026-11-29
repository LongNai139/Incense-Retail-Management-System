namespace SV22T1080045.Shop.Abstractions.Contracts.Partners
{
    /// <summary>
    /// Một phiếu thu Confirmed kèm số tiền còn có thể hoàn (Phase 6).
    /// Refundable = Amount − allocations − advance lots − legacy applied − refund đã dùng.
    /// </summary>
    public class PartnerRefundablePayment
    {
        public int PaymentId { get; set; }
        public string PaymentCode { get; set; } = "";
        public DateTime PaidAt { get; set; }
        public decimal Amount { get; set; }
        public decimal AllocatedAmount { get; set; }
        public decimal AdvanceAmount { get; set; }
        public decimal LegacyAppliedAmount { get; set; }
        public decimal RefundUsedAmount { get; set; }
        public decimal RefundableAmount { get; set; }
    }

    /// <summary>Nguồn tiền đã reserve của một refund request.</summary>
    public class PartnerRefundSourceInfo
    {
        public int PaymentId { get; set; }
        public string PaymentCode { get; set; } = "";
        public decimal Amount { get; set; }
    }

    /// <summary>Bản ghi execution hoàn tiền (append-only).</summary>
    public class PartnerRefundExecutionInfo
    {
        public int Id { get; set; }
        public int ExecutionType { get; set; }
        public decimal Amount { get; set; }
        public string? ReferenceNo { get; set; }
        public string? Note { get; set; }
        public int ActorId { get; set; }
        public DateTime CreatedTime { get; set; }
    }

    /// <summary>Chi tiết refund request cho UI: request + nguồn tiền + executions + số dư hoàn được.</summary>
    public class PartnerRefundDetail
    {
        public int Id { get; set; }
        public string ReturnCode { get; set; } = "";
        public int ReturnId { get; set; }
        public int PartnerId { get; set; }
        public string PartnerName { get; set; } = "";
        public decimal Amount { get; set; }
        public int Status { get; set; }
        public string? Reason { get; set; }
        public string? StatusReason { get; set; }
        public int CreatedBy { get; set; }
        public DateTime CreatedTime { get; set; }
        public int? ApprovedBy { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public DateTime? UpdatedTime { get; set; }
        public List<PartnerRefundSourceInfo> Sources { get; set; } = new();
        public List<PartnerRefundExecutionInfo> Executions { get; set; } = new();
        /// <summary>Tổng tiền còn có thể hoàn của partner lúc xem (server tính).</summary>
        public decimal RefundableBalance { get; set; }
    }
}
