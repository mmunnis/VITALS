using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Scalar.AspNetCore;
using Vitals.Core.Fields;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(FieldTypeRegistry.CreateDefault());

var app = builder.Build();

app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();

// Phase 3 opens these to Administrators outside Development (spec section 3).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

var api = app.MapGroup("/api/v1");

api.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok")))
    .WithName("GetHealth")
    .WithSummary("Reports that the API is running.");

api.MapGet("/field-types", (FieldTypeRegistry registry) => TypedResults.Ok(
        registry.All
            .OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(t => new FieldTypeSummary(
                t.Key,
                t.DisplayName,
                t.Description,
                t.IsSensitive,
                t.IsScalar,
                JsonSchemaExporter.GetJsonSchemaAsNode(FieldSettings.SerializerOptions, t.SettingsType)))
            .ToList()))
    .WithName("ListFieldTypes")
    .WithSummary("Lists the field types available to templates and records.");

app.Run();

public sealed record HealthResponse(string Status);

/// <param name="SettingsSchema">JSON Schema of the type's per-field settings (spec 4.4), for the template editor.</param>
public sealed record FieldTypeSummary(string Key, string DisplayName, string Description, bool IsSensitive, bool IsScalar, JsonNode SettingsSchema);

public partial class Program;
