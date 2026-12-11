using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-012: trust X-Forwarded-For / X-Forwarded-Proto only from proxies listed in configuration:
///   ForwardedHeaders:KnownProxies  — IP addresses (e.g. "10.0.0.4")
///   ForwardedHeaders:KnownNetworks — CIDR ranges (e.g. "10.0.0.0/24")
///   ForwardedHeaders:ForwardLimit  — how many proxy hops to read from the right (default 1)
/// With both lists empty (the default) the headers are ignored entirely. Note: ASP.NET Core's middleware would
/// trust *any* sender if both of its lists were empty, so in that case it is not added to the pipeline at all.
/// </summary>
public static class ForwardedHeadersSetup
{
    /// <summary>The options to use, or null when no proxy is trusted (headers ignored).</summary>
    public static ForwardedHeadersOptions? FromConfig(IConfiguration config)
    {
        // ASPNETCORE_FORWARDEDHEADERS_ENABLED=true makes ASP.NET Core trust forwarded headers from anyone: refuse it.
        if (config.GetValue("FORWARDEDHEADERS_ENABLED", false))
            throw new InvalidOperationException(
                "ASPNETCORE_FORWARDEDHEADERS_ENABLED trusts every sender; use ForwardedHeaders:KnownProxies / KnownNetworks instead.");
        var section = config.GetSection("ForwardedHeaders");
        var proxies = section.GetSection("KnownProxies").Get<string[]>() ?? [];
        var networks = section.GetSection("KnownNetworks").Get<string[]>() ?? [];
        var limit = section.GetValue("ForwardLimit", 1);
        if (limit < 1) throw new InvalidOperationException("ForwardedHeaders:ForwardLimit must be 1 or more.");

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = limit,
        };
        // Remove the framework defaults (loopback): only what is configured is trusted.
        options.KnownProxies.Clear();
        options.KnownNetworks.Clear();
        foreach (var p in proxies.Where(p => !string.IsNullOrWhiteSpace(p)))
            options.KnownProxies.Add(IPAddress.TryParse(p.Trim(), out var ip)
                ? ip : throw new InvalidOperationException($"ForwardedHeaders:KnownProxies has an invalid IP address: '{p}'."));
        foreach (var n in networks.Where(n => !string.IsNullOrWhiteSpace(n)))
        {
            if (!System.Net.IPNetwork.TryParse(n.Trim(), out var net))
                throw new InvalidOperationException($"ForwardedHeaders:KnownNetworks has an invalid CIDR range: '{n}'.");
            if (net.PrefixLength == 0) // 0.0.0.0/0 or ::/0 would trust everyone, letting any visitor choose their own IP
                throw new InvalidOperationException($"ForwardedHeaders:KnownNetworks must not trust every address: '{n}'.");
            options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(net.BaseAddress, net.PrefixLength));
        }
        return options.KnownProxies.Count == 0 && options.KnownNetworks.Count == 0 ? null : options;
    }
}
