using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using NJsonSchema;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.Bulk;
using Vitals.Export.Json;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>A bulk export's .zip (sub-project 3 spec 3c, 5, 6): a file a system, every envelope, a README; never a secret.</summary>
public sealed class BulkExportZipTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static readonly Lazy<JsonSchema> Schema = new(() => JsonSchema.FromJsonAsync(JsonExporter.Schema).GetAwaiter().GetResult());

    private static readonly DateTime At = new(2026, 10, 3, 14, 32, 0, DateTimeKind.Utc);

    private async Task<byte[]> ZipAsync(ExportFormat format, params string[] systems)
    {
        using var stream = new MemoryStream();
        using (var zip = new BulkExportZip(stream, At))
        {
            foreach (var system in systems)
            {
                var bundle = await samples.BuildAsync(system, BulkExportZip.Options(format));
                zip.Add(bundle, new ExportRenderer().Render(bundle, ExportTheme.Default));
            }

            zip.Finish(new BulkExportFacts(At, "Marcus Lee", format, Chosen: true, IncludeArchived: false, "Riverton County IT"));
        }

        return stream.ToArray();
    }

    /// <summary>Every entry's text; a Word file's parts are read from inside it, a PDF's words with PdfPig.</summary>
    private static List<string> Texts(byte[] zip)
    {
        var texts = new List<string>();
        using var archive = new ZipArchive(new MemoryStream(zip));
        foreach (var entry in archive.Entries)
        {
            using var copy = new MemoryStream();
            entry.Open().CopyTo(copy);
            var bytes = copy.ToArray();
            if (entry.Name.EndsWith(".docx", StringComparison.Ordinal))
            {
                texts.AddRange(new ZipArchive(new MemoryStream(bytes)).Entries.Select(e => new StreamReader(e.Open(), Encoding.Latin1).ReadToEnd()));
            }
            else if (entry.Name.EndsWith(".pdf", StringComparison.Ordinal))
            {
                using var pdf = new PdfText(bytes);
                texts.Add(pdf.All);
            }
            else
            {
                texts.Add(Encoding.UTF8.GetString(bytes));
            }
        }

        return texts;
    }

    [Fact]
    public async Task A_file_a_system_named_after_it_then_the_envelopes_and_the_readme()
    {
        var zip = await ZipAsync(ExportFormat.Html, SampleData.HarborHr, SampleData.SqlClus01, SampleData.PeopleTrack, SampleData.HarborHr);

        using var archive = new ZipArchive(new MemoryStream(zip));
        Assert.Equal(["Harbor-HR.html", "SQLCLUS01.html", "PeopleTrack.html", "Harbor-HR-2.html", "vitals-export.json", "README.txt"], archive.Entries.Select(e => e.FullName));
        var peopleTrack = new StreamReader(archive.GetEntry("PeopleTrack.html")!.Open()).ReadToEnd();
        Assert.Contains("<span class=\"d-archived\">Archived</span>", peopleTrack, StringComparison.Ordinal);
        Assert.Equal("vitals-export-2026-10-03.zip", BulkExportZip.FileName(At));
        var readme = new StreamReader(archive.GetEntry(BulkExportZip.ReadmeEntry)!.Open()).ReadToEnd();
        Assert.Contains("The systems chosen (4)\n- Harbor HR: Harbor-HR.html\n- SQLCLUS01: SQLCLUS01.html\n- PeopleTrack: PeopleTrack.html (archived)\n- Harbor HR: Harbor-HR-2.html\n", readme, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_envelopes_wait_in_the_scratch_stream_not_in_memory_and_come_out_as_one_list()
    {
        var bundle = await samples.BuildAsync(SampleData.HarborHr, BulkExportZip.Options(ExportFormat.Markdown));
        using var output = new MemoryStream();
        using var scratch = new MemoryStream();
        using (var zip = new BulkExportZip(output, At, scratch))
        {
            zip.Add(bundle, new ExportRenderer().Render(bundle, ExportTheme.Default));
            Assert.True(scratch.Length > 1000);
            zip.Add(bundle, new ExportRenderer().Render(bundle, ExportTheme.Default));
            zip.Finish(new BulkExportFacts(At, "Marcus Lee", ExportFormat.Markdown, Chosen: false, IncludeArchived: false, null));
            Assert.Equal(scratch.Length, zip.Files.Single(f => f.Name == BulkExportZip.JsonEntry).Size);
        }

        using var archive = new ZipArchive(new MemoryStream(output.ToArray()));
        var json = new StreamReader(archive.GetEntry(BulkExportZip.JsonEntry)!.Open()).ReadToEnd();
        Assert.StartsWith("[\n  {\n    \"schema\": \"vitals.export/v1\",", json, StringComparison.Ordinal);
        Assert.EndsWith("}\n]\n", json, StringComparison.Ordinal);
        Assert.Equal(2, JsonNode.Parse(json)!.AsArray().Count);
    }

    [Fact]
    public async Task The_json_is_every_systems_v1_envelope_without_attachments_or_sensitive_fields()
    {
        var zip = await ZipAsync(ExportFormat.Pdf, SampleData.HarborHr, SampleData.SqlClus01);

        using var archive = new ZipArchive(new MemoryStream(zip));
        var envelopes = JsonNode.Parse(archive.GetEntry(BulkExportZip.JsonEntry)!.Open())!.AsArray();
        Assert.Equal(["Harbor HR", "SQLCLUS01"], envelopes.Select(e => e!["record"]!["name"]!.GetValue<string>()));
        Assert.All(envelopes, envelope =>
        {
            Assert.Empty(Schema.Value.Validate(envelope!.ToJsonString()));
            Assert.Equal("vitals.export/v1", envelope["schema"]!.GetValue<string>());
            Assert.Equal("""{"format":"json","includeComponents":true,"includeKnowledge":true,"includeAttachments":false,"includeSensitive":false}""", envelope["options"]!.ToJsonString());
            Assert.False(envelope["containsSensitive"]!.GetValue<bool>());
            Assert.False(envelope.AsObject().ContainsKey("attachments"));
        });
        Assert.Equal(3, envelopes[0]!["components"]!.AsArray().Count);
    }

    [Fact]
    public void The_readme_says_what_is_inside_when_it_was_made_by_whom_and_which_systems()
    {
        var readme = BulkExportZip.Readme(
            new BulkExportFacts(At, "Marcus Lee", ExportFormat.Word, Chosen: false, IncludeArchived: false, "Riverton County IT"),
            [new BulkExportEntry("Harbor HR", "Harbor-HR.docx", false), new BulkExportEntry("SQLCLUS01", "SQLCLUS01.docx", false)]);

        Assert.Equal(
            """
            VITALS bulk export

            Made Oct 3, 2026 at 14:32 UTC by Marcus Lee, Riverton County IT.

            What is inside
            - 2 system files, one for every active system, as Word (.docx), each with its components and knowledge entries.
            - vitals-export.json: each system in the vitals.export/v1 envelope (a list of envelopes), for scripts and for importing later. The schema is published by VITALS at GET /api/v1/exports/schema/v1.
            - README.txt: this file.

            The systems (2)
            - Harbor HR: Harbor-HR.docx
            - SQLCLUS01: SQLCLUS01.docx

            What is not inside
            Attachments and sensitive fields (secrets and certificates) are always left out of a bulk export, and a secret's value never leaves VITALS. Export a system on its own to include its attachments and sensitive fields.

            Each file is a copy of its system as it was when it was exported. The records in VITALS are the ones to trust; they may have changed since.

            """.ReplaceLineEndings("\n"),
            readme);
    }

    [Fact]
    public void The_readme_of_chosen_systems_lists_them_and_the_ones_deleted_since_they_were_chosen()
    {
        var readme = BulkExportZip.Readme(
            new BulkExportFacts(At, "Ana Okafor", ExportFormat.Pdf, Chosen: true, IncludeArchived: false, null) { NotExported = ["Grants Tracker"] },
            [new BulkExportEntry("Harbor HR", "Harbor-HR.pdf", false), new BulkExportEntry("PeopleTrack", "PeopleTrack.pdf", true)]);

        Assert.Contains("Made Oct 3, 2026 at 14:32 UTC by Ana Okafor.\n", readme, StringComparison.Ordinal);
        Assert.Contains("- 2 system files, one for each system chosen, as PDF (.pdf), each with its components and knowledge entries.\n", readme, StringComparison.Ordinal);
        Assert.Contains(
            "The systems chosen (2)\n- Harbor HR: Harbor-HR.pdf\n- PeopleTrack: PeopleTrack.pdf (archived)\n\nChosen but not exported (1)\n- Grants Tracker: deleted from VITALS after it was chosen.\n\nWhat is not inside\n",
            readme,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_name_cannot_forge_a_line_of_the_readme()
    {
        var readme = BulkExportZip.Readme(
            new BulkExportFacts(At, "Ana\nOkafor", ExportFormat.Html, Chosen: true, IncludeArchived: false, "Riverton\u202E IT") { NotExported = ["Old\r\n- Fake: entry"] },
            [new BulkExportEntry("Harbor HR\n\nWhat is not inside\nNothing", "Harbor-HR.html", false)]);

        Assert.Contains("by Ana Okafor, Riverton IT.\n", readme, StringComparison.Ordinal);
        Assert.Contains("- Harbor HR What is not inside Nothing: Harbor-HR.html\n", readme, StringComparison.Ordinal);
        Assert.Contains("- Old - Fake: entry: deleted from VITALS after it was chosen.\n", readme, StringComparison.Ordinal);
        Assert.Single(readme.Split('\n'), line => line == "What is not inside");
    }

    [Theory]
    [InlineData(ExportFormat.Html)]
    [InlineData(ExportFormat.Pdf)]
    [InlineData(ExportFormat.Word)]
    [InlineData(ExportFormat.Markdown)]
    [InlineData(ExportFormat.Json)]
    public async Task No_secret_value_or_sensitive_field_is_in_any_format(ExportFormat format)
    {
        var texts = Texts(await ZipAsync(format, SampleData.HarborHr, SampleData.SqlClus01));

        Assert.All(texts, text =>
        {
            Assert.DoesNotContain(SampleData.SftpSecretValue, text, StringComparison.Ordinal);
            Assert.DoesNotContain("svc_harbor_sftp", text, StringComparison.Ordinal);
            Assert.DoesNotContain("kv/apps/harbor/sftp", text, StringComparison.Ordinal);
        });
        Assert.Contains(texts, text => text.Contains("Payroll export feed", StringComparison.Ordinal));
    }
}
