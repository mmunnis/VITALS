namespace Vitals.Core.Export;

/// <summary>How a run of text looks. Renderers map each flag to their own markup.</summary>
[Flags]
public enum TextStyle
{
    None = 0,
    Bold = 1,
    Italic = 2,

    /// <summary>Code from rich text (a shaded run).</summary>
    Code = 4,

    /// <summary>Data set in the monospaced font: host names, IP addresses, IDs.</summary>
    Mono = 8,

    /// <summary>Secondary text, smaller and grey.</summary>
    Muted = 16,
}

/// <summary>Text inside a block.</summary>
public abstract record ExportInline;

public sealed record TextRun(string Text, TextStyle Style = TextStyle.None) : ExportInline;

/// <summary>A link. <see cref="Href"/> is always http, https or mailto (spec 2 section 6); anything else is plain text.</summary>
public sealed record LinkRun(string Href, string Text, TextStyle Style = TextStyle.None) : ExportInline;

public sealed record LineBreak : ExportInline
{
    public static LineBreak Instance { get; } = new();
}

/// <summary>A block of content.</summary>
public abstract record ExportBlock;

public sealed record ParagraphBlock(IReadOnlyList<ExportInline> Inlines) : ExportBlock;

/// <summary>A heading inside rich text (its h3 and h4): level 1 or 2 within the text it belongs to.</summary>
public sealed record HeadingBlock(int Level, string Text) : ExportBlock;

public sealed record ListBlock(bool Ordered, IReadOnlyList<IReadOnlyList<ExportBlock>> Items) : ExportBlock;

public sealed record CodeBlock(string Text) : ExportBlock;

public sealed record QuoteBlock(IReadOnlyList<ExportBlock> Blocks) : ExportBlock;

/// <summary>A field's label beside its value; <see cref="Note"/> is a small remark after it ("12 days after this export").</summary>
public sealed record KeyValueRow(string Label, IReadOnlyList<ExportBlock> Value, string? Note = null);

/// <summary>Fields as label and value, one row each. Consecutive fields of a section share one block.</summary>
public sealed record KeyValueBlock(IReadOnlyList<KeyValueRow> Rows) : ExportBlock;

/// <summary>A column's width hint, from the approved sample (an IP, a phone number, a link's type).</summary>
public enum ColumnWidth
{
    Auto,
    Ip,
    Phone,
    Link,
}

public sealed record ExportColumn(string Header, ColumnWidth Width = ColumnWidth.Auto);

public abstract record ExportRow;

/// <summary>A row of cells, one list of inlines per column.</summary>
public sealed record ExportDataRow(IReadOnlyList<IReadOnlyList<ExportInline>> Cells) : ExportRow;

/// <summary>A row that heads the rows after it ("Production · 3 servers").</summary>
public sealed record ExportGroupRow(string Label, string? Note = null) : ExportRow;

/// <summary>A table: servers, contacts, links, a table field, or a table in rich text.</summary>
public sealed record TableBlock(IReadOnlyList<ExportColumn> Columns, IReadOnlyList<ExportRow> Rows) : ExportBlock;

/// <summary>An attachment as an export shows it: metadata, and the content when the export carries it.</summary>
public sealed record ExportAttachment(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    DateTime UploadedAt,
    string UploadedBy)
{
    /// <summary>The system or component the file is attached to.</summary>
    public Guid RecordId { get; init; }

    /// <summary>The file's bytes when this export carries them (an image within the caps, or a file for the Markdown zip).</summary>
    public byte[]? Content { get; init; }

    /// <summary>A PNG, JPEG, GIF or WebP image, the only types an export ever shows in place. SVG never is.</summary>
    public bool IsImage => ExportImages.IsImageType(ContentType);

    /// <summary>Over the per-image or per-export cap: shown as "See attachment …" instead.</summary>
    public bool OverCap { get; init; }
}

/// <summary>
/// An image in place: an image attachment, or an <c>attachment:</c> image in rich text. Without content (attachments left
/// out, over a cap) it reads "See attachment …".
/// </summary>
public sealed record ImageBlock(ExportAttachment Attachment, string Alt) : ExportBlock
{
    /// <summary>Under the figure: in the Attachments section, but not in rich text.</summary>
    public bool Captioned { get; init; }
}

/// <summary>Attachments listed by name (the ones not shown in place).</summary>
public sealed record FileListBlock(IReadOnlyList<ExportAttachment> Files) : ExportBlock;

public enum ExpirySeverity
{
    Warning,
    Critical,
    Expired,
}

/// <summary>The expiry tag of a certificate or secret: within 30 days amber, within 7 days or past red (as the app).</summary>
public sealed record ExpiryTag(ExpirySeverity Severity, int Days)
{
    public static ExpiryTag? For(DateOnly expiresOn, DateOnly today)
    {
        var days = expiresOn.DayNumber - today.DayNumber;
        return days switch
        {
            < 0 => new ExpiryTag(ExpirySeverity.Expired, -days),
            <= 7 => new ExpiryTag(ExpirySeverity.Critical, days),
            <= 30 => new ExpiryTag(ExpirySeverity.Warning, days),
            _ => null,
        };
    }

    /// <summary>"Expires in" or "Expired".</summary>
    public string Label => Severity == ExpirySeverity.Expired ? "Expired" : "Expires in";

    /// <summary>"12 d", or for an expired one "3 d ago".</summary>
    public string DaysText => Severity == ExpirySeverity.Expired ? $"{Days} d ago" : $"{Days} d";
}

public enum CardKind
{
    Certificate,
    Secret,
}

/// <summary>A certificate or a secret: metadata only. A secret's value is never in an export.</summary>
public sealed record CardBlock(CardKind Kind, string Title, IReadOnlyList<KeyValueRow> Rows) : ExportBlock
{
    public ExpiryTag? Tag { get; init; }
}

/// <summary>Whether a secret has a value stored in VITALS; its "Value" row shows this, never the value.</summary>
public sealed record ValueSlotBlock(bool Stored) : ExportBlock
{
    public string Text => Stored ? "Value stored in VITALS" : "No value stored";
}

/// <summary>One part of a component: one of its sections, its links or its attachments.</summary>
public sealed record ExportPart(string Title, IReadOnlyList<ExportBlock> Blocks);

/// <summary>A component of the exported system, with its own sections.</summary>
public sealed record ComponentBlock(string Anchor, string Name, string Kicker, IReadOnlyList<string> Kinds, IReadOnlyList<ExportPart> Parts) : ExportBlock
{
    public string? ShortDescription { get; init; }

    public bool IsArchived { get; init; }
}

/// <summary>A knowledge entry: its number, title, record, date, author, tags, and symptoms, cause and solution.</summary>
public sealed record KnowledgeEntryBlock(
    string Number,
    string Title,
    DateTime CreatedAt,
    string CreatedBy,
    IReadOnlyList<string> Tags,
    IReadOnlyList<KeyValueRow> Body) : ExportBlock
{
    /// <summary>The component it is filed on, when that isn't the exported record.</summary>
    public string? RecordName { get; init; }

    /// <summary>"kb-0031", as on the record page.</summary>
    public string Anchor => Number.ToLowerInvariant();
}
