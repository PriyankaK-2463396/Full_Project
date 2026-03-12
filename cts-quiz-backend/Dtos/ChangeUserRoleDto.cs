using System.ComponentModel.DataAnnotations;

namespace cts_quiz_backend.Dtos
{
    public class ChangeUserRoleDto
    {
        [Required]
        public int RoleId { get; set; }
    }
}