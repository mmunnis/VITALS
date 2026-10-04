using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    internal const string DepthMessage = "Components can nest two levels deep.";

    private const string ParentPath = "parentComponentId";

    /// <summary>
    /// Where a component may sit: directly under its system, or under a top-level component of the same system that is
    /// not archived (system → component → sub-component). Moving to another system is out of scope.
    /// </summary>
    private async Task<FieldError?> PlacementErrorAsync(ComponentRecord component, Guid? parentId, bool isNew, CancellationToken cancellationToken)
    {
        if (parentId is not { } id)
        {
            return null;
        }

        var parent = await db.Records
            .OfType<ComponentRecord>()
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new { c.SystemId, c.ParentComponentId, c.IsArchived })
            .SingleOrDefaultAsync(cancellationToken);
        if (parent is null || parent.SystemId != component.SystemId)
        {
            return new FieldError(ParentPath, "Choose a component of the same system.");
        }

        if (parent.ParentComponentId is not null)
        {
            return new FieldError(ParentPath, DepthMessage);
        }

        if (parent.IsArchived)
        {
            return new FieldError(ParentPath, "This component is archived. Choose another parent.");
        }

        return null;
    }
}
