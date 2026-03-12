using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace cts_quiz_backend.Models
{
    [Table("Leaderboards")]
    public class Leaderboard
    {
        [Key]
        public int LeaderboardId { get; set; }

        [Required]
        public int QuizSessionId { get; set; }

        [Required]
        [StringLength(100)]
        public string ParticipantId { get; set; } = null!;

        [StringLength(200)]
        public string ParticipantName { get; set; } = null!;

        public int Score { get; set; } = 0;

        public int CorrectAnswers { get; set; } = 0;

        public int TotalQuestions { get; set; } = 0;

        public long TotalTimeInMs { get; set; } = 0; // Total time taken for all questions

        public int Rank { get; set; } = 0;

        public DateTime LastUpdated { get; set; } = DateTime.UtcNow;

        public int DisplayDuration { get; set; } = 5; // Leaderboard display duration in seconds

        // ===== NEW: Streak tracking for progressive leaderboard =====
        public int CurrentStreak { get; set; } = 0; // Current consecutive correct answers
        public int BestStreak { get; set; } = 0; // Best streak in this session
        public int StreakBonus { get; set; } = 0; // Bonus points from streaks

        // Navigation properties
        public virtual QuizSession QuizSession { get; set; } = null!;
    }
}