using Scalar.AspNetCore;
using Vitals.Api.Auth;

namespace Vitals.Api.Http;

/// <summary>Who may read the OpenAPI document (/openapi/v1.json) and the Scalar reference (/scalar).</summary>
public enum ReferenceAudience
{
    Everyone,
    Administrators,
    Nobody,
}

/// <summary>
/// Spec 3: the API reference is open in Development and limited to Administrators elsewhere, configurable with
/// Api:PublishReference. Anyone else gets 404, as if it did not exist.
/// </summary>
public static class ApiReference
{
    public const string AudienceKey = "Api:PublishReference";

    private static readonly PathString[] Paths = ["/openapi", "/scalar"];

    /// <summary>Reads Api:PublishReference (Administrators when missing; names ignore case).</summary>
    public static ReferenceAudience ReadAudience(IConfiguration configuration)
    {
        var value = configuration[AudienceKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return ReferenceAudience.Administrators;
        }

        var name = Enum.GetNames<ReferenceAudience>().FirstOrDefault(n => n.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null
            ? throw new InvalidOperationException($"{AudienceKey} must be Everyone, Administrators or Nobody, not '{value}'.")
            : Enum.Parse<ReferenceAudience>(name);
    }

    /// <summary>Hides the reference from everyone but Administrators when the audience says so. Call after UseAuthentication.</summary>
    public static IApplicationBuilder UseApiReferenceGate(this WebApplication app)
    {
        if (ReadAudience(app.Configuration) != ReferenceAudience.Administrators)
        {
            return app;
        }

        return app.Use(async (context, next) =>
        {
            if (Paths.Any(path => context.Request.Path.StartsWithSegments(path)) && !context.User.IsInRole(Roles.Administrator))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            await next(context);
        });
    }

    public static WebApplication MapApiReference(this WebApplication app)
    {
        if (ReadAudience(app.Configuration) != ReferenceAudience.Nobody)
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        return app;
    }
}
