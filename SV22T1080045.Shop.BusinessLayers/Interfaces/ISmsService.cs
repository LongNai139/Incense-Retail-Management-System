namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface ISmsService
    {
        Task<bool> Send(string phone, string message);
    }
}
