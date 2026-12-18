using System.Net;
using System.Text.Json;
using ElderCare.Api.Services;
using Microsoft.Extensions.DependencyInjection;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

/// <summary>CR-009: cookie sessions, refresh-token rotation, theft detection, logout and CSRF header.</summary>
/// <summary>
/// CR-015: no grace window, so a reused refresh token is always treated as theft here (as if it came after the window).
/// The multi-tab grace window is tested in MultiTabRefreshTests.
/// </summary>
public class NoRefreshGraceApiFactory : ApiFactory
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Jwt:RefreshReuseGraceSeconds", "0");
    }
}

public class AuthCookieTests(NoRefreshGraceApiFactory factory) : IClassFixture<NoRefreshGraceApiFactory>
{
    private const string Password = "Secret@123";

    /// <summary>Client without a cookie jar, so tests can see and replay raw cookies.</summary>
    private HttpClient Raw() => factory.Browser(handleCookies: false);

    private static Dictionary<string, string> SetCookies(HttpResponseMessage res) =>
        (res.Headers.TryGetValues("Set-Cookie", out var v) ? v : [])
        .ToDictionary(c => c[..c.IndexOf('=')], c => c);

    private static string ValueOf(string setCookie) => setCookie[(setCookie.IndexOf('=') + 1)..setCookie.IndexOf(';')];

    private static HttpRequestMessage Post(string url, string cookie, bool csrf = true)
    {
        var r = new HttpRequestMessage(HttpMethod.Post, url);
        r.Headers.Add("Cookie", cookie);
        if (csrf) r.Headers.Add(AuthSessionService.CsrfHeader, AuthSessionService.CsrfHeaderValue);
        return r;
    }

    private async Task<(string Email, HttpResponseMessage Login)> RegisterAndLogin()
    {
        var email = Unique("cookie");
        Assert.Equal(HttpStatusCode.OK, (await Raw().PostAsync("/api/auth/register", Json(RegisterJson(email, "\"Elder\"")))).StatusCode);
        var login = await Raw().PostAsync("/api/auth/login", Json($$"""{"email":"{{email}}","password":"{{Password}}"}"""));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (email, login);
    }

    [Fact]
    public async Task Login_SetsHttpOnlyStrictSecureCookies_AndReturnsNoToken()
    {
        var (email, login) = await RegisterAndLogin();
        var cookies = SetCookies(login);

        var access = cookies[AuthSessionService.AccessCookie].ToLowerInvariant();
        Assert.Contains("httponly", access);
        Assert.Contains("samesite=strict", access);
        Assert.Contains("secure", access);
        Assert.Contains("path=/;", access + ";");

        var refresh = cookies[AuthSessionService.RefreshCookie].ToLowerInvariant();
        Assert.Contains("httponly", refresh);
        Assert.Contains("samesite=strict", refresh);
        Assert.Contains("secure", refresh);
        Assert.Contains("path=/api/auth", refresh);

        var body = await login.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body).RootElement;
        Assert.False(json.TryGetProperty("token", out _));
        Assert.Equal(email, json.GetProperty("email").GetString());
        Assert.DoesNotContain(ValueOf(cookies[AuthSessionService.AccessCookie]), body);
        Assert.DoesNotContain(ValueOf(cookies[AuthSessionService.RefreshCookie]), body);
    }

    [Fact]
    public async Task CookieAuth_WorksForGet()
    {
        var browser = factory.Browser();
        Assert.Equal(HttpStatusCode.OK, (await browser.PostAsync("/api/auth/register", Json(RegisterJson(Unique("get"), "\"Elder\"")))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.Browser().GetAsync("/api/auth/me")).StatusCode); // no cookies
    }

    [Fact]
    public async Task CookieAuthPost_WithoutCustomHeader_IsForbidden()
    {
        var noHeader = factory.Browser(csrfHeader: false);
        // Login/registration with no session cookies yet is allowed.
        Assert.Equal(HttpStatusCode.OK, (await noHeader.PostAsync("/api/auth/register", Json(RegisterJson(Unique("csrf"), "\"Elder\"")))).StatusCode);

        var blocked = await noHeader.PostAsync("/api/sos", Json("""{"message":"help"}"""));
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Contains("blocked for your safety", await blocked.Content.ReadAsStringAsync());

        var withHeader = new HttpRequestMessage(HttpMethod.Post, "/api/sos") { Content = Json("""{"message":"help"}""") };
        withHeader.Headers.Add(AuthSessionService.CsrfHeader, AuthSessionService.CsrfHeaderValue);
        Assert.Equal(HttpStatusCode.OK, (await noHeader.SendAsync(withHeader)).StatusCode);
    }

    [Fact]
    public async Task Refresh_Rotates_AndOldRefreshTokenNoLongerWorks()
    {
        var (_, login) = await RegisterAndLogin();
        var r1 = ValueOf(SetCookies(login)[AuthSessionService.RefreshCookie]);

        var refreshed = await Raw().SendAsync(Post("/api/auth/refresh", $"{AuthSessionService.RefreshCookie}={r1}"));
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var cookies = SetCookies(refreshed);
        var r2 = ValueOf(cookies[AuthSessionService.RefreshCookie]);
        Assert.NotEqual(r1, r2);
        Assert.True(cookies.ContainsKey(AuthSessionService.AccessCookie));
        Assert.False(JsonDocument.Parse(await refreshed.Content.ReadAsStringAsync()).RootElement.TryGetProperty("token", out _));

        // The new access cookie works.
        var me = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        me.Headers.Add("Cookie", $"{AuthSessionService.AccessCookie}={ValueOf(cookies[AuthSessionService.AccessCookie])}");
        Assert.Equal(HttpStatusCode.OK, (await Raw().SendAsync(me)).StatusCode);

        // The old refresh token is dead.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Raw().SendAsync(Post("/api/auth/refresh", $"{AuthSessionService.RefreshCookie}={r1}"))).StatusCode);
    }

    [Fact]
    public async Task ReusingRevokedRefreshToken_RevokesWholeFamily()
    {
        var (_, login) = await RegisterAndLogin();
        var r1 = ValueOf(SetCookies(login)[AuthSessionService.RefreshCookie]);
        var r2 = ValueOf(SetCookies(await Raw().SendAsync(Post("/api/auth/refresh", $"{AuthSessionService.RefreshCookie}={r1}")))[AuthSessionService.RefreshCookie]);

        // Attacker replays r1 -> theft detected.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Raw().SendAsync(Post("/api/auth/refresh", $"{AuthSessionService.RefreshCookie}={r1}"))).StatusCode);
        // The legitimate (newest) token is revoked too.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Raw().SendAsync(Post("/api/auth/refresh", $"{AuthSessionService.RefreshCookie}={r2}"))).StatusCode);
    }

    [Fact]
    public async Task Logout_ClearsCookies_AndRevokesRefreshToken()
    {
        var (_, login) = await RegisterAndLogin();
        var r1 = ValueOf(SetCookies(login)[AuthSessionService.RefreshCookie]);

        var logout = await Raw().SendAsync(Post("/api/auth/logout", $"{AuthSessionService.RefreshCookie}={r1}"));
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        var cleared = SetCookies(logout);
        Assert.Contains("expires=thu, 01 jan 1970", cleared[AuthSessionService.AccessCookie].ToLowerInvariant());
        Assert.Contains("expires=thu, 01 jan 1970", cleared[AuthSessionService.RefreshCookie].ToLowerInvariant());

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Raw().SendAsync(Post("/api/auth/refresh", $"{AuthSessionService.RefreshCookie}={r1}"))).StatusCode);
    }

    [Fact]
    public async Task RefreshTokens_AreStoredHashed()
    {
        var (_, login) = await RegisterAndLogin();
        var raw = ValueOf(SetCookies(login)[AuthSessionService.RefreshCookie]);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ElderCare.Api.Data.AppDbContext>();
        Assert.False(db.RefreshTokens.Any(t => t.TokenHash == raw));
        Assert.True(db.RefreshTokens.Any(t => t.TokenHash == AuthSessionService.Hash(raw)));
    }
}

/// <summary>CR-007: a factory with the production-like limit of 10 auth requests per minute.</summary>
public class LowLimitApiFactory : ApiFactory
{
    protected override int AuthPermitLimit => 10;
}

public class RateLimitAndPasswordTests(LowLimitApiFactory factory) : IClassFixture<LowLimitApiFactory>
{
    [Fact]
    public async Task EleventhRapidLogin_Gets429()
    {
        var client = factory.Browser();
        var body = """{"email":"nobody@x.com","password":"Wrong1234"}""";
        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/login", Json(body))).StatusCode);

        var blocked = await client.PostAsync("/api/auth/login", Json(body));
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal("application/problem+json", blocked.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Too many attempts, please wait a minute and try again", await blocked.Content.ReadAsStringAsync());
    }
}

/// <summary>CR-007: password rules (own factory so the low rate limit above does not interfere).</summary>
public class PasswordRuleTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("short1A", false)]    // 7 chars
    [InlineData("abcdefgh", false)]   // no digit
    [InlineData("12345678", false)]   // no letter
    [InlineData("abcdefg1", true)]
    [InlineData("Demo@123", true)]    // demo password stays valid
    public async Task Register_EnforcesPasswordRules(string password, bool ok)
    {
        var json = $$"""{"fullName":"Test Person","email":"{{Unique("pw")}}","phone":"9000000123","password":"{{password}}","role":"Elder","country":"India","addressLine":"1 Road","locality":"Camp","city":"Pune","pincode":"411001","emergencyContactDetails":{"name":"Ravi","relation":"Son","phone":"9000000099","consent":true} }""";
        var res = await factory.Browser().PostAsync("/api/auth/register", Json(json));
        Assert.Equal(ok ? HttpStatusCode.OK : HttpStatusCode.BadRequest, res.StatusCode);
    }
}
