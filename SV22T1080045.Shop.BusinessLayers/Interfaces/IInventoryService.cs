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

        /// <summary>
        /// Hoàn một phần kho theo từng OrderDetail (G2.4 P1): khóa OrderDetail
        /// UPDLOCK,HOLDLOCK, kiểm lũy kế đã hoàn, cộng tồn nguyên tử và ghi
        /// StockTransaction "ORDER-{orderId}-RETURN-L{detailId}-I{incidentId}"
        /// (duy nhất theo index filtered). All-or-nothing trong một transaction.
        /// </summary>
        /// <param name="returnQuantities">OrderDetailId → số lượng thực thu hồi đủ điều kiện bán lại</param>
        (bool Success, string Message) ReturnInventoryPartial(
            int orderId,
            int incidentId,
            int? staffId,
            IReadOnlyDictionary<int, int> returnQuantities,
            string reason);
    }
}
