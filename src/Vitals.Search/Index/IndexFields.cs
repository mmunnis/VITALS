using System.Text.Json;
using Lucene.Net.Documents;
using Lucene.Net.Util;
using Vitals.Core.Search;

namespace Vitals.Search.Index;

/// <summary>
/// How a <see cref="SearchDocument"/> is held in Lucene. Its text goes into five analyzed fields, one per weight, which
/// queries boost (a system's name or alias ×10, a component's ×5, a knowledge entry's title ×6, short values ×2, long
/// text ×1); its exact terms into a keyword field; what filters and sorts it into doc values (kind, type, class,
/// template, owner, environments, archived; its date and its system's name); and the whole document, as JSON, into one stored field, which results and snippets read
/// (long texts kept to their first <see cref="StoredTextLimit"/> characters there).
/// </summary>
public static class IndexFields
{
    public const string Id = "id";
    public const string System = "system";
    public const string Kind = "kind";
    public const string Type = "type";
    public const string Class = "class";
    public const string Template = "template";
    public const string Owner = "owner";
    public const string Environment = "environment";
    public const string Archived = "archived";
    public const string Exact = "exact";
    public const string Stored = "doc";

    /// <summary>The document's date in ticks, which "Newest" sorts by.</summary>
    public const string Date = "date";

    /// <summary>The system's name in lower case, which "System name" sorts by.</summary>
    public const string SystemSort = "systemName";

    public const string SystemName = "name10";
    public const string ComponentName = "name5";
    public const string KnowledgeTitle = "title6";
    public const string Short = "short2";
    public const string Long = "long1";

    /// <summary>The analyzed fields, with their boosts, strongest first.</summary>
    public static IReadOnlyList<(string Field, float Boost)> Weighted { get; } =
        [(SystemName, 10f), (KnowledgeTitle, 6f), (ComponentName, 5f), (Short, 2f), (Long, 1f)];

    /// <summary>
    /// How much of a part's text a document keeps for showing (snippets): the first 50,000 characters. All of it is
    /// indexed, so a match further on is still found; the snippet then shows the start.
    /// </summary>
    public const int StoredTextLimit = 50_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string FieldOf(SearchPartKind kind) => kind switch
    {
        SearchPartKind.SystemName => SystemName,
        SearchPartKind.ComponentName => ComponentName,
        SearchPartKind.KnowledgeTitle => KnowledgeTitle,
        SearchPartKind.Short => Short,
        _ => Long,
    };

    public static string KindName(SearchHitKind kind) => kind switch
    {
        SearchHitKind.System => "system",
        SearchHitKind.Component => "component",
        SearchHitKind.Field => "field",
        SearchHitKind.KnowledgeEntry => "knowledgeEntry",
        _ => "attachment",
    };

    public static Document ToLucene(SearchDocument document)
    {
        var record = document.Record;
        var lucene = new Document
        {
            new StringField(Id, document.Id, Field.Store.YES),
            new SortedDocValuesField(Id, new BytesRef(document.Id)),
            new StringField(System, record.SystemId.ToString(), Field.Store.NO),
            new StringField(Kind, KindName(document.Kind), Field.Store.NO),
            new SortedDocValuesField(Kind, new BytesRef(KindName(document.Kind))),
            new StringField(Archived, record.IsArchived ? "true" : "false", Field.Store.NO),
            new SortedDocValuesField(Archived, new BytesRef(record.IsArchived ? "true" : "false")),
            new SortedDocValuesField(Template, new BytesRef(record.TemplateId.ToString())),
            new NumericDocValuesField(Date, document.Date.Ticks),
            new SortedDocValuesField(SystemSort, new BytesRef(record.SystemName.ToLowerInvariant())),
            new StoredField(Stored, JsonSerializer.Serialize(Kept(document), Json)),
        };
        AddValue(lucene, Type, record.TypeCode);
        AddValue(lucene, Class, record.ClassCode);
        AddValue(lucene, Owner, record.OwnerName?.Trim());
        foreach (var environment in record.Environments.Distinct(StringComparer.Ordinal))
        {
            lucene.Add(new SortedSetDocValuesField(Environment, new BytesRef(environment)));
        }

        foreach (var part in document.Parts)
        {
            lucene.Add(new TextField(FieldOf(part.Kind), part.Text, Field.Store.NO));
        }

        foreach (var term in document.Exact.Select(t => t.Term).Distinct(StringComparer.Ordinal))
        {
            lucene.Add(new StringField(Exact, term, Field.Store.NO));
        }

        return lucene;
    }

    public static SearchDocument FromLucene(Document document) =>
        JsonSerializer.Deserialize<SearchDocument>(document.Get(Stored), Json)
        ?? throw new InvalidDataException($"The stored search document {document.Get(Id)} is empty.");

    /// <summary>The document as it is kept for showing: each part's text cut to <see cref="StoredTextLimit"/> (never inside a surrogate pair).</summary>
    private static SearchDocument Kept(SearchDocument document) =>
        document.Parts.All(p => p.Text.Length <= StoredTextLimit)
            ? document
            : document with
            {
                Parts = [.. document.Parts.Select(p => p.Text.Length <= StoredTextLimit
                    ? p
                    : p with { Text = p.Text[..(char.IsHighSurrogate(p.Text[StoredTextLimit - 1]) ? StoredTextLimit - 1 : StoredTextLimit)] })],
            };

    private static void AddValue(Document document, string field, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            document.Add(new SortedDocValuesField(field, new BytesRef(value)));
        }
    }
}
