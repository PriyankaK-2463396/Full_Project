using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.Models;
using cts_quiz_backend.Dtos;
using cts_quiz_backend.Data;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Areas.Admin.Controllers
{
    [Area("Admin")]
    [ApiController]
    [Route("api/[area]/[controller]")]
    public class TemplateController : ControllerBase
    {
        private readonly ITemplateService _templates;
        private readonly IQuestionRepository _questions;

        public TemplateController(
            ITemplateService templates,
            IQuestionRepository questions)
        {
            _templates = templates;
            _questions = questions;
        }

        // ============= TEMPLATES CRUD =============

        // GET /api/Template
        [HttpGet]
        public async Task<IActionResult> GetAllTemplates()
        {
            var data = await _templates.GetAllAsync();
            return Ok(data);
        }

        // GET /api/Template/{id}
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetTemplateById(int id)
        {
            var template = await _templates.GetByIdAsync(id);
            if (template == null) return NotFound();
            return Ok(template);
        }

        // POST /api/Template
        [HttpPost]
        public async Task<IActionResult> CreateTemplate([FromBody] TemplateCreateDto dto)
        {
            if (dto == null) return BadRequest(new { message = "Invalid payload - dto is null." });

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return BadRequest(new { message = "Model validation failed", errors });
            }

            if (string.IsNullOrWhiteSpace(dto.TemplateName))
                return BadRequest(new { message = "Template name is required." });

            var template = new Template
            {
                TemplateName = dto.TemplateName?.Trim() ?? "",
                TemplateType = dto.TemplateType ?? "PDF",
                TemplateConfig = dto.TemplateConfig,
                CreatedBy = dto.CreatedBy
            };

            try
            {
                var created = await _templates.CreateAsync(template);

                // Save questions if provided
                if (dto.Questions != null && dto.Questions.Any())
                {
                    await _questions.SaveQuestionsForTemplate(created.TemplateId, dto.Questions);
                }

                return Ok(created);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    message = "Error creating template", 
                    error = ex.Message,
                    innerError = ex.InnerException?.Message 
                });
            }
        }

        // PUT /api/Template/{id}
        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateTemplate(int id, [FromBody] TemplateUpdateDto dto)
        {
            if (dto == null) return BadRequest("Invalid payload.");
            
            if (string.IsNullOrWhiteSpace(dto.TemplateName))
                return BadRequest(new { message = "Template name is required." });

            var existing = await _templates.GetByIdAsync(id);
            if (existing == null) return NotFound(new { message = "Template not found." });

            existing.TemplateName = dto.TemplateName?.Trim() ?? "";
            existing.TemplateType = dto.TemplateType ?? "PDF";
            existing.TemplateConfig = dto.TemplateConfig;
            existing.CreatedBy = dto.CreatedBy;

            try
            {
                await _templates.UpdateAsync(existing);

                // Update questions if provided (replace all)
                if (dto.Questions != null)
                {
                    // Delete existing questions for this template
                    await _questions.DeleteQuestionsForTemplate(id);
                    
                    // Save new questions
                    if (dto.Questions.Any())
                    {
                        await _questions.SaveQuestionsForTemplate(id, dto.Questions);
                    }
                }

                return Ok(existing);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    message = "Error updating template", 
                    error = ex.Message,
                    innerError = ex.InnerException?.Message 
                });
            }
        }

        // DELETE /api/Template/{id}
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteTemplate(int id)
        {
            try
            {
                var template = await _templates.GetByIdAsync(id);
                if (template == null) return NotFound(new { message = "Template not found." });

                await _templates.DeleteAsync(id);
                return NoContent();
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    message = "Error deleting template", 
                    error = ex.Message,
                    innerError = ex.InnerException?.Message 
                });
            }
        }

        // ============= TEMPLATE WITH RENDERED QUESTIONS =============

        /// <summary>
        /// GET /api/Admin/Template/{id}/rendered
        /// Get template with fully rendered questions by parsing template_config JSON
        /// and fetching referenced questions with options from the database
        /// </summary>
        [HttpGet("{id:int}/rendered")]
        public async Task<IActionResult> GetTemplateWithRenderedQuestions(int id)
        {
            try
            {
                var result = await _templates.GetTemplateWithQuestionsAsync(id);
                if (result == null) return NotFound(new { message = "Template not found." });
                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    message = "Error loading template with questions", 
                    error = ex.Message,
                    innerError = ex.InnerException?.Message 
                });
            }
        }

        /// <summary>
        /// POST /api/Admin/Template/with-questions
        /// Create template with question references stored in template_config JSON
        /// </summary>
        [HttpPost("with-questions")]
        public async Task<IActionResult> CreateTemplateWithQuestionRefs([FromBody] TemplateCreateDto dto)
        {
            if (dto == null) return BadRequest(new { message = "Invalid payload." });
            if (string.IsNullOrWhiteSpace(dto.TemplateName))
                return BadRequest(new { message = "Template name is required." });

            try
            {
                var template = await _templates.SaveTemplateWithQuestionRefsAsync(null, dto);
                return Ok(template);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    message = "Error creating template", 
                    error = ex.Message,
                    innerError = ex.InnerException?.Message 
                });
            }
        }

        /// <summary>
        /// PUT /api/Admin/Template/{id}/with-questions
        /// Update template with question references stored in template_config JSON
        /// </summary>
        [HttpPut("{id:int}/with-questions")]
        public async Task<IActionResult> UpdateTemplateWithQuestionRefs(int id, [FromBody] TemplateCreateDto dto)
        {
            if (dto == null) return BadRequest(new { message = "Invalid payload." });
            if (string.IsNullOrWhiteSpace(dto.TemplateName))
                return BadRequest(new { message = "Template name is required." });

            var existing = await _templates.GetByIdAsync(id);
            if (existing == null) return NotFound(new { message = "Template not found." });

            try
            {
                var template = await _templates.SaveTemplateWithQuestionRefsAsync(id, dto);
                return Ok(template);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    message = "Error updating template", 
                    error = ex.Message,
                    innerError = ex.InnerException?.Message 
                });
            }
        }

        // ============= QUESTIONS ENDPOINTS =============

        // GET /api/Template/{id}/questions?limit=10
        [HttpGet("{id:int}/questions")]
        public async Task<IActionResult> GetQuestionsByTemplate(int id, [FromQuery] int limit = 10)
        {
            if (limit <= 0) limit = 10;

            var template = await _templates.GetByIdAsync(id);
            if (template == null) return NotFound(new { message = "Template not found." });

            var questions = await _questions.GetQuestionsByTemplate(id, limit);

            return Ok(questions);
        }

        // GET /api/Template/{id}/questions/{qid}
        [HttpGet("{id:int}/questions/{qid:int}")]
        public async Task<IActionResult> GetQuestion(int id, int qid)
        {
            var question = await _questions.GetQuestionById(qid);
            if (question == null) return NotFound();

            // ✅ FIXED: Use QuizId instead of TemplateId
            if (question.QuizId != id)
                return BadRequest(new { message = "Question does not belong to this template." });

            return Ok(new { id = question.QuestionId, text = question.QuestionText, templateId = id });
        }

        // POST /api/Template/{id}/questions
        [HttpPost("{id:int}/questions")]
        public async Task<IActionResult> AddQuestionToTemplate(int id, [FromBody] AddQuestionDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Text))
                return BadRequest(new { message = "Question text is required." });

            var template = await _templates.GetByIdAsync(id);
            if (template == null) return NotFound(new { message = "Template not found." });

            var text = dto.Text.Trim();
            if (text.Length > 1000) text = text[..1000];

            var entity = await _questions.AddQuestion(id, text);

            return Ok(new { id = entity.QuestionId, text = entity.QuestionText, templateId = id });
        }

        // PUT /api/Template/{id}/questions/{qid}
        [HttpPut("{id:int}/questions/{qid:int}")]
        public async Task<IActionResult> UpdateQuestion(int id, int qid, [FromBody] AddQuestionDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Text))
                return BadRequest(new { message = "Question text is required." });

            var updated = await _questions.UpdateQuestionText(id, qid, dto.Text);
            if (updated == null)
            {
                // Unknown QID or mismatched template
                var q = await _questions.GetQuestionById(qid);
                if (q == null) return NotFound();
                
                // ✅ FIXED: Use QuizId instead of TemplateId
                if (q.QuizId != id) 
                    return BadRequest(new { message = "Question does not belong to this template." });
            }

            return Ok(new { id = updated!.QuestionId, text = updated.QuestionText, templateId = id });
        }

        // DELETE /api/Template/questions/{qid}
        [HttpDelete("questions/{qid:int}")]
        public async Task<IActionResult> DeleteQuestion(int qid)
        {
            var rows = await _questions.DeleteQuestion(qid);
            if (rows == 0) return NotFound();

            return NoContent();
        }
    }

    // Local DTOs
    public class AddQuestionDto
    {
        public string Text { get; set; } = string.Empty;
    }
}