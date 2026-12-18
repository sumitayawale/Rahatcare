using System.Text;
using System.Threading.RateLimiting;
using System.Text.Json.Serialization;
using ElderCare.Api.Data;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

// CR-044: `--create-admin` creates the first admin account from environment variables and exits (see FirstAdminSetup).
var createAdmin = args.Contains(FirstAdminSetup.CommandFlag);
var builder = WebApplication.CreateBuilder(args.Where(a => a != FirstAdminSetup.CommandFlag).ToArray());
if (createAdmin)
{
    // CR-044 review: runs at the same moment retry on a PostgreSQL serialization failure (DbRetry); EF Core would log each
    // retried attempt as an error, which looks like a failure. The command prints its own result, and a real failure
    // still ends it with an exception and exit code ≠ 0.
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Critical);
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Transaction", LogLevel.Critical);
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Update", LogLevel.Critical);
}

// CR-044: a hosted instance (Production, Demo, …) refuses unsafe settings: demo mode outside Demo, a placeholder Jwt:Key,
// unsafe CORS origins. Development and Testing are not checked.
ProductionSafety.EnsureSafe(builder.Environment, builder.Configuration);

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (!createAdmin && (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32))
    throw new InvalidOperationException("Jwt:Key must be configured with at least 32 characters (use user-secrets or an environment variable).");
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<AuthSessionService>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddSingleton(BookingSettings.From(builder.Configuration)); // CR-032
builder.Services.AddScoped<CaregiverChoiceService>();                       // CR-032
builder.Services.AddScoped<FamilyService>();     // CR-019
builder.Services.AddScoped<CarePlanService>();   // CR-019
builder.Services.AddScoped<CheckInService>();    // CR-027
builder.Services.AddScoped<CallbackService>();   // CR-028
builder.Services.AddScoped<MedicalIdService>();  // CR-029
builder.Services.AddScoped<EmergencyContactService>(); // CR-038
builder.Services.AddScoped<MedicineService>();   // CR-030
builder.Services.AddSingleton(MedicineSettings.From(builder.Configuration));
builder.Services.AddScoped<ArrivalService>();    // CR-031
builder.Services.AddSingleton(ArrivalPhotoSettings.From(builder.Configuration));
builder.Services.AddHostedService<ArrivalPhotoCleanupService>(); // CR-031: 30-day deletion
builder.Services.AddSingleton(SupportSettings.From(builder.Configuration)); // CR-028: validated at startup
builder.Services.AddSingleton(PayoutSettings.From(builder.Configuration)); // CR-019 review: caregiver share

// CR-043: SQLite (tests, demo, Codespaces) or PostgreSQL (production), chosen by Database:Provider.
builder.Services.AddAppDatabase(builder.Configuration);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = jwt.Issuer,
        ValidateAudience = true, ValidAudience = jwt.Audience,
        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
        ValidateLifetime = true, ClockSkew = TimeSpan.FromMinutes(1),
    };
    // CR-009: browsers send the access token in an httpOnly cookie; an Authorization: Bearer header still wins
    // (Swagger, tests, a future mobile app).
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            if (!ctx.Request.Headers.ContainsKey("Authorization"))
                ctx.Token = ctx.Request.Cookies[AuthSessionService.AccessCookie];
            return Task.CompletedTask;
        },
        // CR-011: a token is accepted only while its security stamp matches the user's current one (and the user
        // still exists). One primary-key lookup per authenticated request; deliberately not cached, so a revoke
        // takes effect on the very next request (a cache of N seconds would leave an N-second window).
        OnTokenValidated = async ctx =>
        {
            var principal = ctx.Principal;
            if (!int.TryParse(principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var userId))
            {
                ctx.Fail("Invalid token");
                return;
            }
            var stamp = principal!.FindFirst(TokenService.SecurityStampClaim)?.Value;
            var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var current = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.SecurityStamp).FirstOrDefaultAsync();
            if (current is null || stamp is null || !string.Equals(current, stamp, StringComparison.Ordinal))
                ctx.Fail("Session ended");
        },
    };
});
builder.Services.AddAuthorization();

builder.Services.AddControllers(o => o.ModelBinderProviders.Insert(0, new StrictEnumModelBinderProvider())) // CR-017
    .AddJsonOptions(o =>
    // CR-001: enums must be sent as names ("Elder"), never as numbers (e.g. 99), so undefined values are rejected.
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
// CR-044: every ProblemDetails response carries a request id that support can look up in the logs.
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ErrorResponses.AddRequestId);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "RahatCare API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT", In = ParameterLocation.Header,
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = []
    });
});

// CR-007: limit login/register attempts per client IP (configurable so tests can raise it).
var authLimit = builder.Configuration.GetSection("RateLimiting:Auth");
var permitLimit = authLimit.GetValue("PermitLimit", 10);
var window = TimeSpan.FromSeconds(authLimit.GetValue("WindowSeconds", 60));
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(RateLimitPolicies.Auth, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window, QueueLimit = 0 }));
    o.OnRejected = (ctx, ct) => new ValueTask(Results.Problem(
        title: "Too many attempts", statusCode: StatusCodes.Status429TooManyRequests,
        detail: "Too many attempts, please wait a minute and try again").ExecuteAsync(ctx.HttpContext));
});

// CR-044: the app and its API share one origin (the API serves the React build; Vite's dev server proxies /api), so no
// cross-origin access is allowed by default. Only origins listed in Cors:Origins (https only outside Development/Testing,
// checked by ProductionSafety) may call the API from another site.
var corsOrigins = (builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
    .Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Trim().TrimEnd('/')).ToArray();
if (corsOrigins.Length > 0)
    builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

// CR-012: forwarded headers from trusted proxies only (validated at startup; null = none trusted).
var forwardedHeaderWarnings = new List<string>();
var forwardedHeaders = ForwardedHeadersSetup.FromConfig(builder.Configuration, forwardedHeaderWarnings);

var app = builder.Build();

// CR-044: security headers (CSP, HSTS on hosted sites, nosniff, framing, referrer, permissions) on every response.
app.UseSecurityHeaders(app.Environment);

// CR-012: first in the pipeline, so the real client IP / scheme is used by rate limiting, auth and cookie decisions.
foreach (var w in forwardedHeaderWarnings) app.Logger.LogWarning("{Warning}", w);
if (forwardedHeaders is null && !ProductionSafety.IsLocal(app.Environment) && !createAdmin)
    app.Logger.LogWarning("No proxy is trusted (ForwardedHeaders:KnownProxies / KnownNetworks are empty): behind Azure's front end " +
                          "all visitors share one login limit and the app sees plain HTTP. See docs/DEPLOY.md, 'Client IP behind a proxy'.");
// CR-012 review: temporary, opt-in diagnostic (Diagnostics:LogConnectionPeer, off by default) to find the proxy's address
// when setting up KnownProxies / KnownNetworks. Logs only the TCP peer address (before forwarded headers are applied)
// and whether an X-Forwarded-For header was present — never the header's value. Turn it off again after use.
if (app.Configuration.GetValue("Diagnostics:LogConnectionPeer", false))
{
    var peerLog = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("ConnectionPeerDiagnostics");
    peerLog.LogWarning("Diagnostics:LogConnectionPeer is ON. Turn it off once the proxy address is known.");
    app.Use((ctx, next) =>
    {
        peerLog.LogInformation("Connection peer {PeerIp}; X-Forwarded-For present: {HasForwardedFor}",
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", ctx.Request.Headers.ContainsKey("X-Forwarded-For"));
        return next(ctx);
    });
}
if (forwardedHeaders is not null) app.UseForwardedHeaders(forwardedHeaders);

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    // CR-010: schema via EF Core migrations (auto-apply only where configured; see README).
    DatabaseStartup.Prepare(db, app.Configuration.GetValue("Database:MigrateOnStartup", false),
        scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseStartup"));
    if (createAdmin)
    {
        // CR-044: create the first admin and exit; the website is not started and no demo data is added.
        var result = await FirstAdminSetup.RunAsync(db, Environment.GetEnvironmentVariable);
        (result.Created ? Console.Out : Console.Error).WriteLine(result.Message);
        return result.Created ? 0 : 1;
    }
    // CR-044 review: outside Demo/Development/Testing, refuse a database that holds demo accounts (published password).
    ProductionSafety.EnsureSafe(app.Environment, app.Configuration, db);
    // CR-038: old phone numbers / free-text emergency contacts to the new form (idempotent; unclear values are left as they are).
    PhoneDataUpgrade.Run(db, scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("PhoneDataUpgrade"));
    // CR-020: demo mode seeds demo data (and lets the frontend show demo-login buttons). Off by default.
    // The service catalogue comes from the LaunchCatalogue migration; only demo users depend on demo mode.
    // CR-044: never outside Development, Testing and Demo (ProductionSafety already refuses to start in that case).
    if (app.Configuration.GetValue("Demo:Enabled", false) && ProductionSafety.DemoModeAllowed(app.Environment))
        SeedData.Seed(db, app.Configuration["Demo:AdminPassword"],
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SeedData"));
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    // CR-009: Swagger "Try it out" requests carry the anti-CSRF header so cookie sessions work there too.
    app.UseSwaggerUI(c => c.UseRequestInterceptor(
        $"(req) => {{ req.headers['{AuthSessionService.CsrfHeader}'] = '{AuthSessionService.CsrfHeaderValue}'; return req; }}"));
}
// CR-044: a plain-language error with a reference, never exception details (Development keeps the developer error page).
app.UseExceptionHandler(new ExceptionHandlerOptions { ExceptionHandler = ErrorResponses.Handle });
if (corsOrigins.Length > 0) app.UseCors();
app.UseRateLimiter();
// CR-009 CSRF defence (with SameSite=Strict): a state-changing /api request authenticated by our cookies must
// carry the custom header, which a cross-site form cannot send and cross-site scripts cannot send without CORS.
app.Use(async (ctx, next) =>
{
    var req = ctx.Request;
    var unsafeMethod = !(HttpMethods.IsGet(req.Method) || HttpMethods.IsHead(req.Method) || HttpMethods.IsOptions(req.Method));
    var cookieAuth = !req.Headers.ContainsKey("Authorization")
                     && (req.Cookies.ContainsKey(AuthSessionService.AccessCookie) || req.Cookies.ContainsKey(AuthSessionService.RefreshCookie));
    if (unsafeMethod && cookieAuth && req.Path.StartsWithSegments("/api")
        && req.Headers[AuthSessionService.CsrfHeader] != AuthSessionService.CsrfHeaderValue)
    {
        await Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Request blocked",
            detail: "This request was blocked for your safety. Please refresh the page and try again.").ExecuteAsync(ctx);
        return;
    }
    await next();
});
app.UseAuthentication();
app.UseAuthorization();
// CR-020: in a production-style build the API also serves the built React app from wwwroot (one origin, so the
// SameSite=Strict cookies just work). Unknown /api/* paths still return 404 instead of the SPA page.
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();
app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/api/config", (IConfiguration config, SupportSettings support) =>
    new ElderCare.Api.Dtos.AppConfigDto(config.GetValue("Demo:Enabled", false), support.CallbackPromise, support.WhatsApp,
        new ElderCare.Api.Dtos.ConsentTextsDto(ConsentTexts.Version, ConsentTexts.EmergencyContact, ConsentTexts.FamilyMessages)));
if (File.Exists(Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html")))
    // "nonfile": requests for real files (/assets/*.js, /favicon.svg) are left to the static file middleware.
    app.MapFallbackToFile("{*path:regex(^(?!api(/|$)).*$):nonfile}", "index.html");

app.Run();
return 0;

public partial class Program;

public static class RateLimitPolicies
{
    public const string Auth = "auth";
}
