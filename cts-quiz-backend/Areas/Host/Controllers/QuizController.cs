using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.DTOs.Quiz;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Areas.Host.Controllers
{
    [Area("Host")]
    [Route("api/[area]/[controller]")]
    [ApiController]
    public class QuizController : ControllerBase
    {
        private readonly IQuizService _quizService;

        public QuizController(IQuizService quizService)
        {
            _quizService = quizService;
        }

        /// <summary>
        /// Get all quizzes (Host view)
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<QuizResponseDto>>> GetAllQuizzes()
        {
            var quizzes = await _quizService.GetAllQuizzesAsync();
            return Ok(quizzes);
        }

        /// <summary>
        /// Get quizzes by host/creator name
        /// </summary>
        [HttpGet("host/{hostName}")]
        public async Task<ActionResult<IEnumerable<QuizResponseDto>>> GetQuizzesByHost(string hostName)
        {
            if (string.IsNullOrWhiteSpace(hostName))
                return BadRequest(new { message = "Host name is required" });

            var quizzes = await _quizService.GetQuizzesByHostAsync(hostName);
            return Ok(quizzes);
        }

        /// <summary>
        /// Get quiz by ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<QuizResponseDto>> GetQuiz(int id)
        {
            var quiz = await _quizService.GetQuizByIdAsync(id);
            if (quiz == null)
                return NotFound(new { message = "Quiz not found" });

            return Ok(quiz);
        }

        /// <summary>
        /// Get quiz with full questions and options for editing
        /// </summary>
        [HttpGet("GetForEdit")]
        public async Task<ActionResult> GetForEdit([FromQuery] int quizId)
        {
            var quiz = await _quizService.GetQuizForEditAsync(quizId);
            if (quiz == null)
                return NotFound(new { message = "Quiz not found" });

            return Ok(quiz);
        }

        /// <summary>
        /// Create a new quiz
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<QuizResponseDto>> CreateQuiz(CreateQuizDto createQuizDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var quiz = await _quizService.CreateQuizAsync(createQuizDto);
            return CreatedAtAction(nameof(GetQuiz), new { id = quiz.QuizId }, quiz);
        }

        /// <summary>
        /// Update existing quiz
        /// </summary>
        [HttpPut("{id}")]
        public async Task<ActionResult<QuizResponseDto>> UpdateQuiz(int id, UpdateQuizDto updateQuizDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var quiz = await _quizService.UpdateQuizAsync(id, updateQuizDto);
            if (quiz == null)
                return NotFound(new { message = "Quiz not found" });

            return Ok(quiz);
        }

        /// <summary>
        /// Delete quiz
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteQuiz(int id)
        {
            var result = await _quizService.DeleteQuizAsync(id);
            if (!result)
                return NotFound(new { message = "Quiz not found" });

            return NoContent();
        }

        /// <summary>
        /// Get quizzes by status (Draft, Published, Archived)
        /// </summary>
        [HttpGet("status/{status}")]
        public async Task<ActionResult<IEnumerable<QuizResponseDto>>> GetQuizzesByStatus(string status)
        {
            var quizzes = await _quizService.GetQuizzesByStatusAsync(status);
            return Ok(quizzes);
        }

        /// <summary>
        /// Get quizzes by category
        /// </summary>
        [HttpGet("category/{category}")]
        public async Task<ActionResult<IEnumerable<QuizResponseDto>>> GetQuizzesByCategory(string category)
        {
            var quizzes = await _quizService.GetQuizzesByCategoryAsync(category);
            return Ok(quizzes);
        }

        /// <summary>
        /// Create multiple quizzes with questions in bulk
        /// </summary>
        [HttpPost("CreateBulk")]
        public async Task<ActionResult> CreateBulk([FromBody] CreateQuizDto createQuizDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var quiz = await _quizService.CreateQuizAsync(createQuizDto);
                return Ok(new { 
                    success = true, 
                    message = "Quiz created successfully",
                    quizId = quiz.QuizId,
                    quizNumber = quiz.QuizNumber,  // ✅ Added for QR code
                    data = quiz  // ✅ Full quiz data
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// Get quizzes by creator using query parameter (MVC style)
        /// </summary>
        [HttpGet("GetByHost")]
        public async Task<ActionResult<IEnumerable<QuizResponseDto>>> GetByHost([FromQuery] string createdBy)
        {
            if (string.IsNullOrWhiteSpace(createdBy))
                return BadRequest(new { message = "CreatedBy parameter is required" });

            Console.WriteLine($"[GetByHost] Fetching quizzes for host: {createdBy}");
            var quizzes = await _quizService.GetQuizzesByHostAsync(createdBy);
            
            var quizList = quizzes.ToList();
            Console.WriteLine($"[GetByHost] Returning {quizList.Count} quizzes:");
            foreach (var q in quizList)
            {
                Console.WriteLine($"  - Quiz {q.QuizId} ({q.QuizNumber}): Status={q.Status}");
            }
            
            return Ok(new { success = true, data = quizzes });
        }

        /// <summary>
        /// Sync quiz status - Reset to Draft if no active session exists
        /// </summary>
        [HttpPost("{quizId}/sync-status")]
        public async Task<IActionResult> SyncQuizStatus(int quizId)
        {
            try
            {
                Console.WriteLine($"[SyncQuizStatus] Syncing status for Quiz {quizId}");
                await _quizService.UpdateQuizStatusAsync(quizId, "Draft");
                Console.WriteLine($"[SyncQuizStatus] Reset Quiz {quizId} to Draft status");
                return Ok(new { success = true, message = "Quiz status reset to Draft" });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SyncQuizStatus] Error: {ex.Message}");
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// Update quiz status directly
        /// </summary>
        [HttpPut("{quizId}/status")]
        public async Task<IActionResult> UpdateQuizStatus(int quizId, [FromBody] UpdateStatusRequest request)
        {
            try
            {
                var quiz = await _quizService.GetQuizByIdAsync(quizId);
                if (quiz == null)
                    return NotFound(new { message = "Quiz not found" });

                // Update only the status field
                var updateDto = new UpdateQuizDto
                {
                    QuizName = quiz.QuizName,
                    QuizNumber = quiz.QuizNumber,
                    TemplateId = quiz.TemplateId,
                    Status = request.Status ?? "Draft"
                };

                await _quizService.UpdateQuizAsync(quizId, updateDto);
                Console.WriteLine($"[UpdateQuizStatus] Quiz {quizId} status updated to {request.Status}");
                
                return Ok(new { success = true, message = $"Quiz status updated to {request.Status}" });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[UpdateQuizStatus] Error: {ex.Message}");
                return BadRequest(new { success = false, message = ex.Message });
            }
        }
    }
}

public class UpdateStatusRequest
{
    public string? Status { get; set; }
}