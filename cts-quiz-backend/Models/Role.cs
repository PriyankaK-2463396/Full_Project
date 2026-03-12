using System;
using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class Role
{
    public int RoleId { get; set; }  // Back to int to match database

    public string RoleName { get; set; } = null!;

    public virtual ICollection<EmployeeRole> EmployeeRoles { get; set; } = new List<EmployeeRole>();
}
