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
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
        if (rows == 0)
        {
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
