using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.DTOs.Question;
using cts_quiz_backend.Dtos.Question;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Areas.Host.Controllers
{
    [Area("Host")]
    [Route("api/[area]/[controller]")]
    [ApiController]
    public class QuestionController : ControllerBase
    {
        private readonly IQuestionService _questionService;

        public QuestionController(IQuestionService questionService)
        {
            _questionService = questionService;
        }

        /// <summary>
        /// Get all questions
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<QuestionResponseDto>>> GetAllQuestions()
        {
            var questions = await _questionService.GetAllQuestionsAsync();
            return Ok(questions);
        }

        /// <summary>
        /// Get question by ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<QuestionResponseDto>> GetQuestion(int id)
        {
            var question = await _questionService.GetQuestionByIdAsync(id);
            if (question == null)
                return NotFound(new { message = "Question not found" });

            return Ok(question);
        }

        /// <summary>
        /// Get all questions for a specific quiz
        /// </summary>
        [HttpGet("quiz/{quizId}")]
        public async Task<ActionResult<IEnumerable<QuestionResponseDto>>> GetQuestionsByQuizId(int quizId)
        {
            var questions = await _questionService.GetQuestionsByQuizIdAsync(quizId);
            return Ok(questions);
        }

        /// <summary>
        /// Create a new question with options
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<QuestionResponseDto>> CreateQuestion(CreateQuestionDto createQuestionDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var question = await _questionService.CreateQuestionAsync(createQuestionDto);
            return CreatedAtAction(nameof(GetQuestion), new { id = question.QuestionId }, question);
        }

        /// <summary>
        /// Update existing question
        /// </summary>
        [HttpPut("{id}")]
        public async Task<ActionResult<QuestionResponseDto>> UpdateQuestion(int id, UpdateQuestionDto updateQuestionDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var question = await _questionService.UpdateQuestionAsync(id, updateQuestionDto);
            if (question == null)
                return NotFound(new { message = "Question not found" });

            return Ok(question);
        }

        /// <summary>
        /// Delete question
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteQuestion(int id)
        {
            var result = await _questionService.DeleteQuestionAsync(id);
            if (!result)
                return NotFound(new { message = "Question not found" });

            return NoContent();
        }

        /// <summary>
        /// Get random questions by category for template generation
        /// </summary>
        [HttpPost("random")]
        public async Task<ActionResult<IEnumerable<QuestionResponseDto>>> GetRandomQuestionsByCategory(RandomQuestionRequestDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var questions = await _questionService.GetRandomQuestionsByCategoryAsync(request);
                return Ok(questions);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = $"Error generating random questions: {ex.Message}" });
            }
        }

        /// <summary>
        /// Get questions by category (limited)
        /// </summary>
        [HttpGet("category/{category}/questions")]
        public async Task<ActionResult<IEnumerable<QuestionResponseDto>>> GetQuestionsByCategory(string category, [FromQuery] int limit = 15)
        {
            try
            {
                var questions = await _questionService.GetQuestionsByCategoryAsync(category, limit);
                return Ok(questions);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = $"Error getting questions by category: {ex.Message}" });
            }
        }

        /// <summary>
        /// Get question count by category
        /// </summary>
        [HttpGet("category/{category}/count")]
        public async Task<ActionResult<CategoryQuestionCountDto>> GetQuestionCountByCategory(string category)
        {
            try
            {
                var result = await _questionService.GetQuestionCountByCategoryAsync(category);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = $"Error getting question count: {ex.Message}" });
            }
        }

        /// <summary>
        /// Get all available categories
        /// </summary>
        [HttpGet("categories")]
        public async Task<ActionResult<IEnumerable<string>>> GetAvailableCategories()
        {
            try
            {
                var categories = await _questionService.GetAvailableCategoriesAsync();
                return Ok(categories);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = $"Error getting categories: {ex.Message}" });
            }
        }

        /// <summary>
        /// Get tags by category
        /// </summary>
        [HttpGet("category/{category}/tags")]
        public async Task<ActionResult<IEnumerable<string>>> GetTagsByCategory(string category)
        {
            try
            {
                var tags = await _questionService.GetTagsByCategoryAsync(category);
                return Ok(tags);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = $"Error getting tags: {ex.Message}" });
            }
        }
    }
}