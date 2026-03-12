using cts_quiz_backend.Data;
using cts_quiz_backend.Models;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace cts_quiz_backend.Services.Implementations
{
    public class EmployeeService : IEmployeeService
    {
        private readonly QuizDbContext _context;

        public EmployeeService(QuizDbContext context)
        {
            _context = context;
        }

        public async Task<Employee?> GetByEmployeeIdAsync(string employeeId)
        {
            return await _context.Employees
                .FirstOrDefaultAsync(e => e.EmployeeId == employeeId);
        }

        public async Task<Employee?> GetByEmailAsync(string email)
        {
            return await _context.Employees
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
                .AnyAsync(e => e.EmployeeId == employeeId);
        }
    }
}