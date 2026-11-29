using SV22T1080045.Shop.Abstractions.Models.Reports;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface IRevenueReportService
    {
        RevenueReportData GetRevenueReport(string? period, DateTime? date);
        /// <summary>Báo cáo doanh thu cho một khoảng ngày bất kỳ (end loại trừ).
        /// Kỳ so sánh = cùng độ dài, kết thúc ngay trước start — khớp GetRevenueReport.</summary>
        RevenueReportData GetRevenueReportForRange(DateTime start, DateTime end);
        /// <summary>Sổ doanh thu–thu tiền theo ngày cho khoảng của <paramref name="report"/>.
        /// Tái dùng DeliveredOrderRows đã truy vấn — không query lại đơn giao.</summary>
        RevenueLedgerData BuildRevenueLedger(RevenueReportData report);
        RevenueLedgerPageData GetRevenueLedgerYear(int? year, DateTime? date);
        IReadOnlyList<int> GetRevenueYears();
        /// <summary>Doanh thu theo từng giờ (0-23) của một ngày — trang vận hành so sánh hôm nay vs cùng khung giờ hôm qua.</summary>
        List<HourlyRevenueTotal> GetHourlyRevenueTotals(DateTime date);
        /// <summary>Dashboard tổng hợp doanh thu một năm: KPI + 4 chuỗi (ngày/tháng/quý/năm)
        /// kèm mục tiêu KPI và cùng kỳ năm trước. Doanh thu theo ngày xuất hóa đơn.</summary>
        RevenueDashboardData GetRevenueDashboard(int year);
        List<RevenueTarget> GetRevenueTargets();
        /// <summary>Lưu mục tiêu (tạo mới hoặc cập nhật theo PeriodType/Year/Period).</summary>
        (bool Success, string Message) SaveRevenueTarget(RevenueTarget target);
        (bool Success, string Message) DeleteRevenueTarget(int id);
        /// <summary>Lưu/xóa ghi chú thủ công trên sổ doanh thu theo ngày.
        /// Note rỗng = xóa ghi chú ngày đó.</summary>
        (bool Success, string Message) SaveRevenueLedgerNote(DateTime date, string? note, int staffId);
        DeliveryHierarchyData GetDeliveryHierarchy(int? year, int? quarter, int? month, int? day);
        byte[] ExportRevenueReportCsv(string? period, DateTime? date);
        byte[] ExportRevenueReportRangeCsv(DateTime start, DateTime end);
        string BuildRevenueReportFileName(string? period, DateTime? date);
        string BuildRevenueReportRangeFileName(DateTime start, DateTime end);
    }
}
