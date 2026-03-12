using cts_quiz_backend.DTOs.Option;

namespace cts_quiz_backend.DTOs.Question
{
    public class UpdateQuestionDto
    {
        public int? QuizId { get; set; }
        public string? QuestionText { get; set; }
        public string? QuestionType { get; set; }
        public string? Category { get; set; }
        public string? DifficultyLevel { get; set; }
        public string? UpdatedBy { get; set; }
        public string? Status { get; set; }
        public string? Tags { get; set; }
        public int? TimerSeconds { get; set; }
        public List<UpdateOptionDto>? Options { get; set; }
    }
}