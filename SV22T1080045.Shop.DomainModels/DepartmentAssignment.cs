using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Phân công nhân viên vào phòng ban. AssignedTo = null nghĩa là assignment đang hiệu lực.
    /// Chuyển phòng ban = đóng assignment cũ (AssignedTo + EndedBy) rồi tạo assignment mới.
    /// Không xóa lịch sử phân công.
    /// </summary>
    [Table("DepartmentAssignments")]
    public class DepartmentAssignment
    {
        [Key]
        public int Id { get; set; }

        public int CustomerId { get; set; }

        public int DepartmentId { get; set; }

        /// <summary>Phòng ban chính (tối đa 1 assignment IsPrimary đang active mỗi nhân viên).</summary>
        public bool IsPrimary { get; set; } = false;

        public DateTime AssignedFrom { get; set; } = DateTime.Now;

        /// <summary>Null = đang hiệu lực; có giá trị = đã kết thúc.</summary>
        public DateTime? AssignedTo { get; set; }

        public int AssignedBy { get; set; }

        public int? EndedBy { get; set; }

        public DateTime CreatedTime { get; set; } = DateTime.Now;

        [ForeignKey(nameof(CustomerId))]
        public virtual Customer? Customer { get; set; }

        [ForeignKey(nameof(DepartmentId))]
        public virtual Department? Department { get; set; }
    }
}
