using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElderCare.Api.Controllers;

/// <summary>
/// CR-030 medicine reminders and CR-031 caregiver arrival. Who can act for which elder:
/// the elder (own), the managing family member (their parents: others are 404), the caregiver of today's Accepted /
/// InProgress visit, and admins (missed-doses list). User ids always come from the JWT. Health data is never cached.
/// </summary>
[Authorize, Route("api"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CareTrackingController(MedicineService medicines, FamilyService family, ArrivalService arrivals) : ApiControllerBase
{
    // ---------- CR-030: the elder's own medicines ----------

    [Authorize(Roles = "Elder"), HttpGet("medicines")]
    public Task<IActionResult> MyMedicines() => Run(() => medicines.ListAsync(CurrentUserId));

    [Authorize(Roles = "Elder"), HttpPost("medicines")]
    public Task<IActionResult> AddMyMedicine(UpsertMedicineRequest req) => Run(() => medicines.CreateAsync(CurrentUserId, req));

    [Authorize(Roles = "Elder"), HttpPut("medicines/{id:int}")]
    public Task<IActionResult> UpdateMyMedicine(int id, UpsertMedicineRequest req) => Run(() => medicines.UpdateAsync(CurrentUserId, id, req));

    [Authorize(Roles = "Elder"), HttpGet("medicines/today")]
    public Task<IActionResult> MyDosesToday() => Run(() => medicines.TodayAsync(CurrentUserId));

    /// <summary>"I took it".</summary>
    [Authorize(Roles = "Elder"), HttpPost("medicines/{id:int}/taken")]
    public Task<IActionResult> ITookIt(int id, MarkDoseRequest req) =>
        Run(() => medicines.MarkTakenAsync(CurrentUserId, id, req.Time, CurrentUserId, UserRole.Elder, req.Date));

    [Authorize(Roles = "Elder"), HttpGet("medicines/adherence")]
    public Task<IActionResult> MyAdherence() => Run(() => medicines.AdherenceAsync(CurrentUserId));

    // ---------- CR-030: a managed parent's medicines (family) ----------

    private async Task<int> ParentAsync(int elderId) => (await family.GetElderAsync(CurrentUserId, elderId)).Id;

    [Authorize(Roles = "Family"), HttpGet("family/elders/{elderId:int}/medicines")]
    public Task<IActionResult> ParentMedicines(int elderId) => Run(async () => await medicines.ListAsync(await ParentAsync(elderId)));

    [Authorize(Roles = "Family"), HttpPost("family/elders/{elderId:int}/medicines")]
    public Task<IActionResult> AddParentMedicine(int elderId, UpsertMedicineRequest req) =>
        Run(async () => await medicines.CreateAsync(await ParentAsync(elderId), req));

    [Authorize(Roles = "Family"), HttpPut("family/elders/{elderId:int}/medicines/{id:int}")]
    public Task<IActionResult> UpdateParentMedicine(int elderId, int id, UpsertMedicineRequest req) =>
        Run(async () => await medicines.UpdateAsync(await ParentAsync(elderId), id, req));

    [Authorize(Roles = "Family"), HttpGet("family/elders/{elderId:int}/medicines/today")]
    public Task<IActionResult> ParentDosesToday(int elderId) => Run(async () => await medicines.TodayAsync(await ParentAsync(elderId)));

    /// <summary>"Mum took it" (after a call).</summary>
    [Authorize(Roles = "Family"), HttpPost("family/elders/{elderId:int}/medicines/{id:int}/taken")]
    public Task<IActionResult> ParentTookIt(int elderId, int id, MarkDoseRequest req) =>
        Run(async () => await medicines.MarkTakenAsync(await ParentAsync(elderId), id, req.Time, CurrentUserId, UserRole.Family, req.Date));

    [Authorize(Roles = "Family"), HttpGet("family/elders/{elderId:int}/medicines/adherence")]
    public Task<IActionResult> ParentAdherence(int elderId) => Run(async () => await medicines.AdherenceAsync(await ParentAsync(elderId)));

    // ---------- CR-030: the caregiver on today's visit ----------

    [Authorize(Roles = "Caregiver"), HttpGet("bookings/{bookingId:int}/medicines/today")]
    public Task<IActionResult> VisitDosesToday(int bookingId) =>
        Run(async () => await medicines.TodayAsync(await medicines.ElderOfTodaysVisitAsync(bookingId, CurrentUserId)));

    /// <summary>"Given" during the visit.</summary>
    [Authorize(Roles = "Caregiver"), HttpPost("bookings/{bookingId:int}/medicines/{id:int}/taken")]
    public Task<IActionResult> Given(int bookingId, int id, MarkDoseRequest req) =>
        Run(async () => await medicines.MarkTakenAsync(await medicines.ElderOfTodaysVisitAsync(bookingId, CurrentUserId), id, req.Time,
            CurrentUserId, UserRole.Caregiver)); // caregivers mark only today's doses during the visit

    // ---------- CR-030: admin ----------

    [Authorize(Roles = "Admin"), HttpGet("admin/medicines/missed")]
    public Task<List<MissedDosesDto>> MissedDoses() => medicines.MissedTodayAsync();

    // ---------- CR-031: caregiver arrival ----------

    /// <summary>"I've arrived": a selfie (JPEG/PNG, multipart field "photo") and, if allowed, the browser's location.</summary>
    [Authorize(Roles = "Caregiver"), HttpPost("bookings/{id:int}/arrive"), RequestSizeLimit(11 * 1024 * 1024)]
    public Task<IActionResult> Arrive(int id, [FromForm] ArrivalForm form) =>
        Run(async () =>
        {
            if (form.Photo is null) throw new BookingException("Please take a selfie to check in");
            using var ms = new MemoryStream();
            await form.Photo.CopyToAsync(ms);
            await arrivals.ArriveAsync(id, CurrentUserId, ms.ToArray(), form.Latitude, form.Longitude, form.Accuracy);
            return new { arrived = true };
        });

    /// <summary>The arrival selfie: the elder, their managing family member, or admins. Caregivers (including the one who took it) get 403. Never cached.</summary>
    [HttpGet("bookings/{id:int}/arrival-photo")]
    public async Task<IActionResult> ArrivalPhoto(int id)
    {
        try
        {
            var photo = await arrivals.PhotoAsync(id, CurrentUserId, CurrentRole);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(photo.Data, photo.ContentType);
        }
        catch (BookingException ex) { return Problem(detail: ex.Message, statusCode: ex.StatusCode); }
    }
}

public class ArrivalForm
{
    public IFormFile? Photo { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? Accuracy { get; set; }
}
