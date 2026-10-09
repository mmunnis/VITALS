using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Templates;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Templates;

public sealed class TemplatePublishTests : IDisposable
{
    private static readonly TemplateDefinitionValidator Validator = new(FieldTypeRegistry.CreateDefault());

    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));
    private readonly TestUser _user = new("Marcus Lee");

    public void Dispose() => _database.Dispose();

    private VitalsDbContext Context(params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] more) =>
        _database.CreateContext([new AuditInterceptor(_user, _clock), .. more]);

    private TemplateService Service(VitalsDbContext db, ICurrentUser? as_ = null) => new(db, Validator, _clock, as_ ?? _user);

    private static FieldDefinition Field(string key, string type = "text", string? settingsJson = null) => new()
    {
        Key = key,
        Section = "vendor",
        Label = key,
        Type = type,
        Settings = settingsJson is null ? null : JsonNode.Parse(settingsJson)!.AsObject(),
    };

    private static TemplateDefinition Vendor(params FieldDefinition[] fields) => new()
    {
        Sections = [new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 }],
        Fields = fields,
    };

    /// <summary>Vended System, version 1, used by Harbor HR; and a draft of version 2 started from it.</summary>
    private async Task<(Guid Id, Guid Stamp)> DraftAsync(TemplateDefinition draft)
    {
        await using var db = Context();
        await TestData.AddDefaultLookupsAsync(db);
        var id = (await Service(db).CreateAsync(new NewTemplate("Vended System", TemplateAppliesTo.System, null, Vendor(Field("vendorName"))))).Value!.Id;
        db.Add(TestData.System(await db.Templates.SingleAsync(), "Harbor HR"));
        await db.SaveChangesAsync();
        var saved = await Service(db).SaveDraftAsync(id, null, draft);
        return (id, saved.Value!.Draft!.ConcurrencyStamp);
    }

    [Fact]
    public async Task Publishing_makes_the_draft_the_next_version_and_leaves_records_on_theirs()
    {
        var (id, stamp) = await DraftAsync(Vendor(Field("vendorName"), Field("escalationPath")));
        _clock.Advance(TimeSpan.FromMinutes(5));
        await using var db = Context();

        var result = await Service(db).PublishDraftAsync(id, stamp);

        var published = result.Value!;
        Assert.Equal((2, "Marcus Lee", TestData.Now.AddMinutes(5)), (published.CurrentVersion, published.UpdatedBy, published.UpdatedAt));
        Assert.Equal(["vendorName", "escalationPath"], published.Definition.Fields.Select(f => f.Key));
        await using var read = Context();
        Assert.False(await read.TemplateDrafts.AnyAsync());
        Assert.Equal(1, (await read.Records.SingleAsync()).TemplateVersion);
        var version = await read.TemplateVersions.SingleAsync(v => v.Version == 2);
        Assert.Equal(("Marcus Lee", TestData.Now.AddMinutes(5)), (version.CreatedBy, version.CreatedAt));
        var events = await read.AuditEvents.Where(e => e.At == TestData.Now.AddMinutes(5)).OrderBy(e => e.EntityType).ToListAsync();
        Assert.Equal(
            [(AuditEntityTypes.Template, AuditAction.Publish), (AuditEntityTypes.TemplateDraft, AuditAction.Publish), (AuditEntityTypes.TemplateVersion, AuditAction.Create)],
            events.Select(e => (e.EntityType, e.Action)));
        Assert.Equal("""{"currentVersion":{"old":1,"new":2}}""", events[0].Changes);
    }

    [Fact]
    public async Task A_new_templates_draft_publishes_as_version_1_and_is_then_offered()
    {
        await using var db = Context();
        var created = (await Service(db).CreateDraftTemplateAsync(new NewDraftTemplate("Cloud Service", TemplateAppliesTo.System, null))).Value!;

        var result = await Service(db).PublishDraftAsync(created.Template.Id, created.Draft!.ConcurrencyStamp);

        Assert.Equal(1, result.Value!.CurrentVersion);
        Assert.Equal(["Cloud Service"], (await Service(db).ListAsync()).Select(t => t.Name));
        Assert.Equal(["longDescription", "environments", "supportContacts", "certificates", "secrets"], (await Service(db).GetAsync(created.Template.Id)).Value!.Definition.Fields.Select(f => f.Key));
    }

    [Fact]
    public async Task A_draft_with_problems_is_not_published()
    {
        var (id, stamp) = await DraftAsync(Vendor(Field("vendorName", "number"), Field("licenseCount", "number", """{"min":5,"max":2}""")));
        await using var db = Context();

        var result = await Service(db).PublishDraftAsync(id, stamp);

        Assert.Equal((OperationStatus.Invalid, "Fix the draft’s problems before publishing it."), (result.Status, result.Message));
        Assert.Equal(["fields[0].type", "fields[1].settings.min"], result.Errors.Select(e => e.Path));
        Assert.True(await db.TemplateDrafts.AnyAsync());
        Assert.Equal(1, (await db.Templates.SingleAsync()).CurrentVersion);
    }

    [Fact]
    public async Task A_version_published_since_the_draft_started_must_be_brought_in_first()
    {
        var (id, stamp) = await DraftAsync(Vendor(Field("vendorName"), Field("escalationPath")));
        await using (var other = Context())
        {
            Assert.True((await Service(other, new TestUser("Sam Whitaker")).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName"), Field("dataClassification")))).IsOk);
        }

        await using var db = Context();
        var result = await Service(db).PublishDraftAsync(id, stamp);

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal("Sam Whitaker published version 2 since this draft was started, so publishing it as it is would undo their changes. Bring version 2 into the draft first.", result.Message);
        Assert.Equal(2, result.CurrentVersion);
        Assert.True(await db.TemplateDrafts.AnyAsync());
    }

    [Fact]
    public async Task A_draft_started_from_an_older_version_must_bring_the_newer_one_in_first()
    {
        await using var db = Context();
        await TestData.AddDefaultLookupsAsync(db);
        var id = (await Service(db).CreateAsync(new NewTemplate("Vended System", TemplateAppliesTo.System, null, Vendor(Field("vendorName"))))).Value!.Id;
        Assert.True((await Service(db, new TestUser("Sam Whitaker")).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName"), Field("theirs")))).IsOk);
        var started = (await Service(db).SaveDraftAsync(id, null, Vendor(Field("vendorName"), Field("mine")), baseVersion: 1)).Value!.Draft!;

        var result = await Service(db).PublishDraftAsync(id, started.ConcurrencyStamp);

        Assert.Equal((OperationStatus.Conflict, 2L), (result.Status, result.CurrentVersion));
        Assert.StartsWith("Sam Whitaker published version 2 since this draft was started", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_the_draft_that_was_reviewed_is_published()
    {
        var (id, stamp) = await DraftAsync(Vendor(Field("vendorName")));
        await using var db = Context();
        var newer = (await Service(db, new TestUser("Sam Whitaker")).SaveDraftAsync(id, stamp, Vendor(Field("vendorName"), Field("theirs")))).Value!.Draft!.ConcurrencyStamp;

        var stale = await Service(db).PublishDraftAsync(id, stamp);
        var missing = await Service(db).PublishDraftAsync(Guid.NewGuid(), stamp);

        Assert.Equal((OperationStatus.Conflict, (Guid?)newer), (stale.Status, stale.CurrentStamp));
        Assert.StartsWith("Sam Whitaker changed this draft", stale.Message, StringComparison.Ordinal);
        Assert.Equal((OperationStatus.NotFound, "This template does not exist."), (missing.Status, missing.Message));
        Assert.True((await Service(db).DiscardDraftAsync(id, newer)).IsOk);
        var gone = await Service(db).PublishDraftAsync(id, newer);
        Assert.Equal((OperationStatus.NotFound, "This template has no draft."), (gone.Status, gone.Message));
    }

    [Fact]
    public async Task An_archived_template_publishes_nothing()
    {
        var (id, stamp) = await DraftAsync(Vendor(Field("vendorName")));
        await using var db = Context();
        await Service(db).ArchiveAsync(id);

        var result = await Service(db).PublishDraftAsync(id, stamp);

        Assert.Equal((OperationStatus.Conflict, "This template is archived. Restore it before changing it."), (result.Status, result.Message));
    }

    [Fact]
    public async Task A_version_published_at_the_same_moment_wins()
    {
        var (id, stamp) = await DraftAsync(Vendor(Field("vendorName"), Field("mine")));
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Context();
            Assert.True((await Service(other, new TestUser("Sam Whitaker")).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName"), Field("rival")))).IsOk);
        });

        await using (var db = Context(rival))
        {
            var result = await Service(db).PublishDraftAsync(id, stamp);
            Assert.Equal((OperationStatus.Conflict, 2L), (result.Status, result.CurrentVersion));
        }

        await using var read = Context();
        Assert.Equal(2, await read.TemplateVersions.CountAsync());
        Assert.Contains((await Service(read).GetAsync(id)).Value!.Definition.Fields, f => f.Key == "rival");
        Assert.True(await read.TemplateDrafts.AnyAsync());
    }

    [Fact]
    public async Task Their_version_is_brought_into_the_draft_which_then_publishes_as_the_next()
    {
        var (id, stamp) = await DraftAsync(Vendor(Field("vendorName", "text", """{"maxLength":100}"""), Field("escalationPath")));
        await using (var other = Context())
        {
            var theirs = Vendor(Field("vendorName", "text") with { Help = "As on the contract." }, Field("dataClassification"));
            Assert.True((await Service(other, new TestUser("Sam Whitaker")).SaveNewVersionAsync(id, 1, theirs)).IsOk);
        }

        await using var db = Context();
        var brought = await Service(db).BringInVersionAsync(id, stamp, 2);
        var published = await Service(db).PublishDraftAsync(id, brought.Value!.Draft!.ConcurrencyStamp);

        var draft = brought.Value.Draft!;
        Assert.Equal((2, 2, "Marcus Lee"), (draft.BaseVersion, brought.Value.BaseVersion, draft.UpdatedBy));
        Assert.Equal(["vendorName", "escalationPath", "longDescription", "environments", "supportContacts", "dataClassification"], draft.Definition.Fields.Select(f => f.Key));
        var vendorName = draft.Definition.Fields[0];
        Assert.Equal(("As on the contract.", 100), (vendorName.Help, vendorName.Settings!["maxLength"]!.GetValue<int>()));
        Assert.Equal(3, published.Value!.CurrentVersion);
    }

    [Fact]
    public async Task Bringing_in_checks_the_version_reviewed_and_the_drafts_stamp()
    {
        var (id, stamp) = await DraftAsync(Vendor(Field("vendorName")));
        await using var db = Context();

        var nothingNew = await Service(db).BringInVersionAsync(id, stamp, 1);
        Assert.True((await Service(db, new TestUser("Sam Whitaker")).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName"), Field("a")))).IsOk);
        Assert.True((await Service(db, new TestUser("Sam Whitaker")).SaveNewVersionAsync(id, 2, Vendor(Field("vendorName"), Field("a"), Field("b")))).IsOk);
        var older = await Service(db).BringInVersionAsync(id, stamp, 2);
        var stale = await Service(db).BringInVersionAsync(id, Guid.NewGuid(), 3);
        var missing = await Service(db).BringInVersionAsync(Guid.NewGuid(), stamp, 3);

        Assert.Equal((1, stamp), (nothingNew.Value!.Draft!.BaseVersion, nothingNew.Value.Draft.ConcurrencyStamp));
        Assert.Equal((OperationStatus.Conflict, "Version 3 is the newest now. Review what it changed, then bring it into the draft.", 3L), (older.Status, older.Message, older.CurrentVersion));
        Assert.Equal((OperationStatus.Conflict, (Guid?)stamp), (stale.Status, stale.CurrentStamp));
        Assert.Equal(OperationStatus.NotFound, missing.Status);
    }

    [Fact]
    public async Task A_draft_whose_keys_clash_is_fixed_before_a_version_is_brought_in()
    {
        var (id, stamp) = await DraftAsync(Vendor(Field("vendorName"), Field("escalation"), Field("escalation")));
        await using var db = Context();
        Assert.True((await Service(db, new TestUser("Sam Whitaker")).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName"), Field("theirs")))).IsOk);

        var result = await Service(db).BringInVersionAsync(id, stamp, 2);

        Assert.Equal((OperationStatus.Invalid, "Fix the draft’s keys before bringing version 2 in, so nothing in it is lost."), (result.Status, result.Message));
        Assert.Equal([new FieldError("fields[2].key", "Two fields share this key.")], result.Errors);
        Assert.Equal(1, (await db.TemplateDrafts.SingleAsync()).BaseVersion);
    }
}
