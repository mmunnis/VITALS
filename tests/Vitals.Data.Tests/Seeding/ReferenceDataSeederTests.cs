using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Lookups;
using Vitals.Data.Seeding;
using Vitals.Data.Settings;
using Vitals.Data.Templates;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Seeding;

public sealed class ReferenceDataSeederTests : IDisposable
{
    private readonly SeedingHost _host = new();

    public void Dispose() => _host.Dispose();

    private Task<ReferenceDataResult> SeedAsync(params ReferenceDataVersion[] versions) =>
        _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => versions.Length == 0 ? seeder.SeedAsync() : seeder.SeedAsync(versions));

    /// <summary>The counts of a result, which compare by value (the skipped list does not).</summary>
    private static (int From, int To, int Lookups, int Settings, int Counters, int Templates) Counts(ReferenceDataResult result) =>
        (result.FromVersion, result.ToVersion, result.LookupsAdded, result.SettingsAdded, result.CountersAdded, result.TemplatesAdded);

    private Task<LookupList> LookupsAsync(string category) =>
        _host.RunAsync<LookupService, LookupList>(async lookups => (await lookups.ListAsync(category, includeInactive: true)).Value!);

    private Task<IReadOnlyList<TemplateSummary>> TemplatesAsync() =>
        _host.RunAsync<TemplateService, IReadOnlyList<TemplateSummary>>(templates => templates.ListAsync(includeArchived: true));

    /// <summary>A later release: one new environment and one new template.</summary>
    private static readonly ReferenceDataVersion Version2 = new(
        2,
        [new SeedLookup(LookupCategories.Environment, new LookupValue("Staging", "Staging", 40))],
        [],
        [],
        [new SeedTemplate(Guid.Parse("5eed0000-0000-7000-8000-0000000000f2"), "Database", TemplateAppliesTo.Component, "A database.", """{ "sections": [], "fields": [] }""")]);

    [Fact]
    public async Task A_new_database_gets_the_lookups_settings_counter_and_templates_of_versions_1_and_2()
    {
        var result = await SeedAsync();

        Assert.Equal((0, 2, 13, 2, 1, 7), Counts(result));
        Assert.Empty(result.TemplatesSkipped);
        Assert.Equal(["Vended", "Developed", "Infrastructure"], (await LookupsAsync(LookupCategories.SystemType)).Values.Select(v => v.Code));
        Assert.Equal(
            [("A", 90), ("B", 180), ("C", 365), ("D", 365)],
            (await LookupsAsync(LookupCategories.SystemClass)).Values.Select(v => (v.Code, v.ReviewCycleDays!.Value)));
        Assert.Equal(["Development", "Integration", "Production"], (await LookupsAsync(LookupCategories.Environment)).Values.Select(v => v.Code));
        Assert.Equal(
            [("depends-on", "Depends on", "Required by"), ("integrates-with", "Integrates with", "Integrated with"), ("replaced-by", "Replaced by", "Replaces")],
            (await LookupsAsync(LookupCategories.LinkType)).Values.Select(v => (v.Code, v.Label, v.InverseLabel!)));
        Assert.Equal(2, (await LookupsAsync(LookupCategories.SystemType)).Version);

        var settings = await _host.RunAsync<SettingsService, SettingsSnapshot>(s => s.GetAsync());
        Assert.Equal((365, 1L), (settings.Values.DefaultReviewCycleDays, settings.Version));
        Assert.Equal([90, 30, 7], settings.Values.ExpiryReminderWindows);
        Assert.Equal(
            ("2", 0L),
            await _host.ReadAsync(async db => (
                (await db.AppSettings.SingleAsync(s => s.Key == ReferenceDataSeeder.VersionKey)).Value,
                (await db.Counters.SingleAsync(c => c.Name == KnowledgeEntryService.CounterName)).Value)));

        Assert.Equal(
            [
                (SeededTemplates.DatabaseId, "Database", TemplateAppliesTo.Component),
                (SeededTemplates.DatabaseServerId, "Database server", TemplateAppliesTo.System),
                (SeededTemplates.DevelopedSystemId, "Developed System", TemplateAppliesTo.System),
                (SeededTemplates.IntegrationId, "Integration", TemplateAppliesTo.Component),
                (SeededTemplates.InterfaceId, "Interface", TemplateAppliesTo.Component),
                (SeededTemplates.ScheduledJobId, "Scheduled Job", TemplateAppliesTo.Component),
                (SeededTemplates.VendedSystemId, "Vended System", TemplateAppliesTo.System),
            ],
            (await TemplatesAsync()).Select(t => (t.Id, t.Name, t.AppliesTo)));
    }

    [Fact]
    public async Task Every_seeded_template_has_certificates_and_secrets_and_keeps_its_core_fields()
    {
        await SeedAsync();

        foreach (var id in new[] { SeededTemplates.VendedSystemId, SeededTemplates.DevelopedSystemId, SeededTemplates.InterfaceId, SeededTemplates.IntegrationId, SeededTemplates.ScheduledJobId, SeededTemplates.DatabaseServerId, SeededTemplates.DatabaseId })
        {
            var template = await _host.RunAsync<TemplateService, TemplateDetails>(async t => (await t.GetAsync(id)).Value!);
            var layout = EffectiveLayout.Build(template.Definition, new RecordDocument());
            var fields = layout.Sections.SelectMany(s => s.Fields.Select(f => (Section: s.Section.Key, f.Definition))).ToDictionary(f => f.Definition.Key);

            Assert.Equal("Certificates and secrets", layout.Sections.Single(s => s.Section.Key == "certificatesAndSecrets").Section.Title);
            Assert.Equal(("certificatesAndSecrets", "list", "certificate"), (fields["certificates"].Section, fields["certificates"].Definition.Type, fields["certificates"].Definition.Settings!["itemType"]!.GetValue<string>()));
            Assert.Equal(("certificatesAndSecrets", "list", "secret"), (fields["secrets"].Section, fields["secrets"].Definition.Type, fields["secrets"].Definition.Settings!["itemType"]!.GetValue<string>()));
            Assert.Equal(("overview", "richText"), (fields[CoreFields.LongDescription].Section, fields[CoreFields.LongDescription].Definition.Type));
            Assert.Equal(("environments", "server"), (fields[CoreFields.Environments].Section, fields[CoreFields.Environments].Definition.Settings!["itemType"]!.GetValue<string>()));
            Assert.Equal(("supportContacts", "contact"), (fields[CoreFields.SupportContacts].Section, fields[CoreFields.SupportContacts].Definition.Settings!["itemType"]!.GetValue<string>()));
        }
    }

    [Fact]
    public async Task System_templates_make_support_contacts_required_and_pin_the_servicenow_ci()
    {
        await SeedAsync();

        foreach (var id in new[] { SeededTemplates.VendedSystemId, SeededTemplates.DevelopedSystemId })
        {
            var template = await _host.RunAsync<TemplateService, TemplateDetails>(async t => (await t.GetAsync(id)).Value!);
            var fields = EffectiveLayout.Build(template.Definition, new RecordDocument()).Sections.SelectMany(s => s.Fields).ToDictionary(f => f.Definition.Key, f => f.Definition);

            Assert.True(fields[CoreFields.SupportContacts].Required);
            Assert.Equal(("externalReference", true, false), (fields["serviceNowCi"].Type, fields["serviceNowCi"].Pinned, fields["serviceNowCi"].Required));
        }
    }

    [Fact]
    public async Task A_database_at_version_1_gets_only_the_items_of_version_2()
    {
        await SeedAsync(ReferenceData.Version1);
        var renamed = await _host.RunAsync<LookupService, OperationResult<LookupList>>(async l =>
        {
            var types = (await l.ListAsync(LookupCategories.SystemType, includeInactive: true)).Value!;
            return await l.ReplaceCategoryAsync(LookupCategories.SystemType, types.Values.Select(v => v.Code == "Vended" ? v with { Label = "Bought in" } : v).ToList(), types.Version);
        });
        Assert.True(renamed.IsOk);

        var result = await SeedAsync();

        Assert.Equal((1, 2, 1, 0, 0, 2), Counts(result));
        Assert.Equal([("Vended", "Bought in"), ("Developed", "Developed"), ("Infrastructure", "Infrastructure")], (await LookupsAsync(LookupCategories.SystemType)).Values.Select(v => (v.Code, v.Label)));
        Assert.Equal(7, (await TemplatesAsync()).Count);
    }

    [Fact]
    public async Task The_database_server_template_pins_clustered_and_the_generic_host_name_and_shows_four_server_columns()
    {
        await SeedAsync();

        var template = await _host.RunAsync<TemplateService, TemplateDetails>(async t => (await t.GetAsync(SeededTemplates.DatabaseServerId)).Value!);
        var layout = EffectiveLayout.Build(template.Definition, new RecordDocument());
        var fields = layout.Sections.SelectMany(s => s.Fields).ToDictionary(f => f.Definition.Key, f => f.Definition);

        Assert.Equal(TemplateAppliesTo.System, template.AppliesTo);
        Assert.Equal(["overview", "databaseServer", "environments", "supportContacts", "certificatesAndSecrets"], layout.Sections.Select(s => s.Section.Key));
        Assert.Equal(["clustered", "genericHostName"], fields.Values.Where(f => f.Pinned).Select(f => f.Key));
        Assert.Equal(("checkbox", "hostName", "hostName", "table"), (fields["clustered"].Type, fields["genericHostName"].Type, fields["dnsAliases"].Settings!["itemType"]!.GetValue<string>(), fields["instances"].Type));
        Assert.Equal(["host", "aliases", "platform", "environment"], Vitals.Core.Fields.Types.ServerFieldType.ColumnsOf(fields[CoreFields.Environments] with { Settings = fields[CoreFields.Environments].Settings!["itemSettings"]!.AsObject() }));
        Assert.True(fields[CoreFields.SupportContacts].Required);
    }

    [Fact]
    public async Task The_database_template_is_a_component_with_its_name_and_data_owner_pinned()
    {
        await SeedAsync();

        var template = await _host.RunAsync<TemplateService, TemplateDetails>(async t => (await t.GetAsync(SeededTemplates.DatabaseId)).Value!);
        var fields = EffectiveLayout.Build(template.Definition, new RecordDocument()).Sections.SelectMany(s => s.Fields).ToDictionary(f => f.Definition.Key, f => f.Definition);

        Assert.Equal(TemplateAppliesTo.Component, template.AppliesTo);
        Assert.Equal(["databaseName", "dataOwner"], fields.Values.Where(f => f.Pinned).Select(f => f.Key));
        Assert.Equal(
            [("databaseName", "text"), ("instance", "text"), ("dataOwner", "contact"), ("purpose", "text"), ("backupSchedule", "text"), ("retention", "text"), ("maintenanceWindow", "text"), ("restoreProcedure", "richText")],
            fields.Values.Where(f => f.Section is "database" or "restore").Select(f => (f.Key, f.Type)));
        Assert.False(fields[CoreFields.SupportContacts].Required);
    }

    [Fact]
    public async Task Seeding_again_changes_nothing()
    {
        await SeedAsync();
        var events = await _host.ReadAsync(db => db.AuditEvents.CountAsync());

        var again = await SeedAsync();

        Assert.Equal((2, 2, 0, 0, 0, 0), Counts(again));
        Assert.Equal(events, await _host.ReadAsync(db => db.AuditEvents.CountAsync()));
        Assert.Equal(1, (await LookupsAsync(LookupCategories.Environment)).Version);
    }

    [Fact]
    public async Task Seeding_is_audited_as_the_application()
    {
        await SeedAsync();

        var events = await _host.ReadAsync(db => db.AuditEvents.AsNoTracking().ToListAsync());

        Assert.All(events, e => Assert.Equal(("System", null), (e.UserName, e.UserId)));
        Assert.All(events.Where(e => e.EntityId != ReferenceDataSeeder.VersionKey), e => Assert.Equal(AuditAction.Create, e.Action));
        Assert.Equal(13, events.Count(e => e.EntityType == AuditEntityTypes.LookupValue));
        Assert.Equal(7, events.Count(e => e.EntityType == AuditEntityTypes.Template));
        Assert.Contains(events, e => e.EntityType == AuditEntityTypes.Setting && e.EntityId == ReferenceDataSeeder.VersionKey);
    }

    [Fact]
    public async Task Items_an_administrator_deleted_or_renamed_are_not_created_again()
    {
        await SeedAsync();
        var environments = await LookupsAsync(LookupCategories.Environment);
        var kept = environments.Values.Where(v => v.Code != "Integration").Select(v => v.Code == "Production" ? v with { Label = "Live" } : v).ToList();
        var replaced = await _host.RunAsync<LookupService, OperationResult<LookupList>>(l => l.ReplaceCategoryAsync(LookupCategories.Environment, kept, environments.Version));
        Assert.True(replaced.IsOk);
        var archived = await _host.RunAsync<TemplateService, OperationResult<TemplateSummary>>(t => t.ArchiveAsync(SeededTemplates.ScheduledJobId));
        Assert.True(archived.IsOk);

        await SeedAsync();

        Assert.Equal([("Development", "Development"), ("Production", "Live")], (await LookupsAsync(LookupCategories.Environment)).Values.Select(v => (v.Code, v.Label)));
        Assert.True((await TemplatesAsync()).Single(t => t.Id == SeededTemplates.ScheduledJobId).IsArchived);
        Assert.Equal(7, (await TemplatesAsync()).Count);
    }

    [Fact]
    public async Task A_new_version_adds_only_its_own_items()
    {
        await SeedAsync(ReferenceData.Version1);
        var environments = await LookupsAsync(LookupCategories.Environment);
        await _host.RunAsync<LookupService, OperationResult<LookupList>>(l => l.ReplaceCategoryAsync(
            LookupCategories.Environment,
            environments.Values.Where(v => v.Code != "Integration").ToList(),
            environments.Version));

        var result = await SeedAsync(ReferenceData.Version1, Version2);

        Assert.Equal((1, 2, 1, 0, 0, 1), Counts(result));
        Assert.Equal(["Development", "Production", "Staging"], (await LookupsAsync(LookupCategories.Environment)).Values.Select(v => v.Code));
        Assert.Equal(6, (await TemplatesAsync()).Count);
        Assert.Equal("2", await _host.ReadAsync(async db => (await db.AppSettings.SingleAsync(s => s.Key == ReferenceDataSeeder.VersionKey)).Value));
    }

    [Fact]
    public async Task What_a_database_already_has_is_kept()
    {
        await _host.RunAsync<LookupService, OperationResult<LookupList>>(l => l.ReplaceCategoryAsync(
            LookupCategories.SystemType,
            [new LookupValue("vended", "Bought in", 5)],
            expectedVersion: 0));
        await _host.RunAsync<TemplateService, OperationResult<TemplateDetails>>(t => t.CreateAsync(
            new NewTemplate("Interface", TemplateAppliesTo.Component, "Our own.", new TemplateDefinition())));
        await _host.ReadAsync(async db =>
        {
            db.AppSettings.Add(new AppSettingEntity { Key = SettingsService.DefaultReviewCycleDaysKey, Value = "180" });
            return await db.SaveChangesAsync();
        });

        var result = await SeedAsync();

        Assert.Equal((0, 2, 12, 1, 1, 6), Counts(result));
        Assert.Equal(["Interface"], result.TemplatesSkipped);
        Assert.Equal([("vended", "Bought in"), ("Developed", "Developed"), ("Infrastructure", "Infrastructure")], (await LookupsAsync(LookupCategories.SystemType)).Values.Select(v => (v.Code, v.Label)));
        Assert.Equal("Our own.", (await TemplatesAsync()).Single(t => t.Name == "Interface").Description);
        Assert.Equal(180, (await _host.RunAsync<SettingsService, SettingsSnapshot>(s => s.GetAsync())).Values.DefaultReviewCycleDays);
    }

    [Fact]
    public async Task The_counter_starts_after_the_highest_knowledge_entry_number()
    {
        await _host.ReadAsync(async db =>
        {
            var system = await TestData.AddSystemAsync(db);
            db.KnowledgeEntries.Add(new KnowledgeEntryEntity { RecordId = system.Id, Number = 42, Title = "Old", Solution = "<p>Old.</p>", CreatedBy = "Test", UpdatedBy = "Test" });
            return await db.SaveChangesAsync();
        });

        await SeedAsync();

        Assert.Equal(42, await _host.ReadAsync(async db => (await db.Counters.SingleAsync(c => c.Name == KnowledgeEntryService.CounterName)).Value));
    }

    [Fact]
    public async Task A_version_that_is_not_a_number_stops_seeding()
    {
        await _host.ReadAsync(async db =>
        {
            db.AppSettings.Add(new AppSettingEntity { Key = ReferenceDataSeeder.VersionKey, Value = "\"one\"" });
            return await db.SaveChangesAsync();
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync());

        Assert.StartsWith("The setting Seed:ReferenceDataVersion holds '\"one\"', which is not a version number.", error.Message, StringComparison.Ordinal);
        Assert.Empty((await LookupsAsync(LookupCategories.SystemType)).Values);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("-7")]
    [InlineData("1.5")]
    public async Task A_stored_version_below_zero_or_fractional_stops_seeding(string stored)
    {
        await _host.ReadAsync(async db =>
        {
            db.AppSettings.Add(new AppSettingEntity { Key = ReferenceDataSeeder.VersionKey, Value = stored });
            return await db.SaveChangesAsync();
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync());

        Assert.StartsWith($"The setting Seed:ReferenceDataVersion holds '{stored}', which is not a version number.", error.Message, StringComparison.Ordinal);
        Assert.Empty((await LookupsAsync(LookupCategories.SystemType)).Values);
    }

    [Fact]
    public async Task A_stored_version_of_zero_means_none_has_been_applied()
    {
        await _host.ReadAsync(async db =>
        {
            db.AppSettings.Add(new AppSettingEntity { Key = ReferenceDataSeeder.VersionKey, Value = "0" });
            return await db.SaveChangesAsync();
        });

        Assert.Equal((0, 2, 13, 2, 1, 7), Counts(await SeedAsync()));
    }

    [Fact]
    public async Task The_stored_value_in_the_error_is_shortened_and_has_no_control_characters()
    {
        var stored = "\"" + new string('x', 200) + "\r\n\u001b[31mred\"";
        await _host.ReadAsync(async db =>
        {
            db.AppSettings.Add(new AppSettingEntity { Key = ReferenceDataSeeder.VersionKey, Value = stored });
            return await db.SaveChangesAsync();
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync());

        Assert.False(error.Message.Any(char.IsControl), "The message holds a control character.");
        Assert.DoesNotContain(new string('x', 41), error.Message, StringComparison.Ordinal);
        Assert.Contains("...", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_stored_version_the_code_does_not_know_yet_is_logged_as_a_warning()
    {
        await _host.ReadAsync(async db =>
        {
            db.AppSettings.Add(new AppSettingEntity { Key = ReferenceDataSeeder.VersionKey, Value = "9" });
            return await db.SaveChangesAsync();
        });

        var result = await SeedAsync();

        Assert.Equal((9, 9, 0, 0, 0, 0), Counts(result));
        var warning = Assert.Single(_host.Logs.Entries, e => e.Level == LogLevel.Warning && e.Category == typeof(ReferenceDataSeeder).FullName);
        Assert.Contains("version 9", warning.Message, StringComparison.Ordinal);
        Assert.Contains("version 2", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_versions_are_numbered_from_1_without_gaps()
    {
        Assert.Equal(Enumerable.Range(1, ReferenceData.Versions.Count), ReferenceData.Versions.Select(v => v.Number));
    }

    [Fact]
    public async Task A_version_another_instance_applied_first_adds_nothing_twice()
    {
        var result = await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder =>
        {
            seeder.BeforeApplying = () => SeedAsync();
            return seeder.SeedAsync();
        });

        Assert.Equal((0, 2, 0, 0, 0, 0), Counts(result));
        Assert.Equal(13, await _host.ReadAsync(db => db.LookupValues.CountAsync()));
        Assert.Equal(7, (await TemplatesAsync()).Count);
    }

    [Fact]
    public async Task A_save_that_fails_because_another_instance_applied_the_version_is_not_a_failure()
    {
        var result = await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder =>
        {
            seeder.BeforeApplying = async () =>
            {
                seeder.BeforeApplying = null;
                await SeedAsync();
                throw new DbUpdateException("The rival's rows are already there.");
            };
            return seeder.SeedAsync();
        });

        Assert.Equal((0, 2, 0, 0, 0, 0), Counts(result));
        Assert.Equal(7, (await TemplatesAsync()).Count);
    }

    [Fact]
    public async Task When_the_check_after_a_failure_fails_too_both_errors_are_reported()
    {
        var error = await Assert.ThrowsAsync<AggregateException>(() => _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder =>
        {
            seeder.BeforeApplying = async () =>
            {
                await _host.ReadAsync(async db =>
                {
                    db.AppSettings.Add(new AppSettingEntity { Key = ReferenceDataSeeder.VersionKey, Value = "\"broken\"" });
                    return await db.SaveChangesAsync();
                });
                throw new DbUpdateException("The disk is full.");
            };
            return seeder.SeedAsync();
        }));

        Assert.Equal(["The disk is full.", "The setting Seed:ReferenceDataVersion holds '\"broken\"', which is not a version number. Set it to the reference data version this database has (1 or more)."], error.InnerExceptions.Select(e => e.Message));
    }

    [Fact]
    public async Task A_failure_that_is_not_another_instances_work_is_tried_once_more()
    {
        var attempts = 0;

        var result = await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder =>
        {
            seeder.BeforeApplying = () => ++attempts == 1 ? throw new DbUpdateException("Chosen as the deadlock victim.") : Task.CompletedTask;
            return seeder.SeedAsync();
        });

        // Version 1 twice, then version 2 once.
        Assert.Equal(3, attempts);
        Assert.Equal((0, 2, 13, 2, 1, 7), Counts(result));
        Assert.Equal(13, await _host.ReadAsync(db => db.LookupValues.CountAsync()));
        Assert.Equal(7, (await TemplatesAsync()).Count);
    }

    [Fact]
    public async Task A_failure_that_happens_again_is_reported_after_one_retry()
    {
        var attempts = 0;

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder =>
        {
            seeder.BeforeApplying = () => throw new DbUpdateException($"Failure {++attempts}.");
            return seeder.SeedAsync();
        }));

        Assert.Equal(("Failure 2.", 2), (error.Message, attempts));
    }

    [Fact]
    public async Task A_save_that_fails_for_any_other_reason_stops_seeding()
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder =>
        {
            seeder.BeforeApplying = () => throw new DbUpdateException("The disk is full.");
            return seeder.SeedAsync();
        }));

        Assert.Equal("The disk is full.", error.Message);
        Assert.Equal(0, await _host.ReadAsync(db => db.LookupValues.CountAsync()));
    }

    [Fact]
    public async Task A_version_that_fails_part_way_leaves_nothing_behind()
    {
        var broken = new ReferenceDataVersion(
            1,
            [new SeedLookup(LookupCategories.Environment, new LookupValue("Staging", "Staging", 40))],
            [new SeedSetting(SettingsService.DefaultReviewCycleDaysKey, "365")],
            ["SomeCounter"],
            [new SeedTemplate(Guid.Parse("5eed0000-0000-7000-8000-0000000000f3"), "", TemplateAppliesTo.Component, "Has no name.", """{ "sections": [], "fields": [] }""")]);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync(broken));

        Assert.StartsWith("The template  could not be added:", error.Message, StringComparison.Ordinal);
        Assert.Equal(
            (0, 0, 0, 0, 0),
            await _host.ReadAsync(async db => (
                await db.LookupValues.CountAsync(),
                await db.AppSettings.CountAsync(),
                await db.Counters.CountAsync(),
                await db.Templates.CountAsync(),
                await db.AuditEvents.CountAsync())));
    }

    /// <summary>The options the templates are read with, but refusing a property the definition does not have.</summary>
    private static readonly JsonSerializerOptions StrictOptions = new(VitalsJson.Options) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    [Fact]
    public void Seeded_template_definitions_read_back_as_written()
    {
        foreach (var template in ReferenceData.Versions.SelectMany(v => v.Templates))
        {
            var definition = JsonSerializer.Deserialize<TemplateDefinition>(template.DefinitionJson, StrictOptions)!;
            var written = JsonNode.Parse(template.DefinitionJson)!;

            Assert.Equal(written["fields"]!.AsArray().Count, definition.Fields.Count);
            Assert.Equal(written["sections"]!.AsArray().Count, definition.Sections.Count);
            Assert.Equal(
                written["fields"]!.AsArray().Select(f => f!["key"]!.GetValue<string>()),
                definition.Fields.Select(f => f.Key));
        }
    }

    [Fact]
    public void The_strict_options_refuse_a_misspelled_property()
    {
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<TemplateDefinition>("""{ "sections": [], "fields": [ { "key": "x", "type": "text", "label": "X", "section": "overview", "requird": true } ] }""", StrictOptions));
    }
}
