using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

/// <summary>CR-044: throws on purpose, to check what visitors see when something fails (added to test factories only).</summary>
[ApiController, AllowAnonymous]
public class TestFailureController : ControllerBase
{
    public const string SecretText = "secret-personal-detail Kamala 12 MG Road";
    [HttpGet("/api/test-failure")] public IActionResult Api() => throw new InvalidOperationException(SecretText);
    [HttpGet("/test-failure-page")] public IActionResult Page() => throw new InvalidOperationException(SecretText);
}

/// <summary>Collects every log message the app's logging configuration lets through.</summary>
public sealed class AllLogsProvider : ILoggerProvider
{
    public ConcurrentQueue<(string Category, LogLevel Level, string Text)> Entries { get; } = new();
    public ILogger CreateLogger(string name) => new Logger(name, Entries);
    public void Dispose() { }

    private sealed class Logger(string category, ConcurrentQueue<(string, LogLevel, string)> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            entries.Enqueue((category, logLevel, formatter(state, exception) + (exception is null ? "" : " " + exception)));
    }
}

/// <summary>CR-044: the app as it runs for real users: Production, a random key, a built frontend in wwwroot.</summary>
public class ProductionApiFactory : ApiFactory
{
    public string WebRoot { get; } = Directory.CreateTempSubdirectory("rahatcare-prod-wwwroot-").FullName;
    public AllLogsProvider Logs { get; } = new();
    protected override string EnvironmentName => "Production";
    protected override string JwtKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    public ProductionApiFactory()
    {
        File.WriteAllText(Path.Combine(WebRoot, "index.html"),
            "<!doctype html><title>RahatCare</title><script src=\"/display-prefs.js\"></script><div id=root></div>");
        File.WriteAllText(Path.Combine(WebRoot, "display-prefs.js"), "// prefs");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting(WebHostDefaults.WebRootKey, WebRoot);
        builder.ConfigureServices(s => s.AddSingleton<ILoggerProvider>(Logs));
        builder.ConfigureTestServices(s => s.AddControllers().AddApplicationPart(typeof(TestFailureController).Assembly));
    }

    /// <summary>A browser on the real site's address (HSTS is never sent for localhost).</summary>
    public HttpClient Site(bool csrfHeader = true)
    {
        var c = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://rahatcare.example") });
        if (csrfHeader) c.DefaultRequestHeaders.Add(AuthSessionService.CsrfHeader, AuthSessionService.CsrfHeaderValue);
        return c;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (Directory.Exists(WebRoot)) Directory.Delete(WebRoot, recursive: true);
    }
}

/// <summary>A factory with any settings, to check which configurations refuse to start.</summary>
public class ConfiguredApiFactory(string environment, Dictionary<string, string?> settings, bool demo = false, string? jwtKey = null) : ApiFactory
{
    protected override string EnvironmentName => environment;
    protected override bool DemoEnabled => demo;
    protected override string JwtKey => jwtKey ?? "Zq8vN3xK2mP7rT5wY1bH6jL9cF4dS0gA";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        foreach (var (k, v) in settings) builder.UseSetting(k, v);
    }
}

public class ProductionConfigTests(ProductionApiFactory factory) : IClassFixture<ProductionApiFactory>
{
    private static readonly string[] HeaderNames =
        ["Content-Security-Policy", "X-Content-Type-Options", "X-Frame-Options", "Referrer-Policy", "Permissions-Policy"];

    private static string Header(HttpResponseMessage res, string name) =>
        res.Headers.TryGetValues(name, out var v) ? string.Join(",", v)
        : res.Content.Headers.TryGetValues(name, out var c) ? string.Join(",", c) : "";

    private static Exception StartupError(ApiFactory f)
    {
        var ex = Record.Exception(() => f.CreateClient());
        f.Dispose();
        Assert.NotNull(ex);
        return ex;
    }

    // ---- (1) / (8) unsafe configuration is refused ---------------------------------------------------------------

    [Fact]
    public void Production_RefusesDemoMode()
    {
        var ex = StartupError(new ConfiguredApiFactory("Production", [], demo: true));
        Assert.Contains("Demo:Enabled", ex.ToString());
    }

    [Theory]
    [InlineData("Staging")]
    [InlineData("production")]
    public void OtherHostedEnvironments_RefuseDemoMode(string env) =>
        Assert.Contains("Demo:Enabled", StartupError(new ConfiguredApiFactory(env, [], demo: true)).ToString());

    [Theory]
    [InlineData("dev-only-key-change-me-0123456789abcdef-NOT-FOR-PROD")] // appsettings.Development.json
    [InlineData("test-only-jwt-key-0123456789abcdef-0123456789")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("abababababababababababababababab")]
    public void Production_RefusesPlaceholderOrSimpleJwtKey(string key) =>
        Assert.Contains("Jwt:Key", StartupError(new ConfiguredApiFactory("Production", [], jwtKey: key)).ToString());

    [Fact]
    public void Production_RefusesShortJwtKey() =>
        Assert.Contains("Jwt:Key", StartupError(new ConfiguredApiFactory("Production", [], jwtKey: "Zq8vN3xK2mP7rT5w")).ToString());

    [Theory]
    [InlineData("*")]
    [InlineData("http://rahatcare.example")]
    [InlineData("https://localhost:5173")]
    [InlineData("https://rahatcare.example/path")]
    public void Production_RefusesUnsafeCorsOrigins(string origin) =>
        Assert.Contains("Cors:Origins",
            StartupError(new ConfiguredApiFactory("Production", new() { ["Cors:Origins:0"] = origin })).ToString());

    [Fact]
    public void Production_ListsEveryProblemAtOnce()
    {
        var text = StartupError(new ConfiguredApiFactory("Production", new() { ["Cors:Origins:0"] = "*" }, demo: true,
            jwtKey: "dev-only-key-change-me-0123456789abcdef-NOT-FOR-PROD")).ToString();
        Assert.Contains("Demo:Enabled", text);
        Assert.Contains("Jwt:Key", text);
        Assert.Contains("Cors:Origins", text);
    }

    [SqliteOnlyFact] // a hosted demo runs on SQLite; Demo + PostgreSQL is refused (DemoMode_IsRefusedOnPostgreSql)
    public async Task DemoEnvironment_AllowsDemoMode_WithDemoUsers()
    {
        using var demo = new ConfiguredApiFactory("Demo", [], demo: true);
        var json = JsonDocument.Parse(await demo.Browser().GetStringAsync("/api/config")).RootElement;
        Assert.True(json.GetProperty("demoMode").GetBoolean());
        using var scope = demo.Services.CreateScope();
        Assert.True(scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Any(u => u.Email == "elder@rahatcare.demo"));
    }

    [Fact]
    public void DemoEnvironment_StillRefusesPlaceholderKey() =>
        Assert.Contains("Jwt:Key", StartupError(new ConfiguredApiFactory("Demo", [], demo: true,
            jwtKey: "dev-only-key-change-me-0123456789abcdef-NOT-FOR-PROD")).ToString());

    [Fact]
    public void Problems_LocalEnvironmentsAreNotChecked()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Demo:Enabled"] = "true", ["Jwt:Key"] = "dev-only-key-change-me-0123456789abcdef-NOT-FOR-PROD", ["Cors:Origins:0"] = "http://localhost:5173",
        }).Build();
        Assert.Empty(ProductionSafety.Problems(new Env("Development"), config));
        Assert.Empty(ProductionSafety.Problems(new Env("Testing"), config));
        Assert.Equal(3, ProductionSafety.Problems(new Env("Production"), config).Count);
        Assert.Equal(2, ProductionSafety.Problems(new Env("Demo"), config).Count); // demo mode is fine there
    }

    [Fact]
    public void Problems_ARandomKeyAndHttpsOriginArePass()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)), ["Cors:Origins:0"] = "https://www.rahatcare.example",
        }).Build();
        Assert.Empty(ProductionSafety.Problems(new Env("Production"), config));
    }

    [Fact]
    public async Task Production_HasNoDemoUsersOrAccounts()
    {
        await factory.Site().GetAsync("/api/health");
        using var scope = factory.Services.CreateScope();
        Assert.Empty(scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(u => u.Email.EndsWith("@rahatcare.demo")));
        var json = JsonDocument.Parse(await factory.Site().GetStringAsync("/api/config")).RootElement;
        Assert.False(json.GetProperty("demoMode").GetBoolean());
    }

    // ---- (4) security headers --------------------------------------------------------------------------------------

    [Theory]
    [InlineData("/")]
    [InlineData("/caregiver")]
    [InlineData("/display-prefs.js")]
    [InlineData("/api/health")]
    [InlineData("/api/config")]
    [InlineData("/api/auth/me")]     // 401
    [InlineData("/api/nope")]        // 404
    public async Task EveryResponse_HasSecurityHeaders(string path)
    {
        var res = await factory.Site().GetAsync(path);
        foreach (var name in HeaderNames) Assert.False(string.IsNullOrEmpty(Header(res, name)), $"{name} missing on {path}");
        Assert.Equal(SecurityHeaders.ContentSecurityPolicy, Header(res, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(res, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(res, "X-Frame-Options"));
        Assert.Equal("strict-origin-when-cross-origin", Header(res, "Referrer-Policy"));
        Assert.Equal("max-age=31536000", Header(res, "Strict-Transport-Security"));
    }

    [Fact]
    public void Csp_AllowsOnlyOwnScriptsAndNoFraming()
    {
        var csp = SecurityHeaders.ContentSecurityPolicy;
        Assert.Contains("script-src 'self';", csp);
        Assert.DoesNotContain("unsafe-inline", csp);
        Assert.DoesNotContain("unsafe-eval", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.Contains("img-src 'self' blob:", csp); // arrival photo preview
        Assert.Contains("geolocation=(self)", SecurityHeaders.PermissionsPolicy);
        Assert.Contains("camera=(self)", SecurityHeaders.PermissionsPolicy);
        Assert.Contains("microphone=()", SecurityHeaders.PermissionsPolicy);
    }

    [Fact]
    public async Task Hsts_IsNotSentForLocalhost()
    {
        var res = await factory.Browser().GetAsync("/api/health"); // https://localhost
        Assert.Equal("", Header(res, "Strict-Transport-Security"));
        Assert.Equal("DENY", Header(res, "X-Frame-Options"));
    }

    [Fact]
    public async Task Testing_HasHeadersButNoHsts()
    {
        using var testing = new ConfiguredApiFactory("Testing", []);
        var res = await testing.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://rahatcare.example") })
            .GetAsync("/api/health");
        Assert.Equal("", Header(res, "Strict-Transport-Security"));
        Assert.Equal(SecurityHeaders.ContentSecurityPolicy, Header(res, "Content-Security-Policy"));
    }

    // ---- (5) CORS -----------------------------------------------------------------------------------------------

    [Fact]
    public async Task Cors_NoOtherSiteIsAllowedByDefault()
    {
        var req = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login");
        req.Headers.Add("Origin", "https://evil.example");
        req.Headers.Add("Access-Control-Request-Method", "POST");
        var res = await factory.Site().SendAsync(req);
        Assert.False(res.Headers.Contains("Access-Control-Allow-Origin"));
        var get = new HttpRequestMessage(HttpMethod.Get, "/api/config");
        get.Headers.Add("Origin", "http://localhost:5173"); // the old default origin is no longer allowed either
        Assert.False((await factory.Site().SendAsync(get)).Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Cors_OnlyTheConfiguredOriginIsAllowed()
    {
        using var f = new ConfiguredApiFactory("Production", new() { ["Cors:Origins:0"] = "https://www.rahatcare.example" });
        async Task<string?> Allowed(string origin)
        {
            var req = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login");
            req.Headers.Add("Origin", origin);
            req.Headers.Add("Access-Control-Request-Method", "POST");
            var res = await f.CreateClient().SendAsync(req);
            return res.Headers.TryGetValues("Access-Control-Allow-Origin", out var v) ? v.Single() : null;
        }
        Assert.Equal("https://www.rahatcare.example", await Allowed("https://www.rahatcare.example"));
        Assert.Null(await Allowed("https://evil.example"));
    }

    // ---- (6) friendly errors -----------------------------------------------------------------------------------

    [Fact]
    public async Task ApiFailure_IsPlainLanguageJson_WithReference_AndNoDetails()
    {
        var res = await factory.Site().GetAsync("/api/test-failure");
        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var body = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secret-personal-detail", body);
        Assert.DoesNotContain("InvalidOperationException", body);
        Assert.DoesNotContain("   at ", body); // stack trace
        var json = JsonDocument.Parse(body).RootElement;
        Assert.Equal(ErrorResponses.Title, json.GetProperty("title").GetString());
        var id = json.GetProperty("requestId").GetString();
        Assert.False(string.IsNullOrEmpty(id));
        Assert.EndsWith(id, json.GetProperty("detail").GetString());
        Assert.Equal(SecurityHeaders.ContentSecurityPolicy, Header(res, "Content-Security-Policy")); // headers survive the error
        // The log has the reference and the error type, so support can find it; the visitor sees neither the message nor the stack.
        Assert.Contains(factory.Logs.Entries, e => e.Text.Contains($"Request {id} failed with InvalidOperationException"));
    }

    [Fact]
    public async Task PageFailure_IsAFriendlyPage_WithReference()
    {
        var req = new HttpRequestMessage(HttpMethod.Get, "/test-failure-page");
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        var res = await factory.Site().SendAsync(req);
        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);
        Assert.Equal("text/html", res.Content.Headers.ContentType?.MediaType);
        var body = await res.Content.ReadAsStringAsync();
        Assert.Contains(ErrorResponses.Title, body);
        Assert.Contains("Go to the home page", body);
        Assert.DoesNotContain("secret-personal-detail", body);
        Assert.DoesNotContain("<script", body);
        var csp = Header(res, "Content-Security-Policy");
        Assert.StartsWith("default-src 'none'; style-src 'sha256-", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.Equal("DENY", Header(res, "X-Frame-Options"));
    }

    [Fact]
    public async Task ValidationErrors_CarryARequestId()
    {
        var res = await factory.Site().PostAsync("/api/auth/login", Json("""{"email":"not-an-email","password":""}"""));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.False(string.IsNullOrEmpty(JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("requestId").GetString()));
    }

    // ---- (7) logs without personal data ------------------------------------------------------------------------

    [Fact]
    public async Task Logs_HoldNoSqlOrPersonalData()
    {
        var email = Unique("logcheck");
        var reg = await factory.Site().PostAsync("/api/auth/register", Json(RegisterJson(email, "\"Elder\"")));
        Assert.Equal(HttpStatusCode.OK, reg.StatusCode);
        await factory.Site().PostAsync("/api/auth/login", Json($$"""{"email":"{{email}}","password":"Wrong@1234"}"""));
        var all = factory.Logs.Entries.ToArray();
        Assert.DoesNotContain(all, e => e.Category == "Microsoft.EntityFrameworkCore.Database.Command" && e.Level < LogLevel.Warning);
        Assert.DoesNotContain(all, e => e.Text.Contains(email, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(all, e => e.Text.Contains("12 MG Road") || e.Text.Contains("9000000123") || e.Text.Contains("Secret@123"));
        Assert.DoesNotContain(all, e => e.Text.Contains("SELECT ", StringComparison.Ordinal) || e.Text.Contains("INSERT INTO", StringComparison.Ordinal));
        Assert.Equal("Warning", factory.Services.GetRequiredService<IConfiguration>()["Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command"]);
    }

    private sealed class Env(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "ElderCare.Api";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

/// <summary>CR-044 (2): the one-time first-admin command.</summary>
public class FirstAdminTests(ProductionApiFactory factory) : IClassFixture<ProductionApiFactory>
{
    internal const string StrongPassword = "Tulip-Harbour-73-Lantern";

    internal static Func<string, string?> Vars(string? email, string? password, bool allowAdditional = false, string? name = null) =>
        v => v switch
        {
            FirstAdminSetup.EmailVariable => email,
            FirstAdminSetup.PasswordVariable => password,
            FirstAdminSetup.NameVariable => name,
            FirstAdminSetup.AllowAdditionalVariable => allowAdditional ? "true" : null,
            _ => null,
        };

    private FirstAdminSetup.Result Run(Func<string, string?> vars)
    {
        using var scope = factory.Services.CreateScope();
        return FirstAdminSetup.RunAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), vars).GetAwaiter().GetResult();
    }

    private int AdminCount()
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Count(u => u.Role == UserRole.Admin);
    }

    [Theory]
    [InlineData("short1A!")]                         // too short
    [InlineData("alllowercaseletters")]              // one kind only
    [InlineData("lowercaseand12345678")]             // two kinds only
    [InlineData("Aa1!Aa1!Aa1!Aa1!")]                 // too few different characters
    [InlineData("MyRahatCare-Admin-2027")]           // the app name
    [InlineData("Password-Strong-2027")]             // "password"
    [InlineData(" Leading-Space-2027x")]             // spaces at the ends
    [InlineData("Founder.Sumit-2027!")]              // contains the email name
    public void WeakPasswords_AreRefused(string password)
    {
        var result = FirstAdminSetup.PasswordProblem(password, "founder.sumit@rahatcare.example");
        Assert.NotNull(result);
    }

    [Fact]
    public void OverlongPassword_IsRefused() =>
        Assert.NotNull(FirstAdminSetup.PasswordProblem("Aa1!" + new string('x', 60) + "Bb2@Cc3#Dd4$", "admin@rahatcare.example"));

    [Fact]
    public void StrongPassword_IsAccepted() =>
        Assert.Null(FirstAdminSetup.PasswordProblem(StrongPassword, "founder@rahatcare.example"));

    [Fact]
    public async Task CreatesTheFirstAdmin_OnlyOnce_AndItCanLogIn()
    {
        // The class fixture's database starts with no admin (Production: no demo admin either).
        Assert.Equal(0, AdminCount());
        Assert.False(Run(Vars(null, StrongPassword)).Created);
        Assert.False(Run(Vars("founder@rahatcare.example", null)).Created);
        Assert.False(Run(Vars("not-an-email", StrongPassword)).Created);
        Assert.False(Run(Vars("admin@rahatcare.demo", StrongPassword)).Created);
        var weak = Run(Vars("founder@rahatcare.example", "weakpass"));
        Assert.False(weak.Created);
        Assert.DoesNotContain("weakpass", weak.Message);
        Assert.Equal(0, AdminCount());

        var created = Run(Vars("  Founder@RahatCare.example ", StrongPassword, name: "Sumit"));
        Assert.True(created.Created, created.Message);
        Assert.DoesNotContain(StrongPassword, created.Message);
        using (var scope = factory.Services.CreateScope())
        {
            var admin = scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Single(u => u.Role == UserRole.Admin);
            Assert.Equal("founder@rahatcare.example", admin.Email);
            Assert.Equal("Sumit", admin.FullName);
            Assert.StartsWith("$2", admin.PasswordHash); // BCrypt, never the password itself
        }
        var login = await factory.Site().PostAsync("/api/auth/login",
            Json($$"""{"email":"founder@rahatcare.example","password":"{{StrongPassword}}"}"""));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal("Admin", JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement.GetProperty("role").GetString());

        // A second run is refused while an admin exists …
        var again = Run(Vars("second@rahatcare.example", StrongPassword));
        Assert.False(again.Created);
        Assert.Contains("already exists", again.Message);
        Assert.Equal(1, AdminCount());
        // … the same email is refused even when more admins are allowed …
        Assert.False(Run(Vars("founder@rahatcare.example", StrongPassword, allowAdditional: true)).Created);
        // … and another admin needs the explicit setting.
        Assert.True(Run(Vars("second@rahatcare.example", "Orchid-Compass-58-Meadow", allowAdditional: true)).Created);
        Assert.Equal(2, AdminCount());
        // The password never reaches the logs.
        Assert.DoesNotContain(factory.Logs.Entries, e => e.Text.Contains(StrongPassword));
    }

    [Fact]
    public async Task NoHttpEndpointCreatesAnAdmin()
    {
        var res = await factory.Site().PostAsync("/api/auth/register", Json(RegisterJson(Unique("sneaky"), "\"Admin\"")));
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    /// <summary>The real command: runs the built app with --create-admin, in Production, against a fresh SQLite file.</summary>
    [SqliteOnlyFact]
    public void CreateAdminCommand_CreatesTheAccount_AndExits_WithoutPrintingThePassword()
    {
        var db = Path.Combine(Path.GetTempPath(), $"eldercare-cli-{Guid.NewGuid():N}.db");
        try
        {
            (int Code, string Output) RunCommand(string email)
            {
                var dll = typeof(Program).Assembly.Location;
                var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(dll)! };
                psi.ArgumentList.Add(dll);
                psi.ArgumentList.Add(FirstAdminSetup.CommandFlag);
                psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
                psi.Environment["ConnectionStrings__Default"] = $"Data Source={db};Pooling=False";
                psi.Environment["Database__MigrateOnStartup"] = "true";
                psi.Environment.Remove("Jwt__Key"); // not needed for the command
                psi.Environment[FirstAdminSetup.EmailVariable] = email;
                psi.Environment[FirstAdminSetup.PasswordVariable] = StrongPassword;
                using var p = Process.Start(psi)!;
                var stdout = p.StandardOutput.ReadToEndAsync();
                var stderr = p.StandardError.ReadToEndAsync();
                Assert.True(p.WaitForExit(60_000), "the command did not exit (did it start the website?)");
                return (p.ExitCode, stdout.Result + stderr.Result);
            }

            var first = RunCommand("cli-admin@rahatcare.example");
            Assert.True(first.Code == 0, first.Output);
            Assert.Contains("admin account was created", first.Output);
            Assert.DoesNotContain(StrongPassword, first.Output);
            Assert.DoesNotContain("Now listening", first.Output);

            var second = RunCommand("cli-other@rahatcare.example");
            Assert.Equal(1, second.Code);
            Assert.Contains("already exists", second.Output);
            Assert.DoesNotContain(StrongPassword, second.Output);

            using var conn = TestDb.NewContext($"Data Source={db};Pooling=False");
            Assert.Equal(["cli-admin@rahatcare.example"], conn.Users.Where(u => u.Role == UserRole.Admin).Select(u => u.Email).ToArray());
            Assert.Empty(conn.Users.Where(u => u.Email.EndsWith("@rahatcare.demo")));
        }
        finally
        {
            foreach (var f in new[] { db, db + "-shm", db + "-wal" }) if (File.Exists(f)) File.Delete(f);
        }
    }
}

/// <summary>CR-044 review: demo data never reaches Production, demo mode never runs on PostgreSQL, one admin under concurrency.</summary>
public class ProductionDemoDataTests
{
    private static ConfiguredApiFactory On(TestDb.SharedDatabase db, string env, bool demo = false) =>
        new(env, new() { ["ConnectionStrings:Default"] = TestDb.IsPostgres ? db.ConnectionString : db.ConnectionString + ";Pooling=False" }, demo: demo);

    /// <summary>A database that went through a demo start (demo users, incl. a demo admin).</summary>
    private static TestDb.SharedDatabase DemoDatabase()
    {
        var db = new TestDb.SharedDatabase();
        using (var demo = new ConfiguredApiFactory("Testing", new() { ["ConnectionStrings:Default"] = TestDb.IsPostgres ? db.ConnectionString : db.ConnectionString + ";Pooling=False" },
                   demo: true))
        {
            demo.CreateClient();
            using var scope = demo.Services.CreateScope();
            Assert.True(scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.Any(u => u.Email == "elder@rahatcare.demo"));
        }
        return db;
    }

    [Fact]
    public void Production_RefusesADatabaseWithDemoAccounts()
    {
        using var db = DemoDatabase();
        var prod = On(db, "Production");
        var ex = Record.Exception(() => prod.CreateClient());
        prod.Dispose();
        Assert.NotNull(ex);
        Assert.Contains("demo accounts", ex.ToString());
        Assert.Contains("fresh, empty database", ex.ToString());
    }

    [Fact]
    public async Task DemoEnvironment_AcceptsItsOwnDemoAccounts()
    {
        using var db = DemoDatabase();
        using var demo = On(db, "Demo", demo: !TestDb.IsPostgres); // demo mode is refused on PostgreSQL (see below)
        Assert.Equal(HttpStatusCode.OK, (await demo.CreateClient().GetAsync("/api/health")).StatusCode);
    }

    [Fact]
    public async Task CreateAdmin_RefusesADatabaseWithDemoAccounts_EvenThoughOnlyADemoAdminExists()
    {
        using var db = DemoDatabase();
        await using var ctx = db.NewContext();
        Assert.False(ctx.Users.Any(u => u.Role == UserRole.Admin && !u.Email.EndsWith("@rahatcare.demo"))); // no demo admin password set → none
        var result = await FirstAdminSetup.RunAsync(ctx, FirstAdminTests.Vars("founder@rahatcare.example", FirstAdminTests.StrongPassword));
        Assert.False(result.Created);
        Assert.Contains("demo accounts", result.Message);
        Assert.Contains("fresh, empty database", result.Message);
        Assert.DoesNotContain("admin account already exists", result.Message);
        Assert.False(ctx.Users.Any(u => u.Email == "founder@rahatcare.example"));
    }

    [Fact]
    public async Task CreateAdmin_IgnoresDemoAdmins_WhenCheckingForAnExistingAdmin()
    {
        // A demo admin alone (no other demo users) is still a demo account: refused for the demo data, not as "admin exists".
        using var db = new TestDb.SharedDatabase();
        using (var f = On(db, "Testing")) f.CreateClient(); // schema
        await using var ctx = db.NewContext();
        ctx.Users.Add(new User { FullName = "Platform Admin", Email = "admin@rahatcare.demo", Role = UserRole.Admin, PasswordHash = "x" });
        await ctx.SaveChangesAsync();
        var result = await FirstAdminSetup.RunAsync(ctx, FirstAdminTests.Vars("founder@rahatcare.example", FirstAdminTests.StrongPassword));
        Assert.False(result.Created);
        Assert.Contains("demo accounts", result.Message);
    }

    [Fact]
    public void DemoMode_IsRefusedOnPostgreSql()
    {
        var f = new ConfiguredApiFactory("Demo", new()
        {
            ["Database:Provider"] = "PostgreSQL", ["ConnectionStrings:Default"] = "Host=127.0.0.1;Database=never_used;Username=x;Password=y",
        }, demo: true);
        var ex = Record.Exception(() => f.CreateClient());
        f.Dispose();
        Assert.NotNull(ex);
        Assert.Contains("Database:Provider=PostgreSQL", ex.ToString());
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Demo:Enabled"] = "true", ["Database:Provider"] = "PostgreSQL", ["Jwt:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)) }).Build();
        Assert.Contains(ProductionSafety.Problems(new HostEnv("Demo"), config), p => p.Contains("PostgreSQL"));
        Assert.DoesNotContain(ProductionSafety.Problems(new HostEnv("Demo"), new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Demo:Enabled"] = "true", ["Jwt:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)) }).Build()),
            p => p.Contains("PostgreSQL")); // SQLite demo is fine
    }

    [Theory]
    [InlineData("Mallory@RahatCare.DEMO")]
    [InlineData("  elder@rahatcare.demo ")]
    [InlineData("x@RAHATCARE.demo")]
    public async Task Production_SignUpRefusesDemoDomainEmails_AndALookAlikeAccountCannotBlockStartup(string email)
    {
        using var db = new TestDb.SharedDatabase();
        using (var prod = On(db, "Production"))
        {
            var res = await prod.Browser().PostAsync("/api/auth/register", Json(RegisterJson(email, "\"Elder\"")));
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
            Assert.Equal("That email address is not allowed.",
                JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("detail").GetString());
        }
        await using (var ctx = db.NewContext())
        {
            Assert.False(ctx.Users.Any(u => u.Email.EndsWith("@rahatcare.demo")));
            // An account a visitor made before this fix (a look-alike, not one of the seeded demo accounts).
            ctx.Users.Add(new User { FullName = "Mallory", Email = "mallory@rahatcare.demo", Role = UserRole.Elder, PasswordHash = "x" });
            await ctx.SaveChangesAsync();
        }
        using (var again = On(db, "Production")) // the next start is fine
            Assert.Equal(HttpStatusCode.OK, (await again.Browser().GetAsync("/api/health")).StatusCode);
        await using (var ctx = db.NewContext()) // and the first admin can still be created
            Assert.True((await FirstAdminSetup.RunAsync(ctx, FirstAdminTests.Vars("founder@rahatcare.example", FirstAdminTests.StrongPassword))).Created);
    }

    [Theory]
    [InlineData("Testing")]
    [InlineData("Demo")]
    public async Task DemoAndLocalEnvironments_StillAllowDemoDomainSignUp(string env)
    {
        using var db = new TestDb.SharedDatabase();
        using var f = On(db, env);
        var res = await f.Browser().PostAsync("/api/auth/register", Json(RegisterJson($"new-{Guid.NewGuid():N}@rahatcare.demo", "\"Elder\"")));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    /// <summary>Three runs at the same moment (different emails) create exactly one admin. Repeated on fresh databases.</summary>
    [Fact]
    public async Task CreateAdmin_ConcurrentRuns_CreateExactlyOneAdmin()
    {
        for (var round = 0; round < 4; round++)
        {
            using var db = new TestDb.SharedDatabase();
            using var f = On(db, "Testing");
            f.CreateClient(); // schema
            var scopes = Enumerable.Range(0, 3).Select(_ => f.Services.CreateScope()).ToArray();
            try
            {
                using var start = new Barrier(3);
                var runs = scopes.Select((s, i) => Task.Run(async () =>
                {
                    var ctx = s.ServiceProvider.GetRequiredService<AppDbContext>();
                    start.SignalAndWait();
                    return await FirstAdminSetup.RunAsync(ctx, FirstAdminTests.Vars($"admin{i}@rahatcare.example", FirstAdminTests.StrongPassword));
                })).ToArray();
                var results = await Task.WhenAll(runs);
                Assert.Equal(1, results.Count(r => r.Created));
                Assert.All(results.Where(r => !r.Created), r => Assert.Contains("already exists", r.Message));
                await using var check = db.NewContext();
                Assert.Equal(1, check.Users.Count(u => u.Role == UserRole.Admin));
            }
            finally { foreach (var s in scopes) s.Dispose(); }
        }
    }

    private sealed class HostEnv(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "ElderCare.Api";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
