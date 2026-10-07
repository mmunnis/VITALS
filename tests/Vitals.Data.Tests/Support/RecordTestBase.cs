using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Search;
using Vitals.Core.Templates;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Search;
using Vitals.Data.Templates;
using Vitals.Search.Extraction;

namespace Vitals.Data.Tests.Support;

/// <summary>
/// A fresh database with the default lookups, a system template ("Vended System") and a component template
/// ("Interface"), and builders for the record services. Every test class that works with records derives from it.
/// </summary>
public abstract class RecordTestBase(TestDatabase database) : IAsyncLifetime
{
    /// <summary>Vendor fields: a required text, a watched date, a list of certificates and a record link.</summary>
    public const string SystemDefinition = """
        {
          "sections": [ { "key": "vendor", "title": "Vendor", "order": 40 } ],
          "fields": [
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "required": true, "order": 10 },
            { "key": "renewalDate", "section": "vendor", "label": "Renewal date", "type": "date", "settings": { "watch": true }, "order": 20 },
            { "key": "certificates", "section": "vendor", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 30 },
            { "key": "upstream", "section": "vendor", "label": "Upstream system", "type": "recordLink", "order": 40 }
          ]
        }
        """;

    /// <summary>A schedule and a list of secrets.</summary>
    public const string ComponentDefinition = """
        {
          "sections": [ { "key": "job", "title": "Job", "order": 40 } ],
          "fields": [
            { "key": "schedule", "section": "job", "label": "Schedule", "type": "text", "order": 10 },
            { "key": "secrets", "section": "job", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """;

    protected static readonly FieldTypeRegistry Registry = FieldTypeRegistry.CreateDefault();

    /// <summary>Reads uploads' text for search, as the API's does.</summary>
    protected static readonly IAttachmentTextExtractor TextExtractor = new AttachmentTextExtractor();

    protected static readonly DateOnly Today = DateOnly.FromDateTime(TestData.Now);

    protected RecordTestBase()
        : this(new TestDatabase())
    {
    }

    protected TestDatabase Database { get; } = database;

    protected FakeTimeProvider Clock { get; } = new(new DateTimeOffset(TestData.Now));

    protected ICurrentUser User { get; } = new TestUser();

    protected Guid SystemTemplateId { get; private set; }

    protected Guid ComponentTemplateId { get; private set; }

    public async Task InitializeAsync()
    {
        await using var db = Context();
        await TestData.AddDefaultLookupsAsync(db);
        SystemTemplateId = await AddTemplateAsync(db, "Vended System", TemplateAppliesTo.System, SystemDefinition);
        ComponentTemplateId = await AddTemplateAsync(db, "Interface", TemplateAppliesTo.Component, ComponentDefinition);
    }

    public Task DisposeAsync()
    {
        Database.Dispose();
        return Task.CompletedTask;
    }

    /// <summary>
    /// A context that writes audit events and change feed rows as the app's do: the acting user is <see cref="User"/>
    /// and the time is <see cref="Clock"/>'s.
    /// </summary>
    protected VitalsDbContext Context(params IInterceptor[] more) => Database.CreateContext([new AuditInterceptor(User, Clock), new SearchChangeInterceptor(Clock), .. more]);

    /// <summary>Every audit event stored so far.</summary>
    protected async Task<List<AuditEventEntity>> AuditEventsAsync()
    {
        await using var db = Database.CreateContext();
        return await db.AuditEvents.AsNoTracking().ToListAsync();
    }

    protected static TemplateDefinition Definition(string json) => JsonSerializer.Deserialize<TemplateDefinition>(json, VitalsJson.Options)!;

    protected static RecordDocument Doc(string valuesJson) => new() { Values = JsonNode.Parse(valuesJson)!.AsObject() };

    protected static string Describe<T>(OperationResult<T> result)
        where T : notnull =>
        $"{result.Status}: {result.Message} {string.Join("; ", result.Errors.Select(e => $"{e.Path}: {e.Message}"))}";

    protected TemplateService Templates(VitalsDbContext db) => new(db, new TemplateDefinitionValidator(Registry), Clock, User);

    protected RecordService Records(VitalsDbContext db) =>
        new(db, Registry, new DocumentProcessor(Registry), new RecordProjector(Registry), TestServices.ReviewSchedule(db), Clock, User);

    protected async Task<Guid> AddTemplateAsync(VitalsDbContext db, string name, TemplateAppliesTo appliesTo, string definitionJson)
    {
        var result = await Templates(db).CreateAsync(new NewTemplate(name, appliesTo, null, Definition(definitionJson)));
        Assert.True(result.IsOk, Describe(result));
        return result.Value!.Id;
    }

    protected RecordInput SystemInput(string name = "Harbor HR", string valuesJson = "{}", string classCode = "A") => new()
    {
        Name = name,
        TypeCode = "Vended",
        ClassCode = classCode,
        TemplateId = SystemTemplateId,
        Document = Doc(valuesJson),
    };

    protected RecordInput ComponentInput(string name = "Payroll export feed", Guid? parentComponentId = null, string valuesJson = "{}") => new()
    {
        Name = name,
        TemplateId = ComponentTemplateId,
        Placement = parentComponentId is null ? null : new ComponentPlacement(parentComponentId, 0),
        Document = Doc(valuesJson),
    };

    protected async Task<RecordDetails> CreateSystemAsync(RecordInput? input = null)
    {
        await using var db = Context();
        var result = await Records(db).CreateSystemAsync(input ?? SystemInput());
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    protected async Task<RecordDetails> CreateComponentAsync(Guid systemId, RecordInput? input = null)
    {
        await using var db = Context();
        var result = await Records(db).CreateComponentAsync(systemId, input ?? ComponentInput());
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    /// <summary>
    /// What an editor's client sends back after changing nothing: the record as read, with its stamp. A component's
    /// placement is left out, so the save keeps it where it is.
    /// </summary>
    protected static RecordInput Edit(RecordDetails details) => new()
    {
        Name = details.Name,
        ShortDescription = details.ShortDescription,
        Aliases = [.. details.Aliases],
        TypeCode = details.TypeCode,
        ClassCode = details.ClassCode,
        OwnerName = details.OwnerName,
        OwnerEmail = details.OwnerEmail,
        TemplateId = details.TemplateId,
        Document = details.Document.Clone(),
        ConcurrencyStamp = details.ConcurrencyStamp,
    };
}
