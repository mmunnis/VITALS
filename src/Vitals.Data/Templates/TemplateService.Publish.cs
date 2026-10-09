using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;

namespace Vitals.Data.Templates;

public sealed partial class TemplateService
{
    /// <summary>
    /// Publishes a template's draft as its next version (the admin screens spec 4.4): the version check of
    /// <see cref="SaveNewVersionAsync"/>, against the version the draft started from. <paramref name="concurrencyStamp"/>
    /// is the stamp of the draft that was reviewed, so what is published is what was reviewed. Refused while the draft has
    /// problems (Invalid, at their paths), when someone saved the draft since (Conflict with its stamp), and when someone
    /// published a version since the draft started (Conflict with that version: the draft is brought up to it first,
    /// <c>POST templates/{id}/draft/bring-in</c>). The draft goes, and records stay on their versions until each one's editor
    /// accepts the update. Audited as Publish.
    /// </summary>
    public async Task<OperationResult<TemplateDetails>> PublishDraftAsync(Guid templateId, Guid concurrencyStamp, CancellationToken cancellationToken = default)
    {
        var template = await db.Templates.SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateDetails>.NotFound(MissingMessage);
        }

        if (template.IsArchived)
        {
            return OperationResult<TemplateDetails>.Conflict(ArchivedMessage);
        }

        var draft = await db.TemplateDrafts.SingleOrDefaultAsync(d => d.TemplateId == templateId, cancellationToken);
        if (draft is null)
        {
            return OperationResult<TemplateDetails>.NotFound(NoDraftMessage);
        }

        if (draft.ConcurrencyStamp != concurrencyStamp)
        {
            return OperationResult<TemplateDetails>.Conflict(ChangedMessage(draft.UpdatedBy), draft.ConcurrencyStamp);
        }

        if (template.CurrentVersion != draft.BaseVersion)
        {
            return await PublishedMeanwhileAsync(templateId, template.CurrentVersion, cancellationToken);
        }

        var definition = TemplateDefinitionJson.Deserialize(draft.Definition);
        var published = await PublishedAsync(templateId, cancellationToken);
        if (await ProblemsAsync(definition, published.Select(p => p.Definition).ToList(), cancellationToken) is { Count: > 0 } problems)
        {
            return OperationResult<TemplateDetails>.Invalid(problems, "Fix the draft’s problems before publishing it.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        var next = template.CurrentVersion + 1;
        var json = TemplateDefinitionJson.Serialize(definition);
        db.TemplateVersions.Add(new TemplateVersionEntity
        {
            TemplateId = templateId,
            Version = next,
            Definition = json,
            CreatedAt = now,
            CreatedBy = by,
        });
        template.CurrentVersion = next;
        template.UpdatedAt = now;
        template.UpdatedBy = by;
        db.TemplateDrafts.Remove(draft);
        db.Audit.Label(template, AuditAction.Publish);
        db.Audit.Label(draft, AuditAction.Publish);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The template's version and the draft's stamp are concurrency tokens: a version published or a draft saved
            // at the same moment wins, and this publish says which. Any other failure stands.
            db.ChangeTracker.Clear();
            var current = await db.Templates.AsNoTracking().Where(t => t.Id == templateId).Select(t => t.CurrentVersion).SingleAsync(cancellationToken);
            if (current != draft.BaseVersion)
            {
                return await PublishedMeanwhileAsync(templateId, current, cancellationToken);
            }

            var saved = await db.TemplateDrafts.AsNoTracking().SingleOrDefaultAsync(d => d.TemplateId == templateId, cancellationToken);
            if (saved?.ConcurrencyStamp == concurrencyStamp)
            {
                throw;
            }

            return saved is null
                ? OperationResult<TemplateDetails>.NotFound(NoDraftMessage)
                : OperationResult<TemplateDetails>.Conflict(ChangedMessage(saved.UpdatedBy), saved.ConcurrencyStamp);
        }

        return OperationResult<TemplateDetails>.Ok(ToDetails(template, json));
    }

    /// <summary>"Sam Whitaker published version 4 since this draft was started…", with the version, so the editor offers to bring it in.</summary>
    private async Task<OperationResult<TemplateDetails>> PublishedMeanwhileAsync(Guid templateId, int current, CancellationToken cancellationToken)
    {
        var by = await db.TemplateVersions
            .AsNoTracking()
            .Where(v => v.TemplateId == templateId && v.Version == current)
            .Select(v => v.CreatedBy)
            .SingleOrDefaultAsync(cancellationToken) ?? "Someone else";
        return OperationResult<TemplateDetails>.Conflict(
            $"{by} published version {current} since this draft was started, so publishing it as it is would undo their changes. Bring version {current} into the draft first.",
            current);
    }
}
