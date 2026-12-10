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
using Microsoft.Extensions.DependencyInjection;

namespace ElderCare.Tests;

/// <summary>In-memory API host with its own temporary SQLite file and a test-only JWT key (no ports opened).</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"eldercare-test-{Guid.NewGuid():N}.db");

    /// <summary>Requests per minute allowed on login/register. High by default so other tests are not throttled.</summary>
    protected virtual int AuthPermitLimit => 10_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_dbPath};Pooling=False");
        builder.UseSetting("Jwt:Key", "test-only-jwt-key-0123456789abcdef-0123456789");
        builder.UseSetting("SeedDemoData", "false");
        builder.UseSetting("RateLimiting:Auth:PermitLimit", AuthPermitLimit.ToString());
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

    internal static string RegisterJson(string email, string roleJson, string address = "12 MG Road, Pune") =>
        $$"""{"fullName":"Test Person","email":"{{email}}","phone":"9000000123","password":"Secret@123","role":{{roleJson}},"address":"{{address}}","skills":["Bathing"]}""";

    internal static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}@x.com";

    /// <summary>Registers a user in a fresh browser-like client; the session lives in that client's cookies.</summary>
    private async Task<(HttpClient Client, int Id)> Register(string role, string? address = null)
    {
        var client = _factory.Browser();
        var res = await client.PostAsync("/api/auth/register",
            Json(RegisterJson(Unique(role.ToLowerInvariant()), $"\"{role}\"", address ?? "12 MG Road, Pune")));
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
        var s = new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Assisted Bath", Description = "d", DurationMinutes = 60, Price = 499 };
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
    public async Task Register_AsElderOrCaregiver_Succeeds(string role) => await Register(role);

    [Fact]
    public async Task IntegerEnumInsideAList_IsRejected()
    {
        // Integer enums are refused everywhere in JSON bodies, not only for 'role' (here: skills: [0]).
        var body = """{"fullName":"Test Person","email":"cg-int@x.com","phone":"9000000123","password":"Secret@123","role":"Caregiver","skills":[0]}""";
        var res = await _client.PostAsync("/api/auth/register", Json(body));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task TokenWithUndefinedRole_CannotListBookings()
    {
        string token;
        using (var scope = _factory.Services.CreateScope())
        {
            var tokens = scope.ServiceProvider.GetRequiredService<TokenService>();
            token = tokens.Create(new User { Id = 12345, FullName = "X", Email = "x@x.com", Role = (UserRole)99 });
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
        var (elder, _) = await Register("Elder", "12 MG Road, Kothrud, Pune");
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
        Assert.Equal("Pune", job.GetProperty("area").GetString());
        // Only id, service, status, scheduled time and area.
        Assert.Equal(new[] { "area", "id", "scheduledAt", "service", "status" },
            job.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain("Test Person", openJson); // elder's name
        Assert.DoesNotContain("MG Road", openJson);
        Assert.DoesNotContain("9000000123", openJson);
        Assert.DoesNotContain("Diabetic", openJson);

        // Accept: assigned caregiver now sees contact details.
        var accept = await cg.PostAsync($"/api/bookings/{bookingId}/accept", null);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        var mine = await cg.GetStringAsync("/api/bookings/mine");
        var assigned = JsonDocument.Parse(mine).RootElement.EnumerateArray().Single();
        Assert.Equal("9000000123", assigned.GetProperty("elderPhone").GetString());
        Assert.Equal("12 MG Road, Kothrud, Pune", assigned.GetProperty("address").GetString());

        // Elder cancels: caregiver loses the booking entirely; elder still sees it as cancelled.
        var cancel = await elder.PostAsync($"/api/bookings/{bookingId}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var afterCancel = await cg.GetStringAsync("/api/bookings/mine");
        Assert.Equal(0, JsonDocument.Parse(afterCancel).RootElement.GetArrayLength());
        var elderView = await elder.GetStringAsync("/api/bookings/mine");
        Assert.Equal("Cancelled", JsonDocument.Parse(elderView).RootElement.EnumerateArray().Single().GetProperty("status").GetString());
    }
}
