using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace cts_quiz_backend.Dto
{
    public class LoginDto
    {
        [Required]
        [JsonPropertyName("employeeId")]
        public required string EmployeeId { get; set; }

        [Required]
        [JsonPropertyName("password")]
        public required string Password { get; set; }
    }
}
