using Vitals.Core.Fields;

namespace Vitals.Core.Tests.Support;

internal sealed class FakeContext : IFieldValidationContext
{
    public static FakeContext Default => new();

    public HashSet<string> Environments { get; } = new(StringComparer.OrdinalIgnoreCase) { "Development", "Integration", "Production" };

    public HashSet<Guid> Attachments { get; } = [];

    public HashSet<Guid> Records { get; } = [];

    public HashSet<string> LinkTypes { get; } = new(StringComparer.OrdinalIgnoreCase) { "depends-on", "integrates-with", "replaced-by" };

    public bool IsKnownEnvironment(string code) => Environments.Contains(code);

    public bool IsRecordAttachment(Guid attachmentId) => Attachments.Contains(attachmentId);

    public bool RecordExists(Guid recordId) => Records.Contains(recordId);

    public bool IsKnownLinkType(string code) => LinkTypes.Contains(code);
}
