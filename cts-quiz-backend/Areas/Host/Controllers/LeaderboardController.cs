using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Services.Interfaces;
using cts_quiz_backend.Services.Implementations;
using cts_quiz_backend.Dtos.Leaderboard;
using cts_quiz_backend.Data;

namespace cts_quiz_backend.Areas.Host.Controllers
{
    [Area("Host")]
    [Route("api/[area]/[controller]")]
    [ApiController]
    public class LeaderboardController : ControllerBase
    {
        private readonly ILeaderboardService _leaderboardService;
        private readonly LeaderboardBroadcastService _broadcastService;
        private readonly QuizDbContext _context;

        public LeaderboardController(ILeaderboardService leaderboardService, LeaderboardBroadcastService broadcastService, QuizDbContext context)
        {
            _leaderboardService = leaderboardService;
            _broadcastService = broadcastService;
            _context = context;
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

        [HttpPost("update")]
        public async Task<ActionResult<bool>> UpdateParticipantScore([FromBody] UpdateLeaderboardDto updateDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var result = await _leaderboardService.UpdateParticipantScoreAsync(updateDto);
            
            if (!result)
                return NotFound(new { message = "Participant not found" });

            // Broadcast the leaderboard update in real-time
            await _broadcastService.BroadcastScoreUpdate(updateDto.QuizSessionId, updateDto.ParticipantId, false);

            return Ok(new { success = true });
        }

        [HttpPost("session/{sessionId}/toggle-visibility")]
        public async Task<ActionResult> ToggleLeaderboardVisibility(int sessionId, [FromBody] LeaderboardSettingsDto settings)
        {
            var result = await _leaderboardService.ToggleLeaderboardVisibilityAsync(sessionId, settings.ShowToParticipants);
            
            if (!result)
                return NotFound(new { message = "Quiz session not found" });

            // Notify participants about visibility change
            await _broadcastService.NotifyLeaderboardVisibilityChange(sessionId, settings.ShowToParticipants);

            // If showing to participants, broadcast the current leaderboard
            if (settings.ShowToParticipants)
            {
                await _broadcastService.BroadcastLeaderboardUpdate(sessionId, true);
            }

            return Ok(new { success = true, showToParticipants = settings.ShowToParticipants });
        }

        [HttpPost("session/{sessionId}/show-after-question")]
        public async Task<ActionResult> ShowLeaderboardAfterQuestion(int sessionId, [FromBody] LeaderboardSettingsDto settings)
        {
            // Show leaderboard after question completion
            await _broadcastService.BroadcastLeaderboardUpdate(sessionId, settings.ShowToParticipants);

            return Ok(new { success = true });
        }

        [HttpPost("session/{sessionId}/reset")]
        public async Task<ActionResult> ResetLeaderboard(int sessionId)
        {
            var result = await _leaderboardService.ResetLeaderboardAsync(sessionId);
            return Ok(new { success = result });
        }

        [HttpGet("session/{sessionId}/top/{topN?}")]
        public async Task<ActionResult<List<LeaderboardEntryDto>>> GetTopParticipants(int sessionId, int topN = 10)
        {
            var topParticipants = await _leaderboardService.GetTopParticipantsAsync(sessionId, topN);
            return Ok(topParticipants);
        }

        [HttpGet("session/{sessionId}/total-participants")]
        public async Task<ActionResult<int>> GetTotalParticipants(int sessionId)
        {
            var totalParticipants = await _leaderboardService.GetTotalParticipantsAsync(sessionId);
            return Ok(new { totalParticipants });
        }

        [HttpGet("session/code/{sessionCode}")]
        public async Task<ActionResult<LeaderboardResponseDto>> GetLeaderboardByCode(string sessionCode)
        {
            try
            {
                var session = await _context.QuizSessions
                    .FirstOrDefaultAsync(s => s.SessionCode == sessionCode);

                if (session == null)
                    return NotFound(new { message = "Session not found" });

                var leaderboard = await _leaderboardService.GetLeaderboardAsync(session.SessionId);
                return Ok(leaderboard);
            }
            catch (ArgumentException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpGet("settings/{sessionId}")]
        public async Task<ActionResult> GetLeaderboardSettings(int sessionId)
        {
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null)
                return NotFound(new { message = "Session not found" });

            return Ok(new
            {
                SessionId = sessionId,
                ShowAfterEachQuestion = session.ShowLeaderboardAfterQuestion,
                ShowAtEndOnly = session.ShowLeaderboardAtEndOnly,
                IsVisible = session.LeaderboardVisible
            });
        }

        [HttpPut("settings")]
        public async Task<ActionResult> UpdateLeaderboardSettings([FromBody] UpdateLeaderboardSettingsDto settings)
        {
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionId == settings.SessionId);

            if (session == null)
                return NotFound(new { message = "Session not found" });

            session.ShowLeaderboardAfterQuestion = settings.ShowAfterEachQuestion;
            session.ShowLeaderboardAtEndOnly = settings.ShowAtEndOnly;
            session.LeaderboardVisible = settings.IsVisible;

            await _context.SaveChangesAsync();

            return Ok(new { message = "Settings updated successfully" });
        }

        [HttpPost("toggle-visibility")]
        public async Task<ActionResult> ToggleVisibility([FromBody] ToggleVisibilityDto dto)
        {
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionId == dto.SessionId);

            if (session == null)
                return NotFound(new { message = "Session not found" });

            session.LeaderboardVisible = dto.IsVisible;
            await _context.SaveChangesAsync();

            return Ok(new { message = "Visibility toggled successfully", isVisible = dto.IsVisible });
        }

        [HttpPost("set-after-question")]
        public async Task<ActionResult> SetShowAfterEachQuestion([FromBody] SetLeaderboardModeDto dto)
        {
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionId == dto.SessionId);

            if (session == null)
                return NotFound(new { message = "Session not found" });

            session.ShowLeaderboardAfterQuestion = dto.Enabled;
            if (dto.Enabled)
                session.ShowLeaderboardAtEndOnly = false;

            await _context.SaveChangesAsync();

            return Ok(new { 
                message = "Setting updated successfully",
                showAfterEachQuestion = session.ShowLeaderboardAfterQuestion,
                showAtEndOnly = session.ShowLeaderboardAtEndOnly
            });
        }

        [HttpPost("set-end-only")]
        public async Task<ActionResult> SetShowAtEndOnly([FromBody] SetLeaderboardModeDto dto)
        {
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionId == dto.SessionId);

            if (session == null)
                return NotFound(new { message = "Session not found" });

            session.ShowLeaderboardAtEndOnly = dto.Enabled;
            if (dto.Enabled)
                session.ShowLeaderboardAfterQuestion = false;

            await _context.SaveChangesAsync();

            return Ok(new { 
                message = "Setting updated successfully",
                showAfterEachQuestion = session.ShowLeaderboardAfterQuestion,
                showAtEndOnly = session.ShowLeaderboardAtEndOnly
            });
        }

        [HttpPost("show/{sessionId}")]
        public async Task<ActionResult> ShowLeaderboardToParticipants(int sessionId)
        {
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null)
                return NotFound(new { message = "Session not found" });

            session.LeaderboardVisible = true;
            await _context.SaveChangesAsync();

            await _broadcastService.BroadcastLeaderboardUpdate(sessionId, true);

            return Ok(new { message = "Leaderboard shown to participants" });
        }

        [HttpPost("hide/{sessionId}")]
        public async Task<ActionResult> HideLeaderboardFromParticipants(int sessionId)
        {
            var session = await _context.QuizSessions
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null)
                return NotFound(new { message = "Session not found" });

            session.LeaderboardVisible = false;
            await _context.SaveChangesAsync();

            await _broadcastService.NotifyLeaderboardVisibilityChange(sessionId, false);

            return Ok(new { message = "Leaderboard hidden from participants" });
        }

        [HttpGet("session/{sessionId}/question/{questionId}")]
        public async Task<ActionResult<LeaderboardResponseDto>> GetLeaderboardAfterQuestion(int sessionId, int questionId)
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

        // ===== NEW INTERACTIVE-STYLE ENDPOINTS =====

        [HttpGet("top-n/{sessionId}/{topN?}")]
        public async Task<ActionResult<TopNLeaderboardDto>> GetTopNLeaderboard(int sessionId, int topN = 5)
        {
            try
            {
                var result = await _leaderboardService.GetTopNLeaderboardAsync(sessionId, topN);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("podium/{sessionId}")]
        public async Task<ActionResult<PodiumLeaderboardDto>> GetPodium(int sessionId)
        {
            try
            {
                var result = await _leaderboardService.GetFinalPodiumAsync(sessionId);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("progressive/{sessionId}")]
        public async Task<ActionResult<ProgressiveLeaderboardDto>> GetProgressiveLeaderboard(int sessionId)
        {
            try
            {
                var result = await _leaderboardService.GetProgressiveLeaderboardAsync(sessionId);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("category/{sessionId}")]
        public async Task<ActionResult<CategoryLeaderboardDto>> GetCategoryLeaderboard(int sessionId)
        {
            try
            {
                var result = await _leaderboardService.GetCategoryLeaderboardAsync(sessionId);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("option-counts/{sessionId}/{questionId}")]
        public async Task<ActionResult<OptionCountDto>> GetOptionCounts(int sessionId, int questionId)
        {
            try
            {
                var result = await _leaderboardService.GetOptionCountsAsync(questionId, sessionId);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("participant-rank/{sessionId}/{participantId}")]
        public async Task<ActionResult<PersonalRankDto>> GetParticipantRank(int sessionId, int participantId)
        {
            try
            {
                // Get participant's leaderboard entry
                var entry = await _leaderboardService.GetParticipantRankAsync(sessionId, participantId);
                if (entry == null)
                    return NotFound(new { message = "Participant not found in leaderboard" });

                // Get total participants count
                var totalParticipants = await _leaderboardService.GetTotalParticipantsAsync(sessionId);

                // Get current streak data from Leaderboards table
                var participantIdStr = participantId.ToString();
                var leaderboardEntry = await _context.Leaderboards
                    .Where(l => l.QuizSessionId == sessionId && l.ParticipantId == participantIdStr)
                    .Select(l => new
                    {
                        l.CurrentStreak,
                        l.BestStreak,
                        l.StreakBonus
                    })
                    .FirstOrDefaultAsync();

                // Build PersonalRankDto
                var personalRank = new PersonalRankDto
                {
                    ParticipantId = entry.ParticipantId,
                    ParticipantName = entry.ParticipantName,
                    Rank = entry.Rank,
                    TotalParticipants = totalParticipants,
                    Score = entry.Score,
                    CorrectAnswers = entry.CorrectAnswers,
                    TotalQuestions = entry.TotalQuestions,
                    CurrentStreak = leaderboardEntry?.CurrentStreak ?? 0,
                    BestStreak = leaderboardEntry?.BestStreak ?? 0,
                    StreakBonus = leaderboardEntry?.StreakBonus ?? 0,
                    AverageSpeedMs = entry.TotalQuestions > 0 ? entry.TotalTimeInMs / entry.TotalQuestions : 0
                };

                return Ok(personalRank);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }

    // DTOs for request bodies
    public class UpdateLeaderboardSettingsDto
    {
        public int SessionId { get; set; }
        public bool ShowAfterEachQuestion { get; set; }
        public bool ShowAtEndOnly { get; set; }
        public bool IsVisible { get; set; }
    }

    public class ToggleVisibilityDto
    {
        public int SessionId { get; set; }
        public bool IsVisible { get; set; }
    }

    public class SetLeaderboardModeDto
    {
        public int SessionId { get; set; }
        public bool Enabled { get; set; }
    }
}