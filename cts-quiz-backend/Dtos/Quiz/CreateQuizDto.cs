namespace cts_quiz_backend.DTOs.Quiz
{
    public class CreateQuizDto
    {
        public string? QuizName { get; set; }
        public string? QuizNumber { get; set; }
        public string? Category { get; set; }
        public long? TemplateId { get; set; } // ✅ Changed from int? to long?
        public string? CreatedBy { get; set; }
        public string? Status { get; set; }
        public List<CreateQuestionDto>? Questions { get; set; }
    }

    public class CreateQuestionDto
    {
        public string? QuestionText { get; set; }
        public string? QuestionType { get; set; }
        public string? Category { get; set; }
        public string? DifficultyLevel { get; set; }
        public string? Tags { get; set; }
        public int? TimerSeconds { get; set; }
        public List<CreateOptionDto>? Options { get; set; }
    }

    public class CreateOptionDto
    {
        public string? OptionText { get; set; }
        public bool? IsCorrect { get; set; }
    }
}