using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>
    /// Quản lý hồ sơ khách hàng phía backoffice (CRUD).
    /// Không dùng cho self-service đăng ký/đổi profile của khách — đó là AccountService.
    /// </summary>
    public interface ICustomerService
    {
        Customer? GetById(int id);

        /// <summary>
        /// Tạo mới (customer.Id == 0) hoặc cập nhật hồ sơ khách hàng.
        /// password: chỉ set khi tạo mới có nhập mật khẩu, hoặc khi sửa có nhập mật khẩu mới (sẽ hash).
        /// </summary>
        (bool Success, string Message, int Id) Save(Customer customer, string? password);

        /// <summary>
        /// Xóa mềm khách hàng. Không cho xóa chính tài khoản đang đăng nhập.
        /// </summary>
        (bool Success, string Message) Delete(int id, int currentUserId);
    }
}
