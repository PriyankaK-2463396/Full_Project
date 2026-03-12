using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Dtos;
using cts_quiz_backend.Models;
using cts_quiz_backend.Data;

namespace cts_quiz_backend.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Route("api/admin/[controller]")]
    [ApiController]
    public class MetricsController : ControllerBase
    {
        private readonly QuizDbContext _context;
        private readonly ILogger<MetricsController> _logger;

        public MetricsController(QuizDbContext context, ILogger<MetricsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: /api/admin/Metrics
        [HttpGet]
        public async Task<IActionResult> GetDashboardMetrics()
        {
            try
            {
                if (!await _context.Database.CanConnectAsync())
                    return StatusCode(500, "DB connection failed");

                // Total users (all employees)
                var totalUsers = await _context.Employees.CountAsync();

                // Active hosts (employees with Host role)
                var activeHosts = await _context.Employee_Roles
                    .Include(er => er.Role)
                    .Include(er => er.Employee)
                    .CountAsync(er => er.Role.RoleName == "Host" && er.Employee.IsActive);

                // Total quizzes created
                var totalQuizzes = await _context.Quizes.CountAsync();

                // Active quiz sessions (sessions with active status)
                var activeSessions = await _context.QuizSessions
                    .CountAsync(qs => qs.Status == "Active" || qs.Status == "In Progress");

                // If no active sessions, try using published quizzes as fallback
                if (activeSessions == 0)
                {
                    activeSessions = await _context.Publishes
                        .CountAsync(p => p.Status == "Active");
                }

                // Total templates
                var totalTemplates = await _context.Templates.CountAsync();

                var metrics = new
                {
                    totalUsers,
                    activeHosts,
                    totalQuizzes,
                    activeSessions,
                    templatesCount = totalTemplates,
                    lastUpdated = DateTime.UtcNow
                };

                _logger.LogInformation($"Dashboard metrics: Users={totalUsers}, Hosts={activeHosts}, Quizzes={totalQuizzes}, Sessions={activeSessions}");

                return Ok(metrics);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching dashboard metrics");
                return StatusCode(500, $"Internal Server Error: {ex.Message}");
            }
        }

        // GET: /api/admin/Metrics/recent-activity
        [HttpGet("recent-activity")]
        public async Task<IActionResult> GetRecentActivity()
        {
            try
            {
                var activities = new List<object>();
                var last48Hours = DateTime.UtcNow.AddHours(-48);

                // Recent quiz creations (last 48 hours)
                var recentQuizzes = await _context.Quizes
                    .Where(q => q.CreatedAt >= last48Hours)
                    .OrderByDescending(q => q.CreatedAt)
                    .Select(q => new
                    {
                        userName = q.CreatedBy ?? "Unknown",
                        activity = $"Created quiz: {q.QuizName ?? "Unnamed Quiz"}",
                        timestamp = q.CreatedAt ?? DateTime.MinValue,
                        type = "quiz_created",
                        icon = "fas fa-plus-circle",
                        color = "text-success"
                    })
                    .ToListAsync();

                activities.AddRange(recentQuizzes.Cast<object>());

                // Recent poll creations (last 48 hours)
                var recentPolls = await _context.Polls
                    .Where(p => p.CreatedAt >= last48Hours)
                    .OrderByDescending(p => p.CreatedAt)
                    .Select(p => new
                    {
                        userName = "Host", // Polls don't have a direct CreatedBy field
                        activity = $"Created poll: {p.PollTitle}",
                        timestamp = p.CreatedAt,
                        type = "poll_created",
                        icon = "fas fa-poll",
                        color = "text-warning"
                    })
                    .ToListAsync();

                activities.AddRange(recentPolls.Cast<object>());

                // Recent survey creations (last 48 hours) - using QuizSession start date
                var recentSurveys = await _context.Surveys
                    .Include(s => s.QuizSession)
                    .Where(s => s.QuizSession != null && s.QuizSession.StartedAt >= last48Hours)
                    .OrderByDescending(s => s.QuizSession.StartedAt)
                    .Select(s => new
                    {
                        userName = s.QuizSession.HostId ?? "Host",
                        activity = $"Created survey: {s.Title}",
                        timestamp = s.QuizSession.StartedAt ?? DateTime.MinValue,
                        type = "survey_created",
                        icon = "fas fa-clipboard-list",
                        color = "text-info"
                    })
                    .ToListAsync();

                activities.AddRange(recentSurveys.Cast<object>());

                // Recent quiz publications (last 48 hours)
                var recentPublications = await _context.Publishes
                    .Include(p => p.Quiz)
                    .Where(p => p.TimeStamp >= last48Hours)
                    .OrderByDescending(p => p.TimeStamp)
                    .Select(p => new
                    {
                        userName = p.Quiz != null ? p.Quiz.CreatedBy : "Unknown",
                        activity = $"Published quiz: {(p.Quiz != null ? p.Quiz.QuizName : "Unknown Quiz")}",
                        timestamp = p.TimeStamp,
                        type = "quiz_published",
                        icon = "fas fa-share",
                        color = "text-primary"
                    })
                    .ToListAsync();

                activities.AddRange(recentPublications.Cast<object>());

                // Sort all activities by timestamp and take the most recent 10
                var sortedActivities = activities
                    .OrderByDescending(a => 
                    {
                        var props = a.GetType().GetProperty("timestamp");
                        return props?.GetValue(a) as DateTime? ?? DateTime.MinValue;
                    })
                    .Take(10)
                    .ToList();

                _logger.LogInformation($"Recent activity (last 48h): {sortedActivities.Count} activities found");

                return Ok(sortedActivities);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching recent activity");
                return StatusCode(500, $"Internal Server Error: {ex.Message}");
            }
        }
    }
}

