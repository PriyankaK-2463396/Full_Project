using System.ComponentModel.DataAnnotations;

namespace cts_quiz_backend.Dtos
{
    public class UpdateUserStatusDto
    {
        [Required]
        public bool IsActive { get; set; }
    }
}