namespace SV22T1080045.Shop.Abstractions.Models.Legacy
{
    /// <summary>Kết quả tìm kiếm đơn legacy (phân trang).</summary>
    public class LegacyOrderSearchResult
    {
        public List<LegacyOrderListItem> Items { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    /// <summary>Đơn hàng trong danh sách legacy — kèm cờ đối soát kho/thanh toán/công nợ/COD.</summary>
    public class LegacyOrderListItem
    {
        public int Id { get; set; }
        public string OrderCode { get; set; } = "";
        public DateTime OrderDate { get; set; }
        public string CustomerName { get; set; } = "";
        public string CustomerPhone { get; set; } = "";
        public bool IsGuest { get; set; }
        public int Status { get; set; }
        public int PaymentMethod { get; set; }
        public int PaymentStatus { get; set; }
        public decimal FinalAmount { get; set; }
        public int ItemCount { get; set; }

        // Đối soát
        public bool HasDeduction { get; set; }
        public bool HasRestoration { get; set; }
        public bool HasDebt { get; set; }
        public decimal DebtRemaining { get; set; }
        public int CodPendingCount { get; set; }
        public int CodVerifiedCount { get; set; }

        /// <summary>Cảnh báo nghiệp vụ cần người xử lý xem xét (server tính).</summary>
        public List<string> Warnings { get; set; } = new();
    }

    /// <summary>Chi tiết đơn legacy: header + items + lịch sử hành động + cảnh báo.</summary>
    public class LegacyOrderDetail
    {
        public LegacyOrderListItem Order { get; set; } = new();
        public string ShippingName { get; set; } = "";
        public string ShippingPhone { get; set; } = "";
        public string ShippingAddress { get; set; } = "";
        public string? Note { get; set; }
        public string? PaymentTransactionNo { get; set; }
        public DateTime? PaidAt { get; set; }
        public List<LegacyOrderItem> Items { get; set; } = new();
        public List<LegacyOrderActionLog> History { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
    }

    public class LegacyOrderItem
    {
        public string ProductName { get; set; } = "";
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
    }

    public class LegacyOrderActionLog
    {
        public int Id { get; set; }
        public string Action { get; set; } = "";
        public int? PreviousStatus { get; set; }
        public int? NewStatus { get; set; }
        public int? OperatorId { get; set; }
        public string? OperatorName { get; set; }
        public string? Reason { get; set; }
        public string? Details { get; set; }
        public DateTime CreatedTime { get; set; }
    }
}
