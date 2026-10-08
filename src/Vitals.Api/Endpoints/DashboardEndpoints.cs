using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Dashboard;

namespace Vitals.Api.Endpoints;

/// <summary>The dashboard (sub-project 5 spec 3 "5a"): <c>GET dashboard</c>, for everyone who can read.</summary>
public static class DashboardEndpoints
{
    public const string GetDashboardName = "GetDashboard";

    public static RouteGroupBuilder MapDashboardEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/dashboard", async (
                    DashboardService dashboard,
                    CancellationToken cancellationToken,
                    bool mine = false,
                    int? reviewThresholdDays = null,
                    int expiringPage = 1,
                    int expiringPageSize = DashboardQuery.DefaultPageSize,
                    int reviewPage = 1,
                    int reviewPageSize = DashboardQuery.DefaultPageSize,
                    int incompletePage = 1,
                    int incompletePageSize = DashboardQuery.DefaultPageSize,
                    int recentPage = 1,
                    int recentPageSize = DashboardQuery.DefaultPageSize) =>
                ApiResults.Ok(
                    await dashboard.GetAsync(
                        new DashboardQuery
                        {
                            Mine = mine,
                            ReviewThresholdDays = reviewThresholdDays,
                            Expiring = new(expiringPage, expiringPageSize),
                            Review = new(reviewPage, reviewPageSize),
                            Incomplete = new(incompletePage, incompletePageSize),
                            Recent = new(recentPage, recentPageSize),
                        },
                        cancellationToken),
                    DashboardResponse.From))
            .WithTags("Dashboard")
            .Produces<DashboardResponse>()
            .ProducesValidationProblem()
            .WithName(GetDashboardName)
            .WithSummary("The dashboard's four panels, each paged on its own (page from 1, pageSize from 1 to 100, 5 unless set), archived records left out, days counted from today's UTC date. "
                + "Expiring soon: certificates, secrets and watched dates that expire within 90 days or have expired, soonest first. "
                + "Needs review: records past their review date, most overdue first, then, with reviewThresholdDays (1 to 3,650; 0 or none is off), records not reviewed in that many days or more, oldest first. "
                + "Incomplete: records with required fields left empty, systems without an owner email and systems with no knowledge entries, most gaps first. "
                + "Recently updated: the records you changed, latest first, with what changed. "
                + "mine=true narrows the first three to records whose owner or internal support contact has your account's email (a component counts its system's people too); an account without an email gets everything, and email is null.");

        return api;
    }
}
