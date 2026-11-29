using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Sổ thu COD - Phiếu thu tiền giao hàng COD trước khi hình thành công nợ
    /// Chỉ phiếu Verified được tính vào VerifiedPaidAmount khi tạo CustomerDebt
    /// </summary>
    [Table("CODReceipts")]
    public class CODReceipt
    {
        public int Id { get; set; }

        public int OrderId { get; set; }

        /// <summary>
        /// Mã phiếu sinh server-side, duy nhất
        /// </summary>
        public string ReceiptCode { get; set; } = string.Empty;

        /// <summary>
        /// Số tiền thu, immutable sau khi tạo, đặc biệt sau verify
        /// </summary>
        public decimal Amount { get; set; }

        /// <summary>
        /// Phương thức thực nhận: Cash, BankTransfer, v.v.
        /// Không mặc định dùng số PaymentMethod online của Order
        /// </summary>
        public string PaymentMethod { get; set; } = string.Empty;

        /// <summary>
        /// Trạng thái: Pending, Verified, Rejected, Voided
        /// </summary>
        public string Status { get; set; } = CODReceiptStatuses.Pending;

        /// <summary>
        /// Mã giao dịch/biên nhận ngoài
        /// </summary>
        public string? Reference { get; set; }

        /// <summary>
        /// Ghi chú thu
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Actor Customers(Id) theo identity hiện tại
        /// </summary>
        public int CollectedBy { get; set; }

        /// <summary>
        /// Thời điểm server thu nhận, không tin client
        /// </summary>
        public DateTime CollectedAt { get; set; }

        public int? VerifiedBy { get; set; }
        public DateTime? VerifiedAt { get; set; }

        public int? RejectedBy { get; set; }
        public DateTime? RejectedAt { get; set; }

        /// <summary>
        /// Bắt buộc khi Rejected
        /// </summary>
        public string? RejectionReason { get; set; }

        public int? VoidedBy { get; set; }
        public DateTime? VoidedAt { get; set; }

        /// <summary>
        /// Bắt buộc khi Voided
        /// </summary>
        public string? VoidReason { get; set; }

        /// <summary>
        /// Khóa idempotency do client sinh, duy nhất theo OrderId + IdempotencyKey
        /// </summary>
        public string IdempotencyKey { get; set; } = string.Empty;

        public DateTime CreatedTime { get; set; }
        public DateTime? UpdatedTime { get; set; }

        /// <summary>
        /// Token chống ghi đồng thời (optimistic concurrency)
        /// </summary>
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        // Thuộc tính điều hướng
        public virtual Order Order { get; set; } = null!;
    }
}
