namespace cts_quiz_backend.Dtos.Survey
{
    public class SubmitSurveyAnswerDto
    {
        public int SurveyQuestionId { get; set; }
        public int ParticipantId { get; set; }
        public int QuizSessionId { get; set; }
        
        // For single option
        public int? SelectedOptionId { get; set; }
        
        // For multi-select (comma-separated IDs)
        public string? SelectedOptionIds { get; set; }
        
        // For ranking
        public int? OptionRank { get; set; }
        
        // For text input
        public string? ResponseText { get; set; }
        
        // For numeric scale
        public decimal? ResponseNumber { get; set; }
    }

    public class SubmitSurveyAnswerResponseDto
    {
        public int ResponseId { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class SurveySessionSummaryDto
    {
        public int SessionId { get; set; }
        public int SurveyId { get; set; }
        public string Title { get; set; } = string.Empty;
        public int TotalParticipants { get; set; }
        public int CompletedResponses { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class SurveyResultDto
    {
        public int ParticipantId { get; set; }
        public string? ParticipantName { get; set; }
        public int TotalQuestions { get; set; }
        public int CompletedQuestions { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public List<SurveyQuestionResultDto> QuestionResults { get; set; } = new();
    }

    public class SurveyQuestionResultDto
    {
        public int SurveyQuestionId { get; set; }
        public string QuestionText { get; set; } = string.Empty;
        public string QuestionType { get; set; } = string.Empty;
        public string? SelectedAnswer { get; set; }
    }

    // Aggregated survey results for analytics
    public class SurveyOverallResultDto
    {
        public int SurveyId { get; set; }
        public string Title { get; set; } = string.Empty;
        public int TotalResponses { get; set; }
        public List<SurveyQuestionAnalyticsDto> QuestionResults { get; set; } = new();
    }

    public class SurveyQuestionAnalyticsDto
    {
        public int QuestionId { get; set; }
        public string QuestionText { get; set; } = string.Empty;
        public string QuestionType { get; set; } = string.Empty;
        public List<SurveyOptionAnalyticsDto>? Options { get; set; }
        public List<string>? TextResponses { get; set; }
        public List<SurveyRankingAnalyticsDto>? RankingData { get; set; }
        public List<SurveyRatingAnalyticsDto>? RatingData { get; set; }
    }

    public class SurveyOptionAnalyticsDto
    {
        public int OptionId { get; set; }
        public string OptionText { get; set; } = string.Empty;
        public int Count { get; set; }
        public decimal Percentage { get; set; }
    }

    public class SurveyRankingAnalyticsDto
    {
        public string OptionText { get; set; } = string.Empty;
        public decimal AverageRank { get; set; }
        public int Rank1Count { get; set; }
        public int Rank2Count { get; set; }
        public int Rank3Count { get; set; }
        public int TotalResponses { get; set; }
    }

    public class SurveyRatingAnalyticsDto
    {
        public int Rating { get; set; }
        public int Count { get; set; }
        public decimal Percentage { get; set; }
        public decimal AverageRating { get; set; }
    }
}
