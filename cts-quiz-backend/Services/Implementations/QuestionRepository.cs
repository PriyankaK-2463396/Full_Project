using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Data;
using cts_quiz_backend.Models;
using cts_quiz_backend.Dtos;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Services.Implementations
{
    public class QuestionRepository : IQuestionRepository
    {
        private readonly QuizDbContext _context;

        public QuestionRepository(QuizDbContext context)
        {
            _context = context;
        }

        public async Task<bool> TemplateExists(int templateId)
        {
            return await _context.Templates.AsNoTracking().AnyAsync(t => t.TemplateId == templateId);
        }

        public async Task<List<Question>> GetQuestionsByTemplate(int templateId, int limit)
        {
            return await _context.Questions
                .Include(q => q.Options)
                .Where(q => q.QuizId == templateId)
                .OrderBy(q => q.QuestionId)
                .Take(limit)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<Question?> GetQuestionById(int qid)
        {
            return await _context.Questions.FindAsync(qid);
        }

        public async Task<Question> AddQuestion(int templateId, string text)
        {
            var entity = new Question
            {
                QuizId = templateId,
                QuestionText = text,
                CreatedAt = DateTime.UtcNow,
                Status = "Active"
            };

            _context.Questions.Add(entity);
            await _context.SaveChangesAsync();
            return entity;
        }

        public async Task<Question?> UpdateQuestionText(int templateId, int qid, string text)
        {
            var q = await _context.Questions.FindAsync(qid);
            if (q == null) return null;
            if (q.QuizId != templateId) return null;

            q.QuestionText = text.Trim();
            q.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return q;
        }

        public async Task<int> DeleteQuestion(int qid)
        {
            var q = await _context.Questions.FindAsync(qid);
            if (q == null) return 0;

            _context.Questions.Remove(q);
            return await _context.SaveChangesAsync();
        }

        public async Task DeleteQuestionsForTemplate(int templateId)
        {
            // Delete all options first (for all questions in this template)
            var questions = await _context.Questions
                .Include(q => q.Options)
                .Where(q => q.QuizId == templateId)
                .ToListAsync();

            foreach (var q in questions)
            {
                if (q.Options != null && q.Options.Any())
                {
                    _context.Options.RemoveRange(q.Options);
                }
            }

            // Then delete the questions
            _context.Questions.RemoveRange(questions);
            await _context.SaveChangesAsync();
        }

        public async Task SaveQuestionsForTemplate(int templateId, List<TemplateQuestionDto> questions)
        {
            if (questions == null || !questions.Any()) return;

            foreach (var qDto in questions)
            {
                var question = new Question
                {
                    QuizId = templateId,
                    QuestionText = qDto.QuestionText?.Trim() ?? "",
                    QuestionType = qDto.QuestionType ?? "MCQ",
                    DifficultyLevel = qDto.DifficultyLevel ?? "Medium",
                    Tags = qDto.Tags ?? "",
                    TimerSeconds = qDto.TimerSeconds ?? 30,
                    CreatedAt = DateTime.UtcNow,
                    Status = "Active"
                };

                _context.Questions.Add(question);
                await _context.SaveChangesAsync(); // Save to get QuestionId

                // Save options
                if (qDto.Options != null && qDto.Options.Any())
                {
                    foreach (var oDto in qDto.Options)
                    {
                        var option = new Option
                        {
                            QuestionId = question.QuestionId,
                            OptionText = oDto.OptionText?.Trim() ?? "",
                            IsCorrect = oDto.IsCorrect
                        };
                        _context.Options.Add(option);
                    }
                    await _context.SaveChangesAsync();
                }
            }
        }
    }
}