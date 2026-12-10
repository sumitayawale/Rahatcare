using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Controllers;

[Authorize(Roles = "Admin"), Route("api/admin")]
public class AdminController(AppDbContext db) : ApiControllerBase
{
    [HttpGet("stats")]
    public async Task<AdminStatsDto> Stats()
    {
        var completedPrices = await db.Bookings.Where(b => b.Status == BookingStatus.Completed)
            .Select(b => b.Service!.Price).ToListAsync();
        return new AdminStatsDto(
            await db.Users.CountAsync(u => u.Role == UserRole.Elder),
            await db.Users.CountAsync(u => u.Role == UserRole.Caregiver),
            await db.Users.CountAsync(u => u.Role == UserRole.Caregiver && !u.IsVerified),
            await db.Bookings.CountAsync(b => b.Status == BookingStatus.Requested || b.Status == BookingStatus.Accepted || b.Status == BookingStatus.InProgress),
            completedPrices.Count,
            await db.SosAlerts.CountAsync(a => !a.Resolved),
            completedPrices.Sum());
    }

    [HttpGet("users")]
    public async Task<IEnumerable<UserDto>> Users([FromQuery] UserRole? role) =>
        (await db.Users.Where(u => role == null || u.Role == role).OrderByDescending(u => u.CreatedAt).ToListAsync())
            .Select(u => u.ToDto());

    [HttpPost("caregivers/{id:int}/verify")]
    public async Task<IActionResult> Verify(int id, [FromQuery] bool verified = true)
    {
        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == id && x.Role == UserRole.Caregiver);
        if (u is null) return NotFound();
        u.IsVerified = verified;
        await db.SaveChangesAsync();
        return Ok(u.ToDto());
    }
}
