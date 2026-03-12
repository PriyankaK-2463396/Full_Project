namespace cts_quiz_backend.DTOs.Question
{
    public class QuestionDetailDto
    {
        public int QuestionId { get; set; }
        public string QuestionText { get; set; } = string.Empty;
        public string QuestionType { get; set; } = string.Empty;
        public int TimerSeconds { get; set; } = 30;
        public List<OptionDetailDto> Options { get; set; } = new List<OptionDetailDto>();
    }

    public class OptionDetailDto
    {
        public int OptionId { get; set; }
        public string OptionText { get; set; } = string.Empty;
        // Note: IsCorrect is NOT included for participant view
    }
}
