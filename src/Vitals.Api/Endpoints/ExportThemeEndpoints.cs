using Microsoft.Net.Http.Headers;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Data.Settings;
using Vitals.Export;

namespace Vitals.Api.Endpoints;

/// <summary>
/// The export theme (sub-project 3 spec 3c, 4): everyone who can read reads it (the export dialog and the preview), and
/// Administrators change it on the Export theme page. A logo is uploaded first (one multipart part named <c>file</c>, a
/// PNG or JPEG of at most 1 MB and 2,000 pixels a side) and used by the next save that names it. Every export reads the
/// stored theme (<see cref="ForRendering"/>).
/// </summary>
public static class ExportThemeEndpoints
{
    public const string LogoTooLargeTitle = "The logo is larger than 1 MB. Save a smaller copy, about 600 px wide, and upload that.";

    public static RouteGroupBuilder MapExportThemeEndpoints(this RouteGroupBuilder api)
    {
        var theme = api.MapGroup("/settings/export-theme").WithTags("Settings");

        theme.MapGet("", async (ExportThemeService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(ExportThemeResponse.From(await service.GetAsync(cancellationToken))))
            .Produces<ExportThemeResponse>()
            .WithName("GetExportTheme")
            .WithSummary("The export theme with its version: organization, logo, accent, heading and body fonts, footer line and paper.");

        theme.MapPut("", async (UpdateExportThemeRequest request, ExportThemeService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.UpdateAsync(request.ToInput(), request.ExpectedVersion, cancellationToken), ExportThemeResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<ExportThemeResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateExportTheme")
            .WithSummary("Saves the whole export theme. The accent needs 4.5:1 or more contrast with white text; fonts are Barlow Condensed or Public Sans; paper is letter or a4. logoId keeps the current logo, uses the one just uploaded, or (null) removes it. expectedVersion must be the version read, or the save is a 409 carrying currentVersion.");

        theme.MapPut("/logo", async (IFormFile? file, HttpRequest request, ExportThemeService service, CancellationToken cancellationToken) =>
            {
                // As for attachments: a form that is more than a file is refused before anything is stored.
                if (request.Form.Count > AttachmentEndpoints.FormValueCountLimit || request.Form.Any(v => v.Value.Any(text => text?.Length > AttachmentEndpoints.FormValueLengthLimit)))
                {
                    return ApiResults.ValidationProblem([new FieldError("file", AttachmentEndpoints.ExtraValuesMessage)]);
                }

                await using var content = file?.OpenReadStream();
                return ApiResults.Ok(await service.UploadLogoAsync(file?.FileName, content, ExportLogos.Refusal, cancellationToken), ExportThemeLogoResponse.From);
            })
            .RequireAuthorization(Policies.CanAdminister)

            // UseVitalsAntiforgery has already checked the token, as for every PUT under /api/v1, before the form is read.
            .DisableAntiforgery()
            .WithMetadata(new BodySizeLimit(ThemeRules.MaxLogoBytes + StorageSetup.MultipartAllowanceBytes, LogoTooLargeTitle))
            .Produces<ExportThemeLogoResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .WithName("UploadExportThemeLogo")
            .WithSummary("Uploads a logo for the export theme: one multipart part named file, a PNG or JPEG of at most 1 MB and 2,000 pixels a side. It is used once a save names its id as logoId; an upload no save uses is deleted by the next save.");

        theme.MapGet("/logo", async (ExportThemeService service, HttpResponse response, CancellationToken cancellationToken) =>
            {
                var opened = await service.OpenLogoAsync(cancellationToken);
                if (!opened.IsOk)
                {
                    return ApiResults.Problem(opened);
                }

                var disposition = new ContentDispositionHeaderValue("inline");
                disposition.SetHttpFileName(opened.Value.Logo.FileName);
                response.Headers.ContentDisposition = disposition.ToString();
                response.Headers.XContentTypeOptions = "nosniff";
                response.Headers.ContentSecurityPolicy = AttachmentEndpoints.ContentSecurityPolicy;
                response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
                response.Headers.CacheControl = "no-store";
                return TypedResults.Stream(opened.Value.Content, opened.Value.Logo.ContentType);
            })
            .Produces<Stream>(StatusCodes.Status200OK, "image/png", "image/jpeg")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetExportThemeLogo")
            .WithSummary("The export theme's logo, inline. 404 when the theme has none.");

        return api;
    }

    /// <summary>The stored theme as the renderers take it: the logo with its bytes (left out when its file has gone), the paper as a size.</summary>
    public static ExportTheme ForRendering(LoadedExportTheme loaded)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        var theme = loaded.Theme;
        return new ExportTheme
        {
            OrganizationName = theme.OrganizationName,
            Logo = theme.Logo is { } logo && loaded.LogoContent is { } content ? new ExportLogo(content, logo.ContentType) : null,
            Accent = theme.Accent,
            HeadingFont = theme.HeadingFont,
            BodyFont = theme.BodyFont,
            FooterLine = theme.FooterLine,
            Paper = theme.Paper == ThemeRules.A4 ? PaperSize.A4 : PaperSize.Letter,
        };
    }
}
