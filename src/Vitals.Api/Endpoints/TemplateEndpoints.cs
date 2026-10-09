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

        templates.MapPost("/drafts", async (NewTemplateDraftRequest request, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Created(await service.CreateDraftTemplateAsync(request.ToNew(), cancellationToken), TemplateEditorResponse.From, t => $"/api/v1/templates/{t.Template.Id}/draft"))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateEditorResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .WithName("CreateTemplateDraft")
            .WithSummary("Creates a template that starts as a draft: nothing is published, so nobody can choose it until version 1 is. The draft holds the core fields and a Certificates and secrets section. The name is unique among active templates.");

        templates.MapGet("/{id:guid}/draft", async (Guid id, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.GetDraftAsync(id, cancellationToken), TemplateEditorResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateEditorResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetTemplateDraft")
            .WithSummary("What the template editor reads: the template, its draft (null when it has none) with the problems that keep it from being published, the version it starts from with that version's definition, and the fields published versions fixed.");

        templates.MapPut("/{id:guid}/draft", async (Guid id, SaveTemplateDraftRequest request, TemplateService service, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Ok(await service.SaveDraftAsync(id, request.ConcurrencyStamp, request.ToDefinition(), request.BaseVersion, cancellationToken), TemplateEditorResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateEditorResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("SaveTemplateDraft")
            .WithSummary("Saves the draft's whole definition as it is, problems and all; concurrencyStamp null starts a draft from baseVersion, the version the editor read. Someone else's save in between is a 409 carrying currentConcurrencyStamp, and nothing is written.");

        templates.MapDelete("/{id:guid}/draft", async (Guid id, Guid concurrencyStamp, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await service.DiscardDraftAsync(id, concurrencyStamp, cancellationToken)))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("DiscardTemplateDraft")
            .WithSummary("Discards the draft whose stamp is concurrencyStamp (audited, with what it held); a template never published goes with it. A 409 when someone saved the draft since.");

        templates.MapGet("/{id:guid}/draft/review", async (Guid id, TemplateReviewService reviews, CancellationToken cancellationToken) =>
                ApiResults.Ok(await reviews.ReviewAsync(id, cancellationToken), TemplateReviewResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateReviewResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ReviewTemplateDraft")
            .WithSummary("The publish review of a draft: what it changes compared with the version it started from, and what each change does to the records that use the template (values kept, fields taken over, values to fix afterwards); and the version published since the draft started, if any, with what bringing it in does.");

        templates.MapPost("/{id:guid}/draft/publish", async (Guid id, PublishTemplateDraftRequest request, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.PublishDraftAsync(id, request.ConcurrencyStamp, cancellationToken), TemplateResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("PublishTemplateDraft")
            .WithSummary("Publishes the draft as the template's next version and returns it; records stay on their versions until each one's editor accepts the update. A 400 lists the draft's problems; a 409 carries currentConcurrencyStamp when someone saved the draft since, or currentVersion when someone published a version since the draft started.");

        templates.MapPost("/{id:guid}/draft/bring-in", async (Guid id, BringInVersionRequest request, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.BringInVersionAsync(id, request.ConcurrencyStamp, request.Version, cancellationToken), TemplateEditorResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateEditorResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("BringVersionIntoTemplateDraft")
            .WithSummary("Brings the version published since the draft was started into the draft: their changes come in, and where both changed the same part (a label, a setting) the draft's stays. The draft then starts from that version. A 409 carries currentConcurrencyStamp when someone saved the draft since, or currentVersion when version isn't the newest.");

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
