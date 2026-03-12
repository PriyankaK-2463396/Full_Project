
namespace cts_quiz_backend.Dtos
{
    public class TemplatePatchDto
    {
        public string? TemplateName { get; set; }
        public string? TemplateType { get; set; }
        public string? TemplateConfig { get; set; }
        public int? CreatedBy { get; set; }
    }
}
