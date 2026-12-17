using System.Net;
using System.Text.Json;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using Microsoft.Extensions.DependencyInjection;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

/// <summary>
/// CR-022: the app runs on a fixed clock in the middle of a month (the 15th of next month, 11:30 in India), so plan
/// periods and monthly allowances never depend on when the tests happen to run. It is in the future so login cookies stay valid.
/// </summary>
public class FamilyApiFactory : ApiFactory
{
    public FakeClock FakeClock { get; } = new(new DateTimeOffset(
        new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 15, 6, 0, 0, DateTimeKind.Utc).AddMonths(1)));
    protected override TimeProvider? Clock => FakeClock;
}

/// <summary>CR-019 end to end over HTTP: family registration, managed elders, IDOR protection, plans, SOS.</summary>
public class FamilyApiTests : IClassFixture<FamilyApiFactory>
{
    private readonly FamilyApiFactory _factory;
    public FamilyApiTests(FamilyApiFactory factory) => _factory = factory;

    /// <summary>"Now" as the app sees it (CR-022: a fixed mid-month time).</summary>
    private DateTime Now => _factory.FakeClock.Now.UtcDateTime;

    private const string ElderBody =
        """{"fullName":"Shabana Sheikh","phone":"9000000005","country":"India","addressLine":"Flat 3B, Rose Apts","locality":"Kothrud","city":"Pune","pincode":"411038","careNotes":"Diabetic"}""";

    private static JsonElement Parse(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<(HttpClient Client, int Id)> Register(string role, string country = "India")
    {
        var client = _factory.Browser();
        var body = role == "Family"
            ? $$"""{"fullName":"Omar Family","email":"{{Unique("family")}}","phone":"+971 50 000 0004","password":"Secret@123","role":"Family","country":"{{country}}"}"""
            : RegisterJson(Unique(role.ToLowerInvariant()), $"\"{role}\"");
        var res = await client.PostAsync("/api/auth/register", Json(body));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (client, Parse(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32());
    }

    private async Task<HttpClient> Admin()
    {
        var email = Unique("admin");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new User { FullName = "Admin", Email = email, Role = UserRole.Admin, PasswordHash = BCrypt.Net.BCrypt.HashPassword("Secret@123") });
            await db.SaveChangesAsync();
        }
        var client = _factory.Browser();
        var res = await client.PostAsync("/api/auth/login", Json($$"""{"email":"{{email}}","password":"Secret@123"}"""));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return client;
    }

    private async Task<int> AddElder(HttpClient family)
    {
        var res = await family.PostAsync("/api/family/elders", Json(ElderBody));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return Parse(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
    }

    private async Task<int> ServiceId(string name) =>
        Parse(await _factory.Browser().GetStringAsync("/api/services")).EnumerateArray()
            .Single(s => s.GetProperty("name").GetString() == name).GetProperty("id").GetInt32();

    private string BookingBody(int serviceId, int days = 1) =>
        $$"""{"serviceId":{{serviceId}},"scheduledAt":"{{Now.AddDays(days):O}}"}""";

    [Fact]
    public async Task Family_CanRegisterWithoutAddress_AndSeesHomeData()
    {
        var (family, _) = await Register("Family", "UAE");
        var me = Parse(await family.GetStringAsync("/api/auth/me"));
        Assert.Equal(("Family", "UAE", ""), (me.GetProperty("role").GetString(), me.GetProperty("country").GetString(), me.GetProperty("address").GetString()));
        Assert.Equal(HttpStatusCode.OK, (await family.GetAsync("/api/family/elders")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await family.GetAsync("/api/bookings/mine")).StatusCode);
        // Family accounts book through /api/family/elders/{id}/bookings, not as an elder.
        Assert.Equal(HttpStatusCode.Forbidden, (await family.PostAsync("/api/bookings", Json(BookingBody(1)))).StatusCode);
    }

    [Fact]
    public async Task ManagedElders_AreProtectedFromOtherFamilies_Caregivers_AndElders()
    {
        var (family, _) = await Register("Family");
        var elderId = await AddElder(family);
        var nurse = await ServiceId("Nurse Home Visit (vitals & medicines)");
        var (other, _) = await Register("Family");
        var (caregiver, _) = await Register("Caregiver");
        var (elder, _) = await Register("Elder");

        // Another family: the elder simply doesn't exist for them.
        Assert.Empty(Parse(await other.GetStringAsync("/api/family/elders")).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/family/elders/{elderId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsync($"/api/family/elders/{elderId}", Json(ElderBody))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/family/elders/{elderId}/bookings", Json(BookingBody(nurse)))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/family/elders/{elderId}/sos", Json("{}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/family/elders/{elderId}/plan", Json("""{"carePlanId":1}"""))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/family/elders/{elderId}/summary")).StatusCode);

        // Caregivers and elders can't use family endpoints at all.
        foreach (var c in new[] { caregiver, elder })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/family/elders")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync($"/api/family/elders/{elderId}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsync($"/api/family/elders/{elderId}/bookings", Json(BookingBody(nurse)))).StatusCode);
        }

        // The owning family books; the other family can't cancel or see it.
        var create = await family.PostAsync($"/api/family/elders/{elderId}/bookings", Json(BookingBody(nurse)));
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        var booking = Parse(await create.Content.ReadAsStringAsync());
        var bookingId = booking.GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsync($"/api/bookings/{bookingId}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await elder.PostAsync($"/api/bookings/{bookingId}/cancel", null)).StatusCode);
        Assert.Empty(Parse(await other.GetStringAsync("/api/bookings/mine")).EnumerateArray());
        Assert.Single(Parse(await family.GetStringAsync("/api/bookings/mine")).EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await family.PostAsync($"/api/bookings/{bookingId}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task BookingOnBehalf_PricedInInr_CaregiverStillSeesOnlyTheArea()
    {
        var (family, _) = await Register("Family", "UAE");
        var elderId = await AddElder(family);
        var bath = await ServiceId("Companion Walk & Chat");
        var res = await family.PostAsync($"/api/family/elders/{elderId}/bookings", Json(BookingBody(bath)));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var b = Parse(await res.Content.ReadAsStringAsync());
        Assert.Equal("INR", b.GetProperty("price").GetProperty("currency").GetString());
        Assert.False(b.GetProperty("coveredByPlan").GetBoolean());
        Assert.Equal("+919000000005", b.GetProperty("elderPhone").GetString()); // the family sees what the elder would

        // CR-002 unchanged: a verified caregiver in India sees only the reduced open-job view.
        var (cg, cgId) = await Register("Caregiver");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var u = (await db.Users.FindAsync(cgId))!;
            (u.IsVerified, u.Skills) = (true, "Bathing,Nursing,HelpingHand");
            await db.SaveChangesAsync();
        }
        var open = await cg.GetStringAsync("/api/bookings/open");
        var job = Parse(open).EnumerateArray().Single(j => j.GetProperty("id").GetInt32() == b.GetProperty("id").GetInt32());
        Assert.Equal("Kothrud, Pune", job.GetProperty("area").GetString());
        foreach (var secret in new[] { "Shabana", "Rose Apts", "411038", "9000000005", "Diabetic", "Omar", "+971" })
            Assert.DoesNotContain(secret, open);
    }

    [Fact]
    public async Task PlanLifecycle_RequestPendingNotCovered_AdminActivates_ThenCovered_SummaryAndStats()
    {
        var (family, _) = await Register("Family", "UAE");
        var elderId = await AddElder(family);
        var nurse = await ServiceId("Nurse Home Visit (vitals & medicines)");
        var plan = Parse(await _factory.Browser().GetStringAsync("/api/plans")).EnumerateArray().Single();
        Assert.Equal(("Parents in India — Care Plan", 499m, "AED"), (plan.GetProperty("name").GetString(),
            plan.GetProperty("price").GetProperty("amount").GetDecimal(), plan.GetProperty("price").GetProperty("currency").GetString()));

        var req = await family.PostAsync($"/api/family/elders/{elderId}/plan", Json($$"""{"carePlanId":{{plan.GetProperty("id").GetInt32()}}}"""));
        Assert.Equal(HttpStatusCode.OK, req.StatusCode);
        var subId = Parse(await req.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
        var pendingBooking = Parse(await (await family.PostAsync($"/api/family/elders/{elderId}/bookings", Json(BookingBody(nurse)))).Content.ReadAsStringAsync());
        Assert.False(pendingBooking.GetProperty("coveredByPlan").GetBoolean());

        // Only admins manage subscriptions.
        Assert.Equal(HttpStatusCode.Forbidden, (await family.PostAsync($"/api/admin/subscriptions/{subId}/activate", null)).StatusCode);
        var admin = await Admin();
        var pending = Parse(await admin.GetStringAsync("/api/admin/subscriptions?status=Pending")).EnumerateArray()
            .Single(s => s.GetProperty("id").GetInt32() == subId);
        Assert.Equal("+971500000004", pending.GetProperty("familyPhone").GetString()); // CR-038: stored in international form
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/subscriptions/{subId}/activate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/admin/subscriptions/{subId}/activate", null)).StatusCode);

        // One hour ahead of the fixed mid-month clock: inside this month's paid period and allowance.
        var soon = $$"""{"serviceId":{{nurse}},"scheduledAt":"{{Now.AddHours(1):O}}"}""";
        var covered = Parse(await (await family.PostAsync($"/api/family/elders/{elderId}/bookings", Json(soon))).Content.ReadAsStringAsync());
        Assert.True(covered.GetProperty("coveredByPlan").GetBoolean()); // the family's UI shows "Included in plan"
        Assert.Equal((799m, "INR"), (covered.GetProperty("price").GetProperty("amount").GetDecimal(), covered.GetProperty("price").GetProperty("currency").GetString()));

        var summary = Parse(await family.GetStringAsync($"/api/family/elders/{elderId}/summary"));
        Assert.Equal("Active", summary.GetProperty("plan").GetProperty("status").GetString());
        var nurseAllowance = summary.GetProperty("allowance").EnumerateArray().Single(a => a.GetProperty("serviceId").GetInt32() == nurse);
        Assert.Equal((1, 4), (nurseAllowance.GetProperty("used").GetInt32(), nurseAllowance.GetProperty("included").GetInt32()));

        var stats = Parse(await admin.GetStringAsync("/api/admin/stats"));
        Assert.True(stats.GetProperty("activePlans").GetInt32() >= 1);
        Assert.Equal("AED", stats.GetProperty("planRevenuePerMonth").GetProperty("currency").GetString());

        // Record next month's payment: admin only, active plans only.
        Assert.Equal(HttpStatusCode.Forbidden, (await family.PostAsync($"/api/admin/subscriptions/{subId}/renew", null)).StatusCode);
        var renew = await admin.PostAsync($"/api/admin/subscriptions/{subId}/renew", null);
        Assert.Equal(HttpStatusCode.OK, renew.StatusCode);
        Assert.Equal(2, Parse(await renew.Content.ReadAsStringAsync()).GetProperty("paidMonths").GetInt32());

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/subscriptions/{subId}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/admin/subscriptions/{subId}/renew", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/admin/subscriptions/{subId}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task FamilySos_ShowsElderAddressAndFamilyContactToAdmin()
    {
        var (family, _) = await Register("Family", "UAE");
        var elderId = await AddElder(family);
        var res = await family.PostAsync($"/api/family/elders/{elderId}/sos", Json("""{"message":"Mother is not answering her phone"}"""));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var sosId = Parse(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();

        var admin = await Admin();
        var sos = Parse(await admin.GetStringAsync("/api/sos")).EnumerateArray().Single(s => s.GetProperty("id").GetInt32() == sosId);
        Assert.Equal(("Shabana Sheikh", "Omar Family", "+971500000004"), (sos.GetProperty("elderName").GetString(),
            sos.GetProperty("raisedByName").GetString(), sos.GetProperty("raisedByPhone").GetString()));
        Assert.Contains("Kothrud, Pune 411038", sos.GetProperty("address").GetString());
    }

    /// <summary>CR-019 review: plan visits show their INR value to caregivers, and caregivers earn 75% of it.</summary>
    [Fact]
    public async Task CoveredVisit_CaregiverSeesInrValue_AndEarns75Percent()
    {
        var (family, _) = await Register("Family", "UAE");
        var elderId = await AddElder(family);
        var nurse = await ServiceId("Nurse Home Visit (vitals & medicines)");
        var planId = Parse(await _factory.Browser().GetStringAsync("/api/plans")).EnumerateArray().Single().GetProperty("id").GetInt32();
        var subId = Parse(await (await family.PostAsync($"/api/family/elders/{elderId}/plan", Json($$"""{"carePlanId":{{planId}}}"""))).Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
        var admin = await Admin();
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/subscriptions/{subId}/activate", null)).StatusCode);
        var booked = Parse(await (await family.PostAsync($"/api/family/elders/{elderId}/bookings", Json(BookingBody(nurse)))).Content.ReadAsStringAsync());
        Assert.True(booked.GetProperty("coveredByPlan").GetBoolean());
        var bookingId = booked.GetProperty("id").GetInt32();

        var (cg, cgId) = await Register("Caregiver");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var u = (await db.Users.FindAsync(cgId))!;
            (u.IsVerified, u.Skills) = (true, "Bathing,Nursing,HelpingHand");
            await db.SaveChangesAsync();
        }
        var job = Parse(await cg.GetStringAsync("/api/bookings/open")).EnumerateArray().Single(j => j.GetProperty("id").GetInt32() == bookingId);
        Assert.Equal((799m, "INR"), (job.GetProperty("price").GetProperty("amount").GetDecimal(), job.GetProperty("price").GetProperty("currency").GetString()));

        using (var scope = _factory.Services.CreateScope()) // the visit is done (start/complete need the real visit time)
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var b = (await db.Bookings.FindAsync(bookingId))!;
            (b.CaregiverId, b.Status, b.CompletedAt) = (cgId, BookingStatus.Completed, Now);
            await db.SaveChangesAsync();
        }
        var earnings = Parse(await cg.GetStringAsync("/api/bookings/earnings"));
        Assert.Equal(75, earnings.GetProperty("sharePercent").GetInt32());
        var inr = earnings.GetProperty("earned").EnumerateArray().Single(m => m.GetProperty("currency").GetString() == "INR");
        Assert.Equal(599.25m, inr.GetProperty("amount").GetDecimal());
        Assert.Equal(HttpStatusCode.Forbidden, (await family.GetAsync("/api/bookings/earnings")).StatusCode);
    }
}
