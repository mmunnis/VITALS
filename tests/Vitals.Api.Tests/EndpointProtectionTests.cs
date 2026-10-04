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
    private static readonly string[] AnonymousEndpoints = ["GET api/v1/health", "GET api/v1/auth/antiforgery", "POST api/v1/auth/login"];

    private static readonly string[] AcceptedPolicies = [Policies.CanRead, Policies.CanEdit, Policies.CanAdminister];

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

    private List<(string Name, RouteEndpoint Endpoint)> ApiEndpoints() => factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
        .OfType<RouteEndpoint>()
        .Where(e => (e.RoutePattern.RawText ?? string.Empty).TrimStart('/').StartsWith("api/v1", StringComparison.OrdinalIgnoreCase))
        .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["(any)"])
            .Select(method => (Name: $"{method} {e.RoutePattern.RawText!.Trim('/')}", Endpoint: e)))
        .ToList();
}
