using Microsoft.AspNetCore.Http;

namespace SV22T1080045.Shop.Payments.VnPay
{
    public interface IVnPayService
    {
        bool IsConfigured { get; }
        string CreatePaymentUrl(int orderId, decimal amount, string orderInfo, string ipAddress, string returnUrl, string? ipnUrl = null);
        VnPayReturnResult ReadReturn(IQueryCollection query);
        VnPayReturnResult ReadIpn(IQueryCollection query);
    }
}
