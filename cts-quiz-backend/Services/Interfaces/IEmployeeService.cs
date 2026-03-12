using cts_quiz_backend.Models;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface IEmployeeService
    {
        Task<Employee?> GetByEmployeeIdAsync(string employeeId);
        Task<Employee?> GetByEmailAsync(string email);
        Task<Employee> CreateAsync(Employee employee);
        Task<bool> ExistsAsync(string employeeId);
    }
}