using cts_quiz_backend.Models;
using cts_quiz_backend.Dtos;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface IQuestionRepository
    {
        Task<bool> TemplateExists(int templateId);
        Task<List<Question>> GetQuestionsByTemplate(int templateId, int limit);
        Task<Question?> GetQuestionById(int qid);
        Task<Question> AddQuestion(int templateId, string text);
        Task<Question?> UpdateQuestionText(int templateId, int qid, string text);
        Task<int> DeleteQuestion(int qid);
        
        // New methods for template editor
        Task SaveQuestionsForTemplate(int templateId, List<TemplateQuestionDto> questions);
        Task DeleteQuestionsForTemplate(int templateId);
    }
}