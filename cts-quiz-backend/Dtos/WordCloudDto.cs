namespace cts_quiz_backend.Dtos
{
    // Word Cloud Data Transfer Objects
    public class WordCloudItemDto
    {
        public string Word { get; set; } = string.Empty;
        public int Frequency { get; set; }
        public double Weight { get; set; } // Normalized weight (0-1)
    }

    public class WordCloudResponseDto
    {
        public int SurveyId { get; set; }
        public int SessionId { get; set; }
        public int TotalResponses { get; set; }
        public int UniqueWords { get; set; }
        public List<WordCloudItemDto> Words { get; set; } = new();
        public DateTime GeneratedAt { get; set; }
    }

    public class SurveyTextResponseDto
    {
        public int ResponseId { get; set; }
        public int ParticipantId { get; set; }
        public int QuestionId { get; set; }
        public string TextResponse { get; set; } = string.Empty;
        public DateTime SubmittedAt { get; set; }
    }
}
