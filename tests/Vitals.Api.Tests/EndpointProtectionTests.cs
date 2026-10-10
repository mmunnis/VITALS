using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class EndpointProtectionTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static readonly string[] AnonymousEndpoints =
    [
        "GET api/v1/health", "GET api/v1/health/ready", "GET api/v1/auth/antiforgery", "POST api/v1/auth/login", "GET api/v1/organization",
        "GET api/v1/auth/sign-in-options", "GET api/v1/auth/microsoft",
    ];

    private static readonly string[] AcceptedPolicies = [Policies.CanRead, Policies.CanEdit, Policies.CanAdminister];

    /// <summary>
    /// The strongest policy each protected endpoint needs (spec 5 and 6): CanRead when the group's policy is all it needs,
    /// CanEdit for record changes, CanAdminister for templates, lookups, settings and users.
    /// </summary>
    public static readonly TheoryData<string, string> ExpectedPolicies = new()
    {
        { "POST api/v1/auth/logout", Policies.CanRead },
        { "GET api/v1/me", Policies.CanRead },
        { "GET api/v1/me/preferences", Policies.CanRead },
        { "PUT api/v1/me/preferences", Policies.CanRead },
        { "POST api/v1/me/password", Policies.CanRead },
        { "GET api/v1/administrators", Policies.CanRead },
        { "GET api/v1/field-types", Policies.CanRead },
        { "GET api/v1/users", Policies.CanAdminister },
        { "GET api/v1/users/{id:guid}", Policies.CanAdminister },
        { "GET api/v1/users/by-name/{userName}", Policies.CanAdminister },
        { "GET api/v1/users/{id:guid}/activity", Policies.CanAdminister },
        { "GET api/v1/users/{id:guid}/suggested-email", Policies.CanAdminister },
        { "POST api/v1/users", Policies.CanAdminister },
        { "PUT api/v1/users/{id:guid}", Policies.CanAdminister },
        { "POST api/v1/users/{id:guid}/reset-password", Policies.CanAdminister },
        { "DELETE api/v1/users/{id:guid}/microsoft-link", Policies.CanAdminister },
        { "GET api/v1/systems", Policies.CanRead },
        { "GET api/v1/systems/{id:guid}", Policies.CanRead },
        { "POST api/v1/systems", Policies.CanEdit },
        { "PUT api/v1/systems/{id:guid}", Policies.CanEdit },
        { "DELETE api/v1/systems/{id:guid}", Policies.CanEdit },
        { "POST api/v1/records/{id:guid}/restore", Policies.CanEdit },
        { "GET api/v1/records/lookup", Policies.CanRead },
        { "GET api/v1/systems/{systemId:guid}/components", Policies.CanRead },
        { "POST api/v1/systems/{systemId:guid}/components", Policies.CanEdit },
        { "GET api/v1/components/{id:guid}", Policies.CanRead },
        { "PUT api/v1/components/{id:guid}", Policies.CanEdit },
        { "DELETE api/v1/components/{id:guid}", Policies.CanEdit },
        { "POST api/v1/components/{id:guid}/move", Policies.CanEdit },
        { "GET api/v1/templates", Policies.CanRead },
        { "GET api/v1/templates/{id:guid}", Policies.CanRead },
        { "GET api/v1/templates/{id:guid}/versions/{version:int}", Policies.CanRead },
        { "POST api/v1/templates", Policies.CanAdminister },
        { "PUT api/v1/templates/{id:guid}", Policies.CanAdminister },
        { "DELETE api/v1/templates/{id:guid}", Policies.CanAdminister },
        { "GET api/v1/templates/register", Policies.CanAdminister },
        { "GET api/v1/templates/{id:guid}/records", Policies.CanAdminister },
        { "PUT api/v1/templates/{id:guid}/details", Policies.CanAdminister },
        { "POST api/v1/templates/{id:guid}/restore", Policies.CanAdminister },
        { "POST api/v1/templates/drafts", Policies.CanAdminister },
        { "GET api/v1/templates/{id:guid}/draft", Policies.CanAdminister },
        { "PUT api/v1/templates/{id:guid}/draft", Policies.CanAdminister },
        { "DELETE api/v1/templates/{id:guid}/draft", Policies.CanAdminister },
        { "GET api/v1/templates/{id:guid}/draft/review", Policies.CanAdminister },
        { "POST api/v1/templates/{id:guid}/draft/publish", Policies.CanAdminister },
        { "POST api/v1/templates/{id:guid}/draft/bring-in", Policies.CanAdminister },
        { "POST api/v1/records/{id:guid}/upgrade-template", Policies.CanEdit },
        { "GET api/v1/records/{recordId:guid}/knowledge-entries", Policies.CanRead },
        { "POST api/v1/records/{recordId:guid}/knowledge-entries", Policies.CanEdit },
        { "GET api/v1/knowledge-entries", Policies.CanRead },
        { "GET api/v1/knowledge-entries/{id:guid}", Policies.CanRead },
        { "PUT api/v1/knowledge-entries/{id:guid}", Policies.CanEdit },
        { "DELETE api/v1/knowledge-entries/{id:guid}", Policies.CanEdit },
        { "GET api/v1/records/{recordId:guid}/reviews", Policies.CanRead },
        { "POST api/v1/records/{recordId:guid}/reviews", Policies.CanEdit },
        { "GET api/v1/records/{recordId:guid}/links", Policies.CanRead },
        { "POST api/v1/records/{recordId:guid}/links", Policies.CanEdit },
        { "DELETE api/v1/links/{id:guid}", Policies.CanEdit },
        { "GET api/v1/lookups/{category}", Policies.CanRead },
        { "PUT api/v1/lookups/{category}", Policies.CanAdminister },
        { "GET api/v1/lookups/{category}/usage", Policies.CanAdminister },
        { "GET api/v1/admin/overview", Policies.CanAdminister },
        { "GET api/v1/settings", Policies.CanRead },
        { "PUT api/v1/settings", Policies.CanAdminister },
        { "PUT api/v1/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}", Policies.CanEdit },
        { "DELETE api/v1/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}", Policies.CanEdit },
        { "POST api/v1/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}/reveal", Policies.CanEdit },
        { "GET api/v1/records/{recordId:guid}/audit", Policies.CanRead },
        { "GET api/v1/records/{recordId:guid}/history", Policies.CanRead },
        { "GET api/v1/audit", Policies.CanAdminister },
        { "GET api/v1/audit/saves", Policies.CanAdminister },
        { "GET api/v1/audit/export.csv", Policies.CanAdminister },
        { "GET api/v1/audit/retention", Policies.CanAdminister },
        { "GET api/v1/records/{recordId:guid}/attachments", Policies.CanRead },
        { "POST api/v1/records/{recordId:guid}/attachments", Policies.CanEdit },
        { "GET api/v1/attachments/{id:guid}", Policies.CanRead },
        { "GET api/v1/attachments/limits", Policies.CanRead },
        { "DELETE api/v1/attachments/{id:guid}", Policies.CanEdit },
        { "POST api/v1/records/{id:guid}/export", Policies.CanRead },
        { "POST api/v1/records/{id:guid}/export/on-call", Policies.CanRead },
        { "GET api/v1/exports/schema/v1", Policies.CanRead },
        { "GET api/v1/settings/export-theme", Policies.CanRead },
        { "PUT api/v1/settings/export-theme", Policies.CanAdminister },
        { "PUT api/v1/settings/export-theme/logo", Policies.CanAdminister },
        { "GET api/v1/settings/export-theme/logo", Policies.CanRead },
        { "POST api/v1/exports/bulk", Policies.CanRead },
        { "GET api/v1/exports/bulk/latest", Policies.CanRead },
        { "GET api/v1/exports/bulk/{id:guid}", Policies.CanRead },
        { "GET api/v1/exports/bulk/{id:guid}/file", Policies.CanRead },
        { "GET api/v1/search", Policies.CanRead },
        { "GET api/v1/search/quick", Policies.CanRead },
        { "POST api/v1/search/rebuild", Policies.CanAdminister },
        { "GET api/v1/dashboard", Policies.CanRead },
        { "GET api/v1/settings/reminders", Policies.CanAdminister },
        { "PUT api/v1/settings/reminders", Policies.CanAdminister },
        { "POST api/v1/settings/reminders/test", Policies.CanAdminister },
        { "GET api/v1/settings/sign-in", Policies.CanAdminister },
        { "PUT api/v1/settings/sign-in", Policies.CanAdminister },
        { "POST api/v1/settings/sign-in/test", Policies.CanAdminister },
        { "GET api/v1/records/{id:guid}/reminders", Policies.CanRead },
        { "POST api/v1/reminders/acknowledge", Policies.CanEdit },
        { "GET api/v1/reminders", Policies.CanAdminister },
        { "GET api/v1/reminders/preview", Policies.CanAdminister },
    };

    [Fact]
    public void Every_api_endpoint_comes_from_the_group_and_is_protected_or_on_the_anonymous_list()
    {
        var endpoints = ApiEndpoints();
        Assert.True(endpoints.Count > 10, "The test found too few endpoints to trust.");

        var problems = new List<string>();
        foreach (var (name, endpoint) in endpoints)
        {
            if (endpoint.Metadata.GetMetadata<VitalsApiEndpoint>() is null)
            {
                problems.Add($"{name} is not mapped through the /api/v1 group.");
            }

            var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            if (AnonymousEndpoints.Contains(name, StringComparer.Ordinal))
            {
                if (!anonymous)
                {
                    problems.Add($"{name} should allow anonymous access.");
                }

                continue;
            }

            if (anonymous)
            {
                problems.Add($"{name} allows anonymous access but is not on the list.");
            }

            if (!endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => data.Policy is { } policy && AcceptedPolicies.Contains(policy, StringComparer.Ordinal)))
            {
                problems.Add($"{name} does not require CanRead, CanEdit or CanAdminister.");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Every_anonymous_endpoint_on_the_list_exists()
    {
        var names = ApiEndpoints().Select(e => e.Name).ToHashSet(StringComparer.Ordinal);

        Assert.All(AnonymousEndpoints, name => Assert.Contains(name, names));
    }

    [Theory]
    [MemberData(nameof(ExpectedPolicies))]
    public void Each_endpoint_needs_its_documented_policy(string name, string policy)
    {
        var endpoint = Assert.Single(ApiEndpoints(), e => e.Name == name).Endpoint;
        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy).OfType<string>().ToHashSet(StringComparer.Ordinal);

        Assert.Equal(policy, new[] { Policies.CanAdminister, Policies.CanEdit, Policies.CanRead }.FirstOrDefault(policies.Contains));
    }

    [Fact]
    public void Every_protected_endpoint_is_in_the_policy_table()
    {
        var listed = ExpectedPolicies.Select(row => (string)row[0]).ToHashSet(StringComparer.Ordinal);

        var missing = ApiEndpoints().Select(e => e.Name).Where(name => !AnonymousEndpoints.Contains(name) && !listed.Contains(name)).ToList();

        Assert.True(missing.Count == 0, "Add these endpoints to ExpectedPolicies: " + string.Join(", ", missing));
    }

    private List<(string Name, RouteEndpoint Endpoint)> ApiEndpoints() => factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
        .OfType<RouteEndpoint>()
        .Where(e => (e.RoutePattern.RawText ?? string.Empty).TrimStart('/').StartsWith("api/v1", StringComparison.OrdinalIgnoreCase))
        .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["(any)"])
            .Select(method => (Name: $"{method} {e.RoutePattern.RawText!.Trim('/')}", Endpoint: e)))
        .ToList();
}
