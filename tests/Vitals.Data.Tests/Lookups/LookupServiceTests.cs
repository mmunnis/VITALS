using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Lookups;

public sealed class LookupServiceTests : IAsyncLifetime
{
    private readonly TestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await using var db = _database.CreateContext();
        await TestData.AddDefaultLookupsAsync(db);
    }

    public Task DisposeAsync()
    {
        _database.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Lists_active_values_in_sort_order_unless_inactive_ones_are_asked_for()
    {
        await using (var db = _database.CreateContext())
        {
            (await db.LookupValues.SingleAsync(l => l.Code == "Integration")).IsActive = false;
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var service = new LookupService(read, TestServices.ReviewSchedule(read));
        var active = await service.ListAsync(LookupCategories.Environment);
        var all = await service.ListAsync(LookupCategories.Environment, includeInactive: true);

        Assert.Equal(["Development", "Production"], active.Value!.Values.Select(v => v.Code));
        Assert.Equal(["Development", "Integration", "Production"], all.Value!.Values.Select(v => v.Code));
    }

    [Fact]
    public async Task Category_names_ignore_case()
    {
        await using var db = _database.CreateContext();

        var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ListAsync("environment");

        Assert.True(result.IsOk);
        Assert.Equal(3, result.Value!.Values.Count);
    }

    [Fact]
    public async Task An_unknown_category_is_not_found()
    {
        await using var db = _database.CreateContext();

        var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ListAsync("Colour");

        Assert.Equal(OperationStatus.NotFound, result.Status);
        Assert.Equal("There is no lookup category named 'Colour'.", result.Message);
    }

    [Fact]
    public async Task Find_ignores_the_case_of_codes()
    {
        await using var db = _database.CreateContext();

        var value = await new LookupService(db, TestServices.ReviewSchedule(db)).FindAsync(LookupCategories.LinkType, "DEPENDS-ON");

        Assert.Equal(new LookupValue("depends-on", "Depends on", 10, InverseLabel: "Required by"), value);
    }

    [Fact]
    public async Task Review_cycle_days_come_from_the_system_class()
    {
        await using var db = _database.CreateContext();
        var service = new LookupService(db, TestServices.ReviewSchedule(db));

        Assert.Equal(180, await service.GetReviewCycleDaysAsync("b"));
        Assert.Null(await service.GetReviewCycleDaysAsync("Z"));
        Assert.Null(await service.GetReviewCycleDaysAsync(null));
    }

    [Fact]
    public async Task Replacing_a_category_adds_updates_and_deletes_unused_codes()
    {
        await using (var db = _database.CreateContext())
        {
            var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(
                LookupCategories.SystemType,
                [new LookupValue(" Vended ", " Vended product ", 10), new LookupValue("SaaS", "Software as a service", 30)], 0);

            Assert.True(result.IsOk);
        }

        await using var read = _database.CreateContext();
        var values = (await new LookupService(read, TestServices.ReviewSchedule(read)).ListAsync(LookupCategories.SystemType, includeInactive: true)).Value!.Values;
        Assert.Equal(
            [new LookupValue("Vended", "Vended product", 10), new LookupValue("SaaS", "Software as a service", 30)],
            values);
    }

    [Fact]
    public async Task Replacing_keeps_the_stored_spelling_of_a_code()
    {
        await using (var db = _database.CreateContext())
        {
            var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(
                LookupCategories.Environment,
                [new LookupValue("development", "Dev", 10), new LookupValue("integration", "Test", 20), new LookupValue("PRODUCTION", "Live", 30)], 0);
            Assert.True(result.IsOk);
        }

        await using var read = _database.CreateContext();
        var values = (await new LookupService(read, TestServices.ReviewSchedule(read)).ListAsync(LookupCategories.Environment)).Value!.Values;
        Assert.Equal(["Development", "Integration", "Production"], values.Select(v => v.Code));
        Assert.Equal(["Dev", "Test", "Live"], values.Select(v => v.Label));
    }

    [Fact]
    public async Task Invalid_values_are_reported_at_their_paths_and_nothing_is_saved()
    {
        await using (var db = _database.CreateContext())
        {
            var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(
                LookupCategories.SystemClass,
                [
                    new LookupValue(" ", "Blank", 10),
                    new LookupValue("A", " ", 20, ReviewCycleDays: 90),
                    new LookupValue("a", "Again", 30, ReviewCycleDays: 90),
                    new LookupValue("E", "E", 40, ReviewCycleDays: 0),
                    new LookupValue("F", "F", 50, ReviewCycleDays: 3651),
                    new LookupValue(new string('x', 101), "Long", 60),
                ], 0);

            Assert.Equal(OperationStatus.Invalid, result.Status);
            Assert.Equal(
                [
                    new FieldError("values[0].code", "Enter a code."),
                    new FieldError("values[1].label", "Enter a label."),
                    new FieldError("values[2].code", "Two values share this code."),
                    new FieldError("values[3].reviewCycleDays", "Use a number of days from 1 to 3650."),
                    new FieldError("values[4].reviewCycleDays", "Use a number of days from 1 to 3650."),
                    new FieldError("values[5].code", "Use at most 100 characters."),
                ],
                result.Errors);
        }

        await using var read = _database.CreateContext();
        Assert.Equal(4, await read.LookupValues.CountAsync(l => l.Category == LookupCategories.SystemClass));
    }

    [Fact]
    public async Task Only_system_classes_have_a_review_cycle()
    {
        await using var db = _database.CreateContext();

        var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(LookupCategories.Environment, [new LookupValue("Production", "Production", 10, ReviewCycleDays: 30)], 0);

        Assert.Equal(new FieldError("values[0].reviewCycleDays", "Only system classes have a review cycle."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task A_system_type_in_use_cannot_be_deleted()
    {
        await using var db = _database.CreateContext();
        await TestData.AddSystemAsync(db);

        var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(LookupCategories.SystemType, [new LookupValue("Developed", "Developed", 20)], 0);

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal("Vended is in use, so it can't be deleted. Deactivate it instead.", result.Message);
        Assert.Null(result.CurrentVersion);
        await using var read = _database.CreateContext();
        Assert.Equal(2, await read.LookupValues.CountAsync(l => l.Category == LookupCategories.SystemType));
    }

    [Fact]
    public async Task Several_codes_in_use_are_named_together()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        var component = TestData.Component(system);
        component.TypeCode = "developed";
        db.Add(component);
        await db.SaveChangesAsync();

        var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(LookupCategories.SystemType, [], 0);

        Assert.Equal("Developed, Vended are in use, so they can't be deleted. Deactivate them instead.", result.Message);
    }

    [Fact]
    public async Task A_system_class_in_use_cannot_be_deleted_even_by_an_archived_system()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        system.IsArchived = true;
        await db.SaveChangesAsync();

        var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(
            LookupCategories.SystemClass,
            [new LookupValue("B", "B", 20, ReviewCycleDays: 180), new LookupValue("C", "C", 30, ReviewCycleDays: 365), new LookupValue("D", "D", 40, ReviewCycleDays: 365)], 0);

        Assert.Equal("A is in use, so it can't be deleted. Deactivate it instead.", result.Message);
    }

    [Fact]
    public async Task An_environment_in_use_by_a_server_cannot_be_deleted()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        db.Add(new FieldIndexEntity { RecordId = system.Id, SystemId = system.Id, FieldKey = "environments", TermKind = IndexTermKind.Environment, Value = "production" });
        await db.SaveChangesAsync();

        var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(
            LookupCategories.Environment,
            [new LookupValue("Development", "Development", 10), new LookupValue("Integration", "Integration", 20)], 0);

        Assert.Equal("Production is in use, so it can't be deleted. Deactivate it instead.", result.Message);
    }

    [Fact]
    public async Task A_link_type_in_use_cannot_be_deleted()
    {
        await using var db = _database.CreateContext();
        var harbor = await TestData.AddSystemAsync(db);
        var erp = TestData.System(await db.Templates.SingleAsync(), "Riverton ERP");
        db.Add(erp);
        db.Add(new RecordLinkEntity { FromRecordId = harbor.Id, ToRecordId = erp.Id, LinkTypeCode = "depends-on" });
        await db.SaveChangesAsync();

        var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(
            LookupCategories.LinkType,
            [new LookupValue("integrates-with", "Integrates with", 20, InverseLabel: "Integrates with"), new LookupValue("replaced-by", "Replaced by", 30, InverseLabel: "Replaces")], 0);

        Assert.Equal("Depends on (depends-on) is in use, so it can't be deleted. Deactivate it instead.", result.Message);
    }

    [Fact]
    public async Task A_link_type_used_inside_a_record_document_cannot_be_deleted()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        db.Add(new FieldIndexEntity { RecordId = system.Id, SystemId = system.Id, FieldKey = "upstream", TermKind = IndexTermKind.LinkType, Value = "integrates-with" });
        await db.SaveChangesAsync();

        var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(
            LookupCategories.LinkType,
            [new LookupValue("depends-on", "Depends on", 10, InverseLabel: "Required by"), new LookupValue("replaced-by", "Replaced by", 30, InverseLabel: "Replaces")], 0);

        Assert.Equal("Integrates with (integrates-with) is in use, so it can't be deleted. Deactivate it instead.", result.Message);
    }

    [Fact]
    public async Task A_code_in_use_can_be_deactivated()
    {
        await using (var db = _database.CreateContext())
        {
            await TestData.AddSystemAsync(db);

            var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(
                LookupCategories.SystemType,
                [new LookupValue("Vended", "Vended", 10, IsActive: false), new LookupValue("Developed", "Developed", 20)], 0);

            Assert.True(result.IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.False((await new LookupService(read, TestServices.ReviewSchedule(read)).FindAsync(LookupCategories.SystemType, "Vended"))!.IsActive);
    }

    [Fact]
    public async Task A_replace_that_loses_a_race_is_a_conflict()
    {
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = _database.CreateContext();
            var result = await new LookupService(other, TestServices.ReviewSchedule(other)).ReplaceCategoryAsync(
                LookupCategories.Environment,
                [new LookupValue("Integration", "Integration", 10), new LookupValue("Production", "Production", 20)], 0);
            Assert.True(result.IsOk);
        });

        await using (var db = _database.CreateContext(rival))
        {
            var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(
                LookupCategories.Environment,
                [new LookupValue("Development", "Dev", 10), new LookupValue("Integration", "Integration", 20), new LookupValue("Production", "Production", 30)], 0);

            Assert.Equal(OperationStatus.Conflict, result.Status);
            Assert.Equal("Someone else changed these values. Reload them and try again.", result.Message);
            Assert.Equal(1, result.CurrentVersion);
        }

        await using var read = _database.CreateContext();
        var stored = await new LookupService(read, TestServices.ReviewSchedule(read)).ListAsync(LookupCategories.Environment, includeInactive: true);
        Assert.Equal(["Integration", "Production"], stored.Value!.Values.Select(v => v.Code));
    }

    [Fact]
    public async Task Finding_a_null_code_finds_nothing()
    {
        await using var db = _database.CreateContext();

        Assert.Null(await new LookupService(db, TestServices.ReviewSchedule(db)).FindAsync(LookupCategories.Environment, null));
    }

    private static readonly LookupValue[] Environments =
        [new LookupValue("Integration", "Integration", 10), new LookupValue("Production", "Production", 20)];

    [Fact]
    public async Task A_list_names_the_category_by_its_stored_spelling_whatever_case_was_asked_for()
    {
        await using var db = _database.CreateContext();
        var service = new LookupService(db, TestServices.ReviewSchedule(db));

        var listed = await service.ListAsync("environment");
        var replaced = await service.ReplaceCategoryAsync("ENVIRONMENT", Environments, 0);

        Assert.Equal(LookupCategories.Environment, listed.Value!.Category);
        Assert.Equal(LookupCategories.Environment, replaced.Value!.Category);
    }

    [Fact]
    public async Task A_category_starts_at_version_0_and_each_replace_adds_one()
    {
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(0, (await new LookupService(db, TestServices.ReviewSchedule(db)).ListAsync(LookupCategories.Environment)).Value!.Version);
            Assert.Equal(1, (await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(LookupCategories.Environment, Environments, 0)).Value!.Version);
        }

        await using var read = _database.CreateContext();
        var service = new LookupService(read, TestServices.ReviewSchedule(read));
        Assert.Equal(1, (await service.ListAsync(LookupCategories.Environment)).Value!.Version);
        Assert.Equal(0, (await service.ListAsync(LookupCategories.LinkType)).Value!.Version);
        Assert.Equal("Lookup:Environment", (await read.Counters.SingleAsync()).Name);
    }

    [Fact]
    public async Task A_stale_expected_version_is_a_conflict_and_nothing_is_saved()
    {
        await using var db = _database.CreateContext();
        Assert.True((await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(LookupCategories.Environment, Environments, 0)).IsOk);

        var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(
            LookupCategories.Environment,
            [new LookupValue("Staging", "Staging", 10)],
            0);

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal("Someone else changed these values. Reload them and try again.", result.Message);
        Assert.Equal(1, result.CurrentVersion);
        Assert.Equal(["Integration", "Production"], (await new LookupService(db, TestServices.ReviewSchedule(db)).ListAsync(LookupCategories.Environment)).Value!.Values.Select(v => v.Code));
    }

    [Fact]
    public async Task A_replace_that_loses_a_race_when_a_version_is_stored_is_a_conflict()
    {
        await using (var db = _database.CreateContext())
        {
            Assert.True((await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(LookupCategories.Environment, Environments, 0)).IsOk);
        }

        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = _database.CreateContext();
            Assert.True((await new LookupService(other, TestServices.ReviewSchedule(other)).ReplaceCategoryAsync(LookupCategories.Environment, [new LookupValue("Production", "Production", 10)], 1)).IsOk);
        });

        await using (var db = _database.CreateContext(rival))
        {
            var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(LookupCategories.Environment, [new LookupValue("Integration", "Integration", 10)], 1);

            Assert.Equal(OperationStatus.Conflict, result.Status);
            Assert.Equal(2, result.CurrentVersion);
        }

        await using var read = _database.CreateContext();
        var stored = (await new LookupService(read, TestServices.ReviewSchedule(read)).ListAsync(LookupCategories.Environment)).Value!;
        Assert.Equal(2, stored.Version);
        Assert.Equal(["Production"], stored.Values.Select(v => v.Code));
    }

    [Fact]
    public async Task A_database_error_that_is_not_a_rival_change_is_not_reported_as_a_conflict()
    {
        await using var db = _database.CreateContext(new ThrowOnSave());

        await Assert.ThrowsAsync<DbUpdateException>(() => new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(LookupCategories.Environment, Environments, 0));
    }

    [Fact]
    public async Task Link_types_need_an_inverse_label_and_other_categories_may_not_have_one()
    {
        await using var db = _database.CreateContext();
        var service = new LookupService(db, TestServices.ReviewSchedule(db));

        var linkTypes = await service.ReplaceCategoryAsync(
            LookupCategories.LinkType,
            [new LookupValue("blocks", "Blocks", 10), new LookupValue("feeds", "Feeds", 20, InverseLabel: "   "), new LookupValue("owns", "Owns", 30, InverseLabel: new string('x', 201))],
            0);
        var environments = await service.ReplaceCategoryAsync(
            LookupCategories.Environment,
            [new LookupValue("Production", "Production", 10, InverseLabel: "Live")],
            0);

        Assert.Equal(
            [
                new FieldError("values[0].inverseLabel", "Enter the label for the other end of the link."),
                new FieldError("values[1].inverseLabel", "Enter the label for the other end of the link."),
                new FieldError("values[2].inverseLabel", "Use at most 200 characters."),
            ],
            linkTypes.Errors);
        Assert.Equal(new FieldError("values[0].inverseLabel", "Only link types have an inverse label."), Assert.Single(environments.Errors));
    }

    [Fact]
    public async Task Changing_a_class_review_cycle_recomputes_the_review_dates_without_touching_stamps()
    {
        SystemRecord system;
        ComponentRecord component;
        await using (var db = _database.CreateContext())
        {
            system = await TestData.AddSystemAsync(db);
            component = TestData.Component(system);
            db.Records.Add(component);
            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            var service = new LookupService(db, TestServices.ReviewSchedule(db));
            var classes = (await service.ListAsync(LookupCategories.SystemClass, includeInactive: true)).Value!;
            var changed = classes.Values.Select(v => v.Code == "A" ? v with { ReviewCycleDays = 30 } : v).ToList();

            Assert.True((await service.ReplaceCategoryAsync(LookupCategories.SystemClass, changed, classes.Version)).IsOk);
        }

        await using var read = _database.CreateContext();
        var today = DateOnly.FromDateTime(TestData.Now);
        var storedSystem = await read.Records.SingleAsync(r => r.Id == system.Id);
        var storedComponent = await read.Records.SingleAsync(r => r.Id == component.Id);
        Assert.Equal((today.AddDays(30), system.ConcurrencyStamp), (storedSystem.NextReviewDue, storedSystem.ConcurrencyStamp));
        Assert.Equal((today.AddDays(30), component.ConcurrencyStamp), (storedComponent.NextReviewDue, storedComponent.ConcurrencyStamp));
    }

    [Fact]
    public async Task Changing_a_class_label_leaves_the_review_dates_alone()
    {
        Guid systemId;
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            system.NextReviewDue = new DateOnly(2030, 1, 1); // a recompute would change this
            await db.SaveChangesAsync();
            systemId = system.Id;
        }

        await using (var db = _database.CreateContext())
        {
            var service = new LookupService(db, TestServices.ReviewSchedule(db));
            var classes = (await service.ListAsync(LookupCategories.SystemClass, includeInactive: true)).Value!;
            var relabelled = classes.Values.Select(v => v with { Label = $"Class {v.Code}" }).ToList();

            Assert.True((await service.ReplaceCategoryAsync(LookupCategories.SystemClass, relabelled, classes.Version)).IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal(new DateOnly(2030, 1, 1), (await read.Records.SingleAsync(r => r.Id == systemId)).NextReviewDue);
    }

    [Fact]
    public async Task The_inverse_label_is_trimmed_and_stored()
    {
        await using (var db = _database.CreateContext())
        {
            var result = await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(
                LookupCategories.LinkType,
                [new LookupValue("depends-on", "Depends on", 10, InverseLabel: " Required by ")],
                0);
            Assert.True(result.IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal("Required by", (await new LookupService(read, TestServices.ReviewSchedule(read)).FindAsync(LookupCategories.LinkType, "depends-on"))!.InverseLabel);
    }

    [Fact]
    public async Task A_cancellation_after_the_save_does_not_stop_the_recompute()
    {
        SystemRecord system;
        await using (var db = _database.CreateContext())
        {
            system = await TestData.AddSystemAsync(db);
        }

        using var cancel = new CancellationTokenSource();
        await using (var db = _database.CreateContext(new CancelAfterSave(cancel)))
        {
            var service = new LookupService(db, TestServices.ReviewSchedule(db));
            var classes = (await service.ListAsync(LookupCategories.SystemClass, includeInactive: true)).Value!;
            var changed = classes.Values.Select(v => v.Code == "A" ? v with { ReviewCycleDays = 30 } : v).ToList();

            // The caller's token is cancelled once the lookups are stored; the later read may throw, but the recompute must not be skipped.
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => service.ReplaceCategoryAsync(LookupCategories.SystemClass, changed, classes.Version, cancel.Token));
        }

        await using var read = _database.CreateContext();
        Assert.Equal(DateOnly.FromDateTime(TestData.Now).AddDays(30), (await read.Records.SingleAsync(r => r.Id == system.Id)).NextReviewDue);
    }
}
