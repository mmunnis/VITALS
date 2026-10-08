using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vitals.Core;
using Vitals.Core.Export;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Export;
using Vitals.Data.Knowledge;
using Vitals.Data.Records;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Export;

/// <summary>
/// The export document and data built from the sample data (sub-project 3 spec 6): the options, empty fields and sections
/// left out, section order, archived records, image caps, and that no secret value is ever read.
/// </summary>
public sealed class ExportBuilderTests : IAsyncLifetime
{
    private readonly SeedingHost _host = new();

    public async Task InitializeAsync()
    {
        await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => seeder.SeedAsync());
        await _host.RunAsync<SampleDataSeeder, bool>(seeder => seeder.SeedAsync());
    }

    public Task DisposeAsync()
    {
        _host.Dispose();
        return Task.CompletedTask;
    }

    private Task<Guid> IdAsync(string name) => _host.ReadAsync(db => db.Records.Where(r => r.Name == name).Select(r => r.Id).SingleAsync());

    private async Task<ExportBundle> BuildAsync(string name, ExportOptions options)
    {
        var id = await IdAsync(name);
        var result = await _host.RunAsync<ExportBuilder, OperationResult<ExportBundle>>(builder => builder.BuildAsync(id, options));
        Assert.True(result.IsOk, result.Message);
        return result.Value!;
    }

    /// <summary>Everything a renderer or the JSON exporter could write, as one text.</summary>
    private static string Everything(ExportBundle bundle) =>
        JsonSerializer.Serialize<object>(bundle.Document, VitalsJson.Options) + JsonSerializer.Serialize<object>(bundle.Data, VitalsJson.Options) + string.Join(" ", Texts(bundle.Document));

    private static IEnumerable<string> Texts(ExportDocument document) =>
        document.Sections.SelectMany(s => Flatten(s.Blocks)).Concat(document.Title.Pinned.SelectMany(r => Flatten(r.Value)));

    private static IEnumerable<string> Flatten(IEnumerable<ExportBlock> blocks) => blocks.SelectMany(b => b switch
    {
        ParagraphBlock p => [ExportValues.PlainText(p.Inlines)],
        KeyValueBlock kv => kv.Rows.SelectMany(r => Flatten(r.Value).Prepend(r.Label).Append(r.Note ?? string.Empty)),
        CardBlock c => c.Rows.SelectMany(r => Flatten(r.Value)).Prepend(c.Title),
        ValueSlotBlock v => [v.Text],
        TableBlock t => t.Rows.OfType<ExportDataRow>().SelectMany(r => r.Cells.Select(ExportValues.PlainText)),
        ComponentBlock c => c.Parts.SelectMany(p => Flatten(p.Blocks)).Prepend(c.Name),
        KnowledgeEntryBlock k => k.Body.SelectMany(r => Flatten(r.Value)).Prepend(k.Title),
        ListBlock l => l.Items.SelectMany(Flatten),
        _ => [],
    });

    [Fact]
    public async Task Harbor_HR_reads_in_template_order_then_components_knowledge_links_and_attachments()
    {
        var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html));

        Assert.Equal(
            ["Overview", "Environments", "Support contacts", "Vendor", "License and contract", "Certificates and secrets", "Operations", "Components", "Common problems and solutions", "Links", "Attachments"],
            bundle.Document.Sections.Select(s => s.Title));
        Assert.True(bundle.Document.Sections.Single(s => s.Title == "Certificates and secrets").IsLeftOut);
        Assert.True(bundle.Document.SensitiveLeftOut);
        Assert.True(bundle.Document.Sections.Single(s => s.Title == "Operations").RecordOnly);
        Assert.Equal("5 servers", bundle.Document.Sections.Single(s => s.Title == "Environments").EndNote);
        Assert.Equal("6 entries, newest first", bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Knowledge).EndNote);
        Assert.Equal("1 image in this file", bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments).EndNote);

        var overview = bundle.Document.Sections[0];
        Assert.All(overview.Blocks, b => Assert.IsType<ParagraphBlock>(b));
        Assert.Equal(["Nightly roster sync", "Payroll export feed", "SAML sign-in connector"], bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Components).Blocks.Cast<ComponentBlock>().Select(c => c.Name));
        Assert.Equal(["KB-0031", "KB-0027", "KB-0024", "KB-0019", "KB-0012", "KB-0008"], bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Knowledge).Blocks.Cast<KnowledgeEntryBlock>().Select(k => k.Number));
        var links = Assert.IsType<TableBlock>(Assert.Single(bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Links).Blocks));
        Assert.Equal(4, links.Rows.Count);
        var image = Assert.IsType<ImageBlock>(Assert.Single(bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments).Blocks));
        Assert.Equal(("harbor-architecture.png", 2039), (image.Attachment.FileName, image.Attachment.Content!.Length));
    }

    [Fact]
    public async Task The_title_block_holds_the_plates_facts_and_the_pinned_fields()
    {
        var title = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Title;

        Assert.Equal(("Harbor HR", "A", 90, "Vended", "Dana Whitfield", "Vended System", 1), (title.Name, title.ClassCode, title.ReviewCycleDays, title.TypeLabel, title.OwnerName, title.TemplateName, title.TemplateVersion));
        Assert.Equal(["HRIS", "Harbor", "the HR system"], title.Aliases);
        Assert.Equal("ServiceNow CI", Assert.Single(title.Pinned).Label);
        Assert.Equal(new DateOnly(2026, 11, 21), title.NextReviewDue);
    }

    [Fact]
    public async Task With_sensitive_fields_secrets_and_certificates_come_as_metadata_and_say_whether_a_value_is_stored()
    {
        var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html, IncludeSensitive: true));

        var section = bundle.Document.Sections.Single(s => s.Title == "Certificates and secrets");
        Assert.False(section.IsLeftOut);
        Assert.Equal("Metadata only", section.EndNote);
        Assert.Equal(["harbor.riverton.example", "Northwind API client secret"], section.Blocks.Cast<CardBlock>().Select(c => c.Title));
        Assert.False(bundle.Document.SensitiveLeftOut);
        var feed = bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Components).Blocks.Cast<ComponentBlock>().Single(c => c.Name == SampleData.PayrollExportFeed);
        var sftp = feed.Parts.Single(p => p.Title == "Certificates and secrets").Blocks.OfType<CardBlock>().Single();
        Assert.Equal("Value stored in VITALS", Assert.IsType<ValueSlotBlock>(sftp.Rows.Single(r => r.Label == "Value").Value[0]).Text);
        Assert.True(bundle.Facts.ContainsSensitive);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task No_secret_value_reaches_an_export(bool includeSensitive)
    {
        foreach (var format in Enum.GetValues<ExportFormat>())
        {
            var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(format, IncludeSensitive: includeSensitive));

            Assert.DoesNotContain(SampleData.SftpSecretValue, Everything(bundle), StringComparison.Ordinal);
        }

        // The value is still stored: it is the exporter that never reads it.
        var feed = await IdAsync(SampleData.PayrollExportFeed);
        var revealed = await _host.RunAsync<SecretValueService, OperationResult<RevealedSecret>>(s => s.RevealAsync(feed, "secrets", SampleData.SftpSecretId));
        Assert.Equal(SampleData.SftpSecretValue, revealed.Value!.Value);
    }

    [Fact]
    public void The_builder_cannot_read_secret_values()
    {
        var dependencies = typeof(ExportBuilder).GetConstructors().Single().GetParameters().Select(p => p.ParameterType).ToList();

        Assert.DoesNotContain(typeof(SecretValueService), dependencies);
        Assert.DoesNotContain(typeof(SecretProtector), dependencies);
        Assert.DoesNotContain(typeof(SecretKeyRing), dependencies);
    }

    [Fact]
    public async Task Without_sensitive_fields_the_json_values_have_no_secrets_or_certificates()
    {
        var data = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json))).Data;

        Assert.False(data.Record.Values.ContainsKey("secrets"));
        Assert.False(data.Record.Values.ContainsKey("certificates"));
        Assert.True(data.Record.Values.ContainsKey("vendorName"));
        Assert.All(data.Components, c => Assert.False(c.Values.ContainsKey("secrets")));

        var withSensitive = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json, IncludeSensitive: true))).Data;
        var sftp = withSensitive.Components.Single(c => c.Name == SampleData.PayrollExportFeed).Values["secrets"]![0]!;
        Assert.True(sftp["hasStoredValue"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Options_leave_out_components_knowledge_entries_and_attachments()
    {
        var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json, IncludeComponents: false, IncludeKnowledge: false, IncludeAttachments: false));

        Assert.DoesNotContain(bundle.Document.Sections, s => s.Anchor is ExportAnchors.Components or ExportAnchors.Knowledge or ExportAnchors.Attachments);
        Assert.Contains(bundle.Document.Sections, s => s.Anchor == ExportAnchors.Links);
        Assert.Empty(bundle.Data.Components);
        Assert.Empty(bundle.Data.KnowledgeEntries);
        Assert.Empty(bundle.Data.Attachments);
        Assert.Equal(4, bundle.Data.Links.Count);
    }

    [Fact]
    public async Task Json_attachments_are_metadata_with_their_sha256_and_never_content()
    {
        var file = Assert.Single((await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json))).Data.Attachments);

        Assert.Equal(("harbor-architecture.png", 2039L, 64), (file.FileName, file.SizeBytes, file.Sha256.Length));
        Assert.Null(file.Content);
    }

    [Fact]
    public async Task Empty_fields_and_sections_are_left_out()
    {
        var bundle = await BuildAsync(SampleData.RivertonErp, new ExportOptions(ExportFormat.Html));

        Assert.Equal(["Links"], bundle.Document.Sections.Select(s => s.Title));
        Assert.Empty(bundle.Document.Title.Pinned);
    }

    [Fact]
    public async Task An_archived_record_can_be_exported_and_says_so()
    {
        var bundle = await BuildAsync(SampleData.PeopleTrack, new ExportOptions(ExportFormat.Markdown));

        Assert.True(bundle.Document.Title.IsArchived);
        Assert.True(bundle.Data.Record.IsArchived);
    }

    [Fact]
    public async Task A_component_carries_its_systems_name_and_class_and_never_components()
    {
        var bundle = await BuildAsync(SampleData.PayrollDatabase, new ExportOptions(ExportFormat.Html, IncludeComponents: true));

        Assert.Equal((false, "SQLCLUS01", "A", "Component record"), (bundle.Document.Title.IsSystem, bundle.Document.Title.SystemName, bundle.Document.Title.ClassCode, bundle.Document.Title.KindText));
        Assert.Equal(["Database name", "Data owner"], bundle.Document.Title.Pinned.Select(p => p.Label));
        Assert.Equal(["Database", "Restore procedure", "Common problems and solutions", "Links"], bundle.Document.Sections.Where(s => !s.IsLeftOut).Select(s => s.Title));
        Assert.DoesNotContain(bundle.Document.Sections, s => s.Anchor == ExportAnchors.Components);
    }

    [Fact]
    public async Task Links_say_what_the_other_record_is()
    {
        var links = (TableBlock)(await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Links).Blocks[0];

        var described = links.Rows.Cast<ExportDataRow>().Select(r => (ExportValues.PlainText(r.Cells[0]), ExportValues.PlainText(r.Cells[1]))).ToList();
        Assert.Contains(("Depends on", "Riverton ERP System · Vended · class C"), described);
        Assert.Contains(("Depends on", "Payroll database Database on SQLCLUS01"), described);
        Assert.Contains(("Replaces", "PeopleTrack System · archived"), described);
    }

    [Fact]
    public async Task An_image_over_the_per_image_cap_is_listed_instead_of_carried()
    {
        var harbor = await IdAsync(SampleData.HarborHr);
        var large = new byte[ExportImages.MaxImageBytes + 1];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(large, 0);
        var uploaded = await _host.RunAsync<AttachmentService, OperationResult<AttachmentDetails>>(a => a.UploadAsync(harbor, "large-diagram.png", new MemoryStream(large)));
        Assert.True(uploaded.IsOk, uploaded.Message);

        var section = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);

        Assert.Equal("1 image in this file · 1 file in VITALS", section.EndNote);
        var listed = Assert.Single(Assert.IsType<FileListBlock>(section.Blocks[^1]).Files);
        Assert.Equal(("large-diagram.png", true), (listed.FileName, listed.OverCap));
        Assert.Null(listed.Content);
    }

    [Fact]
    public async Task A_file_that_is_not_the_size_its_row_says_is_not_carried()
    {
        byte[] shorter = [0x89, 0x50, 0x4E, 0x47];
        await _host.ReadAsync(db => db.AttachmentChunks.ExecuteUpdateAsync(s => s.SetProperty(c => c.Data, shorter)));

        var section = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);

        var listed = Assert.Single(Assert.IsType<FileListBlock>(Assert.Single(section.Blocks)).Files);
        Assert.Equal(("harbor-architecture.png", false, null), (listed.FileName, listed.OverCap, listed.Content));
        Assert.Equal("1 file in VITALS", section.EndNote);
    }

    [Fact]
    public async Task Markdown_carries_every_file_and_html_only_images()
    {
        var harbor = await IdAsync(SampleData.HarborHr);
        await _host.RunAsync<AttachmentService, OperationResult<AttachmentDetails>>(a => a.UploadAsync(harbor, "notes.txt", new MemoryStream("Call the vendor first."u8.ToArray())));

        var markdown = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Markdown))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);
        var html = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);

        Assert.Equal("2 files in attachments/", markdown.EndNote);
        Assert.Equal("1 image in this file · 1 file in VITALS", html.EndNote);
        Assert.NotNull(Assert.Single(Assert.IsType<FileListBlock>(markdown.Blocks[^1]).Files).Content);
        Assert.Null(Assert.Single(Assert.IsType<FileListBlock>(html.Blocks[^1]).Files).Content);
    }

    [Fact]
    public async Task Word_and_pdf_carry_only_the_images_they_can_show()
    {
        var harbor = await IdAsync(SampleData.HarborHr);
        var gif = await _host.RunAsync<AttachmentService, OperationResult<AttachmentDetails>>(a => a.UploadAsync(harbor, "flow.gif", new MemoryStream([.. "GIF89a"u8, 2, 0, 2, 0, 0x80, 0, 0])));
        Assert.True(gif.IsOk, gif.Message);

        var word = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Word))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);
        var pdf = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Pdf))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);

        Assert.Equal("2 images in this file", word.EndNote);
        Assert.Equal(["flow.gif", "harbor-architecture.png"], word.Blocks.Cast<ImageBlock>().Select(i => i.Attachment.FileName).Order());
        Assert.Equal("1 image in this file · 1 file in VITALS", pdf.EndNote);
        var listed = Assert.Single(Assert.IsType<FileListBlock>(pdf.Blocks[^1]).Files);
        Assert.Equal(("flow.gif", null), (listed.FileName, listed.Content));
    }

    [Fact]
    public async Task A_knowledge_entry_on_a_component_shows_that_components_own_image()
    {
        var feed = await IdAsync(SampleData.PayrollExportFeed);
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3 };
        var image = (await _host.RunAsync<AttachmentService, OperationResult<AttachmentDetails>>(a => a.UploadAsync(feed, "sftp-rule.png", new MemoryStream(png)))).Value!;
        var entry = await _host.RunAsync<KnowledgeEntryService, OperationResult<KnowledgeEntryDetails>>(k =>
            k.CreateAsync(feed, new KnowledgeEntryInput { Title = "The firewall rule", Solution = $"<p><img src=\"attachment:{image.Id}\" alt=\"The rule\"></p>" }));
        Assert.True(entry.IsOk, entry.Message);

        var knowledge = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Knowledge);

        var block = knowledge.Blocks.Cast<KnowledgeEntryBlock>().Single(k => k.Title == "The firewall rule");
        var shown = Assert.IsType<ImageBlock>(Assert.Single(block.Body.Single(r => r.Label == "Solution").Value));
        Assert.Equal(("sftp-rule.png", 11), (shown.Attachment.FileName, shown.Attachment.Content!.Length));
    }

    [Fact]
    public async Task An_unknown_record_is_not_found()
    {
        var result = await _host.RunAsync<ExportBuilder, OperationResult<ExportBundle>>(b => b.BuildAsync(Guid.CreateVersion7(), new ExportOptions(ExportFormat.Html)));

        Assert.Equal(OperationStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task The_export_audit_event_records_the_format_options_and_file_name()
    {
        var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Markdown, IncludeKnowledge: false, IncludeSensitive: true));

        await _host.RunAsync<ExportBuilder, bool>(async b =>
        {
            await b.AuditAsync(bundle, "Harbor-HR-2026-10-03.zip");
            return true;
        });

        var audit = await _host.ReadAsync(db => db.AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.Export));
        Assert.Equal((AuditEntityTypes.System, bundle.Data.Record.Id), (audit.EntityType, audit.RecordId!.Value));
        Assert.Equal(
            """{"format":"md","fileName":"Harbor-HR-2026-10-03.zip","includeComponents":true,"includeKnowledge":false,"includeAttachments":true,"includeSensitive":true}""",
            audit.Changes);
    }

    [Fact]
    public async Task A_bulk_export_holds_the_active_systems_by_name_and_the_archived_ones_when_asked()
    {
        var active = await _host.RunAsync<ExportBuilder, IReadOnlyList<(Guid Id, string Name)>>(builder => builder.SystemsAsync(includeArchived: false));
        var all = await _host.RunAsync<ExportBuilder, IReadOnlyList<(Guid Id, string Name)>>(builder => builder.SystemsAsync(includeArchived: true));

        Assert.Contains(active, s => s.Name == SampleData.HarborHr);
        Assert.DoesNotContain(active, s => s.Name == SampleData.PeopleTrack || s.Name == SampleData.PayrollExportFeed);
        Assert.Equal(active.Select(s => s.Name).Append(SampleData.PeopleTrack).Order(StringComparer.CurrentCultureIgnoreCase), all.Select(s => s.Name));
        Assert.Equal(active.Select(s => s.Name).Order(StringComparer.CurrentCultureIgnoreCase), active.Select(s => s.Name));
    }

    [Fact]
    public async Task A_bulk_export_of_chosen_systems_holds_those_that_are_systems_archived_or_not_by_name()
    {
        var harbor = await IdAsync(SampleData.HarborHr);
        var peopleTrack = await IdAsync(SampleData.PeopleTrack);
        var feed = await IdAsync(SampleData.PayrollExportFeed);
        var keystone = await IdAsync(SampleData.KeystoneAccess);

        var chosen = await _host.RunAsync<ExportBuilder, IReadOnlyList<(Guid Id, string Name)>>(builder =>
            builder.SystemsAsync([peopleTrack, harbor, feed, Guid.CreateVersion7(), keystone]));

        Assert.Equal([(harbor, SampleData.HarborHr), (keystone, SampleData.KeystoneAccess), (peopleTrack, SampleData.PeopleTrack)], chosen);
    }

    [Fact]
    public async Task A_system_exported_in_a_bulk_export_is_audited_with_its_job()
    {
        var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Pdf, IncludeAttachments: false));
        var job = Guid.CreateVersion7();

        await _host.RunAsync<ExportBuilder, bool>(async b =>
        {
            await b.AuditInBulkAsync(bundle, "Harbor-HR.pdf", job);
            return true;
        });

        var audit = await _host.ReadAsync(db => db.AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.Export));
        Assert.Equal((AuditEntityTypes.System, bundle.Data.Record.Id), (audit.EntityType, audit.RecordId!.Value));
        Assert.Equal(
            $$"""{"format":"pdf","fileName":"Harbor-HR.pdf","includeComponents":true,"includeKnowledge":true,"includeAttachments":false,"includeSensitive":false,"bulkExport":"{{job}}"}""",
            audit.Changes);
    }

    [Fact]
    public async Task A_bulk_export_is_audited_under_its_job()
    {
        var job = Guid.CreateVersion7();

        await _host.RunAsync<ExportBuilder, bool>(async builder =>
        {
            await builder.AuditBulkAsync(job, AuditAction.Create, new System.Text.Json.Nodes.JsonObject { ["format"] = "html", ["includeArchived"] = false });
            return true;
        });

        var audit = await _host.ReadAsync(db => db.AuditEvents.SingleAsync(e => e.EntityType == AuditEntityTypes.BulkExport));
        Assert.Equal((job.ToString(), AuditAction.Create, (Guid?)null, """{"format":"html","includeArchived":false}"""), (audit.EntityId, audit.Action, audit.RecordId, audit.Changes));
    }
}
