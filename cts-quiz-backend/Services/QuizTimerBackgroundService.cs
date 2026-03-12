using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Data;
using cts_quiz_backend.Hubs;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Services
{
    public class QuizTimerBackgroundService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<QuizTimerBackgroundService> _logger;

        public QuizTimerBackgroundService(
            IServiceProvider serviceProvider,
            ILogger<QuizTimerBackgroundService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("QuizTimerBackgroundService started");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessActiveSessionsAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in QuizTimerBackgroundService");
                }

                // Run every 1 second for smooth timer updates
                await Task.Delay(1000, stoppingToken);
            }

            _logger.LogInformation("QuizTimerBackgroundService stopped");
        }

        private async Task ProcessActiveSessionsAsync()
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<QuizDbContext>();
            var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<QuizSessionHub>>();
            var leaderboardService = scope.ServiceProvider.GetRequiredService<ILeaderboardService>();

            // STEP 1: Check for scheduled sessions that need to start
            await CheckScheduledStartsAsync(context, hubContext);

            // STEP 2: Get all active sessions with a current question (AUTO or MANUAL mode)
            // Timer broadcasts should work in both modes, only question advancement differs
            var activeSessions = await context.QuizSessions
                .Where(s => s.Status == "Active" 
                    && s.CurrentQuestionId.HasValue
                    && s.CurrentQuestionStartTime.HasValue)
                .ToListAsync();

            if (activeSessions.Any())
            {
                _logger.LogInformation($"[QuizTimer] Processing {activeSessions.Count} active sessions");
            }

            foreach (var session in activeSessions)
            {
                try
                {
                    // Skip if CurrentQuestionStartTime is null (shouldn't happen due to query filter)
                    if (!session.CurrentQuestionStartTime.HasValue)
                        continue;
                        
                    var elapsed = (DateTime.UtcNow - session.CurrentQuestionStartTime.Value).TotalSeconds;
                    var remaining = session.TimerDurationSeconds.GetValueOrDefault(30) - (int)elapsed;

                    if (remaining > 0)
                    {
                        // Log every 5 seconds or when below 10 seconds
                        if (remaining % 5 == 0 || remaining <= 10)
                        {
                            _logger.LogInformation($"[QuizTimer] Session {session.SessionCode} - Q{session.CurrentQuestionId}: {remaining}s remaining (Timer: {session.TimerDurationSeconds}s, Elapsed: {elapsed:F1}s)");
                        }
                        
                        // Broadcast timer update to all (auto and manual mode)
                        await hubContext.Clients.Group(session.SessionCode!)
                            .SendAsync("LiveTimerUpdate", new
                            {
                                QuestionId = session.CurrentQuestionId,
                                RemainingSeconds = remaining,
                                TotalSeconds = session.TimerDurationSeconds,
                                Timestamp = DateTime.UtcNow
                            });
                    }
                    else if (remaining <= 0 && remaining > -2) // Only trigger once
                    {
                        // Send final update with 0 seconds
                        await hubContext.Clients.Group(session.SessionCode!)
                            .SendAsync("LiveTimerUpdate", new
                            {
                                QuestionId = session.CurrentQuestionId,
                                RemainingSeconds = 0,
                                TotalSeconds = session.TimerDurationSeconds,
                                Timestamp = DateTime.UtcNow
                            });
                        
                        _logger.LogInformation($"Timer expired for session {session.SessionCode}, question {session.CurrentQuestionId}");
                        
                        // Check if this is the last question
                        var questions = await context.SessionQuestions
                            .Where(sq => sq.SessionId == session.SessionId)
                            .OrderBy(sq => sq.SessionQuestionId)
                            .Select(sq => sq.QuestionId)
                            .ToListAsync();
                        
                        var currentIndex = questions.FindIndex(q => q == session.CurrentQuestionId);
                        bool isLastQuestion = currentIndex >= 0 && currentIndex == questions.Count - 1;
                        
                        if (isLastQuestion)
                        {
                            // ALWAYS auto-end when last question timer expires, regardless of mode
                            _logger.LogInformation($"Last question timer expired for session {session.SessionCode} - auto-ending quiz");
                            await EndQuizAsync(session, context, hubContext, leaderboardService);
                        }
                        else
                        {
                            // ALWAYS auto-advance to next question when timer expires
                            // Manual mode only controls initial start, not question-to-question advancement
                            _logger.LogInformation($"Timer expired for session {session.SessionCode} - auto-advancing to next question");
                            
                            // Show leaderboard if configured
                            if (session.ShowLeaderboardAfterQuestion)
                            {
                                // Get stored display duration from database
                                var storedDuration = await context.Leaderboards
                                    .Where(l => l.QuizSessionId == session.SessionId)
                                    .Select(l => l.DisplayDuration)
                                    .FirstOrDefaultAsync();
                                
                                int displayDuration = storedDuration > 0 ? storedDuration : 5;
                                
                                var leaderboard = await leaderboardService.GetLeaderboardAsync(session.SessionId);
                                await hubContext.Clients.Group(session.SessionCode!)
                                    .SendAsync("ShowLeaderboardAfterQuestion", new
                                    {
                                        SessionCode = session.SessionCode,
                                        QuestionId = session.CurrentQuestionId,
                                        Leaderboard = leaderboard,
                                        DisplayDurationSeconds = displayDuration,
                                        Timestamp = DateTime.UtcNow
                                    });
                                
                                // Wait for leaderboard display
                                await Task.Delay(displayDuration * 1000);
                            }

                            // Auto-advance to next question
                            await AdvanceToNextQuestionAsync(session, context, hubContext);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"Error processing session {session.SessionCode}");
                }
            }
        }

        private async Task EndQuizAsync(
            Models.QuizSession session, 
            QuizDbContext context, 
            IHubContext<QuizSessionHub> hubContext,
            ILeaderboardService leaderboardService)
        {
            _logger.LogInformation($"Ending quiz for session {session.SessionCode}");
            
            // Mark current (last) question as completed
            if (session.CurrentQuestionId.HasValue)
            {
                var lastQuestion = await context.SessionQuestions
                    .FirstOrDefaultAsync(sq => sq.SessionId == session.SessionId && sq.QuestionId == session.CurrentQuestionId);
                if (lastQuestion != null && lastQuestion.Status != "Completed")
                {
                    lastQuestion.EndedAt = DateTime.UtcNow;
                    lastQuestion.Status = "Completed";
                }
            }
            
            session.Status = "Completed";
            session.EndedAt = DateTime.UtcNow;
            session.AutoModeEnabled = false;
            session.CurrentQuestionId = null;
            session.CurrentQuestionStartTime = null;
            
            // Also update the Quiz status to Completed
            var quiz = await context.Quizes.FindAsync(session.QuizId);
            if (quiz != null)
            {
                quiz.Status = "Completed";
                _logger.LogInformation($"Updated Quiz {session.QuizId} status to Completed");
            }
            
            await context.SaveChangesAsync();

            // Show final leaderboard to participants
            var leaderboard = await leaderboardService.GetLeaderboardAsync(session.SessionId);
            
            await hubContext.Clients.Group(session.SessionCode!)
                .SendAsync("ShowLeaderboardAtEnd", new
                {
                    SessionCode = session.SessionCode,
                    Leaderboard = leaderboard,
                    Final = true,
                    Timestamp = DateTime.UtcNow
                });

            // Notify participants that quiz ended
            await hubContext.Clients.Group(session.SessionCode!)
                .SendAsync("QuizEnded", new
                {
                    SessionCode = session.SessionCode,
                    EndedAt = session.EndedAt,
                    Message = "Quiz has ended"
                });

            // Notify host that quiz ended
            var hostGroupName = $"host-{session.SessionCode}";
            await hubContext.Clients.Group(hostGroupName)
                .SendAsync("QuizEnded", new
                {
                    SessionCode = session.SessionCode,
                    EndedAt = session.EndedAt,
                    Message = "Quiz completed - all questions finished",
                    Status = "Completed"
                });

            await hubContext.Clients.Group(hostGroupName)
                .SendAsync("ShowLeaderboardAtEnd", new
                {
                    SessionCode = session.SessionCode,
                    Leaderboard = leaderboard,
                    Final = true,
                    Timestamp = DateTime.UtcNow
                });

            _logger.LogInformation($"Quiz ended for session {session.SessionCode} - notified participants and host");
        }

        private async Task AdvanceToNextQuestionAsync(
            Models.QuizSession session, 
            QuizDbContext context, 
            IHubContext<QuizSessionHub> hubContext)
        {
            // Get all questions for this session
            var questions = await context.SessionQuestions
                .Include(sq => sq.Question)
                .Where(sq => sq.SessionId == session.SessionId)
                .OrderBy(sq => sq.SessionQuestionId)
                .ToListAsync();

            var currentIndex = questions.FindIndex(q => q.QuestionId == session.CurrentQuestionId);
            
            // Mark current question as completed
            if (currentIndex >= 0)
            {
                var currentQuestion = questions[currentIndex];
                if (currentQuestion.Status != "Completed")
                {
                    currentQuestion.EndedAt = DateTime.UtcNow;
                    currentQuestion.Status = "Completed";
                }
            }
            
            // Only advance if not the last question (ending is handled separately)
            if (currentIndex >= 0 && currentIndex < questions.Count - 1)
            {
                // Move to next question
                var nextQuestion = questions[currentIndex + 1];
                session.CurrentQuestionId = nextQuestion.QuestionId;
                session.CurrentQuestionStartTime = DateTime.UtcNow;
                session.TimerDurationSeconds = nextQuestion.Question?.TimerSeconds ?? 30;
                
                // Update next question status
                nextQuestion.StartedAt = DateTime.UtcNow;
                nextQuestion.Status = "Active";
                
                await context.SaveChangesAsync();

                _logger.LogInformation($"Advanced session {session.SessionCode} to question {nextQuestion.QuestionId}");

                // Notify all participants
                await hubContext.Clients.Group(session.SessionCode!)
                    .SendAsync("ForceNavigateToQuestion", new
                    {
                        SessionCode = session.SessionCode,
                        QuestionId = nextQuestion.QuestionId,
                        TimerSeconds = nextQuestion.Question?.TimerSeconds,
                        Timestamp = DateTime.UtcNow
                    });
            }
            else
            {
                // Save the completion status
                await context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// Check for sessions with scheduled start time that has arrived but quiz hasn't started yet
        /// </summary>
        private async Task CheckScheduledStartsAsync(QuizDbContext context, IHubContext<QuizSessionHub> hubContext)
        {
            try
            {
                // Find sessions where:
                // 1. Status is Active
                // 2. StartedAt time has arrived within the last 5 minutes (prevent old sessions from being picked up)
                // 3. CurrentQuestionId is NULL (quiz hasn't started yet)
                // Note: StartedAt is stored in local time, so compare against DateTime.Now
                var fiveMinutesAgo = DateTime.Now.AddMinutes(-5);
                var now = DateTime.Now;
                
                var sessionsToStart = await context.QuizSessions
                    .Include(s => s.SessionQuestions)
                        .ThenInclude(sq => sq.Question)
                    .Where(s => s.Status == "Active" 
                        && s.StartedAt.HasValue
                        && s.StartedAt.Value >= fiveMinutesAgo
                        && s.StartedAt.Value <= now
                        && !s.CurrentQuestionId.HasValue)
                    .ToListAsync();

                // Only log if we actually have sessions to start
                if (sessionsToStart.Any())
                {
                    foreach (var session in sessionsToStart)
                    {
                        _logger.LogInformation($"[ScheduledStart] Starting quiz for session {session.SessionCode} at scheduled time {session.StartedAt}");
                        
                        // Initialize first question
                        var firstQuestion = session.SessionQuestions
                            .OrderBy(sq => sq.SessionQuestionId)
                            .FirstOrDefault();
                        
                        if (firstQuestion != null)
                        {
                            session.CurrentQuestionId = firstQuestion.QuestionId;
                            session.CurrentQuestionStartTime = DateTime.UtcNow;
                            session.TimerDurationSeconds = firstQuestion.Question?.TimerSeconds ?? 30;
                            
                            await context.SaveChangesAsync();
                            
                            _logger.LogInformation($"[ScheduledStart] Initialized first question {firstQuestion.QuestionId} for session {session.SessionCode}");
                            
                            // Notify all participants that quiz has started
                            await hubContext.Clients.Group(session.SessionCode!)
                                .SendAsync("QuizStarted", session.SessionCode);
                            
                            // Send first question with timer
                            await hubContext.Clients.Group(session.SessionCode!)
                                .SendAsync("LiveTimerUpdate", new
                                {
                                    QuestionId = session.CurrentQuestionId,
                                    RemainingSeconds = session.TimerDurationSeconds,
                                    TotalSeconds = session.TimerDurationSeconds,
                                    Timestamp = DateTime.UtcNow
                                });
                        }
                        else
                        {
                            // No questions found, mark session as invalid
                            _logger.LogWarning($"[ScheduledStart] No questions found for session {session.SessionCode}, marking as completed");
                            session.Status = "Completed";
                            await context.SaveChangesAsync();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[ScheduledStart] Error checking scheduled starts");
            }
        }
    }
}
