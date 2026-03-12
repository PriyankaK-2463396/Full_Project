using System.Collections.Generic;
using System.Threading.Tasks;
using cts_quiz_backend.Dtos.Poll;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface IPollService
    {
        Task<IEnumerable<PollResponseDto>> GetAllPollsAsync();
        Task<PollResponseDto?> GetPollByIdAsync(int id);
        Task<PollResponseDto> CreatePollAsync(CreatePollDto createPollDto);
        Task<PollResponseDto> UpdatePollAsync(int pollId, CreatePollDto updateDto);
        Task<object> PublishPollAsync(int pollId, PublishPollDto publishDto);
        Task<bool> CompletePollAsync(int pollId);
        Task<bool> DeletePollAsync(int pollId);
        Task<SubmitPollAnswerResponseDto> SubmitAnswerAsync(SubmitPollAnswerDto submitDto);
        Task<PollSessionSummaryDto> GetSessionSummaryAsync(int sessionId);
        Task<PollOverallResultDto> GetPollResultsAsync(int pollId);
    }

    public class PublishPollDto
    {
        public int? SessionId { get; set; }
        public string? EmployeeId { get; set; }
        public DateTime? StartTime { get; set; }
        public DateTime? EndTime { get; set; }
    }
}
