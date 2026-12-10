using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace ElderCare.Tests;

/// <summary>CR-020: a factory whose web root holds a tiny "built frontend", like the container's wwwroot.</summary>
public class SpaApiFactory : ApiFactory
{
    public string WebRoot { get; } = Directory.CreateTempSubdirectory("rahatcare-wwwroot-").FullName;

    public SpaApiFactory()
    {
        File.WriteAllText(Path.Combine(WebRoot, "index.html"), "<!doctype html><title>RahatCare</title><div id=root></div>");
        Directory.CreateDirectory(Path.Combine(WebRoot, "assets"));
        File.WriteAllText(Path.Combine(WebRoot, "assets", "app.js"), "console.log('app')");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting(WebHostDefaults.WebRootKey, WebRoot);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (Directory.Exists(WebRoot)) Directory.Delete(WebRoot, recursive: true);
    }
}

public class SpaHostingTests(SpaApiFactory factory) : IClassFixture<SpaApiFactory>
{
    [Theory]
    [InlineData("/")]
    [InlineData("/book")]
    [InlineData("/caregiver")]
    [InlineData("/some/deep/link")]
    public async Task AppRoutes_ServeIndexHtml(string path)
    {
        var res = await factory.Browser().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("text/html", res.Content.Headers.ContentType?.MediaType);
        Assert.Contains("<title>RahatCare</title>", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task StaticAssets_AreServedAsFiles()
    {
        var res = await factory.Browser().GetAsync("/assets/app.js");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("console.log('app')", await res.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await factory.Browser().GetAsync("/assets/missing.js")).StatusCode);
    }

    [Theory]
    [InlineData("/api/nope")]
    [InlineData("/api")]
    public async Task UnknownApiPaths_Are404_NotIndexHtml(string path) =>
        Assert.Equal(HttpStatusCode.NotFound, (await factory.Browser().GetAsync(path)).StatusCode);

    [Fact]
    public async Task Api_StillWorks() =>
        Assert.Equal(HttpStatusCode.OK, (await factory.Browser().GetAsync("/api/health")).StatusCode);
}
