using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Fields;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Settings;

/// <summary>The export theme (sub-project 3 spec 3c and 7a): stored in AppSettings, the logo in the attachments store.</summary>
public sealed class ExportThemeServiceTests : IDisposable
{
    /// <summary>A PNG's signature and the start of its header: enough for the signature check.</summary>
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 0x4A, 0x46, 0x49, 0x46];

    private static readonly ExportThemeInput Riverton = new("  Riverton County IT ", null, "#17406e", "Barlow Condensed", "public sans", "Riverton County IT · Internal use", "A4");

    private readonly TestDatabase _database = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"vitals-theme-test-{Guid.CreateVersion7():N}");
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));
    private readonly TestUser _user = new("Marcus Lee");
    private readonly TestLogger<ExportThemeService> _log = new();

    public void Dispose()
    {
        _database.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private VitalsDbContext Context() => _database.CreateContext(new AuditInterceptor(_user, _clock));

    private ExportThemeService Service(VitalsDbContext db) =>
        new(db, new DatabaseAttachmentStore(db), _clock, _user, _log);

    private async Task<T> RunAsync<T>(Func<ExportThemeService, Task<T>> action)
    {
        await using var db = Context();
        return await action(Service(db));
    }

    /// <summary>The names of the stored files (a file's chunks share its name).</summary>
    private string[] Files()
    {
        using var db = _database.CreateContext();
        return [.. db.AttachmentChunks.Select(c => c.FileId).Distinct().AsEnumerable().Select(id => id.ToString("N"))];
    }

    private void DeleteFile(string name)
    {
        using var db = _database.CreateContext();
        db.AttachmentChunks.Where(c => c.FileId == Guid.ParseExact(name, "N")).ExecuteDelete();
    }

    private async Task<ExportThemeLogo> UploadAsync(string name = "riverton-county-logo.png", byte[]? content = null)
    {
        var uploaded = await RunAsync(s => s.UploadLogoAsync(name, new MemoryStream(content ?? Png)));
        Assert.True(uploaded.IsOk, string.Join(" ", uploaded.Errors.Select(e => e.Message)));
        return uploaded.Value;
    }

    private async Task<ExportThemeSnapshot> SaveAsync(ExportThemeInput input, long version = 0)
    {
        var saved = await RunAsync(s => s.UpdateAsync(input, version));
        Assert.True(saved.IsOk, string.Join(" ", saved.Errors.Select(e => $"{e.Path}: {e.Message}")) + saved.Message);
        return saved.Value;
    }

    [Fact]
    public async Task Without_a_saved_theme_exports_use_direction_a_on_letter_paper()
    {
        var snapshot = await RunAsync(s => s.GetAsync());
        var loaded = await RunAsync(s => s.LoadAsync());

        Assert.Equal(new ExportThemeSnapshot(new ExportThemeValues(null, null, "#111B27", "Barlow Condensed", "Public Sans", null, "letter"), 0), snapshot);
        Assert.Equal((ExportThemeValues.Default, null), (loaded.Theme, loaded.LogoContent));
        Assert.Equal(ExportThemeService.NoLogoMessage, await RunAsync(async s => (await s.OpenLogoAsync()).Message));
    }

    [Fact]
    public async Task A_save_is_stored_as_json_tidied_versioned_and_audited_as_a_setting()
    {
        var saved = await SaveAsync(Riverton);

        Assert.Equal(new ExportThemeSnapshot(new ExportThemeValues("Riverton County IT", null, "#17406E", "Barlow Condensed", "Public Sans", "Riverton County IT · Internal use", "a4"), 1), saved);
        Assert.Equal(saved, await RunAsync(s => s.GetAsync()));
        await using var db = Context();
        var row = await db.AppSettings.SingleAsync(s => s.Key == ExportThemeService.ThemeKey);
        var stored = JsonNode.Parse("""{"organizationName":"Riverton County IT","accent":"#17406E","headingFont":"Barlow Condensed","bodyFont":"Public Sans","footerLine":"Riverton County IT · Internal use","paper":"a4","logo":null}""");
        Assert.True(JsonNode.DeepEquals(stored, JsonNode.Parse(row.Value)), row.Value);
        var audit = await db.AuditEvents.SingleAsync(e => e.EntityType == AuditEntityTypes.Setting && e.EntityId == ExportThemeService.ThemeKey);
        Assert.Equal((AuditAction.Create, "Marcus Lee"), (audit.Action, audit.UserName));
    }

    public static TheoryData<ExportThemeInput, string, string> BadThemes() => new()
    {
        { Riverton with { OrganizationName = new string('x', 81) }, "organizationName", "Use at most 80 characters." },
        { Riverton with { OrganizationName = "Riverton\nCounty" }, "organizationName", "Use one line of plain text, without line breaks or invisible characters." },
        { Riverton with { FooterLine = "Internal \u202Eesu" }, "footerLine", "Use one line of plain text, without line breaks or invisible characters." },
        { Riverton with { FooterLine = new string('x', 121) }, "footerLine", "Use at most 120 characters." },
        { Riverton with { Accent = null }, "accent", "Use # and six hex digits, for example #1D4E89." },
        { Riverton with { Accent = "#111B27; } body { display: none }" }, "accent", "Use # and six hex digits, for example #1D4E89." },
        { Riverton with { Accent = "#F2A900" }, "accent", "White text on #F2A900 is 2.0:1. It needs 4.5:1 or more; pick a darker colour." },
        { Riverton with { HeadingFont = "Comic Sans MS" }, "headingFont", "Choose Barlow Condensed or Public Sans." },
        { Riverton with { BodyFont = null }, "bodyFont", "Choose Barlow Condensed or Public Sans." },
        { Riverton with { Paper = "legal" }, "paper", "Choose letter or a4." },
        { Riverton with { LogoId = Guid.CreateVersion7() }, "logoId", "This logo is no longer waiting to be saved. Upload it again." },
    };

    [Theory]
    [MemberData(nameof(BadThemes))]
    public async Task A_theme_that_breaks_a_rule_is_refused_at_the_field(ExportThemeInput input, string path, string message)
    {
        var result = await RunAsync(s => s.UpdateAsync(input, 0));

        Assert.Equal(new FieldError(path, message), Assert.Single(result.Errors));
        await using var db = Context();
        Assert.Empty(await db.AppSettings.ToListAsync());
    }

    [Fact]
    public async Task A_save_from_an_old_version_is_a_conflict_and_changes_nothing()
    {
        await SaveAsync(Riverton);

        var stale = await RunAsync(s => s.UpdateAsync(Riverton with { Accent = "#1D4E89" }, 0));

        Assert.Equal((OperationStatus.Conflict, 1L), (stale.Status, stale.CurrentVersion));
        Assert.Equal("#17406E", (await RunAsync(s => s.GetAsync())).Theme.Accent);
    }

    [Fact]
    public async Task An_uploaded_logo_waits_for_a_save_then_is_the_themes()
    {
        var logo = await UploadAsync();

        Assert.Equal(new ExportThemeLogo(logo.Id, "riverton-county-logo.png", "image/png", 16, TestData.Now, "Marcus Lee"), logo);
        Assert.Null((await RunAsync(s => s.GetAsync())).Theme.Logo);
        Assert.Single(Files());

        var saved = await SaveAsync(Riverton with { LogoId = logo.Id });
        var loaded = await RunAsync(s => s.LoadAsync());

        Assert.Equal(logo, saved.Theme.Logo);
        Assert.Equal(Png, loaded.LogoContent);
        // The stored file is read through the service's context, so while that is open (as a request's is).
        var opened = await RunAsync(async s =>
        {
            await using var content = (await s.OpenLogoAsync()).Value!.Content;
            using var copy = new MemoryStream();
            await content.CopyToAsync(copy);
            return copy.ToArray();
        });
        Assert.Equal(Png, opened);

        await using var db = Context();
        Assert.False(await db.AppSettings.AnyAsync(s => s.Key.StartsWith(ExportThemeService.LogoUploadPrefix)));
        Assert.Equal(logo, (await SaveAsync(Riverton with { LogoId = logo.Id, FooterLine = null }, 1)).Theme.Logo);
        Assert.Equal(logo.Id.ToString("N"), Assert.Single(Files()));
    }

    [Fact]
    public async Task A_save_deletes_the_logo_it_replaces_and_the_uploads_it_did_not_use()
    {
        var first = await UploadAsync();
        await SaveAsync(Riverton with { LogoId = first.Id });

        var second = await UploadAsync("riverton.jpg", Jpeg);
        var third = await UploadAsync("riverton.jpeg", Jpeg);
        Assert.Equal(3, Files().Length);

        var saved = await SaveAsync(Riverton with { LogoId = third.Id }, 1);

        Assert.Equal(third.Id.ToString("N"), Assert.Single(Files()));
        Assert.Equal((third.Id, "riverton.jpeg", "image/jpeg"), (saved.Theme.Logo!.Id, saved.Theme.Logo.FileName, saved.Theme.Logo.ContentType));
        Assert.Equal("This logo is no longer waiting to be saved. Upload it again.", Assert.Single((await RunAsync(s => s.UpdateAsync(Riverton with { LogoId = second.Id }, 2))).Errors).Message);

        await UploadAsync();
        await SaveAsync(Riverton with { LogoId = null }, 2);
        Assert.Empty(Files());
        Assert.Null((await RunAsync(s => s.LoadAsync())).Theme.Logo);
    }

    [Fact]
    public async Task An_upload_is_not_audited_and_the_save_that_uses_it_records_the_logo_but_not_its_storage()
    {
        var logo = await UploadAsync();
        await SaveAsync(Riverton with { LogoId = logo.Id });

        await using var db = Context();
        var events = await db.AuditEvents.Where(e => e.EntityType == AuditEntityTypes.Setting).ToListAsync();
        var theme = Assert.Single(events);
        Assert.Equal(ExportThemeService.ThemeKey, theme.EntityId);
        var stored = JsonNode.Parse(theme.Changes)!["value"]!["new"]!.GetValue<string>();
        Assert.Contains(logo.Id.ToString(), stored, StringComparison.Ordinal);
        Assert.DoesNotContain("storagePath", stored, StringComparison.Ordinal);
        Assert.DoesNotContain("sha256", stored, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_stored_theme_never_deletes_an_attachments_file()
    {
        string path;
        await using (var db = Context())
        {
            path = (await new DatabaseAttachmentStore(db).SaveAsync(new MemoryStream(Png), Png.Length))!.StoragePath;
            var template = TestData.Template();
            db.Templates.Add(template);
            db.TemplateVersions.Add(TestData.Version(template));
            var system = TestData.System(template);
            db.Records.Add(system);
            db.Attachments.Add(new AttachmentEntity { RecordId = system.Id, FileName = "diagram.png", ContentType = "image/png", SizeBytes = Png.Length, Sha256 = "x", StoragePath = path, UploadedAt = TestData.Now, UploadedBy = "Test" });
            db.AppSettings.Add(new AppSettingEntity
            {
                Key = ExportThemeService.ThemeKey,
                Value = new JsonObject { ["accent"] = "#111B27", ["logo"] = new JsonObject { ["id"] = Guid.ParseExact(path, "N"), ["fileName"] = "diagram.png", ["contentType"] = "image/png", ["sizeBytes"] = Png.Length } }.ToJsonString(),
            });
            await db.SaveChangesAsync();
        }

        await SaveAsync(Riverton with { LogoId = null });

        Assert.Equal(path, Assert.Single(Files()));
        Assert.Contains(_log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("was not deleted", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("riverton-logo.svg", "<svg/>", "riverton-logo.svg is an SVG, and exports never embed SVG. Save it as a PNG (about 600 px wide) and upload that.")]
    [InlineData("riverton.gif", "GIF89a", "riverton.gif isn't a PNG or JPEG. Save it as PNG or JPEG and upload that.")]
    [InlineData("riverton.png", "", "The file is empty.")]
    [InlineData("riverton.png", "GIF89a", "riverton.png's content isn't a PNG image.")]
    [InlineData("riverton.jpg", "GIF89a", "riverton.jpg's content isn't a JPEG image.")]
    [InlineData(" ", "x", "The file needs a name.")]
    public async Task Only_a_png_or_jpeg_is_a_logo_and_nothing_refused_is_kept(string name, string content, string message)
    {
        var result = await RunAsync(s => s.UploadLogoAsync(name, new MemoryStream(System.Text.Encoding.ASCII.GetBytes(content))));

        Assert.Equal(new FieldError("file", message), Assert.Single(result.Errors));
        Assert.Empty(Files());
    }

    [Fact]
    public async Task A_picture_the_check_refuses_is_not_kept()
    {
        var checkedWith = (Bytes: (byte[]?)null, Type: (string?)null);

        var result = await RunAsync(s => s.UploadLogoAsync("riverton.png", new MemoryStream(Png), (bytes, type) =>
        {
            checkedWith = (bytes, type);
            return "The logo is 9,000 × 2,000 pixels.";
        }));

        Assert.Equal(new FieldError("file", "The logo is 9,000 × 2,000 pixels."), Assert.Single(result.Errors));
        Assert.Equal(Png, checkedWith.Bytes);
        Assert.Equal("image/png", checkedWith.Type);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task A_logo_over_1_mb_is_refused_and_not_kept()
    {
        var large = new byte[(1024 * 1024) + 1];
        Png.CopyTo(large, 0);

        var result = await RunAsync(s => s.UploadLogoAsync("riverton.png", new MemoryStream(large)));

        Assert.Equal("The logo is larger than 1 MB. Save a smaller copy, about 600 px wide, and upload that.", Assert.Single(result.Errors).Message);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task A_stored_theme_that_breaks_the_rules_reads_as_the_defaults_part_by_part()
    {
        await using (var db = Context())
        {
            db.AppSettings.Add(new AppSettingEntity
            {
                Key = ExportThemeService.ThemeKey,
                Value = new JsonObject
                {
                    ["organizationName"] = "Riverton\nCounty",
                    ["accent"] = "#F2A900",
                    ["headingFont"] = "Public Sans",
                    ["bodyFont"] = "Wingdings",
                    ["footerLine"] = "Internal use",
                    ["paper"] = "legal",
                    ["logo"] = new JsonObject { ["id"] = Guid.CreateVersion7(), ["fileName"] = "../../etc/passwd\r\n.png", ["contentType"] = "image/png", ["sizeBytes"] = 16 },
                }.ToJsonString(),
            });
            await db.SaveChangesAsync();
        }

        var theme = (await RunAsync(s => s.GetAsync())).Theme;

        Assert.Equal(new ExportThemeValues(null, null, "#111B27", "Public Sans", "Public Sans", "Internal use", "letter"), theme);
    }

    [Fact]
    public async Task A_logo_whose_file_has_gone_is_logged_and_left_out_of_exports()
    {
        var logo = await UploadAsync();
        await SaveAsync(Riverton with { LogoId = logo.Id });
        DeleteFile(Assert.Single(Files()));

        var loaded = await RunAsync(s => s.LoadAsync());
        var opened = await RunAsync(s => s.OpenLogoAsync());

        Assert.Equal((null, null), (loaded.Theme.Logo, loaded.LogoContent));
        Assert.Equal((OperationStatus.NotFound, ExportThemeService.LogoMissingMessage), (opened.Status, opened.Message));
        Assert.Equal(2, _log.Entries.Count(e => e.Level == LogLevel.Error && e.Message.Contains("missing from storage", StringComparison.Ordinal)));
    }
}
