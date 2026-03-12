using cts_quiz_backend.Data;
using cts_quiz_backend.DTOs;
using cts_quiz_backend.Models;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace cts_quiz_backend.Services.Implementations
{
    public class ThemeService : IThemeService
    {
        private readonly QuizDbContext _context;

        public ThemeService(QuizDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<ThemeDto>> GetAllAsync(string hostId)
        {
            var themes = await _context.Themes
                .OrderBy(t => t.IsCustom ? 1 : 0)
                .ThenBy(t => t.ThemeName)
                .ToListAsync();

            return themes.Select(MapToDto);
        }

        public async Task<ThemeDto?> GetByIdAsync(int themeId)
        {
            var theme = await _context.Themes.FindAsync(themeId);
            return theme == null ? null : MapToDto(theme);
        }

        public async Task<ThemeDto> CreateCustomAsync(string hostId, ThemeCreateDto dto)
        {
            var theme = new Theme
            {
                ThemeName = dto.ThemeName,
                PrimaryColor = dto.PrimaryColor,
                SecondaryColor = dto.SecondaryColor,
                AccentColor = dto.AccentColor,
                BackgroundColor = dto.BackgroundColor,
                TextColor = dto.TextColor,
                FontFamily = dto.FontFamily,
                IsCustom = true,
                CreatedBy = hostId,
                CreatedAt = DateTime.UtcNow
            };

            _context.Themes.Add(theme);
            await _context.SaveChangesAsync();

            return MapToDto(theme);
        }

        public async Task ApplyThemeToSessionAsync(int themeId, string sessionCode, string hostId)
        {
            // Remove existing theme for this session
            var existingSessionTheme = await _context.SessionThemes
                .FirstOrDefaultAsync(st => st.SessionCode == sessionCode);

            if (existingSessionTheme != null)
            {
                _context.SessionThemes.Remove(existingSessionTheme);
            }

            // Apply new theme
            var sessionTheme = new SessionTheme
            {
                SessionCode = sessionCode,
                ThemeId = themeId,
                AppliedBy = hostId,
                AppliedAt = DateTime.UtcNow
            };

            _context.SessionThemes.Add(sessionTheme);
            await _context.SaveChangesAsync();

            // Log for debugging
            Console.WriteLine($"[ThemeService] Theme {themeId} applied to session {sessionCode} by {hostId}");
        }

        public async Task<SessionThemeDto?> GetSessionThemeAsync(string sessionCode)
        {
            var sessionTheme = await _context.SessionThemes
                .Include(st => st.Theme)
                .FirstOrDefaultAsync(st => st.SessionCode == sessionCode);

            if (sessionTheme == null || sessionTheme.Theme == null)
                return null;

            return new SessionThemeDto
            {
                SessionCode = sessionTheme.SessionCode,
                Theme = MapToDto(sessionTheme.Theme),
                AppliedBy = sessionTheme.AppliedBy,
                AppliedAt = sessionTheme.AppliedAt
            };
        }

        // ===== HOST-LEVEL THEME METHODS =====

        public async Task ApplyThemeToHostAsync(int themeId, string hostId)
        {
            // Remove existing theme for this host
            var existingHostTheme = await _context.HostThemes
                .FirstOrDefaultAsync(ht => ht.HostId == hostId);

            if (existingHostTheme != null)
            {
                existingHostTheme.ThemeId = themeId;
                existingHostTheme.LastModifiedAt = DateTime.UtcNow;
                _context.HostThemes.Update(existingHostTheme);
            }
            else
            {
                // Create new host theme
                var hostTheme = new HostTheme
                {
                    HostId = hostId,
                    ThemeId = themeId,
                    AppliedAt = DateTime.UtcNow,
                    LastModifiedAt = DateTime.UtcNow
                };
                _context.HostThemes.Add(hostTheme);
            }

            await _context.SaveChangesAsync();
            Console.WriteLine($"[ThemeService] Theme {themeId} applied to host {hostId}");
        }

        public async Task<ThemeDto?> GetHostThemeAsync(string hostId)
        {
            var hostTheme = await _context.HostThemes
                .Include(ht => ht.Theme)
                .FirstOrDefaultAsync(ht => ht.HostId == hostId);

            if (hostTheme == null || hostTheme.Theme == null)
                return null;

            return MapToDto(hostTheme.Theme);
        }

        private static ThemeDto MapToDto(Theme theme)
        {
            return new ThemeDto
            {
                ThemeId = theme.ThemeId,
                ThemeName = theme.ThemeName,
                PrimaryColor = theme.PrimaryColor,
                SecondaryColor = theme.SecondaryColor,
                AccentColor = theme.AccentColor,
                BackgroundColor = theme.BackgroundColor,
                TextColor = theme.TextColor,
                FontFamily = theme.FontFamily,
                Category = theme.Category,
                Animation = theme.Animation,
                ImageUrl = theme.ImageUrl,
                IsCustom = theme.IsCustom,
                CreatedBy = theme.CreatedBy,
                CreatedAt = theme.CreatedAt
            };
        }
    }
}
