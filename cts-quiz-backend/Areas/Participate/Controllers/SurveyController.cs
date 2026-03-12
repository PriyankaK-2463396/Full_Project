using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Models;
using cts_quiz_backend.Dtos.Survey;
using cts_quiz_backend.Data;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Areas.Participate.Controllers
{
    [Area("Participate")]
    [Route("api/[area]/[controller]")]
    [ApiController]
    public class SurveyController : ControllerBase
    {
        private readonly QuizDbContext _context;
        private readonly ISurveyService _surveyService;

        public SurveyController(QuizDbContext context, ISurveyService surveyService)
        {
            _context = context;
            _surveyService = surveyService;
        }

        [HttpGet("session/{sessionId}")]
        public async Task<ActionResult<SurveyResponseDto>> GetSurveyBySession(int sessionId)
        {
            var survey = await _context.Surveys
                .Include(s => s.SurveyQuestions)
                    .ThenInclude(q => q.SurveyQuestionOptions)
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.QuizSessionId == sessionId);

            if (survey == null)
            {
                return NotFound(new { message = "Survey not found for this session" });
            }

            var response = new SurveyResponseDto
            {
                SurveyId = survey.SurveyId,
                SessionId = survey.QuizSessionId,
                Title = survey.Title,
                Description = survey.Description,
                IsAnonymous = survey.IsAnonymous,
                Status = survey.Status,
                Questions = survey.SurveyQuestions
                    .OrderBy(q => q.QuestionOrder)
                    .Select(q => new SurveyQuestionResponseDto
                    {
                        SurveyQuestionId = q.SurveyQuestionId,
                        SessionId = q.QuizSessionId,
                        QuestionText = q.QuestionText,
                        QuestionType = q.QuestionType,
                        QuestionOrder = q.QuestionOrder,
                        IsRequired = q.IsRequired,
                        ScaleMin = q.ScaleMin,
                        ScaleMax = q.ScaleMax,
                        Options = q.SurveyQuestionOptions
                            .OrderBy(o => o.DisplayOrder)
                            .Select(o => new SurveyQuestionOptionResponseDto
                            {
                                OptionId = o.OptionId,
                                OptionText = o.OptionText,
                                DisplayOrder = o.DisplayOrder,
                                ScoreValue = o.ScoreValue
                            })
                            .ToList()
                    })
                    .ToList()
            };

            return Ok(response);
        }

        [HttpPost("answer")]
        public async Task<ActionResult<SubmitSurveyAnswerResponseDto>> SubmitAnswer(SubmitSurveyAnswerDto submitDto)
        {
            try
            {
                var result = await _surveyService.SubmitAnswerAsync(submitDto);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("session/{sessionId}/summary")]
        public async Task<ActionResult<SurveySessionSummaryDto>> GetSessionSummary(int sessionId)
        {
            try
            {
                var summary = await _surveyService.GetSessionSummaryAsync(sessionId);
                return Ok(summary);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("session/{sessionId}/results")]
        public async Task<ActionResult<SurveyOverallResultDto>> GetSurveyResults(int sessionId)
        {
            try
            {
                var results = await _surveyService.GetSurveyAggregatedResultsAsync(sessionId);
                return Ok(results);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        public class SurveySubmitDto
        {
            public int SessionId { get; set; }
            public int ParticipantId { get; set; }
            public List<SurveyAnswerDto> Responses { get; set; } = new();
        }

        public class SurveyAnswerDto
        {
            public int SurveyQuestionId { get; set; }
            public string? ResponseText { get; set; }
            public decimal? ResponseNumber { get; set; }
            public int? SelectedOptionId { get; set; }
        }

        [HttpPost("submit")]
        public async Task<IActionResult> SubmitSurvey([FromBody] SurveySubmitDto dto)
        {
            var session = await _context.QuizSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SessionId == dto.SessionId);

            if (session == null)
            {
                return NotFound(new { message = "Session not found" });
            }

            var participant = await _context.Participants
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ParticipantId == dto.ParticipantId);

            if (participant == null)
            {
                return BadRequest(new { message = "Participant not found" });
            }

            foreach (var answer in dto.Responses)
            {
                var question = await _context.SurveyQuestions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(q => q.SurveyQuestionId == answer.SurveyQuestionId && q.QuizSessionId == dto.SessionId);

                if (question == null)
                {
                    return BadRequest(new { message = "Invalid survey question" });
                }

                var response = new SurveyResponse
                {
                    SurveyQuestionId = answer.SurveyQuestionId,
                    ParticipantId = dto.ParticipantId,
                    QuizSessionId = dto.SessionId,
                    ResponseText = answer.ResponseText,
                    ResponseNumber = answer.ResponseNumber,
                    SelectedOptionId = answer.SelectedOptionId,
                    SubmittedAt = DateTime.UtcNow
                };

                _context.SurveyResponses.Add(response);
            }

            await _context.SaveChangesAsync();

            return Ok(new { success = true });
        }
    }
}
