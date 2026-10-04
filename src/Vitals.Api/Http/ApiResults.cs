using Microsoft.AspNetCore.Http.HttpResults;
using Vitals.Core.Fields;
using Vitals.Data;

namespace Vitals.Api.Http;

/// <summary>
/// Turns a service's <see cref="OperationResult{T}"/> into an HTTP response (spec 5):
/// <list type="bullet">
/// <item>Ok: 200 with the value, 201 with a Location (<see cref="Created{T}"/>) or 204 (<see cref="NoContent{T}"/>).</item>
/// <item>Invalid: 400 ValidationProblemDetails, <c>errors</c> keyed by each error's path exactly as the service gave it.</item>
/// <item>NotFound: 404 ProblemDetails whose title is the service's message.</item>
/// <item>Conflict: 409 ProblemDetails whose title is the service's message, plus <c>currentConcurrencyStamp</c> when the
/// conflict is a stale concurrency stamp, so the client can reload without guessing.</item>
/// </list>
/// These methods return <see cref="IResult"/>, which tells the OpenAPI document nothing. Every endpoint that uses them
/// must declare its responses itself: <c>Produces&lt;T&gt;(status)</c> for the success, <c>ProducesValidationProblem()</c>,
/// <c>ProducesProblem(404)</c> and <c>ProducesProblem(409)</c> for the problems it can answer (see <see cref="OpenApiSetup"/>,
/// which adds the ones every operation shares: 401, 403, 429 and the antiforgery 400).
/// </summary>
public static class ApiResults
{
    public const string CurrentStampExtension = "currentConcurrencyStamp";

    public static IResult Ok<T>(OperationResult<T> result)
        where T : notnull =>
        result.IsOk ? TypedResults.Ok(result.Value) : Problem(result);

    public static IResult Ok<T, TResponse>(OperationResult<T> result, Func<T, TResponse> map)
        where T : notnull =>
        result.IsOk ? TypedResults.Ok(map(result.Value)) : Problem(result);

    public static IResult Created<T>(OperationResult<T> result, Func<T, string> location)
        where T : notnull =>
        result.IsOk ? TypedResults.Created(location(result.Value), result.Value) : Problem(result);

    public static IResult NoContent<T>(OperationResult<T> result)
        where T : notnull =>
        result.IsOk ? TypedResults.NoContent() : Problem(result);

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
                extensions: result.CurrentStamp is { } stamp ? new Dictionary<string, object?> { [CurrentStampExtension] = stamp } : null),
            _ => throw new ArgumentException("An Ok result is not a problem.", nameof(result)),
        };

    /// <summary>Errors grouped by path, in the order the service reported them.</summary>
    public static Dictionary<string, string[]> Errors(IEnumerable<FieldError> errors) =>
        errors
            .GroupBy(e => e.Path, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Message).ToArray(), StringComparer.Ordinal);
}
