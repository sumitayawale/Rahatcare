using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElderCare.Api.Controllers;

[Authorize, Route("api/bookings")]
public class BookingsController(BookingService bookings) : ApiControllerBase
{
    [Authorize(Roles = "Elder"), HttpPost]
    public Task<IActionResult> Create(CreateBookingRequest req) =>
        Run(async () => (await bookings.CreateAsync(CurrentUserId, req)).ToDto());

    /// <summary>Elder: own bookings. Caregiver: assigned jobs. Admin: everything.</summary>
    [HttpGet("mine")]
    public Task<IActionResult> Mine() =>
        Run(async () => (await bookings.ForUserAsync(CurrentUserId, CurrentRole)).Select(b => b.ToDto()));

    [Authorize(Roles = "Caregiver"), HttpGet("open")]
    public Task<IActionResult> Open() =>
        Run(async () => (await bookings.OpenForCaregiverAsync(CurrentUserId)).Select(b => b.ToDto()));

    [Authorize(Roles = "Caregiver"), HttpPost("{id:int}/accept")]
    public Task<IActionResult> Accept(int id) => Run(async () => (await bookings.AcceptAsync(id, CurrentUserId)).ToDto());

    [Authorize(Roles = "Caregiver"), HttpPost("{id:int}/release")]
    public Task<IActionResult> Release(int id) => Run(async () => (await bookings.ReleaseAsync(id, CurrentUserId)).ToDto());

    [Authorize(Roles = "Caregiver"), HttpPost("{id:int}/start")]
    public Task<IActionResult> Start(int id) => Run(async () => (await bookings.StartAsync(id, CurrentUserId)).ToDto());

    [Authorize(Roles = "Caregiver"), HttpPost("{id:int}/complete")]
    public Task<IActionResult> Complete(int id) => Run(async () => (await bookings.CompleteAsync(id, CurrentUserId)).ToDto());

    [Authorize(Roles = "Elder,Admin"), HttpPost("{id:int}/cancel")]
    public Task<IActionResult> Cancel(int id) => Run(async () => (await bookings.CancelAsync(id, CurrentUserId, CurrentRole)).ToDto());

    [Authorize(Roles = "Elder"), HttpPost("{id:int}/rate")]
    public Task<IActionResult> Rate(int id, RateBookingRequest req) =>
        Run(async () => (await bookings.RateAsync(id, CurrentUserId, req)).ToDto());
}
