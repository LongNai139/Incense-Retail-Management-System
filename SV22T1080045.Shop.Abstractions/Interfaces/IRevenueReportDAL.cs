using SV22T1080045.Shop.Abstractions.Models.Reports;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Abstractions.Interfaces
{
    public interface IRevenueReportDAL
    {
        /// <param name="asOfExclusive">Mốc loại trừ: chỉ tính doanh thu có InvoicedAt &lt; mốc này (chặn dữ liệu tương lai).</param>
        RevenueReportData GetRevenueReport(DateTime start, DateTime end, DateTime previousStart, DateTime previousEnd, DateTime asOfExclusive);
        List<DailyDeliveryTotal> GetDailyDeliveryTotals(int year, DateTime asOfExclusive);
        List<OrderRevenueReportRow> GetDeliveredOrders(DateTime start, DateTime end, DateTime asOfExclusive);
        /// <param name="asOfExclusive">Chỉ trả năm có InvoicedAt &lt; mốc này (chặn năm tương lai).</param>
        List<int> GetDeliveryYears(DateTime asOfExclusive);
        /// <summary>Tiền thực thu theo ngày trong [start, end): COD verified + phiếu thu Active + đơn online đã trả.</summary>
        List<DailyCollectionTotal> GetDailyCollections(DateTime start, DateTime end);
        /// <summary>Tổng doanh thu đã ghi nhận và tổng tiền đã thu trước mốc <paramref name="before"/> (phục vụ số dư đầu kỳ).</summary>
        (decimal RevenueBefore, decimal CollectedBefore) GetLedgerTotalsBefore(DateTime before);
        /// <summary>Tổng doanh thu theo năm (ngày xuất hóa đơn) cho mọi năm có dữ liệu, chỉ tính InvoicedAt &lt; asOfExclusive.</summary>
        List<YearlyDeliveryTotal> GetYearlyDeliveryTotals(DateTime asOfExclusive);
        List<RevenueTarget> GetRevenueTargets();
        /// <summary>Tạo hoặc cập nhật mục tiêu theo khóa (PeriodType, Year, Period).</summary>
        void SaveRevenueTarget(RevenueTarget target);
        void DeleteRevenueTarget(int id);
        /// <summary>Ghi chú thủ công trên sổ doanh thu trong [start, end).</summary>
        List<RevenueLedgerNote> GetRevenueLedgerNotes(DateTime start, DateTime end);
        /// <summary>Tạo hoặc cập nhật ghi chú theo NoteDate (một ngày một ghi chú).</summary>
        void SaveRevenueLedgerNote(RevenueLedgerNote note);
        /// <summary>Xóa mềm ghi chú theo NoteDate.</summary>
        void DeleteRevenueLedgerNote(DateTime noteDate);
    }
}
