using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    internal const string DepthMessage = "Components can nest two levels deep.";

    /// <summary>Where a placement error is reported by <c>MoveAsync</c>, whose arguments are the placement itself.</summary>
    private const string MoveParentPath = "parentComponentId";

    /// <summary>Where it is reported by a save, whose write model nests the placement (<see cref="RecordInput.Placement"/>).</summary>
    private const string PlacementParentPath = "placement.parentComponentId";

    private const string MoveSortOrderPath = "sortOrder";
    private const string PlacementSortOrderPath = "placement.sortOrder";

    /// <summary>A sort order is 0 or more. Null when it is.</summary>
    private static FieldError? SortOrderError(int sortOrder, string path) =>
        sortOrder < 0 ? new FieldError(path, "Use 0 or more.") : null;

    /// <summary>
    /// Where a component may sit: directly under its system, or under a top-level component of the same system that is
    /// not archived (system → component → sub-component). A move is checked the same way, and a component that has
    /// sub-components (archived ones count, so they can be restored) can only sit directly under its system. Moving
    /// to another system is out of scope. <paramref name="path"/> is the error path (<see cref="MoveParentPath"/> or
    /// <see cref="PlacementParentPath"/>).
    /// </summary>
    private async Task<FieldError?> PlacementErrorAsync(ComponentRecord component, Guid? parentId, bool isNew, string path, CancellationToken cancellationToken)
    {
        if (parentId is not { } id)
        {
            return null;
        }

        if (id == component.Id)
        {
            return new FieldError(path, "A component can't be its own parent.");
        }

        var parent = await db.Records
            .OfType<ComponentRecord>()
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new { c.SystemId, c.ParentComponentId, c.IsArchived })
            .SingleOrDefaultAsync(cancellationToken);
        if (parent is null || parent.SystemId != component.SystemId)
        {
            return new FieldError(path, "Choose a component of the same system.");
        }

        if (parent.ParentComponentId is not null
            || (!isNew && await db.Records.OfType<ComponentRecord>().AnyAsync(c => c.ParentComponentId == component.Id, cancellationToken)))
        {
            return new FieldError(path, DepthMessage);
        }

        if (parent.IsArchived)
        {
            return new FieldError(path, "This component is archived. Choose another parent.");
        }

        return null;
    }
}
