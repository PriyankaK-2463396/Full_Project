using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.DTOs.Quiz;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Areas.Participate.Controllers
{
    [Area("Participate")]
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
        /// Get all published quizzes available for participants
        /// </summary>
        [HttpGet("published")]
        public async Task<ActionResult<IEnumerable<QuizResponseDto>>> GetPublishedQuizzes()
        {
            var quizzes = await _quizService.GetQuizzesByStatusAsync("Published");
            return Ok(quizzes);
        }

        /// <summary>
        /// Get a specific published quiz details
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<QuizResponseDto>> GetQuiz(int id)
        {
            var quiz = await _quizService.GetQuizByIdAsync(id);
            if (quiz == null || quiz.Status != "Published")
                return NotFound(new { message = "Quiz not available" });

            return Ok(quiz);
        }

        /// <summary>
        /// Get quizzes by category for participants
        /// </summary>
        [HttpGet("category/{category}")]
        public async Task<ActionResult<IEnumerable<QuizResponseDto>>> GetQuizzesByCategory(string category)
        {
            var quizzes = await _quizService.GetQuizzesByCategoryAsync(category);
            return Ok(quizzes.Where(q => q.Status == "Published"));
        }
    }
}