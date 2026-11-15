using SV22T1080045.Shop.Abstractions.Models.Staff;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface IInventoryService
    {
        /// <summary>
        /// Kiểm tra tồn kho cho đơn hàng
        /// </summary>
        (bool IsValid, List<InventoryCheckResult> InventoryChecks) CheckInventory(int orderId);

        /// <summary>
        /// Đơn hàng đã được trừ kho chưa (tồn tại StockTransaction Export ORDER-{id})
        /// </summary>
        bool HasDeduction(int orderId);

        /// <summary>
        /// Trừ kho cho đơn hàng
        /// </summary>
        (bool Success, string Message) DeductInventory(int orderId, int? staffId);

        /// <summary>
        /// Hoàn kho cho đơn hàng bị hủy
        /// </summary>
        (bool Success, string Message) ReturnInventory(int orderId, int? staffId);
    }
}
