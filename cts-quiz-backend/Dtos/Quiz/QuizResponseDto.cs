using System;

namespace cts_quiz_backend.DTOs.Quiz
{
    public class QuizResponseDto
    {
        public int QuizId { get; set; }
        public string? QuizName { get; set; }
        public string? QuizNumber { get; set; }
        public string? Category { get; set; }
        public int QuestionCount { get; set; }
        public long? TemplateId { get; set; } // ✅ Changed from int? to long?
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? Status { get; set; }
    }
}