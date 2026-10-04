using System.Text.Json;
using Vitals.Core.Fields;

namespace Vitals.Core.Tests;

public class VitalsJsonTests
{
    [Fact]
    public void Enums_are_written_and_read_as_camel_case_strings()
    {
        Assert.Equal("\"certificate\"", JsonSerializer.Serialize(WatchKind.Certificate, VitalsJson.Options));
        Assert.Equal("\"externalId\"", JsonSerializer.Serialize(IndexTermKind.ExternalId, VitalsJson.Options));
        Assert.Equal(IndexTermKind.ExternalId, JsonSerializer.Deserialize<IndexTermKind>("\"externalId\"", VitalsJson.Options));
    }

    [Fact]
    public void Enum_numbers_are_rejected()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<WatchKind>("1", VitalsJson.Options));
    }

    [Fact]
    public void Each_call_gives_a_new_converter_with_the_same_rules()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { VitalsJson.CreateEnumConverter() } };

        Assert.NotSame(VitalsJson.CreateEnumConverter(), VitalsJson.CreateEnumConverter());
        Assert.Equal("\"date\"", JsonSerializer.Serialize(WatchKind.Date, options));
    }
}
