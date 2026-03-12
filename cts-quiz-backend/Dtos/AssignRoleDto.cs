using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace cts_quiz_backend.Dto
{
    public class AssignRoleDto
    {
        [Required]
        [JsonPropertyName("employeeId")]
        public required string EmployeeId { get; set; }

        [Required]
        [JsonPropertyName("roleName")]
        public required string RoleName { get; set; }
    }
}