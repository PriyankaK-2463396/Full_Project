namespace cts_quiz_backend.DTOs.Option
{
    public class CreateOptionDto
    {
        public string? OptionText { get; set; }
        public bool? IsCorrect { get; set; }
    }
}