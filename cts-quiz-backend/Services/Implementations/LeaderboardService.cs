using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Data;
using cts_quiz_backend.Models;
using cts_quiz_backend.Services.Interfaces;
using cts_quiz_backend.Dtos.Leaderboard;

namespace cts_quiz_backend.Services.Implementations
{
    public class LeaderboardService : ILeaderboardService
    {
        private readonly QuizDbContext _context;

        public LeaderboardService(QuizDbContext context)
        {
            _context = context;
        }

        public async Task<LeaderboardResponseDto> GetLeaderboardAsync(int quizSessionId)
        {
            Console.WriteLine($"[LeaderboardService] GetLeaderboardAsync called for session {quizSessionId}");
            
            var session = await _context.QuizSessions
                .Include(s => s.Quiz)
                .FirstOrDefaultAsync(s => s.SessionId == quizSessionId);

            if (session == null)
            {
                Console.WriteLine($"[LeaderboardService] ERROR: Session {quizSessionId} not found!");
                throw new ArgumentException($"Quiz session {quizSessionId} not found");
            }

            Console.WriteLine($"[LeaderboardService] Session found: {session.SessionCode}, QuizId: {session.QuizId}");

            // ✅ FETCH FROM LEADERBOARDS TABLE INSTEAD OF CALCULATING
            var leaderboardEntries = await _context.Leaderboards
                .Where(l => l.QuizSessionId == quizSessionId)
                .ToListAsync();

            Console.WriteLine($"[LeaderboardService] Found {leaderboardEntries.Count} leaderboard entries");

            // Convert to DTOs with additional calculated fields
            var leaderboardDtos = new List<LeaderboardEntryDto>();
            
            // Fetch previous ranks for change detection
            var previousRanks = leaderboardEntries.ToDictionary(l => l.ParticipantId, l => l.Rank);
            
            foreach (var entry in leaderboardEntries)
            {
                Console.WriteLine($"[LeaderboardService] Processing leaderboard entry - {entry.ParticipantName}: Score={entry.Score}, Rank={entry.Rank}");
                
                // Calculate average speed
                var averageSpeedMs = entry.TotalQuestions > 0 ? entry.TotalTimeInMs / entry.TotalQuestions : 0;
                
                // Calculate current streak from recent responses
                // First, find the actual Participant.ParticipantId from the EmployeeId
                var participant = await _context.Participants
                    .FirstOrDefaultAsync(p => p.EmployeeId == entry.ParticipantId && p.SessionId == quizSessionId);
                
                int streakCorrect = 0;
                if (participant != null)
                {
                    var responses = await _context.Responses
                        .Where(r => r.ParticipantId == participant.ParticipantId)
                        .OrderByDescending(r => r.ResponseId)
                        .Take(10) // Check last 10 responses
                        .ToListAsync();
                    
                    foreach (var response in responses)
                    {
                        if (response.IsCorrect == true)
                            streakCorrect++;
                        else
                            break;
                    }
                }

                leaderboardDtos.Add(new LeaderboardEntryDto
                {
                    LeaderboardId = entry.LeaderboardId,
                    QuizSessionId = quizSessionId,
                    ParticipantId = entry.ParticipantId,
                    ParticipantName = entry.ParticipantName,
                    Score = entry.Score,
                    CorrectAnswers = entry.CorrectAnswers,
                    TotalQuestions = entry.TotalQuestions,
                    TotalTimeInMs = entry.TotalTimeInMs,
                    AverageSpeedMs = averageSpeedMs,
                    StreakCorrect = streakCorrect,
                    Rank = entry.Rank,
                    PreviousRank = entry.Rank, // Will update below with actual changes
                    HasRankChange = false,
                    RankDelta = 0,
                    AvatarUrl = null,
                    LastUpdated = entry.LastUpdated
                });
            }

            // Re-sort and recalculate ranks based on current data
            var rankedEntries = leaderboardDtos
                .OrderByDescending(e => e.Score)
                .ThenBy(e => e.TotalTimeInMs)
                .ThenBy(e => e.ParticipantName)
                .ToList();

            int rank = 1;
            for (int i = 0; i < rankedEntries.Count; i++)
            {
                if (i > 0 && 
                    (rankedEntries[i].Score != rankedEntries[i - 1].Score || 
                     rankedEntries[i].TotalTimeInMs != rankedEntries[i - 1].TotalTimeInMs))
                {
                    rank = i + 1;
                }
                
                var oldRank = rankedEntries[i].Rank;
                rankedEntries[i].PreviousRank = oldRank;
                rankedEntries[i].Rank = rank;
                rankedEntries[i].RankDelta = oldRank - rank; // Positive = moved up
                rankedEntries[i].HasRankChange = oldRank != rank;
                
                if (rankedEntries[i].HasRankChange)
                {
                    Console.WriteLine($"[LeaderboardService] {rankedEntries[i].ParticipantName}: Rank changed from {oldRank} to {rank} (delta: {rankedEntries[i].RankDelta})");
                }
            }

            var totalParticipants = await _context.Participants
                .CountAsync(p => p.SessionId == quizSessionId);

            return new LeaderboardResponseDto
            {
                QuizSessionId = quizSessionId,
                QuizTitle = session.Quiz?.QuizName ?? "Unknown Quiz",
                TotalParticipants = totalParticipants,
                Rankings = rankedEntries,
                ShowToParticipants = session.LeaderboardVisible,
                LastUpdated = DateTime.UtcNow
            };
        }

        public async Task<bool> UpdateParticipantScoreAsync(UpdateLeaderboardDto updateDto)
        {
            var participant = await _context.Participants
                .FirstOrDefaultAsync(p => p.EmployeeId == updateDto.ParticipantId && p.SessionId == updateDto.QuizSessionId);

            if (participant == null)
                return false;

            var leaderboardEntry = await _context.Leaderboards
                .FirstOrDefaultAsync(l => l.QuizSessionId == updateDto.QuizSessionId && l.ParticipantId == updateDto.ParticipantId);

            if (leaderboardEntry == null)
            {
                // Get the display duration from existing leaderboard entries or use default
                var existingEntry = await _context.Leaderboards
                    .Where(l => l.QuizSessionId == updateDto.QuizSessionId)
                    .Select(l => l.DisplayDuration)
                    .FirstOrDefaultAsync();
                
                int displayDuration = existingEntry > 0 ? existingEntry : 5; // Default to 5 seconds
                
                leaderboardEntry = new Leaderboard
                {
                    QuizSessionId = updateDto.QuizSessionId,
                    ParticipantId = updateDto.ParticipantId,
                    ParticipantName = participant.Nickname ?? "Anonymous",
                    Score = 0,
                    CorrectAnswers = 0,
                    TotalQuestions = 0,
                    TotalTimeInMs = 0,
                    Rank = 0,
                    DisplayDuration = displayDuration
                };
                _context.Leaderboards.Add(leaderboardEntry);
                
                Console.WriteLine($"[LeaderboardService] Created new leaderboard entry for {leaderboardEntry.ParticipantName} with DisplayDuration={displayDuration}s");
            }

            // Update the participant's statistics
            leaderboardEntry.TotalQuestions = updateDto.QuestionNumber;
            leaderboardEntry.TotalTimeInMs += updateDto.TimeToAnswerMs;

            // ===== STREAK TRACKING LOGIC =====
            if (updateDto.IsCorrect)
            {
                leaderboardEntry.CorrectAnswers++;
                leaderboardEntry.Score++;
                
                // Increment streak
                leaderboardEntry.CurrentStreak++;
                
                // Update best streak
                if (leaderboardEntry.CurrentStreak > leaderboardEntry.BestStreak)
                {
                    leaderboardEntry.BestStreak = leaderboardEntry.CurrentStreak;
                }
                
                // Award streak bonuses: +50 points for every 3 consecutive correct answers
                if (leaderboardEntry.CurrentStreak % 3 == 0)
                {
                    leaderboardEntry.StreakBonus += 50;
                    Console.WriteLine($"[LeaderboardService] STREAK BONUS! {leaderboardEntry.ParticipantName} earned +50 points (Streak: {leaderboardEntry.CurrentStreak})");
                }
            }
            else
            {
                // Reset streak on incorrect answer
                leaderboardEntry.CurrentStreak = 0;
            }

            leaderboardEntry.LastUpdated = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            // Recalculate rankings for all participants in this session
            await RecalculateRankingsAsync(updateDto.QuizSessionId);

            return true;
        }

        public async Task<bool> RecalculateRankingsAsync(int quizSessionId)
        {
            var leaderboardEntries = await _context.Leaderboards
                .Where(l => l.QuizSessionId == quizSessionId)
                .OrderByDescending(l => l.Score)
                .ThenBy(l => l.TotalTimeInMs) // Faster time breaks ties
                .ThenBy(l => l.ParticipantName)
                .ToListAsync();

            int rank = 1;
            int prevScore = -1;
            long prevTime = -1;
            int sameRankCount = 0;

            foreach (var entry in leaderboardEntries)
            {
                if (entry.Score != prevScore || entry.TotalTimeInMs != prevTime)
                {
                    rank += sameRankCount;
                    sameRankCount = 1;
                }
                else
                {
                    sameRankCount++;
                }

                entry.Rank = rank;
                prevScore = entry.Score;
                prevTime = entry.TotalTimeInMs;
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> ToggleLeaderboardVisibilityAsync(int quizSessionId, bool showToParticipants)
        {
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionId == quizSessionId);

            if (session == null)
                return false;

            // You can add a ShowLeaderboard property to QuizSession model if needed
            // For now, this is just a placeholder for the functionality
            // session.ShowLeaderboard = showToParticipants;
            
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> ResetLeaderboardAsync(int quizSessionId)
        {
            var leaderboardEntries = await _context.Leaderboards
                .Where(l => l.QuizSessionId == quizSessionId)
                .ToListAsync();

            foreach (var entry in leaderboardEntries)
            {
                entry.Score = 0;
                entry.CorrectAnswers = 0;
                entry.TotalQuestions = 0;
                entry.TotalTimeInMs = 0;
                entry.Rank = 0;
                entry.LastUpdated = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<LeaderboardEntryDto?> GetParticipantRankAsync(int quizSessionId, int participantId)
        {
            var participantIdStr = participantId.ToString();
            var entry = await _context.Leaderboards
                .Where(l => l.QuizSessionId == quizSessionId && l.ParticipantId == participantIdStr)
                .Select(l => new LeaderboardEntryDto
                {
                    LeaderboardId = l.LeaderboardId,
                    QuizSessionId = l.QuizSessionId,
                    ParticipantId = l.ParticipantId,
                    ParticipantName = l.ParticipantName,
                    Score = l.Score,
                    CorrectAnswers = l.CorrectAnswers,
                    TotalQuestions = l.TotalQuestions,
                    TotalTimeInMs = l.TotalTimeInMs,
                    Rank = l.Rank,
                    LastUpdated = l.LastUpdated
                })
                .FirstOrDefaultAsync();

            return entry;
        }

        public async Task<List<LeaderboardEntryDto>> GetTopParticipantsAsync(int quizSessionId, int topN = 10)
        {
            return await _context.Leaderboards
                .Where(l => l.QuizSessionId == quizSessionId)
                .OrderBy(l => l.Rank)
                .Take(topN)
                .Select(l => new LeaderboardEntryDto
                {
                    LeaderboardId = l.LeaderboardId,
                    QuizSessionId = l.QuizSessionId,
                    ParticipantId = l.ParticipantId,
                    ParticipantName = l.ParticipantName,
                    Score = l.Score,
                    CorrectAnswers = l.CorrectAnswers,
                    TotalQuestions = l.TotalQuestions,
                    TotalTimeInMs = l.TotalTimeInMs,
                    Rank = l.Rank,
                    LastUpdated = l.LastUpdated
                })
                .ToListAsync();
        }

        public async Task<int> GetTotalParticipantsAsync(int quizSessionId)
        {
            return await _context.Participants
                .Where(p => p.SessionId == quizSessionId)
                .CountAsync();
        }

        // ===== NEW INTERACTIVE-STYLE METHODS =====

        public async Task<TopNLeaderboardDto> GetTopNLeaderboardAsync(int quizSessionId, int topN = 5)
        {
            var session = await _context.QuizSessions
                .Include(s => s.Quiz)
                .FirstOrDefaultAsync(s => s.SessionId == quizSessionId);

            var topParticipants = await _context.Leaderboards
                .Where(l => l.QuizSessionId == quizSessionId)
                .OrderByDescending(l => l.Score)
                .ThenBy(l => l.TotalTimeInMs)
                .ThenBy(l => l.ParticipantName)
                .Take(topN)
                .ToListAsync();

            var topEntries = topParticipants.Select((entry, index) => new LeaderboardEntryDto
            {
                LeaderboardId = entry.LeaderboardId,
                QuizSessionId = quizSessionId,
                ParticipantId = entry.ParticipantId,
                ParticipantName = entry.ParticipantName,
                Score = entry.Score,
                CorrectAnswers = entry.CorrectAnswers,
                TotalQuestions = entry.TotalQuestions,
                TotalTimeInMs = entry.TotalTimeInMs,
                Rank = index + 1,
                PreviousRank = entry.Rank,
                HasRankChange = entry.Rank != (index + 1),
                RankDelta = entry.Rank - (index + 1),
                AverageSpeedMs = entry.TotalQuestions > 0 ? entry.TotalTimeInMs / entry.TotalQuestions : 0,
                StreakCorrect = entry.CurrentStreak,
                LastUpdated = entry.LastUpdated
            }).ToList();

            return new TopNLeaderboardDto
            {
                QuizSessionId = quizSessionId,
                QuizTitle = session?.Quiz?.QuizName ?? "Quiz",
                TopN = topN,
                TopParticipants = topEntries,
                LastUpdated = DateTime.UtcNow
            };
        }

        public async Task<PodiumLeaderboardDto> GetFinalPodiumAsync(int quizSessionId)
        {
            var session = await _context.QuizSessions
                .Include(s => s.Quiz)
                .FirstOrDefaultAsync(s => s.SessionId == quizSessionId);

            var top3 = await _context.Leaderboards
                .Where(l => l.QuizSessionId == quizSessionId)
                .OrderByDescending(l => l.Score)
                .ThenBy(l => l.TotalTimeInMs)
                .ThenBy(l => l.ParticipantName)
                .Take(3)
                .ToListAsync();

            LeaderboardEntryDto? MapToDto(Leaderboard? entry, int rank)
            {
                if (entry == null) return null;
                return new LeaderboardEntryDto
                {
                    LeaderboardId = entry.LeaderboardId,
                    QuizSessionId = quizSessionId,
                    ParticipantId = entry.ParticipantId,
                    ParticipantName = entry.ParticipantName,
                    Score = entry.Score,
                    CorrectAnswers = entry.CorrectAnswers,
                    TotalQuestions = entry.TotalQuestions,
                    TotalTimeInMs = entry.TotalTimeInMs,
                    Rank = rank,
                    AverageSpeedMs = entry.TotalQuestions > 0 ? entry.TotalTimeInMs / entry.TotalQuestions : 0,
                    LastUpdated = entry.LastUpdated
                };
            }

            return new PodiumLeaderboardDto
            {
                QuizSessionId = quizSessionId,
                QuizTitle = session?.Quiz?.QuizName ?? "Quiz",
                FirstPlace = MapToDto(top3.ElementAtOrDefault(0), 1),
                SecondPlace = MapToDto(top3.ElementAtOrDefault(1), 2),
                ThirdPlace = MapToDto(top3.ElementAtOrDefault(2), 3),
                LastUpdated = DateTime.UtcNow
            };
        }

        public async Task<ProgressiveLeaderboardDto> GetProgressiveLeaderboardAsync(int quizSessionId)
        {
            var leaderboards = await _context.Leaderboards
                .Where(l => l.QuizSessionId == quizSessionId)
                .OrderByDescending(l => l.Score + l.StreakBonus)
                .ThenBy(l => l.TotalTimeInMs)
                .ThenBy(l => l.ParticipantName)
                .ToListAsync();

            var entries = leaderboards.Select((entry, index) => new ProgressiveLeaderboardEntry
            {
                ParticipantId = entry.ParticipantId,
                ParticipantName = entry.ParticipantName,
                BaseScore = entry.Score,
                StreakBonus = entry.StreakBonus,
                TotalScore = entry.Score + entry.StreakBonus,
                CurrentStreak = entry.CurrentStreak,
                Rank = index + 1,
                HasStreakBadge = entry.CurrentStreak >= 3
            }).ToList();

            return new ProgressiveLeaderboardDto
            {
                QuizSessionId = quizSessionId,
                Entries = entries,
                LastUpdated = DateTime.UtcNow
            };
        }

        public async Task<CategoryLeaderboardDto> GetCategoryLeaderboardAsync(int quizSessionId)
        {
            // Fastest Responder
            var fastestQuery = await _context.Leaderboards
                .Where(l => l.QuizSessionId == quizSessionId && l.TotalQuestions > 0)
                .OrderBy(l => l.TotalTimeInMs / l.TotalQuestions)
                .Select(l => new
                {
                    l.ParticipantId,
                    l.ParticipantName,
                    AverageTimeMs = l.TotalQuestions > 0 ? l.TotalTimeInMs / l.TotalQuestions : 0
                })
                .FirstOrDefaultAsync();

            FastestResponderDto? fastest = fastestQuery != null ? new FastestResponderDto
            {
                ParticipantId = fastestQuery.ParticipantId,
                ParticipantName = fastestQuery.ParticipantName,
                AverageTimeMs = fastestQuery.AverageTimeMs,
                FormattedTime = TimeSpan.FromMilliseconds(fastestQuery.AverageTimeMs).ToString(@"ss\.ff") + "s"
            } : null;

            // Most Accurate
            var accurateQuery = await _context.Leaderboards
                .Where(l => l.QuizSessionId == quizSessionId && l.TotalQuestions > 0)
                .OrderByDescending(l => (double)l.CorrectAnswers / l.TotalQuestions)
                .Select(l => new
                {
                    l.ParticipantId,
                    l.ParticipantName,
                    l.CorrectAnswers,
                    l.TotalQuestions,
                    Accuracy = (double)l.CorrectAnswers / l.TotalQuestions * 100
                })
                .FirstOrDefaultAsync();

            MostAccurateDto? accurate = accurateQuery != null ? new MostAccurateDto
            {
                ParticipantId = accurateQuery.ParticipantId,
                ParticipantName = accurateQuery.ParticipantName,
                CorrectAnswers = accurateQuery.CorrectAnswers,
                TotalAnswers = accurateQuery.TotalQuestions,
                AccuracyPercentage = accurateQuery.Accuracy
            } : null;

            // Most Consistent (lowest variance in response times)
            var participantTimes = await _context.Responses
                .Where(r => r.Participant!.SessionId == quizSessionId && r.TimeTaken.HasValue)
                .GroupBy(r => r.ParticipantId)
                .Select(g => new
                {
                    ParticipantId = g.Key,
                    Times = g.Select(r => (double)r.TimeTaken!.Value).ToList()
                })
                .ToListAsync();

            var consistentData = participantTimes
                .Where(p => p.Times.Count > 1)
                .Select(p =>
                {
                    var avg = p.Times.Average();
                    var variance = p.Times.Sum(t => Math.Pow(t - avg, 2)) / p.Times.Count;
                    return new { p.ParticipantId, Variance = variance, Average = (long)avg };
                })
                .OrderBy(p => p.Variance)
                .FirstOrDefault();

            MostConsistentDto? consistent = null;
            if (consistentData != null)
            {
                var participant = await _context.Participants
                    .FirstOrDefaultAsync(p => p.ParticipantId == consistentData.ParticipantId);
                
                if (participant != null)
                {
                    consistent = new MostConsistentDto
                    {
                        ParticipantId = participant.EmployeeId ?? participant.ParticipantId.ToString(),
                        ParticipantName = participant.Nickname ?? "Anonymous",
                        TimeVariance = consistentData.Variance,
                        AverageTimeMs = consistentData.Average
                    };
                }
            }

            return new CategoryLeaderboardDto
            {
                QuizSessionId = quizSessionId,
                FastestResponder = fastest,
                MostAccurate = accurate,
                MostConsistent = consistent,
                LastUpdated = DateTime.UtcNow
            };
        }

        public async Task<OptionCountDto> GetOptionCountsAsync(int questionId, int sessionId)
        {
            var question = await _context.Questions
                .Include(q => q.Options)
                .FirstOrDefaultAsync(q => q.QuestionId == questionId);

            if (question == null)
                throw new ArgumentException("Question not found");

            var responseCounts = await _context.Responses
                .Where(r => r.QuestionId == questionId && r.Participant!.SessionId == sessionId)
                .GroupBy(r => r.OptionId)
                .Select(g => new
                {
                    OptionId = g.Key ?? 0,
                    Count = g.Count()
                })
                .ToListAsync();

            var totalResponses = responseCounts.Sum(r => r.Count);

            var optionBars = question.Options.Select(opt =>
            {
                var count = responseCounts.FirstOrDefault(rc => rc.OptionId == opt.OptionId)?.Count ?? 0;
                return new OptionBarDto
                {
                    OptionId = opt.OptionId,
                    OptionText = opt.OptionText ?? "",
                    Count = count,
                    IsCorrect = opt.IsCorrect ?? false,
                    Percentage = totalResponses > 0 ? (double)count / totalResponses * 100 : 0
                };
            }).ToList();

            return new OptionCountDto
            {
                QuestionId = questionId,
                QuestionText = question.QuestionText ?? "",
                Options = optionBars,
                TotalResponses = totalResponses,
                LastUpdated = DateTime.UtcNow
            };
        }
    }
}