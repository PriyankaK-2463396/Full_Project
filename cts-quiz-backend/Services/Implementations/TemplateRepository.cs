using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Models;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Services.Implementations
{
    public class TemplateRepository : ITemplateRepository
    {
        private readonly Data.QuizDbContext _context;

        public TemplateRepository(Data.QuizDbContext context)
        {
            _context = context;
        }

        public async Task<List<Template>> GetAllTemplates()
        {
            return await _context.Templates.AsNoTracking().ToListAsync();
        }

        public async Task<Template?> GetByTemplateId(int id)
        {
            return await _context.Templates
                                 .AsNoTracking()
                                 .FirstOrDefaultAsync(e => e.TemplateId == id);
        }

        public async Task<Template> AddTemplate(Template template)
        {
            _context.Templates.Add(template);
            await _context.SaveChangesAsync();
            return template;
        }

        // PUT (full update)
        public async Task<Template?> UpdateTemplate(int id, Template updated)
        {
            var existing = await _context.Templates.FindAsync(id);
            if (existing == null) return null;

            existing.TemplateName = updated.TemplateName;
            existing.TemplateType = updated.TemplateType;
            existing.TemplateConfig = updated.TemplateConfig;
            existing.CreatedBy = updated.CreatedBy;

            await _context.SaveChangesAsync();
            return existing;
        }

        // PATCH (partial update)
        public async Task<Template?> PatchTemplate(int id, string? templateName, string? templateType, string? templateConfig, int? createdBy)
        {
            var existing = await _context.Templates.FindAsync(id);
            if (existing == null) return null;

            if (!string.IsNullOrWhiteSpace(templateName)) existing.TemplateName = templateName;
            if (!string.IsNullOrWhiteSpace(templateType)) existing.TemplateType = templateType;
            if (!string.IsNullOrWhiteSpace(templateConfig)) existing.TemplateConfig = templateConfig;
            if (createdBy.HasValue) existing.CreatedBy = createdBy.Value;

            await _context.SaveChangesAsync();
            return existing;
        }

        public async Task<int> DeleteTemplate(int id)
        {
            var template = await _context.Templates.FindAsync(id);
            if (template == null) return 0;

            _context.Templates.Remove(template);
            return await _context.SaveChangesAsync();
        }

        public async Task<bool> Exists(int id)
        {
            return await _context.Templates.AsNoTracking().AnyAsync(t => t.TemplateId == id);
        }
    }
}