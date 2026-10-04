# VITALS Foundation, Phase 4b: attachments. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let editors attach files to systems and components, safely:
- `POST records/{recordId}/attachments` takes one file as multipart form data, up to `Storage:MaxAttachmentBytes` (25 MB by default) instead of the API's 4 MB limit
- the file's extension must be allowed (`Storage:AllowedExtensions`), its content must match the extension, and SVG, HTML and other types that run scripts in a browser are never accepted
- files are stored on disk under `Storage:AttachmentsPath`, under names VITALS generates, with their size and SHA-256
- `GET attachments/{id}` sends the file with the content type of its extension, `X-Content-Type-Options: nosniff`, a sandboxing Content-Security-Policy, and `Content-Disposition: attachment`, except PNG, JPEG, GIF and WebP images, which are inline so records can show them
- `GET records/{recordId}/attachments` lists a record's files; `DELETE attachments/{id}` deletes one the record no longer uses
- archived records keep their attachments readable but take no changes, nothing touches the record's stamp or `UpdatedAt`, and every upload and delete is in the record's history

**Architecture:**
- **Data.** `StorageOptions` holds the settings and says what is wrong with them; `FileTypes` knows the types VITALS can check, their content types, which are inline, and how to recognise their content (Task 1). `IAttachmentStore` is where files live; `DiskAttachmentStore` writes them under generated names, hashing and counting as it goes, and refuses to open or delete any other name (Task 2). `AttachmentService` uploads, lists, opens and deletes, with the record checks of Phase 2b, and its rows are audited by the Phase 4a interceptor (Task 3).
- **API.** `AddVitalsStorage` binds the Storage section, resolves a relative folder against the content root and checks the settings when the host starts; startup also checks that the folder can be written (Task 4). The request limits honour an endpoint's own `BodySizeLimit`, which only the upload has (Task 4). `AttachmentEndpoints` maps the four routes; the antiforgery token is read from the header only, so a form is never parsed before its token is checked (Task 5).
- **Tests.** Data tests store files in a temporary folder per test class. Every API test host stores them in a temporary folder of its factory, deleted with the factory, so no test leaves a file behind.

**Tech Stack:** unchanged from Phase 4a:
- .NET 10 (SDK 10.0.401 at `~/.dotnet`), ASP.NET Core minimal APIs (`IFormFile` binding), `Microsoft.AspNetCore.OpenApi` 10.0.12
- EF Core 10.0.12; `System.IO.Compression` reads the directory of Office files; `System.Security.Cryptography.IncrementalHash` for SHA-256
- xUnit 2.9.3, `Microsoft.AspNetCore.Mvc.Testing` 10.0.12. No new packages.
- The smoke test uses `curl`, `jq`, `openssl`, `base64` and `cmp` (all ship with macOS).

**Spec:** `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`, sections 4.4 (`attachment` type), 4.5 (Attachments), 5 and 10. **Design log:** `docs/design-log.md`. **Previous plans (binding notes, mapped to tasks below):**
- `docs/superpowers/plans/2026-10-03-foundation-phase-2a-schema.md`: Decision 31 and the `AttachmentEntity` it added
- `docs/superpowers/plans/2026-10-03-foundation-phase-2b-services.md`: "Notes for later phases"
- `docs/superpowers/plans/2026-10-04-foundation-phase-3a-host-auth.md`: Decision 33, "Later phases"
- `docs/superpowers/plans/2026-10-04-foundation-phase-3b-endpoints.md`: "Next: Phase 4", "Notes for Phase 4 and Phase 5"
- `docs/superpowers/plans/2026-10-04-foundation-phase-4a-audit-and-secrets.md`: "Next: Phase 4b" and "Status at merge"

**Out of scope:**
- The attachment UI and drag-and-drop (sub-project 2), search over attachment content (sub-project 4), exports that embed images (sub-project 3)
- Phase 5: seeding and the Angular scaffold

---

## Binding notes handled here

| Note (source) | Where |
|---|---|
| Files on disk under `Storage:AttachmentsPath`, under a generated name rather than the uploaded name (spec 4.5) | Task 2 (`DiskAttachmentStore`), Decision 1 |
| `Storage:MaxAttachmentBytes` (default 25 MB) and `Storage:AllowedExtensions` (default png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip) from configuration (spec 4.5) | Task 1 (`StorageOptions`), Task 4 (bound and checked at startup) |
| Upload checks the file signature against the extension (spec 4.5) | Task 1 (`FileTypes`), Task 3 (checked after the file is written, before its row is saved) |
| Downloads send `X-Content-Type-Options: nosniff` and `Content-Disposition: attachment`; png, jpeg, gif and webp are inline (spec 4.5; 3b "Next") | Task 5, Decision 5 |
| SVG and HTML are not allowed (spec 4.5) | Task 1: never allowed, whatever the configuration says; such a setting stops startup (Task 4) |
| Attachment too large or of a disallowed type: 400 with the limit or the allowed types named (spec 10) | Task 3 (400 at `file`); a body over the upload limit is refused before it is read with a 413 that names the limit (Task 4, Decision 6) |
| The upload needs its own body limit (`Storage:MaxAttachmentBytes`, 25 MB) above the 4 MB API default, without lifting it elsewhere (3a Decision 33 and "Later phases"; 3b "Next"; 4a "Next") | Task 4: `BodySizeLimit` endpoint metadata that `RequestLimits` honours; Task 5 puts it on the upload only |
| Upload and delete refuse archived records, and neither touches `Records.UpdatedAt` or `ArchiveBatchId` (2b; 3b) | Task 3 (`Unknown_records_and_archived_records_are_refused…`, `Uploading_and_deleting_never_touch_the_record…`), Task 5 (the stamp and `updatedAt` read back) |
| Attachments: reads `CanRead`, writes `CanEdit` (3a table; spec 5) | Task 5, with rows in `EndpointProtectionTests` |
| The attachment field accepts only the record's own attachments; a record that is not saved yet owns none (spec 4.4; 2a Decision 31) | Unchanged in `DbFieldValidationContext`; Task 3 pins it with a real upload (`A_record_can_only_use_its_own_attachments`) |
| Uploads and deletes are audited; `StoragePath` is left out of the events (spec 4.8; 4a "Next") | The 4a interceptor's `Attachment` rule; Task 3 checks the events and that no storage name is in them, Task 5 the record's history |
| OpenAPI convention, `ApiResults`, `BuildTimeDocumentTests` rows (3a; 3b) | Task 5 (the upload is documented as a form with one binary `file`, the download as binary) |
| Antiforgery is checked before the body is read (3b) | Task 5: the middleware runs before form binding, and the token is read from the header only, never from the form (Decision 7) |
| Test hosts keep attachments in a temporary folder deleted with the factory (4a "Next") | Task 4 (`VitalsApiFactory.AttachmentsPath`) |
| No test touches the developer's user-secrets store or profile: `TestRunIsolation` points `APPDATA` and `HOME` at a per-run temporary folder and sets `VITALS_TEST_RUN` (4a "Status at merge") | Unchanged and relied on. Every file this phase's tests write goes under the temporary folder (`Path.GetTempPath()`): the stores of the Data tests, each factory's attachments folder, and the unwritable folder of `StorageSetupTests`; `A_relative_folder_is_resolved_against_the_content_root` builds the options without starting a host, so it creates no folder in the repository |
| Persist data protection keys, forwarded headers, security headers for the SPA (3a; 3b) | Not in this phase; carried forward in "Next" |
| The first SQL Server run on a Windows machine (2a; 3a; 3b; 4a) | Still open; carried in the exit criteria |

## Decisions this plan makes (not settled by the spec or the design log)

Log these in `docs/design-log.md` when the phase is merged.

1. **Storage.** `IAttachmentStore` is the storage abstraction; `DiskAttachmentStore` is its only implementation for now. Files sit in one flat folder, each named by a new version 7 Guid (32 hex digits, no extension), never by the uploaded name. The store opens and deletes only names of that shape, so a changed `StoragePath` in the database cannot reach another file.
2. **The upload pipeline.** The framework receives the whole form first (`IFormFile` buffers a large file in a temporary file, deleted with the request); only the body limit, authorization and the antiforgery token come before that. Then the file name, the extension and the record (404 unknown, 409 archived) are checked before the content is stored or inspected. The content is written while it is counted and hashed (SHA-256); past the limit nothing is kept. An empty file is refused. The content is then checked against the extension, from the stored file, because an Office package's directory is at its end. Only then is the row saved; if anything fails after the file was written, the file is removed.
3. **Names and content types.** The stored file name is the uploaded name cleaned: its last path segment, without control or bidirectional formatting characters (which can disguise an extension), trimmed, at most 255 characters with the extension kept. The content type always comes from the extension, never from the upload.
4. **File types.** VITALS can check png, jpg, jpeg, gif, webp, bmp, tif, tiff, pdf, zip, docx, xlsx, pptx, vsdx, doc, xls, ppt, msg, txt, log, csv and md; the default allowed list is the spec's. `Storage:AllowedExtensions` replaces the default and may only name types VITALS can check; SVG, HTML, XML and JavaScript can never be allowed. Either mistake stops startup with the reason. Recognising content: the signature bytes; `%PDF-` anywhere in the first 1 KB; for Office files a ZIP whose directory holds `[Content_Types].xml` and the type's main folder (`word/`, `xl/`, `ppt/`, `visio/`), with at most 10,000 entries and a 4 MB directory, read without decompressing anything; for text, no NUL byte in the first 8 KB unless it starts with a UTF-16 byte order mark.
5. **Downloads.** Only PNG, JPEG, GIF and WebP are inline; everything else is an attachment. Every download sends `X-Content-Type-Options: nosniff`, `Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; sandbox`, a `Content-Disposition` with `filename` and `filename*`, and `Cache-Control: no-store`: attachments are for signed-in readers, so no browser or shared cache keeps a copy (and there is no ETag to revalidate). Archived records' attachments stay downloadable. A row whose file is missing is a 404 with its own title, logged as an error.
6. **Body limits.** The upload endpoint carries `BodySizeLimit`: `Storage:MaxAttachmentBytes` plus 64 KB for the multipart framing. A request whose `Content-Length` is over it is refused with a 413 whose title names the file limit ("The file is larger than the limit of 25 MB.") before anything runs, and a body without a length is cut off by the server at the same size. A file inside the allowance but over the limit is a 400 at `file` with the same sentence. Spec 10 says 400; both name the limit, and 413 is the status for a body refused unread. The endpoint's form limit is set to the same size. While the build writes the OpenAPI document, the limit is taken from the default settings, so a build machine's Storage settings cannot fail the build.
7. **Antiforgery and forms.** The upload binds `IFormFile file`. The framework would add its own form antiforgery check, which needs its own middleware, so the endpoint calls `DisableAntiforgery()`: VITALS's middleware has already checked the token, as for every unsafe `/api/v1` request, before the form is read. The token is read from the `X-XSRF-TOKEN` header only (`SuppressReadingTokenFromFormBody`), never from a form field, so no upload is parsed before its token is checked.
8. **Deleting.** An attachment the record still uses cannot be deleted (409): any text in the record's values that contains its id, which covers attachment fields and `attachment:{id}` images in rich text. Archived records refuse deletes. The row goes first, then the file; a file that cannot be deleted is logged and left.
9. **The folder.** A relative `Storage:AttachmentsPath` is relative to the content root, as for the SQLite database (default `App_Data/attachments`, ignored by git). Startup creates the folder and writes and deletes a probe file in it; if that fails, it is logged as Critical and startup stops. Production should use an absolute folder outside the application folder (README).
10. **Routes and names.** `GET` and `POST records/{recordId}/attachments`, `GET` and `DELETE attachments/{id}` (the list route is not in spec 5's table; the client needs it). Tag `Attachments`; operations `ListAttachments`, `UploadAttachment`, `DownloadAttachment`, `DeleteAttachment`. A new attachment answers 201 with `Location: /api/v1/attachments/{id}`. Lists are newest first, then by file name.
11. **Accepted races and gaps:** an upload that lands at the moment its record is archived is kept (as for knowledge entries and reviews); a delete that races a record save adding the reference leaves a reference the next save reports; images in rich text are not checked against the record; there is no disk quota (the rate limit bounds one user, and the README asks operators to watch free space).

## Conventions for every task

- Run all commands from the repo root `/Users/blackmetallic/Development/VITALS`, on branch `feature/foundation-phase-4b`, made from `main` after Phase 4a was merged (PR #6, `778b5c5`).
- Start every shell with `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1`. The command blocks below assume it.
- `TreatWarningsAsErrors` is on. A warning fails the build, so fix it; never suppress it.
- Commit with `git add` and explicit file paths. Never use `git add -A` or `git add .`.
- Commit messages end with the trailer line `Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>`.
- No migrations in this phase: the `Attachments` table exists since Phase 2a. Never edit an existing migration.
- Namespaces: `Vitals.Data.Attachments`; API code in `Vitals.Api.Endpoints`, `Vitals.Api.Contracts`, `Vitals.Api.Hosting`, `Vitals.Api.Http`; tests in `Vitals.Data.Tests.Attachments` and `Vitals.Api.Tests`.
- Expected test counts per project. At the start: `Vitals.Core.Tests` 429, `Vitals.Data.Tests` 396, `Vitals.Api.Tests` 518 (Phase 4a's counts at merge). Core does not change in this phase.
- When a step says "replace", the text to find occurs exactly once in the file.

## File map (created or changed in this phase)

```
README.md                                                     attachments; storage settings; deployment notes
src/Vitals.Data/Attachments/StorageOptions.cs                 the Storage settings and their problems
src/Vitals.Data/Attachments/FileTypes.cs                      supported types, content types, inline, content checks, file names
src/Vitals.Data/Attachments/AttachmentStore.cs                IAttachmentStore and DiskAttachmentStore
src/Vitals.Data/Attachments/AttachmentService.cs              upload, list, open, delete
src/Vitals.Data/ServiceCollectionExtensions.cs                + the store and the service
src/Vitals.Api/Hosting/StorageSetup.cs                        binding, the content-root folder, validation, the folder check
src/Vitals.Api/Hosting/StartupWork.cs                         + the folder check
src/Vitals.Api/Http/RequestLimits.cs                          + BodySizeLimit, LimitFor
src/Vitals.Api/Auth/AuthSetup.cs                              antiforgery token from the header only
src/Vitals.Api/Contracts/AttachmentContracts.cs               AttachmentResponse
src/Vitals.Api/Endpoints/AttachmentEndpoints.cs               the four routes
src/Vitals.Api/Program.cs                                     + AddVitalsStorage, MapAttachmentEndpoints
tests/Vitals.Data.Tests/Attachments/{StorageOptionsTests,FileTypesTests,DiskAttachmentStoreTests,AttachmentServiceTests}.cs
tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs            + a temporary attachments folder per factory
tests/Vitals.Api.Tests/{StorageSetupTests,AttachmentEndpointsTests}.cs
tests/Vitals.Api.Tests/EndpointProtectionTests.cs, BuildTimeDocumentTests.cs
```

---


### Task 1: Storage settings, and file types checked by their content

`StorageOptions` is the Storage section (spec 4.5) with its defaults. `Extensions` normalises the configured list (case and a leading dot ignored; set, it replaces the default), `MaxSizeText` writes the limit as people read it, and `Problems()` lists what is wrong, one sentence each, for Task 4 to stop startup with. `FileTypes` is the table of types VITALS can check: each has its content type, whether it is shown inline, and a check of its content (Decision 4). Types that run scripts in a browser are on a separate list, so even a mistaken setting can never allow them. `CleanFileName` makes the uploaded name safe to show and to send back in a header (Decision 3).

**Files:**
- Create: `src/Vitals.Data/Attachments/FileTypes.cs`, `src/Vitals.Data/Attachments/StorageOptions.cs`
- Create (tests): `tests/Vitals.Data.Tests/Attachments/FileTypesTests.cs`, `tests/Vitals.Data.Tests/Attachments/StorageOptionsTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Attachments/StorageOptionsTests.cs`:

```csharp
using Vitals.Data.Attachments;

namespace Vitals.Data.Tests.Attachments;

public class StorageOptionsTests
{
    [Fact]
    public void The_defaults_are_the_specs()
    {
        var options = new StorageOptions();

        Assert.Equal("App_Data/attachments", options.AttachmentsPath);
        Assert.Equal(25 * 1024 * 1024, options.MaxAttachmentBytes);
        Assert.Equal("25 MB", options.MaxSizeText);
        Assert.Equal(["png", "jpg", "jpeg", "gif", "webp", "pdf", "docx", "xlsx", "pptx", "txt", "csv", "vsdx", "zip"], options.Extensions);
        Assert.Empty(options.Problems());
    }

    [Fact]
    public void Configured_extensions_replace_the_defaults_ignoring_case_and_dots()
    {
        var options = new StorageOptions { AllowedExtensions = [".PDF", " png ", "pdf", ""] };

        Assert.Equal(["pdf", "png"], options.Extensions);
        Assert.Empty(options.Problems());
    }

    [Fact]
    public void Script_types_and_types_that_cannot_be_checked_are_refused()
    {
        var problems = new StorageOptions { AllowedExtensions = ["pdf", "SVG", "html", "dwg"] }.Problems();

        Assert.Equal(
            [
                "Storage:AllowedExtensions may not include svg: files of that type can run scripts in a browser.",
                "Storage:AllowedExtensions may not include html: files of that type can run scripts in a browser.",
                "Storage:AllowedExtensions includes dwg, which VITALS cannot check. Supported types: png, jpg, jpeg, gif, webp, bmp, tif, tiff, pdf, zip, docx, xlsx, pptx, vsdx, doc, xls, ppt, msg, txt, log, csv, md.",
            ],
            problems);
    }

    [Fact]
    public void A_folder_a_sensible_size_and_one_type_are_needed()
    {
        var problems = new StorageOptions { AttachmentsPath = " ", MaxAttachmentBytes = 0, AllowedExtensions = [] }.Problems();

        Assert.Equal(
            [
                "Storage:AttachmentsPath must name a folder.",
                "Storage:MaxAttachmentBytes must be from 1 to 1073741824.",
                "Storage:AllowedExtensions must allow at least one file type.",
            ],
            problems);
    }

    [Theory]
    [InlineData(26214400, "25 MB")]
    [InlineData(524288, "512 KB")]
    [InlineData(1536, "1,536 bytes")]
    [InlineData(1000, "1,000 bytes")]
    public void Sizes_read_naturally(long bytes, string text)
    {
        Assert.Equal(text, StorageOptions.Size(bytes));
    }
}
```

Create `tests/Vitals.Data.Tests/Attachments/FileTypesTests.cs`:

```csharp
using System.IO.Compression;
using System.Text;
using Vitals.Data.Attachments;

namespace Vitals.Data.Tests.Attachments;

public class FileTypesTests
{
    public static readonly TheoryData<string, byte[]> Matching = new()
    {
        { "png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13] },
        { "jpg", [0xFF, 0xD8, 0xFF, 0xE0, 0, 16] },
        { "jpeg", [0xFF, 0xD8, 0xFF, 0xE1, 0, 16] },
        { "gif", "GIF89a\u0001\u0000"u8.ToArray() },
        { "gif", "GIF87a\u0001\u0000"u8.ToArray() },
        { "webp", "RIFF\u0024\u0000\u0000\u0000WEBPVP8 "u8.ToArray() },
        { "bmp", "BM6\u0000\u0000\u0000"u8.ToArray() },
        { "tif", "II*\u0000\u0008\u0000"u8.ToArray() },
        { "tiff", "MM\u0000*\u0000\u0008"u8.ToArray() },
        { "pdf", "%PDF-1.7\n%âãÏÓ"u8.ToArray() },
        { "pdf", "\r\n\r\n%PDF-1.4"u8.ToArray() },
        { "zip", Package("notes/readme.txt") },
        { "docx", Package("[Content_Types].xml", "word/document.xml") },
        { "xlsx", Package("[Content_Types].xml", "xl/workbook.xml") },
        { "pptx", Package("[Content_Types].xml", "ppt/presentation.xml") },
        { "vsdx", Package("[Content_Types].xml", "visio/document.xml") },
        { "doc", [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0] },
        { "msg", [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0] },
        { "txt", "Restart the export service, then rerun the feed."u8.ToArray() },
        { "csv", "host,ip\nhrapp-p01,10.20.4.11\n"u8.ToArray() },
        { "txt", [0xFF, 0xFE, (byte)'h', 0, (byte)'i', 0] },
    };

    public static readonly TheoryData<string, byte[]> NotMatching = new()
    {
        { "png", [0xFF, 0xD8, 0xFF, 0xE0, 0, 16] },
        { "png", "<html><script>alert(1)</script></html>"u8.ToArray() },
        { "png", [] },
        { "jpg", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A] },
        { "gif", "GIF90a"u8.ToArray() },
        { "webp", "RIFF\u0024\u0000\u0000\u0000AVI LIST"u8.ToArray() },
        { "pdf", "Not a PDF at all"u8.ToArray() },
        { "docx", Package("[Content_Types].xml", "xl/workbook.xml") },
        { "docx", Package("word/document.xml") },
        { "zip", "PK\u0003\u0004 then nothing an archive needs"u8.ToArray() },
        { "xlsx", [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1] },
        { "txt", [(byte)'M', (byte)'Z', 0x90, 0, 3, 0] },
    };

    [Theory]
    [MemberData(nameof(Matching))]
    public void Content_that_matches_its_extension_is_recognised(string extension, byte[] content)
    {
        Assert.True(FileTypes.Find(extension)!.Matches(new MemoryStream(content)));
    }

    [Theory]
    [MemberData(nameof(NotMatching))]
    public void Content_that_does_not_match_its_extension_is_refused(string extension, byte[] content)
    {
        Assert.False(FileTypes.Find(extension)!.Matches(new MemoryStream(content)));
    }

    [Fact]
    public void A_package_with_more_entries_than_any_office_file_is_refused_without_reading_them()
    {
        var names = new[] { "[Content_Types].xml", "word/document.xml" }.Concat(Enumerable.Range(1, 10_000).Select(i => $"word/media/{i}.bin")).ToArray();

        Assert.False(FileTypes.Find("docx")!.Matches(new MemoryStream(Package(names))));
        Assert.True(FileTypes.Find("zip")!.Matches(new MemoryStream(Package(names))));
    }

    [Theory]
    [InlineData("png", "image/png", true)]
    [InlineData("JPG", "image/jpeg", true)]
    [InlineData("gif", "image/gif", true)]
    [InlineData("webp", "image/webp", true)]
    [InlineData("bmp", "image/bmp", false)]
    [InlineData("pdf", "application/pdf", false)]
    [InlineData("txt", "text/plain", false)]
    [InlineData("docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", false)]
    public void Only_the_four_web_image_types_are_shown_inline(string extension, string contentType, bool inline)
    {
        var type = FileTypes.Find(extension)!;

        Assert.Equal((contentType, inline), (type.ContentType, type.Inline));
    }

    [Theory]
    [InlineData("svg")]
    [InlineData("HTML")]
    [InlineData("htm")]
    [InlineData("xhtml")]
    [InlineData("js")]
    public void Types_that_run_scripts_are_forbidden_and_unknown(string extension)
    {
        Assert.True(FileTypes.IsForbidden(extension));
        Assert.Null(FileTypes.Find(extension));
    }

    [Theory]
    [InlineData("harbor-architecture.png", "harbor-architecture.png")]
    [InlineData(@"C:\Users\mmunnis\Desktop\contract.pdf", "contract.pdf")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("invoice\u202Efdp.exe", "invoicefdp.exe")]
    [InlineData("line\r\nbreak.txt", "linebreak.txt")]
    [InlineData("  report.pdf. ", "report.pdf")]
    [InlineData("   ", null)]
    [InlineData("folder/", null)]
    [InlineData(null, null)]
    public void Uploaded_names_are_cleaned(string? uploaded, string? expected)
    {
        Assert.Equal(expected, FileTypes.CleanFileName(uploaded));
    }

    [Fact]
    public void A_long_name_keeps_its_extension()
    {
        var clean = FileTypes.CleanFileName(new string('n', 300) + ".pdf")!;

        Assert.Equal(255, clean.Length);
        Assert.EndsWith("n.pdf", clean, StringComparison.Ordinal);
        Assert.Equal("pdf", FileTypes.ExtensionOf(clean));
        Assert.Equal(string.Empty, FileTypes.ExtensionOf("README"));
    }

    private static byte[] Package(params string[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(entry).Open(), Encoding.UTF8);
                writer.Write("<x/>");
            }
        }

        return buffer.ToArray();
    }
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: the build fails with `error CS0234: The type or namespace name 'Attachments' does not exist in the namespace 'Vitals.Data'`.

- [ ] **Step 3: Add the settings and the file types**

Create `src/Vitals.Data/Attachments/StorageOptions.cs`:

```csharp
using System.Globalization;

namespace Vitals.Data.Attachments;

/// <summary>
/// Storage (spec 4.5): where attachments are kept on disk, how large they may be and which file types are allowed.
/// <see cref="AllowedExtensions"/> left unset means <see cref="DefaultExtensions"/>; set, it replaces them (case and a
/// leading dot are ignored). Every allowed extension must be one VITALS can check (<see cref="FileTypes"/>), and SVG,
/// HTML and similar types that run scripts in a browser can never be allowed.
/// </summary>
public sealed class StorageOptions
{
    public const string Section = "Storage";
    public const long MaxAllowedBytes = 1024L * 1024 * 1024;

    public static readonly IReadOnlyList<string> DefaultExtensions = ["png", "jpg", "jpeg", "gif", "webp", "pdf", "docx", "xlsx", "pptx", "txt", "csv", "vsdx", "zip"];

    /// <summary>A relative path is relative to the API project folder (the content root), as for the SQLite database.</summary>
    public string AttachmentsPath { get; set; } = "App_Data/attachments";

    public long MaxAttachmentBytes { get; set; } = 25L * 1024 * 1024;

    public string[]? AllowedExtensions { get; set; }

    /// <summary>The allowed extensions, lower case and without a dot.</summary>
    public IReadOnlyList<string> Extensions =>
        (AllowedExtensions ?? [.. DefaultExtensions])
            .Select(e => e.Trim().TrimStart('.').ToLowerInvariant())
            .Where(e => e.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    /// <summary>The size limit as people read it: "25 MB", "512 KB" or "1,000 bytes".</summary>
    public string MaxSizeText => Size(MaxAttachmentBytes);

    /// <summary>What is wrong with these settings, if anything, one sentence per problem.</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(AttachmentsPath))
        {
            problems.Add($"{Section}:AttachmentsPath must name a folder.");
        }

        if (MaxAttachmentBytes is < 1 or > MaxAllowedBytes)
        {
            problems.Add($"{Section}:MaxAttachmentBytes must be from 1 to {MaxAllowedBytes.ToString(CultureInfo.InvariantCulture)}.");
        }

        if (Extensions.Count == 0)
        {
            problems.Add($"{Section}:AllowedExtensions must allow at least one file type.");
        }

        foreach (var extension in Extensions)
        {
            if (FileTypes.IsForbidden(extension))
            {
                problems.Add($"{Section}:AllowedExtensions may not include {extension}: files of that type can run scripts in a browser.");
            }
            else if (FileTypes.Find(extension) is null)
            {
                problems.Add($"{Section}:AllowedExtensions includes {extension}, which VITALS cannot check. Supported types: {string.Join(", ", FileTypes.Supported)}.");
            }
        }

        return problems;
    }

    public static string Size(long bytes) => bytes switch
    {
        _ when bytes >= 1024 * 1024 && bytes % (1024 * 1024) == 0 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024 * 1024)} MB"),
        _ when bytes >= 1024 && bytes % 1024 == 0 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024} KB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes:N0} bytes"),
    };
}
```

Create `src/Vitals.Data/Attachments/FileTypes.cs`:

```csharp
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Vitals.Data.Attachments;

/// <summary>A file type VITALS accepts: its content type, whether browsers may show it inline, and how its content is recognised.</summary>
public sealed record FileType(string Extension, string ContentType, bool Inline, Func<Stream, bool> Matches);

/// <summary>
/// The file types attachments can have (spec 4.5). The content type is always derived from the extension, never taken
/// from the upload, and the file's content must match its extension (its signature, or for Office files the parts of
/// the package). Only PNG, JPEG, GIF and WebP images are shown inline; everything else is a download. Types that can
/// run scripts in a browser (SVG, HTML and the like) are never accepted, whatever the configuration says.
/// </summary>
public static class FileTypes
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] Compound = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    private static readonly byte[] ZipLocal = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] ZipEmpty = [0x50, 0x4B, 0x05, 0x06];
    private static readonly byte[] ZipEnd = ZipEmpty;

    /// <summary>More entries, or a larger directory, than any real Office file has: reading them would only cost memory.</summary>
    private const int MaxPackageEntries = 10_000;
    private const long MaxPackageDirectoryBytes = 4 * 1024 * 1024;

    private static readonly string[] Forbidden = ["svg", "svgz", "html", "htm", "xhtml", "xht", "shtml", "mht", "mhtml", "xml", "xsl", "js", "mjs"];

    private static readonly FileType[] All =
    [
        new("png", "image/png", true, s => StartsWith(s, Png)),
        new("jpg", "image/jpeg", true, s => StartsWith(s, Jpeg)),
        new("jpeg", "image/jpeg", true, s => StartsWith(s, Jpeg)),
        new("gif", "image/gif", true, s => StartsWith(s, "GIF87a"u8) || StartsWith(s, "GIF89a"u8)),
        new("webp", "image/webp", true, s => StartsWith(s, "RIFF"u8) && StartsWith(s, "WEBP"u8, offset: 8)),
        new("bmp", "image/bmp", false, s => StartsWith(s, "BM"u8)),
        new("tif", "image/tiff", false, IsTiff),
        new("tiff", "image/tiff", false, IsTiff),
        new("pdf", "application/pdf", false, s => Contains(s, "%PDF-"u8, within: 1024)),
        new("zip", "application/zip", false, s => IsPackage(s, null)),
        new("docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", false, s => IsPackage(s, "word/")),
        new("xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", false, s => IsPackage(s, "xl/")),
        new("pptx", "application/vnd.openxmlformats-officedocument.presentationml.presentation", false, s => IsPackage(s, "ppt/")),
        new("vsdx", "application/vnd.ms-visio.drawing", false, s => IsPackage(s, "visio/")),
        new("doc", "application/msword", false, s => StartsWith(s, Compound)),
        new("xls", "application/vnd.ms-excel", false, s => StartsWith(s, Compound)),
        new("ppt", "application/vnd.ms-powerpoint", false, s => StartsWith(s, Compound)),
        new("msg", "application/vnd.ms-outlook", false, s => StartsWith(s, Compound)),
        new("txt", "text/plain", false, IsText),
        new("log", "text/plain", false, IsText),
        new("csv", "text/csv", false, IsText),
        new("md", "text/markdown", false, IsText),
    ];

    private static readonly Dictionary<string, FileType> Types = All.ToDictionary(t => t.Extension, StringComparer.Ordinal);

    /// <summary>Every extension VITALS can check, in the order above.</summary>
    public static IReadOnlyList<string> Supported { get; } = [.. All.Select(t => t.Extension)];

    public static FileType? Find(string extension) => Types.GetValueOrDefault(extension.ToLowerInvariant());

    public static bool IsForbidden(string extension) => Forbidden.Contains(extension.ToLowerInvariant(), StringComparer.Ordinal);

    /// <summary>
    /// The name a browser may be given: the last segment of the uploaded name, without control or bidirectional
    /// formatting characters (which can disguise an extension), trimmed, and at most 255 characters with its extension
    /// kept. Null when nothing is left.
    /// </summary>
    public static string? CleanFileName(string? name)
    {
        if (name is null)
        {
            return null;
        }

        var last = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];
        var kept = new StringBuilder(last.Length);
        foreach (var c in last)
        {
            if (!char.IsControl(c) && !IsBidiFormatting(c))
            {
                kept.Append(c);
            }
        }

        var clean = kept.ToString().Trim().TrimEnd('.').Trim();
        if (clean.Length == 0)
        {
            return null;
        }

        if (clean.Length > Entities.ColumnLengths.FileName)
        {
            var extension = Path.GetExtension(clean);
            extension = extension.Length > 20 ? string.Empty : extension;
            clean = Text.Truncate(clean[..^extension.Length], Entities.ColumnLengths.FileName - extension.Length) + extension;
        }

        return clean;
    }

    /// <summary>The extension of a cleaned file name, lower case and without the dot ("" when there is none).</summary>
    public static string ExtensionOf(string fileName) => Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();

    private static bool IsBidiFormatting(char c) => c is >= '‪' and <= '‮' or >= '⁦' and <= '⁩' or '‎' or '‏' or '؜';

    private static bool StartsWith(Stream stream, ReadOnlySpan<byte> expected, int offset = 0)
    {
        var buffer = new byte[offset + expected.Length];
        stream.Position = 0;
        return stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false) == buffer.Length
            && buffer.AsSpan(offset).SequenceEqual(expected);
    }

    private static bool Contains(Stream stream, ReadOnlySpan<byte> expected, int within)
    {
        var buffer = new byte[within];
        stream.Position = 0;
        var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return buffer.AsSpan(0, read).IndexOf(expected) >= 0;
    }

    /// <summary>
    /// Reads the end-of-central-directory record (the last 22 bytes, or before a comment of up to 65,535 bytes) and checks
    /// the entry count and the directory's size. A Zip64 archive (count 0xFFFF) is refused: no Office file needs one.
    /// </summary>
    private static bool HasSmallDirectory(Stream stream)
    {
        const int recordBytes = 22;
        var tail = (int)Math.Min(stream.Length, recordBytes + ushort.MaxValue);
        if (tail < recordBytes)
        {
            return false;
        }

        var buffer = new byte[tail];
        stream.Position = stream.Length - tail;
        stream.ReadExactly(buffer);
        for (var i = tail - recordBytes; i >= 0; i--)
        {
            if (buffer.AsSpan(i, 4).SequenceEqual(ZipEnd))
            {
                var entries = BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(i + 10));
                var size = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(i + 12));
                return entries <= MaxPackageEntries && size <= MaxPackageDirectoryBytes;
            }
        }

        return false;
    }

    private static bool IsTiff(Stream stream) => StartsWith(stream, "II*\0"u8) || StartsWith(stream, "MM\0*"u8);

    /// <summary>Text: no NUL byte in the first 8 KB, unless it starts with a UTF-16 byte order mark.</summary>
    private static bool IsText(Stream stream)
    {
        if (StartsWith(stream, [0xFF, 0xFE]) || StartsWith(stream, [0xFE, 0xFF]))
        {
            return true;
        }

        var buffer = new byte[8192];
        stream.Position = 0;
        var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return buffer.AsSpan(0, read).IndexOf((byte)0) < 0;
    }

    /// <summary>
    /// A ZIP archive whose central directory can be read; for an Office package, one that holds [Content_Types].xml and
    /// parts under <paramref name="folder"/>, and whose directory is of a plausible size (it is read entry by entry).
    /// Only the directory is read; nothing is decompressed.
    /// </summary>
    private static bool IsPackage(Stream stream, string? folder)
    {
        if (!StartsWith(stream, ZipLocal) && !StartsWith(stream, ZipEmpty))
        {
            return false;
        }

        if (folder is not null && !HasSmallDirectory(stream))
        {
            return false;
        }

        try
        {
            stream.Position = 0;
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            return folder is null
                || (zip.Entries.Any(e => e.FullName == "[Content_Types].xml")
                    && zip.Entries.Any(e => e.FullName.StartsWith(folder, StringComparison.Ordinal)));
        }
        catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or ArgumentException)
        {
            // Not a readable archive, whatever its first bytes say.
            return false;
        }
    }
}
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 461, Skipped: 0, Total: 461`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Attachments/FileTypes.cs src/Vitals.Data/Attachments/StorageOptions.cs tests/Vitals.Data.Tests/Attachments/FileTypesTests.cs tests/Vitals.Data.Tests/Attachments/StorageOptionsTests.cs
git commit -m "feat(data): attachment storage settings and file types checked by content

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: Files on disk under generated names

`IAttachmentStore` is the storage abstraction, so another store can replace the disk later (Decision 1); spec 4.5 asks for files on disk. `DiskAttachmentStore` keeps every file in `StorageOptions.AttachmentsPath` under a new version 7 Guid (32 hex digits, no extension). `SaveAsync` copies the upload while it counts and hashes it, stops and deletes the file once it passes the limit, and removes it if the copy fails, so a refused or broken upload leaves nothing. `OpenRead` and `Delete` accept only names of the generated shape (Decision 1).

**Files:**
- Create: `src/Vitals.Data/Attachments/AttachmentStore.cs`
- Create (tests): `tests/Vitals.Data.Tests/Attachments/DiskAttachmentStoreTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Attachments/DiskAttachmentStoreTests.cs`:

```csharp
using System.Text;
using Microsoft.Extensions.Options;
using Vitals.Data.Attachments;

namespace Vitals.Data.Tests.Attachments;

public sealed class DiskAttachmentStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}", "attachments");
    private readonly DiskAttachmentStore _store;

    public DiskAttachmentStoreTests()
    {
        _store = new DiskAttachmentStore(Options.Create(new StorageOptions { AttachmentsPath = _root }));
    }

    public void Dispose()
    {
        var folder = Path.GetDirectoryName(_root)!;
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_file_is_saved_under_a_generated_name_with_its_size_and_hash()
    {
        var stored = (await _store.SaveAsync(new MemoryStream("hello"u8.ToArray()), maxBytes: 100))!;

        Assert.Matches("^[0-9a-f]{32}$", stored.StoragePath);
        Assert.Equal(5, stored.SizeBytes);
        Assert.Equal("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", stored.Sha256);
        Assert.Equal("hello", await File.ReadAllTextAsync(Path.Combine(_root, stored.StoragePath)));
    }

    [Fact]
    public async Task Content_over_the_limit_is_not_kept_and_content_at_the_limit_is()
    {
        Assert.Null(await _store.SaveAsync(new MemoryStream(new byte[101]), maxBytes: 100));
        Assert.Empty(Directory.GetFiles(_root));

        Assert.Equal(100, (await _store.SaveAsync(new MemoryStream(new byte[100]), maxBytes: 100))!.SizeBytes);
    }

    [Fact]
    public async Task A_failed_upload_leaves_nothing_behind()
    {
        await Assert.ThrowsAsync<IOException>(() => _store.SaveAsync(new BrokenStream(), maxBytes: 1_000_000));

        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public async Task A_stored_file_opens_and_deletes_and_a_missing_one_is_no_error()
    {
        var stored = (await _store.SaveAsync(new MemoryStream("diagram"u8.ToArray()), maxBytes: 100))!;

        await using (var read = _store.OpenRead(stored.StoragePath)!)
        {
            Assert.Equal("diagram", await new StreamReader(read, Encoding.UTF8).ReadToEndAsync());
        }

        _store.Delete(stored.StoragePath);
        _store.Delete(stored.StoragePath);
        Assert.Null(_store.OpenRead(stored.StoragePath));
        Assert.Null(new DiskAttachmentStore(Options.Create(new StorageOptions { AttachmentsPath = _root + "-missing" })).OpenRead(stored.StoragePath));
    }

    [Theory]
    [InlineData("../vitals.dev.db")]
    [InlineData("/etc/passwd")]
    [InlineData("0199B1A0000070008000000000000001")]
    [InlineData("harbor-architecture.png")]
    [InlineData("0199b1a0000070008000000000000001\n")]
    public void Only_generated_names_are_opened_or_deleted(string storagePath)
    {
        Assert.Throws<ArgumentException>(() => _store.OpenRead(storagePath));
        Assert.Throws<ArgumentException>(() => _store.Delete(storagePath));
    }

    /// <summary>Gives some bytes, then fails, like a client that disconnects in the middle of an upload.</summary>
    private sealed class BrokenStream : MemoryStream
    {
        private bool _sent;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_sent)
            {
                throw new IOException("The client went away.");
            }

            _sent = true;
            buffer.Span[..10].Fill(1);
            return ValueTask.FromResult(10);
        }
    }
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: the build fails with `error CS0246: The type or namespace name 'DiskAttachmentStore' could not be found`.

- [ ] **Step 3: Add the store**

Create `src/Vitals.Data/Attachments/AttachmentStore.cs`:

```csharp
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Vitals.Data.Attachments;

/// <summary>A file the store wrote: its generated name, its size and the SHA-256 of its content (lower-case hex).</summary>
public sealed record StoredFile(string StoragePath, long SizeBytes, string Sha256);

/// <summary>
/// Where attachment files live (spec 4.5). Files are stored under names the store generates, never the uploaded name,
/// so an upload can never choose or overwrite a path. The disk store is the only one for now.
/// </summary>
public interface IAttachmentStore
{
    /// <summary>Writes <paramref name="content"/> under a new name. Returns null, keeping nothing, when it is longer than <paramref name="maxBytes"/>.</summary>
    Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default);

    /// <summary>The stored file, open for reading, or null when it is missing.</summary>
    Stream? OpenRead(string storagePath);

    /// <summary>Deletes a stored file. A file that is already gone is not an error.</summary>
    void Delete(string storagePath);
}

/// <summary>
/// Attachments on disk under <see cref="StorageOptions.AttachmentsPath"/>, one file per attachment, named with a new
/// version 7 Guid (32 hex digits, no extension). Only names of that shape are ever opened or deleted, so a changed
/// <c>StoragePath</c> in the database cannot reach another file.
/// </summary>
public sealed partial class DiskAttachmentStore(IOptions<StorageOptions> options) : IAttachmentStore
{
    private const int BufferBytes = 81920;

    /// <summary>The folder, as an absolute path.</summary>
    public string Root => Path.GetFullPath(options.Value.AttachmentsPath);

    public async Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        Directory.CreateDirectory(Root);
        var name = Guid.CreateVersion7().ToString("N");
        var path = PathOf(name);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferBytes];
        long total = 0;
        var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferBytes, FileOptions.Asynchronous);
        try
        {
            await using (file)
            {
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    total += read;
                    if (total > maxBytes)
                    {
                        break;
                    }

                    hash.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }

            if (total > maxBytes)
            {
                File.Delete(path);
                return null;
            }

            return new StoredFile(name, total, Convert.ToHexStringLower(hash.GetHashAndReset()));
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    public Stream? OpenRead(string storagePath)
    {
        try
        {
            return new FileStream(PathOf(storagePath), FileMode.Open, FileAccess.Read, FileShare.Read, BufferBytes, FileOptions.Asynchronous | FileOptions.SequentialScan);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public void Delete(string storagePath)
    {
        try
        {
            File.Delete(PathOf(storagePath));
        }
        catch (DirectoryNotFoundException)
        {
            // The folder is gone, and the file with it.
        }
    }

    private string PathOf(string storagePath) => GeneratedName().IsMatch(storagePath)
        ? Path.Combine(Root, storagePath)
        : throw new ArgumentException($"'{storagePath}' is not a storage name this store generated.", nameof(storagePath));

    [GeneratedRegex(@"^[0-9a-f]{32}\z")]
    private static partial Regex GeneratedName();
}
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 470, Skipped: 0, Total: 470`.

The tests leave no folder behind:

Run: `ls "${TMPDIR:-/tmp}" | grep -c vitals-test || true`
Expected: `0`

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Attachments/AttachmentStore.cs tests/Vitals.Data.Tests/Attachments/DiskAttachmentStoreTests.cs
git commit -m "feat(data): attachment files on disk under generated names

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: Upload, list, open and delete a record's attachments

`AttachmentService` follows the pipeline of Decision 2: cheap checks first (the file name, an allowed extension, the record exists and is not archived), then the store writes and measures the file, then the content is checked against the extension, then the row is saved. The row is an `AttachmentEntity` (Phase 2a), so the Phase 4a interceptor records the upload and the delete with the record they belong to and without the storage name. `DeleteAsync` refuses while the record's values still mention the attachment (Decision 8) or the record is archived, and deletes the row before the file. The service never loads the record for writing, so its stamp and `UpdatedAt` stay as they are. `AddVitalsData` registers the disk store and the service; the settings come from `IOptions<StorageOptions>`, which Task 4 binds.

The last test pins the existing attachment-field rule with a real upload: a record can only use its own attachments.

**Files:**
- Create: `src/Vitals.Data/Attachments/AttachmentService.cs`
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Create (tests): `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`
- Modify (tests): `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`:

```csharp
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Vitals.Core.Fields;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Attachments;

public sealed class AttachmentServiceTests : RecordTestBase, IDisposable
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");

    private StorageOptions Storage { get; } = new();

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private AttachmentService Attachments(VitalsDbContext db)
    {
        Storage.AttachmentsPath = _root;
        return new(db, new DiskAttachmentStore(Options.Create(Storage)), Options.Create(Storage), Clock, User, NullLogger<AttachmentService>.Instance);
    }

    private async Task<OperationResult<AttachmentDetails>> UploadAsync(Guid recordId, string? fileName, byte[] content)
    {
        await using var db = Context();
        return await Attachments(db).UploadAsync(recordId, fileName, new MemoryStream(content));
    }

    private async Task<AttachmentDetails> UploadPngAsync(Guid recordId, string fileName = "harbor-architecture.png")
    {
        var result = await UploadAsync(recordId, fileName, PngBytes);
        Assert.True(result.IsOk, Describe(result));
        return result.Value;
    }

    private string[] StoredFiles() => Directory.Exists(_root) ? Directory.GetFiles(_root) : [];

    [Fact]
    public async Task An_upload_is_kept_with_its_checked_type_size_and_hash()
    {
        var system = await CreateSystemAsync();

        var attachment = await UploadPngAsync(system.Id, @"C:\Users\mmunnis\harbor-architecture.png");

        Assert.Equal(
            (system.Id, "harbor-architecture.png", "image/png", 16L, true, TestData.Now, "Michael Munnis"),
            (attachment.RecordId, attachment.FileName, attachment.ContentType, attachment.SizeBytes, attachment.Inline, attachment.UploadedAt, attachment.UploadedBy));
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(PngBytes)), attachment.Sha256);
        var file = Assert.Single(StoredFiles());
        Assert.Equal(PngBytes, await File.ReadAllBytesAsync(file));
        Assert.DoesNotContain("harbor", Path.GetFileName(file), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Uploading_and_deleting_never_touch_the_record_and_are_audited()
    {
        var system = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromHours(1));

        var attachment = await UploadPngAsync(system.Id);
        await using (var db = Context())
        {
            Assert.True((await Attachments(db).DeleteAsync(attachment.Id)).IsOk);
        }

        await using var read = Database.CreateContext();
        var record = await read.Records.SingleAsync(r => r.Id == system.Id);
        Assert.Equal((system.ConcurrencyStamp, system.UpdatedAt), (record.ConcurrencyStamp, record.UpdatedAt));
        var events = (await AuditEventsAsync()).Where(e => e.EntityType == "Attachment").ToList();
        Assert.Equal([AuditAction.Create, AuditAction.Delete], events.Select(e => e.Action).Order());
        Assert.All(events, e => Assert.Equal((attachment.Id.ToString(), system.Id), (e.EntityId, e.RecordId)));
        Assert.All(events, e => Assert.DoesNotContain("storagePath", e.Changes, StringComparison.Ordinal));
        Assert.Empty(StoredFiles());
    }

    public static readonly TheoryData<string?, byte[], string> Refused = new()
    {
        { "diagram.svg", "<svg onload=\"alert(1)\"/>"u8.ToArray(), ".svg files are not allowed. Allowed types: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip." },
        { "page.html", "<script>alert(1)</script>"u8.ToArray(), ".html files are not allowed. Allowed types: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip." },
        { "README", "notes"u8.ToArray(), "The file needs an extension. Allowed types: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip." },
        { "contract.pdf", PngBytes, "The file's content is not a .pdf file." },
        { "photo.png", "<html><script>alert(1)</script></html>"u8.ToArray(), "The file's content is not a .png file." },
        { "empty.txt", [], "The file is empty." },
        { "  ", PngBytes, "The file needs a name." },
        { null, PngBytes, "The file needs a name." },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task A_file_that_is_not_allowed_or_not_what_it_claims_is_refused_and_nothing_is_kept(string? fileName, byte[] content, string message)
    {
        var system = await CreateSystemAsync();

        var result = await UploadAsync(system.Id, fileName, content);

        Assert.Equal(new FieldError("file", message), Assert.Single(result.Errors));
        Assert.Empty(StoredFiles());
        await using var db = Database.CreateContext();
        Assert.Empty(await db.Attachments.ToListAsync());
    }

    [Fact]
    public async Task A_check_that_fails_leaves_no_file_behind()
    {
        var system = await CreateSystemAsync();
        Storage.AttachmentsPath = _root;
        await using var db = Context();
        var service = new AttachmentService(db, new UnreadableStore(new DiskAttachmentStore(Options.Create(Storage))), Options.Create(Storage), Clock, User, NullLogger<AttachmentService>.Instance);

        await Assert.ThrowsAsync<IOException>(() => service.UploadAsync(system.Id, "harbor-architecture.png", new MemoryStream(PngBytes)));

        Assert.Empty(StoredFiles());
    }

    [Fact]
    public async Task A_file_over_the_limit_is_refused()
    {
        var system = await CreateSystemAsync();
        Storage.MaxAttachmentBytes = 10;

        var result = await UploadAsync(system.Id, "harbor-architecture.png", PngBytes);

        Assert.Equal(new FieldError("file", "The file is larger than the limit of 10 bytes."), Assert.Single(result.Errors));
        Assert.Empty(StoredFiles());
    }

    [Fact]
    public async Task Configured_types_replace_the_default_list()
    {
        var system = await CreateSystemAsync();
        Storage.AllowedExtensions = ["pdf"];

        var result = await UploadAsync(system.Id, "harbor-architecture.png", PngBytes);

        Assert.Equal(new FieldError("file", ".png files are not allowed. Allowed types: pdf."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Unknown_records_and_archived_records_are_refused_but_archived_attachments_stay_readable()
    {
        var system = await CreateSystemAsync();
        var attachment = await UploadPngAsync(system.Id);
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        var unknown = await UploadAsync(Guid.NewGuid(), "harbor-architecture.png", PngBytes);
        var archived = await UploadAsync(system.Id, "harbor-architecture.png", PngBytes);
        await using var other = Context();
        var deleted = await Attachments(other).DeleteAsync(attachment.Id);

        Assert.Equal((OperationStatus.NotFound, AttachmentService.RecordMissingMessage), (unknown.Status, unknown.Message));
        Assert.Equal((OperationStatus.Conflict, AttachmentService.ArchivedMessage), (archived.Status, archived.Message));
        Assert.Equal((OperationStatus.Conflict, AttachmentService.ArchivedMessage), (deleted.Status, deleted.Message));
        Assert.Single((await Attachments(other).ListAsync(system.Id)).Value!);
        await using var content = (await Attachments(other).OpenAsync(attachment.Id)).Value!.Content;
        Assert.Single(StoredFiles());
    }

    [Fact]
    public async Task A_records_attachments_are_listed_newest_first()
    {
        var system = await CreateSystemAsync();
        await UploadPngAsync(system.Id, "first.png");
        Clock.Advance(TimeSpan.FromMinutes(5));
        await UploadAsync(system.Id, "runbook.txt", "Restart the export."u8.ToArray());

        await using var db = Context();
        var list = (await Attachments(db).ListAsync(system.Id)).Value!;

        Assert.Equal(["runbook.txt", "first.png"], list.Select(a => a.FileName));
        Assert.Equal(("text/plain", false), (list[0].ContentType, list[0].Inline));
        Assert.Equal(AttachmentService.RecordMissingMessage, (await Attachments(db).ListAsync(Guid.NewGuid())).Message);
    }

    [Fact]
    public async Task An_attachment_opens_with_its_content_and_a_missing_file_is_reported()
    {
        var system = await CreateSystemAsync();
        var attachment = await UploadPngAsync(system.Id);
        await using var db = Context();

        var opened = (await Attachments(db).OpenAsync(attachment.Id)).Value!;
        using (var copy = new MemoryStream())
        {
            await using (opened.Content)
            {
                await opened.Content.CopyToAsync(copy);
            }

            Assert.Equal(PngBytes, copy.ToArray());
            Assert.Equal(attachment, opened.Attachment);
        }

        File.Delete(Assert.Single(StoredFiles()));
        Assert.Equal(AttachmentService.FileMissingMessage, (await Attachments(db).OpenAsync(attachment.Id)).Message);
        Assert.Equal(AttachmentService.AttachmentMissingMessage, (await Attachments(db).OpenAsync(Guid.NewGuid())).Message);
    }

    [Fact]
    public async Task An_attachment_the_record_still_uses_cannot_be_deleted()
    {
        var system = await CreateSystemAsync();
        var diagram = await UploadPngAsync(system.Id, "diagram.png");
        var photo = await UploadPngAsync(system.Id, "rack.png");
        await using (var db = Context())
        {
            var edit = Edit(system) with
            {
                Document = new()
                {
                    Values = Doc($$$"""{"diagrams":{"attachmentIds":["{{{diagram.Id}}}"]},"notes":"<p><img src=\"attachment:{{{photo.Id}}}\"></p>"}""").Values,
                    ExtraFields =
                    [
                        new FieldDefinition { Key = "diagrams", Section = "overview", Label = "Diagrams", Type = "attachment" },
                        new FieldDefinition { Key = "notes", Section = "overview", Label = "Notes", Type = "richText" },
                    ],
                },
            };
            var saved = await Records(db).UpdateAsync(system.Id, edit);
            Assert.True(saved.IsOk, Describe(saved));
        }

        await using var other = Context();
        Assert.All(
            [await Attachments(other).DeleteAsync(diagram.Id), await Attachments(other).DeleteAsync(photo.Id)],
            r => Assert.Equal((OperationStatus.Conflict, AttachmentService.InUseMessage), (r.Status, r.Message)));
        Assert.Equal(2, StoredFiles().Length);
    }

    [Fact]
    public async Task A_record_can_only_use_its_own_attachments()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var contract = await UploadPngAsync(erp.Id, "erp-contract.png");
        await using var db = Context();

        var edit = Edit(harbor) with
        {
            Document = new()
            {
                Values = Doc($$$"""{"diagrams":{"attachmentIds":["{{{contract.Id}}}"]}}""").Values,
                ExtraFields = [new FieldDefinition { Key = "diagrams", Section = "overview", Label = "Diagrams", Type = "attachment" }],
            },
        };
        var result = await Records(db).UpdateAsync(harbor.Id, edit);

        Assert.Equal(new FieldError("values.diagrams.attachmentIds[0]", "This attachment does not belong to this record."), Assert.Single(result.Errors));
    }

    /// <summary>Stores files, but cannot read them back, like a disk that fails after the write.</summary>
    private sealed class UnreadableStore(IAttachmentStore inner) : IAttachmentStore
    {
        public Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default) => inner.SaveAsync(content, maxBytes, cancellationToken);

        public Stream? OpenRead(string storagePath) => throw new IOException("The disk went away.");

        public void Delete(string storagePath) => inner.Delete(storagePath);
    }
}
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Audit;
using Vitals.Data.Knowledge;
```

with:

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Knowledge;
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
        Assert.NotNull(first.ServiceProvider.GetRequiredService<LinkService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<UserPreferencesService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<RecordService>(), first.ServiceProvider.GetRequiredService<RecordService>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<RecordService>(), second.ServiceProvider.GetRequiredService<RecordService>());
```

with:

```csharp
        Assert.NotNull(first.ServiceProvider.GetRequiredService<LinkService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<UserPreferencesService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<AttachmentService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<AuditService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<RecordService>(), first.ServiceProvider.GetRequiredService<RecordService>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<RecordService>(), second.ServiceProvider.GetRequiredService<RecordService>());
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: the build fails with `error CS0246: The type or namespace name 'AttachmentService' could not be found`.

- [ ] **Step 3: Add the service and register it**

Create `src/Vitals.Data/Attachments/AttachmentService.cs`:

```csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vitals.Core.Records;
using Vitals.Data.Entities;

namespace Vitals.Data.Attachments;

/// <summary>An attachment's metadata. <see cref="Inline"/>: browsers may show it in place (PNG, JPEG, GIF and WebP images).</summary>
public sealed record AttachmentDetails(
    Guid Id,
    Guid RecordId,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    bool Inline,
    DateTime UploadedAt,
    string UploadedBy);

/// <summary>An attachment with its content, open for reading. The caller disposes <see cref="Content"/>.</summary>
public sealed record AttachmentContent(AttachmentDetails Attachment, Stream Content);

/// <summary>
/// Files attached to a system or component (spec 4.5). An upload is checked before it is kept: an allowed extension, the
/// size limit, and content that matches the extension. The content type comes from the extension, never from the
/// upload. The file is stored under a generated name, then its row is saved (and audited); if that save fails the file
/// is removed again. Archived records are read-only: their attachments can be listed and downloaded, not added or
/// deleted. None of this touches the record itself (its stamp, UpdatedAt and archive batch stay as they are).
/// </summary>
public sealed class AttachmentService(
    VitalsDbContext db,
    IAttachmentStore store,
    IOptions<StorageOptions> options,
    TimeProvider clock,
    ICurrentUser user,
    ILogger<AttachmentService> logger)
{
    public const string RecordMissingMessage = "This system or component does not exist.";
    public const string AttachmentMissingMessage = "This attachment does not exist.";
    public const string ArchivedMessage = "This record is archived. Restore it before changing its attachments.";
    public const string InUseMessage = "This attachment is still used in the record. Remove it from the record first.";
    public const string FileMissingMessage = "This attachment's file is missing from storage.";

    private const string FilePath = "file";

    public async Task<OperationResult<AttachmentDetails>> UploadAsync(Guid recordId, string? fileName, Stream? content, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (content is null)
        {
            return OperationResult<AttachmentDetails>.Invalid(FilePath, "Choose a file to upload.");
        }

        if (FileTypes.CleanFileName(fileName) is not { } name)
        {
            return OperationResult<AttachmentDetails>.Invalid(FilePath, "The file needs a name.");
        }

        var extension = FileTypes.ExtensionOf(name);
        var allowed = settings.Extensions;
        if (!allowed.Contains(extension, StringComparer.Ordinal) || FileTypes.Find(extension) is not { } type)
        {
            return OperationResult<AttachmentDetails>.Invalid(FilePath, extension.Length == 0
                ? $"The file needs an extension. Allowed types: {string.Join(", ", allowed)}."
                : $".{extension} files are not allowed. Allowed types: {string.Join(", ", allowed)}.");
        }

        var record = await db.Records.AsNoTracking().Where(r => r.Id == recordId).Select(r => new { r.IsArchived }).SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return OperationResult<AttachmentDetails>.NotFound(RecordMissingMessage);
        }

        if (record.IsArchived)
        {
            return OperationResult<AttachmentDetails>.Conflict(ArchivedMessage);
        }

        if (await store.SaveAsync(content, settings.MaxAttachmentBytes, cancellationToken) is not { } stored)
        {
            return OperationResult<AttachmentDetails>.Invalid(FilePath, $"The file is larger than the limit of {settings.MaxSizeText}.");
        }

        // From here on the file is on disk: whatever goes wrong, it must not stay there without its row.
        AttachmentEntity attachment;
        try
        {
            if (Refusal(stored, type) is { } refusal)
            {
                store.Delete(stored.StoragePath);
                return OperationResult<AttachmentDetails>.Invalid(FilePath, refusal);
            }

            attachment = new AttachmentEntity
            {
                RecordId = recordId,
                FileName = name,
                ContentType = type.ContentType,
                SizeBytes = stored.SizeBytes,
                Sha256 = stored.Sha256,
                StoragePath = stored.StoragePath,
                UploadedAt = clock.GetUtcNow().UtcDateTime,
                UploadedBy = UserStamp.Name(user),
            };
            db.Attachments.Add(attachment);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            store.Delete(stored.StoragePath);
            throw;
        }

        return OperationResult<AttachmentDetails>.Ok(ToDetails(attachment));
    }

    /// <summary>A record's attachments, newest first.</summary>
    public async Task<OperationResult<IReadOnlyList<AttachmentDetails>>> ListAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        if (!await db.Records.AnyAsync(r => r.Id == recordId, cancellationToken))
        {
            return OperationResult<IReadOnlyList<AttachmentDetails>>.NotFound(RecordMissingMessage);
        }

        var attachments = await db.Attachments.AsNoTracking().Where(a => a.RecordId == recordId).ToListAsync(cancellationToken);
        return OperationResult<IReadOnlyList<AttachmentDetails>>.Ok(attachments
            .OrderByDescending(a => a.UploadedAt)
            .ThenBy(a => a.FileName, StringComparer.OrdinalIgnoreCase)
            .Select(ToDetails)
            .ToList());
    }

    /// <summary>The attachment with its content. A row whose file has gone is reported (and logged) as missing.</summary>
    public async Task<OperationResult<AttachmentContent>> OpenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var attachment = await db.Attachments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (attachment is null)
        {
            return OperationResult<AttachmentContent>.NotFound(AttachmentMissingMessage);
        }

        if (store.OpenRead(attachment.StoragePath) is not { } content)
        {
            logger.LogError("The file of attachment {AttachmentId} ({StoragePath}) is missing from storage.", attachment.Id, attachment.StoragePath);
            return OperationResult<AttachmentContent>.NotFound(FileMissingMessage);
        }

        return OperationResult<AttachmentContent>.Ok(new AttachmentContent(ToDetails(attachment), content));
    }

    /// <summary>
    /// Deletes an attachment that the record no longer uses (in an attachment field, or as an image in rich text). The
    /// row goes first, then the file, so a row never points at a missing file; a file that cannot be deleted is logged
    /// and left behind.
    /// </summary>
    public async Task<OperationResult<Guid>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var attachment = await db.Attachments.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (attachment is null)
        {
            return OperationResult<Guid>.NotFound(AttachmentMissingMessage);
        }

        var record = await db.Records.AsNoTracking().Where(r => r.Id == attachment.RecordId).Select(r => new { r.IsArchived, r.Document }).SingleAsync(cancellationToken);
        if (record.IsArchived)
        {
            return OperationResult<Guid>.Conflict(ArchivedMessage);
        }

        if (Mentions(RecordDocument.FromJson(record.Document).Values, id.ToString()))
        {
            return OperationResult<Guid>.Conflict(InUseMessage);
        }

        db.Attachments.Remove(attachment);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else deleted it first.
            db.ChangeTracker.Clear();
            return OperationResult<Guid>.Ok(id);
        }

        try
        {
            store.Delete(attachment.StoragePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The file of deleted attachment {AttachmentId} ({StoragePath}) could not be deleted.", attachment.Id, attachment.StoragePath);
        }

        return OperationResult<Guid>.Ok(id);
    }

    /// <summary>Why a stored upload cannot be kept, or null.</summary>
    private string? Refusal(StoredFile stored, FileType type)
    {
        if (stored.SizeBytes == 0)
        {
            return "The file is empty.";
        }

        using var content = store.OpenRead(stored.StoragePath) ?? throw new IOException("A file that was just stored could not be read back.");
        return type.Matches(content) ? null : $"The file's content is not a .{type.Extension} file.";
    }

    /// <summary>True when any text in the values contains <paramref name="id"/> (an attachment field or an image in rich text).</summary>
    private static bool Mentions(JsonNode? node, string id) => node switch
    {
        JsonObject obj => obj.Any(p => Mentions(p.Value, id)),
        JsonArray array => array.Any(item => Mentions(item, id)),
        JsonValue value => value.TryGetValue<string>(out var text) && text.Contains(id, StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    private static AttachmentDetails ToDetails(AttachmentEntity a) => new(
        a.Id,
        a.RecordId,
        a.FileName,
        a.ContentType,
        a.SizeBytes,
        a.Sha256,
        FileTypes.Find(FileTypes.ExtensionOf(a.FileName))?.Inline ?? false,
        a.UploadedAt,
        a.UploadedBy);
}
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Audit;
using Vitals.Data.Knowledge;
```

with:

```csharp
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Knowledge;
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
    /// Every context gets the <see cref="AuditInterceptor"/>, so every audited change writes its audit event. The secret
    /// keys are read from configuration (Secrets:ActiveKeyId, Secrets:Keys) when they are first needed; the API resolves
    /// <see cref="SecretKeyRing"/> at startup, so a missing or malformed key stops it there.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
```

with:

```csharp
    /// Every context gets the <see cref="AuditInterceptor"/>, so every audited change writes its audit event. The secret
    /// keys are read from configuration (Secrets:ActiveKeyId, Secrets:Keys) when they are first needed; the API resolves
    /// <see cref="SecretKeyRing"/> at startup, so a missing or malformed key stops it there. Attachments are stored on disk
    /// as <see cref="StorageOptions"/> says; the API binds those options from the Storage section and checks them at startup.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
        services.TryAddSingleton(_ => SecretKeyRing.FromConfiguration(configuration));
        services.TryAddSingleton<SecretProtector>();
        services.AddLogging();
```

with:

```csharp
        services.TryAddSingleton(_ => SecretKeyRing.FromConfiguration(configuration));
        services.TryAddSingleton<SecretProtector>();
        services.TryAddSingleton<IAttachmentStore, DiskAttachmentStore>();
        services.AddLogging();
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
        services.TryAddScoped<SecretValueService>();
        services.TryAddScoped<AuditService>();
        return services;
    }
```

with:

```csharp
        services.TryAddScoped<SecretValueService>();
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<AttachmentService>();
        return services;
    }
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 488, Skipped: 0, Total: 488`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Attachments/AttachmentService.cs src/Vitals.Data/ServiceCollectionExtensions.cs tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -m "feat(data): upload, list, open and delete a record's attachments

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: Storage settings at startup, and a body limit of the endpoint's own

Three pieces of API plumbing the endpoints of Task 5 need:
- **Settings.** `AddVitalsStorage` binds the Storage section, resolves a relative `AttachmentsPath` against the content root, and validates the settings when the host starts (`Problems()` from Task 1): a setting that allows SVG, or a type VITALS cannot check, stops startup with the reason. `CheckAttachmentsFolder` runs at startup, right after the secret key: it creates the folder and writes and deletes a probe file, so a folder VITALS cannot use stops startup (Critical) instead of failing the first upload (Decision 9).
- **Body limits.** `RequestLimits` keeps the API's 4 MB for every endpoint except one that carries `BodySizeLimit` metadata: that endpoint's limit and 413 title apply instead (Decision 6). `LimitFor` makes the choice, so it can be tested without an endpoint that uses it.
- **Test hosts.** `VitalsApiFactory` gives each factory its own temporary attachments folder and deletes it when the factory is disposed (derived factories share their parent's folder).

**Files:**
- Create: `src/Vitals.Api/Hosting/StorageSetup.cs`
- Modify: `src/Vitals.Api/Hosting/StartupWork.cs`, `src/Vitals.Api/Http/RequestLimits.cs`, `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/StorageSetupTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
/// <summary>
/// The API in the Testing environment: its own in-memory SQLite database, an admin account seeded with
/// <see cref="AdminPassword"/>, an in-memory secret key (never user-secrets), and a rate limit high enough never to get
/// in a test's way.
/// </summary>
public sealed class VitalsApiFactory : WebApplicationFactory<Program>
```

with:

```csharp
/// <summary>
/// The API in the Testing environment: its own in-memory SQLite database, an admin account seeded with
/// <see cref="AdminPassword"/>, an in-memory secret key (never user-secrets), attachments in a temporary folder that is
/// deleted with the factory, and a rate limit high enough never to get in a test's way.
/// </summary>
public sealed class VitalsApiFactory : WebApplicationFactory<Program>
```

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
    public static readonly string SecretKey = Convert.ToBase64String(Enumerable.Range(0, 32).Select(i => (byte)(i * 7)).ToArray());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
```

with:

```csharp
    public static readonly string SecretKey = Convert.ToBase64String(Enumerable.Range(0, 32).Select(i => (byte)(i * 7)).ToArray());

    /// <summary>Where this factory's hosts keep attachments (created on the first upload).</summary>
    public string AttachmentsPath { get; } = Path.Combine(Path.GetTempPath(), $"vitals-test-attachments-{Guid.CreateVersion7():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:AttachmentsPath", AttachmentsPath);
        builder.UseEnvironment("Testing");
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
```

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
        builder.UseSetting($"Secrets:Keys:{SecretKeyId}", SecretKey);
    }
}
```

with:

```csharp
        builder.UseSetting($"Secrets:Keys:{SecretKeyId}", SecretKey);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(AttachmentsPath))
        {
            Directory.Delete(AttachmentsPath, recursive: true);
        }
    }
}
```

Create `tests/Vitals.Api.Tests/StorageSetupTests.cs`:

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;
using Vitals.Data.Attachments;

namespace Vitals.Api.Tests;

public class StorageSetupTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void Test_hosts_keep_attachments_in_the_factorys_temporary_folder_which_startup_creates()
    {
        var options = factory.Services.GetRequiredService<IOptions<StorageOptions>>().Value;

        Assert.Equal(factory.AttachmentsPath, options.AttachmentsPath);
        Assert.Equal(25 * 1024 * 1024, options.MaxAttachmentBytes);
        Assert.True(Directory.Exists(factory.AttachmentsPath));
        Assert.Empty(Directory.GetFileSystemEntries(factory.AttachmentsPath));
    }

    [Fact]
    public void A_relative_folder_is_resolved_against_the_content_root()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = Path.GetTempPath(), EnvironmentName = "Testing" });
        builder.Environment.ContentRootPath = contentRoot;
        builder.Configuration["Storage:AttachmentsPath"] = "App_Data/attachments";
        builder.AddVitalsStorage();
        using var services = builder.Services.BuildServiceProvider();

        var options = services.GetRequiredService<IOptions<StorageOptions>>().Value;

        Assert.Equal(Path.Combine(contentRoot, "App_Data", "attachments"), options.AttachmentsPath);
        Assert.False(Directory.Exists(contentRoot));
    }

    [Fact]
    public void An_attachments_folder_that_cannot_be_written_stops_startup()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var locked = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(locked);
        File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            var logs = new LogCollector();
            var host = factory.With(("Storage:AttachmentsPath", Path.Combine(locked, "attachments")))
                .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

            var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

            Assert.Equal($"VITALS cannot write attachments to {Path.Combine(locked, "attachments")}. Set Storage:AttachmentsPath to a folder it can write.", error.Message);
            Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical && e.Category == StartupWork.LoggerName);
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Directory.Delete(locked, recursive: true);
        }
    }

    [Fact]
    public void Allowed_types_come_from_configuration()
    {
        var host = factory.With(("Storage:AllowedExtensions:0", "pdf"), ("Storage:AllowedExtensions:1", ".PNG"), ("Storage:MaxAttachmentBytes", "1048576"));

        var options = host.Services.GetRequiredService<IOptions<StorageOptions>>().Value;

        Assert.Equal(["pdf", "png"], options.Extensions);
        Assert.Equal("1 MB", options.MaxSizeText);
    }

    [Theory]
    [InlineData("Storage:AllowedExtensions:0", "svg", "Storage:AllowedExtensions may not include svg: files of that type can run scripts in a browser.")]
    [InlineData("Storage:AllowedExtensions:0", "dwg", "Storage:AllowedExtensions includes dwg, which VITALS cannot check.")]
    [InlineData("Storage:MaxAttachmentBytes", "0", "Storage:MaxAttachmentBytes must be from 1 to 1073741824.")]
    public void Settings_that_are_unsafe_or_unusable_stop_startup(string key, string value, string message)
    {
        var error = Assert.Throws<OptionsValidationException>(() => factory.With((key, value)).CreateClient());

        Assert.Contains(error.Failures, failure => failure.StartsWith(message, StringComparison.Ordinal));
    }

    [Fact]
    public void An_endpoint_with_its_own_body_limit_uses_it_and_its_title()
    {
        var upload = new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new BodySizeLimit(26_279_936, "The file is larger than the limit of 25 MB.")), "upload");
        var other = new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(), "other");

        Assert.Equal((26_279_936L, "The file is larger than the limit of 25 MB."), RequestLimits.LimitFor(upload, 4_194_304));
        Assert.Equal((4_194_304L, "The request is larger than the limit of 4,096 KB."), RequestLimits.LimitFor(other, 4_194_304));
        Assert.Equal((4_194_304L, "The request is larger than the limit of 4,096 KB."), RequestLimits.LimitFor(null, 4_194_304));
    }
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: the build fails with `error CS0246: The type or namespace name 'BodySizeLimit' could not be found` (and `CS0117` for `LimitFor`, `CS1061` for `AddVitalsStorage`).

- [ ] **Step 3: Bind and check the settings; honour an endpoint's own limit**

Create `src/Vitals.Api/Hosting/StorageSetup.cs`:

```csharp
using Microsoft.Extensions.Options;
using Vitals.Data.Attachments;

namespace Vitals.Api.Hosting;

/// <summary>
/// The Storage settings (spec 4.5): bound from configuration, a relative <c>AttachmentsPath</c> resolved against the
/// content root (the API project folder under <c>dotnet run</c>, as for the SQLite database), and checked when the host
/// starts, so a setting that allows SVG or HTML, or a type VITALS cannot check, stops startup with the reason. Startup
/// also checks that the folder can be written.
/// </summary>
public static class StorageSetup
{
    public static WebApplicationBuilder AddVitalsStorage(this WebApplicationBuilder builder)
    {
        var contentRoot = builder.Environment.ContentRootPath;
        builder.Services.AddOptions<StorageOptions>()
            .BindConfiguration(StorageOptions.Section)
            .PostConfigure(options =>
            {
                if (!string.IsNullOrWhiteSpace(options.AttachmentsPath) && !Path.IsPathRooted(options.AttachmentsPath))
                {
                    options.AttachmentsPath = Path.GetFullPath(Path.Combine(contentRoot, options.AttachmentsPath));
                }
            })
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<StorageOptions>, StorageOptionsValidation>();
        return builder;
    }

    /// <summary>
    /// Creates the attachments folder when it is missing and checks that VITALS can write and delete a file there, so a
    /// folder it cannot use stops startup (logged as Critical) instead of failing the first upload.
    /// </summary>
    public static void CheckAttachmentsFolder(IServiceProvider services, ILogger logger)
    {
        var folder = services.GetRequiredService<IOptions<StorageOptions>>().Value.AttachmentsPath;
        try
        {
            Directory.CreateDirectory(folder);
            var probe = Path.Combine(folder, $".write-check-{Guid.NewGuid():N}");
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var message = $"VITALS cannot write attachments to {folder}. Set {StorageOptions.Section}:AttachmentsPath to a folder it can write.";
            logger.LogCritical(ex, "{Problem} VITALS cannot start.", message);
            throw new InvalidOperationException(message, ex);
        }
    }

    private sealed class StorageOptionsValidation : IValidateOptions<StorageOptions>
    {
        public ValidateOptionsResult Validate(string? name, StorageOptions options) =>
            options.Problems() is { Count: > 0 } problems ? ValidateOptionsResult.Fail(problems) : ValidateOptionsResult.Success;
    }
}
```

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

```csharp
    /// <summary>
    /// The startup order of spec 3, as far as this phase goes: the secret key (created in Development when there is
    /// none), the database (kept alive when in memory, its folder created when it is a SQLite file), migrations, the
    /// roles, the admin account, then a warning about stored secret values whose key is gone. Reference and sample data
    /// (Phase 5) join here later.
    /// </summary>
    public static async Task InitializeVitalsAsync(this WebApplication app)
```

with:

```csharp
    /// <summary>
    /// The startup order of spec 3, as far as this phase goes: the secret key (created in Development when there is
    /// none), the attachments folder (created and checked), the database (kept alive when in memory, its folder created
    /// when it is a SQLite file), migrations, the roles, the admin account, then a warning about stored secret values
    /// whose key is gone. Reference and sample data (Phase 5) join here later.
    /// </summary>
    public static async Task InitializeVitalsAsync(this WebApplication app)
```

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

```csharp
        WarnWhenNotServedOverHttps(app, logger);
        SecretKeySetup.Resolve(app, logger);

        app.Services.GetRequiredService<SqliteKeepAlive>().Open();
```

with:

```csharp
        WarnWhenNotServedOverHttps(app, logger);
        SecretKeySetup.Resolve(app, logger);
        StorageSetup.CheckAttachmentsFolder(app.Services, logger);

        app.Services.GetRequiredService<SqliteKeepAlive>().Open();
```

In `src/Vitals.Api/Http/RequestLimits.cs`, replace:

```csharp
}

/// <summary>
/// The request body size limit and the rate limit on unsafe requests (design log, "Rich text is parsed under a time
/// budget"). Both apply under /api/v1 only. Reads are never rate limited.
/// </summary>
public static class RequestLimits
```

with:

```csharp
}

/// <summary>
/// Endpoint metadata for a body limit of its own (attachment uploads), instead of Api:Limits:MaxRequestBodyBytes,
/// with the title of its 413.
/// </summary>
public sealed record BodySizeLimit(long MaxBytes, string TooLargeTitle);

/// <summary>
/// The request body size limit and the rate limit on unsafe requests (design log, "Rich text is parsed under a time
/// budget"). Both apply under /api/v1 only. Reads are never rate limited. An endpoint with <see cref="BodySizeLimit"/>
/// metadata has that limit instead of the API's.
/// </summary>
public static class RequestLimits
```

In `src/Vitals.Api/Http/RequestLimits.cs`, replace:

```csharp
    public static IApplicationBuilder UseVitalsRequestLimits(this IApplicationBuilder app)
    {
        var limit = app.ApplicationServices.GetRequiredService<IOptions<ApiLimitsOptions>>().Value.MaxRequestBodyBytes;
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments(ApiPath))
            {
                if (context.Request.ContentLength > limit)
                {
                    context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                    await WriteProblemAsync(context, StatusCodes.Status413PayloadTooLarge, TooLargeTitle(limit));
                    return;
                }
```

with:

```csharp
    public static IApplicationBuilder UseVitalsRequestLimits(this IApplicationBuilder app)
    {
        var apiLimit = app.ApplicationServices.GetRequiredService<IOptions<ApiLimitsOptions>>().Value.MaxRequestBodyBytes;
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments(ApiPath))
            {
                var (limit, title) = LimitFor(context.GetEndpoint(), apiLimit);
                if (context.Request.ContentLength > limit)
                {
                    context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                    await WriteProblemAsync(context, StatusCodes.Status413PayloadTooLarge, title);
                    return;
                }
```

In `src/Vitals.Api/Http/RequestLimits.cs`, replace:

```csharp
    }

    private static PartitionedRateLimiter<HttpContext> CreateLimiter(ApiLimitsOptions limits) =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
```

with:

```csharp
    }

    /// <summary>The body limit of <paramref name="endpoint"/> and the title of its 413: its own, or the API's.</summary>
    public static (long Bytes, string Title) LimitFor(Endpoint? endpoint, long apiLimit) =>
        endpoint?.Metadata.GetMetadata<BodySizeLimit>() is { } own ? (own.MaxBytes, own.TooLargeTitle) : (apiLimit, TooLargeTitle(apiLimit));

    private static PartitionedRateLimiter<HttpContext> CreateLimiter(ApiLimitsOptions limits) =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
builder.AddVitalsAuth();
builder.AddVitalsDatabase();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
```

with:

```csharp
builder.AddVitalsAuth();
builder.AddVitalsDatabase();
builder.AddVitalsStorage();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 526, Skipped: 0, Total: 526`.

Every factory's folder is gone after the run:

Run: `ls "${TMPDIR:-/tmp}" | grep -c vitals-test || true`
Expected: `0`

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Hosting/StartupWork.cs src/Vitals.Api/Hosting/StorageSetup.cs src/Vitals.Api/Http/RequestLimits.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/StorageSetupTests.cs tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs
git commit -m "feat(api): storage settings checked at startup, and endpoints may have their own body limit

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: The attachment endpoints

Four routes in their own file (Decision 10), each one service call:
- **Upload** binds `IFormFile file`, so the OpenAPI document describes a form with one binary `file`. It carries `BodySizeLimit` (Task 4) and the same form limit, and `DisableAntiforgery()` turns off only the framework's own form check (Decision 7). `AuthSetup` now reads the antiforgery token from the header only, so a form is never parsed before its token is checked; a test sends the token as a form field and expects the antiforgery 400.
- **Download** writes the headers of Decision 5 and streams the file. It is documented as binary.
- **List** and **delete** are like the other record children.

The tests upload as a browser does (`MultipartFormDataContent`), with a misleading part content type to show it is ignored. They cover the 413 and the 400 of the body limit with a 1 MB limit of their own, and a 5 MB upload, larger than the API's 4 MB, that is accepted.

**Files:**
- Create: `src/Vitals.Api/Contracts/AttachmentContracts.cs`, `src/Vitals.Api/Endpoints/AttachmentEndpoints.cs`
- Modify: `src/Vitals.Api/Auth/AuthSetup.cs`, `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class AttachmentEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];
    private static readonly byte[] PdfBytes = "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n%%EOF"u8.ToArray();

    [Fact]
    public async Task An_editor_uploads_a_picture_and_anyone_who_reads_gets_it_back_inline()
    {
        var (editor, system) = await SystemAsync();

        var response = await editor.Client.PostAsync(Url(system), Form("harbor-architecture.png", PngBytes, "text/html"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var attachment = await response.JsonAsync();
        Assert.Equal($"/api/v1/attachments/{attachment.Id()}", response.Headers.Location?.OriginalString);
        Assert.Equal(("harbor-architecture.png", "image/png", 16L, true), (attachment["fileName"]!.GetValue<string>(), attachment["contentType"]!.GetValue<string>(), attachment["sizeBytes"]!.GetValue<long>(), attachment["inline"]!.GetValue<bool>()));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(PngBytes)), attachment["sha256"]!.GetValue<string>());
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);
        Assert.Equal(attachment.Id(), Assert.Single((await reader.Client.GetFromJsonAsync<JsonArray>(Url(system)))!)!.Id());
        var download = await reader.Client.GetAsync($"/api/v1/attachments/{attachment.Id()}");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(PngBytes, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal("image/png", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("harbor-architecture.png", download.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal("nosniff", Assert.Single(download.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("default-src 'none'; style-src 'unsafe-inline'; sandbox", Assert.Single(download.Headers.GetValues("Content-Security-Policy")));
        Assert.True(download.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task Other_files_download_as_attachments_under_a_safely_encoded_name()
    {
        var (editor, system) = await SystemAsync();
        var attachment = await UploadAsync(editor, system, "Vertrag für Q3 (Entwurf).pdf", PdfBytes);

        var download = await editor.Client.GetAsync($"/api/v1/attachments/{attachment.Id()}");

        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("Vertrag für Q3 (Entwurf).pdf", download.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal("nosniff", Assert.Single(download.Headers.GetValues("X-Content-Type-Options")));
    }

    [Theory]
    [InlineData("diagram.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" onload=\"alert(1)\"/>", ".svg files are not allowed. Allowed types: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip.")]
    [InlineData("runbook.html", "<script>alert(1)</script>", ".html files are not allowed. Allowed types: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip.")]
    [InlineData("contract.pdf", "<html><body>not a pdf</body></html>", "The file's content is not a .pdf file.")]
    public async Task Disallowed_or_disguised_files_are_validation_problems_at_file(string fileName, string content, string message)
    {
        var (editor, system) = await SystemAsync();

        var errors = await (await editor.Client.PostAsync(Url(system), Form(fileName, System.Text.Encoding.UTF8.GetBytes(content)))).ErrorsAsync();

        Assert.Equal([message], errors["file"]);
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>(Url(system)))!);
    }

    [Fact]
    public async Task An_upload_needs_a_file_part()
    {
        var (editor, system) = await SystemAsync();
        using var form = new MultipartFormDataContent { { new StringContent("hello"), "note" } };

        var errors = await (await editor.Client.PostAsync(Url(system), form)).ErrorsAsync();

        Assert.Equal(["Choose a file to upload."], errors["file"]);
    }

    [Fact]
    public async Task A_file_larger_than_the_apis_body_limit_but_within_the_attachment_limit_is_accepted()
    {
        var (editor, system) = await SystemAsync();
        var large = new byte[5 * 1024 * 1024];
        PngBytes.CopyTo(large, 0);

        var response = await editor.Client.PostAsync(Url(system), Form("site-photo.png", large));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(large.Length, (await response.JsonAsync())["sizeBytes"]!.GetValue<long>());
    }

    [Fact]
    public async Task A_file_over_the_attachment_limit_is_refused_with_the_limit_named()
    {
        var limited = factory.With(("Storage:MaxAttachmentBytes", "1048576"));
        var (editor, system) = await SystemAsync(limited);
        var tooLarge = new byte[2 * 1024 * 1024];
        var justOver = new byte[(1024 * 1024) + 1];
        PngBytes.CopyTo(tooLarge, 0);
        PngBytes.CopyTo(justOver, 0);

        var refused = await editor.Client.PostAsync(Url(system), Form("site-photo.png", tooLarge));
        var errors = await (await editor.Client.PostAsync(Url(system), Form("site-photo.png", justOver))).ErrorsAsync();

        Assert.Equal("The file is larger than the limit of 1 MB.", await refused.ProblemTitleAsync(HttpStatusCode.RequestEntityTooLarge));
        Assert.Equal(["The file is larger than the limit of 1 MB."], errors["file"]);
    }

    [Fact]
    public async Task Readers_cannot_upload_or_delete_and_uploads_need_the_antiforgery_token()
    {
        var (editor, system) = await SystemAsync();
        var attachment = await UploadAsync(editor, system, "harbor-architecture.png", PngBytes);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsync(Url(system), Form("rack.png", PngBytes))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync($"/api/v1/attachments/{attachment.Id()}")).StatusCode);
        editor.SendXsrfHeader = false;
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PostAsync(Url(system), Form("rack.png", PngBytes))).ProblemTitleAsync(HttpStatusCode.BadRequest));
        var tokenInTheForm = Form("rack.png", PngBytes);
        tokenInTheForm.Add(new StringContent(editor.XsrfToken!), "__RequestVerificationToken");
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PostAsync(Url(system), tokenInTheForm)).ProblemTitleAsync(HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.Unauthorized, (await new ApiSession(factory).Client.GetAsync($"/api/v1/attachments/{attachment.Id()}")).StatusCode);
    }

    [Fact]
    public async Task Archived_records_keep_their_attachments_readable_but_take_no_changes()
    {
        var (editor, system) = await SystemAsync();
        var attachment = await UploadAsync(editor, system, "harbor-architecture.png", PngBytes);
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");
        const string archived = "This record is archived. Restore it before changing its attachments.";

        Assert.Equal(archived, await (await editor.Client.PostAsync(Url(system), Form("rack.png", PngBytes))).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(archived, await (await editor.Client.DeleteAsync($"/api/v1/attachments/{attachment.Id()}")).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.GetAsync($"/api/v1/attachments/{attachment.Id()}")).StatusCode);
    }

    [Fact]
    public async Task An_attachment_used_by_the_record_stays_until_the_record_lets_go()
    {
        var (editor, system) = await SystemAsync();
        var attachment = await UploadAsync(editor, system, "harbor-architecture.png", PngBytes);
        var update = RecordApi.UpdateOf(system);
        update["values"] = new JsonObject { ["diagrams"] = new JsonObject { ["attachmentIds"] = new JsonArray(attachment.Id()) } };
        update["extraFields"] = new JsonArray(new JsonObject { ["key"] = "diagrams", ["section"] = "overview", ["label"] = "Diagrams", ["type"] = "attachment" });
        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).JsonAsync();

        var refused = await editor.Client.DeleteAsync($"/api/v1/attachments/{attachment.Id()}");

        Assert.Equal("This attachment is still used in the record. Remove it from the record first.", await refused.ProblemTitleAsync(HttpStatusCode.Conflict));
        var release = RecordApi.UpdateOf(saved);
        release["values"] = new JsonObject();
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", release)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await editor.Client.DeleteAsync($"/api/v1/attachments/{attachment.Id()}")).StatusCode);
        Assert.Equal("This attachment does not exist.", await (await editor.Client.GetAsync($"/api/v1/attachments/{attachment.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Uploads_and_deletes_are_in_the_records_history_and_leave_its_stamp_alone()
    {
        var (editor, system) = await SystemAsync();
        var attachment = await UploadAsync(editor, system, "harbor-architecture.png", PngBytes);
        await editor.Client.DeleteAsync($"/api/v1/attachments/{attachment.Id()}");

        var history = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{system.Id()}/audit"))!["items"]!.AsArray();
        var read = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}"))!;

        Assert.Equal(["delete", "create"], history.Where(e => e!["entityType"]!.GetValue<string>() == "Attachment").Select(e => e!["action"]!.GetValue<string>()));
        Assert.Equal(system.Stamp(), read.Stamp());
        Assert.Equal(system["updatedAt"]!.GetValue<DateTime>(), read["updatedAt"]!.GetValue<DateTime>());
    }

    [Fact]
    public async Task Unknown_records_and_attachments_are_not_found()
    {
        var (editor, _) = await SystemAsync();

        Assert.Equal("This system or component does not exist.", await (await editor.Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/attachments")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system or component does not exist.", await (await editor.Client.PostAsync($"/api/v1/records/{Guid.NewGuid()}/attachments", Form("rack.png", PngBytes))).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This attachment does not exist.", await (await editor.Client.GetAsync($"/api/v1/attachments/{Guid.NewGuid()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This attachment does not exist.", await (await editor.Client.DeleteAsync($"/api/v1/attachments/{Guid.NewGuid()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    private static string Url(JsonObject system) => $"/api/v1/records/{system.Id()}/attachments";

    /// <summary>A form with one file part named file, as a browser sends it. The part's content type is the client's, and is ignored.</summary>
    private static MultipartFormDataContent Form(string fileName, byte[] content, string contentType = "application/octet-stream")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    private static async Task<JsonObject> UploadAsync(ApiSession session, JsonObject system, string fileName, byte[] content)
    {
        var response = await session.Client.PostAsync(Url(system), Form(fileName, content));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.JsonAsync();
    }

    private async Task<(ApiSession Editor, JsonObject System)> SystemAsync(WebApplicationFactory<Program>? host = null)
    {
        host ??= factory;
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System));
    }
}
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "GET api/v1/records/{recordId:guid}/audit", Policies.CanRead },
        { "GET api/v1/audit", Policies.CanAdminister },
    };
```

with:

```csharp
        { "GET api/v1/records/{recordId:guid}/audit", Policies.CanRead },
        { "GET api/v1/audit", Policies.CanAdminister },
        { "GET api/v1/records/{recordId:guid}/attachments", Policies.CanRead },
        { "POST api/v1/records/{recordId:guid}/attachments", Policies.CanEdit },
        { "GET api/v1/attachments/{id:guid}", Policies.CanRead },
        { "DELETE api/v1/attachments/{id:guid}", Policies.CanEdit },
    };
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "put", "204")]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "delete", "204")]
    public void Operations_without_a_body_answer_204(string path, string method, string status)
    {
```

with:

```csharp
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "put", "204")]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "delete", "204")]
    [InlineData("/api/v1/attachments/{id}", "delete", "204")]
    public void Operations_without_a_body_answer_204(string path, string method, string status)
    {
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/records/{recordId}/audit", "get", new[] { "400", "401", "403", "404" })]
    [InlineData("/api/v1/audit", "get", new[] { "400", "401", "403" })]
    public void Operations_list_the_problems_they_can_answer(string path, string method, string[] statuses)
    {
```

with:

```csharp
    [InlineData("/api/v1/records/{recordId}/audit", "get", new[] { "400", "401", "403", "404" })]
    [InlineData("/api/v1/audit", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/records/{recordId}/attachments", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/records/{recordId}/attachments", "post", new[] { "400", "401", "403", "404", "409", "413", "429" })]
    [InlineData("/api/v1/attachments/{id}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/attachments/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    public void Operations_list_the_problems_they_can_answer(string path, string method, string[] statuses)
    {
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/records/{recordId}/reviews", "post", "AddedReviewResponse")]
    [InlineData("/api/v1/records/{recordId}/links", "post", "RecordLinkResponse")]
    public void Creates_answer_201_with_their_schema(string path, string method, string schema)
    {
```

with:

```csharp
    [InlineData("/api/v1/records/{recordId}/reviews", "post", "AddedReviewResponse")]
    [InlineData("/api/v1/records/{recordId}/links", "post", "RecordLinkResponse")]
    [InlineData("/api/v1/records/{recordId}/attachments", "post", "AttachmentResponse")]
    public void Creates_answer_201_with_their_schema(string path, string method, string schema)
    {
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/records/{recordId}/reviews", "get", "ReviewResponse")]
    [InlineData("/api/v1/records/{recordId}/links", "get", "RecordLinkResponse")]
    public void Lists_name_their_item_schema(string path, string method, string schema)
    {
```

with:

```csharp
    [InlineData("/api/v1/records/{recordId}/reviews", "get", "ReviewResponse")]
    [InlineData("/api/v1/records/{recordId}/links", "get", "RecordLinkResponse")]
    [InlineData("/api/v1/records/{recordId}/attachments", "get", "AttachmentResponse")]
    public void Lists_name_their_item_schema(string path, string method, string schema)
    {
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    }

    [Fact]
    public void The_component_tree_refers_to_itself()
```

with:

```csharp
    }

    [Fact]
    public void An_upload_is_a_form_with_one_file_and_a_download_is_binary()
    {
        var form = Document()["paths"]!["/api/v1/records/{recordId}/attachments"]!["post"]!["requestBody"]!["content"]!["multipart/form-data"]!["schema"]!;
        var download = Response("/api/v1/attachments/{id}", "get", "200")["content"]!["application/octet-stream"]!["schema"]!;

        Assert.Equal("#/components/schemas/IFormFile", form["properties"]!["file"]!["$ref"]!.GetValue<string>());
        Assert.Equal("binary", Schema("IFormFile")["format"]!.GetValue<string>());
        Assert.Equal("binary", Schema(download["$ref"]!.GetValue<string>().Split('/')[^1])["format"]!.GetValue<string>());
    }

    [Fact]
    public void The_component_tree_refers_to_itself()
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 25, Passed: 526, Skipped: 0, Total: 551`: the thirteen `AttachmentEndpointsTests`, the four new policy rows and eight new `BuildTimeDocumentTests` rows and facts.

- [ ] **Step 3: Add the contract and the endpoints, and read the antiforgery token from the header only**

Create `src/Vitals.Api/Contracts/AttachmentContracts.cs`:

```csharp
using Vitals.Data.Attachments;

namespace Vitals.Api.Contracts;

/// <summary>
/// An attachment's metadata. Download it from <c>GET /api/v1/attachments/{id}</c>; rich text refers to it as
/// <c>attachment:{id}</c> and an attachment field by its id.
/// </summary>
/// <param name="ContentType">Derived from the file's extension, never taken from the upload.</param>
/// <param name="Sha256">The SHA-256 of the content, lower-case hex.</param>
/// <param name="Inline">True for PNG, JPEG, GIF and WebP images, which browsers may show in place; everything else downloads.</param>
public sealed record AttachmentResponse(
    Guid Id,
    Guid RecordId,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    bool Inline,
    DateTime UploadedAt,
    string UploadedBy)
{
    public static AttachmentResponse From(AttachmentDetails a) =>
        new(a.Id, a.RecordId, a.FileName, a.ContentType, a.SizeBytes, a.Sha256, a.Inline, a.UploadedAt, a.UploadedBy);
}
```

Create `src/Vitals.Api/Endpoints/AttachmentEndpoints.cs`:

```csharp
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Data.Attachments;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Attachments (spec 4.5, 5). An upload is one multipart part named <c>file</c>; its body limit is
/// Storage:MaxAttachmentBytes (plus room for the multipart framing), not the API's 4 MB. Downloads are never sniffed
/// (<c>X-Content-Type-Options: nosniff</c>), run nothing (a sandboxing Content-Security-Policy), are never stored by a
/// cache (<c>no-store</c>) and are attachments, except PNG, JPEG, GIF and WebP images, which are inline so records can
/// show them.
/// </summary>
public static class AttachmentEndpoints
{
    /// <summary>Room for the multipart boundaries and the part's headers around the file.</summary>
    public const long MultipartAllowanceBytes = 64 * 1024;

    /// <summary>A downloaded file can load nothing, run nothing and is treated as a unique origin.</summary>
    public const string ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; sandbox";

    public static RouteGroupBuilder MapAttachmentEndpoints(this RouteGroupBuilder api)
    {
        // While the build writes the OpenAPI document, the defaults stand in: a build machine's settings must not fail it.
        var storage = BuildTimeDocument.IsGenerating
            ? new StorageOptions()
            : ((IEndpointRouteBuilder)api).ServiceProvider.GetRequiredService<IOptions<StorageOptions>>().Value;
        var uploadLimit = storage.MaxAttachmentBytes + MultipartAllowanceBytes;

        var ofRecord = api.MapGroup("/records/{recordId:guid}/attachments").WithTags("Attachments");

        ofRecord.MapGet("", async (Guid recordId, AttachmentService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ListAsync(recordId, cancellationToken), list => list.Select(AttachmentResponse.From).ToList()))
            .Produces<List<AttachmentResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListAttachments")
            .WithSummary("A record's attachments, newest first.");

        ofRecord.MapPost("", async (Guid recordId, IFormFile? file, AttachmentService service, CancellationToken cancellationToken) =>
            {
                await using var content = file?.OpenReadStream();
                return ApiResults.Created(
                    await service.UploadAsync(recordId, file?.FileName, content, cancellationToken),
                    AttachmentResponse.From,
                    attachment => $"/api/v1/attachments/{attachment.Id}");
            })
            .RequireAuthorization(Policies.CanEdit)

            // The framework would check the antiforgery token again for a form, and fail without its own middleware.
            // UseVitalsAntiforgery has already checked it, as for every POST under /api/v1, before the form is read.
            .DisableAntiforgery()
            .WithMetadata(new BodySizeLimit(uploadLimit, $"The file is larger than the limit of {storage.MaxSizeText}."))
            .WithFormOptions(multipartBodyLengthLimit: uploadLimit)
            .Produces<AttachmentResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .WithName("UploadAttachment")
            .WithSummary($"Attaches a file to the record: one multipart part named file. Allowed by default: {string.Join(", ", StorageOptions.DefaultExtensions)}; the content must match the extension. The size limit is Storage:MaxAttachmentBytes (25 MB by default).");

        var attachments = api.MapGroup("/attachments").WithTags("Attachments");

        attachments.MapGet("/{id:guid}", async (Guid id, AttachmentService service, HttpResponse response, CancellationToken cancellationToken) =>
            {
                var opened = await service.OpenAsync(id, cancellationToken);
                if (!opened.IsOk)
                {
                    return ApiResults.Problem(opened);
                }

                var attachment = opened.Value.Attachment;
                var disposition = new ContentDispositionHeaderValue(attachment.Inline ? "inline" : "attachment");
                disposition.SetHttpFileName(attachment.FileName);
                response.Headers.ContentDisposition = disposition.ToString();
                response.Headers.XContentTypeOptions = "nosniff";
                response.Headers.ContentSecurityPolicy = ContentSecurityPolicy;

                // Attachments are only for signed-in readers: no browser or proxy keeps a copy.
                response.Headers.CacheControl = "no-store";
                return TypedResults.Stream(opened.Value.Content, attachment.ContentType);
            })
            .Produces<Stream>(StatusCodes.Status200OK, "application/octet-stream")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("DownloadAttachment")
            .WithSummary("The file, with the content type of its extension. Images (PNG, JPEG, GIF, WebP) are inline; everything else is a download.");

        attachments.MapDelete("/{id:guid}", async (Guid id, AttachmentService service, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await service.DeleteAsync(id, cancellationToken)))
            .RequireAuthorization(Policies.CanEdit)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("DeleteAttachment")
            .WithSummary("Deletes an attachment and its file. Refused while the record uses it (in an attachment field or an image in rich text) and while the record is archived.");

        return api;
    }
}
```

In `src/Vitals.Api/Auth/AuthSetup.cs`, replace:

```csharp
        services.AddAntiforgery(options =>
        {
            options.HeaderName = AntiforgeryTokens.HeaderName;
            options.Cookie.Name = AntiforgeryCookieName;
            options.Cookie.SameSite = SameSiteMode.Strict;
```

with:

```csharp
        services.AddAntiforgery(options =>
        {
            // The token travels in the header only (spec 5). Never read it from a form: that would parse a whole upload
            // before the token is checked.
            options.HeaderName = AntiforgeryTokens.HeaderName;
            options.SuppressReadingTokenFromFormBody = true;
            options.Cookie.Name = AntiforgeryCookieName;
            options.Cookie.SameSite = SameSiteMode.Strict;
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
api.MapSecretEndpoints();
api.MapAuditEndpoints();

app.Run();
```

with:

```csharp
api.MapSecretEndpoints();
api.MapAuditEndpoints();
api.MapAttachmentEndpoints();

app.Run();
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 551, Skipped: 0, Total: 551`.

Run: `ls "${TMPDIR:-/tmp}" | grep -c vitals-test || true`
Expected: `0`

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Auth/AuthSetup.cs src/Vitals.Api/Contracts/AttachmentContracts.cs src/Vitals.Api/Endpoints/AttachmentEndpoints.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs
git commit -m "feat(api): upload, list, download and delete attachments

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: README, a clean build and a real end-to-end run

The README shows how to upload and download from a script, lists the Storage settings and adds the deployment notes (an absolute folder outside the application, backups and free space, the IIS request limit). Then everything is built and tested from clean, and a real run goes through all of Phase 4: a record with a secret, its value stored and revealed, a picture uploaded and downloaded, an SVG refused, and the record's history.

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Document attachments**

In `README.md`, replace:

```markdown
Every change to records, templates, knowledge entries, reviews, links, secret values (never the values), lookups, settings, users and their roles (never passwords) is recorded in the audit log, in the same transaction as the change. `GET records/{id}/audit` is a record's history, for every reader. `GET audit` is the whole log, for administrators, filtered by `entityType`, `entityId`, `recordId`, `userId`, `action`, `from` and `to`; `GET /api/v1/audit?action=passwordReset` finds every password reset (who reset it is `userId`, whose password is `entityId`). Events are kept for good: there is no retention period yet.

## Configuration
```

with:

````markdown
Every change to records, templates, knowledge entries, reviews, links, secret values (never the values), lookups, settings, users and their roles (never passwords) is recorded in the audit log, in the same transaction as the change. `GET records/{id}/audit` is a record's history, for every reader. `GET audit` is the whole log, for administrators, filtered by `entityType`, `entityId`, `recordId`, `userId`, `action`, `from` and `to`; `GET /api/v1/audit?action=passwordReset` finds every password reset (who reset it is `userId`, whose password is `entityId`). Events are kept for good: there is no retention period yet.

## Attachments

Files are attached to a system or component one at a time, as a multipart form with one part named `file`, and refer to it by id from an attachment field, or as `attachment:{id}` in rich text. Continuing the scripts above:

```bash
ATTACHMENT=$(curl -sk -c jar -b jar -H "X-XSRF-TOKEN: $(token)" -F "file=@harbor-architecture.png" $B/records/$ID/attachments | jq -r .id)
curl -sk -b jar $B/records/$ID/attachments | jq '.[] | {fileName, contentType, sizeBytes}'
curl -sk -b jar -o downloaded.png $B/attachments/$ATTACHMENT
```

The extension must be allowed (`Storage:AllowedExtensions`) and the content must match it: a PNG must really be a PNG. SVG and HTML are never allowed. The content type always comes from the extension. Downloads are sent with `X-Content-Type-Options: nosniff` and a Content-Security-Policy that runs nothing; PNG, JPEG, GIF and WebP images are shown inline and everything else downloads. An attachment that the record still uses cannot be deleted, and archived records keep their attachments readable but take no changes.

## Configuration
````

In `README.md`, replace:

```markdown
| `Secrets:Keys:{keyId}` | Development: created in user-secrets on the first run | A 32-byte key, base64-encoded, that secret values are encrypted with (AES-256-GCM). Required outside Development: without one the API does not start. A key id is up to 64 letters, digits, dots, dashes and underscores. |
| `Secrets:ActiveKeyId` | Development: created with the key | The key new values are encrypted with. Values written with other configured keys stay readable. |

Passwords need at least 12 characters, with a digit, a lower-case letter, an upper-case letter and a symbol (ASP.NET Core Identity's defaults, with a longer minimum). Five failed sign-ins lock an account for 15 minutes; an administrator's password reset unlocks it.
```

with:

```markdown
| `Secrets:Keys:{keyId}` | Development: created in user-secrets on the first run | A 32-byte key, base64-encoded, that secret values are encrypted with (AES-256-GCM). Required outside Development: without one the API does not start. A key id is up to 64 letters, digits, dots, dashes and underscores. |
| `Secrets:ActiveKeyId` | Development: created with the key | The key new values are encrypted with. Values written with other configured keys stay readable. |
| `Storage:AttachmentsPath` | `App_Data/attachments` | The folder attachments are stored in, under generated names. A relative path is relative to the API project folder. |
| `Storage:MaxAttachmentBytes` | `26214400` (25 MB) | The largest file. An upload has this limit (plus 64 KB for the form) instead of `Api:Limits:MaxRequestBodyBytes`. At most 1 GB. |
| `Storage:AllowedExtensions` | `png`, `jpg`, `jpeg`, `gif`, `webp`, `pdf`, `docx`, `xlsx`, `pptx`, `txt`, `csv`, `vsdx`, `zip` | A list (`Storage__AllowedExtensions__0=pdf` as an environment variable) that replaces the default. VITALS can also check `bmp`, `tif`, `tiff`, `doc`, `xls`, `ppt`, `msg`, `log` and `md`; anything else, and SVG or HTML in any case, stops startup. |

Passwords need at least 12 characters, with a digit, a lower-case letter, an upper-case letter and a symbol (ASP.NET Core Identity's defaults, with a longer minimum). Five failed sign-ins lock an account for 15 minutes; an administrator's password reset unlocks it.
```

In `README.md`, replace:

```markdown
- SQLite: if a process is killed in the middle of a migration, a leftover row in the `__EFMigrationsLock` table can stop the next start. Delete that row.
- Set the secret key as environment variables or in a secret store, never in a file in the repository. Make a key with `openssl rand -base64 32`, then set `Secrets__ActiveKeyId=k1` and `Secrets__Keys__k1=<the key>`. Back the key up with the database backups: secret values cannot be read without it.
- To rotate the key, add a new one (`Secrets__Keys__k2`) and make it the active one (`Secrets__ActiveKeyId=k2`). New values use the new key; values stored before stay readable while the old key is configured, and the API warns at startup about stored values whose key is missing. Re-encrypting old values with the new key is not available yet, so keep old keys. Revealing a value whose key is no longer configured (or whose stored bytes were changed) answers 409; the reason is in the API's log. Key ids ignore case: `K1` and `k1` are the same key.
```

with:

```markdown
- SQLite: if a process is killed in the middle of a migration, a leftover row in the `__EFMigrationsLock` table can stop the next start. Delete that row.
- Set the secret key as environment variables or in a secret store, never in a file in the repository. Make a key with `openssl rand -base64 32`, then set `Secrets__ActiveKeyId=k1` and `Secrets__Keys__k1=<the key>`. Back the key up with the database backups: secret values cannot be read without it.
- Set `Storage:AttachmentsPath` to an absolute folder outside the application folder, so a redeployment that replaces the application folder cannot delete the attachments, and outside any folder a web server publishes. The API creates the folder if needed and does not start when it cannot write there. Back it up with the database: the database holds each file's name and hash, the folder holds its content. Watch its free space: nothing limits how much the editors upload in total.
- Behind IIS, raise the request filtering limit (`maxAllowedContentLength` in `web.config`, 30 MB by default) to at least `Storage:MaxAttachmentBytes` plus 64 KB, or larger uploads are refused before they reach VITALS.
- To rotate the key, add a new one (`Secrets__Keys__k2`) and make it the active one (`Secrets__ActiveKeyId=k2`). New values use the new key; values stored before stay readable while the old key is configured, and the API warns at startup about stored values whose key is missing. Re-encrypting old values with the new key is not available yet, so keep old keys. Revealing a value whose key is no longer configured (or whose stored bytes were changed) answers 409; the reason is in the API's log. Key ids ignore case: `K1` and `k1` are the same key.
```

In `README.md`, replace:

```markdown
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values and the audit log). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery and the HTTP endpoints. |
```

with:

```markdown
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments and the audit log). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery and the HTTP endpoints. |
```

- [ ] **Step 2: Build and test from clean**

```bash
dotnet clean Vitals.slnx
```

Run: `dotnet build Vitals.slnx`
Expected: `Build succeeded.`, `0 Warning(s)` and `0 Error(s)`

Run: `dotnet test Vitals.slnx`
Expected: `Passed: 429, Skipped: 0, Total: 429`, `Passed: 488, Skipped: 0, Total: 488` and `Passed: 551, Skipped: 0, Total: 551` for `Vitals.Core.Tests` (unchanged), `Vitals.Data.Tests` (396 at the start) and `Vitals.Api.Tests` (518).

No database files, test folders or attachments are left behind by the build or the tests:

Run: `find . -name '*.db' -not -path './.git/*' -not -path './src/Vitals.Api/App_Data/*' | wc -l | tr -d ' ' && ls "${TMPDIR:-/tmp}" | grep -c vitals-test || true`
Expected:

```
0
0
```

- [ ] **Step 3: Exercise Phase 4 on the running API**

Stop any API you are running first: this run uses port 5180, and the last step stops every `src/Vitals.Api` process. Start the API with the `http` profile on a database and an attachments folder of its own, with a secret key in environment variables, so the run starts empty, leaves the development data alone and writes nothing to your user-secrets:

```bash
rm -rf /tmp/vitals-smoke.db /tmp/vitals.jar /tmp/vitals-smoke-files
export Secrets__ActiveKeyId=smoke Secrets__Keys__smoke=$(openssl rand -base64 32)
ConnectionStrings__Vitals="Data Source=/tmp/vitals-smoke.db" Storage__AttachmentsPath=/tmp/vitals-smoke-files dotnet run --project src/Vitals.Api --launch-profile http > /tmp/vitals-api.log 2>&1 &
for i in $(seq 1 90); do curl -s -o /dev/null http://localhost:5180/api/v1/health && break; sleep 1; done
grep -E "Created the administrator|Now listening" /tmp/vitals-api.log
```

Expected:

```
      Created the administrator account 'admin'.
      Now listening on: http://localhost:5180
```

Sign in as `admin`, add the lookups a system needs and a template with a secret field and an attachment field, create a system, store and reveal its secret's value, upload a picture and download it, try an SVG, and read the record's history:

```bash
B=http://localhost:5180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' /tmp/vitals.jar; }
send() { curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }
curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -o /dev/null -w "antiforgery %{http_code}\n" $B/auth/antiforgery
send -o /dev/null -w "login %{http_code}\n" $B/auth/login -d '{"userName":"admin","password":"Vitals-Admin-1"}'
send -X PUT -o /dev/null -w "system types %{http_code}\n" $B/lookups/SystemType -d '{"expectedVersion":0,"values":[{"code":"Vended","label":"Vended","sortOrder":10,"isActive":true,"reviewCycleDays":null,"inverseLabel":null}]}'
send -X PUT -o /dev/null -w "system classes %{http_code}\n" $B/lookups/SystemClass -d '{"expectedVersion":0,"values":[{"code":"A","label":"A","sortOrder":10,"isActive":true,"reviewCycleDays":90,"inverseLabel":null}]}'
TEMPLATE=$(send $B/templates -d '{"name":"Vended System","appliesTo":"system","sections":[{"key":"access","title":"Access","order":40}],"fields":[{"key":"apiKey","section":"access","label":"API key","type":"secret","order":10},{"key":"diagrams","section":"access","label":"Diagrams","type":"attachment","order":20}]}' | jq -r .id)
SYSTEM=$(send $B/systems -d "{\"name\":\"Harbor HR\",\"typeCode\":\"Vended\",\"classCode\":\"A\",\"templateId\":\"$TEMPLATE\",\"values\":{\"apiKey\":{\"name\":\"Northwind API key\",\"usedBy\":\"Payroll export\"}}}")
ID=$(echo "$SYSTEM" | jq -r .id); SECRET=$(echo "$SYSTEM" | jq -r .values.apiKey.id)
echo "created: $(echo "$SYSTEM" | jq -c '{name, apiKey: (.values.apiKey | {name, hasStoredValue})}')"
send -X PUT -o /dev/null -w "set secret %{http_code}\n" $B/records/$ID/secrets/apiKey/$SECRET -d '{"value":"nw-live-0042"}'
echo "reveal: $(send -X POST $B/records/$ID/secrets/apiKey/$SECRET/reveal | jq -c .)"
echo "read: $(curl -s -b /tmp/vitals.jar $B/systems/$ID | jq -c '{hasStoredValue: .values.apiKey.hasStoredValue}')"
echo "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==" | base64 --decode > /tmp/vitals-smoke-architecture.png
UPLOADED=$(curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -H "X-XSRF-TOKEN: $(token)" -F "file=@/tmp/vitals-smoke-architecture.png;filename=harbor-architecture.png" $B/records/$ID/attachments)
ATTACHMENT=$(echo "$UPLOADED" | jq -r .id)
echo "uploaded: $(echo "$UPLOADED" | jq -c '{fileName, contentType, sizeBytes, inline}')"
curl -s -b /tmp/vitals.jar -D /tmp/vitals-smoke-headers.txt -o /tmp/vitals-smoke-downloaded.png $B/attachments/$ATTACHMENT
grep -iE "^(content-type|content-disposition|x-content-type-options):" /tmp/vitals-smoke-headers.txt | tr -d '\r'
cmp -s /tmp/vitals-smoke-architecture.png /tmp/vitals-smoke-downloaded.png && echo "download: same bytes"
printf '<svg xmlns="http://www.w3.org/2000/svg" onload="alert(1)"/>' > /tmp/vitals-smoke-diagram.svg
curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -H "X-XSRF-TOKEN: $(token)" -F "file=@/tmp/vitals-smoke-diagram.svg" -o /tmp/vitals-smoke-svg.json -w "svg upload %{http_code} " $B/records/$ID/attachments; jq -c .errors.file /tmp/vitals-smoke-svg.json
echo "audit:"; curl -s -b /tmp/vitals.jar "$B/records/$ID/audit" | jq -c '.items[] | {action, entityType, userName}'
echo "secret in the log: $(grep -c 'nw-live-0042' /tmp/vitals-api.log), files stored: $(ls /tmp/vitals-smoke-files | wc -l | tr -d ' ')"
```

Expected:

```
antiforgery 204
login 200
system types 200
system classes 200
created: {"name":"Harbor HR","apiKey":{"name":"Northwind API key","hasStoredValue":false}}
set secret 204
reveal: {"value":"nw-live-0042"}
read: {"hasStoredValue":true}
uploaded: {"fileName":"harbor-architecture.png","contentType":"image/png","sizeBytes":70,"inline":true}
Content-Type: image/png
Content-Disposition: inline; filename=harbor-architecture.png; filename*=UTF-8''harbor-architecture.png
X-Content-Type-Options: nosniff
download: same bytes
svg upload 400 [".svg files are not allowed. Allowed types: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip."]
audit:
{"action":"create","entityType":"Attachment","userName":"Administrator"}
{"action":"reveal","entityType":"SecretValue","userName":"Administrator"}
{"action":"create","entityType":"SecretValue","userName":"Administrator"}
{"action":"create","entityType":"System","userName":"Administrator"}
secret in the log: 0, files stored: 1
```

Stop the API and remove the run's files:

```bash
pkill -f "src/Vitals.Api"
unset Secrets__ActiveKeyId Secrets__Keys__smoke
rm -rf /tmp/vitals-smoke.db /tmp/vitals.jar /tmp/vitals-smoke-files /tmp/vitals-api.log /tmp/vitals-smoke-architecture.png /tmp/vitals-smoke-downloaded.png /tmp/vitals-smoke-headers.txt /tmp/vitals-smoke-diagram.svg /tmp/vitals-smoke-svg.json
```

- [ ] **Step 4: Commit**

```bash
git add README.md
git commit -m "docs: README covers attachments

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Phase 4b exit criteria

- `dotnet build Vitals.slnx` reports 0 warnings, and `dotnet test Vitals.slnx` is all green: 429 Core, 488 Data and 551 Api tests.
- No schema change in this phase: no new migration.
- **Endpoints** (under `/api/v1`, inside the group): `GET records/{recordId}/attachments` and `GET attachments/{id}` (CanRead), `POST records/{recordId}/attachments` and `DELETE attachments/{id}` (CanEdit).
- **Uploads:** one multipart part `file`, up to `Storage:MaxAttachmentBytes` (25 MB by default; 413 above it with the limit named, before the body is read); an allowed extension that VITALS can check; content that matches the extension; never SVG or HTML; stored under a generated name with its size and SHA-256; the antiforgery token read from the header only.
- **Downloads:** the content type of the extension, `nosniff`, a sandboxing Content-Security-Policy, `no-store`, inline only for PNG, JPEG, GIF and WebP, `filename` and `filename*`.
- **Records:** archived records refuse uploads and deletes but keep their attachments readable; an attachment the record uses cannot be deleted; nothing touches the record's stamp or `UpdatedAt`; uploads and deletes are in the record's history without storage names.
- **Startup:** Storage settings that allow script types or types VITALS cannot check stop startup, and so does an attachments folder VITALS cannot write. Tests leave no files behind.
- A real `dotnet run` stores and reveals a secret value, uploads and downloads a picture, refuses an SVG and shows the record's history (Task 6).
- [ ] **Still open from Phase 3a:** the first run on a Windows development machine against a real SQL Server, as described in the Phase 3a exit criteria.

## Next: Phase 5 (seeding and the Angular scaffold)

Phase 5 should know the following.

**Seeding:**
- Reference and sample data go in `StartupWork.InitializeVitalsAsync`, after migrations, the roles and the admin account (the secret key and the attachments folder are settled before migrations).
- Sample secret values ("obviously fake strings", spec 7) are stored with `SecretValueService.SetAsync`, acting as `SystemUser`, once the sample records exist; the secrets must already be in their saved documents. Seeding writes audit events like any other change.
- Sample attachments, if any, go through `AttachmentService.UploadAsync`, so they are checked, hashed and audited; a sample diagram must be a real PNG.

**The client (generated from `artifacts/openapi/Vitals.Api.json`):**
- Secret values show `hasStoredValue`; the edit form saves the record first and then `PUT`s each new value. Reveal is a POST: it needs the `X-XSRF-TOKEN` header, and the value it returns must not be kept.
- Upload with `FormData` and one part named `file`, and the `X-XSRF-TOKEN` header (a token in the form is not read). Show `inline` attachments with an `<img>` whose `src` is `/api/v1/attachments/{id}`; link to the others for download. Rich text images are `attachment:{id}`, which the viewer maps to the same URL.
- A record's history is `GET records/{id}/audit`; `changes` is an open JSON object (Phase 4a Decision 4).
- Serving the SPA: add `X-Content-Type-Options: nosniff` and the other security headers for the SPA's own files (3b deployment notes).

**Left open by Phase 4:**
- Re-encrypting stored secret values with a new active key; audit retention; a link in the To record's history (Phase 4a).
- Checking `attachment:` images in rich text against the record, and for knowledge entries; a disk quota for attachments; deleting files that a crash left without a row (Phase 4b).

**Deployment (before the first server install):**
- `Secrets__ActiveKeyId` and `Secrets__Keys__<id>` outside the repository, backed up with the database; `Storage__AttachmentsPath` as an absolute folder outside the application folder, backed up with the database; IIS `maxAllowedContentLength` at least `Storage:MaxAttachmentBytes` plus 64 KB.
- Persist the data protection keys, handle forwarded headers behind a reverse proxy (restricted to known proxies), and use SQL Server 2016 or later.

**Sub-project 5 (reminders):** settings that hold secrets (the SMTP password) must be redacted in the audit rules or kept out of `AppSettings` (Phase 4a "Next").

**Sub-project 6 (SSO and the history view):** the history view reads `GET audit` with its filters; SSO users write audit events under their own ids like local ones; linking an external login to an account must be audited before SSO ships (Phase 4a "Next").

## Status at merge (recorded after execution)

- **Final counts:** Core 429, Data 514, Api 557, with 0 warnings.
- **Changes after review:**
  - **ZIP checks:** a Zip64 marker of any kind is refused (Decision 4 is superseded by the design log entry "ZIP-based uploads are checked without decompressing anything"). Office packages containing `vbaProject.bin` are refused. Plain `.zip` uploads get the same directory size guard.
  - **File names:** Unicode format characters are dropped, and trailing dots and spaces are trimmed until stable.
  - **Storage:** `FileShare.Delete` on reads, for Windows. Clean-up failures are logged instead of hiding the original error.
  - **Upload responses:** a chunked upload over the limit gets the same 413 title. 415 is documented.
  - **README:** `ASPNETCORE_TEMP` and free-space notes.
- **After the final review:** plain `.zip` uploads really read their directory. An upload may carry at most 16 extra form values of 16 KB each, or it is refused with a 400 (`WithFormOptions` value limits don't apply to multipart forms, so the endpoint checks the form itself). This refuses the upload but doesn't bound memory, since the form is already read; only the upload body limit does. A failed clean-up keeps the size refusal. Downloads send `Cross-Origin-Resource-Policy: same-origin`. The README says macro refusal applies only to the newer Office formats.
- **Known for later:** regenerating the OpenAPI document at build time writes a data-protection key to the developer's `~/.aspnet` folder. This predates this phase and doesn't affect tests.
