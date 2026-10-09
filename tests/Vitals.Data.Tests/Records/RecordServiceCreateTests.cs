using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Templates;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceCreateTests : RecordTestBase
{
    [Fact]
    public async Task Creating_a_system_stores_trimmed_columns_in_the_lookups_spelling()
    {
        var details = await CreateSystemAsync(new RecordInput
        {
            Name = " Harbor HR ",
            ShortDescription = " HR and payroll for Riverton staff. ",
            Aliases = [" Harbor ", "", null, "harbor", "HRIS"],
            TypeCode = "vended",
            ClassCode = "a",
            OwnerName = " Dana Wells ",
            OwnerEmail = "dana.wells@riverton.gov",
            TemplateId = SystemTemplateId,
            Document = Doc("""{"vendorName":" Northwind HR ","longDescription":"<p>Payroll<script>alert(1)</script></p>"}"""),
        });

        Assert.Equal(RecordKind.System, details.Kind);
        Assert.Equal(("Harbor HR", "HR and payroll for Riverton staff."), (details.Name, details.ShortDescription));
        Assert.Equal(["Harbor", "HRIS"], details.Aliases);
        Assert.Equal(("Vended", "A"), (details.TypeCode, details.ClassCode));
        Assert.Equal(("Dana Wells", "dana.wells@riverton.gov"), (details.OwnerName, details.OwnerEmail));
        Assert.Equal(("Vended System", 1, 1), (details.TemplateName, details.TemplateVersion, details.TemplateCurrentVersion));
        Assert.Equal((TestData.Now, "Michael Munnis", TestData.Now, "Michael Munnis"), (details.CreatedAt, details.CreatedBy, details.UpdatedAt, details.UpdatedBy));
        Assert.Equal(Today.AddDays(90), details.NextReviewDue);
        Assert.Equal("Northwind HR", details.Document.Values["vendorName"]!.GetValue<string>());
        Assert.Equal("<p>Payroll</p>", details.Document.Values["longDescription"]!.GetValue<string>());
        Assert.Empty(details.MissingRequired);
        Assert.False(details.IsArchived);

        await using var db = Database.CreateContext();
        var stored = await db.Records.OfType<SystemRecord>().SingleAsync();
        Assert.Equal((details.Id, details.ConcurrencyStamp, "Vended", "A"), (stored.Id, stored.ConcurrencyStamp, stored.TypeCode, stored.ClassCode));
    }

    [Fact]
    public async Task Empty_required_fields_are_reported_but_do_not_block_the_save()
    {
        var details = await CreateSystemAsync();

        Assert.Equal(["vendorName"], details.MissingRequired);
        Assert.Equal(1, details.Document.SchemaVersion);
    }

    [Fact]
    public async Task More_than_fifty_aliases_are_refused_at_aliases()
    {
        await using var db = Database.CreateContext();
        var result = await Records(db).CreateSystemAsync(new RecordInput
        {
            Name = "Harbor HR",
            Aliases = [.. Enumerable.Range(1, 51).Select(i => $"Alias {i}")],
            TypeCode = "vended",
            ClassCode = "a",
            TemplateId = SystemTemplateId,
            Document = Doc("{}"),
        });

        Assert.Equal(OperationStatus.Invalid, result.Status);
        Assert.Equal([new FieldError("aliases", "Use at most 50 aliases.")], result.Errors);
    }

    [Fact]
    public async Task Fifty_aliases_are_accepted_and_names_differing_only_by_case_count_once()
    {
        var details = await CreateSystemAsync(new RecordInput
        {
            Name = "Harbor HR",
            Aliases = [.. Enumerable.Range(1, 50).Select(i => $"Alias {i}"), "ALIAS 1", "alias 50"],
            TypeCode = "vended",
            ClassCode = "a",
            TemplateId = SystemTemplateId,
            Document = Doc("{}"),
        });

        Assert.Equal(50, details.Aliases.Count);
        Assert.Equal("Alias 1", details.Aliases[0]);
    }

    [Fact]
    public async Task Invalid_columns_and_values_are_reported_at_their_paths_and_nothing_is_saved()
    {
        await using (var db = Database.CreateContext())
        {
            var result = await Records(db).CreateSystemAsync(new RecordInput
            {
                Name = "  ",
                Aliases = ["Harbor", new string('x', 201)],
                OwnerEmail = "dana at riverton",
                TemplateId = SystemTemplateId,
                Document = Doc("""{"renewalDate":"next March","nope":"x"}"""),
            });

            Assert.Equal(OperationStatus.Invalid, result.Status);
            Assert.Equal(
                [
                    new FieldError("name", "Enter a name."),
                    new FieldError("ownerEmail", "Enter a valid email address."),
                    new FieldError("aliases[1]", "Use at most 200 characters."),
                    new FieldError("typeCode", "Choose a system type."),
                    new FieldError("classCode", "Choose a system class."),
                    new FieldError("values.renewalDate", "Enter a date as YYYY-MM-DD."),
                    new FieldError("values.nope", "This field is not part of the template or the record's added fields."),
                ],
                result.Errors);
        }

        await using var read = Database.CreateContext();
        Assert.Empty(await read.Records.ToListAsync());
    }

    [Fact]
    public async Task New_values_must_be_known_active_lookup_codes()
    {
        await using (var db = Database.CreateContext())
        {
            (await db.LookupValues.SingleAsync(l => l.Code == "Developed")).IsActive = false;
            await db.SaveChangesAsync();
        }

        await using var context = Database.CreateContext();
        var result = await Records(context).CreateSystemAsync(SystemInput() with { TypeCode = "developed", ClassCode = "Z" });

        Assert.Equal(
            [
                new FieldError("typeCode", "Developed is no longer offered. Choose another system type."),
                new FieldError("classCode", "Z is not a system class."),
            ],
            result.Errors);
    }

    [Fact]
    public async Task Environments_and_link_types_in_the_document_take_the_lookups_spelling()
    {
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));

        var details = await CreateSystemAsync(SystemInput(valuesJson: $$"""
            {
              "environments": [ { "host": "hrapp-p01.corp.riverton.gov", "environment": "PRODUCTION" } ],
              "upstream": { "recordId": "{{erp.Id}}", "linkType": "Depends-On" }
            }
            """));

        Assert.Equal("Production", details.Document.Values["environments"]![0]!["environment"]!.GetValue<string>());
        Assert.Equal("depends-on", details.Document.Values["upstream"]!["linkType"]!.GetValue<string>());
    }

    [Fact]
    public async Task The_projections_are_written_with_the_record()
    {
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));

        var details = await CreateSystemAsync(SystemInput(valuesJson: $$"""
            {
              "renewalDate": "2027-03-31",
              "certificates": [ { "subject": "harbor.riverton.gov", "expiresOn": "2026-12-01" } ],
              "environments": [ { "host": "hrapp-p01.corp.riverton.gov", "ips": "10.20.4.11", "environment": "production" } ],
              "upstream": { "recordId": "{{erp.Id}}", "linkType": "depends-on" }
            }
            """));

        await using var db = Database.CreateContext();
        var watches = await db.ExpiryWatches.Where(w => w.RecordId == details.Id).OrderBy(w => w.ExpiresOn).ToListAsync();
        Assert.Equal(
            [
                (details.Id, "certificates", WatchKind.Certificate, "harbor.riverton.gov", new DateOnly(2026, 12, 1)),
                (details.Id, "renewalDate", WatchKind.Date, "Renewal date", new DateOnly(2027, 3, 31)),
            ],
            watches.Select(w => (w.SystemId, w.FieldKey, w.Kind, w.Name, w.ExpiresOn)));
        var certificateId = Guid.Parse(details.Document.Values["certificates"]![0]!["id"]!.GetValue<string>());
        Assert.Equal(certificateId, watches[0].ItemId);

        var terms = await db.FieldIndex.Where(f => f.RecordId == details.Id).ToListAsync();
        Assert.Equal(
            [
                (IndexTermKind.Environment, "production"),
                (IndexTermKind.Host, "hrapp-p01.corp.riverton.gov"),
                (IndexTermKind.Ip, "10.20.4.11"),
                (IndexTermKind.LinkType, "depends-on"),
            ],
            terms.Select(t => (t.TermKind, t.Value)).OrderBy(t => t.TermKind.ToString(), StringComparer.Ordinal));
        Assert.All(terms, t => Assert.Equal(details.Id, t.SystemId));
    }

    [Fact]
    public async Task A_system_needs_an_active_system_template()
    {
        Guid archivedId;
        await using (var db = Database.CreateContext())
        {
            archivedId = await AddTemplateAsync(db, "Retired System", TemplateAppliesTo.System, "{}");
            Assert.True((await Templates(db).ArchiveAsync(archivedId)).IsOk);
        }

        await using var context = Database.CreateContext();
        var records = Records(context);
        var unknown = await records.CreateSystemAsync(SystemInput() with { TemplateId = Guid.NewGuid() });
        var forComponents = await records.CreateSystemAsync(SystemInput() with { TemplateId = ComponentTemplateId });
        var archived = await records.CreateSystemAsync(SystemInput() with { TemplateId = archivedId });

        Assert.Equal(new FieldError("templateId", "Choose a template."), Assert.Single(unknown.Errors));
        Assert.Equal(new FieldError("templateId", "This template is for components. Choose a system template."), Assert.Single(forComponents.Errors));
        Assert.Equal((OperationStatus.Conflict, "This template is archived. Choose another template."), (archived.Status, archived.Message));
    }

    [Fact]
    public async Task A_template_not_yet_published_offers_nothing_to_make_a_record_from()
    {
        Guid draftId;
        await using (var db = Database.CreateContext())
        {
            draftId = (await Templates(db).CreateDraftTemplateAsync(new NewDraftTemplate("Cloud Service", TemplateAppliesTo.System, null))).Value!.Template.Id;
        }

        await using var context = Database.CreateContext();
        var result = await Records(context).CreateSystemAsync(SystemInput() with { TemplateId = draftId });

        Assert.Equal((OperationStatus.Conflict, "This template isn't published yet. Choose another template."), (result.Status, result.Message));
    }

    [Fact]
    public async Task System_names_are_unique_among_active_systems_ignoring_case()
    {
        await CreateSystemAsync();
        var retired = await CreateSystemAsync(SystemInput("Permit Portal"));
        await using (var db = Database.CreateContext())
        {
            (await db.Records.SingleAsync(r => r.Id == retired.Id)).IsArchived = true;
            await db.SaveChangesAsync();
        }

        await using var context = Database.CreateContext();
        var duplicate = await Records(context).CreateSystemAsync(SystemInput(" harbor hr "));
        var reused = await Records(context).CreateSystemAsync(SystemInput("permit portal"));

        Assert.Equal((OperationStatus.Conflict, "A system named Harbor HR already exists."), (duplicate.Status, duplicate.Message));
        Assert.True(reused.IsOk, Describe(reused));
    }

    [Fact]
    public async Task A_component_belongs_to_its_system_and_follows_the_systems_review_cycle()
    {
        var system = await CreateSystemAsync(SystemInput(classCode: "B"));

        var component = await CreateComponentAsync(system.Id, ComponentInput() with { TypeCode = "developed", Placement = new ComponentPlacement(null, 3) });

        Assert.Equal(RecordKind.Component, component.Kind);
        Assert.Equal((system.Id, "Harbor HR", (Guid?)null, 3), (component.SystemId, component.SystemName, component.ParentComponentId, component.SortOrder));
        Assert.Equal(("Developed", (string?)null), (component.TypeCode, component.ClassCode));
        Assert.Equal(Today.AddDays(180), component.NextReviewDue);
        Assert.Equal("Interface", component.TemplateName);
    }

    [Fact]
    public async Task A_component_needs_an_active_system_and_a_component_template()
    {
        var system = await CreateSystemAsync();
        var archived = await CreateSystemAsync(SystemInput("Permit Portal"));
        await using (var db = Database.CreateContext())
        {
            (await db.Records.SingleAsync(r => r.Id == archived.Id)).IsArchived = true;
            await db.SaveChangesAsync();
        }

        await using var context = Database.CreateContext();
        var records = Records(context);
        var missing = await records.CreateComponentAsync(Guid.NewGuid(), ComponentInput());
        var underArchived = await records.CreateComponentAsync(archived.Id, ComponentInput());
        var systemTemplate = await records.CreateComponentAsync(system.Id, ComponentInput() with { TemplateId = SystemTemplateId });

        Assert.Equal((OperationStatus.NotFound, "This system does not exist."), (missing.Status, missing.Message));
        Assert.Equal((OperationStatus.Conflict, "This system is archived. Restore it before adding components."), (underArchived.Status, underArchived.Message));
        Assert.Equal(new FieldError("templateId", "This template is for systems. Choose a component template."), Assert.Single(systemTemplate.Errors));
    }

    [Fact]
    public async Task Component_names_are_unique_among_siblings_under_the_same_parent()
    {
        var harbor = await CreateSystemAsync();
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));
        var feed = await CreateComponentAsync(harbor.Id);
        await CreateComponentAsync(permit.Id);
        await CreateComponentAsync(harbor.Id, ComponentInput(parentComponentId: feed.Id));

        await using var db = Database.CreateContext();
        var duplicate = await Records(db).CreateComponentAsync(harbor.Id, ComponentInput("PAYROLL EXPORT FEED"));

        Assert.Equal((OperationStatus.Conflict, "A component named Payroll export feed already exists here."), (duplicate.Status, duplicate.Message));
    }

    [Fact]
    public async Task Components_nest_two_levels_deep_within_one_system()
    {
        var harbor = await CreateSystemAsync();
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));
        var feed = await CreateComponentAsync(harbor.Id);
        var roster = await CreateComponentAsync(harbor.Id, ComponentInput("Roster file", feed.Id));
        var portalApi = await CreateComponentAsync(permit.Id, ComponentInput("Portal API"));

        await using var db = Database.CreateContext();
        var records = Records(db);
        var tooDeep = await records.CreateComponentAsync(harbor.Id, ComponentInput("Retry queue", roster.Id));
        var otherSystem = await records.CreateComponentAsync(harbor.Id, ComponentInput("Retry queue", portalApi.Id));
        var unknown = await records.CreateComponentAsync(harbor.Id, ComponentInput("Retry queue", Guid.NewGuid()));

        Assert.Equal(feed.Id, roster.ParentComponentId);
        Assert.Equal(new FieldError("placement.parentComponentId", "Components can nest two levels deep."), Assert.Single(tooDeep.Errors));
        Assert.Equal(new FieldError("placement.parentComponentId", "Choose a component of the same system."), Assert.Single(otherSystem.Errors));
        Assert.Equal(new FieldError("placement.parentComponentId", "Choose a component of the same system."), Assert.Single(unknown.Errors));
    }

    [Fact]
    public async Task A_negative_sort_order_is_refused()
    {
        var harbor = await CreateSystemAsync();
        await using var db = Database.CreateContext();

        var result = await Records(db).CreateComponentAsync(harbor.Id, ComponentInput() with { Placement = new ComponentPlacement(null, -1) });

        Assert.Equal(new FieldError("placement.sortOrder", "Use 0 or more."), Assert.Single(result.Errors));
        Assert.Equal(0, await db.Records.OfType<ComponentRecord>().CountAsync());
    }

    [Fact]
    public async Task A_components_projections_point_at_its_system()
    {
        var system = await CreateSystemAsync();

        var component = await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_harbor_sftp", "expiresOn": "2026-11-15" } ] }
            """));

        await using var db = Database.CreateContext();
        var watch = await db.ExpiryWatches.SingleAsync();
        Assert.Equal(
            (component.Id, system.Id, "secrets", WatchKind.Secret, "svc_harbor_sftp", new DateOnly(2026, 11, 15)),
            (watch.RecordId, watch.SystemId, watch.FieldKey, watch.Kind, watch.Name, watch.ExpiresOn));
    }
}
