using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using Microsoft.Extensions.DependencyInjection;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

/// <summary>CR-030 / CR-031 over HTTP: roles, IDOR, multipart upload, photo endpoint headers.</summary>
public class CareTrackingApiTests(FamilyApiFactory factory) : IClassFixture<FamilyApiFactory>
{
    private DateTime Now => factory.FakeClock.Now.UtcDateTime;
    private static JsonElement Parse(string s) => JsonDocument.Parse(s).RootElement;
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 74, 70, 73, 70];
    private const string Medicine = """{"name":"Metformin","dose":"1 tablet 500 mg","times":["08:00","20:00"],"withFood":"AfterFood"}""";

    private async Task<(HttpClient Client, int Id)> Register(string role)
    {
        var client = factory.Browser();
        var body = role == "Family"
            ? $$"""{"fullName":"Omar Family","email":"{{Unique("family")}}","phone":"+971 50 000 0004","password":"Secret@123","role":"Family","country":"UAE"}"""
            : RegisterJson(Unique(role.ToLowerInvariant()), $"\"{role}\"");
        var res = await client.PostAsync("/api/auth/register", Json(body));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (client, Parse(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32());
    }

    private async Task<HttpClient> VerifiedCaregiver()
    {
        var (client, id) = await Register("Caregiver");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var u = (await db.Users.FindAsync(id))!;
        (u.IsVerified, u.Skills) = (true, "Bathing,Nursing,HelpingHand");
        await db.SaveChangesAsync();
        return client;
    }

    private async Task<HttpClient> Admin()
    {
        var email = Unique("admin");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new User { FullName = "Admin", Email = email, Role = UserRole.Admin, PasswordHash = BCrypt.Net.BCrypt.HashPassword("Secret@123") });
            await db.SaveChangesAsync();
        }
        var client = factory.Browser();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/auth/login", Json($$"""{"email":"{{email}}","password":"Secret@123"}"""))).StatusCode);
        return client;
    }

    private async Task<int> AddParent(HttpClient family)
    {
        var res = await family.PostAsync("/api/family/elders", Json(
            """{"fullName":"Shabana Sheikh","phone":"9000000005","country":"India","addressLine":"Flat 3B","locality":"Kothrud","city":"Pune","pincode":"411038"}"""));
        return Parse(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
    }

    private static async Task<HttpStatusCode> Status(Task<HttpResponseMessage> call) => (await call).StatusCode;

    private static MultipartFormDataContent PhotoForm(byte[] data, string type = "image/jpeg", string? lat = null, string? lng = null)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = new MediaTypeHeaderValue(type);
        form.Add(file, "photo", "selfie.jpg");
        if (lat is not null) form.Add(new StringContent(lat), "latitude");
        if (lng is not null) form.Add(new StringContent(lng), "longitude");
        return form;
    }

    [Fact]
    public async Task Medicines_RolesAndIdor()
    {
        var (family, _) = await Register("Family");
        var parentId = await AddParent(family);
        var (other, _) = await Register("Family");
        var (elder, _) = await Register("Elder");
        var cg = await VerifiedCaregiver();
        var admin = await Admin();

        var add = await family.PostAsync($"/api/family/elders/{parentId}/medicines", Json(Medicine));
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        Assert.Contains("no-store", add.Headers.CacheControl?.ToString());
        var medId = Parse(await add.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();

        foreach (var path in new[] { "medicines", "medicines/today", "medicines/adherence" })
            Assert.Equal(HttpStatusCode.NotFound, await Status(other.GetAsync($"/api/family/elders/{parentId}/{path}")));
        Assert.Equal(HttpStatusCode.NotFound, await Status(other.PutAsync($"/api/family/elders/{parentId}/medicines/{medId}", Json(Medicine))));
        Assert.Equal(HttpStatusCode.NotFound, await Status(other.PostAsync($"/api/family/elders/{parentId}/medicines/{medId}/taken", Json("""{"time":"08:00"}"""))));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(elder.GetAsync($"/api/family/elders/{parentId}/medicines")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync($"/api/family/elders/{parentId}/medicines")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync("/api/medicines/today")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(family.GetAsync("/api/medicines")));
        // An elder can't touch another elder's medicine through their own endpoints.
        Assert.Equal(HttpStatusCode.NotFound, await Status(elder.PutAsync($"/api/medicines/{medId}", Json(Medicine))));
        Assert.Equal(HttpStatusCode.NotFound, await Status(elder.PostAsync($"/api/medicines/{medId}/taken", Json("""{"time":"08:00"}"""))));
        // Admin-only list.
        foreach (var c in new[] { family, elder, cg })
            Assert.Equal(HttpStatusCode.Forbidden, await Status(c.GetAsync("/api/admin/medicines/missed")));
        Assert.Equal(HttpStatusCode.OK, await Status(admin.GetAsync("/api/admin/medicines/missed")));
        // Validation
        Assert.Equal(HttpStatusCode.BadRequest, await Status(family.PostAsync($"/api/family/elders/{parentId}/medicines",
            Json("""{"name":"X","times":[]}"""))));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(family.PostAsync($"/api/family/elders/{parentId}/medicines",
            Json("""{"name":"X","times":["8pm"]}"""))));

        // The structured list appears on the Medical ID.
        var medical = Parse(await family.GetStringAsync($"/api/family/elders/{parentId}/medical-id"));
        Assert.Equal("Metformin", medical.GetProperty("schedule")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Arrival_UploadAndPhotoAccess()
    {
        var (family, _) = await Register("Family");
        var parentId = await AddParent(family);
        var (other, _) = await Register("Family");
        var cg = await VerifiedCaregiver();
        var otherCg = await VerifiedCaregiver();
        var admin = await Admin();
        var res = await family.PostAsync($"/api/family/elders/{parentId}/bookings", Json($$"""{"serviceId":1,"scheduledAt":"{{Now.AddMinutes(40):O}}"}"""));
        var bookingId = Parse(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{bookingId}/accept", null)));
        factory.FakeClock.Advance(TimeSpan.FromMinutes(15));

        // Only the assigned caregiver; JPEG/PNG only (checked from the bytes, not the declared type); CSRF header required.
        Assert.Equal(HttpStatusCode.Forbidden, await Status(otherCg.PostAsync($"/api/bookings/{bookingId}/arrive", PhotoForm(Jpeg))));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(family.PostAsync($"/api/bookings/{bookingId}/arrive", PhotoForm(Jpeg))));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(cg.PostAsync($"/api/bookings/{bookingId}/arrive", PhotoForm("GIF89a.."u8.ToArray(), "image/jpeg"))));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(cg.PostAsync($"/api/bookings/{bookingId}/arrive", new MultipartFormDataContent())));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{bookingId}/arrive", PhotoForm(Jpeg, lat: "18.52", lng: "73.85"))));
        Assert.Equal(HttpStatusCode.Conflict, await Status(cg.PostAsync($"/api/bookings/{bookingId}/arrive", PhotoForm(Jpeg))));

        var photo = await family.GetAsync($"/api/bookings/{bookingId}/arrival-photo");
        Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
        Assert.Equal("image/jpeg", photo.Content.Headers.ContentType?.MediaType);
        Assert.Contains("no-store", photo.Headers.CacheControl?.ToString());
        Assert.Equal("nosniff", photo.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(Jpeg, await photo.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.OK, await Status(admin.GetAsync($"/api/bookings/{bookingId}/arrival-photo")));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.GetAsync($"/api/bookings/{bookingId}/arrival-photo")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(other.GetAsync($"/api/bookings/{bookingId}/arrival-photo")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(otherCg.GetAsync($"/api/bookings/{bookingId}/arrival-photo")));

        // Family sees the arrival time but not the location; admin sees both.
        var famView = Parse(await family.GetStringAsync("/api/bookings/mine")).EnumerateArray().Single(b => b.GetProperty("id").GetInt32() == bookingId);
        Assert.Equal((JsonValueKind.String, true, JsonValueKind.Null), (famView.GetProperty("arrivedAt").ValueKind,
            famView.GetProperty("hasArrivalPhoto").GetBoolean(), famView.GetProperty("arrivalLocation").ValueKind));
        var adminView = Parse(await admin.GetStringAsync("/api/bookings/mine")).EnumerateArray().Single(b => b.GetProperty("id").GetInt32() == bookingId);
        Assert.Equal(18.52, adminView.GetProperty("arrivalLocation").GetProperty("latitude").GetDouble());
    }

    [Fact]
    public async Task Arrival_ElderWithLoginCannotSeeTheSelfie()
    {
        var (elder, _) = await Register("Elder");
        var cg = await VerifiedCaregiver();
        var res = await elder.PostAsync("/api/bookings", Json($$"""{"serviceId":1,"scheduledAt":"{{Now.AddMinutes(40):O}}"}"""));
        var bookingId = Parse(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
        await cg.PostAsync($"/api/bookings/{bookingId}/accept", null);
        factory.FakeClock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{bookingId}/arrive", PhotoForm(Jpeg))));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(elder.GetAsync($"/api/bookings/{bookingId}/arrival-photo")));
        var mine = Parse(await elder.GetStringAsync("/api/bookings/mine")).EnumerateArray().Single(b => b.GetProperty("id").GetInt32() == bookingId);
        Assert.Equal(JsonValueKind.String, mine.GetProperty("arrivedAt").ValueKind); // but sees that the caregiver arrived
    }
}
