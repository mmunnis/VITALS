using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Tests.Fields;

public class JsonReadTests
{
    [Fact]
    public void String_reads_string_nodes_not_backed_by_a_string()
    {
        Assert.Equal("00000000-0000-0000-0000-000000000000", JsonRead.String(JsonValue.Create(Guid.Empty)));
    }
}
