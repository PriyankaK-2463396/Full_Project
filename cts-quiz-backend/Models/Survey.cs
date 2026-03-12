using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class Survey
{
    public int SurveyId { get; set; }

    public int? QuizSessionId { get; set; }

    public string Title { get; set; } = null!;

    public string? Description { get; set; }

    public bool IsAnonymous { get; set; }

    public string Status { get; set; } = null!;

    public virtual QuizSession? QuizSession { get; set; }

    public virtual ICollection<SurveyQuestion> SurveyQuestions { get; set; } = new List<SurveyQuestion>();
}
