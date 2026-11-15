using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.Abstractions.Interfaces
{
    public interface IDebtExceptionDAL
    {
        DebtException? GetById(int id);
        List<DebtException> GetByOrderId(int orderId);
        List<DebtException> GetActiveByOrderId(int orderId);
        DebtExceptionListItem? GetListItemById(int id);
        /// <summary>Trang danh sách ngoại lệ kèm join đơn hàng/khách, sắp xếp mới nhất trước.</summary>
        List<DebtExceptionListItem> GetExceptionPage(int page, int pageSize, out int totalCount, string? status = null, string? exceptionType = null);
        int Add(DebtException exception);
        bool Update(DebtException exception);
        bool ExistsActiveException(int orderId, string exceptionType);
    }
}
