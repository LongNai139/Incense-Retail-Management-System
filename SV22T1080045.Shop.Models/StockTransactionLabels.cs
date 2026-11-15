namespace SV22T1080045.Shop.Models
{
    /// <summary>
    /// Nhãn hiển thị và chuẩn hóa mã tham chiếu cho giao dịch kho.
    /// Mã lưu trong CSDL giữ nguyên (ORDER-{id}, ORDER-{id}-RETURN, DH-{id})
    /// vì logic idempotency phụ thuộc vào chúng; chỉ chuẩn hóa lúc hiển thị.
    /// Mã đơn người dùng nhìn thấy là dạng #TH{orderId:D6}.
    /// </summary>
    public static class StockTransactionLabels
    {
        public static string GetTransactionTypeText(string? type) => type?.Trim().ToLowerInvariant() switch
        {
            "import" => "Nhập kho",
            "export" => "Xuất kho",
            "restock" => "Bổ sung tồn kho",
            "reimport" => "Tái nhập hàng trả",
            "return" => "Hoàn kho do hủy đơn",
            "adjustment" => "Điều chỉnh tồn kho",
            _ => string.IsNullOrWhiteSpace(type) ? "Giao dịch kho" : type
        };

        /// <summary>Class badge wht-* đi kèm status-badge trong view.</summary>
        public static string GetTransactionTypeBadgeClass(string? type) => type?.Trim().ToLowerInvariant() switch
        {
            "import" => "wht-badge-import",
            "export" => "wht-badge-export",
            "restock" => "wht-badge-restock",
            "reimport" => "wht-badge-reimport",
            "return" => "wht-badge-return",
            "adjustment" => "wht-badge-adjustment",
            _ => "wht-badge-other"
        };

        /// <summary>
        /// Số lượng có dấu để hiển thị: Export luôn âm, Adjustment giữ dấu đã lưu,
        /// các loại còn lại dương.
        /// </summary>
        public static int GetSignedQuantity(string? type, int quantity) => type?.Trim().ToLowerInvariant() switch
        {
            "export" => -Math.Abs(quantity),
            _ => quantity
        };

        /// <summary>
        /// Chuẩn hóa mã tham chiếu về mã đơn người dùng thấy (#TH000123).
        /// ORDER-123 → #TH000123; ORDER-123-RETURN → #TH000123 (hủy đơn);
        /// DH-123 → #TH000123; TH000123/#TH000123 giữ nguyên dạng #TH; khác trả về nguyên văn.
        /// </summary>
        public static string? FormatReferenceNumber(string? reference)
        {
            if (string.IsNullOrWhiteSpace(reference))
                return reference;

            var value = reference.Trim();

            if (value.StartsWith("ORDER-", StringComparison.OrdinalIgnoreCase))
            {
                var rest = value[6..];
                var isReturn = rest.EndsWith("-RETURN", StringComparison.OrdinalIgnoreCase);
                var idText = isReturn ? rest[..^7] : rest;
                if (int.TryParse(idText, out var orderId))
                    return $"#TH{orderId:D6}" + (isReturn ? " (hủy đơn)" : "");
            }

            if (value.StartsWith("DH-", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(value[3..], out var reimportOrderId))
            {
                return $"#TH{reimportOrderId:D6}";
            }

            // Mã đơn đã đúng dạng TH000123 hoặc #TH000123 → thống nhất thêm '#'.
            if (value.StartsWith("#TH", StringComparison.OrdinalIgnoreCase))
                return "#" + value.TrimStart('#').ToUpperInvariant();

            if (value.StartsWith("TH", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(value[2..], out var plainOrderId))
            {
                return $"#TH{plainOrderId:D6}";
            }

            return value;
        }
    }
}
