namespace SV22T1080045.Shop.Admin.Extensions
{
    /// <summary>
    /// Che masking PII phia server cho response JSON/backoffice.
    /// Mot noi duy nhat dinh nghia dang mask — tranh lap o nhieu controller/view.
    /// </summary>
    public static class PiiMask
    {
        public static string Phone(string? phone)
        {
            if (string.IsNullOrWhiteSpace(phone))
                return "***";
            return phone.Trim().Length <= 4 ? $"***{phone.Trim()}" : $"***{phone.Trim()[^4..]}";
        }

        public static string Email(string? email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return "Chưa có";

            var parts = email.Trim().Split('@');
            if (parts.Length != 2)
                return "***";

            var name = parts[0].Length <= 2 ? parts[0][0] + "***" : parts[0][..2] + "***";
            return $"{name}@{parts[1]}";
        }

        /// <summary>Dia chi chi giu doan cuoi de doi chieu khi can — phan dau an.</summary>
        public static string Address(string? address)
        {
            if (string.IsNullOrWhiteSpace(address))
                return "***";

            var trimmed = address.Trim();
            return trimmed.Length <= 10 ? "***" : $"***{trimmed[^10..]}";
        }
    }
}
