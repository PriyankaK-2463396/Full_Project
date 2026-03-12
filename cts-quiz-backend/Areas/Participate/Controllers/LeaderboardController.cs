using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.Services.Interfaces;
using cts_quiz_backend.Dtos.Leaderboard;

namespace cts_quiz_backend.Areas.Participate.Controllers
{
    [Area("Participate")]
    [Route("api/[area]/[controller]")]
    [ApiController]
    public class LeaderboardController : ControllerBase
    {
        private readonly ILeaderboardService _leaderboardService;

        public LeaderboardController(ILeaderboardService leaderboardService)
        {
            _leaderboardService = leaderboardService;
        }

        [HttpGet("session/{sessionId}")]
        public async Task<ActionResult<LeaderboardResponseDto>> GetLeaderboard(int sessionId)
        {
            try
            {
                var leaderboard = await _leaderboardService.GetLeaderboardAsync(sessionId);
                return Ok(leaderboard);
            }
            catch (ArgumentException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpGet("session/{sessionId}/participant/{participantId}/rank")]
        public async Task<ActionResult<LeaderboardEntryDto>> GetParticipantRank(int sessionId, string participantId)
        {
            if (!int.TryParse(participantId, out int participantIdInt))
            {
                return BadRequest(new { message = "Invalid participantId format" });
            }

            var participantRank = await _leaderboardService.GetParticipantRankAsync(sessionId, participantIdInt);
            
            if (participantRank == null)
                return NotFound(new { message = "Participant not found in leaderboard" });

            return Ok(participantRank);
        }

        [HttpGet("session/{sessionId}/top/{topN?}")]
        public async Task<ActionResult<List<LeaderboardEntryDto>>> GetTopParticipants(int sessionId, int topN = 10)
        {
            var topParticipants = await _leaderboardService.GetTopParticipantsAsync(sessionId, topN);
            return Ok(topParticipants);
        }
    }
}