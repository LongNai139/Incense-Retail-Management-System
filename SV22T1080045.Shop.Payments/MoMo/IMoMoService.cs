using Microsoft.AspNetCore.Http;

namespace SV22T1080045.Shop.Payments.MoMo
{
    public interface IMoMoService
    {
        bool IsConfigured { get; }
        Task<MoMoPaymentResult> CreatePaymentAsync(
            int orderId,
            decimal amount,
            string orderInfo,
            string redirectUrl,
            string ipnUrl,
            CancellationToken cancellationToken = default);

        // IPN: MoMo POST JSON body (không phải query string)
        MoMoIpnResult ReadIpnBody(string jsonBody);
        MoMoIpnResult ReadReturn(IQueryCollection query);
    }
}
