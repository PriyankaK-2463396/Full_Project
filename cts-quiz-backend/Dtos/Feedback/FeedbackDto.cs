using System.ComponentModel.DataAnnotations;

namespace cts_quiz_backend.DTOs.Feedback
{
    public class CreateFeedbackDto
    {
        [Required]
        public int QuizId { get; set; }

        [Required]
        public int ParticipantId { get; set; }

        [Required]
        [Range(1, 5)]
        public int Rating { get; set; }

        [MaxLength(1000)]
        public string? Comments { get; set; }

        [MaxLength(10)]
        public string? EmojiReaction { get; set; }
    }

    public class FeedbackResponseDto
    {
        public int Id { get; set; }
        public int QuizId { get; set; }
        public int ParticipantId { get; set; }
        public int Rating { get; set; }
        public string? Comments { get; set; }
        public string? EmojiReaction { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class EmojiSummaryDto
    {
        public string EmojiReaction { get; set; } = string.Empty;
        public int TotalCount { get; set; }
    }

    public class RatingDistributionDto
    {
        public int Rating { get; set; }
        public int Count { get; set; }
    }

    public class QuizAnalyticsDto
    {
        public int QuizId { get; set; }
        public double AverageRating { get; set; }
        public int TotalResponses { get; set; }
        public List<EmojiSummaryDto> EmojiBreakdown { get; set; } = new();
    }

}
