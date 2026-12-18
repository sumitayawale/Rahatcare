using System.Net;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

/// <summary>CR-015: two tabs refreshing with the same refresh token don't log the user out; real reuse still does.</summary>
public class MultiTabRefreshTests : IDisposable
{
    private sealed class TestEnv : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "ElderCare.Tests";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly AppDbContext _db;
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 11, 6, 0, 0, TimeSpan.Zero));
    private readonly AuthSessionService _sessions;
    private readonly User _user;

    public MultiTabRefreshTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.Migrate();
        _user = new User { FullName = "C", Email = "c@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _db.Add(_user);
        _db.SaveChanges();
        var jwt = new JwtOptions { Key = "test-only-jwt-key-0123456789abcdef-0123456789", RefreshReuseGraceSeconds = 30 };
        _sessions = new AuthSessionService(_db, new TokenService(jwt), jwt, _clock, new TestEnv());
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private static string? CookieFrom(HttpContext http, string name) =>
        http.Response.Headers.SetCookie.Select(c => c!)
            .Where(c => c.StartsWith(name + "=", StringComparison.Ordinal))
            .Select(c => c[(c.IndexOf('=') + 1)..c.IndexOf(';')]).FirstOrDefault(v => v.Length > 0);

    private async Task<(User? User, string? Access, string? Refresh)> Refresh(string raw)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers.Cookie = $"{AuthSessionService.RefreshCookie}={raw}";
        var user = await _sessions.RefreshAsync(http);
        return (user, CookieFrom(http, AuthSessionService.AccessCookie), CookieFrom(http, AuthSessionService.RefreshCookie));
    }

    private async Task<string> SignIn()
    {
        var http = new DefaultHttpContext();
        await _sessions.SignInAsync(_user, http);
        return CookieFrom(http, AuthSessionService.RefreshCookie)!;
    }

    private Task<bool> AnyLiveToken() => _db.RefreshTokens.AnyAsync(t => t.UserId == _user.Id && t.RevokedAt == null);

    [Fact]
    public async Task SecondTab_WithinWindow_GetsAccessOnly_SessionContinues()
    {
        var r1 = await SignIn();
        var tabA = await Refresh(r1);
        Assert.NotNull(tabA.User);
        Assert.NotNull(tabA.Refresh);

        _clock.Advance(TimeSpan.FromSeconds(5));
        var tabB = await Refresh(r1); // same cookie, sent before tab A's response arrived
        Assert.NotNull(tabB.User);
        Assert.NotNull(tabB.Access);
        Assert.Null(tabB.Refresh); // the browser keeps tab A's new refresh cookie
        Assert.NotNull((await Refresh(tabA.Refresh!)).User); // the shared session still works
    }

    [Fact]
    public async Task ReuseAfterTheWindow_RevokesEverything()
    {
        var r1 = await SignIn();
        var tabA = await Refresh(r1);
        _clock.Advance(TimeSpan.FromSeconds(31));
        Assert.Null((await Refresh(r1)).User);
        Assert.False(await AnyLiveToken());
        Assert.Null((await Refresh(tabA.Refresh!)).User);
    }

    [Fact]
    public async Task RevokedUser_InTheWindow_IsStillRefused()
    {
        var r1 = await SignIn();
        await Refresh(r1);
        // CR-011: the admin revokes the caregiver (new stamp, refresh tokens revoked).
        await _db.Users.Where(u => u.Id == _user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.SecurityStamp, "revoked"));
        await _sessions.RevokeAllForUserAsync(_user.Id);
        _clock.Advance(TimeSpan.FromSeconds(2));
        var stale = await Refresh(r1);
        Assert.Null(stale.User);
        Assert.Null(stale.Access);
    }

    [Fact]
    public async Task AfterLogout_TheOldTokenInTheWindow_IsRefused()
    {
        var r1 = await SignIn();
        var tabA = await Refresh(r1);
        var logout = new DefaultHttpContext();
        logout.Request.Headers.Cookie = $"{AuthSessionService.RefreshCookie}={tabA.Refresh}";
        await _sessions.SignOutAsync(logout);
        Assert.Null((await Refresh(r1)).User);
        Assert.False(await AnyLiveToken());
    }

    private async Task LogOut(string raw)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers.Cookie = $"{AuthSessionService.RefreshCookie}={raw}";
        await _sessions.SignOutAsync(http);
        Assert.Contains(http.Response.Headers.SetCookie, c => c!.StartsWith(AuthSessionService.RefreshCookie + "=;")); // cleared
    }

    /// <summary>CR-015 review: a thief rotates the stolen token first; the user's logout must end the thief's chain too.</summary>
    [Fact]
    public async Task ThiefRotatesFirst_UserLogsOutWithTheOldToken_ThiefsTokensAreRevoked()
    {
        var t1 = await SignIn();
        var thief = await Refresh(t1);                 // T1 -> T2 (thief)
        _clock.Advance(TimeSpan.FromSeconds(3));
        var user = await Refresh(t1);                  // the user's tab presents T1 within the window
        Assert.NotNull(user.User);                     // let through (can't tell who is genuine)
        Assert.Null(user.Refresh);

        await LogOut(t1);                              // the user logs out with the cookie they still have: T1

        Assert.Null((await Refresh(thief.Refresh!)).User);
        Assert.False(await AnyLiveToken());
    }

    [Fact]
    public async Task ThiefRotatesTwice_UserLogsOut_WholeChainRevoked()
    {
        var t1 = await SignIn();
        var t2 = (await Refresh(t1)).Refresh!;         // thief: T1 -> T2
        _clock.Advance(TimeSpan.FromSeconds(1));
        var t3 = (await Refresh(t2)).Refresh!;         // thief: T2 -> T3
        Assert.NotNull(t3);
        _clock.Advance(TimeSpan.FromSeconds(1));
        // The successor of T1 was already rotated again: no grace for T1 — treated as theft, everything revoked.
        Assert.Null((await Refresh(t1)).User);
        Assert.Null((await Refresh(t3)).User);

        // Same chain, but the user only logs out (no refresh first): T2 and T3 are revoked by following the chain.
        var u1 = await SignIn();
        var u2 = (await Refresh(u1)).Refresh!;
        _clock.Advance(TimeSpan.FromSeconds(1));
        var u3 = (await Refresh(u2)).Refresh!;
        await LogOut(u1);
        Assert.Null((await Refresh(u3)).User);
        Assert.False(await AnyLiveToken());
    }

    [Fact]
    public async Task NormalLogout_RevokesThePresentedToken_OtherSessionsUnaffected()
    {
        var phone = await SignIn();
        var laptop = await SignIn();
        var laptop2 = (await Refresh(laptop)).Refresh!;
        await LogOut(laptop2);
        var phone2 = await Refresh(phone);
        Assert.NotNull(phone2.User); // the other device's session continues
        Assert.True(await _db.RefreshTokens.AnyAsync(t => t.UserId == _user.Id && t.RevokedAt == null));
        // (Presenting the logged-out token again is reuse of a revoked token: that still ends all sessions, as before.)
        Assert.Null((await Refresh(laptop2)).User);
    }

    [Fact]
    public async Task LoggedOutToken_IsNotGivenGrace()
    {
        var r1 = await SignIn();
        var logout = new DefaultHttpContext();
        logout.Request.Headers.Cookie = $"{AuthSessionService.RefreshCookie}={r1}";
        await _sessions.SignOutAsync(logout); // revoked, but not rotated
        Assert.Null((await Refresh(r1)).User);
    }
}

/// <summary>CR-015 over HTTP: two tabs (one cookie jar) refresh at the same moment; both succeed.</summary>
public class MultiTabRefreshApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task ConcurrentRefreshWithTheSameToken_BothSucceed()
    {
        var email = Unique("tabs");
        Assert.Equal(HttpStatusCode.OK, (await factory.Browser().PostAsync("/api/auth/register", Json(RegisterJson(email, "\"Elder\"")))).StatusCode);
        var login = await factory.Browser(handleCookies: false).PostAsync("/api/auth/login", Json($$"""{"email":"{{email}}","password":"Secret@123"}"""));
        var refresh = login.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(AuthSessionService.RefreshCookie + "="));
        refresh = refresh[..refresh.IndexOf(';')];

        async Task<(int Index, HttpStatusCode Status, string Body)> Tab(int index)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
            req.Headers.Add("Cookie", refresh);
            req.Headers.Add(AuthSessionService.CsrfHeader, AuthSessionService.CsrfHeaderValue);
            var res = await factory.Browser(handleCookies: false).SendAsync(req);
            return (index, res.StatusCode, await res.Content.ReadAsStringAsync());
        }
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Task.Run(() => Tab(i))));
        // CR-036: if any tab fails, say which, with its status and body (an intermittent failure must be diagnosable).
        Assert.True(results.All(r => r.Status == HttpStatusCode.OK), DescribeAll(results));
    }

    /// <summary>Every request's index, status and body, for a failure message.</summary>
    internal static string DescribeAll(IEnumerable<(int Index, HttpStatusCode Status, string Body)> results) =>
        "Concurrent refresh results:" + string.Concat(results.Select(r =>
            $"\n  request {r.Index}: {(int)r.Status} {r.Status} — {(r.Body.Length > 2000 ? r.Body[..2000] + "…" : r.Body)}"));
}
