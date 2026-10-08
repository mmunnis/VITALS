using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Api.Search;
using Vitals.Api.Tests.Support;
using Vitals.Search.Index;

namespace Vitals.Api.Tests;

/// <summary>
/// GET api/v1/health/ready (the multi-server spec, 3.6): a load balancer's probe. 503 until the server's startup work
/// is done and its search index has been built or brought up to date, then 200, and 503 again while it stops; anyone
/// may ask. GET api/v1/health stays a plain "it is running".
/// </summary>
public class ReadinessTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_server_is_ready_once_its_search_index_is_built_and_not_before()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        try
        {
            // Another process holds the index, so this server can't build it yet.
            var holder = new SearchIndex(folder);
            Assert.Equal(IndexOpening.Opened, holder.Open());
            await using var host = factory.With(("Search:IndexPath", folder));
            var anonymous = host.CreateClient(new() { BaseAddress = ApiSession.BaseAddress });
            var indexer = host.Services.GetRequiredService<SearchIndexer>();
            Assert.False(await indexer.RunOnceAsync());

            var starting = await anonymous.GetAsync("/api/v1/health/ready");
            var alive = await anonymous.GetAsync("/api/v1/health");

            Assert.Equal(HttpStatusCode.ServiceUnavailable, starting.StatusCode);
            Assert.Equal("starting", (await starting.Content.ReadFromJsonAsync<HealthResponse>())!.Status);
            Assert.True(starting.Headers.CacheControl!.NoStore);
            Assert.Equal(HttpStatusCode.OK, alive.StatusCode);

            holder.Dispose();
            Assert.True(await indexer.RunOnceAsync());

            var ready = await anonymous.GetAsync("/api/v1/health/ready");
            Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
            Assert.Equal("ready", (await ready.Content.ReadFromJsonAsync<HealthResponse>())!.Status);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_server_that_is_stopping_is_no_longer_ready()
    {
        var lifetime = new Lifetime();
        var readiness = new ServerReadiness(lifetime);
        Assert.False(readiness.IsReady);
        readiness.StartupDone();
        Assert.False(readiness.IsReady);
        readiness.SearchReady();
        Assert.True(readiness.IsReady);

        lifetime.Stop();

        Assert.False(readiness.IsReady);
    }

    private sealed class Lifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _stopping = new();

        public CancellationToken ApplicationStarted => CancellationToken.None;

        public CancellationToken ApplicationStopping => _stopping.Token;

        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void Stop() => _stopping.Cancel();

        public void StopApplication() => Stop();
    }
}
