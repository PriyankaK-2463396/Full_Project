using cts_quiz_backend.Models;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface ITemplateRepository
    {
        Task<List<Template>> GetAllTemplates();
        Task<Template?> GetByTemplateId(int id);
        Task<Template> AddTemplate(Template template);

        // PUT: full update by id
        Task<Template?> UpdateTemplate(int id, Template updated);

        // PATCH: partial update by id
        Task<Template?> PatchTemplate(int id, string? templateName, string? templateType, string? templateConfig, int? createdBy);

        Task<int> DeleteTemplate(int id);

        // Helper for controller endpoints
        Task<bool> Exists(int id);
    }
}