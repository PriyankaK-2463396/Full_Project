using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.DTOs.Session;
using cts_quiz_backend.DTOs.Participant;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Areas.Participate.Controllers
{
    [Area("Participate")]
    [Route("api/[area]/[controller]")]
    [ApiController]
    public class SessionController : ControllerBase
    {
        private readonly ISessionService _sessionService;

        public SessionController(ISessionService sessionService)
        {
            _sessionService = sessionService;
        }

        /// <summary>
        /// Start a new quiz session
        /// </summary>
        [HttpPost("start")]
        public async Task<ActionResult<SessionResponseDto>> StartSession(CreateSessionDto createSessionDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var session = await _sessionService.StartSessionAsync(createSessionDto);
                return Ok(session);
            }
            catch (Exception ex)
            {
                // Log the detailed error for debugging
                Console.WriteLine($"SessionController StartSession Error: {ex.Message}");
                Console.WriteLine($"Inner Exception: {ex.InnerException?.Message}");
                Console.WriteLine($"Stack Trace: {ex.StackTrace}");
                
                return StatusCode(500, new { 
                    message = "Failed to start session", 
                    error = ex.Message,
                    innerError = ex.InnerException?.Message 
                });
            }
        }

        /// <summary>
        /// Get session details
        /// </summary>
        [HttpGet("{sessionId}")]
        public async Task<ActionResult<SessionResponseDto>> GetSession(int sessionId)
        {
            var session = await _sessionService.GetSessionByIdAsync(sessionId);
            if (session == null)
                return NotFound(new { message = "Session not found" });

            return Ok(session);
        }

        /// <summary>
        /// Submit answer for a question in session
        /// </summary>
        [HttpPost("answer")]
        public async Task<ActionResult> SubmitAnswer(SubmitAnswerDto submitAnswerDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            await _sessionService.SubmitAnswerAsync(submitAnswerDto);
            return Ok(new { message = "Answer submitted successfully" });
        }

        /// <summary>
        /// Complete the session
        /// </summary>
        [HttpPost("{sessionId}/complete")]
        public async Task<ActionResult<SessionResultDto>> CompleteSession(int sessionId)
        {
            var result = await _sessionService.CompleteSessionAsync(sessionId);
            if (result == null)
                return NotFound(new { message = "Session not found" });

            return Ok(result);
        }

        /// <summary>
        /// Validate if a session code is valid and active
        /// </summary>
        [HttpPost("validate")]
        public async Task<ActionResult<ValidateSessionDto>> ValidateSession([FromBody] string sessionCode)
        {
            var result = await _sessionService.ValidateSessionCodeAsync(sessionCode);
            return Ok(result);
        }

        /// <summary>
        /// Join a session - creates participant entry
        /// </summary>
        [HttpPost("join")]
        public async Task<ActionResult<ParticipantResponseDto>> JoinSession([FromBody] JoinSessionDto joinDto)
        {
            try
            {
                Console.WriteLine($"[SessionController.JoinSession] Received request: SessionCode={joinDto?.SessionCode}, Nickname={joinDto?.Nickname}");
                
                if (joinDto == null)
                {
                    Console.WriteLine("[SessionController.JoinSession] joinDto is null");
                    return BadRequest(new { message = "Request body is required" });
                }
                
                var participant = await _sessionService.JoinSessionAsync(joinDto);
                Console.WriteLine($"[SessionController.JoinSession] Success: ParticipantId={participant.ParticipantId}");
                return Ok(participant);
            }
            catch (InvalidOperationException ex)
            {
                Console.WriteLine($"[SessionController.JoinSession] InvalidOperationException: {ex.Message}");
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SessionController.JoinSession] Unexpected error: {ex.Message}");
                Console.WriteLine($"[SessionController.JoinSession] Stack trace: {ex.StackTrace}");
                return StatusCode(500, new { message = "An error occurred while joining the session", error = ex.Message });
            }
        }

        /// <summary>
        /// Get all questions for a session
        /// </summary>
        [HttpGet("{sessionId}/questions")]
        public async Task<ActionResult<SessionQuestionsDto>> GetSessionQuestions(int sessionId)
        {
            try
            {
                var questions = await _sessionService.GetSessionQuestionsAsync(sessionId);
                return Ok(questions);
            }
            catch (InvalidOperationException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        /// <summary>
        /// Submit a participant's answer
        /// </summary>
        [HttpPost("submit-answer")]
        public async Task<ActionResult<SubmitAnswerResponseDto>> SubmitAnswer([FromBody] SubmitAnswerRequestDto request)
        {
            try
            {
                Console.WriteLine($"[SubmitAnswer] Received request - ParticipantId: {request.ParticipantId}, QuestionId: {request.QuestionId}, OptionId: {request.SelectedOptionId}");
                var result = await _sessionService.SubmitParticipantAnswerAsync(request);
                Console.WriteLine($"[SubmitAnswer] Result - IsCorrect: {result.IsCorrect}, CorrectOptionId: {result.CorrectOptionId}");
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                Console.WriteLine($"[SubmitAnswer] InvalidOperationException: {ex.Message}");
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SubmitAnswer] Exception: {ex.Message}");
                Console.WriteLine($"[SubmitAnswer] StackTrace: {ex.StackTrace}");
                return StatusCode(500, new { message = $"Internal server error: {ex.Message}" });
            }
        }
    }
}