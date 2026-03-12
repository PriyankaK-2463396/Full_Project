namespace cts_quiz_backend.Dtos.Analytics
{
    /// <summary>
    /// DTO for creating feedback
    /// </summary>
    public class CreateFeedbackDto
    {
        public int QuizId { get; set; }
        public string ParticipantId { get; set; }
        public int Rating { get; set; }
        public string EmojiReaction { get; set; }
        public string Comments { get; set; }
    }

    /// <summary>
    /// DTO for feedback response
    /// </summary>
    public class FeedbackResponseDto
    {
        public int Id { get; set; }
        public int QuizId { get; set; }
        public string ParticipantId { get; set; }
        public int Rating { get; set; }
        public string EmojiReaction { get; set; }
        public string Comments { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// DTO for quiz analytics
    /// </summary>
    public class QuizAnalyticsDto
    {
        public int QuizId { get; set; }
        public string QuizName { get; set; }
        public int TotalParticipants { get; set; }
        public int TotalResponses { get; set; }
        public double AverageRating { get; set; }
        public List<EmojiSummaryDto> EmojiBreakdown { get; set; }
        public List<RatingDistributionDto> RatingDistribution { get; set; }
    }

    /// <summary>
    /// DTO for emoji summary
    /// </summary>
    public class EmojiSummaryDto
    {
        public string EmojiReaction { get; set; }
        public int TotalCount { get; set; }
        public double Percentage { get; set; }
    }

    /// <summary>
    /// DTO for rating distribution
    /// </summary>
    public class RatingDistributionDto
    {
        public int Rating { get; set; }
        public int Count { get; set; }
        public double Percentage { get; set; }
    }

    /// <summary>
    /// DTO for host information
    /// </summary>
    public class HostDto
    {
        public string HostId { get; set; }
        public string HostName { get; set; }
        public int TotalQuizzesHosted { get; set; }
        public int TotalParticipants { get; set; }
        public double AverageRating { get; set; }
    }

    /// <summary>
    /// DTO for quizzes hosted by a specific host
    /// </summary>
    public class HostQuizDto
    {
        public int QuizId { get; set; }
        public string QuizName { get; set; }
        public string HostId { get; set; }
        public DateTime CreatedAt { get; set; }
        public int TotalParticipants { get; set; }
        public double AverageRating { get; set; }
    }

    /// <summary>
    /// DTO for host feedback analytics
    /// </summary>
    public class HostFeedbackAnalyticsDto
    {
        public int QuizId { get; set; }
        public string QuizName { get; set; }
        public string HostId { get; set; }
        public string HostName { get; set; }
        public int TotalParticipants { get; set; }
        public int TotalResponses { get; set; }
        public double AverageRating { get; set; }
        public List<EmojiSummaryDto> EmojiBreakdown { get; set; }
        public List<RatingDistributionDto> RatingDistribution { get; set; }
        public List<string> TopComments { get; set; }
    }
}
