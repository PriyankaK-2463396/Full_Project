using System;

namespace cts_quiz_backend.Models;

public partial class PollResponse
{
    public int PollResponseId { get; set; }

    public int PollId { get; set; }

    public int OptionId { get; set; }

    public int ParticipantId { get; set; }

    public int? QuizSessionId { get; set; }

    // For multi-select polls, store comma-separated option IDs
    public string? SelectedOptionIds { get; set; }

    public int InteractionValue { get; set; }

    public DateTime VotedAt { get; set; }

    public virtual Poll Poll { get; set; } = null!;

    public virtual PollOption Option { get; set; } = null!;

    public virtual Participant Participant { get; set; } = null!;

    public virtual QuizSession QuizSession { get; set; } = null!;
}
