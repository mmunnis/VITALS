using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;

/// <summary>Value: { id, subject, issuer, thumbprint, expiresOn, installedOn, renewalNotes }.</summary>
public sealed class CertificateFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["subject", "issuer", "thumbprint", "expiresOn", "installedOn", "renewalNotes"];
    private static readonly string[] ShortStrings = ["subject", "issuer", "thumbprint", "expiresOn", "installedOn"];
    private static readonly string[] LongStrings = ["renewalNotes"];

    public override string Key => "certificate";

    public override string DisplayName => "Certificate";

    public override string Description => "A TLS or signing certificate: subject, issuer, thumbprint, where it is installed and when it expires.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => ObjectValue.Normalize(value, Strings);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject certificate)
        {
            yield return Error(path, "Expected a certificate.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(certificate, Strings, path))
        {
            yield return error;
        }

        foreach (var error in ObjectValue.LengthErrors(certificate, ShortStrings, LongStrings, path))
        {
            yield return error;
        }

        if (certificate["subject"] is null)
        {
            yield return Error(path.Property("subject"), "Enter the certificate subject.");
        }

        var expires = JsonRead.String(certificate["expiresOn"]);
        if (certificate["expiresOn"] is null)
        {
            yield return Error(path.Property("expiresOn"), "Enter the expiry date.");
        }
        else if (expires is not null && !Validators.TryParseDate(expires, out _))
        {
            yield return Error(path.Property("expiresOn"), Validators.DateMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "subject"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        foreach (var text in ObjectValue.Short(value, "subject", "issuer", "thumbprint", "installedOn"))
        {
            yield return text;
        }

        if (ObjectValue.Str(value, "renewalNotes") is { Length: > 0 } notes)
        {
            yield return new SearchText(notes, SearchWeight.Long);
        }
    }

    public override IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition)
    {
        if (Validators.TryParseDate(ObjectValue.Str(value, "expiresOn"), out var date))
        {
            yield return new WatchedDate(definition.Key, ObjectValue.IdOf(value), WatchKind.Certificate, ObjectValue.Str(value, "subject") ?? definition.Label, date);
        }
    }

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (ObjectValue.Str(value, "installedOn") is { Length: > 0 } host && Validators.IsHostName(host))
        {
            yield return IndexTerm.Of(IndexTermKind.Host, host);
        }
    }

    /// <summary>A card of the certificate, only when sensitive fields are included.</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (!context.IncludeSensitive || ObjectValue.Str(value, "subject") is not { Length: > 0 } subject)
        {
            return [];
        }

        var rows = new List<KeyValueRow>();
        SecretFieldType.AddRow(rows, "Issuer", ObjectValue.Str(value, "issuer"), TextStyle.None);
        SecretFieldType.AddRow(rows, "Thumbprint", ObjectValue.Str(value, "thumbprint"), TextStyle.Mono);
        SecretFieldType.AddRow(rows, "Installed on", ObjectValue.Str(value, "installedOn"), TextStyle.Mono);
        var expires = SecretFieldType.ExpiryRow(ObjectValue.Str(value, "expiresOn"), context.Today, rows);
        SecretFieldType.AddRow(rows, "Renewal", ObjectValue.Str(value, "renewalNotes"), TextStyle.None);
        return [new CardBlock(CardKind.Certificate, subject, rows) { Tag = expires is { } day ? ExpiryTag.For(day, context.Today) : null }];
    }
}
