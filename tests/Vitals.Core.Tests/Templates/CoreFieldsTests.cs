using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Templates;

public class CoreFieldsTests
{
    [Fact]
    public void Every_template_gets_the_core_sections_and_fields()
    {
        var withCore = CoreFields.WithCore(new TemplateDefinition());
        Assert.Equal(new[] { "overview", "environments", "supportContacts" }, withCore.Sections.Select(s => s.Key));
        Assert.Equal(new[] { "longDescription", "environments", "supportContacts" }, withCore.Fields.Select(f => f.Key));
    }

    [Fact]
    public void Templates_may_relabel_core_fields_but_not_retype_them()
    {
        var template = new TemplateDefinition
        {
            Fields = [new FieldDefinition { Key = "environments", Section = "environments", Label = "Servers and hosts", Type = "text", Required = true, Order = 3 }],
        };
        var field = CoreFields.WithCore(template).Fields.Single(f => f.Key == "environments");
        Assert.Equal("Servers and hosts", field.Label);
        Assert.True(field.Required);
        Assert.Equal("list", field.Type);
    }

    [Fact]
    public void A_template_may_choose_the_server_columns_of_its_environments()
    {
        var template = new TemplateDefinition
        {
            Fields =
            [
                new FieldDefinition
                {
                    Key = "environments",
                    Section = "environments",
                    Label = "Servers",
                    Type = "list",
                    Settings = F.Obj("""{"itemType":"server","itemSettings":{"columns":["host","aliases","platform","environment"]}}"""),
                    Order = 10,
                },
            ],
        };

        var field = CoreFields.WithCore(template).Fields.Single(f => f.Key == "environments");

        Assert.Equal("""{"itemType":"server","itemSettings":{"columns":["host","aliases","platform","environment"]}}""", field.Settings!.ToJsonString());
    }

    [Fact]
    public void Settings_of_another_item_type_are_not_taken()
    {
        var template = new TemplateDefinition
        {
            Fields = [new FieldDefinition { Key = "environments", Section = "environments", Label = "Servers", Type = "list", Settings = F.Obj("""{"itemType":"hostName"}""") }],
        };

        Assert.Equal("""{"itemType":"server"}""", CoreFields.WithCore(template).Fields.Single(f => f.Key == "environments").Settings!.ToJsonString());
    }
}
