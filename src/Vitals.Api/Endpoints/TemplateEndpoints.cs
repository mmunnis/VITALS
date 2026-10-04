using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Templates;

namespace Vitals.Api.Endpoints;

/// <summary>Templates and their immutable versions (spec 4.2, 5). Everyone reads them; administrators change them.</summary>
public static class TemplateEndpoints
{
    public static RouteGroupBuilder MapTemplateEndpoints(this RouteGroupBuilder api)
    {
        var templates = api.MapGroup("/templates").WithTags("Templates");

        templates.MapGet("", async (TemplateService service, CancellationToken cancellationToken, bool includeArchived = false) =>
                TypedResults.Ok((await service.ListAsync(includeArchived, cancellationToken)).Select(TemplateSummaryResponse.From).ToList()))
            .Produces<List<TemplateSummaryResponse>>()
            .WithName("ListTemplates")
            .WithSummary("Lists templates by name. Archived templates are left out unless includeArchived is true.");

        templates.MapGet("/{id:guid}", async (Guid id, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.GetAsync(id, cancellationToken), TemplateResponse.From))
            .Produces<TemplateResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetTemplate")
            .WithSummary("A template with the definition of its current version.");

        templates.MapGet("/{id:guid}/versions/{version:int}", async (Guid id, int version, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.GetVersionAsync(id, version, cancellationToken), TemplateVersionResponse.From))
            .Produces<TemplateVersionResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetTemplateVersion")
            .WithSummary("One version of a template's definition, as records on that version use it.");

        templates.MapPost("", async (CreateTemplateRequest request, TemplateService service, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Created(await service.CreateAsync(request.ToNewTemplate(), cancellationToken), TemplateResponse.From, t => $"/api/v1/templates/{t.Id}"))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateTemplate")
            .WithSummary("Creates a template and its version 1.");

        templates.MapPut("/{id:guid}", async (Guid id, UpdateTemplateRequest request, TemplateService service, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Ok(await service.SaveNewVersionAsync(id, request.ExpectedVersion, request.ToDefinition(), cancellationToken), TemplateResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateTemplate")
            .WithSummary("Saves the definition as the template's next version. expectedVersion must be the current version, or the save is a 409 carrying currentVersion.");

        templates.MapDelete("/{id:guid}", async (Guid id, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ArchiveAsync(id, cancellationToken), TemplateSummaryResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateSummaryResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ArchiveTemplate")
            .WithSummary("Archives a template that no active record uses, and returns it. Records that already follow it keep working.");

        return api;
    }
}
