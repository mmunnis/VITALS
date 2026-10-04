using System.Text.Json.Serialization;

namespace Vitals.Core.Fields;

[method: JsonConstructor]
public sealed record FieldError(string Path, string Message)
{
    public FieldError(FieldPath path, string message) : this(path.Value, message)
    {
    }
}
