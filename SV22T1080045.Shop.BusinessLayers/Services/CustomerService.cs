using SV22T1080045.Shop.Abstractions;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class CustomerService : ICustomerService
    {
        private const int MaxNameLength = 100;
        private const int MaxAddressLength = 200;

        private readonly ICustomerDAL _customerDal;
        private readonly IPasswordHasherService _passwordHasher;

        public CustomerService(ICustomerDAL customerDal, IPasswordHasherService passwordHasher)
        {
            _customerDal = customerDal;
            _passwordHasher = passwordHasher;
        }

        public Customer? GetById(int id) => _customerDal.GetById(id);

        public (bool Success, string Message, int Id) Save(Customer customer, string? password)
        {
            var isNew = customer.Id <= 0;
            var existing = isNew ? null : _customerDal.GetById(customer.Id);
            if (!isNew && existing == null)
                return (false, "Khách hàng không tồn tại.", 0);
            if (!isNew && !string.Equals(EffectiveRoleName(existing!), CustomerRoles.Customer, StringComparison.OrdinalIgnoreCase))
                return (false, "Chỉ quản lý tài khoản khách hàng.", 0);

            var name = customer.CustomerName?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(name))
                return (false, "Họ tên không được để trống.", 0);
            if (name.Length > MaxNameLength)
                return (false, $"Họ tên tối đa {MaxNameLength} ký tự.", 0);

            var phone = PhoneNumberHelper.NormalizeVietnameseMobile(customer.Phone);
            if (!PhoneNumberHelper.IsVietnameseMobile(phone))
                return (false, "Số điện thoại không hợp lệ.", 0);

            var email = string.IsNullOrWhiteSpace(customer.Email) ? null : customer.Email.Trim();
            if (email != null && (email.Length > 100 || !email.Contains('@')))
                return (false, "Email không hợp lệ.", 0);

            var address = string.IsNullOrWhiteSpace(customer.Address) ? null : customer.Address.Trim();
            if (address != null && address.Length > MaxAddressLength)
                return (false, $"Địa chỉ tối đa {MaxAddressLength} ký tự.", 0);

            var excludeId = isNew ? (int?)null : customer.Id;
            if (_customerDal.PhoneExists(phone, excludeId))
                return (false, "Số điện thoại đã tồn tại.", 0);

            var hashedPassword = string.IsNullOrWhiteSpace(password) ? null : _passwordHasher.Hash(password.Trim());
            if (hashedPassword != null && hashedPassword.Length > 200)
                return (false, "Mật khẩu quá dài.", 0);

            if (isNew)
            {
                var created = new Customer
                {
                    CustomerName = name,
                    Phone = phone,
                    Email = email,
                    Address = address,
                    Password = hashedPassword,
                    Role = CustomerRoles.Customer
                };
                var id = _customerDal.Add(created);
                return id > 0
                    ? (true, "Thêm khách hàng thành công.", id)
                    : (false, "Không thể thêm khách hàng.", 0);
            }

            existing!.CustomerName = name;
            existing.Phone = phone;
            existing.Email = email;
            existing.Address = address;
            if (hashedPassword != null)
                existing.Password = hashedPassword;

            return _customerDal.Update(existing)
                ? (true, "Cập nhật khách hàng thành công.", existing.Id)
                : (false, "Không thể cập nhật khách hàng.", 0);
        }

        private static string? EffectiveRoleName(Customer customer) =>
            customer.RoleEntity?.Name ?? customer.Role;

        public (bool Success, string Message) Delete(int id, int currentUserId)
        {
            if (id <= 0)
                return (false, "Khách hàng không hợp lệ.");
            if (id == currentUserId)
                return (false, "Không thể xóa tài khoản đang đăng nhập.");

            var customer = _customerDal.GetById(id);
            if (customer == null)
                return (false, "Khách hàng không tồn tại.");
            if (!string.Equals(EffectiveRoleName(customer), CustomerRoles.Customer, StringComparison.OrdinalIgnoreCase))
                return (false, "Chỉ quản lý tài khoản khách hàng.");

            return _customerDal.Delete(id)
                ? (true, "Đã xóa khách hàng.")
                : (false, "Không thể xóa khách hàng.");
        }
    }
}
