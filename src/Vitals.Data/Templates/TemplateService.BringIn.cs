using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Templates;

namespace Vitals.Data.Templates;

public sealed partial class TemplateService
{
    /// <summary>
    /// Brings the version someone published since the draft was started into the draft (the admin screens spec 4.6,
    /// choice 2): <see cref="TemplateMerge"/> merges the version the draft started from, the newer one and the draft; their
    /// changes come in, and where both changed the same part the draft's stays. The draft then starts from the newer
    /// version, so it publishes as the one after it. <paramref name="version"/> is the version that was reviewed: one that
    /// isn't the current version any more is a Conflict carrying the current one. The stamp is checked as a save's is.
    /// </summary>
    public async Task<OperationResult<TemplateEditorState>> BringInVersionAsync(Guid templateId, Guid concurrencyStamp, int version, CancellationToken cancellationToken = default)
    {
        var template = await db.Templates.AsNoTracking().SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateEditorState>.NotFound(MissingMessage);
        }

        if (template.IsArchived)
        {
            return OperationResult<TemplateEditorState>.Conflict(ArchivedMessage);
        }

        var draft = await db.TemplateDrafts.SingleOrDefaultAsync(d => d.TemplateId == templateId, cancellationToken);
        if (draft is null)
        {
            return OperationResult<TemplateEditorState>.NotFound(NoDraftMessage);
        }

        if (draft.ConcurrencyStamp != concurrencyStamp)
        {
            return OperationResult<TemplateEditorState>.Conflict(ChangedMessage(draft.UpdatedBy), draft.ConcurrencyStamp);
        }

        if (version != template.CurrentVersion)
        {
            return OperationResult<TemplateEditorState>.Conflict(
                $"Version {template.CurrentVersion} is the newest now. Review what it changed, then bring it into the draft.",
                template.CurrentVersion);
        }

        if (draft.BaseVersion != template.CurrentVersion)
        {
            // The merge goes by key: two entries with one key, or one with none, would lose one side.
            var mine = TemplateDefinitionJson.Deserialize(draft.Definition);
            if (KeyClashes(mine) is { Count: > 0 } clashes)
            {
                return OperationResult<TemplateEditorState>.Invalid(clashes, $"Fix the draft’s keys before bringing version {template.CurrentVersion} in, so nothing in it is lost.");
            }

            var published = await PublishedAsync(templateId, cancellationToken);
            var from = published.Where(p => p.Version == draft.BaseVersion).Select(p => p.Definition).FirstOrDefault() ?? new TemplateDefinition();
            var newer = published.Single(p => p.Version == template.CurrentVersion).Definition;
            var merged = TemplateMerge.Merge(from, newer, mine);
            draft.Definition = TemplateDefinitionJson.Serialize(merged.Definition);
            draft.BaseVersion = template.CurrentVersion;
            draft.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            draft.UpdatedBy = UserStamp.Name(user);
            draft.ConcurrencyStamp = Guid.NewGuid();
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
                var current = await db.TemplateDrafts.AsNoTracking().SingleOrDefaultAsync(d => d.TemplateId == templateId, cancellationToken);
                return current is null
                    ? OperationResult<TemplateEditorState>.NotFound(NoDraftMessage)
                    : OperationResult<TemplateEditorState>.Conflict(ChangedMessage(current.UpdatedBy), current.ConcurrencyStamp);
            }
        }

        return OperationResult<TemplateEditorState>.Ok((await EditorStateAsync(templateId, cancellationToken))!);
    }

    /// <summary>Sections and fields whose keys aren't valid or are taken by an earlier one, at their paths.</summary>
    private static List<FieldError> KeyClashes(TemplateDefinition definition)
    {
        var errors = new List<FieldError>();
        Check(definition.Sections.Select(s => s.Key), "sections", "Two sections share this key.");
        Check(definition.Fields.Select(f => f.Key), "fields", "Two fields share this key.");
        return errors;

        void Check(IEnumerable<string> keys, string root, string message)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var i = 0;
            foreach (var key in keys)
            {
                var path = FieldPath.Root(root).Index(i++).Property("key");
                if (!KeyRules.IsValid(key))
                {
                    errors.Add(new FieldError(path, KeyRules.InvalidMessage));
                }
                else if (!seen.Add(key))
                {
                    errors.Add(new FieldError(path, message));
                }
            }
        }
    }
}
