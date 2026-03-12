using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Data;
using cts_quiz_backend.Dtos;

namespace cts_quiz_backend.Areas.Host.Controllers
{
    [Area("Host")]
    [ApiController]
    [Route("api/host/[controller]")]
    public class ActivityController : ControllerBase
    {
        private readonly QuizDbContext _context;
        private readonly ILogger<ActivityController> _logger;

        public ActivityController(QuizDbContext context, ILogger<ActivityController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: /api/host/Activity/recent
        [HttpGet("recent")]
        public async Task<ActionResult<RecentActivityResponseDto>> GetRecentActivity([FromQuery] int limit = 10)
        {
            try
            {
                var activities = new List<ActivityDto>();
                var currentUserId = GetCurrentUserId(); // You'll need to implement this method

                // Get recent quiz creations
                var recentQuizzes = await _context.Quizes
                    .Where(q => q.CreatedBy == currentUserId || string.IsNullOrEmpty(currentUserId)) // Show all if no user context
                    .OrderByDescending(q => q.CreatedAt)
                    .Take(limit / 2)
                    .Select(q => new ActivityDto
                    {
                        Id = q.QuizId,
                        ActivityType = "Created",
                        EntityType = "Quiz",
                        EntityName = q.QuizName ?? "Unnamed Quiz",
                        UserName = q.CreatedBy ?? "Unknown User",
                        CreatedAt = q.CreatedAt ?? DateTime.UtcNow,
                        Description = $"Created quiz '{q.QuizName}' with {q.Questions.Count} questions",
                        Metadata = new Dictionary<string, object>
                        {
                            { "QuizId", q.QuizId },
                            { "Category", "General" },
                            { "TotalQuestions", q.Questions.Count },
                            { "Status", q.Status ?? "Draft" }
                        }
                    })
                    .ToListAsync();

                activities.AddRange(recentQuizzes);

                // Get recent publications
                var recentPublications = await _context.Publishes
                    .Include(p => p.Quiz)
                    .Where(p => p.Quiz != null && (p.Quiz.CreatedBy == currentUserId || string.IsNullOrEmpty(currentUserId)))
                    .OrderByDescending(p => p.TimeStamp)
                    .Take(limit / 2)
                    .Select(p => new ActivityDto
                    {
                        Id = p.PublishId,
                        ActivityType = "Published",
                        EntityType = "Quiz",
                        EntityName = p.Quiz!.QuizName ?? "Unnamed Quiz",
                        UserName = p.Quiz.CreatedBy ?? "Unknown User", 
                        CreatedAt = p.TimeStamp ?? DateTime.UtcNow,
                        Description = $"Published quiz '{p.Quiz.QuizName}'",
                        Metadata = new Dictionary<string, object>
                        {
                            { "PublishId", p.PublishId },
                            { "QuizId", p.QuizId ?? 0 },
                            { "Status", p.Status ?? "Active" },
                            { "Timer", p.Timer ?? 0 },
                            { "QuizNumber", p.Quiz.QuizNumber ?? "N/A" }
                        }
                    })
                    .ToListAsync();

                activities.AddRange(recentPublications);

                // Sort all activities by date
                activities = activities
                    .OrderByDescending(a => a.CreatedAt)
                    .Take(limit)
                    .ToList();

                var response = new RecentActivityResponseDto
                {
                    Activities = activities,
                    TotalCount = activities.Count,
                    LastUpdated = DateTime.UtcNow
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching recent activity for host");
                return StatusCode(500, "Internal Server Error");
            }
        }

        // GET: /api/host/Activity/stats
        [HttpGet("stats")]
        public async Task<ActionResult> GetActivityStats()
        {
            try
            {
                var currentUserId = GetCurrentUserId();

                var stats = new
                {
                    TotalQuizzesCreated = await _context.Quizes
                        .CountAsync(q => q.CreatedBy == currentUserId || string.IsNullOrEmpty(currentUserId)),
                    TotalQuizzesPublished = await _context.Publishes
                        .Include(p => p.Quiz)
                        .CountAsync(p => p.Quiz != null && (p.Quiz.CreatedBy == currentUserId || string.IsNullOrEmpty(currentUserId))),
                    QuizzesThisMonth = await _context.Quizes
                        .CountAsync(q => (q.CreatedBy == currentUserId || string.IsNullOrEmpty(currentUserId)) 
                                    && q.CreatedAt.HasValue
                                    && q.CreatedAt.Value.Month == DateTime.Now.Month 
                                    && q.CreatedAt.Value.Year == DateTime.Now.Year),
                    LastActivityDate = await _context.Quizes
                        .Where(q => q.CreatedBy == currentUserId || string.IsNullOrEmpty(currentUserId))
                        .OrderByDescending(q => q.CreatedAt)
                        .Select(q => q.CreatedAt)
                        .FirstOrDefaultAsync()
                };

                return Ok(stats);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching activity stats for host");
                return StatusCode(500, "Internal Server Error");
            }
        }

        private string? GetCurrentUserId()
        {
            // TODO: Implement proper user context extraction from JWT token
            // For now, return null to show all activities
            return User.Identity?.Name;
        }
    }
}