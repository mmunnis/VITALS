using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Vitals.Core.Fields;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Secrets;
using Vitals.Data.Users;

namespace Vitals.Data.Settings;

/// <summary>
/// The sign-in settings (the SSO spec, 3.2), stored in AppSettings: <see cref="SettingsKey"/> holds them as JSON and the
/// client secret has a row of its own (<see cref="SecretKey"/>), encrypted with the secret values' key and bound to that
/// key (<see cref="SecretProtector.EncryptSetting"/>), so it is never stored as it is, never returned (only whether there
/// is one), and recorded in the audit log only as changed. Configuration (<c>Auth:Mode</c> and <c>Auth:Entra:*</c>) sets
/// the same values for automated installs and wins over what is stored; a configured value that breaks the rules is
/// ignored and said so. A save names the version it read, like every other settings page. Choosing Hybrid or SSO only
/// needs the tenant, the client ID and a secret, and SSO only needs an active Administrator linked to Microsoft (the
/// lock-out guard).
/// </summary>
public sealed class SignInSettingsService(VitalsDbContext db, SecretProtector protector, IConfiguration configuration)
{
    public const string SettingsKey = "SignIn";

    public const string SecretKey = "SignIn:ClientSecret";

    public const string ModeConfigurationKey = "Auth:Mode";

    public const string InstanceConfigurationKey = "Auth:Entra:Instance";

    public const int MaxGroups = 50;

    public const int MaxTenantName = 100;

    public const int MaxGroupName = 80;

    public const int MaxSecret = 500;

    public const string RequiredMessage = "Needed before Microsoft sign-in can be turned on.";

    public const string LockOutMessage = "SSO only needs an Administrator who has signed in with Microsoft. Sign in with Microsoft first, then choose SSO only.";

    public const string AppChangedMessage = "The tenant or client ID changed, so paste the client secret again: a saved secret only goes to the app it was saved for.";

    public const string ConfiguredSecretAloneMessage = "Auth:Entra:ClientSecret is used only with Auth:Entra:TenantId and Auth:Entra:ClientId configured too, so the app it goes to can’t be changed on the page; it was ignored.";

    public const string UnreadableSecretMessage = "The saved client secret can’t be read: its key isn’t configured on this server, or it was changed in the database. Paste it again.";

    public const string GroupIdMissingMessage = "Enter the group’s Object ID, or remove the row.";

    public const string GroupNameNotIdMessage = "That looks like a name. Use the group’s Object ID from Entra: 36 letters, numbers and dashes.";

    public const string GroupIdShapeMessage = "An Object ID has 36 characters, like 3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0.";

    public const string GroupTwiceMessage = "This group is already in the list.";

    private const string ChangedMessage = "Someone else changed the sign-in settings. Reload them and try again.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Each setting by the name errors and <see cref="SignInSettingsSnapshot.Configured"/> use, and its configuration key.</summary>
    public static IReadOnlyDictionary<string, string> ConfigurationKeys { get; } = new Dictionary<string, string>
    {
        ["mode"] = ModeConfigurationKey,
        ["tenantId"] = "Auth:Entra:TenantId",
        ["tenantName"] = "Auth:Entra:TenantName",
        ["clientId"] = "Auth:Entra:ClientId",
        ["clientSecret"] = "Auth:Entra:ClientSecret",
        ["allowedGroups"] = "Auth:Entra:AllowedGroups",
    };

    /// <summary>True for the row that holds the client secret: the audit log records only that it changed.</summary>
    public static bool IsSecretKey(string? key) => string.Equals(key, SecretKey, StringComparison.Ordinal);

    /// <summary>
    /// Reads <c>Auth:Mode</c> (null when it isn't set; names ignore case). Any other value stops startup, as before the
    /// sign-in page existed.
    /// </summary>
    public static AuthMode? ConfiguredMode(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var value = configuration[ModeConfigurationKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var name = Enum.GetNames<AuthMode>().FirstOrDefault(n => n.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null
            ? throw new InvalidOperationException($"{ModeConfigurationKey} must be Local, Sso or Hybrid, not '{value}'.")
            : Enum.Parse<AuthMode>(name);
    }

    /// <summary>The settings in force, with their version (read first, so a save in between is refused rather than lost).</summary>
    public async Task<SignInSettingsSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        var version = await Versions.ReadAsync(db, Versions.SignIn, cancellationToken);
        var (values, configured, problems) = await EffectiveAsync(cancellationToken);
        var stored = await db.AppSettings.AsNoTracking().AnyAsync(s => s.Key == SecretKey, cancellationToken);
        var secretSet = configured.Contains("clientSecret") || stored;
        SecretChange? changed = null;
        if (!configured.Contains("clientSecret") && stored)
        {
            changed = await db.AuditEvents.AsNoTracking()
                .Where(e => e.EntityType == AuditEntityTypes.Setting && e.EntityId == SecretKey && e.Action != AuditAction.Delete)
                .OrderByDescending(e => e.At)
                .Select(e => new SecretChange(e.At, e.UserId, e.UserName))
                .FirstOrDefaultAsync(cancellationToken);
        }

        return new SignInSettingsSnapshot(values, secretSet, changed, configured, problems, version);
    }

    /// <summary>The settings in force and the client secret, for Microsoft sign-in.</summary>
    public async Task<SignInState> StateAsync(CancellationToken cancellationToken = default)
    {
        var settings = await GetAsync(cancellationToken);
        if (settings.Configured.Contains("clientSecret"))
        {
            return new SignInState(settings, configuration[ConfigurationKeys["clientSecret"]]!.Trim(), null);
        }

        var (secret, problem) = await ReadStoredSecretAsync(cancellationToken);
        return new SignInState(settings, secret, problem);
    }

    /// <summary>The settings' version alone: one row, read before each Microsoft sign-in to know whether they changed.</summary>
    public Task<long> VersionAsync(CancellationToken cancellationToken = default) => Versions.ReadAsync(db, Versions.SignIn, cancellationToken);

    /// <summary>
    /// Checks and stores every setting the configuration doesn't set. <paramref name="expectedVersion"/> is the version
    /// read; if the settings changed since, the result is Conflict and nothing is written.
    /// </summary>
    public async Task<OperationResult<SignInSettingsSnapshot>> UpdateAsync(SignInSettingsInput input, long expectedVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (current, configured, _) = await EffectiveAsync(cancellationToken);
        var (values, errors) = Check(input, current, configured);
        var storedSecret = await db.AppSettings.AnyAsync(s => s.Key == SecretKey, cancellationToken);
        var appChanged = !string.Equals(values.TenantId, current.TenantId, StringComparison.Ordinal) || !string.Equals(values.ClientId, current.ClientId, StringComparison.Ordinal);
        if (!configured.Contains("clientSecret") && input.ClientSecret is null && storedSecret && appChanged && !errors.Any(e => e.Path is "tenantId" or "clientId"))
        {
            errors.Add(new FieldError("clientSecret", AppChangedMessage));
        }

        if (errors.Count == 0 && values.Mode != AuthMode.Local)
        {
            var secretSet = configured.Contains("clientSecret") || input.ClientSecret is not null || (storedSecret && !appChanged);
            if (values.TenantId is null)
            {
                errors.Add(new FieldError("tenantId", RequiredMessage));
            }

            if (values.ClientId is null)
            {
                errors.Add(new FieldError("clientId", RequiredMessage));
            }

            if (!secretSet)
            {
                errors.Add(new FieldError("clientSecret", RequiredMessage));
            }
        }

        if (errors.Count == 0 && values.Mode == AuthMode.Sso && current.Mode != AuthMode.Sso && !await AnyLinkedAdministratorAsync(cancellationToken))
        {
            errors.Add(new FieldError("mode", LockOutMessage));
        }

        if (errors.Count > 0)
        {
            return OperationResult<SignInSettingsSnapshot>.Invalid(errors);
        }

        if (await Versions.CheckAsync(db, Versions.SignIn, expectedVersion, cancellationToken) is not { } counter)
        {
            return OperationResult<SignInSettingsSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.SignIn, cancellationToken));
        }

        var stored = await ReadStoredAsync(cancellationToken) ?? new StoredSignIn();
        StoredSignIn next = new()
        {
            Mode = configured.Contains("mode") ? stored.Mode : values.Mode,
            TenantId = configured.Contains("tenantId") ? stored.TenantId : values.TenantId,
            TenantName = configured.Contains("tenantName") ? stored.TenantName : values.TenantName,
            ClientId = configured.Contains("clientId") ? stored.ClientId : values.ClientId,
            AllowedGroups = configured.Contains("allowedGroups") ? stored.AllowedGroups : values.AllowedGroups.Select(g => new StoredGroup { Id = g.Id, Name = g.Name }).ToList(),
        };
        await UpsertAsync(SettingsKey, JsonSerializer.Serialize(next, Json), cancellationToken);

        if (!configured.Contains("clientSecret") && input.ClientSecret is { } secret)
        {
            var trimmed = secret.Trim();
            await UpsertAsync(SecretKey, JsonSerializer.Serialize(StoredSecret.From(protector.EncryptSetting(trimmed, SecretKey)), Json), cancellationToken);
        }

        Versions.Bump(db, counter);
        if (!await Versions.SaveAsync(db, Versions.SignIn, expectedVersion, cancellationToken))
        {
            return OperationResult<SignInSettingsSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.SignIn, cancellationToken));
        }

        return OperationResult<SignInSettingsSnapshot>.Ok(await GetAsync(cancellationToken));
    }

    /// <summary>
    /// The tenant and client ID to test (the page's, saved or not; configured ones win), checked as a save checks them.
    /// Invalid when either is missing or isn't an ID.
    /// </summary>
    public async Task<OperationResult<(string TenantId, string ClientId, string Instance, string? TenantName)>> TestTargetAsync(string? tenantId, string? clientId, CancellationToken cancellationToken = default)
    {
        var (current, configured, _) = await EffectiveAsync(cancellationToken);
        var errors = new List<FieldError>();
        var tenant = configured.Contains("tenantId") ? current.TenantId : Id(tenantId, "tenantId", errors);
        if (tenant is null && !errors.Any(e => e.Path == "tenantId"))
        {
            errors.Add(new FieldError("tenantId", "Fill in the tenant ID first: the test asks Microsoft about it."));
        }

        var client = configured.Contains("clientId") ? current.ClientId : Id(clientId, "clientId", errors);
        if (client is null && !errors.Any(e => e.Path == "clientId"))
        {
            errors.Add(new FieldError("clientId", "Fill in the client ID first: the test asks Microsoft about it."));
        }

        return errors.Count > 0
            ? OperationResult<(string, string, string, string?)>.Invalid(errors)
            : OperationResult<(string, string, string, string?)>.Ok((tenant!, client!, current.Instance, current.TenantName));
    }

    /// <summary>Whether an active Administrator has a Microsoft link: SSO only needs one (the lock-out guard).</summary>
    public async Task<bool> AnyLinkedAdministratorAsync(CancellationToken cancellationToken = default)
    {
        const string administrator = "ADMINISTRATOR";
        return await (
                from user in db.Users
                join userRole in db.UserRoles on user.Id equals userRole.UserId
                join role in db.Roles on userRole.RoleId equals role.Id
                where role.NormalizedName == administrator && user.IsActive
                    && db.UserLogins.Any(l => l.UserId == user.Id && l.LoginProvider == MicrosoftLogins.Provider)
                select user.Id)
            .AnyAsync(cancellationToken);
    }

    /// <summary>The settings in force: the defaults, then what is stored (each value that keeps the rules), then configuration.</summary>
    private async Task<(SignInSettingsValues Values, IReadOnlyList<string> Configured, IReadOnlyList<string> Problems)> EffectiveAsync(CancellationToken cancellationToken)
    {
        var defaults = SignInSettingsValues.Defaults;
        var stored = await ReadStoredAsync(cancellationToken) ?? new StoredSignIn();
        var ignored = new List<FieldError>();
        var storedGroups = Groups(stored.AllowedGroups?.Select(g => new AllowedGroupInput(g.Id, g.Name)).ToList(), ignored);
        var values = new SignInSettingsValues(
            stored.Mode is { } mode && Enum.IsDefined(mode) ? mode : defaults.Mode,
            Id(stored.TenantId, "tenantId", ignored),
            OneLine(stored.TenantName, MaxTenantName, "tenantName", ignored),
            Id(stored.ClientId, "clientId", ignored),
            ignored.Any(e => e.Path.StartsWith("allowedGroups", StringComparison.Ordinal)) ? [] : storedGroups,
            Instance(configuration[InstanceConfigurationKey], out var instanceProblem) ?? defaults.Instance);

        var configured = new List<string>();
        var problems = new List<string>();
        if (instanceProblem is not null)
        {
            problems.Add(instanceProblem);
        }

        foreach (var (setting, key) in ConfigurationKeys)
        {
            var text = configuration[key];
            var children = configuration.GetSection(key).GetChildren().ToList();
            if (string.IsNullOrWhiteSpace(text) && (setting != "allowedGroups" || children.Count == 0))
            {
                continue;
            }

            var errors = new List<FieldError>();
            switch (setting)
            {
                case "mode":
                    values = values with { Mode = ConfiguredMode(configuration)!.Value };
                    break;
                case "tenantId":
                    values = values with { TenantId = Id(text, setting, errors) };
                    break;
                case "tenantName":
                    values = values with { TenantName = OneLine(text, MaxTenantName, setting, errors) };
                    break;
                case "clientId":
                    values = values with { ClientId = Id(text, setting, errors) };
                    break;
                case "clientSecret":
                    if (text!.Trim().Length > MaxSecret || text.Any(char.IsControl))
                    {
                        errors.Add(new FieldError(setting, $"Use one line of at most {MaxSecret} characters."));
                    }

                    break;
                case "allowedGroups":
                    var listed = children.Count > 0
                        ? children.Select(c => c.Value is { } id ? new AllowedGroupInput(id, null) : new AllowedGroupInput(c["Id"], c["Name"])).ToList()
                        : text!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(id => new AllowedGroupInput(id, null)).ToList();
                    var groups = Groups(listed, errors);
                    if (errors.Count == 0)
                    {
                        values = values with { AllowedGroups = groups };
                    }

                    break;
            }

            if (errors.Count == 0)
            {
                configured.Add(setting);
            }
            else
            {
                problems.Add($"{key} isn’t valid, so it was ignored. {errors[0].Message}");
            }
        }

        // A configured secret goes only to the app configured with it: with the tenant or the client ID left to this page,
        // an Administrator could send it to another app.
        if (configured.Contains("clientSecret") && !(configured.Contains("tenantId") && configured.Contains("clientId")))
        {
            configured.Remove("clientSecret");
            problems.Add(ConfiguredSecretAloneMessage);
        }

        return (values, configured, problems);
    }

    /// <summary>Checks the input; the settings the configuration sets keep their configured values.</summary>
    private static (SignInSettingsValues Values, List<FieldError> Errors) Check(SignInSettingsInput input, SignInSettingsValues current, IReadOnlyList<string> configured)
    {
        var errors = new List<FieldError>();
        var mine = new List<FieldError>();
        if (!Enum.IsDefined(input.Mode))
        {
            mine.Add(new FieldError("mode", "Choose Local, Hybrid or SSO only."));
        }

        var tenant = Id(input.TenantId, "tenantId", mine);
        var tenantName = OneLine(input.TenantName, MaxTenantName, "tenantName", mine);
        var client = Id(input.ClientId, "clientId", mine);
        if (input.ClientSecret is { } secret && (secret.Trim().Length == 0 || secret.Trim().Length > MaxSecret || secret.Trim().Any(char.IsControl)))
        {
            mine.Add(new FieldError("clientSecret", secret.Trim().Length == 0 ? "Paste the secret’s value, or keep the current one." : $"Use one line of at most {MaxSecret} characters."));
        }

        var groups = Groups(input.AllowedGroups, mine);
        errors.AddRange(mine.Where(e => !configured.Contains(e.Path.Split('[', '.')[0])));

        bool Has(string name) => configured.Contains(name);
        var values = new SignInSettingsValues(
            Has("mode") ? current.Mode : input.Mode,
            Has("tenantId") ? current.TenantId : tenant,
            Has("tenantName") ? current.TenantName : tenantName,
            Has("clientId") ? current.ClientId : client,
            Has("allowedGroups") ? current.AllowedGroups : groups,
            current.Instance);
        return (values, errors);
    }

    /// <summary>An Entra ID (a tenant, an app or a group): a GUID, kept in lower case. Null when empty.</summary>
    private static string? Id(string? text, string path, List<FieldError> errors)
    {
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (value.Length != 36 || !Guid.TryParseExact(value, "D", out var id))
        {
            var example = path == "clientId" ? "5b7e2c91-0d4a-…" : "4d1c7a2e-9b3f-…";
            errors.Add(new FieldError(path, $"Use the ID as Entra shows it: 36 letters, numbers and dashes, like {example}"));
            return null;
        }

        return id.ToString("D");
    }

    private static string? OneLine(string? text, int max, string path, List<FieldError> errors)
    {
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (value.Length > max || value.Any(char.IsControl))
        {
            errors.Add(new FieldError(path, $"Use one line of at most {max} characters."));
            return null;
        }

        return value;
    }

    /// <summary>The allowed groups: each an object ID (in lower case) with an optional name, none twice, at most 50.</summary>
    private static List<AllowedGroup> Groups(IReadOnlyList<AllowedGroupInput?>? input, List<FieldError> errors)
    {
        var groups = new List<AllowedGroup>();
        if (input is null)
        {
            return groups;
        }

        if (input.Count > MaxGroups)
        {
            errors.Add(new FieldError("allowedGroups", $"Allow at most {MaxGroups} groups."));
            return groups;
        }

        for (var i = 0; i < input.Count; i++)
        {
            var path = $"allowedGroups[{i}]";
            var text = input[i]?.Id?.Trim() ?? string.Empty;
            string? problem = null;
            if (text.Length == 0)
            {
                problem = GroupIdMissingMessage;
            }
            else if (text.Length != 36 || !Guid.TryParseExact(text, "D", out _))
            {
                problem = text.Contains(' ', StringComparison.Ordinal) || !text.Contains('-', StringComparison.Ordinal) ? GroupNameNotIdMessage : GroupIdShapeMessage;
            }
            else if (groups.Any(g => string.Equals(g.Id, text, StringComparison.OrdinalIgnoreCase)))
            {
                problem = GroupTwiceMessage;
            }

            if (problem is not null)
            {
                errors.Add(new FieldError($"{path}.id", problem));
                continue;
            }

            var name = OneLine(input[i]?.Name, MaxGroupName, $"{path}.name", errors);
            groups.Add(new AllowedGroup(Guid.ParseExact(text, "D").ToString("D"), name));
        }

        return groups;
    }

    /// <summary>
    /// Where Entra answers: an https address, or http on this computer (the end-to-end tests' stand-in), ending in a
    /// slash. Null, with a problem, when the configured value isn't one.
    /// </summary>
    private static string? Instance(string? text, out string? problem)
    {
        problem = null;
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment)
            && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
        {
            return uri.AbsoluteUri.EndsWith('/') ? uri.AbsoluteUri : uri.AbsoluteUri + "/";
        }

        problem = $"{InstanceConfigurationKey} isn’t valid, so it was ignored. Use an https address, for example {SignInSettingsValues.MicrosoftInstance}.";
        return null;
    }

    private async Task<StoredSignIn?> ReadStoredAsync(CancellationToken cancellationToken)
    {
        var json = await db.AppSettings.AsNoTracking().Where(s => s.Key == SettingsKey).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken);
        if (json is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<StoredSignIn>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The stored secret, or why it can't be read. Neither when there is none.</summary>
    private async Task<(string? Secret, string? Problem)> ReadStoredSecretAsync(CancellationToken cancellationToken)
    {
        var json = await db.AppSettings.AsNoTracking().Where(s => s.Key == SecretKey).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken);
        if (json is null)
        {
            return (null, null);
        }

        try
        {
            var stored = JsonSerializer.Deserialize<StoredSecret>(json, Json) ?? throw new JsonException();
            return (protector.DecryptSetting(stored.ToEncrypted(), SecretKey), null);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or CryptographicException or InvalidOperationException or ArgumentException)
        {
            return (null, UnreadableSecretMessage);
        }
    }

    private async Task UpsertAsync(string key, string json, CancellationToken cancellationToken)
    {
        var row = await db.AppSettings.FindAsync([key], cancellationToken);
        if (row is null)
        {
            db.AppSettings.Add(new AppSettingEntity { Key = key, Value = json });
        }
        else
        {
            row.Value = json;
        }
    }

    /// <summary>The settings as stored. Every member may be missing or wrong in a stored value; <see cref="EffectiveAsync"/> decides.</summary>
    private sealed class StoredSignIn
    {
        public AuthMode? Mode { get; set; }

        public string? TenantId { get; set; }

        public string? TenantName { get; set; }

        public string? ClientId { get; set; }

        public List<StoredGroup>? AllowedGroups { get; set; }
    }

    private sealed class StoredGroup
    {
        public string? Id { get; set; }

        public string? Name { get; set; }
    }

    /// <summary>The secret as stored: its key's id and the AES-GCM parts, base64.</summary>
    private sealed class StoredSecret
    {
        public string KeyId { get; set; } = string.Empty;

        public string Nonce { get; set; } = string.Empty;

        public string Tag { get; set; } = string.Empty;

        public string Ciphertext { get; set; } = string.Empty;

        public static StoredSecret From(EncryptedSecret secret) => new()
        {
            KeyId = secret.KeyId,
            Nonce = Convert.ToBase64String(secret.Nonce),
            Tag = Convert.ToBase64String(secret.Tag),
            Ciphertext = Convert.ToBase64String(secret.Ciphertext),
        };

        public EncryptedSecret ToEncrypted() => new(Convert.FromBase64String(Ciphertext), Convert.FromBase64String(Nonce), Convert.FromBase64String(Tag), KeyId);
    }
}
