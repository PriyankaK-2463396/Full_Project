using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace cts_quiz_backend.Dtos.Survey
{
    public class CreateSurveyDto
    {
        public int? SessionId { get; set; }
        
        [Required(ErrorMessage = "Title is required")]
        public string Title { get; set; } = null!;
        
        public string? Description { get; set; }
        public bool IsAnonymous { get; set; }
        public string? Status { get; set; }
        
        [Required(ErrorMessage = "Questions are required")]
        public List<CreateSurveyQuestionDto> Questions { get; set; } = new();
    }

    public class CreateSurveyQuestionDto
    {
        public int? SessionId { get; set; }
        
        [Required(ErrorMessage = "Question text is required")]
        public string QuestionText { get; set; } = null!;
        
        public string? QuestionType { get; set; }
        public int QuestionOrder { get; set; }
        public bool IsRequired { get; set; }
        public int? ScaleMin { get; set; }
        public int? ScaleMax { get; set; }
        public List<CreateSurveyQuestionOptionDto>? Options { get; set; }
    }

    public class CreateSurveyQuestionOptionDto
    {
        [Required(ErrorMessage = "Option text is required")]
        public string OptionText { get; set; } = null!;
        
        public int DisplayOrder { get; set; }
        public int? ScoreValue { get; set; }
    }
}
