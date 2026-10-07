using Vitals.Core.Search;
using Vitals.Data.Entities;

namespace Vitals.Data.Search;

/// <summary>An attachment's text as rows of the AttachmentText table: a row a page, or one row (page 0) with the reason when there are none.</summary>
public static class AttachmentTextRows
{
    public static IEnumerable<AttachmentTextEntity> For(Guid attachmentId, ExtractedText text, DateTime at)
    {
        ArgumentNullException.ThrowIfNull(text);
        var reason = text.Reason is null ? null : Text.Truncate(text.Reason, ColumnLengths.ShortDescription);
        var pages = text.Pages.DistinctBy(p => p.Number).Where(p => p.Number > 0).ToList();
        if (pages.Count == 0)
        {
            yield return new AttachmentTextEntity { AttachmentId = attachmentId, Page = 0, Status = text.Status, Reason = reason, ExtractedAt = at };
            yield break;
        }

        foreach (var page in pages)
        {
            yield return new AttachmentTextEntity
            {
                AttachmentId = attachmentId,
                Page = page.Number,
                Name = page.Name is null ? null : Text.Truncate(page.Name, ColumnLengths.Label),
                Text = page.Text,
                Status = text.Status,
                Reason = reason,
                ExtractedAt = at,
            };
        }
    }
}
