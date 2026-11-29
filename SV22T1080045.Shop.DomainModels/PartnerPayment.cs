using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Phiếu thanh toán công nợ đối tác — bất biến sau khi ghi nhận.
    /// Sai sót xử lý bằng bút toán Reversal trên PartnerDebtEntries.
    /// </summary>
    [Table("PartnerPayments")]
    public class PartnerPayment : _BaseEntity
    {
        /// <summary>Mã chứng từ duy nhất, dạng PT-000123 — gán sau khi có Id.</summary>
        [Required, MaxLength(30)]
        public string PaymentCode { get; set; } = "";

        [Required]
        public int PartnerId { get; set; }

        /// <summary>Số tiền thu (luôn dương).</summary>
        public decimal Amount { get; set; }

        /// <summary>PartnerPaymentMethods: BankTransfer | Cash | Other</summary>
        [Required]
        public int PaymentMethod { get; set; } = PartnerPaymentMethods.BankTransfer;

        /// <summary>Thời điểm thu tiền (mặc định thời điểm ghi nhận).</summary>
        public DateTime PaidAt { get; set; } = DateTime.Now;

        /// <summary>PartnerReceiptStatuses: Pending | Confirmed | Rejected | Voided. Dữ liệu Phase 3 = Confirmed.</summary>
        [Required]
        public int Status { get; set; } = PartnerReceiptStatuses.Confirmed;

        /// <summary>Mã tham chiếu giao dịch ngân hàng/chứng từ thực nhận.</summary>
        [MaxLength(100)]
        public string? ReferenceNo { get; set; }

        public DateTime? ConfirmedAt { get; set; }
        public int? ConfirmedBy { get; set; }
        /// <summary>Lý do Reject/Void.</summary>
        [MaxLength(500)]
        public string? StatusReason { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }

        /// <summary>Khóa idempotency khi ghi nhận — duy nhất.</summary>
        [MaxLength(100)]
        public string? IdempotencyKey { get; set; }

        public int CreatedBy { get; set; }
        public DateTime? UpdatedTime { get; set; }

        public Partner? Partner { get; set; }
        public List<PartnerPaymentAllocation> Allocations { get; set; } = new();
    }
}
