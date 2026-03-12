namespace Feedback_Analysis.DTOs
{
    public class FeedbackAnalyticsDto
    {
        public double AverageRating { get; set; }
        public int TotalResponses { get; set; }
        public List<EmojiStatDto> EmojiStats { get; set; } = new();
    }

    public class EmojiStatDto
    {
        public string Emoji { get; set; } = string.Empty;
        public int Count { get; set; }
    }
}