using Dapper;
using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Reports;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    public class RevenueReportDAL : IRevenueReportDAL
    {
        private readonly ShopDbContext _context;

        public RevenueReportDAL(ShopDbContext context)
        {
            _context = context;
        }

        // Doanh thu CHỈ ghi nhận khi xuất hóa đơn: InvoicedAt. Không fallback
        // DeliveredAt, không có khái niệm "ước tính/dự kiến".
        // Điều kiện đủ: đơn Hoàn thành, chưa xóa, InvoicedAt trong kỳ và < @AsOf
        // (chặn hóa đơn ghi ngày tương lai khỏi mọi số liệu).
        private const string RevenueDate = "o.InvoicedAt";
        // Phân loại đơn: Partner (PartnerId IS NOT NULL) → Customer (CustomerId > 0)
        // → Guest (còn lại). Không dùng CustomerId <= 0 một mình vì đơn Partner có CustomerId = 0.
        private const string CustomerTypeExpr = @"
                    CASE WHEN o.PartnerId IS NOT NULL THEN 2 WHEN o.CustomerId > 0 THEN 1 ELSE 0 END";
        private const string CustomerNameExpr = @"
                    CASE WHEN o.PartnerId IS NOT NULL
                         THEN COALESCE(NULLIF(pt.CompanyName, ''), NULLIF(o.ShippingName, ''), 'Đối tác')
                         ELSE COALESCE(NULLIF(c.CustomerName, ''), NULLIF(o.ShippingName, ''), 'Guest') END";
        private const string PartnerJoin = "LEFT JOIN Partners pt ON o.PartnerId = pt.Id";
        private static readonly string DeliveredInRange = $@"
                  WHERE o.IsDeleted = 0
                  AND o.Status = {OrderStatuses.Completed}
                  AND {RevenueDate} IS NOT NULL
                  AND {RevenueDate} >= @Start
                  AND {RevenueDate} < @End
                  AND {RevenueDate} < @AsOf";

        public RevenueReportData GetRevenueReport(DateTime start, DateTime end, DateTime previousStart, DateTime previousEnd, DateTime asOfExclusive)
        {
            using var conn = _context.GetConnection();
            var args = new
            {
                Start = start,
                End = end,
                PreviousStart = previousStart,
                PreviousEnd = previousEnd,
                AsOf = asOfExclusive
            };

            var summary = conn.QuerySingle<RevenueReportSummary>($@"
                SELECT
                    COALESCE(SUM(o.FinalAmount), 0) AS Revenue,
                    (
                        SELECT COALESCE(SUM(too.FinalAmount), 0)
                        FROM Orders too
                        WHERE too.IsDeleted = 0
                          AND too.Status = {OrderStatuses.Completed}
                          AND too.InvoicedAt IS NOT NULL
                          AND too.InvoicedAt < @AsOf
                    ) AS TotalRevenue,
                    COALESCE(SUM(CASE WHEN o.PartnerId IS NULL AND o.CustomerId <= 0 THEN 1 ELSE 0 END), 0) AS GuestOrderCount,
                    COALESCE(SUM(CASE WHEN o.PartnerId IS NOT NULL THEN 1 ELSE 0 END), 0) AS PartnerOrderCount,
                    COALESCE(SUM(CASE WHEN o.PartnerId IS NOT NULL THEN o.FinalAmount ELSE 0 END), 0) AS PartnerRevenue,
                    COUNT(1) AS OrderCount,
                    COUNT(1) AS CompletedOrderCount,
                    (
                        SELECT COUNT(1)
                        FROM Customers c
                        WHERE c.IsDeleted = 0
                          AND ISNULL(c.Role, '') <> 'Admin'
                          AND c.CreatedTime >= @Start
                          AND c.CreatedTime < @End
                    ) AS NewCustomerCount,
                    (
                        SELECT COALESCE(SUM(po.FinalAmount), 0)
                        FROM Orders po
                        WHERE po.IsDeleted = 0
                          AND po.Status = {OrderStatuses.Completed}
                          AND po.InvoicedAt IS NOT NULL
                          AND po.InvoicedAt >= @PreviousStart
                          AND po.InvoicedAt < @PreviousEnd
                          AND po.InvoicedAt < @AsOf
                    ) AS PreviousRevenue
                FROM Orders o
                {DeliveredInRange}", args);

            var productRows = conn.Query<ProductRevenueReportRow>($@"
                SELECT TOP 20
                    d.ProductId,
                    p.ProductName,
                    SUM(d.Quantity) AS Quantity,
                    SUM(d.Quantity * d.UnitPrice) AS LineValue,
                    COUNT(DISTINCT d.OrderId) AS OrderCount
                FROM OrderDetails d
                INNER JOIN Orders o ON d.OrderId = o.Id
                INNER JOIN Products p ON d.ProductId = p.Id
                {DeliveredInRange}
                GROUP BY d.ProductId, p.ProductName
                ORDER BY LineValue DESC", args).ToList();

            var customerRows = conn.Query<CustomerRevenueReportRow>($@"
                SELECT TOP 20
                    COALESCE(c.Id, 0) AS CustomerId,
                    {CustomerTypeExpr} AS CustomerType,
                    o.PartnerId,
                    {CustomerNameExpr} AS CustomerName,
                    COALESCE(NULLIF(c.Phone, ''), NULLIF(o.ShippingPhone, ''), '') AS Phone,
                    COUNT(o.Id) AS OrderCount,
                    SUM(o.FinalAmount) AS Revenue
                FROM Orders o
                LEFT JOIN Customers c ON o.CustomerId = c.Id
                {PartnerJoin}
                {DeliveredInRange}
                GROUP BY
                    COALESCE(c.Id, 0),
                    o.PartnerId,
                    {CustomerTypeExpr},
                    {CustomerNameExpr},
                    COALESCE(NULLIF(c.Phone, ''), NULLIF(o.ShippingPhone, ''), '')
                ORDER BY Revenue DESC", args).ToList();

            // Doanh thu theo đối tác — tách riêng khỏi bảng khách hàng để không trộn B2B vào bán lẻ.
            var partnerRows = conn.Query<PartnerRevenueReportRow>($@"
                SELECT TOP 20
                    o.PartnerId,
                    pt.PartnerCode,
                    COALESCE(NULLIF(pt.CompanyName, ''), 'Đối tác') AS PartnerName,
                    COUNT(o.Id) AS OrderCount,
                    SUM(o.FinalAmount) AS Revenue
                FROM Orders o
                INNER JOIN Partners pt ON o.PartnerId = pt.Id
                {DeliveredInRange}
                GROUP BY o.PartnerId, pt.PartnerCode, pt.CompanyName
                ORDER BY Revenue DESC", args).ToList();

            // Bảng "đơn hàng trong kỳ" giữ nguyên ngữ nghĩa cũ: đơn ĐẶT trong kỳ
            // (theo OrderDate), mọi trạng thái — phục vụ phân bổ trạng thái đơn.
            var orderRows = conn.Query<OrderRevenueReportRow>($@"
                SELECT
                    o.Id AS OrderId,
                    o.OrderDate,
                    o.InvoicedAt,
                    db.CustomerName AS DeliveredByName,
                    {CustomerTypeExpr} AS CustomerType,
                    o.PartnerId,
                    {CustomerNameExpr} AS CustomerName,
                    COALESCE(NULLIF(c.Phone, ''), NULLIF(o.ShippingPhone, ''), '') AS CustomerPhone,
                    o.Status,
                    COALESCE(SUM(d.Quantity), 0) AS ItemCount,
                    o.FinalAmount AS TotalAmount
                FROM Orders o
                LEFT JOIN Customers c ON o.CustomerId = c.Id
                {PartnerJoin}
                LEFT JOIN Customers db ON o.DeliveredBy = db.Id
                LEFT JOIN OrderDetails d ON o.Id = d.OrderId
                WHERE o.IsDeleted = 0
                  AND o.OrderDate >= @Start
                  AND o.OrderDate < @End
                GROUP BY
                    o.Id,
                    o.OrderDate,
                    o.InvoicedAt,
                    db.CustomerName,
                    o.PartnerId,
                    {CustomerTypeExpr},
                    {CustomerNameExpr},
                    COALESCE(NULLIF(c.Phone, ''), NULLIF(o.ShippingPhone, ''), ''),
                    o.Status,
                    o.FinalAmount
                ORDER BY o.OrderDate DESC", args).ToList();

            return new RevenueReportData
            {
                Summary = summary,
                ProductRows = productRows,
                CustomerRows = customerRows,
                OrderRows = orderRows,
                DeliveredOrderRows = GetDeliveredOrders(start, end, asOfExclusive),
                PartnerRows = partnerRows
            };
        }

        public List<OrderRevenueReportRow> GetDeliveredOrders(DateTime start, DateTime end, DateTime asOfExclusive)
        {
            using var conn = _context.GetConnection();
            return conn.Query<OrderRevenueReportRow>(@$"
                SELECT
                    o.Id AS OrderId,
                    o.OrderDate,
                    o.InvoicedAt,
                    db.CustomerName AS DeliveredByName,
                    {CustomerTypeExpr} AS CustomerType,
                    o.PartnerId,
                    {CustomerNameExpr} AS CustomerName,
                    COALESCE(NULLIF(c.Phone, ''), NULLIF(o.ShippingPhone, ''), '') AS CustomerPhone,
                    o.Status,
                    COALESCE(SUM(d.Quantity), 0) AS ItemCount,
                    o.FinalAmount AS TotalAmount,
                    o.Note
                FROM Orders o
                LEFT JOIN Customers c ON o.CustomerId = c.Id
                {PartnerJoin}
                LEFT JOIN Customers db ON o.DeliveredBy = db.Id
                LEFT JOIN OrderDetails d ON o.Id = d.OrderId
                WHERE o.IsDeleted = 0
                  AND o.Status = {OrderStatuses.Completed}
                  AND {RevenueDate} IS NOT NULL
                  AND {RevenueDate} >= @Start
                  AND {RevenueDate} < @End
                  AND {RevenueDate} < @AsOf
                GROUP BY
                    o.Id,
                    o.OrderDate,
                    o.InvoicedAt,
                    db.CustomerName,
                    o.PartnerId,
                    {CustomerTypeExpr},
                    {CustomerNameExpr},
                    COALESCE(NULLIF(c.Phone, ''), NULLIF(o.ShippingPhone, ''), ''),
                    o.Status,
                    o.FinalAmount,
                    o.Note
                ORDER BY o.InvoicedAt DESC", new { Start = start, End = end, AsOf = asOfExclusive }).ToList();
        }

        public List<DailyDeliveryTotal> GetDailyDeliveryTotals(int year, DateTime asOfExclusive)
        {
            using var conn = _context.GetConnection();
            var yearStart = new DateTime(year, 1, 1);
            var yearEnd = yearStart.AddYears(1);
            if (asOfExclusive < yearEnd) yearEnd = asOfExclusive;
            return conn.Query<DailyDeliveryTotal>(@$"
                SELECT
                    CAST({RevenueDate} AS date) AS Date,
                    SUM(o.FinalAmount) AS Revenue,
                    COUNT(1) AS OrderCount
                FROM Orders o
                WHERE o.IsDeleted = 0
                  AND o.Status = {OrderStatuses.Completed}
                  AND {RevenueDate} IS NOT NULL
                  AND {RevenueDate} >= @YearStart
                  AND {RevenueDate} < @YearEnd
                GROUP BY CAST({RevenueDate} AS date)",
                new { YearStart = yearStart, YearEnd = yearEnd }).ToList();
        }

        public List<int> GetDeliveryYears(DateTime asOfExclusive)
        {
            using var conn = _context.GetConnection();
            return conn.Query<int>(@$"
                SELECT DISTINCT YEAR({RevenueDate}) AS [Year]
                FROM Orders o
                WHERE o.IsDeleted = 0
                  AND o.Status = {OrderStatuses.Completed}
                  AND {RevenueDate} IS NOT NULL
                  AND {RevenueDate} < @AsOf
                ORDER BY [Year] DESC", new { AsOf = asOfExclusive }).ToList();
        }

        // Ba nguồn "tiền thực thu", không trùng nhau:
        // 1) CODReceipts Verified — tiền COD shipper thu (đã trừ khỏi DebtAmount khi tạo nợ);
        // 2) CustomerPaymentReceipts Active — phiếu thu tay (phân bổ nợ + tiền ứng trước);
        // 3) Đơn online (VNPay/MoMo/QR) PaymentStatus=Paid — cổng thanh toán/QR thủ công.
        // Đơn COD đã trả đủ qua CODReceipts có PaidAt nhưng PaymentMethod=1 → loại khỏi nguồn 3.
        private const string CollectionRows = @"
            SELECT cr.CollectedAt AS CollectedDate, cr.Amount
            FROM CODReceipts cr
            WHERE cr.Status = 'Verified'
            UNION ALL
            SELECT pr.CreatedAt, pr.TotalAmount
            FROM CustomerPaymentReceipts pr
            WHERE pr.Status = 'Active'
            UNION ALL
            SELECT o.PaidAt, COALESCE(o.PaymentReceivedAmount, o.FinalAmount)
            FROM Orders o
            WHERE o.IsDeleted = 0
              AND o.PaymentMethod <> {0}
              AND o.PartnerId IS NULL
              AND o.PaymentStatus = {1}
              AND o.PaidAt IS NOT NULL";

        public List<DailyCollectionTotal> GetDailyCollections(DateTime start, DateTime end)
        {
            using var conn = _context.GetConnection();
            return conn.Query<DailyCollectionTotal>($@"
                SELECT CAST(x.CollectedDate AS date) AS Date, SUM(x.Amount) AS Amount
                FROM ({string.Format(CollectionRows, OrderPaymentMethods.Cod, OrderPaymentStatuses.Paid)}) x
                WHERE x.CollectedDate >= @Start AND x.CollectedDate < @End
                GROUP BY CAST(x.CollectedDate AS date)",
                new { Start = start, End = end }).ToList();
        }

        public (decimal RevenueBefore, decimal CollectedBefore) GetLedgerTotalsBefore(DateTime before)
        {
            using var conn = _context.GetConnection();
            var revenueBefore = conn.ExecuteScalar<decimal>($@"
                SELECT COALESCE(SUM(o.FinalAmount), 0)
                FROM Orders o
                WHERE o.IsDeleted = 0
                  AND o.Status = {OrderStatuses.Completed}
                  AND {RevenueDate} IS NOT NULL
                  AND {RevenueDate} < @Before", new { Before = before });

            var collectedBefore = conn.ExecuteScalar<decimal>($@"
                SELECT COALESCE(SUM(x.Amount), 0)
                FROM ({string.Format(CollectionRows, OrderPaymentMethods.Cod, OrderPaymentStatuses.Paid)}) x
                WHERE x.CollectedDate < @Before", new { Before = before });

            return (revenueBefore, collectedBefore);
        }

        /// <summary>Tổng doanh thu theo năm (ngày xuất hóa đơn) cho mọi năm có dữ liệu.</summary>
        public List<YearlyDeliveryTotal> GetYearlyDeliveryTotals(DateTime asOfExclusive)
        {
            using var conn = _context.GetConnection();
            return conn.Query<YearlyDeliveryTotal>($@"
                SELECT
                    YEAR({RevenueDate}) AS [Year],
                    SUM(o.FinalAmount) AS Revenue,
                    COUNT(1) AS OrderCount
                FROM Orders o
                WHERE o.IsDeleted = 0
                  AND o.Status = {OrderStatuses.Completed}
                  AND {RevenueDate} IS NOT NULL
                  AND {RevenueDate} < @AsOf
                GROUP BY YEAR({RevenueDate})
                ORDER BY [Year] DESC", new { AsOf = asOfExclusive }).ToList();
        }

        public List<RevenueTarget> GetRevenueTargets()
        {
            using var conn = _context.GetConnection();
            return conn.Query<RevenueTarget>(@"
                SELECT Id, PeriodType, [Year], [Period], TargetAmount, Note, CreatedTime, IsDeleted
                FROM RevenueTargets
                WHERE IsDeleted = 0
                ORDER BY [Year] DESC, PeriodType, [Period]").ToList();
        }

        /// <summary>Tạo hoặc cập nhật mục tiêu theo khóa (PeriodType, Year, Period).</summary>
        public void SaveRevenueTarget(RevenueTarget target)
        {
            using var conn = _context.GetConnection();
            conn.Execute(@"
                IF EXISTS (SELECT 1 FROM RevenueTargets WHERE PeriodType = @PeriodType AND [Year] = @Year AND [Period] = @Period)
                    UPDATE RevenueTargets
                    SET TargetAmount = @TargetAmount, Note = @Note
                    WHERE PeriodType = @PeriodType AND [Year] = @Year AND [Period] = @Period
                ELSE
                    INSERT INTO RevenueTargets (PeriodType, [Year], [Period], TargetAmount, Note, CreatedTime, IsDeleted)
                    VALUES (@PeriodType, @Year, @Period, @TargetAmount, @Note, @CreatedTime, 0)",
                new
                {
                    target.PeriodType,
                    target.Year,
                    target.Period,
                    target.TargetAmount,
                    target.Note,
                    CreatedTime = DateTime.Now
                });
        }

        public void DeleteRevenueTarget(int id)
        {
            using var conn = _context.GetConnection();
            conn.Execute("UPDATE RevenueTargets SET IsDeleted = 1 WHERE Id = @Id", new { Id = id });
        }

        public List<RevenueLedgerNote> GetRevenueLedgerNotes(DateTime start, DateTime end)
        {
            using var conn = _context.GetConnection();
            return conn.Query<RevenueLedgerNote>(@"
                SELECT Id, NoteDate, Note, UpdatedBy, UpdatedTime, CreatedTime, IsDeleted
                FROM RevenueLedgerNotes
                WHERE IsDeleted = 0 AND NoteDate >= @Start AND NoteDate < @End",
                new { Start = start.Date, End = end.Date }).ToList();
        }

        /// <summary>Tạo hoặc cập nhật ghi chú theo NoteDate (duy nhất một ngày một ghi chú).</summary>
        public void SaveRevenueLedgerNote(RevenueLedgerNote note)
        {
            using var conn = _context.GetConnection();
            conn.Execute(@"
                IF EXISTS (SELECT 1 FROM RevenueLedgerNotes WHERE NoteDate = @NoteDate AND IsDeleted = 0)
                    UPDATE RevenueLedgerNotes
                    SET Note = @Note, UpdatedBy = @UpdatedBy, UpdatedTime = @UpdatedTime
                    WHERE NoteDate = @NoteDate AND IsDeleted = 0
                ELSE
                    INSERT INTO RevenueLedgerNotes (NoteDate, Note, UpdatedBy, UpdatedTime, CreatedTime, IsDeleted)
                    VALUES (@NoteDate, @Note, @UpdatedBy, @UpdatedTime, @CreatedTime, 0)",
                new
                {
                    note.NoteDate,
                    note.Note,
                    note.UpdatedBy,
                    UpdatedTime = DateTime.Now,
                    CreatedTime = DateTime.Now
                });
        }

        public void DeleteRevenueLedgerNote(DateTime noteDate)
        {
            using var conn = _context.GetConnection();
            conn.Execute("UPDATE RevenueLedgerNotes SET IsDeleted = 1 WHERE NoteDate = @NoteDate AND IsDeleted = 0",
                new { NoteDate = noteDate.Date });
        }
    }
}
