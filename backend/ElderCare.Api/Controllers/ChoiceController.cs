using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElderCare.Api.Controllers;

/// <summary>
/// CR-032: visit preferences and past / favourite caregivers — for the elder themselves, or for a parent the family
/// member manages (other families' parents are 404). Ids come from the JWT and the ownership checks.
/// </summary>
[Authorize, Route("api")]
public class ChoiceController(CaregiverChoiceService choices, FamilyService family) : ApiControllerBase
{
    [Authorize(Roles = "Elder"), HttpGet("preferences")]
    public Task<IActionResult> MyPreferences() => Run(() => choices.PreferencesAsync(CurrentUserId));

    [Authorize(Roles = "Elder"), HttpPut("preferences")]
    public Task<IActionResult> SetMyPreferences(VisitPreferencesRequest req) => Run(() => choices.SetPreferencesAsync(CurrentUserId, req));

    [Authorize(Roles = "Elder"), HttpGet("caregivers/past")]
    public Task<IActionResult> MyPastCaregivers() => Run(() => choices.PastCaregiversAsync(CurrentUserId));

    [Authorize(Roles = "Elder"), HttpPost("bookings/{id:int}/favourite")]
    public Task<IActionResult> MyFavourite(int id, FavouriteRequest req) => Run(() => choices.SetFavouriteAsync(CurrentUserId, id, req.Favourite!.Value));

    private async Task<int> ParentAsync(int elderId) => (await family.GetElderAsync(CurrentUserId, elderId)).Id;

    [Authorize(Roles = "Family"), HttpGet("family/elders/{elderId:int}/preferences")]
    public Task<IActionResult> ParentPreferences(int elderId) => Run(async () => await choices.PreferencesAsync(await ParentAsync(elderId)));

    [Authorize(Roles = "Family"), HttpPut("family/elders/{elderId:int}/preferences")]
    public Task<IActionResult> SetParentPreferences(int elderId, VisitPreferencesRequest req) =>
        Run(async () => await choices.SetPreferencesAsync(await ParentAsync(elderId), req));

    [Authorize(Roles = "Family"), HttpGet("family/elders/{elderId:int}/caregivers/past")]
    public Task<IActionResult> ParentPastCaregivers(int elderId) => Run(async () => await choices.PastCaregiversAsync(await ParentAsync(elderId)));

    [Authorize(Roles = "Family"), HttpPost("family/elders/{elderId:int}/bookings/{id:int}/favourite")]
    public Task<IActionResult> ParentFavourite(int elderId, int id, FavouriteRequest req) =>
        Run(async () => await choices.SetFavouriteAsync(await ParentAsync(elderId), id, req.Favourite!.Value));
}
