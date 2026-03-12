using System.Collections.Generic;

namespace cts_quiz_backend.Dtos
{
    public class TemplateCreateDto
    {
        public string? TemplateName { get; set; }
        public string? TemplateType { get; set; }
        public string? TemplateConfig { get; set; }
        public int CreatedBy { get; set; }
        public List<TemplateQuestionDto>? Questions { get; set; }
    }

    public class TemplateQuestionDto
    {
        public int? QuestionId { get; set; }
        public string? QuestionText { get; set; }
        public string? QuestionType { get; set; }
        public string? DifficultyLevel { get; set; }
        public string? Tags { get; set; }
        public int? TimerSeconds { get; set; }
        public bool IsRequired { get; set; } = true;
        public int Points { get; set; } = 1;
        public int Order { get; set; } = 1;
        public List<TemplateOptionDto>? Options { get; set; }
    }

    public class TemplateOptionDto
    {
        public int? OptionId { get; set; }
        public string? OptionText { get; set; }
        public bool IsCorrect { get; set; }
        public int Order { get; set; } = 1;
    }
}
