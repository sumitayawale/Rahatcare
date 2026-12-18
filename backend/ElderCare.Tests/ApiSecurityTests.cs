using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ElderCare.Api.Controllers;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace ElderCare.Tests;

/// <summary>In-memory API host with its own temporary SQLite file and a test-only JWT key (no ports opened).</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"eldercare-test-{Guid.NewGuid():N}.db");
    private string? _pgConnection;

    /// <summary>Requests per minute allowed on login/register. High by default so other tests are not throttled.</summary>
    protected virtual int AuthPermitLimit => 10_000;

    /// <summary>CR-020: demo mode (seed data + demo-login buttons). Off unless a test factory turns it on.</summary>
    protected virtual bool DemoEnabled => false;

    /// <summary>Demo:AdminPassword (null = not set, so no demo admin is created).</summary>
    protected virtual string? DemoAdminPassword => null;

    /// <summary>CR-022: the app's clock (null = the real clock). Tests that depend on the calendar month pin it.</summary>
    protected virtual TimeProvider? Clock => null;

    /// <summary>CR-044: the hosting environment (Production / Demo tests override it).</summary>
    protected virtual string EnvironmentName => "Testing";

    /// <summary>CR-044: Jwt:Key. Hosted environments refuse placeholder keys such as the default below.</summary>
    protected virtual string JwtKey => "test-only-jwt-key-0123456789abcdef-0123456789";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        // CR-043: SQLite file by default; a fresh PostgreSQL database when ELDERCARE_TEST_DB=postgres.
        if (TestDb.IsPostgres)
        {
            _pgConnection ??= TestDb.CreatePostgresDatabase();
            builder.UseSetting("Database:Provider", "PostgreSQL");
            builder.UseSetting("ConnectionStrings:Default", _pgConnection);
        }
        else builder.UseSetting("ConnectionStrings:Default", $"Data Source={_dbPath};Pooling=False");
        builder.UseSetting("Jwt:Key", JwtKey);
        builder.UseSetting("Demo:Enabled", DemoEnabled ? "true" : "false");
        if (DemoAdminPassword is not null) builder.UseSetting("Demo:AdminPassword", DemoAdminPassword);
        builder.UseSetting("Database:MigrateOnStartup", "true"); // CR-010
        builder.UseSetting("RateLimiting:Auth:PermitLimit", AuthPermitLimit.ToString());
        if (Clock is { } clock)
            builder.ConfigureTestServices(s => { s.RemoveAll<TimeProvider>(); s.AddSingleton(clock); });
    }

    /// <summary>A browser-like client: https (so Secure cookies flow), own cookie jar, sends the anti-CSRF header.</summary>
    public HttpClient Browser(bool csrfHeader = true, bool handleCookies = true)
    {
        var c = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = handleCookies });
        if (csrfHeader) c.DefaultRequestHeaders.Add(AuthSessionService.CsrfHeader, AuthSessionService.CsrfHeaderValue);
        return c;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (_pgConnection is not null) { TestDb.DropPostgresDatabase(_pgConnection); _pgConnection = null; }
        foreach (var f in new[] { _dbPath, _dbPath + "-shm", _dbPath + "-wal" })
            if (File.Exists(f)) File.Delete(f);
    }
}

public class ApiSecurityTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public ApiSecurityTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.Browser();
    }

    internal static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    internal static string RegisterJson(string email, string roleJson, string line = "12 MG Road", string locality = "Camp",
        string city = "Pune", string pincode = "411001", string country = "India", string gender = "PreferNotToSay")
    {
        // CR-038: phones valid for the country; elders must give a structured emergency contact with the consent tick.
        var phone = country == "UAE" ? "050 123 4567" : "9000000123";
        var contact = $$"""{"name":"Ravi","relation":"Son","phone":"{{(country == "UAE" ? "+971 50 000 0099" : "9000000099")}}","consent":true}""";
        return $$"""{"fullName":"Test Person","email":"{{email}}","phone":"{{phone}}","password":"Secret@123","role":{{roleJson}},"country":"{{country}}","addressLine":"{{line}}","locality":"{{locality}}","city":"{{city}}","pincode":"{{pincode}}","skills":["Bathing"],"gender":"{{gender}}","emergencyContactDetails":{{contact}}}""";
    }

    internal static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}@x.com";

    /// <summary>Registers a user in a fresh browser-like client; the session lives in that client's cookies.</summary>
    private async Task<(HttpClient Client, int Id)> Register(string role, string line = "12 MG Road", string locality = "Camp",
        string city = "Pune", string pincode = "411001")
    {
        var client = _factory.Browser();
        var res = await client.PostAsync("/api/auth/register",
            Json(RegisterJson(Unique(role.ToLowerInvariant()), $"\"{role}\"", line, locality, city, pincode)));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        return (client, doc.GetProperty("id").GetInt32());
    }

    private static HttpRequestMessage Bearer(HttpMethod m, string url, string token)
    {
        var r = new HttpRequestMessage(m, url);
        r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return r;
    }

    private async Task Verify(int caregiverId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Users.FindAsync(caregiverId))!.IsVerified = true;
        await db.SaveChangesAsync();
    }

    private async Task<int> SeedService()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var s = new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Test Bath", Description = "d", DurationMinutes = 60, PriceInr = 499, PriceAed = 129 };
        db.Services.Add(s);
        await db.SaveChangesAsync();
        return s.Id;
    }

    // ---------- CR-001 ----------

    [Theory]
    [InlineData("99")]        // undefined numeric role
    [InlineData("2")]         // numeric form of Admin
    [InlineData("0")]         // numeric form of Elder: integers are not accepted for enums at all
    [InlineData("\"Superuser\"")]
    public async Task Register_WithNumericOrUnknownRole_IsRejectedWith400(string roleJson)
    {
        var res = await _client.PostAsync("/api/auth/register", Json(RegisterJson(Unique("bad"), roleJson)));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
    }

    /// <summary>
    /// Names that bind to an enum value (including numeric strings, which System.Text.Json still parses even with
    /// allowIntegerValues: false) are stopped by the explicit Elder/Caregiver allowlist.
    /// </summary>
    [Theory]
    [InlineData("\"Admin\"")]
    [InlineData("\"99\"")]
    [InlineData("\"2\"")]
    public async Task Register_AsAdminOrNumericStringRole_IsForbidden(string roleJson)
    {
        var res = await _client.PostAsync("/api/auth/register", Json(RegisterJson(Unique("admin"), roleJson)));
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("Elder")]
    [InlineData("Caregiver")]
    [InlineData("Family")] // CR-019
    public async Task Register_AsElderOrCaregiver_Succeeds(string role) => await Register(role);

    [Fact]
    public async Task IntegerEnumInsideAList_IsRejected()
    {
        // Integer enums are refused everywhere in JSON bodies, not only for 'role' (here: skills: [0]).
        var body = """{"fullName":"Test Person","email":"cg-int@x.com","phone":"9000000123","password":"Secret@123","role":"Caregiver","country":"India","skills":[0]}""";
        var res = await _client.PostAsync("/api/auth/register", Json(body));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task TokenWithUndefinedRole_CannotListBookings()
    {
        string token;
        using (var scope = _factory.Services.CreateScope())
        {
            // CR-011: tokens are only accepted for an existing user with a matching security stamp, so use a real user
            // and give only the token an undefined role.
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = new User { FullName = "X", Email = Unique("x"), Role = UserRole.Elder };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            var tokens = scope.ServiceProvider.GetRequiredService<TokenService>();
            token = tokens.Create(new User { Id = user.Id, FullName = "X", Email = user.Email, Role = (UserRole)99, SecurityStamp = user.SecurityStamp });
        }
        var res = await _factory.Browser().SendAsync(Bearer(HttpMethod.Get, "/api/bookings/mine", token));
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Theory]
    [InlineData("Elder", true)]
    [InlineData("Caregiver", true)]
    [InlineData("Admin", true)]
    [InlineData("99", false)]
    [InlineData("2", false)]
    [InlineData("Elder,Caregiver", false)]
    [InlineData("admin", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void TryParseRole_AcceptsOnlyExactDefinedNames(string? value, bool ok) =>
        Assert.Equal(ok, ApiControllerBase.TryParseRole(value, out _));

    // ---------- CR-002 (end to end over HTTP) ----------

    [Fact]
    public async Task OpenJobs_UnverifiedCaregiverForbidden_VerifiedSeesReducedShape_CancelRemovesAccess()
    {
        var serviceId = await SeedService();
        var (elder, _) = await Register("Elder", "Flat 4B, 12 MG Road", "Kothrud", "Pune", "411038");
        var when = DateTime.UtcNow.AddDays(2).ToString("O");
        var create = await elder.PostAsync("/api/bookings",
            Json($$"""{"serviceId":{{serviceId}},"scheduledAt":"{{when}}","notes":"Diabetic, uses walker"}"""));
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var bookingId = JsonDocument.Parse(await create.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetInt32();

        // Unverified caregiver: 403 with the friendly message.
        var (cg, cgId) = await Register("Caregiver");
        var denied = await cg.GetAsync("/api/bookings/open");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Contains("awaiting verification", await denied.Content.ReadAsStringAsync());

        // Verified caregiver: reduced open-job shape only.
        await Verify(cgId);
        var open = await cg.GetAsync("/api/bookings/open");
        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        var openJson = await open.Content.ReadAsStringAsync();
        var job = JsonDocument.Parse(openJson).RootElement.EnumerateArray().Single(j => j.GetProperty("id").GetInt32() == bookingId);
        Assert.Equal("Kothrud, Pune", job.GetProperty("area").GetString()); // CR-013
        // Only id, service, status, scheduled time, area and the job's price (CR-018).
        Assert.Equal(new[] { "area", "askedForYouBy", "id", "price", "scheduledAt", "service", "status" }, // CR-032
            job.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain("Test Person", openJson); // elder's name
        Assert.DoesNotContain("MG Road", openJson);   // address line
        Assert.DoesNotContain("Flat 4B", openJson);
        Assert.DoesNotContain("411038", openJson);    // PIN code
        Assert.DoesNotContain("addressLine", openJson);
        Assert.DoesNotContain("pincode", openJson);
        Assert.DoesNotContain("9000000123", openJson); // also not as +919000000123
        Assert.DoesNotContain("Diabetic", openJson);

        // Accept: assigned caregiver now sees contact details.
        var accept = await cg.PostAsync($"/api/bookings/{bookingId}/accept", null);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        var mine = await cg.GetStringAsync("/api/bookings/mine");
        var assigned = JsonDocument.Parse(mine).RootElement.EnumerateArray().Single();
        Assert.Equal("+919000000123", assigned.GetProperty("elderPhone").GetString()); // CR-038: E.164
        Assert.Equal("Flat 4B, 12 MG Road, Kothrud, Pune 411038", assigned.GetProperty("address").GetString());
        Assert.Equal("411038", assigned.GetProperty("pincode").GetString());

        // Elder cancels: caregiver loses the booking entirely; elder still sees it as cancelled.
        var cancel = await elder.PostAsync($"/api/bookings/{bookingId}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var afterCancel = await cg.GetStringAsync("/api/bookings/mine");
        Assert.Equal(0, JsonDocument.Parse(afterCancel).RootElement.GetArrayLength());
        var elderView = await elder.GetStringAsync("/api/bookings/mine");
        Assert.Equal("Cancelled", JsonDocument.Parse(elderView).RootElement.EnumerateArray().Single().GetProperty("status").GetString());
    }

    // ---------- CR-013 (registration) ----------

    [Theory]
    [InlineData("12 MG Road", "Camp", "Pune", "4110")]    // bad PIN code
    [InlineData("12 MG Road", "Camp", "Pune", "abcdef")]
    [InlineData("", "Camp", "Pune", "411001")]           // missing house / street
    [InlineData("12 MG Road", "", "Pune", "411001")]     // missing locality
    [InlineData("12 MG Road", "Camp", "", "411001")]     // missing city
    public async Task RegisterElder_WithBadOrMissingAddress_Is400(string line, string locality, string city, string pincode)
    {
        var res = await _client.PostAsync("/api/auth/register", Json(RegisterJson(Unique("addr"), "\"Elder\"", line, locality, city, pincode)));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task RegisterCaregiver_WithoutAddress_IsAllowed()
    {
        var res = await _client.PostAsync("/api/auth/register", Json(RegisterJson(Unique("cgaddr"), "\"Caregiver\"", "", "", "", "")));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task RegisterElder_ProfileHasStructuredAddress()
    {
        var (elder, _) = await Register("Elder", " 9 Hill Rd ", " Baner ", " Pune ", "411045");
        var me = JsonDocument.Parse(await elder.GetStringAsync("/api/auth/me")).RootElement;
        Assert.Equal("9 Hill Rd", me.GetProperty("addressLine").GetString());
        Assert.Equal("Baner", me.GetProperty("locality").GetString());
        Assert.Equal("Pune", me.GetProperty("city").GetString());
        Assert.Equal("411045", me.GetProperty("pincode").GetString());
    }

    // ---------- CR-018 (registration) ----------

    [Fact]
    public async Task RegisterUaeElder_WithoutPin_IsAccepted_AndUsesAed()
    {
        var client = _factory.Browser();
        var res = await client.PostAsync("/api/auth/register",
            Json(RegisterJson(Unique("uae"), "\"Elder\"", "Villa 14, Street 7", "Al Barsha 2", "Dubai", "", "UAE")));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var me = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("UAE", me.GetProperty("country").GetString());
        Assert.Equal("AED", me.GetProperty("currency").GetString());
        Assert.Equal("", me.GetProperty("pincode").GetString());
    }

    [Fact]
    public async Task RegisterIndiaElder_WithoutPin_IsRejected()
    {
        var res = await _client.PostAsync("/api/auth/register", Json(RegisterJson(Unique("inpin"), "\"Elder\"", "12 MG Road", "Camp", "Pune", "", "India")));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Theory]
    [InlineData("\"Oman\"")]
    [InlineData("\"5\"")]
    [InlineData("1")]
    [InlineData("null")]
    public async Task Register_WithMissingOrUnknownCountry_Is400(string countryJson)
    {
        var json = RegisterJson(Unique("country"), "\"Caregiver\"").Replace("\"country\":\"India\"", $"\"country\":{countryJson}");
        var res = await _client.PostAsync("/api/auth/register", Json(json));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    /// <summary>
    /// CR-038: numbers are stored in international form by the account's country; international numbers typed with
    /// "+" (e.g. UK family members) are always accepted; a UAE local number is not an Indian number.
    /// </summary>
    [Theory]
    [InlineData("India", "9876543210", "+919876543210")]
    [InlineData("India", "+91 98765 43210", "+919876543210")]
    [InlineData("India", "+971 50 123 4567", "+971501234567")]
    [InlineData("UAE", "050-123-4567", "+971501234567")]
    [InlineData("India", "+44 7700 900123", "+447700900123")]
    [InlineData("UAE", "+1 (415) 555-0100", "+14155550100")]
    [InlineData("India", "050-123-4567", null)]
    [InlineData("India", "call me", null)]
    public async Task Register_PhoneFormats(string country, string phone, string? expected)
    {
        var json = RegisterJson(Unique("phone"), "\"Caregiver\"", country: country)
            .Replace(country == "UAE" ? "\"phone\":\"050 123 4567\"" : "\"phone\":\"9000000123\"", $"\"phone\":\"{phone}\"");
        var res = await _client.PostAsync("/api/auth/register", Json(json));
        Assert.Equal(expected is null ? HttpStatusCode.BadRequest : HttpStatusCode.OK, res.StatusCode);
        if (expected is not null) Assert.Equal(expected, JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("phone").GetString());
    }

    [Fact]
    public async Task ServicesList_ReturnsPricesWithCurrency()
    {
        var json = JsonDocument.Parse(await _client.GetStringAsync("/api/services")).RootElement;
        var bath = json.EnumerateArray().First(s => s.GetProperty("name").GetString() == "Assisted Bath");
        var prices = bath.GetProperty("prices").EnumerateArray()
            .Select(p => (p.GetProperty("currency").GetString() ?? "", p.GetProperty("amount").GetDecimal())).ToList(); // CR-017: no nullable mismatch (CS8620)
        Assert.Equal(new[] { ("INR", 599m), ("AED", 129m) }, prices);
    }

    // ---------- CR-020 ----------

    [Fact]
    public async Task Config_ExposesDemoFlag_OffByDefault()
    {
        var json = JsonDocument.Parse(await _client.GetStringAsync("/api/config")).RootElement;
        Assert.False(json.GetProperty("demoMode").GetBoolean());
    }

    [Fact]
    public async Task UnknownApiPath_Is404_NotTheSpaPage()
    {
        var res = await _client.GetAsync("/api/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }
}
