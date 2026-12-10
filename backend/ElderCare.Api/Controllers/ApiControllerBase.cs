using System.Security.Claims;
using ElderCare.Api.Domain;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ElderCare.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    /// <summary>
    /// CR-001 (defence in depth): the role claim must be a defined role name. Anything else
    /// (missing, numeric such as "99", or unknown) is treated as forbidden.
    /// </summary>
    protected UserRole CurrentRole =>
        TryParseRole(User.FindFirstValue(ClaimTypes.Role), out var role)
            ? role
            : throw new BookingException("Your account does not have access to this", 403);

    public static bool TryParseRole(string? value, out UserRole role)
    {
        role = default;
        // Only an exact role name is accepted: rejects numbers ("99", "2") and combinations ("Elder,Caregiver"),
        // which Enum.TryParse alone would turn into a (possibly defined) value.
        if (value is null || !Enum.GetNames<UserRole>().Contains(value, StringComparer.Ordinal)) return false;
        return Enum.TryParse(value, ignoreCase: false, out role) && Enum.IsDefined(role);
    }

    protected async Task<IActionResult> Run<T>(Func<Task<T>> action)
    {
        try { return Ok(await action()); }
        catch (BookingException ex) { return Problem(detail: ex.Message, statusCode: ex.StatusCode); }
    }
}
