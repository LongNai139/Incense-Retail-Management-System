using SV22T1080045.Shop.Abstractions.Contracts.Partners;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>
    /// Tạo đơn hàng đối tác (bán sỉ). Giá luôn resolve lại từ PartnerPrices
    /// trong OrderService.InitOrder — service này chỉ dựng form và chuyển tiếp.
    /// </summary>
    public interface IPartnerOrderService
    {
        /// <summary>Null khi partner không tồn tại hoặc không ở trạng thái Active.</summary>
        PartnerOrderFormData? GetFormData(int partnerId);

        (bool Success, string Message, int OrderId) CreateOrder(PartnerOrderSubmitInput input, int actorId);
    }
}
