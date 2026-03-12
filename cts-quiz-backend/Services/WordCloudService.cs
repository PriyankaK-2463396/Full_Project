using System.Text.RegularExpressions;
using cts_quiz_backend.Dtos;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Data;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Services
{
    public interface IWordCloudService
    {
        Task<WordCloudResponseDto> GenerateWordCloudAsync(int surveyId, int sessionId);
        Task<List<SurveyTextResponseDto>> GetTextResponsesAsync(int surveyId, int sessionId);
    }

    public class WordCloudService : IWordCloudService
    {
        private readonly QuizDbContext _context;
        private static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase)
        {
            // English stopwords
            "a", "an", "and", "are", "as", "at", "be", "by", "for", "from",
            "has", "he", "in", "is", "it", "its", "of", "on", "that", "the",
            "to", "was", "will", "with", "i", "me", "my", "we", "you", "your",
            "they", "them", "their", "this", "these", "those", "am", "can",
            "could", "would", "should", "may", "might", "must", "shall", "have",
            "had", "do", "does", "did", "been", "being", "or", "not", "no",
            "yes", "but", "if", "when", "where", "who", "what", "which", "how",
            "why", "all", "any", "both", "each", "few", "more", "most", "other",
            "some", "such", "than", "too", "very", "just", "so", "also", "only",
            "then", "now", "here", "there", "well", "like", "about", "into",
            "through", "after", "before", "between", "under", "over", "again",
            "further", "once", "during", "below", "above", "up", "down", "out",
            "off", "over", "under", "same", "own", "because", "until", "while"
        };

        public WordCloudService(QuizDbContext context)
        {
            _context = context;
        }

        public async Task<List<SurveyTextResponseDto>> GetTextResponsesAsync(int surveyId, int sessionId)
        {
            // Get all text responses for the survey session
            // Join through SurveyQuestion to get SurveyId
            var responses = await _context.SurveyResponses
                .Include(r => r.SurveyQuestion)
                .Where(r => r.SurveyQuestion.SurveyId == surveyId 
                    && r.QuizSessionId == sessionId 
                    && !string.IsNullOrWhiteSpace(r.ResponseText))
                .Select(r => new SurveyTextResponseDto
                {
                    ResponseId = r.ResponseId,
                    ParticipantId = r.ParticipantId,
                    QuestionId = r.SurveyQuestionId,
                    TextResponse = r.ResponseText ?? string.Empty,
                    SubmittedAt = r.SubmittedAt
                })
                .ToListAsync();

            return responses;
        }

        public async Task<WordCloudResponseDto> GenerateWordCloudAsync(int surveyId, int sessionId)
        {
            // Get text responses
            var responses = await GetTextResponsesAsync(surveyId, sessionId);

            // Process text and count words
            var wordFrequency = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var response in responses)
            {
                var words = ExtractWords(response.TextResponse);

                foreach (var word in words)
                {
                    // Filter out stopwords and short words
                    if (!Stopwords.Contains(word) && word.Length >= 3)
                    {
                        if (wordFrequency.ContainsKey(word))
                        {
                            wordFrequency[word]++;
                        }
                        else
                        {
                            wordFrequency[word] = 1;
                        }
                    }
                }
            }

            // Sort by frequency and take top words
            var sortedWords = wordFrequency
                .OrderByDescending(kvp => kvp.Value)
                .Take(100) // Limit to top 100 words
                .ToList();

            // Calculate normalized weights
            var maxFrequency = sortedWords.Any() ? sortedWords.Max(w => w.Value) : 1;
            var minFrequency = sortedWords.Any() ? sortedWords.Min(w => w.Value) : 1;
            var range = maxFrequency - minFrequency;

            var wordCloudItems = sortedWords.Select(kvp => new WordCloudItemDto
            {
                Word = kvp.Key,
                Frequency = kvp.Value,
                Weight = range > 0 ? (double)(kvp.Value - minFrequency) / range : 1.0
            }).ToList();

            return new WordCloudResponseDto
            {
                SurveyId = surveyId,
                SessionId = sessionId,
                TotalResponses = responses.Count,
                UniqueWords = wordCloudItems.Count,
                Words = wordCloudItems,
                GeneratedAt = DateTime.UtcNow
            };
        }

        private List<string> ExtractWords(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return new List<string>();

            // Remove special characters and split by whitespace
            var cleaned = Regex.Replace(text, @"[^\w\s]", " ");
            var words = cleaned.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);

            return words
                .Select(w => w.Trim().ToLower())
                .Where(w => !string.IsNullOrWhiteSpace(w))
                .ToList();
        }
    }
}
