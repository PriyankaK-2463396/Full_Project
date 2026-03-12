using System.ComponentModel.DataAnnotations;

namespace cts_quiz_backend.Dtos.Auth
{
    public class LoginRequestDto
    {
        [Required]
        [StringLength(50)]
        public string EmployeeId { get; set; } = string.Empty;
        
        [Required]
        [StringLength(100)]
        public string Password { get; set; } = string.Empty;
    }

    public class LoginResponseDto
    {
        public bool Success { get; set; }
        public UserDto? User { get; set; }
        public string? Token { get; set; }
        public string? Message { get; set; }
        public string? RedirectUrl { get; set; }
    }

    public class UserDto
    {
        public string? EmployeeId { get; set; }
        public string? Email { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public List<string> Roles { get; set; } = new();
    }
}