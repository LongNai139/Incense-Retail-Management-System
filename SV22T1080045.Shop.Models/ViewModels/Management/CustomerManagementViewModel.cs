namespace SV22T1080045.Shop.Models.ViewModels.Management
{
    public class CustomerManagementViewModel
    {
        public List<CustomerManagementRowViewModel> Customers { get; set; } = new();
        public CustomerManagementRowViewModel? SelectedCustomer { get; set; }
        public List<CustomerPurchaseHistoryViewModel> SelectedCustomerHistory { get; set; } = new();
        public bool ShowFullCustomerHistory { get; set; }

        // Form thêm/sửa khách hàng (null = không hiển thị form)
        public CustomerFormViewModel? CustomerForm { get; set; }
        public bool CanAddCustomer { get; set; }
        public bool CanEditCustomer { get; set; }
        public bool CanDeleteCustomer { get; set; }
        public int? EditingCustomerId { get; set; }
    }
}