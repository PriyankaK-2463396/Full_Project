using System.Threading.Tasks;
using cts_quiz_backend.DTOs.Session;
using cts_quiz_backend.DTOs.Participant;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface ISessionService
    {
        Task<SessionResponseDto> StartSessionAsync(CreateSessionDto createSessionDto);
        Task<SessionResponseDto?> GetSessionByIdAsync(int sessionId);
        Task SubmitAnswerAsync(SubmitAnswerDto submitAnswerDto);
        Task<SessionResultDto?> CompleteSessionAsync(int sessionId);
        Task<QuizSessionResponseDto> CreateQuizSessionAsync(CreateQuizSessionDto createQuizSessionDto);
        Task<QuizSessionResponseDto?> GetQuizSessionByCodeAsync(string sessionCode);
        Task<QuizSessionResponseDto> UpdateQuizSessionStatusAsync(int sessionId, string status);
        Task<ValidateSessionDto> ValidateSessionCodeAsync(string sessionCode);
        Task<ParticipantResponseDto> JoinSessionAsync(JoinSessionDto joinDto);
        Task<SessionQuestionsDto> GetSessionQuestionsAsync(int sessionId);
        Task<SubmitAnswerResponseDto> SubmitParticipantAnswerAsync(SubmitAnswerRequestDto request);
        Task<IEnumerable<CalendarSessionDto>> GetCalendarSessionsAsync(string? hostId = null);
        Task<object?> GetSessionSummaryAsync(string sessionCode);
        Task<IEnumerable<object>> GetParticipantResultsAsync(string sessionCode);
        Task<IEnumerable<object>> GetQuestionAnalysisAsync(string sessionCode);
        Task<int> GetParticipantCountAsync(int sessionId);
        Task<QuizSessionResponseDto?> CompleteQuizSessionAsync(string sessionCode, DateTime endedAt);
    }
}