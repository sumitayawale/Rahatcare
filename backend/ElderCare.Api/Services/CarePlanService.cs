using System.Data;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-019: calendar months are counted in the elder's local time (India +05:30, UAE +04:00; neither has DST).
/// CR-014: the one place that maps a country to its time zone, also used for times in user-facing messages.
/// </summary>
public static class CareCalendar
{
    /// <summary>CR-014: short zone label shown with local times.</summary>
    public static string ZoneLabel(Country country) => country switch
    {
        Country.India => "IST",
        Country.UAE => "GST",
        _ => "UTC",
    };

    /// <summary>CR-014: a UTC instant as local time in the country, e.g. "11 Dec, 15:30 IST".</summary>
    public static string FormatLocal(Country country, DateTime utc) =>
        (DateTime.SpecifyKind(utc, DateTimeKind.Utc) + OffsetFor(country))
            .ToString("d MMM, HH:mm", System.Globalization.CultureInfo.InvariantCulture) + " " + ZoneLabel(country);

    /// <summary>CR-027: the local calendar date as "yyyy-MM-dd" (the check-in day).</summary>
    public static string LocalDateKey(Country country, DateTime utc) =>
        (DateTime.SpecifyKind(utc, DateTimeKind.Utc) + OffsetFor(country))
            .ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>CR-027: a local wall-clock time (minutes after midnight) on a local date, as a UTC instant.</summary>
    public static DateTime LocalToUtc(Country country, string localDateKey, int minutesAfterMidnight) =>
        DateTime.SpecifyKind(DateTime.ParseExact(localDateKey, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
            .AddMinutes(minutesAfterMidnight) - OffsetFor(country), DateTimeKind.Utc);

    /// <summary>CR-014: the local calendar date of a UTC instant, e.g. "31 Dec 2026".</summary>
    public static string FormatLocalDate(Country country, DateTime utc) =>
        (DateTime.SpecifyKind(utc, DateTimeKind.Utc) + OffsetFor(country))
            .ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);

    public static TimeSpan OffsetFor(Country country) => country switch
    {
        Country.India => TimeSpan.FromMinutes(330),
        Country.UAE => TimeSpan.FromHours(4),
        _ => TimeSpan.Zero,
    };

    /// <summary>The calendar month (elder's local time) containing <paramref name="utc"/>, as UTC instants [start, end).</summary>
    public static (DateTime Start, DateTime End) MonthOf(Country country, DateTime utc)
    {
        var offset = OffsetFor(country);
        var local = DateTime.SpecifyKind(utc, DateTimeKind.Utc) + offset;
        var startLocal = new DateTime(local.Year, local.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var start = DateTime.SpecifyKind(startLocal - offset, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(startLocal.AddMonths(1) - offset, DateTimeKind.Utc);
        return (start, end);
    }

    /// <summary>The same local wall-clock instant one calendar month later (e.g. 1 Jan 00:00 IST -> 1 Feb 00:00 IST), as UTC.</summary>
    public static DateTime AddMonth(Country country, DateTime utc)
    {
        var offset = OffsetFor(country);
        var local = DateTime.SpecifyKind(utc, DateTimeKind.Unspecified) + offset;
        return DateTime.SpecifyKind(local.AddMonths(1) - offset, DateTimeKind.Utc);
    }
}

/// <summary>
/// CR-019: care plans and subscriptions.
/// - A family member requests a plan for a managed elder -> Pending.
/// - An admin activates it after payment is received offline (no online payments yet), which pays the current
///   calendar month; "Record next month's payment" extends the paid period by a month. An admin can also cancel.
/// - While Active, bookings of included services scheduled inside the paid period are covered ("Included in plan",
///   no charge to the family; the booking keeps its normal value for the caregiver's share) up to the monthly
///   allowance; cancelled bookings free their slot. See <see cref="FindCoverAsync"/>.
/// </summary>
public class CarePlanService(AppDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private IQueryable<PlanSubscription> Subscriptions() => db.PlanSubscriptions.AsNoTracking()
        .Include(s => s.CarePlan!).ThenInclude(p => p.Items).ThenInclude(i => i.Service)
        .Include(s => s.Elder).Include(s => s.FamilyUser);

    public async Task<List<CarePlan>> ListPlansAsync() =>
        await db.CarePlans.AsNoTracking().Include(p => p.Items).ThenInclude(i => i.Service)
            .Where(p => p.IsActive).OrderBy(p => p.Id).ToListAsync();

    /// <summary>Family requests a plan for one of their own managed elders.</summary>
    public async Task<PlanSubscription> RequestAsync(int familyUserId, int elderId, int carePlanId)
    {
        // CR-043: re-run on a PostgreSQL serialization failure (two requests at the same moment), see DbRetry.
        var id = await DbRetry.RunAsync(db, async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var elder = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder && u.ManagedByUserId == familyUserId)
                        ?? throw new BookingException("Elder not found", 404);
            var plan = await db.CarePlans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == carePlanId && p.IsActive)
                       ?? throw new BookingException("Plan not found", 404);
            if (plan.ElderCountry != elder.Country)
                throw new BookingException($"This plan is for parents living in {plan.ElderCountry}");
            var open = await db.PlanSubscriptions.AsNoTracking()
                .FirstOrDefaultAsync(s => s.ElderId == elderId && (s.Status == SubscriptionStatus.Pending || s.Status == SubscriptionStatus.Active));
            if (open is { Status: SubscriptionStatus.Active, CurrentPeriodEnd: { } paidEnd })
                throw new BookingException($"This parent already has an active plan, paid until {PaidUntilText(elder.Country, paidEnd)}", 409);
            if (open is not null)
                throw new BookingException("This parent already has a plan (requested or active)", 409);

            var sub = new PlanSubscription
            {
                FamilyUserId = familyUserId, ElderId = elderId, CarePlanId = plan.Id, Status = SubscriptionStatus.Pending,
                Price = plan.Price, Currency = plan.Currency, CreatedAt = Now,
            };
            db.PlanSubscriptions.Add(sub);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return sub.Id;
        });
        return await GetAsync(id);
    }

    /// <summary>CR-014: the last paid day (the stored period end is exclusive: midnight local time), e.g. "31 Dec 2026 (IST)".</summary>
    public static string PaidUntilText(Country country, DateTime periodEndUtc) =>
        $"{CareCalendar.FormatLocalDate(country, periodEndUtc.AddTicks(-1))} ({CareCalendar.ZoneLabel(country)})";

    public async Task<PlanSubscription> GetAsync(int id) =>
        await Subscriptions().FirstOrDefaultAsync(s => s.Id == id) ?? throw new BookingException("Plan subscription not found", 404);

    public async Task<List<PlanSubscription>> ListAsync(SubscriptionStatus? status = null, int? familyUserId = null) =>
        await Subscriptions()
            .Where(s => (status == null || s.Status == status) && (familyUserId == null || s.FamilyUserId == familyUserId))
            .OrderByDescending(s => s.CreatedAt).ToListAsync();

    /// <summary>
    /// Admin: first payment received offline -> Active, paid for the current calendar month (elder's local time).
    /// Calendar months keep the paid period aligned with the monthly allowance.
    /// </summary>
    public async Task<PlanSubscription> ActivateAsync(int id)
    {
        var sub = await GetAsync(id);
        var now = Now;
        var (start, end) = CareCalendar.MonthOf(sub.Elder!.Country, now);
        var rows = await db.PlanSubscriptions.Where(s => s.Id == id && s.Status == SubscriptionStatus.Pending)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.Status, SubscriptionStatus.Active).SetProperty(s => s.ActivatedAt, now)
                .SetProperty(s => s.CurrentPeriodStart, start).SetProperty(s => s.CurrentPeriodEnd, end)
                .SetProperty(s => s.PaidMonths, 1).SetProperty(s => s.LastPaymentAt, now));
        if (rows == 0) throw new BookingException($"Only a pending plan can be activated (this one is {sub.Status})", 409);
        return await GetAsync(id);
    }

    /// <summary>
    /// Admin: "Record next month's payment" — extends the paid period by one calendar month (elder's local time).
    /// The update is conditional on the period end we read, so two clicks at once extend it only once.
    /// </summary>
    public async Task<PlanSubscription> RenewAsync(int id)
    {
        var sub = await GetAsync(id);
        if (sub.Status != SubscriptionStatus.Active || sub.CurrentPeriodEnd is not { } end)
            throw new BookingException($"Only an active plan can be renewed (this one is {sub.Status})", 409);
        var newEnd = CareCalendar.AddMonth(sub.Elder!.Country, end);
        var now = Now;
        var rows = await db.PlanSubscriptions
            .Where(s => s.Id == id && s.Status == SubscriptionStatus.Active && s.CurrentPeriodEnd == end)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.CurrentPeriodEnd, newEnd)
                .SetProperty(s => s.PaidMonths, s => s.PaidMonths + 1).SetProperty(s => s.LastPaymentAt, now));
        if (rows == 0) throw new BookingException("This plan changed in the meantime. Please refresh and try again.", 409);
        return await GetAsync(id);
    }

    /// <summary>Admin: cancel a pending or active plan. Visits already booked stay as they are.</summary>
    public async Task<PlanSubscription> CancelAsync(int id)
    {
        var sub = await GetAsync(id);
        var now = Now;
        var rows = await db.PlanSubscriptions
            .Where(s => s.Id == id && (s.Status == SubscriptionStatus.Pending || s.Status == SubscriptionStatus.Active))
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.Status, SubscriptionStatus.Cancelled).SetProperty(s => s.CancelledAt, now));
        if (rows == 0) throw new BookingException($"This plan is already {sub.Status}", 409);
        return await GetAsync(id);
    }

    /// <summary>The elder's current subscription (Active, else Pending), or null.</summary>
    public async Task<PlanSubscription?> CurrentForElderAsync(int elderId) =>
        await Subscriptions().Where(s => s.ElderId == elderId && s.Status != SubscriptionStatus.Cancelled)
            .OrderBy(s => s.Status == SubscriptionStatus.Active ? 0 : 1).ThenByDescending(s => s.CreatedAt).FirstOrDefaultAsync();

    /// <summary>Visits used / included per plan service in the calendar month containing <paramref name="utc"/>.</summary>
    public async Task<List<AllowanceDto>> AllowanceAsync(PlanSubscription sub, DateTime utc)
    {
        var (start, end) = CareCalendar.MonthOf(sub.Elder!.Country, utc);
        var used = await db.Bookings.AsNoTracking()
            .Where(b => b.PlanSubscriptionId == sub.Id && b.CoveredByPlan && b.Status != BookingStatus.Cancelled
                        && b.ScheduledAt >= start && b.ScheduledAt < end)
            .GroupBy(b => b.ServiceOfferingId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        return sub.CarePlan!.Items.OrderBy(i => i.Id).Select(i => new AllowanceDto(i.ServiceOfferingId, i.Service?.Name ?? "",
            used.FirstOrDefault(u => u.Key == i.ServiceOfferingId)?.Count ?? 0, i.VisitsPerMonth)).ToList();
    }

    /// <summary>
    /// The Active subscription that covers a new booking of <paramref name="serviceId"/> for this elder on
    /// <paramref name="scheduledAtUtc"/>, or null if none, the visit is outside the paid period, or the month's allowance is used up.
    /// Counts covered, non-cancelled bookings in the calendar month of the visit (elder's local time).
    /// Must run inside the caller's serializable transaction so concurrent bookings can't exceed the allowance.
    /// </summary>
    public static async Task<PlanSubscription?> FindCoverAsync(AppDbContext db, User elder, int serviceId, DateTime scheduledAtUtc)
    {
        var sub = await db.PlanSubscriptions.AsNoTracking().Include(s => s.CarePlan!).ThenInclude(p => p.Items)
            .FirstOrDefaultAsync(s => s.ElderId == elder.Id && s.Status == SubscriptionStatus.Active);
        if (sub?.CarePlan is null || sub.CarePlan.ElderCountry != elder.Country) return null;
        // CR-019 review: only visits inside the paid period are covered.
        if (sub.CurrentPeriodStart is not { } paidFrom || sub.CurrentPeriodEnd is not { } paidUntil
            || scheduledAtUtc < paidFrom || scheduledAtUtc >= paidUntil) return null;
        var item = sub.CarePlan.Items.FirstOrDefault(i => i.ServiceOfferingId == serviceId);
        if (item is null) return null;
        var (start, end) = CareCalendar.MonthOf(elder.Country, scheduledAtUtc);
        var used = await db.Bookings.CountAsync(b => b.PlanSubscriptionId == sub.Id && b.CoveredByPlan
            && b.ServiceOfferingId == serviceId && b.Status != BookingStatus.Cancelled
            && b.ScheduledAt >= start && b.ScheduledAt < end);
        return used < item.VisitsPerMonth ? sub : null;
    }
}
