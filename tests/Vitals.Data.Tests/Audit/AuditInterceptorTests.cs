using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Lookups;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Audit;

public sealed class AuditInterceptorTests : RecordTestBase
{
    [Fact]
    public async Task Creating_a_system_records_its_columns_and_the_values_it_starts_with()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind"}"""));

        var created = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "System");
        Assert.Equal((AuditAction.Create, system.Id.ToString(), system.Id), (created.Action, created.EntityId, created.RecordId));
        Assert.Equal((User.UserId, "Michael Munnis", TestData.Now), (created.UserId, created.UserName, created.At));
        var changes = Changes(created);
        Assert.Equal("Harbor HR", changes["name"]!["new"]!.GetValue<string>());
        Assert.Null(changes["name"]!["old"]);
        Assert.Equal("System", changes["kind"]!["new"]!.GetValue<string>());
        Assert.Equal("Northwind", changes["document"]!["values"]!["vendorName"]!["new"]!.GetValue<string>());
        Assert.All(new[] { "concurrencyStamp", "createdAt", "createdBy", "updatedAt", "updatedBy", "shortDescription" }, name => Assert.False(changes.ContainsKey(name), name));
    }

    [Fact]
    public async Task A_save_records_only_the_columns_and_field_keys_that_changed()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind","renewalDate":"2027-01-31"}"""));
        await using (var db = Context())
        {
            var edit = Edit(system) with { Name = "Harbor HR Cloud", Document = Doc("""{"vendorName":"Northwind Payroll","renewalDate":"2027-01-31"}""") };
            Assert.True((await Records(db).UpdateAsync(system.Id, edit)).IsOk);
        }

        var updated = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "System" && e.Action == AuditAction.Update);
        var changes = Changes(updated);
        Assert.Equal(["name", "document"], changes.Select(p => p.Key).Order(StringComparer.Ordinal).Reverse());
        Assert.Equal(("Harbor HR", "Harbor HR Cloud"), (changes["name"]!["old"]!.GetValue<string>(), changes["name"]!["new"]!.GetValue<string>()));
        var values = changes["document"]!["values"]!.AsObject();
        Assert.Equal(["vendorName"], values.Select(p => p.Key));
        Assert.Equal(("Northwind", "Northwind Payroll"), (values["vendorName"]!["old"]!.GetValue<string>(), values["vendorName"]!["new"]!.GetValue<string>()));
    }

    [Fact]
    public async Task A_save_that_changes_nothing_audited_writes_no_event()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind"}"""));
        await using (var db = Context())
        {
            Assert.True((await Records(db).UpdateAsync(system.Id, Edit(system))).IsOk);
        }

        Assert.DoesNotContain(await AuditEventsAsync(), e => e.EntityType == "System" && e.Action == AuditAction.Update);
    }

    [Fact]
    public async Task Removing_a_value_and_adding_a_record_only_field_show_in_the_document_changes()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind"}"""));
        await using (var db = Context())
        {
            var edit = Edit(system) with
            {
                Document = new()
                {
                    Values = JsonNode.Parse("""{"maintenanceWindow":"Sundays"}""")!.AsObject(),
                    ExtraFields = [new() { Key = "maintenanceWindow", Section = "overview", Label = "Maintenance window", Type = "text" }],
                },
            };
            Assert.True((await Records(db).UpdateAsync(system.Id, edit)).IsOk);
        }

        var document = Changes(Assert.Single(await AuditEventsAsync(), e => e.EntityType == "System" && e.Action == AuditAction.Update))["document"]!;
        Assert.Equal("Northwind", document["values"]!["vendorName"]!["old"]!.GetValue<string>());
        Assert.Null(document["values"]!["vendorName"]!["new"]);
        Assert.True(document["values"]!["vendorName"]!.AsObject().ContainsKey("new"));
        Assert.Equal("Sundays", document["values"]!["maintenanceWindow"]!["new"]!.GetValue<string>());
        Assert.Equal("maintenanceWindow", document["extraFields"]!["new"]![0]!["key"]!.GetValue<string>());
        Assert.Null(document["extraSections"]);
    }

    [Fact]
    public async Task Deleting_a_knowledge_entry_keeps_what_it_said()
    {
        var system = await CreateSystemAsync();
        Guid entryId;
        await using (var db = Context())
        {
            var created = await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(system.Id, new() { Title = "Export fails", Solution = "<p>Restart it.</p>" });
            entryId = created.Value!.Id;
        }

        await using (var db = Context())
        {
            Assert.True((await new KnowledgeEntryService(db, Registry, Clock, User).DeleteAsync(entryId)).IsOk);
        }

        var deleted = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "KnowledgeEntry" && e.Action == AuditAction.Delete);
        Assert.Equal((entryId.ToString(), system.Id), (deleted.EntityId, deleted.RecordId));
        Assert.Equal("Export fails", Changes(deleted)["title"]!["old"]!.GetValue<string>());
        Assert.False(Changes(deleted)["title"]!.AsObject().ContainsKey("new"));
    }

    [Fact]
    public async Task Templates_versions_lookups_and_settings_are_audited_by_their_keys()
    {
        await using (var db = Context())
        {
            await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(LookupCategories.LinkType, [new LookupValue("depends-on", "Depends on", 10, InverseLabel: "Required by")], expectedVersion: 0);
            await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(180, [60, 14]), 0);
        }

        var events = await AuditEventsAsync();
        Assert.Contains(events, e => e.EntityType == "Template" && e.EntityId == SystemTemplateId.ToString() && e.Action == AuditAction.Create && e.RecordId is null);
        Assert.Contains(events, e => e.EntityType == "TemplateVersion" && e.EntityId == $"{SystemTemplateId}/1" && e.Action == AuditAction.Create);
        var setting = Assert.Single(events, e => e.EntityType == "Setting" && e.EntityId == "DefaultReviewCycleDays");
        Assert.Equal("180", Changes(setting)["value"]!["new"]!.GetValue<string>());
        var removed = events.Where(e => e.EntityType == "LookupValue" && e.Action == AuditAction.Delete).Select(e => Changes(e)["code"]!["old"]!.GetValue<string>());
        Assert.Equal(["integrates-with", "replaced-by"], removed.Order(StringComparer.Ordinal));
        Assert.DoesNotContain(events, e => e.EntityType == "LookupValue" && e.Action == AuditAction.Update);
    }

    [Fact]
    public async Task Projections_counters_and_preferences_are_not_audited()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"renewalDate":"2027-01-31"}"""));
        await using (var db = Context())
        {
            await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(system.Id, new() { Title = "Export fails", Solution = "<p>Restart it.</p>" });
        }

        Assert.Equal(
            ["KnowledgeEntry", "LookupValue", "System", "Template", "TemplateVersion"],
            (await AuditEventsAsync()).Select(e => e.EntityType).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Passwords_are_redacted_and_identity_bookkeeping_is_left_out()
    {
        await using (var db = Context())
        {
            var editor = new IdentityRole<Guid>("Editor") { Id = Guid.CreateVersion7(), NormalizedName = "EDITOR" };
            var user = new VitalsUser("jordan") { DisplayName = "Jordan Lee", NormalizedUserName = "JORDAN", PasswordHash = "AQAAAAIAAYagAAAAE-hash" };
            db.AddRange(editor, user, new IdentityUserRole<Guid> { UserId = user.Id, RoleId = editor.Id });
            await db.SaveChangesAsync();
        }

        var events = await AuditEventsAsync();
        var created = Changes(Assert.Single(events, e => e.EntityType == "User"));
        Assert.Equal("jordan", created["userName"]!["new"]!.GetValue<string>());
        Assert.True(created["password"]!["redacted"]!.GetValue<bool>());
        Assert.All(new[] { "passwordHash", "securityStamp", "normalizedUserName", "concurrencyStamp", "accessFailedCount" }, name => Assert.False(created.ContainsKey(name), name));
        Assert.DoesNotContain("AQAAAAIAAYagAAAAE-hash", string.Join(" ", events.Select(e => e.Changes)), StringComparison.Ordinal);
        var role = Assert.Single(events, e => e.EntityType == "UserRole");
        Assert.Equal("Editor", Changes(role)["role"]!["new"]!.GetValue<string>());
        Assert.StartsWith(created["id"]!["new"]!.GetValue<string>() + "/", role.EntityId, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_labelled_change_is_recorded_as_its_domain_action()
    {
        var system = await CreateSystemAsync();
        await using (var db = Context())
        {
            var record = await db.Records.SingleAsync(r => r.Id == system.Id);
            record.ShortDescription = "Payroll and HR";
            db.Audit.Label(record, AuditAction.Restore);
            await db.SaveChangesAsync();
            record.ShortDescription = "HR";
            await db.SaveChangesAsync();
        }

        var events = (await AuditEventsAsync()).Where(e => e.EntityType == "System" && e.Action != AuditAction.Create).ToList();
        Assert.Equal([AuditAction.Update, AuditAction.Restore], events.Select(e => e.Action).Order());
    }

    [Fact]
    public async Task A_failed_save_that_is_retried_writes_each_event_once()
    {
        await using (var db = Context())
        {
            var duplicate = TestData.Lookup(LookupCategories.SystemType, "Vended", 30);
            var fresh = TestData.Lookup(LookupCategories.SystemType, "SaaS", 40);
            db.LookupValues.AddRange(duplicate, fresh);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

            db.Entry(duplicate).State = EntityState.Detached;
            await db.SaveChangesAsync();
        }

        var events = (await AuditEventsAsync()).Where(e => e.EntityType == "LookupValue" && e.Action == AuditAction.Create).Select(Changes).ToList();
        Assert.Single(events, c => c["code"]!["new"]!.GetValue<string>() == "SaaS");
        Assert.Equal(10, Assert.Single(events, c => c["code"]!["new"]!.GetValue<string>() == "Vended")["sortOrder"]!["new"]!.GetValue<int>());
    }

    [Fact]
    public async Task Work_the_application_does_itself_is_recorded_as_the_system()
    {
        await using (var db = Database.CreateContext(new AuditInterceptor(SystemUser.Instance, Clock)))
        {
            db.LookupValues.Add(TestData.Lookup(LookupCategories.Environment, "Staging", 40));
            await db.SaveChangesAsync();
        }

        var created = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "LookupValue" && Changes(e)["code"]!["new"]!.GetValue<string>() == "Staging");
        Assert.Equal((null, "System"), (created.UserId, created.UserName));
    }

    [Fact]
    public void Every_entity_type_is_audited_or_left_out_on_purpose()
    {
        Type[] leftOut =
        [
            typeof(RecordEntity), // the abstract base: systems and components are audited as themselves
            typeof(CounterEntity), typeof(ExpiryWatchEntity), typeof(FieldIndexEntity), typeof(UserPreferencesEntity), typeof(AuditEventEntity),
            typeof(RecordContactEntity), typeof(MissingFieldEntity), // the dashboard's projections, rebuilt from the record's audited save
            typeof(ReminderItemEntity), typeof(ReminderDeliveryEntity), typeof(ReminderDeliveryItemEntity), typeof(ReminderRunEntity), // the reminders' own log: acknowledgements are audited
            typeof(AttachmentTextEntity), typeof(SearchChangeEntity), // search's own: the file's upload is audited, and the feed is bookkeeping
            typeof(AttachmentChunkEntity), typeof(BulkExportJobEntity), typeof(BulkExportChunkEntity), // file contents and the line: uploads and bulk exports are audited as themselves
            typeof(DataProtectionKey), // keys that must never be copied anywhere, the audit log included
            typeof(IdentityRole<Guid>), typeof(IdentityRoleClaim<Guid>), typeof(IdentityUserClaim<Guid>), typeof(IdentityUserLogin<Guid>), typeof(IdentityUserToken<Guid>),
        ];
        using var db = Database.CreateContext();

        var unaccounted = db.Model.GetEntityTypes().Select(t => t.ClrType).Where(t => !AuditCapture.AuditedTypes.Contains(t) && !leftOut.Contains(t));

        Assert.Empty(unaccounted.Select(t => t.Name));
    }

    [Fact]
    public void Every_property_of_an_audited_entity_is_recorded_redacted_or_left_out_on_purpose()
    {
        using var db = Database.CreateContext();

        var recorded = AuditCapture.AuditedTypes
            .Select(type => db.Model.FindEntityType(type)!)
            .ToDictionary(type => type.ClrType.Name, type => string.Join(" ", AuditCapture.RecordedNames(type).Order(StringComparer.Ordinal)));

        // A new property shows up here first: decide whether its value may be recorded, must be redacted, or is left out.
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["SystemRecord"] = "aliases archiveBatchId classCode document id isArchived kind lastReviewedAt lastReviewedBy name nextReviewDue ownerEmail ownerName shortDescription templateId templateVersion typeCode",
                ["ComponentRecord"] = "aliases archiveBatchId document id isArchived kind lastReviewedAt lastReviewedBy name nextReviewDue ownerEmail ownerName parentComponentId shortDescription sortOrder systemId templateId templateVersion typeCode",
                ["TemplateEntity"] = "appliesTo currentVersion description id isArchived name",
                ["TemplateVersionEntity"] = "definition templateId version",
                ["TemplateDraftEntity"] = "baseVersion definition templateId",
                ["KnowledgeEntryEntity"] = "cause id number recordId solution symptoms tags title",
                ["ReviewEntity"] = "id note recordId reviewedAt reviewedBy",
                ["RecordLinkEntity"] = "fromRecordId id linkTypeCode note toRecordId",
                ["AttachmentEntity"] = "contentType fileName id recordId sha256 sizeBytes uploadedAt uploadedBy",
                ["SecretValueEntity"] = "fieldKey id itemId recordId value",
                ["LookupValueEntity"] = "category code id inverseLabel isActive label reviewCycleDays sortOrder",
                ["AppSettingEntity"] = "key value",
                ["VitalsUser"] = "displayName email emailConfirmed id isActive lockoutEnabled lockoutEnd password phoneNumber phoneNumberConfirmed twoFactorEnabled userName",
                ["ReminderAcknowledgementEntity"] = "id note quietUntil recordId reminderId window",
                ["IdentityUserRole`1"] = "roleId userId",
            },
            recorded);
    }

    private static JsonObject Changes(AuditEventEntity audit) => JsonNode.Parse(audit.Changes)!.AsObject();
}
