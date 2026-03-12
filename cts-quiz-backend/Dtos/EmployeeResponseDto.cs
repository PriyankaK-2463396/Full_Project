namespace cts_quiz_backend.Dtos
{
    public class EmployeeResponseDto
    {
        public int Id { get; set; }
        public string EmployeeId { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime? UpdatedAtUtc { get; set; }
        public List<EmployeeRoleDto> EmployeeRoles { get; set; } = new List<EmployeeRoleDto>();
    }

    public class EmployeeRoleDto
    {
        public int RoleId { get; set; }
        public string RoleName { get; set; } = null!;
    }
}
