using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.DTOs.Session;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Data;

namespace cts_quiz_backend.Areas.Host.Controllers
{  
    [Area("Host")]
    [Route("api/[area]/[controller]")]
    [ApiController]
    [AllowAnonymous]
    public class QuizSessionController : ControllerBase
    {
        private readonly ISessionService _sessionService;
        private readonly QuizDbContext _context;

        public QuizSessionController(ISessionService sessionService, QuizDbContext context)
        {
            _sessionService = sessionService;
            _context = context;
        }

        /// <summary>
        /// Create a new quiz session from the result component (for SignalR)
        /// </summary>
        [HttpPost("create")]
        public async Task<ActionResult<QuizSessionResponseDto>> CreateQuizSession(CreateQuizSessionDto createQuizSessionDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                Console.WriteLine($"[QuizSessionController] Creating session for QuizId: {createQuizSessionDto.QuizId}");
                var session = await _sessionService.CreateQuizSessionAsync(createQuizSessionDto);
                Console.WriteLine($"[QuizSessionController] Session created successfully: SessionId={session.SessionId}");
                return Ok(session);
            }
            catch (InvalidOperationException ex)
            {
                // Return 409 Conflict for duplicate active session
                Console.WriteLine($"[QuizSessionController] Conflict: {ex.Message}");
                return Conflict(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[QuizSessionController] Error: {ex.Message}");
                return StatusCode(500, new { message = "Error creating quiz session", error = ex.Message });
            }
        }

        /// <summary>
        /// Get session by session ID
        /// </summary>
        [HttpGet("{sessionId:int}")]
        public async Task<ActionResult> GetSessionById(int sessionId)
        {
            try
            {
                var session = await _context.QuizSessions
                    .Include(s => s.Quiz)
                    .Include(s => s.Polls)
                    .FirstOrDefaultAsync(s => s.SessionId == sessionId);
                
                if (session == null)
                    return NotFound(new { message = $"Session with ID {sessionId} not found" });
                
                return Ok(session);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving session", error = ex.Message });
            }
        }

        /// <summary>
        /// Get session by session code
        /// </summary>
        [HttpGet("by-code/{sessionCode}")]
        public async Task<ActionResult<QuizSessionResponseDto>> GetSessionByCode(string sessionCode)
        {
            try
            {
                var session = await _sessionService.GetQuizSessionByCodeAsync(sessionCode);
                
                if (session == null)
                    return NotFound(new { message = $"Session with code '{sessionCode}' not found" });
                
                return Ok(session);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving session", error = ex.Message });
            }
        }

        /// <summary>
        /// Get calendar data for sessions with quiz information
        /// </summary>
        [HttpGet("calendar")]
        public async Task<ActionResult> GetCalendarSessions([FromQuery] string? hostId = null)
        {
            try
            {
                var sessions = await _sessionService.GetCalendarSessionsAsync(hostId);
                return Ok(sessions);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving calendar sessions", error = ex.Message });
            }
        }

        /// <summary>
        /// Update session status (Active, Completed, etc.)
        /// </summary>
        [HttpPut("{sessionId}/status")]
        public async Task<ActionResult<QuizSessionResponseDto>> UpdateSessionStatus(
            int sessionId, 
            [FromBody] UpdateSessionStatusDto statusDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var session = await _sessionService.UpdateQuizSessionStatusAsync(sessionId, statusDto.Status);
                return Ok(session);
            }
            catch (InvalidOperationException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error updating session status", error = ex.Message });
            }
        }

        /// <summary>
        /// Get session summary for results analysis
        /// </summary>
        [HttpGet("{sessionCode}/summary")]
        public async Task<ActionResult> GetSessionSummary(string sessionCode)
        {
            try
            {
                var summary = await _sessionService.GetSessionSummaryAsync(sessionCode);
                if (summary == null)
                    return NotFound(new { message = $"Session '{sessionCode}' not found" });
                
                return Ok(summary);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving session summary", error = ex.Message });
            }
        }

        /// <summary>
        /// Get participant results for session
        /// </summary>
        [HttpGet("{sessionCode}/results")]
        public async Task<ActionResult> GetParticipantResults(string sessionCode)
        {
            try
            {
                var results = await _sessionService.GetParticipantResultsAsync(sessionCode);
                return Ok(results);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving participant results", error = ex.Message });
            }
        }

        /// <summary>
        /// Get question-wise analysis for session
        /// </summary>
        [HttpGet("{sessionCode}/question-analysis")]
        public async Task<ActionResult> GetQuestionAnalysis(string sessionCode)
        {
            try
            {
                var analysis = await _sessionService.GetQuestionAnalysisAsync(sessionCode);
                return Ok(analysis);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving question analysis", error = ex.Message });
            }
        }

        /// <summary>
        /// Get current participant count for session
        /// </summary>
        [HttpGet("{sessionId}/participants/count")]
        public async Task<ActionResult> GetParticipantCount(int sessionId)
        {
            try
            {
                var count = await _sessionService.GetParticipantCountAsync(sessionId);
                return Ok(new { sessionId, count });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving participant count", error = ex.Message });
            }
        }

        /// <summary>
        /// Complete a quiz session (set status to Completed and end time to now)
        /// Called automatically when results page is viewed
        /// </summary>
        [HttpPut("{sessionCode}/complete")]
        public async Task<ActionResult> CompleteQuizSession(string sessionCode, [FromBody] CompleteSessionDto? dto = null)
        {
            try
            {
                var endedAt = dto?.EndedAt ?? DateTime.Now;
                var session = await _sessionService.CompleteQuizSessionAsync(sessionCode, endedAt);
                
                if (session == null)
                    return NotFound(new { message = $"Session '{sessionCode}' not found" });
                
                return Ok(session);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error completing session", error = ex.Message });
            }
        }
    }

    public class UpdateSessionStatusDto
    {
        public string Status { get; set; } = string.Empty;
    }

    public class CompleteSessionDto
    {
        public DateTime? EndedAt { get; set; }
    }
}
