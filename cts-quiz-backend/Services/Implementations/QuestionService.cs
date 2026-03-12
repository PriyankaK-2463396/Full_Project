using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using cts_quiz_backend.Models;
using cts_quiz_backend.DTOs.Question;
using cts_quiz_backend.DTOs.Option;
using cts_quiz_backend.Dtos.Question;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Data;
namespace cts_quiz_backend.Services.Implementations
{
    public class QuestionService : IQuestionService
    {
        private readonly QuizDbContext _context;

        public QuestionService(QuizDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<QuestionResponseDto>> GetAllQuestionsAsync()
        {
            var questions = await _context.Questions
                .Include(q => q.Options)
                .ToListAsync();

            return questions.Select(MapToResponseDto);
        }

        public async Task<QuestionResponseDto?> GetQuestionByIdAsync(int id)
        {
            var question = await _context.Questions
                .Include(q => q.Options)
                .FirstOrDefaultAsync(q => q.QuestionId == id);

            return question == null ? null : MapToResponseDto(question);
        }

        public async Task<IEnumerable<QuestionResponseDto>> GetQuestionsByQuizIdAsync(int quizId)
        {
            var questions = await _context.Questions
                .Include(q => q.Options)
                .Where(q => q.QuizId == quizId)
                .ToListAsync();

            return questions.Select(MapToResponseDto);
        }

        public async Task<QuestionResponseDto> CreateQuestionAsync(CreateQuestionDto createQuestionDto)
        {
            var question = new Question
            {
                QuizId = createQuestionDto.QuizId,
                QuestionText = createQuestionDto.QuestionText,
                QuestionType = createQuestionDto.QuestionType,
                Category = createQuestionDto.Category,
                DifficultyLevel = createQuestionDto.DifficultyLevel,
                CreatedBy = createQuestionDto.CreatedBy,
                CreatedAt = DateTime.UtcNow,
                Status = createQuestionDto.Status ?? "Active",
                Tags = createQuestionDto.Tags
            };

            _context.Questions.Add(question);
            await _context.SaveChangesAsync();

            if (createQuestionDto.Options != null && createQuestionDto.Options.Any())
            {
                foreach (var optionDto in createQuestionDto.Options)
                {
                    var option = new Option
                    {
                        QuestionId = question.QuestionId,
                        OptionText = optionDto.OptionText,
                        IsCorrect = optionDto.IsCorrect
                    };
                    _context.Options.Add(option);
                }
                await _context.SaveChangesAsync();
            }

            var createdQuestion = await _context.Questions
                .Include(q => q.Options)
                .FirstOrDefaultAsync(q => q.QuestionId == question.QuestionId);

            return MapToResponseDto(createdQuestion!); // We just created it, so it's not null
        }

        public async Task<QuestionResponseDto?> UpdateQuestionAsync(int id, UpdateQuestionDto updateQuestionDto)
        {
            // Load question with options
            var question = await _context.Questions
                .Include(q => q.Options)
                .FirstOrDefaultAsync(q => q.QuestionId == id);
            
            if (question == null)
            {
                return null;
            }

            // Update question properties
            question.QuizId = updateQuestionDto.QuizId ?? question.QuizId;
            question.QuestionText = updateQuestionDto.QuestionText ?? question.QuestionText;
            question.QuestionType = updateQuestionDto.QuestionType ?? question.QuestionType;
            question.Category = updateQuestionDto.Category ?? question.Category;
            question.DifficultyLevel = updateQuestionDto.DifficultyLevel ?? question.DifficultyLevel;
            question.UpdatedBy = updateQuestionDto.UpdatedBy;
            question.UpdatedAt = DateTime.UtcNow;
            question.Status = updateQuestionDto.Status ?? question.Status;
            question.Tags = updateQuestionDto.Tags ?? question.Tags;

            // Update options if provided
            if (updateQuestionDto.Options != null && updateQuestionDto.Options.Any())
            {
                // Get existing option IDs
                var existingOptionIds = question.Options.Select(o => o.OptionId).ToList();
                var incomingOptionIds = updateQuestionDto.Options
                    .Where(o => o.OptionId.HasValue)
                    .Select(o => o.OptionId!.Value)
                    .ToList();

                // Remove options that are no longer in the list
                var optionsToRemove = question.Options
                    .Where(o => !incomingOptionIds.Contains(o.OptionId))
                    .ToList();
                
                foreach (var optionToRemove in optionsToRemove)
                {
                    _context.Options.Remove(optionToRemove);
                }

                // Update existing options and add new ones
                foreach (var optionDto in updateQuestionDto.Options)
                {
                    if (optionDto.OptionId.HasValue)
                    {
                        // Update existing option
                        var existingOption = question.Options
                            .FirstOrDefault(o => o.OptionId == optionDto.OptionId.Value);
                        
                        if (existingOption != null)
                        {
                            existingOption.OptionText = optionDto.OptionText ?? existingOption.OptionText;
                            existingOption.IsCorrect = optionDto.IsCorrect ?? existingOption.IsCorrect;
                        }
                    }
                    else
                    {
                        // Add new option
                        var newOption = new Option
                        {
                            QuestionId = question.QuestionId,
                            OptionText = optionDto.OptionText ?? "",
                            IsCorrect = optionDto.IsCorrect ?? false
                        };
                        question.Options.Add(newOption);
                    }
                }
            }

            await _context.SaveChangesAsync();

            // Reload question with options from database
            var updatedQuestion = await _context.Questions
                .AsNoTracking() // Use AsNoTracking to force fresh read from DB
                .Include(q => q.Options)
                .FirstOrDefaultAsync(q => q.QuestionId == id);

            return MapToResponseDto(updatedQuestion!); // We just updated it, so it exists
        }

        public async Task<bool> DeleteQuestionAsync(int id)
        {
            var question = await _context.Questions.FindAsync(id);
            if (question == null) return false;

            _context.Questions.Remove(question);
            await _context.SaveChangesAsync();

            return true;
        }

        public async Task<IEnumerable<QuestionResponseDto>> GetQuestionsByCategoryAsync(string category, int limit = 15)
        {
            if (limit <= 0) limit = 1;

            var questions = await _context.Questions
                .Include(q => q.Options)
                .Where(q => q.Category == category && q.Status == "Active")
                .OrderByDescending(q => q.CreatedAt)
                .Take(limit)
                .ToListAsync();

            return questions.Select(MapToResponseDto);
        }

        // Random question methods for template generation
        public async Task<IEnumerable<QuestionResponseDto>> GetRandomQuestionsByCategoryAsync(RandomQuestionRequestDto request)
        {
            var query = _context.Questions
                .Include(q => q.Options)
                .Where(q => q.Category == request.Category && q.Status == "Active");

            // Apply tags filter if provided
            if (!string.IsNullOrEmpty(request.Tags))
            {
                var tags = request.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => t.Trim()).ToList();
                
                query = query.Where(q => tags.Any(tag => q.Tags != null && q.Tags.Contains(tag)));
            }

            // Apply difficulty filter if provided
            if (!string.IsNullOrEmpty(request.Difficulty))
            {
                query = query.Where(q => q.DifficultyLevel == request.Difficulty);
            }

            // Get random questions using OrderBy with GUID (SQL Server compatible)
            var questions = await query
                .OrderBy(q => Guid.NewGuid())
                .Take(request.QuestionCount)
                .ToListAsync();

            return questions.Select(MapToResponseDto);
        }

        public async Task<CategoryQuestionCountDto> GetQuestionCountByCategoryAsync(string category)
        {
            var questionCount = await _context.Questions
                .Where(q => q.Category == category && q.Status == "Active")
                .CountAsync();

            var tags = await GetTagsByCategoryAsync(category);

            return new CategoryQuestionCountDto
            {
                Category = category,
                AvailableQuestions = questionCount,
                Tags = tags.ToList()
            };
        }

        public async Task<IEnumerable<string>> GetAvailableCategoriesAsync()
        {
            return await _context.Questions
                .Where(q => q.Status == "Active" && q.Category != null)
                .Select(q => q.Category!)  // Non-null assertion since we filter for non-null above
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();
        }

        public async Task<IEnumerable<string>> GetTagsByCategoryAsync(string category)
        {
            var tagsString = await _context.Questions
                .Where(q => q.Category == category && q.Status == "Active" && q.Tags != null)
                .Select(q => q.Tags)
                .ToListAsync();

            // Parse comma-separated tags and return unique tags
            var allTags = tagsString
                .SelectMany(tags => tags!.Split(',', StringSplitOptions.RemoveEmptyEntries))
                .Select(tag => tag.Trim())
                .Distinct()
                .OrderBy(tag => tag)
                .ToList();

            return allTags;
        }

        private QuestionResponseDto MapToResponseDto(Question question)
        {
            return new QuestionResponseDto
            {
                QuestionId = question.QuestionId,
                QuizId = question.QuizId,
                QuestionText = question.QuestionText,
                QuestionType = question.QuestionType,
                Category = question.Category,
                DifficultyLevel = question.DifficultyLevel,
                CreatedBy = question.CreatedBy,
                UpdatedBy = question.UpdatedBy,
                CreatedAt = question.CreatedAt,
                UpdatedAt = question.UpdatedAt,
                Status = question.Status,
                Tags = question.Tags,
                Options = question.Options?.Select(o => new OptionResponseDto
                {
                    OptionId = o.OptionId,
                    QuestionId = o.QuestionId,
                    OptionText = o.OptionText,
                    IsCorrect = o.IsCorrect
                }).ToList()
            };
        }
    }
}