using System;
using System.Collections.Generic;
using cts_quiz_backend.DTOs.Option;

namespace cts_quiz_backend.DTOs.Question
{
    public class QuestionResponseDto
    {
        public int QuestionId { get; set; }
        public int? QuizId { get; set; }
        public string? QuestionText { get; set; }
        public string? QuestionType { get; set; }
        public string? Category { get; set; }
        public string? DifficultyLevel { get; set; }
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? Status { get; set; }
        public string? Tags { get; set; }
        public int? TimerSeconds { get; set; }
        public List<OptionResponseDto>? Options { get; set; }
    }
}