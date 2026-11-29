using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Abstractions.Contracts.Partners
{
    /// <summary>Một dòng sản phẩm trong form tạo đơn đối tác.</summary>
    public class PartnerOrderFormLine
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public string? UnitName { get; set; }
        public int StockQuantity { get; set; }
        /// <summary>Giá sỉ hiệu lực; null = chưa có giá riêng lẫn giá sỉ mặc định.</summary>
        public decimal? UnitPrice { get; set; }
    }

    /// <summary>Dữ liệu trang tạo đơn đối tác.</summary>
    public class PartnerOrderFormData
    {
        public Partner Partner { get; set; } = new();
        public List<PartnerOrderFormLine> Lines { get; set; } = new();
    }

    /// <summary>Một dòng hàng khách nhập trong form tạo đơn đối tác.</summary>
    public class PartnerOrderItemInput
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }

    /// <summary>Input POST tạo đơn đối tác — giá luôn được server tính lại, không tin client.</summary>
    public class PartnerOrderSubmitInput
    {
        public int PartnerId { get; set; }
        public string ShippingName { get; set; } = "";
        public string ShippingPhone { get; set; } = "";
        public string ShippingAddress { get; set; } = "";
        public string? Note { get; set; }
        /// <summary>Khóa idempotency sinh mỗi lần render form — chống double-submit.</summary>
        public string? IdempotencyKey { get; set; }
        public List<PartnerOrderItemInput> Items { get; set; } = new();
    }
}
