using System.ComponentModel.DataAnnotations;

namespace Dynamictheme.DTOs
{
    public class ThemeCreateDto
    {
        [Required, MaxLength(50)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string PrimaryColor { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string SecondaryColor { get; set; } = string.Empty;

        [Required]
        public string BackgroundColor { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string TextColor { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string AccentColor { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Category { get; set; }

        [MaxLength(50)]
        public string? Animation { get; set; }

        [MaxLength(50)]
        public string? FontStyle { get; set; }

        // No MaxLength for ImageUrl - can store large Base64 strings
        public string? ImageUrl { get; set; }
    }
}


