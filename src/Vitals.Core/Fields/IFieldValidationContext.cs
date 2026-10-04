namespace Vitals.Core.Fields;

/// <summary>Checks that need data outside the record. Implementations are a preloaded, synchronous snapshot (Phase 2 loads environments, link types, the record's attachment ids and the record ids referenced by the document before validation); field types must not assume I/O happens here.</summary>
public interface IFieldValidationContext
{
    bool IsKnownEnvironment(string code);

    bool IsRecordAttachment(Guid attachmentId);

    bool RecordExists(Guid recordId);

    bool IsKnownLinkType(string code);
}
