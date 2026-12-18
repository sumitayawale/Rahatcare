using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Controllers;

[Route("api/auth")]
public class AuthController(AppDbContext db, AuthSessionService sessions) : ApiControllerBase
{
    public static readonly UserRole[] SelfRegisterRoles = [UserRole.Elder, UserRole.Caregiver, UserRole.Family]; // CR-019: + Family

    [HttpPost("register"), EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Register(RegisterRequest req)
    {
        // CR-001: explicit allowlist. Admin and any undefined role value are refused.
        if (!SelfRegisterRoles.Contains(req.Role))
            return Problem(detail: "You can sign up only as an Elder, a family member arranging care, or a Caregiver", statusCode: 403);
        // CR-013: elders need a full structured address; caregivers and family members may leave it empty.
        var address = new AddressRules.Parts("", "", "", "");
        // CR-018: country is required for everyone (validated as a defined enum value by the JSON options).
        var country = req.Country ?? Country.India;
        if (!Enum.IsDefined(country)) return Problem(detail: "Please choose India or UAE", statusCode: 400);
        // CR-032: caregivers tell us their gender (Female / Male / Prefer not to say) — used only for "women caregivers only" visits.
        if (req.Role == UserRole.Caregiver && (req.Gender is not { } g || !Enum.IsDefined(g)))
            return Problem(detail: "Please choose Female, Male or Prefer not to say", statusCode: 400);
        if (req.Role == UserRole.Elder || !AddressRules.IsEmpty(req.AddressLine, req.Locality, req.City))
        {
            try { address = AddressRules.Normalize(country, req.AddressLine, req.Locality, req.City, req.Pincode); }
            catch (BookingException ex) { return Problem(detail: ex.Message, statusCode: 400); }
        }
        // CR-038: every phone is stored in international form (E.164), by the account's country. Caregivers too (decision 4).
        if (!PhoneRules.TryNormalize(req.Phone, country, out var phone))
            return Problem(detail: PhoneRules.MessageFor(country), statusCode: 400);
        var email = req.Email.Trim().ToLowerInvariant();
        // CR-044 review: demo-domain addresses belong to demo mode only (a real site never has them).
        if (SeedData.IsDemoEmail(email) && !ProductionSafety.DemoModeAllowed(HttpContext.RequestServices.GetRequiredService<IHostEnvironment>()))
            return Problem(detail: "That email address is not allowed.", statusCode: 400);
        if (await db.Users.AnyAsync(u => u.Email == email))
            return Problem(detail: "An account with this email already exists", statusCode: 409);

        var user = new User
        {
            FullName = req.FullName.Trim(), Email = email, Phone = phone, Role = req.Role, Country = country,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
            AddressLine = address.AddressLine, Locality = address.Locality, City = address.City, Pincode = address.Pincode,
            Skills = req.Role == UserRole.Caregiver ? string.Join(',', req.Skills?.Distinct() ?? []) : "",
            Bio = req.Bio?.Trim() ?? "",
            IsVerified = false, // caregivers must be verified by an admin before taking jobs
            Gender = req.Role == UserRole.Caregiver ? req.Gender!.Value : CaregiverGender.PreferNotToSay,
        };
        var now = DateTime.UtcNow;
        // CR-038 (decision 3): an elder signing up for themselves must give an emergency contact and confirm the contact agrees.
        if (req.Role == UserRole.Elder)
        {
            try { EmergencyContactRules.Apply(user, req.EmergencyContactDetails, byUserId: 0, now, requireConsent: true); }
            catch (BookingException ex) { return Problem(detail: ex.Message, statusCode: 400); }
        }
        // CR-038: the family member's own "I agree to receive messages about my parent's care" (optional, never pre-ticked).
        if (req.Role == UserRole.Family && req.MessagesConsent) (user.MessagesConsentAt, user.MessagesConsentVersion) = (now, ConsentTexts.Version);
        // CR-038 review: one transaction, so a consent record is never stored without "who agreed" (the new user's id).
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            db.Users.Add(user);
            await db.SaveChangesAsync();
            if (user.EmergencyContactConsentAt is not null)
            {
                user.EmergencyContactConsentByUserId = user.Id; // ticked by the elder themselves
                await db.SaveChangesAsync();
            }
            await tx.CommitAsync();
        }
        // CR-009: tokens go in httpOnly cookies only; the body carries just the profile.
        await sessions.SignInAsync(user, HttpContext);
        return Ok(user.ToDto());
    }

    [HttpPost("login"), EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
        // CR-019: managed elders have no password and can never log in.
        if (user is null || string.IsNullOrEmpty(user.PasswordHash) || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            return Problem(detail: "Email or password is incorrect", statusCode: 401);
        // CR-009: tokens go in httpOnly cookies only; the body carries just the profile.
        await sessions.SignInAsync(user, HttpContext);
        return Ok(user.ToDto());
    }

    /// <summary>CR-009: rotate the refresh cookie and issue a fresh access cookie.</summary>
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh()
    {
        User? user;
        try { user = await sessions.RefreshAsync(HttpContext); }
        // CR-040: a database hiccup is not a logged-out session — nothing changed, so the browser may simply retry.
        catch (SessionRenewalUnavailableException) { return Problem(detail: "We couldn't renew your session just now. Please try again.", statusCode: 503); }
        return user is null
            ? Problem(detail: "Your session has ended. Please log in again.", statusCode: 401)
            : Ok(user.ToDto());
    }

    /// <summary>CR-009: revoke the refresh token and clear both cookies. Works even if the access token has expired.</summary>
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await sessions.SignOutAsync(HttpContext);
        return NoContent();
    }

    [Authorize, HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var user = await db.Users.FindAsync(CurrentUserId);
        return user is null ? NotFound() : Ok(user.ToDto());
    }
}
