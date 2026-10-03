namespace Vitals.Core.Fields;

/// <summary>Checks that need data outside the record. Phase 2 implements this against the database.</summary>
public interface IFieldValidationContext
{
    bool IsKnownEnvironment(string code);

    bool IsRecordAttachment(Guid attachmentId);

    bool RecordExists(Guid recordId);

    bool IsKnownLinkType(string code);
}
