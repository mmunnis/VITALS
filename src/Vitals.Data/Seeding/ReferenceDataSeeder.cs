using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Lookups;
using Vitals.Data.Templates;

namespace Vitals.Data.Seeding;

/// <summary>What one run of <see cref="ReferenceDataSeeder"/> did. Versions it applied are <c>FromVersion</c> + 1 to <c>ToVersion</c>.</summary>
public sealed record ReferenceDataResult(
    int FromVersion,
    int ToVersion,
    int LookupsAdded,
    int SettingsAdded,
    int CountersAdded,
    int TemplatesAdded,
    IReadOnlyList<string> TemplatesSkipped);

/// <summary>
/// Seeds the reference data (spec 7) in every environment. <c>AppSettings["Seed:ReferenceDataVersion"]</c> records the
/// last version applied. Each newer version is applied once, in one transaction, and inserts only its own items:
/// <list type="bullet">
/// <item>Lookup codes go through <see cref="LookupService"/>, appended to the category as it is now, so the category's
/// version moves on; a code the category already has (in any spelling) is kept as it is.</item>
/// <item>Settings and counters are added when their row is missing; a value an administrator set is kept.</item>
/// <item>Templates go through <see cref="TemplateService"/> with their fixed ids. One whose id exists is kept, and one
/// whose name an active template already has is skipped with a warning.</item>
/// </list>
/// Items of a version already applied are never inserted again, so an item an administrator deletes or renames does
/// not come back. Another instance applying the same version at the same moment is not a failure. A version that
/// fails for any other reason is tried once more (a deadlock victim, an administrator's edit meeting a new version)
/// before the failure is reported.
/// </summary>
public sealed class ReferenceDataSeeder(VitalsDbContext db, LookupService lookups, TemplateService templates, ILogger<ReferenceDataSeeder> logger)
{
    public const string VersionKey = "Seed:ReferenceDataVersion";

    private const int MaxAttempts = 2;

    /// <summary>The most characters of a stored value an error message repeats.</summary>
    private const int EchoLength = 40;

    /// <summary>
    /// For tests: runs after the recorded version was read and before a version's transaction begins, where another
    /// instance can get in.
    /// </summary>
    internal Func<Task>? BeforeApplying { get; set; }

    /// <summary>Applies every version of <see cref="ReferenceData.Versions"/> the database has not seen.</summary>
    public Task<ReferenceDataResult> SeedAsync(CancellationToken cancellationToken = default) => SeedAsync(ReferenceData.Versions, cancellationToken);

    /// <summary>Applies every version of <paramref name="versions"/> newer than the recorded one, oldest first.</summary>
    public async Task<ReferenceDataResult> SeedAsync(IReadOnlyList<ReferenceDataVersion> versions, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(versions);
        var from = await ReadVersionAsync(cancellationToken);
        if (versions.Count > 0 && from > versions.Max(v => v.Number))
        {
            logger.LogWarning(
                "The database has reference data version {Stored}, newer than version {Latest}, the newest this build knows. Was it set up by a newer release? Nothing was applied.",
                from,
                versions.Max(v => v.Number));
        }

        var tally = new Tally();
        var to = from;
        foreach (var version in versions.Where(v => v.Number > from).OrderBy(v => v.Number))
        {
            var before = tally.Copy();
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    tally = before.Copy();
                    await ApplyAsync(version, tally, cancellationToken);
                    break;
                }
                catch (Exception ex) when (ex is DbUpdateException or DbException or InvalidOperationException)
                {
                    // Another instance starting at the same moment may have applied this version first: that is success.
                    db.ChangeTracker.Clear();
                    if (await AppliedMeanwhileAsync(version.Number, ex, cancellationToken))
                    {
                        tally = before;
                        logger.LogInformation("Another instance applied reference data version {Version} while this one was starting.", version.Number);
                        break;
                    }

                    // Otherwise try the whole version once more, in a new transaction (a deadlock victim can check
                    // before the winner commits, and an administrator's edit can meet the version's lookups); then report.
                    if (attempt == MaxAttempts)
                    {
                        throw;
                    }

                    logger.LogWarning(ex, "Reference data version {Version} could not be applied; trying once more.", version.Number);
                }
            }

            to = version.Number;
        }

        if (to > from)
        {
            logger.LogInformation(
                "Reference data is at version {Version}. Added lookup values: {Lookups}, settings: {Settings}, counters: {Counters}, templates: {Templates}.",
                to,
                tally.Lookups,
                tally.Settings,
                tally.Counters,
                tally.Templates);
        }

        return new ReferenceDataResult(from, to, tally.Lookups, tally.Settings, tally.Counters, tally.Templates, tally.Skipped);
    }

    /// <summary>The version recorded in AppSettings; 0 when there is none.</summary>
    public async Task<int> ReadVersionAsync(CancellationToken cancellationToken = default)
    {
        var stored = await db.AppSettings.AsNoTracking().Where(s => s.Key == VersionKey).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken);
        if (stored is null)
        {
            return 0;
        }

        int version;
        try
        {
            version = JsonSerializer.Deserialize<int>(stored);
        }
        catch (JsonException ex)
        {
            throw NotAVersion(stored, ex);
        }

        // 0 still means none has been applied; below that is not a version.
        return version >= 0 ? version : throw NotAVersion(stored, null);
    }

    /// <summary>Treating a stored value that is not a version as 0 would bring back every item an administrator deleted, so startup stops instead.</summary>
    private static InvalidOperationException NotAVersion(string stored, Exception? inner)
    {
        var echoed = new string([.. stored.Take(EchoLength).Select(c => char.IsControl(c) ? ' ' : c)]);
        if (stored.Length > EchoLength)
        {
            echoed += "...";
        }

        return new InvalidOperationException(
            $"The setting {VersionKey} holds '{echoed}', which is not a version number. Set it to the reference data version this database has (1 or more).",
            inner);
    }

    /// <summary>
    /// True when the version is recorded now, so another instance applied it. If the check itself fails, both errors are
    /// thrown together: the original must not be hidden behind the check's.
    /// </summary>
    private async Task<bool> AppliedMeanwhileAsync(int version, Exception original, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadVersionAsync(cancellationToken) >= version;
        }
        catch (Exception check)
        {
            throw new AggregateException($"Reference data version {version} could not be applied, and checking whether another instance applied it failed too.", original, check);
        }
    }

    private async Task ApplyAsync(ReferenceDataVersion version, Tally tally, CancellationToken cancellationToken)
    {
        if (BeforeApplying is { } beforeApplying)
        {
            await beforeApplying();
        }

        // Inside the transaction every item is added only when it is missing, so an instance that applied this version
        // between our read of the version and now leaves us nothing to add.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var category in version.Lookups.GroupBy(l => l.Category, StringComparer.Ordinal))
        {
            tally.Lookups += await AddLookupsAsync(category.Key, category.Select(l => l.Value).ToList(), cancellationToken);
        }

        tally.Settings += await AddSettingsAsync(version.Settings, cancellationToken);
        tally.Counters += await AddCountersAsync(version.Counters, cancellationToken);
        foreach (var template in version.Templates)
        {
            switch (await AddTemplateAsync(template, cancellationToken))
            {
                case TemplateOutcome.Added:
                    tally.Templates++;
                    break;
                case TemplateOutcome.NameTaken:
                    tally.Skipped.Add(template.Name);
                    break;
            }
        }

        await WriteVersionAsync(version.Number, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Appends the codes the category does not have yet, through the lookup service (validated, versioned, audited).</summary>
    private async Task<int> AddLookupsAsync(string category, IReadOnlyList<LookupValue> values, CancellationToken cancellationToken)
    {
        var current = await lookups.ListAsync(category, includeInactive: true, cancellationToken);
        if (!current.IsOk)
        {
            throw new InvalidOperationException($"Reference data names the lookup category '{category}', which does not exist.");
        }

        var missing = values
            .Where(v => !current.Value.Values.Any(existing => string.Equals(existing.Code, v.Code, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (missing.Count == 0)
        {
            return 0;
        }

        var saved = await lookups.ReplaceCategoryAsync(category, [.. current.Value.Values, .. missing], current.Value.Version, cancellationToken);
        if (!saved.IsOk)
        {
            throw new InvalidOperationException(
                $"The {category} reference data could not be saved: {saved.Message} {string.Join(" ", saved.Errors.Select(e => $"{e.Path}: {e.Message}"))}");
        }

        return missing.Count;
    }

    /// <summary>Adds the settings that have no row yet. The settings' version moves on, so an earlier read can't overwrite them.</summary>
    private async Task<int> AddSettingsAsync(IReadOnlyList<SeedSetting> settings, CancellationToken cancellationToken)
    {
        var keys = settings.Select(s => s.Key).ToList();
        var existing = await db.AppSettings.AsNoTracking().Where(s => keys.Contains(s.Key)).Select(s => s.Key).ToListAsync(cancellationToken);
        var missing = settings.Where(s => !existing.Contains(s.Key, StringComparer.Ordinal)).ToList();
        if (missing.Count == 0)
        {
            return 0;
        }

        db.AppSettings.AddRange(missing.Select(s => new AppSettingEntity { Key = s.Key, Value = s.Json }));
        var version = await db.Counters.SingleOrDefaultAsync(c => c.Name == Versions.Settings, cancellationToken) ?? new CounterEntity { Name = Versions.Settings };
        Versions.Bump(db, version);
        await db.SaveChangesAsync(cancellationToken);
        return missing.Count;
    }

    /// <summary>Adds the counters that have no row yet. The knowledge-entry counter starts after the highest stored number.</summary>
    private async Task<int> AddCountersAsync(IReadOnlyList<string> names, CancellationToken cancellationToken)
    {
        var added = 0;
        foreach (var name in names)
        {
            if (await db.Counters.AnyAsync(c => c.Name == name, cancellationToken))
            {
                continue;
            }

            var start = name == KnowledgeEntryService.CounterName
                ? await db.KnowledgeEntries.MaxAsync(k => (long?)k.Number, cancellationToken) ?? 0
                : 0;
            db.Counters.Add(new CounterEntity { Name = name, Value = start });
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return added;
    }

    /// <summary>
    /// Creates a template with its fixed id through the template service (validated and audited), unless its id exists
    /// or an active template already has its name (logged as a warning).
    /// </summary>
    private async Task<TemplateOutcome> AddTemplateAsync(SeedTemplate template, CancellationToken cancellationToken)
    {
        if (await db.Templates.AnyAsync(t => t.Id == template.Id, cancellationToken))
        {
            return TemplateOutcome.Exists;
        }

        var definition = JsonSerializer.Deserialize<TemplateDefinition>(template.DefinitionJson, VitalsJson.Options)!;
        var created = await templates.CreateWithIdAsync(new NewTemplate(template.Name, template.AppliesTo, template.Description, definition), template.Id, cancellationToken);
        if (created.Status == OperationStatus.Conflict)
        {
            if (await db.Templates.AnyAsync(t => t.Id == template.Id, cancellationToken))
            {
                return TemplateOutcome.Exists;
            }

            logger.LogWarning("The template {Name} was not added: a template with that name already exists.", template.Name);
            return TemplateOutcome.NameTaken;
        }

        if (!created.IsOk)
        {
            throw new InvalidOperationException(
                $"The template {template.Name} could not be added: {created.Message} {string.Join(" ", created.Errors.Select(e => $"{e.Path}: {e.Message}"))}");
        }

        return TemplateOutcome.Added;
    }

    private async Task WriteVersionAsync(int version, CancellationToken cancellationToken)
    {
        var json = version.ToString(CultureInfo.InvariantCulture);
        var row = await db.AppSettings.SingleOrDefaultAsync(s => s.Key == VersionKey, cancellationToken);
        if (row is null)
        {
            db.AppSettings.Add(new AppSettingEntity { Key = VersionKey, Value = json });
        }
        else
        {
            row.Value = json;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private enum TemplateOutcome
    {
        Added,
        Exists,
        NameTaken,
    }

    private sealed class Tally
    {
        public int Lookups { get; set; }

        public int Settings { get; set; }

        public int Counters { get; set; }

        public int Templates { get; set; }

        public List<string> Skipped { get; private init; } = [];

        public Tally Copy() => new() { Lookups = Lookups, Settings = Settings, Counters = Counters, Templates = Templates, Skipped = [.. Skipped] };
    }
}
