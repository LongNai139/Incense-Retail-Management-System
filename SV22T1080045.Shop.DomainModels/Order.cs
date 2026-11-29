using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    [Table("Orders")]
    public class Order : _BaseEntity
    {
        public int CustomerId { get; set; }

        /// <summary>Đơn đối tác (bán sỉ): CustomerId = 0 và PartnerId > 0.
        /// NULL = đơn bán lẻ (Guest khi CustomerId &lt;= 0, Customer khi &gt; 0).</summary>
        public int? PartnerId { get; set; }

        public Partner? Partner { get; set; }

        public DateTime OrderDate { get; set; } = DateTime.Now;
        public decimal TotalAmount { get; set; } = 0;

        // Trạng thái: 1 = Mới đặt, 2 = Đã duyệt, 3 = Đang giao, 4 = Hoàn thành, -1 = Hủy
        public int Status { get; set; } = 1;

        // Xác nhận giao hàng — set đúng một lần khi đơn chuyển sang Hoàn thành
        // qua luồng cập nhật trạng thái được phân quyền. DeliveredAtIsEstimated=1
        // đánh dấu dữ liệu backfill lịch sử (chưa có bằng chứng giao thật).
        public DateTime? DeliveredAt { get; set; }
        public int? DeliveredBy { get; set; }
        public bool DeliveredAtIsEstimated { get; set; } = false;

        // Ngày xuất hóa đơn — doanh thu chỉ được ghi nhận từ thời điểm này.
        // Hiện tại set cùng lúc với DeliveredAt khi đơn Hoàn thành; khi có phân hệ
        // hóa đơn riêng có thể tách thời điểm. Null với dữ liệu cũ → báo cáo dùng DeliveredAt.
        public DateTime? InvoicedAt { get; set; }

        // Thông tin giao hàng (có thể khác với địa chỉ mặc định của khách)
        public string ShippingName { get; set; } = "";
        public string ShippingPhone { get; set; } = "";
        public string ShippingAddress { get; set; } = "";
        public string? Note { get; set; }

        // PaymentMethod: 1=COD, 2=VNPay, 3=MoMo, 4=Chuyển khoản QR, 5=Đối tác (bán sỉ).
        // PaymentStatus: 0=Chưa TT, 1=Đã TT, 2=Thất bại, 3=Đã thu một phần, 4=Chờ xác minh.
        public int PaymentMethod { get; set; } = 1;
        public int PaymentStatus { get; set; } = 0;
        public string? PaymentTransactionNo { get; set; }
        public string? PaymentBankCode { get; set; }
        public string? PaymentResponseCode { get; set; }
        public DateTime? PaidAt { get; set; }

        /// <summary>Số tiền thực nhận do nhân viên xác nhận (QR/chuyển khoản thủ công). Null với cổng thanh toán.</summary>
        public decimal? PaymentReceivedAmount { get; set; }

        // ── Voucher ──────────────────────────────────────────────────────────
        /// <summary>Id của voucher được áp dụng (null nếu không dùng)</summary>
        public int? VoucherId { get; set; }

        /// <summary>Lưu lại mã voucher để hiển thị kể cả khi voucher bị xoá</summary>
        public string? VoucherCode { get; set; }

        /// <summary>Số tiền được giảm (tính tại thời điểm đặt hàng)</summary>
        public decimal DiscountAmount { get; set; } = 0;

        /// <summary>Tổng tiền sau khi đã trừ giảm giá (= TotalAmount - DiscountAmount)</summary>
        public decimal FinalAmount { get; set; } = 0;
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>Khóa idempotency của checkout — duy nhất, null với đơn cũ/tạo ngoài luồng checkout.</summary>
        public string? IdempotencyKey { get; set; }

        // Quan hệ 1-N: Một đơn hàng có nhiều chi tiết
        public virtual List<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();
    }
}
