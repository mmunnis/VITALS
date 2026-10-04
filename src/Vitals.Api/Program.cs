using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Scalar.AspNetCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Core;
using Vitals.Core.Fields;

// Settings are never null in a field definition's schema, so the root is a plain "object".
var schemaOptions = new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true };

var builder = WebApplication.CreateBuilder(args);

// Auth registers the signed-in ICurrentUser, so it comes before the database and the domain services.
builder.AddVitalsAuth();
builder.AddVitalsDatabase();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var app = builder.Build();

await app.InitializeVitalsAsync();

// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

// Phase 3 opens these to Administrators outside Development (spec section 3).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

var api = app.MapGroup("/api/v1");

api.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok")))
    .WithName("GetHealth")
    .WithTags("System")
    .WithSummary("Reports that the API is running.");

// The registry never changes after startup, so the summaries (and their schemas) are built once.
var fieldTypes = app.Services.GetRequiredService<FieldTypeRegistry>().All
    .OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
    .Select(t => new FieldTypeSummary(
        t.Key,
        t.DisplayName,
        t.Description,
        t.IsSensitive,
        t.IsScalar,
        JsonSchemaExporter.GetJsonSchemaAsNode(FieldSettings.SerializerOptions, t.SettingsType, schemaOptions)))
    .ToList();

api.MapGet("/field-types", () => TypedResults.Ok(fieldTypes))
    .WithName("ListFieldTypes")
    .WithTags("Fields")
    .WithSummary("Lists the field types available to templates and records.");

app.Run();

public partial class Program;
