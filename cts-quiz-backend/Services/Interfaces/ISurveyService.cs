using System.Collections.Generic;
using System.Threading.Tasks;
using cts_quiz_backend.Dtos.Survey;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface ISurveyService
    {
        Task<IEnumerable<SurveyResponseDto>> GetAllSurveysAsync();
        Task<SurveyResponseDto?> GetSurveyByIdAsync(int id);
        Task<SurveyResponseDto> CreateSurveyAsync(CreateSurveyDto createSurveyDto);
        Task<SurveyResponseDto> UpdateSurveyAsync(int surveyId, CreateSurveyDto updateDto);
        Task<object> PublishSurveyAsync(int surveyId, PublishSurveyDto publishDto);
        Task<bool> CompleteSurveyAsync(int surveyId);
        Task<bool> DeleteSurveyAsync(int surveyId);
        Task<SubmitSurveyAnswerResponseDto> SubmitAnswerAsync(SubmitSurveyAnswerDto submitDto);
        Task<SurveySessionSummaryDto> GetSessionSummaryAsync(int sessionId);
        Task<IEnumerable<SurveyResultDto>> GetSurveyResultsAsync(int sessionId);
        Task<SurveyOverallResultDto> GetSurveyAggregatedResultsAsync(int sessionId);
    }

    public class PublishSurveyDto
    {
        public int? SessionId { get; set; }
        public string? EmployeeId { get; set; }
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
    }
}
