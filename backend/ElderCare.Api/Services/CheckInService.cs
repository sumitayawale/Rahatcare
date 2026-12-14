using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-027: daily "I'm OK" check-in.
/// - "Today" and the deadline are in the elder's local time (CareCalendar: India IST, UAE GST).
/// - One check-in per elder per local day (unique index); a second tap just reports "already done".
/// - Missed check-ins are worked out when someone looks (admin dashboard, family page) — no background job: nothing is
///   sent anywhere yet (SMS/WhatsApp notifications are a later change), so an alert only matters when it is read, and
///   computing it on read can't get out of step with the data. The team closes a missed check-in with "Called — all fine"
///   or "Escalate to SOS" (stored per elder and local day).
/// </summary>
public class CheckInService(AppDbContext db, TimeProvider clock)
{
    public const int DefaultDeadlineMinutes = 11 * 60;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static string FormatMinutes(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";

    public async Task<User> ElderAsync(int elderId) =>
        await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder)
        ?? throw new BookingException("Elder not found", 404);

    public async Task<CheckInStatusDto> StatusAsync(int elderId)
    {
        var elder = await ElderAsync(elderId);
        var today = CareCalendar.LocalDateKey(elder.Country, Now);
        var done = await db.CheckIns.AsNoTracking().Include(c => c.ConfirmedBy)
            .FirstOrDefaultAsync(c => c.ElderId == elderId && c.LocalDate == today);
        var missed = done is null && elder.CheckInEnabled
            && Now >= CareCalendar.LocalToUtc(elder.Country, today, elder.CheckInDeadlineMinutes)
            && !await db.MissedCheckInResolutions.AnyAsync(r => r.ElderId == elderId && r.LocalDate == today);
        return new CheckInStatusDto(elder.Id, elder.FullName, elder.Country.ToString(), elder.CheckInEnabled,
            FormatMinutes(elder.CheckInDeadlineMinutes), CareCalendar.ZoneLabel(elder.Country), today, done is not null,
            done?.ConfirmedBy?.FullName, done?.ConfirmedByRole.ToString(), done?.CreatedAt, missed);
    }

    /// <summary>Records today's check-in (idempotent: a second confirmation the same local day changes nothing).</summary>
    public async Task<CheckInStatusDto> ConfirmAsync(int elderId, int byUserId, UserRole byRole)
    {
        var elder = await ElderAsync(elderId);
        var today = CareCalendar.LocalDateKey(elder.Country, Now);
        if (!await db.CheckIns.AnyAsync(c => c.ElderId == elderId && c.LocalDate == today))
        {
            var checkIn = new CheckIn { ElderId = elderId, LocalDate = today, ConfirmedByUserId = byUserId, ConfirmedByRole = byRole, CreatedAt = Now };
            db.CheckIns.Add(checkIn);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { /* someone else confirmed at the same moment: fine */ }
            finally { db.Entry(checkIn).State = EntityState.Detached; }
        }
        return await StatusAsync(elderId);
    }

    /// <summary>A caregiver confirms for the elder they are visiting today (their Accepted / InProgress booking).</summary>
    public async Task<CheckInStatusDto> ConfirmByCaregiverAsync(int bookingId, int caregiverId)
    {
        var b = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == bookingId && x.CaregiverId == caregiverId
                    && (x.Status == BookingStatus.Accepted || x.Status == BookingStatus.InProgress))
                ?? throw new BookingException("You can confirm only for an elder you are visiting", 403);
        if (CareCalendar.LocalDateKey(b.Country, b.ScheduledAt) != CareCalendar.LocalDateKey(b.Country, Now))
            throw new BookingException("You can confirm only on the day of your visit", 403);
        return await ConfirmAsync(b.ElderId, caregiverId, UserRole.Caregiver);
    }

    public async Task<CheckInStatusDto> UpdateSettingsAsync(int elderId, CheckInSettingsRequest req)
    {
        var elder = await db.Users.FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder)
                    ?? throw new BookingException("Elder not found", 404);
        elder.CheckInEnabled = req.Enabled ?? elder.CheckInEnabled;
        if (!string.IsNullOrEmpty(req.Deadline))
        {
            var parts = req.Deadline.Split(':');
            elder.CheckInDeadlineMinutes = int.Parse(parts[0]) * 60 + int.Parse(parts[1]);
        }
        await db.SaveChangesAsync();
        db.Entry(elder).State = EntityState.Detached;
        return await StatusAsync(elderId);
    }

    /// <summary>Elders with check-in on whose deadline has passed today with no check-in and no answer from the team.</summary>
    public async Task<List<MissedCheckInDto>> MissedAsync()
    {
        var now = Now;
        var elders = await db.Users.AsNoTracking().Include(u => u.ManagedBy)
            .Where(u => u.Role == UserRole.Elder && u.CheckInEnabled).ToListAsync();
        var due = elders.Select(e => (Elder: e, Day: CareCalendar.LocalDateKey(e.Country, now)))
            .Select(x => (x.Elder, x.Day, DeadlineUtc: CareCalendar.LocalToUtc(x.Elder.Country, x.Day, x.Elder.CheckInDeadlineMinutes)))
            .Where(x => now >= x.DeadlineUtc).ToList();
        if (due.Count == 0) return [];
        var ids = due.Select(x => x.Elder.Id).ToList();
        var days = due.Select(x => x.Day).Distinct().ToList();
        var closed = (await db.CheckIns.AsNoTracking().Where(c => ids.Contains(c.ElderId) && days.Contains(c.LocalDate))
                .Select(c => new { c.ElderId, c.LocalDate }).ToListAsync())
            .Concat(await db.MissedCheckInResolutions.AsNoTracking().Where(r => ids.Contains(r.ElderId) && days.Contains(r.LocalDate))
                .Select(r => new { r.ElderId, r.LocalDate }).ToListAsync())
            .Select(x => (x.ElderId, x.LocalDate)).ToHashSet();
        return due.Where(x => !closed.Contains((x.Elder.Id, x.Day)))
            .OrderBy(x => x.DeadlineUtc)
            .Select(x => new MissedCheckInDto(x.Elder.Id, x.Elder.FullName, x.Elder.Phone,
                AddressRules.Format(x.Elder.AddressLine, x.Elder.Locality, x.Elder.City, x.Elder.Pincode), x.Elder.EmergencyContact,
                x.Elder.Country.ToString(), x.Day, FormatMinutes(x.Elder.CheckInDeadlineMinutes), x.DeadlineUtc,
                x.Elder.ManagedBy?.FullName, x.Elder.ManagedBy?.Phone))
            .ToList();
    }

    /// <summary>Admin closes today's missed check-in: "Called — all fine", or escalate to an SOS alert.</summary>
    public async Task<MissedCheckInAction> ResolveAsync(int elderId, MissedCheckInAction action, int adminId)
    {
        var missed = (await MissedAsync()).FirstOrDefault(m => m.ElderId == elderId)
                     ?? throw new BookingException("This elder has no open missed check-in", 409);
        await using var tx = await db.Database.BeginTransactionAsync();
        int? sosId = null;
        if (action == MissedCheckInAction.EscalatedToSos)
        {
            var sos = new SosAlert { ElderId = elderId, Message = "Missed the daily check-in — escalated by the RahatCare team", CreatedAt = Now };
            db.SosAlerts.Add(sos);
            await db.SaveChangesAsync();
            sosId = sos.Id;
        }
        db.MissedCheckInResolutions.Add(new MissedCheckInResolution
            { ElderId = elderId, LocalDate = missed.LocalDate, Action = action, ByUserId = adminId, SosAlertId = sosId, CreatedAt = Now });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { throw new BookingException("Someone else has just handled this missed check-in", 409); }
        await tx.CommitAsync();
        return action;
    }
}
