using Vitals.Api.Admin;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;

namespace Vitals.Api.Endpoints;

/// <summary>The Administration overview (the admin screens spec, 3.1), for Administrators.</summary>
public static class AdminEndpoints
{
    public static RouteGroupBuilder MapAdminEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/admin/overview", async (AdminOverview overview, CancellationToken cancellationToken) =>
                TypedResults.Ok(await overview.GetAsync(cancellationToken)))
            .WithTags("Administration")
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<AdminOverviewResponse>()
            .WithName("GetAdminOverview")
            .WithSummary("What each admin page holds now (accounts, lookups, templates, settings, the export theme, reminders) and who changed it last, in a few words.");

        return api;
    }
}
