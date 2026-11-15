namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Quy tắc thuần cho báo cáo công nợ — tách ra để unit test được
    /// mà không cần DbContext.
    /// </summary>
    public static class DebtReportRules
    {
        /// <summary>Khoảng ngày hợp lệ: có thể thiếu một đầu; nếu có cả hai thì Từ ngày không được sau Đến ngày (so theo ngày).</summary>
        public static bool IsValidDateRange(DateTime? startDate, DateTime? endDate)
        {
            if (!startDate.HasValue || !endDate.HasValue)
                return true;
            return startDate.Value.Date <= endDate.Value.Date;
        }

        /// <summary>
        /// Khoảng tuổi nợ theo ngày (so sánh ở mức ngày, bỏ qua giờ):
        /// 0 = chưa đến hạn, 1 = quá hạn 1–30 ngày, 2 = 31–60 ngày, 3 = trên 60 ngày.
        /// </summary>
        public static int AgingBucketIndex(DateTime asOfDate, DateTime dueDate)
        {
            var daysOverdue = (asOfDate.Date - dueDate.Date).Days;
            if (daysOverdue <= 0)
                return 0;
            if (daysOverdue <= 30)
                return 1;
            if (daysOverdue <= 60)
                return 2;
            return 3;
        }
    }
}
