using SV22T1080045.Shop.DomainModels.Warehouse;
using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.Abstractions.Contracts.Warehouse;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface IWarehouseService
    {
        // Stock Transaction methods
        List<StockTransaction> ListStockTransactions(int productId, DateTime? fromDate, DateTime? toDate, string? transactionType, string? reference, int page, int pageSize, out int totalCount);
        StockTransaction? GetStockTransaction(int id);
        int AddStockTransaction(StockTransactionRequest request, out string error);
        List<ReimportOrderOption> ListOrdersForReimport();
        List<ReimportOrderOption> SearchReimportOrders(string? keyword);
        List<ReimportOrderLine> ListReimportOrderLines(int orderId);
        bool AddReimportTransaction(ReimportStockRequest request, out string error);

        // Stock Inventory methods
        List<StockInventory> ListStockInventories();
        List<StockInventory> ListStockInventories(int page, int pageSize, out int totalCount);
        (List<StockInventory> LowStock, List<StockInventory> OutOfStock) GetInventoryAlerts(int take);
        List<StockTransaction> ListRecentStockTransactions(int take, DateTime fromDate, DateTime toDate);
        List<StockTopExportData> ListTopExportProducts(DateTime fromDate, DateTime toDate, int take);
        StockDashboardData GetStockDashboardData(DateTime fromDate, DateTime toDate);
        StockInventorySummary GetStockInventorySummary();
        StockInventory? GetStockInventory(int productId);
    }
}
