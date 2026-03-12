namespace cts_quiz_backend.DTOs
{
    public class ThemeDto
    {
        public int ThemeId { get; set; }
        public string ThemeName { get; set; } = string.Empty;
        public string PrimaryColor { get; set; } = string.Empty;
        public string SecondaryColor { get; set; } = string.Empty;
        public string AccentColor { get; set; } = string.Empty;
        public string BackgroundColor { get; set; } = string.Empty;
        public string TextColor { get; set; } = string.Empty;
        public string FontFamily { get; set; } = string.Empty;
        public string? Category { get; set; }
        public string? Animation { get; set; }
        public string? ImageUrl { get; set; }
        public bool IsCustom { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ThemeCreateDto
    {
        public string ThemeName { get; set; } = string.Empty;
        public string PrimaryColor { get; set; } = string.Empty;
        public string SecondaryColor { get; set; } = string.Empty;
        public string AccentColor { get; set; } = string.Empty;
        public string BackgroundColor { get; set; } = string.Empty;
        public string TextColor { get; set; } = string.Empty;
        public string FontFamily { get; set; } = string.Empty;
    }

    public class ApplyThemeDto
    {
        public string HostId { get; set; } = string.Empty;
    }
}
