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
}
