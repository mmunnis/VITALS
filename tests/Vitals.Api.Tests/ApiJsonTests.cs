using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Vitals.Api.Contracts;
using Vitals.Api.Tests.Support;
using Vitals.Core.Fields;

namespace Vitals.Api.Tests;

public class ApiJsonTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void Api_json_is_camel_case_with_enums_as_camel_case_strings()
    {
        var options = factory.Services.GetRequiredService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>().Value.SerializerOptions;

        Assert.Equal("\"certificate\"", JsonSerializer.Serialize(WatchKind.Certificate, options));
        Assert.Equal("""{"status":"ok"}""", JsonSerializer.Serialize(new HealthResponse("ok"), options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<WatchKind>("0", options));
    }
}
