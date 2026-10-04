using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;

namespace Vitals.Core.Tests.Fields;

public class FieldTypeRegistryTests
{
    [Fact]
    public void Resolves_registered_types()
    {
        Assert.IsType<TextFieldType>(FieldTypeRegistry.CreateDefault().Get("text"));
    }

    [Fact]
    public void Unknown_type_throws()
    {
        Assert.Throws<KeyNotFoundException>(() => FieldTypeRegistry.CreateDefault().Get("hologram"));
    }

    [Fact]
    public void Duplicate_registration_throws()
    {
        var registry = FieldTypeRegistry.CreateDefault();
        Assert.Throws<InvalidOperationException>(() => registry.Add(new TextFieldType()));
    }

    [Fact]
    public void Default_registry_has_all_seventeen_types()
    {
        string[] expected =
        [
            "text", "richText", "number", "date", "checkbox", "url", "ipAddress", "hostName", "contact", "server",
            "secret", "certificate", "attachment", "list", "table", "recordLink", "externalReference",
        ];
        Assert.Equal(expected.Order(), FieldTypeRegistry.CreateDefault().All.Select(t => t.Key).Order());
    }

    [Fact]
    public void Looking_up_a_null_key_finds_nothing()
    {
        Assert.False(FieldTypeRegistry.CreateDefault().TryGet(null, out _));
    }
}
