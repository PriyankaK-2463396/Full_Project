using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using cts_quiz_backend.Models;
using cts_quiz_backend.Dtos.Survey;
using cts_quiz_backend.Services.Interfaces;
using cts_quiz_backend.Data;
using Microsoft.EntityFrameworkCore;

namespace cts_quiz_backend.Services.Implementations
{
    public class SurveyService : ISurveyService
    {
        private readonly QuizDbContext _context;

        public SurveyService(QuizDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<SurveyResponseDto>> GetAllSurveysAsync()
        {
            var surveys = await _context.Surveys
                .Include(s => s.QuizSession)
                .Include(s => s.SurveyQuestions)
                    .ThenInclude(q => q.SurveyQuestionOptions)
                .OrderByDescending(s => s.SurveyId)
                .ToListAsync();

            return surveys.Select(MapToResponseDto);
        }

        public async Task<SurveyResponseDto?> GetSurveyByIdAsync(int id)
        {
            var survey = await _context.Surveys
                .Include(s => s.QuizSession)
                .Include(s => s.SurveyQuestions)
                    .ThenInclude(q => q.SurveyQuestionOptions)
                .FirstOrDefaultAsync(s => s.SurveyId == id);

            return survey == null ? null : MapToResponseDto(survey);
        }

        public async Task<SurveyResponseDto> CreateSurveyAsync(CreateSurveyDto createSurveyDto)
        {
            // Validate input
            if (string.IsNullOrWhiteSpace(createSurveyDto.Title))
                throw new ArgumentException("Survey title is required");

            var survey = new Survey
            {
                QuizSessionId = createSurveyDto.SessionId,
                Title = createSurveyDto.Title.Trim(),
                Description = createSurveyDto.Description?.Trim(),
                IsAnonymous = createSurveyDto.IsAnonymous,
                Status = createSurveyDto.Status ?? "draft"
            };

            if (createSurveyDto.Questions != null && createSurveyDto.Questions.Any())
            {
                int order = 1;
                foreach (var questionDto in createSurveyDto.Questions)
                {
                    if (string.IsNullOrWhiteSpace(questionDto.QuestionText))
                        throw new ArgumentException("Question text cannot be empty");

                    var question = new SurveyQuestion
                    {
                        QuizSessionId = (questionDto.SessionId.HasValue && questionDto.SessionId.Value > 0) 
                            ? questionDto.SessionId 
                            : (createSurveyDto.SessionId.HasValue && createSurveyDto.SessionId.Value > 0 ? createSurveyDto.SessionId : null),
                        QuestionText = questionDto.QuestionText.Trim(),
                        QuestionType = questionDto.QuestionType ?? "text",
                        QuestionOrder = questionDto.QuestionOrder > 0 ? questionDto.QuestionOrder : order++,
                        IsRequired = questionDto.IsRequired,
                        ScaleMin = questionDto.ScaleMin ?? 1,
                        ScaleMax = questionDto.ScaleMax ?? 5
                    };

                    if (questionDto.Options != null && questionDto.Options.Any())
                    {
                        foreach (var optionDto in questionDto.Options)
                        {
                            if (string.IsNullOrWhiteSpace(optionDto.OptionText))
                                throw new ArgumentException("Option text cannot be empty");

                            question.SurveyQuestionOptions.Add(new SurveyQuestionOption
                            {
                                OptionText = optionDto.OptionText.Trim(),
                                DisplayOrder = optionDto.DisplayOrder,
                                ScoreValue = optionDto.ScoreValue
                            });
                        }
                    }

                    survey.SurveyQuestions.Add(question);
                }
            }

            try
            {
                _context.Surveys.Add(survey);
                await _context.SaveChangesAsync();

                // Update the session to reference this survey
                if (survey.QuizSessionId.HasValue && survey.QuizSessionId > 0)
                {
                    var session = await _context.QuizSessions.FindAsync(survey.QuizSessionId);
                    if (session != null)
                    {
                        session.SurveyId = survey.SurveyId;
                        await _context.SaveChangesAsync();
                    }
                }
            }
            catch (DbUpdateException ex)
            {
                throw new InvalidOperationException("Failed to save survey to database. Please check your input data.", ex);
            }

            return MapToResponseDto(survey);
        }

        public async Task<SubmitSurveyAnswerResponseDto> SubmitAnswerAsync(SubmitSurveyAnswerDto submitDto)
        {
            try
            {
                Console.WriteLine($"[SurveyService] ========== SUBMIT SURVEY ANSWER START ==========");
                Console.WriteLine($"[SurveyService] SurveyQuestionId: {submitDto.SurveyQuestionId}");
                Console.WriteLine($"[SurveyService] ParticipantId: {submitDto.ParticipantId}");
                Console.WriteLine($"[SurveyService] QuizSessionId: {submitDto.QuizSessionId}");
                Console.WriteLine($"[SurveyService] SelectedOptionId: {submitDto.SelectedOptionId}");
                Console.WriteLine($"[SurveyService] ResponseText: {submitDto.ResponseText}");
                Console.WriteLine($"[SurveyService] ResponseNumber: {submitDto.ResponseNumber}");
                
                var surveyQuestion = await _context.SurveyQuestions.FindAsync(submitDto.SurveyQuestionId);
                if (surveyQuestion == null)
                {
                    Console.WriteLine($"[SurveyService] ERROR: Survey question not found - QuestionId: {submitDto.SurveyQuestionId}");
                    throw new InvalidOperationException("Survey question not found");
                }
                Console.WriteLine($"[SurveyService] Survey question found: {surveyQuestion.QuestionText}");

                var response = new SurveyResponse
                {
                    SurveyQuestionId = submitDto.SurveyQuestionId,
                    ParticipantId = submitDto.ParticipantId,
                    QuizSessionId = submitDto.QuizSessionId,
                    SelectedOptionId = submitDto.SelectedOptionId,
                    SelectedOptionIds = submitDto.SelectedOptionIds,
                    OptionRank = submitDto.OptionRank,
                    ResponseText = submitDto.ResponseText,
                    ResponseNumber = submitDto.ResponseNumber,
                    SubmittedAt = DateTime.UtcNow
                };

                Console.WriteLine($"[SurveyService] Adding response to context...");
                _context.SurveyResponses.Add(response);
                Console.WriteLine($"[SurveyService] Saving changes to database...");
                var savedCount = await _context.SaveChangesAsync();
                Console.WriteLine($"[SurveyService] ✅ Save successful! Rows affected: {savedCount}");
                Console.WriteLine($"[SurveyService] ResponseId: {response.ResponseId}");
                Console.WriteLine($"[SurveyService] ========== SUBMIT SURVEY ANSWER END ==========");

                return new SubmitSurveyAnswerResponseDto
                {
                    ResponseId = response.ResponseId,
                    Success = true,
                    Message = "Answer submitted successfully"
                };
            }
            catch (Exception ex)
            {
                return new SubmitSurveyAnswerResponseDto
                {
                    Success = false,
                    Message = $"Error submitting answer: {ex.Message}"
                };
            }
        }

        public async Task<SurveySessionSummaryDto> GetSessionSummaryAsync(int sessionId)
        {
            var session = await _context.QuizSessions
                .Include(s => s.Participants)
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null)
                throw new InvalidOperationException("Session not found");

            var survey = await _context.Surveys.FirstOrDefaultAsync(s => s.QuizSessionId == sessionId);

            var completedResponses = await _context.SurveyResponses
                .Where(r => r.QuizSessionId == sessionId)
                .Select(r => r.ParticipantId)
                .Distinct()
                .CountAsync();

            return new SurveySessionSummaryDto
            {
                SessionId = sessionId,
                SurveyId = survey?.SurveyId ?? 0,
                Title = survey?.Title ?? "N/A",
                TotalParticipants = session.Participants.Count,
                CompletedResponses = completedResponses,
                StartedAt = session.StartedAt,
                EndedAt = session.EndedAt,
                Status = session.Status ?? "Active"
            };
        }

        public async Task<IEnumerable<SurveyResultDto>> GetSurveyResultsAsync(int sessionId)
        {
            // Get total questions count for this session first
            var totalQuestions = await _context.SurveyQuestions
                .Where(q => q.QuizSessionId == sessionId)
                .CountAsync();

            var results = await _context.SurveyResponses
                .Where(r => r.QuizSessionId == sessionId)
                .Include(r => r.Participant)
                .Include(r => r.SurveyQuestion)
                .GroupBy(r => r.ParticipantId)
                .Select(g => new SurveyResultDto
                {
                    ParticipantId = g.Key,
                    ParticipantName = g.First().Participant.Nickname,
                    TotalQuestions = totalQuestions,
                    CompletedQuestions = g.Count(),
                    SubmittedAt = g.Max(r => r.SubmittedAt),
                    QuestionResults = g.Select(r => new SurveyQuestionResultDto
                    {
                        SurveyQuestionId = r.SurveyQuestionId,
                        QuestionText = r.SurveyQuestion.QuestionText,
                        QuestionType = r.SurveyQuestion.QuestionType,
                        SelectedAnswer = r.ResponseText != null ? r.ResponseText : (r.SelectedOptionId != null ? r.SelectedOptionId.ToString() : null)
                    }).ToList()
                })
                .ToListAsync();

            return results;
        }

        public async Task<SurveyOverallResultDto> GetSurveyAggregatedResultsAsync(int sessionId)
        {
            // Get survey info
            var survey = await _context.Surveys
                .Include(s => s.SurveyQuestions)
                    .ThenInclude(q => q.SurveyQuestionOptions)
                .FirstOrDefaultAsync(s => s.QuizSessionId == sessionId);

            if (survey == null)
                throw new InvalidOperationException("Survey not found for this session");

            // Get all responses for this session
            var responses = await _context.SurveyResponses
                .Where(r => r.QuizSessionId == sessionId)
                .ToListAsync();

            var totalResponses = responses.Select(r => r.ParticipantId).Distinct().Count();

            var questionResults = new List<SurveyQuestionAnalyticsDto>();

            foreach (var question in survey.SurveyQuestions.OrderBy(q => q.QuestionOrder))
            {
                var questionResponses = responses.Where(r => r.SurveyQuestionId == question.SurveyQuestionId).ToList();

                var analyticsDto = new SurveyQuestionAnalyticsDto
                {
                    QuestionId = question.SurveyQuestionId,
                    QuestionText = question.QuestionText,
                    QuestionType = question.QuestionType
                };

                var questionType = question.QuestionType.ToLower();

                // For ranking questions
                if (questionType == "ranking")
                {
                    var rankingAnalytics = new List<SurveyRankingAnalyticsDto>();
                    
                    if (question.SurveyQuestionOptions.Any())
                    {
                        foreach (var option in question.SurveyQuestionOptions.OrderBy(o => o.DisplayOrder))
                        {
                            // Get all rankings for this option
                            var optionRankings = questionResponses
                                .Where(r => r.SelectedOptionId == option.OptionId && r.ResponseNumber.HasValue)
                                .Select(r => (int)r.ResponseNumber!.Value)
                                .ToList();

                            if (optionRankings.Any())
                            {
                                var averageRank = optionRankings.Average();
                                var rank1Count = optionRankings.Count(r => r == 1);
                                var rank2Count = optionRankings.Count(r => r == 2);
                                var rank3Count = optionRankings.Count(r => r == 3);

                                rankingAnalytics.Add(new SurveyRankingAnalyticsDto
                                {
                                    OptionText = option.OptionText,
                                    AverageRank = (decimal)averageRank,
                                    Rank1Count = rank1Count,
                                    Rank2Count = rank2Count,
                                    Rank3Count = rank3Count,
                                    TotalResponses = optionRankings.Count
                                });
                            }
                        }
                    }

                    analyticsDto.RankingData = rankingAnalytics;
                }
                // For rating questions
                else if (questionType == "rating")
                {
                    var ratingAnalytics = new List<SurveyRatingAnalyticsDto>();
                    var minRating = question.ScaleMin ?? 1;
                    var maxRating = question.ScaleMax ?? 5;
                    var totalRatingResponses = questionResponses.Count(r => r.ResponseNumber.HasValue);
                    var averageRating = totalRatingResponses > 0 
                        ? questionResponses.Where(r => r.ResponseNumber.HasValue).Average(r => (decimal)r.ResponseNumber!.Value)
                        : 0;

                    for (int i = minRating; i <= maxRating; i++)
                    {
                        var count = questionResponses.Count(r => r.ResponseNumber.HasValue && (int)r.ResponseNumber.Value == i);
                        ratingAnalytics.Add(new SurveyRatingAnalyticsDto
                        {
                            Rating = i,
                            Count = count,
                            Percentage = totalRatingResponses > 0 ? (decimal)count / totalRatingResponses * 100 : 0,
                            AverageRating = averageRating
                        });
                    }

                    analyticsDto.RatingData = ratingAnalytics;
                }
                // For text questions
                else if (questionType == "text" || questionType == "short_text")
                {
                    analyticsDto.TextResponses = questionResponses
                        .Where(r => !string.IsNullOrEmpty(r.ResponseText))
                        .Select(r => r.ResponseText!)
                        .ToList();
                }
                // For multiple choice or single choice questions
                else if (questionType == "multiple_choice" || questionType == "single_choice" || questionType == "multiple choice" || questionType == "single choice")
                {
                    var optionAnalytics = new List<SurveyOptionAnalyticsDto>();
                    var totalOptionResponses = questionResponses.Count(r => r.SelectedOptionId.HasValue);

                    if (question.SurveyQuestionOptions.Any())
                    {
                        foreach (var option in question.SurveyQuestionOptions.OrderBy(o => o.DisplayOrder))
                        {
                            var count = questionResponses.Count(r => r.SelectedOptionId == option.OptionId);
                            optionAnalytics.Add(new SurveyOptionAnalyticsDto
                            {
                                OptionId = option.OptionId,
                                OptionText = option.OptionText,
                                Count = count,
                                Percentage = totalOptionResponses > 0 ? (decimal)count / totalOptionResponses * 100 : 0
                            });
                        }
                    }

                    analyticsDto.Options = optionAnalytics;
                }

                questionResults.Add(analyticsDto);
            }

            return new SurveyOverallResultDto
            {
                SurveyId = survey.SurveyId,
                Title = survey.Title,
                TotalResponses = totalResponses,
                QuestionResults = questionResults
            };
        }

        private static SurveyResponseDto MapToResponseDto(Survey survey)
        {
            return new SurveyResponseDto
            {
                SurveyId = survey.SurveyId,
                SessionId = survey.QuizSessionId,
                SessionCode = survey.QuizSession?.SessionCode,
                Title = survey.Title,
                Description = survey.Description,
                IsAnonymous = survey.IsAnonymous,
                Status = survey.Status,
                Questions = survey.SurveyQuestions.Select(q => new SurveyQuestionResponseDto
                {
                    SurveyQuestionId = q.SurveyQuestionId,
                    SessionId = q.QuizSessionId,
                    QuestionText = q.QuestionText,
                    QuestionType = q.QuestionType,
                    QuestionOrder = q.QuestionOrder,
                    IsRequired = q.IsRequired,
                    ScaleMin = q.ScaleMin,
                    ScaleMax = q.ScaleMax,
                    Options = q.SurveyQuestionOptions.Select(o => new SurveyQuestionOptionResponseDto
                    {
                        OptionId = o.OptionId,
                        OptionText = o.OptionText,
                        DisplayOrder = o.DisplayOrder,
                        ScoreValue = o.ScoreValue
                    }).ToList()
                }).ToList()
            };
        }

        public async Task<SurveyResponseDto> UpdateSurveyAsync(int surveyId, CreateSurveyDto updateDto)
        {
            var survey = await _context.Surveys
                .Include(s => s.SurveyQuestions)
                    .ThenInclude(q => q.SurveyQuestionOptions)
                .FirstOrDefaultAsync(s => s.SurveyId == surveyId);

            if (survey == null)
                throw new InvalidOperationException("Survey not found");

            if (survey.Status != "draft")
                throw new InvalidOperationException("Can only update surveys in draft status");

            survey.Title = updateDto.Title?.Trim() ?? survey.Title;
            survey.Description = updateDto.Description?.Trim();
            survey.IsAnonymous = updateDto.IsAnonymous;

            // Update questions
            if (updateDto.Questions != null && updateDto.Questions.Any())
            {
                _context.SurveyQuestions.RemoveRange(survey.SurveyQuestions);
                int order = 1;
                foreach (var questionDto in updateDto.Questions)
                {
                    var question = new SurveyQuestion
                    {
                        QuizSessionId = (questionDto.SessionId.HasValue && questionDto.SessionId.Value > 0) 
                            ? questionDto.SessionId 
                            : (updateDto.SessionId.HasValue && updateDto.SessionId.Value > 0 ? updateDto.SessionId : null),
                        QuestionText = questionDto.QuestionText?.Trim() ?? "",
                        QuestionType = questionDto.QuestionType ?? "text",
                        QuestionOrder = questionDto.QuestionOrder > 0 ? questionDto.QuestionOrder : order++,
                        IsRequired = questionDto.IsRequired,
                        ScaleMin = questionDto.ScaleMin ?? 1,
                        ScaleMax = questionDto.ScaleMax ?? 5
                    };

                    if (questionDto.Options != null && questionDto.Options.Any())
                    {
                        foreach (var optionDto in questionDto.Options)
                        {
                            question.SurveyQuestionOptions.Add(new SurveyQuestionOption
                            {
                                OptionText = optionDto.OptionText?.Trim() ?? "",
                                DisplayOrder = optionDto.DisplayOrder,
                                ScoreValue = optionDto.ScoreValue
                            });
                        }
                    }

                    survey.SurveyQuestions.Add(question);
                }
            }

            await _context.SaveChangesAsync();
            return MapToResponseDto(survey);
        }

        public async Task<object> PublishSurveyAsync(int surveyId, PublishSurveyDto publishDto)
        {
            var survey = await _context.Surveys
                .Include(s => s.SurveyQuestions)
                .FirstOrDefaultAsync(s => s.SurveyId == surveyId);

            if (survey == null)
                throw new InvalidOperationException("Survey not found");

            if (!survey.SurveyQuestions.Any())
                throw new InvalidOperationException("Survey must have at least one question");

            survey.Status = "published";

            // Create or update session
            QuizSession? session = null;
            if (publishDto.SessionId.HasValue && publishDto.SessionId > 0)
            {
                session = await _context.QuizSessions.FindAsync(publishDto.SessionId);
            }

            if (session == null)
            {
                // Use India Standard Time (IST) instead of UTC
                var istNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"));
                
                session = new QuizSession
                {
                    HostId = publishDto.EmployeeId ?? "system",
                    SessionCode = GenerateSessionCode(),
                    Status = "active",
                    StartedAt = publishDto.StartTime ?? istNow,
                    EndedAt = publishDto.EndTime,
                    SurveyId = survey.SurveyId
                };
                _context.QuizSessions.Add(session);
                await _context.SaveChangesAsync(); // Save to get SessionId
            }
            else
            {
                // Use India Standard Time (IST) instead of UTC
                var istNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"));
                
                if (!string.IsNullOrEmpty(publishDto.EmployeeId))
                    session.HostId = publishDto.EmployeeId;
                session.SurveyId = survey.SurveyId;
                session.StartedAt = publishDto.StartTime ?? istNow;
                if (publishDto.EndTime.HasValue)
                    session.EndedAt = publishDto.EndTime;
            }

            // Update survey and all questions with the session ID
            survey.QuizSessionId = session.SessionId;
            foreach (var question in survey.SurveyQuestions)
            {
                question.QuizSessionId = session.SessionId;
            }
            
            await _context.SaveChangesAsync();

            return new
            {
                surveyId = survey.SurveyId,
                sessionCode = session.SessionCode,
                sessionId = session.SessionId,
                status = survey.Status,
                message = "Survey published successfully"
            };
        }

        public async Task<bool> CompleteSurveyAsync(int surveyId)
        {
            var survey = await _context.Surveys
                .Include(s => s.QuizSession)
                .FirstOrDefaultAsync(s => s.SurveyId == surveyId);

            if (survey == null)
                throw new InvalidOperationException("Survey not found");

            // Update survey status
            survey.Status = "completed";

            // Update associated session status if exists
            if (survey.QuizSession != null)
            {
                // Use India Standard Time (IST) instead of UTC
                var istNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"));
                
                survey.QuizSession.Status = "completed";
                survey.QuizSession.EndedAt = istNow;
            }

            await _context.SaveChangesAsync();
            Console.WriteLine($"[SurveyService] Survey {surveyId} marked as completed");
            return true;
        }

        public async Task<bool> DeleteSurveyAsync(int surveyId)
        {
            var survey = await _context.Surveys.FindAsync(surveyId);
            if (survey == null)
                throw new InvalidOperationException("Survey not found");

            _context.Surveys.Remove(survey);
            await _context.SaveChangesAsync();
            return true;
        }

        private string GenerateSessionCode()
        {
            var date = DateTime.Now;
            var random = new Random().Next(1000, 9999);
            return $"Survey_{date:dd_MM_yyyy}_S{random:D4}";
        }
    }
}
