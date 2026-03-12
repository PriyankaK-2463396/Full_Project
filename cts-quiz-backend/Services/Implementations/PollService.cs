using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using cts_quiz_backend.Models;
using cts_quiz_backend.Dtos.Poll;
using cts_quiz_backend.Services.Interfaces;
using cts_quiz_backend.Data;
using Microsoft.EntityFrameworkCore;

namespace cts_quiz_backend.Services.Implementations
{
    public class PollService : IPollService
    {
        private readonly QuizDbContext _context;

        public PollService(QuizDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<PollResponseDto>> GetAllPollsAsync()
        {
            var polls = await _context.Polls
                .Include(p => p.Session)
                .Include(p => p.PollOptions)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            return polls.Select(MapToResponseDto);
        }

        public async Task<PollResponseDto?> GetPollByIdAsync(int id)
        {
            var poll = await _context.Polls
                .Include(p => p.Session)
                .Include(p => p.PollOptions)
                .FirstOrDefaultAsync(p => p.PollId == id);

            return poll == null ? null : MapToResponseDto(poll);
        }

        public async Task<PollResponseDto> CreatePollAsync(CreatePollDto createPollDto)
        {
            // Validate input
            if (string.IsNullOrWhiteSpace(createPollDto.PollTitle))
                throw new ArgumentException("Poll title is required");
                
            if (string.IsNullOrWhiteSpace(createPollDto.PollQuestion))
                throw new ArgumentException("Poll question is required");
                
            if (createPollDto.Options == null || !createPollDto.Options.Any())
                throw new ArgumentException("At least one option is required");
            
            foreach (var option in createPollDto.Options)
            {
                if (string.IsNullOrWhiteSpace(option.OptionLabel))
                    throw new ArgumentException("All option labels must be filled");
            }

            // For draft polls, SessionId can be null or 0
            // Session will be created when the poll is published
            int? sessionId = null;
            
            if (createPollDto.SessionId.HasValue && createPollDto.SessionId.Value > 0)
            {
                // Validate that the session exists
                var sessionExists = await _context.QuizSessions.AnyAsync(s => s.SessionId == createPollDto.SessionId.Value);
                if (sessionExists)
                {
                    sessionId = createPollDto.SessionId.Value;
                }
            }

            var poll = new Poll
            {
                HostId = createPollDto.HostId ?? throw new ArgumentException("HostId is required"),
                SessionId = sessionId, // null for draft polls without session
                PollTitle = createPollDto.PollTitle.Trim(),
                PollQuestion = createPollDto.PollQuestion.Trim(),
                PollAnonymous = createPollDto.PollAnonymous,
                PollStatus = !string.IsNullOrWhiteSpace(createPollDto.PollStatus) ? createPollDto.PollStatus : "draft",
                SelectionType = !string.IsNullOrWhiteSpace(createPollDto.SelectionType) ? createPollDto.SelectionType : "single",
                CreatedAt = DateTime.UtcNow  // Explicitly set creation time
            };

            // Add poll options with proper order
            if (createPollDto.Options != null && createPollDto.Options.Any())
            {
                poll.PollOptions = createPollDto.Options.Select((optionDto, index) => new PollOption
                {
                    OptionLabel = optionDto.OptionLabel.Trim(),
                    OptionOrder = optionDto.OptionOrder > 0 ? optionDto.OptionOrder : index + 1
                }).ToList();
            }

            _context.Polls.Add(poll);
            
            try
            {
                Console.WriteLine($"[PollService] ===== ABOUT TO SAVE POLL =====");
                Console.WriteLine($"[PollService] Title: {poll.PollTitle}");
                Console.WriteLine($"[PollService] Question: {poll.PollQuestion}");
                Console.WriteLine($"[PollService] Status: {poll.PollStatus}");
                Console.WriteLine($"[PollService] SelectionType: {poll.SelectionType}");
                Console.WriteLine($"[PollService] HostId: {poll.HostId}");
                Console.WriteLine($"[PollService] SessionId: {poll.SessionId}");
                Console.WriteLine($"[PollService] CreatedAt: {poll.CreatedAt} (UTC)");
                Console.WriteLine($"[PollService] Options count: {poll.PollOptions.Count}");
                
                await _context.SaveChangesAsync();
                Console.WriteLine($"[PollService] ✅ Poll saved successfully with ID={poll.PollId}");
            }
            catch (DbUpdateException ex)
            {
                var innerMessage = ex.InnerException?.Message ?? ex.Message;
                Console.WriteLine($"❌ [PollService] Database error: {innerMessage}");
                Console.WriteLine($"❌ [PollService] Stack trace: {ex.StackTrace}");
                throw new InvalidOperationException($"Failed to save poll to database: {innerMessage}");
            }

            // Update the session to reference this poll (only if poll has a session)
            if (poll.SessionId.HasValue)
            {
                var session = await _context.QuizSessions.FindAsync(poll.SessionId.Value);
                if (session != null)
                {
                    session.PollId = poll.PollId;
                    await _context.SaveChangesAsync();
                }
            }

            return MapToResponseDto(poll);
        }

        public async Task<SubmitPollAnswerResponseDto> SubmitAnswerAsync(SubmitPollAnswerDto submitDto)
        {
            try
            {
                Console.WriteLine($"[PollService] ========== SUBMIT POLL ANSWER START ==========");
                Console.WriteLine($"[PollService] PollId: {submitDto.PollId}");
                Console.WriteLine($"[PollService] OptionId: {submitDto.OptionId}");
                Console.WriteLine($"[PollService] ParticipantId: {submitDto.ParticipantId}");
                Console.WriteLine($"[PollService] QuizSessionId: {submitDto.QuizSessionId}");
                Console.WriteLine($"[PollService] SelectedOptionIds: {submitDto.SelectedOptionIds}");
                Console.WriteLine($"[PollService] InteractionValue: {submitDto.InteractionValue}");
                
                var poll = await _context.Polls.FindAsync(submitDto.PollId);
                if (poll == null)
                {
                    Console.WriteLine($"[PollService] ERROR: Poll not found - PollId: {submitDto.PollId}");
                    throw new InvalidOperationException("Poll not found");
                }
                Console.WriteLine($"[PollService] Poll found: {poll.PollTitle}");

                var option = await _context.PollOptions.FindAsync(submitDto.OptionId);
                if (option == null)
                {
                    Console.WriteLine($"[PollService] Poll option not found - OptionId: {submitDto.OptionId}");
                    throw new InvalidOperationException("Poll option not found");
                }

                Console.WriteLine($"[PollService] Creating PollResponse entity...");
                var response = new PollResponse
                {
                    PollId = submitDto.PollId,
                    OptionId = submitDto.OptionId,
                    ParticipantId = submitDto.ParticipantId,
                    QuizSessionId = submitDto.QuizSessionId,
                    SelectedOptionIds = submitDto.SelectedOptionIds,
                    InteractionValue = submitDto.InteractionValue,
                    VotedAt = DateTime.UtcNow
                };

                Console.WriteLine($"[PollService] Adding to context...");
                _context.PollResponses.Add(response);
                
                Console.WriteLine($"[PollService] Saving changes to database...");
                var savedCount = await _context.SaveChangesAsync();
                Console.WriteLine($"[PollService] ✅ Save successful! Rows affected: {savedCount}");
                Console.WriteLine($"[PollService] PollResponseId: {response.PollResponseId}");
                Console.WriteLine($"[PollService] ========== SUBMIT POLL ANSWER END ==========");

                return new SubmitPollAnswerResponseDto
                {
                    PollResponseId = response.PollResponseId,
                    Success = true,
                    Message = "Vote submitted successfully"
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PollService] ERROR: {ex.Message}");
                Console.WriteLine($"[PollService] Stack Trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"[PollService] Inner Exception: {ex.InnerException.Message}");
                    Console.WriteLine($"[PollService] Inner Stack Trace: {ex.InnerException.StackTrace}");
                }
                
                return new SubmitPollAnswerResponseDto
                {
                    Success = false,
                    Message = $"Error submitting vote: {ex.Message}"
                };
            }
        }

        public async Task<PollSessionSummaryDto> GetSessionSummaryAsync(int sessionId)
        {
            var session = await _context.QuizSessions
                .Include(s => s.Participants)
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null)
                throw new InvalidOperationException("Session not found");

            var poll = await _context.Polls.FirstOrDefaultAsync(p => p.SessionId == sessionId);

            var totalVotes = await _context.PollResponses
                .Where(r => r.QuizSessionId == sessionId)
                .CountAsync();

            return new PollSessionSummaryDto
            {
                SessionId = sessionId,
                PollId = poll?.PollId ?? 0,
                PollTitle = poll?.PollTitle ?? "N/A",
                TotalParticipants = session.Participants.Count,
                TotalVotes = totalVotes,
                StartedAt = session.StartedAt,
                EndedAt = session.EndedAt,
                Status = session.Status ?? "Active"
            };
        }

        public async Task<PollOverallResultDto> GetPollResultsAsync(int pollId)
        {
            var poll = await _context.Polls
                .Include(p => p.PollOptions)
                .FirstOrDefaultAsync(p => p.PollId == pollId);

            if (poll == null)
                throw new InvalidOperationException("Poll not found");

            var responses = await _context.PollResponses
                .Where(r => r.PollId == pollId)
                .ToListAsync();

            var totalVotes = responses.Count;
            var participantCount = responses.Select(r => r.ParticipantId).Distinct().Count();

            var results = poll.PollOptions.Select(option => new PollResultDto
            {
                OptionId = option.OptionId,
                OptionLabel = option.OptionLabel,
                VoteCount = responses.Count(r => r.OptionId == option.OptionId),
                Percentage = totalVotes > 0 ? (decimal)responses.Count(r => r.OptionId == option.OptionId) / totalVotes * 100 : 0
            }).ToList();

            return new PollOverallResultDto
            {
                PollId = pollId,
                PollQuestion = poll.PollQuestion,
                TotalVotes = totalVotes,
                TotalParticipants = participantCount,
                Results = results
            };
        }

        public async Task<PollResponseDto> UpdatePollAsync(int pollId, CreatePollDto updateDto)
        {
            var poll = await _context.Polls
                .Include(p => p.PollOptions)
                .FirstOrDefaultAsync(p => p.PollId == pollId);

            if (poll == null)
                throw new InvalidOperationException("Poll not found");

            if (poll.PollStatus != "draft")
                throw new InvalidOperationException("Can only update polls in draft status");

            poll.PollTitle = updateDto.PollTitle?.Trim() ?? poll.PollTitle;
            poll.PollQuestion = updateDto.PollQuestion?.Trim() ?? poll.PollQuestion;
            poll.PollAnonymous = updateDto.PollAnonymous;
            poll.SelectionType = updateDto.SelectionType ?? poll.SelectionType;

            // Update options
            if (updateDto.Options != null && updateDto.Options.Any())
            {
                _context.PollOptions.RemoveRange(poll.PollOptions);
                foreach (var optionDto in updateDto.Options)
                {
                    poll.PollOptions.Add(new PollOption
                    {
                        OptionLabel = optionDto.OptionLabel?.Trim() ?? "",
                        OptionOrder = optionDto.OptionOrder
                    });
                }
            }

            await _context.SaveChangesAsync();
            return MapToResponseDto(poll);
        }

        public async Task<object> PublishPollAsync(int pollId, PublishPollDto publishDto)
        {
            var poll = await _context.Polls
                .Include(p => p.PollOptions)
                .FirstOrDefaultAsync(p => p.PollId == pollId);

            if (poll == null)
                throw new InvalidOperationException("Poll not found");

            if (!poll.PollOptions.Any())
                throw new InvalidOperationException("Poll must have at least one option");

            poll.PollStatus = "published";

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
                    PollId = poll.PollId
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
                session.PollId = poll.PollId;
                session.StartedAt = publishDto.StartTime ?? istNow;
                if (publishDto.EndTime.HasValue)
                    session.EndedAt = publishDto.EndTime;
            }

            poll.SessionId = session.SessionId;
            await _context.SaveChangesAsync();

            return new
            {
                pollId = poll.PollId,
                sessionCode = session.SessionCode,
                sessionId = session.SessionId,
                status = poll.PollStatus,
                message = "Poll published successfully"
            };
        }

        public async Task<bool> CompletePollAsync(int pollId)
        {
            var poll = await _context.Polls
                .Include(p => p.Session)
                .FirstOrDefaultAsync(p => p.PollId == pollId);

            if (poll == null)
                throw new InvalidOperationException("Poll not found");

            // Update poll status
            poll.PollStatus = "Completed";

            // Update associated session status if exists
            if (poll.Session != null)
            {
                // Use India Standard Time (IST) instead of UTC
                var istNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"));
                
                poll.Session.Status = "Completed";
                poll.Session.EndedAt = istNow;
            }

            await _context.SaveChangesAsync();
            Console.WriteLine($"[PollService] Poll {pollId} marked as completed");
            return true;
        }

        public async Task<bool> DeletePollAsync(int pollId)
        {
            var poll = await _context.Polls.FindAsync(pollId);
            if (poll == null)
                throw new InvalidOperationException("Poll not found");

            _context.Polls.Remove(poll);
            await _context.SaveChangesAsync();
            return true;
        }

        private string GenerateSessionCode()
        {
            var date = DateTime.Now;
            var random = new Random().Next(1000, 9999);
            return $"Poll_{date:dd_MM_yyyy}_P{random:D4}";
        }

        private static PollResponseDto MapToResponseDto(Poll poll)
        {
            return new PollResponseDto
            {
                PollId = poll.PollId,
                SessionId = poll.SessionId,
                SessionCode = poll.Session?.SessionCode,
                PollTitle = poll.PollTitle,
                PollQuestion = poll.PollQuestion,
                PollAnonymous = poll.PollAnonymous,
                PollStatus = poll.PollStatus,
                SelectionType = poll.SelectionType,
                Options = poll.PollOptions.Select(o => new PollOptionResponseDto
                {
                    OptionId = o.OptionId,
                    OptionLabel = o.OptionLabel,
                    OptionOrder = o.OptionOrder
                }).ToList()
            };
        }
    }
}
