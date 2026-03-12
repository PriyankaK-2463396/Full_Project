namespace cts_quiz_backend.DTOs.Participant
{
    public class JoinSessionDto
    {
        public string? SessionCode { get; set; }
        public string? Nickname { get; set; }
        public string? EmployeeId { get; set; }
    }

    public class ParticipantResponseDto
    {
        public int ParticipantId { get; set; }
        public int SessionId { get; set; }
        public string? Nickname { get; set; }
        public string? EmployeeId { get; set; }
        public DateTime? JoinedAt { get; set; }
        public int? TotalScore { get; set; }
    }

    public class SubmitAnswerDto
    {
        public int SessionId { get; set; }
        public int QuestionId { get; set; }
        public int SelectedOptionId { get; set; }
    }

    public class SubmitAnswerRequestDto
    {
        public int ParticipantId { get; set; }
        public int QuestionId { get; set; }
        public int SelectedOptionId { get; set; }
        public int? TimeSpentSeconds { get; set; }
        public string? TextResponse { get; set; }  // For survey text/feedback responses
    }

    public class SubmitAnswerResponseDto
    {
        public bool IsCorrect { get; set; }
        public int? CorrectOptionId { get; set; }
        public string? Message { get; set; }
        public string? Explanation { get; set; }
    }
}