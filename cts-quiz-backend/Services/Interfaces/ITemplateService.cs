using cts_quiz_backend.Models;
using cts_quiz_backend.Dtos;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface ITemplateService
    {
        Task<Template?> GetByIdAsync(int id);
        Task<IEnumerable<Template>> GetAllAsync();
        Task<Template> CreateAsync(Template template);
        Task UpdateAsync(Template template);
        Task DeleteAsync(int id);
        
        /// <summary>
        /// Get template with fully rendered questions by parsing template_config JSON
        /// and fetching referenced questions from the database
        /// </summary>
        Task<TemplateWithQuestionsDto?> GetTemplateWithQuestionsAsync(int templateId);
        
        /// <summary>
        /// Save template with question references in template_config JSON
        /// </summary>
        Task<Template> SaveTemplateWithQuestionRefsAsync(int? templateId, TemplateCreateDto dto);
    }
}