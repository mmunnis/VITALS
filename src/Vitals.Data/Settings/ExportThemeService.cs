using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;

namespace Vitals.Data.Settings;

/// <summary>The theme's logo as the API shows it. Its id is also the name of its file in the attachments store.</summary>
public sealed record ExportThemeLogo(Guid Id, string FileName, string ContentType, long SizeBytes, DateTime UploadedAt, string UploadedBy);

/// <summary>
/// The export theme (sub-project 3 spec 3c): the organization, the logo, the accent, the heading and body fonts, the
/// footer line and the paper (<c>letter</c> or <c>a4</c>). <see cref="Default"/> is Direction A with no organization, on
/// Letter paper.
/// </summary>
public sealed record ExportThemeValues(
    string? OrganizationName,
    ExportThemeLogo? Logo,
    string Accent,
    string HeadingFont,
    string BodyFont,
    string? FooterLine,
    string Paper)
{
    public static ExportThemeValues Default { get; } = new(null, null, ThemeRules.DefaultAccent, ThemeRules.BarlowCondensed, ThemeRules.PublicSans, null, ThemeRules.Letter);
}

/// <summary>The theme with its version. Send the version back when saving.</summary>
public sealed record ExportThemeSnapshot(ExportThemeValues Theme, long Version);

/// <summary>The theme with its logo's bytes, for the renderers. <see cref="LogoContent"/> is null when there is no logo or its file can't be read.</summary>
public sealed record LoadedExportTheme(ExportThemeValues Theme, byte[]? LogoContent);

/// <summary>The theme's logo with its content, open for reading. The caller disposes <see cref="Content"/>.</summary>
public sealed record ExportThemeLogoContent(ExportThemeLogo Logo, Stream Content);

/// <summary>
/// What an Administrator saves. <see cref="LogoId"/> is null for no logo, the current logo's id to keep it, or the id of
/// a logo uploaded since (<see cref="ExportThemeService.UploadLogoAsync"/>) to use that one.
/// </summary>
public sealed record ExportThemeInput(
    string? OrganizationName,
    Guid? LogoId,
    string? Accent,
    string? HeadingFont,
    string? BodyFont,
    string? FooterLine,
    string? Paper);

/// <summary>
/// The export theme, stored in AppSettings under <see cref="ThemeKey"/> as JSON, with a version in the Counters table like
/// the other settings (a save names the version it read; a stale one is a conflict). The logo is a file in the
/// attachments store that no record owns, named by the logo's id. An uploaded logo waits, in a row of its own
/// (<see cref="LogoUploadPrefix"/>, not audited), until a save uses it, as the Export theme page has it ("Save the theme to
/// use it"). A save clears every upload it saw: the logos it didn't use, and a logo it replaced or removed, are deleted
/// once the save is stored. The theme's own changes are audited as setting changes. A stored value that breaks the rules
/// (<see cref="ThemeRules"/>) falls back to its default when read.
/// </summary>
public sealed class ExportThemeService(VitalsDbContext db, IAttachmentStore store, TimeProvider clock, ICurrentUser user, ILogger<ExportThemeService> logger)
{
    public const string ThemeKey = "ExportTheme";

    /// <summary>The keys of uploaded logos waiting for a save: this prefix and the logo's id.</summary>
    public const string LogoUploadPrefix = "ExportThemeLogoUpload:";

    public const string NoLogoMessage = "There is no logo in the export theme.";

    public const string LogoMissingMessage = "The logo's file is missing from storage. Upload the logo again.";

    private const string ChangedMessage = "Someone else changed the export theme. Reload it and try again.";

    private const string FilePath = "file";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>True for the key of a logo waiting for a save: such rows are not audited (the save that uses one is).</summary>
    public static bool IsUploadKey(string? key) => key is not null && key.StartsWith(LogoUploadPrefix, StringComparison.Ordinal);

    public async Task<ExportThemeSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        // The version is read first: if a save lands in between, the next save is refused instead of overwriting it.
        var version = await Versions.ReadAsync(db, Versions.ExportTheme, cancellationToken);
        return new ExportThemeSnapshot(Values(await ReadAsync<StoredTheme>(ThemeKey, cancellationToken)), version);
    }

    /// <summary>The theme with its logo's bytes. A logo whose file can't be read is logged and left out: exports go on without it.</summary>
    public async Task<LoadedExportTheme> LoadAsync(CancellationToken cancellationToken = default)
    {
        var theme = await WithOrganizationAsync(Values(await ReadAsync<StoredTheme>(ThemeKey, cancellationToken)), cancellationToken);
        if (theme.Logo is not { } logo)
        {
            return new LoadedExportTheme(theme, null);
        }

        var content = await ContentAsync(logo, cancellationToken);
        return new LoadedExportTheme(content is null ? theme with { Logo = null } : theme, content);
    }

    /// <summary>The logos whose files are kept: the theme's, and those uploaded and waiting for a save.</summary>
    public async Task<IReadOnlyList<ExportThemeLogo>> StoredLogosAsync(CancellationToken cancellationToken = default)
    {
        var current = Values(await ReadAsync<StoredTheme>(ThemeKey, cancellationToken)).Logo;
        var uploads = await db.AppSettings.AsNoTracking().Where(s => s.Key.StartsWith(LogoUploadPrefix)).Select(s => s.Value).ToListAsync(cancellationToken);
        return [.. uploads.Select(value => Parse<StoredLogo>(value)?.ToLogo()).Prepend(current).OfType<ExportThemeLogo>().DistinctBy(l => l.Id)];
    }

    /// <summary>The current logo, open for reading, or NotFound (logged when the theme has a logo whose file has gone).</summary>
    public async Task<OperationResult<ExportThemeLogoContent>> OpenLogoAsync(CancellationToken cancellationToken = default)
    {
        if (Values(await ReadAsync<StoredTheme>(ThemeKey, cancellationToken)).Logo is not { } logo)
        {
            return OperationResult<ExportThemeLogoContent>.NotFound(NoLogoMessage);
        }

        if (await OpenAsync(logo, cancellationToken) is not { } content)
        {
            return OperationResult<ExportThemeLogoContent>.NotFound(LogoMissingMessage);
        }

        return OperationResult<ExportThemeLogoContent>.Ok(new ExportThemeLogoContent(logo, content));
    }

    /// <summary>
    /// Keeps a logo for the next save: a PNG or JPEG (by its name and its content) of at most
    /// <see cref="ThemeRules.MaxLogoBytes"/>, that <paramref name="pictureCheck"/> (given its bytes and content type) has
    /// no refusal for.
    /// </summary>
    public async Task<OperationResult<ExportThemeLogo>> UploadLogoAsync(string? fileName, Stream? content, Func<byte[], string, string?>? pictureCheck = null, CancellationToken cancellationToken = default)
    {
        if (content is null)
        {
            return OperationResult<ExportThemeLogo>.Invalid(FilePath, "Choose a PNG or JPEG file.");
        }

        if (FileTypes.CleanFileName(fileName) is not { } name)
        {
            return OperationResult<ExportThemeLogo>.Invalid(FilePath, "The file needs a name.");
        }

        var extension = FileTypes.ExtensionOf(name);
        if (!ThemeRules.LogoExtensions.Contains(extension, StringComparer.Ordinal) || FileTypes.Find(extension) is not { } type)
        {
            return OperationResult<ExportThemeLogo>.Invalid(FilePath, extension is "svg" or "svgz"
                ? $"{name} is an SVG, and exports never embed SVG. Save it as a PNG (about 600 px wide) and upload that."
                : $"{name} isn't a PNG or JPEG. Save it as PNG or JPEG and upload that.");
        }

        if (await store.SaveAsync(content, ThemeRules.MaxLogoBytes, cancellationToken) is not { } saved)
        {
            return OperationResult<ExportThemeLogo>.Invalid(FilePath, "The logo is larger than 1 MB. Save a smaller copy, about 600 px wide, and upload that.");
        }

        // From here on the file is stored: whatever goes wrong, it must not stay there unrecorded.
        StoredLogo upload;
        try
        {
            if (await RefusalAsync(saved, type, name, pictureCheck, cancellationToken) is { } refusal)
            {
                await DeleteQuietlyAsync(saved.StoragePath);
                return OperationResult<ExportThemeLogo>.Invalid(FilePath, refusal);
            }

            upload = new StoredLogo
            {
                Id = Guid.ParseExact(saved.StoragePath, "N"),
                FileName = name,
                ContentType = type.ContentType,
                SizeBytes = saved.SizeBytes,
                UploadedAt = clock.GetUtcNow().UtcDateTime,
                UploadedBy = UserStamp.Name(user),
            };
            db.AppSettings.Add(new AppSettingEntity { Key = LogoUploadPrefix + upload.Id.ToString("N"), Value = JsonSerializer.Serialize(upload, Json) });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await DeleteQuietlyAsync(saved.StoragePath);
            throw;
        }

        return OperationResult<ExportThemeLogo>.Ok(upload.ToLogo()!);
    }

    /// <summary>
    /// Checks and stores the whole theme. <paramref name="expectedVersion"/> is the version the Administrator edited; if the
    /// theme changed since, the result is Conflict and nothing is written.
    /// </summary>
    public async Task<OperationResult<ExportThemeSnapshot>> UpdateAsync(ExportThemeInput input, long expectedVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new List<FieldError>();
        var organization = Line(input.OrganizationName, "organizationName", ThemeRules.MaxOrganizationLength, errors);
        var footer = Line(input.FooterLine, "footerLine", ThemeRules.MaxFooterLength, errors);
        var accent = input.Accent?.Trim().ToUpperInvariant();
        if (!ThemeRules.IsColour(accent))
        {
            errors.Add(new FieldError("accent", "Use # and six hex digits, for example #1D4E89."));
        }
        else if (ThemeRules.ContrastWithWhite(accent) is { } ratio && ratio < ThemeRules.MinContrast)
        {
            errors.Add(new FieldError("accent", $"White text on {accent} is {ThemeRules.RatioText(ratio)}. It needs 4.5:1 or more; pick a darker colour."));
        }

        var heading = Font(input.HeadingFont, "headingFont", errors);
        var body = Font(input.BodyFont, "bodyFont", errors);
        var paper = input.Paper?.Trim().ToLowerInvariant();
        if (paper is null || !ThemeRules.Papers.Contains(paper, StringComparer.Ordinal))
        {
            errors.Add(new FieldError("paper", "Choose letter or a4."));
        }

        var current = Values(await ReadAsync<StoredTheme>(ThemeKey, cancellationToken)).Logo;
        var uploads = await db.AppSettings.Where(s => s.Key.StartsWith(LogoUploadPrefix)).ToListAsync(cancellationToken);
        var waiting = uploads.Select(row => Parse<StoredLogo>(row.Value)?.ToLogo()).OfType<ExportThemeLogo>().ToList();
        ExportThemeLogo? logo = null;
        if (input.LogoId is { } logoId)
        {
            logo = current?.Id == logoId ? current : waiting.FirstOrDefault(w => w.Id == logoId);
            if (logo is null)
            {
                errors.Add(new FieldError("logoId", "This logo is no longer waiting to be saved. Upload it again."));
            }
        }

        if (errors.Count > 0)
        {
            return OperationResult<ExportThemeSnapshot>.Invalid(errors);
        }

        if (await Versions.CheckAsync(db, Versions.ExportTheme, expectedVersion, cancellationToken) is not { } counter)
        {
            return OperationResult<ExportThemeSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.ExportTheme, cancellationToken));
        }

        await UpsertAsync(ThemeKey, new StoredTheme
        {
            OrganizationName = organization,
            Accent = accent,
            HeadingFont = heading,
            BodyFont = body,
            FooterLine = footer,
            Paper = paper,
            Logo = logo is null ? null : StoredLogo.From(logo),
        }, cancellationToken);

        // Every upload this save saw is settled by it; one made since waits for the next save.
        db.AppSettings.RemoveRange(uploads);
        Versions.Bump(db, counter);
        if (!await Versions.SaveAsync(db, Versions.ExportTheme, expectedVersion, cancellationToken))
        {
            return OperationResult<ExportThemeSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.ExportTheme, cancellationToken));
        }

        // Stored: the files nothing points at any more go (a logo replaced or removed, the uploads this save didn't use).
        foreach (var unused in waiting.Append(current).OfType<ExportThemeLogo>().Where(l => l.Id != logo?.Id).DistinctBy(l => l.Id))
        {
            await DeleteUnusedAsync(unused, cancellationToken);
        }

        return OperationResult<ExportThemeSnapshot>.Ok(await GetAsync(cancellationToken));
    }

    /// <summary>
    /// For the renderers: a theme without an organization of its own takes the organization's name from Settings (the
    /// admin screens spec, 3.4). The theme as read and saved keeps its own (none), so a change in Settings still applies.
    /// </summary>
    private async Task<ExportThemeValues> WithOrganizationAsync(ExportThemeValues theme, CancellationToken cancellationToken) =>
        theme.OrganizationName is null ? theme with { OrganizationName = await SettingsService.OrganizationNameAsync(db, cancellationToken) } : theme;

    /// <summary>The theme a stored value holds, each part that breaks the rules (or is missing) as its default.</summary>
    private static ExportThemeValues Values(StoredTheme? stored)
    {
        var defaults = ExportThemeValues.Default;
        if (stored is null)
        {
            return defaults;
        }

        static string? OneLine(string? text, int max) =>
            string.IsNullOrWhiteSpace(text) || text.Trim().Length > max || !ThemeRules.IsOneLine(text) ? null : text.Trim();

        var accent = stored.Accent?.ToUpperInvariant();
        return new ExportThemeValues(
            OneLine(stored.OrganizationName, ThemeRules.MaxOrganizationLength),
            stored.Logo?.ToLogo(),
            ThemeRules.IsColour(accent) && ThemeRules.ContrastWithWhite(accent) >= ThemeRules.MinContrast ? accent! : defaults.Accent,
            ThemeRules.Fonts.Contains(stored.HeadingFont ?? string.Empty, StringComparer.Ordinal) ? stored.HeadingFont! : defaults.HeadingFont,
            ThemeRules.Fonts.Contains(stored.BodyFont ?? string.Empty, StringComparer.Ordinal) ? stored.BodyFont! : defaults.BodyFont,
            OneLine(stored.FooterLine, ThemeRules.MaxFooterLength),
            ThemeRules.Papers.Contains(stored.Paper ?? string.Empty, StringComparer.Ordinal) ? stored.Paper! : defaults.Paper);
    }

    private static string? Line(string? text, string path, int max, List<FieldError> errors)
    {
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (!ThemeRules.IsOneLine(trimmed))
        {
            errors.Add(new FieldError(path, "Use one line of plain text, without line breaks or invisible characters."));
        }
        else if (trimmed.Length > max)
        {
            errors.Add(new FieldError(path, $"Use at most {max} characters."));
        }

        return trimmed;
    }

    private static string? Font(string? font, string path, List<FieldError> errors)
    {
        var match = ThemeRules.Fonts.FirstOrDefault(f => string.Equals(f, font?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            errors.Add(new FieldError(path, $"Choose {string.Join(" or ", ThemeRules.Fonts)}."));
        }

        return match;
    }

    /// <summary>Why a stored upload can't be a logo, or null.</summary>
    private async Task<string?> RefusalAsync(StoredFile saved, FileType type, string name, Func<byte[], string, string?>? pictureCheck, CancellationToken cancellationToken)
    {
        if (saved.SizeBytes == 0)
        {
            return "The file is empty.";
        }

        await using var content = await store.OpenReadAsync(saved.StoragePath, cancellationToken) ?? throw new IOException("A file that was just stored could not be read back.");
        if (!type.Matches(content))
        {
            return $"{name}'s content isn't a {(type.ContentType == "image/png" ? "PNG" : "JPEG")} image.";
        }

        if (pictureCheck is null)
        {
            return null;
        }

        using var copy = new MemoryStream();
        content.Position = 0;
        await content.CopyToAsync(copy, cancellationToken);
        return pictureCheck(copy.ToArray(), type.ContentType);
    }

    /// <summary>The logo's file, open for reading, or null (logged) when it is missing or can't be opened.</summary>
    private async Task<Stream?> OpenAsync(ExportThemeLogo logo, CancellationToken cancellationToken)
    {
        try
        {
            if (await store.OpenReadAsync(logo.Id.ToString("N"), cancellationToken) is { } stream)
            {
                return stream;
            }

            logger.LogError("The export theme's logo file {LogoId} is missing from storage; exports are made without it.", logo.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "The export theme's logo file {LogoId} could not be read; exports are made without it.", logo.Id);
        }

        return null;
    }

    /// <summary>A logo's bytes, or null (logged) when its file can't be read or isn't the size it was saved at.</summary>
    private async Task<byte[]?> ContentAsync(ExportThemeLogo logo, CancellationToken cancellationToken)
    {
        await using var stream = await OpenAsync(logo, cancellationToken);
        if (stream is null)
        {
            return null;
        }

        try
        {
            if (stream.Length != logo.SizeBytes)
            {
                logger.LogError("The export theme's logo file {LogoId} is not the size it was saved at; exports are made without it.", logo.Id);
                return null;
            }

            var content = new byte[logo.SizeBytes];
            await stream.ReadExactlyAsync(content, cancellationToken);
            return content;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "The export theme's logo file {LogoId} could not be read; exports are made without it.", logo.Id);
            return null;
        }
    }

    private async Task<T?> ReadAsync<T>(string key, CancellationToken cancellationToken)
        where T : class =>
        Parse<T>(await db.AppSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken));

    private static T? Parse<T>(string? json)
        where T : class
    {
        if (json is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task UpsertAsync<T>(string key, T value, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(value, Json);
        var row = await db.AppSettings.FindAsync([key], cancellationToken);
        if (row is null)
        {
            db.AppSettings.Add(new AppSettingEntity { Key = key, Value = json });
        }
        else
        {
            row.Value = json;
        }
    }

    /// <summary>
    /// Deletes the file of a logo nothing uses any more, unless an attachment has that name in storage (a stored theme
    /// edited by hand must not be able to delete a record's file).
    /// </summary>
    private async Task DeleteUnusedAsync(ExportThemeLogo logo, CancellationToken cancellationToken)
    {
        var path = logo.Id.ToString("N");
        if (await db.Attachments.AnyAsync(a => a.StoragePath == path, cancellationToken))
        {
            logger.LogWarning("The export theme named attachment file {StoragePath} as a logo; it was not deleted.", path);
            return;
        }

        await DeleteQuietlyAsync(path);
    }

    /// <summary>Removes a file nothing points at. A failure is logged: the save or refusal it follows is the answer.</summary>
    private async Task DeleteQuietlyAsync(string storagePath)
    {
        try
        {
            await store.DeleteAsync(storagePath, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The unused logo file {StoragePath} could not be deleted.", storagePath);
        }
    }

    /// <summary>The theme as stored. Every member may be missing or wrong in a stored value; <see cref="Values"/> decides.</summary>
    private sealed class StoredTheme
    {
        public string? OrganizationName { get; set; }

        public string? Accent { get; set; }

        public string? HeadingFont { get; set; }

        public string? BodyFont { get; set; }

        public string? FooterLine { get; set; }

        public string? Paper { get; set; }

        public StoredLogo? Logo { get; set; }
    }

    /// <summary>A logo as stored: its file in the attachments store is named by its id.</summary>
    private sealed class StoredLogo
    {
        public Guid Id { get; set; }

        public string? FileName { get; set; }

        public string? ContentType { get; set; }

        public long SizeBytes { get; set; }

        public DateTime UploadedAt { get; set; }

        public string? UploadedBy { get; set; }

        public static StoredLogo From(ExportThemeLogo logo) => new()
        {
            Id = logo.Id,
            FileName = logo.FileName,
            ContentType = logo.ContentType,
            SizeBytes = logo.SizeBytes,
            UploadedAt = logo.UploadedAt,
            UploadedBy = logo.UploadedBy,
        };

        /// <summary>The logo, or null when what is stored can't be one (a PNG or JPEG with a clean name, within the size).</summary>
        public ExportThemeLogo? ToLogo() =>
            Id != Guid.Empty && FileName is { Length: > 0 } && FileTypes.CleanFileName(FileName) == FileName
            && ContentType is "image/png" or "image/jpeg" && SizeBytes is > 0 and <= ThemeRules.MaxLogoBytes
                ? new ExportThemeLogo(Id, FileName, ContentType, SizeBytes, UploadedAt, string.IsNullOrWhiteSpace(UploadedBy) ? UserStamp.Unknown : UploadedBy)
                : null;
    }
}
