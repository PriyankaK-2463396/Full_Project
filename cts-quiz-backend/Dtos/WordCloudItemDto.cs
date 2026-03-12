namespace Feedback_Analysis.DTOs
{
    public class WordCloudItemDto
    {
        public string Text { get; set; } = string.Empty; // the word
        public int Weight { get; set; }                  // how many times it appears
    }
}