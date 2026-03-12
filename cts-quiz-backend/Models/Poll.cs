using System;
using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class Poll
{
    public int PollId { get; set; }

    public string HostId { get; set; } = null!;

    public int? SessionId { get; set; }

    public string PollTitle { get; set; } = null!;

    public string PollQuestion { get; set; } = null!;

    public bool PollAnonymous { get; set; }

    public string PollStatus { get; set; } = "draft";

    public string SelectionType { get; set; } = "single";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual QuizSession? Session { get; set; }

    public virtual ICollection<PollOption> PollOptions { get; set; } = new List<PollOption>();

    public virtual ICollection<PollResponse> PollResponses { get; set; } = new List<PollResponse>();
}
