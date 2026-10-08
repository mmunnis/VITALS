using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;

namespace Vitals.Data.Reviews;

public sealed record ReviewDetails(Guid Id, Guid RecordId, DateTime ReviewedAt, string ReviewedBy, string? Note);

/// <summary>The new review and the record's review dates after it.</summary>
public sealed record AddedReview(ReviewDetails Review, DateTime LastReviewedAt, DateOnly NextReviewDue);

/// <summary>
/// "Mark as reviewed" (spec 4.5). A review sets the record's <c>LastReviewed*</c> and <c>NextReviewDue</c>, which are
/// server-owned: the stamp is left alone, so a review never makes someone's open edit fail. A collision with an
/// editor's save is reloaded and retried once. Archived records cannot be reviewed. The new review and the record's
/// new dates are audited as Review, and the record's overdue review reminder closes with it (sub-project 5b).
/// </summary>
public sealed class ReviewService(VitalsDbContext db, ReviewScheduleService reviewSchedule, TimeProvider clock, ICurrentUser user)
{
    private const string RecordMissingMessage = "This system or component does not exist.";

    public async Task<OperationResult<IReadOnlyList<ReviewDetails>>> ListAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        if (!await db.Records.AnyAsync(r => r.Id == recordId, cancellationToken))
        {
            return OperationResult<IReadOnlyList<ReviewDetails>>.NotFound(RecordMissingMessage);
        }

        var reviews = await db.Reviews.AsNoTracking().Where(r => r.RecordId == recordId).ToListAsync(cancellationToken);
        return OperationResult<IReadOnlyList<ReviewDetails>>.Ok(reviews.OrderByDescending(r => r.ReviewedAt).Select(ToDetails).ToList());
    }

    public async Task<OperationResult<AddedReview>> AddAsync(Guid recordId, string? note, CancellationToken cancellationToken = default)
    {
        var trimmed = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmed?.Length > ColumnLengths.Note)
        {
            return OperationResult<AddedReview>.Invalid("note", $"Use at most {ColumnLengths.Note} characters.");
        }

        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        for (var attempt = 1; attempt <= ServerWrites.Attempts; attempt++)
        {
            var record = await db.Records.SingleOrDefaultAsync(r => r.Id == recordId, cancellationToken);
            if (record is null)
            {
                return OperationResult<AddedReview>.NotFound(RecordMissingMessage);
            }

            if (record.IsArchived)
            {
                return OperationResult<AddedReview>.Conflict("This record is archived. Restore it before reviewing it.");
            }

            record.LastReviewedAt = now;
            record.LastReviewedBy = by;
            record.NextReviewDue = cycles.NextReviewDue(record, await reviewSchedule.SystemClassAsync(record, cancellationToken));
            var review = new ReviewEntity { RecordId = recordId, ReviewedAt = now, ReviewedBy = by, Note = trimmed };
            db.Reviews.Add(review);
            await ReminderService.CloseForReviewAsync(db, recordId, by, now, cancellationToken);
            db.Audit.Label(review, AuditAction.Review);
            db.Audit.Label(record, AuditAction.Review);
            if (await ServerWrites.TrySaveAsync(db, cancellationToken))
            {
                return OperationResult<AddedReview>.Ok(new AddedReview(ToDetails(review), now, record.NextReviewDue));
            }
        }

        return OperationResult<AddedReview>.Conflict("Someone else is saving this record right now. Try again.");
    }

    private static ReviewDetails ToDetails(ReviewEntity r) => new(r.Id, r.RecordId, r.ReviewedAt, r.ReviewedBy, r.Note);
}
