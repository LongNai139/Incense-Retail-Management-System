using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Ghi chú thủ công trên sổ doanh thu theo ngày (cột "Ghi chú" của sheet Excel:
    /// nghỉ bán, Tết, sự kiện…). Một ngày một ghi chú, nhập tay khi cần.
    /// </summary>
    [Table("RevenueLedgerNotes")]
    public class RevenueLedgerNote : _BaseEntity
    {
        /// <summary>Ngày ghi chú (không giờ).</summary>
        public DateTime NoteDate { get; set; }

        public string? Note { get; set; }

        /// <summary>Nhân viên cập nhật gần nhất.</summary>
        public int? UpdatedBy { get; set; }

        public DateTime? UpdatedTime { get; set; }
    }
}
