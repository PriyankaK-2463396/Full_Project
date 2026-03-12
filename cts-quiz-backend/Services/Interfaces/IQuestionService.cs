using System.Collections.Generic;
using System.Threading.Tasks;
using cts_quiz_backend.DTOs.Question;
using cts_quiz_backend.Dtos.Question;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface IQuestionService
    {
        Task<IEnumerable<QuestionResponseDto>> GetAllQuestionsAsync();
        Task<QuestionResponseDto?> GetQuestionByIdAsync(int id);
        Task<IEnumerable<QuestionResponseDto>> GetQuestionsByQuizIdAsync(int quizId);
        Task<QuestionResponseDto> CreateQuestionAsync(CreateQuestionDto createQuestionDto);
        Task<QuestionResponseDto?> UpdateQuestionAsync(int id, UpdateQuestionDto updateQuestionDto);
        Task<bool> DeleteQuestionAsync(int id);

        // Category queries
        Task<IEnumerable<QuestionResponseDto>> GetQuestionsByCategoryAsync(string category, int limit = 15);
        
        // Random question methods for template generation
        Task<IEnumerable<QuestionResponseDto>> GetRandomQuestionsByCategoryAsync(RandomQuestionRequestDto request);
        Task<CategoryQuestionCountDto> GetQuestionCountByCategoryAsync(string category);
        Task<IEnumerable<string>> GetAvailableCategoriesAsync();
        Task<IEnumerable<string>> GetTagsByCategoryAsync(string category);
    }
}