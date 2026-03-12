namespace cts_quiz_backend.Dtos.Leaderboard
{
    public class LeaderboardEntryDto
    {
        public int LeaderboardId { get; set; }
        public int QuizSessionId { get; set; }
        public string ParticipantId { get; set; } = null!;
        public string ParticipantName { get; set; } = null!;
        public int Score { get; set; }
        public int CorrectAnswers { get; set; }
        public int TotalQuestions { get; set; }
        public long TotalTimeInMs { get; set; }
        public int Rank { get; set; }
        public DateTime LastUpdated { get; set; }
        
        // Additional fields for frontend display
        public long AverageSpeedMs { get; set; }
        public int StreakCorrect { get; set; }
        public int PreviousRank { get; set; }
        public bool HasRankChange { get; set; }
        public int RankDelta { get; set; }
        public string? AvatarUrl { get; set; }
        
        // Calculated properties
        public double CorrectPercentage => TotalQuestions > 0 ? (double)CorrectAnswers / TotalQuestions * 100 : 0;
        public string FormattedTime => TimeSpan.FromMilliseconds(TotalTimeInMs).ToString(@"mm\:ss");
    }

    public class LeaderboardResponseDto
    {
        public int QuizSessionId { get; set; }
        public string QuizTitle { get; set; } = null!;
        public int TotalParticipants { get; set; }
        public List<LeaderboardEntryDto> Rankings { get; set; } = new();
        public bool ShowToParticipants { get; set; } = false;
        public DateTime LastUpdated { get; set; }
    }

    public class UpdateLeaderboardDto
    {
        public string ParticipantId { get; set; } = null!;
        public int QuizSessionId { get; set; }
        public bool IsCorrect { get; set; }
        public long TimeToAnswerMs { get; set; }
        public int QuestionNumber { get; set; }
    }

    public class LeaderboardSettingsDto
    {
        public int QuizSessionId { get; set; }
        public bool ShowToParticipants { get; set; }
        public bool ShowAfterEachQuestion { get; set; } = true;
        public bool ShowOnlyTopN { get; set; } = false;
        public int TopN { get; set; } = 10;
    }

    // ===== NEW INTERACTIVE-STYLE DTOS =====
    
    public class TopNLeaderboardDto
    {
        public int QuizSessionId { get; set; }
        public string QuizTitle { get; set; } = null!;
        public int TopN { get; set; }
        public List<LeaderboardEntryDto> TopParticipants { get; set; } = new();
        public DateTime LastUpdated { get; set; }
    }

    public class PodiumLeaderboardDto
    {
        public int QuizSessionId { get; set; }
        public string QuizTitle { get; set; } = null!;
        public LeaderboardEntryDto? FirstPlace { get; set; }
        public LeaderboardEntryDto? SecondPlace { get; set; }
        public LeaderboardEntryDto? ThirdPlace { get; set; }
        public DateTime LastUpdated { get; set; }
    }

    public class ProgressiveLeaderboardDto
    {
        public int QuizSessionId { get; set; }
        public List<ProgressiveLeaderboardEntry> Entries { get; set; } = new();
        public DateTime LastUpdated { get; set; }
    }

    public class ProgressiveLeaderboardEntry
    {
        public string ParticipantId { get; set; } = null!;
        public string ParticipantName { get; set; } = null!;
        public int BaseScore { get; set; }
        public int StreakBonus { get; set; }
        public int TotalScore { get; set; }
        public int CurrentStreak { get; set; }
        public int Rank { get; set; }
        public bool HasStreakBadge { get; set; }
    }

    public class CategoryLeaderboardDto
    {
        public int QuizSessionId { get; set; }
        public FastestResponderDto? FastestResponder { get; set; }
        public MostAccurateDto? MostAccurate { get; set; }
        public MostConsistentDto? MostConsistent { get; set; }
        public DateTime LastUpdated { get; set; }
    }

    public class FastestResponderDto
    {
        public string ParticipantId { get; set; } = null!;
        public string ParticipantName { get; set; } = null!;
        public long AverageTimeMs { get; set; }
        public string FormattedTime { get; set; } = null!;
    }

    public class MostAccurateDto
    {
        public string ParticipantId { get; set; } = null!;
        public string ParticipantName { get; set; } = null!;
        public int CorrectAnswers { get; set; }
        public int TotalAnswers { get; set; }
        public double AccuracyPercentage { get; set; }
    }

    public class MostConsistentDto
    {
        public string ParticipantId { get; set; } = null!;
        public string ParticipantName { get; set; } = null!;
        public double TimeVariance { get; set; }
        public long AverageTimeMs { get; set; }
    }

    public class OptionCountDto
    {
        public int QuestionId { get; set; }
        public string QuestionText { get; set; } = null!;
        public List<OptionBarDto> Options { get; set; } = new();
        public int TotalResponses { get; set; }
        public DateTime LastUpdated { get; set; }
    }

    public class OptionBarDto
    {
        public int OptionId { get; set; }
        public string OptionText { get; set; } = null!;
        public int Count { get; set; }
        public bool IsCorrect { get; set; }
        public double Percentage { get; set; }
    }

    public class PersonalRankDto
    {
        public string ParticipantId { get; set; } = null!;
        public string ParticipantName { get; set; } = null!;
        public int Rank { get; set; }
        public int TotalParticipants { get; set; }
        public int Score { get; set; }
        public int CorrectAnswers { get; set; }
        public int TotalQuestions { get; set; }
        public int CurrentStreak { get; set; }
        public int BestStreak { get; set; }
        public int StreakBonus { get; set; }
        public long AverageSpeedMs { get; set; }
        
        // Calculated properties
        public double Accuracy => TotalQuestions > 0 ? (double)CorrectAnswers / TotalQuestions * 100 : 0;
        public double RankPercentile => TotalParticipants > 0 ? (1 - (double)(Rank - 1) / TotalParticipants) * 100 : 0;
    }
}