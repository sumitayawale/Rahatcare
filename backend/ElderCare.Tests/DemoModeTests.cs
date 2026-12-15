using System.Net;
using System.Text.Json;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

public class DemoApiFactory : ApiFactory
{
    protected override bool DemoEnabled => true;
    protected override string? DemoAdminPassword => "Test-Admin-Pass-42";
}

/// <summary>Demo mode without Demo:AdminPassword: demo users exist, but no admin is created.</summary>
public class DemoNoAdminApiFactory : ApiFactory
{
    protected override bool DemoEnabled => true;
}

/// <summary>CR-018 / CR-020: demo mode exposes the flag and seeds demo users and the launch catalogue in both countries.</summary>
public class DemoModeTests(DemoApiFactory factory) : IClassFixture<DemoApiFactory>
{
    [Fact]
    public async Task Config_ReportsDemoMode()
    {
        var json = JsonDocument.Parse(await factory.Browser().GetStringAsync("/api/config")).RootElement;
        Assert.True(json.GetProperty("demoMode").GetBoolean());
    }

    [Theory]
    [InlineData("elder@rahatcare.demo", "India", "INR")]
    [InlineData("caregiver@rahatcare.demo", "India", "INR")]
    [InlineData("elder.dubai@rahatcare.demo", "UAE", "AED")]
    [InlineData("caregiver.dubai@rahatcare.demo", "UAE", "AED")]
    [InlineData("family.dubai@rahatcare.demo", "UAE", "AED")] // CR-019
    public async Task DemoUsers_CanLogIn(string email, string country, string currency)
    {
        var res = await factory.Browser().PostAsync("/api/auth/login", Json($$"""{"email":"{{email}}","password":"Demo@123"}"""));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var me = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(country, me.GetProperty("country").GetString());
        Assert.Equal(currency, me.GetProperty("currency").GetString());
    }

    /// <summary>CR-019: the Dubai family member manages their mother in Pune, whose India care plan is active.</summary>
    [Fact]
    public async Task DemoFamily_HasMotherInPune_WithActivePlan()
    {
        var client = factory.Browser();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/auth/login",
            Json("""{"email":"family.dubai@rahatcare.demo","password":"Demo@123"}"""))).StatusCode);
        var mother = JsonDocument.Parse(await client.GetStringAsync("/api/family/elders")).RootElement.EnumerateArray().Single();
        Assert.Equal(("India", "Pune", "INR"), (mother.GetProperty("country").GetString(), mother.GetProperty("city").GetString(),
            mother.GetProperty("currency").GetString()));
        var summary = JsonDocument.Parse(await client.GetStringAsync($"/api/family/elders/{mother.GetProperty("id").GetInt32()}/summary")).RootElement;
        Assert.Equal("Active", summary.GetProperty("plan").GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("Assisted Bath", 60, 599, 129)]
    [InlineData("Bed Bath & Hygiene", 45, 699, 149)]
    [InlineData("Nurse Home Visit (vitals & medicines)", 30, 799, 199)]
    [InlineData("Wound Care & Injection", 45, 999, 249)]
    [InlineData("Attendant 12-Hour Shift", 720, 899, 450)]
    [InlineData("12-Hour Nursing Shift", 720, 1499, 1200)]
    [InlineData("Companion Walk & Chat", 60, 349, 59)]
    [InlineData("Physiotherapy Session at Home", 45, 799, 249)]          // CR-033
    [InlineData("Home-Cooked Meals (cook visits, 2 hours)", 120, 499, 119)] // CR-033
    [InlineData("Errands & Groceries", 90, 399, 79)]
    [InlineData("Doctor Visit Escort", 180, 899, 199)]
    public async Task Catalogue_HasSumitsApprovedPrices(string name, int minutes, int inr, int aed)
    {
        var list = JsonDocument.Parse(await factory.Browser().GetStringAsync("/api/services")).RootElement;
        Assert.Equal(11, list.GetArrayLength()); // 9 launch services + CR-033 physiotherapy and meals
        var s = list.EnumerateArray().Single(x => x.GetProperty("name").GetString() == name);
        Assert.Equal(minutes, s.GetProperty("durationMinutes").GetInt32());
        var prices = s.GetProperty("prices").EnumerateArray().ToDictionary(p => p.GetProperty("currency").GetString()!, p => p.GetProperty("amount").GetDecimal());
        Assert.Equal(inr, prices["INR"]);
        Assert.Equal(aed, prices["AED"]);
    }

    [Fact]
    public async Task DemoAdmin_UsesConfiguredPassword_NotTheSharedDemoPassword()
    {
        var shared = await factory.Browser().PostAsync("/api/auth/login", Json("""{"email":"admin@rahatcare.demo","password":"Demo@123"}"""));
        Assert.Equal(HttpStatusCode.Unauthorized, shared.StatusCode);
        var configured = await factory.Browser().PostAsync("/api/auth/login", Json("""{"email":"admin@rahatcare.demo","password":"Test-Admin-Pass-42"}"""));
        Assert.Equal(HttpStatusCode.OK, configured.StatusCode);
    }
}

public class DemoNoAdminTests(DemoNoAdminApiFactory factory) : IClassFixture<DemoNoAdminApiFactory>
{
    [Fact]
    public async Task WithoutAdminPassword_NoAdminIsCreated_ButDemoUsersAre()
    {
        Assert.Equal(HttpStatusCode.OK, (await factory.Browser().PostAsync("/api/auth/login",
            Json("""{"email":"elder@rahatcare.demo","password":"Demo@123"}"""))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.Browser().PostAsync("/api/auth/login",
            Json("""{"email":"admin@rahatcare.demo","password":"Demo@123"}"""))).StatusCode);
    }
}

/// <summary>CR-018 fix 3: the catalogue exists even with demo mode off (own fixture, so no other test adds services).</summary>
public class CatalogueWithoutDemoTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task DemoOff_ServicesList_HasTheNineApprovedServicesWithBothPrices()
    {
        Assert.False(JsonDocument.Parse(await factory.Browser().GetStringAsync("/api/config")).RootElement.GetProperty("demoMode").GetBoolean());
        var list = JsonDocument.Parse(await factory.Browser().GetStringAsync("/api/services")).RootElement.EnumerateArray().ToList();
        Assert.Equal(11, list.Count); // 9 launch services + CR-033 physiotherapy and meals
        Assert.All(list, s => Assert.Equal(new[] { "INR", "AED" },
            s.GetProperty("prices").EnumerateArray().Select(p => p.GetProperty("currency").GetString()).ToArray()));
        Assert.All(list, s => Assert.All(s.GetProperty("prices").EnumerateArray(), p => Assert.True(p.GetProperty("amount").GetDecimal() > 0)));
        // No demo users when demo mode is off.
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.Browser().PostAsync("/api/auth/login",
            Json("""{"email":"elder@rahatcare.demo","password":"Demo@123"}"""))).StatusCode);
    }
}
