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

        /// <summary>
        /// Rollback transaction do service SỞ HỮU + detach toàn bộ tracked
        /// entities — database rollback không khôi phục EF Change Tracker.
        /// CHỈ gọi khi ownsTransaction = true; ambient transaction thuộc caller.
        /// </summary>
        private void RollbackOwned(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction)
        {
            transaction.Rollback();
            _context.ChangeTracker.Clear();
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
                // Trừ kho cho mỗi order detail, theo ProductId TĂNG DẦN để mọi
                // writer cập nhật ProductInventories theo cùng một thứ tự khóa
                // (chống deadlock giữa các checkout/return đồng thời).
                // UPDATE có điều kiện Quantity >= needed → atomic ở mức database,
                // chống oversell kể cả khi caller không chạy serializable transaction.
                foreach (var detail in order.OrderDetails.OrderBy(d => d.ProductId))
                {
                    var product = _context.Products
                        .FirstOrDefault(p => p.Id == detail.ProductId);

                    if (product == null)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
                        return (false, $"Sản phẩm {detail.ProductId} không tồn tại");
                    }

                    var rows = _context.ProductInventories
                        .Where(i => i.ProductId == detail.ProductId && i.Quantity >= detail.Quantity)
                        .ExecuteUpdate(s => s
                            .SetProperty(i => i.Quantity, i => i.Quantity - detail.Quantity)
                            .SetProperty(i => i.UpdatedTime, DateTime.Now));

                    if (rows == 0)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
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
                    RollbackOwned(transaction);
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
                // Hoàn kho cho mỗi order detail, theo ProductId TĂNG DẦN —
                // cùng canonical lock order với DeductInventory/ReturnInventoryPartial.
                foreach (var detail in order.OrderDetails.OrderBy(d => d.ProductId))
                {
                    var product = _context.Products
                        .Include(p => p.Inventory)
                        .FirstOrDefault(p => p.Id == detail.ProductId);

                    if (product == null)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
                        return (false, $"Sản phẩm {detail.ProductId} không tồn tại");
                    }

                    var inventory = product.Inventory;
                    if (inventory == null)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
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
                    RollbackOwned(transaction);
                return (false, $"Lỗi hoàn kho: {ex.Message}");
            }
        }

        /// <summary>
        /// Hoàn một phần kho theo từng OrderDetail (G2.4): chỉ số lượng thực
        /// thu hồi đủ điều kiện bán lại mới cộng vào tồn — hàng hỏng/thất lạc
        /// KHÔNG truyền vào đây. Khóa Orders → OrderDetails (UPDLOCK,HOLDLOCK,
        /// OrderDetailId tăng dần) → đọc lại OrderedQty + lũy kế đã hoàn →
        /// ExecuteUpdate cộng tồn nguyên tử → insert StockTransaction cùng tx.
        /// Reference "ORDER-{orderId}-RETURN-L{detailId}-I{incidentId}" được bảo
        /// vệ bởi UX_StockTransactions_PartialReturnRef; retry cùng incident
        /// trả idempotent, không cộng tồn lần hai.
        /// </summary>
        public (bool Success, string Message) ReturnInventoryPartial(
            int orderId,
            int incidentId,
            int? staffId,
            IReadOnlyDictionary<int, int> returnQuantities,
            string reason)
        {
            if (orderId <= 0 || incidentId <= 0)
                return (false, "Dữ liệu không hợp lệ");
            if (returnQuantities == null || returnQuantities.Count == 0)
                return (false, "Chưa nhập số lượng hoàn kho");
            if (returnQuantities.Any(kv => kv.Key <= 0 || kv.Value <= 0))
                return (false, "Số lượng hoàn kho phải lớn hơn 0");
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
                return (false, "Lý do hoàn kho là bắt buộc (tối đa 500 ký tự)");
            reason = reason.Trim();

            var ownsTransaction = _context.Database.CurrentTransaction == null;
            var transaction = _context.Database.CurrentTransaction ?? _context.Database.BeginTransaction();
            try
            {
                // Khóa Orders trước OrderDetails (canonical order)
                var lockedOrder = _context.Orders
                    .FromSqlRaw("SELECT * FROM Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", orderId)
                    .AsNoTracking()
                    .FirstOrDefault();
                if (lockedOrder == null || lockedOrder.IsDeleted)
                {
                    if (ownsTransaction) RollbackOwned(transaction);
                    return (false, "Đơn hàng không tồn tại");
                }

                // Hoàn kho toàn bộ kiểu cũ ORDER-{id}-RETURN (RelatedOrderDetailId=NULL)
                // không suy ra được số lượng theo dòng → chặn mọi partial sau đó.
                var legacyFullReturn = _context.StockTransactions
                    .Any(t => t.ReferenceNumber == $"ORDER-{orderId}-RETURN"
                        && t.TransactionType == StockTransactionTypes.Return
                        && !t.IsDeleted);
                if (legacyFullReturn)
                {
                    if (ownsTransaction) transaction.Commit();
                    return (false, "Đơn hàng đã được hoàn kho toàn bộ trước đó, không thể hoàn một phần");
                }

                var productIds = _context.OrderDetails.AsNoTracking()
                    .Where(d => d.OrderId == orderId)
                    .Select(d => d.ProductId)
                    .ToList();
                var products = _context.Products.AsNoTracking()
                    .Where(p => productIds.Contains(p.Id))
                    .ToDictionary(p => p.Id, p => p.ProductName);

                var appliedRefs = new List<string>();
                var pending = new List<(int DetailId, int ProductId, int Qty, string Reference, string? ProductName)>();
                // Pass 1 — khóa OrderDetail theo Id tăng dần, re-read số liệu
                // SAU lock, validate lũy kế. Chưa đụng ProductInventories.
                foreach (var detailId in returnQuantities.Keys.OrderBy(x => x))
                {
                    var requestedQty = returnQuantities[detailId];
                    var detail = _context.OrderDetails
                        .FromSqlRaw("SELECT * FROM OrderDetails WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", detailId)
                        .AsNoTracking()
                        .FirstOrDefault();
                    if (detail == null || detail.OrderId != orderId)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
                        return (false, $"Dòng chi tiết #{detailId} không thuộc đơn hàng này");
                    }

                    var reference = $"ORDER-{orderId}-RETURN-L{detailId}-I{incidentId}";
                    // Idempotent: cùng incident + cùng dòng đã ghi → bỏ qua,
                    // không cộng tồn lần hai.
                    var alreadyApplied = _context.StockTransactions
                        .Any(t => t.ReferenceNumber == reference
                            && t.TransactionType == StockTransactionTypes.Return
                            && !t.IsDeleted);
                    if (alreadyApplied)
                    {
                        appliedRefs.Add(reference);
                        continue;
                    }

                    var orderedQty = detail.Quantity;
                    var alreadyReturned = _context.StockTransactions
                        .Where(t => t.RelatedOrderDetailId == detailId
                            && t.TransactionType == StockTransactionTypes.Return
                            && !t.IsDeleted)
                        .Sum(t => (int?)t.Quantity) ?? 0;
                    var remaining = orderedQty - alreadyReturned;
                    if (requestedQty > remaining)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
                        return (false,
                            $"Dòng #{detailId}: yêu cầu hoàn {requestedQty} vượt số lượng còn được hoàn ({remaining}/{orderedQty})");
                    }

                    pending.Add((detailId, detail.ProductId, requestedQty, reference,
                        products.GetValueOrDefault(detail.ProductId)));
                }

                // Pass 2 — cập nhật ProductInventories theo ProductId TĂNG DẦN
                // (canonical lock order, chống deadlock với checkout/return khác).
                foreach (var item in pending.OrderBy(p => p.ProductId))
                {
                    var rows = _context.ProductInventories
                        .Where(i => i.ProductId == item.ProductId)
                        .ExecuteUpdate(s => s
                            .SetProperty(i => i.Quantity, i => i.Quantity + item.Qty)
                            .SetProperty(i => i.UpdatedTime, DateTime.Now));
                    if (rows == 0)
                    {
                        if (ownsTransaction) RollbackOwned(transaction);
                        return (false, $"Không tìm thấy tồn kho cho sản phẩm của dòng #{item.DetailId}");
                    }
                }

                // Pass 3 — ghi StockTransaction trong cùng transaction.
                foreach (var item in pending.OrderBy(p => p.DetailId))
                {
                    _context.StockTransactions.Add(new StockTransaction
                    {
                        ProductId = item.ProductId,
                        ProductName = item.ProductName,
                        TransactionType = StockTransactionTypes.Return,
                        Quantity = item.Qty,
                        Reason = reason,
                        ReferenceNumber = item.Reference,
                        RelatedOrderDetailId = item.DetailId,
                        TransactionDate = DateTime.Now,
                        CreatedTime = DateTime.Now,
                        CreatedBy = staffId is > 0 ? staffId.Value : null,
                        IsDeleted = false
                    });
                    appliedRefs.Add(item.Reference);
                }

                _context.SaveChanges();
                if (ownsTransaction)
                    transaction.Commit();
                return (true, $"Hoàn kho {appliedRefs.Count} dòng thành công");
            }
            catch (DbUpdateException)
            {
                if (ownsTransaction) RollbackOwned(transaction);
                // index duy nhất UX_StockTransactions_PartialReturnRef: nếu mọi ref
                // yêu cầu đã tồn tại sau rollback → request này là replay hợp lệ.
                var allApplied = returnQuantities.Keys.All(id =>
                    _context.StockTransactions.Any(t =>
                        t.ReferenceNumber == $"ORDER-{orderId}-RETURN-L{id}-I{incidentId}"
                        && t.TransactionType == StockTransactionTypes.Return
                        && !t.IsDeleted));
                if (allApplied)
                    return (true, "Kho đã được hoàn cho yêu cầu này trước đó");
                return (false, "Giao dịch bị trùng, vui lòng thử lại");
            }
            catch (Exception ex)
            {
                if (ownsTransaction)
                    RollbackOwned(transaction);
                return (false, $"Lỗi hoàn kho: {ex.Message}");
            }
        }
    }
}
