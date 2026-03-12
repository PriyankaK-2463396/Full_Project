using cts_quiz_backend.Models;

namespace cts_quiz_backend.Services.Interfaces
{
    public interface ITokenService
    {
        string CreateToken(Employee user, IEnumerable<string> roles);

    }
}
