using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Controllers;

[Authorize(Roles = "Admin"), Route("api/admin")]
public class AdminController(AppDbContext db, BookingService bookings) : ApiControllerBase
{
    [HttpGet("stats")]
    public async Task<AdminStatsDto> Stats()
    {
        // CR-018: booking prices are snapshots; revenue is reported per currency (never added across currencies).
        var completed = await db.Bookings.Where(b => b.Status == BookingStatus.Completed)
            .Select(b => new { b.Currency, b.Price }).ToListAsync();
        return new AdminStatsDto(
            await db.Users.CountAsync(u => u.Role == UserRole.Elder),
            await db.Users.CountAsync(u => u.Role == UserRole.Caregiver),
            await db.Users.CountAsync(u => u.Role == UserRole.Caregiver && !u.IsVerified),
            await db.Bookings.CountAsync(b => b.Status == BookingStatus.Requested || b.Status == BookingStatus.Accepted || b.Status == BookingStatus.InProgress),
            completed.Count,
            await db.SosAlerts.CountAsync(a => !a.Resolved),
            Money.Currencies.Select(c => new MoneyDto(completed.Where(x => x.Currency == c).Sum(x => x.Price), c)).ToList());
    }

    [HttpGet("users")]
    public async Task<IEnumerable<UserDto>> Users([FromQuery] UserRole? role) =>
        (await db.Users.Where(u => role == null || u.Role == role).OrderByDescending(u => u.CreatedAt).ToListAsync())
            .Select(u => u.ToDto());

    /// <summary>
    /// Verify (verified=true) or revoke (verified=false) a caregiver. CR-004: revoking returns their Accepted
    /// bookings to the open pool; InProgress visits are reported so operations can follow up.
    /// </summary>
    [HttpPost("caregivers/{id:int}/verify")]
    public Task<IActionResult> Verify(int id, [FromQuery] bool verified = true) =>
        Run(async () =>
        {
            var r = await bookings.SetCaregiverVerifiedAsync(id, verified);
            return new CaregiverVerificationDto(r.Caregiver.ToDto(), r.ReturnedToOpen, r.InProgress);
        });
}
