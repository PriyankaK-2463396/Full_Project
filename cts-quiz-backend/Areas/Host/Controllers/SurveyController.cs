using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.Dtos.Survey;
using cts_quiz_backend.Services.Interfaces;
using cts_quiz_backend.Services;
using cts_quiz_backend.Dtos;

namespace cts_quiz_backend.Areas.Host.Controllers
{
    [Area("Host")]
    [Route("api/[area]/[controller]")]
    [Route("api/survey")] // Add non-area route for publish
    [ApiController]
    public class SurveyController : ControllerBase
    {
        private readonly ISurveyService _surveyService;
        private readonly IWordCloudService _wordCloudService;

        public SurveyController(ISurveyService surveyService, IWordCloudService wordCloudService)
        {
            _surveyService = surveyService;
            _wordCloudService = wordCloudService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<SurveyResponseDto>>> GetAllSurveys()
        {
            var surveys = await _surveyService.GetAllSurveysAsync();
            return Ok(surveys);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<SurveyResponseDto>> GetSurvey(int id)
        {
            var survey = await _surveyService.GetSurveyByIdAsync(id);
            if (survey == null)
                return NotFound(new { message = "Survey not found" });

            return Ok(survey);
        }

        [HttpPost]
        public async Task<ActionResult<SurveyResponseDto>> CreateSurvey([FromBody] CreateSurveyDto createSurveyDto)
        {
            try
            {
                if (createSurveyDto == null)
                    return BadRequest(new { message = "Survey data is required" });

                Console.WriteLine($"[SurveyController] Received survey: Title={createSurveyDto.Title}, QuestionsCount={createSurveyDto.Questions?.Count ?? 0}");
                
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)).ToList();
                    Console.WriteLine($"[SurveyController] ModelState Invalid: {string.Join(", ", errors)}");
                    return BadRequest(new { message = "Invalid survey data", errors = errors });
                }

                var survey = await _surveyService.CreateSurveyAsync(createSurveyDto);
                Console.WriteLine($"[SurveyController] Survey created successfully: ID={survey.SurveyId}");
                return CreatedAtAction(nameof(GetSurvey), new { id = survey.SurveyId }, survey);
            }
            catch (ArgumentException ex)
            {
                Console.WriteLine($"[SurveyController] ArgumentException: {ex.Message}");
                return BadRequest(new { message = "Invalid data", error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                Console.WriteLine($"[SurveyController] InvalidOperationException: {ex.Message}");
                return BadRequest(new { message = "Operation failed", error = ex.Message });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SurveyController] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                return StatusCode(500, new { message = "Failed to create survey", error = ex.Message, type = ex.GetType().Name });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<SurveyResponseDto>> UpdateSurvey(int id, [FromBody] CreateSurveyDto updateDto)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequest(new { message = "Invalid survey data", errors = ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)) });

                var survey = await _surveyService.UpdateSurveyAsync(id, updateDto);
                return Ok(survey);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = "Update failed", error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Failed to update survey", error = ex.Message });
            }
        }

        [HttpPost("{id}/publish")]
        public async Task<ActionResult> PublishSurvey(int id, [FromBody] PublishSurveyDto publishDto)
        {
            try
            {
                var result = await _surveyService.PublishSurveyAsync(id, publishDto);
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = "Publish failed", error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Failed to publish survey", error = ex.Message });
            }
        }

        [HttpPost("{id}/complete")]
        public async Task<ActionResult> CompleteSurvey(int id)
        {
            try
            {
                var result = await _surveyService.CompleteSurveyAsync(id);
                return Ok(new { message = "Survey completed successfully", success = result });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = "Complete failed", error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Failed to complete survey", error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> DeleteSurvey(int id)
        {
            try
            {
                var result = await _surveyService.DeleteSurveyAsync(id);
                return Ok(new { message = "Survey deleted successfully", success = result });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = "Delete failed", error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Failed to delete survey", error = ex.Message });
            }
        }

        /// <summary>
        /// Generate word cloud from survey text responses
        /// </summary>
        [HttpGet("{surveyId}/wordcloud/{sessionId}")]
        public async Task<ActionResult<WordCloudResponseDto>> GetWordCloud(int surveyId, int sessionId)
        {
            try
            {
                var wordCloud = await _wordCloudService.GenerateWordCloudAsync(surveyId, sessionId);
                
                if (wordCloud.TotalResponses == 0)
                {
                    return Ok(new WordCloudResponseDto
                    {
                        SurveyId = surveyId,
                        SessionId = sessionId,
                        TotalResponses = 0,
                        UniqueWords = 0,
                        Words = new List<WordCloudItemDto>(),
                        GeneratedAt = DateTime.UtcNow
                    });
                }

                return Ok(wordCloud);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Failed to generate word cloud", error = ex.Message });
            }
        }

        /// <summary>
        /// Get all text responses for a survey session
        /// </summary>
        [HttpGet("{surveyId}/text-responses/{sessionId}")]
        public async Task<ActionResult<List<SurveyTextResponseDto>>> GetTextResponses(int surveyId, int sessionId)
        {
            try
            {
                var responses = await _wordCloudService.GetTextResponsesAsync(surveyId, sessionId);
                return Ok(responses);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Failed to get text responses", error = ex.Message });
            }
        }
    }
}
