using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.Services.Interfaces;

// Alias the namespaces to avoid ambiguity.  POST uses the Feedback DTOs, other
// endpoints still rely on the analytics variants for reporting.
using FeedbackDtos = cts_quiz_backend.DTOs.Feedback;
using AnalyticsDtos = cts_quiz_backend.Dtos.Analytics;

namespace cts_quiz_backend.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Route("api/[area]/[controller]")]
    [ApiController]
    public class FeedbackController : ControllerBase
    {
        private readonly IFeedbackService _feedbackService;

        public FeedbackController(IFeedbackService feedbackService)
        {
            _feedbackService = feedbackService;
        }

        /// <summary>
        /// Submit new feedback
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<FeedbackDtos.FeedbackResponseDto>> CreateFeedback(
            [FromBody] FeedbackDtos.CreateFeedbackDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var result = await _feedbackService.CreateFeedbackAsync(dto);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = $"Error creating feedback: {ex.Message}" });
            }
        }

        /// <summary>
        /// Get all feedback for a specific quiz
        /// </summary>
        [HttpGet("{quizId}")]
        public async Task<ActionResult<List<AnalyticsDtos.FeedbackResponseDto>>> GetFeedbackByQuiz(int quizId)
        {
            try
            {
                var feedbacks = await _feedbackService.GetFeedbackByQuizAsync(quizId);
                return Ok(feedbacks);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = $"Error retrieving feedback: {ex.Message}" });
            }
        }

        /// <summary>
        /// Get analytics for a specific quiz
        /// </summary>
        [HttpGet("analytics/{quizId}")]
        public async Task<ActionResult<AnalyticsDtos.QuizAnalyticsDto>> GetQuizAnalytics(int quizId)
        {
            try
            {
                var analytics = await _feedbackService.GetQuizAnalyticsAsync(quizId);
                return Ok(analytics);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = $"Error retrieving analytics: {ex.Message}" });
            }
        }

        /// <summary>
        /// Get emoji summary across all quizzes
        /// </summary>
        [HttpGet("emoji-summary")]
        public async Task<ActionResult<List<AnalyticsDtos.EmojiSummaryDto>>> GetEmojiSummary()
        {
            try
            {
                var summary = await _feedbackService.GetEmojiSummaryAsync();
                return Ok(summary);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = $"Error retrieving emoji summary: {ex.Message}" });
            }
        }

        /// <summary>
        /// Get rating distribution across all quizzes
        /// </summary>
        [HttpGet("rating-distribution")]
        public async Task<ActionResult<List<AnalyticsDtos.RatingDistributionDto>>> GetRatingDistribution()
        {
            try
            {
                var distribution = await _feedbackService.GetRatingDistributionAsync();
                return Ok(distribution);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = $"Error retrieving rating distribution: {ex.Message}" });
            }
        }

        /// <summary>
        /// Get all hosts who have conducted quizzes
        /// </summary>
        [HttpGet("hosts/all")]
        public async Task<ActionResult<List<AnalyticsDtos.HostDto>>> GetAllHosts()
        {
            try
            {
                var hosts = await _feedbackService.GetAllHostsAsync();
                return Ok(hosts);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = $"Error retrieving hosts: {ex.Message}" });
            }
        }

        /// <summary>
        /// Get all quizzes conducted by a specific host
        /// </summary>
        [HttpGet("host/{hostId}/quizzes")]
        public async Task<ActionResult<List<AnalyticsDtos.HostQuizDto>>> GetQuizzesByHost(string hostId)
        {
            try
            {
                var quizzes = await _feedbackService.GetQuizzesByHostAsync(hostId);
                return Ok(quizzes);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = $"Error retrieving quizzes: {ex.Message}" });
            }
        }

        /// <summary>
        /// Get feedback analytics for a specific quiz conducted by a host
        /// </summary>
        [HttpGet("host/{hostId}/quiz/{quizId}/analytics")]
        public async Task<ActionResult<AnalyticsDtos.HostFeedbackAnalyticsDto>> GetHostFeedbackAnalytics(string hostId, int quizId)
        {
            try
            {
                var analytics = await _feedbackService.GetHostFeedbackAnalyticsAsync(hostId, quizId);
                return Ok(analytics);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = $"Error retrieving host feedback analytics: {ex.Message}" });
            }
        }
    }
}
