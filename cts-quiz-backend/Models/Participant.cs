using System;
using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class Participant
{
    public int ParticipantId { get; set; }

    public int? SessionId { get; set; }

    public string? Nickname { get; set; }

    public string? EmployeeId { get; set; }

    public int? TotalScore { get; set; }

    public DateTime? JoinedAt { get; set; }

    public virtual ICollection<Response> Responses { get; set; } = new List<Response>();

    public virtual QuizSession? Session { get; set; }
}
