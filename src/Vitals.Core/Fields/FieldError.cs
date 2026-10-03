namespace Vitals.Core.Fields;

public sealed record FieldError(string Path, string Message)
{
    public FieldError(FieldPath path, string message) : this(path.Value, message)
    {
    }
}
