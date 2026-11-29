using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Trạng thái phiếu thu khách hàng (không phải phiếu COD)
    /// </summary>
    public static class CustomerPaymentReceiptStatuses
    {
        public const string Active = "Active";
        public const string Voided = "Voided";
    }

    /// <summary>
    /// Phiếu thu tiền khách hàng — chứng từ thu tiền thông thường (không phải COD).
    /// Tiền được phân bổ vào công nợ qua CustomerReceiptAllocations;
    /// phần chưa phân bổ (TotalAmount - Σ allocations) là tiền ứng trước,
    /// được ghi nhận vào tài khoản tín dụng ở G2.2.
    /// </summary>
    public class CustomerPaymentReceipt
    {
        public int Id { get; set; }

        /// <summary>Mã phiếu sinh server-side, duy nhất (PT...)</summary>
        public string ReceiptCode { get; set; } = string.Empty;

        public int CustomerId { get; set; }
        [NotMapped]
        public string? CustomerName { get; set; } // join hiển thị, không phải cột CSDL

        /// <summary>Tổng tiền thực thu — immutable sau khi tạo</summary>
        public decimal TotalAmount { get; set; }

        /// <summary>Phương thức thực nhận: Cash, BankTransfer, ...</summary>
        public string PaymentMethod { get; set; } = string.Empty;

        public string? Reference { get; set; }
        public string? Description { get; set; }

        /// <summary>Trạng thái: Active, Voided</summary>
        public string Status { get; set; } = CustomerPaymentReceiptStatuses.Active;

        /// <summary>RequestKey cấp request — idempotency, duy nhất</summary>
        public string IdempotencyKey { get; set; } = string.Empty;

        /// <summary>SHA256 của payload nghiệp vụ đã chuẩn hóa</summary>
        public string RequestFingerprint { get; set; } = string.Empty;

        public int CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        // Void (G2.3) — giữ lịch sử, không xóa
        public int? VoidedBy { get; set; }
        public DateTime? VoidedAt { get; set; }
        public string? VoidReason { get; set; }

        // Thuộc tính điều hướng
        public virtual ICollection<CustomerReceiptAllocation> Allocations { get; set; } = new List<CustomerReceiptAllocation>();
    }
}
