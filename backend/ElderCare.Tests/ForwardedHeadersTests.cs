using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using ElderCare.Api.Services;
using static ElderCare.Tests.ApiSecurityTests;

namespace ElderCare.Tests;

/// <summary>
/// The in-memory test server has no network connection, so this sets the connection's remote IP from a test-only
/// header before the app's own middleware runs (it plays the part of the TCP peer, e.g. the load balancer).
/// </summary>
public class RemoteIpStartupFilter : IStartupFilter
{
    public const string Header = "X-Test-Remote-IP";
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((ctx, nextMw) =>
        {
            if (IPAddress.TryParse(ctx.Request.Headers[Header].ToString(), out var ip)) ctx.Connection.RemoteIpAddress = ip;
            return nextMw();
        });
        next(app);
    };
}

/// <summary>Login limit of 3 per minute; optionally one trusted proxy at 10.0.0.1.</summary>
public class LimitedApiFactory : ApiFactory
{
    protected override int AuthPermitLimit => 3;
    protected virtual string? TrustedProxy => null;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        if (TrustedProxy is not null) builder.UseSetting("ForwardedHeaders:KnownProxies:0", TrustedProxy);
        builder.ConfigureTestServices(s => s.AddSingleton<IStartupFilter, RemoteIpStartupFilter>());
    }
}

public class TrustedProxyApiFactory : LimitedApiFactory
{
    protected override string? TrustedProxy => "10.0.0.1";
}

internal static class LoginAttempts
{
    /// <summary>A failed login from the given TCP peer, optionally with an X-Forwarded-For header.</summary>
    public static async Task<HttpStatusCode> Attempt(ApiFactory factory, string remoteIp, string? forwardedFor)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            { Content = Json("""{"email":"nobody@x.com","password":"wrong-password-1"}""") };
        req.Headers.Add(RemoteIpStartupFilter.Header, remoteIp);
        if (forwardedFor is not null) req.Headers.Add("X-Forwarded-For", forwardedFor);
        return (await factory.Browser().SendAsync(req)).StatusCode;
    }

    public static async Task<List<HttpStatusCode>> Attempts(ApiFactory factory, int count, string remoteIp, string? forwardedFor) =>
        [.. await Task.WhenAll(Enumerable.Range(0, count).Select(_ => Attempt(factory, remoteIp, forwardedFor)))];
}

/// <summary>CR-012: behind a trusted proxy, each real client (X-Forwarded-For) gets its own login limit.</summary>
public class TrustedProxyTests(TrustedProxyApiFactory factory) : IClassFixture<TrustedProxyApiFactory>
{
    [Fact]
    public async Task ClientsBehindTheTrustedProxy_HaveSeparateLimits()
    {
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, await LoginAttempts.Attempts(factory, 3, "10.0.0.1", "203.0.113.10"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAttempts.Attempt(factory, "10.0.0.1", "203.0.113.10"));
        // Another visitor through the same proxy is not blocked by the first one.
        Assert.NotEqual(HttpStatusCode.TooManyRequests, await LoginAttempts.Attempt(factory, "10.0.0.1", "203.0.113.20"));
    }

    [Fact]
    public async Task HeaderFromAnUntrustedSender_IsIgnored()
    {
        // 10.0.0.9 is not the trusted proxy: changing X-Forwarded-For does not get a fresh limit.
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, await LoginAttempts.Attempts(factory, 3, "10.0.0.9", "198.51.100.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAttempts.Attempt(factory, "10.0.0.9", "198.51.100.2"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAttempts.Attempt(factory, "10.0.0.9", null));
    }
}

/// <summary>CR-012: with no trusted proxy configured (the default), X-Forwarded-For is ignored, so it can't be spoofed.</summary>
public class NoTrustedProxyTests(LimitedApiFactory factory) : IClassFixture<LimitedApiFactory>
{
    [Fact]
    public async Task SpoofedForwardedFor_DoesNotBypassTheLimit()
    {
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, await LoginAttempts.Attempts(factory, 3, "10.0.0.1", "203.0.113.30"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAttempts.Attempt(factory, "10.0.0.1", "203.0.113.31"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAttempts.Attempt(factory, "10.0.0.1", "203.0.113.32, 10.0.0.1"));
        // A different real peer still has its own limit.
        Assert.NotEqual(HttpStatusCode.TooManyRequests, await LoginAttempts.Attempt(factory, "10.0.0.2", null));
    }

    [Fact]
    public void Config_EmptyListsTrustNobody_InvalidEntriesFailAtStartup()
    {
        var empty = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
        Assert.Null(ElderCare.Api.Services.ForwardedHeadersSetup.FromConfig(empty));
        var bad = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ForwardedHeaders:KnownNetworks:0"] = "10.0.0.0/99" }).Build();
        Assert.Throws<InvalidOperationException>(() => ElderCare.Api.Services.ForwardedHeadersSetup.FromConfig(bad));
        var everyone = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ForwardedHeaders:KnownNetworks:0"] = "0.0.0.0/0" }).Build();
        Assert.Throws<InvalidOperationException>(() => ElderCare.Api.Services.ForwardedHeadersSetup.FromConfig(everyone));
        var trustAll = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["FORWARDEDHEADERS_ENABLED"] = "true" }).Build();
        Assert.Throws<InvalidOperationException>(() => ElderCare.Api.Services.ForwardedHeadersSetup.FromConfig(trustAll));
        var ok = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ForwardedHeaders:KnownNetworks:0"] = "169.254.0.0/16" }).Build();
        var options = ElderCare.Api.Services.ForwardedHeadersSetup.FromConfig(ok)!;
        Assert.Equal((1, 0, 1), (options.KnownNetworks.Count, options.KnownProxies.Count, options.ForwardLimit!.Value));
    }
}

/// <summary>CR-012 review: proxy settings must be full addresses; public ranges are allowed but warned about.</summary>
public class ForwardedHeadersConfigTests
{
    private static IConfiguration Config(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(v => v.Key, v => (string?)v.Value)).Build();

    [Theory]
    [InlineData("10.0.0")]       // shortened: IPAddress.TryParse would read this as 10.0.0.0
    [InlineData("10")]
    [InlineData("10.0.0.256")]
    [InlineData("10.0.0.1.5")]
    [InlineData("proxy.local")]
    public void ShortenedOrInvalidProxyAddress_FailsAtStartup(string proxy)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ForwardedHeadersSetup.FromConfig(Config(("ForwardedHeaders:KnownProxies:0", proxy))));
        Assert.Contains("full address", ex.Message);
    }

    /// <summary>CR-017: leading zeros are refused with a clear message (some tools read them as octal).</summary>
    [Theory]
    [InlineData("ForwardedHeaders:KnownProxies:0", "010.0.0.1")]
    [InlineData("ForwardedHeaders:KnownProxies:0", "10.0.0.01")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "010.0.0.0/8")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "192.168.001.0/24")]
    public void LeadingZeros_FailAtStartup(string key, string value)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ForwardedHeadersSetup.FromConfig(Config((key, value))));
        Assert.Contains("leading zero", ex.Message);
    }

    [Theory]
    [InlineData("10.0.0.0")]
    public void ZeroParts_AreFine(string proxy) =>
        Assert.Single(ForwardedHeadersSetup.FromConfig(Config(("ForwardedHeaders:KnownProxies:0", proxy)))!.KnownProxies);

    [Theory]
    [InlineData("10.0.0.4")]
    [InlineData("fd00::4")]
    [InlineData("::1")]
    public void FullProxyAddress_IsAccepted(string proxy) =>
        Assert.Single(ForwardedHeadersSetup.FromConfig(Config(("ForwardedHeaders:KnownProxies:0", proxy)))!.KnownProxies);

    [Theory]
    [InlineData("10.0/16")]
    [InlineData("10.0.0.0")]
    [InlineData("10.0.0.0/33")]
    public void InvalidNetwork_FailsAtStartup(string network) =>
        Assert.Throws<InvalidOperationException>(() => ForwardedHeadersSetup.FromConfig(Config(("ForwardedHeaders:KnownNetworks:0", network))));

    [Theory]
    [InlineData("10.0.0.0/8", false)]
    [InlineData("10.1.2.0/24", false)]
    [InlineData("172.16.0.0/12", false)]
    [InlineData("172.31.5.0/24", false)]
    [InlineData("192.168.1.0/24", false)]
    [InlineData("127.0.0.0/8", false)]
    [InlineData("fd12:3456::/48", false)]
    [InlineData("172.32.0.0/16", true)]   // just outside 172.16/12
    [InlineData("8.0.0.0/7", true)]       // contains 10/8 but is much larger
    [InlineData("203.0.113.0/24", true)]
    [InlineData("2001:db8::/32", true)]
    public void PublicNetwork_IsAllowedButWarned(string network, bool warned)
    {
        var warnings = new List<string>();
        var options = ForwardedHeadersSetup.FromConfig(Config(("ForwardedHeaders:KnownNetworks:0", network)), warnings);
        Assert.Single(options!.KnownNetworks);
        Assert.Equal(warned, warnings.Count == 1);
        if (warned) Assert.Contains("not a private network range", warnings[0]);
    }
}

/// <summary>Collects log messages of one category.</summary>
public sealed class CapturingLoggerProvider(string category) : ILoggerProvider
{
    public ConcurrentQueue<string> Messages { get; } = new();
    public ILogger CreateLogger(string name) => name == category ? new Logger(Messages) : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
    public void Dispose() { }

    private sealed class Logger(ConcurrentQueue<string> messages) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            messages.Enqueue(formatter(state, exception));
    }
}

public class PeerDiagnosticsApiFactory : LimitedApiFactory
{
    public CapturingLoggerProvider Logs { get; } = new("ConnectionPeerDiagnostics");
    protected virtual bool DiagnosticsOn => false;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        if (DiagnosticsOn) builder.UseSetting("Diagnostics:LogConnectionPeer", "true");
        builder.ConfigureServices(s => s.AddSingleton<ILoggerProvider>(Logs));
    }
}

public class PeerDiagnosticsOnApiFactory : PeerDiagnosticsApiFactory
{
    protected override bool DiagnosticsOn => true;
}

/// <summary>CR-012 review: the connection-peer diagnostic log is off unless explicitly turned on.</summary>
public class PeerDiagnosticsOffTests(PeerDiagnosticsApiFactory factory) : IClassFixture<PeerDiagnosticsApiFactory>
{
    [Fact]
    public async Task OffByDefault_NothingIsLogged()
    {
        await LoginAttempts.Attempt(factory, "10.0.0.7", "203.0.113.50");
        Assert.Empty(factory.Logs.Messages);
    }
}

public class PeerDiagnosticsOnTests(PeerDiagnosticsOnApiFactory factory) : IClassFixture<PeerDiagnosticsOnApiFactory>
{
    [Fact]
    public async Task WhenOn_LogsOnlyThePeerAddress_NotTheForwardedValue()
    {
        await LoginAttempts.Attempt(factory, "10.0.0.7", "203.0.113.50");
        var all = string.Join("\n", factory.Logs.Messages);
        Assert.Contains("Connection peer 10.0.0.7; X-Forwarded-For present: True", all);
        Assert.DoesNotContain("203.0.113.50", all);
        Assert.DoesNotContain("nobody@x.com", all);
    }
}
