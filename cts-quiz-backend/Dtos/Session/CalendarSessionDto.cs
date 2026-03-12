namespace cts_quiz_backend.DTOs.Session
{
    public class CalendarSessionDto
    {
        public int SessionId { get; set; }
        public int QuizId { get; set; }
        public string QuizName { get; set; } = string.Empty;
        public string HostId { get; set; } = string.Empty;
        public string SessionCode { get; set; } = string.Empty;
        public DateTime? StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public string QuizStatus { get; set; } = string.Empty;
        public int? TemplateId { get; set; }
    }
}