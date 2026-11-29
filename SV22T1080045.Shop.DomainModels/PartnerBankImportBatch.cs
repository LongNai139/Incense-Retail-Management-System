using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Một lần import sao kê ngân hàng — Phase 7.
    /// Chỉ lưu metadata; không lưu nội dung file.
    /// </summary>
    [Table("PartnerBankImportBatches")]
    public class PartnerBankImportBatch : _BaseEntity
    {
        /// <summary>Tên file gốc do người dùng upload (tham khảo).</summary>
        [Required, MaxLength(260)]
        public string FileName { get; set; } = "";

        /// <summary>Tài khoản ngân hàng nhận tiền (do người dùng khai báo cho file).</summary>
        [Required, MaxLength(100)]
        public string AccountIdentifier { get; set; } = "";

        public int TotalRows { get; set; }
        public int ImportedCount { get; set; }
        public int DuplicateCount { get; set; }
        public int ErrorCount { get; set; }

        public int ImportedBy { get; set; }
    }
}
