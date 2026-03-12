using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace cts_quiz_backend.Models
{
    [Table("Themes")]
    public class Theme
    {
        [Key]
        public int ThemeId { get; set; }

        [Required]
        [StringLength(100)]
        public string ThemeName { get; set; } = string.Empty;

        [Required]
        [StringLength(7)]
        public string PrimaryColor { get; set; } = string.Empty;

        [Required]
        [StringLength(7)]
        public string SecondaryColor { get; set; } = string.Empty;

        [Required]
        [StringLength(7)]
        public string AccentColor { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string BackgroundColor { get; set; } = string.Empty;

        [Required]
        [StringLength(7)]
        public string TextColor { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string FontFamily { get; set; } = string.Empty;

        [StringLength(50)]
        public string? Category { get; set; }

        [StringLength(50)]
        public string? Animation { get; set; } = "none";

        [StringLength(500)]
        public string? ImageUrl { get; set; }

        public bool IsCustom { get; set; }

        [StringLength(20)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation properties
        public virtual ICollection<SessionTheme> SessionThemes { get; set; } = new List<SessionTheme>();
    }
}
