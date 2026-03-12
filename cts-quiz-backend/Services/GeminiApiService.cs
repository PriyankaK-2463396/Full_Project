using System.Text;
using System.Text.Json;

namespace cts_quiz_backend.Services
{
    public class GeminiApiOptions
    {
        public string ApiKey { get; set; } = string.Empty;
        public string BaseUrl { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public int TimeoutSeconds { get; set; } = 30;
    }

    public class GeminiRequest
    {
        public List<GeminiContent> Contents { get; set; } = new();
    }

    public class GeminiContent
    {
        public List<GeminiPart> Parts { get; set; } = new();
    }

    public class GeminiPart
    {
        public string Text { get; set; } = string.Empty;
    }

    public class GeminiResponse
    {
        public List<GeminiCandidate> Candidates { get; set; } = new();
    }

    public class GeminiCandidate
    {
        public GeminiContent Content { get; set; } = new();
    }

    public interface IGeminiApiService
    {
        Task<string> SendMessageAsync(string message);
        Task<string> GenerateQuizAsync(string topic, int questionCount = 10, string difficulty = "medium");
    }

    public class GeminiApiService : IGeminiApiService
    {
        private readonly HttpClient _httpClient;
        private readonly GeminiApiOptions _options;
        private readonly ILogger<GeminiApiService> _logger;

        public GeminiApiService(HttpClient httpClient, IConfiguration configuration, ILogger<GeminiApiService> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
            
            _options = new GeminiApiOptions();
            configuration.GetSection("GeminiApi").Bind(_options);
            
            _httpClient.Timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds);
        }

        public async Task<string> SendMessageAsync(string message)
        {
            try
            {
                _logger.LogInformation("Starting Gemini API call for message: {Message}", message.Substring(0, Math.Min(50, message.Length)));
                _logger.LogInformation("API Key configured: {HasKey}", !string.IsNullOrEmpty(_options.ApiKey));
                _logger.LogInformation("Base URL: {BaseUrl}", _options.BaseUrl);

                // Check for specific commands first
                var lowerMessage = message.ToLower().Trim();
                
                // Theme commands
                if (lowerMessage.Contains("dark mode"))
                {
                    return "🌙 **Dark Mode Activated!**\\n\\nI've switched your interface to dark mode. The darker theme is easier on the eyes and great for extended coding sessions.\\n\\n*Tip: You can also say 'light mode' to switch back.*";
                }
                
                if (lowerMessage.Contains("light mode"))
                {
                    return "☀️ **Light Mode Activated!**\\n\\nI've switched your interface to light mode. The brighter theme provides excellent visibility and contrast.\\n\\n*Tip: You can also say 'dark mode' for a darker theme.*";
                }
                
                // Help commands
                if (lowerMessage.Contains("help") || lowerMessage.Contains("what can you do"))
                {
                    return @"🚀 **Quiz Management System - AI Assistant**

**I can help you with:**

🎯 **Quiz Creation**
• Say ""create quiz about [topic]"" to generate questions
• Specify difficulty: easy, medium, or hard
• Set number of questions (1-25)

🎨 **Theme Control**
• ""dark mode"" - Switch to dark theme
• ""light mode"" - Switch to light theme

📊 **Platform Features**
• Quiz publishing and management
• Real-time quiz sessions
• Leaderboards and analytics
• Feedback collection

💡 **Quick Tips**
• Use specific topics for better quiz generation
• Try ""create quiz about JavaScript"" or ""generate Python quiz""
• Ask about any quiz platform features

*How can I assist you today?*";
                }

                // Quiz creation commands
                if (lowerMessage.Contains("create quiz") || lowerMessage.Contains("generate quiz"))
                {
                    return @"🎯 **Let's Create a Quiz!**

To generate a custom quiz, please provide:

📚 **Topic/Subject** (e.g., ""JavaScript"", ""History"", ""Science"")
🔢 **Number of Questions** (1-25, default: 10)
⚡ **Difficulty Level** (easy/medium/hard, default: medium)

**Example Commands:**
• ""Create a quiz about Python programming""
• ""Generate 15 medium difficulty questions on World History""
• ""Make an easy JavaScript quiz with 8 questions""

*What topic would you like to create a quiz about?*";
                }

                // Try the actual API call
                var systemPrompt = @"You are an AI assistant for a Quiz Management System. You help hosts create quizzes, manage questions, and provide system guidance. You can:

1. Create Quiz: Generate quizzes on any topic with questions, options, correct answers, and timers
2. Theme Control: Switch between light and dark themes
3. System Help: Guide users through the quiz platform features
4. Quiz Management: Help with quiz creation, editing, and publishing

Available Commands:
- ""create quiz about [topic]"" - Generate a complete quiz
- ""dark mode"" or ""light mode"" - Change theme
- ""help"" - Show available features
- General questions about quiz management

Please provide helpful, concise responses. If the user wants to create a quiz, ask for:
- Topic/Subject
- Number of questions (default: 10)
- Difficulty level (easy/medium/hard)
- Timer per question (default: 30 seconds)

Current user message: """ + message + @"""";

                var request = new GeminiRequest
                {
                    Contents = new List<GeminiContent>
                    {
                        new GeminiContent
                        {
                            Parts = new List<GeminiPart>
                            {
                                new GeminiPart { Text = systemPrompt }
                            }
                        }
                    }
                };

                var jsonRequest = JsonSerializer.Serialize(request, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                var content = new StringContent(jsonRequest, Encoding.UTF8, "application/json");
                var url = $"{_options.BaseUrl}/{_options.Model}:generateContent";

                // Create HTTP request with proper headers (like the working curl example)
                var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = content
                };
                httpRequest.Headers.Add("X-goog-api-key", _options.ApiKey);

                _logger.LogInformation("Sending request to Gemini API: {Url}", url);

                var response = await _httpClient.SendAsync(httpRequest);
                
                _logger.LogInformation("Received response with status: {StatusCode}", response.StatusCode);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    _logger.LogError("Gemini API error: {StatusCode} - {Content} - URL: {Url}", response.StatusCode, errorContent, url);
                    
                    // Always return intelligent fallback based on message content
                    _logger.LogInformation("Using fallback response for message: {Message}", lowerMessage);
                    return GenerateFallbackResponse(lowerMessage);
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                _logger.LogInformation("Received response from Gemini API successfully");

                var geminiResponse = JsonSerializer.Deserialize<GeminiResponse>(responseContent, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                if (geminiResponse?.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text == null)
                {
                    _logger.LogWarning("Invalid response format from Gemini API");
                    return "I received an unexpected response format. Please try rephrasing your question or ask me something else about the quiz platform.";
                }

                return geminiResponse.Candidates.First().Content.Parts.First().Text;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "HTTP request exception during Gemini API call");
                return GenerateFallbackResponse(message.ToLower().Trim());
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError(ex, "Request timeout during Gemini API call");
                return "The AI service is taking too long to respond. Please try a shorter message or try again in a moment.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during Gemini API call");
                return GenerateFallbackResponse(message.ToLower().Trim());
            }
        }

        private string GenerateFallbackResponse(string message)
        {
            // Provide intelligent fallback responses based on the message content
            if (message.Contains("quiz") && (message.Contains("create") || message.Contains("generate")))
            {
                return @"🎯 **Quiz Creation (Offline Mode)**

I can help you plan your quiz! Here's what you'll need:

📋 **Quiz Structure:**
• Choose your topic/subject
• Decide on 5-25 questions  
• Set difficulty level (easy/medium/hard)
• Plan 30-60 seconds per question

💡 **Popular Quiz Topics:**
• Programming (JavaScript, Python, Java)
• General Knowledge & Trivia
• History & Geography  
• Science & Technology
• Business & Marketing

**Next Steps:**
1. Use the manual quiz creation feature
2. Try again when AI service is restored
3. Browse existing quiz templates

*The AI service will be back online shortly for automatic quiz generation.*";
            }
            
            if (message.Contains("help"))
            {
                return @"🚀 **Quiz Management System Help**

**Available Features:**
🎯 **Create & Manage Quizzes** - Build custom quizzes with multiple question types
📊 **Live Quiz Sessions** - Host real-time quiz competitions  
🏆 **Leaderboards** - Track participant scores and rankings
💬 **Feedback System** - Collect participant feedback and analytics
🎨 **Themes** - Switch between light and dark modes

**Quick Commands:**
• ""dark mode"" / ""light mode"" - Change theme
• ""create quiz"" - Start quiz creation process
• ""help"" - Show this help message

**Platform Navigation:**
• Dashboard - Overview and quick actions
• Quiz Library - Browse and manage your quizzes  
• Sessions - Start and monitor live quizzes
• Analytics - View performance reports

*AI-powered features will be restored shortly.*";
            }
            
            return @"🤖 **AI Assistant (Limited Mode)**

I'm currently running in limited mode, but I can still help with:

🎨 **Theme Control**
• Say ""dark mode"" to enable dark theme  
• Say ""light mode"" to enable light theme

📚 **Platform Guidance**  
• Ask about quiz creation process
• Get help with platform features
• Learn about quiz management tools

💡 **Quick Actions**
• Browse existing quiz templates
• Use manual quiz creation tools
• Explore the dashboard features

*Full AI capabilities will return shortly. Try saying ""help"" for more options.*";
        }

        public async Task<string> GenerateQuizAsync(string topic, int questionCount = 10, string difficulty = "medium")
        {
            var prompt = $@"Create a complete quiz with the following specifications:
    
Topic: {topic}
Number of Questions: {questionCount}
Difficulty: {difficulty}
Timer per Question: 30 seconds

Please generate a JSON response with this exact structure:
{{
  ""title"": ""Quiz title"",
  ""description"": ""Quiz description"",
  ""category"": ""{topic}"",
  ""timer"": 30,
  ""questions"": [
    {{
      ""questionText"": ""Question text here?"",
      ""questionType"": ""multiple-choice"",
      ""options"": [""Option A"", ""Option B"", ""Option C"", ""Option D""],
      ""correctAnswer"": ""Correct option text"",
      ""explanation"": ""Brief explanation of the correct answer"",
      ""points"": 10
    }}
  ]
}}

Make sure each question is clear, accurate, and appropriate for the {difficulty} difficulty level. Include diverse question types and ensure all correct answers are properly marked.";

            return await SendMessageAsync(prompt);
        }
    }
}