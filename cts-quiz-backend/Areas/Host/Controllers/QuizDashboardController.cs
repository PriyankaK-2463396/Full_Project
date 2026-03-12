using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Data;
using cts_quiz_backend.Services.Interfaces;
using System.Security.Claims;

namespace cts_quiz_backend.Areas.Host.Controllers
{
    [Area("Host")]
    [ApiController]
    [Route("api/[area]/[controller]")]
    public class QuizDashboardController : ControllerBase
    {
        private readonly QuizDbContext _context;
        private readonly IQuizService _quizService;

        public QuizDashboardController(QuizDbContext context, IQuizService quizService)
        {
            _context = context;
            _quizService = quizService;
        }

        // GET: /api/host/QuizDashboard/my-quizzes
        [HttpGet("my-quizzes")]
        public async Task<IActionResult> GetMyQuizzes()
        {
            // Get current user/host ID from JWT token
            var hostId = User.FindFirst("employeeId")?.Value 
                        ?? User.FindFirst("sub")?.Value
                        ?? User.Identity?.Name;

            if (string.IsNullOrEmpty(hostId))
                return Unauthorized(new { message = "Host not identified" });

            var hostQuizzes = await _context.Publishes
                .Where(p => p.HostId == hostId)
                .Include(p => p.Quiz)
                .Include(p => p.Session)
                .ThenInclude(s => s.Participants)
                .Select(p => new
                {
                    QuizId = p.Quiz.QuizId,
                    QuizNumber = p.Quiz.QuizNumber,
                    SessionId = p.SessionId,
                    SessionCode = p.Session.SessionCode,
                    Status = p.Status,
                    CreatedAt = p.Session.StartedAt,
                    ParticipantCount = p.Session.Participants.Count(),
                    IsActive = p.Session.Status == "Active",
                    Timer = p.Timer,
                    PublishedBy = p.PublishedBy
                })
                .OrderByDescending(q => q.CreatedAt)
                .ToListAsync();

            return Ok(hostQuizzes);
        }

        // GET: /api/host/QuizDashboard/my-sessions
        [HttpGet("my-sessions")]
        public async Task<IActionResult> GetMySessions()
        {
            var hostId = User.FindFirst("employeeId")?.Value 
                        ?? User.FindFirst("sub")?.Value
                        ?? User.Identity?.Name;

            if (string.IsNullOrEmpty(hostId))
                return Unauthorized(new { message = "Host not identified" });

            var hostSessions = await _context.QuizSessions
                .Where(s => s.Publishes.Any(p => p.HostId == hostId))
                .Include(s => s.Quiz)
                .Include(s => s.Participants)
                .Select(s => new
                {
                    SessionId = s.SessionId,
                    SessionCode = s.SessionCode,
                    QuizNumber = s.Quiz.QuizNumber,
                    QuizId = s.Quiz.QuizId,
                    IsActive = s.Status == "Active",
                    CreatedAt = s.StartedAt,
                    ParticipantCount = s.Participants.Count()
                })
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();

            return Ok(hostSessions);
        }

        // GET: /api/host/QuizDashboard/active-sessions
        [HttpGet("active-sessions")]
        public async Task<IActionResult> GetActiveHostSessions()
        {
            var hostId = User.FindFirst("employeeId")?.Value 
                        ?? User.FindFirst("sub")?.Value
                        ?? User.Identity?.Name;

            if (string.IsNullOrEmpty(hostId))
                return Unauthorized(new { message = "Host not identified" });

            var activeSessions = await _context.QuizSessions
                .Where(s => s.Status == "Active" && s.Publishes.Any(p => p.HostId == hostId))
                .Include(s => s.Quiz)
                .Include(s => s.Participants)
                .Select(s => new
                {
                    SessionId = s.SessionId,
                    SessionCode = s.SessionCode,
                    QuizNumber = s.Quiz.QuizNumber,
                    ParticipantCount = s.Participants.Count(),
                    CreatedAt = s.StartedAt
                })
                .ToListAsync();

            return Ok(activeSessions);
        }

        // GET: /api/host/QuizDashboard/dashboard-summary
        [HttpGet("dashboard-summary")]
        public async Task<IActionResult> GetDashboardSummary()
        {
            var hostId = User.FindFirst("employeeId")?.Value 
                        ?? User.FindFirst("sub")?.Value
                        ?? User.Identity?.Name;

            if (string.IsNullOrEmpty(hostId))
                return Unauthorized(new { message = "Host not identified" });

            var totalQuizzes = await _context.Publishes
                .Where(p => p.HostId == hostId)
                .CountAsync();

            var activeSessions = await _context.QuizSessions
                .Where(s => s.Status == "Active" && s.Publishes.Any(p => p.HostId == hostId))
                .CountAsync();

            var totalParticipants = await _context.Participants
                .Where(p => p.Session.Publishes.Any(pub => pub.HostId == hostId))
                .CountAsync();

            var recentActivity = await _context.QuizSessions
                .Where(s => s.Publishes.Any(p => p.HostId == hostId))
                .OrderByDescending(s => s.StartedAt)
                .Take(5)
                .Include(s => s.Quiz)
                .Select(s => new
                {
                    SessionId = s.SessionId,
                    QuizNumber = s.Quiz.QuizNumber,
                    CreatedAt = s.StartedAt,
                    ParticipantCount = s.Participants.Count(),
                    IsActive = s.Status == "Active"
                })
                .ToListAsync();

            var summary = new
            {
                Statistics = new
                {
                    TotalQuizzes = totalQuizzes,
                    ActiveSessions = activeSessions,
                    TotalParticipants = totalParticipants
                },
                RecentActivity = recentActivity
            };

            return Ok(summary);
        }

        // GET: /api/host/QuizDashboard/quiz/{quizId}/sessions
        [HttpGet("quiz/{quizId}/sessions")]
        public async Task<IActionResult> GetQuizSessions(int quizId)
        {
            var hostId = User.FindFirst("employeeId")?.Value 
                        ?? User.FindFirst("sub")?.Value
                        ?? User.Identity?.Name;

            if (string.IsNullOrEmpty(hostId))
                return Unauthorized(new { message = "Host not identified" });

            // Verify the host owns this quiz
            var hasAccess = await _context.Publishes
                .AnyAsync(p => p.Quiz.QuizId == quizId && p.HostId == hostId);

            if (!hasAccess)
                return Forbid("You don't have access to this quiz");

            var sessions = await _context.QuizSessions
                .Where(s => s.QuizId == quizId)
                .Include(s => s.Participants)
                .Select(s => new
                {
                    SessionId = s.SessionId,
                    SessionCode = s.SessionCode,
                    IsActive = s.Status == "Active",
                    CreatedAt = s.StartedAt,
                    ParticipantCount = s.Participants.Count()
                })
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();

            return Ok(sessions);
        }

        // POST: /api/host/QuizDashboard/session/{sessionId}/end
        [HttpPost("session/{sessionId}/end")]
        public async Task<IActionResult> EndSession(int sessionId)
        {
            var hostId = User.FindFirst("employeeId")?.Value 
                        ?? User.FindFirst("sub")?.Value
                        ?? User.Identity?.Name;

            if (string.IsNullOrEmpty(hostId))
                return Unauthorized(new { message = "Host not identified" });

            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionId == sessionId && 
                                        s.Publishes.Any(p => p.HostId == hostId));

            if (session == null)
                return NotFound(new { message = "Session not found or you don't have access" });

            session.Status = "Ended";
            session.EndedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return Ok(new { message = "Session ended successfully" });
        }
    }
}