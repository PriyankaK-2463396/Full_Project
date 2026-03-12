namespace cts_quiz_backend.DTOs.Publish
{
    public class CreatePublishDto
    {
        public int? QuizId { get; set; }
        public int? QuestionId { get; set; }
        public string? PublishedBy { get; set; }
    }

    public class PublishResponseDto
    {
        public int PublishId { get; set; }
        public int? QuizId { get; set; }
        public int? QuestionId { get; set; }
        public string? PublishedBy { get; set; }
        public DateTime? PublishedAt { get; set; }
        public string? QuizName { get; set; }
        public string? QuizNumber { get; set; }
        public string? Category { get; set; }
    }
}