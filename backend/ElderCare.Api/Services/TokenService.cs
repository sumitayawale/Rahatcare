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
    /// <summary>CR-009: short-lived access token (sent as an httpOnly cookie, or as a Bearer header).</summary>
    public int AccessTokenMinutes { get; set; } = 30;
    /// <summary>CR-009: rotating refresh token lifetime (httpOnly cookie limited to /api/auth).</summary>
    public int RefreshTokenDays { get; set; } = 7;
    /// <summary>CR-015: a just-rotated refresh token presented again within this many seconds (another tab) is not treated as theft.</summary>
    public int RefreshReuseGraceSeconds { get; set; } = 30;
}

public class TokenService(JwtOptions options)
{
    /// <summary>CR-011: the user's security stamp at the time the access token was issued.</summary>
    public const string SecurityStampClaim = "rc_stamp";

    public string Create(User user)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(SecurityStampClaim, user.SecurityStamp), // CR-011
        };
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(options.Issuer, options.Audience, claims,
            expires: DateTime.UtcNow.AddMinutes(options.AccessTokenMinutes), signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
