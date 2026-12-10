using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ElderCare.Api.Domain;
using Microsoft.IdentityModel.Tokens;

namespace ElderCare.Api.Services;

public class JwtOptions
{
    public string Issuer { get; set; } = "ElderCare";
    public string Audience { get; set; } = "ElderCare";
    public string Key { get; set; } = "";
    public int ExpiryHours { get; set; } = 12;
}

public class TokenService(JwtOptions options)
{
    public string Create(User user)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
        };
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(options.Issuer, options.Audience, claims,
            expires: DateTime.UtcNow.AddHours(options.ExpiryHours), signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
