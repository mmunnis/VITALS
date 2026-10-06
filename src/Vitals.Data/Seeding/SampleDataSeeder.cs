using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Secrets;

namespace Vitals.Data.Seeding;

/// <summary>
/// Adds the sample systems of spec 7 (<see cref="SampleData"/>) to an empty database: only when the Records table is
/// empty, in one transaction, acting as the application (<see cref="SystemUser"/> outside a request). Records, links,
/// secret values and the attachment go through their services, so they are validated, projected and audited like any
/// other change. The knowledge entries and the backdated reviews have fixed numbers, dates and authors, so they are
/// inserted directly (still audited), and the knowledge-entry counter is then moved up to the highest seeded number.
/// Needs the reference data (the seeded templates and lookups) and the secret key.
/// </summary>
public sealed class SampleDataSeeder(
    VitalsDbContext db,
    RecordService records,
    LinkService links,
    SecretValueService secrets,
    AttachmentService attachments,
    ReviewScheduleService reviewSchedule,
    TimeProvider clock,
    ILogger<SampleDataSeeder> logger)
{
    /// <summary>The configuration switch (spec 7): true only in appsettings.Development.json.</summary>
    public const string EnabledKey = "Seed:SampleData";

    private const int MaxAttempts = 2;

    /// <summary>For tests: runs after the Records table was found empty and before the transaction begins, where another instance can get in.</summary>
    internal Func<Task>? BeforeAdding { get; set; }

    /// <summary>
    /// Adds the sample data when the Records table is empty. True when it was added. A failure that another instance did
    /// not cause is tried once more, in a new transaction, before it is reported.
    /// </summary>
    public async Task<bool> SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Records.AnyAsync(cancellationToken))
        {
            logger.LogDebug("The sample data was not added: the database already has records.");
            return false;
        }

        var dates = new SampleDates(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (BeforeAdding is { } beforeAdding)
                {
                    await beforeAdding();
                }

                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                var added = await AddAsync(dates, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                logger.LogInformation("Added the sample data: {Records} systems and components, led by {System}.", added, SampleData.HarborHr);
                return true;
            }
            catch (Exception ex) when (ex is DbUpdateException or DbException or InvalidOperationException)
            {
                // Another instance starting at the same moment may have added it first: that is success. Its Harbor HR makes
                // ours a name conflict (InvalidOperationException from Expect), or a unique index (knowledge-entry numbers,
                // secret values) refuses a duplicate row.
                db.ChangeTracker.Clear();
                if (await AddedMeanwhileAsync(ex, cancellationToken))
                {
                    logger.LogInformation("Another instance added the sample data while this one was starting.");
                    return false;
                }

                // Otherwise try once more (a deadlock victim can check before the winner commits), then report.
                if (attempt == MaxAttempts)
                {
                    throw;
                }

                logger.LogWarning(ex, "The sample data could not be added; trying once more.");
            }
        }
    }

    /// <summary>
    /// True when records exist now, so another instance added the sample data. If the check itself fails, both errors are
    /// thrown together: the original must not be hidden behind the check's.
    /// </summary>
    private async Task<bool> AddedMeanwhileAsync(Exception original, CancellationToken cancellationToken)
    {
        try
        {
            return await db.Records.AnyAsync(cancellationToken);
        }
        catch (Exception check)
        {
            throw new AggregateException("The sample data could not be added, and checking whether another instance added it failed too.", original, check);
        }
    }

    /// <summary>Adds everything and returns the number of systems and components added.</summary>
    private async Task<int> AddAsync(SampleDates dates, CancellationToken cancellationToken)
    {
        var ids = new Dictionary<string, Guid>(StringComparer.Ordinal);

        var harbor = await SystemAsync(SampleData.HarborHrInput(dates), ids, cancellationToken);
        var feed = await ComponentAsync(harbor, SampleData.PayrollExportFeedInput(dates), ids, cancellationToken);
        await ComponentAsync(harbor, SampleData.NightlyRosterSyncInput(), ids, cancellationToken);
        await ComponentAsync(harbor, SampleData.SamlSignInConnectorInput(), ids, cancellationToken);
        await SystemAsync(SampleData.PermitPortalInput(), ids, cancellationToken);
        var keystone = await SystemAsync(SampleData.KeystoneAccessInput(), ids, cancellationToken);
        await ComponentAsync(keystone, SampleData.ManagementConsoleInput(dates), ids, cancellationToken);
        var cluster = await SystemAsync(SampleData.SqlClus01Input(dates), ids, cancellationToken);
        await ComponentAsync(cluster, SampleData.PayrollDatabaseInput(dates), ids, cancellationToken);
        foreach (var (name, shortDescription) in SampleData.Stubs)
        {
            await SystemAsync(SampleData.StubInput(name, shortDescription), ids, cancellationToken);
        }

        await AddKnowledgeEntriesAsync(dates, ids, cancellationToken);
        await AddReviewsAsync(dates, ids, cancellationToken);
        foreach (var (from, to, linkType, note) in SampleData.Links)
        {
            Expect(await links.CreateAsync(ids[from], new LinkInput(ids[to], linkType, note), cancellationToken), $"link from {from} to {to}");
        }

        // Retired in 2022: archived after its link to Harbor HR is in place (links to an archived record stay allowed).
        Expect(await records.ArchiveAsync(ids[SampleData.PeopleTrack], RecordKind.System, cancellationToken), SampleData.PeopleTrack);

        Expect(await secrets.SetAsync(feed, "secrets", SampleData.SftpSecretId, SampleData.SftpSecretValue, cancellationToken), "value of svc_harbor_sftp");

        // Last: a file written to disk is not rolled back with the transaction.
        await using var diagram = SampleData.OpenArchitectureDiagram();
        Expect(await attachments.UploadAsync(harbor, SampleData.ArchitectureFileName, diagram, cancellationToken), SampleData.ArchitectureFileName);
        return ids.Count;
    }

    private async Task<Guid> SystemAsync(RecordInput input, Dictionary<string, Guid> ids, CancellationToken cancellationToken)
    {
        var created = Expect(await records.CreateSystemAsync(input, cancellationToken), input.Name!);
        ids[created.Name] = created.Id;
        return created.Id;
    }

    private async Task<Guid> ComponentAsync(Guid systemId, RecordInput input, Dictionary<string, Guid> ids, CancellationToken cancellationToken)
    {
        var created = Expect(await records.CreateComponentAsync(systemId, input, cancellationToken), input.Name!);
        ids[created.Name] = created.Id;
        return created.Id;
    }

    /// <summary>Inserted with their own numbers, authors and dates; then the counter continues after the highest one.</summary>
    private async Task AddKnowledgeEntriesAsync(SampleDates dates, Dictionary<string, Guid> ids, CancellationToken cancellationToken)
    {
        var entries = SampleData.KnowledgeEntries(dates);
        foreach (var (recordName, entry) in entries)
        {
            db.KnowledgeEntries.Add(new KnowledgeEntryEntity
            {
                Number = entry.Number,
                RecordId = ids[recordName],
                Title = entry.Title,
                Symptoms = entry.Symptoms,
                Cause = entry.Cause,
                Solution = entry.Solution,
                Tags = [.. entry.Tags],
                CreatedAt = entry.CreatedAt,
                CreatedBy = entry.Author,
                UpdatedAt = entry.CreatedAt,
                UpdatedBy = entry.Author,
            });
        }

        var highest = entries.Max(e => e.Entry.Number);
        var counter = await db.Counters.SingleOrDefaultAsync(c => c.Name == KnowledgeEntryService.CounterName, cancellationToken);
        if (counter is null)
        {
            db.Counters.Add(new CounterEntity { Name = KnowledgeEntryService.CounterName, Value = highest });
        }
        else if (counter.Value < highest)
        {
            counter.Value = highest;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Backdated reviews, inserted directly (2b note): the record's LastReviewed* take the review's values and its
    /// NextReviewDue is computed from them, as a review through the API would do.
    /// </summary>
    private async Task AddReviewsAsync(SampleDates dates, Dictionary<string, Guid> ids, CancellationToken cancellationToken)
    {
        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        foreach (var (recordName, reviewedBy, reviewedAt, note) in SampleData.Reviews(dates))
        {
            var record = await db.Records.SingleAsync(r => r.Id == ids[recordName], cancellationToken);
            var review = new ReviewEntity { RecordId = record.Id, ReviewedAt = reviewedAt, ReviewedBy = reviewedBy, Note = note };
            record.LastReviewedAt = reviewedAt;
            record.LastReviewedBy = reviewedBy;
            record.NextReviewDue = cycles.NextReviewDue(record, await reviewSchedule.SystemClassAsync(record, cancellationToken));
            db.Reviews.Add(review);
            db.Audit.Label(review, AuditAction.Review);
            db.Audit.Label(record, AuditAction.Review);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static T Expect<T>(OperationResult<T> result, string what)
        where T : notnull =>
        result.IsOk
            ? result.Value
            : throw new InvalidOperationException(
                $"The sample {what} could not be added: {result.Message} {string.Join(" ", result.Errors.Select(e => $"{e.Path}: {e.Message}"))}".TrimEnd());
}
