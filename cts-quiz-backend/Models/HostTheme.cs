using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace cts_quiz_backend.Models
{
    [Table("HostThemes")]
    public class HostTheme
    {
        [Key]
        public int HostThemeId { get; set; }

        [Required]
        [StringLength(50)]
        public string HostId { get; set; } = string.Empty;

        [Required]
        public int ThemeId { get; set; }

        public DateTime AppliedAt { get; set; } = DateTime.UtcNow;

        public DateTime LastModifiedAt { get; set; } = DateTime.UtcNow;

        // Navigation property
        [ForeignKey("ThemeId")]
        public virtual Theme? Theme { get; set; }
    }
}
