using System.Net;
using System.Text.Json;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using Microsoft.Extensions.DependencyInjection;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

/// <summary>CR-032 / CR-033 over HTTP: gender at sign-up, admin gender edit, preference / favourites IDOR, physio category.</summary>
public class ChoiceApiTests(FamilyApiFactory factory) : IClassFixture<FamilyApiFactory>
{
    private static JsonElement Parse(string s) => JsonDocument.Parse(s).RootElement;
    private static async Task<HttpStatusCode> Status(Task<HttpResponseMessage> call) => (await call).StatusCode;

    private async Task<(HttpClient Client, JsonElement Me)> Register(string role, string gender = "PreferNotToSay", string skills = "Bathing")
    {
        var client = factory.Browser();
        var body = role == "Family"
            ? $$"""{"fullName":"Omar Family","email":"{{Unique("family")}}","phone":"+971 50 000 0004","password":"Secret@123","role":"Family","country":"UAE"}"""
            : RegisterJson(Unique(role.ToLowerInvariant()), $"\"{role}\"", gender: gender).Replace("\"skills\":[\"Bathing\"]", $"\"skills\":[\"{skills}\"]");
        var res = await client.PostAsync("/api/auth/register", Json(body));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (client, Parse(await res.Content.ReadAsStringAsync()));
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

    [Fact]
    public async Task CaregiverGender_RequiredAtSignUp_ShownToThemAndAdmin_SetByAdmin()
    {
        var noGender = RegisterJson(Unique("cg"), "\"Caregiver\"").Replace(",\"gender\":\"PreferNotToSay\"", "");
        Assert.Equal(HttpStatusCode.BadRequest, await Status(factory.Browser().PostAsync("/api/auth/register", Json(noGender))));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(factory.Browser().PostAsync("/api/auth/register",
            Json(RegisterJson(Unique("cg"), "\"Caregiver\"", gender: "Other")))));

        var (cg, me) = await Register("Caregiver", "Female", "Physiotherapy");
        Assert.Equal(("Female", "Physiotherapy"), (me.GetProperty("gender").GetString(), me.GetProperty("skills")[0].GetString()));
        var (elder, elderMe) = await Register("Elder");
        Assert.Equal(JsonValueKind.Null, elderMe.GetProperty("gender").ValueKind);

        var admin = await Admin();
        var id = me.GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.PutAsync($"/api/admin/caregivers/{id}/gender", Json("""{"gender":"Male"}"""))));
        var set = await admin.PutAsync($"/api/admin/caregivers/{id}/gender", Json("""{"gender":"Male"}"""));
        Assert.Equal("Male", Parse(await set.Content.ReadAsStringAsync()).GetProperty("gender").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, await Status(admin.PutAsync($"/api/admin/caregivers/{id}/gender", Json("""{"gender":"3"}"""))));
        Assert.Equal(HttpStatusCode.NotFound, await Status(admin.PutAsync($"/api/admin/caregivers/{elderMe.GetProperty("id").GetInt32()}/gender", Json("""{"gender":"Male"}"""))));
        Assert.Contains(Parse(await admin.GetStringAsync("/api/admin/users?role=Caregiver")).EnumerateArray(),
            u => u.GetProperty("id").GetInt32() == id && u.GetProperty("gender").GetString() == "Male");
        Assert.Equal(HttpStatusCode.Forbidden, await Status(elder.GetAsync("/api/admin/users?role=Caregiver")));
    }

    [Fact]
    public async Task PreferencesAndPastCaregivers_OwnParentOnly()
    {
        var (family, _) = await Register("Family");
        var parent = Parse(await (await family.PostAsync("/api/family/elders", Json(
            """{"fullName":"Shabana Sheikh","phone":"9000000005","country":"India","addressLine":"Flat 3B","locality":"Kothrud","city":"Pune","pincode":"411038"}"""))).Content.ReadAsStringAsync());
        var parentId = parent.GetProperty("id").GetInt32();
        var (other, _) = await Register("Family");
        var (elder, _) = await Register("Elder");
        var (cg, _) = await Register("Caregiver");

        Assert.Equal(HttpStatusCode.OK, await Status(family.PutAsync($"/api/family/elders/{parentId}/preferences", Json("""{"womenCaregiversOnly":true}"""))));
        Assert.True(Parse(await family.GetStringAsync($"/api/family/elders/{parentId}/preferences")).GetProperty("womenCaregiversOnly").GetBoolean());
        Assert.Empty(Parse(await family.GetStringAsync($"/api/family/elders/{parentId}/caregivers/past")).EnumerateArray());
        foreach (var path in new[] { "preferences", "caregivers/past" })
            Assert.Equal(HttpStatusCode.NotFound, await Status(other.GetAsync($"/api/family/elders/{parentId}/{path}")));
        Assert.Equal(HttpStatusCode.NotFound, await Status(other.PutAsync($"/api/family/elders/{parentId}/preferences", Json("""{"womenCaregiversOnly":false}"""))));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(elder.GetAsync($"/api/family/elders/{parentId}/preferences")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(cg.GetAsync("/api/preferences")));
        Assert.Equal(HttpStatusCode.OK, await Status(elder.GetAsync("/api/caregivers/past")));

        // The family's booking takes the saved preference; nobody's gender appears in what the family sees.
        var booking = Parse(await (await family.PostAsync($"/api/family/elders/{parentId}/bookings",
            Json($$"""{"serviceId":1,"scheduledAt":"{{factory.FakeClock.Now.UtcDateTime.AddDays(1):O}}"}"""))).Content.ReadAsStringAsync());
        Assert.True(booking.GetProperty("womenOnly").GetBoolean());
        var mine = await family.GetStringAsync("/api/bookings/mine");
        Assert.DoesNotContain("gender", mine, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.BadRequest, await Status(family.PostAsync($"/api/family/elders/{parentId}/bookings",
            Json($$"""{"serviceId":1,"scheduledAt":"{{factory.FakeClock.Now.UtcDateTime.AddDays(1):O}}","preferredCaregiverId":{{1}}}"""))));
    }

    [Fact]
    public async Task PhysiotherapyCategory_IsAcceptedByTheStrictBinder()
    {
        var list = Parse(await factory.Browser().GetStringAsync("/api/services?category=Physiotherapy"));
        var only = Assert.Single(list.EnumerateArray());
        Assert.Equal(("Physiotherapy Session at Home", 45), (only.GetProperty("name").GetString(), only.GetProperty("durationMinutes").GetInt32()));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(factory.Browser().GetAsync("/api/services?category=physiotherapy")));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(factory.Browser().GetAsync("/api/services?category=3")));
    }
}
