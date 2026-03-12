using cts_quiz_backend.Models;
// bring both feedback and analytics dto namespaces into scope so we can clearly
// distinguish in signatures.  The create operation uses the plain feedback
// dto (participant id is an int), while the analytics methods return richer
// reporting objects.
using FeedbackDtos = cts_quiz_backend.DTOs.Feedback;
using AnalyticsDtos = cts_quiz_backend.Dtos.Analytics;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface IFeedbackService
    {
        Task<FeedbackDtos.FeedbackResponseDto> CreateFeedbackAsync(FeedbackDtos.CreateFeedbackDto dto);
        Task<List<AnalyticsDtos.FeedbackResponseDto>> GetFeedbackByQuizAsync(int quizId);
        Task<AnalyticsDtos.QuizAnalyticsDto> GetQuizAnalyticsAsync(int quizId);
        Task<List<AnalyticsDtos.EmojiSummaryDto>> GetEmojiSummaryAsync();
        Task<List<AnalyticsDtos.RatingDistributionDto>> GetRatingDistributionAsync();
        
        // Host analytics methods
        Task<List<AnalyticsDtos.HostDto>> GetAllHostsAsync();
        Task<List<AnalyticsDtos.HostQuizDto>> GetQuizzesByHostAsync(string hostId);
        Task<AnalyticsDtos.HostFeedbackAnalyticsDto> GetHostFeedbackAnalyticsAsync(string hostId, int quizId);
    }
}
