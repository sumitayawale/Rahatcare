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
    /// <param name="warnings">Receives warnings to log at startup (e.g. a trusted range that is not private).</param>
    public static ForwardedHeadersOptions? FromConfig(IConfiguration config, ICollection<string>? warnings = null)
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
        {
            RejectLeadingZeros("KnownProxies", p.Trim());
            options.KnownProxies.Add(ParseFullAddress(p.Trim())
                ?? throw new InvalidOperationException(
                    $"ForwardedHeaders:KnownProxies has an invalid IP address: '{p}'. Use a full address, e.g. 10.0.0.4 (four parts) or an IPv6 address."));
        }
        foreach (var n in networks.Where(n => !string.IsNullOrWhiteSpace(n)))
        {
            var parts = n.Trim().Split('/');
            RejectLeadingZeros("KnownNetworks", parts[0]);
            if (parts.Length != 2 || ParseFullAddress(parts[0]) is null || !System.Net.IPNetwork.TryParse(n.Trim(), out var net))
                throw new InvalidOperationException(
                    $"ForwardedHeaders:KnownNetworks has an invalid CIDR range: '{n}'. Use a full address and prefix, e.g. 10.0.0.0/24.");
            if (net.PrefixLength == 0) // 0.0.0.0/0 or ::/0 would trust everyone, letting any visitor choose their own IP
                throw new InvalidOperationException($"ForwardedHeaders:KnownNetworks must not trust every address: '{n}'.");
            if (!IsPrivate(net))
                warnings?.Add($"ForwardedHeaders:KnownNetworks entry '{n}' is not a private network range. Proxies are normally on a " +
                              "private network; trusting a public range lets anyone in it set the client IP. Check this setting.");
            options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(net.BaseAddress, net.PrefixLength));
        }
        return options.KnownProxies.Count == 0 && options.KnownNetworks.Count == 0 ? null : options;
    }

    /// <summary>
    /// A complete IP address only: IPv4 must be four dotted numbers (IPAddress.TryParse would also accept "10.0.0" or "10"
    /// and silently turn them into other addresses); IPv6 as accepted by IPAddress.
    /// </summary>
    public static IPAddress? ParseFullAddress(string value)
    {
        if (!IPAddress.TryParse(value, out var ip)) return null;
        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6) return value.Contains(':') ? ip : null;
        var parts = value.Split('.');
        return parts.Length == 4 && parts.All(x => x.Length is > 0 and <= 3 && x.All(char.IsAsciiDigit)) ? ip : null;
    }

    /// <summary>
    /// CR-017: "010.0.0.1" is ambiguous (some tools read a leading zero as octal, i.e. 8.0.0.1), so it is refused with a
    /// clear message rather than guessed.
    /// </summary>
    private static void RejectLeadingZeros(string setting, string value)
    {
        var address = value.Split('/')[0];
        if (!address.Contains(':') && address.Split('.').Any(part => part.Length > 1 && part[0] == '0'))
            throw new InvalidOperationException(
                $"ForwardedHeaders:{setting} entry '{value}' has a number with a leading zero. Write it without leading zeros, e.g. 10.0.0.1 (not 010.0.0.1).");
    }

    private static readonly System.Net.IPNetwork[] PrivateRanges =
    [
        System.Net.IPNetwork.Parse("10.0.0.0/8"), System.Net.IPNetwork.Parse("172.16.0.0/12"), System.Net.IPNetwork.Parse("192.168.0.0/16"),
        System.Net.IPNetwork.Parse("127.0.0.0/8"), System.Net.IPNetwork.Parse("fc00::/7"), System.Net.IPNetwork.Parse("::1/128"),
    ];

    /// <summary>True when the whole range lies inside RFC 1918, IPv6 unique-local (fc00::/7) or loopback.</summary>
    public static bool IsPrivate(System.Net.IPNetwork net) =>
        PrivateRanges.Any(r => r.BaseAddress.AddressFamily == net.BaseAddress.AddressFamily
                               && net.PrefixLength >= r.PrefixLength && r.Contains(net.BaseAddress));
}
