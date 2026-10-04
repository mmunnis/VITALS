namespace Vitals.Core.Fields;

public enum SearchWeight
{
    Short,
    Long,
}

public sealed record SearchText(string Text, SearchWeight Weight);

public enum WatchKind
{
    Certificate,
    Secret,
    Date,
}

/// <summary>A date the dashboard and reminder job watch, wherever it lives in a record.</summary>
public sealed record WatchedDate(string FieldKey, Guid? ValueId, WatchKind Kind, string Name, DateOnly ExpiresOn);

public enum IndexTermKind
{
    Host,
    Ip,
    Environment,
    ExternalId,

    /// <summary>The link type of a recordLink value, so a LinkType code used inside documents counts as in use.</summary>
    LinkType,
}

public sealed record IndexTerm(IndexTermKind Kind, string Value)
{
    public static IndexTerm Of(IndexTermKind kind, string value) => new(kind, value.Trim().ToLowerInvariant());
}
