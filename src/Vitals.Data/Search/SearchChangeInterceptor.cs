using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Vitals.Data.Entities;

namespace Vitals.Data.Search;

/// <summary>
/// The change feed's writer (sub-project 4 spec 4): every save that changes what search shows adds a
/// <see cref="SearchChangeEntity"/> to the same SaveChanges, so it commits or rolls back with the change itself.
/// <see cref="ServiceCollectionExtensions.AddVitalsData"/> adds it to every context the app creates, as it does the
/// audit interceptor. One row per thing changed per save:
/// <list type="bullet">
/// <item>a system or component created, deleted, or changed in what search reads (name, short description, aliases,
/// type, class, owner, template and version, document, archived, parent component): archive, restore, template
/// upgrade and move included; a review, which changes only review dates, writes none;</item>
/// <item>a knowledge entry created, deleted, or changed in its title, symptoms, cause, solution or tags;</item>
/// <item>an attachment uploaded or deleted, or its text stored (the attachment must be tracked by then, so its record is known).</item>
/// </list>
/// A save that failed and is tried again drops the rows it added before, as the audit does.
/// </summary>
public sealed class SearchChangeInterceptor(TimeProvider clock) : SaveChangesInterceptor
{
    private static readonly HashSet<string> RecordProperties = new(StringComparer.Ordinal)
    {
        nameof(RecordEntity.Name), nameof(RecordEntity.ShortDescription), nameof(RecordEntity.Aliases), nameof(RecordEntity.TypeCode),
        nameof(SystemRecord.ClassCode), nameof(RecordEntity.OwnerName), nameof(RecordEntity.OwnerEmail), nameof(RecordEntity.TemplateId),
        nameof(RecordEntity.TemplateVersion), nameof(RecordEntity.Document), nameof(RecordEntity.IsArchived), nameof(ComponentRecord.ParentComponentId),
    };

    private static readonly HashSet<string> EntryProperties = new(StringComparer.Ordinal)
    {
        nameof(KnowledgeEntryEntity.Title), nameof(KnowledgeEntryEntity.Symptoms), nameof(KnowledgeEntryEntity.Cause),
        nameof(KnowledgeEntryEntity.Solution), nameof(KnowledgeEntryEntity.Tags),
    };

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Saved(eventData.Context);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Saved(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Capture(DbContext? context)
    {
        if (context is not VitalsDbContext db)
        {
            return;
        }

        // A save that failed and is being retried still holds the rows added for it: drop them and start again.
        foreach (var stale in db.PendingSearchChanges)
        {
            var entry = db.Entry(stale);
            if (entry.State == EntityState.Added)
            {
                entry.State = EntityState.Detached;
            }
        }

        db.PendingSearchChanges.Clear();
        db.ChangeTracker.DetectChanges();
        var at = clock.GetUtcNow().UtcDateTime;
        var changes = new Dictionary<(SearchEntityKind, Guid), SearchChangeEntity>();
        foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList())
        {
            if (Subject(db, entry) is not { } subject)
            {
                continue;
            }

            var change = entry.State switch
            {
                EntityState.Added when entry.Entity is not AttachmentTextEntity => SearchChangeKind.Created,
                EntityState.Deleted when entry.Entity is not AttachmentTextEntity => SearchChangeKind.Deleted,
                _ => SearchChangeKind.Updated,
            };

            // The attachment's own creation or deletion says more than its text's.
            var key = (subject.Kind, subject.Id);
            if (changes.TryGetValue(key, out var existing))
            {
                if (change != SearchChangeKind.Updated)
                {
                    existing.Change = change;
                }

                continue;
            }

            changes[key] = new SearchChangeEntity { EntityKind = subject.Kind, EntityId = subject.Id, RecordId = subject.RecordId, Change = change, At = at };
        }

        foreach (var row in changes.Values)
        {
            db.SearchChanges.Add(row);
            db.PendingSearchChanges.Add(row);
        }
    }

    private static void Saved(DbContext? context)
    {
        if (context is VitalsDbContext db)
        {
            db.PendingSearchChanges.Clear();
        }
    }

    private static (SearchEntityKind Kind, Guid Id, Guid RecordId)? Subject(VitalsDbContext db, EntityEntry entry) => entry.Entity switch
    {
        RecordEntity record when Relevant(entry, RecordProperties) => (SearchEntityKind.Record, record.Id, record.Id),
        KnowledgeEntryEntity knowledge when Relevant(entry, EntryProperties) => (SearchEntityKind.KnowledgeEntry, knowledge.Id, knowledge.RecordId),
        AttachmentEntity attachment => (SearchEntityKind.Attachment, attachment.Id, attachment.RecordId),
        AttachmentTextEntity text => (SearchEntityKind.Attachment, text.AttachmentId, RecordOf(db, text.AttachmentId)),
        _ => null,
    };

    /// <summary>Created and deleted always count; a change only when a property search reads changed.</summary>
    private static bool Relevant(EntityEntry entry, HashSet<string> properties) =>
        entry.State != EntityState.Modified || entry.Properties.Any(p => p.IsModified && properties.Contains(p.Metadata.Name));

    private static Guid RecordOf(VitalsDbContext db, Guid attachmentId) =>
        db.ChangeTracker.Entries<AttachmentEntity>().FirstOrDefault(a => a.Entity.Id == attachmentId)?.Entity.RecordId
        ?? throw new InvalidOperationException($"Attachment {attachmentId} must be loaded before its text is saved: the search feed needs its record.");
}
