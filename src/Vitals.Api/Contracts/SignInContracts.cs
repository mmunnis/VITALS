using Vitals.Api.Auth;
using Vitals.Data.Settings;

namespace Vitals.Api.Contracts;

/// <summary>An Entra group whose members may sign in with Microsoft: its object ID, and a name of the Administrator's own.</summary>
public sealed record AllowedGroupResponse(string Id, string? Name);

/// <summary>Whether the app's client secret is set (it is never returned), and when it was last saved and by whom.</summary>
/// <param name="ChangedAt">Null when it is configured, or the audit log doesn't say.</param>
public sealed record ClientSecretResponse(bool Set, DateTime? ChangedAt, Guid? ChangedById, string? ChangedByName);

/// <summary>
/// The Sign-in settings (the SSO spec, 3.2) with their version.
/// </summary>
/// <param name="TenantName">A name for the tenant, the Administrator's own: Microsoft's metadata has none.</param>
/// <param name="RedirectUri">The redirect URI to register in Entra: the public address followed by /signin-oidc; null until the public address is set.</param>
/// <param name="Authority">Where Entra answers (login.microsoftonline.com).</param>
/// <param name="MicrosoftReady">Whether Microsoft sign-in has the tenant, the client ID and a secret it can read.</param>
/// <param name="Configured">The settings the server's configuration sets (Auth:Mode, Auth:Entra:*): read-only here. Names as the request's: mode, tenantId, tenantName, clientId, clientSecret, allowedGroups.</param>
/// <param name="ConfigurationProblems">Configured values that break the rules and were ignored, and a saved secret that can't be read.</param>
/// <param name="Status">How sign-in stands now: the accounts and their links, the last Microsoft sign-in, the refusals.</param>
public sealed record SignInSettingsResponse(
    AuthMode Mode,
    string? TenantId,
    string? TenantName,
    string? ClientId,
    ClientSecretResponse ClientSecret,
    IReadOnlyList<AllowedGroupResponse> AllowedGroups,
    string? RedirectUri,
    string Authority,
    bool MicrosoftReady,
    IReadOnlyList<string> Configured,
    IReadOnlyList<string> ConfigurationProblems,
    long Version,
    SignInStatusResponse Status)
{
    public static SignInSettingsResponse From(SignInState state, string? publicAddress, SignInStatusResponse status)
    {
        var settings = state.Settings;
        var v = settings.Values;
        return new(
            v.Mode,
            v.TenantId,
            v.TenantName,
            v.ClientId,
            new ClientSecretResponse(settings.SecretSet, settings.SecretChanged?.At, settings.SecretChanged?.ById, settings.SecretChanged?.ByName),
            v.AllowedGroups.Select(g => new AllowedGroupResponse(g.Id, g.Name)).ToList(),
            publicAddress is null ? null : $"{publicAddress.TrimEnd('/')}{EntraSignIn.CallbackPath}",
            new Uri(v.Instance).Authority,
            state.Ready,
            settings.Configured,
            state.SecretProblem is { } problem ? [.. settings.ConfigurationProblems, problem] : settings.ConfigurationProblems,
            settings.Version,
            status);
    }
}

/// <summary>An allowed group as the page sends it. Errors are keyed allowedGroups[i].id and allowedGroups[i].name.</summary>
public sealed record AllowedGroupRequest
{
    public string? Id { get; init; }

    public string? Name { get; init; }
}

/// <summary>
/// The whole Sign-in page: what PUT settings/sign-in saves, with <see cref="ExpectedVersion"/>, the version read.
/// Settings the configuration sets are ignored.
/// </summary>
public sealed record SignInSettingsRequest
{
    public required AuthMode Mode { get; init; }

    /// <summary>The Directory (tenant) ID, as Entra shows it.</summary>
    public string? TenantId { get; init; }

    public string? TenantName { get; init; }

    /// <summary>The Application (client) ID of the VITALS app registration.</summary>
    public string? ClientId { get; init; }

    /// <summary>Null keeps the saved secret; anything else replaces it. A changed tenant or client ID needs it again.</summary>
    public string? ClientSecret { get; init; }

    public IReadOnlyList<AllowedGroupRequest>? AllowedGroups { get; init; }

    public long? ExpectedVersion { get; init; }

    public SignInSettingsInput ToInput() =>
        new(Mode, TenantId, TenantName, ClientId, ClientSecret, AllowedGroups?.Select(g => new AllowedGroupInput(g?.Id, g?.Name)).ToList());

    /// <summary>Every member but the secret, which says only whether it is kept or replaced.</summary>
    public override string ToString() => ToInput().ToString();
}

/// <summary>What "Test the connection" asks about: the page's tenant and client ID, saved or not (configured ones win).</summary>
public sealed record SignInTestRequest
{
    public string? TenantId { get; init; }

    public string? ClientId { get; init; }
}

/// <summary>
/// How the test went: <see cref="Outcome"/>, which server asked (each signs people in on its own, so each needs to reach
/// Microsoft) and when, the metadata's address, and what Entra or the network said.
/// </summary>
public sealed record SignInTestResponse(EntraTestOutcome Outcome, string Server, DateTime At, string Authority, string TenantId, string? TenantName, string Address, string? Said);

/// <summary>
/// What the sign-in page offers (anyone may ask): the mode, whether Microsoft sign-in can start, the tenant's name (the
/// Administrator's own, for "your Riverton County Microsoft account"), and the Microsoft account the last refused
/// Microsoft sign-in in this browser named (for a few minutes after it).
/// </summary>
public sealed record SignInOptionsResponse(AuthMode Mode, bool Microsoft, string? TenantName, string? MicrosoftAccount);

/// <summary>An active account, as the Sign-in page's status plate draws it: its highest role, whether it is linked to Microsoft, and whether it has an email to link by.</summary>
public sealed record SignInAccountResponse(Guid Id, string UserName, string DisplayName, string? Role, bool Linked, bool HasEmail);

/// <summary>A sign-in: when, and whose account.</summary>
public sealed record SignInMomentResponse(DateTime At, Guid? UserId, string DisplayName);

/// <summary>How many Microsoft sign-ins were refused for one reason.</summary>
public sealed record SignInRefusalCountResponse(MicrosoftRefusal Reason, int Count);

/// <summary>
/// How sign-in stands (the SSO spec, 3.5 choice 5): every active account (by name) and whether it is linked, the last
/// Microsoft sign-in, the Microsoft sign-ins refused in the last 7 days (in all and by reason), and the last time an
/// Administrator signed in with a password while sign-in was SSO only.
/// </summary>
public sealed record SignInStatusResponse(
    IReadOnlyList<SignInAccountResponse> Accounts,
    SignInMomentResponse? LastMicrosoftSignIn,
    int RefusedLast7Days,
    IReadOnlyList<SignInRefusalCountResponse> Refusals,
    SignInMomentResponse? LastPasswordSignIn);
