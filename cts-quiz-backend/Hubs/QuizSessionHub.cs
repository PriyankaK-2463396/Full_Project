using Microsoft.AspNetCore.SignalR;
using cts_quiz_backend.Services.Interfaces;
using cts_quiz_backend.Dtos.Leaderboard;
using cts_quiz_backend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;

namespace cts_quiz_backend.Hubs
{
    public class QuizSessionHub : Hub
    {
        private readonly ILeaderboardService _leaderboardService;
        private readonly QuizDbContext _context;
        
        // Track host presence per session
        private static readonly Dictionary<string, bool> _hostPresence = new();
        private static readonly Dictionary<string, string> _hostConnectionIds = new();

        public QuizSessionHub(ILeaderboardService leaderboardService, QuizDbContext context)
        {
            _leaderboardService = leaderboardService;
            _context = context;
        }

        public async Task JoinSession(string sessionCode)
        {
            var session = await _context.QuizSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode);

            if (session != null)
            {
                // ✅ FIX: If session is Completed and has a QuizId, check for newer Active session
                if (session.Status == "Completed" && session.QuizId.HasValue)
                {
                    Console.WriteLine($"[QuizSessionHub] Session {sessionCode} is Completed. Checking for newer Active session...");
                    
                    // Find the newest Active session for this quiz
                    var newerSession = await _context.QuizSessions
                        .Where(s => s.QuizId == session.QuizId && s.Status == "Active")
                        .OrderByDescending(s => s.SessionId)
                        .FirstOrDefaultAsync();
                    
                    if (newerSession != null && newerSession.SessionCode != sessionCode)
                    {
                        Console.WriteLine($"[QuizSessionHub] Found newer Active session: {newerSession.SessionCode} (ID: {newerSession.SessionId})");
                        Console.WriteLine($"[QuizSessionHub] Redirecting participant to newer session");
                        
                        // Notify participant to update to new session
                        await Clients.Caller.SendAsync("SessionRedirect", new
                        {
                            OldSessionCode = sessionCode,
                            NewSessionCode = newerSession.SessionCode,
                            NewSessionId = newerSession.SessionId,
                            Reason = "Quiz has been republished",
                            Message = "Joining latest session..."
                        });
                        
                        // Join the new session group instead
                        sessionCode = newerSession.SessionCode ?? sessionCode;
                        session = newerSession;
                    }
                }
                
                // Only add to group if sessionCode is not null
                if (!string.IsNullOrEmpty(sessionCode))
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, sessionCode);
                    Console.WriteLine($"[QuizSessionHub] Participant {Context.ConnectionId} joined group: {sessionCode}");
                    await Clients.Caller.SendAsync("JoinedSession", sessionCode);
                }
                
                await Clients.Caller.SendAsync("SessionSync", new
                {
                    SessionId = session.SessionId,
                    StartedAt = session.StartedAt,
                    EndedAt = session.EndedAt,
                    Status = session.Status,
                    ServerTime = DateTime.Now
                });
                Console.WriteLine($"[QuizSessionHub] SessionSync sent to participant {Context.ConnectionId} for session {sessionCode}");
            }
            else
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, sessionCode);
                await Clients.Caller.SendAsync("JoinedSession", sessionCode);
            }
        }

        [Authorize(Policy = "IsHost")]
        public async Task JoinHostSession(string sessionCode)
        {
            // Check auth
            var userId = Context.User?.FindFirst("sub")?.Value;
            var roles = Context.User?.FindAll("http://schemas.microsoft.com/ws/2008/06/identity/claims/role").Select(c => c.Value).ToList() ?? new List<string>();
            Console.WriteLine($"[QuizSessionHub] JoinHostSession - UserId: {userId}, Roles: {string.Join(", ", roles)}");
            
            if (!roles.Contains("Host"))
            {
                Console.WriteLine($"[QuizSessionHub] ❌ Unauthorized - user does not have Host role");
                await Clients.Caller.SendAsync("AuthorizationFailed", new { message = "User is not authorized as a Host" });
                return;
            }
            
            var hostGroupName = $"host-{sessionCode}";
            await Groups.AddToGroupAsync(Context.ConnectionId, hostGroupName);
            await Clients.Caller.SendAsync("JoinedHostSession", sessionCode);
            
            // Mark host as present and store connection ID
            _hostPresence[sessionCode] = true;
            _hostConnectionIds[sessionCode] = Context.ConnectionId;
            Console.WriteLine($"[QuizSessionHub] Host joined session {sessionCode} - ConnectionId: {Context.ConnectionId}");

            
            // Switch to MANUAL mode when host joins
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode);
            
            if (session != null)
            {
                session.AutoModeEnabled = false; // Switch to manual mode
                await _context.SaveChangesAsync();
                Console.WriteLine($"[QuizSessionHub] Session {sessionCode} switched to MANUAL mode");
            }
            
            // Notify all participants that host has joined (switch to manual mode)
            await Clients.Group(sessionCode).SendAsync("HostJoinedSession", new
            {
                SessionCode = sessionCode,
                Mode = "manual",
                Timestamp = DateTime.Now
            });
            
            if (session != null)
            {
                var participantCount = await _context.Participants
                    .CountAsync(p => p.SessionId == session.SessionId);
                
                await Clients.Caller.SendAsync("ParticipantCountUpdated", participantCount);
                
                // Calculate remaining time correctly
                int remainingSeconds = 0;
                if (session.CurrentQuestionStartTime.HasValue && session.TimerDurationSeconds.HasValue)
                {
                    var elapsed = (DateTime.Now - session.CurrentQuestionStartTime.Value).TotalSeconds;
                    remainingSeconds = Math.Max(0, (int)(session.TimerDurationSeconds.Value - elapsed));
                }
                
                // Send current session state to host
                await Clients.Caller.SendAsync("SessionStateSync", new
                {
                    SessionCode = sessionCode,
                    HostPresent = true,
                    Mode = "manual",
                    ShowLeaderboardAfterQuestion = session.ShowLeaderboardAfterQuestion,
                    ShowLeaderboardAtEndOnly = session.ShowLeaderboardAtEndOnly,
                    CurrentQuestionId = session.CurrentQuestionId,
                    RemainingSeconds = remainingSeconds,
                    TotalSeconds = session.TimerDurationSeconds ?? 0,
                    Timestamp = DateTime.Now
                });
                
                Console.WriteLine($"[QuizSessionHub] Sent session state to host - CurrentQuestion: {session.CurrentQuestionId}, RemainingSeconds: {remainingSeconds}");
                
                // ✅ ENSURE TIMER CONTINUES BROADCASTING
                // The background service will continue sending LiveTimerUpdate events
                // because we removed the AutoModeEnabled filter from the query
            }
        }

        // Alias method for compatibility
        public async Task JoinHostGroup(string sessionCode)
        {
            await JoinHostSession(sessionCode);
        }

        // Manual authorization check instead of [Authorize] attribute
        public async Task LeaveHostSession(string sessionCode)
        {
            var hostGroupName = $"host-{sessionCode}";
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, hostGroupName);
            
            // Mark host as not present
            _hostPresence[sessionCode] = false;
            _hostConnectionIds.Remove(sessionCode);
            Console.WriteLine($"[QuizSessionHub] Host left session {sessionCode}");
            
            // Switch back to AUTO mode when host leaves
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode && s.Status == "Active");
            
            if (session != null)
            {
                session.AutoModeEnabled = true; // Switch back to auto mode
                
                // If there's a current question but no start time, set it now
                if (session.CurrentQuestionId.HasValue && !session.CurrentQuestionStartTime.HasValue)
                {
                    var question = await _context.SessionQuestions
                        .Include(sq => sq.Question)
                        .FirstOrDefaultAsync(sq => sq.SessionId == session.SessionId && sq.QuestionId == session.CurrentQuestionId);
                    
                    if (question != null && question.Question != null)
                    {
                        session.CurrentQuestionStartTime = DateTime.UtcNow;
                        session.TimerDurationSeconds = question.Question.TimerSeconds ?? 30;
                    }
                }
                
                await _context.SaveChangesAsync();
                Console.WriteLine($"[QuizSessionHub] Session {sessionCode} switched to AUTO mode");
            }
            
            // Notify all participants that host has left (switch to auto mode)
            await Clients.Group(sessionCode).SendAsync("HostLeftSession", new
            {
                SessionCode = sessionCode,
                Mode = "auto",
                Timestamp = DateTime.Now
            });
        }
        
        /// <summary>
        /// Check if host is present for a given session
        /// </summary>
        public async Task CheckHostPresence(string sessionCode)
        {
            var isPresent = _hostPresence.ContainsKey(sessionCode) && _hostPresence[sessionCode];
            await Clients.Caller.SendAsync("HostPresenceStatus", new
            {
                SessionCode = sessionCode,
                HostPresent = isPresent,
                Mode = isPresent ? "manual" : "auto",
                Timestamp = DateTime.Now
            });
        }

        public override async Task OnConnectedAsync()
        {
            var userId = Context.User?.FindFirst("sub")?.Value ?? Context.User?.FindFirst("employeeId")?.Value;
            var roles = Context.User?.FindAll("http://schemas.microsoft.com/ws/2008/06/identity/claims/role").Select(c => c.Value).ToList() ?? new List<string>();
            var isAuthenticated = Context.User?.Identity?.IsAuthenticated ?? false;
            
            Console.WriteLine($"[QuizSessionHub] Connection: ID={Context.ConnectionId}");
            Console.WriteLine($"[QuizSessionHub]   - Authenticated: {isAuthenticated}");
            Console.WriteLine($"[QuizSessionHub]   - UserId: {userId ?? "N/A"}");
            Console.WriteLine($"[QuizSessionHub]   - Roles: {string.Join(", ", roles ?? new List<string>())}");
            
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            // Check if this was a host connection and mark them as absent
            var sessionCode = _hostConnectionIds.FirstOrDefault(kvp => kvp.Value == Context.ConnectionId).Key;
            if (!string.IsNullOrEmpty(sessionCode))
            {
                await LeaveHostSession(sessionCode);
            }
            
            await base.OnDisconnectedAsync(exception);
        }

        public async Task LeaveSession(string sessionCode)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, sessionCode);
            var hostGroupName = $"host-{sessionCode}";
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, hostGroupName);
        }

        // Manual authorization check instead of [Authorize] attribute
        public async Task NotifyQuizStart(string sessionCode, bool isForceStart = false)
        {
            var session = await _context.QuizSessions
                .Include(s => s.SessionQuestions)
                    .ThenInclude(sq => sq.Question)
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode);
                
            if (session != null)
            {
                // If force start, override the scheduled StartedAt time (store in local time)
                if (isForceStart)
                {
                    session.StartedAt = DateTime.Now;
                    Console.WriteLine($"[QuizSessionHub] FORCE START - Updated StartedAt to {session.StartedAt} (Local) for session {sessionCode}");
                }
                else
                {
                    // For scheduled start, keep the original StartedAt time
                    if (!session.StartedAt.HasValue)
                    {
                        session.StartedAt = DateTime.Now;
                    }
                    Console.WriteLine($"[QuizSessionHub] SCHEDULED START - Using StartedAt: {session.StartedAt} (Local) for session {sessionCode}");
                }
                
                // ✅ CRITICAL: Set session status to Active so background service can find it
                session.Status = "Active";
                
                // Initialize question fields if not already set
                if (!session.CurrentQuestionId.HasValue)
                {
                    var firstQuestion = session.SessionQuestions
                        .OrderBy(sq => sq.SessionQuestionId)
                        .FirstOrDefault();
                    
                    if (firstQuestion != null)
                    {
                        session.CurrentQuestionId = firstQuestion.QuestionId;
                        session.CurrentQuestionStartTime = DateTime.UtcNow;
                        session.TimerDurationSeconds = firstQuestion.Question?.TimerSeconds ?? 30;
                        
                        // Update SessionQuestion status and start time
                        firstQuestion.StartedAt = DateTime.UtcNow;
                        firstQuestion.Status = "Active";
                        
                        Console.WriteLine($"[QuizSessionHub] ✅ Session {sessionCode} status set to ACTIVE");
                        Console.WriteLine($"[QuizSessionHub] Initialized first question {firstQuestion.QuestionId} for session {sessionCode}");
                        Console.WriteLine($"[QuizSessionHub] CurrentQuestionStartTime: {session.CurrentQuestionStartTime}");
                        Console.WriteLine($"[QuizSessionHub] TimerDurationSeconds: {session.TimerDurationSeconds}");
                    }
                }
                else
                {
                    // If question is already set but no start time, update the start time
                    if (!session.CurrentQuestionStartTime.HasValue)
                    {
                        session.CurrentQuestionStartTime = DateTime.UtcNow;
                        Console.WriteLine($"[QuizSessionHub] ✅ Session {sessionCode} status set to ACTIVE");
                        Console.WriteLine($"[QuizSessionHub] Updated start time for question {session.CurrentQuestionId} in session {sessionCode}");
                    }
                }
                
                await _context.SaveChangesAsync();
                Console.WriteLine($"[QuizSessionHub] Quiz started - Session {sessionCode} saved successfully with Status=Active");
                
                // ✅ IMMEDIATELY broadcast initial timer update so participants see the timer right away
                if (session.CurrentQuestionId.HasValue && session.TimerDurationSeconds.HasValue)
                {
                    await Clients.Group(sessionCode).SendAsync("LiveTimerUpdate", new
                    {
                        QuestionId = session.CurrentQuestionId,
                        RemainingSeconds = session.TimerDurationSeconds,
                        TotalSeconds = session.TimerDurationSeconds,
                        Timestamp = DateTime.UtcNow
                    });
                    Console.WriteLine($"[QuizSessionHub] ✅ Sent initial LiveTimerUpdate - QuestionId: {session.CurrentQuestionId}, Timer: {session.TimerDurationSeconds}s");
                }
                
                // ✅ Broadcast QuizStarted event with first question details
                await Clients.Group(sessionCode).SendAsync("QuizStarted", sessionCode);
                
                // ✅ Send QuestionStarted event for the first question
                if (session.CurrentQuestionId.HasValue && session.TimerDurationSeconds.HasValue)
                {
                    await Clients.Group(sessionCode).SendAsync("QuestionStarted", new
                    {
                        QuestionId = session.CurrentQuestionId,
                        TimerSeconds = session.TimerDurationSeconds,
                        Timestamp = DateTime.UtcNow
                    });
                    Console.WriteLine($"[QuizSessionHub] ✅ Sent QuestionStarted - QuestionId: {session.CurrentQuestionId}, Timer: {session.TimerDurationSeconds}s");
                }
            }
            else
            {
                Console.WriteLine($"[QuizSessionHub] ❌ ERROR: Session not found for code {sessionCode}");
            }
        }

        // Method to send leaderboard updates to participants
        public async Task SendLeaderboardUpdate(int sessionId, LeaderboardResponseDto leaderboard)
        {
            await Clients.Group(sessionId.ToString()).SendAsync("LeaderboardUpdated", leaderboard);
        }

        // Method to send leaderboard updates to host only
        public async Task SendLeaderboardToHost(int sessionId, LeaderboardResponseDto leaderboard)
        {
            var hostGroupName = $"host-{sessionId}";
            await Clients.Group(hostGroupName).SendAsync("HostLeaderboardUpdated", leaderboard);
        }

        // Method to send participant count updates to host
        public async Task SendParticipantCountUpdate(int sessionId, int count)
        {
            var hostGroupName = $"host-{sessionId}";
            await Clients.Group(hostGroupName).SendAsync("ParticipantCountUpdated", count);
        }

        // Method to notify when leaderboard visibility is toggled
        public async Task NotifyLeaderboardVisibilityChange(int sessionId, bool showToParticipants)
        {
            await Clients.Group(sessionId.ToString()).SendAsync("LeaderboardVisibilityChanged", showToParticipants);
        }

        // Method to send real-time score updates to specific participant
        public async Task SendScoreUpdate(string participantId, LeaderboardEntryDto participantData)
        {
            await Clients.User(participantId).SendAsync("ScoreUpdated", participantData);
        }

        // Method for host to broadcast question completion and show leaderboard
        public async Task BroadcastLeaderboardAfterQuestion(int sessionId, bool showToParticipants)
        {
            if (showToParticipants)
            {
                var leaderboard = await _leaderboardService.GetLeaderboardAsync(sessionId);
                await Clients.Group(sessionId.ToString()).SendAsync("ShowLeaderboard", leaderboard);
            }
            
            // Always send to host
            var hostLeaderboard = await _leaderboardService.GetLeaderboardAsync(sessionId);
            var hostGroupName = $"host-{sessionId}";
            await Clients.Group(hostGroupName).SendAsync("ShowHostLeaderboard", hostLeaderboard);
        }

        /// <summary>
        /// Host forces all participants to navigate to a specific question
        /// </summary>
        // Manual authorization check instead of [Authorize] attribute
        public async Task ForceNavigate(string sessionCode, int questionId)
        {
            Console.WriteLine($"[QuizSessionHub] Host forcing navigation to question {questionId} for session {sessionCode}");
            
            // ✅ UPDATE DATABASE WITH NEW QUESTION
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode);
            
            if (session != null)
            {
                // Get question details for timer duration
                var sessionQuestion = await _context.SessionQuestions
                    .Include(sq => sq.Question)
                    .FirstOrDefaultAsync(sq => sq.SessionId == session.SessionId && sq.QuestionId == questionId);
                
                if (sessionQuestion != null)
                {
                    // Mark previous question as completed
                    if (session.CurrentQuestionId.HasValue && session.CurrentQuestionId != questionId)
                    {
                        var previousQuestion = await _context.SessionQuestions
                            .FirstOrDefaultAsync(sq => sq.SessionId == session.SessionId && sq.QuestionId == session.CurrentQuestionId);
                        if (previousQuestion != null && previousQuestion.Status != "Completed")
                        {
                            previousQuestion.EndedAt = DateTime.UtcNow;
                            previousQuestion.Status = "Completed";
                        }
                    }
                    
                    session.CurrentQuestionId = questionId;
                    session.CurrentQuestionStartTime = DateTime.UtcNow;
                    session.TimerDurationSeconds = sessionQuestion.Question?.TimerSeconds ?? 30;
                    
                    // Update SessionQuestion status
                    sessionQuestion.StartedAt = DateTime.UtcNow;
                    sessionQuestion.Status = "Active";
                    
                    await _context.SaveChangesAsync();
                    
                    Console.WriteLine($"[QuizSessionHub] Updated session - QuestionId: {questionId}, StartTime: {session.CurrentQuestionStartTime}, Timer: {session.TimerDurationSeconds}s");
                }
            }
            
            // Broadcast to all participants
            await Clients.Group(sessionCode).SendAsync("ForceNavigateToQuestion", new
            {
                QuestionId = questionId,
                Timestamp = DateTime.Now
            });

            // Notify host that command was broadcast
            var hostGroupName = $"host-{sessionCode}";
            await Clients.Group(hostGroupName).SendAsync("NavigationCommandSent", questionId);
        }

        /// <summary>
        /// Host broadcasts timer update to all participants
        /// </summary>
        // Manual authorization check instead of [Authorize] attribute
        public async Task BroadcastTimer(string sessionCode, int questionId, int remainingSeconds, int totalSeconds)
        {
            // ✅ UPDATE DATABASE IF THIS IS A NEW QUESTION START
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode);
            
            if (session != null && session.CurrentQuestionId != questionId)
            {
                session.CurrentQuestionId = questionId;
                session.CurrentQuestionStartTime = DateTime.UtcNow;
                session.TimerDurationSeconds = totalSeconds;
                await _context.SaveChangesAsync();
                
                Console.WriteLine($"[QuizSessionHub] BroadcastTimer updated session - QuestionId: {questionId}, StartTime: {session.CurrentQuestionStartTime}, Timer: {totalSeconds}s");
            }
            
            await Clients.Group(sessionCode).SendAsync("TimerSync", new
            {
                QuestionId = questionId,
                RemainingSeconds = remainingSeconds,
                TotalSeconds = totalSeconds,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Participant requests current session state when joining mid-quiz
        /// </summary>
        public async Task RequestSessionState(string sessionCode)
        {
            Console.WriteLine($"[QuizSessionHub] RequestSessionState called for session {sessionCode}");
            
            var session = await _context.QuizSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode && s.Status == "Active");
            
            if (session != null && session.CurrentQuestionId.HasValue && session.CurrentQuestionStartTime.HasValue)
            {
                // Calculate remaining time
                var elapsed = (DateTime.UtcNow - session.CurrentQuestionStartTime.Value).TotalSeconds;
                var remaining = Math.Max(0, session.TimerDurationSeconds.GetValueOrDefault(30) - (int)elapsed);
                
                Console.WriteLine($"[QuizSessionHub] Sending session state - QuestionId: {session.CurrentQuestionId}, Remaining: {remaining}s");
                
                // Send current state to the requesting client only
                await Clients.Caller.SendAsync("SessionSync", new
                {
                    SessionCode = sessionCode,
                    CurrentQuestionId = session.CurrentQuestionId,
                    TimerDurationSeconds = session.TimerDurationSeconds,
                    RemainingSeconds = remaining,
                    CurrentQuestionStartTime = session.CurrentQuestionStartTime,
                    Timestamp = DateTime.UtcNow
                });
                
                // Also send QuestionStarted event to sync the participant
                await Clients.Caller.SendAsync("QuestionStarted", new
                {
                    QuestionId = session.CurrentQuestionId,
                    TimerSeconds = session.TimerDurationSeconds,
                    Timestamp = DateTime.UtcNow
                });
                
                // Send immediate timer update
                await Clients.Caller.SendAsync("LiveTimerUpdate", new
                {
                    QuestionId = session.CurrentQuestionId,
                    RemainingSeconds = remaining,
                    TotalSeconds = session.TimerDurationSeconds,
                    Timestamp = DateTime.UtcNow
                });
            }
            else
            {
                Console.WriteLine($"[QuizSessionHub] Session {sessionCode} not active or no current question");
            }
        }

        /// <summary>
        /// Host starts a new question with timer
        /// </summary>
        // Manual authorization check instead of [Authorize] attribute
        public async Task StartQuestion(string sessionCode, int questionId, int timerSeconds)
        {
            Console.WriteLine($"[QuizSessionHub] ===== START QUESTION =====");
            Console.WriteLine($"[QuizSessionHub] SessionCode: {sessionCode}");
            Console.WriteLine($"[QuizSessionHub] QuestionId: {questionId}");
            Console.WriteLine($"[QuizSessionHub] TimerSeconds: {timerSeconds}");
            
            // ✅ UPDATE DATABASE WITH QUESTION START
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode);
            
            if (session != null)
            {
                session.CurrentQuestionId = questionId;
                session.CurrentQuestionStartTime = DateTime.UtcNow;
                session.TimerDurationSeconds = timerSeconds;
                await _context.SaveChangesAsync();
                
                Console.WriteLine($"[QuizSessionHub] ✅ Database updated:");
                Console.WriteLine($"  - CurrentQuestionId: {session.CurrentQuestionId}");
                Console.WriteLine($"  - CurrentQuestionStartTime: {session.CurrentQuestionStartTime}");
                Console.WriteLine($"  - TimerDurationSeconds: {session.TimerDurationSeconds}");
                Console.WriteLine($"  - Status: {session.Status}");
            }
            else
            {
                Console.WriteLine($"[QuizSessionHub] ❌ ERROR: Session not found for code {sessionCode}");
            }
            
            await Clients.Group(sessionCode).SendAsync("QuestionStarted", new
            {
                QuestionId = questionId,
                TimerSeconds = timerSeconds,
                Timestamp = DateTime.Now
            });
            
            Console.WriteLine($"[QuizSessionHub] ✅ Broadcasted QuestionStarted event to group {sessionCode}");
        }

        /// <summary>
        /// Host toggles leaderboard visibility for participants
        /// </summary>
        // Manual authorization check instead of [Authorize] attribute
        public async Task ToggleLeaderboard(string sessionCode, bool isVisible)
        {
            Console.WriteLine($"[QuizSessionHub] Host toggling leaderboard visibility to {isVisible} for session {sessionCode}");
            
            // Update database
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode && s.Status == "Active");
            
            if (session != null)
            {
                session.LeaderboardVisible = isVisible;
                await _context.SaveChangesAsync();
                Console.WriteLine($"[QuizSessionHub] Updated LeaderboardVisible to {isVisible} for session {sessionCode}");
            }
            
            await Clients.Group(sessionCode).SendAsync("LeaderboardVisibilityToggled", new
            {
                IsVisible = isVisible,
                Timestamp = DateTime.Now
            });

            // Notify host
            var hostGroupName = $"host-{sessionCode}";
            await Clients.Group(hostGroupName).SendAsync("LeaderboardToggled", isVisible);
        }

        /// <summary>
        /// Set whether to show leaderboard after each question
        /// </summary>
        public async Task SetShowLeaderboardAfterQuestion(string sessionCode, bool enabled)
        {
            Console.WriteLine($"[QuizSessionHub] ========== SetShowLeaderboardAfterQuestion ==========");
            Console.WriteLine($"[QuizSessionHub] SessionCode: {sessionCode}");
            Console.WriteLine($"[QuizSessionHub] Enabled: {enabled}");
            
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode);
            
            if (session == null)
            {
                Console.WriteLine($"[QuizSessionHub] ERROR: Session not found for code {sessionCode}");
                return;
            }
            
            Console.WriteLine($"[QuizSessionHub] Session found: ID={session.SessionId}, Status={session.Status}");
            Console.WriteLine($"[QuizSessionHub] Current value: ShowAfterQuestion={session.ShowLeaderboardAfterQuestion}");
            
            session.ShowLeaderboardAfterQuestion = enabled;
            
            // If enabling, disable end-only mode
            if (enabled)
                session.ShowLeaderboardAtEndOnly = false;
            
            await _context.SaveChangesAsync();
            Console.WriteLine($"[QuizSessionHub] ✅ Updated settings saved - AfterQuestion={enabled}, EndOnly={session.ShowLeaderboardAtEndOnly}");
            Console.WriteLine($"[QuizSessionHub] ====================================================");
            
            // Broadcast to all clients in the session (host lobby, content management, participants)
            await Clients.Group(sessionCode).SendAsync("LeaderboardSettingUpdated", new
            {
                ShowAfterQuestion = enabled,
                ShowAtEndOnly = session.ShowLeaderboardAtEndOnly
            });
        }

        /// <summary>
        /// Set whether to show leaderboard only at quiz end
        /// </summary>
        public async Task SetShowLeaderboardAtEndOnly(string sessionCode, bool enabled)
        {
            Console.WriteLine($"[QuizSessionHub] Setting ShowLeaderboardAtEndOnly to {enabled} for session {sessionCode}");
            
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode && s.Status == "Active");
            
            if (session != null)
            {
                session.ShowLeaderboardAtEndOnly = enabled;
                
                // If enabling, disable after-question mode
                if (enabled)
                    session.ShowLeaderboardAfterQuestion = false;
                
                await _context.SaveChangesAsync();
                Console.WriteLine($"[QuizSessionHub] Updated settings - AfterQuestion: {session.ShowLeaderboardAfterQuestion}, EndOnly: {enabled}");
                
                // Broadcast to all clients in the session (host lobby, content management, participants)
                await Clients.Group(sessionCode).SendAsync("LeaderboardSettingUpdated", new
                {
                    ShowAfterQuestion = session.ShowLeaderboardAfterQuestion,
                    ShowAtEndOnly = enabled
                });
            }
        }

        /// <summary>
        /// Set leaderboard display duration in seconds
        /// </summary>
        public async Task SetLeaderboardDisplayDuration(string sessionCode, int durationSeconds)
        {
            Console.WriteLine($"[QuizSessionHub] Setting LeaderboardDisplayDuration to {durationSeconds}s for session {sessionCode}");
            
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode);
            
            if (session != null)
            {
                // Clamp duration between 1 and 60 seconds
                if (durationSeconds < 1) durationSeconds = 1;
                if (durationSeconds > 60) durationSeconds = 60;
                
                // Update all leaderboard entries for this session
                var leaderboards = await _context.Leaderboards
                    .Where(l => l.QuizSessionId == session.SessionId)
                    .ToListAsync();
                
                foreach (var leaderboard in leaderboards)
                {
                    leaderboard.DisplayDuration = durationSeconds;
                }
                
                await _context.SaveChangesAsync();
                Console.WriteLine($"[QuizSessionHub] Updated LeaderboardDisplayDuration to {durationSeconds}s for {leaderboards.Count} leaderboard entries in session {session.SessionId}");
                
                // Broadcast the update to all clients in this session (host lobby, content management, participants)
                await Clients.Group(sessionCode).SendAsync("LeaderboardDurationUpdated", new
                {
                    SessionCode = sessionCode,
                    DurationSeconds = durationSeconds,
                    Timestamp = DateTime.Now
                });
            }
            else
            {
                Console.WriteLine($"[QuizSessionHub] WARNING: Session not found for code {sessionCode}");
            }
        }

        /// <summary>
        /// Show leaderboard after a specific question completes
        /// </summary>
        public async Task ShowLeaderboardAfterQuestion(string sessionCode, int questionId, int displayDurationSeconds = 5)
        {
            Console.WriteLine($"[QuizSessionHub] ========== ShowLeaderboardAfterQuestion CALLED ==========");
            Console.WriteLine($"[QuizSessionHub] SessionCode: {sessionCode}");
            Console.WriteLine($"[QuizSessionHub] QuestionId: {questionId}");
            Console.WriteLine($"[QuizSessionHub] DisplayDuration (parameter): {displayDurationSeconds}s");
            
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode);
            
            if (session == null)
            {
                Console.WriteLine($"[QuizSessionHub] ERROR: Session not found for code {sessionCode}!");
                return;
            }
            
            Console.WriteLine($"[QuizSessionHub] Session found: ID={session.SessionId}");
            
            // ✅ REMOVED CHECK: When host manually clicks "View Leaderboard", 
            // always broadcast regardless of ShowLeaderboardAfterQuestion setting
            // This allows manual control in both Auto and Manual modes
            
            // Get stored display duration from database (use first leaderboard entry as reference)
            var storedDuration = await _context.Leaderboards
                .Where(l => l.QuizSessionId == session.SessionId)
                .Select(l => l.DisplayDuration)
                .FirstOrDefaultAsync();
            
            // Use stored duration if available, otherwise use parameter or default
            int actualDuration = storedDuration > 0 ? storedDuration : displayDurationSeconds;
            Console.WriteLine($"[QuizSessionHub] Using DisplayDuration: {actualDuration}s (stored: {storedDuration}, param: {displayDurationSeconds})");
            
            // Get current leaderboard
            Console.WriteLine($"[QuizSessionHub] Fetching leaderboard for session {session.SessionId}...");
            var leaderboard = await _leaderboardService.GetLeaderboardAsync(session.SessionId);
            Console.WriteLine($"[QuizSessionHub] Leaderboard fetched: {leaderboard.TotalParticipants} participants, {leaderboard.Rankings.Count} rankings");
            
            // Send to all participants with display duration
            await Clients.Group(sessionCode).SendAsync("ShowLeaderboardAfterQuestion", new
            {
                SessionCode = sessionCode,
                QuestionId = questionId,
                Leaderboard = leaderboard,
                DisplayDurationSeconds = actualDuration,
                Timestamp = DateTime.Now
            });
            
            Console.WriteLine($"[QuizSessionHub] ✅ Leaderboard broadcast complete for question {questionId} with duration {actualDuration}s");
            Console.WriteLine($"[QuizSessionHub] ==================================================");
        }

        /// <summary>
        /// Show final leaderboard at quiz end
        /// </summary>
        public async Task ShowLeaderboardAtEnd(string sessionCode)
        {
            Console.WriteLine($"[QuizSessionHub] ========== ShowLeaderboardAtEnd CALLED ==========");
            Console.WriteLine($"[QuizSessionHub] SessionCode: {sessionCode}");
            
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode);
            
            if (session == null)
            {
                Console.WriteLine($"[QuizSessionHub] ERROR: Session not found: {sessionCode}");
                return;
            }
            
            Console.WriteLine($"[QuizSessionHub] Session found: ID={session.SessionId}");
            
            // Get final leaderboard
            Console.WriteLine($"[QuizSessionHub] Fetching final leaderboard for session {session.SessionId}...");
            var leaderboard = await _leaderboardService.GetLeaderboardAsync(session.SessionId);
            Console.WriteLine($"[QuizSessionHub] Final leaderboard fetched: {leaderboard.TotalParticipants} participants, {leaderboard.Rankings.Count} rankings");
            
            // Send to all participants
            await Clients.Group(sessionCode).SendAsync("ShowLeaderboardAtEnd", new
            {
                SessionCode = sessionCode,
                Leaderboard = leaderboard,
                Final = true,
                Timestamp = DateTime.Now
            });
            
            Console.WriteLine($"[QuizSessionHub] Final leaderboard sent to all participants");
        }

        /// <summary>
        /// Host manually ends the quiz session
        /// </summary>
        public async Task ManualEnd(string sessionCode)
        {
            Console.WriteLine($"[QuizSessionHub] Host manually ending session {sessionCode}");

            // Update database: get the MOST RECENT session with this code (regardless of status)
            // This ensures we complete the current session even if status wasn't updated yet
            var session = await _context.QuizSessions
                .Include(s => s.Quiz)
                .Where(s => s.SessionCode == sessionCode)
                .OrderByDescending(s => s.SessionId)
                .FirstOrDefaultAsync();
            
            if (session != null)
            {
                // Only complete if not already completed
                if (session.Status != "Completed")
                {
                    session.EndedAt = DateTime.Now;
                    session.Status = "Completed";
                    
                    Console.WriteLine($"[QuizSessionHub] Completing SessionId {session.SessionId} for code {sessionCode}");
                    
                    // Also update Quiz status
                    if (session.Quiz != null)
                    {
                        session.Quiz.Status = "Completed";
                        Console.WriteLine($"[QuizSessionHub] Updated Quiz {session.QuizId} status to Completed");
                    }
                    
                    await _context.SaveChangesAsync();
                    Console.WriteLine($"[QuizSessionHub] Session {session.SessionId} (code: {sessionCode}) marked as Completed with EndedAt: {session.EndedAt:yyyy-MM-dd HH:mm:ss}");
                }
                else
                {
                    Console.WriteLine($"[QuizSessionHub] Session {session.SessionId} already completed, skipping");
                }
            }
            else
            {
                Console.WriteLine($"[QuizSessionHub] WARNING: No session found for code {sessionCode}");
            }

            // Notify all participants that quiz has ended
            Console.WriteLine($"[QuizSessionHub] Sending QuizEnded event to group: {sessionCode}");
            var quizEndedData = new
            {
                SessionCode = sessionCode,
                EndedAt = DateTime.Now,
                Message = "Quiz has been ended by the host"
            };
            
            await Clients.Group(sessionCode).SendAsync("QuizEnded", quizEndedData);
            Console.WriteLine($"[QuizSessionHub] QuizEnded event sent to all participants in group {sessionCode}");

            // Notify host
            var hostGroupName = $"host-{sessionCode}";
            await Clients.Group(hostGroupName).SendAsync("QuizEndedConfirmation", new
            {
                SessionCode = sessionCode,
                Status = "Completed"
            });
            Console.WriteLine($"[QuizSessionHub] QuizEndedConfirmation sent to host group {hostGroupName}");
        }

        /// <summary>
        /// Real-time submission progress update to host
        /// </summary>
        public async Task UpdateSubmissionProgress(string sessionCode, int totalParticipants, int submittedCount)
        {
            var hostGroupName = $"host-{sessionCode}";
            await Clients.Group(hostGroupName).SendAsync("SubmissionProgressUpdate", new
            {
                TotalParticipants = totalParticipants,
                SubmittedCount = submittedCount,
                Percentage = totalParticipants > 0 ? (double)submittedCount / totalParticipants * 100 : 0,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Update live timer for host
        /// </summary>
        public async Task UpdateLiveTimer(string sessionCode, int remainingSeconds, int questionId)
        {
            var hostGroupName = $"host-{sessionCode}";
            await Clients.Group(hostGroupName).SendAsync("LiveTimerUpdate", new
            {
                QuestionId = questionId,
                RemainingSeconds = remainingSeconds,
                Timestamp = DateTime.Now
            });
        }

        // ============================================================
        // SURVEY AND POLL SPECIFIC METHODS
        // ============================================================

        /// <summary>
        /// Send survey question to participant
        /// </summary>
        public async Task SendSurveyQuestion(string sessionCode, int surveyQuestionId, int questionNumber)
        {
            Console.WriteLine($"[QuizSessionHub] Sending survey question {questionNumber} to session {sessionCode}");
            
            await Clients.Group(sessionCode).SendAsync("ReceiveSurveyQuestion", new
            {
                SurveyQuestionId = surveyQuestionId,
                QuestionNumber = questionNumber,
                ServerTimeUtc = DateTime.UtcNow,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Notify all participants that survey answer was submitted
        /// </summary>
        public async Task NotifySurveyAnswerSubmitted(string sessionCode, int participantId, int surveyQuestionId)
        {
            var hostGroupName = $"host-{sessionCode}";
            await Clients.Group(hostGroupName).SendAsync("SurveyAnswerSubmitted", new
            {
                ParticipantId = participantId,
                SurveyQuestionId = surveyQuestionId,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Broadcast survey results to all participants
        /// </summary>
        public async Task BroadcastSurveyResults(string sessionCode, object surveyResults)
        {
            Console.WriteLine($"[QuizSessionHub] Broadcasting survey results for session {sessionCode}");
            
            await Clients.Group(sessionCode).SendAsync("SurveyResultsReceived", new
            {
                Results = surveyResults,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Send poll question to participant
        /// </summary>
        public async Task SendPollQuestion(string sessionCode, int pollId, int questionNumber)
        {
            Console.WriteLine($"[QuizSessionHub] Sending poll question {questionNumber} to session {sessionCode}");
            
            await Clients.Group(sessionCode).SendAsync("ReceivePollQuestion", new
            {
                PollId = pollId,
                QuestionNumber = questionNumber,
                ServerTimeUtc = DateTime.UtcNow,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Notify all participants when a vote is submitted on poll
        /// </summary>
        public async Task NotifyPollVoteSubmitted(string sessionCode, int participantId, int pollId, int optionId)
        {
            var hostGroupName = $"host-{sessionCode}";
            await Clients.Group(hostGroupName).SendAsync("PollVoteSubmitted", new
            {
                ParticipantId = participantId,
                PollId = pollId,
                OptionId = optionId,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Broadcast live poll results
        /// </summary>
        public async Task BroadcastPollResults(string sessionCode, object pollResults)
        {
            Console.WriteLine($"[QuizSessionHub] Broadcasting poll results for session {sessionCode}");
            
            await Clients.Group(sessionCode).SendAsync("PollResultsReceived", new
            {
                Results = pollResults,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Update host on survey progress (participants completed)
        /// </summary>
        public async Task UpdateSurveyProgress(string sessionCode, int totalParticipants, int completedParticipants)
        {
            var hostGroupName = $"host-{sessionCode}";
            await Clients.Group(hostGroupName).SendAsync("SurveyProgressUpdated", new
            {
                TotalParticipants = totalParticipants,
                CompletedParticipants = completedParticipants,
                Percentage = totalParticipants > 0 ? (completedParticipants / (decimal)totalParticipants) * 100 : 0,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// Update host on poll voting progress
        /// </summary>
        public async Task UpdatePollProgress(string sessionCode, int totalParticipants, int votingParticipants)
        {
            var hostGroupName = $"host-{sessionCode}";
            await Clients.Group(hostGroupName).SendAsync("PollProgressUpdated", new
            {
                TotalParticipants = totalParticipants,
                VotingParticipants = votingParticipants,
                Percentage = totalParticipants > 0 ? (votingParticipants / (decimal)totalParticipants) * 100 : 0,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// End survey session
        /// </summary>
        public async Task EndSurveySession(string sessionCode)
        {
            Console.WriteLine($"[QuizSessionHub] Ending survey session {sessionCode}");
            
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode && s.Status == "Active");
            
            if (session != null)
            {
                session.EndedAt = DateTime.Now;
                session.Status = "Completed";
                await _context.SaveChangesAsync();
            }
            
            await Clients.Group(sessionCode).SendAsync("SurveySessionEnded", new
            {
                SessionCode = sessionCode,
                Timestamp = DateTime.Now
            });
        }

        /// <summary>
        /// End poll session
        /// </summary>
        public async Task EndPollSession(string sessionCode)
        {
            Console.WriteLine($"[QuizSessionHub] Ending poll session {sessionCode}");
            
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionCode == sessionCode && s.Status == "Active");
            
            if (session != null)
            {
                session.EndedAt = DateTime.Now;
                session.Status = "Completed";
                await _context.SaveChangesAsync();
            }
            
            await Clients.Group(sessionCode).SendAsync("PollSessionEnded", new
            {
                SessionCode = sessionCode,
                Timestamp = DateTime.Now
            });
        }

        // ===== NEW INTERACTIVE-STYLE SIGNALR METHODS =====

        /// <summary>
        /// Broadcast top-N leaderboard to all participants
        /// </summary>
        public async Task BroadcastTopNLeaderboard(int sessionId, int topN = 5)
        {
            try
            {
                var topLeaderboard = await _leaderboardService.GetTopNLeaderboardAsync(sessionId, topN);
                var session = await _context.QuizSessions.FindAsync(sessionId);
                
                if (session?.SessionCode != null)
                {
                    var payload = new { data = topLeaderboard, isManualMode = !session.AutoModeEnabled };
                    await Clients.Group(session.SessionCode).SendAsync("LeaderboardUpdateTopN", payload);
                    Console.WriteLine($"[QuizSessionHub] Broadcasted Top-{topN} leaderboard for session {session.SessionCode}, Mode: {(session.AutoModeEnabled ? "AUTO" : "MANUAL")}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[QuizSessionHub] Error broadcasting top-N leaderboard: {ex.Message}");
            }
        }

        /// <summary>
        /// Broadcast podium (top 3) at quiz end
        /// </summary>
        public async Task BroadcastPodium(int sessionId)
        {
            try
            {
                var podium = await _leaderboardService.GetFinalPodiumAsync(sessionId);
                var session = await _context.QuizSessions.FindAsync(sessionId);
                
                if (session?.SessionCode != null)
                {
                    await Clients.Group(session.SessionCode).SendAsync("ShowPodium", podium);
                    Console.WriteLine($"[QuizSessionHub] Broadcasted podium for session {session.SessionCode}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[QuizSessionHub] Error broadcasting podium: {ex.Message}");
            }
        }

        /// <summary>
        /// Broadcast progressive leaderboard with streak bonuses
        /// </summary>
        public async Task BroadcastProgressiveLeaderboard(int sessionId)
        {
            try
            {
                var progressive = await _leaderboardService.GetProgressiveLeaderboardAsync(sessionId);
                var session = await _context.QuizSessions.FindAsync(sessionId);
                
                if (session?.SessionCode != null)
                {
                    var payload = new { data = progressive, isManualMode = !session.AutoModeEnabled };
                    await Clients.Group(session.SessionCode).SendAsync("LeaderboardUpdateProgressive", payload);
                    Console.WriteLine($"[QuizSessionHub] Broadcasted progressive leaderboard for session {session.SessionCode}, Mode: {(session.AutoModeEnabled ? "AUTO" : "MANUAL")}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[QuizSessionHub] Error broadcasting progressive leaderboard: {ex.Message}");
            }
        }

        /// <summary>
        /// Broadcast category-based leaderboard
        /// </summary>
        public async Task BroadcastCategoryLeaderboard(int sessionId)
        {
            try
            {
                var category = await _leaderboardService.GetCategoryLeaderboardAsync(sessionId);
                var session = await _context.QuizSessions.FindAsync(sessionId);
                
                if (session?.SessionCode != null)
                {
                    var payload = new { data = category, isManualMode = !session.AutoModeEnabled };
                    await Clients.Group(session.SessionCode).SendAsync("LeaderboardUpdateCategory", payload);
                    Console.WriteLine($"[QuizSessionHub] Broadcasted category leaderboard for session {session.SessionCode}, Mode: {(session.AutoModeEnabled ? "AUTO" : "MANUAL")}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[QuizSessionHub] Error broadcasting category leaderboard: {ex.Message}");
            }
        }

        /// <summary>
        /// Broadcast option bar graph counts for a question
        /// </summary>
        public async Task BroadcastOptionCounts(int sessionId, int questionId)
        {
            try
            {
                var optionCounts = await _leaderboardService.GetOptionCountsAsync(questionId, sessionId);
                var session = await _context.QuizSessions.FindAsync(sessionId);
                
                if (session?.SessionCode != null)
                {
                    var payload = new { data = optionCounts, isManualMode = !session.AutoModeEnabled };
                    await Clients.Group(session.SessionCode).SendAsync("OptionCountsUpdate", payload);
                    Console.WriteLine($"[QuizSessionHub] Broadcasted option counts for question {questionId} in session {session.SessionCode}, Mode: {(session.AutoModeEnabled ? "AUTO" : "MANUAL")}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[QuizSessionHub] Error broadcasting option counts: {ex.Message}");
            }
        }

        /// <summary>
        /// Broadcast personal rank to a specific participant (not to all)
        /// </summary>
        public async Task BroadcastPersonalRank(int sessionId, string participantId)
        {
            try
            {
                // Parse participantId from string to int
                if (!int.TryParse(participantId, out int participantIdInt))
                {
                    Console.WriteLine($"[QuizSessionHub] Invalid participantId format: {participantId}");
                    return;
                }

                // Get participant's rank data
                var participantRank = await _leaderboardService.GetParticipantRankAsync(sessionId, participantIdInt);
                if (participantRank == null)
                {
                    Console.WriteLine($"[QuizSessionHub] Participant {participantId} not found in leaderboard for session {sessionId}");
                    return;
                }

                // Get total participants
                var totalParticipants = await _leaderboardService.GetTotalParticipantsAsync(sessionId);

                // Get streak data
                var participantIdStr = participantIdInt.ToString();
                var leaderboardEntry = await _context.Leaderboards
                    .Where(l => l.QuizSessionId == sessionId && l.ParticipantId == participantIdStr)
                    .FirstOrDefaultAsync();

                // Build PersonalRankDto
                var personalRank = new PersonalRankDto
                {
                    ParticipantId = participantRank.ParticipantId,
                    ParticipantName = participantRank.ParticipantName,
                    Rank = participantRank.Rank,
                    TotalParticipants = totalParticipants,
                    Score = participantRank.Score,
                    CorrectAnswers = participantRank.CorrectAnswers,
                    TotalQuestions = participantRank.TotalQuestions,
                    CurrentStreak = leaderboardEntry?.CurrentStreak ?? 0,
                    BestStreak = leaderboardEntry?.BestStreak ?? 0,
                    StreakBonus = leaderboardEntry?.StreakBonus ?? 0,
                    AverageSpeedMs = participantRank.TotalQuestions > 0 ? participantRank.TotalTimeInMs / participantRank.TotalQuestions : 0
                };

                // Get session code to send to specific participant in that group
                var session = await _context.QuizSessions.FindAsync(sessionId);
                if (session?.SessionCode != null)
                {
                    // Send to all clients in the session group (they'll filter by participantId on client side)
                    await Clients.Group(session.SessionCode).SendAsync("LeaderboardUpdatePersonalRank", personalRank);
                    Console.WriteLine($"[QuizSessionHub] Broadcasted personal rank for participant {participantId} in session {session.SessionCode}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[QuizSessionHub] Error broadcasting personal rank: {ex.Message}");
            }
        }

        /// <summary>
        /// Broadcast personal ranks to ALL participants in a session
        /// Used after question ends to show each participant their own rank
        /// </summary>
        public async Task BroadcastAllPersonalRanks(int sessionId)
        {
            try
            {
                Console.WriteLine($"[QuizSessionHub] Broadcasting personal ranks for all participants in session {sessionId}");

                // Get all participants in this session
                var allParticipants = await _context.Leaderboards
                    .Where(l => l.QuizSessionId == sessionId)
                    .Select(l => l.ParticipantId)
                    .ToListAsync();

                if (allParticipants.Count == 0)
                {
                    Console.WriteLine($"[QuizSessionHub] No participants found in session {sessionId}");
                    return;
                }

                // Get total participants count once
                var totalParticipants = allParticipants.Count;
                var session = await _context.QuizSessions.FindAsync(sessionId);
                
                if (session?.SessionCode == null)
                {
                    Console.WriteLine($"[QuizSessionHub] Session {sessionId} not found or has no session code");
                    return;
                }

                // Broadcast personal rank for each participant
                foreach (var participantId in allParticipants)
                {
                    if (!int.TryParse(participantId, out int participantIdInt))
                    {
                        Console.WriteLine($"[QuizSessionHub] Invalid participantId format in list: {participantId}");
                        continue;
                    }

                    var participantRank = await _leaderboardService.GetParticipantRankAsync(sessionId, participantIdInt);
                    if (participantRank == null) continue;

                    var participantIdStr = participantIdInt.ToString();
                    var leaderboardEntry = await _context.Leaderboards
                        .Where(l => l.QuizSessionId == sessionId && l.ParticipantId == participantIdStr)
                        .FirstOrDefaultAsync();

                    var personalRank = new PersonalRankDto
                    {
                        ParticipantId = participantRank.ParticipantId,
                        ParticipantName = participantRank.ParticipantName,
                        Rank = participantRank.Rank,
                        TotalParticipants = totalParticipants,
                        Score = participantRank.Score,
                        CorrectAnswers = participantRank.CorrectAnswers,
                        TotalQuestions = participantRank.TotalQuestions,
                        CurrentStreak = leaderboardEntry?.CurrentStreak ?? 0,
                        BestStreak = leaderboardEntry?.BestStreak ?? 0,
                        StreakBonus = leaderboardEntry?.StreakBonus ?? 0,
                        AverageSpeedMs = participantRank.TotalQuestions > 0 ? participantRank.TotalTimeInMs / participantRank.TotalQuestions : 0
                    };

                    // Broadcast to all (clients will filter by their participantId)
                    await Clients.Group(session.SessionCode).SendAsync("PersonalRankUpdate", personalRank);
                }

                Console.WriteLine($"[QuizSessionHub] Successfully broadcasted personal ranks for {allParticipants.Count} participants");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[QuizSessionHub] Error broadcasting all personal ranks: {ex.Message}");
            }
        }
    }
}
