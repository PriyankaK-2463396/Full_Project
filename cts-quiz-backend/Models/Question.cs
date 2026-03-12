using System;
using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class Question
{
    public int QuestionId { get; set; }

    public int? QuizId { get; set; }

    public string? QuestionText { get; set; }

    public string? QuestionType { get; set; }

    public string? Category { get; set; }

    public string? DifficultyLevel { get; set; }

    public string? CreatedBy { get; set; }

    public string? UpdatedBy { get; set; }

    public DateTime? CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public string? Status { get; set; }

    public string? Tags { get; set; }

    public int? TimerSeconds { get; set; }

    public virtual ICollection<Option> Options { get; set; } = new List<Option>();

    public virtual ICollection<Publish> Publishes { get; set; } = new List<Publish>();

    public virtual Quize? Quiz { get; set; }

    public virtual ICollection<Response> Responses { get; set; } = new List<Response>();

    public virtual ICollection<SessionQuestion> SessionQuestions { get; set; } = new List<SessionQuestion>();
}
