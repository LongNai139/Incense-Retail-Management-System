namespace SV22T1080045.Shop.Abstractions.Models.Warehouse;

/// <summary>
/// Ngoại lệ công nợ kèm thông tin đơn hàng phục vụ màn hình quản lý.
/// </summary>
public class DebtExceptionListItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string ExceptionType { get; set; } = "";
    public string? OrderCode { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal FinalAmount { get; set; }
    public int? VoucherId { get; set; }
    public string? VoucherCode { get; set; }
    public string Description { get; set; } = "";
    public DateTime DetectedAt { get; set; }
    public string Status { get; set; } = "";
    public int? ReviewedBy { get; set; }
    public string? ReviewedByName { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ResolutionNotes { get; set; }
    public DateTime CreatedTime { get; set; }

    // Thông tin đơn hàng liên quan
    public string? ShippingName { get; set; }
    public string? ShippingPhone { get; set; }
    public int OrderStatus { get; set; }
    public int OrderPaymentStatus { get; set; }
}
