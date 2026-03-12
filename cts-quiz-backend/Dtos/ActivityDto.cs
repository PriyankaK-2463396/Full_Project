namespace cts_quiz_backend.Dtos
{
    public class ActivityDto
    {
        public int Id { get; set; }
        public string ActivityType { get; set; } = string.Empty; // Created, Updated, Published, Deleted
        public string EntityType { get; set; } = string.Empty;   // Quiz, Question, Template
        public string EntityName { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public string Description { get; set; } = string.Empty;
        public Dictionary<string, object>? Metadata { get; set; }
    }

    public class RecentActivityResponseDto
    {
        public List<ActivityDto> Activities { get; set; } = new List<ActivityDto>();
        public int TotalCount { get; set; }
        public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
    }
}