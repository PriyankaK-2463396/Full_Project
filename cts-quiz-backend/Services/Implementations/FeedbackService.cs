using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Data;
using cts_quiz_backend.Models;
// We need both the lightweight feedback dto for creation (participantId int)
// and the analytics dtdos for the reporting endpoints.
using FeedbackDtos = cts_quiz_backend.DTOs.Feedback;
using AnalyticsDtos = cts_quiz_backend.Dtos.Analytics;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Services.Implementations
{
    public class FeedbackService : IFeedbackService
    {
        private readonly QuizDbContext _context;

        public FeedbackService(QuizDbContext context)
        {
            _context = context;
        }

        public async Task<FeedbackDtos.FeedbackResponseDto> CreateFeedbackAsync(FeedbackDtos.CreateFeedbackDto dto)
        {
            var feedback = new QuizFeedback
            {
                QuizId = dto.QuizId,
                ParticipantId = dto.ParticipantId,
                Rating = dto.Rating,
                Comments = dto.Comments,
                EmojiReaction = dto.EmojiReaction,
                CreatedAt = DateTime.UtcNow
            };

            _context.QuizFeedbacks.Add(feedback);
            await _context.SaveChangesAsync();

            return new FeedbackDtos.FeedbackResponseDto
            {
                Id = feedback.FeedbackId,
                QuizId = feedback.QuizId,
                ParticipantId = feedback.ParticipantId,
                Rating = feedback.Rating,
                Comments = feedback.Comments,
                EmojiReaction = feedback.EmojiReaction,
                CreatedAt = feedback.CreatedAt
            };
        }

        public async Task<List<AnalyticsDtos.FeedbackResponseDto>> GetFeedbackByQuizAsync(int quizId)
        {
            return await _context.QuizFeedbacks
                .Where(f => f.QuizId == quizId)
                .Select(f => new AnalyticsDtos.FeedbackResponseDto
                {
                    Id = f.FeedbackId,
                    QuizId = f.QuizId,
                    ParticipantId = f.ParticipantId.ToString(),
                    Rating = f.Rating,
                    Comments = f.Comments,
                    EmojiReaction = f.EmojiReaction,
                    CreatedAt = f.CreatedAt
                })
                .ToListAsync();
        }

        public async Task<AnalyticsDtos.QuizAnalyticsDto> GetQuizAnalyticsAsync(int quizId)
        {
            var feedbacks = await _context.QuizFeedbacks
                .Where(f => f.QuizId == quizId)
                .ToListAsync();

            var emojiBreakdown = feedbacks
                .Where(f => !string.IsNullOrEmpty(f.EmojiReaction))
                .GroupBy(f => f.EmojiReaction)
                .Select(g => new AnalyticsDtos.EmojiSummaryDto
                {
                    EmojiReaction = g.Key!,
                    TotalCount = g.Count()
                })
                .ToList();

            return new AnalyticsDtos.QuizAnalyticsDto
            {
                QuizId = quizId,
                AverageRating = feedbacks.Any() ? feedbacks.Average(f => f.Rating) : 0,
                TotalResponses = feedbacks.Count,
                EmojiBreakdown = emojiBreakdown
            };
        }

        public async Task<List<AnalyticsDtos.EmojiSummaryDto>> GetEmojiSummaryAsync()
        {
            return await _context.QuizFeedbacks
                .Where(f => !string.IsNullOrEmpty(f.EmojiReaction))
                .GroupBy(f => f.EmojiReaction)
                .Select(g => new AnalyticsDtos.EmojiSummaryDto
                {
                    EmojiReaction = g.Key!,
                    TotalCount = g.Count()
                })
                .ToListAsync();
        }

        public async Task<List<AnalyticsDtos.RatingDistributionDto>> GetRatingDistributionAsync()
        {
            return await _context.QuizFeedbacks
                .GroupBy(f => f.Rating)
                .Select(g => new AnalyticsDtos.RatingDistributionDto
                {
                    Rating = g.Key,
                    Count = g.Count()
                })
                .OrderBy(r => r.Rating)
                .ToListAsync();
        }

        public async Task<List<AnalyticsDtos.HostDto>> GetAllHostsAsync()
        {
            // Get all users with Host role (RoleId = 2) from Employee table
            var hostsFromEmployees = await _context.Employee_Roles
                .Include(er => er.Employee)
                .Where(er => er.RoleId == 2 && er.Employee.IsActive) // RoleId 2 = Host
                .Select(er => new AnalyticsDtos.HostDto
                {
                    HostId = er.EmployeeId,
                    HostName = (er.Employee.FirstName ?? "") + " " + (er.Employee.LastName ?? "")
                })
                .ToListAsync();

            // Also get hosts from quiz sessions who may not have Host role anymore
            var hostsFromSessions = await _context.QuizSessions
                .Where(s => !string.IsNullOrEmpty(s.HostId) && s.QuizId != null)
                .Select(s => s.HostId)
                .Distinct()
                .ToListAsync();

            // Combine both lists and remove duplicates
            var allHosts = hostsFromEmployees
                .Concat(hostsFromSessions
                    .Where(h => !hostsFromEmployees.Any(e => e.HostId == h))
                    .Select(h => new AnalyticsDtos.HostDto
                    {
                        HostId = h ?? string.Empty,
                        HostName = h ?? "Unknown Host"
                    }))
                .OrderBy(h => h.HostName)
                .ToList();

            return allHosts;
        }

        public async Task<List<AnalyticsDtos.HostQuizDto>> GetQuizzesByHostAsync(string hostId)
        {
            // Get quizzes from sessions conducted by this host
            var sessions = await _context.QuizSessions
                .Include(s => s.Quiz)
                .Where(s => s.HostId == hostId && s.QuizId != null)
                .ToListAsync();

            return sessions
                .Where(s => s.Quiz != null)
                .Select(s => new AnalyticsDtos.HostQuizDto
                {
                    QuizId = s.QuizId ?? 0,
                    QuizName = s.Quiz?.QuizName ?? $"Quiz {s.QuizId}",
                    CreatedAt = s.StartedAt ?? DateTime.UtcNow
                })
                .DistinctBy(q => q.QuizId)
                .OrderByDescending(q => q.CreatedAt)
                .ToList();
        }

        public async Task<AnalyticsDtos.HostFeedbackAnalyticsDto> GetHostFeedbackAnalyticsAsync(string hostId, int quizId)
        {
            var session = await _context.QuizSessions
                .Include(s => s.Quiz)
                .FirstOrDefaultAsync(s => s.QuizId == quizId && s.HostId == hostId);

            var quiz = session?.Quiz;

            if (quiz == null)
            {
                return new AnalyticsDtos.HostFeedbackAnalyticsDto
                {
                    HostId = hostId,
                    HostName = "Unknown",
                    QuizId = quizId,
                    QuizName = "Unknown",
                    AverageRating = 0,
                    TotalResponses = 0
                };
            }

            var feedbacks = await _context.QuizFeedbacks
                .Where(f => f.QuizId == quizId)
                .ToListAsync();

            var emojiBreakdown = feedbacks
                .Where(f => !string.IsNullOrEmpty(f.EmojiReaction))
                .GroupBy(f => f.EmojiReaction)
                .Select(g => new AnalyticsDtos.EmojiSummaryDto
                {
                    EmojiReaction = g.Key!,
                    TotalCount = g.Count()
                })
                .ToList();

            var ratingDistribution = feedbacks
                .GroupBy(f => f.Rating)
                .Select(g => new AnalyticsDtos.RatingDistributionDto
                {
                    Rating = g.Key,
                    Count = g.Count()
                })
                .OrderBy(r => r.Rating)
                .ToList();

            return new AnalyticsDtos.HostFeedbackAnalyticsDto
            {
                HostId = hostId,
                HostName = hostId,
                QuizId = quizId,
                QuizName = quiz.QuizName ?? $"Quiz {quizId}",
                AverageRating = feedbacks.Any() ? feedbacks.Average(f => f.Rating) : 0,
                TotalResponses = feedbacks.Count,
                EmojiBreakdown = emojiBreakdown,
                RatingDistribution = ratingDistribution
            };
        }
    }
}
