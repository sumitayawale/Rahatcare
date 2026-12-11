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
/// CR-011 review: an admin revokes the caregiver while their refresh is in progress — after the old refresh token was
/// rotated, just before the new one is inserted. Simulated with an interceptor that commits the revoke at that moment.
/// No session may survive.
/// </summary>
public class RefreshRevokeRaceTests : IDisposable
{
    private sealed class RevokeBeforeRefreshTokenInsert : DbCommandInterceptor
    {
        public int? RevokeUserId { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (RevokeUserId is int id && command.CommandText.Contains("INSERT INTO \"RefreshTokens\"", StringComparison.Ordinal))
            {
                RevokeUserId = null; // once
                using var revoke = command.Connection!.CreateCommand();
                revoke.Transaction = command.Transaction;
                // What BookingService.SetCaregiverVerifiedAsync(verified: false) does to the user's sessions.
                revoke.CommandText = $"""
                    UPDATE "Users" SET "IsVerified" = 0, "SecurityStamp" = 'revoked-stamp' WHERE "Id" = {id};
                    UPDATE "RefreshTokens" SET "RevokedAt" = '2026-12-11 00:00:00' WHERE "UserId" = {id} AND "RevokedAt" IS NULL;
                    """;
                revoke.ExecuteNonQuery();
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
    private readonly RevokeBeforeRefreshTokenInsert _interceptor = new();
    private readonly AppDbContext _db;
    private readonly AuthSessionService _sessions;
    private readonly User _caregiver;

    public RefreshRevokeRaceTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).AddInterceptors(_interceptor).Options);
        _db.Database.Migrate();
        _caregiver = new User { FullName = "C", Email = "c@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _db.Add(_caregiver);
        _db.SaveChanges();
        var jwt = new JwtOptions { Key = "test-only-jwt-key-0123456789abcdef-0123456789", RefreshReuseGraceSeconds = 0 }; // CR-015: reuse = theft here
        _sessions = new AuthSessionService(_db, new TokenService(jwt), jwt, TimeProvider.System, new TestEnv());
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private static string? RefreshCookieFrom(HttpContext http) =>
        http.Response.Headers.SetCookie.Select(c => c!)
            .Where(c => c.StartsWith(AuthSessionService.RefreshCookie + "=", StringComparison.Ordinal))
            .Select(c => c[(c.IndexOf('=') + 1)..c.IndexOf(';')]).FirstOrDefault(v => v.Length > 0);

    private async Task<(User? User, string? NewRefresh)> Refresh(string raw)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers.Cookie = $"{AuthSessionService.RefreshCookie}={raw}";
        var user = await _sessions.RefreshAsync(http);
        return (user, RefreshCookieFrom(http));
    }

    private async Task<string> SignIn()
    {
        var http = new DefaultHttpContext();
        await _sessions.SignInAsync(_caregiver, http);
        return RefreshCookieFrom(http)!;
    }

    [Fact]
    public async Task NormalRefresh_StillRotates()
    {
        var first = await SignIn();
        var (user, second) = await Refresh(first);
        Assert.NotNull(user);
        Assert.NotNull(second);
        Assert.NotNull((await Refresh(second!)).User);
        Assert.Null((await Refresh(first)).User); // reuse of a rotated token is refused
    }

    [Fact]
    public async Task RevokeDuringRefresh_LeavesNoUsableSession()
    {
        var raw = await SignIn();
        _interceptor.RevokeUserId = _caregiver.Id;

        var (user, newRefresh) = await Refresh(raw);

        Assert.Null(_interceptor.RevokeUserId); // the revoke really ran in the middle of the refresh
        Assert.Null(user);
        Assert.Null(newRefresh); // no new refresh cookie handed out (cookies cleared)
        // And in the database: no refresh token is both unrevoked and carrying the user's current stamp.
        var stamp = await _db.Users.Where(u => u.Id == _caregiver.Id).Select(u => u.SecurityStamp).SingleAsync();
        Assert.Equal("revoked-stamp", stamp);
        Assert.False(await _db.RefreshTokens.AnyAsync(t => t.UserId == _caregiver.Id && t.RevokedAt == null && t.SecurityStamp == stamp));
        Assert.False(await _db.RefreshTokens.AnyAsync(t => t.UserId == _caregiver.Id && t.RevokedAt == null));
    }

    [Fact]
    public async Task TokenWithAnOldStamp_OrNoStamp_IsRefused()
    {
        var raw = await SignIn();
        await _db.Users.Where(u => u.Id == _caregiver.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.SecurityStamp, "changed"));
        Assert.Null((await Refresh(raw)).User);

        await _db.Users.Where(u => u.Id == _caregiver.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.SecurityStamp, _caregiver.SecurityStamp));
        var noStamp = await SignIn();
        await _db.RefreshTokens.Where(t => t.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(t => t.SecurityStamp, (string?)null));
        Assert.Null((await Refresh(noStamp)).User); // issued before stamps existed
    }
}
