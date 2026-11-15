namespace SV22T1080045.Shop.Models.ViewModels.Account;

public class BackofficeLoginBridgeViewModel
{
    public string BackofficeLoginUrl { get; set; } = "";

    /// <summary>Vé đăng nhập một lần — không chứa mật khẩu.</summary>
    public string Ticket { get; set; } = "";
    public string ReturnUrl { get; set; } = "/Management";
}
