using System.Collections.Generic;
using System.Threading.Tasks;
using cts_quiz_backend.DTOs.Quiz;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface IQuizService
    {
        Task<IEnumerable<QuizResponseDto>> GetAllQuizzesAsync();
        Task<QuizResponseDto?> GetQuizByIdAsync(int id);
        Task<object?> GetQuizForEditAsync(int id);
        Task<IEnumerable<QuizResponseDto>> GetQuizzesByHostAsync(string hostName);
        Task<QuizResponseDto> CreateQuizAsync(CreateQuizDto createQuizDto);
        Task<QuizResponseDto?> UpdateQuizAsync(int id, UpdateQuizDto updateQuizDto);
        Task<bool> DeleteQuizAsync(int id);
        Task<IEnumerable<QuizResponseDto>> GetQuizzesByStatusAsync(string status);
        Task<IEnumerable<QuizResponseDto>> GetQuizzesByCategoryAsync(string category);
        Task<bool> UpdateQuizStatusAsync(int quizId, string status);
    }
}