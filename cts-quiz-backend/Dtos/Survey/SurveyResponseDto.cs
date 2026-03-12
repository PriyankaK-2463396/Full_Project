using System.Collections.Generic;

namespace cts_quiz_backend.Dtos.Survey
{
    public class SurveyResponseDto
    {
        public int SurveyId { get; set; }
        public int? SessionId { get; set; }
        public string? SessionCode { get; set; }
        public string Title { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsAnonymous { get; set; }
        public string Status { get; set; } = null!;
        public List<SurveyQuestionResponseDto> Questions { get; set; } = new();
    }

    public class SurveyQuestionResponseDto
    {
        public int SurveyQuestionId { get; set; }
        public int? SessionId { get; set; }
        public string QuestionText { get; set; } = null!;
        public string QuestionType { get; set; } = null!;
        public int QuestionOrder { get; set; }
        public bool IsRequired { get; set; }
        public int? ScaleMin { get; set; }
        public int? ScaleMax { get; set; }
        public List<SurveyQuestionOptionResponseDto> Options { get; set; } = new();
    }

    public class SurveyQuestionOptionResponseDto
    {
        public int OptionId { get; set; }
        public string OptionText { get; set; } = null!;
        public int DisplayOrder { get; set; }
        public int? ScoreValue { get; set; }
    }
}
