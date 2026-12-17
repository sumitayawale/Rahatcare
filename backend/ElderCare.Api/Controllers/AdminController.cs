using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Controllers;

[Authorize(Roles = "Admin"), Route("api/admin")]
public class AdminController(AppDbContext db, BookingService bookings, CarePlanService plans, TimeProvider clock) : ApiControllerBase
{
    [HttpGet("stats")]
    public async Task<AdminStatsDto> Stats()
    {
        // CR-018: booking prices are snapshots; revenue is reported per currency (never added across currencies).
        var completed = await db.Bookings.Where(b => b.Status == BookingStatus.Completed)
            .Select(b => new { b.Currency, b.Price, b.CoveredByPlan }).ToListAsync();
        // CR-019 review: plan visits are paid for by the plan (already in plan revenue), so they are not booking revenue.
        var paid = completed.Where(x => !x.CoveredByPlan).ToList();
        var planVisits = completed.Where(x => x.CoveredByPlan).ToList();
        // CR-019: plan revenue = monthly price of active plans (AED), reported separately from booking GMV.
        // CR-022: a plan counts as active (and in plan revenue) only while its paid period runs; Active plans whose
        // paid period has ended are "payment due" until the admin records the next payment (or cancels).
        var now = clock.GetUtcNow().UtcDateTime;
        var activePlanPrices = await db.PlanSubscriptions
            .Where(s => s.Status == SubscriptionStatus.Active && s.CurrentPeriodEnd != null && s.CurrentPeriodEnd > now)
            .Select(s => new { s.Price, s.Currency }).ToListAsync();
        var paymentDue = await db.PlanSubscriptions
            .CountAsync(s => s.Status == SubscriptionStatus.Active && (s.CurrentPeriodEnd == null || s.CurrentPeriodEnd <= now));
        return new AdminStatsDto(
            await db.Users.CountAsync(u => u.Role == UserRole.Elder),
            await db.Users.CountAsync(u => u.Role == UserRole.Caregiver),
            await db.Users.CountAsync(u => u.Role == UserRole.Caregiver && !u.IsVerified),
            await db.Bookings.CountAsync(b => b.Status == BookingStatus.Requested || b.Status == BookingStatus.Accepted || b.Status == BookingStatus.InProgress),
            completed.Count,
            await db.SosAlerts.CountAsync(a => !a.Resolved),
            Money.Currencies.Select(c => new MoneyDto(paid.Where(x => x.Currency == c).Sum(x => x.Price), c)).ToList(),
            activePlanPrices.Count,
            await db.PlanSubscriptions.CountAsync(s => s.Status == SubscriptionStatus.Pending),
            // All plans are sold in AED today; never add amounts of different currencies.
            new MoneyDto(activePlanPrices.Where(p => p.Currency == Money.Aed).Sum(p => p.Price), Money.Aed),
            Money.Currencies.Select(c => new MoneyDto(planVisits.Where(x => x.Currency == c).Sum(x => x.Price), c)).ToList(),
            paymentDue);
    }

    [HttpGet("users")]
    public async Task<IEnumerable<UserDto>> Users([FromQuery] UserRole? role) =>
        (await db.Users.Where(u => role == null || u.Role == role).OrderByDescending(u => u.CreatedAt).ToListAsync())
            .Select(u => u.ToDto());

    /// <summary>
    /// CR-038: numbers the data step could not put into international form (old data), so the team can ask for a
    /// correct one. Doctors' numbers and old free-text emergency contacts that could not be read are listed too.
    /// </summary>
    [HttpGet("phones-to-fix")]
    public async Task<IEnumerable<PhoneToFixDto>> PhonesToFix()
    {
        var users = await db.Users.AsNoTracking().ToListAsync();
        var doctors = await db.MedicalInfos.AsNoTracking().Where(m => m.DoctorPhone != "").Select(m => new { m.ElderId, m.DoctorPhone }).ToListAsync();
        var byId = users.ToDictionary(u => u.Id);
        return users.Where(u => u.Phone.Length > 0 && !PhoneRules.IsE164(u.Phone))
                .Select(u => new PhoneToFixDto(u.Id, u.FullName, u.Role.ToString(), "Phone", u.Phone))
            .Concat(users.Where(u => u.Role == UserRole.Elder && !EmergencyContactRules.HasStructured(u) && u.EmergencyContact.Trim() != "")
                .Select(u => new PhoneToFixDto(u.Id, u.FullName, u.Role.ToString(), "Emergency contact", u.EmergencyContact)))
            .Concat(doctors.Where(d => !PhoneRules.IsE164(d.DoctorPhone) && byId.ContainsKey(d.ElderId))
                .Select(d => new PhoneToFixDto(d.ElderId, byId[d.ElderId].FullName, nameof(UserRole.Elder), "Doctor's phone", d.DoctorPhone)))
            .OrderBy(x => x.Name).ToList();
    }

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

    /// <summary>
    /// CR-032: set a caregiver's gender (existing caregivers start as "Prefer not to say"). There is no caregiver profile
    /// page yet, so the team updates it when a caregiver asks.
    /// </summary>
    [HttpPut("caregivers/{id:int}/gender")]
    public async Task<IActionResult> SetGender(int id, SetGenderRequest req)
    {
        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == id && x.Role == UserRole.Caregiver);
        if (u is null) return Problem(detail: "Caregiver not found", statusCode: 404);
        if (req.Gender is not { } g || !Enum.IsDefined(g)) return Problem(detail: "Please choose Female, Male or Prefer not to say", statusCode: 400);
        u.Gender = g;
        await db.SaveChangesAsync();
        return Ok(u.ToDto());
    }

    // ---------- CR-019: care plan subscriptions ----------

    /// <summary>List plan subscriptions, e.g. ?status=Pending for plans waiting for payment / activation.</summary>
    [HttpGet("subscriptions")]
    public async Task<IEnumerable<PlanSubscriptionDto>> Subscriptions([FromQuery] SubscriptionStatus? status) =>
        (await plans.ListAsync(status)).Select(s => s.ToDto());

    /// <summary>Payment received offline: activate the plan.</summary>
    [HttpPost("subscriptions/{id:int}/activate")]
    public Task<IActionResult> Activate(int id) => Run(async () => (await plans.ActivateAsync(id)).ToDto());

    /// <summary>CR-019 review: "Record next month's payment" — extends an active plan's paid period by one month.</summary>
    [HttpPost("subscriptions/{id:int}/renew")]
    public Task<IActionResult> Renew(int id) => Run(async () => (await plans.RenewAsync(id)).ToDto());

    [HttpPost("subscriptions/{id:int}/cancel")]
    public Task<IActionResult> CancelSubscription(int id) => Run(async () => (await plans.CancelAsync(id)).ToDto());
}

/// <summary>CR-027 missed check-ins and CR-028 call-back requests, for the operations team.</summary>
[Authorize(Roles = "Admin"), Route("api/admin")]
public class AdminSafetyController(CheckInService checkIns, CallbackService callbacks) : ApiControllerBase
{
    // ---------- CR-027: missed daily check-ins ----------

    [HttpGet("checkins/missed")]
    public Task<List<MissedCheckInDto>> MissedCheckIns() => checkIns.MissedAsync();

    /// <param name="day">The elder's local date of the miss ("yyyy-MM-dd"); omitted = their oldest open miss.</param>
    [HttpPost("checkins/missed/{elderId:int}/ok")]
    public Task<IActionResult> CalledAllFine(int elderId, [FromQuery] string? day) =>
        Run(async () => (await checkIns.ResolveAsync(elderId, day, MissedCheckInAction.CalledAllFine, CurrentUserId)).ToString());

    [HttpPost("checkins/missed/{elderId:int}/escalate")]
    public Task<IActionResult> EscalateToSos(int elderId, [FromQuery] string? day) =>
        Run(async () => (await checkIns.ResolveAsync(elderId, day, MissedCheckInAction.EscalatedToSos, CurrentUserId)).ToString());

    // ---------- CR-028: call-back requests ----------

    [HttpGet("callbacks")]
    public Task<List<CallbackDto>> Callbacks([FromQuery] bool openOnly = true) => callbacks.ListAsync(openOnly);

    [HttpPost("callbacks/{id:int}/done")]
    public Task<IActionResult> CallbackDone(int id) => Run(() => callbacks.DoneAsync(id, CurrentUserId));
}
