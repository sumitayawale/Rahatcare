using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElderCare.Api.Controllers;

/// <remarks>
/// CR-002: every booking response goes through the viewer-aware mapping (Mapping.ToDto with the current user as viewer),
/// so elder contact details reach a caregiver only while they are the assigned caregiver on an active job.
/// </remarks>
[Authorize, Route("api/bookings")]
public class BookingsController(BookingService bookings, PayoutSettings payouts) : ApiControllerBase
{
    [Authorize(Roles = "Elder"), HttpPost]
    public Task<IActionResult> Create(CreateBookingRequest req) =>
        Run(async () => (await bookings.CreateAsync(CurrentUserId, req)).ToDto(CurrentUserId, CurrentRole));

    /// <summary>Elder: own bookings. Family: bookings of the elders they manage. Caregiver: assigned jobs. Admin: everything.</summary>
    [HttpGet("mine")]
    public Task<IActionResult> Mine() =>
        Run(async () =>
        {
            var (userId, role) = (CurrentUserId, CurrentRole);
            return (await bookings.ForUserAsync(userId, role)).Select(b => b.ToDto(userId, role)).ToList();
        });

    /// <summary>Verified caregivers only: open requests with a reduced view (no phone, full address or notes).</summary>
    [Authorize(Roles = "Caregiver"), HttpGet("open")]
    public Task<IActionResult> Open() =>
        Run(async () => (await bookings.OpenForCaregiverAsync(CurrentUserId)).Select(b => b.ToOpenJobDto(CurrentUserId)).ToList());

    /// <summary>CR-019 review: the caregiver's share of their completed visits (plan visits included), per currency.</summary>
    [Authorize(Roles = "Caregiver"), HttpGet("earnings")]
    public Task<IActionResult> Earnings() =>
        Run(async () =>
        {
            var done = (await bookings.ForUserAsync(CurrentUserId, Domain.UserRole.Caregiver)).Where(b => b.Status == Domain.BookingStatus.Completed);
            return new CaregiverEarningsDto(payouts.CaregiverSharePercent, payouts.ShareOf(done.Select(b => (b.Currency, b.Price))));
        });

    [Authorize(Roles = "Caregiver"), HttpPost("{id:int}/accept")]
    public Task<IActionResult> Accept(int id) =>
        Run(async () => (await bookings.AcceptAsync(id, CurrentUserId)).ToDto(CurrentUserId, CurrentRole));

    [Authorize(Roles = "Caregiver"), HttpPost("{id:int}/release")]
    public Task<IActionResult> Release(int id) =>
        Run(async () => (await bookings.ReleaseAsync(id, CurrentUserId)).ToDto(CurrentUserId, CurrentRole));

    [Authorize(Roles = "Caregiver"), HttpPost("{id:int}/start")]
    public Task<IActionResult> Start(int id) =>
        Run(async () => (await bookings.StartAsync(id, CurrentUserId)).ToDto(CurrentUserId, CurrentRole));

    [Authorize(Roles = "Caregiver"), HttpPost("{id:int}/complete")]
    public Task<IActionResult> Complete(int id) =>
        Run(async () => (await bookings.CompleteAsync(id, CurrentUserId)).ToDto(CurrentUserId, CurrentRole));

    [Authorize(Roles = "Elder,Admin,Family"), HttpPost("{id:int}/cancel")]
    public Task<IActionResult> Cancel(int id) =>
        Run(async () => (await bookings.CancelAsync(id, CurrentUserId, CurrentRole)).ToDto(CurrentUserId, CurrentRole));

    [Authorize(Roles = "Elder,Family"), HttpPost("{id:int}/rate")]
    public Task<IActionResult> Rate(int id, RateBookingRequest req) =>
        Run(async () => (await bookings.RateAsync(id, CurrentUserId, req, CurrentRole)).ToDto(CurrentUserId, CurrentRole));
}
