using System.Net;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using Microsoft.Extensions.DependencyInjection;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

/// <summary>CR-017: enum values in query strings must be exact, defined names; numbers and unknown values get 400.</summary>
public class EnumQueryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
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

    [Theory]
    [InlineData("/api/services?category=Bathing", HttpStatusCode.OK)]
    [InlineData("/api/services", HttpStatusCode.OK)]
    [InlineData("/api/services?category=", HttpStatusCode.OK)]
    [InlineData("/api/services?category=0", HttpStatusCode.BadRequest)]
    [InlineData("/api/services?category=99", HttpStatusCode.BadRequest)]
    [InlineData("/api/services?category=bathing", HttpStatusCode.BadRequest)]
    [InlineData("/api/services?category=Bathing,Nursing", HttpStatusCode.BadRequest)]
    [InlineData("/api/services?category=Massage", HttpStatusCode.BadRequest)]
    public async Task ServicesCategory(string url, HttpStatusCode expected) =>
        Assert.Equal(expected, (await factory.Browser().GetAsync(url)).StatusCode);

    [Theory]
    [InlineData("/api/admin/users?role=Caregiver", HttpStatusCode.OK)]
    [InlineData("/api/admin/users?role=Family", HttpStatusCode.OK)]
    [InlineData("/api/admin/users?role=2", HttpStatusCode.BadRequest)]
    [InlineData("/api/admin/users?role=99", HttpStatusCode.BadRequest)]
    [InlineData("/api/admin/users?role=admin", HttpStatusCode.BadRequest)]
    [InlineData("/api/admin/subscriptions?status=Pending", HttpStatusCode.OK)]
    [InlineData("/api/admin/subscriptions", HttpStatusCode.OK)]
    [InlineData("/api/admin/subscriptions?status=1", HttpStatusCode.BadRequest)]
    [InlineData("/api/admin/subscriptions?status=Expired", HttpStatusCode.BadRequest)]
    public async Task AdminFilters(string url, HttpStatusCode expected)
    {
        var res = await (await Admin()).GetAsync(url);
        Assert.Equal(expected, res.StatusCode);
        if (expected == HttpStatusCode.BadRequest)
            Assert.Contains("is not a valid", await res.Content.ReadAsStringAsync());
    }
}
