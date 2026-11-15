using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;
using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    // LƯU Ý: WarehouseDAL cố ý dùng connection riêng + transaction Serializable tự quản
    // (kho là write-path độc lập, không enlist vào EF ambient transaction).
    // Nếu chuyển sang ambient tx phải test kỹ reimport/update/delete trên DB thật.
    public class WarehouseDAL : IWarehouseDAL
    {
        private readonly ShopDbContext _context;

        public WarehouseDAL(ShopDbContext context)
        {
            _context = context;
        }

        public List<StockTransaction> ListStockTransactions(int productId, DateTime? fromDate, DateTime? toDate, string? transactionType, string? reference, int page, int pageSize, out int totalCount)
        {
            using var conn = _context.GetConnection();
            var where = BuildStockTransactionWhere(productId, fromDate, toDate, transactionType, reference, out var filterParameters);
            var safePage = Math.Max(1, page);
            var safePageSize = Math.Clamp(pageSize, 1, 100);

            filterParameters.Add("Offset", (safePage - 1) * safePageSize);
            filterParameters.Add("PageSize", safePageSize);

            using var result = conn.QueryMultiple(
                $"SELECT COUNT(1) FROM StockTransactions st WHERE {where};"
                + $"SELECT st.*, p.ProductName, c.CustomerName AS CreatedByName"
                + $" FROM StockTransactions st"
                + $" LEFT JOIN Products p ON st.ProductId = p.Id"
                + $" LEFT JOIN Customers c ON c.Id = st.CreatedBy"
                + $" WHERE {where}"
                + " ORDER BY st.TransactionDate DESC, st.Id DESC"
                + " OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;",
                filterParameters);

            totalCount = result.ReadFirst<int>();
            return result.Read<StockTransaction>().ToList();
        }

        // Dựng mệnh đề WHERE dùng chung cho đếm và phân trang. Trả về danh sách
        // điều kiện kèm tham số DynamicParameters (chỉ thêm điều kiện khi có lọc).
        private static string BuildStockTransactionWhere(int productId, DateTime? fromDate, DateTime? toDate, string? transactionType, string? reference, out DynamicParameters parameters)
        {
            var conditions = new List<string> { "st.IsDeleted = 0" };
            var referenceKeyword = reference?.Trim();
            var referenceDigits = string.IsNullOrEmpty(referenceKeyword)
                ? ""
                : new string(referenceKeyword.Where(char.IsDigit).ToArray()).TrimStart('0');
            if (string.IsNullOrEmpty(referenceDigits) && !string.IsNullOrEmpty(referenceKeyword))
                referenceDigits = new string(referenceKeyword.Where(char.IsDigit).ToArray());
            var referenceMatch = !string.IsNullOrEmpty(referenceKeyword);

            parameters = new DynamicParameters();
            parameters.Add("ProductId", productId);
            parameters.Add("FromDate", fromDate);
            parameters.Add("ToDate", toDate);
            parameters.Add("TransactionType", transactionType?.Trim());

            if (productId > 0) conditions.Add("st.ProductId = @ProductId");
            if (fromDate.HasValue) conditions.Add("st.TransactionDate >= @FromDate");
            if (toDate.HasValue) conditions.Add("st.TransactionDate < DATEADD(day, 1, CAST(@ToDate AS date))");
            if (!string.IsNullOrWhiteSpace(transactionType)) conditions.Add("st.TransactionType = @TransactionType");
            if (referenceMatch)
            {
                parameters.Add("ReferencePattern", $"%{referenceKeyword}%");
                if (referenceDigits.Length > 0)
                    parameters.Add("ReferenceDigitsPattern", $"%{referenceDigits}%");
                conditions.Add(referenceDigits.Length > 0
                    ? "(st.ReferenceNumber LIKE @ReferencePattern OR st.ReferenceNumber LIKE @ReferenceDigitsPattern)"
                    : "st.ReferenceNumber LIKE @ReferencePattern");
            }

            return string.Join(" AND ", conditions);
        }

        public StockTransaction? GetStockTransaction(int id)
        {
            using var conn = _context.GetConnection();
            return conn.QueryFirstOrDefault<StockTransaction>(
                "SELECT * FROM StockTransactions WHERE Id = @Id AND IsDeleted = 0",
                new { Id = id });
        }

        public int AddStockTransaction(StockTransaction transaction, out string error)
        {
            error = "";
            using var conn = _context.GetConnection();
            if (conn.State != ConnectionState.Open)
                conn.Open();
            using var dbTransaction = conn.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                var quantityChange = GetStockQuantityDelta(transaction);
                if (!UpdateInventoryInTransaction(conn, dbTransaction, transaction.ProductId, quantityChange))
                {
                    dbTransaction.Rollback();
                    error = "Số lượng xuất/điều chỉnh vượt quá tồn kho hiện tại.";
                    return 0;
                }
                var transactionId = conn.ExecuteScalar<int>(@"
                INSERT INTO StockTransactions
                    (ProductId, Quantity, TransactionType, UnitPrice, ReferenceNumber, Reason,
                     TransactionDate, CreatedTime, CreatedBy, IsDeleted)
                VALUES
                    (@ProductId, @Quantity, @TransactionType, @UnitPrice, @ReferenceNumber, @Reason,
                     @TransactionDate, @CreatedTime, @CreatedBy, @IsDeleted);
                SELECT CAST(SCOPE_IDENTITY() AS int);", transaction, dbTransaction);
                dbTransaction.Commit();
                return transactionId;
            }
            catch
            {
                dbTransaction.Rollback();
                error = "Không thể lưu giao dịch kho. Vui lòng thử lại.";
                return 0;
            }
        }

        // Điều kiện "đơn hoàn thành còn dòng hàng chưa tái nhập hết" dùng chung
        // cho danh sách đơn tái nhập và tìm kiếm đơn tái nhập.
        private const string ReimportableOrderExists = @"
                  AND EXISTS (
                      SELECT 1 FROM OrderDetails od
                      LEFT JOIN (
                          SELECT RelatedOrderDetailId, SUM(CASE WHEN TransactionType = N'Reimport' THEN Quantity ELSE 0 END) AS ReturnedQuantity
                          FROM StockTransactions
                          WHERE IsDeleted = 0
                            AND RelatedOrderDetailId IS NOT NULL
                          GROUP BY RelatedOrderDetailId
                      ) ret ON ret.RelatedOrderDetailId = od.Id
                      WHERE od.OrderId = o.Id AND od.Quantity > COALESCE(ret.ReturnedQuantity, 0))";

        public List<ReimportOrderOption> ListOrdersForReimport()
        {
            using var conn = _context.GetConnection();
            return conn.Query<ReimportOrderOption>($@"
                SELECT o.Id AS OrderId, o.OrderDate, COALESCE(c.CustomerName, o.ShippingName, N'Khách hàng') AS CustomerName
                FROM Orders o
                LEFT JOIN Customers c ON c.Id = o.CustomerId
                WHERE o.Status = {OrderStatuses.Completed} AND o.IsDeleted = 0"
                + ReimportableOrderExists + @"
                ORDER BY o.OrderDate DESC, o.Id DESC").ToList();
        }

        public List<ReimportOrderOption> SearchReimportOrders(string? keyword, int take = 10)
        {
            using var conn = _context.GetConnection();
            var keywordText = keyword?.Trim() ?? "";
            var keywordDigits = new string(keywordText.Where(char.IsDigit).ToArray()).TrimStart('0');
            if (keywordDigits.Length == 0 && keywordText.Length > 0)
                keywordDigits = new string(keywordText.Where(char.IsDigit).ToArray());
            var hasKeyword = keywordText.Length > 0;
            var exactOrderId = int.TryParse(keywordDigits, out var parsedId) ? parsedId : 0;

            return conn.Query<ReimportOrderOption>($@"
                SELECT TOP (@Take) o.Id AS OrderId, o.OrderDate, COALESCE(c.CustomerName, o.ShippingName, N'Khách hàng') AS CustomerName
                FROM Orders o
                LEFT JOIN Customers c ON c.Id = o.CustomerId
                WHERE o.Status = {OrderStatuses.Completed} AND o.IsDeleted = 0"
                + ReimportableOrderExists + @"
                  AND (
                      @HasKeyword = 0
                      OR o.ShippingName LIKE @KeywordPattern
                      OR o.ShippingPhone LIKE @KeywordPattern
                      OR c.CustomerName LIKE @KeywordPattern
                      OR c.Phone LIKE @KeywordPattern
                      OR (@KeywordDigits <> N'' AND CAST(o.Id AS nvarchar(20)) LIKE @KeywordDigitsPattern)
                      OR o.Id = @ExactOrderId
                  )
                ORDER BY CASE WHEN o.Id = @ExactOrderId THEN 0 ELSE 1 END, o.OrderDate DESC, o.Id DESC",
                new
                {
                    Take = Math.Clamp(take, 1, 50),
                    HasKeyword = hasKeyword ? 1 : 0,
                    KeywordPattern = $"%{keywordText}%",
                    KeywordDigits = keywordDigits,
                    KeywordDigitsPattern = keywordDigits.Length > 0 ? $"%{keywordDigits}%" : null,
                    ExactOrderId = exactOrderId
                }).ToList();
        }

        public List<ReimportOrderLine> ListReimportOrderLines(int orderId)
        {
            using var conn = _context.GetConnection();
            return conn.Query<ReimportOrderLine>($@"
                SELECT od.Id AS OrderDetailId, od.OrderId, od.ProductId, p.ProductName,
                       od.Quantity AS ExportedQuantity,
                       COALESCE(ret.ReturnedQuantity, 0) AS ReturnedQuantity,
                       od.UnitPrice, COALESCE(p.ImportPrice, 0) AS ImportPrice
                FROM OrderDetails od
                INNER JOIN Orders o ON o.Id = od.OrderId
                INNER JOIN Products p ON p.Id = od.ProductId
                LEFT JOIN (
                    SELECT RelatedOrderDetailId, SUM(CASE WHEN TransactionType = N'Reimport' THEN Quantity ELSE 0 END) AS ReturnedQuantity
                    FROM StockTransactions
                    WHERE IsDeleted = 0
                      AND RelatedOrderDetailId IS NOT NULL
                    GROUP BY RelatedOrderDetailId
                ) ret ON ret.RelatedOrderDetailId = od.Id
                WHERE od.OrderId = @OrderId AND o.Status = {OrderStatuses.Completed} AND o.IsDeleted = 0
                  AND od.Quantity > COALESCE(ret.ReturnedQuantity, 0)
                ORDER BY od.Id", new { OrderId = orderId }).ToList();
        }

        public bool AddReimportTransaction(StockTransaction transaction, int orderId, int orderDetailId, out string error)
        {
            error = "";
            if (transaction.Quantity <= 0)
            {
                error = "Số lượng tái nhập phải lớn hơn 0.";
                return false;
            }

            using var conn = _context.GetConnection();
            if (conn.State != ConnectionState.Open)
                conn.Open();
            using var dbTransaction = conn.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                var source = conn.QueryFirstOrDefault<ReimportOrderSource>(@"
                    SELECT od.ProductId, od.Quantity, o.Status, COALESCE(p.ImportPrice, 0) AS ImportPrice
                    FROM OrderDetails od WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN Orders o WITH (UPDLOCK, HOLDLOCK) ON o.Id = od.OrderId
                    INNER JOIN Products p ON p.Id = od.ProductId
                    WHERE od.Id = @OrderDetailId AND od.OrderId = @OrderId
                      AND o.IsDeleted = 0 AND od.Quantity > 0",
                    new { OrderId = orderId, OrderDetailId = orderDetailId }, dbTransaction);

                if (source == null || source.Status != OrderStatuses.Completed)
                {
                    error = "Chỉ có thể tái nhập hàng từ đơn đã hoàn thành.";
                    dbTransaction.Rollback();
                    return false;
                }

                var alreadyReturned = conn.ExecuteScalar<int?>(@"
                    SELECT SUM(Quantity) FROM StockTransactions WITH (UPDLOCK, HOLDLOCK)
                    WHERE IsDeleted = 0 AND TransactionType = N'Reimport' AND RelatedOrderDetailId = @OrderDetailId",
                    new { OrderDetailId = orderDetailId }, dbTransaction) ?? 0;
                var remaining = source.Quantity - alreadyReturned;
                if (remaining <= 0 || transaction.Quantity > remaining)
                {
                    error = $"Số lượng có thể tái nhập còn {Math.Max(0, remaining)} sản phẩm.";
                    dbTransaction.Rollback();
                    return false;
                }

                transaction.ProductId = source.ProductId;
                transaction.TransactionType = StockTransactionTypes.Reimport;
                transaction.UnitPrice = source.ImportPrice;
                transaction.RelatedOrderDetailId = orderDetailId;
                // Mã tham chiếu dùng mã đơn người dùng nhìn thấy (#TH{orderId:D6});
                // liên kết đơn hàng thật nằm ở RelatedOrderDetailId, không ai parse ReferenceNumber này.
                transaction.ReferenceNumber = $"#TH{orderId:D6}";
                transaction.CreatedTime = DateTime.Now;
                transaction.TransactionDate = transaction.TransactionDate == default ? DateTime.Now : transaction.TransactionDate;
                transaction.IsDeleted = false;

                if (!UpdateInventoryInTransaction(conn, dbTransaction, transaction.ProductId, transaction.Quantity))
                {
                    error = "Không thể cập nhật tồn kho cho phiếu tái nhập.";
                    dbTransaction.Rollback();
                    return false;
                }

                conn.Execute(@"
                    INSERT INTO StockTransactions
                        (ProductId, Quantity, TransactionType, UnitPrice, ReferenceNumber, Reason, RelatedOrderDetailId,
                         TransactionDate, CreatedTime, CreatedBy, IsDeleted)
                    VALUES
                        (@ProductId, @Quantity, @TransactionType, @UnitPrice, @ReferenceNumber, @Reason, @RelatedOrderDetailId,
                         @TransactionDate, @CreatedTime, @CreatedBy, @IsDeleted)", transaction, dbTransaction);
                dbTransaction.Commit();
                return true;
            }
            catch
            {
                dbTransaction.Rollback();
                error = "Không thể lưu phiếu tái nhập. Vui lòng thử lại.";
                return false;
            }
        }

        private static int GetStockQuantityDelta(StockTransaction transaction) => transaction.TransactionType?.Trim().ToLowerInvariant() switch
        {
            // Return = hàng hoàn lại kho (hủy đơn) → cộng tồn, khớp InventoryService.ReturnInventory
            "import" or "restock" or "reimport" or "return" => Math.Abs(transaction.Quantity),
            "export" => -Math.Abs(transaction.Quantity),
            _ => transaction.Quantity
        };

        // Trả false khi biến động làm tồn kho xuống dưới 0. Tồn đang âm vẫn cho nhập/hoàn,
        // chỉ chặn các biến động âm làm âm thêm.
        private static bool UpdateInventoryInTransaction(System.Data.IDbConnection conn, IDbTransaction dbTransaction, int productId, int quantityChange)
        {
            var currentQuantity = conn.ExecuteScalar<int?>(
                "SELECT Quantity FROM ProductInventories WITH (UPDLOCK, HOLDLOCK) WHERE ProductId = @ProductId",
                new { ProductId = productId }, dbTransaction);

            if (currentQuantity.HasValue)
            {
                if (quantityChange < 0 && currentQuantity.Value + quantityChange < 0)
                    return false;
                conn.Execute(@"UPDATE ProductInventories SET Quantity = Quantity + @QuantityChange, UpdatedTime = GETDATE()
                               WHERE ProductId = @ProductId", new { ProductId = productId, QuantityChange = quantityChange }, dbTransaction);
            }
            else
            {
                if (quantityChange < 0)
                    return false;
                conn.Execute(@"INSERT INTO ProductInventories (ProductId, Quantity, LowStockThreshold, UpdatedTime)
                               VALUES (@ProductId, @Quantity, 5, GETDATE())",
                    new { ProductId = productId, Quantity = quantityChange }, dbTransaction);
            }
            return true;
        }

        public List<StockInventory> ListStockInventories()
        {
            using var conn = _context.GetConnection();
            return conn.Query<StockInventory>(
                @"SELECT pi.ProductId, p.ProductName, pi.Quantity as CurrentQuantity, pi.LowStockThreshold, pi.UpdatedTime as LastUpdated, GETDATE() as CreatedTime, COALESCE(p.ImportPrice, 0) as AverageCost, 1000 as MaxStockThreshold
                FROM ProductInventories pi
                LEFT JOIN Products p ON pi.ProductId = p.Id
                WHERE p.Id IS NULL OR p.IsDeleted = 0
                ORDER BY pi.Quantity ASC").ToList();
        }

        public List<StockInventory> ListStockInventories(int page, int pageSize, out int totalCount)
        {
            using var conn = _context.GetConnection();
            var safePage = Math.Max(1, page);
            var safePageSize = Math.Clamp(pageSize, 1, 100);
            using var result = conn.QueryMultiple(@"
                SELECT COUNT(1)
                FROM ProductInventories pi
                LEFT JOIN Products p ON p.Id = pi.ProductId
                WHERE p.Id IS NULL OR p.IsDeleted = 0;

                SELECT pi.ProductId, p.ProductName, pi.Quantity as CurrentQuantity, pi.LowStockThreshold,
                       pi.UpdatedTime as LastUpdated, GETDATE() as CreatedTime,
                       COALESCE(p.ImportPrice, 0) as AverageCost, 1000 as MaxStockThreshold
                FROM ProductInventories pi
                LEFT JOIN Products p ON pi.ProductId = p.Id
                WHERE p.Id IS NULL OR p.IsDeleted = 0
                ORDER BY pi.Quantity ASC, p.ProductName ASC
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;",
                new { Offset = (safePage - 1) * safePageSize, PageSize = safePageSize });

            totalCount = result.ReadFirst<int>();
            return result.Read<StockInventory>().ToList();
        }

        public (List<StockInventory> LowStock, List<StockInventory> OutOfStock) GetInventoryAlerts(int take)
        {
            using var conn = _context.GetConnection();
            var safeTake = Math.Clamp(take, 0, 100);
            var lowStock = conn.Query<StockInventory>(@"
                SELECT pi.ProductId, p.ProductName, pi.Quantity AS CurrentQuantity, pi.LowStockThreshold,
                       pi.UpdatedTime AS LastUpdated, GETDATE() AS CreatedTime,
                       COALESCE(p.ImportPrice, 0) AS AverageCost, 1000 AS MaxStockThreshold
                FROM ProductInventories pi
                LEFT JOIN Products p ON p.Id = pi.ProductId
                WHERE pi.Quantity > 0 AND pi.Quantity <= pi.LowStockThreshold
                  AND (p.Id IS NULL OR p.IsDeleted = 0)
                ORDER BY pi.Quantity, p.ProductName OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY", new { Take = safeTake }).ToList();
            var outOfStock = conn.Query<StockInventory>(@"
                SELECT pi.ProductId, p.ProductName, pi.Quantity AS CurrentQuantity, pi.LowStockThreshold,
                       pi.UpdatedTime AS LastUpdated, GETDATE() AS CreatedTime,
                       COALESCE(p.ImportPrice, 0) AS AverageCost, 1000 AS MaxStockThreshold
                FROM ProductInventories pi LEFT JOIN Products p ON p.Id = pi.ProductId
                WHERE pi.Quantity = 0
                  AND (p.Id IS NULL OR p.IsDeleted = 0)
                ORDER BY p.ProductName OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY", new { Take = safeTake }).ToList();
            return (lowStock, outOfStock);
        }

        public List<StockTransaction> ListRecentStockTransactions(int take, DateTime fromDate, DateTime toDate)
        {
            using var conn = _context.GetConnection();
            return conn.Query<StockTransaction>(@"
                SELECT TOP (@Take) st.*, p.ProductName, c.CustomerName AS CreatedByName
                FROM StockTransactions st
                LEFT JOIN Products p ON p.Id = st.ProductId
                LEFT JOIN Customers c ON c.Id = st.CreatedBy
                WHERE st.IsDeleted = 0 AND st.TransactionDate >= @FromDate AND st.TransactionDate <= @ToDate
                ORDER BY st.TransactionDate DESC", new { Take = Math.Clamp(take, 0, 100), FromDate = fromDate, ToDate = toDate }).ToList();
        }

        public List<StockTopExportData> ListTopExportProducts(DateTime fromDate, DateTime toDate, int take)
        {
            using var conn = _context.GetConnection();
            return conn.Query<StockTopExportData>(@"
                SELECT TOP (@Take) st.ProductId, COALESCE(p.ProductName, CONCAT(N'Sản phẩm #', st.ProductId)) AS ProductName,
                       SUM(ABS(st.Quantity)) AS Quantity
                FROM StockTransactions st LEFT JOIN Products p ON p.Id = st.ProductId
                WHERE st.IsDeleted = 0 AND st.TransactionType = N'Export'
                  AND st.TransactionDate >= @FromDate AND st.TransactionDate <= @ToDate
                GROUP BY st.ProductId, p.ProductName
                ORDER BY SUM(ABS(st.Quantity)) DESC, st.ProductId", new { Take = Math.Clamp(take, 0, 100), FromDate = fromDate, ToDate = toDate }).ToList();
        }

        public StockDashboardData GetStockDashboardData(DateTime fromDate, DateTime toDate)
        {
            using var conn = _context.GetConnection();
            return conn.QuerySingle<StockDashboardData>(@"
                SELECT COUNT(1) AS TransactionCount,
                       COALESCE(SUM(CASE WHEN TransactionType IN (N'Import', N'Restock', N'Reimport') THEN 1 ELSE 0 END), 0) AS ImportCount,
                       COALESCE(SUM(CASE WHEN TransactionType = N'Export' THEN 1 ELSE 0 END), 0) AS ExportCount
                FROM StockTransactions WHERE IsDeleted = 0 AND TransactionDate >= @FromDate AND TransactionDate <= @ToDate",
                new { FromDate = fromDate, ToDate = toDate });
        }

        public StockInventorySummary GetStockInventorySummary()
        {
            using var conn = _context.GetConnection();
            return conn.QuerySingle<StockInventorySummary>(@"
                SELECT
                    COUNT(1) AS ProductCount,
                    COALESCE(SUM(pi.Quantity), 0) AS TotalQuantity,
                    COALESCE(SUM(CASE WHEN pi.Quantity > 0 AND pi.Quantity <= pi.LowStockThreshold THEN 1 ELSE 0 END), 0) AS LowStockCount,
                    COALESCE(SUM(CASE WHEN pi.Quantity = 0 THEN 1 ELSE 0 END), 0) AS OutOfStockCount,
                    COALESCE(SUM(CASE WHEN pi.Quantity > 0 THEN pi.Quantity * COALESCE(p.ImportPrice, 0) ELSE 0 END), 0) AS InventoryValue
                FROM ProductInventories pi
                LEFT JOIN Products p ON pi.ProductId = p.Id
                WHERE p.Id IS NULL OR p.IsDeleted = 0");
        }

        public StockInventory? GetStockInventory(int productId)
        {
            using var conn = _context.GetConnection();
            return conn.QueryFirstOrDefault<StockInventory>(
                @"SELECT pi.ProductId, p.ProductName, pi.Quantity as CurrentQuantity, pi.LowStockThreshold, pi.UpdatedTime as LastUpdated, GETDATE() as CreatedTime, 0 as AverageCost, 1000 as MaxStockThreshold
                FROM ProductInventories pi
                LEFT JOIN Products p ON pi.ProductId = p.Id
                WHERE pi.ProductId = @ProductId",
                new { ProductId = productId });
        }

    }
}
