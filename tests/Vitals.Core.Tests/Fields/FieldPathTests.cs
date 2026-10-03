using Vitals.Core.Fields;

namespace Vitals.Core.Tests.Fields;

public class FieldPathTests
{
    [Fact]
    public void Builds_value_paths_with_item_ids_and_indexes()
    {
        var id = Guid.Parse("6f1c2a52-0000-0000-0000-000000000001");
        var path = FieldPath.ForValue("environments").Item(id).Property("ips").Index(1);
        Assert.Equal("values.environments[6f1c2a52-0000-0000-0000-000000000001].ips[1]", path.Value);
    }

    [Fact]
    public void Root_paths_have_no_values_prefix()
    {
        Assert.Equal("fields[2].type", FieldPath.Root("fields").Index(2).Property("type").Value);
    }
}
