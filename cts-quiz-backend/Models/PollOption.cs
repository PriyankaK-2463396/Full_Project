using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class PollOption
{
    public int OptionId { get; set; }

    public int PollId { get; set; }

    public string OptionLabel { get; set; } = null!;

    public int? OptionOrder { get; set; }

    public virtual Poll Poll { get; set; } = null!;

    public virtual ICollection<PollResponse> PollResponses { get; set; } = new List<PollResponse>();
}
