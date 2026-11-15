using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Models.Staff;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class InventoryService : IInventoryService
    {
        private readonly ShopDbContext _context;

        public InventoryService(ShopDbContext context)
        {
            _context = context;
        }

        public (bool IsValid, List<InventoryCheckResult> InventoryChecks) CheckInventory(int orderId)
        {
            var order = _context.Orders
                .Include(o => o.OrderDetails)
                .FirstOrDefault(o => o.Id == orderId && !o.IsDeleted);

            if (order == null)
                return (false, new List<InventoryCheckResult>());

            var inventoryChecks = new List<InventoryCheckResult>();
            var productIds = order.OrderDetails.Select(d => d.ProductId).Distinct().ToList();
            var products = _context.Products
                .Include(p => p.Inventory)
                .Where(p => productIds.Contains(p.Id))
                .ToDictionary(p => p.Id);

            foreach (var detail in order.OrderDetails)
            {
                var product = products.GetValueOrDefault(detail.ProductId);
                var availableQuantity = product?.Inventory?.Quantity ?? 0;

                inventoryChecks.Add(new InventoryCheckResult
                {
                    ProductId = detail.ProductId,
                    ProductName = product?.ProductName ?? "Unknown",
                    RequestedQuantity = detail.Quantity,
                    AvailableQuantity = availableQuantity,
                    IsSufficient = availableQuantity >= detail.Quantity
                });
            }

            var isValid = inventoryChecks.All(c => c.IsSufficient);
            return (isValid, inventoryChecks);
        }

        public bool HasDeduction(int orderId)
        {
            return _context.StockTransactions
                .Any(t => t.ReferenceNumber == $"ORDER-{orderId}"
                    && t.TransactionType == StockTransactionTypes.Export
                    && !t.IsDeleted);
        }

        public (bool Success, string Message) DeductInventory(int orderId, int? staffId)
        {
            var order = _context.Orders
                .Include(o => o.OrderDetails)
                .FirstOrDefault(o => o.Id == orderId && !o.IsDeleted);

            if (order == null)
                return (false, "Đơn hàng không tồn tại");

            // Idempotency: đơn này đã trừ kho rồi thì không trừ lần nữa
            if (HasDeduction(orderId))
                return (true, "Kho đã được trừ cho đơn hàng này");

            var ownsTransaction = _context.Database.CurrentTransaction == null;
            var transaction = _context.Database.CurrentTransaction ?? _context.Database.BeginTransaction();
            try
            {
                // Trừ kho cho mỗi order detail.
                // UPDATE có điều kiện Quantity >= needed → atomic ở mức database,
                // chống oversell kể cả khi caller không chạy serializable transaction.
                foreach (var detail in order.OrderDetails)
                {
                    var product = _context.Products
                        .FirstOrDefault(p => p.Id == detail.ProductId);

                    if (product == null)
                    {
                        if (ownsTransaction) transaction.Rollback();
                        return (false, $"Sản phẩm {detail.ProductId} không tồn tại");
                    }

                    var rows = _context.ProductInventories
                        .Where(i => i.ProductId == detail.ProductId && i.Quantity >= detail.Quantity)
                        .ExecuteUpdate(s => s
                            .SetProperty(i => i.Quantity, i => i.Quantity - detail.Quantity)
                            .SetProperty(i => i.UpdatedTime, DateTime.Now));

                    if (rows == 0)
                    {
                        if (ownsTransaction) transaction.Rollback();
                        return (false, $"Không đủ tồn kho cho sản phẩm {product.ProductName}");
                    }

                    // Ghi StockTransaction
                    var stockTransaction = new StockTransaction
                    {
                        ProductId = product.Id,
                        ProductName = product.ProductName,
                        TransactionType = StockTransactionTypes.Export,
                        Quantity = detail.Quantity,
                        Reason = "Bán hàng",
                        ReferenceNumber = $"ORDER-{orderId}",
                        TransactionDate = DateTime.Now,
                        CreatedTime = DateTime.Now,
                        CreatedBy = staffId is > 0 ? staffId.Value : null,
                        IsDeleted = false
                    };
                    _context.StockTransactions.Add(stockTransaction);
                }

                _context.SaveChanges();
                if (ownsTransaction)
                    transaction.Commit();
                return (true, "Trừ kho thành công");
            }
            catch (Exception ex)
            {
                if (ownsTransaction)
                    transaction.Rollback();
                return (false, $"Lỗi trừ kho: {ex.Message}");
            }
        }

        public (bool Success, string Message) ReturnInventory(int orderId, int? staffId)
        {
            var order = _context.Orders
                .Include(o => o.OrderDetails)
                .FirstOrDefault(o => o.Id == orderId && !o.IsDeleted);

            if (order == null)
                return (false, "Đơn hàng không tồn tại");

            var alreadyReturned = _context.StockTransactions
                .Any(t => t.ReferenceNumber == $"ORDER-{orderId}-RETURN"
                    && t.TransactionType == StockTransactionTypes.Return
                    && !t.IsDeleted);
            if (alreadyReturned)
                return (true, "Kho đã được hoàn cho đơn hàng này");

            var ownsTransaction = _context.Database.CurrentTransaction == null;
            var transaction = _context.Database.CurrentTransaction ?? _context.Database.BeginTransaction();
            try
            {
                // Hoàn kho cho mỗi order detail
                foreach (var detail in order.OrderDetails)
                {
                    var product = _context.Products
                        .Include(p => p.Inventory)
                        .FirstOrDefault(p => p.Id == detail.ProductId);

                    if (product == null)
                    {
                        if (ownsTransaction) transaction.Rollback();
                        return (false, $"Sản phẩm {detail.ProductId} không tồn tại");
                    }

                    var inventory = product.Inventory;
                    if (inventory == null)
                    {
                        if (ownsTransaction) transaction.Rollback();
                        return (false, $"Không tìm thấy tồn kho cho sản phẩm {product.ProductName}");
                    }

                    inventory.Quantity += detail.Quantity;
                    inventory.UpdatedTime = DateTime.Now;

                    // Ghi StockTransaction
                    var stockTransaction = new StockTransaction
                    {
                        ProductId = product.Id,
                        ProductName = product.ProductName,
                        TransactionType = StockTransactionTypes.Return,
                        Quantity = detail.Quantity,
                        Reason = "Hoàn kho do hủy đơn",
                        ReferenceNumber = $"ORDER-{orderId}-RETURN",
                        TransactionDate = DateTime.Now,
                        CreatedTime = DateTime.Now,
                        CreatedBy = staffId is > 0 ? staffId.Value : null,
                        IsDeleted = false
                    };
                    _context.StockTransactions.Add(stockTransaction);
                }

                _context.SaveChanges();
                if (ownsTransaction)
                    transaction.Commit();
                return (true, "Hoàn kho thành công");
            }
            catch (Exception ex)
            {
                if (ownsTransaction)
                    transaction.Rollback();
                return (false, $"Lỗi hoàn kho: {ex.Message}");
            }
        }
    }
}
