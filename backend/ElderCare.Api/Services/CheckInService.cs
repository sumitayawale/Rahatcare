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
///   or "Escalate to SOS" (stored per elder and local day). An unhandled miss stays open across local midnights for up
///   to <see cref="MissLookbackDays"/> days (batch A review). Switching check-in off stops listing that elder's misses.
/// </summary>
public class CheckInService(AppDbContext db, TimeProvider clock)
{
    public const int DefaultDeadlineMinutes = 11 * 60;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static string FormatMinutes(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";

    public async Task<User> ElderAsync(int elderId) =>
        await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder)
        ?? throw new BookingException("Elder not found", 404);

    /// <summary>
    /// How far back unhandled misses are kept (batch A review): a missed check-in stays listed — for the team and on the
    /// family card — until the team marks it handled, across local midnights, for up to this many days. A miss that nobody
    /// has handled for a week is stale for a safety alert (the elder has almost certainly been contacted or checked in
    /// since), and the bound keeps the work done on each read small.
    /// </summary>
    public const int MissLookbackDays = 7;

    private static string AddDays(string day, int days) =>
        DateOnly.ParseExact(day, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).AddDays(days)
            .ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Open misses of the given elders: local days in the look-back window whose deadline has passed, after check-in was
    /// switched on, with no check-in and no team action for that day. A check-in on a later day does not close an older
    /// miss — the team still decides (e.g. call to ask what happened that day).
    /// </summary>
    private async Task<List<(User Elder, string Day, DateTime DeadlineUtc)>> OpenMissesAsync(List<User> elders, DateTime now)
    {
        var candidates = new List<(User Elder, string Day, DateTime DeadlineUtc)>();
        foreach (var e in elders.Where(e => e.CheckInEnabled))
        {
            var today = CareCalendar.LocalDateKey(e.Country, now);
            for (var back = 0; back < MissLookbackDays; back++)
            {
                var day = AddDays(today, -back);
                var deadline = CareCalendar.LocalToUtc(e.Country, day, e.CheckInDeadlineMinutes);
                if (now >= deadline && (e.CheckInEnabledAt is null || deadline >= e.CheckInEnabledAt)) candidates.Add((e, day, deadline));
            }
        }
        if (candidates.Count == 0) return [];
        var ids = candidates.Select(c => c.Elder.Id).Distinct().ToList();
        var oldest = candidates.Min(c => c.Day);
        var closed = (await db.CheckIns.AsNoTracking().Where(c => ids.Contains(c.ElderId) && string.Compare(c.LocalDate, oldest) >= 0)
                .Select(c => new { c.ElderId, c.LocalDate }).ToListAsync())
            .Concat(await db.MissedCheckInResolutions.AsNoTracking().Where(r => ids.Contains(r.ElderId) && string.Compare(r.LocalDate, oldest) >= 0)
                .Select(r => new { r.ElderId, r.LocalDate }).ToListAsync())
            .Select(x => (x.ElderId, x.LocalDate)).ToHashSet();
        return candidates.Where(c => !closed.Contains((c.Elder.Id, c.Day))).ToList();
    }

    public async Task<CheckInStatusDto> StatusAsync(int elderId)
    {
        var elder = await ElderAsync(elderId);
        var now = Now;
        var today = CareCalendar.LocalDateKey(elder.Country, now);
        var done = await db.CheckIns.AsNoTracking().Include(c => c.ConfirmedBy)
            .FirstOrDefaultAsync(c => c.ElderId == elderId && c.LocalDate == today);
        var open = (await OpenMissesAsync([elder], now)).Select(m => m.Day).OrderDescending(StringComparer.Ordinal).ToList();
        var teamToday = await db.MissedCheckInResolutions.AsNoTracking()
            .Where(r => r.ElderId == elderId && r.LocalDate == today).Select(r => (MissedCheckInAction?)r.Action).FirstOrDefaultAsync();
        return new CheckInStatusDto(elder.Id, elder.FullName, elder.Country.ToString(), elder.CheckInEnabled,
            FormatMinutes(elder.CheckInDeadlineMinutes), CareCalendar.ZoneLabel(elder.Country), today, done is not null,
            done?.ConfirmedBy?.FullName, done?.ConfirmedByRole.ToString(), done?.CreatedAt, open.Contains(today), open,
            teamToday?.ToString());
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

    /// <summary>
    /// A caregiver confirms for the elder they are with: only on their own visit that is InProgress (they are there now)
    /// and scheduled for today (batch A review).
    /// </summary>
    public async Task<CheckInStatusDto> ConfirmByCaregiverAsync(int bookingId, int caregiverId)
    {
        var b = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == bookingId && x.CaregiverId == caregiverId
                    && x.Status == BookingStatus.InProgress)
                ?? throw new BookingException("You can confirm only during a visit you have started", 403);
        if (CareCalendar.LocalDateKey(b.Country, b.ScheduledAt) != CareCalendar.LocalDateKey(b.Country, Now))
            throw new BookingException("You can confirm only on the day of your visit", 403);
        return await ConfirmAsync(b.ElderId, caregiverId, UserRole.Caregiver);
    }

    public async Task<CheckInStatusDto> UpdateSettingsAsync(int elderId, CheckInSettingsRequest req)
    {
        var elder = await db.Users.FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder)
                    ?? throw new BookingException("Elder not found", 404);
        var enable = req.Enabled ?? elder.CheckInEnabled;
        if (enable && !elder.CheckInEnabled) elder.CheckInEnabledAt = Now; // days before switching on never count as missed
        elder.CheckInEnabled = enable;
        if (!string.IsNullOrEmpty(req.Deadline))
        {
            var parts = req.Deadline.Split(':');
            elder.CheckInDeadlineMinutes = int.Parse(parts[0]) * 60 + int.Parse(parts[1]);
        }
        await db.SaveChangesAsync();
        db.Entry(elder).State = EntityState.Detached;
        return await StatusAsync(elderId);
    }

    /// <summary>Open misses (see <see cref="OpenMissesAsync"/>), oldest first: one entry per elder and missed day.</summary>
    public async Task<List<MissedCheckInDto>> MissedAsync()
    {
        var elders = await db.Users.AsNoTracking().Include(u => u.ManagedBy)
            .Where(u => u.Role == UserRole.Elder && u.CheckInEnabled).ToListAsync();
        return (await OpenMissesAsync(elders, Now)).OrderBy(x => x.DeadlineUtc)
            .Select(x => new MissedCheckInDto(x.Elder.Id, x.Elder.FullName, x.Elder.Phone,
                AddressRules.Format(x.Elder.AddressLine, x.Elder.Locality, x.Elder.City, x.Elder.Pincode), EmergencyContactRules.Display(x.Elder),
                x.Elder.Country.ToString(), x.Day, FormatMinutes(x.Elder.CheckInDeadlineMinutes), x.DeadlineUtc,
                x.Elder.ManagedBy?.FullName, x.Elder.ManagedBy?.Phone, EmergencyContactRules.ToDto(x.Elder)))
            .ToList();
    }

    /// <summary>
    /// Admin closes one missed day ("yyyy-MM-dd" local; null = the elder's oldest open miss): "Called — all fine", or
    /// escalate to an SOS alert.
    /// </summary>
    public async Task<MissedCheckInAction> ResolveAsync(int elderId, string? day, MissedCheckInAction action, int adminId)
    {
        var missed = (await MissedAsync()).Where(m => m.ElderId == elderId && (day is null || m.LocalDate == day))
                     .OrderBy(m => m.LocalDate, StringComparer.Ordinal).FirstOrDefault()
                     ?? throw new BookingException("This elder has no open missed check-in for that day", 409);
        await using var tx = await db.Database.BeginTransactionAsync();
        int? sosId = null;
        if (action == MissedCheckInAction.EscalatedToSos)
        {
            var sos = new SosAlert { ElderId = elderId, CreatedAt = Now,
                Message = $"Missed the daily check-in on {missed.LocalDate} (due {missed.Deadline} {CareCalendar.ZoneLabel(Enum.Parse<Country>(missed.Country))}) — escalated by the RahatCare team" };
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
