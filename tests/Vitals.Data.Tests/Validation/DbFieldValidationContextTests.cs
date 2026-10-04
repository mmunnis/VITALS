using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;
using Vitals.Data.Validation;

namespace Vitals.Data.Tests.Validation;

public sealed class DbFieldValidationContextTests : IAsyncLifetime
{
    private readonly TestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await using var db = _database.CreateContext();
        await TestData.AddDefaultLookupsAsync(db);
    }

    public Task DisposeAsync()
    {
        _database.Dispose();
        return Task.CompletedTask;
    }

    private static RecordDocument Document(string valuesJson) => new() { Values = JsonNode.Parse(valuesJson)!.AsObject() };

    [Fact]
    public async Task Environment_codes_ignore_case_and_include_inactive_ones()
    {
        await using var db = _database.CreateContext();
        (await db.LookupValues.SingleAsync(l => l.Code == "Integration")).IsActive = false;
        await db.SaveChangesAsync();

        var context = await DbFieldValidationContext.CreateAsync(db, null, new RecordDocument());

        Assert.True(context.IsKnownEnvironment("production"));
        Assert.True(context.IsKnownEnvironment("Integration"));
        Assert.False(context.IsKnownEnvironment("Staging"));
        Assert.False(context.IsKnownEnvironment("depends-on"));
    }

    [Fact]
    public async Task Codes_report_their_stored_spelling()
    {
        await using var db = _database.CreateContext();
        (await db.LookupValues.SingleAsync(l => l.Code == "Integration")).IsActive = false;
        await db.SaveChangesAsync();

        var context = await DbFieldValidationContext.CreateAsync(db, null, new RecordDocument());

        Assert.Equal("Production", context.CanonicalEnvironment(" production "));
        Assert.Equal("Integration", context.CanonicalEnvironment("INTEGRATION"));
        Assert.Null(context.CanonicalEnvironment("Staging"));
        Assert.Equal("depends-on", context.CanonicalLinkType("Depends-On"));
        Assert.Null(context.CanonicalLinkType("Production"));
    }

    [Fact]
    public async Task Link_type_codes_ignore_case_and_include_inactive_ones()
    {
        await using var db = _database.CreateContext();
        (await db.LookupValues.SingleAsync(l => l.Code == "replaced-by")).IsActive = false;
        await db.SaveChangesAsync();

        var context = await DbFieldValidationContext.CreateAsync(db, null, new RecordDocument());

        Assert.True(context.IsKnownLinkType("DEPENDS-ON"));
        Assert.True(context.IsKnownLinkType("replaced-by"));
        Assert.False(context.IsKnownLinkType("blocks"));
        Assert.False(context.IsKnownLinkType("Production"));
    }

    [Fact]
    public async Task Only_the_record_s_own_attachments_belong_to_it()
    {
        await using var db = _database.CreateContext();
        var harbor = await TestData.AddSystemAsync(db);
        var erp = TestData.System(await db.Templates.SingleAsync(), "Riverton ERP");
        db.Add(erp);
        var diagram = Attachment(harbor.Id, "harbor-architecture.png");
        var other = Attachment(erp.Id, "erp-contract.pdf");
        db.AddRange(diagram, other);
        await db.SaveChangesAsync();

        var context = await DbFieldValidationContext.CreateAsync(db, harbor.Id, new RecordDocument());
        var newRecord = await DbFieldValidationContext.CreateAsync(db, null, new RecordDocument());

        Assert.True(context.IsRecordAttachment(diagram.Id));
        Assert.False(context.IsRecordAttachment(other.Id));
        Assert.False(newRecord.IsRecordAttachment(diagram.Id));
    }

    [Fact]
    public async Task Records_referenced_anywhere_in_the_document_are_looked_up()
    {
        await using var db = _database.CreateContext();
        await TestData.AddSystemAsync(db);
        var template = await db.Templates.SingleAsync();
        var erp = TestData.System(template, "Riverton ERP");
        var peopleTrack = TestData.System(template, "PeopleTrack");
        db.AddRange(erp, peopleTrack);
        await db.SaveChangesAsync();
        var missing = Guid.NewGuid();
        var document = Document($$"""
            {
              "upstream": { "id": "{{Guid.NewGuid()}}", "recordId": "{{erp.Id.ToString().ToUpperInvariant()}}" },
              "dependencies": [ { "id": "{{Guid.NewGuid()}}", "recordId": "{{missing}}", "linkType": "depends-on" } ],
              "notes": { "recordId": "not-a-guid", "other": 42 }
            }
            """);

        var context = await DbFieldValidationContext.CreateAsync(db, null, document);

        Assert.True(context.RecordExists(erp.Id));
        Assert.False(context.RecordExists(missing));
        Assert.False(context.RecordExists(peopleTrack.Id));
    }

    [Fact]
    public void Referenced_record_ids_are_found_at_any_depth()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var values = JsonNode.Parse($$$"""{"x":[{"y":{"recordId":"{{{a}}}"}},[{"recordId":"{{{b}}}"}]],"recordId":7,"z":{"RecordId":"{{{c}}}"}}""");

        Assert.Equal(new HashSet<Guid> { a, b, c }, DbFieldValidationContext.ReferencedRecordIds(values));
    }

    [Fact]
    public async Task The_document_processor_validates_against_the_database()
    {
        await using var db = _database.CreateContext();
        var missing = Guid.NewGuid();
        var template = new TemplateDefinition
        {
            Fields = [new FieldDefinition { Key = "upstream", Section = "overview", Label = "Upstream system", Type = "recordLink" }],
        };
        var document = Document($$"""
            {
              "upstream": { "recordId": "{{missing}}" },
              "environments": [ { "host": "hrapp-p01.corp.riverton.gov", "environment": "production" } ]
            }
            """);
        var context = await DbFieldValidationContext.CreateAsync(db, null, document);

        var result = new DocumentProcessor(FieldTypeRegistry.CreateDefault()).Process(document, template, context);

        Assert.Equal(new FieldError("values.upstream.recordId", "The linked system or component no longer exists."), Assert.Single(result.Errors));
    }

    private static AttachmentEntity Attachment(Guid recordId, string fileName) => new()
    {
        RecordId = recordId,
        FileName = fileName,
        ContentType = "application/octet-stream",
        SizeBytes = 1024,
        Sha256 = new string('a', 64),
        StoragePath = Guid.NewGuid().ToString("N"),
        UploadedAt = TestData.Now,
        UploadedBy = "Test",
    };

    [Fact]
    public async Task A_record_id_property_is_found_whatever_its_casing()
    {
        await using var db = _database.CreateContext();
        await TestData.AddSystemAsync(db);
        var erp = TestData.System(await db.Templates.SingleAsync(), "Riverton ERP");
        db.Add(erp);
        await db.SaveChangesAsync();
        var template = new TemplateDefinition
        {
            Fields = [new FieldDefinition { Key = "upstream", Section = "overview", Label = "Upstream system", Type = "recordLink" }],
        };
        var document = RecordDocument.FromJson($$$$"""{"values":{"upstream":{"RecordId":"{{{{erp.Id}}}}"}}}""");
        var context = await DbFieldValidationContext.CreateAsync(db, null, document);

        var result = new DocumentProcessor(FieldTypeRegistry.CreateDefault()).Process(document, template, context);

        Assert.True(context.RecordExists(erp.Id));
        Assert.Empty(result.Errors);
    }
}
