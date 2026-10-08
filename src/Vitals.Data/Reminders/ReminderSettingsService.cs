using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
using Vitals.Email;

namespace Vitals.Data.Reminders;

/// <summary>
/// The Reminders settings (sub-project 5 spec 3 "5b"), stored in AppSettings: <see cref="SettingsKey"/> holds them as
/// JSON, the windows stay where they always were (<see cref="SettingsService.ExpiryReminderWindowsKey"/>), and the relay's
/// password has a row of its own (<see cref="PasswordKey"/>), encrypted with the secret values' key and bound to that key
/// (<see cref="SecretProtector.EncryptSetting"/>), so it is never stored as it is, never returned (only whether there is
/// one), and recorded in the audit log only as changed. Configuration (<c>Reminders:*</c>, for example
/// <c>Reminders:Smtp:Host</c>) sets the same values for automated installs and wins over what is stored; a configured
/// value that breaks the rules is ignored and said so. A save names the version it read, like every other settings page.
/// </summary>
public sealed class ReminderSettingsService(VitalsDbContext db, SecretProtector protector, IConfiguration configuration)
{
    public const string SettingsKey = "Reminders";

    public const string PasswordKey = "Reminders:SmtpPassword";

    public const string ConfigurationSection = "Reminders";

    public const int MaxOverdueRepeatDays = 90;

    public const string RequiredToTurnOnMessage = "Needed before reminders can be turned on.";

    public const string SignInNeedsTlsMessage = "Signing in needs STARTTLS or TLS, so the password never crosses the network as plain text. Choose STARTTLS or TLS, or leave the user name empty.";

    /// <summary>Said when <c>Reminders:Smtp:Password</c> is configured without the rest of the relay it belongs to.</summary>
    public const string ConfiguredPasswordAloneMessage = "Reminders:Smtp:Password is used only with Reminders:Smtp:Host, Reminders:Smtp:Port, Reminders:Smtp:Security and Reminders:Smtp:UserName configured too, so the relay it goes to can’t be changed on the page; it was ignored.";

    /// <summary>What a relay is, for a password: a configured password needs all of them configured.</summary>
    private static readonly string[] RelayParts = ["smtp.host", "smtp.port", "smtp.security", "smtp.userName"];

    public const string RelayChangedMessage = "The relay changed, so enter its password again, or remove it: a saved password only goes to the relay it was saved for.";

    private const string ChangedMessage = "Someone else changed the reminder settings. Reload them and try again.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Each setting by the name errors and <see cref="ReminderSettingsSnapshot.Configured"/> use, and its configuration key.</summary>
    public static IReadOnlyDictionary<string, string> ConfigurationKeys { get; } = new Dictionary<string, string>
    {
        ["enabled"] = "Reminders:Enabled",
        ["smtp.host"] = "Reminders:Smtp:Host",
        ["smtp.port"] = "Reminders:Smtp:Port",
        ["smtp.security"] = "Reminders:Smtp:Security",
        ["smtp.userName"] = "Reminders:Smtp:UserName",
        ["smtp.password"] = "Reminders:Smtp:Password",
        ["senderName"] = "Reminders:SenderName",
        ["senderAddress"] = "Reminders:SenderAddress",
        ["publicBaseUrl"] = "Reminders:PublicBaseUrl",
        ["runAt"] = "Reminders:RunAt",
        ["windows"] = "Reminders:Windows",
        ["overdueRepeatDays"] = "Reminders:OverdueRepeatDays",
    };

    /// <summary>True for the row that holds the relay's password: the audit log records only that it changed.</summary>
    public static bool IsPasswordKey(string? key) => string.Equals(key, PasswordKey, StringComparison.Ordinal);

    public async Task<ReminderSettingsSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        // The version is read first: if a save lands in between, the next save is refused instead of overwriting it.
        var version = await Versions.ReadAsync(db, Versions.Reminders, cancellationToken);
        var (values, configured, problems) = await EffectiveAsync(cancellationToken);
        var passwordSet = configured.Contains("smtp.password") || await db.AppSettings.AnyAsync(s => s.Key == PasswordKey, cancellationToken);
        return new ReminderSettingsSnapshot(values, passwordSet, configured, problems, version);
    }

    /// <summary>
    /// Checks and stores every setting the configuration doesn't set. With reminders turned on, the relay's host, the
    /// sender's address and the public address are needed. <paramref name="expectedVersion"/> is the version read; if the
    /// settings changed since, the result is Conflict and nothing is written. The windows are the app-wide setting
    /// (<c>GET settings</c> shows them too), so its version moves as well.
    /// </summary>
    public async Task<OperationResult<ReminderSettingsSnapshot>> UpdateAsync(ReminderSettingsInput input, long expectedVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (current, configured, _) = await EffectiveAsync(cancellationToken);
        var (values, errors) = Check(input, current, configured);
        if (errors.Count == 0)
        {
            errors.AddRange(Required(values));
        }

        if (errors.Count == 0 && input.Password is null && !configured.Contains("smtp.password") && RelayChanged(values, current)
            && await db.AppSettings.AnyAsync(s => s.Key == PasswordKey, cancellationToken))
        {
            errors.Add(new FieldError("smtp.password", RelayChangedMessage));
        }

        if (errors.Count > 0)
        {
            return OperationResult<ReminderSettingsSnapshot>.Invalid(errors);
        }

        if (await Versions.CheckAsync(db, Versions.Reminders, expectedVersion, cancellationToken) is not { } counter)
        {
            return OperationResult<ReminderSettingsSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.Reminders, cancellationToken));
        }

        var stored = await ReadStoredAsync(cancellationToken) ?? new StoredReminders();
        StoredReminders next = new()
        {
            Enabled = configured.Contains("enabled") ? stored.Enabled : values.Enabled,
            SmtpHost = configured.Contains("smtp.host") ? stored.SmtpHost : values.SmtpHost,
            SmtpPort = configured.Contains("smtp.port") ? stored.SmtpPort : values.SmtpPort,
            SmtpSecurity = configured.Contains("smtp.security") ? stored.SmtpSecurity : values.SmtpSecurity,
            SmtpUserName = configured.Contains("smtp.userName") ? stored.SmtpUserName : values.SmtpUserName,
            SenderName = configured.Contains("senderName") ? stored.SenderName : values.SenderName,
            SenderAddress = configured.Contains("senderAddress") ? stored.SenderAddress : values.SenderAddress,
            PublicBaseUrl = configured.Contains("publicBaseUrl") ? stored.PublicBaseUrl : values.PublicBaseUrl,
            RunAt = configured.Contains("runAt") ? stored.RunAt : values.RunAt.ToString("HH:mm", CultureInfo.InvariantCulture),
            OverdueRepeatDays = configured.Contains("overdueRepeatDays") ? stored.OverdueRepeatDays : values.OverdueRepeatDays,
        };
        await UpsertAsync(SettingsKey, JsonSerializer.Serialize(next, Json), cancellationToken);

        if (!configured.Contains("windows") && !current.Windows.SequenceEqual(values.Windows))
        {
            await UpsertAsync(SettingsService.ExpiryReminderWindowsKey, JsonSerializer.Serialize(values.Windows), cancellationToken);
            var settingsCounter = await db.Counters.SingleOrDefaultAsync(c => c.Name == Versions.Settings, cancellationToken) ?? new CounterEntity { Name = Versions.Settings, Value = 0 };
            Versions.Bump(db, settingsCounter);
        }

        if (!configured.Contains("smtp.password") && input.Password is { } password)
        {
            var row = await db.AppSettings.FindAsync([PasswordKey], cancellationToken);
            if (password.Length == 0)
            {
                if (row is not null)
                {
                    db.AppSettings.Remove(row);
                }
            }
            else
            {
                await UpsertAsync(PasswordKey, JsonSerializer.Serialize(StoredSecret.From(protector.EncryptSetting(password, PasswordKey)), Json), cancellationToken);
            }
        }

        Versions.Bump(db, counter);
        if (!await Versions.SaveAsync(db, Versions.Reminders, expectedVersion, cancellationToken))
        {
            return OperationResult<ReminderSettingsSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.Reminders, cancellationToken));
        }

        return OperationResult<ReminderSettingsSnapshot>.Ok(await GetAsync(cancellationToken));
    }

    /// <summary>
    /// What sending needs, from the settings in force, or from <paramref name="draft"/> (the page's values, saved or not:
    /// "Send a test email") over them, the configured ones still winning. Invalid, saying which, when the relay's host, the
    /// sender's address or the public address is missing, or the stored password can't be read. Whether reminders are on
    /// isn't asked: the job checks that itself, and a test email goes either way.
    /// </summary>
    public async Task<OperationResult<ReminderSending>> SendingAsync(ReminderSettingsInput? draft = null, CancellationToken cancellationToken = default)
    {
        var (current, configured, _) = await EffectiveAsync(cancellationToken);
        var values = current;
        var errors = new List<FieldError>();
        if (draft is not null)
        {
            (values, errors) = Check(draft, current, configured);
        }

        if (errors.Count == 0)
        {
            errors.AddRange(Required(values with { Enabled = true }));
        }

        if (values.SmtpUserName is not null && values.SmtpSecurity == SmtpSecurity.None && !errors.Any(e => e.Path == "smtp.userName"))
        {
            errors.Add(new FieldError("smtp.userName", SignInNeedsTlsMessage));
        }

        string? password;
        if (configured.Contains("smtp.password"))
        {
            password = configuration[ConfigurationKeys["smtp.password"]];
        }
        else if (draft?.Password is { } typed)
        {
            password = typed.Length > 0 ? typed : null;
        }
        else if (draft is not null && values.SmtpUserName is not null && RelayChanged(values, current))
        {
            // The saved password only goes to the relay it was saved for: a test of another one needs it typed.
            password = null;
            errors.Add(new FieldError("smtp.password", RelayChangedMessage));
        }
        else
        {
            (password, var problem) = await ReadStoredPasswordAsync(cancellationToken);
            if (problem is not null && !string.IsNullOrEmpty(values.SmtpUserName))
            {
                errors.Add(new FieldError("smtp.password", problem));
            }
        }

        if (errors.Count > 0)
        {
            return OperationResult<ReminderSending>.Invalid(errors);
        }

        return OperationResult<ReminderSending>.Ok(new ReminderSending(
            new SmtpRelay(values.SmtpHost!, values.SmtpPort, values.SmtpSecurity, values.SmtpUserName, string.IsNullOrEmpty(values.SmtpUserName) ? null : password),
            new EmailAddress(values.SenderAddress!, values.SenderName),
            values.PublicBaseUrl!));
    }

    /// <summary>The settings in force: the defaults, then what is stored (each value that keeps the rules), then configuration.</summary>
    private async Task<(ReminderSettingsValues Values, IReadOnlyList<string> Configured, IReadOnlyList<string> Problems)> EffectiveAsync(CancellationToken cancellationToken)
    {
        var defaults = ReminderSettingsValues.Defaults;
        var stored = await ReadStoredAsync(cancellationToken) ?? new StoredReminders();
        var windows = (await SettingsService.ReadValuesAsync(db, cancellationToken)).ExpiryReminderWindows;
        var host = Host(stored.SmtpHost, out var hostError);
        var user = OneLine(stored.SmtpUserName, ColumnLengths.UserName, out var userError);
        var senderName = OneLine(stored.SenderName, MaxSenderName, out var nameError);
        var address = Address(stored.SenderAddress, out var addressError);
        var url = BaseUrl(stored.PublicBaseUrl, out var urlError);
        var values = new ReminderSettingsValues(
            stored.Enabled ?? defaults.Enabled,
            hostError is null ? host : null,
            stored.SmtpPort is { } port && PortError(port) is null ? port : defaults.SmtpPort,
            stored.SmtpSecurity is { } security && Enum.IsDefined(security) ? security : defaults.SmtpSecurity,
            userError is null ? user : null,
            nameError is null && senderName is not null ? senderName : defaults.SenderName,
            addressError is null ? address : null,
            urlError is null ? url : null,
            (stored.RunAt is null ? null : Time(stored.RunAt, out _)) ?? defaults.RunAt,
            windows,
            stored.OverdueRepeatDays is { } repeat && RepeatError(repeat) is null ? repeat : defaults.OverdueRepeatDays);

        var configured = new List<string>();
        var problems = new List<string>();
        foreach (var (setting, key) in ConfigurationKeys)
        {
            // The windows may also be configured as a list (Reminders:Windows:0, Reminders:Windows:1, …).
            var text = configuration[key] ?? (setting == "windows" ? string.Join(',', configuration.GetSection(key).GetChildren().Select(c => c.Value)) : null);
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            string? error = null;
            switch (setting)
            {
                case "enabled":
                    if (bool.TryParse(text.Trim(), out var enabled))
                    {
                        values = values with { Enabled = enabled };
                    }
                    else
                    {
                        error = "Use true or false.";
                    }

                    break;
                case "smtp.host":
                    values = Configure(values, Host(text, out error), error, v => values with { SmtpHost = v });
                    break;
                case "smtp.port":
                    if (int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var configuredPort) && PortError(configuredPort) is null)
                    {
                        values = values with { SmtpPort = configuredPort };
                    }
                    else
                    {
                        error = PortError(0);
                    }

                    break;
                case "smtp.security":
                    if (Enum.TryParse<SmtpSecurity>(text.Trim(), ignoreCase: true, out var configuredSecurity) && Enum.IsDefined(configuredSecurity) && !int.TryParse(text, out _))
                    {
                        values = values with { SmtpSecurity = configuredSecurity };
                    }
                    else
                    {
                        error = "Use None, StartTls or Tls.";
                    }

                    break;
                case "smtp.userName":
                    values = Configure(values, OneLine(text, ColumnLengths.UserName, out error), error, v => values with { SmtpUserName = v });
                    break;
                case "smtp.password":
                    break;
                case "senderName":
                    values = Configure(values, OneLine(text, MaxSenderName, out error), error, v => values with { SenderName = v! });
                    break;
                case "senderAddress":
                    values = Configure(values, Address(text, out error), error, v => values with { SenderAddress = v });
                    break;
                case "publicBaseUrl":
                    values = Configure(values, BaseUrl(text, out error), error, v => values with { PublicBaseUrl = v });
                    break;
                case "runAt":
                    if (Time(text, out error) is { } configuredTime)
                    {
                        values = values with { RunAt = configuredTime };
                    }

                    break;
                case "windows":
                    var parts = text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                    var parsed = parts.Select(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var days) ? days : -1).ToList();
                    if (parsed.Count > 0 && SettingsService.WindowErrors(parsed, "windows").Count == 0)
                    {
                        values = values with { Windows = parsed };
                    }
                    else
                    {
                        error = "List days from longest to shortest, each from 1 to 365, for example 90,30,7.";
                    }

                    break;
                case "overdueRepeatDays":
                    if (int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var configuredRepeat) && RepeatError(configuredRepeat) is null)
                    {
                        values = values with { OverdueRepeatDays = configuredRepeat };
                    }
                    else
                    {
                        error = RepeatError(0);
                    }

                    break;
            }

            if (error is null)
            {
                configured.Add(setting);
            }
            else
            {
                problems.Add($"{key} isn’t valid, so it was ignored. {error}");
            }
        }

        // A configured password goes only to the relay configured with it: with any part of that relay left to this page,
        // an Administrator could point it at another server and have VITALS sign in there with it.
        if (configured.Contains("smtp.password") && !RelayParts.All(configured.Contains))
        {
            configured.Remove("smtp.password");
            problems.Add(ConfiguredPasswordAloneMessage);
        }

        return (values, configured, problems);
    }

    private static ReminderSettingsValues Configure(ReminderSettingsValues values, string? value, string? error, Func<string?, ReminderSettingsValues> apply) =>
        error is null && value is not null ? apply(value) : values;

    /// <summary>Checks the input (all but whether what turning reminders on needs is there); the settings the configuration sets keep their configured values.</summary>
    private static (ReminderSettingsValues Values, List<FieldError> Errors) Check(ReminderSettingsInput input, ReminderSettingsValues current, IReadOnlyList<string> configured)
    {
        var errors = new List<FieldError>();
        void Add(string path, string? error)
        {
            if (error is not null && !configured.Contains(path))
            {
                errors.Add(new FieldError(path, error));
            }
        }

        var host = Host(input.SmtpHost, out var hostError);
        Add("smtp.host", hostError);
        Add("smtp.port", PortError(input.SmtpPort));
        Add("smtp.security", Enum.IsDefined(input.SmtpSecurity) ? null : "Choose None, STARTTLS or TLS.");
        var user = OneLine(input.SmtpUserName, ColumnLengths.UserName, out var userError);
        Add("smtp.userName", userError);
        if (userError is null && (configured.Contains("smtp.userName") ? current.SmtpUserName : user) is not null
            && (configured.Contains("smtp.security") ? current.SmtpSecurity : input.SmtpSecurity) == SmtpSecurity.None)
        {
            Add(configured.Contains("smtp.userName") ? "smtp.security" : "smtp.userName", SignInNeedsTlsMessage);
        }
        if (input.Password is { Length: > 0 } password && (password.Length > MaxPassword || password.Any(char.IsControl)))
        {
            Add("smtp.password", $"Use one line of at most {MaxPassword} characters.");
        }

        var senderName = OneLine(input.SenderName, MaxSenderName, out var nameError);
        Add("senderName", nameError ?? (senderName is null ? "Enter the name emails come from, for example VITALS." : null));
        var address = Address(input.SenderAddress, out var addressError);
        Add("senderAddress", addressError);
        var url = BaseUrl(input.PublicBaseUrl, out var urlError);
        Add("publicBaseUrl", urlError);
        var runAt = Time(input.RunAt, out var timeError);
        Add("runAt", timeError);
        if (!configured.Contains("windows"))
        {
            errors.AddRange(SettingsService.WindowErrors(input.Windows, "windows"));
        }

        Add("overdueRepeatDays", RepeatError(input.OverdueRepeatDays));

        bool Has(string path) => configured.Contains(path);
        var values = new ReminderSettingsValues(
            Has("enabled") ? current.Enabled : input.Enabled,
            Has("smtp.host") ? current.SmtpHost : host,
            Has("smtp.port") ? current.SmtpPort : input.SmtpPort,
            Has("smtp.security") ? current.SmtpSecurity : input.SmtpSecurity,
            Has("smtp.userName") ? current.SmtpUserName : user,
            Has("senderName") ? current.SenderName : senderName ?? current.SenderName,
            Has("senderAddress") ? current.SenderAddress : address,
            Has("publicBaseUrl") ? current.PublicBaseUrl : url,
            Has("runAt") ? current.RunAt : runAt ?? current.RunAt,
            Has("windows") ? current.Windows : input.Windows ?? current.Windows,
            Has("overdueRepeatDays") ? current.OverdueRepeatDays : input.OverdueRepeatDays);
        return (values, errors);
    }

    /// <summary>True when the relay is another one: its host, port, security or user name differ.</summary>
    private static bool RelayChanged(ReminderSettingsValues next, ReminderSettingsValues current) =>
        !string.Equals(next.SmtpHost, current.SmtpHost, StringComparison.OrdinalIgnoreCase)
        || next.SmtpPort != current.SmtpPort
        || next.SmtpSecurity != current.SmtpSecurity
        || !string.Equals(next.SmtpUserName, current.SmtpUserName, StringComparison.Ordinal);

    /// <summary>With reminders on, the relay's host, the sender's address and the public address are needed.</summary>
    private static IEnumerable<FieldError> Required(ReminderSettingsValues values)
    {
        if (!values.Enabled)
        {
            yield break;
        }

        if (values.SmtpHost is null)
        {
            yield return new FieldError("smtp.host", RequiredToTurnOnMessage);
        }

        if (values.SenderAddress is null)
        {
            yield return new FieldError("senderAddress", RequiredToTurnOnMessage);
        }

        if (values.PublicBaseUrl is null)
        {
            yield return new FieldError("publicBaseUrl", RequiredToTurnOnMessage);
        }
    }

    private const int MaxSenderName = 100;
    private const int MaxPassword = 500;
    private const int MaxUrl = 500;

    private static string? Host(string? text, out string? error)
    {
        error = null;
        var host = text?.Trim();
        if (string.IsNullOrEmpty(host))
        {
            return null;
        }

        if (!Validators.IsHostName(host) && !Validators.IsIpAddress(host))
        {
            error = "Enter a host name or IP address, for example smtp-relay.example.org.";
        }

        return host;
    }

    private static string? PortError(int port) => port is < 1 or > 65535 ? "Use a port from 1 to 65535." : null;

    private static string? RepeatError(int days) => days is < 1 or > MaxOverdueRepeatDays ? $"Use a number of days from 1 to {MaxOverdueRepeatDays}." : null;

    private static string? OneLine(string? text, int max, out string? error)
    {
        error = null;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > max || trimmed.Any(char.IsControl))
        {
            error = $"Use one line of at most {max} characters.";
        }

        return trimmed;
    }

    private static string? Address(string? text, out string? error)
    {
        error = null;
        var address = text?.Trim();
        if (string.IsNullOrEmpty(address))
        {
            return null;
        }

        if (address.Length > ColumnLengths.Email || !Validators.IsEmail(address))
        {
            error = "Enter a valid email address.";
        }

        return address;
    }

    /// <summary>An absolute http or https address with nothing after its path (no query, no fragment, no user name), without a trailing slash.</summary>
    private static string? BaseUrl(string? text, out string? error)
    {
        error = null;
        var url = text?.Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(url))
        {
            return null;
        }

        if (url.Length > MaxUrl || url.Any(char.IsControl) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0 || url.Contains(' ', StringComparison.Ordinal))
        {
            error = "Enter the address people use to reach VITALS, for example https://vitals.example.org.";
        }

        return url;
    }

    private static TimeOnly? Time(string? text, out string? error)
    {
        error = null;
        if (TimeOnly.TryParseExact(text?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            return time;
        }

        error = "Use a time of day as HH:mm, for example 07:00.";
        return null;
    }

    private async Task<StoredReminders?> ReadStoredAsync(CancellationToken cancellationToken)
    {
        var json = await db.AppSettings.AsNoTracking().Where(s => s.Key == SettingsKey).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken);
        if (json is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<StoredReminders>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The stored password, or why it can't be read. Neither when there is none.</summary>
    private async Task<(string? Password, string? Problem)> ReadStoredPasswordAsync(CancellationToken cancellationToken)
    {
        var json = await db.AppSettings.AsNoTracking().Where(s => s.Key == PasswordKey).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken);
        if (json is null)
        {
            return (null, null);
        }

        try
        {
            var stored = JsonSerializer.Deserialize<StoredSecret>(json, Json) ?? throw new JsonException();
            return (protector.DecryptSetting(stored.ToEncrypted(), PasswordKey), null);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or CryptographicException or InvalidOperationException or ArgumentException)
        {
            return (null, "The stored password can’t be read: its key isn’t configured on this server, or it was changed in the database. Enter it again.");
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
    private sealed class StoredReminders
    {
        public bool? Enabled { get; set; }

        public string? SmtpHost { get; set; }

        public int? SmtpPort { get; set; }

        public SmtpSecurity? SmtpSecurity { get; set; }

        public string? SmtpUserName { get; set; }

        public string? SenderName { get; set; }

        public string? SenderAddress { get; set; }

        public string? PublicBaseUrl { get; set; }

        public string? RunAt { get; set; }

        public int? OverdueRepeatDays { get; set; }
    }

    /// <summary>The password as stored: its key's id and the AES-GCM parts, base64.</summary>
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
