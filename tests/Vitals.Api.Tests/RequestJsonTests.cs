using System.Text.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Http;
using Vitals.Core.Fields;

namespace Vitals.Api.Tests;

public class RequestJsonTests
{
    [Fact]
    public void An_object_without_repeated_keys_is_fine()
    {
        Assert.Null(RequestJson.RepeatedKey(Read("""{"a":1,"b":{"c":[{"d":1},{"d":2}]}}"""), "values"));
        Assert.Null(RequestJson.RepeatedKey(null, "values"));
    }

    [Theory]
    [InlineData("""{"a":1,"a":2}""")]
    [InlineData("""{"a":{"b":1,"b":2}}""")]
    [InlineData("""{"a":[{"id":1},{"id":2,"id":3}]}""")]
    public void A_key_repeated_at_any_depth_is_an_error_at_the_path(string json)
    {
        var error = RequestJson.RepeatedKey(Read(json), "values");

        Assert.Equal(new FieldError("values", RequestJson.RepeatedKeyMessage), error);
    }

    [Fact]
    public void Settings_are_checked_field_by_field()
    {
        var fields = JsonSerializer.Deserialize<List<FieldDefinition>>(
            """
            [
              { "key": "a", "section": "overview", "label": "A", "type": "text", "settings": { "maxLength": 10 } },
              { "key": "b", "section": "overview", "label": "B", "type": "text", "settings": { "maxLength": 4001, "maxLength": 5 } },
              { "key": "c", "section": "overview", "label": "C", "type": "text" }
            ]
            """,
            JsonSerializerOptions.Web)!;

        Assert.Equal([new FieldError("fields[1].settings", RequestJson.RepeatedKeyMessage)], RequestJson.RepeatedKeysInSettings(fields, "fields"));
        Assert.Empty(RequestJson.RepeatedKeysInSettings(null, "fields"));
    }

    /// <summary>Read the way the API binds a body: the object is created lazily, so a repeated key does not throw here.</summary>
    private static JsonObject Read(string json) => JsonSerializer.Deserialize<JsonObject>(json, JsonSerializerOptions.Web)!;
}
