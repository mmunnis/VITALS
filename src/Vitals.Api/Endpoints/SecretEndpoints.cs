using Microsoft.Net.Http.Headers;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Secrets;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Secret values (spec 4.7). The secret must already be in the record's saved document, as a secret field or an item of
/// a list of secrets; <c>valueId</c> is its <c>id</c>. Editors and administrators set, clear and reveal; readers can do
/// none of these. None of them changes the record's stamp, so an open edit still saves.
/// </summary>
public static class SecretEndpoints
{
    public static RouteGroupBuilder MapSecretEndpoints(this RouteGroupBuilder api)
    {
        var secret = api.MapGroup("/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}")
            .WithTags("Secrets")
            .RequireAuthorization(Policies.CanEdit);

        secret.MapPut("", async (Guid recordId, string fieldKey, Guid valueId, SetSecretValueRequest request, SecretValueService service, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await service.SetAsync(recordId, fieldKey, valueId, request.Value, cancellationToken)))
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("SetSecretValue")
            .WithSummary("Encrypts and stores the secret's value, replacing any it had. Save the record first: the secret must be in its saved document.");

        secret.MapDelete("", async (Guid recordId, string fieldKey, Guid valueId, SecretValueService service, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await service.ClearAsync(recordId, fieldKey, valueId, cancellationToken)))
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ClearSecretValue")
            .WithSummary("Deletes the secret's stored value. The secret itself stays in the record.");

        secret.MapPost("/reveal", async (Guid recordId, string fieldKey, Guid valueId, SecretValueService service, HttpResponse response, CancellationToken cancellationToken) =>
            {
                // Never kept by a browser or a proxy.
                response.Headers.CacheControl = "no-store";
                response.Headers[HeaderNames.Pragma] = "no-cache";
                return ApiResults.Ok(await service.RevealAsync(recordId, fieldKey, valueId, cancellationToken), RevealedSecretResponse.From);
            })
            .Produces<RevealedSecretResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("RevealSecretValue")
            .WithSummary("The secret's value. Every reveal is audited with who, when, the record and the secret. Archived records can still be revealed. A value that cannot be read (its key is no longer configured, or its stored bytes changed) answers 409; the reason is in the server's log.");

        return api;
    }
}
