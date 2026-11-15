namespace SV22T1080045.Shop.Models.ViewModels.Management
{
    /// <summary>
    /// Form thêm/sửa khách hàng trên trang quản lý khách hàng.
    /// Password chỉ dùng một chiều (nhập mới), không bao giờ hiển thị lại.
    /// </summary>
    public class CustomerFormViewModel
    {
        public int Id { get; set; }
        public string CustomerName { get; set; } = "";
        public string Phone { get; set; } = "";
        public string? Email { get; set; }
        public string? Address { get; set; }
        public string? Password { get; set; }
        public string? ConfirmPassword { get; set; }
    }
}
