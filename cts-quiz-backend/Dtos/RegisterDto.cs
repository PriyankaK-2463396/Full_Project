using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace cts_quiz_backend.Dto
{
    public class RegisterDto
    {
        [Required]
        [JsonPropertyName("employeeId")]
        public required string EmployeeId { get; set; }

        [Required]
        [EmailAddress]
        [JsonPropertyName("email")]
        public required string Email { get; set; }

        [Required]
        [JsonPropertyName("firstName")]
        public required string FirstName { get; set; }

        [Required]
        [JsonPropertyName("lastName")]
        public required string LastName { get; set; }

        [Required]
        [MinLength(8)]
        [JsonPropertyName("password")]
        public required string Password { get; set; }
    }
}
