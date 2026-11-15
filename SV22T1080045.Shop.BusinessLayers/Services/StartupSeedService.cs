using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class StartupSeedService : IStartupSeedService
    {
        private readonly ICustomerDAL _customerDAL;
        private readonly IPasswordHasherService _passwordHasherService;
        private readonly IRoleDAL _roleDAL;
        private readonly IConfiguration _configuration;
        private readonly IHostEnvironment _environment;

        public StartupSeedService(
            ICustomerDAL customerDAL,
            IPasswordHasherService passwordHasherService,
            IRoleDAL roleDAL,
            IConfiguration configuration,
            IHostEnvironment environment)
        {
            _customerDAL = customerDAL;
            _passwordHasherService = passwordHasherService;
            _roleDAL = roleDAL;
            _configuration = configuration;
            _environment = environment;
        }

        public void SeedStaffAccounts()
        {
            // Không seed tài khoản mật khẩu yếu mặc định.
            // Chỉ tạo tài khoản staff khi Seed:StaffPassword được cấu hình rõ ràng (dev/staging).
            var staffPassword = _configuration["Seed:StaffPassword"];
            if (string.IsNullOrWhiteSpace(staffPassword))
                return;

            var hashedPassword = _passwordHasherService.Hash(staffPassword);

            // Lấy RoleId cho Staff
            var staffRole = _roleDAL.GetByName(CustomerRoles.Staff);
            int? staffRoleId = staffRole?.Id;

            var staffAccounts = new[]
            {
                new Customer
                {
                    CustomerName = "Nhan vien ban hang 01",
                    Phone = "0911000001",
                    Password = hashedPassword,
                    Role = CustomerRoles.Staff,
                    RoleId = staffRoleId,
                    Address = "Cua hang Huong Tram",
                    Email = "staff01@tramhuong.local",
                    CreatedTime = DateTime.Now,
                    IsDeleted = false
                },
                new Customer
                {
                    CustomerName = "Nhan vien kho 02",
                    Phone = "0911000002",
                    Password = hashedPassword,
                    Role = CustomerRoles.Staff,
                    RoleId = staffRoleId,
                    Address = "Cua hang Huong Tram",
                    Email = "staff02@tramhuong.local",
                    CreatedTime = DateTime.Now,
                    IsDeleted = false
                }
            };

            foreach (var account in staffAccounts)
            {
                if (_customerDAL.GetByPhone(account.Phone) == null)
                    _customerDAL.Add(account);
            }
        }

        // Nâng cấp mật khẩu plaintext legacy: giá trị cũ trong DB chính là mật khẩu,
        // nên hash trực tiếp giữ nguyên khả năng đăng nhập.
        public void UpgradeLegacyPlaintextPasswords()
        {
            // Production: chỉ chạy khi được bật tường minh sau khi đã backup
            // (Seed:UpgradeLegacyPasswords=true). Dev/Staging luôn chạy.
            if (_environment.IsProduction() &&
                !string.Equals(_configuration["Seed:UpgradeLegacyPasswords"], "true", StringComparison.OrdinalIgnoreCase))
                return;

            foreach (var customer in _customerDAL.ListAll())
            {
                var stored = customer.Password;
                if (string.IsNullOrWhiteSpace(stored) || stored.Contains('.'))
                    continue;

                var hash = _passwordHasherService.Hash(stored);
                // CAS update: nếu mật khẩu đã đổi (user tự reset / instance kia vừa nâng cấp)
                // thì không ghi đè — hash mới vẫn hợp lệ vì cùng plaintext.
                _customerDAL.TryUpdatePasswordIfUnchanged(customer.Id, stored, hash);
            }
        }
    }
}
