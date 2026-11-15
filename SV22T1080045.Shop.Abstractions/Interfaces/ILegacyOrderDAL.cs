using SV22T1080045.Shop.Abstractions.Models.Legacy;

namespace SV22T1080045.Shop.Abstractions.Interfaces
{
    /// <summary>
    /// Truy vấn đơn hàng NGOÀI cửa sổ ngày của luồng Staff — phục vụ workflow
    /// quản trị đơn legacy. Không giới hạn OrderDate = hôm nay.
    /// </summary>
    public interface ILegacyOrderDAL
    {
        LegacyOrderSearchResult Search(
            string? keyword,
            int? status,
            DateTime? fromDate,
            DateTime? toDate,
            int page,
            int pageSize);

        LegacyOrderDetail? GetDetail(int orderId);
    }
}
