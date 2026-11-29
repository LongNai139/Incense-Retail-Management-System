using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Phòng ban tổ chức. Department KHÔNG cấp quyền — quyền vẫn qua Roles/Permissions.
    /// </summary>
    [Table("Departments")]
    public class Department
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string Code { get; set; } = "";

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = "";

        [MaxLength(500)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        /// <summary>Phòng ban hệ thống không cho phép xóa.</summary>
        public bool IsSystem { get; set; } = false;

        public DateTime CreatedTime { get; set; } = DateTime.Now;

        public virtual ICollection<DepartmentAssignment> Assignments { get; set; } = new List<DepartmentAssignment>();
    }
}
