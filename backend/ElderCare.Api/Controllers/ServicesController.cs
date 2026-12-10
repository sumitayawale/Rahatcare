using ElderCare.Api.Data;
using ElderCare.Api.Dtos;
using ElderCare.Api.Domain;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Controllers;

[Route("api/services")]
public class ServicesController(AppDbContext db) : ApiControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<ServiceDto>> List([FromQuery] ServiceCategory? category, [FromQuery] bool includeInactive = false)
    {
        var q = db.Services.AsQueryable();
        if (!includeInactive) q = q.Where(s => s.IsActive);
        if (category.HasValue) q = q.Where(s => s.Category == category);
        return (await q.OrderBy(s => s.Category).ThenBy(s => s.PriceInr).ToListAsync()).Select(s => s.ToDto());
    }

    [Authorize(Roles = "Admin"), HttpPost]
    public async Task<ServiceDto> Create(UpsertServiceRequest req)
    {
        var s = new ServiceOffering();
        Apply(s, req);
        db.Services.Add(s);
        await db.SaveChangesAsync();
        return s.ToDto();
    }

    [Authorize(Roles = "Admin"), HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpsertServiceRequest req)
    {
        var s = await db.Services.FindAsync(id);
        if (s is null) return NotFound();
        Apply(s, req);
        await db.SaveChangesAsync();
        return Ok(s.ToDto());
    }

    private static void Apply(ServiceOffering s, UpsertServiceRequest r)
    {
        s.Category = r.Category; s.Name = r.Name.Trim(); s.Description = r.Description.Trim();
        s.DurationMinutes = r.DurationMinutes; s.PriceInr = r.PriceInr; s.PriceAed = r.PriceAed; s.IsActive = r.IsActive;
    }
}
