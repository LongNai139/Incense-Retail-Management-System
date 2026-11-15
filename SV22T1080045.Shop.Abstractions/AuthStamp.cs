using System.Security.Cryptography;
using System.Text;

namespace SV22T1080045.Shop.Abstractions
{
    public static class AuthStamp
    {
        public const string ClaimType = "pwd_stamp";

        public static string Create(string? storedPasswordHash)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(storedPasswordHash ?? string.Empty));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
    }
}
