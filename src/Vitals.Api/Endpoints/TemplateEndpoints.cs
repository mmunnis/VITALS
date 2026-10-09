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

        templates.MapGet("/register", async (TemplateService service, CancellationToken cancellationToken, bool includeArchived = false) =>
                TypedResults.Ok(TemplateRegisterResponse.From(await service.RegisterAsync(includeArchived, cancellationToken))))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateRegisterResponse>()
            .WithName("GetTemplateRegister")
            .WithSummary("The Templates register: each template's current version, who published it and when, and how many active records use each version; archived templates only when includeArchived is true.");

        templates.MapGet("/{id:guid}/records", async (
                Guid id,
                TemplateService service,
                CancellationToken cancellationToken,
                int? olderThan = null,
                int page = 1,
                int pageSize = 25) =>
                ApiResults.Ok(await service.RecordsAsync(id, olderThan, page, pageSize, cancellationToken), TemplateRecordsResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateRecordsResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListTemplateRecords")
            .WithSummary("The active records made with a template, oldest version first, then by name, a page at a time. olderThan keeps those on a version before it (the current version: the records still to update).");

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

        templates.MapPut("/{id:guid}/details", async (Guid id, ChangeTemplateDetailsRequest request, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ChangeDetailsAsync(id, request.ToChange(), cancellationToken), TemplateSummaryResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateSummaryResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ChangeTemplateDetails")
            .WithSummary("Changes a template's name and description at once: they aren't versioned. The name stays unique among active templates; an archived template is a 409.");

        templates.MapPost("/{id:guid}/restore", async (Guid id, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.RestoreAsync(id, cancellationToken), TemplateSummaryResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateSummaryResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("RestoreTemplate")
            .WithSummary("Restores an archived template, so it is offered for new records and can be changed again. A 409 when an active template has its name.");

        templates.MapDelete("/{id:guid}", async (Guid id, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ArchiveAsync(id, cancellationToken), TemplateSummaryResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateSummaryResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ArchiveTemplate")
            .WithSummary("Archives a template and returns it: it isn't offered for new records and can't be changed until it is restored. Records that use it keep working, on their versions.");

        return api;
    }
}
