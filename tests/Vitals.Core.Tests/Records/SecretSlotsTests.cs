using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Records;

public class SecretSlotsTests
{
    private static readonly Guid ApiKey = Guid.Parse("0199b1a0-0000-7000-8000-000000000001");
    private static readonly Guid Sftp = Guid.Parse("0199b1a0-0000-7000-8000-000000000002");
    private static readonly Guid Northwind = Guid.Parse("0199b1a0-0000-7000-8000-000000000003");
    private static readonly Guid Certificate = Guid.Parse("0199b1a0-0000-7000-8000-000000000004");

    private static readonly TemplateDefinition Template = SampleTemplates.WithVendorSection(
        SampleTemplates.Field("apiKey", "secret"),
        SampleTemplates.Field("secrets", "list", settingsJson: """{"itemType":"secret"}"""),
        SampleTemplates.Field("certificates", "list", settingsJson: """{"itemType":"certificate"}"""),
        SampleTemplates.Field("legacy", "list", settingsJson: """{"itemType":"vault"}"""));

    private static RecordDocument Document() => new()
    {
        Values = F.Obj($$"""
            {
              "apiKey": { "id": "{{ApiKey}}", "name": "Northwind API key" },
              "secrets": [ { "id": "{{Sftp}}", "name": "svc_harbor_sftp" }, { "name": "no id yet" } ],
              "certificates": [ { "id": "{{Certificate}}", "subject": "harbor.riverton.gov", "expiresOn": "2027-01-31" } ],
              "legacy": [ { "id": "{{Guid.NewGuid()}}", "name": "kept read-only" } ],
              "vaultKey": { "id": "{{Northwind}}", "name": "record-only secret" }
            }
            """),
        ExtraFields = [SampleTemplates.Field("vaultKey", "secret")],
    };

    [Fact]
    public void Finds_secret_fields_and_list_items_of_template_and_record_only_fields()
    {
        var document = Document();

        var slots = SecretSlots.Find(document, EffectiveLayout.Build(Template, document), F.Registry);

        Assert.Equal(
            [new SecretSlot("apiKey", ApiKey), new SecretSlot("secrets", Sftp), new SecretSlot("vaultKey", Northwind)],
            slots.OrderBy(s => s.FieldKey, StringComparer.Ordinal));
    }

    [Fact]
    public void A_slot_leads_to_its_secret_and_only_a_real_slot_does()
    {
        var document = Document();
        var layout = EffectiveLayout.Build(Template, document);

        Assert.Equal("svc_harbor_sftp", SecretSlots.Locate(document, layout, F.Registry, new SecretSlot("secrets", Sftp))!["name"]!.GetValue<string>());
        Assert.Equal("Northwind API key", SecretSlots.Locate(document, layout, F.Registry, new SecretSlot("apiKey", ApiKey))!["name"]!.GetValue<string>());
        Assert.Null(SecretSlots.Locate(document, layout, F.Registry, new SecretSlot("apiKey", Sftp)));
        Assert.Null(SecretSlots.Locate(document, layout, F.Registry, new SecretSlot("certificates", Certificate)));
        Assert.Null(SecretSlots.Locate(document, layout, F.Registry, new SecretSlot("ApiKey", ApiKey)));
    }

    [Fact]
    public void A_document_without_secrets_has_no_slots()
    {
        var document = new RecordDocument { Values = F.Obj("""{"vendorName":"Northwind"}""") };

        Assert.Empty(SecretSlots.Find(document, EffectiveLayout.Build(SampleTemplates.Vended(), document), F.Registry));
    }

    [Fact]
    public void The_read_copy_marks_each_secret_with_whether_a_value_is_stored()
    {
        var document = Document();
        var layout = EffectiveLayout.Build(Template, document);

        var values = SecretSlots.WithStoredState(document.Values, layout, F.Registry, new HashSet<SecretSlot> { new("secrets", Sftp) });

        Assert.True(values["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.False(values["secrets"]![1]!["hasStoredValue"]!.GetValue<bool>());
        Assert.False(values["apiKey"]!["hasStoredValue"]!.GetValue<bool>());
        Assert.False(values["vaultKey"]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Null(values["certificates"]![0]!["hasStoredValue"]);
        Assert.Null(values["legacy"]![0]!["hasStoredValue"]);
        Assert.Null(document.Values["secrets"]![0]!["hasStoredValue"]);
    }

    [Fact]
    public void The_flag_is_dropped_when_a_client_sends_it_back()
    {
        var secret = F.Registry.Get("secret");

        var normalized = secret.Normalize(F.J($$"""{"id":"{{Sftp}}","name":"svc_harbor_sftp","hasStoredValue":true}"""), F.Def("secret"))!.AsObject();

        Assert.False(normalized.ContainsKey(SecretSlots.HasStoredValueProperty));
    }

    [Fact]
    public void A_list_knows_its_item_type()
    {
        var list = Assert.IsType<ListFieldType>(F.Registry.Get("list"));

        Assert.IsType<SecretFieldType>(list.ItemTypeOf(F.Def("list", """{"itemType":"secret"}""")));
        Assert.Null(list.ItemTypeOf(F.Def("list", """{"itemType":"vault"}""")));
        Assert.Null(list.ItemTypeOf(F.Def("list")));
    }
}
