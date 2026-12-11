using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElderCare.Api.Controllers;

/// <summary>
/// CR-019: family members arranging care for elders who don't use the app themselves.
/// The family user always comes from the JWT; elder ids in the URL are checked against ManagedByUserId (404 otherwise).
/// </summary>
[Authorize(Roles = "Family"), Route("api/family")]
public class FamilyController(FamilyService family, BookingService bookings, CarePlanService plans, TimeProvider clock) : ApiControllerBase
{
    [HttpGet("elders")]
    public Task<IActionResult> Elders() =>
        Run(async () => (await family.ListEldersAsync(CurrentUserId)).Select(e => e.ToManagedDto()).ToList());

    [HttpGet("elders/{id:int}")]
    public Task<IActionResult> Elder(int id) => Run(async () => (await family.GetElderAsync(CurrentUserId, id)).ToManagedDto());

    [HttpPost("elders")]
    public Task<IActionResult> AddElder(UpsertManagedElderRequest req) =>
        Run(async () => (await family.AddElderAsync(CurrentUserId, req)).ToManagedDto());

    [HttpPut("elders/{id:int}")]
    public Task<IActionResult> UpdateElder(int id, UpsertManagedElderRequest req) =>
        Run(async () => (await family.UpdateElderAsync(CurrentUserId, id, req)).ToManagedDto());

    /// <summary>Book a service for a managed elder. Priced in the elder's currency; visits covered by an active, paid plan are marked "Included in plan".</summary>
    [HttpPost("elders/{id:int}/bookings")]
    public Task<IActionResult> Book(int id, CreateBookingRequest req) =>
        Run(async () =>
        {
            var elder = await family.GetElderAsync(CurrentUserId, id);
            return (await bookings.CreateAsync(elder.Id, req, bookedByUserId: CurrentUserId)).ToDto(CurrentUserId, UserRole.Family);
        });

    [HttpPost("elders/{id:int}/sos")]
    public Task<IActionResult> Sos(int id, FamilySosRequest req) =>
        Run(async () => (await family.RaiseSosAsync(CurrentUserId, id, req.Message)).ToDto());

    /// <summary>Request a care plan for a managed elder; an admin activates it after payment is received.</summary>
    [HttpPost("elders/{id:int}/plan")]
    public Task<IActionResult> RequestPlan(int id, RequestPlanRequest req) =>
        Run(async () => (await plans.RequestAsync(CurrentUserId, id, req.CarePlanId)).ToDto());

    [HttpGet("subscriptions")]
    public Task<IActionResult> Subscriptions() =>
        Run(async () => (await plans.ListAsync(familyUserId: CurrentUserId)).Select(s => s.ToDto()).ToList());

    /// <summary>Monthly summary: plan status, allowance used this month and this month's visits.</summary>
    [HttpGet("elders/{id:int}/summary")]
    public Task<IActionResult> Summary(int id) =>
        Run(async () =>
        {
            var elder = await family.GetElderAsync(CurrentUserId, id);
            var now = clock.GetUtcNow().UtcDateTime;
            var (start, end) = CareCalendar.MonthOf(elder.Country, now);
            var sub = await plans.CurrentForElderAsync(elder.Id);
            var allowance = sub is { Status: SubscriptionStatus.Active } ? await plans.AllowanceAsync(sub, now) : [];
            var visits = (await bookings.ForUserAsync(CurrentUserId, UserRole.Family))
                .Where(b => b.ElderId == elder.Id && b.ScheduledAt >= start && b.ScheduledAt < end)
                .OrderBy(b => b.ScheduledAt).Select(b => b.ToDto(CurrentUserId, UserRole.Family)).ToList();
            return new ElderSummaryDto(elder.ToManagedDto(), sub?.ToDto(), allowance, start, end, visits);
        });
}

/// <summary>CR-019: the care plan catalogue (public information, like the service list).</summary>
[Route("api/plans")]
public class PlansController(CarePlanService plans) : ApiControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<CarePlanDto>> List() => (await plans.ListPlansAsync()).Select(p => p.ToDto());
}
