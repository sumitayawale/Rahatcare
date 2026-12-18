using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElderCare.Api.Controllers;

/// <summary>
/// CR-027 daily check-in, CR-028 call-back requests, CR-029 Medical ID — for the logged-in elder, and the caregiver's
/// view of the elder they are visiting. Family endpoints are in FamilyController, admin ones in AdminController.
/// Every user id comes from the JWT.
/// </summary>
[Authorize, Route("api")]
public class SafetyController(CheckInService checkIns, CallbackService callbacks, MedicalIdService medical, BookingService bookings,
    EmergencyContactService contacts)
    : ApiControllerBase
{
    // ---------- CR-027 ----------

    [Authorize(Roles = "Elder"), HttpGet("checkin")]
    public Task<IActionResult> MyCheckIn() => Run(() => checkIns.StatusAsync(CurrentUserId));

    [Authorize(Roles = "Elder"), HttpPost("checkin")]
    public Task<IActionResult> ImOk() => Run(() => checkIns.ConfirmAsync(CurrentUserId, CurrentUserId, UserRole.Elder));

    [Authorize(Roles = "Elder"), HttpPut("checkin/settings")]
    public Task<IActionResult> MyCheckInSettings(CheckInSettingsRequest req) => Run(() => checkIns.UpdateSettingsAsync(CurrentUserId, req));

    /// <summary>The caregiver confirms the elder is OK during today's visit (their Accepted / InProgress booking).</summary>
    [Authorize(Roles = "Caregiver"), HttpPost("bookings/{id:int}/checkin")]
    public Task<IActionResult> CaregiverCheckIn(int id) => Run(() => checkIns.ConfirmByCaregiverAsync(id, CurrentUserId));

    // ---------- CR-028 ----------

    [Authorize(Roles = "Elder,Family"), HttpPost("callbacks")]
    public Task<IActionResult> RequestCallback(CreateCallbackRequest req) => Run(() => callbacks.CreateAsync(CurrentUserId, CurrentRole, req));

    [Authorize(Roles = "Elder,Family"), HttpGet("callbacks/mine")]
    public async Task<IActionResult> MyCallback() => Ok(await callbacks.OpenForAsync(CurrentUserId));

    // ---------- CR-038: the elder's own emergency contact (never cached) ----------

    [Authorize(Roles = "Elder"), HttpGet("emergency-contact"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> MyEmergencyContact() => Run(() => contacts.GetAsync(CurrentUserId));

    [Authorize(Roles = "Elder"), HttpPut("emergency-contact"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> UpdateMyEmergencyContact(EmergencyContactRequest req) => Run(() => contacts.SetForSelfAsync(CurrentUserId, req));

    // ---------- CR-029 (responses are never cached) ----------

    [Authorize(Roles = "Elder"), HttpGet("medical-id"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> MyMedicalId() => Run(() => medical.GetAsync(CurrentUserId));

    [Authorize(Roles = "Elder"), HttpPut("medical-id"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> UpdateMyMedicalId(UpsertMedicalIdRequest req) => Run(() => medical.UpsertAsync(CurrentUserId, req));

    /// <summary>
    /// The Medical ID of a booking's elder: for the elder, their family, admins, and the assigned caregiver only while the
    /// booking is Accepted / InProgress (CR-002) AND only on the visit day, without the doctor's phone or insurance (CR-050).
    /// Anyone else gets 403.
    /// </summary>
    [HttpGet("bookings/{id:int}/medical-id"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> BookingMedicalId(int id) =>
        Run<object>(async () =>
        {
            var b = await bookings.GetAsync(id);
            if (!Mapping.CanSeeElderContact(b, CurrentUserId, CurrentRole))
                throw new BookingException("You can see the Medical ID only while you are assigned to this visit", 403);
            // CR-050: the caregiver gets a reduced view, on the visit day only.
            if (CurrentRole == UserRole.Caregiver) return await medical.GetForCaregiverAsync(b);
            return await medical.GetAsync(b.ElderId);
        });
}
