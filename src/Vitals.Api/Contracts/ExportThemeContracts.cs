using Vitals.Data.Settings;

namespace Vitals.Api.Contracts;

/// <param name="Id">Send it back as <c>logoId</c> to keep this logo.</param>
public sealed record ExportThemeLogoResponse(Guid Id, string FileName, string ContentType, long SizeBytes, DateTime UploadedAt, string UploadedBy)
{
    public static ExportThemeLogoResponse From(ExportThemeLogo logo) => new(logo.Id, logo.FileName, logo.ContentType, logo.SizeBytes, logo.UploadedAt, logo.UploadedBy);
}

/// <summary>The export theme (sub-project 3 spec 3c) with its version: how exported HTML, PDF and Word files look.</summary>
/// <param name="OrganizationName">In the header of every page, beside the logo. Null when none is set.</param>
/// <param name="Logo">The logo in the running head (PNG or JPEG), or null. The image is at GET settings/export-theme/logo.</param>
/// <param name="Accent">The fill behind white text, #RRGGBB, with 4.5:1 or more contrast.</param>
/// <param name="HeadingFont">Barlow Condensed or Public Sans.</param>
/// <param name="BodyFont">Barlow Condensed or Public Sans.</param>
/// <param name="FooterLine">At the foot of every page, after the export date. Null when none is set.</param>
/// <param name="Paper">letter or a4.</param>
/// <param name="Version">Send it back when saving.</param>
public sealed record ExportThemeResponse(
    string? OrganizationName,
    ExportThemeLogoResponse? Logo,
    string Accent,
    string HeadingFont,
    string BodyFont,
    string? FooterLine,
    string Paper,
    long Version)
{
    public static ExportThemeResponse From(ExportThemeSnapshot snapshot)
    {
        var theme = snapshot.Theme;
        return new(theme.OrganizationName, theme.Logo is { } logo ? ExportThemeLogoResponse.From(logo) : null, theme.Accent, theme.HeadingFont, theme.BodyFont, theme.FooterLine, theme.Paper, snapshot.Version);
    }
}

/// <summary>
/// The whole theme, with the version the Administrator read. Errors are keyed by these property names. Empty text means
/// none (no organization, no footer line).
/// </summary>
public sealed record UpdateExportThemeRequest
{
    /// <summary>At most 80 characters, one line.</summary>
    public string? OrganizationName { get; init; }

    /// <summary>Null for no logo; the current logo's id to keep it; the id PUT settings/export-theme/logo gave to use that one.</summary>
    public Guid? LogoId { get; init; }

    /// <summary>#RRGGBB that white text has 4.5:1 or more contrast on.</summary>
    public string? Accent { get; init; }

    /// <summary>Barlow Condensed or Public Sans.</summary>
    public string? HeadingFont { get; init; }

    /// <summary>Barlow Condensed or Public Sans.</summary>
    public string? BodyFont { get; init; }

    /// <summary>At most 120 characters, one line.</summary>
    public string? FooterLine { get; init; }

    /// <summary>letter or a4.</summary>
    public string? Paper { get; init; }

    public required long ExpectedVersion { get; init; }

    public ExportThemeInput ToInput() => new(OrganizationName, LogoId, Accent, HeadingFont, BodyFont, FooterLine, Paper);
}
