using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Dtos;
using cts_quiz_backend.Models;
using cts_quiz_backend.Services.Interfaces;
using cts_quiz_backend.Data;

namespace cts_quiz_backend.Areas.Admin.Controllers
{
    [Area("Admin")]
    [ApiController]
    [Route("api/[area]/[controller]")]
    public class UserManagementController : ControllerBase
    {
        private readonly IEmployeeRepository _repo;
        private readonly QuizDbContext _context;

        public UserManagementController(IEmployeeRepository repo, QuizDbContext context)
        {
            _repo = repo;
            _context = context;
        }

        // GET: /api/UserManagement
        [HttpGet]
        public async Task<IActionResult> GetAllUsers()
        {
            var data = await _repo.GetAllEmployee();
            var response = data.Select(e => new EmployeeResponseDto
            {
                Id = e.Id,
                EmployeeId = e.EmployeeId,
                Email = e.Email,
                FirstName = e.FirstName,
                LastName = e.LastName,
                IsActive = e.IsActive,
                CreatedAtUtc = e.CreatedAtUtc,
                UpdatedAtUtc = e.UpdatedAtUtc,
                EmployeeRoles = e.EmployeeRoles.Select(er => new EmployeeRoleDto
                {
                    RoleId = er.RoleId,
                    RoleName = er.Role?.RoleName ?? ""
                }).ToList()
            }).ToList();
            return Ok(response);
        }

        // GET: /api/UserManagement/{id}
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(string id)
        {
            var employee = await _repo.GetByEmployeeId(id);
            if (employee is null) return NotFound();
            
            var response = new EmployeeResponseDto
            {
                Id = employee.Id,
                EmployeeId = employee.EmployeeId,
                Email = employee.Email,
                FirstName = employee.FirstName,
                LastName = employee.LastName,
                IsActive = employee.IsActive,
                CreatedAtUtc = employee.CreatedAtUtc,
                UpdatedAtUtc = employee.UpdatedAtUtc,
                EmployeeRoles = employee.EmployeeRoles.Select(er => new EmployeeRoleDto
                {
                    RoleId = er.RoleId,
                    RoleName = er.Role?.RoleName ?? ""
                }).ToList()
            };
            return Ok(response);
        }

        // POST: /api/UserManagement
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] EmployeeCreateDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            var employee = new Employee
            {
                FirstName = dto.FirstName,
                LastName = dto.LastName,
                Email = dto.EmployeeEmail,
                IsActive = dto.IsActive
            };

            try
            {
                var created = await _repo.AddEmployee(employee);
                
                // Assign default Participant role
                var participantRole = await _context.Roles.FirstOrDefaultAsync(r => r.RoleName == "Participant");
                if (participantRole != null)
                {
                    var hasRole = await _context.Employee_Roles
                        .AnyAsync(er => er.EmployeeId == created.EmployeeId && er.RoleId == participantRole.RoleId);
                    
                    if (!hasRole)
                    {
                        _context.Employee_Roles.Add(new EmployeeRole
                        {
                            EmployeeId = created.EmployeeId,
                            RoleId = participantRole.RoleId,
                            AssignedAtUtc = DateTime.UtcNow
                        });
                        await _context.SaveChangesAsync();
                    }
                }
                
                // Reload with roles
                var employeeWithRoles = await _repo.GetByEmployeeId(created.EmployeeId);
                var response = new EmployeeResponseDto
                {
                    Id = employeeWithRoles!.Id,
                    EmployeeId = employeeWithRoles.EmployeeId,
                    Email = employeeWithRoles.Email,
                    FirstName = employeeWithRoles.FirstName,
                    LastName = employeeWithRoles.LastName,
                    IsActive = employeeWithRoles.IsActive,
                    CreatedAtUtc = employeeWithRoles.CreatedAtUtc,
                    UpdatedAtUtc = employeeWithRoles.UpdatedAtUtc,
                    EmployeeRoles = employeeWithRoles.EmployeeRoles.Select(er => new EmployeeRoleDto
                    {
                        RoleId = er.RoleId,
                        RoleName = er.Role?.RoleName ?? ""
                    }).ToList()
                };
                return CreatedAtAction(nameof(GetById), new { id = created.EmployeeId }, response);
            }
            catch (DbUpdateException ex)
            {
                var inner = ex.InnerException?.Message ?? ex.Message;
                return Problem(title: "Database update failed", detail: inner, statusCode: 500);
            }
        }

        // PUT: /api/UserManagement/{id}
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(string id, [FromBody] EmployeeUpdateDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            if (id != dto.EmployeeId) return BadRequest("Route id and body id do not match.");

            var emp = await _repo.GetByEmployeeId(id);
            if (emp is null) return NotFound();

            // 🔒 Get current user from JWT token
            var currentUserId = User.FindFirst("employeeId")?.Value 
                              ?? User.FindFirst("sub")?.Value;

            // 🔒 Prevent self-deactivation
            if (currentUserId == id && dto.Status == false)
            {
                return BadRequest(new { message = "You cannot deactivate your own account while logged in." });
            }

            // 🔒 Check if deactivating the last active admin
            if (emp.IsActive && dto.Status == false)
            {
                var userRoles = await _context.Employee_Roles
                    .Where(er => er.EmployeeId == emp.EmployeeId)
                    .Include(er => er.Role)
                    .Select(er => er.Role.RoleName)
                    .ToListAsync();

                if (userRoles.Contains("Admin"))
                {
                    // Count other active admins
                    var activeAdminCount = await _context.Employees
                        .Where(e => e.IsActive && e.EmployeeId != id)
                        .Join(_context.Employee_Roles, e => e.EmployeeId, er => er.EmployeeId, (e, er) => new { e, er })
                        .Join(_context.Roles, x => x.er.RoleId, r => r.RoleId, (x, r) => new { x.e, r })
                        .Where(x => x.r.RoleName == "Admin")
                        .Select(x => x.e.EmployeeId)
                        .Distinct()
                        .CountAsync();

                    if (activeAdminCount == 0)
                    {
                        return BadRequest(new { message = "Cannot deactivate the last active administrator. The system must always have at least one active admin." });
                    }
                }
            }

            emp.FirstName = dto.FirstName;
            emp.LastName = dto.LastName;
            emp.Email = dto.EmployeeEmail;
            emp.IsActive = dto.Status;

            try
            {
                var updated = await _repo.UpdateEmployee(emp);
                
                var response = new EmployeeResponseDto
                {
                    Id = updated.Id,
                    EmployeeId = updated.EmployeeId,
                    Email = updated.Email,
                    FirstName = updated.FirstName,
                    LastName = updated.LastName,
                    IsActive = updated.IsActive,
                    CreatedAtUtc = updated.CreatedAtUtc,
                    UpdatedAtUtc = updated.UpdatedAtUtc,
                    EmployeeRoles = updated.EmployeeRoles.Select(er => new EmployeeRoleDto
                    {
                        RoleId = er.RoleId,
                        RoleName = er.Role?.RoleName ?? ""
                    }).ToList()
                };
                return Ok(response);
            }
            catch (DbUpdateException ex)
            {
                var inner = ex.InnerException?.Message ?? ex.Message;
                return Problem(title: "Database update failed", detail: inner, statusCode: 500);
            }
        }

        // DELETE: /api/UserManagement/{id}
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            // 🔒 Get current user from JWT token to prevent self-deletion
            var currentUserId = User.FindFirst("employeeId")?.Value 
                              ?? User.FindFirst("sub")?.Value;

            if (currentUserId == id)
            {
                return BadRequest(new { message = "You cannot delete your own account while logged in." });
            }

            // 🔒 Check if deleting the last active admin
            var userToDelete = await _repo.GetByEmployeeId(id);
            if (userToDelete == null) return NotFound();

            var userRoles = await _context.Employee_Roles
                .Where(er => er.EmployeeId == userToDelete.EmployeeId)
                .Include(er => er.Role)
                .Select(er => er.Role.RoleName)
                .ToListAsync();

            if (userRoles.Contains("Admin"))
            {
                // Count other active admins
                var activeAdminCount = await _context.Employees
                    .Where(e => e.IsActive && e.EmployeeId != id)
                    .Join(_context.Employee_Roles, e => e.EmployeeId, er => er.EmployeeId, (e, er) => new { e, er })
                    .Join(_context.Roles, x => x.er.RoleId, r => r.RoleId, (x, r) => new { x.e, r })
                    .Where(x => x.r.RoleName == "Admin")
                    .Select(x => x.e.EmployeeId)
                    .Distinct()
                    .CountAsync();

                if (activeAdminCount == 0)
                {
                    return BadRequest(new { message = "Cannot delete the last active administrator. The system must always have at least one active admin." });
                }
            }

            var ok = await _repo.DeleteEmployee(id);
            if (!ok) return NotFound();

            return NoContent();
        }

        // PUT: /api/admin/UserManagement/{employeeId}/change-role
        [HttpPut("{employeeId}/change-role")]
        public async Task<IActionResult> ChangeUserRole(string employeeId, [FromBody] ChangeUserRoleDto dto)
        {
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.EmployeeId == employeeId);
            if (employee == null)
                return NotFound(new { message = "Employee not found" });

            var newRole = await _context.Roles.FirstOrDefaultAsync(r => r.RoleId == dto.RoleId);
            if (newRole == null)
                return NotFound(new { message = "Role not found" });

            // Get current roles
            var currentRoles = await _context.Employee_Roles
                .Where(er => er.EmployeeId == employeeId)
                .Include(er => er.Role)
                .ToListAsync();

            // Check if changing from admin role and ensure at least one admin remains
            var hasAdminRole = currentRoles.Any(er => er.Role.RoleName == "Admin");
            if (hasAdminRole && newRole.RoleName != "Admin")
            {
                var activeAdminCount = await _context.Employees
                    .Where(e => e.IsActive && e.EmployeeId != employeeId)
                    .Join(_context.Employee_Roles, e => e.EmployeeId, er => er.EmployeeId, (e, er) => new { e, er })
                    .Join(_context.Roles, x => x.er.RoleId, r => r.RoleId, (x, r) => new { x.e, x.er, r })
                    .Where(x => x.r.RoleName == "Admin")
                    .Select(x => x.e.EmployeeId)
                    .Distinct()
                    .CountAsync();

                if (activeAdminCount == 0)
                {
                    return BadRequest(new { message = "Cannot change role from admin. The system must always have at least one active admin." });
                }
            }

            // Remove all current roles
            _context.Employee_Roles.RemoveRange(currentRoles);

            // Add new role
            var newEmployeeRole = new EmployeeRole
            {
                EmployeeId = employeeId,
                RoleId = dto.RoleId,
                AssignedAtUtc = DateTime.UtcNow
            };
            _context.Employee_Roles.Add(newEmployeeRole);

            await _context.SaveChangesAsync();

            return Ok(new { message = $"User role changed to {newRole.RoleName} successfully" });
        }

        // POST: /api/admin/UserManagement/assign-role
        [HttpPost("assign-role")]
        public async Task<IActionResult> AssignRoleToEmployee([FromBody] AssignRoleDto dto)
        {
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.EmployeeId == dto.EmployeeId);
            if (employee == null)
                return NotFound(new { message = "Employee not found" });

            var role = await _context.Roles.FirstOrDefaultAsync(r => r.RoleId == dto.RoleId);
            if (role == null)
                return NotFound(new { message = "Role not found" });

            // Check if role is already assigned
            var existingRole = await _context.Employee_Roles
                .FirstOrDefaultAsync(er => er.EmployeeId == dto.EmployeeId && er.RoleId == dto.RoleId);
            
            if (existingRole != null)
                return BadRequest(new { message = "Role already assigned to employee" });

            var employeeRole = new EmployeeRole
            {
                EmployeeId = dto.EmployeeId,
                RoleId = dto.RoleId,
                AssignedAtUtc = DateTime.UtcNow
            };

            _context.Employee_Roles.Add(employeeRole);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Role assigned successfully" });
        }

        // POST: /api/admin/UserManagement/{employeeId}/roles/{roleId}
        [HttpPost("{employeeId}/roles/{roleId}")]
        public async Task<IActionResult> AssignRole(string employeeId, int roleId)
        {
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.EmployeeId == employeeId);
            if (employee == null)
                return NotFound(new { message = "Employee not found" });

            var role = await _context.Roles.FirstOrDefaultAsync(r => r.RoleId == roleId);
            if (role == null)
                return NotFound(new { message = "Role not found" });

            // Check if role is already assigned
            var existingRole = await _context.Employee_Roles
                .FirstOrDefaultAsync(er => er.EmployeeId == employeeId && er.RoleId == roleId);
            
            if (existingRole != null)
                return BadRequest(new { message = "Role already assigned to employee" });

            var employeeRole = new EmployeeRole
            {
                EmployeeId = employeeId,
                RoleId = roleId,
                AssignedAtUtc = DateTime.UtcNow
            };

            _context.Employee_Roles.Add(employeeRole);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Role assigned successfully" });
        }

        // DELETE: /api/admin/UserManagement/{employeeId}/roles/{roleId}
        [HttpDelete("{employeeId}/roles/{roleId}")]
        public async Task<IActionResult> RemoveRole(string employeeId, int roleId)
        {
            var employeeRole = await _context.Employee_Roles
                .FirstOrDefaultAsync(er => er.EmployeeId == employeeId && er.RoleId == roleId);

            if (employeeRole == null)
                return NotFound(new { message = "Role assignment not found" });

            // Prevent removing the last admin role
            if (roleId == 1) // Assuming Admin role has ID 1
            {
                var activeAdminCount = await _context.Employees
                    .Where(e => e.IsActive)
                    .Join(_context.Employee_Roles, e => e.EmployeeId, er => er.EmployeeId, (e, er) => new { e, er })
                    .Join(_context.Roles, x => x.er.RoleId, r => r.RoleId, (x, r) => new { x.e, x.er, r })
                    .Where(x => x.r.RoleName == "Admin")
                    .Select(x => x.e.EmployeeId)
                    .Distinct()
                    .CountAsync();

                if (activeAdminCount <= 1)
                {
                    return BadRequest(new { message = "Cannot remove admin role. The system must always have at least one active admin." });
                }
            }

            _context.Employee_Roles.Remove(employeeRole);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Role removed successfully" });
        }

        // PATCH: /api/admin/UserManagement/{employeeId}/status
        [HttpPatch("{employeeId}/status")]
        public async Task<IActionResult> UpdateUserStatus(string employeeId, [FromBody] UpdateUserStatusDto dto)
        {
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.EmployeeId == employeeId);
            if (employee == null)
                return NotFound(new { message = "Employee not found" });

            // If deactivating, check if it's the last active admin
            if (!dto.IsActive)
            {
                var hasAdminRole = await _context.Employee_Roles
                    .AnyAsync(er => er.EmployeeId == employeeId && er.Role.RoleName == "Admin");

                if (hasAdminRole)
                {
                    var activeAdminCount = await _context.Employees
                        .Where(e => e.IsActive && e.EmployeeId != employeeId)
                        .Join(_context.Employee_Roles, e => e.EmployeeId, er => er.EmployeeId, (e, er) => new { e, er })
                        .Join(_context.Roles, x => x.er.RoleId, r => r.RoleId, (x, r) => new { x.e, x.er, r })
                        .Where(x => x.r.RoleName == "Admin")
                        .Select(x => x.e.EmployeeId)
                        .Distinct()
                        .CountAsync();

                    if (activeAdminCount == 0)
                    {
                        return BadRequest(new { message = "Cannot deactivate the last active administrator. The system must always have at least one active admin." });
                    }
                }
            }

            employee.IsActive = dto.IsActive;
            employee.UpdatedAtUtc = DateTime.UtcNow;
            
            await _context.SaveChangesAsync();

            return Ok(new { 
                message = dto.IsActive ? "Employee activated successfully" : "Employee deactivated successfully",
                employeeId = employeeId,
                isActive = dto.IsActive
            });
        }

        // PUT: /api/admin/UserManagement/{employeeId}/activate
        [HttpPut("{employeeId}/activate")]
        public async Task<IActionResult> ActivateEmployee(string employeeId)
        {
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.EmployeeId == employeeId);
            if (employee == null)
                return NotFound(new { message = "Employee not found" });

            employee.IsActive = true;
            employee.UpdatedAtUtc = DateTime.UtcNow;
            
            await _context.SaveChangesAsync();

            return Ok(new { message = "Employee activated successfully" });
        }

        // PUT: /api/admin/UserManagement/{employeeId}/deactivate
        [HttpPut("{employeeId}/deactivate")]
        public async Task<IActionResult> DeactivateEmployee(string employeeId)
        {
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.EmployeeId == employeeId);
            if (employee == null)
                return NotFound(new { message = "Employee not found" });

            // Prevent deactivating the last active admin
            var hasAdminRole = await _context.Employee_Roles
                .AnyAsync(er => er.EmployeeId == employeeId && er.Role.RoleName == "Admin");

            if (hasAdminRole)
            {
                var activeAdminCount = await _context.Employees
                    .Where(e => e.IsActive && e.EmployeeId != employeeId)
                    .Join(_context.Employee_Roles, e => e.EmployeeId, er => er.EmployeeId, (e, er) => new { e, er })
                    .Join(_context.Roles, x => x.er.RoleId, r => r.RoleId, (x, r) => new { x.e, x.er, r })
                    .Where(x => x.r.RoleName == "Admin")
                    .Select(x => x.e.EmployeeId)
                    .Distinct()
                    .CountAsync();

                if (activeAdminCount == 0)
                {
                    return BadRequest(new { message = "Cannot deactivate the last active administrator. The system must always have at least one active admin." });
                }
            }

            employee.IsActive = false;
            employee.UpdatedAtUtc = DateTime.UtcNow;
            
            await _context.SaveChangesAsync();

            return Ok(new { message = "Employee deactivated successfully" });
        }

        // GET: /api/admin/UserManagement/roles
        [HttpGet("roles")]
        public async Task<IActionResult> GetAllRoles()
        {
            var roles = await _context.Roles.Select(r => new RoleDto
            {
                RoleId = r.RoleId,
                RoleName = r.RoleName
            }).ToListAsync();

            return Ok(roles);
        }
    }
}