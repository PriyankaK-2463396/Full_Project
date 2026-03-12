namespace cts_quiz_backend.Dtos
{
    public sealed class QuizOptionDto
    {
        public string OptionText { get; set; } = "";
        public bool IsCorrect { get; set; }
    }

    public sealed class QuizQuestionDto
    {
        public string QuestionText { get; set; } = "";
        public string Type { get; set; } = "";
        public string Difficulty { get; set; } = "";
        public string Category { get; set; } = "";
        public List<string>? Tags { get; set; }
        public int? TimeLimit { get; set; }
        public List<QuizOptionDto> Options { get; set; } = new();
    }

    public sealed class QuizMetaDto
    {
        public string QuizNumber { get; set; } = "";
        public string QuizTitle { get; set; } = "";
        public string QuizDescription { get; set; } = "";
        public string Category { get; set; } = "";
        public string Difficulty { get; set; } = "";
        public int TimeLimit { get; set; }
        public string CreatedBy { get; set; } = "";
    }

    public sealed class PublishPayloadDto
    {
        public string QuizTitle { get; set; } = "";
        public string QuizDescription { get; set; } = "";
        public string Category { get; set; } = "";
        public string Difficulty { get; set; } = "";
        public int TimeLimit { get; set; }
        public string CreatedBy { get; set; } = "";
        public List<QuizQuestionDto> Questions { get; set; } = new();
    }

    public sealed class CreateQuizResponseDto
    {
        public int QuizId { get; set; }
        public string QuizNumber { get; set; } = "";
        public int QuestionCount { get; set; }
    }

    // ===== Response DTOs =====
    public sealed class QuizListResponseDto
    {
        public int QuizId { get; set; }
        public string QuizNumber { get; set; } = "";
        public string QuizName { get; set; } = "";
        public string Category { get; set; } = "";
        public int QuestionCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Status { get; set; } = "";
    }

    public sealed class QuizDetailsResponseDto
    {
        public QuizMetaResponseDto Quiz { get; set; } = new();
        public List<QuestionResponseDto> Questions { get; set; } = new();
    }

    public sealed class QuizMetaResponseDto
    {
        public int QuizId { get; set; }
        public string QuizNumber { get; set; } = "";
        public string QuizName { get; set; } = "";
        public string Category { get; set; } = "";
        public string CreatedBy { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public string Status { get; set; } = "";
    }

    public sealed class QuestionResponseDto
    {
        public int QuestionId { get; set; }
        public string Text { get; set; } = "";
        public string Type { get; set; } = "";
        public string Difficulty { get; set; } = "";
        public string Category { get; set; } = "";
        public int TimerSeconds { get; set; }
        public string[] Tags { get; set; } = Array.Empty<string>();
        public List<OptionResponseDto> Options { get; set; } = new();
    }

    public sealed class OptionResponseDto
    {
        public int OptionId { get; set; }
        public string Text { get; set; } = "";
        public bool IsCorrect { get; set; }
    }
}
