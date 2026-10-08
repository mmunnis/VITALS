using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// Behind a load balancer (the multi-server spec, 3.6): X-Forwarded-Proto and X-Forwarded-For are believed from the
/// configured proxies only, so HTTPS is recognised and each client is rate limited on its own; from anyone else, and
/// with no proxy configured, they are ignored.
/// </summary>
public class ForwardedHeadersTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>Who the request comes from, as the network would say: a test server has no address of its own.</summary>
    private const string From = "X-Test-Remote-Address";

    private WebApplicationFactory<Program> Host(params (string Key, string? Value)[] settings) => factory.With(settings).WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
        builder.UseSetting("https_port", "443");
        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, RemoteAddressFromHeader>());
    });

    private static async Task<HttpResponseMessage> GetAsync(WebApplicationFactory<Program> host, string from, string? proto = null, string path = "/api/v1/field-types")
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("http://vitals.example") });
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(From, from);
        if (proto is not null)
        {
            request.Headers.Add("X-Forwarded-Proto", proto);
        }

        return await client.SendAsync(request);
    }

    [Theory]
    [InlineData("10.0.0.5", "Proxy:KnownProxies:0", "10.0.0.5")]
    [InlineData("::ffff:10.0.0.5", "Proxy:KnownProxies:0", "10.0.0.5")]
    [InlineData("10.1.2.3", "Proxy:KnownNetworks:0", "10.1.0.0/16")]
    [InlineData("::ffff:10.1.2.3", "Proxy:KnownNetworks:0", "10.1.0.0/16")]
    public async Task Https_said_by_a_known_proxy_is_believed(string from, string key, string value)
    {
        var response = await GetAsync(Host((key, value)), from, proto: "https");

        // Not sent to HTTPS: it reached the API (which wants a sign-in), as HTTPS.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Theory]
    [InlineData("10.0.0.9", "Proxy:KnownProxies:0", "10.0.0.5")]
    [InlineData("10.2.0.1", "Proxy:KnownNetworks:0", "10.1.0.0/16")]
    [InlineData("127.0.0.1", "Proxy:KnownProxies:0", "10.0.0.5")]
    [InlineData("127.0.0.1", null, null)]
    public async Task Https_said_by_anyone_else_is_ignored(string from, string? key, string? value)
    {
        var host = key is null ? Host() : Host((key, value));

        var response = await GetAsync(host, from, proto: "https");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("https://vitals.example/api/v1/field-types", response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("10.1.2.3")]
    [InlineData("172.20.0.4")]
    [InlineData("192.168.1.10")]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("fd00::5")]
    [InlineData("::ffff:10.1.2.3")]
    public async Task With_private_networks_trusted_https_said_by_an_internal_address_is_believed(string from)
    {
        var response = await GetAsync(Host(("Proxy:TrustPrivateNetworks", "true")), from, proto: "https");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Theory]
    [InlineData("203.0.113.9")]
    [InlineData("172.32.0.1")]
    [InlineData("2001:db8::1")]
    [InlineData("::ffff:203.0.113.9")]
    public async Task With_private_networks_trusted_https_said_by_a_public_address_is_ignored(string from)
    {
        var response = await GetAsync(Host(("Proxy:TrustPrivateNetworks", "true")), from, proto: "https");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
    }

    [Fact]
    public async Task Each_client_behind_an_internal_load_balancer_is_rate_limited_on_its_own()
    {
        var host = Host(("Proxy:TrustPrivateNetworks", "true"), ("Api:Limits:UnsafeRequestsPerWindow", "2"));
        var http = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://vitals.example") });

        async Task<HttpStatusCode> PostAsync(string client)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
            request.Headers.Add(From, "10.0.0.5");
            request.Headers.Add("X-Forwarded-For", client);
            return (await http.SendAsync(request)).StatusCode;
        }

        var first = new[] { await PostAsync("203.0.113.1"), await PostAsync("203.0.113.1"), await PostAsync("203.0.113.1") };
        var other = await PostAsync("203.0.113.2");

        Assert.Equal(HttpStatusCode.TooManyRequests, first[2]);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, other);
    }

    [Fact]
    public async Task Each_client_behind_a_known_proxy_is_rate_limited_on_its_own_and_behind_another_all_as_one()
    {
        var known = Host(("Proxy:KnownProxies:0", "10.0.0.5"), ("Api:Limits:UnsafeRequestsPerWindow", "2"));
        var unknown = Host(("Proxy:KnownProxies:0", "10.0.0.5"), ("Api:Limits:UnsafeRequestsPerWindow", "2"));

        async Task<HttpStatusCode> PostAsync(WebApplicationFactory<Program> host, string proxy, string client)
        {
            var http = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://vitals.example") });
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
            request.Headers.Add(From, proxy);
            request.Headers.Add("X-Forwarded-For", client);
            return (await http.SendAsync(request)).StatusCode;
        }

        var first = new[] { await PostAsync(known, "10.0.0.5", "203.0.113.1"), await PostAsync(known, "10.0.0.5", "203.0.113.1"), await PostAsync(known, "10.0.0.5", "203.0.113.1") };
        var other = await PostAsync(known, "10.0.0.5", "203.0.113.2");
        var all = new[] { await PostAsync(unknown, "10.0.0.9", "203.0.113.1"), await PostAsync(unknown, "10.0.0.9", "203.0.113.2"), await PostAsync(unknown, "10.0.0.9", "203.0.113.3") };

        Assert.Equal(HttpStatusCode.TooManyRequests, first[2]);
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, first[..2]);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, other);
        Assert.Equal(HttpStatusCode.TooManyRequests, all[2]);
    }

    [Fact]
    public async Task Only_the_address_the_proxy_saw_counts_not_what_a_client_wrote_before_it()
    {
        var host = Host(("Proxy:KnownProxies:0", "10.0.0.5"), ("Api:Limits:UnsafeRequestsPerWindow", "2"));
        var http = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://vitals.example") });

        async Task<HttpStatusCode> PostAsync(string forwardedFor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
            request.Headers.Add(From, "10.0.0.5");
            request.Headers.Add("X-Forwarded-For", forwardedFor);
            return (await http.SendAsync(request)).StatusCode;
        }

        // One client, 203.0.113.7, writing a different address of its own in front each time.
        var answers = new[] { await PostAsync("198.51.100.1, 203.0.113.7"), await PostAsync("198.51.100.2, 203.0.113.7"), await PostAsync("198.51.100.3, 203.0.113.7") };

        Assert.Equal(HttpStatusCode.TooManyRequests, answers[2]);
    }

    [Theory]
    [InlineData("Proxy:KnownProxies:0", "lb-01", "Proxy:KnownProxies has \"lb-01\", which isn't an IP address.")]
    [InlineData("Proxy:KnownNetworks:0", "10.1.0.0", "Proxy:KnownNetworks has \"10.1.0.0\", which isn't a network such as 10.0.0.0/24.")]
    [InlineData("Proxy:ForwardLimit", "0", "Proxy:ForwardLimit must be from 1 to 10, not 0.")]
    public void A_proxy_setting_that_isnt_an_address_stops_startup_saying_which(string key, string value, string message)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Host((key, value)).CreateClient());

        Assert.Equal(message, error.Message);
    }

    /// <summary>Gives each request the remote address its test header names, before anything else sees it.</summary>
    private sealed class RemoteAddressFromHeader : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (context.Request.Headers[From] is [{ } address])
                {
                    context.Connection.RemoteIpAddress = IPAddress.Parse(address);
                }

                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
