using Vitals.Core.Records;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>A host name the record picker matched, and where it sits in its record.</summary>
/// <param name="Name">The host name, in lower case.</param>
/// <param name="FieldKey">The field it is in.</param>
/// <param name="FieldLabel">That field's label.</param>
/// <param name="Source"><c>server</c> (a server's host), <c>serverAlias</c> (one of a server's DNS aliases, see <paramref name="ServerHost"/>) or <c>field</c> (any other field, such as a generic host name or a list of DNS aliases).</param>
/// <param name="ServerHost">For a server's DNS alias: that server's host.</param>
public sealed record RecordLookupHostResponse(string Name, string FieldKey, string FieldLabel, HostSourceKind Source, string? ServerHost);

/// <summary>
/// One result of <c>GET records/lookup</c>, the record picker (sub-project 2 spec 5, item 4): an active system or
/// component, with what the picker shows of it and what matched.
/// </summary>
/// <param name="SystemName">For a component, its system's name ("Payroll database · SQLCLUS01").</param>
/// <param name="ClassCode">A system's class, or a component's system's.</param>
/// <param name="Match"><c>name</c>, <c>alias</c> (see <paramref name="Alias"/>) or <c>host</c> (see <paramref name="Host"/>).</param>
/// <param name="Host">For a host match: the host name and where it sits.</param>
public sealed record RecordLookupItemResponse(
    Guid RecordId,
    RecordKind Kind,
    string Name,
    Guid? SystemId,
    string? SystemName,
    string? ShortDescription,
    string? ClassCode,
    string? TypeCode,
    Guid TemplateId,
    string TemplateName,
    LookupMatch Match,
    string? Alias,
    RecordLookupHostResponse? Host)
{
    public static RecordLookupItemResponse From(RecordLookupItem i) =>
        new(
            i.RecordId,
            i.Kind,
            i.Name,
            i.SystemId,
            i.SystemName,
            i.ShortDescription,
            i.ClassCode,
            i.TypeCode,
            i.TemplateId,
            i.TemplateName,
            i.Match,
            i.Alias,
            i.Host is { } host ? new RecordLookupHostResponse(host.Name, host.Source.FieldKey, host.Source.FieldLabel, host.Source.Kind, host.Source.ServerHost) : null);
}
