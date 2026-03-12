using cts_quiz_backend.Models;
using cts_quiz_backend.Services.Interfaces;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace cts_quiz_backend.Services.Implementations
{
    public class TokenService : ITokenService
    {
        private readonly IConfiguration _config;
        
        public TokenService(IConfiguration config) => _config = config;

        public string CreateToken(Employee user, IEnumerable<string> roles)
        {
            var jwt = _config.GetSection("Jwt");
            var expires = DateTime.UtcNow.AddMinutes(int.Parse(jwt["ExpiresMinutes"] ?? "60"));
            
            var claims = new List<Claim>
            {
                new Claim("sub", user.EmployeeId),  // Use simple "sub" claim for EmployeeId
                new Claim("employeeId", user.EmployeeId),  // Also add employeeId for backwards compatibility
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim("name", $"{user.FirstName} {user.LastName}")
            };
            
            claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

            var keyBytes = Convert.FromBase64String(_config["Jwt:Key"]!);
            var key = new SymmetricSecurityKey(keyBytes);
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            
            var token = new JwtSecurityToken(
                issuer: jwt["Issuer"],
                audience: jwt["Audience"],
                claims: claims,
                expires: expires,
                signingCredentials: creds);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}

