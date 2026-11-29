namespace SV22T1080045.Shop.Abstractions.Contracts.Partners
{
    /// <summary>Tổng hợp công nợ một đối tác: số dư = SUM(bút toán có dấu).</summary>
    public class PartnerDebtSummary
    {
        public int PartnerId { get; set; }
        public string PartnerCode { get; set; } = "";
        public string CompanyName { get; set; } = "";
        public decimal Outstanding { get; set; }
    }

    /// <summary>Đơn đối tác đủ điều kiện lập hóa đơn (Completed, chưa có hóa đơn còn hiệu lực).</summary>
    public class PartnerInvoiceableOrder
    {
        public int OrderId { get; set; }
        public string OrderCode => $"#TH{OrderId:D6}";
        public DateTime OrderDate { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public string ShippingName { get; set; } = "";
        public int ItemCount { get; set; }
        public decimal TotalAmount { get; set; }
    }

    /// <summary>Một dòng phân bổ thủ công: hóa đơn + số tiền.</summary>
    public class PartnerAllocationLine
    {
        public int InvoiceId { get; set; }
        public decimal Amount { get; set; }
    }

    /// <summary>Hóa đơn còn số dư phải thu — dùng cho màn hình phân bổ.</summary>
    public class PartnerAllocatableInvoice
    {
        public int InvoiceId { get; set; }
        public string InvoiceCode { get; set; } = "";
        public DateTime InvoiceDate { get; set; }
        public bool IsOverdue { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal Outstanding { get; set; }
    }

    /// <summary>Tổng hợp ứng trước một đối tác.</summary>
    public class PartnerAdvanceSummary
    {
        public int PartnerId { get; set; }
        public string PartnerCode { get; set; } = "";
        public string CompanyName { get; set; } = "";
        /// <summary>Tiền còn khả dụng trong các lot (có thể dùng trả hóa đơn).</summary>
        public decimal Available { get; set; }
        /// <summary>Tổng đã sử dụng trả hóa đơn (đã gồm reversal).</summary>
        public decimal Used { get; set; }
        public int LotCount { get; set; }
    }

    /// <summary>Kết quả thao tác tài chính — Success=false kèm Message lý do.</summary>
    public class PartnerFinanceResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public int EntityId { get; set; }

        public static PartnerFinanceResult Ok(string message, int entityId = 0) =>
            new() { Success = true, Message = message, EntityId = entityId };
        public static PartnerFinanceResult Fail(string message) =>
            new() { Success = false, Message = message };
    }
}
