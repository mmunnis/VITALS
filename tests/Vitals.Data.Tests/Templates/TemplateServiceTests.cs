using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Templates;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Templates;

public sealed class TemplateServiceTests : IDisposable
{
    private static readonly TemplateDefinitionValidator Validator = new(FieldTypeRegistry.CreateDefault());

    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));
    private readonly TestUser _user = new();

    public void Dispose() => _database.Dispose();

    private TemplateService Service(VitalsDbContext db) => new(db, Validator, _clock, _user);

    private static FieldDefinition Field(string key, string type, string? settingsJson = null) => new()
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

    private static NewTemplate Vended(string name = "Vended System") =>
        new(name, TemplateAppliesTo.System, "Products bought from a vendor.", Vendor(Field("vendorName", "text")));

    private async Task<Guid> CreateAsync(NewTemplate? input = null)
    {
        await using var db = _database.CreateContext();
        return (await Service(db).CreateAsync(input ?? Vended())).Value!.Id;
    }

    [Fact]
    public async Task A_template_can_be_created_with_a_fixed_id_once()
    {
        var id = Guid.Parse("5eed0000-0000-7000-8000-0000000000f1");
        await using var db = _database.CreateContext();

        var created = await Service(db).CreateWithIdAsync(Vended(), id);
        var again = await Service(db).CreateWithIdAsync(Vended("Another name"), id);
        var invalid = await Service(db).CreateWithIdAsync(Vended(" "), Guid.Parse("5eed0000-0000-7000-8000-0000000000f2"));

        Assert.Equal((id, 1), (created.Value!.Id, created.Value.CurrentVersion));
        Assert.Equal((OperationStatus.Conflict, "A template with this id already exists."), (again.Status, again.Message));
        Assert.Equal(OperationStatus.Invalid, invalid.Status);
        Assert.Equal(id, (await db.TemplateVersions.SingleAsync()).TemplateId);
    }

    [Fact]
    public async Task Create_stores_version_1_with_the_acting_user_and_time()
    {
        var id = await CreateAsync();

        await using var read = _database.CreateContext();
        var template = await read.Templates.SingleAsync();
        var version = await read.TemplateVersions.SingleAsync();
        Assert.Equal((1, "Michael Munnis", TestData.Now), (template.CurrentVersion, template.CreatedBy, template.CreatedAt));
        Assert.Equal((id, 1, "Michael Munnis", TestData.Now), (version.TemplateId, version.Version, version.CreatedBy, version.CreatedAt));
        var details = (await Service(read).GetAsync(id)).Value!;
        Assert.Equal("Vended System", details.Name);
        Assert.Equal("vendorName", Assert.Single(details.Definition.Fields).Key);
    }

    [Fact]
    public async Task A_long_display_name_is_cut_to_the_column_length()
    {
        await using (var db = _database.CreateContext())
        {
            Assert.True((await new TemplateService(db, Validator, _clock, new TestUser(new string('n', 300))).CreateAsync(Vended())).IsOk);
        }

        await using var read = _database.CreateContext();
        var template = await read.Templates.SingleAsync();
        var version = await read.TemplateVersions.SingleAsync();
        Assert.All([template.CreatedBy, template.UpdatedBy, version.CreatedBy], name => Assert.Equal(ColumnLengths.UserName, name.Length));
    }

    [Fact]
    public async Task Create_trims_the_name_and_drops_a_blank_description()
    {
        await using var db = _database.CreateContext();

        var result = await Service(db).CreateAsync(new NewTemplate("  Interface  ", TemplateAppliesTo.Component, "   ", new TemplateDefinition()));

        Assert.Equal(("Interface", (string?)null, TemplateAppliesTo.Component), (result.Value!.Name, result.Value.Description, result.Value.AppliesTo));
    }

    [Fact]
    public async Task Create_reports_invalid_input_at_its_paths()
    {
        await using var db = _database.CreateContext();

        var result = await Service(db).CreateAsync(new NewTemplate(" ", (TemplateAppliesTo)7, new string('d', 2001), Vendor(Field("legacy", "hologram"))));

        Assert.Equal(OperationStatus.Invalid, result.Status);
        Assert.Equal(
            [
                new FieldError("name", "Enter a name."),
                new FieldError("appliesTo", "Choose System or Component."),
                new FieldError("description", "Use at most 2000 characters."),
                new FieldError("fields[0].type", "Unknown field type 'hologram'."),
            ],
            result.Errors);
        Assert.Empty(await db.Templates.ToListAsync());
    }

    [Fact]
    public async Task Create_rejects_a_name_in_use_ignoring_case()
    {
        await CreateAsync();
        await using var db = _database.CreateContext();

        var result = await Service(db).CreateAsync(Vended("  vended SYSTEM "));

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal("A template named Vended System already exists.", result.Message);
    }

    [Fact]
    public async Task Create_may_reuse_the_name_of_an_archived_template()
    {
        var id = await CreateAsync();
        await using var db = _database.CreateContext();
        Assert.True((await Service(db).ArchiveAsync(id)).IsOk);

        var result = await Service(db).CreateAsync(Vended());

        Assert.True(result.IsOk);
    }

    [Fact]
    public async Task Saving_creates_the_next_version_and_keeps_the_old_one()
    {
        var id = await CreateAsync();
        _clock.Advance(TimeSpan.FromHours(1));
        await using (var db = _database.CreateContext())
        {
            var result = await Service(db).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text"), Field("contractNumber", "text")));
            Assert.Equal(2, result.Value!.CurrentVersion);
        }

        await using var read = _database.CreateContext();
        var current = (await Service(read).GetAsync(id)).Value!;
        var first = (await Service(read).GetVersionAsync(id, 1)).Value!;
        Assert.Equal(["vendorName", "contractNumber"], current.Definition.Fields.Select(f => f.Key));
        Assert.Equal(TestData.Now.AddHours(1), current.UpdatedAt);
        Assert.Equal("vendorName", Assert.Single(first.Definition.Fields).Key);
        Assert.Equal(TestData.Now, first.CreatedAt);
    }

    [Fact]
    public async Task A_stale_expected_version_is_a_conflict()
    {
        var id = await CreateAsync();
        await using var db = _database.CreateContext();
        Assert.True((await Service(db).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text")))).IsOk);

        var result = await Service(db).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text")));

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal("Someone else saved version 2 of this template. Reload it and make your changes again.", result.Message);
        Assert.Equal(2, result.CurrentVersion);
    }

    [Fact]
    public async Task A_field_type_is_checked_against_every_earlier_version()
    {
        var id = await CreateAsync();
        await using var db = _database.CreateContext();
        Assert.True((await Service(db).SaveNewVersionAsync(id, 1, Vendor())).IsOk);

        var result = await Service(db).SaveNewVersionAsync(id, 2, Vendor(Field("vendorName", "number")));

        Assert.Equal(new FieldError("fields[0].type", TemplateDefinitionValidator.TypeChangeMessage), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Saving_a_missing_template_is_not_found()
    {
        await using var db = _database.CreateContext();

        var result = await Service(db).SaveNewVersionAsync(Guid.NewGuid(), 1, Vendor());

        Assert.Equal(OperationStatus.NotFound, result.Status);
        Assert.Equal("This template does not exist.", result.Message);
    }

    [Fact]
    public async Task An_archived_template_cannot_get_a_new_version()
    {
        var id = await CreateAsync();
        await using var db = _database.CreateContext();
        await Service(db).ArchiveAsync(id);

        var result = await Service(db).SaveNewVersionAsync(id, 1, Vendor());

        Assert.Equal("This template is archived, so it can't be changed.", result.Message);
        Assert.Null(result.CurrentVersion);
    }

    [Fact]
    public async Task A_version_saved_by_someone_else_at_the_same_moment_is_a_conflict()
    {
        var id = await CreateAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = _database.CreateContext();
            Assert.True((await Service(other).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text"), Field("rival", "text")))).IsOk);
        });

        await using (var db = _database.CreateContext(rival))
        {
            var result = await Service(db).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text"), Field("mine", "text")));
            Assert.Equal("Someone else saved version 2 of this template. Reload it and make your changes again.", result.Message);
            Assert.Equal(2, result.CurrentVersion);
        }

        await using var read = _database.CreateContext();
        Assert.Contains((await Service(read).GetAsync(id)).Value!.Definition.Fields, f => f.Key == "rival");
        Assert.Equal(2, await read.TemplateVersions.CountAsync());
    }

    [Theory]
    [InlineData(1, "This template is used by 1 record, so it can't be archived.")]
    [InlineData(2, "This template is used by 2 records, so it can't be archived.")]
    public async Task Archiving_is_blocked_while_records_use_the_template(int records, string message)
    {
        await CreateAsync();
        await using var db = _database.CreateContext();
        var template = await db.Templates.SingleAsync();
        for (var i = 0; i < records; i++)
        {
            db.Add(TestData.System(template, $"System {i}"));
        }

        var archived = TestData.System(template, "Old system");
        archived.IsArchived = true;
        db.Add(archived);
        await db.SaveChangesAsync();

        var result = await Service(db).ArchiveAsync(template.Id);

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal(message, result.Message);
    }

    [Fact]
    public async Task Archived_templates_are_listed_only_on_request()
    {
        var id = await CreateAsync();
        await CreateAsync(new NewTemplate("Interface", TemplateAppliesTo.Component, null, new TemplateDefinition()));
        await using var db = _database.CreateContext();

        var result = await Service(db).ArchiveAsync(id);

        Assert.True(result.Value!.IsArchived);
        Assert.Equal(["Interface"], (await Service(db).ListAsync()).Select(t => t.Name));
        Assert.Equal(["Interface", "Vended System"], (await Service(db).ListAsync(includeArchived: true)).Select(t => t.Name));
    }

    [Fact]
    public async Task Missing_templates_and_versions_are_not_found()
    {
        var id = await CreateAsync();
        await using var db = _database.CreateContext();

        Assert.Equal(OperationStatus.NotFound, (await Service(db).GetAsync(Guid.NewGuid())).Status);
        Assert.Equal("This template version does not exist.", (await Service(db).GetVersionAsync(id, 2)).Message);
        Assert.Equal(OperationStatus.NotFound, (await Service(db).ArchiveAsync(Guid.NewGuid())).Status);
    }

    [Fact]
    public void Definitions_are_stored_as_camel_case_json_with_their_settings()
    {
        var definition = Vendor(Field("certificates", "list", """{"itemType":"certificate"}"""));

        var json = TemplateDefinitionJson.Serialize(definition);
        var read = TemplateDefinitionJson.Deserialize(json);

        Assert.StartsWith("""{"sections":[{"key":"vendor","title":"Vendor","order":40}],"fields":[{"key":"certificates",""", json);
        Assert.Equal("certificate", read.Fields[0].Settings!["itemType"]!.GetValue<string>());
    }

    [Fact]
    public async Task Archiving_a_template_changed_by_someone_else_at_the_same_moment_is_a_conflict()
    {
        var id = await CreateAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = _database.CreateContext();
            Assert.True((await Service(other).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text"), Field("rival", "text")))).IsOk);
        });

        await using (var db = _database.CreateContext(rival))
        {
            var result = await Service(db).ArchiveAsync(id);
            Assert.Equal(OperationStatus.Conflict, result.Status);
            Assert.Equal("Someone else changed this template. Reload it and try again.", result.Message);
        }

        await using var read = _database.CreateContext();
        Assert.False((await read.Templates.SingleAsync()).IsArchived);
    }

    [Fact]
    public async Task A_missing_definition_is_reported_before_the_template_is_looked_up()
    {
        await using var db = _database.CreateContext();

        var result = await Service(db).SaveNewVersionAsync(Guid.NewGuid(), 1, null!);

        Assert.Equal(new FieldError("definition", "Add a template definition."), Assert.Single(result.Errors));
    }
}
