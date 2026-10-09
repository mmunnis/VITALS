using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Fields;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Settings;

/// <summary>The organization's name and the public address (the admin screens spec, 3.4 and 3.7).</summary>
public sealed class OrganizationSettingsTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly TestUser _user = new("Marcus Lee");
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));

    public void Dispose() => _database.Dispose();

    private VitalsDbContext Context() => _database.CreateContext(new AuditInterceptor(_user, _clock));

    private static SettingsService Service(VitalsDbContext db, params (string Key, string Value)[] configuration) =>
        new(db, TestServices.ReviewSchedule(db), Configuration(configuration));

    private static IConfiguration Configuration((string Key, string Value)[] settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value))).Build();

    [Fact]
    public async Task The_name_and_the_public_address_are_saved_trimmed_and_read_back()
    {
        await using (var db = Context())
        {
            var result = await Service(db).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], "  Riverton County IT ", "HTTPS://Vitals.Riverton.example/"), 0);
            Assert.True(result.IsOk, string.Join("; ", result.Errors.Select(e => e.Message)));
        }

        await using var read = Context();
        var settings = await Service(read).GetAsync();
        Assert.Equal(("Riverton County IT", "https://vitals.riverton.example", false), (settings.Values.OrganizationName, settings.Values.PublicAddress, settings.PublicAddressConfigured));
        Assert.Equal("Riverton County IT", await SettingsService.OrganizationNameAsync(read));
        var audited = await read.AuditEvents.Where(e => e.EntityType == AuditEntityTypes.Setting).Select(e => e.EntityId).ToListAsync();
        Assert.Contains(SettingsService.OrganizationNameKey, audited);
        Assert.Contains(SettingsService.PublicAddressKey, audited);
    }

    [Fact]
    public async Task Leaving_the_name_or_the_address_empty_removes_it()
    {
        await using (var db = Context())
        {
            Assert.True((await Service(db).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], "Riverton County IT", "https://vitals.riverton.example"), 0)).IsOk);
            Assert.True((await Service(db).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], " ", null), 1)).IsOk);
        }

        await using var read = Context();
        var settings = await Service(read).GetAsync();
        Assert.Equal((null, null), (settings.Values.OrganizationName, settings.Values.PublicAddress));
        Assert.False(await read.AppSettings.AnyAsync(s => s.Key == SettingsService.OrganizationNameKey || s.Key == SettingsService.PublicAddressKey));
    }

    public static TheoryData<string?, string?, string, string> BadValues() => new()
    {
        { new string('x', 81), null, "organizationName", "Use one line of at most 80 characters." },
        { "Riverton\nCounty IT", null, "organizationName", "Use one line of at most 80 characters." },
        { "Riverton‮County IT", null, "organizationName", "Use one line of at most 80 characters." },
        { null, "vitals.riverton.example/vitals", "publicAddress", SettingsService.NotAnAddressMessage },
        { null, "javascript:alert(1)", "publicAddress", SettingsService.NotAnAddressMessage },
        { null, "ftp://vitals.riverton.example", "publicAddress", SettingsService.NotAnAddressMessage },
        { null, "https://vitals.riverton.example/vitals", "publicAddress", SettingsService.AddressWithPathMessage },
        { null, "https://vitals.riverton.example/?next=evil", "publicAddress", SettingsService.AddressWithPathMessage },
        { null, "https://vitals.riverton.example/#top", "publicAddress", SettingsService.AddressWithPathMessage },
        { null, "https://user:pass@vitals.riverton.example", "publicAddress", SettingsService.AddressWithPathMessage },
    };

    [Theory]
    [MemberData(nameof(BadValues))]
    public async Task The_name_is_one_line_and_the_address_a_bare_origin(string? name, string? address, string path, string message)
    {
        await using var db = Context();

        var result = await Service(db).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], name, address), 0);

        Assert.Equal(new FieldError(path, message), Assert.Single(result.Errors));
        Assert.Empty(await db.AppSettings.ToListAsync());
    }

    [Fact]
    public async Task Plain_http_and_a_port_are_accepted()
    {
        await using var db = Context();

        var result = await Service(db).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], null, "http://vitals-test:8080"), 0);

        Assert.Equal("http://vitals-test:8080", result.Value!.Values.PublicAddress);
    }

    [Fact]
    public async Task While_reminders_are_on_the_public_address_cant_be_emptied()
    {
        await using var db = Context();
        Assert.True((await Service(db).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], null, "https://vitals.riverton.example"), 0)).IsOk);
        db.AppSettings.Add(new AppSettingEntity { Key = ReminderSettingsService.SettingsKey, Value = """{"enabled":true}""" });
        await db.SaveChangesAsync();

        var result = await Service(db).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], null, ""), 1);

        Assert.Equal(new FieldError("publicAddress", SettingsService.AddressNeededMessage), Assert.Single(result.Errors));
    }

    [Theory]
    [InlineData("PublicAddress")]
    [InlineData("Reminders:PublicBaseUrl")]
    public async Task A_configured_public_address_wins_and_a_save_keeps_the_stored_one(string key)
    {
        await using (var db = Context())
        {
            Assert.True((await Service(db).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], null, "https://stored.riverton.example"), 0)).IsOk);
            var saved = await Service(db, (key, "https://vitals.config.riverton.example/")).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], "Riverton County IT", "https://ignored.riverton.example"), 1);
            Assert.Equal(("https://vitals.config.riverton.example", true), (saved.Value!.Values.PublicAddress, saved.Value.PublicAddressConfigured));
        }

        await using var read = Context();
        Assert.Equal("https://stored.riverton.example", (await Service(read).GetAsync()).Values.PublicAddress);
        Assert.Equal(("https://vitals.config.riverton.example", true), await SettingsService.PublicAddressAsync(read, Configuration([(key, "https://vitals.config.riverton.example")])));
    }

    [Fact]
    public async Task The_public_address_moves_from_the_reminder_settings_once()
    {
        await using (var db = Context())
        {
            db.AppSettings.Add(new AppSettingEntity { Key = ReminderSettingsService.SettingsKey, Value = """{"enabled":true,"smtpHost":"relay.riverton.example","publicBaseUrl":"https://vitals.riverton.example/vitals"}""" });
            await db.SaveChangesAsync();
        }

        await using (var db = Context())
        {
            Assert.True(await SettingsService.MovePublicAddressAsync(db, NullLogger.Instance));
            Assert.False(await SettingsService.MovePublicAddressAsync(db, NullLogger.Instance));
        }

        await using var read = Context();
        Assert.Equal("https://vitals.riverton.example", (await Service(read).GetAsync()).Values.PublicAddress);
        var reminders = JsonNode.Parse((await read.AppSettings.SingleAsync(s => s.Key == ReminderSettingsService.SettingsKey)).Value)!.AsObject();
        Assert.Equal(["enabled", "smtpHost"], reminders.Select(p => p.Key));
        Assert.Equal("https://vitals.riverton.example", (await new ReminderSettingsService(read, new SecretProtector(SecretKeyRing.Create("k1", [("k1", SecretKeyRing.NewKey())])), Configuration([])).GetAsync()).Values.PublicBaseUrl);
    }

    [Fact]
    public async Task A_moved_address_never_replaces_one_already_in_settings()
    {
        await using (var db = Context())
        {
            Assert.True((await Service(db).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], null, "https://new.riverton.example"), 0)).IsOk);
            db.AppSettings.Add(new AppSettingEntity { Key = ReminderSettingsService.SettingsKey, Value = """{"publicBaseUrl":"https://old.riverton.example"}""" });
            await db.SaveChangesAsync();
            Assert.True(await SettingsService.MovePublicAddressAsync(db, NullLogger.Instance));
        }

        await using var read = Context();
        Assert.Equal("https://new.riverton.example", (await Service(read).GetAsync()).Values.PublicAddress);
        Assert.Equal("{}", (await read.AppSettings.SingleAsync(s => s.Key == ReminderSettingsService.SettingsKey)).Value);
    }

    [Fact]
    public async Task An_export_theme_without_an_organization_uses_the_settings_name()
    {
        await using var db = Context();
        var theme = new ExportThemeService(db, new DatabaseAttachmentStore(db), _clock, _user, NullLogger<ExportThemeService>.Instance);
        var before = (await theme.GetAsync()).Theme.OrganizationName;
        Assert.True((await Service(db).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], "Riverton County IT", null), 0)).IsOk);

        Assert.Null(before);
        Assert.Null((await theme.GetAsync()).Theme.OrganizationName);
        Assert.Equal("Riverton County IT", (await theme.LoadAsync()).Theme.OrganizationName);
        var saved = await theme.UpdateAsync(new ExportThemeInput("Riverton IT Services", null, "#111B27", "Barlow Condensed", "Public Sans", null, "letter"), 0);
        Assert.True(saved.IsOk);
        Assert.Equal("Riverton IT Services", (await theme.GetAsync()).Theme.OrganizationName);
        Assert.Equal("Riverton IT Services", (await theme.LoadAsync()).Theme.OrganizationName);
    }

    [Theory]
    [InlineData("https://vitals.riverton.example/vitals", "https://vitals.riverton.example")]
    [InlineData("https://vitals.riverton.example/?token=abc", "https://vitals.riverton.example")]
    [InlineData("https://svc:secret@vitals.riverton.example", null)]
    [InlineData("vitals.riverton.example", null)]
    public async Task A_moved_address_keeps_only_its_origin_or_doesnt_move(string old, string? moved)
    {
        await using (var db = Context())
        {
            db.AppSettings.Add(new AppSettingEntity { Key = ReminderSettingsService.SettingsKey, Value = new JsonObject { ["publicBaseUrl"] = old }.ToJsonString() });
            await db.SaveChangesAsync();
            Assert.True(await SettingsService.MovePublicAddressAsync(db, NullLogger.Instance));
        }

        await using var read = Context();
        Assert.Equal(moved, (await Service(read).GetAsync()).Values.PublicAddress);
        Assert.DoesNotContain(read.AppSettings, s => s.Value.Contains("secret", StringComparison.Ordinal) || s.Value.Contains("token", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("HTTPS://Vitals.Riverton.example/", "https://vitals.riverton.example")]
    [InlineData("https://vitals.riverton.example:443", "https://vitals.riverton.example")]
    [InlineData("https://vitals.riverton.example:8443/", "https://vitals.riverton.example:8443")]
    [InlineData(" http://vitals-test ", "http://vitals-test")]
    public void An_address_is_stored_as_its_origin(string typed, string stored)
    {
        Assert.Equal(stored, SettingsService.Address(typed, out var error));
        Assert.Null(error);
    }

    [Theory]
    [InlineData("https://vitals.riverton.example\\@evil.example")]
    [InlineData("https://vitals.riverton.example?")]
    [InlineData("https://vitals.riverton.example#")]
    public void Anything_after_the_host_is_refused(string typed)
    {
        Assert.Null(SettingsService.Address(typed, out var error));
        Assert.NotNull(error);
    }
}
