using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.Services;
using System.ComponentModel.DataAnnotations;

namespace cts_quiz_backend.Areas.Host.Controllers
{
    [Area("Admin")]
    [ApiController]
    [Route("api/[area]/[controller]")]
    // [Authorize] // Temporarily disabled for debugging
    public class AiController : ControllerBase
    {
        private readonly IGeminiApiService _geminiService;
        private readonly ILogger<AiController> _logger;

        public AiController(IGeminiApiService geminiService, ILogger<AiController> logger)
        {
            _geminiService = geminiService;
            _logger = logger;
        }

        [HttpPost("chat")]
        public async Task<IActionResult> SendMessage([FromBody] ChatRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Message))
                {
                    return BadRequest(new { error = "Message is required" });
                }

                _logger.LogInformation("Processing chat message from user: {UserId}", User.Identity?.Name);

                var response = await _geminiService.SendMessageAsync(request.Message);

                return Ok(new ChatResponse
                {
                    Message = response,
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "HTTP error during Gemini API call");
                return StatusCode(502, new { error = "AI service temporarily unavailable" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing chat message");
                return StatusCode(500, new { error = "Internal server error" });
            }
        }

        [HttpPost("generate-quiz")]
        public async Task<IActionResult> GenerateQuiz([FromBody] QuizGenerationRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Topic))
                {
                    return BadRequest(new { error = "Topic is required" });
                }

                if (request.QuestionCount < 1 || request.QuestionCount > 25)
                {
                    return BadRequest(new { error = "Question count must be between 1 and 25" });
                }

                _logger.LogInformation("Generating quiz for topic: {Topic}, Questions: {Count}, Difficulty: {Difficulty}", 
                    request.Topic, request.QuestionCount, request.Difficulty);

                var response = await _geminiService.GenerateQuizAsync(
                    request.Topic, 
                    request.QuestionCount, 
                    request.Difficulty ?? "medium"
                );

                return Ok(new QuizGenerationResponse
                {
                    QuizData = response,
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "HTTP error during quiz generation");
                return StatusCode(502, new { error = "AI service temporarily unavailable" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating quiz");
                return StatusCode(500, new { error = "Internal server error" });
            }
        }

        [HttpGet("health")]
        [AllowAnonymous]
        public IActionResult HealthCheck()
        {
            return Ok(new { 
                status = "healthy", 
                service = "AI Controller",
                timestamp = DateTime.UtcNow 
            });
        }
    }

    public class ChatRequest
    {
        [Required]
        [MaxLength(2000)]
        public string Message { get; set; } = string.Empty;
    }

    public class ChatResponse
    {
        public string Message { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
    }

    public class QuizGenerationRequest
    {
        [Required]
        [MaxLength(200)]
        public string Topic { get; set; } = string.Empty;

        [Range(1, 25)]
        public int QuestionCount { get; set; } = 10;

        [MaxLength(50)]
        public string? Difficulty { get; set; } = "medium";

        [MaxLength(100)]
        public string? Category { get; set; }
    }

    public class QuizGenerationResponse
    {
        public string QuizData { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
    }
}