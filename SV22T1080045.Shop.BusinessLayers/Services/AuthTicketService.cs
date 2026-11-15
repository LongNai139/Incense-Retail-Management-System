using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;
using System.Security.Cryptography;
using System.Text;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Triển khai vé một lần trên bảng LoginTickets (dùng chung cho cả
    /// storefront lẫn backoffice vì cùng một database).
    /// </summary>
    public class AuthTicketService : IAuthTicketService
    {
        /// <summary>Mục đích duy nhất hiện tại — vé không dùng chéo ngữ cảnh auth.</summary>
        public const string BackofficePurpose = "BackofficeLogin";

        /// <summary>Vé chỉ sống đủ lâu cho một lần redirect liên-app.</summary>
        private static readonly TimeSpan TicketLifetime = TimeSpan.FromMinutes(2);

        private readonly ShopDbContext _context;

        public AuthTicketService(ShopDbContext context)
        {
            _context = context;
        }

        public string IssueBackofficeTicket(int customerId, string? returnUrl = null)
        {
            var ticket = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            var trimmedReturnUrl = returnUrl?.Trim();
            if (trimmedReturnUrl?.Length > 200)
                trimmedReturnUrl = trimmedReturnUrl[..200];

            _context.LoginTickets.Add(new LoginTicket
            {
                TicketHash = Hash(ticket),
                CustomerId = customerId,
                Purpose = BackofficePurpose,
                ReturnUrl = string.IsNullOrEmpty(trimmedReturnUrl) ? null : trimmedReturnUrl,
                ExpiresAt = DateTime.Now.Add(TicketLifetime),
                CreatedAt = DateTime.Now
            });
            _context.SaveChanges();

            return ticket;
        }

        public int? ConsumeBackofficeTicket(string? ticket)
        {
            if (string.IsNullOrWhiteSpace(ticket) || ticket.Length > 100)
                return null;

            var hash = Hash(ticket.Trim());
            var now = DateTime.Now;

            // Conditional UPDATE nguyên tử: chỉ request đầu tiên ghi được
            // ConsumedAt — request thứ hai nhận 0 rows → vé đã bị tiêu thụ.
            var consumed = _context.LoginTickets
                .Where(t => t.TicketHash == hash
                    && t.Purpose == BackofficePurpose
                    && t.ConsumedAt == null
                    && t.ExpiresAt > now)
                .ExecuteUpdate(s => s.SetProperty(t => t.ConsumedAt, now));

            if (consumed == 0)
                return null;

            return _context.LoginTickets
                .Where(t => t.TicketHash == hash)
                .Select(t => (int?)t.CustomerId)
                .FirstOrDefault();
        }

        private static string Hash(string ticket)
            => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ticket)));

        private static string Base64UrlEncode(byte[] bytes)
            => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
