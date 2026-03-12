namespace cts_quiz_backend.Dtos
{
    public class RoleDto
    {
        public int RoleId { get; set; }
        public string RoleName { get; set; } = null!;
    }

    public class AssignRoleDto
    {
        public string? EmployeeId { get; set; }
        public int RoleId { get; set; }
    }
}
