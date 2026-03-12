using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.Dtos.Poll;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Areas.Host.Controllers
{
    [Authorize]  // ✅ Re-enabled - JWT authentication required
    [Area("Host")]
    [Route("api/[area]/[controller]")]
    [ApiController]
    [AllowAnonymous]
    public class PollController : ControllerBase
    {
        private readonly IPollService _pollService;

        public PollController(IPollService pollService)
        {
            _pollService = pollService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<PollResponseDto>>> GetAllPolls()
        {
            var polls = await _pollService.GetAllPollsAsync();
            return Ok(polls);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<PollResponseDto>> GetPoll(int id)
        {
            var poll = await _pollService.GetPollByIdAsync(id);
            if (poll == null)
                return NotFound(new { message = "Poll not found" });

            return Ok(poll);
        }

        [HttpPost]
        public async Task<ActionResult<PollResponseDto>> CreatePoll([FromBody] CreatePollDto createPollDto)
        {
            try
            {
                Console.WriteLine("[PollController] ===== CREATE POLL REQUEST RECEIVED =====");
                Console.WriteLine($"[PollController] ModelState.IsValid: {ModelState.IsValid}");
                
                if (!ModelState.IsValid)
                {
                    Console.WriteLine("[PollController] ❌ ModelState validation failed:");
                    foreach (var error in ModelState)
                    {
                        Console.WriteLine($"  Field: {error.Key}, Errors: {string.Join(", ", error.Value!.Errors.Select(e => e.ErrorMessage))}");
                    }
                    return BadRequest(ModelState);
                }
                
                if (createPollDto == null)
                    return BadRequest(new { message = "Poll data is required" });

                // Extract HostId from JWT token (using "sub" claim which contains EmployeeId)
                Console.WriteLine($"[PollController] User.Identity.IsAuthenticated: {User.Identity?.IsAuthenticated}");
                Console.WriteLine($"[PollController] Available claims: {string.Join(", ", User.Claims.Select(c => $"{c.Type}={c.Value}"))}");
                
                // JWT uses "sub" claim for EmployeeId (see TokenService.cs line 23)
                // Must match exactly as TokenService creates it: JwtRegisteredClaimNames.Sub
                var hostIdClaim = User.FindFirst("sub") ?? 
                                  User.FindFirst("employeeId");
                
                if (hostIdClaim == null || string.IsNullOrEmpty(hostIdClaim.Value))
                {
                    Console.WriteLine($"[PollController] ❌ HostId claim not found!");
                    return Unauthorized(new { message = "User not authenticated - EmployeeId missing from token" });
                }
                
                Console.WriteLine($"[PollController] ✅ Found HostId from claim '{hostIdClaim.Type}': {hostIdClaim.Value}");
                createPollDto.HostId = hostIdClaim.Value;

                // Manual validation since DataAnnotations might not catch everything
                if (string.IsNullOrWhiteSpace(createPollDto.PollTitle))
                    return BadRequest(new { message = "Poll title is required" });
                    
                if (string.IsNullOrWhiteSpace(createPollDto.PollQuestion))
                    return BadRequest(new { message = "Poll question is required" });
                    
                if (createPollDto.Options == null || createPollDto.Options.Count == 0)
                    return BadRequest(new { message = "At least one poll option is required" });
                    
                foreach (var option in createPollDto.Options)
                {
                    if (string.IsNullOrWhiteSpace(option.OptionLabel))
                        return BadRequest(new { message = "All option labels must be filled" });
                }

                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage));
                    Console.WriteLine($"[PollController] ModelState Invalid: {string.Join(", ", errors)}");
                    return BadRequest(new { message = "Invalid poll data", errors = errors });
                }

                Console.WriteLine($"[PollController] Received poll: Title={createPollDto.PollTitle}, Question={createPollDto.PollQuestion}, OptionsCount={createPollDto.Options?.Count ?? 0}");

                var poll = await _pollService.CreatePollAsync(createPollDto);
                Console.WriteLine($"[PollController] Poll created successfully: ID={poll.PollId}");
                return CreatedAtAction(nameof(GetPoll), new { id = poll.PollId }, poll);
            }
            catch (ArgumentException ex)
            {
                Console.WriteLine($"[PollController] ArgumentException: {ex.Message}");
                return BadRequest(new { message = "Invalid data", error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                Console.WriteLine($"[PollController] InvalidOperationException: {ex.Message}");
                return BadRequest(new { message = "Operation failed", error = ex.Message });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PollController] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                return StatusCode(500, new { 
                    message = "Failed to create poll", 
                    error = ex.Message,
                    type = ex.GetType().Name
                });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<PollResponseDto>> UpdatePoll(int id, [FromBody] CreatePollDto updateDto)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequest(new { message = "Invalid poll data", errors = ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)) });

                var poll = await _pollService.UpdatePollAsync(id, updateDto);
                return Ok(poll);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = "Update failed", error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Failed to update poll", error = ex.Message });
            }
        }

        [HttpPost("{id}/publish")]
        public async Task<ActionResult> PublishPoll(int id, [FromBody] PublishPollDto publishDto)
        {
            try
            {
                var result = await _pollService.PublishPollAsync(id, publishDto);
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = "Publish failed", error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Failed to publish poll", error = ex.Message });
            }
        }

        [HttpPost("{id}/complete")]
        public async Task<ActionResult> CompletePoll(int id)
        {
            try
            {
                var result = await _pollService.CompletePollAsync(id);
                return Ok(new { message = "Poll completed successfully", success = result });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = "Complete failed", error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Failed to complete poll", error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> DeletePoll(int id)
        {
            try
            {
                var result = await _pollService.DeletePollAsync(id);
                return Ok(new { message = "Poll deleted successfully", success = result });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = "Delete failed", error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Failed to delete poll", error = ex.Message });
            }
        }
    }
}
