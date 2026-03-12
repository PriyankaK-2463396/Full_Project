using System.Collections.Generic;

namespace cts_quiz_backend.Dtos.Poll
{
    public class CreatePollDto
    {
        public string? HostId { get; set; }
        public int? SessionId { get; set; }
        public string PollTitle { get; set; } = null!;
        public string PollQuestion { get; set; } = null!;
        public bool PollAnonymous { get; set; }
        public string? PollStatus { get; set; }
        public string? SelectionType { get; set; }
        public List<CreatePollOptionDto>? Options { get; set; }
    }

    public class CreatePollOptionDto
    {
        public string OptionLabel { get; set; } = null!;
        public int? OptionOrder { get; set; }
    }
}
