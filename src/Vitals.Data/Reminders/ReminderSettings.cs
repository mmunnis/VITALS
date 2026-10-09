using Vitals.Email;

namespace Vitals.Data.Reminders;

/// <summary>
/// How reminders are sent (sub-project 5 spec 3 "5b"): on or off, the mail relay (its host, port and security, and an
/// optional user name; the password is kept apart and never shown), the sender, the address people use to reach VITALS
/// (every link in an email starts with it; a general setting since the admin screens, read here, never saved here), the
/// time of the daily run (the server's local time), the windows (days
/// before a date) and how often an overdue review is reminded again. <see cref="Defaults"/> is what a new install has:
/// off, port 587 with STARTTLS, "VITALS", 07:00, 90, 30 and 7 days, every 7 days.
/// </summary>
public sealed record ReminderSettingsValues(
    bool Enabled,
    string? SmtpHost,
    int SmtpPort,
    SmtpSecurity SmtpSecurity,
    string? SmtpUserName,
    string SenderName,
    string? SenderAddress,
    string? PublicBaseUrl,
    TimeOnly RunAt,
    IReadOnlyList<int> Windows,
    int OverdueRepeatDays)
{
    public static ReminderSettingsValues Defaults { get; } = new(false, null, 587, SmtpSecurity.StartTls, null, "VITALS", null, null, new TimeOnly(7, 0), [90, 30, 7], 7);
}

/// <summary>
/// The settings in force with their version: <see cref="PasswordSet"/> says whether the relay has a password (never what
/// it is); <see cref="Configured"/> names the settings the server's configuration sets (<c>Reminders:*</c>), which win
/// over what is stored and can't be changed here; <see cref="ConfigurationProblems"/> says which configured values were
/// ignored because they break the rules.
/// </summary>
public sealed record ReminderSettingsSnapshot(
    ReminderSettingsValues Values,
    bool PasswordSet,
    IReadOnlyList<string> Configured,
    IReadOnlyList<string> ConfigurationProblems,
    long Version);

/// <summary>
/// What an Administrator saves (or tries with "Send a test email"). <see cref="Password"/> is null to keep the stored
/// password, empty to remove it, and anything else to replace it. Settings the configuration sets are ignored.
/// </summary>
public sealed record ReminderSettingsInput(
    bool Enabled,
    string? SmtpHost,
    int SmtpPort,
    SmtpSecurity SmtpSecurity,
    string? SmtpUserName,
    string? Password,
    string? SenderName,
    string? SenderAddress,
    string? RunAt,
    IReadOnlyList<int>? Windows,
    int OverdueRepeatDays)
{
    /// <summary>Every setting but the password, which says only whether it is kept, removed or replaced.</summary>
    public override string ToString() =>
        $"ReminderSettingsInput {{ Enabled = {Enabled}, SmtpHost = {SmtpHost}, SmtpPort = {SmtpPort}, SmtpSecurity = {SmtpSecurity}, SmtpUserName = {SmtpUserName}, "
        + $"Password = {(Password is null ? "(kept)" : Password.Length == 0 ? "(removed)" : "(replaced)")}, SenderName = {SenderName}, SenderAddress = {SenderAddress}, "
        + $"RunAt = {RunAt}, Windows = {(Windows is null ? null : string.Join(", ", Windows))}, OverdueRepeatDays = {OverdueRepeatDays} }}";
}

/// <summary>Everything sending needs: the relay (with its password), the sender, and the base of every link.</summary>
public sealed record ReminderSending(SmtpRelay Relay, EmailAddress Sender, string PublicBaseUrl);
