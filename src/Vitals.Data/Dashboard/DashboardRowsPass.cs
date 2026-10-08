using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Templates;

namespace Vitals.Data.Dashboard;

/// <summary>
/// Fills the dashboard's projections (<see cref="DashboardRows"/>) for the records saved before they existed (sub-project
/// 5 spec 3 "5a": "a one-off pass fills it for existing records"). Startup runs it under the startup lock, after the
/// migrations; the counter <see cref="CounterName"/> records that it finished, so it runs once a database.
/// <list type="bullet">
/// <item>Each system is written with its components in one SaveChanges. A save that lands meanwhile and replaces rows
/// the pass read makes that SaveChanges fail; the system is then read again and written once more. (A record that had
/// no rows yet has nothing to collide on: a save landing then could leave its rows twice, until its next save. Saves
/// don't land while the pass runs, unless a server on the older version is still running or an earlier pass failed.)</item>
/// <item>A record that can't be read (its document or its template version) is logged and left without rows, and
/// never stops the rest, as search's indexer does. So is a system whose rows can't be written twice.</item>
/// <item>Replacing rows twice does no harm, so a pass that stops part way is simply run again at the next start.</item>
/// </list>
/// </summary>
public sealed class DashboardRowsPass(VitalsDbContext db, RecordProjector projector, ILogger<DashboardRowsPass> logger)
{
    public const string CounterName = "Dashboard:Rows";

    /// <summary>Raise it when the rows gain something every record must be read again for.</summary>
    public const long Version = 1;

    /// <summary>Fills the rows unless that was done before. Returns how many records it gave rows.</summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Counters.AsNoTracking().AnyAsync(c => c.Name == CounterName && c.Value >= Version, cancellationToken))
        {
            return 0;
        }

        var definitions = new Dictionary<(Guid, int), TemplateDefinition>();
        var systemIds = await db.Records.OfType<SystemRecord>().AsNoTracking().OrderBy(s => s.Id).Select(s => s.Id).ToListAsync(cancellationToken);
        var filled = 0;
        var skipped = 0;
        foreach (var systemId in systemIds)
        {
            for (var attempt = 1; attempt <= ServerWrites.Attempts; attempt++)
            {
                var (written, unreadable) = await SystemAsync(systemId, definitions, cancellationToken);
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                    filled += written;
                    skipped += unreadable;
                    break;
                }
                catch (DbUpdateException ex) when (attempt < ServerWrites.Attempts)
                {
                    logger.LogInformation(ex, "The dashboard's rows of system {SystemId} changed while they were filled in; reading it again.", systemId);
                }
                catch (DbUpdateException ex)
                {
                    logger.LogWarning(ex, "The dashboard's rows of system {SystemId} could not be filled in; its records get them at their next save.", systemId);
                    skipped += written + unreadable;
                }
                finally
                {
                    db.ChangeTracker.Clear();
                }
            }
        }

        var counter = await db.Counters.SingleOrDefaultAsync(c => c.Name == CounterName, cancellationToken);
        if (counter is null)
        {
            db.Counters.Add(new CounterEntity { Name = CounterName, Value = Version });
        }
        else
        {
            counter.Value = Version;
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Filled in the dashboard's contacts and missing fields for {Count} records saved before them; {Skipped} could not be read.", filled, skipped);
        return filled;
    }

    /// <summary>Replaces the rows of a system and its components, through the change tracker. Returns how many records it gave rows, and how many it couldn't read.</summary>
    private async Task<(int Written, int Unreadable)> SystemAsync(Guid systemId, Dictionary<(Guid, int), TemplateDefinition> definitions, CancellationToken cancellationToken)
    {
        var records = await db.Records
            .AsNoTracking()
            .Where(r => r.Id == systemId || (r is ComponentRecord && ((ComponentRecord)r).SystemId == systemId))
            .ToListAsync(cancellationToken);
        var written = 0;
        var unreadable = 0;
        foreach (var record in records)
        {
            RecordProjection projection;
            try
            {
                projection = projector.Project(RecordDocument.FromJson(record.Document), await DefinitionAsync(record, definitions, cancellationToken));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Record {RecordId} could not be read, so the dashboard has no contacts or missing fields for it until it is saved again.", record.Id);
                unreadable++;
                continue;
            }

            await DashboardRows.ReplaceAsync(db, record, systemId, projection, cancellationToken);
            written++;
        }

        return (written, unreadable);
    }

    private async Task<TemplateDefinition> DefinitionAsync(RecordEntity record, Dictionary<(Guid, int), TemplateDefinition> definitions, CancellationToken cancellationToken)
    {
        var key = (record.TemplateId, record.TemplateVersion);
        if (!definitions.TryGetValue(key, out var definition))
        {
            definition = TemplateDefinitionJson.Deserialize(await db.TemplateVersions
                .AsNoTracking()
                .Where(v => v.TemplateId == record.TemplateId && v.Version == record.TemplateVersion)
                .Select(v => v.Definition)
                .SingleAsync(cancellationToken));
            definitions[key] = definition;
        }

        return definition;
    }
}
