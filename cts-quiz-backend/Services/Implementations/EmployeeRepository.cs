using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Models;
using cts_quiz_backend.Services.Interfaces;

namespace cts_quiz_backend.Services.Implementations
{
    public class EmployeeRepository : IEmployeeRepository
    {
        private readonly Data.QuizDbContext _context;
        public EmployeeRepository(Data.QuizDbContext context)
        {
            _context = context;
        }

        public async Task<List<Employee>> GetAllEmployee()
        {
            return await _context.Employees
                .Include(e => e.EmployeeRoles)
                    .ThenInclude(er => er.Role)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<Employee?> GetByEmployeeId(string id)
        {
            return await _context.Employees
                .Include(e => e.EmployeeRoles)
                    .ThenInclude(er => er.Role)
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.EmployeeId == id);
        }

        public async Task<Employee> AddEmployee(Employee employee)
        {
            // Generate a unique EmployeeId if not provided
            if (string.IsNullOrEmpty(employee.EmployeeId))
            {
                employee.EmployeeId = "EMP" + Guid.NewGuid().ToString().Substring(0, 8).ToUpper();
            }
            
            employee.PasswordHash = new byte[0];
            employee.PasswordSalt = new byte[0];
            employee.CreatedAtUtc = DateTime.UtcNow;
            
            _context.Employees.Add(employee);
            await _context.SaveChangesAsync();
            
            return await GetByEmployeeId(employee.EmployeeId) ?? employee;
        }

        public async Task<Employee> UpdateEmployee(Employee employee)
        {
            var existingEmployee = await _context.Employees
                .FirstOrDefaultAsync(e => e.EmployeeId == employee.EmployeeId);
            
            if (existingEmployee == null)
            {
                throw new InvalidOperationException($"Employee with ID {employee.EmployeeId} not found");
            }
            
            existingEmployee.Email = employee.Email;
            existingEmployee.FirstName = employee.FirstName;
            existingEmployee.LastName = employee.LastName;
            existingEmployee.IsActive = employee.IsActive;
            existingEmployee.UpdatedAtUtc = DateTime.UtcNow;
            
            await _context.SaveChangesAsync();
            return existingEmployee;
        }

        public async Task<bool> DeleteEmployee(string id)
        {
            var employee = await _context.Employees
                .FirstOrDefaultAsync(e => e.EmployeeId == id);
            
            if (employee == null)
            {
                return false;
            }
            
            // First, remove all employee roles
            var employeeRoles = _context.Employee_Roles
                .Where(er => er.EmployeeId == employee.EmployeeId);
            _context.Employee_Roles.RemoveRange(employeeRoles);
            
            // Then remove the employee
            _context.Employees.Remove(employee);
            await _context.SaveChangesAsync();
            return true;
        }

        // Interface required methods
        public async Task<Employee?> GetByEmployeeIdAsync(string employeeId)
        {
            return await GetByEmployeeId(employeeId);
        }

        public async Task<Employee?> GetByEmailAsync(string email)
        {
            return await _context.Employees
                .Include(e => e.EmployeeRoles)
                    .ThenInclude(er => er.Role)
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Email == email);
        }

        public async Task<Employee> CreateAsync(Employee employee)
        {
            _context.Employees.Add(employee);
            await _context.SaveChangesAsync();
            return employee;
        }

        public async Task<bool> ExistsAsync(string employeeId)
        {
            return await _context.Employees
                .AsNoTracking()
                .AnyAsync(e => e.EmployeeId == employeeId);
        }
    }
}