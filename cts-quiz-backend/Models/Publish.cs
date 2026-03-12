using System;
using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class Publish
{
    public int PublishId { get; set; }

    public int? QuizId { get; set; }

    public int? QuestionId { get; set; }

    public int? SessionId { get; set; }

    public string? HostId { get; set; }
    
    public string? PublishedBy { get; set; }

    public DateTime? DateOfCorrection { get; set; }

    public DateTime? TimeStamp { get; set; }

    public string? Status { get; set; }

    public int? Timer { get; set; }

    public virtual Quize? Quiz { get; set; }

    public virtual QuizSession? Session { get; set; }
}
