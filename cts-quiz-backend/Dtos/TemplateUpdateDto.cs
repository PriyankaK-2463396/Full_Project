using System.Collections.Generic;

namespace cts_quiz_backend.Dtos
{
    public class TemplateUpdateDto
    {
        public string? TemplateName { get; set; }
        public string? TemplateType { get; set; }
        public string? TemplateConfig { get; set; }
        public int CreatedBy { get; set; }
        public List<TemplateQuestionDto>? Questions { get; set; }
    }
}
