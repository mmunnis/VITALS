using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Templates;

namespace Vitals.Core.Tests.Templates;

public class TemplateMergeTests
{
    private static FieldDefinition Field(string key, string label, string type = "text", string? settings = null, string section = "vendor", string? help = null, int order = 10) => new()
    {
        Key = key,
        Section = section,
        Label = label,
        Type = type,
        Help = help,
        Order = order,
        Settings = settings is null ? null : JsonNode.Parse(settings)!.AsObject(),
    };

    private static TemplateDefinition Def(params FieldDefinition[] fields) => Def([new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 }], fields);

    private static TemplateDefinition Def(SectionDefinition[] sections, params FieldDefinition[] fields) => new() { Sections = sections, Fields = fields };

    private static FieldDefinition Get(MergeResult result, string key) => Assert.Single(result.Definition.Fields, f => f.Key == key);

    [Fact]
    public void Their_change_and_the_drafts_change_to_other_parts_both_stay()
    {
        var b = Def(Field("licenseCount", "License count", "number"));
        var theirs = Def(Field("licenseCount", "License count", "number", help: "Named users."));
        var mine = Def(Field("licenseCount", "License count", "number", """{"min":0,"max":50000}"""));

        var result = TemplateMerge.Merge(b, theirs, mine);

        var merged = Get(result, "licenseCount");
        Assert.Equal(("Named users.", """{"min":0,"max":50000}"""), (merged.Help, merged.Settings!.ToJsonString()));
        Assert.Equal(new MergeNote("licenseCount", false, MergeChange.Changed, ["help"], [], false), Assert.Single(result.Notes), new NoteComparer());
    }

    [Fact]
    public void Where_both_changed_the_same_setting_the_drafts_wins()
    {
        var b = Def(Field("escalationNotes", "Escalation notes", settings: """{"maxLength":4000,"multiline":true}"""));
        var theirs = Def(Field("escalationNotes", "Escalation", settings: """{"maxLength":1000,"multiline":true}"""));
        var mine = Def(Field("escalationNotes", "Escalation path", settings: """{"maxLength":500,"multiline":true}"""));

        var result = TemplateMerge.Merge(b, theirs, mine);

        var merged = Get(result, "escalationNotes");
        Assert.Equal(("Escalation path", 500), (merged.Label, merged.Settings!["maxLength"]!.GetValue<int>()));
        var note = Assert.Single(result.Notes);
        Assert.Equal(["label", "settings.maxLength"], note.TheirParts);
        Assert.Equal(["label", "settings.maxLength"], note.Kept);
    }

    [Fact]
    public void Fields_either_side_added_are_kept_and_the_drafts_wins_when_both_added_one()
    {
        var b = Def(Field("vendorName", "Vendor name"));
        var theirs = Def(Field("vendorName", "Vendor name"), Field("dataClassification", "Data classification", order: 20), Field("sla", "SLA", order: 30));
        var mine = Def(Field("vendorName", "Vendor name"), Field("escalationContacts", "Escalation contacts", "list", """{"itemType":"contact"}""", order: 20), Field("sla", "Service level", order: 40));

        var result = TemplateMerge.Merge(b, theirs, mine);

        Assert.Equal(
            ["vendorName", "escalationContacts", "sla", "longDescription", "environments", "supportContacts", "dataClassification"],
            result.Definition.Fields.Select(f => f.Key));
        Assert.Equal("Service level", Get(result, "sla").Label);
        Assert.Equal(
            [("sla", MergeChange.Added, true), ("dataClassification", MergeChange.Added, false)],
            result.Notes.Select(n => (n.Key, n.Change, n.KeptAll)));
    }

    [Fact]
    public void A_field_they_removed_goes_unless_the_draft_changed_it()
    {
        var b = Def(Field("notes", "Notes"), Field("contractNumber", "Contract number", order: 20));
        var theirs = Def();
        var mine = Def(Field("notes", "Notes"), Field("contractNumber", "Contract no.", order: 20));

        var result = TemplateMerge.Merge(b, theirs, mine);

        Assert.DoesNotContain(result.Definition.Fields, f => f.Key == "notes");
        Assert.Equal("Contract no.", Get(result, "contractNumber").Label);
        Assert.Equal(
            [("notes", MergeChange.Removed, false), ("contractNumber", MergeChange.Removed, true)],
            result.Notes.Where(n => !n.IsSection).Select(n => (n.Key, n.Change, n.KeptAll)));
    }

    [Fact]
    public void A_field_the_draft_removed_stays_removed_when_they_changed_it()
    {
        var b = Def(Field("notes", "Notes"));
        var theirs = Def(Field("notes", "Notes", help: "Anything else."));
        var mine = Def();

        var result = TemplateMerge.Merge(b, theirs, mine);

        Assert.DoesNotContain(result.Definition.Fields, f => f.Key == "notes");
        Assert.Equal(new MergeNote("notes", false, MergeChange.Changed, ["help"], [], true), Assert.Single(result.Notes), new NoteComparer());
    }

    [Fact]
    public void Sections_merge_the_same_way_and_one_a_field_needs_comes_back()
    {
        var vendor = new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 };
        var operations = new SectionDefinition { Key = "operations", Title = "Operations", Order = 50 };
        var b = Def([vendor, operations], Field("vendorName", "Vendor name"));
        var theirs = Def([vendor with { Title = "Supplier" }, operations], Field("vendorName", "Vendor name"), Field("maintenanceWindow", "Maintenance window", section: "operations"));
        var mine = Def([vendor with { Order = 60 }], Field("vendorName", "Vendor name"));

        var result = TemplateMerge.Merge(b, theirs, mine);

        Assert.Equal(
            [("vendor", "Supplier", 60), ("overview", "Overview", 10), ("environments", "Environments", 20), ("supportContacts", "Support contacts", 30), ("operations", "Operations", 50)],
            result.Definition.Sections.Select(s => (s.Key, s.Title, s.Order)));
        Assert.Equal("operations", Get(result, "maintenanceWindow").Section);
        Assert.Contains(result.Notes, n => n is { IsSection: true, Key: "vendor", Change: MergeChange.Changed });
    }

    [Fact]
    public void A_setting_removed_on_either_side_is_left_out_rather_than_kept_as_null()
    {
        var b = Def(Field("notes", "Notes", settings: """{"maxLength":500,"multiline":true}"""), Field("contract", "Contract", settings: """{"maxLength":40}""", order: 20));
        var theirs = Def(Field("notes", "Notes", settings: """{"multiline":true}"""), Field("contract", "Contract", settings: """{"maxLength":40}""", order: 20));
        var mine = Def(Field("notes", "Notes", settings: """{"maxLength":500,"multiline":true}"""), Field("contract", "Contract", order: 20));

        var result = TemplateMerge.Merge(b, theirs, mine);

        Assert.Equal("""{"multiline":true}""", Get(result, "notes").Settings!.ToJsonString());
        Assert.Null(Get(result, "contract").Settings);
    }

    [Fact]
    public void Core_fields_are_filled_in_so_their_relabel_of_one_is_brought_in()
    {
        var b = new TemplateDefinition();
        var theirs = new TemplateDefinition { Fields = [Field(CoreFields.Environments, "Hosts", "list", """{"itemType":"server"}""", CoreFields.EnvironmentsSection)] };
        var mine = CoreFields.WithCore(new TemplateDefinition());

        var result = TemplateMerge.Merge(b, theirs, mine);

        Assert.Equal("Hosts", Get(result, CoreFields.Environments).Label);
        Assert.Equal(["label"], Assert.Single(result.Notes).TheirParts);
    }

    private sealed class NoteComparer : IEqualityComparer<MergeNote>
    {
        public bool Equals(MergeNote? x, MergeNote? y) =>
            x is not null && y is not null && x.Key == y.Key && x.IsSection == y.IsSection && x.Change == y.Change
            && x.TheirParts.SequenceEqual(y.TheirParts) && x.Kept.SequenceEqual(y.Kept) && x.KeptAll == y.KeptAll;

        public int GetHashCode(MergeNote obj) => obj.Key.GetHashCode(StringComparison.Ordinal);
    }
}
