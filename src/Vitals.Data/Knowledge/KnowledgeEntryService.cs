using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Data.Knowledge;

/// <summary>What an editor writes. <see cref="Symptoms"/>, <see cref="Cause"/> and <see cref="Solution"/> are rich text.</summary>
public sealed record KnowledgeEntryInput
{
    public string? Title { get; init; }

    public string? Symptoms { get; init; }

    public string? Cause { get; init; }

    public string? Solution { get; init; }

    public IReadOnlyList<string?>? Tags { get; init; }

    /// <summary>Read on update only: the stamp of the version the editor started from.</summary>
    public Guid ConcurrencyStamp { get; init; }
}

/// <summary>A knowledge entry with the record it is filed on (so a system's list can tag its components' entries).</summary>
public sealed record KnowledgeEntryDetails(
    Guid Id,
    long Number,
    string DisplayNumber,
    Guid RecordId,
    string RecordName,
    RecordKind RecordKind,
    string Title,
    string? Symptoms,
    string? Cause,
    string Solution,
    IReadOnlyList<string> Tags,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime UpdatedAt,
    string UpdatedBy,
    Guid ConcurrencyStamp);

/// <summary>
/// Knowledge entries (spec 4.5). They are saved on their own, so adding or editing one never touches the record or its
/// stamp. Numbers come from the <c>KnowledgeEntry</c> counter: a single-statement increment and a read inside one
/// transaction, so two saves can never take the same number. Archived records are read-only, entries included.
/// </summary>
public sealed class KnowledgeEntryService(VitalsDbContext db, FieldTypeRegistry registry, TimeProvider clock, ICurrentUser user)
{
    public const string CounterName = "KnowledgeEntry";
    public const int MaxTagLength = 100;

    private const string RichTextType = "richText";
    private const string RecordMissingMessage = "This system or component does not exist.";
    private const string EntryMissingMessage = "This knowledge entry does not exist.";
    private const string ArchivedMessage = "This record is archived. Restore it before changing its knowledge entries.";
    private const string StaleMessage = "Someone else changed this knowledge entry. Reload it and make your changes again.";

    /// <summary>How numbers are shown: KB-0031.</summary>
    public static string FormatNumber(long number) => $"KB-{number:D4}";

    public async Task<OperationResult<KnowledgeEntryDetails>> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entry = await db.KnowledgeEntries.AsNoTracking().SingleOrDefaultAsync(k => k.Id == id, cancellationToken);
        return entry is null
            ? OperationResult<KnowledgeEntryDetails>.NotFound(EntryMissingMessage)
            : OperationResult<KnowledgeEntryDetails>.Ok(ToDetails(entry, (await RecordAsync(entry.RecordId, cancellationToken))!));
    }

    /// <summary>
    /// The entries filed on a record, newest first. <paramref name="includeComponents"/> adds the entries of the
    /// components the record's page shows (<see cref="ComponentsBelow"/>: a system's components, a component's
    /// sub-components); each entry names the record it is filed on.
    /// </summary>
    public async Task<OperationResult<IReadOnlyList<KnowledgeEntryDetails>>> ListForRecordAsync(
        Guid recordId,
        bool includeComponents = false,
        CancellationToken cancellationToken = default)
    {
        var record = await RecordAsync(recordId, cancellationToken);
        if (record is null)
        {
            return OperationResult<IReadOnlyList<KnowledgeEntryDetails>>.NotFound(RecordMissingMessage);
        }

        var records = new Dictionary<Guid, RecordInfo> { [record.Id] = record };
        if (includeComponents)
        {
            var components = await ComponentsBelow
                .Of(db, record.Id, record.Kind == RecordKind.System, record.IsArchived, record.ArchiveBatchId)
                .AsNoTracking()
                .Select(c => new RecordInfo(c.Id, c.Name, RecordKind.Component, c.IsArchived, c.ArchiveBatchId))
                .ToListAsync(cancellationToken);
            foreach (var component in components)
            {
                records[component.Id] = component;
            }
        }

        var ids = records.Keys.ToList();
        var entries = await db.KnowledgeEntries.AsNoTracking().Where(k => ids.Contains(k.RecordId)).ToListAsync(cancellationToken);
        return OperationResult<IReadOnlyList<KnowledgeEntryDetails>>.Ok(entries
            .OrderByDescending(k => k.Number)
            .Select(k => ToDetails(k, records[k.RecordId]))
            .ToList());
    }

    public async Task<OperationResult<KnowledgeEntryDetails>> CreateAsync(Guid recordId, KnowledgeEntryInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var record = await RecordAsync(recordId, cancellationToken);
        if (record is null)
        {
            return OperationResult<KnowledgeEntryDetails>.NotFound(RecordMissingMessage);
        }

        if (record.IsArchived)
        {
            return OperationResult<KnowledgeEntryDetails>.Conflict(ArchivedMessage);
        }

        var errors = new List<FieldError>();
        var content = Read(input, errors);
        if (errors.Count > 0)
        {
            return OperationResult<KnowledgeEntryDetails>.Invalid(errors);
        }

        await EnsureCounterAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        var entry = new KnowledgeEntryEntity
        {
            RecordId = recordId,
            Title = content.Title,
            Symptoms = content.Symptoms,
            Cause = content.Cause,
            Solution = content.Solution,
            Tags = content.Tags,
            CreatedAt = now,
            CreatedBy = by,
            UpdatedAt = now,
            UpdatedBy = by,
        };

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        entry.Number = await NextNumberAsync(cancellationToken);
        db.KnowledgeEntries.Add(entry);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // EF rolled back to its savepoint, so the transaction (and the counter increment) is still open. If another
            // entry already holds the number, the counter is behind the stored numbers (for example after hand-edited
            // data): move it up to the highest stored number and take the next one, once. Any other error is real.
            if (!await db.KnowledgeEntries.AnyAsync(k => k.Number == entry.Number, cancellationToken))
            {
                throw;
            }

            var highest = await db.KnowledgeEntries.MaxAsync(k => k.Number, cancellationToken);
            await db.Counters
                .Where(c => c.Name == CounterName && c.Value < highest)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, highest), cancellationToken);
            entry.Number = await NextNumberAsync(cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return OperationResult<KnowledgeEntryDetails>.Ok(ToDetails(entry, record));
    }

    /// <summary>Saves the whole entry. A stale stamp, or a rival save that lands first, is a Conflict carrying the current stamp.</summary>
    public async Task<OperationResult<KnowledgeEntryDetails>> UpdateAsync(Guid id, KnowledgeEntryInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var entry = await db.KnowledgeEntries.SingleOrDefaultAsync(k => k.Id == id, cancellationToken);
        if (entry is null)
        {
            return OperationResult<KnowledgeEntryDetails>.NotFound(EntryMissingMessage);
        }

        if (entry.ConcurrencyStamp != input.ConcurrencyStamp)
        {
            return OperationResult<KnowledgeEntryDetails>.Conflict(StaleMessage, entry.ConcurrencyStamp);
        }

        var record = (await RecordAsync(entry.RecordId, cancellationToken))!;
        if (record.IsArchived)
        {
            return OperationResult<KnowledgeEntryDetails>.Conflict(ArchivedMessage);
        }

        var errors = new List<FieldError>();
        var content = Read(input, errors);
        if (errors.Count > 0)
        {
            return OperationResult<KnowledgeEntryDetails>.Invalid(errors);
        }

        entry.Title = content.Title;
        entry.Symptoms = content.Symptoms;
        entry.Cause = content.Cause;
        entry.Solution = content.Solution;
        entry.Tags = content.Tags;
        entry.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        entry.UpdatedBy = UserStamp.Name(user);
        entry.ConcurrencyStamp = Guid.NewGuid();
        if (await TrySaveAsync(id, cancellationToken) is { } refused)
        {
            return refused;
        }

        return OperationResult<KnowledgeEntryDetails>.Ok(ToDetails(entry, record));
    }

    /// <summary>Deletes an entry. Its number is never reused.</summary>
    public async Task<OperationResult<Guid>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entry = await db.KnowledgeEntries.SingleOrDefaultAsync(k => k.Id == id, cancellationToken);
        if (entry is null)
        {
            return OperationResult<Guid>.NotFound(EntryMissingMessage);
        }

        if ((await RecordAsync(entry.RecordId, cancellationToken))!.IsArchived)
        {
            return OperationResult<Guid>.Conflict(ArchivedMessage);
        }

        db.KnowledgeEntries.Remove(entry);
        if (await TrySaveAsync(id, cancellationToken) is { } refused)
        {
            return refused.Status == OperationStatus.NotFound
                ? OperationResult<Guid>.Ok(id)
                : OperationResult<Guid>.Conflict(StaleMessage, refused.CurrentStamp!.Value);
        }

        return OperationResult<Guid>.Ok(id);
    }

    /// <summary>
    /// Saves a change to an entry (its stamp is in the WHERE clause). Returns null when saved; otherwise NotFound when
    /// the entry is gone, or Conflict with the current stamp.
    /// </summary>
    private async Task<OperationResult<KnowledgeEntryDetails>?> TrySaveAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            var current = await db.KnowledgeEntries.AsNoTracking().Where(k => k.Id == id).Select(k => (Guid?)k.ConcurrencyStamp).SingleOrDefaultAsync(cancellationToken);
            return current is { } stamp
                ? OperationResult<KnowledgeEntryDetails>.Conflict(StaleMessage, stamp)
                : OperationResult<KnowledgeEntryDetails>.NotFound(EntryMissingMessage);
        }
    }

    /// <summary>
    /// Creates the counter row when it is missing (Phase 5 seeds it), starting after the highest stored number.
    /// Two first saves may both try; the one that loses finds the winner's row and carries on.
    /// </summary>
    private async Task EnsureCounterAsync(CancellationToken cancellationToken)
    {
        if (await db.Counters.AnyAsync(c => c.Name == CounterName, cancellationToken))
        {
            return;
        }

        var highest = await db.KnowledgeEntries.MaxAsync(k => (long?)k.Number, cancellationToken) ?? 0;
        var counter = new CounterEntity { Name = CounterName, Value = highest };
        db.Counters.Add(counter);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.Entry(counter).State = EntityState.Detached;
            if (!await db.Counters.AnyAsync(c => c.Name == CounterName, cancellationToken))
            {
                throw;
            }

            return;
        }

        // From here on the row changes through ExecuteUpdate; a tracked copy would be stale.
        db.Entry(counter).State = EntityState.Detached;
    }

    /// <summary>
    /// One UPDATE statement takes the next number and holds the row lock until the transaction ends, so a second save
    /// waits instead of reading the same value. Must run inside the caller's transaction.
    /// </summary>
    private async Task<long> NextNumberAsync(CancellationToken cancellationToken)
    {
        await db.Counters
            .Where(c => c.Name == CounterName)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, c => c.Value + 1), cancellationToken);
        return await db.Counters.AsNoTracking().Where(c => c.Name == CounterName).Select(c => c.Value).SingleAsync(cancellationToken);
    }

    private sealed record EntryContent(string Title, string? Symptoms, string? Cause, string Solution, List<string> Tags);

    private EntryContent Read(KnowledgeEntryInput input, List<FieldError> errors)
    {
        var title = input.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            errors.Add(new FieldError("title", "Enter a title."));
        }
        else if (title.Length > ColumnLengths.Title)
        {
            errors.Add(new FieldError("title", $"Use at most {ColumnLengths.Title} characters."));
        }

        var symptoms = RichText(input.Symptoms, "symptoms", "Symptoms", errors);
        var cause = RichText(input.Cause, "cause", "Cause", errors);
        var solution = RichText(input.Solution, "solution", "Solution", errors);
        if (solution is null && !errors.Any(e => e.Path == "solution"))
        {
            errors.Add(new FieldError("solution", "Enter the solution."));
        }

        var tags = new List<string>();
        for (var i = 0; i < (input.Tags?.Count ?? 0); i++)
        {
            var tag = input.Tags![i]?.Trim();
            if (string.IsNullOrEmpty(tag) || tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (tag.Length > MaxTagLength)
            {
                errors.Add(new FieldError(FieldPath.Root("tags").Index(i), $"Use at most {MaxTagLength} characters."));
                continue;
            }

            tags.Add(tag);
        }

        return new EntryContent(title, symptoms, cause, solution ?? string.Empty, tags);
    }

    /// <summary>Sanitizes and checks rich text exactly as a richText field does. Null when empty or rejected.</summary>
    private string? RichText(string? html, string path, string label, List<FieldError> errors)
    {
        if (html is null)
        {
            return null;
        }

        var type = registry.Get(RichTextType);
        var definition = new FieldDefinition { Key = path, Section = path, Label = label, Type = RichTextType };
        var normalized = type.Normalize(JsonValue.Create(html), definition);
        var problems = type.Validate(normalized, definition, FieldPath.Root(path), NoLookups.Instance).ToList();
        errors.AddRange(problems);
        return problems.Count == 0 && normalized is JsonValue value ? value.GetValue<string>() : null;
    }

    private sealed record RecordInfo(Guid Id, string Name, RecordKind Kind, bool IsArchived, Guid? ArchiveBatchId);

    private Task<RecordInfo?> RecordAsync(Guid id, CancellationToken cancellationToken) =>
        db.Records
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new RecordInfo(r.Id, r.Name, r is SystemRecord ? RecordKind.System : RecordKind.Component, r.IsArchived, r.ArchiveBatchId))
            .SingleOrDefaultAsync(cancellationToken);

    private static KnowledgeEntryDetails ToDetails(KnowledgeEntryEntity k, RecordInfo record) => new(
        k.Id,
        k.Number,
        FormatNumber(k.Number),
        k.RecordId,
        record.Name,
        record.Kind,
        k.Title,
        k.Symptoms,
        k.Cause,
        k.Solution,
        k.Tags,
        k.CreatedAt,
        k.CreatedBy,
        k.UpdatedAt,
        k.UpdatedBy,
        k.ConcurrencyStamp);

    /// <summary>Rich text never consults lookups, attachments or other records.</summary>
    private sealed class NoLookups : IFieldValidationContext
    {
        public static readonly NoLookups Instance = new();

        public bool IsKnownEnvironment(string code) => false;

        public bool IsRecordAttachment(Guid attachmentId) => false;

        public bool RecordExists(Guid recordId) => false;

        public bool IsKnownLinkType(string code) => false;
    }
}
