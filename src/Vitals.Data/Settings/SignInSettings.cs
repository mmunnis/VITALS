namespace Vitals.Data.Settings;

/// <summary>
/// How people sign in (the SSO spec, 3.1): <see cref="Local"/> with a VITALS password only, <see cref="Hybrid"/> with
/// Microsoft or a password, or <see cref="Sso"/> with Microsoft only, where local Administrators keep a password for when
/// Microsoft isn't working.
/// </summary>
public enum AuthMode
{
    Local,
    Sso,
    Hybrid,
}

/// <summary>An Entra group whose members may sign in with Microsoft: its object ID, and a name of the Administrator's own.</summary>
public sealed record AllowedGroup(string Id, string? Name);

/// <summary>
/// The sign-in settings (the SSO spec, 3.2): the mode, the Entra tenant (its ID and a name the Administrator may give it:
/// Microsoft's metadata has none), the app registration's client ID, and the allowed groups (none: any linked account).
/// <see cref="Instance"/> is where Entra answers, set only in configuration (<c>Auth:Entra:Instance</c>), for tests and
/// national clouds. The client secret is kept apart and never shown.
/// </summary>
public sealed record SignInSettingsValues(
    AuthMode Mode,
    string? TenantId,
    string? TenantName,
    string? ClientId,
    IReadOnlyList<AllowedGroup> AllowedGroups,
    string Instance)
{
    public const string MicrosoftInstance = "https://login.microsoftonline.com/";

    public static SignInSettingsValues Defaults { get; } = new(AuthMode.Local, null, null, null, [], MicrosoftInstance);
}

/// <summary>When the client secret was last saved here, and by whom (null when the audit log doesn't say).</summary>
public sealed record SecretChange(DateTime At, Guid? ById, string ByName);

/// <summary>
/// The sign-in settings in force with their version: <see cref="SecretSet"/> says whether there is a client secret (never
/// what it is) and <see cref="SecretChanged"/> when it was saved; <see cref="Configured"/> names the settings the
/// server's configuration sets (<c>Auth:Mode</c>, <c>Auth:Entra:*</c>), which win and can't be changed on the page;
/// <see cref="ConfigurationProblems"/> says which configured values were ignored, and why.
/// </summary>
public sealed record SignInSettingsSnapshot(
    SignInSettingsValues Values,
    bool SecretSet,
    SecretChange? SecretChanged,
    IReadOnlyList<string> Configured,
    IReadOnlyList<string> ConfigurationProblems,
    long Version)
{
    /// <summary>Whether Microsoft sign-in has what it needs: the tenant, the client ID and a secret.</summary>
    public bool MicrosoftReady => Values.TenantId is not null && Values.ClientId is not null && SecretSet;
}

/// <summary>An allowed group as the page sends it.</summary>
public sealed record AllowedGroupInput(string? Id, string? Name);

/// <summary>
/// What an Administrator saves. <see cref="ClientSecret"/> is null to keep the stored secret and anything else to replace
/// it. Settings the configuration sets are ignored.
/// </summary>
public sealed record SignInSettingsInput(
    AuthMode Mode,
    string? TenantId,
    string? TenantName,
    string? ClientId,
    string? ClientSecret,
    IReadOnlyList<AllowedGroupInput>? AllowedGroups)
{
    /// <summary>Every setting but the secret, which says only whether it is kept or replaced.</summary>
    public override string ToString() =>
        $"SignInSettingsInput {{ Mode = {Mode}, TenantId = {TenantId}, TenantName = {TenantName}, ClientId = {ClientId}, "
        + $"ClientSecret = {(ClientSecret is null ? "(kept)" : "(replaced)")}, AllowedGroups = {AllowedGroups?.Count} }}";
}

/// <summary>
/// What Microsoft sign-in runs on: the settings in force and the client secret, or why the secret can't be used.
/// </summary>
public sealed record SignInState(SignInSettingsSnapshot Settings, string? ClientSecret, string? SecretProblem)
{
    /// <summary>Whether a Microsoft sign-in can start: the tenant, the client ID and a readable secret.</summary>
    public bool Ready => Settings.Values.TenantId is not null && Settings.Values.ClientId is not null && ClientSecret is not null;

    /// <summary>Overrides the default: never show the secret.</summary>
    public override string ToString() => $"SignInState {{ Settings = {Settings}, ClientSecret = {(ClientSecret is null ? "(none)" : "(set)")}, SecretProblem = {SecretProblem} }}";
}
