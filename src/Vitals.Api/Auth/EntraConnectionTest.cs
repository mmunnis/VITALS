using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vitals.Api.Auth;

/// <summary>What the Sign-in page's test found.</summary>
public enum EntraTestOutcome
{
    /// <summary>The tenant's metadata loaded, and Microsoft knows the client ID.</summary>
    Connected,

    /// <summary>Nothing answered, or the answer wasn't Entra's.</summary>
    Unreachable,

    /// <summary>Entra answered, but has no such tenant.</summary>
    TenantNotFound,

    /// <summary>The tenant is right, but Microsoft doesn't know the client ID in it.</summary>
    ClientNotFound,
}

/// <summary>
/// The test: what was found, where it was asked (the metadata's address), and what Entra or the network said.
/// </summary>
public sealed record EntraTestResult(EntraTestOutcome Outcome, string Address, string? Said);

/// <summary>
/// "Test the connection" (the SSO spec, 3.2): fetches the tenant's OpenID metadata, then asks its token endpoint for an
/// app token with a placeholder secret. Entra answers AADSTS700016 when it doesn't know the client ID, and otherwise
/// refuses the placeholder (AADSTS7000215), which shows the app exists. Nobody is signed in, the real secret isn't sent,
/// and nothing is kept.
/// </summary>
public sealed class EntraConnectionTest(EntraBackchannel backchannel, ILogger<EntraConnectionTest> logger)
{
    /// <summary>The secret sent with the client ID: never a real one, so the answer only says whether the app exists.</summary>
    public const string PlaceholderSecret = "vitals-connection-test";

    public static string MetadataAddress(string instance, string tenantId) => $"{instance}{tenantId}/v2.0/.well-known/openid-configuration";

    public async Task<EntraTestResult> RunAsync(string instance, string tenantId, string clientId, CancellationToken cancellationToken)
    {
        var address = MetadataAddress(instance, tenantId);
        using var client = backchannel.CreateClient();
        string tokenEndpoint;
        try
        {
            using var metadata = await client.GetAsync(address, cancellationToken);
            var body = await metadata.Content.ReadAsStringAsync(cancellationToken);
            if (!metadata.IsSuccessStatusCode)
            {
                var said = Said(body) ?? $"{(int)metadata.StatusCode} {metadata.ReasonPhrase}";
                var outcome = (int)metadata.StatusCode is 400 or 404 ? EntraTestOutcome.TenantNotFound : EntraTestOutcome.Unreachable;
                return new EntraTestResult(outcome, address, said);
            }

            tokenEndpoint = (JsonNode.Parse(body) as JsonObject)?["token_endpoint"]?.GetValue<string>() ?? throw new JsonException("No token_endpoint.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Testing Microsoft sign-in: {Address} didn’t answer: {Problem}", address, ex.Message);
            return new EntraTestResult(EntraTestOutcome.Unreachable, address, ex is TaskCanceledException ? $"GET {address} · timed out" : $"GET {address} · {ex.Message}");
        }

        try
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = clientId,
                ["client_secret"] = PlaceholderSecret,
                ["scope"] = $"{clientId}/.default",
            });
            using var token = await client.PostAsync(tokenEndpoint, form, cancellationToken);
            var body = await token.Content.ReadAsStringAsync(cancellationToken);
            var codes = (JsonNode.Parse(body) as JsonObject)?["error_codes"]?.AsArray().Select(c => c?.GetValue<long>()).ToList() ?? [];
            return codes.Contains(700016)
                ? new EntraTestResult(EntraTestOutcome.ClientNotFound, address, Said(body))
                : new EntraTestResult(EntraTestOutcome.Connected, address, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Testing Microsoft sign-in: {Address} didn’t answer: {Problem}", tokenEndpoint, ex.Message);
            return new EntraTestResult(EntraTestOutcome.Unreachable, address, ex is TaskCanceledException ? $"POST {tokenEndpoint} · timed out" : $"POST {tokenEndpoint} · {ex.Message}");
        }
    }

    /// <summary>Entra's own words, from its error_description (the first line: the rest is a trace and a timestamp).</summary>
    private static string? Said(string body)
    {
        try
        {
            var text = (JsonNode.Parse(body) as JsonObject)?["error_description"]?.GetValue<string>();
            return text?.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
