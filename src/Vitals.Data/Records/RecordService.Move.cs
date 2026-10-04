using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    /// <summary>
    /// Moves a component within its system without resending the whole record (drag and drop in the tree). The stamp
    /// must be the one the editor read: a stale stamp, or a rival save that lands first, is a Conflict carrying the
    /// current stamp. The placement and name rules of a save apply. The document is not validated again, so a record
    /// whose values fail a rule added since can still be moved. Placement is editor-owned, so the stamp is regenerated.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> MoveAsync(
        Guid componentId,
        Guid? parentComponentId,
        int sortOrder,
        Guid expectedStamp,
        CancellationToken cancellationToken = default)
    {
        if (await FindAsync(componentId, RecordKind.Component, tracked: true, cancellationToken) is not ComponentRecord component)
        {
            return OperationResult<RecordDetails>.NotFound(MissingMessage(RecordKind.Component));
        }

        if (component.ConcurrencyStamp != expectedStamp)
        {
            return OperationResult<RecordDetails>.Conflict(StaleMessage, component.ConcurrencyStamp);
        }

        if (component.IsArchived)
        {
            return OperationResult<RecordDetails>.Conflict(ArchivedMessage);
        }

        var errors = new List<FieldError>();
        if (await PlacementErrorAsync(component, parentComponentId, isNew: false, MoveParentPath, cancellationToken) is { } error)
        {
            errors.Add(error);
        }

        if (SortOrderError(sortOrder, MoveSortOrderPath) is { } sortOrderError)
        {
            errors.Add(sortOrderError);
        }

        if (errors.Count > 0)
        {
            return OperationResult<RecordDetails>.Invalid(errors);
        }

        if (await NameTakenAsync(component, component.Name, parentComponentId, cancellationToken) is { } taken)
        {
            return OperationResult<RecordDetails>.Conflict(NameTakenMessage(component, taken));
        }

        component.ParentComponentId = parentComponentId;
        component.SortOrder = sortOrder;
        Touch(component, clock.GetUtcNow().UtcDateTime, UserStamp.Name(user));
        if (await SaveEditAsync(componentId, expectedStamp, cancellationToken) is { } current)
        {
            return OperationResult<RecordDetails>.Conflict(StaleMessage, current);
        }

        return OperationResult<RecordDetails>.Ok(await DetailsAsync(componentId, cancellationToken));
    }
}
