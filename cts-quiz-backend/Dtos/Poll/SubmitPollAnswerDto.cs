namespace cts_quiz_backend.Dtos.Poll
{
    public class SubmitPollAnswerDto
    {
        public int PollId { get; set; }
        public int OptionId { get; set; }
        public int ParticipantId { get; set; }
        public int QuizSessionId { get; set; }
        
        // For multi-select polls (comma-separated IDs)
        public string? SelectedOptionIds { get; set; }
        
        public int InteractionValue { get; set; } = 1;
    }

    public class SubmitPollAnswerResponseDto
    {
        public int PollResponseId { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class PollSessionSummaryDto
    {
        public int SessionId { get; set; }
        public int PollId { get; set; }
        public string PollTitle { get; set; } = string.Empty;
        public int TotalParticipants { get; set; }
        public int TotalVotes { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class PollResultDto
    {
        public int OptionId { get; set; }
        public string OptionLabel { get; set; } = string.Empty;
        public int VoteCount { get; set; }
        public decimal Percentage { get; set; }
    }

    public class PollOverallResultDto
    {
        public int PollId { get; set; }
        public string PollQuestion { get; set; } = string.Empty;
        public int TotalVotes { get; set; }
        public int TotalParticipants { get; set; }
        public List<PollResultDto> Results { get; set; } = new();
    }
}
