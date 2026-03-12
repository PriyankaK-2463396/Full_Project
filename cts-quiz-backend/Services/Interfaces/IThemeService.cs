using cts_quiz_backend.DTOs;
using cts_quiz_backend.Models;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface IThemeService
    {
        Task<IEnumerable<ThemeDto>> GetAllAsync(string hostId);
        Task<ThemeDto?> GetByIdAsync(int themeId);
        Task<ThemeDto> CreateCustomAsync(string hostId, ThemeCreateDto dto);
        Task ApplyThemeToSessionAsync(int themeId, string sessionCode, string hostId);
        Task<SessionThemeDto?> GetSessionThemeAsync(string sessionCode);
        
        // Host-level theme methods
        Task ApplyThemeToHostAsync(int themeId, string hostId);
        Task<ThemeDto?> GetHostThemeAsync(string hostId);
    }

    public class SessionThemeDto
    {
        public string SessionCode { get; set; } = string.Empty;
        public ThemeDto Theme { get; set; } = new ThemeDto();
        public string AppliedBy { get; set; } = string.Empty;
        public DateTime AppliedAt { get; set; }
    }
}
