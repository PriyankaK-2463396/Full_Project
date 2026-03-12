using System.ComponentModel.DataAnnotations;

namespace cts_quiz_backend.Dtos.Question
{
    public class RandomQuestionRequestDto
    {
        [Required]
        [StringLength(50)]
        public string Category { get; set; } = string.Empty;

        [Required]
        [Range(1, 100, ErrorMessage = "Question count must be between 1 and 100")]
        public int QuestionCount { get; set; }

        public string? Tags { get; set; }
        
        public string? Difficulty { get; set; } // Easy, Medium, Hard
    }

    public class CategoryQuestionCountDto
    {
        public string Category { get; set; } = string.Empty;
        public int AvailableQuestions { get; set; }
        public List<string> Tags { get; set; } = new();
    }
}