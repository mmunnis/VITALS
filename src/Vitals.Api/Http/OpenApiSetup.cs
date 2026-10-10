using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;
using Vitals.Core.Fields;

namespace Vitals.Api.Http;

/// <summary>
/// What the OpenAPI document says about every operation (the TypeScript client of Phase 5 is generated from it).
/// <list type="bullet">
/// <item>Each endpoint states its own success response with <c>Produces&lt;T&gt;(status)</c> (a handler that returns
/// <c>IResult</c> says nothing by itself) and the problems it can answer: <c>ProducesValidationProblem()</c> for 400,
/// <c>ProducesProblem(404)</c>, <c>ProducesProblem(409)</c>.</item>
/// <item><see cref="DocumentProblems"/> adds what the whole API does, once, to every /api/v1 operation: 401 and 403
/// for signed-in-only operations, and 400 (the antiforgery token) and 429 (the rate limit) for POST, PUT and DELETE.</item>
/// <item>The sign-in cookie is a security scheme, and signed-in-only operations require it.</item>
/// <item>Numbers are plain numbers. The API's JSON options read numbers from strings too, so the framework documents
/// every integer as <c>integer | string</c> with a digits pattern; <see cref="PlainNumbers"/> drops the string, so the
/// generated TypeScript client sends and receives numbers (query parameters such as <c>page</c> included).</item>
/// <item>Free-form JSON (<see cref="JsonObject"/>: record values, field settings, preferences) allows properties of any
/// type; without that the generated client types it as an object with no properties at all.</item>
/// <item>Every 409 is a <c>ConflictProblem</c>: a problem that may carry <c>currentConcurrencyStamp</c> (a stale record or
/// knowledge entry) or <c>currentVersion</c> (a stale lookup category, settings or template). Problem schemas allow the
/// extra members the framework adds (<c>traceId</c>).</item>
/// <item>Enums are strings (the API's JSON options write them as names). Responses use their own field and section
/// types (<c>FieldDefinitionResponse</c>, <c>SectionDefinitionResponse</c>) so the members the server always sends are
/// required for the client, while a request may still leave them out.</item>
/// </list>
/// </summary>
public static class OpenApiSetup
{
    public const string CookieScheme = "VITALS.Auth";

    public const string ConflictProblemSchema = "ConflictProblem";

    public static IServiceCollection AddVitalsOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[CookieScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Cookie,
                    Name = AuthSetup.AuthCookieName,
                    Description = "The sign-in cookie set by POST /api/v1/auth/login. Send the XSRF-TOKEN cookie's value in an X-XSRF-TOKEN header on every POST, PUT and DELETE.",
                };
                document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
                document.Components.Schemas[ConflictProblemSchema] = ConflictProblem();
                return Task.CompletedTask;
            });

            options.AddSchemaTransformer((schema, context, _) =>
            {
                PlainNumbers(schema);
                Describe(schema, context.JsonTypeInfo.Type);
                return Task.CompletedTask;
            });

            options.AddOperationTransformer((operation, context, _) =>
            {
                var metadata = context.Description.ActionDescriptor.EndpointMetadata;
                if (RequiresSignIn(metadata))
                {
                    operation.Security ??= [];
                    operation.Security.Add(new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(CookieScheme, context.Document)] = [] });
                }

                if (operation.Responses?.TryGetValue("409", out var conflict) == true
                    && conflict.Content?.TryGetValue("application/problem+json", out var problem) == true)
                {
                    problem.Schema = new OpenApiSchemaReference(ConflictProblemSchema, context.Document);
                }

                ListAuditFilters(operation, metadata);
                ListSearchKinds(operation, metadata);
                ListReminderLogStates(operation, metadata);
                return Task.CompletedTask;
            });
        });

    /// <summary>
    /// The audit log's filters list the names they accept: <c>action</c> and <c>entityType</c> on <c>GET audit</c>, and the
    /// Audit log's <c>area</c>, <c>who</c> and <c>action</c> (one or more) on the endpoints that take them. They stay
    /// strings in the handlers, so a wrong name still gets a 400 that says what to use.
    /// </summary>
    private static void ListAuditFilters(OpenApiOperation operation, IEnumerable<object> metadata)
    {
        var endpoint = metadata.OfType<IEndpointNameMetadata>().FirstOrDefault()?.EndpointName;
        if (endpoint is not (AuditEndpoints.SearchAuditName or AuditEndpoints.ListAuditSavesName or AuditEndpoints.GetRecordHistoryName or AuditEndpoints.ExportAuditCsvName)
            || operation.Parameters is null)
        {
            return;
        }

        foreach (var parameter in operation.Parameters.OfType<OpenApiParameter>())
        {
            var names = parameter.Name switch
            {
                "action" => Enum.GetNames<AuditAction>().Select(JsonNamingPolicy.CamelCase.ConvertName),
                "entityType" => AuditService.EntityTypes,
                "area" => Enum.GetNames<AuditArea>().Select(JsonNamingPolicy.CamelCase.ConvertName),
                "who" => Enum.GetNames<Audit.AuditWho>().Select(JsonNamingPolicy.CamelCase.ConvertName),
                "kind" => Enum.GetNames<HistoryKind>().Select(JsonNamingPolicy.CamelCase.ConvertName),
                _ => null,
            };
            if (names is null)
            {
                continue;
            }

            var list = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [.. names.Select(n => (JsonNode)JsonValue.Create(n)!)] };
            parameter.Schema = parameter.Name is "action" or "kind" && endpoint != AuditEndpoints.SearchAuditName
                ? new OpenApiSchema { Type = JsonSchemaType.Array, Items = list }
                : list;
        }
    }

    /// <summary>The Reminders log's <c>state</c> filter lists the states it accepts; it stays a string in the handler, so a wrong one gets a 400 that says what to use.</summary>
    private static void ListReminderLogStates(OpenApiOperation operation, IEnumerable<object> metadata)
    {
        if (metadata.OfType<IEndpointNameMetadata>().FirstOrDefault()?.EndpointName != ReminderEndpoints.GetReminderLogName || operation.Parameters is null)
        {
            return;
        }

        foreach (var parameter in operation.Parameters.OfType<OpenApiParameter>().Where(p => p.Name == "state"))
        {
            parameter.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [.. Enum.GetNames<ReminderLogState>().Select(n => (JsonNode)JsonValue.Create(JsonNamingPolicy.CamelCase.ConvertName(n))!)] };
        }
    }

    /// <summary>The search's <c>kind</c> filter lists the kinds of hit it accepts; it stays strings in the handler, so a wrong one gets a 400 that says what to use.</summary>
    private static void ListSearchKinds(OpenApiOperation operation, IEnumerable<object> metadata)
    {
        if (metadata.OfType<IEndpointNameMetadata>().FirstOrDefault()?.EndpointName != SearchEndpoints.SearchName || operation.Parameters is null)
        {
            return;
        }

        foreach (var parameter in operation.Parameters.OfType<OpenApiParameter>().Where(p => p.Name == "kind"))
        {
            parameter.Schema = new OpenApiSchema
            {
                Type = JsonSchemaType.Array,
                Items = new OpenApiSchema
                {
                    Type = JsonSchemaType.String,
                    Enum = [.. Enum.GetNames<Core.Search.SearchHitKind>().Select(n => (JsonNode)JsonValue.Create(JsonNamingPolicy.CamelCase.ConvertName(n))!)],
                },
            };
        }
    }

    /// <summary>What the document says about a few specific types, beyond what the framework generates.</summary>
    private static void Describe(OpenApiSchema schema, Type type)
    {
        if (type == typeof(JsonObject))
        {
            schema.AdditionalPropertiesAllowed = true;
            schema.AdditionalProperties = new OpenApiSchema();
        }
        else if (type == typeof(ProblemDetails) || type == typeof(HttpValidationProblemDetails))
        {
            schema.AdditionalPropertiesAllowed = true;
            schema.AdditionalProperties = new OpenApiSchema();
        }

        // The API writes enums as names, so the document says string (the framework leaves the type out). The framework
        // lists null among a nullable enum's names too; the properties that may be null already say so, so it goes.
        if (schema.Type is null && schema.Enum is { Count: > 0 } && schema.Enum.Any(v => v is not null)
            && schema.Enum.All(v => v is null || v.GetValueKind() == System.Text.Json.JsonValueKind.String))
        {
            schema.Enum = [.. schema.Enum.Where(v => v is not null)];
            schema.Type = JsonSchemaType.String;
        }
    }

    /// <summary>A problem response for a 409: the problem members, and the stamp or version the client should reload to.</summary>
    private static OpenApiSchema ConflictProblem() => new()
    {
        Type = JsonSchemaType.Object,
        AdditionalPropertiesAllowed = true,
        AdditionalProperties = new OpenApiSchema(),
        Properties = new Dictionary<string, IOpenApiSchema>
        {
            ["type"] = new OpenApiSchema { Type = JsonSchemaType.Null | JsonSchemaType.String },
            ["title"] = new OpenApiSchema { Type = JsonSchemaType.Null | JsonSchemaType.String },
            ["status"] = new OpenApiSchema { Type = JsonSchemaType.Null | JsonSchemaType.Integer, Format = "int32" },
            ["detail"] = new OpenApiSchema { Type = JsonSchemaType.Null | JsonSchemaType.String },
            ["instance"] = new OpenApiSchema { Type = JsonSchemaType.Null | JsonSchemaType.String },
            [ApiResults.CurrentStampExtension] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid", Description = "A stale record or knowledge entry: the stamp it has now." },
            [ApiResults.CurrentVersionExtension] = new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int64", Description = "A stale lookup category, settings or template: the version stored now." },
        },
    };

    /// <summary>
    /// An <c>integer | string</c> (or <c>number | string</c>) schema becomes a plain integer (or number), and no
    /// integer schema keeps a digits pattern (an integer route parameter such as <c>{version:int}</c> gets one too).
    /// </summary>
    public static void PlainNumbers(OpenApiSchema schema)
    {
        if (schema.Type is not { } type)
        {
            return;
        }

        var isNumber = type.HasFlag(JsonSchemaType.Integer) || type.HasFlag(JsonSchemaType.Number);
        if (isNumber && type.HasFlag(JsonSchemaType.String))
        {
            schema.Type = type & ~JsonSchemaType.String;
            schema.Pattern = null;
        }
        else if (type.HasFlag(JsonSchemaType.Integer))
        {
            schema.Pattern = null;
        }
    }

    /// <summary>Adds the problems every operation of the group can answer. Call on the /api/v1 group.</summary>
    public static RouteGroupBuilder DocumentProblems(this RouteGroupBuilder group)
    {
        ((IEndpointConventionBuilder)group).Finally(builder =>
        {
            var metadata = builder.Metadata;
            if (RequiresSignIn(metadata))
            {
                AddProblem(metadata, StatusCodes.Status401Unauthorized);
                AddProblem(metadata, StatusCodes.Status403Forbidden);
            }

            if (IsUnsafe(metadata))
            {
                AddProblem(metadata, StatusCodes.Status400BadRequest);
                AddProblem(metadata, StatusCodes.Status429TooManyRequests);
            }
        });
        return group;
    }

    private static bool RequiresSignIn(IEnumerable<object> metadata) =>
        metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any();

    private static bool IsUnsafe(IEnumerable<object> metadata) =>
        metadata.OfType<IHttpMethodMetadata>().FirstOrDefault() is { } methods
        && methods.HttpMethods.Any(m => !(HttpMethods.IsGet(m) || HttpMethods.IsHead(m) || HttpMethods.IsOptions(m) || HttpMethods.IsTrace(m)));

    /// <summary>Adds a plain problem response unless the endpoint already documents that status itself.</summary>
    private static void AddProblem(IList<object> metadata, int statusCode)
    {
        if (!metadata.OfType<IProducesResponseTypeMetadata>().Any(m => m.StatusCode == statusCode))
        {
            metadata.Add(new ProblemResponse(statusCode));
        }
    }

    private sealed class ProblemResponse(int statusCode) : IProducesResponseTypeMetadata
    {
        public Type? Type => typeof(ProblemDetails);

        public int StatusCode => statusCode;

        public IEnumerable<string> ContentTypes { get; } = ["application/problem+json"];
    }
}
