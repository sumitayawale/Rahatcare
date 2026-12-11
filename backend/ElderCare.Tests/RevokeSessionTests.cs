using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Services;
using Microsoft.Extensions.DependencyInjection;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

/// <summary>CR-011: revoking a caregiver ends their login at once (access and refresh tokens), and nobody else's.</summary>
public class RevokeSessionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Secret@123";

    private HttpClient Raw() => factory.Browser(handleCookies: false);

    /// <summary>Logs in without a cookie jar; returns the raw access and refresh token values.</summary>
    private async Task<(string Access, string Refresh, JsonElement User)> Login(string email)
    {
        var res = await Raw().PostAsync("/api/auth/login", Json($$"""{"email":"{{email}}","password":"{{Password}}"}"""));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var cookies = res.Headers.GetValues("Set-Cookie").ToDictionary(c => c[..c.IndexOf('=')], c => c[(c.IndexOf('=') + 1)..c.IndexOf(';')]);
        return (cookies[AuthSessionService.AccessCookie], cookies[AuthSessionService.RefreshCookie],
            JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement);
    }

    private async Task<HttpStatusCode> Send(HttpMethod method, string url, string? cookie = null, string? bearer = null)
    {
        var r = new HttpRequestMessage(method, url);
        if (cookie is not null) r.Headers.Add("Cookie", cookie);
        if (bearer is not null) r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return (await Raw().SendAsync(r)).StatusCode;
    }

    private static string AccessCookie(string token) => $"{AuthSessionService.AccessCookie}={token}";

    private async Task<(string Email, int Id)> Register(string role)
    {
        var email = Unique(role.ToLowerInvariant());
        var res = await Raw().PostAsync("/api/auth/register", Json(RegisterJson(email, $"\"{role}\"")));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (email, JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetInt32());
    }

    private async Task<HttpClient> Admin()
    {
        var email = Unique("admin");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new User { FullName = "Admin", Email = email, Role = UserRole.Admin, PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password) });
            await db.SaveChangesAsync();
        }
        var client = factory.Browser();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/auth/login", Json($$"""{"email":"{{email}}","password":"{{Password}}"}"""))).StatusCode);
        return client;
    }

    [Fact]
    public async Task RevokedCaregiver_LosesAccessAndRefresh_AtOnce_OthersUnaffected_CanLogInAgainAsUnverified()
    {
        var admin = await Admin();
        var (cgEmail, cgId) = await Register("Caregiver");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/caregivers/{cgId}/verify?verified=true", null)).StatusCode);
        var (access, refresh, _) = await Login(cgEmail);
        var (otherCgEmail, otherCgId) = await Register("Caregiver");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/caregivers/{otherCgId}/verify?verified=true", null)).StatusCode);
        var otherCg = await Login(otherCgEmail);
        var (elderEmail, _) = await Register("Elder");
        var elder = await Login(elderEmail);

        // Before: the session works with the cookie and as a Bearer header.
        Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, "/api/auth/me", AccessCookie(access)));
        Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, "/api/bookings/mine", bearer: access));

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/caregivers/{cgId}/verify?verified=false", null)).StatusCode);

        // After: the old access token is refused at once (cookie and Bearer), and the refresh token no longer works.
        Assert.Equal(HttpStatusCode.Unauthorized, await Send(HttpMethod.Get, "/api/auth/me", AccessCookie(access)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Send(HttpMethod.Get, "/api/bookings/mine", AccessCookie(access)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Send(HttpMethod.Get, "/api/auth/me", bearer: access));
        Assert.Equal(HttpStatusCode.Unauthorized, await Send(HttpMethod.Get, "/api/bookings/open", bearer: access));
        var refreshReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refreshReq.Headers.Add("Cookie", $"{AuthSessionService.RefreshCookie}={refresh}");
        refreshReq.Headers.Add(AuthSessionService.CsrfHeader, AuthSessionService.CsrfHeaderValue);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Raw().SendAsync(refreshReq)).StatusCode);

        // Other users keep their sessions.
        Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, "/api/auth/me", AccessCookie(otherCg.Access)));
        Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, "/api/bookings/open", AccessCookie(otherCg.Access)));
        Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, "/api/auth/me", AccessCookie(elder.Access)));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/stats")).StatusCode);

        // The revoked caregiver can log in again; they are unverified and can't see open jobs.
        var again = await Login(cgEmail);
        Assert.False(again.User.GetProperty("isVerified").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, "/api/auth/me", AccessCookie(again.Access)));
        Assert.Equal(HttpStatusCode.Forbidden, await Send(HttpMethod.Get, "/api/bookings/open", AccessCookie(again.Access)));

        // Verifying again doesn't bring the old session back.
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/caregivers/{cgId}/verify?verified=true", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await Send(HttpMethod.Get, "/api/auth/me", AccessCookie(access)));
        Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, "/api/auth/me", AccessCookie(again.Access)));
    }

    [Fact]
    public async Task TokenForADeletedUser_OrWithAnOldStamp_IsRefused()
    {
        var (goneEmail, goneId) = await Register("Elder");
        var (goneAccess, _, _) = await Login(goneEmail);
        var (email, id) = await Register("Elder");
        var (access, _, _) = await Login(email);
        string staleStamp;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = (await db.Users.FindAsync(id))!;
            staleStamp = scope.ServiceProvider.GetRequiredService<TokenService>().Create(new User
                { Id = id, FullName = user.FullName, Email = user.Email, Role = user.Role, SecurityStamp = "" });
            var gone = (await db.Users.FindAsync(goneId))!;
            db.RefreshTokens.RemoveRange(db.RefreshTokens.Where(t => t.UserId == goneId));
            db.Users.Remove(gone);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Unauthorized, await Send(HttpMethod.Get, "/api/auth/me", AccessCookie(goneAccess)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Send(HttpMethod.Get, "/api/auth/me", bearer: staleStamp));
        Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, "/api/auth/me", AccessCookie(access)));
    }
}
