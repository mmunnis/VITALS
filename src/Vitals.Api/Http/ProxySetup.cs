using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Vitals.Api.Http;

/// <summary>
/// Proxy: the load balancers or reverse proxies in front of VITALS (the multi-server spec, 3.6), whose
/// <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c> are believed: by address (<see cref="KnownProxies"/>) or by
/// network in CIDR form (<see cref="KnownNetworks"/>), or every internal address (<see cref="TrustPrivateNetworks"/>),
/// for installers who don't know or control their load balancers' addresses. <see cref="ForwardLimit"/> is how many
/// proxies in a row may have added to the headers (1 unless set).
/// </summary>
public sealed class ProxySettings
{
    public const string Section = "Proxy";

    public string[] KnownProxies { get; set; } = [];

    public string[] KnownNetworks { get; set; } = [];

    /// <summary>
    /// Believe the headers from any private or loopback address: 10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16,
    /// 127.0.0.0/8, fc00::/7 and ::1. In-house load balancers sit on those. Someone already on the internal network who
    /// can reach a server directly could then claim another address or HTTPS; neither grants access.
    /// </summary>
    public bool TrustPrivateNetworks { get; set; }

    public int ForwardLimit { get; set; } = 1;
}

/// <summary>
/// Forwarded headers, from the configured proxies only. With a proxy listed, a request it forwarded keeps the scheme
/// and client address the proxy saw, so HTTPS is recognised (no redirect loop, HSTS, Secure cookies) and the rate limit
/// counts each client, not the proxy. With none listed (and by default) the headers are ignored, as before: ASP.NET
/// Core's own default trust of the loopback address is cleared. A setting that isn't an address or a network stops
/// startup, saying which.
/// </summary>
public static class ProxySetup
{
    public static IServiceCollection AddVitalsProxies(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = Read(configuration);
        var problems = new List<string>();
        var proxies = new List<IPAddress>();
        foreach (var proxy in settings.KnownProxies)
        {
            if (IPAddress.TryParse(proxy.Trim(), out var address))
            {
                proxies.Add(address);
            }
            else
            {
                problems.Add($"{ProxySettings.Section}:KnownProxies has \"{proxy}\", which isn't an IP address.");
            }
        }

        var networks = new List<System.Net.IPNetwork>();
        if (settings.TrustPrivateNetworks)
        {
            networks.AddRange(PrivateNetworks);
        }

        foreach (var network in settings.KnownNetworks)
        {
            if (System.Net.IPNetwork.TryParse(network.Trim(), out var parsed))
            {
                networks.Add(parsed);
            }
            else
            {
                problems.Add($"{ProxySettings.Section}:KnownNetworks has \"{network}\", which isn't a network such as 10.0.0.0/24.");
            }
        }

        if (settings.ForwardLimit is < 1 or > 10)
        {
            problems.Add($"{ProxySettings.Section}:ForwardLimit must be from 1 to 10, not {settings.ForwardLimit.ToString(CultureInfo.InvariantCulture)}.");
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", problems));
        }

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = settings.ForwardLimit;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var proxy in proxies)
            {
                options.KnownProxies.Add(proxy);

                // A proxy's IPv4 address may reach a dual-stack server as an IPv4-mapped IPv6 address.
                if (proxy.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    options.KnownProxies.Add(proxy.MapToIPv6());
                }
            }

            foreach (var network in networks)
            {
                options.KnownIPNetworks.Add(network);
            }
        });
        return services;
    }

    /// <summary>The networks <see cref="ProxySettings.TrustPrivateNetworks"/> trusts.</summary>
    public static IReadOnlyList<System.Net.IPNetwork> PrivateNetworks { get; } =
    [
        System.Net.IPNetwork.Parse("10.0.0.0/8"),
        System.Net.IPNetwork.Parse("172.16.0.0/12"),
        System.Net.IPNetwork.Parse("192.168.0.0/16"),
        System.Net.IPNetwork.Parse("127.0.0.0/8"),
        System.Net.IPNetwork.Parse("fc00::/7"),
        System.Net.IPNetwork.Parse("::1/128"),
    ];

    /// <summary>Whether any proxy is trusted: listed, or private networks.</summary>
    public static bool IsConfigured(IConfiguration configuration) => Read(configuration) is { } settings
        && (settings.KnownProxies.Length > 0 || settings.KnownNetworks.Length > 0 || settings.TrustPrivateNetworks);

    /// <summary>First in the pipeline, so everything after it sees what the proxy saw. Nothing when no proxy is listed.</summary>
    public static IApplicationBuilder UseVitalsForwardedHeaders(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return IsConfigured(app.Configuration) ? app.UseForwardedHeaders() : app;
    }

    private static ProxySettings Read(IConfiguration configuration) =>
        configuration.GetSection(ProxySettings.Section).Get<ProxySettings>() ?? new ProxySettings();
}
