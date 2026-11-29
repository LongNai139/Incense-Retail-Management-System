namespace SV22T1080045.Shop.Abstractions.Models.Reports
{
    public class RevenueReportData
    {
        public string Period { get; set; } = "day";
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public RevenueReportSummary Summary { get; set; } = new();
        public List<RevenueReportPoint> RevenuePoints { get; set; } = new();
        public List<ProductRevenueReportRow> ProductRows { get; set; } = new();
        public List<CustomerRevenueReportRow> CustomerRows { get; set; } = new();
        /// <summary>Tổng hợp doanh thu theo đối tác (đơn có PartnerId).</summary>
        public List<PartnerRevenueReportRow> PartnerRows { get; set; } = new();
        public List<OrderRevenueReportRow> OrderRows { get; set; } = new();
        // Đơn đủ điều kiện ghi nhận doanh thu (Completed + InvoicedAt trong kỳ)
        public List<OrderRevenueReportRow> DeliveredOrderRows { get; set; } = new();
    }

    public class RevenueReportSummary
    {
        public decimal Revenue { get; set; }
        public decimal TotalRevenue { get; set; } // Tổng doanh thu mọi thời gian
        public decimal PreviousRevenue { get; set; }
        public int OrderCount { get; set; }
        public int CompletedOrderCount { get; set; }
        public int NewCustomerCount { get; set; }
        public int GuestOrderCount { get; set; }
        /// <summary>Số đơn thuộc đối tác (PartnerId IS NOT NULL) trong kỳ.</summary>
        public int PartnerOrderCount { get; set; }
        /// <summary>Doanh thu ghi nhận từ đơn đối tác trong kỳ.</summary>
        public decimal PartnerRevenue { get; set; }
        public decimal AverageOrderValue => OrderCount == 0 ? 0 : Revenue / OrderCount;
        public decimal RevenueChangePercent => PreviousRevenue == 0
            ? (Revenue > 0 ? 100 : 0)
            : (Revenue - PreviousRevenue) / PreviousRevenue * 100;
    }

    public class RevenueReportPoint
    {
        public string Label { get; set; } = "";
        public decimal Revenue { get; set; }
        public int OrderCount { get; set; }
        public decimal PercentOfMax { get; set; }
    }

    public class ProductRevenueReportRow
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public int Quantity { get; set; }
        /// <summary>Giá trị dòng hàng = SUM(Quantity × UnitPrice), CHƯA trừ giảm giá/voucher cấp đơn — không phải doanh thu ghi nhận.</summary>
        public decimal LineValue { get; set; }
        public int OrderCount { get; set; }
    }

    /// <summary>Phân loại đơn trong báo cáo: Guest (không customer, không partner), Customer, Partner.</summary>
    public static class OrderCustomerTypes
    {
        public const int Guest = 0;
        public const int Customer = 1;
        public const int Partner = 2;
    }

    public class CustomerRevenueReportRow
    {
        public int CustomerId { get; set; }
        /// <summary>OrderCustomerTypes: Guest / Customer / Partner.</summary>
        public int CustomerType { get; set; } = OrderCustomerTypes.Guest;
        public int? PartnerId { get; set; }
        public string CustomerName { get; set; } = "";
        public string Phone { get; set; } = "";
        public int OrderCount { get; set; }
        public decimal Revenue { get; set; }
    }

    /// <summary>Tổng hợp doanh thu của một đối tác trong kỳ báo cáo.</summary>
    public class PartnerRevenueReportRow
    {
        public int PartnerId { get; set; }
        public string PartnerCode { get; set; } = "";
        public string PartnerName { get; set; } = "";
        public int OrderCount { get; set; }
        public decimal Revenue { get; set; }
    }

    public class OrderRevenueReportRow
    {
        public int OrderId { get; set; }
        public string OrderCode => $"#TH{OrderId:D6}";
        public DateTime OrderDate { get; set; }
        /// <summary>Ngày ghi nhận doanh thu = ngày xuất hóa đơn (InvoicedAt).</summary>
        public DateTime? InvoicedAt { get; set; }
        public string? DeliveredByName { get; set; }
        /// <summary>OrderCustomerTypes: Guest / Customer / Partner.</summary>
        public int CustomerType { get; set; } = OrderCustomerTypes.Guest;
        public int? PartnerId { get; set; }
        public string CustomerName { get; set; } = "";
        public string CustomerPhone { get; set; } = "";
        public int Status { get; set; }
        public int ItemCount { get; set; }
        public decimal TotalAmount { get; set; }
        /// <summary>Ghi chú trên đơn hàng — hiển thị ở cột Ghi chú của sổ doanh thu.</summary>
        public string? Note { get; set; }
    }

    /// <summary>Tổng hợp doanh thu theo ngày xuất hóa đơn (InvoicedAt) trong một năm.</summary>
    public class DailyDeliveryTotal
    {
        public DateTime Date { get; set; }
        public decimal Revenue { get; set; }
        public int OrderCount { get; set; }
    }

    /// <summary>Tiền thực thu trong một ngày: COD đã xác minh + phiếu thu khách + đơn online đã trả.</summary>
    public class DailyCollectionTotal
    {
        public DateTime Date { get; set; }
        public decimal Amount { get; set; }
    }

    /// <summary>Một dòng sổ doanh thu–thu tiền theo ngày (theo mẫu sheet "Công ty" trong sổ Excel).</summary>
    public class RevenueLedgerRow
    {
        public DateTime Date { get; set; }
        public int OrderCount { get; set; }
        /// <summary>Doanh thu ghi nhận trong ngày (đơn Hoàn thành theo InvoicedAt).</summary>
        public decimal Revenue { get; set; }
        /// <summary>Tiền thực thu trong ngày.</summary>
        public decimal Collected { get; set; }
        /// <summary>Phải thu đầu kỳ = số dư cộng dồn trước ngày này.</summary>
        public decimal OpeningBalance { get; set; }
        /// <summary>Phải thu cuối kỳ = OpeningBalance + Revenue − Collected.</summary>
        public decimal ClosingBalance { get; set; }

        /// <summary>Diễn giải theo công thức sheet Excel: "Bán ra, Thu vào" / "Bán ra" / "Thu vào".</summary>
        public string Explanation => Revenue > 0 && Collected > 0 ? "Bán ra, Thu vào"
            : Revenue > 0 ? "Bán ra"
            : Collected > 0 ? "Thu vào"
            : "";
    }

    /// <summary>Sổ doanh thu–thu tiền theo ngày cho một khoảng [StartDate, EndDate).</summary>
    public class RevenueLedgerData
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public List<RevenueLedgerRow> Rows { get; set; } = new();
        /// <summary>Dòng phân cấp cho bảng (header tháng/quý + ngày + ghi chú).</summary>
        public List<RevenueLedgerEntry> Entries { get; set; } = new();
    }

    /// <summary>Loại dòng trong sổ doanh thu phân cấp (theo mẫu sheet Excel).</summary>
    public static class RevenueLedgerEntryKinds
    {
        public const int Day = 0;
        public const int Month = 1;
        public const int Quarter = 2;
    }

    /// <summary>Tô màu dòng ngày trên sổ (theo mẫu sheet Excel):
    /// Chủ nhật nghỉ = xanh nhạt; lễ/ngày có ghi chú không bán = hồng nhạt;
    /// lễ có ghi chú nhưng vẫn bán = xanh lá nhạt.</summary>
    public static class RevenueLedgerDayStyles
    {
        public const int Normal = 0;
        public const int SundayRest = 1;
        public const int HolidayRest = 2;
        public const int HolidayOpen = 3;
    }

    /// <summary>
    /// Một dòng trong sổ phân cấp: ngày thường, hoặc dòng tổng theo tháng/quý
    /// (chữ đậm, màu theo cấp — mô phỏng sheet Excel).
    /// </summary>
    public class RevenueLedgerEntry
    {
        public int Kind { get; set; } = RevenueLedgerEntryKinds.Day;
        /// <summary>Kiểu tô màu cho dòng ngày (RevenueLedgerDayStyles); dòng tổng tháng/quý bỏ qua.</summary>
        public int DayStyle { get; set; } = RevenueLedgerDayStyles.Normal;
        /// <summary>Ngày của dòng ngày; ngày đầu kỳ của dòng tổng tháng/quý.</summary>
        public DateTime Date { get; set; }
        /// <summary>Nhãn hiển thị: "15/11/2026", "Tháng 11/2026", "Quý 4/2026".</summary>
        public string Label { get; set; } = "";
        public int OrderCount { get; set; }
        public decimal Revenue { get; set; }
        public decimal Collected { get; set; }
        public decimal OpeningBalance { get; set; }
        public decimal ClosingBalance { get; set; }
        /// <summary>Ghi chú thủ công theo ngày do người dùng nhập (chỉ dòng Kind=Day).</summary>
        public string? ManualNote { get; set; }
        /// <summary>Ghi chú hiển thị: ManualNote, hoặc note mặc định Chủ nhật (chỉ dòng Kind=Day).</summary>
        public string? Note { get; set; }
        /// <summary>Ghi chú lấy từ các đơn trong ngày (chỉ dòng Kind=Day).</summary>
        public string? OrderNotes { get; set; }
    }

    /// <summary>Một nút trong phân cấp Năm → Quý → Tháng → Ngày.</summary>
    public class DeliveryBucket
    {
        public int Year { get; set; }
        public int? Quarter { get; set; }
        public int? Month { get; set; }
        public int? Day { get; set; }
        public string Label { get; set; } = "";
        public decimal Revenue { get; set; }
        public int OrderCount { get; set; }
    }

    /// <summary>Trang sổ doanh thu cả năm theo mẫu sheet Excel "Công ty":
    /// ledger phân cấp + đơn hàng của ngày đang chọn (nếu có).</summary>
    public class RevenueLedgerPageData
    {
        public int Year { get; set; }
        public List<int> AvailableYears { get; set; } = new();
        public RevenueLedgerData Ledger { get; set; } = new();
        /// <summary>Ngày đang xem chi tiết đơn hàng (null = không chọn).</summary>
        public DateTime? SelectedDate { get; set; }
        public List<OrderRevenueReportRow> DayOrders { get; set; } = new();
    }

    /// <summary>Dữ liệu cho báo cáo phân cấp doanh thu theo ngày xuất hóa đơn.</summary>
    public class DeliveryHierarchyData
    {
        public int Year { get; set; }
        public int? Quarter { get; set; }
        public int? Month { get; set; }
        public int? Day { get; set; }
        public List<int> AvailableYears { get; set; } = new();
        public DeliveryBucket YearTotal { get; set; } = new();
        public List<DeliveryBucket> Quarters { get; set; } = new();
        public List<DeliveryBucket> Months { get; set; } = new();
        public List<DeliveryBucket> Days { get; set; } = new();
        public List<OrderRevenueReportRow> Orders { get; set; } = new();
    }

    /// <summary>Doanh thu ghi nhận trong một giờ cụ thể của một ngày (InvoicedAt).</summary>
    public class HourlyRevenueTotal
    {
        public int Hour { get; set; }
        public decimal Revenue { get; set; }
        public int OrderCount { get; set; }
    }

    /// <summary>Tổng doanh thu của một năm (ngày xuất hóa đơn).</summary>
    public class YearlyDeliveryTotal
    {
        public int Year { get; set; }
        public decimal Revenue { get; set; }
        public int OrderCount { get; set; }
    }

    /// <summary>Một chuỗi số liệu cho biểu đồ dashboard: labels + actual/target/lastYear.</summary>
    public class RevenueDashboardSeries
    {
        public List<string> Labels { get; set; } = new();
        public List<decimal> Actual { get; set; } = new();
        public List<decimal?> Target { get; set; } = new();
        public List<decimal> LastYear { get; set; } = new();
    }

    /// <summary>Khối KPI trên dashboard tổng hợp (một năm báo cáo).</summary>
    public class RevenueDashboardKpis
    {
        public decimal YearTotal { get; set; }
        public decimal PreviousYearTotal { get; set; }
        public decimal? YearGrowthPct { get; set; }
        public decimal? YearTarget { get; set; }
        public decimal? YearTargetPct { get; set; }

        public int Quarter { get; set; }
        public decimal QuarterTotal { get; set; }
        public decimal PreviousQuarterTotal { get; set; }
        public decimal? QuarterGrowthPct { get; set; }
        public decimal? QuarterTarget { get; set; }
        public decimal? QuarterTargetPct { get; set; }

        public int Month { get; set; }
        public decimal MonthTotal { get; set; }
        public decimal? MonthTarget { get; set; }
        public decimal? MonthTargetPct { get; set; }
        public decimal MonthLastYearTotal { get; set; }
        public decimal? MonthYoYPct { get; set; }

        public decimal DayAverage30 { get; set; }
        public decimal? DayAverageLastYear { get; set; }
        public decimal? DayGrowthPct { get; set; }
        public decimal DayPeak { get; set; }
        public string DayPeakLabel { get; set; } = "";
    }

    /// <summary>Dữ liệu trang "Báo cáo doanh thu tổng hợp" cho một năm.</summary>
    public class RevenueDashboardData
    {
        public int Year { get; set; }
        public List<int> AvailableYears { get; set; } = new();
        public RevenueDashboardKpis Kpis { get; set; } = new();
        public RevenueDashboardSeries Daily { get; set; } = new();
        public RevenueDashboardSeries Monthly { get; set; } = new();
        public RevenueDashboardSeries Quarterly { get; set; } = new();
        public RevenueDashboardSeries Yearly { get; set; } = new();
    }
}
