using System.Net;
using System.Text.Json;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

/// <summary>CR-038 over HTTP: phone formats, the structured emergency contact, its consent and who may change it.</summary>
public class EmergencyContactApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static JsonElement Parse(string s) => JsonDocument.Parse(s).RootElement;
    private static StringContent Body(string json) => Json(json);

    private static string ElderJson(string email, string? contactJson, string phone = "98765 43210") =>
        $$"""{"fullName":"Lata Rao","email":"{{email}}","phone":"{{phone}}","password":"Secret@123","role":"Elder","country":"India","addressLine":"1 Road","locality":"Camp","city":"Pune","pincode":"411001"{{(contactJson is null ? "" : $",\"emergencyContactDetails\":{contactJson}")}}}""";

    private async Task<(HttpClient Client, JsonElement User)> Post(string json)
    {
        var c = factory.Browser();
        var res = await c.PostAsync("/api/auth/register", Body(json));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (c, Parse(await res.Content.ReadAsStringAsync()));
    }

    private Task<(HttpClient Client, JsonElement User)> Family(string phone = "+44 7700 900123", bool consent = false) =>
        Post($$"""{"fullName":"Asha Family","email":"{{Unique("fam")}}","phone":"{{phone}}","password":"Secret@123","role":"Family","country":"UAE","messagesConsent":{{(consent ? "true" : "false")}}}""");

    private async Task<HttpClient> Admin()
    {
        var email = Unique("admin");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new User { FullName = "Admin", Email = email, Role = UserRole.Admin, Phone = "+919000000001", PasswordHash = BCrypt.Net.BCrypt.HashPassword("Secret@123") });
            await db.SaveChangesAsync();
        }
        var client = factory.Browser();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/auth/login", Body($$"""{"email":"{{email}}","password":"Secret@123"}"""))).StatusCode);
        return client;
    }

    [Fact]
    public async Task ElderSignUp_NeedsAContactAndTheConsentTick_ThenStoresItInternationally()
    {
        var c = factory.Browser();
        var res = await c.PostAsync("/api/auth/register", Body(ElderJson(Unique("e"), null)));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("Please add an emergency contact", await res.Content.ReadAsStringAsync());

        res = await c.PostAsync("/api/auth/register", Body(ElderJson(Unique("e"), """{"name":"Sunil","relation":"Son","phone":"98765 00000","consent":false}""")));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("Please tick the box", await res.Content.ReadAsStringAsync());

        res = await c.PostAsync("/api/auth/register", Body(ElderJson(Unique("e"), """{"name":"Sunil","relation":"Son","phone":"12345","consent":true}""")));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("Emergency contact's phone", await res.Content.ReadAsStringAsync());

        res = await c.PostAsync("/api/auth/register", Body(ElderJson(Unique("e"), null, phone: "call me")));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("98765 43210", await res.Content.ReadAsStringAsync());

        var (_, u) = await Post(ElderJson(Unique("e"), """{"name":"Sunil","relation":"Son","phone":"+44 7700 900123","consent":true}"""));
        Assert.Equal("+919876543210", u.GetProperty("phone").GetString());
        var d = u.GetProperty("emergencyContactDetails");
        Assert.Equal(("Sunil", "Son", "+447700900123", "Elder", "v1-2026-12"), (d.GetProperty("name").GetString(), d.GetProperty("relation").GetString(),
            d.GetProperty("phone").GetString(), d.GetProperty("consentBy").GetString(), d.GetProperty("consentVersion").GetString()));
        Assert.Equal("Sunil (son) +447700900123", u.GetProperty("emergencyContact").GetString()); // display string for older screens
        Assert.False(u.GetProperty("phoneNeedsFixing").GetBoolean());
    }

    [Fact]
    public async Task Elder_EditsOwnContact_ChangedPhoneClearsConsent_UntilTickedAgain_AndCannotRemoveIt()
    {
        var (elder, _) = await Post(ElderJson(Unique("e"), """{"name":"Sunil","relation":"Son","phone":"9876500000","consent":true}"""));
        var get = Parse(await elder.GetStringAsync("/api/emergency-contact"));
        var firstConsent = get.GetProperty("details").GetProperty("consentAt").GetDateTime();

        // same contact, ticked again: the original consent record stays
        var same = Parse(await (await elder.PutAsync("/api/emergency-contact", Body("""{"name":"Sunil","relation":"Son","phone":"+91 98765 00000","consent":true}"""))).Content.ReadAsStringAsync());
        Assert.Equal(firstConsent, same.GetProperty("details").GetProperty("consentAt").GetDateTime());

        var res = await elder.PutAsync("/api/emergency-contact", Body("""{"name":"Sunil","relation":"Son","phone":"9876511111","consent":false}"""));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var changed = Parse(await res.Content.ReadAsStringAsync()).GetProperty("details");
        Assert.Equal("+919876511111", changed.GetProperty("phone").GetString());
        Assert.Equal(JsonValueKind.Null, changed.GetProperty("consentAt").ValueKind);

        var ticked = Parse(await (await elder.PutAsync("/api/emergency-contact", Body("""{"name":"Sunil","relation":"Son","phone":"9876511111","consent":true}"""))).Content.ReadAsStringAsync());
        Assert.Equal("Elder", ticked.GetProperty("details").GetProperty("consentBy").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await elder.PutAsync("/api/emergency-contact", Body("""{"name":"","relation":null,"phone":"","consent":false}"""))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await elder.PutAsync("/api/emergency-contact", Body("""{"name":"Sunil","relation":"Uncle","phone":"9876511111"}"""))).StatusCode);
    }

    [Fact]
    public async Task OnlyTheElder_OrTheManagingFamily_CanSeeOrChangeTheContact()
    {
        var (family, _) = await Family();
        var parent = Parse(await (await family.PostAsync("/api/family/elders", Body(
            """{"fullName":"Meena","phone":"98765 22222","country":"India","addressLine":"1 Road","locality":"Camp","city":"Pune","pincode":"411001"}"""))).Content.ReadAsStringAsync());
        var id = parent.GetProperty("id").GetInt32();
        var (other, _) = await Family("+971 50 111 2222");
        var (elder, _) = await Post(ElderJson(Unique("e"), """{"name":"Sunil","relation":"Son","phone":"9876500000","consent":true}"""));
        var (cg, _) = await Post(RegisterJson(Unique("cg"), "\"Caregiver\""));

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/family/elders/{id}/emergency-contact")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsync($"/api/family/elders/{id}/emergency-contact",
            Body("""{"name":"Thief","relation":"Friend","phone":"9876599999","consent":true}"""))).StatusCode);
        foreach (var c in new[] { elder, cg })
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync($"/api/family/elders/{id}/emergency-contact")).StatusCode);
        foreach (var c in new[] { family, cg })
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PutAsync("/api/emergency-contact", Body("""{"name":"X Y","relation":"Friend","phone":"9876599999"}"""))).StatusCode);

        // the parent's contact is unchanged by the refused attempts
        var mine = Parse(await family.GetStringAsync($"/api/family/elders/{id}/emergency-contact"));
        Assert.Equal("Asha Family", mine.GetProperty("details").GetProperty("name").GetString());
    }

    [Fact]
    public async Task FamilyManagedParent_DefaultsToTheFamilyMember_WithTheirConsent_AndCanBeChanged()
    {
        var (family, f) = await Family(consent: true);
        Assert.Equal("+447700900123", f.GetProperty("phone").GetString()); // a UK number for a family member in the UAE
        var parent = Parse(await (await family.PostAsync("/api/family/elders", Body(
            """{"fullName":"Meena","phone":"098765 22222","country":"India","addressLine":"1 Road","locality":"Camp","city":"Pune","pincode":"411001"}"""))).Content.ReadAsStringAsync());
        Assert.Equal("+919876522222", parent.GetProperty("phone").GetString());
        var d = parent.GetProperty("emergencyContactDetails");
        Assert.Equal(("Asha Family", "Family", "+447700900123", "Family"), (d.GetProperty("name").GetString(), d.GetProperty("relation").GetString(),
            d.GetProperty("phone").GetString(), d.GetProperty("consentBy").GetString()));
        var id = parent.GetProperty("id").GetInt32();

        var res = await family.PutAsync($"/api/family/elders/{id}/emergency-contact", Body("""{"name":"Mr Joshi","relation":"Neighbour","phone":"98765 33333","consent":false}"""));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var changed = Parse(await res.Content.ReadAsStringAsync());
        Assert.Equal("Mr Joshi (neighbour) +91 98765 33333", changed.GetProperty("display").GetString());
        Assert.Equal(JsonValueKind.Null, changed.GetProperty("details").GetProperty("consentAt").ValueKind);

        // CR-038 review: an empty contact is refused; going back to the family member is an explicit choice
        Assert.Equal(HttpStatusCode.BadRequest, (await family.PutAsync($"/api/family/elders/{id}/emergency-contact", Body("""{"name":"","phone":""}"""))).StatusCode);
        var back = Parse(await (await family.PutAsync($"/api/family/elders/{id}/emergency-contact", Body("""{"useFamilyAsContact":true}"""))).Content.ReadAsStringAsync());
        Assert.Equal("Family", back.GetProperty("details").GetProperty("relation").GetString());

        // editing other details without a contact in the request leaves the contact as it is
        await family.PutAsync($"/api/family/elders/{id}/emergency-contact", Body("""{"name":"Mr Joshi","relation":"Neighbour","phone":"98765 33333","consent":true}"""));
        var edited = Parse(await (await family.PutAsync($"/api/family/elders/{id}", Body(
            """{"fullName":"Meena R","phone":"98765 22222","country":"India","addressLine":"1 Road","locality":"Camp","city":"Pune","pincode":"411001"}"""))).Content.ReadAsStringAsync());
        Assert.Equal("Mr Joshi", edited.GetProperty("emergencyContactDetails").GetProperty("name").GetString());
        var reset = Parse(await (await family.PutAsync($"/api/family/elders/{id}", Body(
            """{"fullName":"Meena R","phone":"98765 22222","country":"India","addressLine":"1 Road","locality":"Camp","city":"Pune","pincode":"411001","useFamilyAsContact":true}"""))).Content.ReadAsStringAsync());
        Assert.Equal("Family", reset.GetProperty("emergencyContactDetails").GetProperty("relation").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await family.PostAsync("/api/family/elders", Body(
            """{"fullName":"Meena","phone":"12","country":"India","addressLine":"1 Road","locality":"Camp","city":"Pune","pincode":"411001"}"""))).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.Users.AsNoTracking().SingleAsync(u => u.Id == f.GetProperty("id").GetInt32());
        Assert.Equal("v1-2026-12", stored.MessagesConsentVersion); // "I agree to receive messages about my parent's care"
        Assert.NotNull(stored.MessagesConsentAt);
    }

    [Fact]
    public async Task DoctorPhone_IsStoredInternationally_LandlinesAllowed_NonsenseRefused()
    {
        var (elder, _) = await Post(ElderJson(Unique("e"), """{"name":"Sunil","relation":"Son","phone":"9876500000","consent":true}"""));
        var res = await elder.PutAsync("/api/medical-id", Body("""{"bloodGroup":"APositive","doctorName":"Dr Rao","doctorPhone":"020 2553 1234"}"""));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("+912025531234", Parse(await res.Content.ReadAsStringAsync()).GetProperty("doctorPhone").GetString());
        res = await elder.PutAsync("/api/medical-id", Body("""{"bloodGroup":"APositive","doctorPhone":"ring the clinic"}"""));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("Doctor's phone", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Config_ShowsTheConsentSentences_AdminSeesPhonesToFix_AndSosCarriesTheContact()
    {
        var config = Parse(await factory.Browser().GetStringAsync("/api/config")).GetProperty("consent");
        Assert.Equal("v1-2026-12", config.GetProperty("version").GetString());
        Assert.Contains("agrees to receive messages about my care", config.GetProperty("emergencyContact").GetString());
        Assert.Equal("I agree to receive messages about my parent's care.", config.GetProperty("familyMessages").GetString());

        var (elder, e) = await Post(ElderJson(Unique("e"), """{"name":"Sunil","relation":"Son","phone":"9876500000","consent":true}"""));
        Assert.Equal(HttpStatusCode.OK, (await elder.PostAsync("/api/sos", Body("""{"message":"help"}"""))).StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new User { FullName = "Old Number", Email = Unique("old"), Role = UserRole.Caregiver, Phone = "12-34" });
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await elder.GetAsync("/api/admin/phones-to-fix")).StatusCode);
        var admin = await Admin();
        var fix = Parse(await admin.GetStringAsync("/api/admin/phones-to-fix")).EnumerateArray().ToList();
        Assert.Contains(fix, x => x.GetProperty("name").GetString() == "Old Number" && x.GetProperty("value").GetString() == "12-34");
        Assert.DoesNotContain(fix, x => x.GetProperty("userId").GetInt32() == e.GetProperty("id").GetInt32());

        var sos = Parse(await admin.GetStringAsync("/api/sos")).EnumerateArray().First(a => a.GetProperty("elderId").GetInt32() == e.GetProperty("id").GetInt32());
        Assert.Equal("+919876500000", sos.GetProperty("emergencyContactDetails").GetProperty("phone").GetString());
        Assert.Equal("Sunil (son) +91 98765 00000", sos.GetProperty("emergencyContact").GetString());
    }
}
