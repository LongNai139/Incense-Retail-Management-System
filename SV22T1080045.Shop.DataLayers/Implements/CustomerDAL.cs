using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    public class CustomerDAL : ICustomerDAL
    {
        private readonly ShopDbContext _context;

        public CustomerDAL(ShopDbContext context)
        {
            _context = context;
        }

        public Customer? GetById(int id)
        {
            return _context.Customers
                .AsNoTracking()
                .Include(c => c.RoleEntity)
                .FirstOrDefault(c => !c.IsDeleted && c.Id == id);
        }

        public Customer? GetByPhone(string phone)
        {
            var normalizedPhone = phone.Trim();
            return _context.Customers
                .AsNoTracking()
                .Include(c => c.RoleEntity)
                .FirstOrDefault(c => !c.IsDeleted && c.Phone == normalizedPhone);
        }

        public List<Customer> ListAll()
        {
            return _context.Customers
                .AsNoTracking()
                .Where(c => !c.IsDeleted)
                .ToList();
        }

        public List<Customer> ListForPermissionAssignment()
        {
            return _context.Customers
                .AsNoTracking()
                .Where(c => !c.IsDeleted &&
                    ((c.RoleEntity == null && c.Role != CustomerRoles.Customer) ||
                     (c.RoleEntity != null && c.RoleEntity.Name != CustomerRoles.Customer)))
                .OrderBy(c => c.CustomerName)
                .Select(c => new Customer
                {
                    Id = c.Id,
                    CustomerName = c.CustomerName,
                    Phone = c.Phone,
                    Role = c.Role,
                    RoleId = c.RoleId
                })
                .ToList();
        }

        public int Add(Customer customer)
        {
            // Tự động gán RoleId nếu Role được set nhưng RoleId chưa có
            if (!string.IsNullOrWhiteSpace(customer.Role) && customer.RoleId == null)
            {
                customer.RoleId = _context.Roles
                    .Where(r => r.Name == customer.Role)
                    .Select(r => (int?)r.Id)
                    .FirstOrDefault();
            }

            _context.Customers.Add(customer);
            _context.SaveChanges();
            return customer.Id;
        }

        public bool UpdateProfile(Customer customer)
        {
            var existing = _context.Customers
                .FirstOrDefault(c => !c.IsDeleted && c.Id == customer.Id);
            if (existing == null)
                return false;

            existing.CustomerName = customer.CustomerName;
            existing.Email = customer.Email;
            existing.Address = customer.Address;
            existing.RoleId = customer.RoleId;

            _context.SaveChanges();
            return true;
        }

        public bool Update(Customer customer)
        {
            var existing = _context.Customers
                .FirstOrDefault(c => !c.IsDeleted && c.Id == customer.Id);
            if (existing == null)
                return false;

            existing.CustomerName = customer.CustomerName;
            existing.Phone = customer.Phone;
            existing.Email = customer.Email;
            existing.Address = customer.Address;
            if (!string.IsNullOrEmpty(customer.Password))
                existing.Password = customer.Password;

            _context.SaveChanges();
            return true;
        }

        // Compare-and-swap: chỉ ghi hash mới khi giá trị lưu trữ vẫn đúng giá trị đã đọc.
        // Ngăn hai instance (Admin/Web) hoặc thay đổi mật khẩu đồng thời bị ghi đè.
        public bool TryUpdatePasswordIfUnchanged(int customerId, string expectedStoredPassword, string newPasswordHash)
        {
            var affected = _context.Database.ExecuteSqlInterpolated(
                $"UPDATE Customers SET Password = {newPasswordHash} WHERE Id = {customerId} AND Password = {expectedStoredPassword} AND IsDeleted = 0");
            return affected == 1;
        }

        public bool Delete(int id)
        {
            var existing = _context.Customers
                .FirstOrDefault(c => !c.IsDeleted && c.Id == id);
            if (existing == null)
                return false;

            existing.IsDeleted = true;
            _context.SaveChanges();
            return true;
        }

        public bool PhoneExists(string phone, int? excludeId = null)
        {
            var normalized = phone.Trim();
            return _context.Customers
                .Any(c => !c.IsDeleted && c.Phone == normalized && (!excludeId.HasValue || c.Id != excludeId.Value));
        }
    }
}
