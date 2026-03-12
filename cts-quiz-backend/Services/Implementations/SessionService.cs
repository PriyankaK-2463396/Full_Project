using System;
using System.Linq;
using System.Threading.Tasks;
using cts_quiz_backend.Models;
using cts_quiz_backend.Data;
using cts_quiz_backend.DTOs.Session;
using cts_quiz_backend.DTOs.Participant;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using cts_quiz_backend.Hubs;
using cts_quiz_backend.Dtos.Leaderboard;

namespace cts_quiz_backend.Services.Implementations
{
    public class SessionService : ISessionService
    {
        private readonly QuizDbContext _context;
        private readonly IQuizService _quizService;
        private readonly IHubContext<QuizSessionHub> _hubContext;
        private readonly ILeaderboardService _leaderboardService;

        public SessionService(QuizDbContext context, IQuizService quizService, IHubContext<QuizSessionHub> hubContext, ILeaderboardService leaderboardService)
        {
            _context = context;
            _quizService = quizService;
            _hubContext = hubContext;
            _leaderboardService = leaderboardService;
        }

        public async Task<SessionResponseDto> StartSessionAsync(CreateSessionDto createSessionDto)
        {
            // ✅ Step 1: Create a QuizSession first
            var quizSession = new QuizSession
            {
                QuizId = createSessionDto.QuizId,
                SessionCode = GenerateSessionCode(),
                StartedAt = DateTime.Now,
                Status = "Active",
                HostId = createSessionDto.UserId?.ToString()
            };

            _context.QuizSessions.Add(quizSession);
            await _context.SaveChangesAsync();

            // ✅ Step 2: Create participant linked to session
            var participant = new Participant
            {
                SessionId = quizSession.SessionId,
                Nickname = createSessionDto.ParticipantName,
                EmployeeId = createSessionDto.UserId?.ToString(),
                JoinedAt = DateTime.Now
            };

            _context.Participants.Add(participant);
            await _context.SaveChangesAsync();

            return new SessionResponseDto
            {
                SessionId = quizSession.SessionId,
                QuizId = createSessionDto.QuizId, // ✅ FIXED: QuizId is not nullable, so no need for ??
                UserId = createSessionDto.UserId,
                ParticipantName = createSessionDto.ParticipantName,
                StartTime = quizSession.StartedAt,
                Status = "Active"
            };
        }

        public async Task<SessionResponseDto?> GetSessionByIdAsync(int sessionId)
        {
            var session = await _context.QuizSessions
                .Include(s => s.Participants)
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null) return null;

            var participant = session.Participants.FirstOrDefault();

            return new SessionResponseDto
            {
                SessionId = session.SessionId,
                QuizId = session.QuizId ?? 0, // This is correct because QuizId is nullable
                ParticipantName = participant?.Nickname,
                StartTime = session.StartedAt,
                EndTime = session.EndedAt,
                Score = participant?.TotalScore,
                Status = session.Status
            };
        }

        public async Task SubmitAnswerAsync(SubmitAnswerDto submitAnswerDto)
        {
            var option = await _context.Options.FindAsync(submitAnswerDto.SelectedOptionId);

            var participant = await _context.Participants
                .FirstOrDefaultAsync(p => p.SessionId == submitAnswerDto.SessionId);

            if (participant == null)
                throw new InvalidOperationException("Participant not found for this session");

            var response = new Response
            {
                ParticipantId = participant.ParticipantId,
                QuestionId = submitAnswerDto.QuestionId,
                OptionId = submitAnswerDto.SelectedOptionId,
                IsCorrect = option?.IsCorrect,
                SubmittedAt = DateTime.Now
            };

            _context.Responses.Add(response);
            await _context.SaveChangesAsync();
        }

        public async Task<SessionResultDto?> CompleteSessionAsync(int sessionId)
        {
            var session = await _context.QuizSessions
                .Include(s => s.Participants)
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null) return null;

            var participant = session.Participants.FirstOrDefault();
            if (participant == null) return null;

            var responses = await _context.Responses
                .Where(r => r.ParticipantId == participant.ParticipantId)
                .ToListAsync();

            var totalQuestions = responses.Count;
            var correctAnswers = responses.Count(r => r.IsCorrect == true);
            var score = correctAnswers; // 1 point per correct answer

            participant.TotalScore = score;
            session.Status = "Completed";
            session.EndedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            var duration = session.EndedAt.HasValue && session.StartedAt.HasValue
                ? session.EndedAt.Value - session.StartedAt.Value
                : TimeSpan.Zero;

            return new SessionResultDto
            {
                SessionId = sessionId,
                TotalQuestions = totalQuestions,
                CorrectAnswers = correctAnswers,
                Score = score,
                Passed = score >= 60,
                Duration = duration
            };
        }

        private string GenerateSessionCode()
        {
            return $"QS{DateTime.Now:yyyyMMddHHmmss}{new Random().Next(1000, 9999)}";
        }

        private string GenerateSessionCode(string type, string? name = null)
        {
            var date = DateTime.Now;
            var random = new Random().Next(1000, 9999);
            
            if (!string.IsNullOrEmpty(name) && type.ToUpper() == "QUIZ")
            {
                // Format: Quiz_NAME_DD_MM_YYYY_AXXXX
                var cleanName = name.Replace(" ", "_").ToUpper();
                return $"Quiz_{cleanName}_{date:dd_MM_yyyy}_A{random:D4}";
            }
            else if (type.ToUpper() == "SURVEY")
            {
                // Format: Survey_DD_MM_YYYY_SXXXX
                return $"Survey_{date:dd_MM_yyyy}_S{random:D4}";
            }
            else if (type.ToUpper() == "POLL")
            {
                // Format: Poll_DD_MM_YYYY_PXXXX
                return $"Poll_{date:dd_MM_yyyy}_P{random:D4}";
            }
            else
            {
                // Default format for other types
                return $"{type.ToUpper()}{date:yyyyMMddHHmmss}{random}";
            }
        }

        public async Task<QuizSessionResponseDto> CreateQuizSessionAsync(CreateQuizSessionDto createQuizSessionDto)
        {
            try
            {
                // Convert UTC times to local time if provided
                // Don't default to DateTime.Now - let it be null until host actually starts the quiz
                DateTime? startedAt = createQuizSessionDto.StartedAt?.ToLocalTime();
                DateTime? endedAt = createQuizSessionDto.EndedAt?.ToLocalTime();

                Console.WriteLine("========================================");
                Console.WriteLine($"[CreateQuizSession] Starting for QuizId: {createQuizSessionDto.QuizId}");
                Console.WriteLine($"[CreateQuizSession] SessionCode: {createQuizSessionDto.SessionCode}");
                Console.WriteLine($"[CreateQuizSession] HostId: {createQuizSessionDto.HostId}");

                // ✅ VALIDATE: Check if Quiz exists before creating session (only if QuizId is provided)
                if (createQuizSessionDto.QuizId.HasValue && createQuizSessionDto.QuizId.Value > 0)
                {
                    var quizExists = await _context.Quizes.AnyAsync(q => q.QuizId == createQuizSessionDto.QuizId.Value);
                    Console.WriteLine($"[CreateQuizSession] Quiz {createQuizSessionDto.QuizId} exists: {quizExists}");
                    
                    if (!quizExists)
                    {
                        throw new InvalidOperationException($"Quiz with ID {createQuizSessionDto.QuizId} does not exist. Cannot create session.");
                    }
                }
                else
                {
                    Console.WriteLine($"[CreateQuizSession] No QuizId provided - creating session for Survey/Poll");
                }

                // Check ALL existing sessions for debugging
                var allSessions = await _context.QuizSessions.AsNoTracking().ToListAsync();
                Console.WriteLine($"[CreateQuizSession] Total sessions in database: {allSessions.Count}");
            foreach (var s in allSessions)
            {
                Console.WriteLine($"  - SessionId: {s.SessionId}, QuizId: {s.QuizId}, Status: {s.Status}, Code: {s.SessionCode}");
            }

            // Check if an ACTIVE session for this specific QuizId already exists
            // For surveys (QuizId = null), we allow multiple active sessions
            QuizSession? existingActiveSession = null;
            
            if (createQuizSessionDto.QuizId.HasValue)
            {
                existingActiveSession = await _context.QuizSessions
                    .FirstOrDefaultAsync(s => s.QuizId == createQuizSessionDto.QuizId 
                                           && s.Status == "Active");
                Console.WriteLine($"[CreateQuizSession] Existing ACTIVE session for Quiz {createQuizSessionDto.QuizId} found: {existingActiveSession != null}");
            }
            else
            {
                Console.WriteLine($"[CreateQuizSession] Survey session - allowing multiple active sessions");
            }
            
            if (existingActiveSession != null)
            {
                // Auto-complete the existing active session to allow republishing
                Console.WriteLine($"[CreateQuizSession] Auto-completing existing active session {existingActiveSession.SessionId} for republish");
                existingActiveSession.Status = "Completed";
                existingActiveSession.EndedAt = DateTime.Now; // Mark when it was completed
                await _context.SaveChangesAsync();
                Console.WriteLine($"[CreateQuizSession] Existing session {existingActiveSession.SessionId} marked as Completed");
                
                // Detach the completed session to avoid tracking conflicts
                _context.Entry(existingActiveSession).State = EntityState.Detached;
            }

            // Mark any old Completed/Draft sessions as archived by adding a note
            // This allows multiple session history (only for quiz sessions, not surveys)
            if (createQuizSessionDto.QuizId.HasValue)
            {
                var oldSessions = await _context.QuizSessions
                    .AsNoTracking()  // ✅ Don't track the query result
                    .Where(s => s.QuizId == createQuizSessionDto.QuizId && s.Status != "Active")
                    .ToListAsync();
                
                Console.WriteLine($"[CreateQuizSession] Found {oldSessions.Count} old sessions for Quiz {createQuizSessionDto.QuizId} - these will remain as history");
            }
            
            // Create a new QuizSession
            string sessionCode;
            if (!string.IsNullOrEmpty(createQuizSessionDto.SessionCode))
            {
                sessionCode = createQuizSessionDto.SessionCode;
            }
            else
            {
                // Generate appropriate session code based on type
                if (createQuizSessionDto.QuizId.HasValue)
                {
                    // For quiz sessions, try to get quiz name
                    var quiz = await _context.Quizes.AsNoTracking().FirstOrDefaultAsync(q => q.QuizId == createQuizSessionDto.QuizId.Value);
                    sessionCode = GenerateSessionCode("QUIZ", quiz?.QuizName);
                }
                else
                {
                    // For survey/poll sessions, use generic format for now
                    sessionCode = GenerateSessionCode();
                }
            }
            
            var quizSession = new QuizSession
            {
                QuizId = createQuizSessionDto.QuizId,
                HostId = createQuizSessionDto.HostId,
                SessionCode = sessionCode,
                StartedAt = startedAt,
                EndedAt = endedAt,
                Status = createQuizSessionDto.Status ?? "Active"
            };

            Console.WriteLine($"[CreateQuizSession] Adding new session to context...");
            _context.QuizSessions.Add(quizSession);
            
            Console.WriteLine($"[CreateQuizSession] Calling SaveChangesAsync...");
            
            try
            {
                var savedCount = await _context.SaveChangesAsync();
                Console.WriteLine($"[CreateQuizSession] SaveChanges completed. Rows affected: {savedCount}");
                Console.WriteLine($"[CreateQuizSession] Generated SessionId: {quizSession.SessionId}");
            }
            catch (Exception saveEx)
            {
                Console.WriteLine($"[CreateQuizSession] SaveChanges FAILED:");
                Console.WriteLine($"  Error: {saveEx.Message}");
                Console.WriteLine($"  InnerException: {saveEx.InnerException?.Message}");
                Console.WriteLine($"  StackTrace: {saveEx.StackTrace}");
                
                // Check if it's a foreign key constraint error
                if (saveEx.InnerException?.Message?.Contains("foreign key constraint") == true ||
                    saveEx.InnerException?.Message?.Contains("REFERENCE constraint") == true)
                {
                    throw new InvalidOperationException($"Failed to create session: Invalid QuizId {createQuizSessionDto.QuizId}. The Quiz may not exist or may be in an invalid state.", saveEx);
                }
                
                throw new InvalidOperationException($"Database error while creating session: {saveEx.Message}", saveEx);
            }

            if (quizSession.SessionId == 0)
            {
                Console.WriteLine($"[CreateQuizSession] ERROR: SessionId is still 0 after SaveChanges!");
                throw new Exception("Failed to generate SessionId - database identity column may not be configured correctly");
            }

            // CRITICAL: Create SessionQuestions to link quiz questions to this session
            if (createQuizSessionDto.QuizId.HasValue && createQuizSessionDto.QuizId.Value > 0)
            {
                var quizQuestions = await _context.Questions
                    .Where(q => q.QuizId == createQuizSessionDto.QuizId.Value)
                    .OrderBy(q => q.QuestionId)
                    .ToListAsync();
                
                Console.WriteLine($"[CreateQuizSession] Found {quizQuestions.Count} questions for QuizId {createQuizSessionDto.QuizId}");
                
                foreach (var question in quizQuestions)
                {
                    var sessionQuestion = new SessionQuestion
                    {
                        SessionId = quizSession.SessionId,
                        QuestionId = question.QuestionId,
                        Status = "Pending"
                    };
                    _context.SessionQuestions.Add(sessionQuestion);
                }
                
                await _context.SaveChangesAsync();
                Console.WriteLine($"[CreateQuizSession] Created {quizQuestions.Count} SessionQuestions for session {quizSession.SessionId}");
                
                // Initialize first question fields if start time is immediate (within 5 seconds from now)
                if (quizSession.StartedAt.HasValue && quizQuestions.Count > 0)
                {
                    // Compare local time to local time (StartedAt is stored as local time)
                    var timeDiff = (quizSession.StartedAt.Value - DateTime.Now).TotalSeconds;
                    Console.WriteLine($"[CreateQuizSession] StartedAt (Local): {quizSession.StartedAt}");
                    Console.WriteLine($"[CreateQuizSession] Now (Local): {DateTime.Now}");
                    Console.WriteLine($"[CreateQuizSession] Time difference to start: {timeDiff} seconds");
                    
                    // If start time is in the past or within next 5 seconds, initialize immediately
                    if (timeDiff <= 5)
                    {
                        var firstQuestion = quizQuestions.First();
                        quizSession.CurrentQuestionId = firstQuestion.QuestionId;
                        quizSession.CurrentQuestionStartTime = DateTime.UtcNow;
                        quizSession.TimerDurationSeconds = firstQuestion.TimerSeconds;
                        
                        await _context.SaveChangesAsync();
                        
                        Console.WriteLine($"[CreateQuizSession] IMMEDIATE START - Initialized first question:");
                        Console.WriteLine($"  - CurrentQuestionId: {quizSession.CurrentQuestionId}");
                        Console.WriteLine($"  - CurrentQuestionStartTime: {quizSession.CurrentQuestionStartTime}");
                        Console.WriteLine($"  - TimerDurationSeconds: {quizSession.TimerDurationSeconds}");
                        
                        // Broadcast QuizStarted event to all participants in the session
                        await _hubContext.Clients.Group(quizSession.SessionCode!)
                            .SendAsync("QuizStarted", quizSession.SessionCode);
                        Console.WriteLine($"[CreateQuizSession] Broadcasted QuizStarted event to session {quizSession.SessionCode}");
                        
                        // Broadcast initial LiveTimerUpdate
                        await _hubContext.Clients.Group(quizSession.SessionCode!)
                            .SendAsync("LiveTimerUpdate", new
                            {
                                QuestionId = quizSession.CurrentQuestionId,
                                RemainingSeconds = quizSession.TimerDurationSeconds,
                                TotalSeconds = quizSession.TimerDurationSeconds,
                                Timestamp = DateTime.UtcNow
                            });
                        Console.WriteLine($"[CreateQuizSession] Broadcasted initial LiveTimerUpdate to session {quizSession.SessionCode}");
                    }
                    else
                    {
                        Console.WriteLine($"[CreateQuizSession] SCHEDULED START - Will be initialized by background service at {quizSession.StartedAt}");
                    }
                }
            }

            // Update Quiz status to Active when session is created (only for quiz sessions, not surveys)
            if (createQuizSessionDto.QuizId.HasValue && createQuizSessionDto.QuizId.Value > 0)
            {
                await _quizService.UpdateQuizStatusAsync(createQuizSessionDto.QuizId.Value, "Active");
                Console.WriteLine($"[CreateQuizSession] Updated Quiz {createQuizSessionDto.QuizId} status to Active");
            }

            Console.WriteLine($"[CreateQuizSession] Successfully created session {quizSession.SessionId} for QuizId: {createQuizSessionDto.QuizId}");
            Console.WriteLine($"[CreateQuizSession] Session times - Start: {quizSession.StartedAt}, End: {quizSession.EndedAt}");

            return new QuizSessionResponseDto
            {
                SessionId = quizSession.SessionId,
                QuizId = quizSession.QuizId ?? 0,
                HostId = quizSession.HostId ?? string.Empty,
                SessionCode = quizSession.SessionCode ?? string.Empty,
                StartedAt = quizSession.StartedAt ?? DateTime.Now,
                EndedAt = quizSession.EndedAt,
                Status = quizSession.Status ?? "Active",
                AutoModeEnabled = quizSession.AutoModeEnabled,
                CurrentQuestionId = quizSession.CurrentQuestionId,
                CurrentQuestionStartTime = quizSession.CurrentQuestionStartTime,
                TimerDurationSeconds = quizSession.TimerDurationSeconds,
                ShowLeaderboardAfterQuestion = quizSession.ShowLeaderboardAfterQuestion,
                ShowLeaderboardAtEndOnly = quizSession.ShowLeaderboardAtEndOnly
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[CreateQuizSession] FATAL ERROR:");
            Console.WriteLine($"  Message: {ex.Message}");
            Console.WriteLine($"  InnerException: {ex.InnerException?.Message}");
            Console.WriteLine($"  StackTrace: {ex.StackTrace}");
            
            // Re-throw with more context
            throw new InvalidOperationException($"Failed to create quiz session for QuizId {createQuizSessionDto.QuizId}: {ex.Message}", ex);
        }
    }

        public async Task<QuizSessionResponseDto?> GetQuizSessionByCodeAsync(string sessionCode)
        {
            // Get the most recent ACTIVE session with this code, or the most recent session if none are active
            var session = await _context.QuizSessions
                .Where(s => s.SessionCode == sessionCode)
                .OrderByDescending(s => s.Status == "Active" ? 1 : 0)  // Active sessions first
                .ThenByDescending(s => s.SessionId)  // Then most recent (higher ID = newer)
                .FirstOrDefaultAsync();

            if (session == null) return null;

            return new QuizSessionResponseDto
            {
                SessionId = session.SessionId,
                QuizId = session.QuizId ?? 0,
                HostId = session.HostId ?? string.Empty,
                SessionCode = session.SessionCode ?? string.Empty,
                StartedAt = session.StartedAt ?? DateTime.Now,
                EndedAt = session.EndedAt,
                Status = session.Status ?? "Active",
                AutoModeEnabled = session.AutoModeEnabled,
                CurrentQuestionId = session.CurrentQuestionId,
                CurrentQuestionStartTime = session.CurrentQuestionStartTime,
                TimerDurationSeconds = session.TimerDurationSeconds,
                ShowLeaderboardAfterQuestion = session.ShowLeaderboardAfterQuestion,
                ShowLeaderboardAtEndOnly = session.ShowLeaderboardAtEndOnly
            };
        }

        public async Task<QuizSessionResponseDto> UpdateQuizSessionStatusAsync(int sessionId, string status)
        {
            var session = await _context.QuizSessions.FindAsync(sessionId);
            
            if (session == null)
                throw new InvalidOperationException($"Quiz session with ID {sessionId} not found");

            session.Status = status;
            
            // If completing, set end time to now if not already set
            if (status == "Completed" && !session.EndedAt.HasValue)
            {
                session.EndedAt = DateTime.Now;
            }

            await _context.SaveChangesAsync();

            return new QuizSessionResponseDto
            {
                SessionId = session.SessionId,
                QuizId = session.QuizId ?? 0,
                HostId = session.HostId ?? string.Empty,
                SessionCode = session.SessionCode ?? string.Empty,
                StartedAt = session.StartedAt ?? DateTime.Now,
                EndedAt = session.EndedAt,
                Status = session.Status ?? "Active",
                AutoModeEnabled = session.AutoModeEnabled,
                CurrentQuestionId = session.CurrentQuestionId,
                CurrentQuestionStartTime = session.CurrentQuestionStartTime,
                TimerDurationSeconds = session.TimerDurationSeconds,
                ShowLeaderboardAfterQuestion = session.ShowLeaderboardAfterQuestion,
                ShowLeaderboardAtEndOnly = session.ShowLeaderboardAtEndOnly
            };
        }

        public async Task<ValidateSessionDto> ValidateSessionCodeAsync(string sessionCode)
        {
            // Get the most recent ACTIVE session with this code, or the most recent session if none are active
            var session = await _context.QuizSessions
                .Where(s => s.SessionCode == sessionCode)
                .OrderByDescending(s => s.Status == "Active" ? 1 : 0)  // Active sessions first
                .ThenByDescending(s => s.SessionId)  // Then most recent (higher ID = newer)
                .FirstOrDefaultAsync();

            if (session == null)
            {
                return new ValidateSessionDto
                {
                    IsValid = false,
                    Message = "Invalid quiz code. Please check and try again."
                };
            }

            if (session.Status?.ToLower() != "active")
            {
                return new ValidateSessionDto
                {
                    IsValid = false,
                    Message = $"This quiz is not active. Current status: {session.Status}",
                    SessionId = session.SessionId,
                    Status = session.Status
                };
            }

            // Determine session type based on IDs
            string? sessionType = null;
            string? title = null;
            
            if (session.SurveyId.HasValue)
            {
                sessionType = "survey";
                var survey = await _context.Surveys.FindAsync(session.SurveyId.Value);
                title = survey?.Title;
            }
            else if (session.PollId.HasValue)
            {
                sessionType = "poll";
                var poll = await _context.Polls.FindAsync(session.PollId.Value);
                title = poll?.PollTitle;
            }
            else if (session.QuizId.HasValue)
            {
                sessionType = "quiz";
                var quiz = await _context.Quizes.FindAsync(session.QuizId.Value);
                title = quiz?.QuizName;
            }

            return new ValidateSessionDto
            {
                IsValid = true,
                Message = "Quiz code is valid!",
                SessionId = session.SessionId,
                QuizId = session.QuizId,
                SurveyId = session.SurveyId,
                PollId = session.PollId,
                QuizTitle = title,
                SessionType = sessionType,
                StartedAt = session.StartedAt,
                EndedAt = session.EndedAt,
                Status = session.Status
            };
        }

        public async Task<ParticipantResponseDto> JoinSessionAsync(JoinSessionDto joinDto)
        {
            try
            {
                Console.WriteLine($"[JoinSession] Attempting to join session with code: {joinDto.SessionCode}, nickname: {joinDto.Nickname}");
                
                // Validate session exists and is active - get the most recent ACTIVE session with this code
                var session = await _context.QuizSessions
                    .Where(s => s.SessionCode == joinDto.SessionCode)
                    .OrderByDescending(s => s.Status == "Active" ? 1 : 0)  // Active sessions first
                    .ThenByDescending(s => s.SessionId)  // Then most recent (higher ID = newer)
                    .FirstOrDefaultAsync();

                if (session == null)
                {
                    Console.WriteLine($"[JoinSession] Session not found: {joinDto.SessionCode}");
                    throw new InvalidOperationException("Invalid quiz code");
                }

                Console.WriteLine($"[JoinSession] Found session: SessionId={session.SessionId}, Status={session.Status}");

                if (session.Status?.ToLower() != "active")
                {
                    Console.WriteLine($"[JoinSession] Session not active: {session.Status}");
                    throw new InvalidOperationException($"Cannot join quiz. Status: {session.Status}");
                }

                var now = DateTime.Now;

                if (session.EndedAt.HasValue && session.EndedAt.Value <= now)
                {
                    Console.WriteLine("[JoinSession] Session already ended");
                    throw new InvalidOperationException("Session already finished.");
                }

                // Check if participant already exists (by nickname and session)
                var existingParticipant = await _context.Participants
                    .FirstOrDefaultAsync(p => p.SessionId == session.SessionId 
                                           && p.Nickname == joinDto.Nickname);

                if (existingParticipant != null)
                {
                    Console.WriteLine($"[JoinSession] Participant already exists: {existingParticipant.ParticipantId}");
                    return new ParticipantResponseDto
                    {
                        ParticipantId = existingParticipant.ParticipantId,
                        SessionId = existingParticipant.SessionId ?? 0,
                        Nickname = existingParticipant.Nickname ?? string.Empty,
                        EmployeeId = existingParticipant.EmployeeId,
                        TotalScore = existingParticipant.TotalScore,
                        JoinedAt = existingParticipant.JoinedAt ?? DateTime.Now
                    };
                }

                // ✅ FIX: Only block late joins for QUIZZES (timed questions)
                // Polls and Surveys allow participants to join anytime before EndedAt
                if (session.QuizId.HasValue && session.StartedAt.HasValue && session.StartedAt.Value <= now)
                {
                    Console.WriteLine("[JoinSession] Quiz already started; blocking late join");
                    throw new InvalidOperationException("Quiz already started. You can no longer join.");
                }
                
                // For Polls and Surveys, participants can join anytime before it ends
                if ((session.PollId.HasValue || session.SurveyId.HasValue))
                {
                    Console.WriteLine($"[JoinSession] Poll/Survey session - allowing participant to join (SessionId: {session.SessionId})");
                    // No StartedAt check for polls/surveys - they can join anytime before EndedAt
                }

                // Create new participant
                Console.WriteLine($"[JoinSession] Creating new participant for session {session.SessionId}");
                var participant = new Participant
                {
                    SessionId = session.SessionId,
                    Nickname = joinDto.Nickname,
                    EmployeeId = joinDto.EmployeeId,
                    TotalScore = null,
                    JoinedAt = DateTime.Now
                };

                _context.Participants.Add(participant);
                Console.WriteLine($"[JoinSession] Participant added to context, saving changes...");
                await _context.SaveChangesAsync();
                Console.WriteLine($"[JoinSession] SaveChanges completed. ParticipantId: {participant.ParticipantId}");

                // Send real-time participant count update to host
                try
                {
                    var participantCount = await _context.Participants
                        .CountAsync(p => p.SessionId == session.SessionId);
                    
                    await _hubContext.Clients.Group($"host-{session.SessionCode}")
                        .SendAsync("ParticipantCountUpdated", participantCount);
                    
                    Console.WriteLine($"[JoinSession] Sent participant count update: {participantCount} for session {session.SessionCode}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[JoinSession] Failed to send SignalR participant count update: {ex.Message}");
                }

                Console.WriteLine($"[JoinSession] Participant {participant.Nickname} joined session {session.SessionCode} (SessionId: {session.SessionId})");

                return new ParticipantResponseDto
                {
                    ParticipantId = participant.ParticipantId,
                    SessionId = participant.SessionId ?? 0,
                    Nickname = participant.Nickname ?? string.Empty,
                    EmployeeId = participant.EmployeeId,
                    TotalScore = participant.TotalScore,
                    JoinedAt = participant.JoinedAt ?? DateTime.Now
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[JoinSession] ERROR: {ex.Message}");
                Console.WriteLine($"[JoinSession] Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"[JoinSession] Inner exception: {ex.InnerException.Message}");
                }
                throw;
            }
        }

        public async Task<SessionQuestionsDto> GetSessionQuestionsAsync(int sessionId)
        {
            var session = await _context.QuizSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null)
                throw new InvalidOperationException("Session not found");

            // Check if this is a survey session
            if (session.SurveyId.HasValue)
            {
                var survey = await _context.Surveys
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.SurveyId == session.SurveyId.Value);

                if (survey == null)
                    throw new InvalidOperationException("Survey not found");

                // Get all questions for this survey with their options
                var surveyQuestions = await _context.SurveyQuestions
                    .AsNoTracking()
                    .Where(q => q.SurveyId == session.SurveyId.Value)
                    .Include(q => q.SurveyQuestionOptions)
                    .OrderBy(q => q.QuestionOrder)
                    .Select(q => new SessionQuestionDto
                    {
                        QuestionId = q.SurveyQuestionId,
                        QuestionText = q.QuestionText ?? string.Empty,
                        QuestionType = q.QuestionType ?? "multiple-choice",
                        TimerSeconds = 30, // Surveys don't have timers, use default
                        Options = q.SurveyQuestionOptions.Select(o => new SessionOptionDto
                        {
                            OptionId = o.OptionId,
                            OptionText = o.OptionText ?? string.Empty
                        }).ToList()
                    })
                    .ToListAsync();

                return new SessionQuestionsDto
                {
                    SessionId = session.SessionId,
                    QuizId = session.SurveyId.Value, // Use SurveyId as QuizId for consistency
                    QuizTitle = survey.Title ?? string.Empty,
                    TotalQuestions = surveyQuestions.Count,
                    StartedAt = session.StartedAt?.ToUniversalTime(),
                    ServerTime = DateTime.UtcNow,
                    CurrentQuestionId = session.CurrentQuestionId,
                    CurrentQuestionStartTime = session.CurrentQuestionStartTime?.ToUniversalTime(),
                    TimerDurationSeconds = session.TimerDurationSeconds,
                    Questions = surveyQuestions
                };
            }

            // Handle quiz session
            var quiz = await _context.Quizes
                .AsNoTracking()
                .FirstOrDefaultAsync(q => q.QuizId == session.QuizId);

            if (quiz == null)
                throw new InvalidOperationException("Quiz not found");

            // Get all questions for this quiz with their options
            var questions = await _context.Questions
                .AsNoTracking()
                .Where(q => q.QuizId == session.QuizId && q.Status == "Active")
                .Include(q => q.Options)
                .OrderBy(q => q.QuestionId)
                .Select(q => new SessionQuestionDto
                {
                    QuestionId = q.QuestionId,
                    QuestionText = q.QuestionText ?? string.Empty,
                    QuestionType = q.QuestionType ?? "multiple-choice",
                    TimerSeconds = q.TimerSeconds ?? 30,
                    Options = q.Options.Select(o => new SessionOptionDto
                    {
                        OptionId = o.OptionId,
                        OptionText = o.OptionText ?? string.Empty
                        // IsCorrect is NOT exposed to participants
                    }).ToList()
                })
                .ToListAsync();

            return new SessionQuestionsDto
            {
                SessionId = session.SessionId,
                QuizId = quiz.QuizId,
                QuizTitle = quiz.QuizName ?? string.Empty,
                TotalQuestions = questions.Count,
                StartedAt = session.StartedAt?.ToUniversalTime(),
                ServerTime = DateTime.UtcNow,
                CurrentQuestionId = session.CurrentQuestionId,
                CurrentQuestionStartTime = session.CurrentQuestionStartTime?.ToUniversalTime(),
                TimerDurationSeconds = session.TimerDurationSeconds,
                Questions = questions
            };
        }

        public async Task<SubmitAnswerResponseDto> SubmitParticipantAnswerAsync(SubmitAnswerRequestDto request)
        {
            Console.WriteLine($"[SessionService] SubmitParticipantAnswerAsync called: ParticipantId={request.ParticipantId}, QuestionId={request.QuestionId}, SelectedOptionId={request.SelectedOptionId}");
            
            // Validate participant exists
            var participant = await _context.Participants
                .FirstOrDefaultAsync(p => p.ParticipantId == request.ParticipantId);

            if (participant == null)
                throw new InvalidOperationException("Participant not found");

            // Check if this is a poll question (QuestionId is actually PollId for polls)
            var poll = await _context.Polls
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.PollId == request.QuestionId);

            if (poll != null)
            {
                Console.WriteLine($"[SessionService] This is a poll question. PollId={request.QuestionId}");
                
                // Validate that the option belongs to this poll
                var pollOption = await _context.PollOptions
                    .FirstOrDefaultAsync(po => po.OptionId == request.SelectedOptionId && po.PollId == request.QuestionId);
                
                if (pollOption == null)
                {
                    Console.WriteLine($"[SessionService] ERROR: PollOption not found! OptionId={request.SelectedOptionId}, PollId={request.QuestionId}");
                    throw new InvalidOperationException($"Invalid option selected for this poll. OptionId={request.SelectedOptionId} does not belong to PollId={request.QuestionId}");
                }
                
                // This is a poll question - save to PollResponse
                var pollResponse = new PollResponse
                {
                    PollId = request.QuestionId,
                    OptionId = request.SelectedOptionId,
                    ParticipantId = request.ParticipantId,
                    QuizSessionId = participant.SessionId,
                    InteractionValue = 1,
                    VotedAt = DateTime.Now
                };

                _context.PollResponses.Add(pollResponse);
                await _context.SaveChangesAsync();

                Console.WriteLine($"[SessionService] Poll response saved: PollId={request.QuestionId}, OptionId={request.SelectedOptionId}, ParticipantId={request.ParticipantId}");

                // Polls don't have correct/incorrect answers
                return new SubmitAnswerResponseDto
                {
                    IsCorrect = false, // N/A for polls
                    CorrectOptionId = null,
                    Message = "Poll response saved successfully"
                };
            }

            // Check if this is a survey question
            var surveyQuestion = await _context.SurveyQuestions
                .AsNoTracking()
                .FirstOrDefaultAsync(sq => sq.SurveyQuestionId == request.QuestionId);

            if (surveyQuestion != null)
            {
                // This is a survey question - save to SurveyResponse
                var surveyResponse = new SurveyResponse
                {
                    SurveyQuestionId = request.QuestionId,
                    ParticipantId = request.ParticipantId,
                    QuizSessionId = participant.SessionId,
                    SelectedOptionId = request.SelectedOptionId == 0 ? (int?)null : request.SelectedOptionId,
                    ResponseText = request.TextResponse,  // Save text response
                    SubmittedAt = DateTime.Now
                };

                _context.SurveyResponses.Add(surveyResponse);
                await _context.SaveChangesAsync();

                // Surveys don't have correct/incorrect answers
                return new SubmitAnswerResponseDto
                {
                    IsCorrect = false, // N/A for surveys
                    CorrectOptionId = null,
                    Message = "Survey response saved successfully"
                };
            }

            // This is a quiz question - handle as before
            var correctOption = await _context.Options
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.QuestionId == request.QuestionId && o.IsCorrect == true);

            if (correctOption == null)
                throw new InvalidOperationException("Question not found or has no correct answer");

            bool isCorrect = correctOption.OptionId == request.SelectedOptionId;

            // Store the response
            var response = new Response
            {
                ParticipantId = request.ParticipantId,
                QuestionId = request.QuestionId,
                OptionId = request.SelectedOptionId,
                IsCorrect = isCorrect,
                TimeTaken = (decimal?)request.TimeSpentSeconds ?? 0,
                SubmittedAt = DateTime.Now
            };

            _context.Responses.Add(response);

            // Update participant score if correct
            if (isCorrect)
            {
                participant.TotalScore = (participant.TotalScore ?? 0) + 1;
            }

            await _context.SaveChangesAsync();
            
            // ✅ UPDATE LEADERBOARD TABLE
            try
            {
                var session = await _context.QuizSessions
                    .FirstOrDefaultAsync(s => s.SessionId == participant.SessionId);
                    
                if (session != null)
                {
                    // Update or create leaderboard entry
                    await _leaderboardService.UpdateParticipantScoreAsync(new UpdateLeaderboardDto
                    {
                        ParticipantId = participant.EmployeeId ?? participant.ParticipantId.ToString(),
                        QuizSessionId = session.SessionId,
                        IsCorrect = isCorrect,
                        TimeToAnswerMs = (long)((request.TimeSpentSeconds ?? 0) * 1000),
                        QuestionNumber = await _context.Responses
                            .Where(r => r.ParticipantId == participant.ParticipantId)
                            .CountAsync()
                    });
                    
                    Console.WriteLine($"[SessionService] Updated leaderboard for participant {participant.EmployeeId}: IsCorrect={isCorrect}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SessionService] Failed to update leaderboard: {ex.Message}");
            }

            // Send real-time submission progress update to host
            try
            {
                var session = await _context.QuizSessions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.SessionId == participant.SessionId);
                
                if (session != null && !string.IsNullOrEmpty(session.SessionCode))
                {
                    var totalParticipants = await _context.Participants
                        .AsNoTracking()
                        .CountAsync(p => p.SessionId == session.SessionId);
                    
                    var submittedCount = await _context.Responses
                        .AsNoTracking()
                        .Where(r => r.QuestionId == request.QuestionId)
                        .Select(r => r.ParticipantId)
                        .Distinct()
                        .CountAsync();
                    
                    await _hubContext.Clients.Group($"host-{session.SessionCode}")
                        .SendAsync("SubmissionProgressUpdate", new
                        {
                            TotalParticipants = totalParticipants,
                            SubmittedCount = submittedCount,
                            Percentage = totalParticipants > 0 ? (double)submittedCount / totalParticipants * 100 : 0,
                            QuestionId = request.QuestionId,
                            Timestamp = DateTime.Now
                        });
                    
                    Console.WriteLine($"[SessionService] Sent progress update: {submittedCount}/{totalParticipants} for question {request.QuestionId}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SessionService] Failed to send SignalR progress update: {ex.Message}");
            }

            return new SubmitAnswerResponseDto
            {
                IsCorrect = isCorrect,
                CorrectOptionId = correctOption.OptionId,
                Explanation = null // Can add explanation later if needed
            };
        }

        public async Task<IEnumerable<CalendarSessionDto>> GetCalendarSessionsAsync(string? hostId = null)
        {
            var query = _context.QuizSessions.AsQueryable();

            // Filter by host if provided
            if (!string.IsNullOrEmpty(hostId))
            {
                query = query.Where(s => s.HostId == hostId);
            }

            var sessions = await query
                .Join(_context.Quizes, 
                    session => session.QuizId, 
                    quiz => quiz.QuizId,
                    (session, quiz) => new CalendarSessionDto
                    {
                        SessionId = session.SessionId,
                        QuizId = session.QuizId ?? 0,
                        QuizName = quiz.QuizName ?? "Unknown Quiz",
                        HostId = session.HostId ?? string.Empty,
                        SessionCode = session.SessionCode ?? string.Empty,
                        StartedAt = session.StartedAt,
                        EndedAt = session.EndedAt,
                        Status = session.Status ?? string.Empty,
                        CreatedAt = session.StartedAt ?? DateTime.Now,
                        QuizStatus = quiz.Status ?? string.Empty,
                        TemplateId = (int?)quiz.TemplateId
                    })
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();

            return sessions;
        }

        public async Task<object?> GetSessionSummaryAsync(string sessionCode)
        {
            // Get the most recent session with this code (handles republish cases)
            var session = await _context.QuizSessions
                .Include(s => s.Quiz)
                .Include(s => s.Participants)
                .Where(s => s.SessionCode == sessionCode)
                .OrderByDescending(s => s.SessionId)
                .FirstOrDefaultAsync();

            if (session == null)
                return null;

            var participants = session.Participants.ToList();
            var participantCount = participants.Count;

            // Calculate scores from ParticipantAnswers
            var participantScores = new List<double>();
            foreach (var participant in participants)
            {
                var answers = await _context.Responses
                    .Where(r => r.ParticipantId == participant.ParticipantId)
                    .ToListAsync();

                if (answers.Any())
                {
                    var correctCount = answers.Count(a => a.IsCorrect == true);
                    var totalCount = answers.Count;
                    var score = correctCount; // 1 point per correct answer
                    participantScores.Add(score);
                }
            }

            var completedCount = participantScores.Count;
            var avgScore = participantScores.Any() ? participantScores.Average() : 0;
            var topScore = participantScores.Any() ? participantScores.Max() : 0;
            var lowestScore = participantScores.Any() ? participantScores.Min() : 0;
            var completionRate = participantCount > 0 ? (completedCount * 100.0 / participantCount) : 0;

            return new
            {
                sessionCode = session.SessionCode,
                quizName = session.Quiz?.QuizName ?? "Unknown Quiz",
                totalParticipants = participantCount,
                averageScore = Math.Round(avgScore, 2),
                completionRate = Math.Round(completionRate, 2),
                topScore = Math.Round(topScore, 2),
                lowestScore = Math.Round(lowestScore, 2),
                startedAt = session.StartedAt,
                endedAt = session.EndedAt,
                status = session.Status
            };
        }

        public async Task<IEnumerable<object>> GetParticipantResultsAsync(string sessionCode)
        {
            // Get the most recent session with this code
            var session = await _context.QuizSessions
                .Where(s => s.SessionCode == sessionCode)
                .OrderByDescending(s => s.SessionId)
                .FirstOrDefaultAsync();

            if (session == null)
                return Enumerable.Empty<object>();

            var participants = await _context.Participants
                .Where(p => p.SessionId == session.SessionId)
                .ToListAsync();

            var results = new List<object>();

            foreach (var participant in participants)
            {
                var answers = await _context.Responses
                    .Where(r => r.ParticipantId == participant.ParticipantId)
                    .ToListAsync();

                var totalQuestions = answers.Count;
                var correctAnswers = answers.Count(a => a.IsCorrect == true);
                var score = correctAnswers; // 1 point per correct answer

                // Calculate time taken (simple approach)
                var firstAnswer = answers.OrderBy(a => a.SubmittedAt).FirstOrDefault();
                var lastAnswer = answers.OrderByDescending(a => a.SubmittedAt).FirstOrDefault();
                var timeTaken = "N/A";
                if (firstAnswer != null && lastAnswer != null && firstAnswer.SubmittedAt.HasValue && lastAnswer.SubmittedAt.HasValue)
                {
                    var duration = lastAnswer.SubmittedAt.Value - firstAnswer.SubmittedAt.Value;
                    timeTaken = $"{duration.Minutes}m {duration.Seconds}s";
                }

                results.Add(new
                {
                    participantName = participant.Nickname ?? "Unknown",
                    employeeId = participant.EmployeeId ?? "N/A",
                    score = score, // No rounding needed for integer score
                    totalQuestions = totalQuestions,
                    correctAnswers = correctAnswers,
                    completedAt = lastAnswer?.SubmittedAt ?? participant.JoinedAt,
                    timeTaken = timeTaken
                });
            }

            return results.OrderByDescending(r => ((dynamic)r).score);
        }

        public async Task<IEnumerable<object>> GetQuestionAnalysisAsync(string sessionCode)
        {
            // Get the most recent session with this code
            var session = await _context.QuizSessions
                .Where(s => s.SessionCode == sessionCode)
                .OrderByDescending(s => s.SessionId)
                .FirstOrDefaultAsync();

            if (session == null)
                return Enumerable.Empty<object>();

            var participantIds = await _context.Participants
                .Where(p => p.SessionId == session.SessionId)
                .Select(p => p.ParticipantId)
                .ToListAsync();

            var answers = await _context.Responses
                .Where(r => participantIds.Contains(r.ParticipantId ?? 0))
                .Include(r => r.Question)
                .ToListAsync();

            var questionGroups = answers.GroupBy(a => a.QuestionId);

            var analysis = questionGroups.Select(g =>
            {
                var totalResponses = g.Count();
                var correctCount = g.Count(a => a.IsCorrect == true);
                var incorrectCount = totalResponses - correctCount;
                var correctPercentage = totalResponses > 0 ? (correctCount * 100.0 / totalResponses) : 0;

                return new
                {
                    questionId = g.Key,
                    questionText = g.First().Question?.QuestionText ?? "Unknown Question",
                    correctCount = correctCount,
                    incorrectCount = incorrectCount,
                    totalResponses = totalResponses,
                    correctPercentage = Math.Round(correctPercentage, 2)
                };
            }).OrderBy(a => a.questionId);

            return analysis;
        }

        public async Task<int> GetParticipantCountAsync(int sessionId)
        {
            var count = await _context.Participants
                .CountAsync(p => p.SessionId == sessionId);
            
            Console.WriteLine($"[SessionService] Participant count for session {sessionId}: {count}");
            return count;
        }

        public async Task<QuizSessionResponseDto?> CompleteQuizSessionAsync(string sessionCode, DateTime endedAt)
        {
            try
            {
                Console.WriteLine($"[CompleteQuizSession] Completing session with code: {sessionCode}");
                
                // Get the most recent active session with this code
                var session = await _context.QuizSessions
                    .Where(s => s.SessionCode == sessionCode)
                    .OrderByDescending(s => s.Status == "Active" ? 1 : 0)
                    .ThenByDescending(s => s.SessionId)
                    .FirstOrDefaultAsync();

                if (session == null)
                {
                    Console.WriteLine($"[CompleteQuizSession] Session not found: {sessionCode}");
                    return null;
                }

                // Only complete if status is Active
                if (session.Status?.ToLower() != "active")
                {
                    Console.WriteLine($"[CompleteQuizSession] Session {sessionCode} is already {session.Status}");
                    return new QuizSessionResponseDto
                    {
                        SessionId = session.SessionId,
                        QuizId = session.QuizId ?? 0,
                        HostId = session.HostId ?? string.Empty,
                        SessionCode = session.SessionCode ?? string.Empty,
                        StartedAt = session.StartedAt ?? DateTime.Now,
                        EndedAt = session.EndedAt,
                        Status = session.Status ?? "Completed",
                        AutoModeEnabled = session.AutoModeEnabled,
                        CurrentQuestionId = session.CurrentQuestionId,
                        CurrentQuestionStartTime = session.CurrentQuestionStartTime,
                        TimerDurationSeconds = session.TimerDurationSeconds,
                        ShowLeaderboardAfterQuestion = session.ShowLeaderboardAfterQuestion,
                        ShowLeaderboardAtEndOnly = session.ShowLeaderboardAtEndOnly
                    };
                }

                // Update session to Completed
                session.Status = "Completed";
                session.EndedAt = endedAt;

                // Update quiz status to Completed as well
                if (session.QuizId.HasValue)
                {
                    await _quizService.UpdateQuizStatusAsync(session.QuizId.Value, "Completed");
                    Console.WriteLine($"[CompleteQuizSession] Updated Quiz {session.QuizId} status to Completed");
                }

                await _context.SaveChangesAsync();
                
                Console.WriteLine($"[CompleteQuizSession] ✅ Session {sessionCode} completed successfully");
                Console.WriteLine($"[CompleteQuizSession] EndedAt: {endedAt:yyyy-MM-dd HH:mm:ss}");

                return new QuizSessionResponseDto
                {
                    SessionId = session.SessionId,
                    QuizId = session.QuizId ?? 0,
                    HostId = session.HostId ?? string.Empty,
                    SessionCode = session.SessionCode ?? string.Empty,
                    StartedAt = session.StartedAt ?? DateTime.Now,
                    EndedAt = session.EndedAt,
                    Status = session.Status ?? "Completed",
                    AutoModeEnabled = session.AutoModeEnabled,
                    CurrentQuestionId = session.CurrentQuestionId,
                    CurrentQuestionStartTime = session.CurrentQuestionStartTime,
                    TimerDurationSeconds = session.TimerDurationSeconds,
                    ShowLeaderboardAfterQuestion = session.ShowLeaderboardAfterQuestion,
                    ShowLeaderboardAtEndOnly = session.ShowLeaderboardAtEndOnly
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CompleteQuizSession] Error: {ex.Message}");
                throw;
            }
        }
    }
}
