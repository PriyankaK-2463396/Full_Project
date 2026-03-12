namespace cts_quiz_backend.DTOs.Option
{
    public class OptionResponseDto
    {
        public int OptionId { get; set; }
        public int? QuestionId { get; set; }
        public string? OptionText { get; set; }
        public bool? IsCorrect { get; set; }
    }
}