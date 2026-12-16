using System.Globalization;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-030: Medicines:MissedAfterMinutes — a dose not marked this long after its time counts as missed (default 120).
/// Batch B review: Medicines:MarkEarlyMinutes — a dose can be marked taken from this long before its time (default 60).
/// </summary>
public record MedicineSettings(int MissedAfterMinutes, int MarkEarlyMinutes = 60)
{
    public static MedicineSettings From(IConfiguration config)
    {
        var minutes = config.GetValue("Medicines:MissedAfterMinutes", 120);
        if (minutes is < 1 or > 24 * 60) throw new InvalidOperationException("Medicines:MissedAfterMinutes must be between 1 and 1440.");
        var early = config.GetValue("Medicines:MarkEarlyMinutes", 60);
        if (early is < 0 or > 24 * 60) throw new InvalidOperationException("Medicines:MarkEarlyMinutes must be between 0 and 1440.");
        return new MedicineSettings(minutes, early);
    }
}

/// <summary>
/// CR-030: medicine schedules and today's doses. Sensitive health data: never logged.
/// - Times are local times in the elder's zone (CareCalendar); "today" is the elder's local day.
/// - Doses are not stored in advance: the schedule is worked out per day from the medicines, and only "taken" marks are
///   stored (one per medicine, day and time slot). Missed = not marked within MissedAfterMinutes of the time — computed
///   on read, like CR-027 missed check-ins, with no background job.
/// - Batch B review: every change of times or on/off is a schedule version effective from that moment, so each day uses
///   the times valid on that day; edits never rewrite history, and days while a medicine was off never count.
/// - Yesterday's (local) doses are included when listing misses, so a late-evening dose isn't lost at midnight.
/// - A dose can be marked from MarkEarlyMinutes before its time, today or (late) for yesterday.
/// Access checks (who may read / mark for which elder) are done by the controllers with ids from the JWT.
/// </summary>
public class MedicineService(AppDbContext db, TimeProvider clock, MedicineSettings settings)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<User> ElderAsync(int elderId) =>
        await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder)
        ?? throw new BookingException("Elder not found", 404);

    public async Task<List<MedicineDto>> ListAsync(int elderId) =>
        (await db.Medicines.AsNoTracking().Where(m => m.ElderId == elderId).OrderByDescending(m => m.Active).ThenBy(m => m.Name).ToListAsync())
            .Select(ToDto).ToList();

    public async Task<List<MedicineDto>> ActiveAsync(int elderId) =>
        (await ListAsync(elderId)).Where(m => m.Active).ToList();

    public async Task<MedicineDto> CreateAsync(int elderId, UpsertMedicineRequest req)
    {
        var elder = await ElderAsync(elderId);
        var m = new Medicine { ElderId = elderId, CreatedAt = Now };
        Apply(m, req, elder.Country);
        m.Schedules.Add(new MedicineSchedule { EffectiveFrom = Now, Times = m.Times, Active = m.Active });
        db.Medicines.Add(m);
        await db.SaveChangesAsync();
        return ToDto(m);
    }

    public async Task<MedicineDto> UpdateAsync(int elderId, int medicineId, UpsertMedicineRequest req)
    {
        var elder = await ElderAsync(elderId);
        var m = await db.Medicines.FirstOrDefaultAsync(x => x.Id == medicineId && x.ElderId == elderId)
                ?? throw new BookingException("Medicine not found", 404);
        var (oldTimes, oldActive) = (m.Times, m.Active);
        Apply(m, req, elder.Country);
        // A new schedule version from now on; earlier days keep using the old one.
        if (m.Times != oldTimes || m.Active != oldActive)
            db.MedicineSchedules.Add(new MedicineSchedule { MedicineId = m.Id, EffectiveFrom = Now, Times = m.Times, Active = m.Active });
        await db.SaveChangesAsync();
        return ToDto(m);
    }

    private void Apply(Medicine m, UpsertMedicineRequest req, Country country)
    {
        var today = CareCalendar.LocalDateKey(country, Now);
        var times = req.Times.Select(NormalizeTime).Distinct().Order(StringComparer.Ordinal).ToList();
        if (times.Count is 0 or > MedicineLimits.MaxTimesPerDay) throw new BookingException("Please give 1 to 6 times a day");
        var start = req.StartDate ?? (m.StartDate == "" ? today : m.StartDate);
        ValidateDate(start);
        if (req.EndDate is not null)
        {
            ValidateDate(req.EndDate);
            if (string.CompareOrdinal(req.EndDate, start) < 0) throw new BookingException("The end date must be on or after the start date");
        }
        m.Name = req.Name.Trim();
        m.Dose = req.Dose?.Trim() ?? "";
        m.Times = string.Join(',', times);
        m.WithFood = req.WithFood is { } f && Enum.IsDefined(f) ? f : WithFood.Any;
        m.StartDate = start;
        m.EndDate = req.EndDate;
        m.Notes = req.Notes?.Trim() ?? "";
        m.Active = req.Active ?? true;
        m.UpdatedAt = Now;
    }

    private static string NormalizeTime(string t) =>
        TimeOnly.TryParseExact(t?.Trim(), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time.ToString("HH:mm", CultureInfo.InvariantCulture)
            : throw new BookingException($"'{t}' is not a time of day (use HH:mm, e.g. 08:00)");

    private static void ValidateDate(string d)
    {
        if (!DateOnly.TryParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new BookingException($"'{d}' is not a valid date");
    }

    private static int Minutes(string hhmm) => int.Parse(hhmm[..2]) * 60 + int.Parse(hhmm[3..]);

    /// <summary>
    /// The slots scheduled for one local day: (medicine, time, due instant). A slot belongs to the schedule version in
    /// force at its due time (with a minute's grace, so a medicine added at 08:00:30 still has its 08:00 dose).
    /// </summary>
    private static IEnumerable<(Medicine Medicine, string Time, DateTime DueUtc)> Slots(IEnumerable<Medicine> medicines, Country country, string day) =>
        medicines
            .Where(m => string.CompareOrdinal(m.StartDate, day) <= 0 && (m.EndDate is null || string.CompareOrdinal(day, m.EndDate) <= 0))
            .SelectMany(m =>
            {
                var versions = m.Schedules.OrderBy(v => v.EffectiveFrom).ToList();
                return versions.SelectMany((v, i) =>
                {
                    var from = v.EffectiveFrom.AddMinutes(-1);
                    var until = i + 1 < versions.Count ? versions[i + 1].EffectiveFrom.AddMinutes(-1) : DateTime.MaxValue;
                    return v.Active
                        ? v.TimeList.Select(t => (Medicine: m, Time: t, DueUtc: CareCalendar.LocalToUtc(country, day, Minutes(t))))
                            .Where(sl => sl.DueUtc >= from && sl.DueUtc < until)
                        : [];
                });
            })
            .OrderBy(s => s.DueUtc).ThenBy(s => s.Medicine.Name);

    private IQueryable<Medicine> MedicinesOf(IEnumerable<int> elderIds)
    {
        var ids = elderIds.ToList();
        return db.Medicines.AsNoTracking().Include(m => m.Schedules).Where(m => ids.Contains(m.ElderId));
    }

    private static string Yesterday(string day) =>
        DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private string StatusOf(DateTime dueUtc, MedicineDose? taken, DateTime now) =>
        taken is not null ? "Taken"
        : now < dueUtc ? "Upcoming"
        : now < dueUtc.AddMinutes(settings.MissedAfterMinutes) ? "Due"
        : "Missed";

    private async Task<List<DoseDto>> DosesForDayAsync(User elder, List<Medicine> medicines, string day, DateTime now)
    {
        var marks = await db.MedicineDoses.AsNoTracking().Include(d => d.MarkedBy)
            .Where(d => d.ElderId == elder.Id && d.LocalDate == day).ToListAsync();
        return Slots(medicines, elder.Country, day).Select(s =>
        {
            var taken = marks.FirstOrDefault(d => d.MedicineId == s.Medicine.Id && d.Time == s.Time);
            return new DoseDto(s.Medicine.Id, s.Medicine.Name, s.Medicine.Dose, s.Medicine.WithFood.ToString(), s.Time, s.DueUtc,
                StatusOf(s.DueUtc, taken, now), taken?.TakenAt, taken?.MarkedBy?.FullName, taken?.MarkedByRole.ToString(), day);
        }).ToList();
    }

    public async Task<TodayDosesDto> TodayAsync(int elderId)
    {
        var elder = await ElderAsync(elderId);
        var now = Now;
        var day = CareCalendar.LocalDateKey(elder.Country, now);
        var medicines = await MedicinesOf([elderId]).ToListAsync();
        var doses = await DosesForDayAsync(elder, medicines, day, now);
        var missedYesterday = (await DosesForDayAsync(elder, medicines, Yesterday(day), now)).Where(d => d.Status == "Missed").ToList();
        var next = doses.FirstOrDefault(d => d.Status == "Due") ?? doses.FirstOrDefault(d => d.Status == "Upcoming");
        return new TodayDosesDto(elder.Id, elder.FullName, elder.Country.ToString(), CareCalendar.ZoneLabel(elder.Country), day, doses, next,
            missedYesterday);
    }

    /// <summary>
    /// Marks a dose as taken (idempotent). Only slots scheduled for today or yesterday (local), and not earlier than
    /// MarkEarlyMinutes before the dose time.
    /// </summary>
    public async Task<TodayDosesDto> MarkTakenAsync(int elderId, int medicineId, string time, int byUserId, UserRole byRole, string? date = null)
    {
        var elder = await ElderAsync(elderId);
        var now = Now;
        var today = CareCalendar.LocalDateKey(elder.Country, now);
        var day = date ?? today;
        if (day != today && day != Yesterday(today)) throw new BookingException("You can mark doses only for today or yesterday");
        var medicine = await MedicinesOf([elderId]).FirstOrDefaultAsync(m => m.Id == medicineId)
                       ?? throw new BookingException("Medicine not found", 404);
        var slot = Slots([medicine], elder.Country, day).Where(s => s.Time == time).Select(s => (DateTime?)s.DueUtc).FirstOrDefault()
                   ?? throw new BookingException("This medicine is not due at that time");
        if (now < slot.AddMinutes(-settings.MarkEarlyMinutes))
            throw new BookingException($"You can mark this dose from {CareCalendar.FormatLocal(elder.Country, slot.AddMinutes(-settings.MarkEarlyMinutes))}");
        if (!await db.MedicineDoses.AnyAsync(d => d.MedicineId == medicineId && d.LocalDate == day && d.Time == time))
        {
            var dose = new MedicineDose { MedicineId = medicineId, ElderId = elderId, LocalDate = day, Time = time, TakenAt = now,
                MarkedByUserId = byUserId, MarkedByRole = byRole };
            db.MedicineDoses.Add(dose);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { /* marked by someone else at the same moment */ }
            finally { db.Entry(dose).State = EntityState.Detached; }
        }
        return await TodayAsync(elderId);
    }

    /// <summary>Today so far and the last 7 local days (including today): taken out of due (taken + missed).</summary>
    public async Task<AdherenceDto> AdherenceAsync(int elderId)
    {
        var elder = await ElderAsync(elderId);
        var now = Now;
        var medicines = await MedicinesOf([elderId]).ToListAsync();
        var today = DateOnly.ParseExact(CareCalendar.LocalDateKey(elder.Country, now), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var days = new List<DayAdherenceDto>();
        for (var i = 6; i >= 0; i--)
        {
            var day = today.AddDays(-i).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var doses = await DosesForDayAsync(elder, medicines, day, now);
            var taken = doses.Count(d => d.Status == "Taken");
            days.Add(new DayAdherenceDto(day, taken, taken + doses.Count(d => d.Status == "Missed")));
        }
        return new AdherenceDto(days[^1].Taken, days[^1].Due, days.Sum(d => d.Taken), days.Sum(d => d.Due), days);
    }

    /// <summary>
    /// Admin: elders with missed doses today or yesterday (local) — yesterday too, so a late-evening dose that turns
    /// missed after midnight still reaches the team. One day back is enough for a same-day follow-up; older misses show
    /// in the family's 7-day adherence. Computed on read.
    /// </summary>
    public async Task<List<MissedDosesDto>> MissedTodayAsync()
    {
        var now = Now;
        var elderIds = await db.Medicines.AsNoTracking().Select(m => m.ElderId).Distinct().ToListAsync();
        var elders = await db.Users.AsNoTracking().Include(u => u.ManagedBy).Where(u => elderIds.Contains(u.Id)).ToListAsync();
        var medicines = await MedicinesOf(elderIds).ToListAsync();
        var result = new List<MissedDosesDto>();
        foreach (var elder in elders)
        {
            var mine = medicines.Where(m => m.ElderId == elder.Id).ToList();
            var day = CareCalendar.LocalDateKey(elder.Country, now);
            var missed = (await DosesForDayAsync(elder, mine, Yesterday(day), now))
                .Concat(await DosesForDayAsync(elder, mine, day, now))
                .Where(d => d.Status == "Missed").ToList();
            if (missed.Count > 0)
                result.Add(new MissedDosesDto(elder.Id, elder.FullName, elder.Phone, elder.Country.ToString(),
                    elder.ManagedBy?.FullName, elder.ManagedBy?.Phone, missed));
        }
        return result.OrderBy(r => r.Missed.Min(d => d.DueAt)).ToList();
    }

    /// <summary>The elder a caregiver is visiting today (their Accepted / InProgress booking whose visit is today).</summary>
    public async Task<int> ElderOfTodaysVisitAsync(int bookingId, int caregiverId)
    {
        var b = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == bookingId && x.CaregiverId == caregiverId
                    && (x.Status == BookingStatus.Accepted || x.Status == BookingStatus.InProgress))
                ?? throw new BookingException("You can see medicines only for an elder you are visiting", 403);
        if (CareCalendar.LocalDateKey(b.Country, b.ScheduledAt) != CareCalendar.LocalDateKey(b.Country, Now))
            throw new BookingException("You can mark medicines only on the day of your visit", 403);
        return b.ElderId;
    }

    public static MedicineDto ToDto(Medicine m) => new(m.Id, m.Name, m.Dose, m.TimeList.ToList(), m.WithFood.ToString(), m.StartDate,
        m.EndDate, m.Notes, m.Active);
}
