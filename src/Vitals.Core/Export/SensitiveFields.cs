using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;

namespace Vitals.Core.Export;

/// <summary>
/// The fields an export calls sensitive (sub-project 3 spec 2): secrets and certificates, alone or in a list. They are
/// exported, as metadata only, when the person chooses "Sensitive fields"; otherwise they are left out and the export
/// says so.
/// </summary>
public static class SensitiveFields
{
    public static bool Holds(IFieldType type, FieldDefinition definition) => type switch
    {
        SecretFieldType or CertificateFieldType => true,
        ListFieldType list => list.ItemTypeOf(definition) is SecretFieldType or CertificateFieldType,
        _ => false,
    };
}
