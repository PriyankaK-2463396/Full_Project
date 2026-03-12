using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace cts_quiz_backend.Models
{
    [Table("Feedbacks")]
    public class QuizFeedback
    {

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int FeedbackId { get; set; }

        [Required]
        public int QuizId { get; set; }

        [Required]
        public int ParticipantId { get; set; }

        [Required]
        [Range(1, 5)]
        public int Rating { get; set; }

        public string? Comments { get; set; }

        [MaxLength(10)]
        public string? EmojiReaction { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation property to establish relationship with Quiz
        public virtual Quize? Quiz { get; set; }
    }
}
