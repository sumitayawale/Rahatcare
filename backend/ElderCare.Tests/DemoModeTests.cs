using System.Net;
using System.Text.Json;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

public class DemoApiFactory : ApiFactory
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
    [InlineData("admin@rahatcare.demo", "India", "INR")]
    public async Task DemoUsers_CanLogIn(string email, string country, string currency)
    {
        var res = await factory.Browser().PostAsync("/api/auth/login", Json($$"""{"email":"{{email}}","password":"Demo@123"}"""));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var me = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(country, me.GetProperty("country").GetString());
        Assert.Equal(currency, me.GetProperty("currency").GetString());
    }

    [Theory]
    [InlineData("Assisted Bath", 60, 599, 129)]
    [InlineData("Bed Bath & Hygiene", 45, 699, 149)]
    [InlineData("Nurse Home Visit (vitals & medicines)", 30, 799, 199)]
    [InlineData("Wound Care & Injection", 45, 999, 249)]
    [InlineData("Attendant 12-Hour Shift", 720, 899, 450)]
    [InlineData("12-Hour Nursing Shift", 720, 1499, 1200)]
    [InlineData("Companion Walk & Chat", 60, 349, 59)]
    [InlineData("Errands & Groceries", 90, 399, 79)]
    [InlineData("Doctor Visit Escort", 180, 899, 199)]
    public async Task Catalogue_HasSumitsApprovedPrices(string name, int minutes, int inr, int aed)
    {
        var list = JsonDocument.Parse(await factory.Browser().GetStringAsync("/api/services")).RootElement;
        Assert.Equal(9, list.GetArrayLength());
        var s = list.EnumerateArray().Single(x => x.GetProperty("name").GetString() == name);
        Assert.Equal(minutes, s.GetProperty("durationMinutes").GetInt32());
        var prices = s.GetProperty("prices").EnumerateArray().ToDictionary(p => p.GetProperty("currency").GetString()!, p => p.GetProperty("amount").GetDecimal());
        Assert.Equal(inr, prices["INR"]);
        Assert.Equal(aed, prices["AED"]);
    }
}
