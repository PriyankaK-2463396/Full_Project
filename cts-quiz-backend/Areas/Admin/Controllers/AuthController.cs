using Microsoft.AspNetCore.Mvc;
using cts_quiz_backend.Data;
using cts_quiz_backend.Dto;
using cts_quiz_backend.Models;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace cts_quiz_backend.Areas.Admin.Controllers
{
    [Area("Admin")]
    [ApiController]
    [Route("api/admin/auth")]
    [Route("api/auth")] // Add route for frontend compatibility
    public class AuthController : ControllerBase
    {
        private readonly QuizDbContext _context;
        private readonly ITokenService _tokenService;
        private readonly ILogger<AuthController> _logger;

        public AuthController(
            QuizDbContext context, 
            ITokenService tokenService,
            ILogger<AuthController> logger)
        {
            _context = context;
            _tokenService = tokenService;
            _logger = logger;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto dto)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            
            try
            {
                _logger.LogInformation($"Admin registration attempt for: {dto.EmployeeId}");
                
                if (!ModelState.IsValid)
                {
                    _logger.LogWarning("Invalid model state");
                    return BadRequest(ModelState);
                }

                if (await _context.Employees.AnyAsync(x => x.EmployeeId == dto.EmployeeId))
                {
                    _logger.LogWarning($"EmployeeId already exists: {dto.EmployeeId}");
                    return BadRequest(new { message = $"Employee ID '{dto.EmployeeId}' already exists" });
                }

                if (await _context.Employees.AnyAsync(x => x.Email == dto.Email))
                {
                    _logger.LogWarning($"Email already exists: {dto.Email}");
                    return BadRequest(new { message = $"Email '{dto.Email}' is already registered" });
                }

                _logger.LogInformation("Creating employee...");
                var hash = BCrypt.Net.BCrypt.HashPassword(dto.Password);

                var employee = new Employee
                {
                    EmployeeId = dto.EmployeeId,
                    Email = dto.Email,
                    FirstName = dto.FirstName,
                    LastName = dto.LastName,
                    PasswordHash = System.Text.Encoding.UTF8.GetBytes(hash),
                    PasswordSalt = Array.Empty<byte>(),
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow
                };

                _context.Employees.Add(employee);
                await _context.SaveChangesAsync();
                _logger.LogInformation($"✅ Employee created: {employee.EmployeeId}");

                // Check roles
                var rolesCount = await _context.Roles.CountAsync();
                _logger.LogInformation($"Total roles in database: {rolesCount}");

                if (rolesCount == 0)
                {
                    _logger.LogError("❌ No roles found in database!");
                    await transaction.RollbackAsync();
                    return StatusCode(500, new { message = "System error: No roles configured." });
                }

                // Assign Participant role by default
                var defaultRole = await _context.Roles
                    .FirstOrDefaultAsync(r => r.RoleName == "Participant");

                if (defaultRole == null)
                {
                    _logger.LogError("❌ Participant role not found!");
                    await transaction.RollbackAsync();
                    return StatusCode(500, new { message = "System error: Participant role not found." });
                }

                _logger.LogInformation($"Found role: {defaultRole.RoleName} (ID: {defaultRole.RoleId})");

                var employeeRole = new EmployeeRole
                {
                    EmployeeId = employee.EmployeeId,
                    RoleId = defaultRole.RoleId,
                    AssignedAtUtc = DateTime.UtcNow
                };

                _context.Employee_Roles.Add(employeeRole);
                await _context.SaveChangesAsync();
                
                _logger.LogInformation($"✅ Role assigned: {defaultRole.RoleName}");

                await transaction.CommitAsync();
                _logger.LogInformation("✅ Transaction committed successfully");

                return Ok(new 
                { 
                    success = true,
                    message = "Employee registered successfully",
                    employeeId = employee.EmployeeId,
                    email = employee.Email,
                    firstName = employee.FirstName,
                    lastName = employee.LastName,
                    assignedRole = defaultRole.RoleName
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "❌ Admin registration failed");
                _logger.LogError($"Exception details: {ex.GetType().Name}");
                _logger.LogError($"Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    _logger.LogError($"Inner exception: {ex.InnerException.Message}");
                }
                return StatusCode(500, new { 
                    success = false,
                    message = "Registration failed", 
                    error = ex.Message,
                    details = ex.InnerException?.Message ?? ex.StackTrace
                });
            }
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            try
            {
                _logger.LogInformation($"Admin login attempt: {dto.EmployeeId}");

                if (!ModelState.IsValid)
                    return BadRequest(new { message = "Invalid request" });

                var employee = await _context.Employees
                    .Include(e => e.EmployeeRoles)
                    .ThenInclude(er => er.Role)
                    .FirstOrDefaultAsync(e => e.EmployeeId == dto.EmployeeId);

                if (employee == null)
                {
                    _logger.LogWarning($"Employee not found: {dto.EmployeeId}");
                    return Unauthorized(new { message = "Invalid credentials" });
                }

                var hashString = System.Text.Encoding.UTF8.GetString(employee.PasswordHash);
                if (!BCrypt.Net.BCrypt.Verify(dto.Password, hashString))
                {
                    _logger.LogWarning($"Invalid password for: {dto.EmployeeId}");
                    return Unauthorized(new { message = "Invalid credentials" });
                }

                // Check if employee has roles
                if (employee.EmployeeRoles == null || !employee.EmployeeRoles.Any())
                {
                    _logger.LogWarning($"No roles assigned to: {dto.EmployeeId}");
                    return Unauthorized(new { message = "No roles assigned to this employee" });
                }

                var roles = employee.EmployeeRoles.Select(er => er.Role.RoleName).ToList();
                _logger.LogInformation($"Employee {dto.EmployeeId} roles: {string.Join(", ", roles)}");

                var token = _tokenService.CreateToken(employee, roles);

                return Ok(new 
                { 
                    token, 
                    employeeId = employee.EmployeeId,
                    email = employee.Email,
                    firstName = employee.FirstName,
                    lastName = employee.LastName,
                    roles = roles
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Login error for {dto?.EmployeeId}");
                return StatusCode(500, new { message = "Login failed", error = ex.Message });
            }
        }

        [HttpPost("log-activity")]
        public async Task<IActionResult> LogActivity([FromBody] UserActivityDto dto)
        {
            try
            {
                // For now, just return success. In a full implementation,
                // you would save this to an ActivityLog table
                _logger.LogInformation($"Activity logged: {dto.Action} by {dto.EmployeeId}");
                return Ok(new { message = "Activity logged successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error logging activity: {ex.Message}");
                return StatusCode(500, new { message = "Error logging activity" });
            }
        }

        [HttpGet("users")]
        public async Task<IActionResult> GetAllUsers()
        {
            try
            {
                var employees = await _context.Employees
                    .Include(e => e.EmployeeRoles)
                    .ThenInclude(er => er.Role)
                    .Select(e => new 
                    {
                        employeeId = e.EmployeeId,
                        firstName = e.FirstName,
                        lastName = e.LastName,
                        email = e.Email,
                        isActive = e.IsActive,
                        createdAt = e.CreatedAtUtc,
                        roles = e.EmployeeRoles.Select(er => er.Role.RoleName).ToArray()
                    })
                    .ToListAsync();

                return Ok(employees);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching users: {ex.Message}");
                return StatusCode(500, new { message = "Error retrieving users" });
            }
        }
    }

    public class UserActivityDto
    {
        public string UserId { get; set; } = string.Empty;
        public string EmployeeId { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
    }
}

