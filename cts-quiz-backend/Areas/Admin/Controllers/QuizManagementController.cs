using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Data;
using cts_quiz_backend.Dtos;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Areas.Admin.Controllers
{
    [Area("Admin")]
    [ApiController]
    [Route("api/[area]/[controller]")]
    public class QuizManagementController : ControllerBase
    {
        private readonly QuizDbContext _context;
        private readonly IQuizService _quizService;
        private readonly IPollService _pollService;
        private readonly ISurveyService _surveyService;

        public QuizManagementController(
            QuizDbContext context,
            IQuizService quizService,
            IPollService pollService,
            ISurveyService surveyService)
        {
            _context = context;
            _quizService = quizService;
            _pollService = pollService;
            _surveyService = surveyService;
        }

        // GET: /api/admin/QuizManagement/quizzes
        [HttpGet("quizzes")]
        public async Task<IActionResult> GetAllQuizzes()
        {
            var quizzes = await _context.Quizes
                .Include(q => q.Publishes)
                .ThenInclude(p => p.Session)
                .Select(q => new
                {
                    QuizId = q.QuizId,
                    QuizNumber = q.QuizNumber,
                    CreatedBy = q.CreatedBy,
                    CreatedAt = q.CreatedAt,
                    UpdatedAt = q.UpdatedAt,
                    Sessions = q.Publishes.Select(p => new
                    {
                        SessionId = p.SessionId,
                        HostId = p.HostId,
                        PublishedBy = p.PublishedBy,
                        Status = p.Status,
                        CreatedAt = p.Session.StartedAt
                    }).ToList()
                })
                .ToListAsync();

            return Ok(quizzes);
        }

        // GET: /api/admin/QuizManagement/surveys
        [HttpGet("surveys")]
        public async Task<IActionResult> GetAllSurveys()
        {
            var surveys = await _surveyService.GetAllSurveysAsync();
            return Ok(surveys);
        }

        // GET: /api/admin/QuizManagement/polls
        [HttpGet("polls")]
        public async Task<IActionResult> GetAllPolls()
        {
            var polls = await _pollService.GetAllPollsAsync();
            return Ok(polls);
        }

        // GET: /api/admin/QuizManagement/dashboard
        [HttpGet("dashboard")]
        public async Task<IActionResult> GetManagementDashboard()
        {
            var totalQuizzes = await _context.Quizes.CountAsync();
            var totalSurveys = await _context.Surveys.CountAsync();
            var totalPolls = await _context.Polls.CountAsync();
            var totalFeedbacks = await _context.QuizFeedbacks.CountAsync();

            var recentQuizzes = await _context.Quizes
                .OrderByDescending(q => q.CreatedAt)
                .Take(5)
                .Select(q => new
                {
                    QuizId = q.QuizId,
                    QuizNumber = q.QuizNumber,
                    CreatedBy = q.CreatedBy,
                    CreatedAt = q.CreatedAt
                })
                .ToListAsync();

            var activeQuizSessions = await _context.QuizSessions
                .Where(s => s.Status == "Active")
                .Include(s => s.Quiz)
                .Select(s => new
                {
                    SessionId = s.SessionId,
                    QuizNumber = s.Quiz.QuizNumber,
                    CreatedAt = s.StartedAt,
                    ParticipantCount = s.Participants.Count()
                })
                .ToListAsync();

            var dashboard = new
            {
                Statistics = new
                {
                    TotalQuizzes = totalQuizzes,
                    TotalSurveys = totalSurveys,
                    TotalPolls = totalPolls,
                    TotalFeedbacks = totalFeedbacks,
                    ActiveSessions = activeQuizSessions.Count
                },
                RecentQuizzes = recentQuizzes,
                ActiveSessions = activeQuizSessions
            };

            return Ok(dashboard);
        }

        // DELETE: /api/admin/QuizManagement/quizzes/{id}
        [HttpDelete("quizzes/{id}")]
        public async Task<IActionResult> DeleteQuiz(int id)
        {
            var quiz = await _context.Quizes.FindAsync(id);
            if (quiz == null)
                return NotFound(new { message = "Quiz not found" });

            // Check if quiz has active sessions
            var hasActiveSessions = await _context.QuizSessions
                .AnyAsync(s => s.QuizId == id && s.Status == "Active");

            if (hasActiveSessions)
                return BadRequest(new { message = "Cannot delete quiz with active sessions" });

            _context.Quizes.Remove(quiz);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Quiz deleted successfully" });
        }

        // DELETE: /api/admin/QuizManagement/surveys/{id}
        [HttpDelete("surveys/{id}")]
        public async Task<IActionResult> DeleteSurvey(int id)
        {
            var survey = await _context.Surveys.FindAsync(id);
            if (survey == null)
                return NotFound(new { message = "Survey not found" });

            _context.Surveys.Remove(survey);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Survey deleted successfully" });
        }

        // DELETE: /api/admin/QuizManagement/polls/{id}
        [HttpDelete("polls/{id}")]
        public async Task<IActionResult> DeletePoll(int id)
        {
            var poll = await _context.Polls.FindAsync(id);
            if (poll == null)
                return NotFound(new { message = "Poll not found" });

            _context.Polls.Remove(poll);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Poll deleted successfully" });
        }

        // GET: /api/admin/QuizManagement/quizzes/by-host/{hostId}
        [HttpGet("quizzes/by-host/{hostId}")]
        public async Task<IActionResult> GetQuizzesByHost(string hostId)
        {
            var hostQuizzes = await _context.Publishes
                .Where(p => p.HostId == hostId)
                .Include(p => p.Quiz)
                .Include(p => p.Session)
                .Select(p => new
                {
                    QuizId = p.Quiz.QuizId,
                    QuizNumber = p.Quiz.QuizNumber,
                    SessionId = p.SessionId,
                    HostId = p.HostId,
                    Status = p.Status,
                    CreatedAt = p.Session.StartedAt,
                    ParticipantCount = p.Session.Participants.Count()
                })
                .ToListAsync();

            return Ok(hostQuizzes);
        }

        // GET: /api/admin/QuizManagement/surveys/by-host/{hostId}
        [HttpGet("surveys/by-host/{hostId}")]
        public async Task<IActionResult> GetSurveysByHost(string hostId)
        {
            var hostSurveys = await _context.Surveys
                .Include(s => s.QuizSession)
                .Where(s => s.QuizSession != null && s.QuizSession.HostId == hostId)
                .Select(s => new
                {
                    SurveyId = s.SurveyId,
                    SurveyTitle = s.Title,
                    HostId = hostId,
                    Status = s.Status,
                    CreatedAt = s.QuizSession.StartedAt
                })
                .ToListAsync();

            return Ok(hostSurveys);
        }

        // GET: /api/admin/QuizManagement/polls/by-host/{hostId}
        [HttpGet("polls/by-host/{hostId}")]
        public async Task<IActionResult> GetPollsByHost(string hostId)
        {
            var hostPolls = await _context.QuizSessions
                .Where(s => s.HostId == hostId)
                .Include(s => s.Polls)
                .SelectMany(s => s.Polls)
                .Select(p => new
                {
                    PollId = p.PollId,
                    PollTitle = p.PollTitle,
                    PollQuestion = p.PollQuestion,
                    Status = p.PollStatus,
                    CreatedAt = p.CreatedAt
                })
                .ToListAsync();

            return Ok(hostPolls);
        }

        // GET: /api/admin/QuizManagement/analytics
        [HttpGet("analytics")]
        public async Task<IActionResult> GetAnalytics()
        {
            var analytics = new
            {
                QuizzesByMonth = await _context.Quizes
                    .Where(q => q.CreatedAt.HasValue)
                    .GroupBy(q => new { q.CreatedAt.Value.Year, q.CreatedAt.Value.Month })
                    .Select(g => new { Month = $"{g.Key.Year}-{g.Key.Month:D2}", Count = g.Count() })
                    .OrderBy(x => x.Month)
                    .ToListAsync(),

                TopHosts = await _context.Publishes
                    .GroupBy(p => p.HostId)
                    .Select(g => new { HostId = g.Key, QuizCount = g.Count() })
                    .OrderByDescending(x => x.QuizCount)
                    .Take(10)
                    .ToListAsync(),

                AverageParticipants = await _context.QuizSessions
                    .Where(s => s.Participants.Any())
                    .AverageAsync(s => s.Participants.Count()),

                TotalParticipants = await _context.Participants.CountAsync()
            };

            return Ok(analytics);
        }
    }
}