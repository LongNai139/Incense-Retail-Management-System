using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Abstractions.Contracts.Partners
{
    /// <summary>
    /// Input tạo/sửa Partner — CHỈ chứa các trường form được phép chỉnh sửa.
    /// Không chứa PartnerCode, CreatedBy, CreatedTime, UpdatedTime, IsDeleted,
    /// EmailVerified, EmailVerifiedAt → chống overposting/mass-assignment.
    /// PartnerCode do hệ thống tự sinh; trạng thái xác minh email do luồng riêng quản lý.
    /// </summary>
    public class PartnerSaveRequest
    {
        /// <summary>0 = tạo mới; &gt;0 = cập nhật Partner có Id này.</summary>
        public int Id { get; set; }

        public string CompanyName { get; set; } = "";
        public string? TaxCode { get; set; }
        public string? ContactName { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Status { get; set; }
        public decimal? CreditLimit { get; set; }
        public int? PaymentTermDays { get; set; }
        public string? DefaultPaymentArrangement { get; set; }
        public string? Address { get; set; }
        public string? Notes { get; set; }

        /// <summary>Ánh xạ sang entity chỉ với trường editable — trường hệ thống giữ default.</summary>
        public Partner ToPartner() => new()
        {
            Id = Id,
            CompanyName = CompanyName,
            TaxCode = TaxCode,
            ContactName = ContactName,
            Phone = Phone,
            Email = Email,
            Status = Status ?? "",
            CreditLimit = CreditLimit,
            PaymentTermDays = PaymentTermDays,
            DefaultPaymentArrangement = DefaultPaymentArrangement ?? "",
            Address = Address,
            Notes = Notes
        };

        /// <summary>Entity → request để đổ lại form khi validation thất bại.</summary>
        public static PartnerSaveRequest FromPartner(Partner p) => new()
        {
            Id = p.Id,
            CompanyName = p.CompanyName,
            TaxCode = p.TaxCode,
            ContactName = p.ContactName,
            Phone = p.Phone,
            Email = p.Email,
            Status = p.Status,
            CreditLimit = p.CreditLimit,
            PaymentTermDays = p.PaymentTermDays,
            DefaultPaymentArrangement = p.DefaultPaymentArrangement,
            Address = p.Address,
            Notes = p.Notes
        };
    }
}
