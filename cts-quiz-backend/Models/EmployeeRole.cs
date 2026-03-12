using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace cts_quiz_backend.Models;

public partial class EmployeeRole
{
    public int EmployeeRoleId { get; set; }

    [MaxLength(450)]
    public string EmployeeId { get; set; } = null!;

    public int RoleId { get; set; }  // Back to int to match database

    [Column("AssignedAtUtc")]
    public DateTime AssignedAtUtc { get; set; }

    public virtual Employee Employee { get; set; } = null!;

    public virtual Role Role { get; set; } = null!;
}
