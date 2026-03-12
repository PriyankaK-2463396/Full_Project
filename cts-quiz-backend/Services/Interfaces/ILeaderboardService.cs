using cts_quiz_backend.Dtos.Leaderboard;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface ILeaderboardService
    {
        Task<LeaderboardResponseDto> GetLeaderboardAsync(int quizSessionId);
        Task<bool> UpdateParticipantScoreAsync(UpdateLeaderboardDto updateDto);
        Task<bool> ToggleLeaderboardVisibilityAsync(int quizSessionId, bool showToParticipants);
        Task<bool> ResetLeaderboardAsync(int quizSessionId);
        Task<LeaderboardEntryDto?> GetParticipantRankAsync(int quizSessionId, int participantId);
        Task<List<LeaderboardEntryDto>> GetTopParticipantsAsync(int quizSessionId, int topN = 10);
        Task<bool> RecalculateRankingsAsync(int quizSessionId);
        Task<int> GetTotalParticipantsAsync(int quizSessionId);

        // ===== NEW INTERACTIVE-STYLE METHODS =====
        Task<TopNLeaderboardDto> GetTopNLeaderboardAsync(int quizSessionId, int topN = 5);
        Task<PodiumLeaderboardDto> GetFinalPodiumAsync(int quizSessionId);
        Task<ProgressiveLeaderboardDto> GetProgressiveLeaderboardAsync(int quizSessionId);
        Task<CategoryLeaderboardDto> GetCategoryLeaderboardAsync(int quizSessionId);
        Task<OptionCountDto> GetOptionCountsAsync(int questionId, int sessionId);
    }
}