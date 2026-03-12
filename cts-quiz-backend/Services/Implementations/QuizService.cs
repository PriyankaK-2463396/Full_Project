using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using cts_quiz_backend.Models;
using cts_quiz_backend.DTOs.Quiz;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using cts_quiz_backend.Data;
namespace cts_quiz_backend.Services.Implementations
{
    public class QuizService : IQuizService
    {
        private readonly QuizDbContext _context;
        private readonly ILogger<QuizService> _logger;

        public QuizService(QuizDbContext context, ILogger<QuizService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<IEnumerable<QuizResponseDto>> GetAllQuizzesAsync()
        {
            var quizzes = await _context.Quizes
                .Include(q => q.Questions)
                .OrderByDescending(q => q.CreatedAt)
                .ToListAsync();

            return quizzes.Select(MapToResponseDto);
        }

        public async Task<QuizResponseDto?> GetQuizByIdAsync(int id)
        {
            var quiz = await _context.Quizes
                .Include(q => q.Questions)
                .FirstOrDefaultAsync(q => q.QuizId == id);

            return quiz == null ? null : MapToResponseDto(quiz);
        }

        public async Task<object?> GetQuizForEditAsync(int id)
        {
            _logger.LogInformation($"GetQuizForEdit called for Quiz ID: {id}");
            
            // Use AsNoTracking to ensure fresh data from database
            var quiz = await _context.Quizes
                .AsNoTracking()
                .Include(q => q.Questions)
                    .ThenInclude(q => q.Options)
                .FirstOrDefaultAsync(q => q.QuizId == id);

            if (quiz == null)
            {
                _logger.LogWarning($"Quiz with ID {id} not found");
                return null;
            }

            var quizCategory = ExtractCategoryFromQuizNumber(quiz.QuizNumber);
            
            _logger.LogInformation($"Quiz loaded: {quiz.QuizName}, Questions: {quiz.Questions.Count}");

            return new
            {
                quizId = quiz.QuizId.ToString(),
                quizNumber = quiz.QuizNumber,
                title = quiz.QuizName,
                description = "",
                category = quizCategory,
                difficulty = "Medium",
                timeLimit = 0,
                questions = quiz.Questions.Select(q => new
                {
                    questionId = q.QuestionId.ToString(),
                    questionText = q.QuestionText,
                    type = q.QuestionType,
                    difficulty = q.DifficultyLevel ?? "Medium",
                    category = q.Category ?? quizCategory,
                    timeLimit = 0,
                    options = (q.Options?.Select(o => new
                    {
                        optionId = o.OptionId.ToString(),
                        optionText = o.OptionText,
                        isCorrect = o.IsCorrect
                    }) ?? Enumerable.Empty<dynamic>()).ToList()
                }).ToList()
            };
        }

        public async Task<IEnumerable<QuizResponseDto>> GetQuizzesByHostAsync(string hostName)
        {
            var quizzes = await _context.Quizes
                .AsNoTracking() // Force fresh data from database
                .Where(q => q.CreatedBy == hostName)
                .Include(q => q.Questions)
                .OrderByDescending(q => q.CreatedAt)
                .ToListAsync();

            _logger.LogInformation($"Fetched {quizzes.Count} quizzes for host {hostName}");
            foreach (var quiz in quizzes)
            {
                _logger.LogInformation($"Quiz {quiz.QuizId} ({quiz.QuizNumber}) - Status: {quiz.Status}");
            }

            return quizzes.Select(MapToResponseDto);
        }

        public async Task<QuizResponseDto> CreateQuizAsync(CreateQuizDto createQuizDto)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var quizNumber = string.IsNullOrWhiteSpace(createQuizDto.QuizNumber)
                    ? await GenerateQuizNumberAsync(createQuizDto.Category ?? "GENERAL")
                    : createQuizDto.QuizNumber;

                var quiz = new Quize
                {
                    QuizName = createQuizDto.QuizName,
                    QuizNumber = quizNumber,
                    TemplateId = createQuizDto.TemplateId,
                    CreatedBy = createQuizDto.CreatedBy,
                    CreatedAt = DateTime.UtcNow,
                    Status = createQuizDto.Status ?? "Draft"
                };

                // Save quiz first to get the QuizId
                _context.Quizes.Add(quiz);
                await _context.SaveChangesAsync();

                // Add questions if provided
                if (createQuizDto.Questions != null && createQuizDto.Questions.Any())
                {
                    foreach (var questionDto in createQuizDto.Questions)
                    {
                        var question = new Question
                        {
                            QuizId = quiz.QuizId, // ✅ Set the foreign key explicitly
                            QuestionText = questionDto.QuestionText,
                            QuestionType = questionDto.QuestionType,
                            Category = questionDto.Category ?? createQuizDto.Category ?? "GENERAL",
                            DifficultyLevel = questionDto.DifficultyLevel ?? "Medium",
                            Tags = questionDto.Tags,
                            TimerSeconds = questionDto.TimerSeconds ?? 30,
                            CreatedBy = createQuizDto.CreatedBy,
                            CreatedAt = DateTime.UtcNow,
                            Status = "Active"
                        };

                        _context.Questions.Add(question);
                        await _context.SaveChangesAsync(); // Save to get QuestionId

                        // Add options if provided
                        if (questionDto.Options != null && questionDto.Options.Any())
                        {
                            foreach (var optionDto in questionDto.Options)
                            {
                                var option = new Option
                                {
                                    QuestionId = question.QuestionId, // ✅ Set the foreign key explicitly
                                    OptionText = optionDto.OptionText,
                                    IsCorrect = optionDto.IsCorrect
                                };

                                _context.Options.Add(option);
                            }
                            await _context.SaveChangesAsync();
                        }
                    }
                }

                await transaction.CommitAsync();

                // Return the quiz with all related data
                var savedQuiz = await _context.Quizes
                    .Include(q => q.Questions)
                        .ThenInclude(q => q.Options)
                    .FirstOrDefaultAsync(q => q.QuizId == quiz.QuizId);

                return MapToResponseDto(savedQuiz ?? quiz);
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<QuizResponseDto?> UpdateQuizAsync(int id, UpdateQuizDto updateQuizDto)
        {
            var quiz = await _context.Quizes.FindAsync(id);
            if (quiz == null) return null;

            quiz.QuizName = updateQuizDto.QuizName ?? quiz.QuizName;
            quiz.QuizNumber = updateQuizDto.QuizNumber ?? quiz.QuizNumber;
            quiz.TemplateId = updateQuizDto.TemplateId ?? quiz.TemplateId;
            quiz.UpdatedBy = updateQuizDto.UpdatedBy;
            quiz.UpdatedAt = DateTime.UtcNow;
            quiz.Status = updateQuizDto.Status ?? quiz.Status;

            await _context.SaveChangesAsync();

            return MapToResponseDto(quiz);
        }

        public async Task<bool> DeleteQuizAsync(int id)
        {
            var quiz = await _context.Quizes.FindAsync(id);
            if (quiz == null) return false;

            _context.Quizes.Remove(quiz);
            await _context.SaveChangesAsync();

            return true;
        }

        public async Task<IEnumerable<QuizResponseDto>> GetQuizzesByStatusAsync(string status)
        {
            var quizzes = await _context.Quizes
                .Where(q => q.Status == status)
                .Include(q => q.Questions)
                .ToListAsync();

            return quizzes.Select(MapToResponseDto);
        }

        public async Task<IEnumerable<QuizResponseDto>> GetQuizzesByCategoryAsync(string category)
        {
            var quizzes = await _context.Quizes
                .Where(q => !string.IsNullOrEmpty(q.QuizNumber) && q.QuizNumber.Contains(category.ToUpper()))
                .Include(q => q.Questions)
                .ToListAsync();

            return quizzes.Select(MapToResponseDto);
        }

        private async Task<string> GenerateQuizNumberAsync(string categoryRaw)
        {
            var cat = (categoryRaw ?? "GENERAL").Trim().ToUpperInvariant();
            cat = Regex.Replace(cat, "[^A-Z0-9]", "_");

            var today = DateTime.UtcNow;
            var datePart = $"{today:dd_MM_yyyy}";

            var nextValParam = new SqlParameter
            {
                ParameterName = "@NextVal",
                SqlDbType = SqlDbType.Int,
                Direction = ParameterDirection.Output
            };

            try
            {
                await _context.Database.ExecuteSqlRawAsync(
                    "SELECT @NextVal = NEXT VALUE FOR dbo.QuizSerialSeq",
                    new[] { nextValParam }
                );

                var nextVal = (int)(nextValParam.Value ?? 0);
                var serial = $"A{nextVal:0000}";
                return $"Quiz_{cat}_{datePart}_{serial}";
            }
            catch (Exception)
            {
                // If sequence doesn't exist, try to create it and use timestamp as fallback
                try
                {
                    await _context.Database.ExecuteSqlRawAsync(
                        @"IF NOT EXISTS (SELECT * FROM sys.sequences WHERE name = 'QuizSerialSeq')
                          CREATE SEQUENCE [dbo].[QuizSerialSeq] AS int START WITH 1 INCREMENT BY 1");
                    
                    // Try again with the sequence
                    await _context.Database.ExecuteSqlRawAsync(
                        "SELECT @NextVal = NEXT VALUE FOR dbo.QuizSerialSeq",
                        new[] { nextValParam }
                    );

                    var nextVal = (int)(nextValParam.Value ?? 0);
                    var serial = $"A{nextVal:0000}";
                    return $"Quiz_{cat}_{datePart}_{serial}";
                }
                catch
                {
                    // Fallback: use timestamp-based serial
                    var timestamp = DateTime.UtcNow.ToString("HHmmss");
                    var serial = $"T{timestamp}";
                    return $"Quiz_{cat}_{datePart}_{serial}";
                }
            }
        }

        private string ExtractCategoryFromQuizNumber(string? quizNumber)
        {
            if (string.IsNullOrWhiteSpace(quizNumber))
                return "GENERAL";

            var parts = quizNumber.Split('_');
            return parts.Length > 1 ? parts[1] : "GENERAL";
        }

        private QuizResponseDto MapToResponseDto(Quize quiz)
        {
            return new QuizResponseDto
            {
                QuizId = quiz.QuizId,
                QuizName = quiz.QuizName,
                QuizNumber = quiz.QuizNumber,
                Category = ExtractCategoryFromQuizNumber(quiz.QuizNumber),
                QuestionCount = quiz.Questions?.Count ?? 0,
                TemplateId = quiz.TemplateId, // ✅ FIXED: Direct assignment
                CreatedBy = quiz.CreatedBy,
                UpdatedBy = quiz.UpdatedBy,
                CreatedAt = quiz.CreatedAt,
                UpdatedAt = quiz.UpdatedAt,
                Status = quiz.Status
            };
        }

        public async Task<bool> UpdateQuizStatusAsync(int quizId, string status)
        {
            // Use AsNoTracking to prevent tracking conflicts
            var quiz = await _context.Quizes
                .AsNoTracking()
                .FirstOrDefaultAsync(q => q.QuizId == quizId);
            
            if (quiz == null)
            {
                _logger.LogWarning($"Quiz {quizId} not found - cannot update status");
                return false;
            }

            var oldStatus = quiz.Status;
            
            // Update only the necessary fields
            quiz.Status = status;
            quiz.UpdatedAt = DateTime.Now;
            
            // Attach and mark as modified
            _context.Quizes.Attach(quiz);
            _context.Entry(quiz).Property(q => q.Status).IsModified = true;
            _context.Entry(quiz).Property(q => q.UpdatedAt).IsModified = true;
            
            var changes = await _context.SaveChangesAsync();
            
            _logger.LogInformation($"Updated Quiz {quizId} ({quiz.QuizNumber}) status from '{oldStatus}' to '{status}' at {DateTime.Now:yyyy-MM-dd HH:mm:ss} - {changes} changes saved");
            
            // Verify the update
            var verifyQuiz = await _context.Quizes.AsNoTracking().FirstOrDefaultAsync(q => q.QuizId == quizId);
            _logger.LogInformation($"Verification: Quiz {quizId} current status in DB: {verifyQuiz?.Status}");
            
            return true;
        }
    }
}