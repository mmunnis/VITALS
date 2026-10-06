using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Records;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Records;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Data.Templates;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Seeding;

public sealed class SampleDataSeederTests : IDisposable
{
    /// <summary>A day far from the brief's October 3, 2026, so a date that is not shifted shows up.</summary>
    private readonly SeedingHost _host = new(new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero));

    public void Dispose() => _host.Dispose();

    private DateOnly Today => _host.Today;

    private async Task<bool> SeedAsync()
    {
        await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => seeder.SeedAsync());
        return await _host.RunAsync<SampleDataSeeder, bool>(seeder => seeder.SeedAsync());
    }

    private Task<RecordEntity> RecordAsync(string name) =>
        _host.ReadAsync(db => db.Records.AsNoTracking().SingleAsync(r => r.Name == name));

    private Task<RecordDetails> DetailsAsync(string name) =>
        _host.RunAsync<RecordService, RecordDetails>(async records => (await records.GetAsync((await RecordAsync(name)).Id)).Value!);

    [Fact]
    public async Task An_empty_database_gets_the_sample_systems_and_components()
    {
        Assert.True(await SeedAsync());

        var records = await _host.ReadAsync(db => db.Records.AsNoTracking().ToListAsync());
        Assert.Equal(
            ["Active Directory", "Harbor HR", "Keystone Access", "PeopleTrack", "Permit Portal", "Riverton ERP", "SQLCLUS01"],
            records.OfType<SystemRecord>().Select(r => r.Name).Order(StringComparer.Ordinal));
        Assert.Equal(
            [("Harbor HR", "Nightly roster sync"), ("Harbor HR", "Payroll export feed"), ("Harbor HR", "SAML sign-in connector"), ("Keystone Access", "Management console"), ("SQLCLUS01", "Payroll database")],
            records.OfType<ComponentRecord>().Select(c => (records.Single(r => r.Id == c.SystemId).Name, c.Name)).Order());
        var harbor = records.OfType<SystemRecord>().Single(r => r.Name == SampleData.HarborHr);
        Assert.Equal(("Vended", "A", "Dana Whitfield", "dana.whitfield@riverton.example", SeededTemplates.VendedSystemId), (harbor.TypeCode, harbor.ClassCode, harbor.OwnerName, harbor.OwnerEmail, harbor.TemplateId));
        Assert.Equal(["HRIS", "Harbor", "the HR system"], harbor.Aliases);
        Assert.Equal(
            [("Payroll export feed", SeededTemplates.InterfaceId, "Developed"), ("Nightly roster sync", SeededTemplates.ScheduledJobId, "Developed"), ("SAML sign-in connector", SeededTemplates.IntegrationId, "Vended"), ("Management console", SeededTemplates.IntegrationId, "Vended"), ("Payroll database", SeededTemplates.DatabaseId, "Infrastructure")],
            records.OfType<ComponentRecord>().OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).Select(c => (c.Name, c.TemplateId, c.TypeCode!)));
        Assert.Equal(("Developed", "A", "Jordan Castillo"), records.Where(r => r.Name == SampleData.PermitPortal).Select(r => (r.TypeCode!, ((SystemRecord)r).ClassCode!, r.OwnerName!)).Single());
        Assert.All(
            records.Where(r => r.Name is SampleData.RivertonErp or SampleData.ActiveDirectory or SampleData.PeopleTrack).Cast<SystemRecord>(),
            stub => Assert.Equal(("Vended", "C", true, "{}"), (stub.TypeCode!, stub.ClassCode!, stub.ShortDescription is { Length: > 0 }, RecordValues(stub))));
        Assert.True(records.Single(r => r.Name == SampleData.PeopleTrack).IsArchived);
        Assert.Equal(1, records.Count(r => r.IsArchived));
    }

    [Fact]
    public async Task Nothing_is_added_when_records_exist()
    {
        await _host.ReadAsync(db => TestData.AddSystemAsync(db, "Our own system"));

        Assert.False(await SeedAsync());
        Assert.Equal(1, await _host.ReadAsync(db => db.Records.CountAsync()));
        Assert.Single(_host.Logs.Entries, e => e.Level == LogLevel.Debug && e.Category == typeof(SampleDataSeeder).FullName && e.Message.Contains("already has", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Seeding_again_adds_nothing()
    {
        await SeedAsync();
        var events = await _host.ReadAsync(db => db.AuditEvents.CountAsync());

        Assert.False(await SeedAsync());

        Assert.Equal(events, await _host.ReadAsync(db => db.AuditEvents.CountAsync()));
    }

    [Fact]
    public async Task Knowledge_entries_keep_their_numbers_authors_and_places()
    {
        await SeedAsync();

        var entries = await _host.ReadAsync(db => db.KnowledgeEntries.AsNoTracking().Join(db.Records, k => k.RecordId, r => r.Id, (k, r) => new { k.Number, Record = r.Name, k.CreatedBy, k.CreatedAt }).ToListAsync());
        Assert.Equal(
            [
                (8, "Harbor HR", "Dana Whitfield", Today.AddDays(-334)),
                (12, "Harbor HR", "Dana Whitfield", Today.AddDays(-261)),
                (19, "Harbor HR", "Marcus Lee", Today.AddDays(-178)),
                (24, "Nightly roster sync", "Dana Whitfield", Today.AddDays(-105)),
                (27, "SAML sign-in connector", "Dana Whitfield", Today.AddDays(-62)),
                (31, "Payroll export feed", "Marcus Lee", Today.AddDays(-21)),
                (39, "SQLCLUS01", "Nadia Kerr", Today.AddDays(-18)),
                (41, "Payroll database", "Nadia Kerr", Today.AddDays(-16)),
                (45, "SQLCLUS01", "Nadia Kerr", Today.AddDays(-12)),
            ],
            entries.OrderBy(e => e.Number).Select(e => ((int)e.Number, e.Record, e.CreatedBy, DateOnly.FromDateTime(e.CreatedAt))));
        Assert.Equal(45, await _host.ReadAsync(async db => (await db.Counters.SingleAsync(c => c.Name == KnowledgeEntryService.CounterName)).Value));

        var harbor = await RecordAsync(SampleData.HarborHr);
        var listed = await _host.RunAsync<KnowledgeEntryService, IReadOnlyList<KnowledgeEntryDetails>>(async k => (await k.ListForRecordAsync(harbor.Id, includeComponents: true)).Value!);
        Assert.Equal(["KB-0031", "KB-0027", "KB-0024", "KB-0019", "KB-0012", "KB-0008"], listed.Select(k => k.DisplayNumber));
    }

    [Fact]
    public async Task The_next_knowledge_entry_continues_after_the_seeded_ones()
    {
        await SeedAsync();
        var harbor = await RecordAsync(SampleData.HarborHr);

        var created = await _host.RunAsync<KnowledgeEntryService, OperationResult<KnowledgeEntryDetails>>(k =>
            k.CreateAsync(harbor.Id, new KnowledgeEntryInput { Title = "A new entry", Solution = "<p>Fixed.</p>" }));

        Assert.Equal("KB-0046", created.Value!.DisplayNumber);
    }

    [Fact]
    public async Task Dates_keep_their_distance_from_today()
    {
        await SeedAsync();

        var watches = await _host.ReadAsync(db => db.ExpiryWatches.AsNoTracking().ToListAsync());
        Assert.Equal(Today.AddDays(6), watches.Single(w => w.Name == "keystone-mgmt.corp.riverton.example").ExpiresOn);
        Assert.Equal(Today.AddDays(12), watches.Single(w => w.Name == "harbor.riverton.example").ExpiresOn);
        Assert.Equal(Today.AddDays(28), watches.Single(w => w.Name == "svc_harbor_sftp").ExpiresOn);
        Assert.Equal(Today.AddDays(134), watches.Single(w => w.Name == "Northwind API client secret").ExpiresOn);
        Assert.Equal(Today.AddDays(270), watches.Single(w => w.FieldKey == "renewalDate").ExpiresOn);

        var harbor = await RecordAsync(SampleData.HarborHr);
        Assert.Equal((Today.AddDays(-41), "Dana Whitfield", Today.AddDays(49)), (DateOnly.FromDateTime(harbor.LastReviewedAt!.Value), harbor.LastReviewedBy, harbor.NextReviewDue));
        var permit = await RecordAsync(SampleData.PermitPortal);
        Assert.Equal((Today.AddDays(-212), Today.AddDays(-122)), (DateOnly.FromDateTime(permit.LastReviewedAt!.Value), permit.NextReviewDue));
        Assert.True(permit.NextReviewDue < Today, "Permit Portal's review is overdue.");
        Assert.Equal(Today.AddDays(90), (await RecordAsync(SampleData.KeystoneAccess)).NextReviewDue);
        var cluster = await RecordAsync(SampleData.SqlClus01);
        Assert.Equal((Today.AddDays(-25), Today.AddDays(65)), (DateOnly.FromDateTime(cluster.LastReviewedAt!.Value), cluster.NextReviewDue));
        Assert.Equal(Today.AddDays(48), watches.Single(w => w.Name == "sqlclus01.corp.riverton.example").ExpiresOn);
        Assert.Equal(Today.AddDays(179), watches.Single(w => w.Name == "sql_harbor_app").ExpiresOn);
        Assert.Equal(3, await _host.ReadAsync(db => db.Reviews.CountAsync()));
    }

    [Fact]
    public async Task The_sample_secret_value_is_encrypted_and_can_be_revealed()
    {
        await SeedAsync();
        var feed = await RecordAsync(SampleData.PayrollExportFeed);

        var stored = await _host.ReadAsync(db => db.SecretValues.AsNoTracking().SingleAsync());
        var revealed = await _host.RunAsync<SecretValueService, OperationResult<RevealedSecret>>(s => s.RevealAsync(feed.Id, "secrets", SampleData.SftpSecretId));

        Assert.Equal((feed.Id, "secrets", SampleData.SftpSecretId, "test"), (stored.RecordId, stored.FieldKey, stored.ItemId, stored.KeyId));
        Assert.DoesNotContain("not-a-real-password", System.Text.Encoding.UTF8.GetString(stored.Ciphertext), StringComparison.Ordinal);
        Assert.Equal(SampleData.SftpSecretValue, revealed.Value!.Value);
        var harborSecrets = (await DetailsAsync(SampleData.HarborHr)).ReadValues["secrets"]!.AsArray();
        Assert.False(harborSecrets.Single()!["hasStoredValue"]!.GetValue<bool>());
        Assert.True((await DetailsAsync(SampleData.PayrollExportFeed)).ReadValues["secrets"]!.AsArray().Single()!["hasStoredValue"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Harbor_hr_has_its_record_only_field_links_and_diagram()
    {
        await SeedAsync();
        var harbor = await DetailsAsync(SampleData.HarborHr);

        var field = harbor.Layout.Sections.SelectMany(s => s.Fields).Single(f => f.Definition.Key == "maintenanceWindow");
        Assert.Equal((FieldSource.Record, "Operations"), (field.Source, harbor.Layout.Sections.Single(s => s.Fields.Contains(field)).Section.Title));
        Assert.Equal("Sundays 02:00–04:00 Central (vendor-managed)", harbor.Document.Values["maintenanceWindow"]!.GetValue<string>());
        Assert.Empty(harbor.MissingRequired);

        var links = await _host.RunAsync<LinkService, IReadOnlyList<RecordLinkView>>(async l => (await l.ListForRecordAsync(harbor.Id)).Value!);
        Assert.Equal(
            [("Depends on", "Payroll database", false), ("Depends on", "Riverton ERP", false), ("Integrates with", "Active Directory", false), ("Replaces", "PeopleTrack", true)],
            links.Select(l => (l.Label, l.OtherRecordName, l.OtherRecordIsArchived)));

        var attachment = Assert.Single(await _host.RunAsync<AttachmentService, IReadOnlyList<AttachmentDetails>>(async a => (await a.ListAsync(harbor.Id)).Value!));
        Assert.Equal((SampleData.ArchitectureFileName, "image/png", true), (attachment.FileName, attachment.ContentType, attachment.Inline));
        await using var stored = File.OpenRead(Assert.Single(Directory.GetFiles(_host.AttachmentsPath)));
        Assert.True(FileTypes.Find("png")!.Matches(stored));
    }

    [Fact]
    public async Task Sample_data_is_audited_as_the_application()
    {
        await SeedAsync();

        var events = await _host.ReadAsync(db => db.AuditEvents.AsNoTracking().Where(e => e.EntityType != AuditEntityTypes.LookupValue && e.EntityType != AuditEntityTypes.Template && e.EntityType != AuditEntityTypes.TemplateVersion && e.EntityType != AuditEntityTypes.Setting).ToListAsync());

        Assert.All(events, e => Assert.Equal("System", e.UserName));
        Assert.Equal(7, events.Count(e => e.EntityType == AuditEntityTypes.System && e.Action == AuditAction.Create));
        Assert.Equal(5, events.Count(e => e.EntityType == AuditEntityTypes.Component && e.Action == AuditAction.Create));
        Assert.Equal(9, events.Count(e => e.EntityType == AuditEntityTypes.KnowledgeEntry));
        Assert.Equal(3, events.Count(e => e.EntityType == AuditEntityTypes.Review && e.Action == AuditAction.Review));
        Assert.Equal(6, events.Count(e => e.EntityType == AuditEntityTypes.Link));
        Assert.Single(events, e => e.EntityType == AuditEntityTypes.System && e.Action == AuditAction.Archive);
        Assert.Single(events, e => e.EntityType == AuditEntityTypes.SecretValue && e.Action == AuditAction.Create);
        Assert.Single(events, e => e.EntityType == AuditEntityTypes.Attachment && e.Action == AuditAction.Create);
        Assert.DoesNotContain(events, e => e.Changes.Contains("not-a-real-password", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sample_data_another_instance_added_meanwhile_is_not_a_failure()
    {
        await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => seeder.SeedAsync());

        var added = await _host.RunAsync<SampleDataSeeder, bool>(seeder =>
        {
            seeder.BeforeAdding = () => _host.RunAsync<SampleDataSeeder, bool>(rival => rival.SeedAsync());
            return seeder.SeedAsync();
        });

        Assert.False(added);
        Assert.Equal(1, await _host.ReadAsync(db => db.Records.CountAsync(r => r.Name == SampleData.HarborHr)));
        Assert.Equal(9, await _host.ReadAsync(db => db.KnowledgeEntries.CountAsync()));
    }

    [Fact]
    public async Task A_failure_that_is_not_another_instances_work_is_tried_once_more()
    {
        await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => seeder.SeedAsync());
        var attempts = 0;

        var added = await _host.RunAsync<SampleDataSeeder, bool>(seeder =>
        {
            seeder.BeforeAdding = () => ++attempts == 1 ? throw new DbUpdateException("Chosen as the deadlock victim.") : Task.CompletedTask;
            return seeder.SeedAsync();
        });

        Assert.True(added);
        Assert.Equal(2, attempts);
        Assert.Equal(12, await _host.ReadAsync(db => db.Records.CountAsync()));
        Assert.Equal(9, await _host.ReadAsync(db => db.KnowledgeEntries.CountAsync()));
    }

    [Fact]
    public async Task A_failure_that_happens_again_is_reported_after_one_retry()
    {
        await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => seeder.SeedAsync());
        var attempts = 0;

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => _host.RunAsync<SampleDataSeeder, bool>(seeder =>
        {
            seeder.BeforeAdding = () => throw new DbUpdateException($"Failure {++attempts}.");
            return seeder.SeedAsync();
        }));

        Assert.Equal(("Failure 2.", 2), (error.Message, attempts));
        Assert.Equal(0, await _host.ReadAsync(db => db.Records.CountAsync()));
    }

    [Fact]
    public async Task Without_the_seeded_templates_sample_data_stops_with_the_reason()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _host.RunAsync<SampleDataSeeder, bool>(seeder => seeder.SeedAsync()));

        Assert.StartsWith("The sample Harbor HR could not be added:", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, await _host.ReadAsync(db => db.Records.CountAsync()));
    }

    [Fact]
    public async Task A_failure_part_way_leaves_nothing_behind()
    {
        await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => seeder.SeedAsync());
        await _host.RunAsync<TemplateService, OperationResult<TemplateSummary>>(t => t.ArchiveAsync(SeededTemplates.IntegrationId));
        var events = await _host.ReadAsync(db => db.AuditEvents.CountAsync());

        // Harbor HR and two components are created before the SAML sign-in connector, which needs the archived template.
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _host.RunAsync<SampleDataSeeder, bool>(seeder => seeder.SeedAsync()));

        Assert.StartsWith("The sample SAML sign-in connector could not be added:", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, await _host.ReadAsync(db => db.Records.CountAsync()));
        Assert.Equal(events, await _host.ReadAsync(db => db.AuditEvents.CountAsync()));
        Assert.Empty(Directory.Exists(_host.AttachmentsPath) ? Directory.GetFiles(_host.AttachmentsPath) : []);
    }

    [Fact]
    public async Task Sqlclus01_is_a_two_node_virtual_cluster_holding_the_payroll_database()
    {
        await SeedAsync();
        var cluster = await DetailsAsync(SampleData.SqlClus01);
        var payroll = await DetailsAsync(SampleData.PayrollDatabase);

        Assert.Equal((SeededTemplates.DatabaseServerId, "Infrastructure", "A", "Nadia Kerr"), (cluster.TemplateId, cluster.TypeCode, cluster.ClassCode, cluster.OwnerName));
        Assert.Empty(cluster.MissingRequired);
        Assert.Equal(
            ["sqlclus01-n1.corp.riverton.example", "sqlclus01-n2.corp.riverton.example"],
            cluster.Document.Values["environments"]!.AsArray().Select(s => s!["host"]!.GetValue<string>()));
        Assert.All(cluster.Document.Values["environments"]!.AsArray(), s => Assert.Equal("virtual", s!["platform"]!.GetValue<string>()));
        Assert.Equal(
            ["hrsql-p02.corp.riverton.example", "payroll-db.corp.riverton.example", "sqlclus01-n1.corp.riverton.example", "sqlclus01-n2.corp.riverton.example", "sqlclus01.corp.riverton.example", "sqlprod.corp.riverton.example"],
            await _host.ReadAsync(db => db.FieldIndex.AsNoTracking().Where(t => t.RecordId == cluster.Id && t.TermKind == Vitals.Core.Fields.IndexTermKind.Host).Select(t => t.Value).OrderBy(v => v).ToListAsync()));
        Assert.Equal((cluster.Id, SeededTemplates.DatabaseId, "HarborPayroll"), (payroll.SystemId, payroll.TemplateId, payroll.Document.Values["databaseName"]!.GetValue<string>()));

        var required = await _host.RunAsync<LinkService, IReadOnlyList<RecordLinkView>>(async l => (await l.ListForRecordAsync(payroll.Id)).Value!);
        Assert.Equal([("Required by", "Harbor HR"), ("Required by", "Payroll export feed")], required.Select(l => (l.Label, l.OtherRecordName)));
    }

    private static string RecordValues(RecordEntity record) => RecordDocument.FromJson(record.Document).Values.ToJsonString();
}
