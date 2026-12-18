namespace ElderCare.Api.Services;

/// <summary>
/// CR-044: browser security headers on every response (API, the React app, static files and error responses).
/// Added when the response starts, so they survive the exception handler clearing the response.
/// </summary>
public static class SecurityHeaders
{
    /// <summary>
    /// The React build needs only its own files: scripts and styles from this site (no inline script: the display-preference
    /// script is the file /display-prefs.js), photos previewed from blob: URLs, and API calls to this site.
    /// React's style={{…}} props set styles through the DOM, which CSP allows without 'unsafe-inline'.
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' blob: data:; font-src 'self'; " +
        "connect-src 'self'; media-src 'self' blob:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>Location for the caregiver's arrival check-in and the camera for the arrival selfie; nothing else.</summary>
    public const string PermissionsPolicy =
        "geolocation=(self), camera=(self), microphone=(), payment=(), usb=(), serial=(), " +
        "magnetometer=(), gyroscope=(), accelerometer=(), display-capture=()";

    /// <summary>One year; subdomains are not included, because the domain's other subdomains are not ours to decide here.</summary>
    public const string StrictTransportSecurity = "max-age=31536000";

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, IHostEnvironment env)
    {
        // HSTS on hosted sites only (Production, Demo, …). It is sent on every response, not only when the app sees HTTPS:
        // behind Azure's front end the app itself receives plain HTTP unless the proxy is trusted (CR-012), and browsers
        // ignore the header on plain-HTTP responses anyway. Never for localhost, so a local Production-mode run stays usable.
        var hsts = !ProductionSafety.IsLocal(env);
        return app.Use((ctx, next) =>
        {
            ctx.Response.OnStarting(() =>
            {
                var h = ctx.Response.Headers;
                // Swagger UI (Development only) needs inline scripts; it gets every header except the CSP.
                if (!(env.IsDevelopment() && ctx.Request.Path.StartsWithSegments("/swagger")))
                    h.TryAdd("Content-Security-Policy", ContentSecurityPolicy);
                h["X-Content-Type-Options"] = "nosniff";
                h["X-Frame-Options"] = "DENY";
                h["Referrer-Policy"] = "strict-origin-when-cross-origin";
                h["Permissions-Policy"] = PermissionsPolicy;
                if (hsts && !IsLocalHost(ctx.Request.Host.Host)) h["Strict-Transport-Security"] = StrictTransportSecurity;
                return Task.CompletedTask;
            });
            return next(ctx);
        });
    }

    private static bool IsLocalHost(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host == "127.0.0.1" || host == "[::1]" || host == "::1";
}
