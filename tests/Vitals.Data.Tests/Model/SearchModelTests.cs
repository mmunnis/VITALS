using Microsoft.EntityFrameworkCore;
using Vitals.Core.Search;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Model;

/// <summary>The search tables (sub-project 4 spec 4): the change feed and attachments' text.</summary>
public sealed class SearchModelTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Change_sequences_come_from_the_database_in_order_and_are_never_reused()
    {
        await using (var db = _database.CreateContext())
        {
            db.SearchChanges.AddRange(Change(), Change(), Change());
            await db.SaveChangesAsync();
            Assert.Equal([1L, 2L, 3L], db.SearchChanges.Local.Select(c => c.Sequence).Order());

            // Trimming deletes from the start; even the newest row deleted leaves its number used.
            await db.SearchChanges.ExecuteDeleteAsync();
            db.SearchChanges.Add(Change());
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        Assert.Equal(4, (await read.SearchChanges.SingleAsync()).Sequence);
    }

    [Fact]
    public async Task An_attachments_text_is_one_row_a_page_and_needs_its_attachment()
    {
        Guid attachmentId;
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            var attachment = new AttachmentEntity
            {
                RecordId = system.Id,
                FileName = "runbook.pdf",
                ContentType = "application/pdf",
                SizeBytes = 1,
                Sha256 = new string('0', 64),
                StoragePath = "x",
                UploadedAt = TestData.Now,
                UploadedBy = "Test",
            };
            db.Attachments.Add(attachment);
            db.AttachmentText.AddRange(Page(attachment.Id, 1, "Restart the payroll export"), Page(attachment.Id, 2, "Escalate"));
            await db.SaveChangesAsync();
            attachmentId = attachment.Id;
        }

        await using (var db = _database.CreateContext())
        {
            db.AttachmentText.Add(Page(attachmentId, 2, "Again"));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using (var db = _database.CreateContext())
        {
            db.AttachmentText.Add(Page(Guid.NewGuid(), 1, "Nobody's"));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    private static SearchChangeEntity Change() => new()
    {
        EntityKind = SearchEntityKind.Record,
        EntityId = Guid.NewGuid(),
        RecordId = Guid.NewGuid(),
        Change = SearchChangeKind.Updated,
        At = TestData.Now,
    };

    private static AttachmentTextEntity Page(Guid attachmentId, int page, string text) => new()
    {
        AttachmentId = attachmentId,
        Page = page,
        Text = text,
        Status = ExtractionStatus.Extracted,
        ExtractedAt = TestData.Now,
    };
}
