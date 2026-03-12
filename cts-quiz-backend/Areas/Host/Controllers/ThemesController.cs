using cts_quiz_backend.DTOs;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using cts_quiz_backend.Hubs;

namespace cts_quiz_backend.Areas.Host.Controllers
{
    [ApiController]
    [Area("Host")]
    [Route("api/host/themes")]
    public class ThemesController : ControllerBase
    {
        private readonly IThemeService _themeService;
        private readonly IHubContext<ThemeHub> _themeHubContext;

        public ThemesController(IThemeService themeService, IHubContext<ThemeHub> themeHubContext)
        {
            _themeService = themeService;
            _themeHubContext = themeHubContext;
        }

        // GET api/host/themes?hostId=H001
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string hostId)
        {
            var themes = await _themeService.GetAllAsync(hostId);
            return Ok(themes);
        }

        // POST api/host/themes/custom?hostId=H001
        [HttpPost("custom")]
        public async Task<IActionResult> CreateCustom([FromQuery] string hostId, [FromBody] ThemeCreateDto dto)
        {
            var created = await _themeService.CreateCustomAsync(hostId, dto);
            return Ok(created);
        }

        // GET api/host/themes/5
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var theme = await _themeService.GetByIdAsync(id);
            if (theme == null)
                return NotFound();
            return Ok(theme);
        }

        // POST api/host/themes/5/apply?sessionCode=ABC123
        [HttpPost("{themeId}/apply")]
        public async Task<IActionResult> ApplyToSession(int themeId, [FromQuery] string sessionCode, [FromBody] ApplyThemeDto dto)
        {
            Console.WriteLine($"[ThemesController] Applying theme {themeId} to session {sessionCode}");
            
            // Save theme to database
            await _themeService.ApplyThemeToSessionAsync(themeId, sessionCode, dto.HostId);
            
            // Get the theme details to broadcast
            var theme = await _themeService.GetByIdAsync(themeId);
            
            if (theme != null)
            {
                Console.WriteLine($"[ThemesController] Broadcasting theme to session {sessionCode} via SignalR");
                
                // Broadcast theme change to all participants in the session
                await _themeHubContext.Clients.Group(sessionCode).SendAsync("ThemeApplied", theme);
                
                Console.WriteLine($"[ThemesController] Theme broadcast completed for session {sessionCode}");
            }
            
            return Ok(new { success = true, message = "Theme applied and broadcasted to participants" });
        }

        // GET api/host/themes/session/ABC123
        [HttpGet("session/{sessionCode}")]
        public async Task<IActionResult> GetSessionTheme(string sessionCode)
        {
            var sessionTheme = await _themeService.GetSessionThemeAsync(sessionCode);
            if (sessionTheme == null)
                return NotFound();
            return Ok(sessionTheme);
        }

        // ===== HOST-LEVEL THEME ENDPOINTS =====

        // POST api/host/themes/5/apply-to-host?hostId=2463384
        [HttpPost("{themeId}/apply-to-host")]
        public async Task<IActionResult> ApplyToHost(int themeId, [FromQuery] string hostId)
        {
            Console.WriteLine($"[ThemesController] Applying theme {themeId} to host {hostId}");
            
            await _themeService.ApplyThemeToHostAsync(themeId, hostId);
            
            var theme = await _themeService.GetByIdAsync(themeId);
            
            return Ok(new { success = true, message = "Theme applied to host", theme });
        }

        // GET api/host/themes/host/2463384
        [HttpGet("host/{hostId}")]
        public async Task<IActionResult> GetHostTheme(string hostId)
        {
            var hostTheme = await _themeService.GetHostThemeAsync(hostId);
            if (hostTheme == null)
                return NotFound(new { message = "No theme found for this host" });
            return Ok(hostTheme);
        }
    }
}




