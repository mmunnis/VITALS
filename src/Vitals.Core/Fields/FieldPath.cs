namespace Vitals.Core.Fields;

/// <summary>
/// Address of a value inside a request, used as the key of a validation error.
/// Object values and table rows are addressed by id; arrays of primitives by index.
/// </summary>
public readonly record struct FieldPath(string Value)
{
    public static FieldPath Root(string name) => new(name);

    public static FieldPath ForValue(string fieldKey) => new($"values.{fieldKey}");

    public FieldPath Property(string name) => new($"{Value}.{name}");

    public FieldPath Item(Guid id) => new($"{Value}[{id}]");

    public FieldPath Index(int index) => new($"{Value}[{index}]");

    public override string ToString() => Value;
}
