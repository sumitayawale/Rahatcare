using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Controllers;

[Route("api/auth")]
public class AuthController(AppDbContext db, TokenService tokens) : ApiControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest req)
    {
        if (req.Role == UserRole.Admin) return Problem(detail: "Admin accounts cannot be self-registered", statusCode: 403);
        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email))
            return Problem(detail: "An account with this email already exists", statusCode: 409);

        var user = new User
        {
            FullName = req.FullName.Trim(), Email = email, Phone = req.Phone.Trim(), Role = req.Role,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
            Address = req.Address?.Trim() ?? "", EmergencyContact = req.EmergencyContact?.Trim() ?? "",
            Skills = req.Role == UserRole.Caregiver ? string.Join(',', req.Skills?.Distinct() ?? []) : "",
            Bio = req.Bio?.Trim() ?? "",
            IsVerified = false, // caregivers must be verified by an admin before taking jobs
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return Ok(new AuthResponse(tokens.Create(user), user.ToDto()));
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            return Problem(detail: "Email or password is incorrect", statusCode: 401);
        return Ok(new AuthResponse(tokens.Create(user), user.ToDto()));
    }

    [Authorize, HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var user = await db.Users.FindAsync(CurrentUserId);
        return user is null ? NotFound() : Ok(user.ToDto());
    }
}
