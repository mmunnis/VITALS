namespace Vitals.Api.Hosting;

/// <summary>
/// Whether this server is ready for a load balancer to send it people (the multi-server spec, 3.6): its startup work is
/// done (migrations and seeding, under the startup lock) and its search index has been built or brought up to date at
/// least once; and it isn't stopping, so a load balancer drains it first. <c>GET api/v1/health/ready</c> answers from it.
/// </summary>
public sealed class ServerReadiness(IHostApplicationLifetime lifetime)
{
    private volatile bool _startupDone;
    private volatile bool _searchReady;

    public bool IsReady => _startupDone && _searchReady && !lifetime.ApplicationStopping.IsCancellationRequested;

    /// <summary>Migrations and seeding are done.</summary>
    public void StartupDone() => _startupDone = true;

    /// <summary>This server's search index has been built, or brought up to date, once.</summary>
    public void SearchReady() => _searchReady = true;
}
