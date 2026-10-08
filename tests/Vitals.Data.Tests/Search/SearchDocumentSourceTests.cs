using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Core.Search;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Search;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Search;

/// <summary>What is indexed (sub-project 4 spec 4a): records, field values and list items, knowledge entries and attachments' pages.</summary>
public sealed class SearchDocumentSourceTests : RecordTestBase
{
    private const string Thumbprint = "3A:7F:00:11:22:33:44:55:66:77:88:99:AA:BB:CC:DD:EE:FF:01:02";

    private static readonly string HarborValues = $$"""
        {
          "vendorName": "Northwind Payroll Services",
          "longDescription": "<p>Harbor HR runs payroll for <strong>Riverton County</strong>.</p>",
          "environments": [
            { "host": "hrapp01.riverton.example", "aliases": ["hr.riverton.example"], "ips": ["10.20.30.41"], "role": "Application", "environment": "Production" },
            { "host": "hrapp-dev.riverton.example", "environment": "Development" }
          ],
          "certificates": [ { "subject": "CN=hr.riverton.example", "issuer": "Riverton CA", "thumbprint": "{{Thumbprint}}", "expiresOn": "2027-01-01" } ]
        }
        """;

    private async Task<IReadOnlyList<SearchDocument>> DocumentsAsync(params Guid[] systems)
    {
        await using var db = Database.CreateContext();
        return await new SearchDocumentSource(db, Registry, NullLogger<SearchDocumentSource>.Instance).ForSystemsAsync(systems);
    }

    [Fact]
    public async Task A_system_is_indexed_by_its_name_aliases_short_description_and_owner()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: HarborValues) with
        {
            Aliases = ["HHR", "Harbor"],
            ShortDescription = "Payroll and HR for county staff",
            OwnerName = "Dana Whitfield",
        });

        var document = Assert.Single(await DocumentsAsync(system.Id), d => d.Kind == SearchHitKind.System);

        Assert.Equal(($"record:{system.Id}", "Harbor HR"), (document.Id, document.Title));
        Assert.Equal(
            [
                new SearchPart(SearchPartKind.SystemName, "Name", "Harbor HR"),
                new SearchPart(SearchPartKind.SystemName, "Alias", "HHR"),
                new SearchPart(SearchPartKind.SystemName, "Alias", "Harbor"),
                new SearchPart(SearchPartKind.Short, "Short description", "Payroll and HR for county staff"),
                new SearchPart(SearchPartKind.Short, "Owner", "Dana Whitfield"),
            ],
            document.Parts);
        Assert.Equal(["development", "production"], document.Record.Environments);
        Assert.Equal(
            new SearchRecord(system.Id, "Harbor HR", true, system.Id, "Harbor HR", null, null, "vended", "a", SystemTemplateId, "Dana Whitfield", document.Record.Environments, false),
            document.Record);
    }

    [Fact]
    public async Task A_component_carries_its_systems_name_type_and_class_and_ranks_as_a_component()
    {
        var system = await CreateSystemAsync(SystemInput(classCode: "B"));
        var parent = await CreateComponentAsync(system.Id, ComponentInput("Interfaces"));
        var component = await CreateComponentAsync(system.Id, ComponentInput("Payroll export feed", parentComponentId: parent.Id));

        var document = Assert.Single(await DocumentsAsync(system.Id), d => d.Id == $"record:{component.Id}");

        Assert.Equal(SearchHitKind.Component, document.Kind);
        Assert.Equal([new SearchPart(SearchPartKind.ComponentName, "Name", "Payroll export feed")], document.Parts);
        Assert.Equal(
            (component.Id, false, system.Id, "Harbor HR", (Guid?)parent.Id, "Interfaces", "vended", "b"),
            (document.Record.Id, document.Record.IsSystem, document.Record.SystemId, document.Record.SystemName, document.Record.ParentComponentId, document.Record.ParentComponentName, document.Record.TypeCode, document.Record.ClassCode));
    }

    [Fact]
    public async Task Field_values_are_indexed_one_by_one_and_a_lists_items_each_with_their_exact_terms()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: HarborValues));

        var documents = (await DocumentsAsync(system.Id)).Where(d => d.Kind == SearchHitKind.Field).ToList();

        var vendor = Assert.Single(documents, d => d.Field!.Key == "vendorName");
        Assert.Equal(($"field:{system.Id}:vendorName", "Vendor name"), (vendor.Id, vendor.Title));
        Assert.Equal([new SearchPart(SearchPartKind.Short, "In Vendor name", "Northwind Payroll Services")], vendor.Parts);
        Assert.Equal(new SearchFieldInfo("vendorName", "Vendor name", "Vendor", "text", null, null), vendor.Field);

        var description = Assert.Single(documents, d => d.Field!.Key == "longDescription");
        Assert.Equal(SearchPartKind.Long, Assert.Single(description.Parts).Kind);
        Assert.Contains("Riverton County", description.Parts[0].Text, StringComparison.Ordinal);

        var servers = documents.Where(d => d.Field!.Key == "environments").ToList();
        Assert.Equal(["hrapp01.riverton.example", "hrapp-dev.riverton.example"], servers.Select(s => s.Title));
        Assert.Equal(("Servers", "Environments", "server"), (servers[0].Field!.Label, servers[0].Field!.Section, servers[0].Field!.Type));
        Assert.NotNull(servers[0].Field!.ItemId);
        Assert.Equal(
            [ExactTerms.Host("hrapp01.riverton.example"), ExactTerms.Host("hr.riverton.example"), ExactTerms.Ip("10.20.30.41"), new ExactTerm("host:hrapp01", "Host name", "hrapp01.riverton.example")],
            servers[0].Exact);
        Assert.Contains(new SearchPart(SearchPartKind.Short, "In Servers", "Application"), servers[0].Parts);
        Assert.Equivalent(new SearchHostInfo("hrapp01.riverton.example", ["hr.riverton.example"], "Production", ["10.20.30.41"]), servers[0].Field!.Host, strict: true);
        Assert.Equivalent(new SearchHostInfo("hrapp-dev.riverton.example", [], "Development", []), servers[1].Field!.Host, strict: true);
        Assert.All(documents, d => Assert.Equal(TestData.Now, d.Date));

        var certificate = Assert.Single(documents, d => d.Field!.Key == "certificates");
        Assert.Equal("CN=hr.riverton.example", certificate.Title);
        Assert.Contains(ExactTerms.Thumbprint(Thumbprint), certificate.Exact);
    }

    [Fact]
    public async Task A_secret_is_indexed_by_what_every_reader_sees_and_never_its_value()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_harbor_sftp", "usedBy": "Payroll export feed", "location": "kv/apps/harbor/sftp", "owner": "Dana Whitfield" } ] }
            """));
        await using (var db = Context())
        {
            var record = await db.Records.SingleAsync(r => r.Id == component.Id);
            var secretId = Core.Records.RecordDocument.FromJson(record.Document).Values["secrets"]![0]!["id"]!.GetValue<string>();
            db.SecretValues.Add(new SecretValueEntity
            {
                RecordId = component.Id,
                FieldKey = "secrets",
                ItemId = Guid.Parse(secretId),
                Ciphertext = "S3cret-Value-Never-Indexed"u8.ToArray(),
                Nonce = new byte[12],
                Tag = new byte[16],
                KeyId = "k1",
                UpdatedAt = TestData.Now,
                UpdatedBy = "Test",
            });
            await db.SaveChangesAsync();
        }

        var documents = await DocumentsAsync(system.Id);

        var secret = Assert.Single(documents, d => d.Field?.Key == "secrets");
        Assert.Equal(("svc_harbor_sftp", "secret"), (secret.Title, secret.Field!.Type));
        Assert.Equal(["svc_harbor_sftp", "Payroll export feed", "kv/apps/harbor/sftp"], secret.Parts.Select(p => p.Text));
        Assert.DoesNotContain(documents, d => System.Text.Json.JsonSerializer.Serialize(d).Contains("S3cret", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_knowledge_entry_is_indexed_by_its_title_tags_text_and_number()
    {
        var system = await CreateSystemAsync();
        KnowledgeEntryDetails entry;
        Clock.Advance(TimeSpan.FromDays(2));
        await using (var db = Context())
        {
            entry = (await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(system.Id, new()
            {
                Title = "Payroll export fails with SFTP timeout",
                Symptoms = "<p>The nightly export logs <em>Connection timed out</em> at 02:00.</p>",
                Cause = "<p>A firewall rule was reset.</p>",
                Solution = "<p>Restore rule RIV-HR-SFTP.</p>",
                Tags = ["payroll", "sftp"],
            })).Value!;
        }

        var documents = await DocumentsAsync(system.Id);
        var document = Assert.Single(documents, d => d.Kind == SearchHitKind.KnowledgeEntry);

        Assert.Equal(($"kb:{entry.Id}", "Payroll export fails with SFTP timeout"), (document.Id, document.Title));
        Assert.Equal((TestData.Now.AddDays(2), TestData.Now), (document.Date, documents.Single(d => d.Kind == SearchHitKind.System).Date));
        Assert.Equal(new SearchKnowledgeInfo(entry.Id, entry.Number, entry.DisplayNumber, entry.Title), document.Knowledge);
        Assert.Equal([ExactTerms.Knowledge(entry.Number)], document.Exact);
        Assert.Equal(
            [
                (SearchPartKind.KnowledgeTitle, "KB title", "Payroll export fails with SFTP timeout"),
                (SearchPartKind.Short, "Tags", "payroll, sftp"),
                (SearchPartKind.Long, "In symptoms", "The nightly export logs Connection timed out at 02:00."),
                (SearchPartKind.Long, "In cause", "A firewall rule was reset."),
                (SearchPartKind.Long, "In solution", "Restore rule RIV-HR-SFTP."),
            ],
            document.Parts.Select(p => (p.Kind, p.Reason, p.Text.Trim())));
    }

    [Fact]
    public async Task An_attachment_is_indexed_by_its_name_and_each_page_sheet_or_slide()
    {
        var system = await CreateSystemAsync();
        var runbook = await AddAttachmentAsync(system.Id, "runbook.pdf", (1, null, "Restart the export"), (2, null, "Escalate to Northwind"));
        var servers = await AddAttachmentAsync(system.Id, "servers.xlsx", (1, "Servers", "hrapp01"));
        var picture = await AddAttachmentAsync(system.Id, "diagram.png", (0, null, null));

        var documents = (await DocumentsAsync(system.Id)).Where(d => d.Kind == SearchHitKind.Attachment).ToList();

        Assert.Equal(
            [
                ($"file:{runbook}", "File name", "runbook.pdf", 0),
                ($"file:{runbook}:1", "In runbook.pdf, page 1", "Restart the export", 1),
                ($"file:{runbook}:2", "In runbook.pdf, page 2", "Escalate to Northwind", 2),
                ($"file:{servers}", "File name", "servers.xlsx", 0),
                ($"file:{servers}:1", "In servers.xlsx, sheet Servers", "hrapp01", 1),
                ($"file:{picture}", "File name", "diagram.png", 0),
            ],
            documents.Select(d => (d.Id, Assert.Single(d.Parts).Reason, d.Parts[0].Text, d.Attachment!.Page)));
        Assert.All(documents, d => Assert.Equal(d.Attachment!.FileName, d.Title));
        Assert.All(documents, d => Assert.Equal((TestData.Now.AddHours(1), 2048L), (d.Date, d.Attachment!.SizeBytes)));
    }

    [Fact]
    public async Task Archived_records_are_indexed_as_archived_and_records_lead_to_their_systems()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id);
        var other = await CreateSystemAsync(SystemInput("Riverton ERP"));
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        await using var read = Database.CreateContext();
        var source = new SearchDocumentSource(read, Registry, NullLogger<SearchDocumentSource>.Instance);
        Assert.All(await source.ForSystemsAsync([system.Id]), d => Assert.True(d.Record.IsArchived));
        Assert.Equal(new[] { system.Id, other.Id }.Order(), await source.SystemIdsAsync());
        Assert.Equal([system.Id], await source.SystemsOfAsync([component.Id, system.Id]));
        Assert.Empty(await source.ForSystemsAsync([Guid.NewGuid()]));
    }

    [Fact]
    public async Task A_record_whose_values_cannot_be_read_is_still_found_by_its_name_and_logged()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: HarborValues));
        var other = await CreateSystemAsync(SystemInput("Riverton ERP", valuesJson: """{ "vendorName": "Contoso" }"""));
        await using (var db = Database.CreateContext())
        {
            await db.Records.Where(r => r.Id == system.Id).ExecuteUpdateAsync(u => u.SetProperty(r => r.Document, "{ not json"));
        }

        var log = new TestLogger<SearchDocumentSource>();
        await using var read = Database.CreateContext();
        var documents = await new SearchDocumentSource(read, Registry, log).ForSystemsAsync([system.Id, other.Id]);

        Assert.Equal([$"record:{system.Id}"], documents.Where(d => d.Record.Id == system.Id).Select(d => d.Id));
        Assert.Contains(documents, d => d.Field?.Key == "vendorName" && d.Record.Id == other.Id);
        Assert.Single(log.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning && e.Message.Contains(system.Id.ToString(), StringComparison.Ordinal));
    }

    private async Task<Guid> AddAttachmentAsync(Guid recordId, string fileName, params (int Page, string? Name, string? Text)[] pages)
    {
        await using var db = Context();
        var attachment = new AttachmentEntity
        {
            RecordId = recordId,
            FileName = fileName,
            ContentType = "application/octet-stream",
            SizeBytes = 2048,
            Sha256 = new string('0', 64),
            StoragePath = Guid.CreateVersion7().ToString("N"),
            UploadedAt = TestData.Now.AddHours(1),
            UploadedBy = "Test",
        };
        db.Attachments.Add(attachment);
        db.AttachmentText.AddRange(pages.Select(p => new AttachmentTextEntity
        {
            AttachmentId = attachment.Id,
            Page = p.Page,
            Name = p.Name,
            Text = p.Text,
            Status = p.Text is null ? Core.Search.ExtractionStatus.NotRead : Core.Search.ExtractionStatus.Extracted,
            ExtractedAt = TestData.Now,
        }));
        await db.SaveChangesAsync();
        return attachment.Id;
    }
}
