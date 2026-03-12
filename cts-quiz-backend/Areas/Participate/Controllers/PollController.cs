using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Models;
using cts_quiz_backend.Dtos.Poll;
using cts_quiz_backend.Data;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Areas.Participate.Controllers
{
    [Area("Participate")]
    [Route("api/[area]/[controller]")]
    [ApiController]
    public class PollController : ControllerBase
    {
        private readonly QuizDbContext _context;
        private readonly IPollService _pollService;

        public PollController(QuizDbContext context, IPollService pollService)
        {
            _context = context;
            _pollService = pollService;
        }

        [HttpGet("session/{sessionId}")]
        public async Task<ActionResult<PollResponseDto>> GetPollBySession(int sessionId)
        {
            var poll = await _context.Polls
                .Include(p => p.PollOptions)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.SessionId == sessionId);

            if (poll == null)
            {
                return NotFound(new { message = "Poll not found for this session" });
            }

            var response = new PollResponseDto
            {
                PollId = poll.PollId,
                SessionId = poll.SessionId,
                PollTitle = poll.PollTitle,
                PollQuestion = poll.PollQuestion,
                PollAnonymous = poll.PollAnonymous,
                PollStatus = poll.PollStatus,
                SelectionType = poll.SelectionType,
                Options = poll.PollOptions
                    .OrderBy(o => o.OptionOrder)
                    .Select(o => new PollOptionResponseDto
                    {
                        OptionId = o.OptionId,
                        OptionLabel = o.OptionLabel,
                        OptionOrder = o.OptionOrder
                    })
                    .ToList()
            };

            return Ok(response);
        }

        [HttpPost("answer")]
        public async Task<ActionResult<SubmitPollAnswerResponseDto>> SubmitAnswer(SubmitPollAnswerDto submitDto)
        {
            try
            {
                Console.WriteLine($"[PollController] SubmitAnswer endpoint hit!");
                Console.WriteLine($"[PollController] PollId: {submitDto.PollId}");
                Console.WriteLine($"[PollController] OptionId: {submitDto.OptionId}");
                Console.WriteLine($"[PollController] ParticipantId: {submitDto.ParticipantId}");
                Console.WriteLine($"[PollController] QuizSessionId: {submitDto.QuizSessionId}");
                
                var result = await _pollService.SubmitAnswerAsync(submitDto);
                
                Console.WriteLine($"[PollController] Result - Success: {result.Success}, Message: {result.Message}");
                return Ok(result);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PollController] Exception: {ex.Message}");
                Console.WriteLine($"[PollController] Stack Trace: {ex.StackTrace}");
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("session/{sessionId}/summary")]
        public async Task<ActionResult<PollSessionSummaryDto>> GetSessionSummary(int sessionId)
        {
            try
            {
                var summary = await _pollService.GetSessionSummaryAsync(sessionId);
                return Ok(summary);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("poll/{pollId}/results")]
        public async Task<ActionResult<PollOverallResultDto>> GetPollResults(int pollId)
        {
            try
            {
                var results = await _pollService.GetPollResultsAsync(pollId);
                return Ok(results);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        public class PollVoteDto
        {
            public int PollId { get; set; }
            public int OptionId { get; set; }
            public int ParticipantId { get; set; }
        }

        [HttpPost("vote")]
        public async Task<IActionResult> SubmitVote([FromBody] PollVoteDto dto)
        {
            var poll = await _context.Polls
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.PollId == dto.PollId);

            if (poll == null)
            {
                return NotFound(new { message = "Poll not found" });
            }

            var option = await _context.PollOptions
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.OptionId == dto.OptionId && o.PollId == dto.PollId);

            if (option == null)
            {
                return BadRequest(new { message = "Invalid option" });
            }

            var participant = await _context.Participants
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ParticipantId == dto.ParticipantId);

            if (participant == null)
            {
                return BadRequest(new { message = "Participant not found" });
            }

            var response = new PollResponse
            {
                PollId = dto.PollId,
                OptionId = dto.OptionId,
                ParticipantId = dto.ParticipantId,
                QuizSessionId = participant.SessionId ?? 0, // Add required QuizSessionId field
                InteractionValue = 1,
                VotedAt = DateTime.UtcNow
            };

            _context.PollResponses.Add(response);
            await _context.SaveChangesAsync();

            return Ok(new { success = true });
        }
    }
}
