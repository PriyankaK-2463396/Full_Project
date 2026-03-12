using System.Collections.Generic;

namespace cts_quiz_backend.Dtos.Poll
{
    public class PollResponseDto
    {
        public int PollId { get; set; }
        public int? SessionId { get; set; }
        public string? SessionCode { get; set; }
        public string PollTitle { get; set; } = null!;
        public string PollQuestion { get; set; } = null!;
        public bool PollAnonymous { get; set; }
        public string PollStatus { get; set; } = null!;
        public string SelectionType { get; set; } = null!;
        public List<PollOptionResponseDto> Options { get; set; } = new();
    }

    public class PollOptionResponseDto
    {
        public int OptionId { get; set; }
        public string OptionLabel { get; set; } = null!;
        public int? OptionOrder { get; set; }
    }
}
