using cts_quiz_backend.Data;
using cts_quiz_backend.Models;
using cts_quiz_backend.Dtos;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace cts_quiz_backend.Services.Implementations
{
    public class TemplateService : ITemplateService
    {
        private readonly QuizDbContext _context;

        public TemplateService(QuizDbContext context)
        {
            _context = context;
        }

        public async Task<Template?> GetByIdAsync(int id)
        {
            // Use explicit projection to handle nullable columns safely
            return await _context.Templates
                .Where(t => t.TemplateId == id)
                .Select(t => new Template
                {
                    TemplateId = t.TemplateId,
                    TemplateName = t.TemplateName ?? "",
                    TemplateType = t.TemplateType ?? "CATEGORY",
                    TemplateConfig = t.TemplateConfig ?? "",
                    CreatedBy = t.CreatedBy,
                    CreatedAt = t.CreatedAt,
                    UpdatedAt = t.UpdatedAt,
                    Status = t.Status ?? "Draft"
                })
                .FirstOrDefaultAsync();
        }

        public async Task<IEnumerable<Template>> GetAllAsync()
        {
            // Explicitly select with null-safe mapping to avoid SqlNullValueException
            var templates = await _context.Templates
                .Select(t => new Template
                {
                    TemplateId = t.TemplateId,
                    TemplateName = t.TemplateName ?? "",
                    TemplateType = t.TemplateType ?? "CATEGORY",
                    TemplateConfig = t.TemplateConfig ?? "",
                    CreatedBy = t.CreatedBy,
                    CreatedAt = t.CreatedAt,
                    UpdatedAt = t.UpdatedAt,
                    Status = t.Status ?? "Draft"
                })
                .ToListAsync();
            return templates;
        }

        public async Task<Template> CreateAsync(Template template)
        {
            _context.Templates.Add(template);
            await _context.SaveChangesAsync();
            return template;
        }

        public async Task UpdateAsync(Template template)
        {
            _context.Templates.Update(template);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var template = await _context.Templates.FindAsync(id);
            if (template != null)
            {
                _context.Templates.Remove(template);
                await _context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// Get template with fully rendered questions by parsing template_config JSON
        /// </summary>
        public async Task<TemplateWithQuestionsDto?> GetTemplateWithQuestionsAsync(int templateId)
        {
            // Use safe query to avoid SqlNullValueException
            var template = await _context.Templates
                .Where(t => t.TemplateId == templateId)
                .Select(t => new Template
                {
                    TemplateId = t.TemplateId,
                    TemplateName = t.TemplateName ?? "",
                    TemplateType = t.TemplateType ?? "CATEGORY",
                    TemplateConfig = t.TemplateConfig ?? "",
                    CreatedBy = t.CreatedBy,
                    CreatedAt = t.CreatedAt,
                    UpdatedAt = t.UpdatedAt,
                    Status = t.Status ?? "Draft"
                })
                .FirstOrDefaultAsync();
                
            if (template == null) return null;

            var result = new TemplateWithQuestionsDto
            {
                TemplateId = template.TemplateId,
                TemplateName = template.TemplateName,
                TemplateType = template.TemplateType,
                CreatedBy = template.CreatedBy,
                Questions = new List<RenderedQuestionDto>()
            };

            // Parse template_config JSON
            if (!string.IsNullOrWhiteSpace(template.TemplateConfig))
            {
                try
                {
                    var config = JsonSerializer.Deserialize<TemplateConfigDto>(template.TemplateConfig, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    result.Config = config;

                    // If config has items (question references), fetch them
                    if (config?.Items != null && config.Items.Count > 0)
                    {
                        var questionIds = config.Items.Select(i => i.QuestionId).ToList();
                        
                        Console.WriteLine($"[Template {templateId}] Loading {questionIds.Count} questions: {string.Join(", ", questionIds)}");
                        
                        // Fetch questions with options from database
                        var questions = await _context.Questions
                            .Include(q => q.Options)
                            .Where(q => questionIds.Contains(q.QuestionId))
                            .ToListAsync();

                        Console.WriteLine($"[Template {templateId}] Found {questions.Count} questions in DB");

                        // Map to DTOs with order from config
                        foreach (var item in config.Items.OrderBy(i => i.Order))
                        {
                            var question = questions.FirstOrDefault(q => q.QuestionId == item.QuestionId);
                            if (question != null)
                            {
                                result.Questions.Add(new RenderedQuestionDto
                                {
                                    QuestionId = question.QuestionId,
                                    QuestionText = question.QuestionText,
                                    QuestionType = question.QuestionType,
                                    Category = question.Category,
                                    DifficultyLevel = question.DifficultyLevel,
                                    Tags = question.Tags,
                                    Order = item.Order,
                                    Points = item.Points,
                                    IsRequired = item.IsRequired,
                                    TimerSec = item.TimerSec ?? question.TimerSeconds,
                                    TimerSeconds = question.TimerSeconds,
                                    Section = item.Section,
                                    Options = question.Options?.Select((o, idx) => new RenderedOptionDto
                                    {
                                        OptionId = o.OptionId,
                                        OptionText = o.OptionText,
                                        IsCorrect = o.IsCorrect ?? false,
                                        Order = idx + 1
                                    }).ToList() ?? new List<RenderedOptionDto>()
                                });
                            }
                            else
                            {
                                Console.WriteLine($"[Template {templateId}] ⚠️ Question {item.QuestionId} referenced in config but not found in DB");
                            }
                        }
                    }
                    else
                    {
                        Console.WriteLine($"[Template {templateId}] ⚠️ Config has no question items");
                    }
                }
                catch (JsonException ex)
                {
                    Console.WriteLine($"[Template {templateId}] ❌ Error parsing template_config JSON: {ex.Message}");
                    Console.WriteLine($"[Template {templateId}] Config content: {template.TemplateConfig}");
                    // Return template without questions if JSON is invalid
                }
            }
            else
            {
                Console.WriteLine($"[Template {templateId}] ⚠️ Template has empty or null template_config");
            }

            return result;
        }

        /// <summary>
        /// Save template with question references in template_config JSON
        /// </summary>
        public async Task<Template> SaveTemplateWithQuestionRefsAsync(int? templateId, TemplateCreateDto dto)
        {
            Template template;
            
            if (templateId.HasValue && templateId.Value > 0)
            {
                // Update existing template - use safe query instead of FindAsync
                template = await _context.Templates
                    .Where(t => t.TemplateId == templateId.Value)
                    .Select(t => new Template
                    {
                        TemplateId = t.TemplateId,
                        TemplateName = t.TemplateName ?? "",
                        TemplateType = t.TemplateType ?? "CATEGORY",
                        TemplateConfig = t.TemplateConfig ?? "",
                        CreatedBy = t.CreatedBy,
                        CreatedAt = t.CreatedAt,
                        UpdatedAt = t.UpdatedAt,
                        Status = t.Status ?? "Draft"
                    })
                    .FirstOrDefaultAsync() 
                    ?? throw new InvalidOperationException("Template not found");
                
                template.TemplateName = dto.TemplateName?.Trim() ?? template.TemplateName;
                template.TemplateType = dto.TemplateType ?? template.TemplateType;
                template.CreatedBy = dto.CreatedBy;
            }
            else
            {
                // Create new template
                template = new Template
                {
                    TemplateName = dto.TemplateName?.Trim() ?? "Untitled Template",
                    TemplateType = dto.TemplateType ?? "CATEGORY",
                    CreatedBy = dto.CreatedBy
                };
                _context.Templates.Add(template);
            }

            // Build template_config JSON with question references
            var config = new TemplateConfigDto
            {
                Name = template.TemplateName,
                Version = 1,
                Items = new List<TemplateQuestionItemDto>()
            };

            // Parse existing config if available to preserve other fields
            if (!string.IsNullOrWhiteSpace(dto.TemplateConfig))
            {
                try
                {
                    var existingConfig = JsonSerializer.Deserialize<TemplateConfigDto>(dto.TemplateConfig, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    if (existingConfig != null)
                    {
                        config.Category = existingConfig.Category;
                        config.Tags = existingConfig.Tags;
                        config.Visibility = existingConfig.Visibility;
                        config.Shuffle = existingConfig.Shuffle;
                        config.DefaultTimerSec = existingConfig.DefaultTimerSec;
                        config.AutoGenerated = existingConfig.AutoGenerated;
                    }
                }
                catch { /* Ignore parse errors */ }
            }

            // Add question references from dto.Questions
            if (dto.Questions != null && dto.Questions.Count > 0)
            {
                int order = 1;
                foreach (var qDto in dto.Questions)
                {
                    if (qDto.QuestionId.HasValue && qDto.QuestionId.Value > 0)
                    {
                        // Reference existing question
                        config.Items.Add(new TemplateQuestionItemDto
                        {
                            QuestionId = qDto.QuestionId.Value,
                            Order = order++,
                            Points = qDto.Points,
                            IsRequired = qDto.IsRequired
                        });
                    }
                    else
                    {
                        // Create new question in database
                        var newQuestion = new Question
                        {
                            QuestionText = qDto.QuestionText?.Trim() ?? "",
                            QuestionType = qDto.QuestionType ?? "MCQ",
                            DifficultyLevel = qDto.DifficultyLevel ?? "Medium",
                            Tags = qDto.Tags ?? "",
                            TimerSeconds = qDto.TimerSeconds ?? 30,
                            Category = config.Category,
                            CreatedAt = DateTime.UtcNow,
                            Status = "Active"
                        };
                        _context.Questions.Add(newQuestion);
                        await _context.SaveChangesAsync(); // Get the ID

                        // Add options
                        if (qDto.Options != null)
                        {
                            foreach (var oDto in qDto.Options)
                            {
                                _context.Options.Add(new Option
                                {
                                    QuestionId = newQuestion.QuestionId,
                                    OptionText = oDto.OptionText?.Trim() ?? "",
                                    IsCorrect = oDto.IsCorrect
                                });
                            }
                            await _context.SaveChangesAsync();
                        }

                        // Add reference to the newly created question
                        config.Items.Add(new TemplateQuestionItemDto
                        {
                            QuestionId = newQuestion.QuestionId,
                            Order = order++,
                            Points = qDto.Points,
                            IsRequired = qDto.IsRequired,
                            TimerSec = qDto.TimerSeconds
                        });
                    }
                }
            }

            config.QuestionCount = config.Items.Count;

            // Serialize config to JSON
            template.TemplateConfig = JsonSerializer.Serialize(config, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = false
            });

            await _context.SaveChangesAsync();
            return template;
        }
    }
}