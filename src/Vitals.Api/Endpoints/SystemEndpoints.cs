using System.Text.Json.Schema;
using Vitals.Api.Contracts;
using Vitals.Core.Fields;

namespace Vitals.Api.Endpoints;

public static class SystemEndpoints
{
    // Settings are never null in a field definition's schema, so the root is a plain "object".
    private static readonly JsonSchemaExporterOptions SchemaOptions = new() { TreatNullObliviousAsNonNullable = true };

    public static RouteGroupBuilder MapSystemEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok")))
            .AllowAnonymous()
            .Produces<HealthResponse>()
            .WithName("GetHealth")
            .WithTags("System")
            .WithSummary("Reports that the API is running.");

        // The registry never changes after startup, so the summaries (and their schemas) are built once.
        var fieldTypes = ((IEndpointRouteBuilder)api).ServiceProvider.GetRequiredService<FieldTypeRegistry>().All
            .OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(t => new FieldTypeSummary(
                t.Key,
                t.DisplayName,
                t.Description,
                t.IsSensitive,
                t.IsScalar,
                JsonSchemaExporter.GetJsonSchemaAsNode(FieldSettings.SerializerOptions, t.SettingsType, SchemaOptions)))
            .ToList();

        api.MapGet("/field-types", () => TypedResults.Ok(fieldTypes))
            .Produces<List<FieldTypeSummary>>()
            .WithName("ListFieldTypes")
            .WithTags("Fields")
            .WithSummary("Lists the field types available to templates and records.");

        return api;
    }
}
