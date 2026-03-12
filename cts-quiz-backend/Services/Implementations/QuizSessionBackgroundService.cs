using cts_quiz_backend.Models;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using cts_quiz_backend.Data;
namespace cts_quiz_backend.Services.Implementations
{
    /// <summary>
    /// Background service that automatically completes quiz sessions when end time is reached
    /// </summary>
    public class QuizSessionBackgroundService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<QuizSessionBackgroundService> _logger;
        private readonly TimeSpan _checkInterval = TimeSpan.FromSeconds(10); // Check every 10 seconds

        public QuizSessionBackgroundService(
            IServiceProvider serviceProvider,
            ILogger<QuizSessionBackgroundService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        } 

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Quiz Session Background Service started");

            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    try
                    {
                        await CheckAndCompleteExpiredSessionsAsync();
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogError(ex, "Error occurred while checking expired quiz sessions");
                    }

                    await Task.Delay(_checkInterval, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Graceful shutdown - this is expected
            }

            _logger.LogInformation("Quiz Session Background Service stopped");
        }

        private async Task CheckAndCompleteExpiredSessionsAsync()
        {
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<QuizDbContext>();
            var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();

            var now = DateTime.Now; // Use local time instead of UTC

            _logger.LogInformation($"[{now:yyyy-MM-dd HH:mm:ss}] Checking for expired sessions...");

            // Find all active sessions where end time has passed
            var activeSessions = await dbContext.QuizSessions
                .Where(s => s.Status == "Active")
                .ToListAsync();

            _logger.LogInformation($"Found {activeSessions.Count} active sessions total");

            foreach (var session in activeSessions)
            {
                _logger.LogInformation($"Session {session.SessionId} - Quiz {session.QuizId} - EndTime: {session.EndedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "NULL"} - Current: {now:yyyy-MM-dd HH:mm:ss}");
            }

            var expiredSessions = activeSessions
                .Where(s => s.EndedAt.HasValue && s.EndedAt.Value <= now)
                .ToList();

            if (expiredSessions.Any())
            {
                _logger.LogInformation($"[{now:yyyy-MM-dd HH:mm:ss}] Found {expiredSessions.Count} expired quiz sessions to complete");

                foreach (var session in expiredSessions)
                {
                    session.Status = "Completed";
                    
                    // Update Quiz status to Completed as well
                    if (session.QuizId.HasValue)
                    {
                        await quizService.UpdateQuizStatusAsync(session.QuizId.Value, "Completed");
                        _logger.LogInformation($"Updated Quiz {session.QuizId} status to Completed");
                    }
                    
                    _logger.LogInformation(
                        $"Completing session {session.SessionId} - Quiz {session.QuizId} - Code: {session.SessionCode} - End Time: {session.EndedAt:yyyy-MM-dd HH:mm:ss}");
                }

                await dbContext.SaveChangesAsync();
                
                _logger.LogInformation($"Successfully completed {expiredSessions.Count} quiz sessions at {now:yyyy-MM-dd HH:mm:ss}");
            }
            else
            {
                _logger.LogDebug($"[{now:yyyy-MM-dd HH:mm:ss}] No expired sessions found");
            }
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Quiz Session Background Service is stopping");
            await base.StopAsync(cancellationToken);
        }
    }
}
