using System;
using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class Response
{
    public int ResponseId { get; set; }

    public int? ParticipantId { get; set; }

    public int? QuestionId { get; set; }

    public int? OptionId { get; set; }

    public string? AnswerText { get; set; }

    public bool? IsCorrect { get; set; }

    public decimal? TimeTaken { get; set; }

    public DateTime? SubmittedAt { get; set; }

    public virtual Option? Option { get; set; }

    public virtual Participant? Participant { get; set; }

    public virtual Question? Question { get; set; }
}
