using System.Data.Common;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.FileProviders;

namespace ElderCare.Tests;

/// <summary>
/// CR-040: if saving the new refresh token fails during a renewal, nothing may change — the old token must not be left
/// rotated without a successor (its next use after the grace window would look like theft and end every session).
/// A busy database is retried a few times; anything else is a clean "try again" error.
/// </summary>
public class RefreshInsertFailureTests : IDisposable
{
    private sealed class FailRefreshTokenInsert : DbCommandInterceptor
    {
        public int FailuresLeft { get; set; }
        public int ErrorCode { get; set; } = 5; // SQLITE_BUSY
        public int Inserts { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO \"RefreshTokens\"", StringComparison.Ordinal))
            {
                Inserts++;
                if (FailuresLeft > 0) { FailuresLeft--; throw new SqliteException(ErrorCode == 5 ? "database is locked" : "disk I/O error", ErrorCode); }
            }
            return ValueTask.FromResult(result);
        }
    }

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
    private readonly FailRefreshTokenInsert _fail = new();
    private readonly AppDbContext _db;
    private readonly AuthSessionService _sessions;
    private readonly User _user;

    public RefreshInsertFailureTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).AddInterceptors(_fail).Options);
        _db.Database.Migrate();
        _user = new User { FullName = "E", Email = "e@x.com", Role = UserRole.Elder };
        _db.Add(_user);
        _db.SaveChanges();
        // Grace 0: any reuse of a rotated token counts as theft, so a token wrongly left rotated would be caught at once.
        var jwt = new JwtOptions { Key = "test-only-jwt-key-0123456789abcdef-0123456789", RefreshReuseGraceSeconds = 0 };
        _sessions = new AuthSessionService(_db, new TokenService(jwt), jwt, TimeProvider.System, new TestEnv());
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private static string? RefreshCookieFrom(HttpContext http) =>
        http.Response.Headers.SetCookie.Select(c => c!)
            .Where(c => c.StartsWith(AuthSessionService.RefreshCookie + "=", StringComparison.Ordinal))
            .Select(c => c[(c.IndexOf('=') + 1)..c.IndexOf(';')]).FirstOrDefault(v => v.Length > 0);

    private async Task<string> SignIn()
    {
        var http = new DefaultHttpContext();
        await _sessions.SignInAsync(_user, http);
        return RefreshCookieFrom(http)!;
    }

    private async Task<(User? User, string? NewRefresh)> Refresh(string raw)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers.Cookie = $"{AuthSessionService.RefreshCookie}={raw}";
        var user = await _sessions.RefreshAsync(http);
        return (user, RefreshCookieFrom(http));
    }

    private Task<int> LiveTokens() => _db.RefreshTokens.CountAsync(t => t.UserId == _user.Id && t.RevokedAt == null);

    [Fact]
    public async Task InsertFails_CleanError_NothingRotated_OldTokenStillRenews_OtherSessionsUntouched()
    {
        var otherDevice = await SignIn();
        var raw = await SignIn();
        _fail.ErrorCode = 10; // not "busy": no retry
        _fail.FailuresLeft = 1;

        await Assert.ThrowsAsync<SessionRenewalUnavailableException>(() => Refresh(raw));

        var old = await _db.RefreshTokens.AsNoTracking().SingleAsync(t => t.TokenHash == AuthSessionService.Hash(raw));
        Assert.Null(old.RevokedAt);      // rolled back: still usable
        Assert.Null(old.RotatedAt);
        Assert.Null(old.ReplacedById);
        Assert.Equal(2, await LiveTokens()); // both sessions alive, nothing new half-written

        var (user, next) = await Refresh(raw); // the browser simply tries again
        Assert.NotNull(user);
        Assert.NotNull(next);
        Assert.NotNull((await Refresh(otherDevice)).User); // the other device was never logged out
    }

    [Fact]
    public async Task BusyDatabase_IsRetried_AndRenewalSucceedsOnce()
    {
        var raw = await SignIn();
        _fail.FailuresLeft = 2; // locked twice, then free

        var (user, next) = await Refresh(raw);

        Assert.NotNull(user);
        Assert.NotNull(next);
        Assert.Equal(1 + 3, _fail.Inserts); // sign-in + 2 failed attempts + 1 successful
        var old = await _db.RefreshTokens.AsNoTracking().SingleAsync(t => t.TokenHash == AuthSessionService.Hash(raw));
        var successor = await _db.RefreshTokens.AsNoTracking().SingleAsync(t => t.TokenHash == AuthSessionService.Hash(next!));
        Assert.Equal(successor.Id, old.ReplacedById);
        Assert.Equal(1, await LiveTokens()); // exactly one live token: the successor
        Assert.NotNull((await Refresh(next!)).User);
    }

    [Fact]
    public async Task StillBusyAfterRetries_CleanError_AndTheOldTokenStaysValid()
    {
        var raw = await SignIn();
        _fail.FailuresLeft = 10;

        await Assert.ThrowsAsync<SessionRenewalUnavailableException>(() => Refresh(raw));
        Assert.Equal(1, await LiveTokens());

        _fail.FailuresLeft = 0;
        Assert.NotNull((await Refresh(raw)).User);
    }

    [Fact]
    public async Task ReusingARotatedToken_IsStillTheft()
    {
        var raw = await SignIn();
        var (_, next) = await Refresh(raw);
        Assert.Null((await Refresh(raw)).User); // reuse after rotation (grace 0): refused…
        Assert.Equal(0, await LiveTokens());    // …and every session ended, as before
        Assert.Null((await Refresh(next!)).User);
    }
}
