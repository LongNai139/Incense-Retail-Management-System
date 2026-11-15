namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    /// <summary>
    /// Vé đăng nhập một lần giữa storefront và backoffice.
    /// Chỉ lưu hash SHA-256; consume dùng conditional UPDATE nguyên tử
    /// nên hai request đồng thời không thể cùng tiêu thụ một vé.
    /// </summary>
    public interface IAuthTicketService
    {
        /// <summary>Phát hành vé mới cho customer, trả về vé gốc (chỉ hiện 1 lần).</summary>
        string IssueBackofficeTicket(int customerId, string? returnUrl = null);

        /// <summary>
        /// Tiêu thụ vé: trả về CustomerId nếu vé hợp lệ, chưa dùng, chưa hết hạn;
        /// null trong mọi trường hợp còn lại. Mỗi vé chỉ tiêu thụ được 1 lần.
        /// </summary>
        int? ConsumeBackofficeTicket(string? ticket);
    }
}
