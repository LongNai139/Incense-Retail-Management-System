namespace SV22T1080045.Shop.Abstractions.Models.Warehouse;

/// <summary>
/// Phiếu thu COD kèm thông tin đơn hàng phục vụ màn hình quản lý.
/// </summary>
public class CODReceiptListItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string ReceiptCode { get; set; } = "";
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Reference { get; set; }
    public string? Description { get; set; }
    public int CollectedBy { get; set; }
    public string? CollectedByName { get; set; }
    public DateTime CollectedAt { get; set; }
    public int? VerifiedBy { get; set; }
    public string? VerifiedByName { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public int? RejectedBy { get; set; }
    public DateTime? RejectedAt { get; set; }
    public string? RejectionReason { get; set; }
    public int? VoidedBy { get; set; }
    public DateTime? VoidedAt { get; set; }
    public string? VoidReason { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public DateTime CreatedTime { get; set; }

    // Thông tin đơn hàng liên quan
    public string? OrderCode { get; set; }
    public string? ShippingName { get; set; }
    public string? ShippingPhone { get; set; }
    public decimal OrderFinalAmount { get; set; }
    public int OrderStatus { get; set; }
    public int OrderPaymentStatus { get; set; }

    /// <summary>Tổng phiếu đã Verified của đơn (không gồm phiếu hiện tại nếu chưa verify)</summary>
    public decimal VerifiedTotalExcludingThis { get; set; }
}
