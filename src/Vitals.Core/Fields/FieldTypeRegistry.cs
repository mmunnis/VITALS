using System.Diagnostics.CodeAnalysis;
using Vitals.Core.Fields.Types;

namespace Vitals.Core.Fields;

public sealed class FieldTypeRegistry
{
    private readonly Dictionary<string, IFieldType> _types = new(StringComparer.Ordinal);

    public IReadOnlyCollection<IFieldType> All => _types.Values;

    public static FieldTypeRegistry CreateDefault()
    {
        var registry = new FieldTypeRegistry();
        registry.Add(new TextFieldType());
        registry.Add(new NumberFieldType());
        registry.Add(new DateFieldType());
        registry.Add(new CheckboxFieldType());
        registry.Add(new UrlFieldType());
        registry.Add(new IpAddressFieldType());
        registry.Add(new HostNameFieldType());
        registry.Add(new RichTextFieldType());
        registry.Add(new ContactFieldType());
        registry.Add(new ServerFieldType());
        registry.Add(new SecretFieldType());
        registry.Add(new CertificateFieldType());
        registry.Add(new AttachmentFieldType());
        registry.Add(new RecordLinkFieldType());
        registry.Add(new ExternalReferenceFieldType());
        registry.Add(new ListFieldType(registry));
        registry.Add(new TableFieldType(registry));
        return registry;
    }

    public void Add(IFieldType type)
    {
        if (!_types.TryAdd(type.Key, type))
        {
            throw new InvalidOperationException($"A field type with key '{type.Key}' is already registered.");
        }
    }

    public bool TryGet(string? key, [NotNullWhen(true)] out IFieldType? type)
    {
        if (key is null)
        {
            type = null;
            return false;
        }

        return _types.TryGetValue(key, out type);
    }

    public IFieldType Get(string key) =>
        TryGet(key, out var type) ? type : throw new KeyNotFoundException($"Unknown field type '{key}'.");
}
