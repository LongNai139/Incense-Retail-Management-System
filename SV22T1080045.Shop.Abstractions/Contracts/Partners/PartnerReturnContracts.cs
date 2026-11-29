namespace SV22T1080045.Shop.Abstractions.Contracts.Partners
{
    /// <summary>Đơn đối tác đủ điều kiện tạo yêu cầu trả hàng (Completed + Delivered).</summary>
    public class PartnerReturnableOrder
    {
        public int OrderId { get; set; }
        public string OrderCode => $"#TH{OrderId:D6}";
        public DateTime OrderDate { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public string ShippingName { get; set; } = "";
        public int ItemCount { get; set; }
        public decimal TotalAmount { get; set; }
        /// <summary>Số dòng còn có thể trả (chưa trả hết).</summary>
        public int ReturnableLineCount { get; set; }
    }

    /// <summary>Dòng trả do người dùng nhập khi tạo yêu cầu.</summary>
    public class PartnerReturnLineInput
    {
        public int OrderDetailId { get; set; }
        public int Quantity { get; set; }
    }

    /// <summary>Một dòng của đơn trả — kèm số lượng còn được trả.</summary>
    public class PartnerReturnableLine
    {
        public int OrderDetailId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public int OrderedQuantity { get; set; }
        public int CommittedQuantity { get; set; }
        public int RemainingQuantity { get; set; }
        public decimal UnitPrice { get; set; }
    }

    /// <summary>Số lượng thực nhận theo từng dòng khi ghi nhận hàng.</summary>
    public class PartnerReturnReceivedLine
    {
        public int LineId { get; set; }
        public int ReceivedQuantity { get; set; }
    }

    /// <summary>Số lượng được chấp nhận theo từng dòng khi kiểm hàng.</summary>
    public class PartnerReturnAcceptedLine
    {
        public int LineId { get; set; }
        public int AcceptedQuantity { get; set; }
    }
}
