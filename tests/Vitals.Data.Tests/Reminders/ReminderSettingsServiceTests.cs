using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Fields;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;
using Vitals.Email;

namespace Vitals.Data.Tests.Reminders;

public sealed class ReminderSettingsServiceTests : IDisposable
{
    private const string Password = "relay-pass-1";

    private static readonly SecretProtector Protector = new(SecretKeyRing.Create("k1", [("k1", SecretKeyRing.NewKey())]));

    private readonly TestDatabase _database = new();
    private readonly TestUser _user = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));

    public void Dispose() => _database.Dispose();

    private VitalsDbContext Context() => _database.CreateContext(new AuditInterceptor(_user, _clock));

    private static ReminderSettingsService Service(VitalsDbContext db, params (string Key, string Value)[] configuration) =>
        new(db, Protector, new ConfigurationBuilder().AddInMemoryCollection(configuration.Select(c => new KeyValuePair<string, string?>(c.Key, c.Value))).Build());

    private static ReminderSettingsInput On(string? password = null) => new(
        Enabled: true,
        SmtpHost: "smtp-relay.corp.riverton.example",
        SmtpPort: 587,
        SmtpSecurity: SmtpSecurity.StartTls,
        SmtpUserName: "svc-vitals-mail",
        Password: password,
        SenderName: "VITALS",
        SenderAddress: "vitals@riverton.example",
        PublicBaseUrl: "https://vitals.riverton.example/",
        RunAt: "06:30",
        Windows: [60, 14, 1],
        OverdueRepeatDays: 5);

    private async Task<ReminderSettingsSnapshot> SaveAsync(ReminderSettingsInput input, long version = 0, params (string Key, string Value)[] configuration)
    {
        await using var db = Context();
        var result = await Service(db, configuration).UpdateAsync(input, version);
        Assert.True(result.IsOk, string.Join("; ", result.Errors.Select(e => $"{e.Path}: {e.Message}")) + result.Message);
        return result.Value!;
    }

    [Fact]
    public async Task A_new_install_has_reminders_off_with_the_defaults()
    {
        await using var db = Context();

        var settings = await Service(db).GetAsync();

        Assert.Equal(ReminderSettingsValues.Defaults with { Windows = settings.Values.Windows }, settings.Values);
        Assert.Equal([90, 30, 7], settings.Values.Windows);
        Assert.Equal((false, false, 587, SmtpSecurity.StartTls, "VITALS", new TimeOnly(7, 0), 7), (settings.Values.Enabled, settings.PasswordSet, settings.Values.SmtpPort, settings.Values.SmtpSecurity, settings.Values.SenderName, settings.Values.RunAt, settings.Values.OverdueRepeatDays));
        Assert.Equal((0L, 0, 0), (settings.Version, settings.Configured.Count, settings.ConfigurationProblems.Count));
    }

    [Fact]
    public async Task Saved_settings_read_back_and_the_windows_are_the_app_wide_setting()
    {
        var saved = await SaveAsync(On(Password));

        Assert.Equal(
            new ReminderSettingsValues(true, "smtp-relay.corp.riverton.example", 587, SmtpSecurity.StartTls, "svc-vitals-mail", "VITALS", "vitals@riverton.example", "https://vitals.riverton.example", new TimeOnly(6, 30), saved.Values.Windows, 5),
            saved.Values);
        Assert.Equal([60, 14, 1], saved.Values.Windows);
        Assert.Equal((1L, true), (saved.Version, saved.PasswordSet));
        await using var db = Context();
        var appWide = await new SettingsService(db, TestServices.ReviewSchedule(db)).GetAsync();
        Assert.Equal([60, 14, 1], appWide.Values.ExpiryReminderWindows);
        Assert.Equal(1, appWide.Version);
    }

    [Fact]
    public async Task The_password_is_encrypted_at_rest_and_never_returned()
    {
        await SaveAsync(On(Password));

        await using var db = Context();
        var stored = await db.AppSettings.AsNoTracking().ToListAsync();
        Assert.DoesNotContain(stored, s => s.Value.Contains(Password, StringComparison.Ordinal));
        var row = Assert.Single(stored, s => s.Key == ReminderSettingsService.PasswordKey);
        Assert.Equal(["ciphertext", "keyId", "nonce", "tag"], JsonNode.Parse(row.Value)!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(typeof(ReminderSettingsSnapshot).GetProperties(), p => p.Name.Contains("Password", StringComparison.Ordinal) && p.PropertyType == typeof(string));
        var sending = await Service(db).SendingAsync();
        Assert.True(sending.IsOk);
        Assert.Equal(new SmtpRelay("smtp-relay.corp.riverton.example", 587, SmtpSecurity.StartTls, "svc-vitals-mail", Password), sending.Value.Relay);
        Assert.Equal((new EmailAddress("vitals@riverton.example", "VITALS"), "https://vitals.riverton.example"), (sending.Value.Sender, sending.Value.PublicBaseUrl));
    }

    [Fact]
    public async Task A_null_password_keeps_it_and_an_empty_one_removes_it()
    {
        await SaveAsync(On(Password));

        var kept = await SaveAsync(On(), 1);
        await using (var db = Context())
        {
            Assert.Equal(Password, (await Service(db).SendingAsync()).Value!.Relay.Password);
        }

        var removed = await SaveAsync(On(string.Empty), 2);

        Assert.Equal((true, false), (kept.PasswordSet, removed.PasswordSet));
        await using var read = Context();
        Assert.False(await read.AppSettings.AnyAsync(s => s.Key == ReminderSettingsService.PasswordKey));
        Assert.Null((await Service(read).SendingAsync()).Value!.Relay.Password);
    }

    [Fact]
    public async Task The_audit_log_records_only_that_the_password_changed()
    {
        await SaveAsync(On(Password));
        await SaveAsync(On("relay-pass-2"), 1);
        await SaveAsync(On(string.Empty), 2);

        await using var db = Context();
        var events = await db.AuditEvents.AsNoTracking().Where(e => e.EntityType == AuditEntityTypes.Setting).ToListAsync();
        Assert.All(events, e => Assert.DoesNotContain("relay-pass", e.Changes, StringComparison.Ordinal));
        var password = events.Where(e => e.EntityId == ReminderSettingsService.PasswordKey).ToList();
        Assert.Equal([AuditAction.Create, AuditAction.Update, AuditAction.Delete], password.Select(e => e.Action));
        Assert.Equal(
            [
                """{"key":{"new":"Reminders:SmtpPassword"},"password":{"redacted":true}}""",
                """{"password":{"redacted":true}}""",
                """{"key":{"old":"Reminders:SmtpPassword"},"password":{"redacted":true}}""",
            ],
            password.Select(e => e.Changes));
        Assert.Contains(events, e => e.EntityId == ReminderSettingsService.SettingsKey && e.Changes.Contains("smtp-relay.corp.riverton.example", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Turning_reminders_on_needs_the_relay_the_sender_and_the_public_address()
    {
        await using var db = Context();

        var result = await Service(db).UpdateAsync(On() with { SmtpHost = " ", SenderAddress = null, PublicBaseUrl = "" }, 0);

        Assert.Equal(
            [
                new FieldError("smtp.host", ReminderSettingsService.RequiredToTurnOnMessage),
                new FieldError("senderAddress", ReminderSettingsService.RequiredToTurnOnMessage),
                new FieldError("publicBaseUrl", ReminderSettingsService.RequiredToTurnOnMessage),
            ],
            result.Errors);
        Assert.True((await Service(db).UpdateAsync(On() with { Enabled = false, SmtpHost = null, SenderAddress = null, PublicBaseUrl = null }, 0)).IsOk);
    }

    public static TheoryData<string, ReminderSettingsInput, string> BadInputs() => new()
    {
        { "smtp.host", On() with { SmtpHost = "smtp relay" }, "Enter a host name or IP address, for example smtp-relay.example.org." },
        { "smtp.port", On() with { SmtpPort = 0 }, "Use a port from 1 to 65535." },
        { "smtp.port", On() with { SmtpPort = 65536 }, "Use a port from 1 to 65535." },
        { "smtp.security", On() with { SmtpSecurity = (SmtpSecurity)7 }, "Choose None, STARTTLS or TLS." },
        { "smtp.userName", On() with { SmtpUserName = "svc\nvitals" }, "Use one line of at most 200 characters." },
        { "smtp.userName", On() with { SmtpSecurity = SmtpSecurity.None }, ReminderSettingsService.SignInNeedsTlsMessage },
        { "smtp.password", On("pass\r\nword"), "Use one line of at most 500 characters." },
        { "senderName", On() with { SenderName = " " }, "Enter the name emails come from, for example VITALS." },
        { "senderName", On() with { SenderName = "VITALS\r\nBcc: evil@attacker.example" }, "Use one line of at most 100 characters." },
        { "senderAddress", On() with { SenderAddress = "VITALS <vitals@riverton.example>" }, "Enter a valid email address." },
        { "publicBaseUrl", On() with { PublicBaseUrl = "javascript:alert(1)" }, "Enter the address people use to reach VITALS, for example https://vitals.example.org." },
        { "publicBaseUrl", On() with { PublicBaseUrl = "https://vitals.riverton.example/?next=evil" }, "Enter the address people use to reach VITALS, for example https://vitals.example.org." },
        { "publicBaseUrl", On() with { PublicBaseUrl = "https://user:pass@vitals.riverton.example" }, "Enter the address people use to reach VITALS, for example https://vitals.example.org." },
        { "publicBaseUrl", On() with { PublicBaseUrl = "ftp://vitals.riverton.example" }, "Enter the address people use to reach VITALS, for example https://vitals.example.org." },
        { "runAt", On() with { RunAt = "25:00" }, "Use a time of day as HH:mm, for example 07:00." },
        { "runAt", On() with { RunAt = "7am" }, "Use a time of day as HH:mm, for example 07:00." },
        { "windows", On() with { Windows = [] }, "Add at least one reminder window." },
        { "windows[1]", On() with { Windows = [30, 30] }, "This window is already in the list." },
        { "windows", On() with { Windows = [7, 30] }, "List the windows from longest to shortest, for example 90, 30, 7." },
        { "overdueRepeatDays", On() with { OverdueRepeatDays = 0 }, "Use a number of days from 1 to 90." },
        { "overdueRepeatDays", On() with { OverdueRepeatDays = 91 }, "Use a number of days from 1 to 90." },
    };

    [Theory]
    [MemberData(nameof(BadInputs))]
    public async Task Each_setting_keeps_its_rules(string path, ReminderSettingsInput input, string message)
    {
        await using var db = Context();

        var result = await Service(db).UpdateAsync(input, 0);

        Assert.Equal(new FieldError(path, message), Assert.Single(result.Errors));
        Assert.Empty(await db.AppSettings.ToListAsync());
    }

    [Fact]
    public async Task A_stale_version_is_a_conflict()
    {
        await SaveAsync(On(Password));

        await using var db = Context();
        var result = await Service(db).UpdateAsync(On() with { SenderName = "Riverton VITALS" }, 0);

        Assert.Equal((OperationStatus.Conflict, 1L), (result.Status, result.CurrentVersion));
        Assert.Equal("VITALS", (await Service(db).GetAsync()).Values.SenderName);
    }

    [Fact]
    public async Task Configuration_wins_and_its_settings_cant_be_changed_here()
    {
        (string, string)[] configuration =
        [
            ("Reminders:Smtp:Host", "relay.config.riverton.example"),
            ("Reminders:Smtp:Port", "465"),
            ("Reminders:Smtp:Security", "tls"),
            ("Reminders:Smtp:UserName", "svc-config"),
            ("Reminders:Smtp:Password", "configured-pass-3"),
            ("Reminders:PublicBaseUrl", "https://vitals.config.riverton.example"),
            ("Reminders:Windows", "45, 10"),
        ];

        var saved = await SaveAsync(On(Password), 0, configuration);

        Assert.Equal(["smtp.host", "smtp.port", "smtp.security", "smtp.userName", "smtp.password", "publicBaseUrl", "windows"], saved.Configured);
        Assert.Equal(("relay.config.riverton.example", 465, SmtpSecurity.Tls, "https://vitals.config.riverton.example"), (saved.Values.SmtpHost, saved.Values.SmtpPort, saved.Values.SmtpSecurity, saved.Values.PublicBaseUrl));
        Assert.Equal([45, 10], saved.Values.Windows);
        Assert.Equal(("svc-config", "VITALS", new TimeOnly(6, 30), true), (saved.Values.SmtpUserName, saved.Values.SenderName, saved.Values.RunAt, saved.PasswordSet));
        await using var db = Context();
        var stored = JsonNode.Parse((await db.AppSettings.SingleAsync(s => s.Key == ReminderSettingsService.SettingsKey)).Value)!;
        Assert.Null(stored["smtpHost"]);
        Assert.False(await db.AppSettings.AnyAsync(s => s.Key == ReminderSettingsService.PasswordKey || s.Key == SettingsService.ExpiryReminderWindowsKey));
        Assert.Equal("configured-pass-3", (await Service(db, configuration).SendingAsync()).Value!.Relay.Password);

        // Without the configuration, what was saved here applies.
        var unconfigured = await Service(db).GetAsync();
        Assert.Equal((null, 587, false), (unconfigured.Values.SmtpHost, unconfigured.Values.SmtpPort, unconfigured.PasswordSet));
    }

    [Fact]
    public async Task A_configured_password_goes_only_to_the_relay_configured_with_it()
    {
        await using var db = Context();
        (string, string)[] configuration = [("Reminders:Smtp:Host", "relay.config.riverton.example"), ("Reminders:Smtp:Password", "configured-pass-3")];

        var settings = await Service(db, configuration).GetAsync();
        var test = await Service(db, configuration).SendingAsync(On("typed-pass-4") with { SmtpHost = "relay.attacker.example", SmtpUserName = "someone" });
        var untyped = await Service(db, configuration).SendingAsync(On() with { SmtpUserName = "someone" });

        Assert.Equal(["smtp.host"], settings.Configured);
        Assert.False(settings.PasswordSet);
        Assert.Equal([ReminderSettingsService.ConfiguredPasswordAloneMessage], settings.ConfigurationProblems);
        Assert.Equal(new SmtpRelay("relay.config.riverton.example", 587, SmtpSecurity.StartTls, "someone", "typed-pass-4"), test.Value!.Relay);
        Assert.Equal(new FieldError("smtp.password", ReminderSettingsService.RelayChangedMessage), Assert.Single(untyped.Errors));
    }

    [Fact]
    public async Task A_configured_value_that_breaks_the_rules_is_ignored_and_said_so()
    {
        await using var db = Context();

        var settings = await Service(db, ("Reminders:Smtp:Port", "lots"), ("Reminders:Enabled", "yes"), ("Reminders:RunAt", "7")).GetAsync();

        Assert.Empty(settings.Configured);
        Assert.Equal((587, false, new TimeOnly(7, 0)), (settings.Values.SmtpPort, settings.Values.Enabled, settings.Values.RunAt));
        Assert.Equal(
            [
                "Reminders:Enabled isn’t valid, so it was ignored. Use true or false.",
                "Reminders:Smtp:Port isn’t valid, so it was ignored. Use a port from 1 to 65535.",
                "Reminders:RunAt isn’t valid, so it was ignored. Use a time of day as HH:mm, for example 07:00.",
            ],
            settings.ConfigurationProblems);
    }

    [Fact]
    public async Task A_test_uses_the_page_s_values_saved_or_not()
    {
        await SaveAsync(On(Password));
        await using var db = Context();

        var typed = await Service(db).SendingAsync(On("typed-pass-4") with { SmtpHost = "smtp2.riverton.example", Enabled = false });
        var keep = await Service(db).SendingAsync(On());
        var incomplete = await Service(db).SendingAsync(On() with { Enabled = false, SenderAddress = null });

        Assert.Equal(new SmtpRelay("smtp2.riverton.example", 587, SmtpSecurity.StartTls, "svc-vitals-mail", "typed-pass-4"), typed.Value!.Relay);
        Assert.Equal(Password, keep.Value!.Relay.Password);
        Assert.Equal(new FieldError("senderAddress", ReminderSettingsService.RequiredToTurnOnMessage), Assert.Single(incomplete.Errors));
    }

    [Fact]
    public async Task A_password_that_cant_be_read_is_asked_for_again()
    {
        await SaveAsync(On(Password));
        await using var db = Context();
        var row = await db.AppSettings.SingleAsync(s => s.Key == ReminderSettingsService.PasswordKey);
        var stored = JsonNode.Parse(row.Value)!;
        stored["ciphertext"] = Convert.ToBase64String(Protector.Encrypt(Password, Guid.CreateVersion7(), Guid.CreateVersion7()).Ciphertext);
        row.Value = stored.ToJsonString();
        await db.SaveChangesAsync();

        var sending = await Service(db).SendingAsync();

        Assert.Equal("smtp.password", Assert.Single(sending.Errors).Path);
        Assert.StartsWith("The stored password can’t be read", sending.Errors[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_saved_password_goes_only_to_the_relay_it_was_saved_for()
    {
        await SaveAsync(On(Password));
        await using var db = Context();
        var elsewhere = On() with { SmtpHost = "relay.attacker.example" };

        var test = await Service(db).SendingAsync(elsewhere);
        var save = await Service(db).UpdateAsync(elsewhere, 1);
        var otherUser = await Service(db).SendingAsync(On() with { SmtpUserName = "someone-else" });
        var typed = await Service(db).SendingAsync(elsewhere with { Password = "relay-pass-9" });
        var removed = await Service(db).UpdateAsync(elsewhere with { Password = string.Empty }, 1);

        Assert.Equal(new FieldError("smtp.password", ReminderSettingsService.RelayChangedMessage), Assert.Single(test.Errors));
        Assert.Equal(new FieldError("smtp.password", ReminderSettingsService.RelayChangedMessage), Assert.Single(save.Errors));
        Assert.Equal("smtp.password", Assert.Single(otherUser.Errors).Path);
        Assert.Equal("relay-pass-9", typed.Value!.Relay.Password);
        Assert.True(removed.IsOk);
        Assert.False(removed.Value!.PasswordSet);
    }

    [Fact]
    public async Task Signing_in_over_plain_text_is_never_done_even_when_configured()
    {
        await using var db = Context();

        var sending = await Service(db, ("Reminders:Smtp:Host", "relay.riverton.example"), ("Reminders:Smtp:Security", "None"), ("Reminders:Smtp:UserName", "svc-vitals-mail"), ("Reminders:SenderAddress", "vitals@riverton.example"), ("Reminders:PublicBaseUrl", "https://vitals.riverton.example")).SendingAsync();
        var saving = await Service(db, ("Reminders:Smtp:UserName", "svc-vitals-mail")).UpdateAsync(On() with { SmtpSecurity = SmtpSecurity.None }, 0);

        Assert.Equal(new FieldError("smtp.userName", ReminderSettingsService.SignInNeedsTlsMessage), Assert.Single(sending.Errors));
        Assert.Equal(new FieldError("smtp.security", ReminderSettingsService.SignInNeedsTlsMessage), Assert.Single(saving.Errors));
    }

    [Fact]
    public async Task The_windows_can_be_configured_as_a_list()
    {
        await using var db = Context();

        var settings = await Service(db, ("Reminders:Windows:0", "60"), ("Reminders:Windows:1", "14")).GetAsync();

        Assert.Equal(["windows"], settings.Configured);
        Assert.Equal([60, 14], settings.Values.Windows);
    }

    [Fact]
    public async Task A_save_from_before_the_windows_changed_on_the_settings_page_is_a_conflict()
    {
        await using (var db = Context())
        {
            Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(365, [60, 14]), 0)).IsOk);
        }

        await using var read = Context();
        var stale = await Service(read).UpdateAsync(On() with { Windows = [90, 30, 7] }, 0);

        Assert.Equal(OperationStatus.Conflict, stale.Status);
        var settings = await Service(read).GetAsync();
        Assert.Equal([60, 14], settings.Values.Windows);
        Assert.Equal(1, settings.Version);
    }

    [Fact]
    public void What_is_saved_never_shows_the_password_as_text()
    {
        Assert.DoesNotContain(Password, On(Password).ToString(), StringComparison.Ordinal);
        Assert.Contains("Password = (replaced)", On(Password).ToString(), StringComparison.Ordinal);
    }
}
