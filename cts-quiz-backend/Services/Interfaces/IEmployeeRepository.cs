using cts_quiz_backend.Data;
using cts_quiz_backend.Models;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface IEmployeeRepository
    {
        // Existing interface methods
        Task<Employee?> GetByEmployeeIdAsync(string employeeId);
        Task<Employee?> GetByEmailAsync(string email);
        Task<Employee> CreateAsync(Employee employee);
        Task<bool> ExistsAsync(string employeeId);
        
        // Methods used by controllers
        Task<List<Employee>> GetAllEmployee();
        Task<Employee?> GetByEmployeeId(string id);
        Task<Employee> AddEmployee(Employee employee);
        Task<Employee> UpdateEmployee(Employee employee);
        Task<bool> DeleteEmployee(string id);
    }
}