using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Trạng thái nghĩa vụ hoàn tiền (G2.3.1 — Phương án B: chỉ ghi nhận,
    /// chưa triển khai quy trình thực hiện hoàn tiền).
    /// </summary>
    public static class CustomerRefundObligationStatuses
    {
        /// <summary>Đang chờ xử lý</summary>
        public const string Pending = "Pending";
        /// <summary>Đã hoàn một phần</summary>
        public const string PartiallyRefunded = "PartiallyRefunded";
        /// <summary>Đã hoàn đủ</summary>
        public const string Refunded = "Refunded";
        /// <summary>Được miễn nghĩa vụ (maker-checker) — vẫn tính vào LifetimeReversed</summary>
        public const string Exempted = "Exempted";
    }

    /// <summary>Nguồn phát sinh nghĩa vụ hoàn tiền.</summary>
    public static class CustomerRefundObligationSources
    {
        /// <summary>Hủy toàn bộ phiếu thu (OrderId = NULL)</summary>
        public const string ReceiptVoid = "ReceiptVoid";
        /// <summary>Đảo allocation của một đơn hàng khi hủy đơn qua incident</summary>
        public const string OrderCancel = "OrderCancel";
    }

    /// <summary>
    /// Nghĩa vụ hoàn trả tiền thực tế phát sinh khi hủy CustomerPaymentReceipt.
    /// Một phiếu thu tối đa một nghĩa vụ (ReceiptId duy nhất).
    /// Không biểu diễn tiền đã hoàn — Refunded/Completed thuộc module sau.
    /// </summary>
    public class CustomerRefundObligation
    {
        public int Id { get; set; }

        /// <summary>Phiếu thu gốc đã bị hủy/đảo — duy nhất cùng OrderId, chống tạo nghĩa vụ trùng</summary>
        public int ReceiptId { get; set; }

        /// <summary>Đơn hàng phát sinh nghĩa vụ (NULL = nghĩa vụ cấp phiếu thu do void)</summary>
        public int? OrderId { get; set; }

        /// <summary>Incident gây ra nghĩa vụ (NULL với nghĩa vụ void phiếu thu)</summary>
        public int? IncidentId { get; set; }

        /// <summary>ReceiptVoid hoặc OrderCancel</summary>
        public string? Source { get; set; }

        public int CustomerId { get; set; }
        [NotMapped]
        public string? CustomerName { get; set; } // join hiển thị, không phải cột CSDL

        /// <summary>Phần tiền thực tế đã nhận phải trả lại khách hàng</summary>
        public decimal Amount { get; set; }

        /// <summary>Phương thức thực nhận của phiếu thu gốc: Cash, BankTransfer, ...</summary>
        public string PaymentMethod { get; set; } = string.Empty;

        /// <summary>Trạng thái: Pending / PartiallyRefunded / Refunded / Exempted</summary>
        public string Status { get; set; } = CustomerRefundObligationStatuses.Pending;

        /// <summary>Số tiền đã hoàn thực tế (cho hoàn một phần tương lai)</summary>
        public decimal RefundedAmount { get; set; }

        /// <summary>Lý do phát sinh (lý do hủy phiếu thu)</summary>
        public string Reason { get; set; } = string.Empty;

        /// <summary>"REFUND-OBL-{receiptId}" (void) hoặc "REFUND-OBL-{receiptId}-O{orderId}" (hủy đơn) — duy nhất, truy vết</summary>
        public string? Reference { get; set; }

        public int CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public bool IsDeleted { get; set; }

        // Thuộc tính điều hướng
        public virtual CustomerPaymentReceipt? Receipt { get; set; }
    }
}
