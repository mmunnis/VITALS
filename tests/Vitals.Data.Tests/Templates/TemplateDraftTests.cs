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

public sealed class TemplateDraftTests : IDisposable
{
    private static readonly TemplateDefinitionValidator Validator = new(FieldTypeRegistry.CreateDefault());

    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));
    private readonly TestUser _user = new("Marcus Lee");

    public void Dispose() => _database.Dispose();

    private VitalsDbContext Context(params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] more) =>
        _database.CreateContext([new AuditInterceptor(_user, _clock), .. more]);

    private TemplateService Service(VitalsDbContext db, ICurrentUser? as_ = null) => new(db, Validator, _clock, as_ ?? _user);

    private static FieldDefinition Field(string key, string type, string? settingsJson = null, string section = "vendor", string? label = null) => new()
    {
        Key = key,
        Section = section,
        Label = label ?? key,
        Type = type,
        Settings = settingsJson is null ? null : JsonNode.Parse(settingsJson)!.AsObject(),
    };

    private static TemplateDefinition Vendor(params FieldDefinition[] fields) => new()
    {
        Sections = [new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 }],
        Fields = fields,
    };

    /// <summary>Vended System, version 1 with a vendor name.</summary>
    private async Task<Guid> PublishedAsync()
    {
        await using var db = Context();
        await TestData.AddDefaultLookupsAsync(db);
        var created = await Service(db).CreateAsync(new NewTemplate("Vended System", TemplateAppliesTo.System, null, Vendor(Field("vendorName", "text", label: "Vendor name"))));
        return created.Value!.Id;
    }

    [Fact]
    public async Task A_new_template_starts_as_a_draft_that_nobody_can_choose()
    {
        await using var db = Context();

        var created = await Service(db).CreateDraftTemplateAsync(new NewDraftTemplate(" Cloud Service ", TemplateAppliesTo.System, " Bought as a service. "));

        var state = created.Value!;
        Assert.Equal(("Cloud Service", "Bought as a service.", 0, (DateTime?)null), (state.Template.Name, state.Template.Description, state.Template.CurrentVersion, state.Template.PublishedAt));
        Assert.Equal((0, (TemplateDefinition?)null, 0), (state.BaseVersion, state.Base, state.PublishedFields.Count));
        var draft = state.Draft!;
        Assert.Equal((0, "Marcus Lee", TestData.Now), (draft.BaseVersion, draft.CreatedBy, draft.UpdatedAt));
        Assert.Equal(["overview", "environments", "supportContacts", "certificatesAndSecrets"], draft.Definition.Sections.Select(s => s.Key));
        Assert.Equal(["longDescription", "environments", "supportContacts", "certificates", "secrets"], draft.Definition.Fields.Select(f => f.Key));
        Assert.Empty(draft.Problems);
        Assert.Equal(new TemplateDraftSummary(0, TestData.Now, "Marcus Lee", TestData.Now, "Marcus Lee"), state.Template.Draft);
        Assert.Empty(await Service(db).ListAsync(includeArchived: true));
        var get = await Service(db).GetAsync(state.Template.Id);
        Assert.Equal((OperationStatus.NotFound, "This template isn't published yet."), (get.Status, get.Message));
        var archive = await Service(db).ArchiveAsync(state.Template.Id);
        Assert.Equal("This template isn't published yet, so there is nothing to archive. Discard its draft instead.", archive.Message);
        Assert.Equal(["Cloud Service"], (await Service(db).RegisterAsync()).Items.Select(t => t.Name));
    }

    [Fact]
    public async Task A_new_template_needs_a_name_no_active_template_has()
    {
        await PublishedAsync();
        await using var db = Context();

        var taken = await Service(db).CreateDraftTemplateAsync(new NewDraftTemplate("vended system", TemplateAppliesTo.System, null));
        var blank = await Service(db).CreateDraftTemplateAsync(new NewDraftTemplate(" ", (TemplateAppliesTo)7, new string('x', 2001)));

        Assert.Equal(new FieldError("name", "An active template is already called Vended System. Choose another name."), Assert.Single(taken.Errors));
        Assert.Equal(["name", "appliesTo", "description"], blank.Errors.Select(e => e.Path));
        Assert.Equal(1, await db.Templates.CountAsync());
    }

    [Fact]
    public async Task The_first_save_starts_a_draft_from_the_current_version_and_each_save_needs_the_stamp_it_read()
    {
        var id = await PublishedAsync();
        await using var db = Context();
        var opened = (await Service(db).GetDraftAsync(id)).Value!;

        var started = await Service(db).SaveDraftAsync(id, null, Vendor(Field("vendorName", "text", label: "Vendor")));
        _clock.Advance(TimeSpan.FromMinutes(2));
        var saved = await Service(db, new TestUser("Sam Whitaker")).SaveDraftAsync(id, started.Value!.Draft!.ConcurrencyStamp, Vendor(Field("vendorName", "text", label: "Vendor's name")));
        var stale = await Service(db).SaveDraftAsync(id, started.Value.Draft.ConcurrencyStamp, Vendor(Field("vendorName", "text", label: "Mine")));
        var again = await Service(db).SaveDraftAsync(id, null, Vendor());

        Assert.Null(opened.Draft);
        Assert.Equal((1, 1), (opened.BaseVersion, opened.Template.CurrentVersion));
        Assert.Equal(["vendorName", "longDescription", "environments", "supportContacts"], opened.Base!.Fields.Select(f => f.Key));
        Assert.Equal(1, started.Value.Draft.BaseVersion);
        var draft = saved.Value!.Draft!;
        Assert.Equal(("Vendor's name", "Marcus Lee", "Sam Whitaker", TestData.Now.AddMinutes(2)), (draft.Definition.Fields[0].Label, draft.CreatedBy, draft.UpdatedBy, draft.UpdatedAt));
        Assert.NotEqual(started.Value.Draft.ConcurrencyStamp, draft.ConcurrencyStamp);
        Assert.Equal(
            (OperationStatus.Conflict, "Sam Whitaker changed this draft since you read it, so your change wasn't saved. Reload the draft to see theirs, then make yours again.", (Guid?)draft.ConcurrencyStamp),
            (stale.Status, stale.Message, stale.CurrentStamp));
        Assert.Equal(draft.ConcurrencyStamp, again.CurrentStamp);
        await using var read = Context();
        Assert.Equal("Vendor's name", (await Service(read).GetDraftAsync(id)).Value!.Draft!.Definition.Fields[0].Label);
        Assert.Empty(await read.AuditEvents.Where(e => e.EntityType == AuditEntityTypes.TemplateDraft).ToListAsync());
    }

    [Fact]
    public async Task A_draft_saves_with_its_problems_and_says_where_they_are()
    {
        var id = await PublishedAsync();
        await using var db = Context();
        var definition = new TemplateDefinition
        {
            Sections = [new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 }, new SectionDefinition { Key = "untitled", Title = " ", Order = 50 }],
            Fields =
            [
                Field("vendorName", "number"),
                Field("licenseCount", "number", """{"min":5000,"max":2000}"""),
                Field("signInProvider", "recordLink", """{"linkTypes":["depends-on","haunts"]}"""),
                Field("upstream", "list", """{"itemType":"recordLink","itemSettings":{"linkTypes":["Replaced-By","signs-for"]}}"""),
            ],
        };

        var saved = await Service(db).SaveDraftAsync(id, null, definition);

        Assert.Equal(
            [
                ("sections[1].title", "Enter a section title."),
                ("fields[0].type", TemplateDefinitionValidator.TypeChangeMessage),
                ("fields[1].settings.min", "The minimum must not be greater than the maximum."),
                ("fields[2].settings.linkTypes[1]", "haunts isn't on the Link types list. Untick it, or add it to the list first."),
                ("fields[3].settings.itemSettings.linkTypes[1]", "signs-for isn't on the Link types list. Untick it, or add it to the list first."),
            ],
            saved.Value!.Draft!.Problems.Select(p => (p.Path, p.Message)));
    }

    [Fact]
    public async Task A_draft_keeps_its_parts_and_its_size()
    {
        var id = await PublishedAsync();
        await using var db = Context();
        var many = Enumerable.Range(1, TemplateService.MaxDraftFields + 1).Select(i => Field($"field{i}", "text")).ToList();

        var missing = await Service(db).SaveDraftAsync(id, null, new TemplateDefinition { Sections = null!, Fields = null! });
        var tooMany = await Service(db).SaveDraftAsync(id, null, new TemplateDefinition { Sections = [], Fields = many });
        var nothing = await Service(db).SaveDraftAsync(id, null, null!);
        var unknown = await Service(db).SaveDraftAsync(Guid.NewGuid(), null, Vendor());

        Assert.Equal(["sections", "fields"], missing.Errors.Select(e => e.Path));
        Assert.Equal(new FieldError("fields", "A template can have at most 500 fields."), Assert.Single(tooMany.Errors));
        Assert.Equal("definition", Assert.Single(nothing.Errors).Path);
        Assert.Equal((OperationStatus.NotFound, "This template does not exist."), (unknown.Status, unknown.Message));
        Assert.False(await db.TemplateDrafts.AnyAsync());
    }

    [Fact]
    public async Task An_archived_template_keeps_its_draft_as_it_is()
    {
        var id = await PublishedAsync();
        await using var db = Context();
        var started = await Service(db).SaveDraftAsync(id, null, Vendor());
        await Service(db).ArchiveAsync(id);

        var saved = await Service(db).SaveDraftAsync(id, started.Value!.Draft!.ConcurrencyStamp, Vendor(Field("vendorName", "text")));

        Assert.Equal((OperationStatus.Conflict, "This template is archived. Restore it before changing it."), (saved.Status, saved.Message));
        Assert.NotNull((await Service(db).GetDraftAsync(id)).Value!.Draft);
    }

    [Fact]
    public async Task Two_drafts_started_at_the_same_moment_keep_the_first()
    {
        var id = await PublishedAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Context();
            Assert.True((await Service(other, new TestUser("Sam Whitaker")).SaveDraftAsync(id, null, Vendor(Field("rival", "text")))).IsOk);
        });

        await using (var db = Context(rival))
        {
            var result = await Service(db).SaveDraftAsync(id, null, Vendor(Field("mine", "text")));
            Assert.Equal(OperationStatus.Conflict, result.Status);
            Assert.StartsWith("Sam Whitaker changed this draft", result.Message, StringComparison.Ordinal);
            Assert.NotNull(result.CurrentStamp);
        }

        await using var read = Context();
        Assert.Equal("rival", (await Service(read).GetDraftAsync(id)).Value!.Draft!.Definition.Fields[0].Key);
    }

    [Fact]
    public async Task Discarding_needs_the_stamp_and_is_audited_with_what_the_draft_held()
    {
        var id = await PublishedAsync();
        await using var db = Context();
        var started = (await Service(db).SaveDraftAsync(id, null, Vendor(Field("escalationPath", "text")))).Value!.Draft!;

        var stale = await Service(db).DiscardDraftAsync(id, Guid.NewGuid());
        var discarded = await Service(db).DiscardDraftAsync(id, started.ConcurrencyStamp);
        var again = await Service(db).DiscardDraftAsync(id, started.ConcurrencyStamp);

        Assert.Equal((OperationStatus.Conflict, (Guid?)started.ConcurrencyStamp), (stale.Status, stale.CurrentStamp));
        Assert.Equal(("Vended System", 1), (discarded.Value!.Name, discarded.Value.CurrentVersion));
        Assert.Equal((OperationStatus.NotFound, "This template has no draft."), (again.Status, again.Message));
        await using var read = Context();
        Assert.Null((await Service(read).GetDraftAsync(id)).Value!.Draft);
        Assert.Equal(1, await read.Templates.CountAsync());
        var audit = await read.AuditEvents.SingleAsync(e => e.EntityType == AuditEntityTypes.TemplateDraft);
        Assert.Equal((AuditAction.Delete, id.ToString(), "Marcus Lee"), (audit.Action, audit.EntityId, audit.UserName));
        var changes = JsonNode.Parse(audit.Changes)!.AsObject();
        Assert.Equal(1, changes["baseVersion"]!["old"]!.GetValue<int>());
        Assert.Contains("escalationPath", changes["definition"]!["old"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Discarding_a_new_templates_draft_takes_the_template_with_it()
    {
        await using var db = Context();
        var created = (await Service(db).CreateDraftTemplateAsync(new NewDraftTemplate("Cloud Service", TemplateAppliesTo.System, null))).Value!;

        var discarded = await Service(db).DiscardDraftAsync(created.Template.Id, created.Draft!.ConcurrencyStamp);

        Assert.True(discarded.IsOk);
        await using var read = Context();
        Assert.False(await read.Templates.AnyAsync());
        Assert.Equal(
            [(AuditEntityTypes.Template, AuditAction.Create), (AuditEntityTypes.Template, AuditAction.Delete), (AuditEntityTypes.TemplateDraft, AuditAction.Delete)],
            (await read.AuditEvents.ToListAsync()).Select(e => (e.EntityType, e.Action)).Order());
    }

    [Fact]
    public async Task The_editor_reads_the_base_version_with_its_core_fields_and_every_field_a_version_fixed()
    {
        var id = await PublishedAsync();
        await using (var db = Context())
        {
            Assert.True((await Service(db).SaveNewVersionAsync(id, 1, Vendor(Field("contractNumber", "text"), Field("notes", "list", """{"itemType":"text"}""")))).IsOk);
        }

        await using var read = Context();
        var state = (await Service(read).GetDraftAsync(id)).Value!;

        Assert.Equal(2, state.BaseVersion);
        Assert.Equal(["contractNumber", "notes", "longDescription", "environments", "supportContacts"], state.Base!.Fields.Select(f => f.Key));
        Assert.Equal(["vendor", "overview", "environments", "supportContacts"], state.Base.Sections.Select(s => s.Key));
        Assert.Equal(
            [
                new PublishedField("contractNumber", "text", null, 2),
                new PublishedField("environments", "list", "server", 1),
                new PublishedField("longDescription", "richText", null, 1),
                new PublishedField("notes", "list", "text", 2),
                new PublishedField("supportContacts", "list", "contact", 1),
                new PublishedField("vendorName", "text", null, 1),
            ],
            state.PublishedFields);
    }

    [Fact]
    public async Task A_first_save_starts_from_the_version_the_editor_read()
    {
        var id = await PublishedAsync();
        await using var db = Context();
        Assert.True((await Service(db, new TestUser("Sam Whitaker")).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text"), Field("theirs", "text")))).IsOk);

        var stale = await Service(db).SaveDraftAsync(id, null, Vendor(Field("vendorName", "text"), Field("mine", "text")), baseVersion: 1);
        var unknown = await Service(db).SaveDraftAsync(id, stale.Value!.Draft!.ConcurrencyStamp, Vendor(), baseVersion: 1);

        Assert.Equal((1, 2), (stale.Value.Draft.BaseVersion, stale.Value.Template.CurrentVersion));
        Assert.Equal(["vendorName", "longDescription", "environments", "supportContacts"], stale.Value.Base!.Fields.Select(f => f.Key));
        Assert.True(unknown.IsOk);
        Assert.Equal(1, unknown.Value!.Draft!.BaseVersion);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public async Task A_first_save_starts_from_a_version_the_template_has(int baseVersion)
    {
        var id = await PublishedAsync();
        await using var db = Context();

        var result = await Service(db).SaveDraftAsync(id, null, Vendor(), baseVersion: baseVersion);

        Assert.Equal(new FieldError("baseVersion", "Start the draft from a version this template has: 1."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task A_draft_refuses_missing_entries_and_keeps_missing_names_as_problems()
    {
        var id = await PublishedAsync();
        await using var db = Context();
        var holes = new TemplateDefinition { Sections = [null!], Fields = [Field("vendorName", "text"), null!] };
        var blanks = new TemplateDefinition
        {
            Sections = [new SectionDefinition { Key = null!, Title = null! }],
            Fields = [new FieldDefinition { Key = null!, Section = null!, Label = null!, Type = null! }],
        };

        var refused = await Service(db).SaveDraftAsync(id, null, holes);
        var saved = await Service(db).SaveDraftAsync(id, null, blanks);

        Assert.Equal([new FieldError("sections[0]", "Expected a section."), new FieldError("fields[1]", "Expected a field.")], refused.Errors);
        var draft = saved.Value!.Draft!;
        Assert.Equal(("", ""), (draft.Definition.Sections[0].Key, draft.Definition.Fields[0].Label));
        Assert.Equal(
            ["sections[0].key", "sections[0].title", "fields[0].key", "fields[0].label", "fields[0].section", "fields[0].type"],
            draft.Problems.Select(p => p.Path));
        await using var read = Context();
        Assert.Equal("", (await Service(read).GetDraftAsync(id)).Value!.Draft!.Definition.Fields[0].Key);
    }

    [Fact]
    public async Task A_template_not_yet_published_gets_its_first_version_only_from_its_draft()
    {
        await using var db = Context();
        var created = (await Service(db).CreateDraftTemplateAsync(new NewDraftTemplate("Cloud Service", TemplateAppliesTo.System, null))).Value!;

        var result = await Service(db).SaveNewVersionAsync(created.Template.Id, 0, Vendor());

        Assert.Equal((OperationStatus.Conflict, "This template isn't published yet. Publish its draft instead."), (result.Status, result.Message));
    }
}
