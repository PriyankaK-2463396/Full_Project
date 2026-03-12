using System;
using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class SessionQuestion
{
    public int SessionQuestionId { get; set; }

    public int? SessionId { get; set; }

    public int? QuestionId { get; set; }

    public DateTime? StartedAt { get; set; }

    public DateTime? EndedAt { get; set; }

    public string? Status { get; set; }

    public virtual Question? Question { get; set; }

    public virtual QuizSession? Session { get; set; }
}
