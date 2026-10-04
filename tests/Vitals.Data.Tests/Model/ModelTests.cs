using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Model;

public sealed class ModelTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public void Ids_are_version_7_guids_assigned_in_code()
    {
        Assert.Equal(7, TestData.Template().Id.Version);
        Assert.Equal(7, new ReviewEntity { ReviewedBy = "Test" }.Id.Version);
    }

    [Fact]
    public void Every_foreign_key_outside_the_identity_tables_restricts_deletes()
    {
        using var db = _database.CreateContext();

        var foreignKeys = db.Model.GetEntityTypes()
            .Where(entity => entity.GetTableName() is { } table && !table.StartsWith("AspNet", StringComparison.Ordinal))
            .SelectMany(entity => entity.GetForeignKeys())
            .ToList();

        Assert.True(foreignKeys.Count > 10, "The test found too few foreign keys to trust.");
        Assert.All(foreignKeys, key => Assert.True(
            key.DeleteBehavior == DeleteBehavior.Restrict,
            $"{key.DeclaringEntityType.DisplayName()} -> {key.PrincipalEntityType.DisplayName()} is {key.DeleteBehavior}, not Restrict."));
    }

    [Fact]
    public async Task Timestamps_read_back_as_utc()
    {
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            system.LastReviewedAt = TestData.Now.AddDays(-3);
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var stored = await read.Records.SingleAsync();
        Assert.Equal(DateTimeKind.Utc, stored.CreatedAt.Kind);
        Assert.Equal(TestData.Now, stored.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, stored.LastReviewedAt!.Value.Kind);
        Assert.Equal(TestData.Now.AddDays(-3), stored.LastReviewedAt);
    }

    [Fact]
    public async Task Calendar_dates_round_trip()
    {
        await using (var db = _database.CreateContext())
        {
            await TestData.AddSystemAsync(db);
        }

        await using var read = _database.CreateContext();
        Assert.Equal(new DateOnly(2027, 1, 1), (await read.Records.SingleAsync()).NextReviewDue);
    }

    [Fact]
    public async Task Aliases_are_stored_as_a_json_array_and_changes_are_detected()
    {
        await using (var db = _database.CreateContext())
        {
            var template = TestData.Template();
            var system = TestData.System(template);
            system.Aliases = ["Harbor", "HHR"];
            db.AddRange(template, TestData.Version(template), system);
            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            var stored = await db.Records.SingleAsync();
            Assert.Equal(["Harbor", "HHR"], stored.Aliases);
            stored.Aliases.Add("Payroll");
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var raw = await read.Database.SqlQueryRaw<string>("""SELECT "Aliases" AS "Value" FROM "Records" """).SingleAsync();
        Assert.Equal("""["Harbor","HHR","Payroll"]""", raw);
    }

    [Fact]
    public async Task Enums_are_stored_as_strings()
    {
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            var template = TestData.Template("Interface", TemplateAppliesTo.Component);
            db.AddRange(template, ExpiryWatchEntity.Create(system.Id, system.Id, new WatchedDate("certificates", null, WatchKind.Certificate, "harbor.riverton.gov", new DateOnly(2026, 11, 1))));
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var appliesTo = await read.Database.SqlQueryRaw<string>("""SELECT "AppliesTo" AS "Value" FROM "Templates" ORDER BY "AppliesTo" """).ToListAsync();
        Assert.Equal(["Component", "System"], appliesTo);
        Assert.Equal("Certificate", await read.Database.SqlQueryRaw<string>("""SELECT "Kind" AS "Value" FROM "ExpiryWatches" """).SingleAsync());
    }

    [Fact]
    public async Task Systems_and_components_share_the_records_table()
    {
        Guid systemId;
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            systemId = system.Id;
            db.Add(TestData.Component(system));
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var kinds = await read.Database.SqlQueryRaw<string>("""SELECT "Kind" AS "Value" FROM "Records" ORDER BY "Kind" """).ToListAsync();
        Assert.Equal(["Component", "System"], kinds);
        Assert.Equal(systemId, (await read.Records.OfType<ComponentRecord>().SingleAsync()).SystemId);
        Assert.Equal("A", (await read.Records.OfType<SystemRecord>().SingleAsync()).ClassCode);
    }

    [Fact]
    public async Task A_stale_record_concurrency_stamp_is_rejected()
    {
        await using (var db = _database.CreateContext())
        {
            await TestData.AddSystemAsync(db);
        }

        await using var first = _database.CreateContext();
        await using var second = _database.CreateContext();
        var a = await first.Records.SingleAsync();
        var b = await second.Records.SingleAsync();

        a.Name = "Harbor HR Cloud";
        a.ConcurrencyStamp = Guid.NewGuid();
        await first.SaveChangesAsync();

        b.Name = "Harbor";
        b.ConcurrencyStamp = Guid.NewGuid();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task A_template_current_version_is_a_concurrency_token()
    {
        await using (var db = _database.CreateContext())
        {
            var template = TestData.Template();
            db.AddRange(template, TestData.Version(template));
            await db.SaveChangesAsync();
        }

        await using var first = _database.CreateContext();
        await using var second = _database.CreateContext();
        var a = await first.Templates.SingleAsync();
        var b = await second.Templates.SingleAsync();

        a.CurrentVersion = 2;
        await first.SaveChangesAsync();

        b.CurrentVersion = 2;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task Knowledge_entry_numbers_are_unique()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        db.AddRange(Entry(system.Id, 31), Entry(system.Id, 31));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_record_link_of_the_same_type_between_the_same_records_is_unique()
    {
        await using var db = _database.CreateContext();
        var harbor = await TestData.AddSystemAsync(db);
        var erp = TestData.System(await db.Templates.SingleAsync(), "Riverton ERP");
        db.Add(erp);
        db.AddRange(
            new RecordLinkEntity { FromRecordId = harbor.Id, ToRecordId = erp.Id, LinkTypeCode = "depends-on" },
            new RecordLinkEntity { FromRecordId = harbor.Id, ToRecordId = erp.Id, LinkTypeCode = "integrates-with" });
        await db.SaveChangesAsync();

        db.Add(new RecordLinkEntity { FromRecordId = harbor.Id, ToRecordId = erp.Id, LinkTypeCode = "depends-on" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Expiry_watches_may_repeat_a_record_field_and_item()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        var itemId = Guid.NewGuid();
        var watched = new WatchedDate("renewals", itemId, WatchKind.Date, "Renewal", new DateOnly(2027, 6, 30));
        db.AddRange(ExpiryWatchEntity.Create(system.Id, system.Id, watched), ExpiryWatchEntity.Create(system.Id, system.Id, watched));

        await db.SaveChangesAsync();

        Assert.Equal(2, await db.ExpiryWatches.CountAsync());
    }

    [Fact]
    public void Expiry_watch_names_are_truncated_to_the_column_length()
    {
        var watched = new WatchedDate("certificates", null, WatchKind.Certificate, new string('x', 600), new DateOnly(2026, 11, 1));

        var watch = ExpiryWatchEntity.Create(Guid.NewGuid(), Guid.NewGuid(), watched);

        Assert.Equal(ColumnLengths.ExpiryWatchName, watch.Name.Length);
    }

    [Fact]
    public void Field_index_rows_come_from_projected_terms()
    {
        var recordId = Guid.NewGuid();
        var systemId = Guid.NewGuid();

        var row = FieldIndexEntity.Create(recordId, systemId, new FieldIndexTerm("environments", IndexTermKind.Host, "hrapp-p01.corp.riverton.gov"));

        Assert.Equal(recordId, row.RecordId);
        Assert.Equal(systemId, row.SystemId);
        Assert.Equal("environments", row.FieldKey);
        Assert.Equal(IndexTermKind.Host, row.TermKind);
        Assert.Equal("hrapp-p01.corp.riverton.gov", row.Value);
    }

    [Fact]
    public async Task Local_timestamps_are_stored_as_utc_and_read_back_as_the_same_instant()
    {
        var local = TestData.Now.AddDays(-3).ToLocalTime();
        Assert.Equal(DateTimeKind.Local, local.Kind);

        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            system.LastReviewedAt = local;
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var stored = await read.Records.SingleAsync();
        Assert.Equal(DateTimeKind.Utc, stored.LastReviewedAt!.Value.Kind);
        Assert.Equal(TestData.Now.AddDays(-3), stored.LastReviewedAt);
        var raw = await read.Database.SqlQueryRaw<string>("""SELECT "LastReviewedAt" AS "Value" FROM "Records" """).SingleAsync();
        Assert.StartsWith("2026-09-30 14:30:00", raw);
    }

    [Fact]
    public async Task Aliases_keep_accents_ampersands_and_angle_brackets_readable_in_the_stored_text()
    {
        await using (var db = _database.CreateContext())
        {
            var template = TestData.Template();
            var system = TestData.System(template);
            system.Aliases = ["Café", "AT&T", "<x>"];
            db.AddRange(template, TestData.Version(template), system);
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var raw = await read.Database.SqlQueryRaw<string>("""SELECT "Aliases" AS "Value" FROM "Records" """).SingleAsync();
        Assert.Equal("""["Café","AT&T","<x>"]""", raw);
        Assert.Equal(["Café", "AT&T", "<x>"], (await read.Records.SingleAsync()).Aliases);
    }

    [Fact]
    public void The_alias_comparer_copes_with_a_null_item()
    {
        var comparer = new Vitals.Data.Conversions.StringListComparer();

        var hash = comparer.GetHashCode(["a", null!]);

        Assert.Equal(hash, comparer.GetHashCode(["a", null!]));
    }

    [Fact]
    public async Task Knowledge_entry_numbers_can_exceed_the_int_range()
    {
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            db.Add(Entry(system.Id, 3_000_000_000));
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        Assert.Equal(3_000_000_000L, (await read.KnowledgeEntries.SingleAsync()).Number);
    }

    [Fact]
    public async Task Expiry_watches_and_field_index_rows_need_an_existing_system()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        db.Add(ExpiryWatchEntity.Create(system.Id, Guid.NewGuid(), new WatchedDate("certificates", null, WatchKind.Certificate, "harbor", new DateOnly(2026, 11, 1))));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        await using var other = _database.CreateContext();
        other.Add(FieldIndexEntity.Create(system.Id, Guid.NewGuid(), new FieldIndexTerm("environments", IndexTermKind.Host, "hrapp-p01")));
        await Assert.ThrowsAsync<DbUpdateException>(() => other.SaveChangesAsync());
    }

    [Fact]
    public void Truncation_never_splits_a_surrogate_pair()
    {
        var value = new string('x', 499) + "\U0001F600" + "tail";
        Assert.True(char.IsHighSurrogate(value[499]) && char.IsLowSurrogate(value[500]));

        Assert.Equal(new string('x', 499), Text.Truncate(value, 500));
        Assert.Equal(new string('x', 500), Text.Truncate(new string('x', 600), 500));
        Assert.Equal("short", Text.Truncate("short", 500));

        var watch = ExpiryWatchEntity.Create(Guid.NewGuid(), Guid.NewGuid(), new WatchedDate("certificates", null, WatchKind.Certificate, value, new DateOnly(2026, 11, 1)));
        var row = FieldIndexEntity.Create(Guid.NewGuid(), Guid.NewGuid(), new FieldIndexTerm("environments", IndexTermKind.Host, value));
        Assert.Equal(new string('x', 499), watch.Name);
        Assert.Equal(new string('x', 499), row.Value);
    }

    private static KnowledgeEntryEntity Entry(Guid recordId, long number) => new()
    {
        Number = number,
        RecordId = recordId,
        Title = "Payroll export fails after password change",
        Solution = "<p>Update the stored credential.</p>",
        CreatedAt = TestData.Now,
        CreatedBy = "Test",
        UpdatedAt = TestData.Now,
        UpdatedBy = "Test",
    };

    [Fact]
    public async Task Lookup_codes_that_differ_only_by_case_violate_the_unique_index_on_sqlite()
    {
        await using var db = _database.CreateContext();
        db.LookupValues.Add(TestData.Lookup(LookupCategories.SystemType, "SaaS", 10));
        await db.SaveChangesAsync();

        db.LookupValues.Add(TestData.Lookup(LookupCategories.SystemType, "saas", 20));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
