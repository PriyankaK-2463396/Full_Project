using System;
using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class Option
{
    public int OptionId { get; set; }

    public int? QuestionId { get; set; }

    public string? OptionText { get; set; }

    public bool? IsCorrect { get; set; }

    public virtual Question? Question { get; set; }

    public virtual ICollection<Response> Responses { get; set; } = new List<Response>();
}
