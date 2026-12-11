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

        // Atomic: only one request can rotate a given token, and only while the user's stamp is unchanged.
        var now = Now;
        var rows = await db.RefreshTokens
            .Where(t => t.Id == current.Id && t.RevokedAt == null && db.Users.Any(u => u.Id == t.UserId && u.SecurityStamp == stamp))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now).SetProperty(t => t.RotatedAt, now));
        if (rows == 0)
        {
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
            ClearCookies(http);
            return null;
        }
        await db.RefreshTokens.Where(t => t.Id == current.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.ReplacedById, next.Id));
        WriteCookies(http, tokens.Create(current.User), next.Raw);
        return current.User;
    }

    /// <summary>
    /// CR-015: tabs share one cookie jar, so when two tabs refresh at once they send the same refresh token; the first
    /// rotates it and the second used to look like token theft (logging the user out everywhere). If the presented
    /// token was <i>rotated</i> (not revoked for any other reason) within the grace window, the second tab gets a fresh
    /// access cookie only — its refresh cookie is left alone, so the browser keeps the one the first tab received.
    /// CR-011 still applies: the token's stamp must match the user's current stamp, and the session it was rotated into
    /// must not have been ended (logout) since. Returns null when the grace path does not apply.
    /// </summary>
    /// <remarks>
    /// Trade-off: someone who stole a refresh token and uses it within the window after the real user rotated it gets
    /// one access token (valid for Jwt:AccessTokenMinutes, and still ended by a revoke), but never a refresh token.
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
            if (next is null || (next.RevokedAt is not null && next.RotatedAt is null)) return null; // e.g. logged out since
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
            await db.RefreshTokens.Where(t => t.TokenHash == hash && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, Now));
        }
        ClearCookies(http);
    }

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
