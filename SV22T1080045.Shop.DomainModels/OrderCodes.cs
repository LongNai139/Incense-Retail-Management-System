namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Mã trạng thái đơn hàng lưu trong Orders.Status.
    /// 1 = Mới đặt, 2 = Đã duyệt/đang chuẩn bị, 3 = Đang giao, 4 = Hoàn thành, -1 = Hủy.
    /// </summary>
    public static class OrderStatuses
    {
        public const int Pending = 1;
        public const int Preparing = 2;
        /// <summary>Bộ lọc gộp "Chờ xử lý" = Pending + Preparing. KHÔNG phải trạng thái lưu trong DB — chỉ dùng cho tham số lọc.</summary>
        public const int NeedsProcessing = -2;
        public const int Delivering = 3;
        public const int Completed = 4;
        public const int Cancelled = -1;
    }

    /// <summary>
    /// Mã phương thức thanh toán lưu trong Orders.PaymentMethod.
    /// 1 = COD, 2 = VNPay, 3 = MoMo, 4 = Chuyển khoản QR, 5 = Đối tác (bán sỉ —
    /// tiền thu qua phiếu thu Partner ở phase tài chính riêng, KHÔNG qua COD/QR/công nợ Customer).
    /// </summary>
    public static class OrderPaymentMethods
    {
        public const int Cod = 1;
        public const int VnPay = 2;
        public const int MoMo = 3;
        public const int QrTransfer = 4;
        public const int Partner = 5;
    }

    /// <summary>
    /// Mã trạng thái thanh toán lưu trong Orders.PaymentStatus.
    /// 0 = Chưa thanh toán, 1 = Đã thanh toán, 2 = Thất bại,
    /// 3 = Đã thu một phần, 4 = Chờ xác minh thanh toán.
    /// </summary>
    public static class OrderPaymentStatuses
    {
        public const int Unpaid = 0;
        public const int Paid = 1;
        public const int Failed = 2;
        public const int PartiallyPaid = 3;
        public const int PendingVerification = 4;
    }

    /// <summary>
    /// Mã hành động ghi trong LegacyOrderAuditLogs.Action.
    /// </summary>
    public static class LegacyOrderAuditActions
    {
        public const string StatusChange = "StatusChange";
        public const string Cancel = "Cancel";
        public const string FlagReview = "FlagReview";
    }
}
