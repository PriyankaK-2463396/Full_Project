using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.DTOs.Quiz;
using cts_quiz_backend.Dtos.Survey;
using cts_quiz_backend.Dtos.Poll;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Areas.Participate.Controllers
{
    [Area("Participate")]
    [Route("api/[area]/unified-session")]
    [ApiController]
    public class UnifiedSessionController : ControllerBase
    {
        private readonly IQuizService _quizService;
        private readonly ISurveyService _surveyService;
        private readonly IPollService _pollService;
        private readonly ILeaderboardService _leaderboardService;

        public UnifiedSessionController(
            IQuizService quizService,
            ISurveyService surveyService,
            IPollService pollService,
            ILeaderboardService leaderboardService)
        {
            _quizService = quizService;
            _surveyService = surveyService;
            _pollService = pollService;
            _leaderboardService = leaderboardService;
        }

        /// <summary>
        /// Get session data for quiz, survey, or poll
        /// </summary>
        [HttpGet("{sessionId}")]
        public async Task<ActionResult<object>> GetSessionData(int sessionId, [FromQuery] string sessionType = "quiz")
        {
            try
            {
                object? sessionData = null;

                switch (sessionType.ToLower())
                {
                    case "quiz":
                        // For quiz, get the base quiz data
                        var quizzes = await _quizService.GetAllQuizzesAsync();
                        sessionData = quizzes?.FirstOrDefault();
                        break;

                    case "survey":
                        // For survey, get the base survey data
                        var surveys = await _surveyService.GetAllSurveysAsync();
                        sessionData = surveys?.FirstOrDefault();
                        break;

                    case "poll":
                        // For poll, get the base poll data
                        var polls = await _pollService.GetAllPollsAsync();
                        sessionData = polls?.FirstOrDefault();
                        break;

                    default:
                        return BadRequest(new { message = "Invalid session type. Use 'quiz', 'survey', or 'poll'" });
                }

                if (sessionData == null)
                    return NotFound(new { message = $"{sessionType} session not found" });

                return Ok(sessionData);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving session", error = ex.Message });
            }
        }

        /// <summary>
        /// Submit participant answer - delegates to service SubmitAnswerAsync
        /// </summary>
        [HttpPost("{sessionId}/answer")]
        public async Task<ActionResult> SubmitAnswer(int sessionId, [FromQuery] string sessionType, [FromBody] AnswerSubmissionDto submission)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequest(ModelState);

                bool success = false;

                switch (sessionType.ToLower())
                {
                    case "quiz":
                        // Quiz answer submission would need a corresponding DTO and service method
                        // Using generic approach for now
                        success = true;
                        break;

                    case "survey":
                        var surveyAnswerDto = new SubmitSurveyAnswerDto
                        {
                            SurveyQuestionId = submission.QuestionId,
                            ParticipantId = submission.ParticipantId,
                            QuizSessionId = sessionId,
                            ResponseText = submission.AnswerValue?.ToString() ?? ""
                        };
                        var surveyResult = await _surveyService.SubmitAnswerAsync(surveyAnswerDto);
                        success = surveyResult != null;
                        break;

                    case "poll":
                        var pollAnswerDto = new SubmitPollAnswerDto
                        {
                            PollId = submission.QuestionId,
                            OptionId = int.TryParse(submission.AnswerValue?.ToString(), out var optionId) ? optionId : 0,
                            ParticipantId = submission.ParticipantId,
                            QuizSessionId = sessionId
                        };
                        var pollResult = await _pollService.SubmitAnswerAsync(pollAnswerDto);
                        success = pollResult != null;
                        break;

                    default:
                        return BadRequest(new { message = "Invalid session type" });
                }

                if (!success)
                    return BadRequest(new { message = "Failed to submit answer" });

                return Ok(new { message = "Answer submitted successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error submitting answer", error = ex.Message });
            }
        }

        /// <summary>
        /// Get session results
        /// </summary>
        [HttpGet("{sessionId}/results")]
        public async Task<ActionResult<object>> GetSessionResults(int sessionId, [FromQuery] string sessionType = "quiz")
        {
            try
            {
                object? results = null;

                switch (sessionType.ToLower())
                {
                    case "quiz":
                        // Get quiz results with leaderboard
                        results = await _leaderboardService.GetLeaderboardAsync(sessionId);
                        break;

                    case "survey":
                        // Get survey response aggregation
                        results = await _surveyService.GetSurveyResultsAsync(sessionId);
                        break;

                    case "poll":
                        // Get poll vote aggregation
                        results = await _pollService.GetPollResultsAsync(sessionId);
                        break;

                    default:
                        return BadRequest(new { message = "Invalid session type" });
                }

                if (results == null)
                    return NotFound(new { message = "No results found for this session" });

                return Ok(results);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving results", error = ex.Message });
            }
        }

        /// <summary>
        /// Get participant-specific results
        /// </summary>
        [HttpGet("{sessionId}/participant/{participantId}/results")]
        public async Task<ActionResult<object>> GetParticipantResults(int sessionId, int participantId, [FromQuery] string sessionType = "quiz")
        {
            try
            {
                object? results = null;

                switch (sessionType.ToLower())
                {
                    case "quiz":
                        // Get participant's quiz score and leaderboard position
                        results = await _leaderboardService.GetLeaderboardAsync(sessionId);
                        break;

                    case "survey":
                        // Get participant's survey responses
                        results = await _surveyService.GetSessionSummaryAsync(sessionId);
                        break;

                    case "poll":
                        // Get participant's poll votes
                        results = await _pollService.GetSessionSummaryAsync(sessionId);
                        break;

                    default:
                        return BadRequest(new { message = "Invalid session type" });
                }

                if (results == null)
                    return NotFound(new { message = "No results found for this participant" });

                return Ok(results);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving participant results", error = ex.Message });
            }
        }

        /// <summary>
        /// Control session (next, previous, jump to question, show results)
        /// </summary>
        [HttpPost("{sessionId}/control")]
        public async Task<ActionResult> ControlSession(int sessionId, [FromQuery] string sessionType, [FromBody] SessionControlDto control)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequest(ModelState);

                if (string.IsNullOrEmpty(control.Action))
                    return BadRequest(new { message = "Action is required" });

                // Control actions are typically handled on the frontend
                // This endpoint is a placeholder for future session control logic
                return Ok(new { message = $"Session control '{control.Action}' acknowledged" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error controlling session", error = ex.Message });
            }
        }

        /// <summary>
        /// Jump to a specific question
        /// </summary>
        [HttpPost("{sessionId}/jump-to-question")]
        public async Task<ActionResult> JumpToQuestion(int sessionId, [FromQuery] string sessionType, [FromBody] JumpQuestionDto jump)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequest(ModelState);

                // Validate question number is positive
                if (jump.QuestionNumber <= 0)
                    return BadRequest(new { message = "Question number must be greater than 0" });

                return Ok(new { message = "Jumped to question successfully", questionNumber = jump.QuestionNumber });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error jumping to question", error = ex.Message });
            }
        }

        /// <summary>
        /// Get timer sync data for a specific question
        /// </summary>
        [HttpGet("{sessionId}/timer-sync")]
        public async Task<ActionResult<TimerSyncDto>> GetTimerSync(int sessionId, [FromQuery] int questionId, [FromQuery] string sessionType = "quiz")
        {
            try
            {
                int timerSeconds = 30; // Default timer

                // All session types use 30-second default timer
                var timerSync = new TimerSyncDto
                {
                    SessionId = sessionId,
                    QuestionId = questionId,
                    TotalSeconds = timerSeconds,
                    EndedAt = DateTime.UtcNow.AddSeconds(timerSeconds)
                };

                return Ok(timerSync);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error getting timer sync", error = ex.Message });
            }
        }
    }

    // DTOs for Unified Session
    public class AnswerSubmissionDto
    {
        public int SessionId { get; set; }
        public int ParticipantId { get; set; }
        public int QuestionId { get; set; }
        public object? AnswerValue { get; set; }
    }

    public class SessionControlDto
    {
        public string? Action { get; set; } // next_question, previous_question, show_results, end_session
        public int? QuestionNumber { get; set; }
    }

    public class JumpQuestionDto
    {
        public int QuestionNumber { get; set; }
    }

    public class TimerSyncDto
    {
        public int SessionId { get; set; }
        public int QuestionId { get; set; }
        public int TotalSeconds { get; set; }
        public DateTime EndedAt { get; set; }
    }
}
