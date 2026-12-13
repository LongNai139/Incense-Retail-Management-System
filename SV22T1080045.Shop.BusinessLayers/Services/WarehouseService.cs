using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.Abstractions.Contracts.Warehouse;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class WarehouseService : IWarehouseService
    {
        private readonly IWarehouseDAL _warehouseDAL;

        public WarehouseService(IWarehouseDAL warehouseDAL)
        {
            _warehouseDAL = warehouseDAL;
        }

        public List<StockTransaction> ListStockTransactions(int productId, DateTime? fromDate, DateTime? toDate, string? transactionType, string? reference, int page, int pageSize, out int totalCount)
        {
            return _warehouseDAL.ListStockTransactions(productId, fromDate, toDate, transactionType?.Trim(), reference?.Trim(), page, pageSize, out totalCount);
        }

        public StockTransaction? GetStockTransaction(int id)
        {
            return _warehouseDAL.GetStockTransaction(id);
        }

        public int AddStockTransaction(StockTransactionRequest request, out string error)
        {
            error = "";
            var transaction = new StockTransaction
            {
                ProductId = request.ProductId,
                Quantity = request.Quantity,
                TransactionType = request.TransactionType?.Trim() ?? "",
                UnitPrice = request.UnitPrice,
                ReferenceNumber = request.ReferenceNumber?.Trim(),
                Reason = request.Reason?.Trim(),
                TransactionDate = request.TransactionDate,
                CreatedBy = request.CreatedBy
            };
            var type = request.TransactionType?.Trim() ?? "";
            var isAdjustment = string.Equals(type, StockTransactionTypes.Adjustment, StringComparison.OrdinalIgnoreCase);

            if (request.UnitPrice < 0 || request.Quantity == 0 || (!isAdjustment && request.Quantity < 0))
            {
                error = "Số lượng phải khác 0 và đơn giá không được âm.";
                return 0;
            }

            // VND nguyên: đơn giá trên phiếu kho cũng phải là số nguyên.
            if (request.UnitPrice != decimal.Truncate(request.UnitPrice))
            {
                error = "Đơn giá phải là số nguyên (VND).";
                return 0;
            }

            switch (type.ToLowerInvariant())
            {
                case "import":
                case "restock":
                    if (request.Quantity < 0)
                    {
                        error = "Số lượng nhập kho phải lớn hơn 0.";
                        return 0;
                    }
                    if (string.IsNullOrWhiteSpace(request.ReferenceNumber))
                    {
                        error = "Vui lòng nhập mã tham chiếu (hóa đơn, mã đơn...) cho phiếu nhập kho.";
                        return 0;
                    }
                    break;
                case "export":
                    if (request.Quantity <= 0)
                    {
                        error = "Số lượng xuất kho phải lớn hơn 0.";
                        return 0;
                    }
                    if (string.IsNullOrWhiteSpace(request.Reason))
                    {
                        error = "Vui lòng nhập lý do xuất kho.";
                        return 0;
                    }
                    break;
                case "adjustment":
                    if (string.IsNullOrWhiteSpace(request.Reason))
                    {
                        error = "Vui lòng nhập lý do điều chỉnh tồn kho.";
                        return 0;
                    }
                    break;
                case "reimport":
                    error = "Hàng trả của khách được tái nhập qua chức năng Tái nhập hàng trả.";
                    return 0;
                default:
                    error = "Loại giao dịch kho không hợp lệ.";
                    return 0;
            }

            transaction.CreatedTime = DateTime.Now;
            transaction.TransactionDate = transaction.TransactionDate == default ? DateTime.Now : transaction.TransactionDate;
            transaction.IsDeleted = false;

            return _warehouseDAL.AddStockTransaction(transaction, out error);
        }

        public List<ReimportOrderOption> ListOrdersForReimport() => _warehouseDAL.ListOrdersForReimport();

        public List<ReimportOrderOption> SearchReimportOrders(string? keyword) => _warehouseDAL.SearchReimportOrders(keyword);

        public List<ReimportOrderLine> ListReimportOrderLines(int orderId) => _warehouseDAL.ListReimportOrderLines(orderId);

        public bool AddReimportTransaction(ReimportStockRequest request, out string error)
        {
            if (request.Quantity <= 0)
            {
                error = "Số lượng tái nhập phải lớn hơn 0.";
                return false;
            }
            return _warehouseDAL.AddReimportTransaction(new StockTransaction
            {
                Quantity = request.Quantity,
                Reason = request.Reason?.Trim(),
                TransactionDate = request.TransactionDate,
                CreatedBy = request.CreatedBy
            }, request.OrderId, request.OrderDetailId, out error);
        }

        public List<StockInventory> ListStockInventories()
        {
            return _warehouseDAL.ListStockInventories();
        }

        public List<StockInventory> ListStockInventories(int page, int pageSize, out int totalCount)
        {
            return _warehouseDAL.ListStockInventories(page, pageSize, out totalCount);
        }

        public (List<StockInventory> LowStock, List<StockInventory> OutOfStock) GetInventoryAlerts(int take)
            => _warehouseDAL.GetInventoryAlerts(Math.Clamp(take, 0, 100));

        public List<StockTransaction> ListRecentStockTransactions(int take, DateTime fromDate, DateTime toDate)
            => _warehouseDAL.ListRecentStockTransactions(Math.Clamp(take, 0, 100), fromDate, toDate);

        public List<StockTopExportData> ListTopExportProducts(DateTime fromDate, DateTime toDate, int take)
            => _warehouseDAL.ListTopExportProducts(fromDate, toDate, Math.Clamp(take, 0, 100));

        public StockDashboardData GetStockDashboardData(DateTime fromDate, DateTime toDate)
            => _warehouseDAL.GetStockDashboardData(fromDate, toDate);

        public StockInventorySummary GetStockInventorySummary()
        {
            return _warehouseDAL.GetStockInventorySummary();
        }

        public StockInventory? GetStockInventory(int productId)
        {
            return _warehouseDAL.GetStockInventory(productId);
        }
    }
}
