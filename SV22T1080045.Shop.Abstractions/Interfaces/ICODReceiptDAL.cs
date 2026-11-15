using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.Abstractions.Interfaces
{
    public interface ICODReceiptDAL
    {
        CODReceipt? GetById(int id);
        CODReceiptListItem? GetListItemById(int id);
        List<CODReceiptListItem> GetRecentListItems(int take, string? status = null);
        List<CODReceipt> GetByOrderId(int orderId);
        CODReceipt? GetByOrderIdAndIdempotencyKey(int orderId, string idempotencyKey);
        decimal GetVerifiedTotalByOrderId(int orderId);
        int Add(CODReceipt receipt);
        bool Update(CODReceipt receipt);
        bool ExistsByIdempotencyKey(int orderId, string idempotencyKey, int? excludeId = null);
    }
}
