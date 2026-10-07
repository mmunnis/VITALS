using Vitals.Core.Search;

namespace Vitals.Search.Tests.Support;

/// <summary>Search documents as <c>SearchDocumentSource</c> makes them, built by hand so index tests need no database.</summary>
internal static class Docs
{
    public static readonly Guid Template = Guid.Parse("00000000-0000-0000-0000-0000000000a1");

    public static SearchRecord System(
        string name,
        string? type = "vended",
        string? classCode = "a",
        string? owner = null,
        string[]? environments = null,
        bool archived = false,
        Guid? template = null)
    {
        var id = Guid.CreateVersion7();
        return new SearchRecord(id, name, true, id, name, null, null, type, classCode, template ?? Template, owner, environments ?? [], archived);
    }

    public static SearchRecord Component(SearchRecord system, string name, string? owner = null, string[]? environments = null) =>
        new(Guid.CreateVersion7(), name, false, system.SystemId, system.Name, null, null, system.TypeCode, system.ClassCode, Template, owner, environments ?? [], system.IsArchived);

    /// <summary>A system or component's own document: its name and aliases, its short description.</summary>
    public static SearchDocument Record(SearchRecord record, string[]? aliases = null, string? shortDescription = null)
    {
        var kind = record.IsSystem ? SearchPartKind.SystemName : SearchPartKind.ComponentName;
        List<SearchPart> parts = [new(kind, "Name", record.Name), .. (aliases ?? []).Select(a => new SearchPart(kind, "Alias", a))];
        if (shortDescription is not null)
        {
            parts.Add(new SearchPart(SearchPartKind.Short, "Short description", shortDescription));
        }

        return new SearchDocument
        {
            Id = $"record:{record.Id}",
            Kind = record.IsSystem ? SearchHitKind.System : SearchHitKind.Component,
            Record = record,
            Title = record.Name,
            Parts = parts,
        };
    }

    public static SearchDocument Field(SearchRecord record, string key, string label, string text, SearchPartKind kind = SearchPartKind.Short, params ExactTerm[] exact) => new()
    {
        Id = $"field:{record.Id}:{key}",
        Kind = SearchHitKind.Field,
        Record = record,
        Title = label,
        Parts = [new SearchPart(kind, $"In {label}", text)],
        Exact = exact,
        Field = new SearchFieldInfo(key, label, "Overview", "text", null, null),
    };

    public static SearchDocument Knowledge(SearchRecord record, long number, string title, string? solution = null)
    {
        var id = Guid.CreateVersion7();
        List<SearchPart> parts = [new(SearchPartKind.KnowledgeTitle, "KB title", title)];
        if (solution is not null)
        {
            parts.Add(new SearchPart(SearchPartKind.Long, "In solution", solution));
        }

        return new SearchDocument
        {
            Id = $"kb:{id}",
            Kind = SearchHitKind.KnowledgeEntry,
            Record = record,
            Title = title,
            Parts = parts,
            Exact = [ExactTerms.Knowledge(number)],
            Knowledge = new SearchKnowledgeInfo(id, number, $"KB-{number:D4}", title),
        };
    }

    public static SearchDocument Page(SearchRecord record, string fileName, int page, string text)
    {
        var id = Guid.CreateVersion7();
        return new SearchDocument
        {
            Id = $"file:{id}:{page}",
            Kind = SearchHitKind.Attachment,
            Record = record,
            Title = fileName,
            Parts = [new SearchPart(SearchPartKind.Long, $"In {fileName}, page {page}", text)],
            Attachment = new SearchAttachmentInfo(id, fileName, page, null),
        };
    }
}
