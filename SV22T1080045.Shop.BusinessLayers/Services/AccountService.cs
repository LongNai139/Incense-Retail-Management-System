using SV22T1080045.Shop.Abstractions;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class AccountService : IAccountService
    {
        private readonly ICustomerDAL _customerDAL;
        private readonly IPasswordHasherService _passwordHasherService;
        private readonly IRoleDAL _roleDAL;

        public AccountService(
            ICustomerDAL customerDAL,
            IPasswordHasherService passwordHasherService,
            IRoleDAL roleDAL)
        {
            _customerDAL = customerDAL;
            _passwordHasherService = passwordHasherService;
            _roleDAL = roleDAL;
        }

        public Customer? GetCustomerById(int id)
        {
            return _customerDAL.GetById(id);
        }

        public Customer? Login(string phone, string password)
        {
            var customer = _customerDAL.GetByPhone(phone.Trim());
            if (customer == null || string.IsNullOrWhiteSpace(customer.Password))
                return null;

            return _passwordHasherService.Verify(password, customer.Password) ? customer : null;
        }

        public string? GetEffectiveRoleName(Customer? customer)
        {
            if (customer == null)
                return null;

            if (!string.IsNullOrWhiteSpace(customer.RoleEntity?.Name))
                return customer.RoleEntity.Name;

            if (customer.RoleId.HasValue)
            {
                var role = _roleDAL.GetById(customer.RoleId.Value);
                if (!string.IsNullOrWhiteSpace(role?.Name))
                    return role.Name;
            }

            return customer.Role;
        }

        public bool IsBackofficeRole(string? role)
        {
            var roleName = role?.Trim();
            if (string.IsNullOrWhiteSpace(roleName))
                return false;

            var roleDefinition = _roleDAL.GetByName(roleName);
            return roleDefinition != null &&
                !string.Equals(roleDefinition.Name, CustomerRoles.Customer, StringComparison.OrdinalIgnoreCase);
        }

        public bool Register(Customer data)
        {
            var phone = PhoneNumberHelper.NormalizeVietnameseMobile(data.Phone);
            if (_customerDAL.GetByPhone(phone) != null)
                return false;

            data.Role = CustomerRoles.Customer;
            data.CustomerName = data.CustomerName?.Trim() ?? "";
            data.Phone = phone;
            data.Password = data.Password?.Trim() ?? "";
            data.Address = data.Address?.Trim();
            data.Email = data.Email?.Trim();

            if (string.IsNullOrWhiteSpace(data.CustomerName) ||
                string.IsNullOrWhiteSpace(data.Phone) ||
                string.IsNullOrWhiteSpace(data.Password))
            {
                return false;
            }

            // Đồng bộ RoleId (bảng Roles) với cột Role dạng chuỗi trong giai đoạn chuyển tiếp
            var role = _roleDAL.GetByName(data.Role);
            data.RoleId = role?.Id;

            data.Password = _passwordHasherService.Hash(data.Password);
            return _customerDAL.Add(data) > 0;
        }

        public bool UpdateProfile(int id, string customerName, string? email, string? address)
        {
            var existing = _customerDAL.GetById(id);
            if (existing == null)
                return false;

            var normalizedName = customerName?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(normalizedName))
                return false;

            existing.CustomerName = normalizedName;
            existing.Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
            existing.Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();

            return _customerDAL.UpdateProfile(existing);
        }

        public string GenerateOTP()
        {
            return System.Security.Cryptography.RandomNumberGenerator
                .GetInt32(0, 1_000_000).ToString("D6");
        }
    }
}
