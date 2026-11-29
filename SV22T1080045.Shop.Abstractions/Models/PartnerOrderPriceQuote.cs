namespace SV22T1080045.Shop.Abstractions.Models
{
    /// <summary>
    /// Báo giá một dòng sản phẩm trong đơn đối tác.
    /// UnitPrice = null → sản phẩm chưa có giá sỉ (riêng hoặc mặc định) còn hiệu lực.
    /// </summary>
    public class PartnerOrderPriceQuote
    {
        public int ProductId { get; set; }
        public decimal? UnitPrice { get; set; }
    }
}
