namespace cts_quiz_backend.DTOs.Quiz
{
    public class UpdateQuizDto
    {
        public string? QuizName { get; set; }
        public string? QuizNumber { get; set; }
        public long? TemplateId { get; set; } // ✅ Changed from int? to long?
        public string? UpdatedBy { get; set; }
        public string? Status { get; set; }
    }
}