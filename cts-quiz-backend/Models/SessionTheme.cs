using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace cts_quiz_backend.Models
{
    /// <summary>
    /// Links themes to quiz sessions for dynamic theme application
    /// </summary>
    [Table("SessionThemes")]
    public class SessionTheme
    {
        [Key]
        public int SessionThemeId { get; set; }

        [Required]
        [StringLength(10)]
        public string SessionCode { get; set; } = string.Empty;

        [Required]
        public int ThemeId { get; set; }

        [Required]
        [StringLength(20)]
        public string AppliedBy { get; set; } = string.Empty;

        public DateTime AppliedAt { get; set; } = DateTime.UtcNow;

        // Navigation properties
        [ForeignKey("ThemeId")]
        public virtual Theme Theme { get; set; } = null!;
    }
}