using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Vé đăng nhập một lần giữa storefront (7126) và backoffice (7127).
    /// Chỉ lưu hash SHA-256 của vé — không lưu vé gốc, không lưu mật khẩu.
    /// </summary>
    [Table("LoginTickets")]
    public class LoginTicket
    {
        [Key]
        public int Id { get; set; }

        /// <summary>SHA-256 hex của vé ngẫu nhiên (64 ký tự).</summary>
        [MaxLength(64)]
        public string TicketHash { get; set; } = "";

        /// <summary>Khách hàng được vé đại diện (Customer.Id).</summary>
        public int CustomerId { get; set; }

        /// <summary>Mục đích sử dụng, ví dụ "BackofficeLogin" — vé không dùng chéo ngữ cảnh.</summary>
        [MaxLength(40)]
        public string Purpose { get; set; } = "";

        [MaxLength(200)]
        public string? ReturnUrl { get; set; }

        public DateTime ExpiresAt { get; set; }

        /// <summary>Thời điểm tiêu thụ — NULL = chưa dùng. Consume là conditional UPDATE nguyên tử.</summary>
        public DateTime? ConsumedAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
