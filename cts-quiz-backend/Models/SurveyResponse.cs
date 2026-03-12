using System;

namespace cts_quiz_backend.Models;

public partial class SurveyResponse
{
    public int ResponseId { get; set; }

    public int SurveyQuestionId { get; set; }

    public int ParticipantId { get; set; }

    public int? QuizSessionId { get; set; }

    // Existing single option field
    public int? SelectedOptionId { get; set; }

    // NEW: For multi-select, store comma-separated option IDs
    public string? SelectedOptionIds { get; set; }

    // NEW: For ranking, store the rank order (e.g., 1, 2, 3)
    public int? OptionRank { get; set; }

    public string? ResponseText { get; set; }

    public decimal? ResponseNumber { get; set; }

    public DateTime SubmittedAt { get; set; }

    public virtual SurveyQuestion SurveyQuestion { get; set; } = null!;

    public virtual Participant Participant { get; set; } = null!;

    public virtual QuizSession QuizSession { get; set; } = null!;

    public virtual SurveyQuestionOption? SelectedOption { get; set; }
}
