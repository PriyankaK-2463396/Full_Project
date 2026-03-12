using System;
using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class Quize
{
    public int QuizId { get; set; }

    public long? TemplateId { get; set; }

    public string? QuizNumber { get; set; }

    public string? CreatedBy { get; set; }

    public string? UpdatedBy { get; set; }

    public DateTime? CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public string? Status { get; set; }

    public string? QuizName { get; set; }

    public virtual ICollection<Publish> Publishes { get; set; } = new List<Publish>();

    public virtual ICollection<Question> Questions { get; set; } = new List<Question>();
}
