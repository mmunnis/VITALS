using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Vitals.Api.Tests.Support;

/// <summary>
/// Who signs in at the fake Microsoft: an Entra object ID, the email and user name it gives, its tenant, and its groups
/// (or, with <see cref="GroupsOverage"/>, the overage indicator Entra sends instead when there are too many).
/// </summary>
public sealed record FakeIdentity(
    string ObjectId,
    string? Email,
    string? PreferredUserName = null,
    string Name = "Test Person",
    string TenantId = FakeEntra.TenantId,
    IReadOnlyList<string>? Groups = null,
    bool GroupsOverage = false)
{
    public static FakeIdentity New(string? email, IReadOnlyList<string>? groups = null) => new(Guid.NewGuid().ToString(), email, email, Groups: groups);
}

/// <summary>
/// Microsoft Entra ID inside the test process (the SSO spec, 5): the tenant's OpenID metadata, its signing keys and its
/// token endpoint, answered by this handler (put in the API's place with <see cref="InstallIn"/>), and the authorize page
/// played by <see cref="SignIn"/> and <see cref="Cancel"/>. Tokens are signed with a key made for the test run, the code
/// flow's PKCE check is real, and nothing leaves the process.
/// </summary>
public sealed class FakeEntra : HttpMessageHandler
{
    public const string Instance = "https://login.fake.example/";
    public const string TenantId = "4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94";
    public const string OtherTenantId = "9e8d7c6b-5a49-4382-a1b0-c9d8e7f6a5b4";
    public const string ClientId = "5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b";
    public const string ClientSecret = "fake-entra-client-secret";

    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "fake-entra-key" };
    private readonly ConcurrentDictionary<string, Authorization> _codes = new();
    private int _metadataRequests;

    /// <summary>When true, every request fails as an unreachable host does.</summary>
    public bool Unreachable { get; set; }

    /// <summary>The client IDs the fake knows (the test's own, unless a test changes it).</summary>
    public HashSet<string> KnownClients { get; } = [ClientId];

    /// <summary>How many times the tenant's metadata was asked for.</summary>
    public int MetadataRequests => _metadataRequests;

    /// <summary>The settings a host needs to sign in through this fake (with the secret, which the page never shows).</summary>
    public static (string Key, string? Value)[] Configuration => [("Auth:Entra:Instance", Instance)];

    /// <summary>Puts this fake where the API reaches Microsoft.</summary>
    public void InstallIn(IServiceCollection services) => services.AddSingleton(new Vitals.Api.Auth.EntraBackchannel(this));

    /// <summary>
    /// The browser at Microsoft, signing in as <paramref name="identity"/>: where Microsoft sends it back, with a code
    /// for the authorization request in <paramref name="authorize"/>.
    /// </summary>
    public Uri SignIn(Uri authorize, FakeIdentity identity)
    {
        var query = QueryHelpers.ParseQuery(authorize.Query);
        Assert.Equal($"{Instance}{TenantId}/oauth2/v2.0/authorize", authorize.GetLeftPart(UriPartial.Path));
        // The code comes back in the query: the default for the code flow, so the handler leaves response_mode out.
        Assert.Equal(("code", "S256", "query"), (query["response_type"].ToString(), query["code_challenge_method"].ToString(), query.TryGetValue("response_mode", out var mode) ? mode.ToString() : "query"));
        Assert.Equal(["email", "openid", "profile"], query["scope"].ToString().Split(' ').Order(StringComparer.Ordinal));
        var code = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(24));
        _codes[code] = new Authorization(identity, query["client_id"]!, query["redirect_uri"]!, query["nonce"]!, query["code_challenge"]!);
        return new Uri(QueryHelpers.AddQueryString(query["redirect_uri"]!, new Dictionary<string, string?> { ["code"] = code, ["state"] = query["state"], ["session_state"] = Guid.NewGuid().ToString() }));
    }

    /// <summary>The browser at Microsoft, cancelling: where Microsoft sends it back, with access_denied.</summary>
    public static Uri Cancel(Uri authorize)
    {
        var query = QueryHelpers.ParseQuery(authorize.Query);
        return new Uri(QueryHelpers.AddQueryString(query["redirect_uri"]!, new Dictionary<string, string?>
        {
            ["error"] = "access_denied",
            ["error_description"] = "AADSTS65004: User declined to consent to access the app.",
            ["state"] = query["state"],
        }));
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Unreachable)
        {
            throw new HttpRequestException("No such host is known. (login.fake.example:443)");
        }

        var url = request.RequestUri!;
        Assert.Equal(Instance, url.GetLeftPart(UriPartial.Authority) + "/");
        var parts = url.AbsolutePath.Trim('/').Split('/');
        var tenant = parts[0];
        var path = string.Join('/', parts.Skip(1));
        if (tenant is not (TenantId or OtherTenantId))
        {
            return Json(HttpStatusCode.BadRequest, new JsonObject
            {
                ["error"] = "invalid_tenant",
                ["error_description"] = $"AADSTS90002: Tenant '{tenant}' not found. Check to make sure you have the correct tenant ID.\r\nTrace ID: 0\r\nTimestamp: 2026-10-03 14:32:00Z",
                ["error_codes"] = new JsonArray(90002),
            });
        }

        switch (path)
        {
            case "v2.0/.well-known/openid-configuration":
                Interlocked.Increment(ref _metadataRequests);
                return Json(HttpStatusCode.OK, Metadata(tenant));
            case "discovery/v2.0/keys":
                var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(_key);
                return Json(HttpStatusCode.OK, new JsonObject { ["keys"] = new JsonArray(new JsonObject { ["kty"] = "RSA", ["use"] = "sig", ["kid"] = jwk.Kid, ["n"] = jwk.N, ["e"] = jwk.E }) });
            case "oauth2/v2.0/token" when request.Method == HttpMethod.Post:
                var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken));
                return form["grant_type"] == "client_credentials" ? ClientCredentials(form) : Redeem(form);
            default:
                return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }

    private static JsonObject Metadata(string tenant) => new()
    {
        ["issuer"] = $"{Instance}{tenant}/v2.0",
        ["authorization_endpoint"] = $"{Instance}{tenant}/oauth2/v2.0/authorize",
        ["token_endpoint"] = $"{Instance}{tenant}/oauth2/v2.0/token",
        ["jwks_uri"] = $"{Instance}{tenant}/discovery/v2.0/keys",
        ["end_session_endpoint"] = $"{Instance}{tenant}/oauth2/v2.0/logout",
        ["response_types_supported"] = new JsonArray("code", "id_token", "code id_token"),
        ["response_modes_supported"] = new JsonArray("query", "fragment", "form_post"),
        ["subject_types_supported"] = new JsonArray("pairwise"),
        ["id_token_signing_alg_values_supported"] = new JsonArray("RS256"),
        ["scopes_supported"] = new JsonArray("openid", "profile", "email", "offline_access"),
        ["code_challenge_methods_supported"] = new JsonArray("S256"),
        ["tenant_region_scope"] = "NA",
    };

    /// <summary>The test's question: is this app known? A known one is refused for the placeholder secret, as Entra does.</summary>
    private HttpResponseMessage ClientCredentials(Dictionary<string, Microsoft.Extensions.Primitives.StringValues> form)
    {
        var client = form["client_id"].ToString();
        return KnownClients.Contains(client)
            ? Json(HttpStatusCode.Unauthorized, new JsonObject
            {
                ["error"] = "invalid_client",
                ["error_description"] = $"AADSTS7000215: Invalid client secret provided. Ensure the secret being sent in the request is the client secret value, not the client secret ID, for a secret added to app '{client}'.",
                ["error_codes"] = new JsonArray(7000215),
            })
            : Json(HttpStatusCode.BadRequest, new JsonObject
            {
                ["error"] = "unauthorized_client",
                ["error_description"] = $"AADSTS700016: Application with identifier '{client}' was not found in the directory 'Riverton County'. This can happen if the application has not been installed by the administrator of the tenant.\r\nTrace ID: 0",
                ["error_codes"] = new JsonArray(700016),
            });
    }

    /// <summary>Redeems a code for an ID token, checking the client, its secret, the redirect URI and PKCE's verifier.</summary>
    private HttpResponseMessage Redeem(Dictionary<string, Microsoft.Extensions.Primitives.StringValues> form)
    {
        if (!_codes.TryRemove(form["code"].ToString(), out var authorization))
        {
            return Json(HttpStatusCode.BadRequest, new JsonObject { ["error"] = "invalid_grant", ["error_description"] = "AADSTS70008: The provided authorization code is invalid." });
        }

        var verifier = form["code_verifier"].ToString();
        var challenge = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        Assert.Equal(authorization.Challenge, challenge);
        Assert.Equal((authorization.ClientId, ClientSecret, authorization.RedirectUri), (form["client_id"].ToString(), form["client_secret"].ToString(), form["redirect_uri"].ToString()));

        var identity = authorization.Identity;
        var claims = new Dictionary<string, object>
        {
            ["sub"] = $"sub-{identity.ObjectId}",
            ["oid"] = identity.ObjectId,
            ["tid"] = identity.TenantId,
            ["name"] = identity.Name,
            ["nonce"] = authorization.Nonce,
            ["ver"] = "2.0",
        };
        if (identity.Email is { } email)
        {
            claims["email"] = email;
        }

        if (identity.PreferredUserName is { } userName)
        {
            claims["preferred_username"] = userName;
        }

        if (identity.GroupsOverage)
        {
            claims["_claim_names"] = new Dictionary<string, object> { ["groups"] = "src1" };
            claims["_claim_sources"] = new Dictionary<string, object> { ["src1"] = new Dictionary<string, object> { ["endpoint"] = "https://graph.microsoft.com/v1.0/users/x/getMemberObjects" } };
        }
        else if (identity.Groups is { } groups)
        {
            claims["groups"] = groups.ToArray();
        }

        var now = DateTime.UtcNow;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = $"{Instance}{identity.TenantId}/v2.0",
            Audience = authorization.ClientId,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddHours(1),
            Claims = claims,
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.RsaSha256),
        });
        return Json(HttpStatusCode.OK, new JsonObject { ["token_type"] = "Bearer", ["scope"] = "openid profile email", ["expires_in"] = 3600, ["access_token"] = "fake-access-token", ["id_token"] = token });
    }

    private static HttpResponseMessage Json(HttpStatusCode status, JsonObject body) =>
        new(status) { Content = new StringContent(body.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), Encoding.UTF8, "application/json") };

    private sealed record Authorization(FakeIdentity Identity, string ClientId, string RedirectUri, string Nonce, string Challenge);
}
