using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Abstractions.Interfaces
{
    public interface ICustomerDAL
    {
        Customer? GetById(int id);
        Customer? GetByPhone(string phone);
        List<Customer> ListAll();
        List<Customer> ListForPermissionAssignment();
        int Add(Customer customer);
        bool UpdateProfile(Customer customer);
        bool Update(Customer customer);
        bool TryUpdatePasswordIfUnchanged(int customerId, string expectedStoredPassword, string newPasswordHash);
        bool Delete(int id);
        bool PhoneExists(string phone, int? excludeId = null);
    }
}
