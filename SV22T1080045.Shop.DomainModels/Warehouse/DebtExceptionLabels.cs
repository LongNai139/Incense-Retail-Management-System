namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Nhãn tiếng Việt cho loại/trạng thái ngoại lệ công nợ.
    /// Mã lưu trong CSDL giữ nguyên tiếng Anh; chỉ hiển thị qua lớp này.
    /// </summary>
    public static class DebtExceptionLabels
    {
        public static string TypeLabel(string? type) => type switch
        {
            DebtExceptionTypes.FinalAmountZero => "FinalAmount = 0",
            DebtExceptionTypes.FinalAmountNegative => "FinalAmount âm",
            DebtExceptionTypes.PaymentDataInvalid => "Dữ liệu thanh toán lỗi",
            DebtExceptionTypes.ReconciliationMismatch => "Đối soát không khớp",
            _ => type ?? ""
        };

        public static string StatusLabel(string? status) => status switch
        {
            DebtExceptionStatuses.Pending => "Chờ xử lý",
            DebtExceptionStatuses.Reviewed => "Đã xem xét",
            DebtExceptionStatuses.Resolved => "Đã giải quyết",
            _ => status ?? ""
        };
    }
}
