using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-032: an elder's visit preferences ("Women caregivers only" default) and their past caregivers / favourites.
/// Past caregivers = caregivers who completed a visit for this elder; only their names are shown (never gender or
/// contact details). A ❤️ favourite can only be one of them. Callers pass an elder id they are allowed to act for.
/// </summary>
public class CaregiverChoiceService(AppDbContext db, TimeProvider clock)
{
    private async Task<User> ElderAsync(int elderId, bool tracked = false) =>
        await (tracked ? db.Users : db.Users.AsNoTracking()).FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder)
        ?? throw new BookingException("Elder not found", 404);

    public async Task<VisitPreferencesDto> PreferencesAsync(int elderId) =>
        new((await ElderAsync(elderId)).PrefersWomenCaregivers);

    public async Task<VisitPreferencesDto> SetPreferencesAsync(int elderId, VisitPreferencesRequest req)
    {
        var elder = await ElderAsync(elderId, tracked: true);
        elder.PrefersWomenCaregivers = req.WomenCaregiversOnly ?? elder.PrefersWomenCaregivers;
        await db.SaveChangesAsync();
        return new VisitPreferencesDto(elder.PrefersWomenCaregivers);
    }

    public async Task<List<PastCaregiverDto>> PastCaregiversAsync(int elderId)
    {
        await ElderAsync(elderId);
        var visits = await db.Bookings.AsNoTracking().Include(b => b.Caregiver)
            .Where(b => b.ElderId == elderId && b.Status == BookingStatus.Completed && b.CaregiverId != null)
            .Select(b => new { b.CaregiverId, b.Caregiver!.FullName, When = b.CompletedAt ?? b.ScheduledAt }).ToListAsync();
        var favourites = await db.FavouriteCaregivers.AsNoTracking().Where(f => f.ElderId == elderId).Select(f => f.CaregiverId).ToListAsync();
        return visits.GroupBy(v => v.CaregiverId!.Value)
            .Select(g => new PastCaregiverDto(g.Key, g.First().FullName, favourites.Contains(g.Key), g.Max(v => v.When)))
            .OrderByDescending(c => c.Favourite).ThenByDescending(c => c.LastVisit).ToList();
    }

    /// <summary>❤️ on/off for the caregiver of one of this elder's completed bookings.</summary>
    public async Task<List<PastCaregiverDto>> SetFavouriteAsync(int elderId, int bookingId, bool favourite)
    {
        var b = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == bookingId && x.ElderId == elderId)
                ?? throw new BookingException("Booking not found", 404);
        if (b.Status != BookingStatus.Completed || b.CaregiverId is not int caregiverId)
            throw new BookingException("You can mark a favourite after a completed visit", 409);
        var existing = await db.FavouriteCaregivers.FirstOrDefaultAsync(f => f.ElderId == elderId && f.CaregiverId == caregiverId);
        if (favourite && existing is null)
        {
            db.FavouriteCaregivers.Add(new FavouriteCaregiver { ElderId = elderId, CaregiverId = caregiverId, CreatedAt = clock.GetUtcNow().UtcDateTime });
            try { await db.SaveChangesAsync(); } catch (DbUpdateException) { /* already a favourite */ }
        }
        else if (!favourite && existing is not null)
        {
            db.FavouriteCaregivers.Remove(existing);
            await db.SaveChangesAsync();
        }
        db.ChangeTracker.Clear();
        return await PastCaregiversAsync(elderId);
    }
}
