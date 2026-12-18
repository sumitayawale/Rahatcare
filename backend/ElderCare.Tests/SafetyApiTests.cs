using System.Net;
using System.Text.Json;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

public class SafetyApiFactory : FamilyApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Support:WhatsAppNumber:India", "+919800000000");
    }
}

/// <summary>CR-027/028/029 over HTTP: who may see and do what.</summary>
public class SafetyApiTests(SafetyApiFactory factory) : IClassFixture<SafetyApiFactory>
{
    private DateTime Now => factory.FakeClock.Now.UtcDateTime;
    private static JsonElement Parse(string s) => JsonDocument.Parse(s).RootElement;

    private const string MedicalBody =
        """{"bloodGroup":"BPositive","allergies":"Penicillin","conditions":"Diabetes","medicines":"Metformin 500 mg","doctorName":"Dr. Mehta","doctorPhone":"9000000088","insuranceProvider":"Star","insurancePolicyNumber":"P-1","notes":"Hard of hearing"}""";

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
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return Parse(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
    }

    private async Task<int> Book(HttpClient elder, int minutesAhead = 40)
    {
        var res = await elder.PostAsync("/api/bookings", Json($$"""{"serviceId":1,"scheduledAt":"{{Now.AddMinutes(minutesAhead):O}}"}"""));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return Parse(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
    }

    private static async Task<HttpStatusCode> Status(Task<HttpResponseMessage> call) => (await call).StatusCode;

    // ---------- CR-029: every visibility rule ----------

    [Fact]
    public async Task MedicalId_VisibleToElderFamilyAdminAndAssignedCaregiverDuringTheVisitOnly()
    {
        var (elder, elderId) = await Register("Elder");
        var put = await elder.PutAsync("/api/medical-id", Json(MedicalBody));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Contains("no-store", put.Headers.CacheControl?.ToString());
        Assert.Equal("BPositive", Parse(await (await elder.GetAsync("/api/medical-id")).Content.ReadAsStringAsync()).GetProperty("bloodGroup").GetString());

        var bookingId = await Book(elder);
        var cg = await VerifiedCaregiver();
        var other = await VerifiedCaregiver();
        var (family, _) = await Register("Family");
        var admin = await Admin();
        var url = $"/api/bookings/{bookingId}/medical-id";

        // Before accepting: no caregiver sees it, and the open-job list never carries it.
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync(url)));
        Assert.DoesNotContain("Penicillin", await cg.GetStringAsync("/api/bookings/open"));
        Assert.Equal(HttpStatusCode.OK, await Status(elder.GetAsync(url)));
        Assert.Equal(HttpStatusCode.OK, await Status(admin.GetAsync(url)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(family.GetAsync(url))); // not their parent

        // Accepted: the assigned caregiver sees it; another caregiver doesn't.
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{bookingId}/accept", null)));
        var seen = Parse(await (await cg.GetAsync(url)).Content.ReadAsStringAsync());
        Assert.Equal(("Penicillin", "Metformin 500 mg"), (seen.GetProperty("allergies").GetString(), seen.GetProperty("medicines").GetString()));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(other.GetAsync(url)));

        // In progress: still visible. Completed: gone.
        factory.FakeClock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{bookingId}/start", null)));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.GetAsync(url)));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{bookingId}/complete", null)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync(url)));

        // Caregivers can't edit it (no endpoint for them), nor read the elder's own endpoint.
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.PutAsync("/api/medical-id", Json(MedicalBody))));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync("/api/medical-id")));

        // Cancelled after accepting: the caregiver loses it (CaregiverId cleared, CR-002).
        var second = await Book(elder, 120);
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{second}/accept", null)));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.GetAsync($"/api/bookings/{second}/medical-id")));
        Assert.Equal(HttpStatusCode.OK, await Status(elder.PostAsync($"/api/bookings/{second}/cancel", null)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync($"/api/bookings/{second}/medical-id")));

        // Admin sees it on the elder's SOS alert.
        var sosId = Parse(await (await elder.PostAsync("/api/sos", Json("{}"))).Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
        var sos = Parse(await admin.GetStringAsync("/api/sos")).EnumerateArray().Single(a => a.GetProperty("id").GetInt32() == sosId);
        Assert.Equal("Penicillin", sos.GetProperty("medicalId").GetProperty("allergies").GetString());
        Assert.NotEqual(0, elderId);
    }

    // ---------- CR-050: what a caregiver sees of the Medical ID ----------

    private static readonly string[] Hidden = ["doctorPhone", "insuranceProvider", "insurancePolicyNumber"];

    private static async Task AssertNoSensitiveLeak(HttpClient cg, params string[] urls)
    {
        foreach (var url in urls)
        {
            var res = await cg.GetAsync(url);
            if (res.StatusCode != HttpStatusCode.OK) continue;
            var body = await res.Content.ReadAsStringAsync();
            foreach (var secret in new[] { "9000000088", "+919000000088", "Star", "P-1", "Penicillin" })
                Assert.DoesNotContain(secret, body); // CR-050: never in the open-job / my-jobs views
        }
    }

    private async Task<(HttpClient Elder, HttpClient Cg, int BookingId)> ElderWithMedicalId(int minutesAhead)
    {
        var (elder, _) = await Register("Elder");
        Assert.Equal(HttpStatusCode.OK, await Status(elder.PutAsync("/api/medical-id", Json(MedicalBody))));
        var id = await Book(elder, minutesAhead);
        return (elder, await VerifiedCaregiver(), id);
    }

    [Fact]
    public async Task CaregiverMedicalId_OnTheVisitDay_HidesDoctorPhoneAndInsurance_ElderFamilyAdminSeeAll()
    {
        var (elder, cg, id) = await ElderWithMedicalId(40);
        var url = $"/api/bookings/{id}/medical-id";

        // Before accepting: open jobs carry no health data, and the medical-id endpoint is closed.
        await AssertNoSensitiveLeak(cg, "/api/bookings/open");
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync(url)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync($"/api/bookings/{id}/medicines/today")));

        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{id}/accept", null)));
        var res = await cg.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var raw = await res.Content.ReadAsStringAsync();
        var seen = Parse(raw);
        Assert.Equal(("Penicillin", "Diabetes", "Metformin 500 mg", "Dr. Mehta", "Hard of hearing", "BPositive"),
            (seen.GetProperty("allergies").GetString(), seen.GetProperty("conditions").GetString(), seen.GetProperty("medicines").GetString(),
             seen.GetProperty("doctorName").GetString(), seen.GetProperty("notes").GetString(), seen.GetProperty("bloodGroup").GetString()));
        foreach (var field in Hidden) Assert.False(seen.TryGetProperty(field, out _), $"{field} must not be sent to a caregiver");
        foreach (var secret in new[] { "9000000088", "Star", "P-1" }) Assert.DoesNotContain(secret, raw);
        Assert.Equal(HttpStatusCode.OK, await Status(cg.GetAsync($"/api/bookings/{id}/medicines/today")));
        await AssertNoSensitiveLeak(cg, "/api/bookings/mine", "/api/bookings/open");

        // Elder and admin: unchanged, full Medical ID.
        var admin = await Admin();
        foreach (var viewer in new[] { elder, admin })
        {
            var full = Parse(await viewer.GetStringAsync(url));
            Assert.Equal(("+919000000088", "Star", "P-1"), (full.GetProperty("doctorPhone").GetString(),
                full.GetProperty("insuranceProvider").GetString(), full.GetProperty("insurancePolicyNumber").GetString()));
        }

        // In progress, same day: still the reduced view. Completed: closed.
        factory.FakeClock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{id}/start", null)));
        var inProgress = Parse(await cg.GetStringAsync(url));
        Assert.False(inProgress.TryGetProperty("insurancePolicyNumber", out _));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{id}/complete", null)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync(url)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync($"/api/bookings/{id}/medicines/today")));
        await AssertNoSensitiveLeak(cg, "/api/bookings/mine");
    }

    [Fact]
    public async Task CaregiverMedicalId_OnAnotherDay_IsClosedWithAFriendlyMessage_ButNotForElderOrAdmin()
    {
        var (elder, cg, id) = await ElderWithMedicalId(60 * 24 * 2); // two days ahead
        var url = $"/api/bookings/{id}/medical-id";
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{id}/accept", null)));

        var res = await cg.GetAsync(url);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.Contains("only on the day of your visit", body);
        Assert.DoesNotContain("Penicillin", body);
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync($"/api/bookings/{id}/medicines/today")));
        await AssertNoSensitiveLeak(cg, "/api/bookings/mine");

        Assert.Equal(HttpStatusCode.OK, await Status(elder.GetAsync(url)));
        Assert.Equal(HttpStatusCode.OK, await Status(((await Admin())).GetAsync(url)));
    }

    [Fact]
    public async Task CaregiverMedicalId_LaterTheSameLocalDay_IsStillOpen_AndNextLocalDayIsClosed()
    {
        // The test clock is 06:00 UTC (11:30 in India): +4 h is the same local day, +24 h is not.
        var (_, cg, same) = await ElderWithMedicalId(240);
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{same}/accept", null)));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.GetAsync($"/api/bookings/{same}/medical-id")));
        var (_, cg2, next) = await ElderWithMedicalId(60 * 24);
        Assert.Equal(HttpStatusCode.OK, await Status(cg2.PostAsync($"/api/bookings/{next}/accept", null)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg2.GetAsync($"/api/bookings/{next}/medical-id")));
    }

    [Fact]
    public async Task CaregiverMedicalId_ClosedAfterCancelAndAfterRelease()
    {
        var (elder, cg, cancelled) = await ElderWithMedicalId(40);
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{cancelled}/accept", null)));
        Assert.Equal(HttpStatusCode.OK, await Status(elder.PostAsync($"/api/bookings/{cancelled}/cancel", null)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync($"/api/bookings/{cancelled}/medical-id")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync($"/api/bookings/{cancelled}/medicines/today")));

        var released = await Book(elder, 50);
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{released}/accept", null)));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.GetAsync($"/api/bookings/{released}/medical-id")));
        Assert.Equal(HttpStatusCode.OK, await Status(cg.PostAsync($"/api/bookings/{released}/release", null)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync($"/api/bookings/{released}/medical-id")));
        await AssertNoSensitiveLeak(cg, "/api/bookings/open", "/api/bookings/mine");
    }

    [Fact]
    public async Task MedicalId_FamilyKeepsTheFullView_ForTheirParent()
    {
        var (family, _) = await Register("Family");
        var parentId = await AddParent(family);
        Assert.Equal(HttpStatusCode.OK, await Status(family.PutAsync($"/api/family/elders/{parentId}/medical-id", Json(MedicalBody))));
        var full = Parse(await family.GetStringAsync($"/api/family/elders/{parentId}/medical-id"));
        Assert.Equal(("+919000000088", "P-1"), (full.GetProperty("doctorPhone").GetString(), full.GetProperty("insurancePolicyNumber").GetString()));
    }

    [Fact]
    public async Task MedicalId_FamilyEditsOnlyTheirOwnParent_AndInputIsValidated()
    {
        var (family, _) = await Register("Family");
        var parentId = await AddParent(family);
        var (otherFamily, _) = await Register("Family");
        var (elder, _) = await Register("Elder");

        var empty = Parse(await family.GetStringAsync($"/api/family/elders/{parentId}/medical-id"));
        Assert.Equal(("Unknown", JsonValueKind.Null), (empty.GetProperty("bloodGroup").GetString(), empty.GetProperty("updatedAt").ValueKind));
        Assert.Equal(HttpStatusCode.OK, await Status(family.PutAsync($"/api/family/elders/{parentId}/medical-id", Json(MedicalBody))));
        Assert.Equal(HttpStatusCode.NotFound, await Status(otherFamily.GetAsync($"/api/family/elders/{parentId}/medical-id")));
        Assert.Equal(HttpStatusCode.NotFound, await Status(otherFamily.PutAsync($"/api/family/elders/{parentId}/medical-id", Json(MedicalBody))));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(elder.GetAsync($"/api/family/elders/{parentId}/medical-id")));

        var tooLong = MedicalBody.Replace("Penicillin", new string('x', 501));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(family.PutAsync($"/api/family/elders/{parentId}/medical-id", Json(tooLong))));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(family.PutAsync($"/api/family/elders/{parentId}/medical-id",
            Json(MedicalBody.Replace("\"BPositive\"", "3")))));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(family.PutAsync($"/api/family/elders/{parentId}/medical-id",
            Json(MedicalBody.Replace("\"BPositive\"", "\"Z\"")))));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(family.PutAsync($"/api/family/elders/{parentId}/medical-id",
            Json(MedicalBody.Replace("9000000088", "call the doctor")))));
    }

    // ---------- CR-027 ----------

    [Fact]
    public async Task CheckIn_FamilySeesAndConfirmsOnlyTheirOwnParent()
    {
        var (family, _) = await Register("Family");
        var parentId = await AddParent(family);
        var (otherFamily, _) = await Register("Family");
        var (elder, _) = await Register("Elder");
        var cg = await VerifiedCaregiver();

        Assert.Equal(HttpStatusCode.OK, await Status(family.PutAsync($"/api/family/elders/{parentId}/checkin/settings",
            Json("""{"enabled":true,"deadline":"10:30"}"""))));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(family.PutAsync($"/api/family/elders/{parentId}/checkin/settings",
            Json("""{"enabled":true,"deadline":"25:00"}"""))));
        foreach (var path in new[] { "checkin" })
        {
            Assert.Equal(HttpStatusCode.NotFound, await Status(otherFamily.GetAsync($"/api/family/elders/{parentId}/{path}")));
            Assert.Equal(HttpStatusCode.NotFound, await Status(otherFamily.PostAsync($"/api/family/elders/{parentId}/{path}", null)));
            Assert.Equal(HttpStatusCode.Forbidden, await Status(elder.PostAsync($"/api/family/elders/{parentId}/{path}", null)));
            Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.PostAsync($"/api/family/elders/{parentId}/{path}", null)));
        }
        var ok = Parse(await (await family.PostAsync($"/api/family/elders/{parentId}/checkin", null)).Content.ReadAsStringAsync());
        Assert.Equal((true, "Omar Family", "Family", "10:30", "IST"), (ok.GetProperty("doneToday").GetBoolean(),
            ok.GetProperty("confirmedByName").GetString(), ok.GetProperty("confirmedByRole").GetString(),
            ok.GetProperty("deadline").GetString(), ok.GetProperty("zone").GetString()));

        // The elder's own endpoints are for elders only.
        Assert.Equal(HttpStatusCode.OK, await Status(elder.PostAsync("/api/checkin", null)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(family.PostAsync("/api/checkin", null)));
    }

    // ---------- admin-only lists, config ----------

    [Fact]
    public async Task AdminLists_AreAdminOnly_AndCallbackShowsBothNames()
    {
        var (family, _) = await Register("Family");
        var parentId = await AddParent(family);
        var (elder, _) = await Register("Elder");
        var cg = await VerifiedCaregiver();
        var admin = await Admin();

        var c = Parse(await (await family.PostAsync("/api/callbacks", Json($$"""{"reason":"BookVisit","elderId":{{parentId}}}"""))).Content.ReadAsStringAsync());
        Assert.Equal(("Omar Family", "Shabana Sheikh"), (c.GetProperty("requestedByName").GetString(), c.GetProperty("elderName").GetString()));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.PostAsync("/api/callbacks", Json("{}"))));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(elder.PostAsync("/api/callbacks", Json("""{"reason":"Urgent"}"""))));

        foreach (var client in new[] { family, elder, cg })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await Status(client.GetAsync("/api/admin/callbacks")));
            Assert.Equal(HttpStatusCode.Forbidden, await Status(client.GetAsync("/api/admin/checkins/missed")));
            Assert.Equal(HttpStatusCode.Forbidden, await Status(client.PostAsync($"/api/admin/callbacks/{c.GetProperty("id").GetInt32()}/done", null)));
        }
        var list = Parse(await admin.GetStringAsync("/api/admin/callbacks"));
        Assert.Contains(list.EnumerateArray(), x => x.GetProperty("id").GetInt32() == c.GetProperty("id").GetInt32());
        Assert.Equal(HttpStatusCode.OK, await Status(admin.PostAsync($"/api/admin/callbacks/{c.GetProperty("id").GetInt32()}/done", null)));
        Assert.Equal(HttpStatusCode.OK, await Status(admin.GetAsync("/api/admin/checkins/missed")));
    }

    [Fact]
    public async Task Config_ExposesSupportSettings()
    {
        var config = Parse(await factory.Browser().GetStringAsync("/api/config"));
        Assert.Equal("Our team will call you within 30 minutes.", config.GetProperty("callbackPromise").GetString());
        Assert.Equal("919800000000", config.GetProperty("whatsApp").GetProperty("India").GetString());
        Assert.False(config.GetProperty("whatsApp").TryGetProperty("UAE", out _));
    }
}
