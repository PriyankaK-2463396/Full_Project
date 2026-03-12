using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class SurveyQuestion
{
    public int SurveyQuestionId { get; set; }

    public int SurveyId { get; set; }

    public int? QuizSessionId { get; set; }

    public string QuestionText { get; set; } = null!;

    public string QuestionType { get; set; } = null!;

    public int QuestionOrder { get; set; }

    public bool IsRequired { get; set; }

    public int? ScaleMin { get; set; }

    public int? ScaleMax { get; set; }

    public virtual Survey Survey { get; set; } = null!;

    public virtual QuizSession? QuizSession { get; set; }

    public virtual ICollection<SurveyQuestionOption> SurveyQuestionOptions { get; set; } = new List<SurveyQuestionOption>();

    public virtual ICollection<SurveyResponse> SurveyResponses { get; set; } = new List<SurveyResponse>();
}
