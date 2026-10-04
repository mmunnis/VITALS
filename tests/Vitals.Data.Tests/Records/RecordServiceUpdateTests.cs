using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceUpdateTests : RecordTestBase
{
    private async Task<OperationResult<RecordDetails>> UpdateAsync(Guid id, RecordInput input, RecordKind? kind = null)
    {
        await using var db = Database.CreateContext();
        return await Records(db).UpdateAsync(id, input, kind);
    }

    private async Task<RecordEntity> StoredAsync(Guid id)
    {
        await using var db = Database.CreateContext();
        return await db.Records.AsNoTracking().SingleAsync(r => r.Id == id);
    }

    [Fact]
    public async Task An_update_saves_the_whole_record_and_issues_a_new_stamp()
    {
        var created = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromDays(1));

        var result = await UpdateAsync(created.Id, Edit(created) with
        {
            Name = "Harbor HR Cloud",
            ShortDescription = "Hosted HR.",
            Document = Doc("""{"vendorName":"Northwind HR"}"""),
        });

        Assert.True(result.IsOk, Describe(result));
        var details = result.Value;
        Assert.Equal(("Harbor HR Cloud", "Hosted HR."), (details.Name, details.ShortDescription));
        Assert.Equal((TestData.Now, TestData.Now.AddDays(1), "Michael Munnis"), (details.CreatedAt, details.UpdatedAt, details.UpdatedBy));
        Assert.NotEqual(created.ConcurrencyStamp, details.ConcurrencyStamp);
        Assert.Empty(details.MissingRequired);
        Assert.Equal(details.ConcurrencyStamp, (await StoredAsync(created.Id)).ConcurrencyStamp);
    }

    [Fact]
    public async Task A_save_that_leaves_placement_out_keeps_the_component_where_it_is()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file") with { Placement = new ComponentPlacement(feed.Id, 3) });

        var result = await UpdateAsync(file.Id, Edit(file) with { ShortDescription = "The nightly roster." });

        Assert.Equal(("The nightly roster.", feed.Id, 3), (result.Value!.ShortDescription, result.Value.ParentComponentId, result.Value.SortOrder));
    }

    [Fact]
    public async Task A_stale_stamp_is_a_conflict_that_carries_the_current_stamp()
    {
        var created = await CreateSystemAsync();
        var first = (await UpdateAsync(created.Id, Edit(created) with { Name = "Harbor HR Cloud" })).Value!;

        var stale = await UpdateAsync(created.Id, Edit(created) with { Name = "Harbor" });

        Assert.Equal(OperationStatus.Conflict, stale.Status);
        Assert.Equal("Someone else changed this record. Reload it and make your changes again.", stale.Message);
        Assert.Equal(first.ConcurrencyStamp, stale.CurrentStamp);
        Assert.Equal("Harbor HR Cloud", (await StoredAsync(created.Id)).Name);
    }

    [Fact]
    public async Task A_rival_save_that_lands_first_is_a_conflict_that_carries_its_stamp()
    {
        var created = await CreateSystemAsync();
        Guid rivalStamp = default;
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            rivalStamp = (await Records(other).UpdateAsync(created.Id, Edit(created) with { Name = "Harbor (rival)" })).Value!.ConcurrencyStamp;
        });

        await using (var db = Database.CreateContext(rival))
        {
            var result = await Records(db).UpdateAsync(created.Id, Edit(created) with { Name = "Harbor (mine)" });

            Assert.Equal(OperationStatus.Conflict, result.Status);
            Assert.Equal(rivalStamp, result.CurrentStamp);
        }

        var stored = await StoredAsync(created.Id);
        Assert.Equal(("Harbor (rival)", rivalStamp), (stored.Name, stored.ConcurrencyStamp));
    }

    [Fact]
    public async Task Invalid_input_leaves_the_stored_record_untouched()
    {
        var created = await CreateSystemAsync();

        var result = await UpdateAsync(created.Id, Edit(created) with { Name = "Harbor HR Cloud", Document = Doc("""{"renewalDate":"soon"}""") });

        Assert.Equal(new FieldError("values.renewalDate", "Enter a date as YYYY-MM-DD."), Assert.Single(result.Errors));
        var stored = await StoredAsync(created.Id);
        Assert.Equal(("Harbor HR", created.ConcurrencyStamp), (stored.Name, stored.ConcurrencyStamp));
    }

    [Fact]
    public async Task The_projections_are_rebuilt_on_every_save()
    {
        var created = await CreateSystemAsync(SystemInput(valuesJson: """
            {
              "certificates": [ { "subject": "harbor.riverton.gov", "expiresOn": "2026-12-01" } ],
              "environments": [ { "host": "hrapp-p01.corp.riverton.gov", "environment": "Production" } ]
            }
            """));

        var result = await UpdateAsync(created.Id, Edit(created) with
        {
            Document = Doc("""{ "environments": [ { "host": "hrapp-t01.corp.riverton.gov", "environment": "integration" } ] }"""),
        });

        Assert.True(result.IsOk, Describe(result));
        await using var db = Database.CreateContext();
        Assert.Empty(await db.ExpiryWatches.ToListAsync());
        Assert.Equal(
            [(IndexTermKind.Environment, "integration"), (IndexTermKind.Host, "hrapp-t01.corp.riverton.gov")],
            (await db.FieldIndex.ToListAsync()).Select(t => (t.TermKind, t.Value)).OrderBy(t => t.TermKind.ToString(), StringComparer.Ordinal));
    }

    [Fact]
    public async Task Changing_a_systems_class_recomputes_its_components_without_touching_their_stamps()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id);

        var result = await UpdateAsync(system.Id, Edit(system) with { ClassCode = "c" });

        Assert.Equal(("C", Today.AddDays(365)), (result.Value!.ClassCode, result.Value.NextReviewDue));
        var stored = await StoredAsync(component.Id);
        Assert.Equal((Today.AddDays(365), component.ConcurrencyStamp), (stored.NextReviewDue, stored.ConcurrencyStamp));
    }

    [Fact]
    public async Task A_deactivated_code_the_record_already_holds_stays_valid_but_cannot_be_newly_chosen()
    {
        var created = await CreateSystemAsync(SystemInput() with { TypeCode = "Developed" });
        await using (var db = Database.CreateContext())
        {
            foreach (var code in new[] { "Developed", "D" })
            {
                (await db.LookupValues.SingleAsync(l => l.Code == code)).IsActive = false;
            }

            await db.SaveChangesAsync();
        }

        var kept = await UpdateAsync(created.Id, Edit(created) with { TypeCode = "developed" });
        var changed = await UpdateAsync(created.Id, Edit(kept.Value!) with { ClassCode = "D" });

        Assert.Equal("Developed", kept.Value!.TypeCode);
        Assert.Equal(new FieldError("classCode", "D is no longer offered. Choose another system class."), Assert.Single(changed.Errors));
    }

    [Fact]
    public async Task An_archived_record_cannot_be_changed()
    {
        var created = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            (await db.Records.SingleAsync(r => r.Id == created.Id)).IsArchived = true;
            await db.SaveChangesAsync();
        }

        var result = await UpdateAsync(created.Id, Edit(created));

        Assert.Equal((OperationStatus.Conflict, "This record is archived. Restore it before changing it."), (result.Status, result.Message));
    }

    [Fact]
    public async Task A_missing_record_or_one_of_the_other_kind_is_not_found()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id);

        var missing = await UpdateAsync(Guid.NewGuid(), Edit(system));
        var wrongKind = await UpdateAsync(component.Id, Edit(component), RecordKind.System);

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (missing.Status, missing.Message));
        Assert.Equal((OperationStatus.NotFound, "This system does not exist."), (wrongKind.Status, wrongKind.Message));
    }

    [Fact]
    public async Task Renaming_to_another_systems_name_is_a_conflict_but_recasing_your_own_is_fine()
    {
        var harbor = await CreateSystemAsync();
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));

        var clash = await UpdateAsync(permit.Id, Edit(permit) with { Name = "harbor hr" });
        var recased = await UpdateAsync(harbor.Id, Edit(harbor) with { Name = "HARBOR HR" });

        Assert.Equal((OperationStatus.Conflict, "A system named Harbor HR already exists."), (clash.Status, clash.Message));
        Assert.Equal("HARBOR HR", recased.Value!.Name);
    }

    [Fact]
    public async Task A_stored_value_of_a_type_this_build_does_not_know_is_kept_even_when_the_client_leaves_it_out()
    {
        var created = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            var record = await db.Records.SingleAsync(r => r.Id == created.Id);
            record.Document = """
                {"schemaVersion":1,"values":{"legacy":{"beam":"blue"}},
                 "extraFields":[{"key":"legacy","section":"overview","label":"Legacy","type":"hologram"}]}
                """;
            await db.SaveChangesAsync();
        }

        RecordDetails read;
        await using (var db = Database.CreateContext())
        {
            read = (await Records(db).GetAsync(created.Id)).Value!;
        }

        var input = Edit(read);
        input.Document!.Values.Remove("legacy");

        var result = await UpdateAsync(created.Id, input);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal("""{"beam":"blue"}""", result.Value.Document.Values["legacy"]!.ToJsonString());
    }

    [Fact]
    public async Task A_cancellation_after_the_save_does_not_stop_the_components_recompute()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id);

        using var cancel = new CancellationTokenSource();
        await using (var db = Database.CreateContext(new CancelAfterSave(cancel)))
        {
            // The caller's token is cancelled once the class is stored; the later read may throw, but the recompute must not be skipped.
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => Records(db).UpdateAsync(system.Id, Edit(system) with { ClassCode = "c" }, null, cancel.Token));
        }

        Assert.Equal(Today.AddDays(365), (await StoredAsync(component.Id)).NextReviewDue);
    }

    [Fact]
    public async Task An_update_without_a_document_is_invalid()
    {
        var created = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind HR"}"""));

        var result = await UpdateAsync(created.Id, Edit(created) with { Document = null });

        Assert.Equal(OperationStatus.Invalid, result.Status);
        Assert.Equal(new FieldError("document", "Send the record's document."), Assert.Single(result.Errors));
        Assert.Contains("Northwind HR", (await StoredAsync(created.Id)).Document, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_negative_sort_order_is_refused()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id, ComponentInput() with { Placement = new ComponentPlacement(null, 2) });

        var result = await UpdateAsync(feed.Id, Edit(feed) with { Placement = new ComponentPlacement(null, -3) });

        Assert.Equal(new FieldError("placement.sortOrder", "Use 0 or more."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Placement_errors_are_reported_under_placement()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var roster = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var other = await CreateComponentAsync(system.Id, ComponentInput("Other feed"));

        var result = await UpdateAsync(other.Id, Edit(other) with { Placement = new ComponentPlacement(roster.Id, 0) });

        Assert.Equal(new FieldError("placement.parentComponentId", "Components can nest two levels deep."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task A_database_error_that_is_not_a_rival_save_is_rethrown()
    {
        var created = await CreateSystemAsync();

        await using var db = Database.CreateContext(new ThrowOnSave());

        await Assert.ThrowsAsync<DbUpdateException>(() => Records(db).UpdateAsync(created.Id, Edit(created) with { Name = "Harbor HR Cloud" }));
    }

    [Fact]
    public async Task Moving_a_component_by_update_checks_the_name_under_the_new_parent()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var topLevel = await CreateComponentAsync(system.Id, ComponentInput("Roster file"));

        var result = await UpdateAsync(topLevel.Id, Edit(topLevel) with { Placement = new ComponentPlacement(feed.Id, 0) });

        Assert.Equal((OperationStatus.Conflict, "A component named Roster file already exists here."), (result.Status, result.Message));
        Assert.Null((await StoredAsync(topLevel.Id) as ComponentRecord)!.ParentComponentId);
    }

    [Fact]
    public async Task A_refused_or_conflicting_update_leaves_the_projection_rows_as_they_were()
    {
        var created = await CreateSystemAsync(SystemInput(valuesJson: """
            {
              "certificates": [ { "subject": "harbor.riverton.gov", "expiresOn": "2026-12-01" } ],
              "environments": [ { "host": "hrapp-p01.corp.riverton.gov", "environment": "Production" } ]
            }
            """));
        await CreateSystemAsync(SystemInput("Permit Portal"));
        var otherDocument = Doc("""{ "environments": [ { "host": "hrapp-t01.corp.riverton.gov", "environment": "integration" } ] }""");

        var before = await ProjectionAsync();
        var invalid = await UpdateAsync(created.Id, Edit(created) with { Name = " ", Document = otherDocument });
        var nameTaken = await UpdateAsync(created.Id, Edit(created) with { Name = "Permit Portal", Document = otherDocument });
        var stale = await UpdateAsync(created.Id, Edit(created) with { ConcurrencyStamp = Guid.NewGuid(), Document = otherDocument });

        Assert.Equal(
            [OperationStatus.Invalid, OperationStatus.Conflict, OperationStatus.Conflict],
            [invalid.Status, nameTaken.Status, stale.Status]);
        Assert.Equal(before, await ProjectionAsync());

        async Task<List<string>> ProjectionAsync()
        {
            await using var db = Database.CreateContext();
            var watches = (await db.ExpiryWatches.ToListAsync()).Select(w => $"watch {w.RecordId} {w.FieldKey} {w.ExpiresOn}");
            var terms = (await db.FieldIndex.ToListAsync()).Select(t => $"term {t.RecordId} {t.TermKind} {t.Value}");
            return [.. watches.Concat(terms).Order(StringComparer.Ordinal)];
        }
    }

    [Fact]
    public async Task A_review_that_lands_during_a_class_change_is_counted_in_the_recomputed_date()
    {
        var system = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromDays(10));
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            Assert.True((await new Vitals.Data.Reviews.ReviewService(other, TestServices.ReviewSchedule(other), Clock, User).AddAsync(system.Id, null)).IsOk);
        });

        await using (var db = Database.CreateContext(rival))
        {
            var result = await Records(db).UpdateAsync(system.Id, Edit(system) with { ClassCode = "C" });
            Assert.True(result.IsOk, Describe(result));
        }

        var stored = await StoredAsync(system.Id);
        Assert.Equal((TestData.Now.AddDays(10), Today.AddDays(10 + 365)), (stored.LastReviewedAt, stored.NextReviewDue));
    }
}
