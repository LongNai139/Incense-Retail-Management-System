using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>Loại kỳ của mục tiêu doanh thu.</summary>
    public static class RevenueTargetPeriodTypes
    {
        public const int Month = 1;
        public const int Quarter = 2;
        public const int Year = 3;
    }

    /// <summary>
    /// Mục tiêu doanh thu do quản trị nhập tay, gắn với một kỳ cụ thể
    /// (tháng / quý / năm). Toàn công ty — chưa có mục tiêu theo phòng ban.
    /// </summary>
    [Table("RevenueTargets")]
    public class RevenueTarget : _BaseEntity
    {
        /// <summary><see cref="RevenueTargetPeriodTypes"/>: 1=Tháng, 2=Quý, 3=Năm.</summary>
        public int PeriodType { get; set; }

        public int Year { get; set; }

        /// <summary>Tháng 1-12 (PeriodType=Month), Quý 1-4 (PeriodType=Quarter), 0 với PeriodType=Year.</summary>
        public int Period { get; set; }

        public decimal TargetAmount { get; set; }

        public string? Note { get; set; }
    }
}
