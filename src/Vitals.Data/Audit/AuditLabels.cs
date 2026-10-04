using Vitals.Data.Entities;

namespace Vitals.Data.Audit;

/// <summary>
/// The domain actions of the next SaveChanges (spec 4.8). A service that archives, restores, reviews or upgrades labels
/// the entities it changes, and <see cref="AuditInterceptor"/> records their changes under that action instead of
/// Create, Update or Delete. Labels belong to one <see cref="VitalsDbContext"/> and are cleared when it saves.
/// </summary>
public sealed class AuditLabels
{
    private readonly Dictionary<object, AuditAction> _labels = new(ReferenceEqualityComparer.Instance);

    /// <summary>Events the interceptor added to the context that have not been saved yet (a failed save is retried).</summary>
    internal List<AuditEventEntity> Captured { get; } = [];

    /// <summary>Records the next saved change of <paramref name="entity"/> as <paramref name="action"/>.</summary>
    public void Label(object entity, AuditAction action)
    {
        ArgumentNullException.ThrowIfNull(entity);
        _labels[entity] = action;
    }

    internal AuditAction? For(object entity) => _labels.TryGetValue(entity, out var action) ? action : null;

    internal void Clear()
    {
        _labels.Clear();
        Captured.Clear();
    }
}
