using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Vitals.Core.Export;
using Vitals.Export.Json;

namespace Vitals.Export.Bulk;

/// <summary>
/// What a bulk export was: when, by whom, in which format, of which systems (the ones a person chose, or every system
/// with or without the archived ones), and the chosen systems it couldn't export because they were deleted meanwhile.
/// </summary>
public sealed record BulkExportFacts(DateTime ExportedAt, string ExportedBy, ExportFormat Format, bool Chosen, bool IncludeArchived, string? OrganizationName)
{
    /// <summary>The chosen systems that are no longer in VITALS, by the names they had when they were chosen.</summary>
    public IReadOnlyList<string> NotExported { get; init; } = [];
}

/// <summary>A system in a bulk export: its name, its file in the .zip, and whether it is archived.</summary>
public sealed record BulkExportEntry(string Name, string FileName, bool IsArchived);

/// <summary>
/// One bulk export's <c>.zip</c> (sub-project 3 spec 3c, 9), written as the systems are exported: a file for each system
/// in the chosen format, named after it ("Harbor-HR.html", "-2" after a name already taken), then
/// <see cref="JsonEntry"/> (each system's <c>vitals.export/v1</c> envelope, in a list) and <see cref="ReadmeEntry"/>
/// (what is inside, when it was made and by whom, the systems and their files, and any chosen system that was deleted
/// meanwhile). The systems' exports never carry attachments or sensitive fields:
/// <see cref="Options"/> is what each is built with. Each envelope is written as it comes to a scratch stream (a file,
/// given by the caller, for a big estate), so memory doesn't grow with the number of systems; the .zip copies it in at
/// the end.
/// </summary>
public sealed class BulkExportZip : IDisposable
{
    public const string JsonEntry = "vitals-export.json";

    public const string ReadmeEntry = "README.txt";

    private readonly ZipArchive _zip;
    private readonly DateTimeOffset _stamp;
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase) { JsonEntry, ReadmeEntry };
    private readonly Stream _envelopes;
    private readonly bool _ownsEnvelopes;
    private readonly Utf8JsonWriter _json;
    private readonly List<(string Name, long Size)> _files = [];
    private readonly List<BulkExportEntry> _systems = [];

    /// <param name="output">Where the .zip is written.</param>
    /// <param name="exportedAt">When the bulk export started: every entry's date.</param>
    /// <param name="scratch">A readable, writable, seekable stream for the envelopes until <see cref="Finish"/>, or null for memory.</param>
    public BulkExportZip(Stream output, DateTime exportedAt, Stream? scratch = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        _zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        _stamp = new DateTimeOffset(DateTime.SpecifyKind(exportedAt, DateTimeKind.Utc));
        _envelopes = scratch ?? new MemoryStream();
        _ownsEnvelopes = scratch is null;
        _json = new Utf8JsonWriter(_envelopes, JsonExporter.WriterOptions);
        _json.WriteStartArray();
    }

    /// <summary>What every system of a bulk export is exported with: its components and knowledge entries, never attachments or sensitive fields.</summary>
    public static ExportOptions Options(ExportFormat format) => new(format, IncludeComponents: true, IncludeKnowledge: true, IncludeAttachments: false, IncludeSensitive: false);

    /// <summary>"vitals-export-2026-10-03.zip".</summary>
    public static string FileName(DateTime exportedAt) => $"vitals-export-{exportedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.zip";

    /// <summary>The entries written so far, with their sizes: the systems' files, then the JSON and the README once finished.</summary>
    public IReadOnlyList<(string Name, long Size)> Files => _files;

    /// <summary>The systems added so far, in order, with their files.</summary>
    public IReadOnlyList<BulkExportEntry> Systems => _systems;

    /// <summary>Adds a system's file under its name, and its envelope for <see cref="JsonEntry"/>. Returns the name it was given.</summary>
    public string Add(ExportBundle bundle, RenderedExport file)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(file);
        var stem = ExportFileNames.Stem(bundle.Data.Record.Name);
        var extension = Path.GetExtension(file.FileName);
        var name = stem + extension;
        for (var n = 2; !_names.Add(name); n++)
        {
            name = $"{stem}-{n.ToString(CultureInfo.InvariantCulture)}{extension}";
        }

        Write(name, file.Content);
        _systems.Add(new BulkExportEntry(bundle.Data.Record.Name, name, bundle.Data.Record.IsArchived));
        var asJson = bundle with { Document = bundle.Document with { Facts = bundle.Facts with { Options = bundle.Facts.Options with { Format = ExportFormat.Json } } } };
        JsonExporter.Envelope(asJson).WriteTo(_json);
        _json.Flush();
        return name;
    }

    /// <summary>Writes <see cref="JsonEntry"/> and <see cref="ReadmeEntry"/>, and closes the zip.</summary>
    public void Finish(BulkExportFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        _json.WriteEndArray();
        _json.Flush();
        _envelopes.WriteByte((byte)'\n');
        _envelopes.Position = 0;
        Write(JsonEntry, _envelopes);
        Write(ReadmeEntry, new MemoryStream(Encoding.UTF8.GetBytes(Readme(facts, _systems))));
        _zip.Dispose();
    }

    public void Dispose()
    {
        _zip.Dispose();
        _json.Dispose();
        if (_ownsEnvelopes)
        {
            _envelopes.Dispose();
        }
    }

    /// <summary>What a person opening the zip reads first: what is inside, the systems and their files, what is not.</summary>
    public static string Readme(BulkExportFacts facts, IReadOnlyList<BulkExportEntry> systems)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(systems);
        var format = ExportFormats.Label(facts.Format);
        var extension = facts.Format == ExportFormat.Word ? "docx" : ExportFormats.Name(facts.Format);
        var by = string.IsNullOrWhiteSpace(facts.OrganizationName) ? Line(facts.ExportedBy) : $"{Line(facts.ExportedBy)}, {Line(facts.OrganizationName)}";
        var which = facts.Chosen
            ? "one for each system chosen"
            : facts.IncludeArchived ? "one for every system, archived ones too" : "one for every active system";
        var lines = new List<string>
        {
            "VITALS bulk export",
            string.Empty,
            $"Made {ExportText.Moment(facts.ExportedAt)} by {by}.",
            string.Empty,
            "What is inside",
            $"- {ExportText.Count(systems.Count, "system file", "system files")}, {which}, as {format} (.{extension}), each with its components and knowledge entries.",
            $"- {JsonEntry}: each system in the vitals.export/v1 envelope (a list of envelopes), for scripts and for importing later. The schema is published by VITALS at GET /api/v1/exports/schema/v1.",
            $"- {ReadmeEntry}: this file.",
            string.Empty,
            $"{(facts.Chosen ? "The systems chosen" : "The systems")} ({systems.Count.ToString("N0", CultureInfo.InvariantCulture)})",
        };
        lines.AddRange(systems.Select(s => $"- {Line(s.Name)}: {s.FileName}{(s.IsArchived ? " (archived)" : string.Empty)}"));
        if (facts.NotExported.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add($"Chosen but not exported ({facts.NotExported.Count.ToString("N0", CultureInfo.InvariantCulture)})");
            lines.AddRange(facts.NotExported.Select(name => $"- {Line(name)}: deleted from VITALS after it was chosen."));
        }

        lines.AddRange(
        [
            string.Empty,
            "What is not inside",
            "Attachments and sensitive fields (secrets and certificates) are always left out of a bulk export, and a secret's value never leaves VITALS. Export a system on its own to include its attachments and sensitive fields.",
            string.Empty,
            "Each file is a copy of its system as it was when it was exported. The records in VITALS are the ones to trust; they may have changed since.",
            string.Empty,
        ]);
        return string.Join("\n", lines);
    }

    /// <summary>
    /// A name as one line of the README: control characters (a line break could forge a line) and invisible format
    /// characters (a right-to-left override could disguise one) become spaces, and runs of spaces one.
    /// </summary>
    private static string Line(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            var blank = char.IsControl(c) || char.IsWhiteSpace(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format;
            if (!blank)
            {
                builder.Append(c);
            }
            else if (builder.Length > 0 && builder[^1] != ' ')
            {
                builder.Append(' ');
            }
        }

        return builder.ToString().TrimEnd();
    }

    private void Write(string name, byte[] content) => Write(name, new MemoryStream(content));

    private void Write(string name, Stream content)
    {
        var entry = _zip.CreateEntry(name, CompressionLevel.Optimal);
        entry.LastWriteTime = _stamp;
        var start = content.Position;
        using (var stream = entry.Open())
        {
            content.CopyTo(stream);
        }

        _files.Add((name, content.Position - start));
    }
}
