using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitals.Api.Contracts;

/// <summary>
/// What to export (sub-project 3 spec 4): the format and what to include. Left out, the parts are included as the export
/// dialog starts (components, knowledge entries and attachments in; sensitive fields out).
/// </summary>
public sealed record ExportRequest
{
    /// <summary>html, pdf, docx, md or json.</summary>
    public string? Format { get; init; }

    /// <summary>A system's components, each with its own sections. Ignored for a component.</summary>
    public bool IncludeComponents { get; init; } = true;

    /// <summary>Knowledge entries, newest first, including those on a system's components.</summary>
    public bool IncludeKnowledge { get; init; } = true;

    /// <summary>Images in the file (HTML, PDF, Word), every file in a zip (Markdown), metadata with SHA-256 (JSON).</summary>
    public bool IncludeAttachments { get; init; } = true;

    /// <summary>Secrets and certificates, metadata only. A secret's value is never exported.</summary>
    public bool IncludeSensitive { get; init; }

    /// <summary>Members this version doesn't know: each is refused, at its name, rather than ignored.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; init; }
}

/// <summary>Which file of a record's on-call summary to make (sub-project 3 spec 3c, 4).</summary>
public sealed record OnCallExportRequest
{
    /// <summary>html, pdf, docx or md (an on-call summary has no JSON).</summary>
    public string? Format { get; init; }

    /// <summary>Members this version doesn't know: each is refused, at its name, rather than ignored.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; init; }
}
