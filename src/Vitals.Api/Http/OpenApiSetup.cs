using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Vitals.Api.Auth;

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
/// </list>
/// </summary>
public static class OpenApiSetup
{
    public const string CookieScheme = "VITALS.Auth";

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
                return Task.CompletedTask;
            });

            options.AddSchemaTransformer((schema, _, _) =>
            {
                PlainNumbers(schema);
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

                return Task.CompletedTask;
            });
        });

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
