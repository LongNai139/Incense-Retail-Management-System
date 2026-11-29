using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Lưu ngoại lệ công nợ có thể truy vấn và xử lý
    /// Không phụ thuộc application logs
    /// </summary>
    [Table("DebtExceptions")]
    public class DebtException
    {
        public int Id { get; set; }

        public int OrderId { get; set; }

        /// <summary>
        /// FINAL_AMOUNT_ZERO, FINAL_AMOUNT_NEGATIVE, PAYMENT_DATA_INVALID, RECONCILIATION_MISMATCH
        /// </summary>
        public string ExceptionType { get; set; } = string.Empty;

        /// <summary>
        /// Snapshot lúc phát hiện
        /// </summary>
        public string? OrderCode { get; set; }

        /// <summary>
        /// Snapshot tiền, không sửa Orders
        /// </summary>
        public decimal TotalAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal FinalAmount { get; set; }

        /// <summary>
        /// Snapshot reference; FK tùy chính sách voucher deletion
        /// </summary>
        public int? VoucherId { get; set; }

        /// <summary>
        /// Ảnh chụp VoucherCode
        /// </summary>
        public string? VoucherCode { get; set; }

        /// <summary>
        /// Chi tiết và context
        /// </summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Thời điểm phát hiện
        /// </summary>
        public DateTime DetectedAt { get; set; }

        /// <summary>
        /// Trạng thái: Pending, Reviewed, Resolved
        /// </summary>
        public string Status { get; set; } = DebtExceptionStatuses.Pending;

        public int? ReviewedBy { get; set; }
        public DateTime? ReviewedAt { get; set; }

        /// <summary>
        /// Bắt buộc khi Resolved
        /// </summary>
        public string? ResolutionNotes { get; set; }

        public DateTime CreatedTime { get; set; }
        public DateTime? UpdatedTime { get; set; }

        /// <summary>
        /// Token chống ghi đồng thời (optimistic concurrency)
        /// </summary>
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        /// <summary>Ghi chú giải quyết tối thiểu phải có số ký tự này (sau khi Trim).</summary>
        public const int MinResolutionNoteLength = 10;

        /// <summary>Ghi chú giải quyết hợp lệ: không rỗng và đủ dài tối thiểu.</summary>
        public static bool IsValidResolutionNote(string? notes)
            => !string.IsNullOrWhiteSpace(notes) && notes.Trim().Length >= MinResolutionNoteLength;

        // Thuộc tính điều hướng
        public virtual Order Order { get; set; } = null!;
    }
}
