using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Fields;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;
using Vitals.Data.Users;

namespace Vitals.Data.Tests.Settings;

public sealed class SignInSettingsServiceTests : IDisposable
{
    private const string Tenant = "4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94";
    private const string Client = "5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b";
    private const string Group = "3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0";
    private const string Secret = "abc8Q~not-a-real-secret";

    private static readonly SecretProtector Protector = new(SecretKeyRing.Create("k1", [("k1", SecretKeyRing.NewKey())]));

    private readonly TestDatabase _database = new();
    private readonly TestUser _user = new("Marcus Lee");
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));

    public void Dispose() => _database.Dispose();

    private VitalsDbContext Context() => _database.CreateContext(new AuditInterceptor(_user, _clock));

    private static SignInSettingsService Service(VitalsDbContext db, params (string Key, string Value)[] configuration) =>
        new(db, Protector, new ConfigurationBuilder().AddInMemoryCollection(configuration.Select(c => new KeyValuePair<string, string?>(c.Key, c.Value))).Build());

    private static SignInSettingsInput Hybrid(string? secret = Secret) =>
        new(AuthMode.Hybrid, Tenant, "Riverton County", Client, secret, [new AllowedGroupInput(Group.ToUpperInvariant(), "IT staff (all)")]);

    private async Task<SignInSettingsSnapshot> SaveAsync(SignInSettingsInput input, long version = 0, params (string Key, string Value)[] configuration)
    {
        await using var db = Context();
        var result = await Service(db, configuration).UpdateAsync(input, version);
        Assert.True(result.IsOk, string.Join("; ", result.Errors.Select(e => $"{e.Path}: {e.Message}")) + result.Message);
        return result.Value!;
    }

    private async Task<OperationResult<SignInSettingsSnapshot>> TryAsync(SignInSettingsInput input, long version = 0, params (string Key, string Value)[] configuration)
    {
        await using var db = Context();
        return await Service(db, configuration).UpdateAsync(input, version);
    }

    /// <summary>An active Administrator, linked to Microsoft or not.</summary>
    private async Task AdministratorAsync(bool linked, bool active = true)
    {
        await using var db = Context();
        var role = await db.Roles.SingleOrDefaultAsync(r => r.NormalizedName == "ADMINISTRATOR") ?? db.Roles.Add(new IdentityRole<Guid>("Administrator") { Id = Guid.CreateVersion7(), NormalizedName = "ADMINISTRATOR" }).Entity;
        var user = new VitalsUser($"admin-{Guid.NewGuid():N}"[..20]) { DisplayName = "Sam Whitaker", IsActive = active };
        db.Users.Add(user);
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id });
        if (linked)
        {
            db.UserLogins.Add(new IdentityUserLogin<Guid> { UserId = user.Id, LoginProvider = MicrosoftLogins.Provider, ProviderKey = MicrosoftLogins.Key(Tenant, Guid.NewGuid().ToString()), ProviderDisplayName = "sam@riverton.example" });
        }

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task A_new_install_signs_in_with_passwords_only()
    {
        await using var db = Context();

        var settings = await Service(db).GetAsync();

        Assert.Equal(SignInSettingsValues.Defaults with { AllowedGroups = settings.Values.AllowedGroups }, settings.Values);
        Assert.Empty(settings.Values.AllowedGroups);
        Assert.Equal((false, false, 0L, 0, 0), (settings.SecretSet, settings.MicrosoftReady, settings.Version, settings.Configured.Count, settings.ConfigurationProblems.Count));
    }

    [Fact]
    public async Task Saved_settings_read_back_with_the_secret_set_but_never_shown()
    {
        var saved = await SaveAsync(Hybrid());

        Assert.Equal(new SignInSettingsValues(AuthMode.Hybrid, Tenant, "Riverton County", Client, saved.Values.AllowedGroups, SignInSettingsValues.MicrosoftInstance), saved.Values);
        Assert.Equal([new AllowedGroup(Group, "IT staff (all)")], saved.Values.AllowedGroups);
        Assert.Equal((1L, true, true), (saved.Version, saved.SecretSet, saved.MicrosoftReady));
        Assert.Equal((TestData.Now, _user.UserId, "Marcus Lee"), (saved.SecretChanged!.At, saved.SecretChanged.ById, saved.SecretChanged.ByName));
        await using var db = Context();
        var rows = await db.AppSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value);
        Assert.DoesNotContain(Secret, rows[SignInSettingsService.SecretKey], StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, rows[SignInSettingsService.SettingsKey], StringComparison.Ordinal);
        Assert.Equal(Secret, (await Service(db).StateAsync()).ClientSecret);
    }

    [Fact]
    public async Task The_audit_log_records_the_settings_and_only_that_the_secret_changed()
    {
        await SaveAsync(Hybrid());
        await SaveAsync(Hybrid("another-secret-value"), 1);

        await using var db = Context();
        var events = await db.AuditEvents.AsNoTracking().Where(e => e.EntityType == AuditEntityTypes.Setting).OrderBy(e => e.At).ThenBy(e => e.Id).ToListAsync();
        Assert.All(events, e => Assert.DoesNotContain("secret-value", e.Changes, StringComparison.Ordinal));
        Assert.All(events, e => Assert.DoesNotContain(Secret, e.Changes, StringComparison.Ordinal));
        var secretEvents = events.Where(e => e.EntityId == SignInSettingsService.SecretKey).ToList();
        Assert.Equal(2, secretEvents.Count);
        Assert.Equal(["""{"key":{"new":"SignIn:ClientSecret"},"clientSecret":{"redacted":true}}""", """{"clientSecret":{"redacted":true}}"""], secretEvents.Select(e => e.Changes));
        var settings = Assert.Single(events, e => e.EntityId == SignInSettingsService.SettingsKey);
        var stored = JsonNode.Parse(JsonNode.Parse(settings.Changes)!["value"]!["new"]!.GetValue<string>())!;
        Assert.Equal(("Hybrid", Tenant), (stored["mode"]!.GetValue<string>(), stored["tenantId"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Null_keeps_the_secret_and_a_new_value_replaces_it()
    {
        await SaveAsync(Hybrid());
        await SaveAsync(Hybrid(secret: null) with { TenantName = "Riverton" }, 1);
        await using (var db = Context())
        {
            Assert.Equal(Secret, (await Service(db).StateAsync()).ClientSecret);
        }

        await SaveAsync(Hybrid(" new-secret "), 2);

        await using var after = Context();
        Assert.Equal("new-secret", (await Service(after).StateAsync()).ClientSecret);
    }

    [Fact]
    public async Task Hybrid_and_sso_need_the_tenant_the_client_id_and_a_secret()
    {
        var result = await TryAsync(new SignInSettingsInput(AuthMode.Hybrid, null, null, null, null, []));

        Assert.False(result.IsOk);
        Assert.Equal(
            [("tenantId", SignInSettingsService.RequiredMessage), ("clientId", SignInSettingsService.RequiredMessage), ("clientSecret", SignInSettingsService.RequiredMessage)],
            result.Errors.Select(e => (e.Path, e.Message)));
    }

    [Fact]
    public async Task Local_saves_without_microsoft_and_keeps_what_was_typed()
    {
        var saved = await SaveAsync(new SignInSettingsInput(AuthMode.Local, Tenant, null, null, null, null));

        Assert.Equal((AuthMode.Local, Tenant, (string?)null, false), (saved.Values.Mode, saved.Values.TenantId, saved.Values.ClientId, saved.MicrosoftReady));
    }

    [Fact]
    public async Task Ids_and_groups_are_checked()
    {
        var result = await TryAsync(new SignInSettingsInput(
            AuthMode.Local,
            "Riverton County",
            new string('n', 101),
            "5b7e2c91-0d4a-4f6b-8e13",
            "  ",
            [new AllowedGroupInput("", null), new AllowedGroupInput("IT Operations on-call", null), new AllowedGroupInput("3f2a9c1e-7b44-4d0e-9a51", null), new AllowedGroupInput(Group, null), new AllowedGroupInput(Group.ToUpperInvariant(), "Again")]));

        Assert.Equal(
            [
                ("tenantId", "Use the ID as Entra shows it: 36 letters, numbers and dashes, like 4d1c7a2e-9b3f-…"),
                ("tenantName", "Use one line of at most 100 characters."),
                ("clientId", "Use the ID as Entra shows it: 36 letters, numbers and dashes, like 5b7e2c91-0d4a-…"),
                ("clientSecret", "Paste the secret’s value, or keep the current one."),
                ("allowedGroups[0].id", SignInSettingsService.GroupIdMissingMessage),
                ("allowedGroups[1].id", SignInSettingsService.GroupNameNotIdMessage),
                ("allowedGroups[2].id", SignInSettingsService.GroupIdShapeMessage),
                ("allowedGroups[4].id", SignInSettingsService.GroupTwiceMessage),
            ],
            result.Errors.Select(e => (e.Path, e.Message)));
    }

    [Fact]
    public async Task A_saved_secret_only_goes_to_the_app_it_was_saved_for()
    {
        await SaveAsync(Hybrid());

        var result = await TryAsync(Hybrid(secret: null) with { ClientId = "0d5b7f13-c4e8-4a92-8f61-3b2e9a7c05d4" }, 1);

        Assert.Equal(("clientSecret", SignInSettingsService.AppChangedMessage), (Assert.Single(result.Errors).Path, result.Errors[0].Message));
    }

    [Fact]
    public async Task Sso_only_is_refused_until_an_active_administrator_has_a_microsoft_link()
    {
        await SaveAsync(Hybrid());
        await AdministratorAsync(linked: false);
        await AdministratorAsync(linked: true, active: false);

        var refused = await TryAsync(Hybrid(secret: null) with { Mode = AuthMode.Sso }, 1);
        await AdministratorAsync(linked: true);
        var saved = await SaveAsync(Hybrid(secret: null) with { Mode = AuthMode.Sso }, 1);

        Assert.Equal(("mode", SignInSettingsService.LockOutMessage), (Assert.Single(refused.Errors).Path, refused.Errors[0].Message));
        Assert.Equal(AuthMode.Sso, saved.Values.Mode);
    }

    [Fact]
    public async Task A_save_with_an_old_version_is_a_conflict()
    {
        await SaveAsync(Hybrid());

        var result = await TryAsync(Hybrid(), 0);

        Assert.Equal((OperationStatus.Conflict, 1L), (result.Status, result.CurrentVersion));
    }

    [Fact]
    public async Task Configuration_wins_and_is_read_only_on_the_page()
    {
        (string, string)[] configuration =
        [
            ("Auth:Mode", "hybrid"), ("Auth:Entra:TenantId", Tenant.ToUpperInvariant()), ("Auth:Entra:ClientId", Client), ("Auth:Entra:ClientSecret", "configured-secret"),
            ("Auth:Entra:AllowedGroups:0", Group), ("Auth:Entra:AllowedGroups:1:Id", "e8b1d4a7-2c90-4f3e-b6a8-15d73e9c0f42"), ("Auth:Entra:AllowedGroups:1:Name", "IT contractors"),
        ];
        await SaveAsync(new SignInSettingsInput(AuthMode.Local, null, "Riverton County", null, null, null), 0, configuration);

        await using var db = Context();
        var state = await Service(db, configuration).StateAsync();

        Assert.Equal(["mode", "tenantId", "clientId", "clientSecret", "allowedGroups"], state.Settings.Configured);
        Assert.Equal((AuthMode.Hybrid, Tenant, Client, "Riverton County", "configured-secret", true), (state.Settings.Values.Mode, state.Settings.Values.TenantId, state.Settings.Values.ClientId, state.Settings.Values.TenantName, state.ClientSecret, state.Ready));
        Assert.Equal([new AllowedGroup(Group, null), new AllowedGroup("e8b1d4a7-2c90-4f3e-b6a8-15d73e9c0f42", "IT contractors")], state.Settings.Values.AllowedGroups);
        Assert.Null(state.Settings.SecretChanged);
        Assert.False(await db.AppSettings.AnyAsync(s => s.Key == SignInSettingsService.SecretKey));
    }

    [Fact]
    public async Task A_configured_secret_without_its_app_and_invalid_values_are_ignored_and_said()
    {
        await using var db = Context();

        var settings = await Service(db, ("Auth:Entra:ClientSecret", "configured-secret"), ("Auth:Entra:TenantId", "riverton"), ("Auth:Entra:Instance", "http://login.example/")).GetAsync();

        Assert.Empty(settings.Configured);
        Assert.False(settings.SecretSet);
        Assert.Equal(
            [
                "Auth:Entra:Instance isn’t valid, so it was ignored. Use an https address, for example https://login.microsoftonline.com/.",
                "Auth:Entra:TenantId isn’t valid, so it was ignored. Use the ID as Entra shows it: 36 letters, numbers and dashes, like 4d1c7a2e-9b3f-…",
                SignInSettingsService.ConfiguredSecretAloneMessage,
            ],
            settings.ConfigurationProblems);
    }

    [Fact]
    public async Task The_instance_can_be_this_computer_for_tests()
    {
        await using var db = Context();

        var settings = await Service(db, ("Auth:Entra:Instance", "http://localhost:5191")).GetAsync();

        Assert.Equal("http://localhost:5191/", settings.Values.Instance);
    }

    [Fact]
    public async Task An_unreadable_secret_says_why()
    {
        await SaveAsync(Hybrid());
        var otherKey = new SecretProtector(SecretKeyRing.Create("k1", [("k1", SecretKeyRing.NewKey())]));

        await using var db = Context();
        var state = await new SignInSettingsService(db, otherKey, new ConfigurationBuilder().Build()).StateAsync();

        Assert.Equal((true, (string?)null, SignInSettingsService.UnreadableSecretMessage, false), (state.Settings.SecretSet, state.ClientSecret, state.SecretProblem, state.Ready));
    }

    [Fact]
    public void An_unknown_configured_mode_stops_startup()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection([new("Auth:Mode", "Kerberos")]).Build();

        var error = Assert.Throws<InvalidOperationException>(() => SignInSettingsService.ConfiguredMode(configuration));

        Assert.Equal("Auth:Mode must be Local, Sso or Hybrid, not 'Kerberos'.", error.Message);
    }

    [Fact]
    public async Task The_test_takes_the_pages_ids_unless_configured()
    {
        await using var db = Context();

        var typed = await Service(db).TestTargetAsync(Tenant.ToUpperInvariant(), Client);
        var missing = await Service(db).TestTargetAsync(null, "nope");
        var configured = await Service(db, ("Auth:Entra:TenantId", Tenant)).TestTargetAsync(null, Client);

        Assert.Equal((Tenant, Client, SignInSettingsValues.MicrosoftInstance), (typed.Value.TenantId, typed.Value.ClientId, typed.Value.Instance));
        Assert.Equal(["tenantId", "clientId"], missing.Errors.Select(e => e.Path));
        Assert.Equal(Tenant, configured.Value.TenantId);
    }
}
