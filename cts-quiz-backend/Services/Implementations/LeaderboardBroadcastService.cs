using Microsoft.AspNetCore.SignalR;
using cts_quiz_backend.Services.Interfaces;
using cts_quiz_backend.Dtos.Leaderboard;
using cts_quiz_backend.Hubs;

namespace cts_quiz_backend.Services.Implementations
{
    public class LeaderboardBroadcastService
    {
        private readonly IHubContext<QuizSessionHub> _hubContext;
        private readonly ILeaderboardService _leaderboardService;

        public LeaderboardBroadcastService(IHubContext<QuizSessionHub> hubContext, ILeaderboardService leaderboardService)
        {
            _hubContext = hubContext;
            _leaderboardService = leaderboardService;
        }

        public async Task BroadcastLeaderboardUpdate(int sessionId, bool showToParticipants = false)
        {
            var leaderboard = await _leaderboardService.GetLeaderboardAsync(sessionId);
            var hostGroupName = $"host-{sessionId}";

            // Always send to host
            await _hubContext.Clients.Group(hostGroupName).SendAsync("HostLeaderboardUpdated", leaderboard);

            // Send to participants only if enabled
            if (showToParticipants)
            {
                await _hubContext.Clients.Group(sessionId.ToString()).SendAsync("LeaderboardUpdated", leaderboard);
            }
        }

        public async Task BroadcastParticipantCountUpdate(int sessionId)
        {
            var count = await _leaderboardService.GetTotalParticipantsAsync(sessionId);
            var hostGroupName = $"host-{sessionId}";
            
            await _hubContext.Clients.Group(hostGroupName).SendAsync("ParticipantCountUpdated", count);
        }

        public async Task BroadcastScoreUpdate(int sessionId, string participantId, bool showToParticipants = false)
        {
            if (!int.TryParse(participantId, out int participantIdInt))
            {
                Console.WriteLine($"[LeaderboardBroadcastService] Invalid participantId format: {participantId}");
                return;
            }

            var participantRank = await _leaderboardService.GetParticipantRankAsync(sessionId, participantIdInt);
            
            if (participantRank != null)
            {
                // Send personal score update to participant
                await _hubContext.Clients.User(participantId).SendAsync("PersonalScoreUpdated", participantRank);
                
                // Broadcast updated leaderboard
                await BroadcastLeaderboardUpdate(sessionId, showToParticipants);
            }
        }

        public async Task NotifyLeaderboardVisibilityChange(int sessionId, bool showToParticipants)
        {
            await _hubContext.Clients.Group(sessionId.ToString()).SendAsync("LeaderboardVisibilityChanged", showToParticipants);
        }
    }
}