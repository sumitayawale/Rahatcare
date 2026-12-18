using System.Security.Cryptography;
using System.Text;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-009: cookie-based sessions. A short-lived JWT access token and a rotating refresh token are sent as
/// httpOnly, SameSite=Strict cookies (Secure outside Development), so page scripts never see them.
/// </summary>
public class AuthSessionService(AppDbContext db, TokenService tokens, JwtOptions options, TimeProvider clock, IWebHostEnvironment env)
{
    public const string AccessCookie = "sc_access";
    public const string RefreshCookie = "sc_refresh";
    public const string RefreshCookiePath = "/api/auth";
    public const string CsrfHeader = "X-Requested-With";
    public const string CsrfHeaderValue = "RahatCare";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task SignInAsync(User user, HttpContext http)
    {
        var refresh = await IssueRefreshTokenAsync(user.Id, user.SecurityStamp);
        WriteCookies(http, tokens.Create(user), refresh.Raw);
    }

    /// <summary>Rotates the refresh token from the cookie. Returns null (and clears cookies) when it is not valid.</summary>
    /// <remarks>
    /// CR-011 review: the token must carry the user's current security stamp. The rotation UPDATE re-checks the stamp in
    /// the same statement, the new token and access token carry the stamp that was checked, and the stamp is read again
    /// after issuing: if a revoke committed in between, the new token is revoked at once (and could never be used anyway,
    /// because its stamp no longer matches).
    /// </remarks>
    public async Task<User?> RefreshAsync(HttpContext http)
    {
        var raw = http.Request.Cookies[RefreshCookie];
        if (string.IsNullOrEmpty(raw)) { ClearCookies(http); return null; }

        var current = await db.RefreshTokens.AsNoTracking().Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == Hash(raw));
        if (current?.User is null) { ClearCookies(http); return null; }

        if (current.RevokedAt is not null)
        {
            // CR-015: another tab rotated this token a moment ago (both tabs sent the same cookie at once).
            if (await GraceSessionAsync(current.Id, http) is { } sameSession) return sameSession;
            // Reuse of a rotated/revoked token: someone else may hold a copy. Revoke the whole family.
            await RevokeAllForUserAsync(current.UserId);
            ClearCookies(http);
            return null;
        }
        if (current.ExpiresAt <= Now) { ClearCookies(http); return null; }
        var stamp = current.SecurityStamp;
        if (stamp is null || stamp != current.User.SecurityStamp)
        {
            // The user's sessions were ended (e.g. caregiver revoked) after this token was issued.
            await RevokeAllForUserAsync(current.UserId);
            ClearCookies(http);
            return null;
        }

        // CR-040: rotation, the new token and the link between them are ONE transaction. Before, a failed insert (e.g.
        // "database is locked") left the old token rotated with no successor, so its next use after the grace window
        // looked like theft and ended every session of the user. Now a failure rolls everything back: the old token
        // stays valid and the browser can simply try again. A busy database is retried a few times first.
        for (var attempt = 1; ; attempt++)
        {
            try { return await RotateAsync(current, stamp, http); }
            catch (Exception ex) when (IsBusy(ex) && attempt < RotateAttempts)
            {
                db.ChangeTracker.Clear();
                await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt));
            }
            catch (Exception ex) when (ex is DbUpdateException or Microsoft.Data.Sqlite.SqliteException)
            {
                db.ChangeTracker.Clear();
                throw new SessionRenewalUnavailableException(ex);
            }
        }
    }

    private const int RotateAttempts = 3;

    private static bool IsBusy(Exception ex) =>
        (ex as Microsoft.Data.Sqlite.SqliteException ?? ex.InnerException as Microsoft.Data.Sqlite.SqliteException) is { SqliteErrorCode: 5 or 6 }; // BUSY / LOCKED

    private async Task<User?> RotateAsync(RefreshToken current, string stamp, HttpContext http)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        // Atomic: only one request can rotate a given token, and only while the user's stamp is unchanged.
        var now = Now;
        var rows = await db.RefreshTokens
            .Where(t => t.Id == current.Id && t.RevokedAt == null && db.Users.Any(u => u.Id == t.UserId && u.SecurityStamp == stamp))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now).SetProperty(t => t.RotatedAt, now));
        if (rows == 0)
        {
            await tx.RollbackAsync(); // nothing was changed
            // CR-015: another tab won the race to rotate this same token.
            if (await GraceSessionAsync(current.Id, http) is { } sameSession) return sameSession;
            await RevokeAllForUserAsync(current.UserId);
            ClearCookies(http);
            return null;
        }

        var next = await IssueRefreshTokenAsync(current.UserId, stamp);
        // A revoke may have committed between the rotation and the insert above: check again.
        if (!await db.Users.AnyAsync(u => u.Id == current.UserId && u.SecurityStamp == stamp))
        {
            await RevokeAllForUserAsync(current.UserId);
            await tx.CommitAsync();
            ClearCookies(http);
            return null;
        }
        await db.RefreshTokens.Where(t => t.Id == current.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.ReplacedById, next.Id));
        await tx.CommitAsync();
        WriteCookies(http, tokens.Create(current.User!), next.Raw);
        return current.User;
    }

    /// <summary>
    /// CR-015: tabs share one cookie jar, so when two tabs refresh at once they send the same refresh token; the first
    /// rotates it and the second used to look like token theft (logging the user out everywhere). If the presented
    /// token was <i>rotated</i> (not revoked for any other reason) within the grace window, the second tab gets a fresh
    /// access cookie only — its refresh cookie is left alone, so the browser keeps the one the first tab received.
    /// CR-011 still applies: the token's stamp must match the user's current stamp. The token it was rotated into must
    /// still be live — not logged out or revoked, and not rotated again itself (a second rotation within seconds is not
    /// a tab race). Returns null when the grace path does not apply.
    /// </summary>
    /// <remarks>
    /// Trade-offs, in both directions (the server can't tell which holder is genuine within the window):
    /// - The real user rotates first, a thief presents the stolen old token within the window: the thief gets one access
    ///   token (valid for Jwt:AccessTokenMinutes, still ended by a revoke) but never a refresh token.
    /// - A thief rotates first, the real user presents the old token within the window: the user is let through with an
    ///   access token while the thief holds the new refresh token. When the user logs out, SignOutAsync revokes every
    ///   token rotated from the one they present, which ends the thief's session too. If the thief rotates again,
    ///   the user's next renewal falls outside the grace rules and ends all sessions (theft detection).
    /// Jwt:RefreshReuseGraceSeconds = 0 turns the grace path off.
    /// </remarks>
    private async Task<User?> GraceSessionAsync(int tokenId, HttpContext http)
    {
        if (options.RefreshReuseGraceSeconds <= 0) return null;
        var token = await db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tokenId);
        if (token?.RotatedAt is not { } rotatedAt || Now - rotatedAt > TimeSpan.FromSeconds(options.RefreshReuseGraceSeconds)
            || token.ExpiresAt <= Now) return null;
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == token.UserId);
        if (user is null || token.SecurityStamp is null || token.SecurityStamp != user.SecurityStamp) return null;
        if (token.ReplacedById is int nextId) // null = the other tab is still finishing its rotation
        {
            var next = await db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.Id == nextId);
            // Logged out / revoked since, or already rotated again (CR-015 review): no grace.
            if (next is null || next.RevokedAt is not null) return null;
        }
        http.Response.Cookies.Append(AccessCookie, tokens.Create(user),
            CookieOptions(http, "/", TimeSpan.FromMinutes(options.AccessTokenMinutes)));
        return user;
    }

    public async Task SignOutAsync(HttpContext http)
    {
        var raw = http.Request.Cookies[RefreshCookie];
        if (!string.IsNullOrEmpty(raw))
        {
            var hash = Hash(raw);
            var token = await db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash);
            if (token is not null)
            {
                // CR-015 review: the presented token may already have been rotated (by another tab — or by a thief who
                // rotated first). Follow ReplacedById to the end of the chain and revoke every successor as well.
                var chain = new List<int> { token.Id };
                var seen = new HashSet<int> { token.Id };
                var nextId = token.ReplacedById;
                while (nextId is int id && seen.Add(id) && chain.Count < MaxLogoutChain)
                {
                    chain.Add(id);
                    nextId = await db.RefreshTokens.Where(t => t.Id == id && t.UserId == token.UserId)
                        .Select(t => t.ReplacedById).FirstOrDefaultAsync();
                }
                var now = Now;
                await db.RefreshTokens.Where(t => chain.Contains(t.Id) && t.UserId == token.UserId && t.RevokedAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
            }
        }
        ClearCookies(http);
    }

    /// <summary>Upper bound when following a rotation chain on logout (a chain is normally 1–2 long; guards against loops).</summary>
    private const int MaxLogoutChain = 1000;

    public Task<int> RevokeAllForUserAsync(int userId) =>
        db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, Now));

    public static string Hash(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

    private async Task<(string Raw, int Id)> IssueRefreshTokenAsync(int userId, string securityStamp)
    {
        var raw = Base64UrlEncode(RandomNumberGenerator.GetBytes(32)); // 256 bits
        var token = new RefreshToken
        {
            UserId = userId, TokenHash = Hash(raw), CreatedAt = Now, ExpiresAt = Now.AddDays(options.RefreshTokenDays),
            SecurityStamp = securityStamp, // CR-011 review
        };
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync();
        db.Entry(token).State = EntityState.Detached;
        return (raw, token.Id);
    }

    private void WriteCookies(HttpContext http, string accessToken, string refreshToken)
    {
        http.Response.Cookies.Append(AccessCookie, accessToken,
            CookieOptions(http, "/", TimeSpan.FromMinutes(options.AccessTokenMinutes)));
        http.Response.Cookies.Append(RefreshCookie, refreshToken,
            CookieOptions(http, RefreshCookiePath, TimeSpan.FromDays(options.RefreshTokenDays)));
    }

    private void ClearCookies(HttpContext http)
    {
        http.Response.Cookies.Delete(AccessCookie, CookieOptions(http, "/", null));
        http.Response.Cookies.Delete(RefreshCookie, CookieOptions(http, RefreshCookiePath, null));
    }

    private CookieOptions CookieOptions(HttpContext http, string path, TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        // Always Secure, except plain-http localhost during Development.
        Secure = !env.IsDevelopment() || http.Request.IsHttps,
        Path = path,
        MaxAge = maxAge,
        IsEssential = true,
    };

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>CR-040: the session could not be renewed because of a database problem (nothing was changed; try again).</summary>
public class SessionRenewalUnavailableException(Exception inner) : Exception("The session could not be renewed right now", inner);
