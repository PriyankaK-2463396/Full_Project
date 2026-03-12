using System.ComponentModel.DataAnnotations;

namespace cts_quiz_backend.Dtos
{
    public class EmployeeCreateDto
    {

        [Required, EmailAddress, MaxLength(255)]
        public string EmployeeEmail { get; set; } = default!;

        [Required, MaxLength(255)]
        public string FirstName { get; set; } = default!;

        [Required, MaxLength(255)]
        public string LastName { get; set; } = default!;

        public bool IsActive { get; set; } = true;

    }
}
