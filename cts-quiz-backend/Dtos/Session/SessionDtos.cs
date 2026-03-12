namespace cts_quiz_backend.DTOs.Session
{
    public class CreateSessionDto
    {
        public int QuizId { get; set; }
        public int? UserId { get; set; }
        public string? ParticipantName { get; set; }
    }

    public class SessionResponseDto
    {
        public int SessionId { get; set; }
        public int QuizId { get; set; }
        public int? UserId { get; set; }
        public string? ParticipantName { get; set; }
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public int? Score { get; set; }
        public string? Status { get; set; }
    }

    public class SessionResultDto
    {
        public int SessionId { get; set; }
        public int TotalQuestions { get; set; }
        public int CorrectAnswers { get; set; }
        public int Score { get; set; }
        public bool Passed { get; set; }
        public TimeSpan Duration { get; set; }
    }

    public class CreateQuizSessionDto
    {
        public int? QuizId { get; set; }  // ✅ FIXED: Made nullable to support surveys
        public string? HostId { get; set; }
        public string? SessionCode { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public string? Status { get; set; }
    }

    public class QuizSessionResponseDto
    {
        public int SessionId { get; set; }
        public int? QuizId { get; set; }
        public string? HostId { get; set; }
        public string? SessionCode { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public string? Status { get; set; }
        public bool AutoModeEnabled { get; set; }
        public int? CurrentQuestionId { get; set; }
        public DateTime? CurrentQuestionStartTime { get; set; }
        public int? TimerDurationSeconds { get; set; }
        public bool ShowLeaderboardAfterQuestion { get; set; }
        public bool ShowLeaderboardAtEndOnly { get; set; }
    }

    public class ValidateSessionDto
    {
        public bool IsValid { get; set; }
        public int? SessionId { get; set; }
        public string? Message { get; set; }
        public string? Status { get; set; }
        public int? QuizId { get; set; }
        public int? SurveyId { get; set; }
        public int? PollId { get; set; }
        public string? QuizTitle { get; set; }
        public string? SessionType { get; set; }  // "quiz", "survey", or "poll"
        public DateTime? StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
    }

    public class SessionQuestionsDto
    {
        public int SessionId { get; set; }
        public int? QuizId { get; set; }
        public string? QuizTitle { get; set; }
        public int? TotalQuestions { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime ServerTime { get; set; }
        public int? CurrentQuestionId { get; set; }
        public DateTime? CurrentQuestionStartTime { get; set; }
        public int? TimerDurationSeconds { get; set; }
        public List<SessionQuestionDto> Questions { get; set; } = new();
    }

    public class SessionQuestionDto
    {
        public int QuestionId { get; set; }
        public string? QuestionText { get; set; }
        public string? QuestionType { get; set; }
        public int? TimerSeconds { get; set; }
        public List<SessionOptionDto> Options { get; set; } = new();
    }

    public class SessionOptionDto
    {
        public int OptionId { get; set; }
        public string? OptionText { get; set; }
    }
}