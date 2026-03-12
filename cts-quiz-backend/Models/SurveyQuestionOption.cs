using System.Collections.Generic;

namespace cts_quiz_backend.Models;

public partial class SurveyQuestionOption
{
    public int OptionId { get; set; }

    public int SurveyQuestionId { get; set; }

    public string OptionText { get; set; } = null!;

    public int DisplayOrder { get; set; }

    public int? ScoreValue { get; set; }

    public virtual SurveyQuestion SurveyQuestion { get; set; } = null!;

    public virtual ICollection<SurveyResponse> SurveyResponses { get; set; } = new List<SurveyResponse>();
}
