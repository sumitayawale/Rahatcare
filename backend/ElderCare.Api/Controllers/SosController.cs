using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Controllers;

/// <summary>
/// One-tap emergency alert. MVP: visible on the admin dashboard.
/// Planned (Phase 2): SMS/WhatsApp to emergency contact + call-centre escalation.
/// </summary>
[Authorize, Route("api/sos")]
public class SosController(AppDbContext db, MedicalIdService medical) : ApiControllerBase
{
    [Authorize(Roles = "Elder"), HttpPost]
    public async Task<SosDto> Raise(SosRequest req)
    {
        var alert = new SosAlert { ElderId = CurrentUserId, Message = string.IsNullOrWhiteSpace(req.Message) ? "Elder needs urgent help" : req.Message.Trim() };
        db.SosAlerts.Add(alert);
        await db.SaveChangesAsync();
        await db.Entry(alert).Reference(a => a.Elder).LoadAsync();
        return alert.ToDto();
    }

    /// <summary>Admin: alerts with the elder's Medical ID (CR-029), so the team has it at hand in an emergency.</summary>
    [Authorize(Roles = "Admin"), HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IEnumerable<SosDto>> List([FromQuery] bool activeOnly = true)
    {
        var alerts = await db.SosAlerts.Include(a => a.Elder).Include(a => a.RaisedBy).Where(a => !activeOnly || !a.Resolved)
            .OrderByDescending(a => a.CreatedAt).ToListAsync();
        var medicalIds = await medical.GetManyAsync(alerts.Select(a => a.ElderId));
        return alerts.Select(a => a.ToDto() with { MedicalId = medicalIds.GetValueOrDefault(a.ElderId, MedicalIdService.Empty) });
    }

    [Authorize(Roles = "Admin"), HttpPost("{id:int}/resolve")]
    public async Task<IActionResult> Resolve(int id)
    {
        var a = await db.SosAlerts.Include(x => x.Elder).Include(x => x.RaisedBy).FirstOrDefaultAsync(x => x.Id == id);
        if (a is null) return NotFound();
        a.Resolved = true;
        a.ResolvedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(a.ToDto());
    }
}
