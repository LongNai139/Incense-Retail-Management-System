using System.Globalization;
using System.Text;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Reports;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.Common.Helpers;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class RevenueReportService : IRevenueReportService
    {
        private readonly IRevenueReportDAL _revenueReportDAL;

        public RevenueReportService(IRevenueReportDAL revenueReportDAL)
        {
            _revenueReportDAL = revenueReportDAL;
        }

        public RevenueReportData GetRevenueReport(string? period, DateTime? date)
        {
            var normalizedPeriod = NormalizePeriod(period);
            var selectedDate = (date ?? BusinessTime.Today).Date;
            var range = ResolveRange(normalizedPeriod, selectedDate);
            var previousStart = range.Start - (range.End - range.Start);

            var report = _revenueReportDAL.GetRevenueReport(range.Start, range.End, previousStart, range.Start, BusinessTime.TomorrowExclusive);
            report.Period = normalizedPeriod;
            report.StartDate = range.Start;
            report.EndDate = range.End;
            report.RevenuePoints = BuildRevenuePoints(report.DeliveredOrderRows, range.Start, range.End, normalizedPeriod);

            return report;
        }

        /// <summary>Báo cáo doanh thu cho khoảng ngày bất kỳ — dùng cho bộ lọc
        /// Năm/Quý/Tháng/Ngày trên Tổng quan. end là mốc loại trừ (giống ResolveRange).</summary>
        public RevenueReportData GetRevenueReportForRange(DateTime start, DateTime end)
        {
            var rangeStart = start.Date;
            var rangeEnd = end.Date;
            if (rangeEnd <= rangeStart)
                rangeEnd = rangeStart.AddDays(1);
            var span = rangeEnd - rangeStart;
            var previousStart = rangeStart - span;

            var report = _revenueReportDAL.GetRevenueReport(rangeStart, rangeEnd, previousStart, rangeStart, BusinessTime.TomorrowExclusive);
            report.Period = "range";
            report.StartDate = rangeStart;
            report.EndDate = rangeEnd;
            report.RevenuePoints = BuildRangePoints(report.DeliveredOrderRows, rangeStart, rangeEnd);
            return report;
        }

        /// <summary>Doanh thu theo giờ của một ngày (InvoicedAt), 24 khung 0-23.</summary>
        public List<HourlyRevenueTotal> GetHourlyRevenueTotals(DateTime date)
        {
            var day = date.Date;
            var orders = _revenueReportDAL.GetDeliveredOrders(day, day.AddDays(1), BusinessTime.TomorrowExclusive);
            var result = new List<HourlyRevenueTotal>(24);
            for (var h = 0; h < 24; h++)
            {
                var hourStart = day.AddHours(h);
                var hourEnd = hourStart.AddHours(1);
                var bucket = orders.Where(o => o.InvoicedAt >= hourStart && o.InvoicedAt < hourEnd).ToList();
                result.Add(new HourlyRevenueTotal
                {
                    Hour = h,
                    Revenue = bucket.Sum(o => o.TotalAmount),
                    OrderCount = bucket.Count
                });
            }
            return result;
        }

        public IReadOnlyList<int> GetRevenueYears() => _revenueReportDAL.GetDeliveryYears(BusinessTime.TomorrowExclusive);

        /// <summary>
        /// Dashboard tổng hợp một năm: KPI (năm/quý/tháng/TB 30 ngày) + chuỗi
        /// ngày/tháng/quý/năm với mục tiêu KPI và cùng kỳ năm trước.
        /// "Kỳ hiện tại" = hôm nay kẹp trong năm đang xem (năm cũ → 31/12, năm tới → 01/01).
        /// </summary>
        public RevenueDashboardData GetRevenueDashboard(int year)
        {
            var culture = CultureInfo.GetCultureInfo("vi-VN");
            var today = BusinessTime.Today;
            var effective = today < new DateTime(year, 1, 1) ? new DateTime(year, 1, 1)
                : today > new DateTime(year, 12, 31) ? new DateTime(year, 12, 31)
                : today;

            var daily = _revenueReportDAL.GetDailyDeliveryTotals(year, BusinessTime.TomorrowExclusive);
            var prevDaily = _revenueReportDAL.GetDailyDeliveryTotals(year - 1, BusinessTime.TomorrowExclusive);
            var byDate = daily.ToDictionary(t => t.Date.Date);
            var prevByDate = prevDaily.ToDictionary(t => t.Date.Date);

            var targets = _revenueReportDAL.GetRevenueTargets()
                .GroupBy(t => (t.PeriodType, t.Year, t.Period))
                .ToDictionary(g => g.Key, g => g.First().TargetAmount);
            decimal? TargetOf(int type, int y, int period) =>
                targets.TryGetValue((type, y, period), out var amount) ? amount : null;

            var data = new RevenueDashboardData { Year = year };
            data.AvailableYears = _revenueReportDAL.GetDeliveryYears(BusinessTime.TomorrowExclusive)
                .Append(year).Distinct().OrderByDescending(y => y).ToList();

            // --- Chuỗi tháng ---
            for (var m = 1; m <= 12; m++)
            {
                var monthItems = daily.Where(t => t.Date.Month == m);
                var prevMonthItems = prevDaily.Where(t => t.Date.Month == m);
                data.Monthly.Labels.Add($"T{m}");
                data.Monthly.Actual.Add(monthItems.Sum(t => t.Revenue));
                data.Monthly.Target.Add(TargetOf(RevenueTargetPeriodTypes.Month, year, m));
                data.Monthly.LastYear.Add(prevMonthItems.Sum(t => t.Revenue));
            }

            // --- Chuỗi quý ---
            for (var q = 1; q <= 4; q++)
            {
                var months = Enumerable.Range((q - 1) * 3 + 1, 3);
                data.Quarterly.Labels.Add($"Q{q}");
                data.Quarterly.Actual.Add(daily.Where(t => months.Contains(t.Date.Month)).Sum(t => t.Revenue));
                data.Quarterly.Target.Add(TargetOf(RevenueTargetPeriodTypes.Quarter, year, q));
                data.Quarterly.LastYear.Add(prevDaily.Where(t => months.Contains(t.Date.Month)).Sum(t => t.Revenue));
            }

            // --- Chuỗi năm: 5 năm kết thúc tại năm đang xem ---
            var yearlyTotals = _revenueReportDAL.GetYearlyDeliveryTotals(BusinessTime.TomorrowExclusive)
                .ToDictionary(t => t.Year);
            var yearTargets = _revenueReportDAL.GetRevenueTargets()
                .Where(t => t.PeriodType == RevenueTargetPeriodTypes.Year)
                .ToDictionary(t => t.Year, t => t.TargetAmount);
            for (var y = year - 4; y <= year; y++)
            {
                data.Yearly.Labels.Add(y.ToString());
                data.Yearly.Actual.Add(yearlyTotals.TryGetValue(y, out var yt) ? yt.Revenue : 0m);
                data.Yearly.Target.Add(yearTargets.TryGetValue(y, out var target) ? target : (decimal?)null);
                data.Yearly.LastYear.Add(y - 1 >= year - 4 && yearlyTotals.TryGetValue(y - 1, out var pyt) ? pyt.Revenue : 0m);
            }

            // --- Chuỗi ngày: 30 ngày gần nhất trong năm đang xem ---
            var dayEnd = effective.Date;
            var dayStart = dayEnd.AddDays(-29);
            for (var d = dayStart; d <= dayEnd; d = d.AddDays(1))
            {
                var ly = d.AddYears(-1); // an toàn với 29/2 năm nhuận
                data.Daily.Labels.Add(d.ToString("dd/MM", culture));
                data.Daily.Actual.Add(byDate.TryGetValue(d, out var t) ? t.Revenue : 0m);
                var monthTarget = TargetOf(RevenueTargetPeriodTypes.Month, d.Year, d.Month);
                data.Daily.Target.Add(monthTarget.HasValue
                    ? monthTarget.Value / DateTime.DaysInMonth(d.Year, d.Month)
                    : null);
                data.Daily.LastYear.Add(prevByDate.TryGetValue(ly, out var pt) ? pt.Revenue : 0m);
            }

            // --- KPI ---
            var kpis = data.Kpis;
            // So sánh cùng độ dài: kỳ chưa kết thúc chỉ so phần đã trôi qua
            // với cùng khoảng ngày của kỳ trước (tránh Q4 so với Q3 đủ quý).
            var yearStart = new DateTime(year, 1, 1);
            var effectiveEnd = effective.Date.AddDays(1); // [start, end) gồm cả hôm nay
            bool InRange(DateTime d, DateTime s, DateTime e) => d >= s && d < e;

            kpis.YearTotal = daily.Where(t => t.Date.Date < effectiveEnd).Sum(t => t.Revenue);
            var prevYearStart = yearStart.AddYears(-1);
            kpis.PreviousYearTotal = prevDaily
                .Where(t => InRange(t.Date.Date, prevYearStart, prevYearStart.AddDays((effectiveEnd - yearStart).Days)))
                .Sum(t => t.Revenue);
            kpis.YearGrowthPct = GrowthPct(kpis.YearTotal, kpis.PreviousYearTotal);
            kpis.YearTarget = TargetOf(RevenueTargetPeriodTypes.Year, year, 0);
            kpis.YearTargetPct = TargetPct(kpis.YearTotal, kpis.YearTarget);

            kpis.Quarter = (effective.Month - 1) / 3 + 1;
            var qStart = new DateTime(year, (kpis.Quarter - 1) * 3 + 1, 1);
            var qEnd = qStart.AddMonths(3) < effectiveEnd ? qStart.AddMonths(3) : effectiveEnd;
            kpis.QuarterTotal = daily.Where(t => InRange(t.Date.Date, qStart, qEnd)).Sum(t => t.Revenue);
            var prevQStart = qStart.AddMonths(-3);
            var prevQEnd = prevQStart.AddDays((qEnd - qStart).Days);
            kpis.PreviousQuarterTotal = (prevQStart.Year == year - 1 ? prevDaily : daily)
                .Where(t => InRange(t.Date.Date, prevQStart, prevQEnd)).Sum(t => t.Revenue);
            kpis.QuarterGrowthPct = GrowthPct(kpis.QuarterTotal, kpis.PreviousQuarterTotal);
            kpis.QuarterTarget = TargetOf(RevenueTargetPeriodTypes.Quarter, year, kpis.Quarter);
            kpis.QuarterTargetPct = TargetPct(kpis.QuarterTotal, kpis.QuarterTarget);

            kpis.Month = effective.Month;
            var mStart = new DateTime(year, kpis.Month, 1);
            var mEnd = mStart.AddMonths(1) < effectiveEnd ? mStart.AddMonths(1) : effectiveEnd;
            kpis.MonthTotal = daily.Where(t => InRange(t.Date.Date, mStart, mEnd)).Sum(t => t.Revenue);
            kpis.MonthTarget = TargetOf(RevenueTargetPeriodTypes.Month, year, kpis.Month);
            kpis.MonthTargetPct = TargetPct(kpis.MonthTotal, kpis.MonthTarget);
            var prevMStart = mStart.AddYears(-1);
            kpis.MonthLastYearTotal = prevDaily
                .Where(t => InRange(t.Date.Date, prevMStart, prevMStart.AddDays((mEnd - mStart).Days)))
                .Sum(t => t.Revenue);
            kpis.MonthYoYPct = GrowthPct(kpis.MonthTotal, kpis.MonthLastYearTotal);

            kpis.DayAverage30 = data.Daily.Actual.Average();
            kpis.DayAverageLastYear = data.Daily.LastYear.Average();
            kpis.DayGrowthPct = GrowthPct(kpis.DayAverage30, kpis.DayAverageLastYear ?? 0m);
            var peakIndex = 0;
            for (var i = 1; i < data.Daily.Actual.Count; i++)
                if (data.Daily.Actual[i] > data.Daily.Actual[peakIndex]) peakIndex = i;
            kpis.DayPeak = data.Daily.Actual[peakIndex];
            kpis.DayPeakLabel = data.Daily.Labels[peakIndex];

            return data;
        }

        private static decimal? GrowthPct(decimal current, decimal previous)
        {
            if (previous > 0) return (current - previous) / previous * 100m;
            return null; // kỳ trước = 0 → không suy ra % (hiển thị "Mới"/"—")
        }

        private static decimal? TargetPct(decimal actual, decimal? target) =>
            target is > 0 ? actual / target.Value * 100m : null;

        public List<RevenueTarget> GetRevenueTargets() => _revenueReportDAL.GetRevenueTargets();

        public (bool Success, string Message) SaveRevenueTarget(RevenueTarget target)
        {
            var periodOk = target.PeriodType switch
            {
                RevenueTargetPeriodTypes.Month => target.Period is >= 1 and <= 12,
                RevenueTargetPeriodTypes.Quarter => target.Period is >= 1 and <= 4,
                RevenueTargetPeriodTypes.Year => target.Period == 0,
                _ => false
            };
            if (!periodOk || target.Year is < 2000 or > 2100 || target.TargetAmount <= 0)
                return (false, "Kỳ mục tiêu hoặc số tiền không hợp lệ.");

            _revenueReportDAL.SaveRevenueTarget(target);
            return (true, "Đã lưu mục tiêu doanh thu.");
        }

        public (bool Success, string Message) DeleteRevenueTarget(int id)
        {
            if (id <= 0) return (false, "Mục tiêu không hợp lệ.");
            _revenueReportDAL.DeleteRevenueTarget(id);
            return (true, "Đã xóa mục tiêu.");
        }

        /// <summary>
        /// Sổ doanh thu–thu tiền theo ngày, theo mẫu sheet "Công ty" trong sổ Excel:
        /// mỗi ngày ghi DT bán ra (đơn Hoàn thành theo InvoicedAt), Đã thu (tiền thực
        /// thu), và Phải thu đầu/cuối kỳ cộng dồn (đầu kỳ = lũy kế trước start).
        /// </summary>
        public RevenueLedgerData BuildRevenueLedger(RevenueReportData report)
        {
            var start = report.StartDate.Date;
            var end = report.EndDate.Date;
            var todayExclusive = BusinessTime.TomorrowExclusive.Date;
            if (end > todayExclusive) end = todayExclusive;
            if (start >= end) end = start.AddDays(1);

            var collections = _revenueReportDAL.GetDailyCollections(start, end)
                .GroupBy(c => c.Date.Date)
                .ToDictionary(g => g.Key, g => g.Sum(c => c.Amount));
            var (revenueBefore, collectedBefore) = _revenueReportDAL.GetLedgerTotalsBefore(start);

            var deliveredByDay = report.DeliveredOrderRows
                .Where(o => o.InvoicedAt.HasValue)
                .GroupBy(o => o.InvoicedAt!.Value.Date)
                .ToDictionary(g => g.Key, g => g.ToList());

            var notes = _revenueReportDAL.GetRevenueLedgerNotes(start, end)
                .GroupBy(n => n.NoteDate.Date)
                .ToDictionary(g => g.Key, g => g.First().Note ?? "");

            var rows = new List<RevenueLedgerRow>();
            var orderNotes = new Dictionary<DateTime, string>();
            var balance = revenueBefore - collectedBefore;
            for (var day = start; day < end; day = day.AddDays(1))
            {
                var orders = deliveredByDay.TryGetValue(day, out var list) ? list : null;
                var revenue = orders?.Sum(o => o.TotalAmount) ?? 0m;
                var collected = collections.TryGetValue(day, out var amount) ? amount : 0m;

                var dayNotes = orders?
                    .Select(o => o.Note?.Trim())
                    .Where(n => !string.IsNullOrEmpty(n))
                    .Distinct()
                    .ToList();
                if (dayNotes is { Count: > 0 })
                    orderNotes[day] = string.Join("; ", dayNotes);

                var opening = balance;
                balance += revenue - collected;
                rows.Add(new RevenueLedgerRow
                {
                    Date = day,
                    OrderCount = orders?.Count ?? 0,
                    Revenue = revenue,
                    Collected = collected,
                    OpeningBalance = opening,
                    ClosingBalance = balance
                });
            }

            return new RevenueLedgerData
            {
                StartDate = start,
                EndDate = end,
                Rows = rows,
                Entries = BuildLedgerEntries(rows, notes, orderNotes, start, end)
            };
        }

        /// <summary>
        /// Dựng dòng phân cấp cho bảng sổ: header tổng tháng (khi kỳ &gt; 1 ngày),
        /// header tổng quý (khi kỳ &gt; ~2 tháng), rồi các dòng ngày kèm ghi chú.
        /// Số dư đầu/cuối của dòng tổng = đầu/cuối của ngày đầu/cuối trong nhóm.
        /// </summary>
        private static List<RevenueLedgerEntry> BuildLedgerEntries(
            List<RevenueLedgerRow> rows, Dictionary<DateTime, string> notes,
            Dictionary<DateTime, string> orderNotes, DateTime start, DateTime end)
        {
            var culture = CultureInfo.GetCultureInfo("vi-VN");
            var entries = new List<RevenueLedgerEntry>();
            var showMonths = (end - start).Days > 1;
            var showQuarters = (end - start).Days > 62;

            RevenueLedgerEntry MakeEntry(int kind, List<RevenueLedgerRow> group, string label)
            {
                var ordered = group.OrderBy(r => r.Date).ToList();
                return new RevenueLedgerEntry
                {
                    Kind = kind,
                    Date = ordered[0].Date,
                    Label = label,
                    OrderCount = ordered.Sum(r => r.OrderCount),
                    Revenue = ordered.Sum(r => r.Revenue),
                    Collected = ordered.Sum(r => r.Collected),
                    OpeningBalance = ordered[0].OpeningBalance,
                    ClosingBalance = ordered[^1].ClosingBalance
                };
            }

            // Thứ tự theo mẫu Excel: các ngày của tháng → dòng tổng tháng →
            // (hết quý) dòng tổng quý. Header tháng/quý do view tự sinh từ ngày.
            foreach (var monthGroup in rows.GroupBy(r => new { r.Date.Year, r.Date.Month })
                         .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month))
            {
                var monthRows = monthGroup.OrderBy(r => r.Date).ToList();
                var quarter = (monthGroup.Key.Month - 1) / 3 + 1;

                foreach (var row in monthRows)
                {
                    var manualNote = notes.TryGetValue(row.Date, out var note) && !string.IsNullOrWhiteSpace(note)
                        ? note : null;
                    // Tô màu theo mẫu Excel: Chủ nhật không bán = xanh nhạt;
                    // ngày có ghi chú: không bán = hồng nhạt, vẫn bán = xanh lá nhạt.
                    var open = row.OrderCount > 0 || row.Revenue > 0;
                    var dayStyle = row.Date.DayOfWeek == DayOfWeek.Sunday && !open
                        ? RevenueLedgerDayStyles.SundayRest
                        : manualNote != null
                            ? (open ? RevenueLedgerDayStyles.HolidayOpen : RevenueLedgerDayStyles.HolidayRest)
                            : RevenueLedgerDayStyles.Normal;
                    entries.Add(new RevenueLedgerEntry
                    {
                        Kind = RevenueLedgerEntryKinds.Day,
                        DayStyle = dayStyle,
                        Date = row.Date,
                        Label = row.Date.ToString("dd/MM/yyyy", culture),
                        OrderCount = row.OrderCount,
                        Revenue = row.Revenue,
                        Collected = row.Collected,
                        OpeningBalance = row.OpeningBalance,
                        ClosingBalance = row.ClosingBalance,
                        ManualNote = manualNote,
                        Note = manualNote ?? (dayStyle == RevenueLedgerDayStyles.SundayRest ? "Nghỉ bán (Chủ nhật)" : null),
                        OrderNotes = orderNotes.TryGetValue(row.Date, out var on) ? on : null
                    });
                }

                if (showMonths)
                {
                    entries.Add(MakeEntry(RevenueLedgerEntryKinds.Month, monthRows,
                        $"Tháng {monthGroup.Key.Month.ToString("00", culture)}/{monthGroup.Key.Year}"));
                }

                // Tổng quý đặt sau ngày cuối của quý (tháng 3/6/9/12)
                if (showQuarters && monthGroup.Key.Month % 3 == 0)
                {
                    var quarterRows = rows
                        .Where(r => r.Date.Year == monthGroup.Key.Year
                            && (r.Date.Month - 1) / 3 + 1 == quarter)
                        .ToList();
                    entries.Add(MakeEntry(RevenueLedgerEntryKinds.Quarter, quarterRows,
                        $"Quý {quarter}/{monthGroup.Key.Year}"));
                }
            }

            return entries;
        }

        /// <summary>Sổ doanh thu cả năm theo mẫu Excel + đơn hàng của ngày được chọn.</summary>
        public RevenueLedgerPageData GetRevenueLedgerYear(int? year, DateTime? date)
        {
            var selectedYear = year is >= 2000 and <= 2100 ? year.Value
                : date?.Year is >= 2000 and <= 2100 ? date.Value.Year : BusinessTime.Today.Year;
            var start = new DateTime(selectedYear, 1, 1);
            var report = GetRevenueReportForRange(start, start.AddYears(1));
            var ledger = BuildRevenueLedger(report);

            DateTime? selected = date?.Date;
            if (selected.HasValue && (selected.Value.Year != selectedYear
                || selected.Value < start || selected.Value >= start.AddYears(1)))
                selected = null;

            return new RevenueLedgerPageData
            {
                Year = selectedYear,
                AvailableYears = GetRevenueYears().Append(selectedYear).Distinct().OrderByDescending(y => y).ToList(),
                Ledger = ledger,
                SelectedDate = selected,
                DayOrders = selected.HasValue
                    ? report.DeliveredOrderRows
                        .Where(o => o.InvoicedAt?.Date == selected.Value).ToList()
                    : new List<OrderRevenueReportRow>()
            };
        }

        public (bool Success, string Message) SaveRevenueLedgerNote(DateTime date, string? note, int staffId)
        {
            var trimmed = note?.Trim();
            if (trimmed is { Length: > 500 })
                return (false, "Ghi chú tối đa 500 ký tự.");

            if (string.IsNullOrEmpty(trimmed))
            {
                _revenueReportDAL.DeleteRevenueLedgerNote(date.Date);
                return (true, "Đã xóa ghi chú.");
            }

            _revenueReportDAL.SaveRevenueLedgerNote(new RevenueLedgerNote
            {
                NoteDate = date.Date,
                Note = trimmed,
                UpdatedBy = staffId,
                UpdatedTime = BusinessTime.Now
            });
            return (true, "Đã lưu ghi chú.");
        }

        /// <summary>
        /// Báo cáo phân cấp doanh thu theo ngày giao hàng:
        /// Năm → Quý → Tháng → Ngày → đơn hàng đủ điều kiện.
        /// Tổng hợp từ DailyDeliveryTotals (1 query/năm) + GetDeliveredOrders
        /// (1 query/ngày đã chọn) — không N+1.
        /// </summary>
        public DeliveryHierarchyData GetDeliveryHierarchy(int? year, int? quarter, int? month, int? day)
        {
            var selectedYear = year is >= 2000 and <= 2100 ? year.Value : BusinessTime.Today.Year;
            var selectedQuarter = quarter is >= 1 and <= 4 ? quarter : null;
            var selectedMonth = month is >= 1 and <= 12 ? month : null;
            int? selectedDay = null;
            if (selectedMonth.HasValue && day is >= 1 and <= 31 &&
                day.Value <= DateTime.DaysInMonth(selectedYear, selectedMonth.Value))
            {
                selectedDay = day.Value;
            }

            var dailyTotals = _revenueReportDAL.GetDailyDeliveryTotals(selectedYear, BusinessTime.TomorrowExclusive);
            var byDate = dailyTotals.ToDictionary(t => t.Date.Date);
            var availableYears = _revenueReportDAL.GetDeliveryYears(BusinessTime.TomorrowExclusive)
                .Append(selectedYear).Distinct().OrderByDescending(y => y).ToList();

            var data = new DeliveryHierarchyData
            {
                Year = selectedYear,
                Quarter = selectedQuarter,
                Month = selectedMonth,
                Day = selectedDay,
                AvailableYears = availableYears,
                YearTotal = MakeBucket(selectedYear, null, null, null, $"Năm {selectedYear}", dailyTotals)
            };

            for (var q = 1; q <= 4; q++)
            {
                var quarterMonths = Enumerable.Range((q - 1) * 3 + 1, 3);
                var items = dailyTotals.Where(t => quarterMonths.Contains(t.Date.Month));
                data.Quarters.Add(MakeBucket(selectedYear, q, null, null, $"Quý {q}", items));
            }

            var monthRange = selectedQuarter.HasValue
                ? Enumerable.Range((selectedQuarter.Value - 1) * 3 + 1, 3)
                : Enumerable.Range(1, 12);
            foreach (var m in monthRange)
            {
                data.Months.Add(MakeBucket(
                    selectedYear, null, m, null, $"Tháng {m:00}/{selectedYear}",
                    dailyTotals.Where(t => t.Date.Month == m)));
            }

            if (selectedMonth.HasValue)
            {
                var daysInMonth = DateTime.DaysInMonth(selectedYear, selectedMonth.Value);
                for (var d = 1; d <= daysInMonth; d++)
                {
                    var date = new DateTime(selectedYear, selectedMonth.Value, d);
                    var items = byDate.TryGetValue(date, out var total) ? new[] { total } : Array.Empty<DailyDeliveryTotal>();
                    data.Days.Add(MakeBucket(
                        selectedYear, null, selectedMonth.Value, d, date.ToString("dd/MM/yyyy"), items));
                }
            }

            if (selectedDay.HasValue && selectedMonth.HasValue)
            {
                var dayStart = new DateTime(selectedYear, selectedMonth.Value, selectedDay.Value);
                data.Orders = _revenueReportDAL.GetDeliveredOrders(dayStart, dayStart.AddDays(1), BusinessTime.TomorrowExclusive);
            }

            return data;
        }

        private static DeliveryBucket MakeBucket(int year, int? quarter, int? month, int? day, string label, IEnumerable<DailyDeliveryTotal> items)
        {
            var list = items as IList<DailyDeliveryTotal> ?? items.ToList();
            return new DeliveryBucket
            {
                Year = year,
                Quarter = quarter,
                Month = month,
                Day = day,
                Label = label,
                Revenue = list.Sum(t => t.Revenue),
                OrderCount = list.Sum(t => t.OrderCount)
            };
        }

        public byte[] ExportRevenueReportCsv(string? period, DateTime? date)
        {
            var report = GetRevenueReport(period, date);
            return BuildRevenueReportCsv(report, PeriodText(report.Period));
        }

        public byte[] ExportRevenueReportRangeCsv(DateTime start, DateTime end)
        {
            var report = GetRevenueReportForRange(start, end);
            var label = $"Tu {report.StartDate:dd/MM/yyyy} den {report.EndDate.AddDays(-1):dd/MM/yyyy}";
            return BuildRevenueReportCsv(report, label);
        }

        private static byte[] BuildRevenueReportCsv(RevenueReportData report, string periodLabel)
        {
            var culture = CultureInfo.GetCultureInfo("vi-VN");
            var builder = new StringBuilder();

            AppendRow(builder, "BAO CAO DOANH THU");
            AppendRow(builder, "Ky bao cao", periodLabel);
            AppendRow(builder, "Tu ngay", report.StartDate.ToString("dd/MM/yyyy", culture));
            AppendRow(builder, "Den ngay", report.EndDate.AddDays(-1).ToString("dd/MM/yyyy", culture));
            AppendRow(builder, "Ngay xuat", BusinessTime.Now.ToString("dd/MM/yyyy HH:mm", culture));
            AppendRow(builder);

            AppendRow(builder, "Tong quan (doanh thu theo ngay xuat hoa don)");
            AppendRow(builder, "Doanh thu", "Doanh thu ky truoc", "Tang truong", "Tong don", "Don hoan thanh", "Gia tri TB/don", "Khach moi", "Don guest", "Don doi tac");
            AppendRow(
                builder,
                report.Summary.Revenue.ToString("0.##", CultureInfo.InvariantCulture),
                report.Summary.PreviousRevenue.ToString("0.##", CultureInfo.InvariantCulture),
                report.Summary.RevenueChangePercent.ToString("0.##", CultureInfo.InvariantCulture) + "%",
                report.Summary.OrderCount.ToString(culture),
                report.Summary.CompletedOrderCount.ToString(culture),
                report.Summary.AverageOrderValue.ToString("0.##", CultureInfo.InvariantCulture),
                report.Summary.NewCustomerCount.ToString(culture),
                report.Summary.GuestOrderCount.ToString(culture),
                report.Summary.PartnerOrderCount.ToString(culture));
            AppendRow(builder);

            AppendRow(builder, "Doanh thu theo moc");
            AppendRow(builder, "Moc", "Doanh thu", "So don");
            foreach (var point in report.RevenuePoints)
            {
                AppendRow(
                    builder,
                    point.Label,
                    point.Revenue.ToString("0.##", CultureInfo.InvariantCulture),
                    point.OrderCount.ToString(culture));
            }
            AppendRow(builder);

            AppendRow(builder, "Top san pham theo gia tri dong hang (truoc giam gia, khong phai doanh thu ghi nhan)");
            AppendRow(builder, "Ma SP", "San pham", "So luong", "So don", "Gia tri dong");
            foreach (var row in report.ProductRows)
            {
                AppendRow(
                    builder,
                    row.ProductId.ToString(culture),
                    row.ProductName,
                    row.Quantity.ToString(culture),
                    row.OrderCount.ToString(culture),
                    row.LineValue.ToString("0.##", CultureInfo.InvariantCulture));
            }
            AppendRow(builder);

            AppendRow(builder, "Top khach hang trong ky");
            AppendRow(builder, "Ma KH", "Khach hang", "Dien thoai", "So don", "Doanh thu");
            foreach (var row in report.CustomerRows)
            {
                AppendRow(
                    builder,
                    row.CustomerId.ToString(culture),
                    row.CustomerName,
                    row.Phone,
                    row.OrderCount.ToString(culture),
                    row.Revenue.ToString("0.##", CultureInfo.InvariantCulture));
            }
            AppendRow(builder);

            AppendRow(builder, "Doi tac trong ky");
            AppendRow(builder, "Ma DT", "Doi tac", "So don", "Doanh thu");
            foreach (var row in report.PartnerRows)
            {
                AppendRow(
                    builder,
                    row.PartnerCode,
                    row.PartnerName,
                    row.OrderCount.ToString(culture),
                    row.Revenue.ToString("0.##", CultureInfo.InvariantCulture));
            }
            AppendRow(builder);

            AppendRow(builder, "Don hang trong ky");
            AppendRow(builder, "Ma don", "Ngay dat", "Ngay xuat hoa don", "Khach hang", "Dien thoai", "Trang thai", "So san pham", "Tong tien");
            foreach (var row in report.OrderRows)
            {
                AppendRow(
                    builder,
                    row.OrderCode,
                    row.OrderDate.ToString("dd/MM/yyyy HH:mm", culture),
                    row.InvoicedAt?.ToString("dd/MM/yyyy HH:mm", culture) ?? "",
                    row.CustomerName,
                    row.CustomerPhone,
                    StatusText(row.Status),
                    row.ItemCount.ToString(culture),
                    row.TotalAmount.ToString("0.##", CultureInfo.InvariantCulture));
            }

            var bom = Encoding.UTF8.GetPreamble();
            var content = Encoding.UTF8.GetBytes(builder.ToString());
            var bytes = new byte[bom.Length + content.Length];
            Buffer.BlockCopy(bom, 0, bytes, 0, bom.Length);
            Buffer.BlockCopy(content, 0, bytes, bom.Length, content.Length);
            return bytes;
        }

        public string BuildRevenueReportFileName(string? period, DateTime? date)
        {
            var normalizedPeriod = NormalizePeriod(period);
            var selectedDate = (date ?? BusinessTime.Today).Date;
            return $"bao-cao-doanh-thu-{normalizedPeriod}-{selectedDate:yyyyMMdd}.csv";
        }

        public string BuildRevenueReportRangeFileName(DateTime start, DateTime end)
        {
            return $"bao-cao-doanh-thu-{start:yyyyMMdd}-{end:yyyyMMdd}.csv";
        }

        private static List<RevenueReportPoint> BuildRevenuePoints(
            List<OrderRevenueReportRow> deliveredOrders,
            DateTime start,
            DateTime end,
            string period)
        {
            // Chỉ đơn đã xuất hóa đơn (DeliveredOrderRows: Completed + InvoicedAt trong kỳ)
            // mới tính doanh thu — khớp Summary.Revenue.
            var points = new List<RevenueReportPoint>();
            if (period == "day")
            {
                for (var hour = 0; hour < 24; hour += 3)
                {
                    var bucketStart = start.AddHours(hour);
                    var bucketEnd = bucketStart.AddHours(3);
                    var bucket = deliveredOrders.Where(o => o.InvoicedAt >= bucketStart && o.InvoicedAt < bucketEnd).ToList();
                    points.Add(new RevenueReportPoint
                    {
                        Label = $"{hour:00}:00-{bucketEnd.Hour:00}:00",
                        Revenue = bucket.Sum(o => o.TotalAmount),
                        OrderCount = bucket.Count
                    });
                }
            }
            else
            {
                for (var day = start.Date; day < end.Date; day = day.AddDays(1))
                {
                    var nextDay = day.AddDays(1);
                    var bucket = deliveredOrders.Where(o => o.InvoicedAt >= day && o.InvoicedAt < nextDay).ToList();
                    points.Add(new RevenueReportPoint
                    {
                        Label = day.ToString("dd/MM", CultureInfo.GetCultureInfo("vi-VN")),
                        Revenue = bucket.Sum(o => o.TotalAmount),
                        OrderCount = bucket.Count
                    });
                }
            }

            ApplyMaxPercent(points);
            return points;
        }

        /// <summary>Điểm doanh thu cho khoảng ngày bất kỳ: ≤1 ngày → theo 3 giờ,
        /// ≤62 ngày → theo ngày, dài hơn → theo tháng (tránh 365 điểm trên biểu đồ).</summary>
        private static List<RevenueReportPoint> BuildRangePoints(
            List<OrderRevenueReportRow> deliveredOrders,
            DateTime start,
            DateTime end)
        {
            if ((end - start).TotalDays <= 1)
                return BuildRevenuePoints(deliveredOrders, start, end, "day");
            if ((end - start).TotalDays <= 62)
                return BuildRevenuePoints(deliveredOrders, start, end, "month");

            var culture = CultureInfo.GetCultureInfo("vi-VN");
            var points = new List<RevenueReportPoint>();
            for (var m = new DateTime(start.Year, start.Month, 1); m < end; m = m.AddMonths(1))
            {
                var monthEnd = m.AddMonths(1);
                var bucket = deliveredOrders.Where(o => o.InvoicedAt >= m && o.InvoicedAt < monthEnd).ToList();
                points.Add(new RevenueReportPoint
                {
                    Label = m.ToString("MM/yyyy", culture),
                    Revenue = bucket.Sum(o => o.TotalAmount),
                    OrderCount = bucket.Count
                });
            }
            ApplyMaxPercent(points);
            return points;
        }

        private static void ApplyMaxPercent(List<RevenueReportPoint> points)
        {
            var maxRevenue = points.Max(p => (decimal?)p.Revenue) ?? 0;
            foreach (var point in points)
                point.PercentOfMax = maxRevenue <= 0 ? 0 : Math.Max(8, point.Revenue / maxRevenue * 100);
        }

        private static (DateTime Start, DateTime End) ResolveRange(string period, DateTime date)
        {
            if (period == "week")
            {
                var diff = ((int)date.DayOfWeek + 6) % 7;
                var start = date.AddDays(-diff).Date;
                return (start, start.AddDays(7));
            }

            if (period == "month")
            {
                var start = new DateTime(date.Year, date.Month, 1);
                return (start, start.AddMonths(1));
            }

            if (period == "year")
            {
                var start = new DateTime(date.Year, 1, 1);
                return (start, start.AddYears(1));
            }

            return (date.Date, date.Date.AddDays(1));
        }

        private static string NormalizePeriod(string? period)
        {
            return period is "week" or "month" or "year" ? period : "day";
        }

        private static string PeriodText(string period) => period switch
        {
            "week" => "Theo tuan",
            "month" => "Theo thang",
            "year" => "Theo nam",
            _ => "Theo ngay"
        };

        private static string StatusText(int status) => status switch
        {
            OrderStatuses.Pending => "Cho xu ly",
            OrderStatuses.Preparing => "Dang chuan bi",
            OrderStatuses.Delivering => "Dang giao",
            OrderStatuses.Completed => "Hoan thanh",
            OrderStatuses.Cancelled => "Da huy",
            _ => "Khac"
        };

        private static void AppendRow(StringBuilder builder, params string[] values)
        {
            builder.AppendLine(string.Join(",", values.Select(EscapeCsv)));
        }

        private static string EscapeCsv(string value)
        {
            value ??= "";
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
