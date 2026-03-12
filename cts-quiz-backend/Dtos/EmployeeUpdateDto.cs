using System.ComponentModel.DataAnnotations;

namespace cts_quiz_backend.Dtos
{
    public class EmployeeUpdateDto
    {

        public string EmployeeId { get; set; } = default!;
     
        [Required, EmailAddress, MaxLength(255)]
        public string EmployeeEmail { get; set; } = default!;

        [Required, MaxLength(255)]
        public string FirstName { get; set; } = default!;
        [Required, MaxLength(255)]
        public string LastName { get; set; } = default!;

        public bool Status { get; set; }
    }
}
