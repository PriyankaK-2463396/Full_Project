namespace cts_quiz_backend.DTOs.Option
{
    public class UpdateOptionDto
    {
        public int? OptionId { get; set; }  // Null for new options
        public string? OptionText { get; set; }
        public bool? IsCorrect { get; set; }
    }
}
