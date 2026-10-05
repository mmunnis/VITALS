using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Knowledge;

public sealed class KnowledgeEntryListTests : RecordTestBase
{
    private KnowledgeEntryService Service(VitalsDbContext db) => new(db, Registry, Clock, User);

    private async Task AddAsync(Guid recordId, long number, string title, DateTime createdAt, params string[] tags)
    {
        await using var db = Database.CreateContext();
        db.KnowledgeEntries.Add(new KnowledgeEntryEntity
        {
            Number = number,
            RecordId = recordId,
            Title = title,
            Solution = "<p>Fixed.</p>",
            Tags = [.. tags],
            CreatedAt = createdAt,
            CreatedBy = "Test",
            UpdatedAt = createdAt,
            UpdatedBy = "Test",
        });
        await db.SaveChangesAsync();
    }

    private async Task<PagedResult<KnowledgeListItem>> ListAsync(KnowledgeListQuery query)
    {
        await using var db = Database.CreateContext();
        var result = await Service(db).ListAsync(query);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    private async Task ArchiveDirectlyAsync(Guid id)
    {
        await using var db = Database.CreateContext();
        var record = await db.Records.SingleAsync(r => r.Id == id);
        record.IsArchived = true;
        record.ArchiveBatchId = Guid.NewGuid();
        await db.SaveChangesAsync();
    }

    /// <summary>Harbor HR with KB-0008 and KB-0019, its Payroll export feed with KB-0031, and Permit Portal with KB-0035.</summary>
    private async Task<(RecordDetails Harbor, RecordDetails Feed, RecordDetails Permits)> SampleAsync()
    {
        var harbor = await CreateSystemAsync();
        var feed = await CreateComponentAsync(harbor.Id);
        var permits = await CreateSystemAsync(SystemInput("Permit Portal"));
        await AddAsync(harbor.Id, 8, "Open enrollment cutover checklist", new DateTime(2025, 11, 3, 15, 0, 0, DateTimeKind.Utc), "checklist");
        await AddAsync(feed.Id, 31, "Payroll export fails with SFTP timeout", new DateTime(2026, 9, 12, 15, 0, 0, DateTimeKind.Utc), "sftp", "firewall");
        await AddAsync(harbor.Id, 19, "Benefits page loads blank in Edge", new DateTime(2026, 4, 8, 15, 0, 0, DateTimeKind.Utc));
        await AddAsync(permits.Id, 35, "Permit fee receipts are not emailed (KB 31 follow-up)", new DateTime(2026, 9, 18, 15, 0, 0, DateTimeKind.Utc), "email");
        return (harbor, feed, permits);
    }

    [Fact]
    public async Task Every_entry_is_listed_newest_first_with_the_record_it_is_filed_on()
    {
        var (harbor, feed, _) = await SampleAsync();

        var page = await ListAsync(new KnowledgeListQuery());

        Assert.Equal(4, page.Total);
        Assert.Equal(["KB-0035", "KB-0031", "KB-0019", "KB-0008"], page.Items.Select(k => k.DisplayNumber));
        var entry = page.Items[1];
        Assert.Equal((31L, "Payroll export fails with SFTP timeout"), (entry.Number, entry.Title));
        Assert.Equal((feed.Id, "Payroll export feed", RecordKind.Component, "Harbor HR"), (entry.RecordId, entry.RecordName, entry.RecordKind, entry.SystemName));
        Assert.Equal(["sftp", "firewall"], entry.Tags);
        Assert.Equal(new DateTime(2026, 9, 12, 15, 0, 0, DateTimeKind.Utc), entry.CreatedAt);
        Assert.Equal((harbor.Id, RecordKind.System, (string?)null), (page.Items[2].RecordId, page.Items[2].RecordKind, page.Items[2].SystemName));
    }

    [Fact]
    public async Task Entries_created_at_the_same_moment_are_ordered_by_number_newest_first()
    {
        var harbor = await CreateSystemAsync();
        await AddAsync(harbor.Id, 3, "Third", TestData.Now);
        await AddAsync(harbor.Id, 4, "Fourth", TestData.Now);

        Assert.Equal([4L, 3L], (await ListAsync(new KnowledgeListQuery())).Items.Select(k => k.Number));
    }

    [Theory]
    [InlineData("KB-0031")]
    [InlineData("kb-31")]
    [InlineData("KB 31")]
    [InlineData("0031")]
    [InlineData(" 31 ")]
    public async Task A_number_in_any_accepted_form_finds_that_entry_and_titles_that_contain_the_text(string q)
    {
        await SampleAsync();

        var page = await ListAsync(new KnowledgeListQuery(Q: q));

        // "31" and "KB 31" also appear in KB-0035's title; the other forms match only the number.
        var expected = q.Trim() is "31" or "KB 31" ? new[] { 35L, 31L } : [31L];
        Assert.Equal(expected, page.Items.Select(k => k.Number));
    }

    [Theory]
    [InlineData("\uFF13\uFF11")] // fullwidth 31
    [InlineData("\u0663\u0661")] // Arabic-Indic 31
    [InlineData("KB-\uFF13\uFF11")]
    [InlineData("\u0967")] // Devanagari 1
    public async Task Digits_that_are_not_ASCII_are_not_a_number_and_only_match_titles(string q)
    {
        await SampleAsync();

        var page = await ListAsync(new KnowledgeListQuery(Q: q));

        Assert.Empty(page.Items);
    }

    [Fact]
    public async Task A_number_matches_exactly_and_never_a_longer_number()
    {
        var harbor = await CreateSystemAsync();
        await AddAsync(harbor.Id, 3, "Three", TestData.Now);
        await AddAsync(harbor.Id, 31, "Thirty-one", TestData.Now);
        await AddAsync(harbor.Id, 310, "Three hundred and ten", TestData.Now);

        Assert.Equal([31L], (await ListAsync(new KnowledgeListQuery(Q: "kb-31"))).Items.Select(k => k.Number));
    }

    [Fact]
    public async Task Part_of_a_title_matches_ignoring_case()
    {
        await SampleAsync();

        Assert.Equal([31L], (await ListAsync(new KnowledgeListQuery(Q: "PAYROLL"))).Items.Select(k => k.Number));
        Assert.Equal([19L], (await ListAsync(new KnowledgeListQuery(Q: "blank in edge"))).Items.Select(k => k.Number));
        Assert.Empty((await ListAsync(new KnowledgeListQuery(Q: "vpn"))).Items);
    }

    [Fact]
    public async Task Entries_on_archived_records_are_left_out()
    {
        var (_, feed, permits) = await SampleAsync();
        await ArchiveDirectlyAsync(feed.Id);
        await ArchiveDirectlyAsync(permits.Id);

        Assert.Equal([19L, 8L], (await ListAsync(new KnowledgeListQuery())).Items.Select(k => k.Number));
    }

    [Fact]
    public async Task The_list_comes_one_page_at_a_time()
    {
        await SampleAsync();

        var second = await ListAsync(new KnowledgeListQuery(Page: 2, PageSize: 3));

        Assert.Equal((4, 2, 3), (second.Total, second.Page, second.PageSize));
        Assert.Equal([8L], second.Items.Select(k => k.Number));
    }

    [Fact]
    public async Task Paging_outside_the_limits_and_an_overlong_filter_are_invalid()
    {
        await using var db = Database.CreateContext();

        var result = await Service(db).ListAsync(new KnowledgeListQuery(Page: 0, PageSize: 201, Q: new string('a', 101)));

        Assert.Equal(
            [
                new FieldError("page", "Use a page number of 1 or more."),
                new FieldError("pageSize", "Use a page size from 1 to 200."),
                new FieldError("q", "Use at most 100 characters."),
            ],
            result.Errors);
    }
}
