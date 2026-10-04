using Microsoft.AspNetCore.Http.HttpResults;
using Vitals.Core.Fields;
using Vitals.Data;

namespace Vitals.Api.Http;

/// <summary>
/// Turns a service's <see cref="OperationResult{T}"/> into an HTTP response (spec 5):
/// <list type="bullet">
/// <item>Ok: 200 with the value, 201 with a Location (<see cref="Created{T}"/>) or 204 (<see cref="NoContent{T}"/>). The
/// overloads that take a map turn a service model into the endpoint's response contract first.</item>
/// <item>Invalid: 400 ValidationProblemDetails, <c>errors</c> keyed by each error's path exactly as the service gave it.</item>
/// <item>NotFound: 404 ProblemDetails whose title is the service's message.</item>
/// <item>Conflict: 409 ProblemDetails whose title is the service's message, plus <c>currentConcurrencyStamp</c> when the
/// conflict is a stale concurrency stamp, or <c>currentVersion</c> when it is a stale version (lookups, settings,
/// templates), so the client can reload without guessing.</item>
/// </list>
/// These methods return <see cref="IResult"/>, which tells the OpenAPI document nothing. Every endpoint that uses them
/// must declare its responses itself: <c>Produces&lt;T&gt;(status)</c> for the success, <c>ProducesValidationProblem()</c>,
/// <c>ProducesProblem(404)</c> and <c>ProducesProblem(409)</c> for the problems it can answer (see <see cref="OpenApiSetup"/>,
/// which adds the ones every operation shares: 401, 403, 429 and the antiforgery 400).
/// </summary>
public static class ApiResults
{
    public const string CurrentStampExtension = "currentConcurrencyStamp";

    public const string CurrentVersionExtension = "currentVersion";

    public static IResult Ok<T>(OperationResult<T> result)
        where T : notnull =>
        result.IsOk ? TypedResults.Ok(result.Value) : Problem(result);

    public static IResult Ok<T, TResponse>(OperationResult<T> result, Func<T, TResponse> map)
        where T : notnull =>
        result.IsOk ? TypedResults.Ok(map(result.Value)) : Problem(result);

    public static IResult Created<T>(OperationResult<T> result, Func<T, string> location)
        where T : notnull =>
        result.IsOk ? TypedResults.Created(location(result.Value), result.Value) : Problem(result);

    /// <summary>201 with the value turned into a response, and a Location built from the response.</summary>
    public static IResult Created<T, TResponse>(OperationResult<T> result, Func<T, TResponse> map, Func<TResponse, string> location)
        where T : notnull
    {
        if (!result.IsOk)
        {
            return Problem(result);
        }

        var response = map(result.Value);
        return TypedResults.Created(location(response), response);
    }

    public static IResult NoContent<T>(OperationResult<T> result)
        where T : notnull =>
        result.IsOk ? TypedResults.NoContent() : Problem(result);

    /// <summary>A 400 validation problem for errors the endpoint found before calling a service.</summary>
    public static IResult ValidationProblem(IEnumerable<FieldError> errors) => TypedResults.ValidationProblem(Errors(errors));

    /// <summary>The problem response for a result that is not Ok.</summary>
    public static IResult Problem<T>(OperationResult<T> result)
        where T : notnull =>
        result.Status switch
        {
            OperationStatus.Invalid => TypedResults.ValidationProblem(Errors(result.Errors), title: result.Message),
            OperationStatus.NotFound => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: result.Message),
            OperationStatus.Conflict => TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: result.Message,
                extensions: ConflictExtensions(result)),
            _ => throw new ArgumentException("An Ok result is not a problem.", nameof(result)),
        };

    private static Dictionary<string, object?>? ConflictExtensions<T>(OperationResult<T> result)
        where T : notnull
    {
        var extensions = new Dictionary<string, object?>();
        if (result.CurrentStamp is { } stamp)
        {
            extensions[CurrentStampExtension] = stamp;
        }

        if (result.CurrentVersion is { } version)
        {
            extensions[CurrentVersionExtension] = version;
        }

        return extensions.Count == 0 ? null : extensions;
    }

    /// <summary>Errors grouped by path, in the order the service reported them.</summary>
    public static Dictionary<string, string[]> Errors(IEnumerable<FieldError> errors) =>
        errors
            .GroupBy(e => e.Path, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Message).ToArray(), StringComparer.Ordinal);
}
