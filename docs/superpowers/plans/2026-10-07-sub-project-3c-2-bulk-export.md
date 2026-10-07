# VITALS sub-project 3c-2: bulk export. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The second half of sub-project 3c (spec 3 section 3 "3c", sections 4 to 8): **bulk export**, for Administrators. Every system in one chosen format as a `.zip`: a file for each system (with its components and knowledge entries; archived systems only when asked for), `vitals-export.json` (every system's JSON envelope) and `README.txt`; never attachments or sensitive fields. It runs as a background job, one at a time, reports its progress, and keeps its file until it is downloaded or a day has passed; a clean-up job removes what is left. The Systems list's "Bulk export" button opens the sample's dialog and shows the job's progress. Starting and downloading are in the audit log.

**Architecture:**
- **Data:** `ExportBuilder.SystemsAsync` (the systems a bulk export holds) and `AuditBulkAsync`; the audit entity type `BulkExport`; `StorageOptions.BulkExportsPath`.
- **Export:** `Bulk/BulkExportZip` (the .zip, written as the systems are exported, its envelopes through a scratch stream; the README).
- **API:** `Exports/BulkExports` (the jobs, in memory: one at a time, a day's keep, removal after download, the sweep that deletes only its own files), `BulkExportWorker` (a `BackgroundService` reading a channel; exports every system as the person who started it, `HttpCurrentUser.ActAs`), `BulkExportSweeper` (every ten minutes); `BulkExportEndpoints` (`POST exports/bulk`, `GET exports/bulk/latest`, `GET exports/bulk/{id}`, `GET exports/bulk/{id}/file`); startup checks the folder is one of its own.
- **Client:** `systems/BulkExports` (the newest job, polled while it runs) and `BulkExportDialog`; the Systems list's button and chip.
- **No migration.**

**Tech Stack:** .NET 10, xUnit, Angular 22, Playwright, as in 3c-1. No new packages.

**Spec:** spec 3 (`docs/superpowers/specs/2026-10-06-vitals-exports-design.md`) §3 "3c", §4, §5, §6, §7a ("Bulk export always leaves out attachments and sensitive fields"), §8 ("Bulk job hosting"). **Approved sample:** `docs/design-samples/sub-project-3/export-dialog.html`, "Bulk export" (the Systems list's button and chip; the dialog's choose, running, ready, expired and failed states). **Earlier plan:** `docs/superpowers/plans/2026-10-07-sub-project-3c-1-oncall-theme.md` ("Next: 3c-2").

**Out of scope here:** search (sub-project 4); scheduled or emailed exports (spec 3 §7).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| Bulk export for Administrators: every system in one chosen format as a `.zip`, one file per system with its components and knowledge entries, plus `vitals-export.json` (the JSON envelope for every record) and `README.txt` (what is inside, when it was made); archived systems only if the Administrator chooses (spec 3 §3c) | Tasks 1 and 3, Decision 39 |
| Always leaves out attachments and sensitive fields; secret values never reach the exporter, and a test checks no bulk output has the seeded secret (spec 3 §5, §6, §7a) | Tasks 1 and 3 |
| A background job: `POST exports/bulk` starts it, `GET exports/bulk/{id}` reports progress, `GET exports/bulk/{id}/file` serves the finished file; Administrators only (spec 3 §3c, §4) | Task 3, Decision 40 |
| A finished file is kept in a temporary folder until it has been downloaded or a day has passed; a clean-up job removes it (spec 3 §3c) | Tasks 2 and 3, Decision 42 |
| One bulk job at a time; 409 if one is running; a failed job reports `failed` with its reason and can be started again (spec 3 §3c, §5) | Tasks 2 and 3, Decisions 40 and 41 |
| A hosted background service with an in-memory queue, for a single instance; record the multi-instance limitation (spec 3 §8) | Tasks 2, 3 and 6, Decision 40 |
| Audit events for starting and downloading (the plan's own, as single exports are audited) | Tasks 1 and 3, Decision 40 |
| Large records: cap the total size of an export and say so if it is reached (spec 3 §8) | Not capped: a bulk export with less than 256 MB free fails at once (`storage`), Decision 41; accepted in the design log (Task 6) |
| The Systems list shows a "Bulk export" button to Administrators (spec 3 §3c; the sample) | Task 4, Decision 43 |
| Tests: job lifecycle (start, progress, download, expiry, one at a time, 409), roles, the secret check across bulk output; client unit tests for bulk export; Playwright bulk export end to end, as an Administrator, with axe on the dialog in light and dark (spec 3 §6; the 3c brief) | Tasks 2 to 5 |
| An independent review of the plan and code, with a security lens on bulk export (the 3c brief) | Done while the plan was written; its findings are folded in (Decision 44) |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Sub-project 3c-2 exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered on from plan 3c-1 (Decisions 26 to 38). Task 6 records Decisions 39 to 44 in `docs/design-log.md`.

39. **What a bulk export holds.** A file for each system in the chosen format, named after it (`Harbor-HR.pdf`, "-2" after a name already taken), each with its components and knowledge entries; `vitals-export.json`, a list of every system's `vitals.export/v1` envelope with the format `json`; and `README.txt` (what is inside, when it was made, by whom, what is left out). Attachments and sensitive fields are always left out (spec 3 section 7a); archived systems only when asked for, marked "Archived". A system deleted meanwhile is skipped. The envelopes go to a scratch file as each system is exported, so memory doesn't grow with the estate.
40. **A background job, one at a time, kept in memory** (spec 3 section 8: a hosted service with an in-memory queue, for the single instance of spec 1 section 9). `POST exports/bulk` makes the job, records its start in the audit log (`BulkExport`, Create), then hands it to the worker; a second start while one runs is a 409 carrying `runningJobId`. `GET exports/bulk/{id}` and an addition, `GET exports/bulk/latest` (the newest job, so the Systems list and the dialog need no id), report it: running (done of total, the system now), ready (the file, its size and contents, when it is removed), failed with a reason (`system`, at which system; `storage`, the .zip couldn't be written; `start`, the systems or theme couldn't be read; the error itself is logged), or removed (`downloaded`, `expired`, `replaced`). The last 20 jobs are remembered; a restart forgets them.
41. **The worker exports as the person who started it.** The current user is theirs for the job's own flow of work only (`HttpCurrentUser.ActAs`, an `AsyncLocal`), so the files say who exported them while requests made meanwhile stay their own. It writes `{id}.zip.part`, renames it once whole, and yields between systems so exports people make meanwhile get the PDF layout lock in turn. A bulk export with less than 256 MB free in its folder fails at once (`storage`): the start is accepted and audited, and the job stops before its first system.
42. **A folder of its own, swept safely; sent once.** `Storage:BulkExportsPath` (default `App_Data/bulk-exports`) holds the files under names the job store gives (`{id}.zip`, `{id}.zip.part`, `{id}.envelopes.part`), and only files with those names are ever deleted. The storage options refuse a folder that overlaps the attachments folder (it is, holds or is held by it); startup refuses one that holds VITALS itself or any file that isn't a bulk export's (a setting that names `App_Data`, beside the database, stops startup), not counting hidden and system files such as `.DS_Store` or `Thumbs.db`, or subfolders; and it checks it can write there. `GET exports/bulk/{id}/file` opens the file (shared for deleting), records an Export audit event, and sends it never cached; once the response has gone in full the file is removed. A file nobody downloads is removed a day after it was finished, exactly when anyone next asks, and otherwise by a sweep every ten minutes, which also removes bulk export files nobody knows once they are a day old. Starting a new bulk export removes a finished one still waiting.
43. **Bulk export on the Systems list**, for Administrators, as the approved sample: the button with the job's chip (a spinner and "7/12", or "Ready"), "Export all systems" with the format plates, archived systems on or off, the fixed "Attachments and sensitive fields" row and the label of the .zip; the job plate with a tick a system (at most 48, shared out), which can be closed while it runs; the finished file with "Download .zip". A stopped job says why and offers "Start again"; a file removed after a day says so; a start refused because someone else's runs follows theirs and says so. The client asks after a running job every 1.5 seconds, backing off to 30 after failures, reads the newest job when the server no longer knows the one it follows, ignores answers older than one it has, reads a waiting file again when its day is up, toasts a finish or a stop unless the dialog is open (which moves the focus to its notice), and forgets it all at sign-out. The plate's labels say "Active systems" or "Every system" and how many, rather than the first and last names.
44. **An independent review** read the plan and its code while it was written, with a security lens on the job, its files and the .zip; its findings are folded into the tasks (among them the sweep that deletes only its own names and the folder checks at startup, the failure reasons, the scratch file for the envelopes, the audit before the job runs, and the client's polling fixes).

## Conventions for every task

- Start where plan 3c-1 ended: after its pull request merged, on a new branch from `main`: `git fetch origin && git switch -c feature/3c-2-bulk-export origin/main`. This plan is its own pull request. It is already on `main`, committed with plan 3c-1; "Status at merge" is filled in by the last commit.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"). Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Tasks 1 and 3), the client's tests (Task 4) and Playwright (Task 5) do, after `npm ci` in `client/`.
- A test file that doesn't compile fails the whole build, so a task's "see them fail" step shows the first compile errors.
- Playwright needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.
- Bulk exports' files go to `Storage:BulkExportsPath` (`App_Data/bulk-exports` under `dotnet run`); the API's tests and Playwright use temporary folders of their own.
- **Counts at the start** (where plan 3c-1 ended): Core 549, Data 662, Api 727, Export 180 tests; the client 625; Playwright 75. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Data/Export/ExportBuilder.cs                       SystemsAsync, AuditBulkAsync
src/Vitals.Data/Audit/AuditEntityTypes.cs, AuditService.cs    BulkExport
src/Vitals.Data/Attachments/StorageOptions.cs                 BulkExportsPath, a folder of its own
src/Vitals.Export/Bulk/BulkExportZip.cs (new)                 the .zip, its envelopes and README
src/Vitals.Export/Json/JsonExporter.cs                        the JSON writer's options, shared
src/Vitals.Api/Exports/BulkExports.cs, BulkExportWorker.cs,   the jobs, the worker, the sweep
  BulkExportSweeper.cs (new)
src/Vitals.Api/Endpoints/BulkExportEndpoints.cs (new), AuditEndpoints.cs
src/Vitals.Api/Contracts/BulkExportContracts.cs (new)
src/Vitals.Api/Auth/HttpCurrentUser.cs                        ActAs, for the worker
src/Vitals.Api/Hosting/StorageSetup.cs, StartupWork.cs        the bulk exports folder checked at startup
src/Vitals.Api/Program.cs, Vitals.Api.csproj                  the services; internals for the tests
client/src/app/systems/bulk-export.service.ts, bulk-export-dialog.ts, testing.ts (new)
client/src/app/systems/systems-list.ts, systems-list.html     the button and its chip
client/src/styles/exports.css                                 the job plate
client/src/app/api/schema.d.ts                                regenerated
client/e2e/bulk.spec.ts (new), start-vitals.mjs               bulk export end to end; the run's own folder
README.md, docs/design-log.md
tests/…                                                       the tests of each task
```

---

### Task 1: The systems a bulk export holds, its audit events, and its .zip

Decisions 39 and 40. `ExportBuilder.SystemsAsync` lists the active systems (and the archived ones when asked) by
name; `AuditBulkAsync` writes a `BulkExport` event (Create when a job starts, Export when its file is downloaded), a
new entity type the audit log's filter accepts. `BulkExportZip` writes a system's file at a time, its envelopes to a
scratch stream, then `vitals-export.json` and `README.txt`; every system is exported with its components and knowledge
entries and never attachments or sensitive fields. The client's types are regenerated (the audit filter lists the new
type).

**Files:**
- Create: `src/Vitals.Export/Bulk/BulkExportZip.cs`, `tests/Vitals.Export.Tests/BulkExportZipTests.cs`
- Modify: `client/src/app/api/schema.d.ts`, `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, `src/Vitals.Data/Audit/AuditEntityTypes.cs`, `src/Vitals.Data/Audit/AuditService.cs`, `src/Vitals.Data/Export/ExportBuilder.cs`, `src/Vitals.Export/Json/JsonExporter.cs`, `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, `tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
        Assert.Equal(
            new[] { "System", "Component", "Template", "TemplateVersion", "KnowledgeEntry", "Review", "Link", "Attachment", "SecretValue", "LookupValue", "Setting", "User", "UserRole" },
            QueryParameter("entityType")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
~~~~

with:

~~~~csharp
        Assert.Equal(
            new[] { "System", "Component", "Template", "TemplateVersion", "KnowledgeEntry", "Review", "Link", "Attachment", "SecretValue", "LookupValue", "Setting", "User", "UserRole", "BulkExport" },
            QueryParameter("entityType")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
~~~~

In `tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs`, replace:

~~~~csharp
    }
}
~~~~

with:

~~~~csharp
    }

    [Fact]
    public async Task A_bulk_export_holds_the_active_systems_by_name_and_the_archived_ones_when_asked()
    {
        var active = await _host.RunAsync<ExportBuilder, IReadOnlyList<(Guid Id, string Name)>>(builder => builder.SystemsAsync(includeArchived: false));
        var all = await _host.RunAsync<ExportBuilder, IReadOnlyList<(Guid Id, string Name)>>(builder => builder.SystemsAsync(includeArchived: true));

        Assert.Contains(active, s => s.Name == SampleData.HarborHr);
        Assert.DoesNotContain(active, s => s.Name == SampleData.PeopleTrack || s.Name == SampleData.PayrollExportFeed);
        Assert.Equal(active.Select(s => s.Name).Append(SampleData.PeopleTrack).Order(StringComparer.CurrentCultureIgnoreCase), all.Select(s => s.Name));
        Assert.Equal(active.Select(s => s.Name).Order(StringComparer.CurrentCultureIgnoreCase), active.Select(s => s.Name));
    }

    [Fact]
    public async Task A_bulk_export_is_audited_under_its_job()
    {
        var job = Guid.CreateVersion7();

        await _host.RunAsync<ExportBuilder, bool>(async builder =>
        {
            await builder.AuditBulkAsync(job, AuditAction.Create, new System.Text.Json.Nodes.JsonObject { ["format"] = "html", ["includeArchived"] = false });
            return true;
        });

        var audit = await _host.ReadAsync(db => db.AuditEvents.SingleAsync(e => e.EntityType == AuditEntityTypes.BulkExport));
        Assert.Equal((job.ToString(), AuditAction.Create, (Guid?)null, """{"format":"html","includeArchived":false}"""), (audit.EntityId, audit.Action, audit.RecordId, audit.Changes));
    }
}
~~~~

Create `tests/Vitals.Export.Tests/BulkExportZipTests.cs`:

~~~~csharp
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using NJsonSchema;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.Bulk;
using Vitals.Export.Json;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>A bulk export's .zip (sub-project 3 spec 3c, 5, 6): a file a system, every envelope, a README; never a secret.</summary>
public sealed class BulkExportZipTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static readonly Lazy<JsonSchema> Schema = new(() => JsonSchema.FromJsonAsync(JsonExporter.Schema).GetAwaiter().GetResult());

    private static readonly DateTime At = new(2026, 10, 3, 14, 32, 0, DateTimeKind.Utc);

    private async Task<byte[]> ZipAsync(ExportFormat format, params string[] systems)
    {
        using var stream = new MemoryStream();
        using (var zip = new BulkExportZip(stream, At))
        {
            foreach (var system in systems)
            {
                var bundle = await samples.BuildAsync(system, BulkExportZip.Options(format));
                zip.Add(bundle, new ExportRenderer().Render(bundle, ExportTheme.Default));
            }

            zip.Finish(new BulkExportFacts(At, "Marcus Lee", format, IncludeArchived: true, systems.Length, "Riverton County IT"));
        }

        return stream.ToArray();
    }

    /// <summary>Every entry's text; a Word file's parts are read from inside it, a PDF's words with PdfPig.</summary>
    private static List<string> Texts(byte[] zip)
    {
        var texts = new List<string>();
        using var archive = new ZipArchive(new MemoryStream(zip));
        foreach (var entry in archive.Entries)
        {
            using var copy = new MemoryStream();
            entry.Open().CopyTo(copy);
            var bytes = copy.ToArray();
            if (entry.Name.EndsWith(".docx", StringComparison.Ordinal))
            {
                texts.AddRange(new ZipArchive(new MemoryStream(bytes)).Entries.Select(e => new StreamReader(e.Open(), Encoding.Latin1).ReadToEnd()));
            }
            else if (entry.Name.EndsWith(".pdf", StringComparison.Ordinal))
            {
                using var pdf = new PdfText(bytes);
                texts.Add(pdf.All);
            }
            else
            {
                texts.Add(Encoding.UTF8.GetString(bytes));
            }
        }

        return texts;
    }

    [Fact]
    public async Task A_file_a_system_named_after_it_then_the_envelopes_and_the_readme()
    {
        var zip = await ZipAsync(ExportFormat.Html, SampleData.HarborHr, SampleData.SqlClus01, SampleData.PeopleTrack, SampleData.HarborHr);

        using var archive = new ZipArchive(new MemoryStream(zip));
        Assert.Equal(["Harbor-HR.html", "SQLCLUS01.html", "PeopleTrack.html", "Harbor-HR-2.html", "vitals-export.json", "README.txt"], archive.Entries.Select(e => e.FullName));
        var peopleTrack = new StreamReader(archive.GetEntry("PeopleTrack.html")!.Open()).ReadToEnd();
        Assert.Contains("<span class=\"d-archived\">Archived</span>", peopleTrack, StringComparison.Ordinal);
        Assert.Equal("vitals-export-2026-10-03.zip", BulkExportZip.FileName(At));
    }

    [Fact]
    public async Task The_envelopes_wait_in_the_scratch_stream_not_in_memory_and_come_out_as_one_list()
    {
        var bundle = await samples.BuildAsync(SampleData.HarborHr, BulkExportZip.Options(ExportFormat.Markdown));
        using var output = new MemoryStream();
        using var scratch = new MemoryStream();
        using (var zip = new BulkExportZip(output, At, scratch))
        {
            zip.Add(bundle, new ExportRenderer().Render(bundle, ExportTheme.Default));
            Assert.True(scratch.Length > 1000);
            zip.Add(bundle, new ExportRenderer().Render(bundle, ExportTheme.Default));
            zip.Finish(new BulkExportFacts(At, "Marcus Lee", ExportFormat.Markdown, IncludeArchived: false, 2, null));
            Assert.Equal(scratch.Length, zip.Files.Single(f => f.Name == BulkExportZip.JsonEntry).Size);
        }

        using var archive = new ZipArchive(new MemoryStream(output.ToArray()));
        var json = new StreamReader(archive.GetEntry(BulkExportZip.JsonEntry)!.Open()).ReadToEnd();
        Assert.StartsWith("[\n  {\n    \"schema\": \"vitals.export/v1\",", json, StringComparison.Ordinal);
        Assert.EndsWith("}\n]\n", json, StringComparison.Ordinal);
        Assert.Equal(2, JsonNode.Parse(json)!.AsArray().Count);
    }

    [Fact]
    public async Task The_json_is_every_systems_v1_envelope_without_attachments_or_sensitive_fields()
    {
        var zip = await ZipAsync(ExportFormat.Pdf, SampleData.HarborHr, SampleData.SqlClus01);

        using var archive = new ZipArchive(new MemoryStream(zip));
        var envelopes = JsonNode.Parse(archive.GetEntry(BulkExportZip.JsonEntry)!.Open())!.AsArray();
        Assert.Equal(["Harbor HR", "SQLCLUS01"], envelopes.Select(e => e!["record"]!["name"]!.GetValue<string>()));
        Assert.All(envelopes, envelope =>
        {
            Assert.Empty(Schema.Value.Validate(envelope!.ToJsonString()));
            Assert.Equal("vitals.export/v1", envelope["schema"]!.GetValue<string>());
            Assert.Equal("""{"format":"json","includeComponents":true,"includeKnowledge":true,"includeAttachments":false,"includeSensitive":false}""", envelope["options"]!.ToJsonString());
            Assert.False(envelope["containsSensitive"]!.GetValue<bool>());
            Assert.False(envelope.AsObject().ContainsKey("attachments"));
        });
        Assert.Equal(3, envelopes[0]!["components"]!.AsArray().Count);
    }

    [Fact]
    public void The_readme_says_what_is_inside_when_it_was_made_and_by_whom()
    {
        var readme = BulkExportZip.Readme(new BulkExportFacts(At, "Marcus Lee", ExportFormat.Word, IncludeArchived: false, 12, "Riverton County IT"));

        Assert.Equal(
            """
            VITALS bulk export

            Made Oct 3, 2026 at 14:32 UTC by Marcus Lee, Riverton County IT.

            What is inside
            - 12 system files, one for each system, as Word (.docx), each with its components and knowledge entries. Archived systems are left out.
            - vitals-export.json: every system in the vitals.export/v1 envelope (a list of envelopes, one for each system), for scripts and for importing later. The schema is published by VITALS at GET /api/v1/exports/schema/v1.
            - README.txt: this file.

            What is not inside
            Attachments and sensitive fields (secrets and certificates) are always left out of a bulk export, and a secret's value never leaves VITALS. Export a system on its own to include its attachments and sensitive fields.

            Each file is a copy of its system as it was when it was exported. The records in VITALS are the ones to trust; they may have changed since.

            """.ReplaceLineEndings("\n"),
            readme);
    }

    [Theory]
    [InlineData(ExportFormat.Html)]
    [InlineData(ExportFormat.Pdf)]
    [InlineData(ExportFormat.Word)]
    [InlineData(ExportFormat.Markdown)]
    [InlineData(ExportFormat.Json)]
    public async Task No_secret_value_or_sensitive_field_is_in_any_format(ExportFormat format)
    {
        var texts = Texts(await ZipAsync(format, SampleData.HarborHr, SampleData.SqlClus01));

        Assert.All(texts, text =>
        {
            Assert.DoesNotContain(SampleData.SftpSecretValue, text, StringComparison.Ordinal);
            Assert.DoesNotContain("svc_harbor_sftp", text, StringComparison.Ordinal);
            Assert.DoesNotContain("kv/apps/harbor/sftp", text, StringComparison.Ordinal);
        });
        Assert.Contains(texts, text => text.Contains("Payroll export feed", StringComparison.Ordinal));
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0117: 'AuditEntityTypes' does not contain a definition for 'BulkExport' 
error CS0234: The type or namespace name 'Bulk' does not exist in the namespace 'Vitals.Export' (are you missing an assembly reference?) 
error CS1061: 'ExportBuilder' does not contain a definition for 'AuditBulkAsync' and no accessible extension method 'AuditBulkAsync' accepting a first argument of type 'ExportBuilder' could be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'ExportBuilder' does not contain a definition for 'SystemsAsync' and no accessible extension method 'SystemsAsync' accepting a first argument of type 'ExportBuilder' could be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The builder, the audit type and the .zip**

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
            .WithDescription(ChangesDescription)
            .WithSummary("The whole audit log, newest first. Filters: entityType (System, Component, Template, TemplateVersion, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User, UserRole), entityId, recordId, userId (who acted), action (create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset), from (inclusive) and to (exclusive), in UTC.");

~~~~

with:

~~~~csharp
            .WithDescription(ChangesDescription)
            .WithSummary("The whole audit log, newest first. Filters: entityType (System, Component, Template, TemplateVersion, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User, UserRole, BulkExport), entityId, recordId, userId (who acted), action (create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset, export), from (inclusive) and to (exclusive), in UTC.");

~~~~

In `src/Vitals.Data/Audit/AuditEntityTypes.cs`, replace:

~~~~csharp
    public const string UserRole = "UserRole";
}
~~~~

with:

~~~~csharp
    public const string UserRole = "UserRole";

    /// <summary>A bulk export of every system (sub-project 3c): started, then downloaded. Its id is the job's.</summary>
    public const string BulkExport = "BulkExport";
}
~~~~

In `src/Vitals.Data/Audit/AuditService.cs`, replace:

~~~~csharp
        AuditEntityTypes.SecretValue, AuditEntityTypes.LookupValue, AuditEntityTypes.Setting, AuditEntityTypes.User,
        AuditEntityTypes.UserRole,
    ];
~~~~

with:

~~~~csharp
        AuditEntityTypes.SecretValue, AuditEntityTypes.LookupValue, AuditEntityTypes.Setting, AuditEntityTypes.User,
        AuditEntityTypes.UserRole, AuditEntityTypes.BulkExport,
    ];
~~~~

In `src/Vitals.Data/Export/ExportBuilder.cs`, replace:

~~~~csharp
            }.ToJsonString(),
        });
~~~~

with:

~~~~csharp
            }.ToJsonString(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The systems a bulk export holds (sub-project 3c), by name: the active ones, and the archived ones too when asked.
    /// </summary>
    public async Task<IReadOnlyList<(Guid Id, string Name)>> SystemsAsync(bool includeArchived, CancellationToken cancellationToken = default)
    {
        var systems = await db.Records.OfType<SystemRecord>()
            .AsNoTracking()
            .Where(s => includeArchived || !s.IsArchived)
            .Select(s => new { s.Id, s.Name })
            .ToListAsync(cancellationToken);
        return [.. systems.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).Select(s => (s.Id, s.Name))];
    }

    /// <summary>
    /// An audit event of a bulk export (sub-project 3c): <see cref="AuditAction.Create"/> when it starts,
    /// <see cref="AuditAction.Export"/> when its file is downloaded, each with what it holds.
    /// </summary>
    public async Task AuditBulkAsync(Guid jobId, AuditAction action, JsonObject changes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);
        db.AuditEvents.Add(new AuditEventEntity
        {
            At = clock.GetUtcNow().UtcDateTime,
            UserId = user.UserId,
            UserName = UserStamp.Name(user),
            EntityType = AuditEntityTypes.BulkExport,
            EntityId = jobId.ToString(),
            Action = action,
            Changes = changes.ToJsonString(),
        });
~~~~

Create `src/Vitals.Export/Bulk/BulkExportZip.cs`:

~~~~csharp
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Vitals.Core.Export;
using Vitals.Export.Json;

namespace Vitals.Export.Bulk;

/// <summary>What a bulk export was: when, by whom, in which format, with or without archived systems, and how many.</summary>
public sealed record BulkExportFacts(DateTime ExportedAt, string ExportedBy, ExportFormat Format, bool IncludeArchived, int Systems, string? OrganizationName);

/// <summary>
/// One bulk export's <c>.zip</c> (sub-project 3 spec 3c), written as the systems are exported: a file for each system
/// in the chosen format, named after it ("Harbor-HR.html", "-2" after a name already taken), then
/// <see cref="JsonEntry"/> (every system's <c>vitals.export/v1</c> envelope, in a list) and <see cref="ReadmeEntry"/>
/// (what is inside, when it was made and by whom). The systems' exports never carry attachments or sensitive fields:
/// <see cref="Options"/> is what each is built with. Each envelope is written as it comes to a scratch stream (a file,
/// given by the caller, for a big estate), so memory doesn't grow with the number of systems; the .zip copies it in at
/// the end.
/// </summary>
public sealed class BulkExportZip : IDisposable
{
    public const string JsonEntry = "vitals-export.json";

    public const string ReadmeEntry = "README.txt";

    private readonly ZipArchive _zip;
    private readonly DateTimeOffset _stamp;
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase) { JsonEntry, ReadmeEntry };
    private readonly Stream _envelopes;
    private readonly bool _ownsEnvelopes;
    private readonly Utf8JsonWriter _json;
    private readonly List<(string Name, long Size)> _files = [];

    /// <param name="output">Where the .zip is written.</param>
    /// <param name="exportedAt">When the bulk export started: every entry's date.</param>
    /// <param name="scratch">A readable, writable, seekable stream for the envelopes until <see cref="Finish"/>, or null for memory.</param>
    public BulkExportZip(Stream output, DateTime exportedAt, Stream? scratch = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        _zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        _stamp = new DateTimeOffset(DateTime.SpecifyKind(exportedAt, DateTimeKind.Utc));
        _envelopes = scratch ?? new MemoryStream();
        _ownsEnvelopes = scratch is null;
        _json = new Utf8JsonWriter(_envelopes, JsonExporter.WriterOptions);
        _json.WriteStartArray();
    }

    /// <summary>What every system of a bulk export is exported with: its components and knowledge entries, never attachments or sensitive fields.</summary>
    public static ExportOptions Options(ExportFormat format) => new(format, IncludeComponents: true, IncludeKnowledge: true, IncludeAttachments: false, IncludeSensitive: false);

    /// <summary>"vitals-export-2026-10-03.zip".</summary>
    public static string FileName(DateTime exportedAt) => $"vitals-export-{exportedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.zip";

    /// <summary>The entries written so far, with their sizes: the systems' files, then the JSON and the README once finished.</summary>
    public IReadOnlyList<(string Name, long Size)> Files => _files;

    /// <summary>Adds a system's file under its name, and its envelope for <see cref="JsonEntry"/>. Returns the name it was given.</summary>
    public string Add(ExportBundle bundle, RenderedExport file)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(file);
        var stem = ExportFileNames.Stem(bundle.Data.Record.Name);
        var extension = Path.GetExtension(file.FileName);
        var name = stem + extension;
        for (var n = 2; !_names.Add(name); n++)
        {
            name = $"{stem}-{n.ToString(CultureInfo.InvariantCulture)}{extension}";
        }

        Write(name, file.Content);
        var asJson = bundle with { Document = bundle.Document with { Facts = bundle.Facts with { Options = bundle.Facts.Options with { Format = ExportFormat.Json } } } };
        JsonExporter.Envelope(asJson).WriteTo(_json);
        _json.Flush();
        return name;
    }

    /// <summary>Writes <see cref="JsonEntry"/> and <see cref="ReadmeEntry"/>, and closes the zip.</summary>
    public void Finish(BulkExportFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        _json.WriteEndArray();
        _json.Flush();
        _envelopes.WriteByte((byte)'\n');
        _envelopes.Position = 0;
        Write(JsonEntry, _envelopes);
        Write(ReadmeEntry, new MemoryStream(Encoding.UTF8.GetBytes(Readme(facts))));
        _zip.Dispose();
    }

    public void Dispose()
    {
        _zip.Dispose();
        _json.Dispose();
        if (_ownsEnvelopes)
        {
            _envelopes.Dispose();
        }
    }

    /// <summary>What a person opening the zip reads first.</summary>
    public static string Readme(BulkExportFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var format = ExportFormats.Label(facts.Format);
        var extension = facts.Format == ExportFormat.Word ? "docx" : ExportFormats.Name(facts.Format);
        var by = string.IsNullOrWhiteSpace(facts.OrganizationName) ? facts.ExportedBy : $"{facts.ExportedBy}, {facts.OrganizationName.Trim()}";
        var archived = facts.IncludeArchived ? "Archived systems are included, marked \"Archived\"." : "Archived systems are left out.";
        return string.Join("\n", new[]
        {
            "VITALS bulk export",
            string.Empty,
            $"Made {ExportText.Moment(facts.ExportedAt)} by {by}.",
            string.Empty,
            "What is inside",
            $"- {ExportText.Count(facts.Systems, "system file", "system files")}, one for each system, as {format} (.{extension}), each with its components and knowledge entries. {archived}",
            $"- {JsonEntry}: every system in the vitals.export/v1 envelope (a list of envelopes, one for each system), for scripts and for importing later. The schema is published by VITALS at GET /api/v1/exports/schema/v1.",
            $"- {ReadmeEntry}: this file.",
            string.Empty,
            "What is not inside",
            "Attachments and sensitive fields (secrets and certificates) are always left out of a bulk export, and a secret's value never leaves VITALS. Export a system on its own to include its attachments and sensitive fields.",
            string.Empty,
            "Each file is a copy of its system as it was when it was exported. The records in VITALS are the ones to trust; they may have changed since.",
            string.Empty,
        });
    }

    private void Write(string name, byte[] content) => Write(name, new MemoryStream(content));

    private void Write(string name, Stream content)
    {
        var entry = _zip.CreateEntry(name, CompressionLevel.Optimal);
        entry.LastWriteTime = _stamp;
        var start = content.Position;
        using (var stream = entry.Open())
        {
            content.CopyTo(stream);
        }

        _files.Add((name, content.Position - start));
    }
}
~~~~

In `src/Vitals.Export/Json/JsonExporter.cs`, replace:

~~~~csharp
            Encoding.UTF8.GetBytes(json + "\n"));
    }

    /// <summary>The envelope: schema, when, by whom, the options, whether it holds sensitive fields, then the content.</summary>
~~~~

with:

~~~~csharp
            Encoding.UTF8.GetBytes(json + "\n"));
    }

    /// <summary>How every JSON export is written: indented, letters of every language readable, the rest escaped.</summary>
    internal static JsonWriterOptions WriterOptions => new() { Indented = true, Encoder = Written.Encoder };

    /// <summary>The envelope: schema, when, by whom, the options, whether it holds sensitive fields, then the content.</summary>
~~~~

- [ ] **Step 4: Regenerate the client's types**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
(cd client && npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
src/app/api/schema.d.ts matches the API.
~~~~

- [ ] **Step 5: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   189, Skipped:     0, Total:   189
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   664, Skipped:     0, Total:   664
Passed!  - Failed:     0, Passed:   727, Skipped:     0, Total:   727
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Endpoints/AuditEndpoints.cs src/Vitals.Data/Audit/AuditEntityTypes.cs src/Vitals.Data/Audit/AuditService.cs src/Vitals.Data/Export/ExportBuilder.cs src/Vitals.Export/Bulk/BulkExportZip.cs src/Vitals.Export/Json/JsonExporter.cs
git add tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs tests/Vitals.Export.Tests/BulkExportZipTests.cs
git commit -q -F - <<'EOF'
feat(data,export): the systems a bulk export holds, its audit events, and its .zip with the JSON envelopes and a README

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 2: The jobs, one at a time, their files kept a day in a folder of their own

Decisions 40 to 42. `BulkExports` keeps the jobs in memory, refuses a second while one runs, hands a started job to
the worker once its start is recorded, removes a file after its download or its day, and sweeps only the names it
gives; `BulkExportSweeper` sweeps every ten minutes. `Storage:BulkExportsPath` names the folder: the options refuse one
that overlaps the attachments, and startup refuses one that holds VITALS or anything else, and checks it can write.
`HttpCurrentUser.ActAs` lets the worker act as the person who started a job. The API's tests and Playwright get
folders of their own.

**Files:**
- Create: `src/Vitals.Api/Exports/BulkExportSweeper.cs`, `src/Vitals.Api/Exports/BulkExports.cs`, `tests/Vitals.Api.Tests/BulkExportsTests.cs`
- Modify: `client/e2e/start-vitals.mjs`, `src/Vitals.Api/Auth/HttpCurrentUser.cs`, `src/Vitals.Api/Hosting/StartupWork.cs`, `src/Vitals.Api/Hosting/StorageSetup.cs`, `src/Vitals.Api/Program.cs`, `src/Vitals.Api/Vitals.Api.csproj`, `src/Vitals.Data/Attachments/StorageOptions.cs`, `tests/Vitals.Api.Tests/AuthSetupTests.cs`, `tests/Vitals.Api.Tests/StorageSetupTests.cs`, `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, `tests/Vitals.Data.Tests/Attachments/StorageOptionsTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/AuthSetupTests.cs`, replace:

~~~~csharp
    }
}
~~~~

with:

~~~~csharp
    }

    [Fact]
    public async Task Background_work_acts_as_the_person_who_asked_until_it_is_done()
    {
        var user = new HttpCurrentUser(new HttpContextAccessor());
        var id = Guid.CreateVersion7();

        using (HttpCurrentUser.ActAs(id, "Marcus Lee"))
        {
            await Task.Yield();
            Assert.Equal((id, "Marcus Lee"), (user.UserId, user.DisplayName));
            var elsewhere = await Task.Run(() => (user.UserId, user.DisplayName));
            Assert.Equal((id, "Marcus Lee"), elsewhere);
        }

        Assert.Equal(((Guid?)null, "System"), (user.UserId, user.DisplayName));
    }
}
~~~~

Create `tests/Vitals.Api.Tests/BulkExportsTests.cs`:

~~~~csharp
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Exports;
using Vitals.Core.Export;
using Vitals.Data.Attachments;

namespace Vitals.Api.Tests;

/// <summary>
/// The bulk exports of an instance (sub-project 3 spec 3c): one at a time, a finished file kept until it is downloaded
/// or a day has passed, files nobody knows removed once they are a day old, and the sweep that does it unasked.
/// </summary>
public sealed class BulkExportsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly BulkExports _jobs;

    public BulkExportsTests()
    {
        Directory.CreateDirectory(_folder);
        _jobs = new BulkExports(Options.Create(new StorageOptions { BulkExportsPath = _folder }), _clock, NullLogger<BulkExports>.Instance);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>A started job made ready, with a file, as the worker leaves it.</summary>
    private BulkExportJob Ready()
    {
        var job = _jobs.Start(ExportFormat.Html, includeArchived: false, Guid.CreateVersion7(), "Marcus Lee").Started!;
        File.WriteAllBytes(_jobs.PathOf(job.Id), [1, 2, 3]);
        return _jobs.Update(job.Id, j => j with { State = BulkExportState.Ready, FinishedAt = _jobs.Now, ExpiresAt = _jobs.Now + BulkExports.KeptFor })!;
    }

    [Fact]
    public void One_runs_at_a_time_and_goes_to_the_worker_once_it_is_run()
    {
        var (first, none) = _jobs.Start(ExportFormat.Pdf, includeArchived: true, null, "Marcus Lee");

        var (second, running) = _jobs.Start(ExportFormat.Html, includeArchived: false, null, "Ana Okafor");

        Assert.Null(none);
        Assert.Null(second);
        Assert.Equal(first, running);
        Assert.Equal((BulkExportState.Running, ExportFormat.Pdf, true, "Marcus Lee"), (first!.State, first.Format, first.IncludeArchived, first.StartedBy));
        Assert.False(_jobs.Queue.TryRead(out _));
        _jobs.Run(first.Id);
        Assert.True(_jobs.Queue.TryRead(out var queued));
        Assert.Equal(first.Id, queued);
    }

    [Fact]
    public void A_job_that_never_ran_is_forgotten_and_another_can_start()
    {
        var job = _jobs.Start(ExportFormat.Pdf, includeArchived: false, null, "Marcus Lee").Started!;

        _jobs.Abandon(job.Id);

        Assert.Null(_jobs.Get(job.Id));
        Assert.NotNull(_jobs.Start(ExportFormat.Html, includeArchived: false, null, "Marcus Lee").Started);
    }

    [Fact]
    public void A_ready_file_is_removed_exactly_a_day_after_it_was_finished()
    {
        var job = Ready();

        _clock.Advance(BulkExports.KeptFor - TimeSpan.FromSeconds(1));
        Assert.Equal(BulkExportState.Ready, _jobs.Get(job.Id)!.State);
        Assert.True(File.Exists(_jobs.PathOf(job.Id)));

        _clock.Advance(TimeSpan.FromSeconds(1));
        var expired = _jobs.Get(job.Id)!;
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Expired, _jobs.Now), (expired.State, expired.RemovedBecause, expired.RemovedAt));
        Assert.False(File.Exists(_jobs.PathOf(job.Id)));
    }

    [Fact]
    public void A_downloaded_file_is_removed_and_a_newer_export_replaces_a_waiting_one()
    {
        var downloaded = Ready();
        _jobs.Downloaded(downloaded.Id);
        var waiting = Ready();

        var newer = _jobs.Start(ExportFormat.Markdown, includeArchived: false, null, "Ana Okafor").Started!;

        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Downloaded), (_jobs.Get(downloaded.Id)!.State, _jobs.Get(downloaded.Id)!.RemovedBecause));
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Replaced), (_jobs.Get(waiting.Id)!.State, _jobs.Get(waiting.Id)!.RemovedBecause));
        Assert.Empty(Directory.EnumerateFiles(_folder));
        Assert.Equal(newer.Id, _jobs.Latest()!.Id);
    }

    [Fact]
    public void A_bulk_export_file_nobody_knows_is_removed_once_it_is_a_day_old_and_no_other_file_ever()
    {
        var job = Ready();
        var orphan = Path.Combine(_folder, $"{Guid.CreateVersion7():N}.zip");
        var young = Path.Combine(_folder, $"{Guid.CreateVersion7():N}.zip.part");
        File.WriteAllBytes(orphan, [1]);
        File.WriteAllBytes(young, [1]);
        File.SetLastWriteTimeUtc(orphan, _jobs.Now - BulkExports.KeptFor);
        File.SetLastWriteTimeUtc(young, _jobs.Now - BulkExports.KeptFor + TimeSpan.FromMinutes(1));
        File.SetLastWriteTimeUtc(_jobs.PathOf(job.Id), _jobs.Now - BulkExports.KeptFor - TimeSpan.FromDays(1));
        var foreign = new[] { "vitals.dev.db", "notes.zip", $"{Guid.CreateVersion7():N}.zip.bak", $"{Guid.CreateVersion7():N}.ZIP" }.Select(name => Path.Combine(_folder, name)).ToList();
        foreach (var file in foreign)
        {
            File.WriteAllBytes(file, [1]);
            File.SetLastWriteTimeUtc(file, _jobs.Now - TimeSpan.FromDays(30));
        }

        Assert.Equal(0, _jobs.Expire());
        Assert.Equal(1, _jobs.Sweep());

        Assert.Equal(new[] { _jobs.PathOf(job.Id), young }.Concat(foreign).Order(StringComparer.Ordinal), Directory.EnumerateFiles(_folder).Order(StringComparer.Ordinal));
        Assert.True(BulkExports.IsBulkFile(Path.GetFileName(_jobs.ScratchPathOf(job.Id))));
    }

    [Fact]
    public void It_remembers_the_last_twenty()
    {
        var first = Ready();
        for (var i = 0; i < BulkExports.Remembered; i++)
        {
            Ready();
        }

        Assert.Null(_jobs.Get(first.Id));
    }

    [Fact]
    public async Task The_sweep_removes_a_file_whose_day_has_passed_without_anyone_asking()
    {
        var job = Ready();
        using var sweeper = new BulkExportSweeper(_jobs, _clock, NullLogger<BulkExportSweeper>.Instance);
        await sweeper.StartAsync(CancellationToken.None);

        // The sweeper starts its timer on a background thread: time moves on a sweep at a time until it has swept.
        _clock.Advance(BulkExports.KeptFor);
        for (var tries = 0; tries < 100 && File.Exists(_jobs.PathOf(job.Id)); tries++)
        {
            _clock.Advance(BulkExportSweeper.Every);
            await Task.Delay(20);
        }

        await sweeper.StopAsync(CancellationToken.None);
        Assert.False(File.Exists(_jobs.PathOf(job.Id)));
    }
}
~~~~

In `tests/Vitals.Api.Tests/StorageSetupTests.cs`, replace:

~~~~csharp
    [Fact]
    public void Allowed_types_come_from_configuration()
~~~~

with:

~~~~csharp
    [Fact]
    public void Test_hosts_keep_bulk_exports_in_a_temporary_folder_of_their_own_which_startup_creates()
    {
        var options = factory.Services.GetRequiredService<IOptions<StorageOptions>>().Value;

        Assert.Equal(factory.BulkExportsPath, options.BulkExportsPath);
        Assert.True(Directory.Exists(factory.BulkExportsPath));
        Assert.Empty(Directory.GetFileSystemEntries(factory.BulkExportsPath));
    }

    [Fact]
    public void A_bulk_exports_folder_that_holds_anything_else_stops_startup_before_anything_is_swept()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "vitals.dev.db"), [1]);
        try
        {
            var logs = new LogCollector();
            var host = factory.With(("Storage:BulkExportsPath", folder)).WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

            var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

            Assert.Equal($"VITALS cannot keep bulk exports in {folder}: it holds vitals.dev.db, which isn't a bulk export. Set Storage:BulkExportsPath to an empty folder of its own, such as App_Data/bulk-exports.", error.Message);
            Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical && e.Category == StartupWork.LoggerName);
            Assert.True(File.Exists(Path.Combine(folder, "vitals.dev.db")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void What_the_operating_system_leaves_in_the_bulk_exports_folder_is_no_reason_to_stop()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(Path.Combine(folder, "backup"));
        foreach (var name in new[] { ".DS_Store", "Thumbs.db", "desktop.ini" })
        {
            File.WriteAllBytes(Path.Combine(folder, name), [1]);
        }

        try
        {
            var host = factory.With(("Storage:BulkExportsPath", folder));

            using var client = host.CreateClient();

            Assert.Equal(4, Directory.GetFileSystemEntries(folder).Length);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_bulk_exports_folder_that_holds_vitals_itself_stops_startup()
    {
        var contentRoot = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var host = factory.With(("Storage:BulkExportsPath", contentRoot));

        var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

        Assert.Equal($"VITALS cannot keep bulk exports in {contentRoot}: it holds VITALS itself. Set Storage:BulkExportsPath to an empty folder of its own, such as App_Data/bulk-exports.", error.Message);
    }

    [Fact]
    public void The_attachments_folder_is_not_a_bulk_exports_folder()
    {
        var host = factory.With(("Storage:BulkExportsPath", factory.AttachmentsPath));

        var error = Assert.ThrowsAny<OptionsValidationException>(() => host.CreateClient());

        Assert.Contains("Storage:BulkExportsPath must be a folder of its own, not the attachments folder or a folder inside or around it.", error.Failures);
    }

    [Fact]
    public void Allowed_types_come_from_configuration()
~~~~

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

~~~~csharp
/// <see cref="AdminPassword"/>, an in-memory secret key (never user-secrets), attachments in a temporary folder that is
/// deleted with the factory, and a rate limit high enough never to get in a test's way. Neither reference data nor
/// sample data is seeded, even when a test switches to the Development environment, so tests never depend on their
~~~~

with:

~~~~csharp
/// <see cref="AdminPassword"/>, an in-memory secret key (never user-secrets), attachments in a temporary folder that is
/// deleted with the factory (and bulk exports in another), and a rate limit high enough never to get in a test's way. Neither reference data nor
/// sample data is seeded, even when a test switches to the Development environment, so tests never depend on their
~~~~

and replace:

~~~~csharp

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:AttachmentsPath", AttachmentsPath);
        builder.UseEnvironment("Testing");
~~~~

with:

~~~~csharp

    /// <summary>Where this factory's hosts keep bulk exports' files (deleted with the factory).</summary>
    public string BulkExportsPath { get; } = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:AttachmentsPath", AttachmentsPath);
        builder.UseSetting("Storage:BulkExportsPath", BulkExportsPath);
        builder.UseEnvironment("Testing");
~~~~

and replace:

~~~~csharp
            Directory.Delete(AttachmentsPath, recursive: true);
        }
~~~~

with:

~~~~csharp
            Directory.Delete(AttachmentsPath, recursive: true);
        }

        if (disposing && Directory.Exists(BulkExportsPath))
        {
            Directory.Delete(BulkExportsPath, recursive: true);
        }
~~~~

In `tests/Vitals.Data.Tests/Attachments/StorageOptionsTests.cs`, replace:

~~~~csharp
    {
        var problems = new StorageOptions { AttachmentsPath = " ", MaxAttachmentBytes = 0, AllowedExtensions = [] }.Problems();

~~~~

with:

~~~~csharp
    {
        var problems = new StorageOptions { AttachmentsPath = " ", BulkExportsPath = "", MaxAttachmentBytes = 0, AllowedExtensions = [] }.Problems();

~~~~

and replace:

~~~~csharp
                "Storage:AttachmentsPath must name a folder.",
                "Storage:MaxAttachmentBytes must be from 1 to 1073741824.",
~~~~

with:

~~~~csharp
                "Storage:AttachmentsPath must name a folder.",
                "Storage:BulkExportsPath must name a folder.",
                "Storage:MaxAttachmentBytes must be from 1 to 1073741824.",
~~~~

and replace:

~~~~csharp
                "Storage:AllowedExtensions must allow at least one file type.",
            ],
            problems);
    }

    [Theory]
~~~~

with:

~~~~csharp
                "Storage:AllowedExtensions must allow at least one file type.",
            ],
            problems);
    }

    [Theory]
    [InlineData("/data/vitals/attachments", "/data/vitals/attachments")]
    [InlineData("/data/vitals/attachments", "/data/vitals/attachments/bulk")]
    [InlineData("/data/vitals/attachments", "/data/vitals")]
    [InlineData("/data/vitals/attachments", "/DATA/vitals/Attachments/")]
    public void Bulk_exports_need_a_folder_of_their_own_apart_from_the_attachments(string attachments, string bulk)
    {
        var problems = new StorageOptions { AttachmentsPath = attachments, BulkExportsPath = bulk }.Problems();

        Assert.Equal(["Storage:BulkExportsPath must be a folder of its own, not the attachments folder or a folder inside or around it."], problems);
        Assert.Empty(new StorageOptions { AttachmentsPath = attachments, BulkExportsPath = "/data/vitals/attachments-bulk" }.Problems());
    }

    [Theory]
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0117: 'StorageOptions' does not contain a definition for 'BulkExportsPath' 
error CS0234: The type or namespace name 'Exports' does not exist in the namespace 'Vitals.Api' (are you missing an assembly reference?) 
error CS0246: The type or namespace name 'BulkExportJob' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'BulkExports' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The folder setting, the jobs, the sweep and acting as the starter**

In `client/e2e/start-vitals.mjs`, replace:

~~~~javascript
// the Angular dev server on http://localhost:4200), but on data of its own: a new temporary folder holds the SQLite
// database, the attachments, a secret key made for this run and the home folder (data-protection keys, user-secrets),
// so nothing touches the developer's database, user-secrets or ~/.aspnet. The development environment adds the sample
// data and the admin account. Playwright starts this script and stops it after the run; the folder is removed then.
import { spawn, execFileSync } from 'node:child_process';
~~~~

with:

~~~~javascript
// the Angular dev server on http://localhost:4200), but on data of its own: a new temporary folder holds the SQLite
// database, the attachments, the bulk exports' files, a secret key made for this run and the home folder
// (data-protection keys, user-secrets), so nothing touches the developer's database, user-secrets or ~/.aspnet. The
// development environment adds the sample data and the admin account. Playwright starts this script and stops it after
// the run; the folder is removed then.
import { spawn, execFileSync } from 'node:child_process';
~~~~

and replace:

~~~~javascript
mkdirSync(join(run, 'attachments'));

~~~~

with:

~~~~javascript
mkdirSync(join(run, 'attachments'));
mkdirSync(join(run, 'bulk-exports'));

~~~~

and replace:

~~~~javascript
  Storage__AttachmentsPath: join(run, 'attachments'),
  Secrets__ActiveKeyId: 'e2e',
~~~~

with:

~~~~javascript
  Storage__AttachmentsPath: join(run, 'attachments'),
  Storage__BulkExportsPath: join(run, 'bulk-exports'),
  Secrets__ActiveKeyId: 'e2e',
~~~~

In `src/Vitals.Api/Auth/HttpCurrentUser.cs`, replace:

~~~~csharp
/// The signed-in user of the current request, for the domain services (CreatedBy, UpdatedBy). Outside a request, or
/// for an anonymous one, it is <see cref="SystemUser"/>: the application acting on its own behalf.
/// </summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId => Principal is { } user && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string DisplayName => Principal switch
    {
~~~~

with:

~~~~csharp
/// The signed-in user of the current request, for the domain services (CreatedBy, UpdatedBy). Outside a request, or
/// for an anonymous one, it is <see cref="SystemUser"/>: the application acting on its own behalf, unless background
/// work for a person runs as them (<see cref="ActAs"/>).
/// </summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private static readonly AsyncLocal<Acting?> Background = new();

    public Guid? UserId => Background.Value is { } acting ? acting.UserId
        : Principal is { } user && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string DisplayName => Background.Value?.DisplayName ?? Principal switch
    {
~~~~

and replace:

~~~~csharp
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;
}
~~~~

with:

~~~~csharp
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    /// <summary>
    /// Runs the rest of this flow of work (and what it awaits) as the person who asked for it, until the returned value
    /// is disposed: a bulk export, made in the background, says who exported it as the person who started it.
    /// </summary>
    internal static IDisposable ActAs(Guid? userId, string displayName)
    {
        var previous = Background.Value;
        Background.Value = new Acting(userId, displayName);
        return new Restore(previous);
    }

    private sealed record Acting(Guid? UserId, string DisplayName);

    private sealed class Restore(Acting? previous) : IDisposable
    {
        public void Dispose() => Background.Value = previous;
    }
}
~~~~

Create `src/Vitals.Api/Exports/BulkExportSweeper.cs`:

~~~~csharp
namespace Vitals.Api.Exports;

/// <summary>
/// The clean-up job of bulk exports (sub-project 3 spec 3c): every ten minutes it removes the files whose day has
/// passed, and bulk export files nobody knows any more (<see cref="BulkExports.Sweep"/>). A file is also removed the
/// moment anyone asks after it once its day has passed (<see cref="BulkExports.Get"/>), so its expiry is exact; the
/// sweep covers the files nobody asks after.
/// </summary>
public sealed class BulkExportSweeper(BulkExports jobs, TimeProvider clock, ILogger<BulkExportSweeper> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (jobs.Sweep() is > 0 and var removed)
            {
                logger.LogInformation("Removed {Count} bulk export files.", removed);
            }
        }
    }
}
~~~~

Create `src/Vitals.Api/Exports/BulkExports.cs`:

~~~~csharp
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using Vitals.Core.Export;
using Vitals.Data.Attachments;

namespace Vitals.Api.Exports;

/// <summary>Where a bulk export is: making its file, its file ready to download, stopped, or its file removed.</summary>
public enum BulkExportState
{
    Running,
    Ready,
    Failed,
    Removed,
}

/// <summary>
/// Why a bulk export stopped, in words a person can act on (never the error's own text, which is logged): a system's
/// file couldn't be made, the .zip couldn't be written (the disk is full, or the folder can't be written), or the
/// systems or the export theme couldn't be read.
/// </summary>
public enum BulkExportFailure
{
    System,
    Storage,
    Start,
}

/// <summary>Why a bulk export's file is gone: it was downloaded, a day passed, or a newer bulk export replaced it.</summary>
public enum BulkExportRemoval
{
    Downloaded,
    Expired,
    Replaced,
}

/// <summary>
/// A bulk export (sub-project 3 spec 3c): who started it, when, with what, and how far it has got. A snapshot: each change
/// makes a new one (<see cref="BulkExports.Update"/>), so a reader never sees half a change.
/// </summary>
public sealed record BulkExportJob
{
    public required Guid Id { get; init; }

    public required ExportFormat Format { get; init; }

    public required bool IncludeArchived { get; init; }

    public required DateTime StartedAt { get; init; }

    public required Guid? StartedById { get; init; }

    public required string StartedBy { get; init; }

    public BulkExportState State { get; init; } = BulkExportState.Running;

    /// <summary>How many systems it exports (known once it has listed them).</summary>
    public int Total { get; init; }

    /// <summary>How many systems' files are in the .zip.</summary>
    public int Done { get; init; }

    /// <summary>The system being exported now, or the one whose file couldn't be made.</summary>
    public string? Current { get; init; }

    /// <summary>Why it stopped, when it failed.</summary>
    public BulkExportFailure? Failure { get; init; }

    public DateTime? FinishedAt { get; init; }

    /// <summary>When a ready file is removed if nobody has downloaded it: a day after it was finished.</summary>
    public DateTime? ExpiresAt { get; init; }

    /// <summary>"vitals-export-2026-10-03.zip".</summary>
    public string? FileName { get; init; }

    public long? SizeBytes { get; init; }

    /// <summary>How many system files the .zip holds, and the sizes of vitals-export.json and README.txt.</summary>
    public int SystemFiles { get; init; }

    public long JsonBytes { get; init; }

    public long ReadmeBytes { get; init; }

    public DateTime? RemovedAt { get; init; }

    public BulkExportRemoval? RemovedBecause { get; init; }
}

/// <summary>
/// The bulk exports of this instance (sub-project 3 spec 3c, 8): kept in memory, which fits VITALS' single instance
/// (spec 1 section 9); a restart forgets them, and the sweeper removes their files once they are a day old. One runs at
/// a time: <see cref="Start"/> refuses a second while one runs. A finished file waits in
/// <see cref="StorageOptions.BulkExportsPath"/> until it is downloaded or a day has passed, whichever comes first;
/// starting a new bulk export replaces it. A started job is handed to the worker (<c>BulkExportWorker</c>) by
/// <see cref="Run"/>, once its start is in the audit log. Only files with the names this class gives
/// (<see cref="IsBulkFile"/>) are ever deleted, whatever else the folder holds.
/// </summary>
public sealed partial class BulkExports(IOptions<StorageOptions> storage, TimeProvider clock, ILogger<BulkExports> logger)
{
    /// <summary>How long a finished file waits to be downloaded.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(1);

    /// <summary>How many past bulk exports the instance remembers (their files are long gone).</summary>
    public const int Remembered = 20;

    private readonly Lock _gate = new();
    private readonly List<BulkExportJob> _jobs = [];
    private readonly Channel<Guid> _queue = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });

    public string Folder => storage.Value.BulkExportsPath;

    public DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>The ids of started jobs, for the worker.</summary>
    public ChannelReader<Guid> Queue => _queue.Reader;

    /// <summary>The .zip of a job, finished or being written (<c>.part</c>).</summary>
    public string PathOf(Guid id) => Path.Combine(Folder, $"{id:N}.zip");

    /// <summary>Where a running job keeps its systems' envelopes until vitals-export.json is written.</summary>
    public string ScratchPathOf(Guid id) => Path.Combine(Folder, $"{id:N}.envelopes.part");

    /// <summary>Whether a file name is one this class gives: a job's .zip, its .zip.part or its envelopes.part.</summary>
    public static bool IsBulkFile(string fileName) => BulkFileName().IsMatch(fileName);

    /// <summary>
    /// Makes a bulk export, unless one is running: then the running one comes back as <c>Running</c>. A file still
    /// waiting to be downloaded is replaced. The job waits for <see cref="Run"/> (or <see cref="Abandon"/>).
    /// </summary>
    public (BulkExportJob? Started, BulkExportJob? Running) Start(ExportFormat format, bool includeArchived, Guid? userId, string userName)
    {
        BulkExportJob job;
        List<BulkExportJob> replaced;
        lock (_gate)
        {
            if (_jobs.FirstOrDefault(j => j.State == BulkExportState.Running) is { } running)
            {
                return (null, running);
            }

            var now = clock.GetUtcNow().UtcDateTime;
            replaced = [.. _jobs.Where(j => j.State == BulkExportState.Ready)];
            foreach (var old in replaced)
            {
                Replace(old with { State = BulkExportState.Removed, RemovedAt = now, RemovedBecause = BulkExportRemoval.Replaced });
            }

            job = new BulkExportJob { Id = Guid.CreateVersion7(), Format = format, IncludeArchived = includeArchived, StartedAt = now, StartedById = userId, StartedBy = userName };
            _jobs.Add(job);
            if (_jobs.Count > Remembered)
            {
                _jobs.RemoveAt(0);
            }
        }

        foreach (var old in replaced)
        {
            Delete(old.Id);
        }

        return (job, null);
    }

    /// <summary>Hands a started job to the worker.</summary>
    public void Run(Guid id) => _queue.Writer.TryWrite(id);

    /// <summary>Forgets a started job that never ran (its start couldn't be recorded).</summary>
    public void Abandon(Guid id)
    {
        lock (_gate)
        {
            _jobs.RemoveAll(j => j.Id == id && j.State == BulkExportState.Running);
        }
    }

    /// <summary>A job by its id, after removing any file whose day has passed.</summary>
    public BulkExportJob? Get(Guid id)
    {
        Expire();
        lock (_gate)
        {
            return _jobs.FirstOrDefault(j => j.Id == id);
        }
    }

    /// <summary>The newest job, after removing any file whose day has passed: what the Systems list shows.</summary>
    public BulkExportJob? Latest()
    {
        Expire();
        lock (_gate)
        {
            return _jobs.LastOrDefault();
        }
    }

    /// <summary>Changes a job (the worker's progress); a job that is no longer known is left alone.</summary>
    public BulkExportJob? Update(Guid id, Func<BulkExportJob, BulkExportJob> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (_gate)
        {
            var index = _jobs.FindIndex(j => j.Id == id);
            if (index < 0)
            {
                return null;
            }

            _jobs[index] = change(_jobs[index]);
            return _jobs[index];
        }
    }

    /// <summary>The file has been downloaded: it is removed.</summary>
    public void Downloaded(Guid id)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (Update(id, j => j.State == BulkExportState.Ready ? j with { State = BulkExportState.Removed, RemovedAt = now, RemovedBecause = BulkExportRemoval.Downloaded } : j) is { RemovedBecause: BulkExportRemoval.Downloaded })
        {
            Delete(id);
        }
    }

    /// <summary>Removes the files whose day has passed (the jobs this instance knows). Returns how many files went.</summary>
    public int Expire()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        List<BulkExportJob> expired;
        lock (_gate)
        {
            expired = [.. _jobs.Where(j => j.State == BulkExportState.Ready && j.ExpiresAt <= now)];
            foreach (var job in expired)
            {
                Replace(job with { State = BulkExportState.Removed, RemovedAt = now, RemovedBecause = BulkExportRemoval.Expired });
            }
        }

        return expired.Count(job => Delete(job.Id));
    }

    /// <summary>
    /// <see cref="Expire"/>, then any bulk export file in the folder that no running or ready job owns and that is older
    /// than a day: left by an earlier run of VITALS, or one a delete couldn't remove at the time. Files with other names
    /// are never touched. Returns how many files went.
    /// </summary>
    public int Sweep()
    {
        var removed = Expire();
        var now = clock.GetUtcNow().UtcDateTime;
        HashSet<string> kept;
        lock (_gate)
        {
            kept = [.. _jobs.Where(j => j.State is BulkExportState.Ready or BulkExportState.Running).Select(j => $"{j.Id:N}")];
        }

        try
        {
            if (Directory.Exists(Folder))
            {
                foreach (var file in Directory.EnumerateFiles(Folder))
                {
                    var name = Path.GetFileName(file);
                    if (IsBulkFile(name) && !kept.Contains(name[..32]) && File.GetLastWriteTimeUtc(file) <= now - KeptFor && TryDelete(file))
                    {
                        removed++;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The bulk exports folder {Folder} could not be read; the next sweep tries again.", Folder);
        }

        return removed;
    }

    /// <summary>Deletes a job's files (finished or partly written); false when there was none or it couldn't be deleted.</summary>
    public bool Delete(Guid id) => TryDelete(PathOf(id)) | TryDelete(PathOf(id) + ".part") | TryDelete(ScratchPathOf(id));

    private bool TryDelete(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return false;
            }

            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left for the sweeper, which tries again once the file is a day old.
            logger.LogWarning(ex, "The bulk export file {Path} could not be deleted; the sweeper will try again.", path);
            return false;
        }
    }

    private void Replace(BulkExportJob job) => _jobs[_jobs.FindIndex(j => j.Id == job.Id)] = job;

    [GeneratedRegex("^[0-9a-f]{32}\\.(zip|zip\\.part|envelopes\\.part)$")]
    private static partial Regex BulkFileName();
}
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
    /// The startup order of spec 3: the secret key (created in Development when there is none), the attachments folder
    /// (created and checked), the database (kept alive when in memory, its folder created when it is a SQLite file),
    /// migrations, the roles, the reference data, the admin account, the sample data (Seed:SampleData, which stores a
~~~~

with:

~~~~csharp
    /// The startup order of spec 3: the secret key (created in Development when there is none), the attachments folder
    /// and the bulk exports folder (created and checked), the database (kept alive when in memory, its folder created when it is a SQLite file),
    /// migrations, the roles, the reference data, the admin account, the sample data (Seed:SampleData, which stores a
~~~~

and replace:

~~~~csharp
        StorageSetup.CheckAttachmentsFolder(app.Services, logger);

~~~~

with:

~~~~csharp
        StorageSetup.CheckAttachmentsFolder(app.Services, logger);
        StorageSetup.CheckBulkExportsFolder(app.Services, app.Environment.ContentRootPath, logger);

~~~~

In `src/Vitals.Api/Hosting/StorageSetup.cs`, replace:

~~~~csharp
using Microsoft.Extensions.Options;
using Vitals.Data.Attachments;
~~~~

with:

~~~~csharp
using Microsoft.Extensions.Options;
using Vitals.Api.Exports;
using Vitals.Data.Attachments;
~~~~

and replace:

~~~~csharp
/// <summary>
/// The Storage settings (spec 4.5): bound from configuration, a relative <c>AttachmentsPath</c> resolved against the
/// content root (the API project folder under <c>dotnet run</c>, as for the SQLite database), and checked when the host
~~~~

with:

~~~~csharp
/// <summary>
/// The Storage settings (spec 4.5): bound from configuration, a relative <c>AttachmentsPath</c> (and
/// <c>BulkExportsPath</c>, sub-project 3) resolved against the
/// content root (the API project folder under <c>dotnet run</c>, as for the SQLite database), and checked when the host
~~~~

and replace:

~~~~csharp
                    options.AttachmentsPath = Path.GetFullPath(Path.Combine(contentRoot, options.AttachmentsPath));
                }
~~~~

with:

~~~~csharp
                    options.AttachmentsPath = Path.GetFullPath(Path.Combine(contentRoot, options.AttachmentsPath));
                }

                if (!string.IsNullOrWhiteSpace(options.BulkExportsPath) && !Path.IsPathRooted(options.BulkExportsPath))
                {
                    options.BulkExportsPath = Path.GetFullPath(Path.Combine(contentRoot, options.BulkExportsPath));
                }
~~~~

and replace:

~~~~csharp

    private sealed class StorageOptionsValidation : IValidateOptions<StorageOptions>
~~~~

with:

~~~~csharp

    /// <summary>
    /// Creates the bulk exports folder when it is missing and checks, before anything can be swept there, that it is a
    /// folder of its own: not one that holds VITALS itself (the content root), and holding no files but bulk export
    /// files (so a setting that names App_Data, beside the database, stops startup instead of ever exposing it to the
    /// sweep); and that VITALS can write and delete a file there. What the operating system or a file manager leaves in
    /// a folder (hidden or system files such as .DS_Store, Thumbs.db and desktop.ini) and subfolders don't count; the
    /// sweep never touches them either. A folder that fails stops startup (logged as Critical).
    /// </summary>
    public static void CheckBulkExportsFolder(IServiceProvider services, string contentRoot, ILogger logger)
    {
        var folder = services.GetRequiredService<IOptions<StorageOptions>>().Value.BulkExportsPath;
        var own = $"Set {StorageOptions.Section}:BulkExportsPath to an empty folder of its own, such as App_Data/bulk-exports.";
        string? problem;
        Exception? error = null;
        try
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(contentRoot)) + Path.DirectorySeparatorChar;
            var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
            if (root.StartsWith(full, StringComparison.OrdinalIgnoreCase))
            {
                problem = $"VITALS cannot keep bulk exports in {folder}: it holds VITALS itself. {own}";
            }
            else
            {
                Directory.CreateDirectory(folder);
                var foreign = Directory.EnumerateFiles(folder).Select(Path.GetFileName).FirstOrDefault(name => !BulkExports.IsBulkFile(name!) && !IsSystemFile(Path.Combine(folder, name!)));
                if (foreign is not null)
                {
                    problem = $"VITALS cannot keep bulk exports in {folder}: it holds {foreign}, which isn't a bulk export. {own}";
                }
                else
                {
                    var probe = Path.Combine(folder, $"{Guid.NewGuid():N}.zip.part");
                    File.WriteAllBytes(probe, []);
                    File.Delete(probe);
                    problem = null;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex;
            problem = $"VITALS cannot write bulk exports to {folder}. Set {StorageOptions.Section}:BulkExportsPath to a folder it can write.";
        }

        if (problem is not null)
        {
            logger.LogCritical(error, "{Problem} VITALS cannot start.", problem);
            throw new InvalidOperationException(problem, error);
        }
    }

    /// <summary>A file the operating system or a file manager keeps in any folder: hidden, a system file, or one of their names.</summary>
    private static bool IsSystemFile(string path)
    {
        var name = Path.GetFileName(path);
        return name.StartsWith('.')
            || name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase)
            || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)
            || (File.GetAttributes(path) & (FileAttributes.Hidden | FileAttributes.System)) != 0;
    }

    private sealed class StorageOptionsValidation : IValidateOptions<StorageOptions>
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
using Vitals.Api.Endpoints;
using Vitals.Api.Hosting;
~~~~

with:

~~~~csharp
using Vitals.Api.Endpoints;
using Vitals.Api.Exports;
using Vitals.Api.Hosting;
~~~~

and replace:

~~~~csharp
builder.Services.AddSingleton<IOnCallRenderer, OnCallRenderer>();

~~~~

with:

~~~~csharp
builder.Services.AddSingleton<IOnCallRenderer, OnCallRenderer>();
builder.Services.AddSingleton<BulkExports>();
if (!BuildTimeDocument.IsGenerating)
{
    builder.Services.AddHostedService<BulkExportSweeper>();
}

~~~~

In `src/Vitals.Api/Vitals.Api.csproj`, replace:

~~~~xml
    <PackageReference Include="Scalar.AspNetCore" />
  </ItemGroup>
~~~~

with:

~~~~xml
    <PackageReference Include="Scalar.AspNetCore" />
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Api.Tests" />
  </ItemGroup>
~~~~

In `src/Vitals.Data/Attachments/StorageOptions.cs`, replace:

~~~~csharp
    public string AttachmentsPath { get; set; } = "App_Data/attachments";

~~~~

with:

~~~~csharp
    public string AttachmentsPath { get; set; } = "App_Data/attachments";

    /// <summary>
    /// Where a bulk export's .zip waits to be downloaded (sub-project 3 spec 3c): a folder of its own, kept for at most a
    /// day; relative to the API project folder like <see cref="AttachmentsPath"/>.
    /// </summary>
    public string BulkExportsPath { get; set; } = "App_Data/bulk-exports";

~~~~

and replace:

~~~~csharp
            problems.Add($"{Section}:AttachmentsPath must name a folder.");
        }
~~~~

with:

~~~~csharp
            problems.Add($"{Section}:AttachmentsPath must name a folder.");
        }

        if (string.IsNullOrWhiteSpace(BulkExportsPath))
        {
            problems.Add($"{Section}:BulkExportsPath must name a folder.");
        }
        else if (!string.IsNullOrWhiteSpace(AttachmentsPath) && Overlap(AttachmentsPath, BulkExportsPath))
        {
            problems.Add($"{Section}:BulkExportsPath must be a folder of its own, not the attachments folder or a folder inside or around it.");
        }
~~~~

and replace:

~~~~csharp
    };
}
~~~~

with:

~~~~csharp
    };

    /// <summary>Whether two folders are the same, or one holds the other.</summary>
    private static bool Overlap(string first, string second)
    {
        static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar;
        var (a, b) = (Full(first), Full(second));
        return a.StartsWith(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(a, StringComparison.OrdinalIgnoreCase);
    }
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   189, Skipped:     0, Total:   189
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   668, Skipped:     0, Total:   668
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add client/e2e/start-vitals.mjs src/Vitals.Api/Auth/HttpCurrentUser.cs src/Vitals.Api/Exports/BulkExportSweeper.cs src/Vitals.Api/Exports/BulkExports.cs src/Vitals.Api/Hosting/StartupWork.cs src/Vitals.Api/Hosting/StorageSetup.cs src/Vitals.Api/Program.cs src/Vitals.Api/Vitals.Api.csproj src/Vitals.Data/Attachments/StorageOptions.cs
git add tests/Vitals.Api.Tests/AuthSetupTests.cs tests/Vitals.Api.Tests/BulkExportsTests.cs tests/Vitals.Api.Tests/StorageSetupTests.cs tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs tests/Vitals.Data.Tests/Attachments/StorageOptionsTests.cs
git commit -q -F - <<'EOF'
feat(api): bulk exports' jobs, one at a time, their files kept a day in a folder of their own and swept

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 3: The endpoints and the worker

Decisions 40 to 42. `POST exports/bulk` (202 with where to follow it; 409 naming the running job), `GET
exports/bulk/latest`, `GET exports/bulk/{id}` and `GET exports/bulk/{id}/file` (sent once, never cached), for
Administrators. `BulkExportWorker` exports every system as the person who started the job into the .zip, says why a job
failed, and checks the free space first. The client's types are regenerated.

**Files:**
- Create: `src/Vitals.Api/Contracts/BulkExportContracts.cs`, `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`, `src/Vitals.Api/Exports/BulkExportWorker.cs`, `tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs`
- Modify: `client/src/app/api/schema.d.ts`, `src/Vitals.Api/Program.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs`:

~~~~csharp
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Exports;
using Vitals.Api.Tests.Support;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Seeding;
using Vitals.Export;

namespace Vitals.Api.Tests;

/// <summary>POST exports/bulk, GET exports/bulk/{id}, …/latest and …/{id}/file (sub-project 3 spec 3c, 4, 5, 6).</summary>
public sealed class BulkExportEndpointsTests(SampleDataFactory samples) : IClassFixture<SampleDataFactory>, IDisposable
{
    private readonly List<string> _folders = [];

    public void Dispose()
    {
        foreach (var folder in _folders.Where(Directory.Exists))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A host of the sample data with other services, and a bulk exports folder of its own.</summary>
    private WebApplicationFactory<Program> Host(Action<IServiceCollection> services)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");
        _folders.Add(folder);
        return samples.Seeded.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Storage:BulkExportsPath", folder);
            builder.ConfigureTestServices(services);
        });
    }

    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task<JsonObject> StartAsync(ApiSession admin, object body, HttpStatusCode expected = HttpStatusCode.Accepted)
    {
        var response = await admin.Client.PostAsJsonAsync("/api/v1/exports/bulk", body);
        Assert.Equal(expected, response.StatusCode);
        return await response.JsonAsync();
    }

    /// <summary>Follows a job until it is no longer running.</summary>
    private static async Task<JsonObject> FinishedAsync(ApiSession admin, Guid id)
    {
        for (var tries = 0; tries < 600; tries++)
        {
            var job = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/exports/bulk/{id}"))!;
            if (job["state"]!.GetValue<string>() != "running")
            {
                return job;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("The bulk export didn't finish in a minute.");
    }

    private static async Task<List<string>> SystemNamesAsync(WebApplicationFactory<Program> host, bool archived)
    {
        using var scope = host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.OfType<SystemRecord>().Where(s => archived || !s.IsArchived).Select(s => s.Name).ToListAsync();
    }

    private static async Task<ZipArchive> DownloadAsync(ApiSession admin, Guid id)
    {
        var response = await admin.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return new ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
    }

    [Fact]
    public async Task An_administrator_starts_one_follows_it_and_downloads_its_zip_once()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var active = await SystemNamesAsync(samples.Seeded, archived: false);
        var me = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!["displayName"]!.GetValue<string>();

        var response = await admin.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html" });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var started = await response.JsonAsync();
        var id = started.Id();
        Assert.Equal($"/api/v1/exports/bulk/{id}", response.Headers.Location!.OriginalString);
        Assert.Equal(("running", "html", false, me), (started["state"]!.GetValue<string>(), started["format"]!.GetValue<string>(), started["includeArchived"]!.GetValue<bool>(), started["startedBy"]!.GetValue<string>()));
        var ready = await FinishedAsync(admin, id);
        Assert.Equal("ready", ready["state"]!.GetValue<string>());
        Assert.Equal((active.Count, active.Count, active.Count), (ready["total"]!.GetValue<int>(), ready["done"]!.GetValue<int>(), ready["systemFiles"]!.GetValue<int>()));
        Assert.Equal($"vitals-export-{Today}.zip", ready["fileName"]!.GetValue<string>());
        Assert.Equal(ready["finishedAt"]!.GetValue<DateTime>().AddDays(1), ready["expiresAt"]!.GetValue<DateTime>());
        Assert.Equal(id, (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/exports/bulk/latest"))!["job"]!.Id());

        var file = await admin.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");

        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal(("application/zip", "attachment", $"vitals-export-{Today}.zip"), (file.Content.Headers.ContentType!.MediaType, file.Content.Headers.ContentDisposition!.DispositionType, file.Content.Headers.ContentDisposition.FileNameStar));
        Assert.True(file.Headers.CacheControl!.NoStore);
        var bytes = await file.Content.ReadAsByteArrayAsync();
        Assert.Equal(ready["sizeBytes"]!.GetValue<long>(), bytes.LongLength);
        using var zip = new ZipArchive(new MemoryStream(bytes));
        Assert.Contains("Harbor-HR.html", zip.Entries.Select(e => e.FullName));
        Assert.DoesNotContain("PeopleTrack.html", zip.Entries.Select(e => e.FullName));
        Assert.Equal(active.Count + 2, zip.Entries.Count);
        Assert.Equal(["README.txt", "vitals-export.json"], zip.Entries.Select(e => e.FullName).Where(n => !n.EndsWith(".html", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        var readme = new StreamReader(zip.GetEntry("README.txt")!.Open()).ReadToEnd();
        Assert.Contains($"by {me}.", readme, StringComparison.Ordinal);

        // Sent once: the file is removed, and the job says so.
        await WaitAsync(async () => (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/exports/bulk/{id}"))!["state"]!.GetValue<string>() == "removed");
        var removed = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/exports/bulk/{id}"))!;
        Assert.Equal("downloaded", removed["removedBecause"]!.GetValue<string>());
        Assert.False(File.Exists(samples.Seeded.Services.GetRequiredService<BulkExports>().PathOf(id)));
        var again = await admin.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
        Assert.Equal(BulkExportEndpoints.GoneTitle, await again.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Starting_and_downloading_are_in_the_audit_log()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var id = (await StartAsync(admin, new { format = "md", includeArchived = true })).Id();
        var ready = await FinishedAsync(admin, id);

        using var zip = await DownloadAsync(admin, id);

        var events = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=BulkExport&entityId={id}"))!["items"]!.AsArray();
        Assert.Equal(["export", "create"], events.Select(e => e!["action"]!.GetValue<string>()));
        Assert.Equal("""{"format":"md","includeArchived":true}""", events[1]!["changes"]!.ToJsonString());
        Assert.Equal($$"""{"format":"md","includeArchived":true,"systems":{{ready["systemFiles"]}},"fileName":"vitals-export-{{Today}}.zip"}""", events[0]!["changes"]!.ToJsonString());
    }

    [Fact]
    public async Task Archived_systems_are_in_it_only_when_asked_for_marked_archived()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var all = await SystemNamesAsync(samples.Seeded, archived: true);
        var id = (await StartAsync(admin, new { format = "md", includeArchived = true })).Id();
        Assert.Equal(all.Count, (await FinishedAsync(admin, id))["systemFiles"]!.GetValue<int>());

        using var zip = await DownloadAsync(admin, id);

        var archived = new StreamReader(zip.GetEntry("PeopleTrack.md")!.Open()).ReadToEnd();
        Assert.Contains("Archived", archived, StringComparison.Ordinal);
        var envelopes = JsonNode.Parse(zip.GetEntry("vitals-export.json")!.Open())!.AsArray();
        Assert.Equal(all.Order(StringComparer.Ordinal), envelopes.Select(e => e!["record"]!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("html")]
    [InlineData("pdf")]
    [InlineData("docx")]
    [InlineData("md")]
    [InlineData("json")]
    public async Task No_secret_value_and_no_attachment_reaches_a_bulk_export(string format)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var id = (await StartAsync(admin, new { format, includeArchived = true })).Id();
        Assert.Equal("ready", (await FinishedAsync(admin, id))["state"]!.GetValue<string>());

        using var zip = await DownloadAsync(admin, id);

        var texts = new List<string>();
        foreach (var entry in zip.Entries)
        {
            Assert.DoesNotContain('/', entry.FullName);
            using var copy = new MemoryStream();
            await entry.Open().CopyToAsync(copy);
            var bytes = copy.ToArray();
            texts.AddRange(Path.GetExtension(entry.Name) switch
            {
                ".docx" => new ZipArchive(new MemoryStream(bytes)).Entries.Select(e => new StreamReader(e.Open(), Encoding.Latin1).ReadToEnd()),
                ".pdf" => PdfDocument.Open(bytes).GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text))),
                _ => [Encoding.UTF8.GetString(bytes)],
            });
        }

        Assert.All(texts, text => Assert.DoesNotContain(SampleData.SftpSecretValue, text, StringComparison.Ordinal));
        Assert.Contains(texts, text => text.Contains("Harbor HR", StringComparison.Ordinal));
        var envelope = JsonNode.Parse(zip.GetEntry("vitals-export.json")!.Open())!.AsArray()[0]!;
        Assert.Equal(("json", false, false), (envelope["options"]!["format"]!.GetValue<string>(), envelope["options"]!["includeAttachments"]!.GetValue<bool>(), envelope["options"]!["includeSensitive"]!.GetValue<bool>()));
    }

    [Theory]
    [InlineData("{}", "format", "Choose a format: html, pdf, docx, md, json.")]
    [InlineData("""{"format":"rtf"}""", "format", "Choose a format: html, pdf, docx, md, json.")]
    [InlineData("""{"format":"pdf","includeSensitive":true}""", "includeSensitive", BulkExportEndpoints.UnknownOptionMessage)]
    public async Task A_missing_or_unknown_format_or_option_is_a_400_at_its_name(string body, string field, string message)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);

        var response = await admin.Client.PostAsync("/api/v1/exports/bulk", RecordApi.RawJson(body));

        Assert.Equal([message], (await response.ErrorsAsync())[field]);
    }

    [Fact]
    public async Task An_unknown_job_is_a_404()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);

        var status = await admin.Client.GetAsync($"/api/v1/exports/bulk/{Guid.CreateVersion7()}");
        var file = await admin.Client.GetAsync($"/api/v1/exports/bulk/{Guid.CreateVersion7()}/file");

        Assert.Equal(BulkExportEndpoints.MissingTitle, await status.ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(BulkExportEndpoints.MissingTitle, await file.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task It_is_for_administrators_and_needs_the_antiforgery_token()
    {
        var editor = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Editor);
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        admin.SendXsrfHeader = false;

        var asEditor = await editor.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html" });
        var latest = await editor.Client.GetAsync("/api/v1/exports/bulk/latest");
        var withoutToken = await admin.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html" });

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (asEditor.StatusCode, latest.StatusCode));
        Assert.Equal(AntiforgeryMiddleware.Title, await withoutToken.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task One_runs_at_a_time_and_its_file_waits_until_it_is_finished()
    {
        var gate = new GateRenderer();
        using var slow = Host(services => services.AddSingleton<IExportRenderer>(gate));
        var admin = await ApiSession.AdminAsync(slow);
        var first = (await StartAsync(admin, new { format = "html" })).Id();
        await gate.Entered.WaitAsync(TimeSpan.FromSeconds(30));

        var second = await admin.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "pdf" });
        var early = await admin.Client.GetAsync($"/api/v1/exports/bulk/{first}/file");
        var running = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/exports/bulk/{first}"))!;

        var problem = await second.JsonAsync();
        Assert.Equal((409, BulkExportEndpoints.RunningTitle, first), (problem["status"]!.GetValue<int>(), problem["title"]!.GetValue<string>(), problem[BulkExportEndpoints.RunningJobExtension]!.GetValue<Guid>()));
        Assert.Equal(BulkExportEndpoints.NotReadyTitle, await early.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(("running", 0), (running["state"]!.GetValue<string>(), running["done"]!.GetValue<int>()));
        Assert.True(running["total"]!.GetValue<int>() > 1);
        Assert.False(string.IsNullOrEmpty(running["current"]!.GetValue<string>()));

        // Meanwhile people's own changes are theirs: the job acts as its starter only for its own work.
        var editor = await ApiSession.WithRoleAsync(slow, Roles.Editor);
        var editorName = (await editor.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!["displayName"]!.GetValue<string>();
        using (var scope = slow.Services.CreateScope())
        {
            var template = await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.Where(r => r.Name == SampleData.HarborHr).Select(r => r.TemplateId).SingleAsync();
            Assert.Equal(editorName, (await editor.CreateSystemAsync(template))["createdBy"]!.GetValue<string>());
        }

        gate.Open();
        Assert.Equal("ready", (await FinishedAsync(admin, first))["state"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.Accepted, (await admin.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "md" })).StatusCode);
        var latest = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/exports/bulk/latest"))!["job"]!;
        await FinishedAsync(admin, latest.Id());
        var replaced = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/exports/bulk/{first}"))!;
        Assert.Equal(("removed", "replaced"), (replaced["state"]!.GetValue<string>(), replaced["removedBecause"]!.GetValue<string>()));
    }

    [Fact]
    public async Task A_job_that_fails_says_at_which_system_keeps_nothing_and_can_be_started_again()
    {
        using var failing = Host(services => services.AddSingleton<IExportRenderer>(new FailingRenderer(new InvalidOperationException("The renderer broke."))));
        var admin = await ApiSession.AdminAsync(failing);
        var id = (await StartAsync(admin, new { format = "html" })).Id();

        var failed = await FinishedAsync(admin, id);

        Assert.Equal(("failed", "system", SampleData.HarborHr), (failed["state"]!.GetValue<string>(), failed["failedBecause"]!.GetValue<string>(), failed["current"]!.GetValue<string>()));
        var jobs = failing.Services.GetRequiredService<BulkExports>();
        Assert.False(File.Exists(jobs.PathOf(id)) || File.Exists(jobs.PathOf(id) + ".part"));
        Assert.Equal(BulkExportEndpoints.GoneTitle, await (await admin.Client.GetAsync($"/api/v1/exports/bulk/{id}/file")).ProblemTitleAsync(HttpStatusCode.NotFound));
        var again = (await StartAsync(admin, new { format = "html" })).Id();
        Assert.Equal("failed", (await FinishedAsync(admin, again))["state"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_zip_that_cannot_be_written_fails_as_storage_not_at_a_system()
    {
        using var full = Host(services => services.AddSingleton<IExportRenderer>(new FailingRenderer(new IOException("No space left on device."))));
        var admin = await ApiSession.AdminAsync(full);
        var id = (await StartAsync(admin, new { format = "html" })).Id();

        var failed = await FinishedAsync(admin, id);

        Assert.Equal(("failed", "storage"), (failed["state"]!.GetValue<string>(), failed["failedBecause"]!.GetValue<string>()));
        Assert.Null(failed["current"]);
    }

    [Fact]
    public async Task Two_downloads_at_once_both_get_the_whole_file_then_it_is_gone()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var id = (await StartAsync(admin, new { format = "json" })).Id();
        var size = (await FinishedAsync(admin, id))["sizeBytes"]!.GetValue<long>();

        var both = await Task.WhenAll(admin.Client.GetAsync($"/api/v1/exports/bulk/{id}/file"), admin.Client.GetAsync($"/api/v1/exports/bulk/{id}/file"));

        Assert.All(both, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.All(await Task.WhenAll(both.Select(r => r.Content.ReadAsByteArrayAsync())), bytes => Assert.Equal(size, bytes.LongLength));
        await WaitAsync(async () => (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/exports/bulk/{id}"))!["state"]!.GetValue<string>() == "removed");
        Assert.False(File.Exists(samples.Seeded.Services.GetRequiredService<BulkExports>().PathOf(id)));
    }

    private static async Task WaitAsync(Func<Task<bool>> condition)
    {
        for (var tries = 0; tries < 100 && !await condition(); tries++)
        {
            await Task.Delay(50);
        }
    }

    /// <summary>Holds the first system's file until the test opens it, so a job is surely running.</summary>
    private sealed class GateRenderer : IExportRenderer
    {
        private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly SemaphoreSlim _entered = new(0);

        public Task Entered => _entered.WaitAsync();

        public void Open() => _open.TrySetResult();

        public RenderedExport Render(ExportBundle bundle, ExportTheme theme)
        {
            _entered.Release();
            _open.Task.Wait();
            return new ExportRenderer().Render(bundle, theme);
        }
    }

    /// <summary>Breaks on Harbor HR with the given error: a system whose file can't be made, or a disk that is full.</summary>
    private sealed class FailingRenderer(Exception error) : IExportRenderer
    {
        public RenderedExport Render(ExportBundle bundle, ExportTheme theme) =>
            bundle.Data.Record.Name == SampleData.HarborHr ? throw error : new ExportRenderer().Render(bundle, theme);
    }
}
~~~~

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
        { "GET api/v1/settings/export-theme/logo", Policies.CanRead },
    };
~~~~

with:

~~~~csharp
        { "GET api/v1/settings/export-theme/logo", Policies.CanRead },
        { "POST api/v1/exports/bulk", Policies.CanAdminister },
        { "GET api/v1/exports/bulk/latest", Policies.CanAdminister },
        { "GET api/v1/exports/bulk/{id:guid}", Policies.CanAdminister },
        { "GET api/v1/exports/bulk/{id:guid}/file", Policies.CanAdminister },
    };
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0103: The name 'BulkExportEndpoints' does not exist in the current context 
~~~~

- [ ] **Step 3: The contracts, the endpoints and the worker**

Create `src/Vitals.Api/Contracts/BulkExportContracts.cs`:

~~~~csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Vitals.Api.Exports;
using Vitals.Core.Export;

namespace Vitals.Api.Contracts;

/// <summary>A bulk export to start (sub-project 3 spec 3c, 4): every system in one format, the archived ones when asked.</summary>
public sealed record StartBulkExportRequest
{
    /// <summary>html, pdf, docx, md or json: the format of each system's file.</summary>
    public string? Format { get; init; }

    /// <summary>Archived systems too, marked "Archived". Left out unless asked for.</summary>
    public bool IncludeArchived { get; init; }

    /// <summary>Members this version doesn't know: each is refused, at its name, rather than ignored.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; init; }
}

/// <summary>
/// A bulk export: running (how many of how many systems, and which now), ready (its file, its size, what is in it and
/// when it is removed), failed (<c>failedBecause</c>: "system", with the system in <c>current</c>; "storage", the .zip
/// couldn't be written; "start", the systems or the theme couldn't be read), or removed (<c>removedBecause</c>: "downloaded", "expired" after a day,
/// or "replaced" by a newer one).
/// </summary>
public sealed record BulkExportResponse(
    Guid Id,
    BulkExportState State,
    string Format,
    bool IncludeArchived,
    DateTime StartedAt,
    string StartedBy,
    int Total,
    int Done,
    string? Current,
    string? FailedBecause,
    DateTime? FinishedAt,
    DateTime? ExpiresAt,
    string? FileName,
    long? SizeBytes,
    int SystemFiles,
    long JsonBytes,
    long ReadmeBytes,
    DateTime? RemovedAt,
    string? RemovedBecause)
{
    public static BulkExportResponse From(BulkExportJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return new(
            job.Id,
            job.State,
            ExportFormats.Name(job.Format),
            job.IncludeArchived,
            job.StartedAt,
            job.StartedBy,
            job.Total,
            job.Done,
            job.Current,
            job.Failure is { } failure ? JsonNamingPolicy.CamelCase.ConvertName(failure.ToString()) : null,
            job.FinishedAt,
            job.ExpiresAt,
            job.FileName,
            job.SizeBytes,
            job.SystemFiles,
            job.JsonBytes,
            job.ReadmeBytes,
            job.RemovedAt,
            job.RemovedBecause is { } why ? JsonNamingPolicy.CamelCase.ConvertName(why.ToString()) : null);
    }
}

/// <summary>The newest bulk export of this instance, or null when there has been none since it started.</summary>
public sealed record LatestBulkExportResponse(BulkExportResponse? Job);
~~~~

Create `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Exports;
using Vitals.Api.Http;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Export;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Bulk export (sub-project 3 spec 3c, 4, 5), for Administrators: <c>POST exports/bulk</c> starts one (a 202 with where
/// to follow it; a 409 naming the running one when one runs), <c>GET exports/bulk/{id}</c> and <c>GET
/// exports/bulk/latest</c> say how it is going, and <c>GET exports/bulk/{id}/file</c> sends the finished .zip once,
/// then removes it. Starting and downloading are audited (<c>BulkExport</c>: Create, then Export).
/// </summary>
public static class BulkExportEndpoints
{
    public const string RunningTitle = "A bulk export is already running. Wait for it to finish, then start another.";

    public const string MissingTitle = "This bulk export doesn't exist. Start a new one.";

    public const string NotReadyTitle = "This bulk export's file isn't ready yet.";

    public const string GoneTitle = "This bulk export's file is no longer kept. Start a new one.";

    public const string UnknownOptionMessage = "This isn't a bulk export option. Use format or includeArchived.";

    /// <summary>The 409's member naming the bulk export that runs.</summary>
    public const string RunningJobExtension = "runningJobId";

    public static RouteGroupBuilder MapBulkExportEndpoints(this RouteGroupBuilder api)
    {
        var bulk = api.MapGroup("/exports/bulk").WithTags("Exports").RequireAuthorization(Policies.CanAdminister);

        bulk.MapPost("", async (StartBulkExportRequest request, BulkExports jobs, ExportBuilder builder, ICurrentUser user, CancellationToken cancellationToken) =>
            {
                var errors = (request.Unknown ?? []).Keys.Select(name => new FieldError(name, UnknownOptionMessage)).ToList();
                var format = ExportFormats.Parse(request.Format);
                if (format is null)
                {
                    errors.Insert(0, new FieldError("format", $"Choose a format: {string.Join(", ", ExportFormats.Names)}."));
                }

                if (errors.Count > 0)
                {
                    return ApiResults.ValidationProblem(errors);
                }

                var (started, running) = jobs.Start(format!.Value, request.IncludeArchived, user.UserId, user.DisplayName);
                if (started is null)
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: RunningTitle, extensions: new Dictionary<string, object?> { [RunningJobExtension] = running!.Id });
                }

                // Recorded before it runs: a start that can't be audited doesn't happen.
                try
                {
                    await builder.AuditBulkAsync(started.Id, AuditAction.Create, new JsonObject { ["format"] = ExportFormats.Name(started.Format), ["includeArchived"] = started.IncludeArchived }, cancellationToken);
                }
                catch
                {
                    jobs.Abandon(started.Id);
                    throw;
                }

                jobs.Run(started.Id);
                return TypedResults.Accepted($"/api/v1/exports/bulk/{started.Id}", BulkExportResponse.From(started));
            })
            .Produces<BulkExportResponse>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("StartBulkExport")
            .WithSummary("Starts a bulk export of every system in one format (html, pdf, docx, md or json), archived systems too when includeArchived is true, each with its components and knowledge entries; attachments and sensitive fields are always left out. It runs in the background: follow it at the Location. One runs at a time: a 409 names the running one (runningJobId). Starting it is recorded in the audit log.");

        bulk.MapGet("/latest", (BulkExports jobs) => TypedResults.Ok(new LatestBulkExportResponse(jobs.Latest() is { } job ? BulkExportResponse.From(job) : null)))
            .Produces<LatestBulkExportResponse>()
            .WithName("GetLatestBulkExport")
            .WithSummary("The newest bulk export since VITALS started (running, ready, failed or removed), or null: what the Systems list shows.");

        bulk.MapGet("/{id:guid}", (Guid id, BulkExports jobs) =>
                jobs.Get(id) is { } job ? (IResult)TypedResults.Ok(BulkExportResponse.From(job)) : TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: MissingTitle))
            .Produces<BulkExportResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetBulkExport")
            .WithSummary("A bulk export: running (done of total systems, and the one now), ready (its file, size and what is in it, and when it is removed), failed (failedBecause: system, at the system in current; storage, the .zip couldn't be written; start, the systems couldn't be read) or removed (removedBecause: downloaded, expired a day after it finished, or replaced by a newer one).");

        bulk.MapGet("/{id:guid}/file", async Task<IResult> (Guid id, BulkExports jobs, ExportBuilder builder, HttpContext context, CancellationToken cancellationToken) =>
            {
                var job = jobs.Get(id);
                if (job is not { State: BulkExportState.Ready })
                {
                    return job switch
                    {
                        null => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: MissingTitle),
                        { State: BulkExportState.Running } => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: NotReadyTitle),
                        _ => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: GoneTitle),
                    };
                }

                // Opened before anything is recorded, and shared for deleting: a file removed meanwhile (a day passed, a
                // newer export replaced it) is a 404, and one being sent can still be removed once its day passes.
                FileStream stream;
                try
                {
                    stream = new FileStream(jobs.PathOf(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    jobs.Downloaded(id);
                    return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: GoneTitle);
                }

                try
                {
                    await builder.AuditBulkAsync(id, AuditAction.Export, new JsonObject
                    {
                        ["format"] = ExportFormats.Name(job.Format),
                        ["includeArchived"] = job.IncludeArchived,
                        ["systems"] = job.SystemFiles,
                        ["fileName"] = job.FileName,
                    }, cancellationToken);
                }
                catch
                {
                    await stream.DisposeAsync();
                    throw;
                }

                // Sent once: the file is removed when the download has gone through (an interrupted one can be tried again).
                context.Response.OnCompleted(() =>
                {
                    if (!context.RequestAborted.IsCancellationRequested)
                    {
                        jobs.Downloaded(id);
                    }

                    return Task.CompletedTask;
                });
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
                return TypedResults.File(stream, "application/zip", job.FileName);
            })
            .Produces<Stream>(StatusCodes.Status200OK, "application/zip")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("DownloadBulkExport")
            .WithSummary("The finished bulk export, vitals-export-{day}.zip: a file for each system, vitals-export.json (every system's vitals.export/v1 envelope) and README.txt. It is sent once and removed after the download, never cached; the download is recorded in the audit log.");

        return api;
    }
}
~~~~

Create `src/Vitals.Api/Exports/BulkExportWorker.cs`:

~~~~csharp
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Core.Export;
using Vitals.Data.Export;
using Vitals.Data.Settings;
using Vitals.Export;
using Vitals.Export.Bulk;

namespace Vitals.Api.Exports;

/// <summary>
/// Makes bulk exports, one at a time, in the background (sub-project 3 spec 3c, 8): it lists the systems (the archived
/// ones too when asked), exports each with its components and knowledge entries but never attachments or sensitive
/// fields, as the person who started it, in the stored theme, into a <c>.zip</c> written beside its final name and
/// renamed once whole, and reports its progress system by system. A system that can't be exported stops the job: it
/// fails at that system, its partial file is deleted, and the reason is logged.
/// </summary>
public sealed class BulkExportWorker(BulkExports jobs, IServiceScopeFactory scopes, IExportRenderer renderer, ILogger<BulkExportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var id in jobs.Queue.ReadAllAsync(stoppingToken))
        {
            await RunAsync(id, stoppingToken);
        }
    }

    /// <summary>The free space a bulk export needs before it starts, beside the database's own folder by default.</summary>
    public const long MinFreeBytes = 256L * 1024 * 1024;

    /// <summary>
    /// Makes one job's file. Exceptions never leave: the job fails instead, with why (<see cref="BulkExportFailure"/>):
    /// a system's file that couldn't be made (and which), the .zip that couldn't be written, or the start.
    /// </summary>
    internal async Task RunAsync(Guid id, CancellationToken cancellationToken)
    {
        if (jobs.Get(id) is not { State: BulkExportState.Running } job)
        {
            return;
        }

        var path = jobs.PathOf(id);
        var part = path + ".part";
        var phase = BulkExportFailure.Start;
        using var acting = HttpCurrentUser.ActAs(job.StartedById, job.StartedBy);
        try
        {
            IReadOnlyList<(Guid Id, string Name)> systems;
            ExportTheme theme;
            using (var scope = scopes.CreateScope())
            {
                systems = await scope.ServiceProvider.GetRequiredService<ExportBuilder>().SystemsAsync(job.IncludeArchived, cancellationToken);
                theme = ExportThemeEndpoints.ForRendering(await scope.ServiceProvider.GetRequiredService<ExportThemeService>().LoadAsync(cancellationToken));
            }

            jobs.Update(id, j => j with { Total = systems.Count });
            phase = BulkExportFailure.Storage;
            Directory.CreateDirectory(jobs.Folder);
            if (new DriveInfo(Path.GetFullPath(jobs.Folder)).AvailableFreeSpace < MinFreeBytes)
            {
                throw new IOException($"Less than {MinFreeBytes / (1024 * 1024)} MB is free in {jobs.Folder}.");
            }

            var options = BulkExportZip.Options(job.Format);
            var exported = 0;
            await using (var stream = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
            await using (var scratch = new FileStream(jobs.ScratchPathOf(id), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 64 * 1024, FileOptions.DeleteOnClose))
            {
                using var zip = new BulkExportZip(stream, job.StartedAt, scratch);
                foreach (var (index, (systemId, name)) in systems.Index())
                {
                    jobs.Update(id, j => j with { Current = name, Done = index });
                    phase = BulkExportFailure.System;
                    using var scope = scopes.CreateScope();
                    var built = await scope.ServiceProvider.GetRequiredService<ExportBuilder>().BuildAsync(systemId, options, cancellationToken);
                    if (built.IsOk)
                    {
                        var file = renderer.Render(built.Value, theme);
                        phase = BulkExportFailure.Storage;
                        zip.Add(built.Value, file);
                        exported++;
                    }

                    // Not built: deleted since the list was made, so there is nothing to export. Either way the next
                    // system waits a moment, so exports people make meanwhile get their turn at the PDF layout.
                    await Task.Yield();
                }

                jobs.Update(id, j => j with { Current = null });
                zip.Finish(new BulkExportFacts(job.StartedAt, job.StartedBy, job.Format, job.IncludeArchived, exported, theme.OrganizationName));
                var files = zip.Files;
                await stream.FlushAsync(cancellationToken);
                jobs.Update(id, j => j with
                {
                    SystemFiles = exported,
                    JsonBytes = files.Single(f => f.Name == BulkExportZip.JsonEntry).Size,
                    ReadmeBytes = files.Single(f => f.Name == BulkExportZip.ReadmeEntry).Size,
                });
            }

            File.Move(part, path, overwrite: true);
            var finished = jobs.Now;
            jobs.Update(id, j => j with
            {
                State = BulkExportState.Ready,
                Done = j.Total,
                Current = null,
                FinishedAt = finished,
                ExpiresAt = finished + BulkExports.KeptFor,
                FileName = BulkExportZip.FileName(j.StartedAt),
                SizeBytes = new FileInfo(path).Length,
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // A file that couldn't be read or written is the storage's fault, whichever system was being exported.
            var failure = ex is IOException or UnauthorizedAccessException ? BulkExportFailure.Storage : phase;
            var failed = jobs.Update(id, j => j with
            {
                State = BulkExportState.Failed,
                FinishedAt = jobs.Now,
                Failure = failure,
                Current = failure == BulkExportFailure.System ? j.Current : null,
            });
            jobs.Delete(id);
            logger.LogError(ex, "The bulk export {JobId} stopped ({Failure}) at {System}.", id, failure, failed?.Current ?? "no system");
        }
    }
}
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
{
    builder.Services.AddHostedService<BulkExportSweeper>();
~~~~

with:

~~~~csharp
{
    builder.Services.AddHostedService<BulkExportWorker>();
    builder.Services.AddHostedService<BulkExportSweeper>();
~~~~

and replace:

~~~~csharp
api.MapExportThemeEndpoints();

~~~~

with:

~~~~csharp
api.MapExportThemeEndpoints();
api.MapBulkExportEndpoints();

~~~~

- [ ] **Step 4: Regenerate the client's types**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
(cd client && npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
src/app/api/schema.d.ts matches the API.
~~~~

- [ ] **Step 5: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   189, Skipped:     0, Total:   189
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   668, Skipped:     0, Total:   668
Passed!  - Failed:     0, Passed:   761, Skipped:     0, Total:   761
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Contracts/BulkExportContracts.cs src/Vitals.Api/Endpoints/BulkExportEndpoints.cs src/Vitals.Api/Exports/BulkExportWorker.cs src/Vitals.Api/Program.cs
git add tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs
git commit -q -F - <<'EOF'
feat(api): bulk export endpoints for Administrators; the worker exports every system into the .zip, as the person who started it

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 4: Bulk export on the Systems list

Decision 43. `BulkExports` (the client's) follows the newest job; `BulkExportDialog` is the sample's "Export all
systems" with its choose, running, ready, expired and failed states; the Systems list shows Administrators the button
and its chip. The job plate's styles come from the sample.

**Files:**
- Create: `client/src/app/systems/bulk-export-dialog.spec.ts`, `client/src/app/systems/bulk-export-dialog.ts`, `client/src/app/systems/bulk-export.service.spec.ts`, `client/src/app/systems/bulk-export.service.ts`, `client/src/app/systems/testing.ts`
- Modify: `client/src/app/systems/systems-list.html`, `client/src/app/systems/systems-list.spec.ts`, `client/src/app/systems/systems-list.ts`, `client/src/styles/exports.css`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/systems/bulk-export-dialog.spec.ts`:

~~~~typescript
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { MeResponse, SystemListItem } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Downloads, type ExportedFile } from '../records/export.service';
import { CLOCK, formatTime } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { BulkExportDialog } from './bulk-export-dialog';
import { BULK_POLL_MS, type BulkExport, BulkExports } from './bulk-export.service';
import { READY, bulkJob } from './testing';

const named = (name: string) => ({ id: `id-${name}`, name }) as SystemListItem;

describe('the bulk export dialog', () => {
  let http: HttpTestingController;
  const toasts: string[] = [];
  const saved: ExportedFile[] = [];

  beforeEach(() => {
    supportDialogs();
    toasts.length = 0;
    saved.length = 0;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CLOCK, useValue: () => new Date('2026-10-03T14:32:00Z') },
        // The tests answer each request themselves: a running job isn't asked after again during a test.
        { provide: BULK_POLL_MS, useValue: 60_000 },
        { provide: AuthService, useValue: { user: signal<MeResponse | null>({ id: 'u-1', userName: 'admin', displayName: 'Marcus Lee', roles: ['Administrator'] }) } },
        { provide: ToastService, useValue: { show: (text: string) => toasts.push(text) } },
        { provide: Downloads, useValue: { save: (file: ExportedFile) => saved.push(file) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** Opens the dialog on the newest job (or none), with 12 active systems and PeopleTrack archived. */
  async function open(job: BulkExport | null = null) {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.open();
    http.expectOne((r) => r.url === '/api/v1/systems' && !r.params.has('archived')).flush({ items: [named('311 Request Hub'), named('Building Permits')], total: 12, page: 1, pageSize: 2 });
    http.expectOne((r) => r.url === '/api/v1/systems' && r.params.get('archived') === 'true').flush({ items: [named('PeopleTrack')], total: 1, page: 1, pageSize: 3 });
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job });
    await opened;
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const lines = (page: HTMLElement) => [...page.querySelectorAll('.xline')].map((line) => words(line));
  const button = (page: HTMLElement, name: string) => [...page.querySelectorAll<HTMLButtonElement>('.modal__foot button')].find((b) => words(b) === name);

  it('opens on the choices, with what the .zip will hold', async () => {
    const { fixture, page } = await open();

    expect(page.querySelector('dialog')?.open).toBe(true);
    expect(words(page.querySelector('#bk-title'))).toBe('Export all systems');
    expect([...page.querySelectorAll('input[name="bfmt"]')].map((r) => (r as HTMLInputElement).value)).toEqual(['html', 'pdf', 'docx', 'md', 'json']);
    expect(document.activeElement).toBe(page.querySelector('input[name="bfmt"][value="html"]'));
    expect(words(page.querySelector('#bk-arch-d'))).toBe('1 archived: PeopleTrack');
    expect(words(page.querySelector('.incl.is-fixed'))).toBe('Attachments and sensitive fields Always left out of a bulk export. Export a system on its own to include them.');
    expect(words(page.querySelector('.xlabel__file'))).toBe('zip vitals-export-2026-10-03.zip Kept for a day, or until it’s downloaded');
    expect(lines(page)).toEqual([
      '12 system files 311-Request-Hub.html, Building-Permits.html and the rest, each with its components and knowledge entries',
      'vitals-export.json Every record in the vitals.export/v1 envelope, ready to import later',
      'README.txt What’s inside, when it was made and by whom',
      'Archived systems , left out Left out (1)',
      'Attachments, sensitive fields , left out Left out of bulk exports',
    ]);

    page.querySelector<HTMLInputElement>('input[name="bfmt"][value="pdf"]')!.click();
    page.querySelector<HTMLButtonElement>('#bk-arch-n')!.previousElementSibling!.dispatchEvent(new Event('click'));
    await fixture.whenStable();

    expect(page.querySelector('[role="switch"]')?.getAttribute('aria-checked')).toBe('true');
    expect(lines(page)[0]).toBe('13 system files 311-Request-Hub.pdf, Building-Permits.pdf and the rest, each with its components and knowledge entries');
    expect(lines(page)[3]).toBe('Archived systems PeopleTrack, marked “Archived” in its title block');
    expect(words(button(page, 'Start export'))).toBe('Start export');
  });

  it('starts it, then shows the job plate with a tick a system, and can be closed while it runs', async () => {
    const { fixture, page } = await open();
    page.querySelector<HTMLInputElement>('input[name="bfmt"][value="docx"]')!.click();

    button(page, 'Start export')!.click();
    const start = http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' });
    expect(start.request.body).toEqual({ format: 'docx', includeArchived: false });
    start.flush(bulkJob({ format: 'docx' }));
    await fixture.whenStable();

    expect(words(page.querySelector('.job__strip'))).toBe(`Bulk export · Word Started ${formatTime(new Date('2026-10-03T14:32:00Z'))} by Marcus Lee`);
    expect(words(page.querySelector('.job__count'))).toBe('7 of 12 Now: Keystone Access');
    const meter = page.querySelector('[role="progressbar"]')!;
    expect([meter.getAttribute('aria-valuenow'), meter.getAttribute('aria-valuemax'), meter.getAttribute('aria-valuetext')]).toEqual(['7', '12', '7 of 12 systems']);
    expect(meter.querySelectorAll('i')).toHaveLength(12);
    expect(meter.querySelectorAll('i.on')).toHaveLength(7);
    expect(meter.querySelectorAll('i.now')).toHaveLength(1);
    expect(words(page.querySelector('.job__note'))).toBe('You can close this window. The export keeps running, and Bulk export on the Systems list shows when it’s ready.');
    expect(page.querySelector('button[type="submit"]')).toBeNull();
    expect(document.activeElement).toBe(button(page, 'Close'));

    button(page, 'Close')!.click();
    expect(page.querySelector('dialog')?.open).toBe(false);
  });

  it('shares the ticks out over a long list of systems', async () => {
    const { page } = await open(bulkJob({ total: 300, done: 150 }));

    const meter = page.querySelector('[role="progressbar"]')!;
    expect(meter.querySelectorAll('i')).toHaveLength(48);
    expect(meter.querySelectorAll('i.on')).toHaveLength(24);
  });

  it('shows the finished file, and downloads it once', async () => {
    const { fixture, page } = await open(bulkJob(READY));

    expect(words(page.querySelector('.notice--go'))).toBe(
      `Ready vitals-export-2026-10-03.zip is ready · 18.4 MB Kept until it’s downloaded, or until Oct 4 at ${formatTime(new Date('2026-10-04T14:35:00Z'))}, whichever comes first.`,
    );
    expect(words(page.querySelector('.job__now'))).toBe(`Finished at ${formatTime(new Date('2026-10-03T14:35:00Z'))}, in 3 minutes`);
    expect(page.querySelector('.jobmeter')?.classList.contains('is-done')).toBe(true);
    expect([...page.querySelectorAll('.zip li')].map((li) => words(li))).toEqual(['html 12 system files HTML', 'json vitals-export.json 2.1 MB', 'txt README.txt 1 KB']);
    expect(document.activeElement).toBe(button(page, 'Download .zip'));

    button(page, 'Download .zip')!.click();
    http.expectOne('/api/v1/exports/bulk/job-1/file').flush(new Blob(['zip']), { headers: { 'Content-Disposition': "attachment; filename*=UTF-8''vitals-export-2026-10-03.zip" } });
    await vi.waitFor(() => http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...READY, state: 'removed', removedBecause: 'downloaded' }) }));
    await vi.waitFor(() => expect(page.querySelector('dialog')?.open).toBe(false));
    await fixture.whenStable();

    expect(saved.map((f) => f.fileName)).toEqual(['vitals-export-2026-10-03.zip']);
    expect(toasts).toEqual(['Downloaded vitals-export-2026-10-03.zip. The file is removed from the server.']);
    expect(page.querySelector('.notice')).toBeNull();
  });

  it.each([
    [{ failedBecause: 'system', current: 'Grants Tracker' }, 'The bulk export stopped at Grants Tracker.'],
    [{ failedBecause: 'storage', current: null }, 'The bulk export stopped: its .zip couldn’t be written.'],
    [{ failedBecause: 'start', current: null }, 'The bulk export stopped before its first system.'],
  ] as const)('says why it stopped (%j) and offers to start again', async (failure, title) => {
    const { page } = await open(bulkJob({ state: 'failed', ...failure }));

    expect(words(page.querySelector('.notice--err h3'))).toBe(title);
    expect(page.querySelector('input[name="bfmt"]')).not.toBeNull();
    expect(button(page, 'Start again')).toBeDefined();
  });

  it('says the last one was removed a day after it was made', async () => {
    const { page } = await open(bulkJob({ ...READY, state: 'removed', removedBecause: 'expired', startedBy: 'Ana Okafor' }));

    expect(words(page.querySelector('.notice--new'))).toBe(
      `Removed The last bulk export is no longer available. It was made on Oct 3 at ${formatTime(new Date('2026-10-03T14:35:00Z'))} by Ana Okafor and removed a day later, as every bulk export is. Start a new one; it takes a few minutes.`,
    );
    expect(button(page, 'Start a new export')).toBeDefined();
  });

  it('says so when someone else’s bulk export was already running, and follows theirs', async () => {
    const { fixture, page } = await open();

    button(page, 'Start export')!.click();
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush({ title: 'A bulk export is already running.' }, { status: 409, statusText: 'Conflict' });
    await vi.waitFor(() => http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ format: 'pdf', startedBy: 'Ana Okafor' }) }));
    await vi.waitFor(() => expect(page.querySelector('.notice--new')).not.toBeNull());
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--new'))).toBe(`Running A bulk export was already running. Ana Okafor started it at ${formatTime(new Date('2026-10-03T14:32:00Z'))}; this is it. Start yours once it finishes.`);
    expect(words(page.querySelector('.job__strip'))).toContain('Bulk export · PDF');
    expect(document.activeElement?.id).toBe('bk-n');
  });

  it('moves the focus to the notice when the job it shows finishes or stops', async () => {
    const { fixture, page } = await open(bulkJob());
    expect(document.activeElement).toBe(button(page, 'Close'));

    TestBed.inject(BulkExports)['adopt'](bulkJob({ state: 'failed', failedBecause: 'storage', current: null }));
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err h3'))).toBe('The bulk export stopped: its .zip couldn’t be written.');
    expect(document.activeElement?.id).toBe('bk-n');
  });

  it('leaves the focus where the person put it while the newest job is read', async () => {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.open();
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    page.querySelector<HTMLInputElement>('input[name="bfmt"][value="json"]')!.focus();

    http.expectOne((r) => r.url === '/api/v1/systems' && !r.params.has('archived')).flush({ items: [], total: 0, page: 1, pageSize: 2 });
    http.expectOne((r) => r.url === '/api/v1/systems' && r.params.get('archived') === 'true').flush({ items: [], total: 0, page: 1, pageSize: 3 });
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: null });
    await opened;
    await fixture.whenStable();

    expect(document.activeElement).toBe(page.querySelector('input[name="bfmt"][value="json"]'));
  });

  it('says when it didn’t start', async () => {
    const { fixture, page } = await open();

    button(page, 'Start export')!.click();
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush({ title: 'Server error' }, { status: 500, statusText: 'Server Error' });
    await vi.waitFor(() => expect(page.querySelector('.notice--err')).not.toBeNull());
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err h3'))).toBe('The bulk export didn’t start.');
    expect(document.activeElement?.id).toBe('bk-n');
  });
});
~~~~

Create `client/src/app/systems/bulk-export.service.spec.ts`:

~~~~typescript
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Downloads, type ExportedFile } from '../records/export.service';
import { ToastService } from '../shared/toast.service';
import { BULK_POLL_MS, BulkExports } from './bulk-export.service';
import { READY, bulkJob } from './testing';

describe('BulkExports', () => {
  let http: HttpTestingController;
  const toasts: string[] = [];
  const saved: ExportedFile[] = [];
  const admin: MeResponse = { id: 'u-1', userName: 'admin', displayName: 'Marcus Lee', roles: ['Reader', 'Editor', 'Administrator'] };
  const user = signal<MeResponse | null>(admin);

  beforeEach(() => {
    toasts.length = 0;
    saved.length = 0;
    user.set(admin);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: BULK_POLL_MS, useValue: 0 },
        { provide: AuthService, useValue: { user } },
        { provide: ToastService, useValue: { show: (text: string) => toasts.push(text) } },
        { provide: Downloads, useValue: { save: (file: ExportedFile) => saved.push(file) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** Lets answers settle and the poll's timer run. */
  const tick = (ms = 5) => new Promise((resolve) => setTimeout(resolve, ms));

  /** The service following a running job, read as the newest. */
  async function following() {
    const bulk = TestBed.inject(BulkExports);
    const read = bulk.refresh();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob() });
    await read;
    await tick();
    return bulk;
  }

  it('starts one with the format and the archived choice, and follows it until it is ready', async () => {
    const bulk = TestBed.inject(BulkExports);

    const started = bulk.start('pdf', true);
    const request = http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' });
    expect(request.request.body).toEqual({ format: 'pdf', includeArchived: true });
    request.flush(bulkJob({ format: 'pdf', includeArchived: true, done: 0, current: null }));
    expect(await started).toEqual({ job: expect.objectContaining({ id: 'job-1' }), theirs: false });

    await tick();
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ format: 'pdf', done: 5, current: 'Harbor HR' }));
    await tick();
    expect(bulk.job()?.done).toBe(5);
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ format: 'pdf', ...READY }));
    await tick();

    expect(bulk.job()?.state).toBe('ready');
    expect(toasts).toEqual(['The bulk export is ready: vitals-export-2026-10-03.zip. Download it from Bulk export on the Systems list.']);
    http.expectNone('/api/v1/exports/bulk/job-1');
  });

  it('says when it stopped, unless the dialog is open and says so itself', async () => {
    const bulk = await following();
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ state: 'failed', failedBecause: 'system', current: 'Grants Tracker' }));
    await tick();
    expect(toasts).toEqual(['The bulk export stopped at Grants Tracker. Start it again from Bulk export on the Systems list.']);

    const release = bulk.watch();
    const read = bulk.refresh();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ id: 'job-2' }) });
    await read;
    await tick();
    http.expectOne('/api/v1/exports/bulk/job-2').flush(bulkJob({ id: 'job-2', ...READY }));
    await tick();
    release();

    expect(toasts).toHaveLength(1);
  });

  it('follows the running one when someone else started first, and says it is theirs', async () => {
    const bulk = TestBed.inject(BulkExports);

    const started = bulk.start('html', false);
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush({ title: 'A bulk export is already running.' }, { status: 409, statusText: 'Conflict' });
    await tick();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ id: 'job-2', startedBy: 'Ana Okafor' }) });

    expect(await started).toEqual({ job: expect.objectContaining({ startedBy: 'Ana Okafor' }), theirs: true });
    expect(bulk.job()?.id).toBe('job-2');
    await tick();
    http.expectOne('/api/v1/exports/bulk/job-2').flush(bulkJob({ id: 'job-2', state: 'failed', failedBecause: 'system' }));
  });

  it('tries the start once more when the one that was running finished meanwhile', async () => {
    const bulk = TestBed.inject(BulkExports);

    const started = bulk.start('html', false);
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush({ title: 'A bulk export is already running.' }, { status: 409, statusText: 'Conflict' });
    await tick();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ id: 'job-2', ...READY, expiresAt: '2999-01-01T00:00:00Z' }) });
    await tick();
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush(bulkJob({ id: 'job-3', done: 0 }));

    expect(await started).toEqual({ job: expect.objectContaining({ id: 'job-3' }), theirs: false });
    expect(bulk.job()?.id).toBe('job-3');
    await tick();
    http.expectOne('/api/v1/exports/bulk/job-3').flush(bulkJob({ id: 'job-3', state: 'failed', failedBecause: 'start' }));
  });

  it('reads the newest job when the server no longer knows the one it follows', async () => {
    const bulk = await following();

    http.expectOne('/api/v1/exports/bulk/job-1').flush({ title: 'This bulk export doesn’t exist.' }, { status: 404, statusText: 'Not Found' });
    await tick();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: null });
    await tick();

    expect(bulk.job()).toBeNull();
    http.expectNone('/api/v1/exports/bulk/job-1');
  });

  it('reads a ready file again once its day is up', async () => {
    const bulk = TestBed.inject(BulkExports);
    const read = bulk.refresh();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...READY, expiresAt: new Date(Date.now() - 1000).toISOString() }) });
    await read;

    await tick(1100);
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...READY, state: 'removed', removedBecause: 'expired' }) });
    await tick();

    expect(bulk.job()?.removedBecause).toBe('expired');
  });

  it('asks again after failures, and stops when it may no longer ask', async () => {
    const bulk = await following();

    http.expectOne('/api/v1/exports/bulk/job-1').error(new ProgressEvent('error'));
    await tick();
    http.expectOne('/api/v1/exports/bulk/job-1').flush({ title: 'Oops' }, { status: 503, statusText: 'Unavailable' });
    await tick();
    http.expectOne('/api/v1/exports/bulk/job-1').flush({ title: 'Forbidden' }, { status: 403, statusText: 'Forbidden' });
    await tick();

    http.expectNone('/api/v1/exports/bulk/job-1');
    expect(bulk.job()?.state).toBe('running');
  });

  it('takes no answer older than one it has already taken', async () => {
    const bulk = await following();
    const poll = http.expectOne('/api/v1/exports/bulk/job-1');

    const read = bulk.refresh();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ done: 9 }) });
    await read;
    poll.flush(bulkJob({ done: 8 }));
    await tick();

    expect(bulk.job()?.done).toBe(9);
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ state: 'failed', failedBecause: 'storage', current: null }));
  });

  it('forgets the job when the person signs out', async () => {
    const bulk = await following();
    const poll = http.expectOne('/api/v1/exports/bulk/job-1');

    user.set(null);
    TestBed.tick();
    poll.flush(bulkJob({ done: 8 }));
    await tick();

    expect(bulk.job()).toBeNull();
    http.expectNone('/api/v1/exports/bulk/job-1');
  });

  it('downloads the .zip under the API’s name and reads the job again', async () => {
    const bulk = TestBed.inject(BulkExports);

    const downloaded = bulk.download(bulkJob(READY));
    const file = http.expectOne('/api/v1/exports/bulk/job-1/file');
    expect(file.request.responseType).toBe('blob');
    file.flush(new Blob(['zip']), { headers: { 'Content-Disposition': "attachment; filename*=UTF-8''vitals-export-2026-10-03.zip" } });
    await tick();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...READY, state: 'removed', removedBecause: 'downloaded' }) });

    expect(await downloaded).toBe('vitals-export-2026-10-03.zip');
    expect(saved.map((f) => [f.fileName, f.blob.size])).toEqual([['vitals-export-2026-10-03.zip', 3]]);
    expect(bulk.job()?.removedBecause).toBe('downloaded');
  });
});
~~~~

In `client/src/app/systems/systems-list.spec.ts`, replace:

~~~~typescript
import { FILTER_DELAY_MS } from '../shared/debounced';
import { SystemsList } from './systems-list';

~~~~

with:

~~~~typescript
import { FILTER_DELAY_MS } from '../shared/debounced';
import { BULK_POLL_MS, BulkExports } from './bulk-export.service';
import { SystemsList } from './systems-list';
import { READY, bulkJob } from './testing';

~~~~

and replace:

~~~~typescript
        { provide: AuthService, useValue: { user } },
      ],
~~~~

with:

~~~~typescript
        { provide: AuthService, useValue: { user } },
        { provide: BULK_POLL_MS, useValue: 60_000 },
      ],
~~~~

and replace:

~~~~typescript
    expect(button(page)).toBeUndefined();
    user.set(null);
~~~~

with:

~~~~typescript
    expect(button(page)).toBeUndefined();
    user.set(null);
  });

  it('offers “Bulk export” to Administrators, with how the newest one is going', async () => {
    const bulkButton = (page: HTMLElement) => [...page.querySelectorAll('.page-head button')].find((b) => words(b).startsWith('Bulk export'));
    user.set({ id: 'u-3', userName: 'admin', displayName: 'Marcus Lee', roles: ['Reader', 'Editor', 'Administrator'] });
    const fixture = render();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob() });
    const page = await answer(fixture, [harbor]);

    expect(words(bulkButton(page))).toBe('Bulk export 7/12 , running: 7 of 12 systems');
    expect(bulkButton(page)?.getAttribute('aria-haspopup')).toBe('dialog');
    expect(page.querySelector('app-bulk-export-dialog')).not.toBeNull();

    TestBed.inject(BulkExports)['latest'].set(bulkJob(READY));
    await fixture.whenStable();
    expect(words(bulkButton(page))).toBe('Bulk export , Ready');
    expect(page.querySelector('.jobchip')?.classList.contains('is-ready')).toBe(true);

    user.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
    await fixture.whenStable();
    expect(bulkButton(page)).toBeUndefined();
    expect(page.querySelector('app-bulk-export-dialog')).toBeNull();
    user.set(null);
~~~~

Create `client/src/app/systems/testing.ts`:

~~~~typescript
import type { BulkExport } from './bulk-export.service';

/** A bulk export as the API sends it, running unless the overrides say otherwise. */
export function bulkJob(overrides: Partial<BulkExport> = {}): BulkExport {
  return {
    id: 'job-1',
    state: 'running',
    format: 'html',
    includeArchived: false,
    startedAt: '2026-10-03T14:32:00Z',
    startedBy: 'Marcus Lee',
    total: 12,
    done: 7,
    current: 'Keystone Access',
    failedBecause: null,
    finishedAt: null,
    expiresAt: null,
    fileName: null,
    sizeBytes: null,
    systemFiles: 0,
    jsonBytes: 0,
    readmeBytes: 0,
    removedAt: null,
    removedBecause: null,
    ...overrides,
  };
}

export const READY: Partial<BulkExport> = {
  state: 'ready',
  done: 12,
  current: null,
  finishedAt: '2026-10-03T14:35:00Z',
  expiresAt: '2026-10-04T14:35:00Z',
  fileName: 'vitals-export-2026-10-03.zip',
  sizeBytes: 19_293_798,
  systemFiles: 12,
  jsonBytes: 2_202_009,
  readmeBytes: 1024,
};
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/systems/bulk-export-dialog.spec.ts --include src/app/systems/bulk-export.service.spec.ts --include src/app/systems/systems-list.spec.ts 2>&1 | grep -oE "TS[0-9]+: [^\[]+|Tests +[0-9]+ (failed|passed).*" | sort -u | head -4)
~~~~

Expected:

~~~~text
TS18046: 'bulk' is of type 'unknown'. 
TS18046: 'fixture.componentInstance' is of type 'unknown'. 
TS2307: Cannot find module './bulk-export-dialog' or its corresponding type declarations. 
TS2307: Cannot find module './bulk-export.service' or its corresponding type declarations. 
~~~~

- [ ] **Step 3: The service, the dialog, the button and the styles**

Create `client/src/app/systems/bulk-export-dialog.ts`:

~~~~typescript
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, signal, viewChild } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type SystemListPage } from '../api/types';
import { fileSize } from '../fields/types/attachment';
import { type ExportFormat, exportStem } from '../records/export.service';
import { CLOCK, formatMoment, formatTime, isoDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { BulkExports } from './bulk-export.service';

/** A format as the bulk dialog offers it (the sample's plates, with what each is good for in bulk). */
export const BULK_FORMATS: readonly { readonly value: ExportFormat; readonly label: string; readonly good: string }[] = [
  { value: 'html', label: 'HTML', good: 'Good for a read-only copy anyone can open.' },
  { value: 'pdf', label: 'PDF', good: 'Good for an audit or a printed binder.' },
  { value: 'docx', label: 'Word', good: 'Good for handing documentation to a vendor.' },
  { value: 'md', label: 'Markdown', good: 'Good for loading a wiki or a repository.' },
  { value: 'json', label: 'JSON', good: 'Good for a backup you can import later.' },
];

/** The most ticks the job plate draws; a longer list of systems shares them out. */
export const MAX_TICKS = 48;

/** What the systems register holds: how many active systems (and the first two names), and the archived ones. */
interface Register {
  readonly active: number;
  readonly first: readonly string[];
  readonly archived: number;
  readonly archivedNames: readonly string[];
}

interface LabelLine {
  readonly title: string;
  readonly detail: string;
  readonly on: boolean;
}

/** "in 3 minutes", "in 1 minute", "in less than a minute". */
function took(from: string, to: string): string {
  const minutes = Math.round((Date.parse(to) - Date.parse(from)) / 60_000);
  return minutes < 1 ? 'in less than a minute' : minutes === 1 ? 'in 1 minute' : `in ${minutes} minutes`;
}

/** "Oct 4 at 2:35 PM", in the reader's own time. */
function when(moment: string): string {
  return `${formatMoment(moment).replace(/, \d{4}$/, '')} at ${formatTime(new Date(moment))}`;
}

/**
 * "Export all systems" (sub-project 3 spec 3c; the approved sample export-dialog.html, "Bulk export"), for
 * Administrators, from the Systems list: the format of each system's file and whether archived systems go in, with the
 * label of what the .zip holds; then the job plate, a tick per system, while it runs in the background (the dialog can
 * be closed); then the finished file to download, once. A failed job says at which system it stopped, and a file
 * nobody downloaded within a day says it was removed; both offer to start again.
 */
@Component({
  selector: 'app-bulk-export-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let job = bulk.job();
    <dialog class="modal modal--lg xdlg" #dialog aria-labelledby="bk-title" (close)="closed()">
      <form novalidate (submit)="submit($event)">
        <div class="modal__head">
          <h2 id="bk-title">Export all systems</h2>
          <button class="btn btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <div class="notices">
            @if (view() === 'ready' && job) {
              <section class="notice notice--sm notice--go" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="check" /><span class="notice__small">Ready</span></div>
                <div class="notice__txt">
                  <h3 id="bk-n" tabindex="-1">{{ job.fileName }} is ready · {{ size(job.sizeBytes) }}</h3>
                  <p>Kept until it’s downloaded, or until {{ at(job.expiresAt) }}, whichever comes first.</p>
                </div>
              </section>
            } @else if (theirs(); as other) {
              <section class="notice notice--sm notice--new" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="info" /><span class="notice__small">Running</span></div>
                <div class="notice__txt">
                  <h3 id="bk-n" tabindex="-1">A bulk export was already running.</h3>
                  <p>{{ other.startedBy }} started it at {{ time(other.startedAt) }}; this is it. Start yours once it finishes.</p>
                </div>
              </section>
            } @else if (problem(); as text) {
              <section class="notice notice--sm notice--err" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Not done</span></div>
                <div class="notice__txt">
                  <h3 id="bk-n" tabindex="-1">{{ text.title }}</h3>
                  <p>{{ text.detail }}</p>
                </div>
              </section>
            } @else if (view() === 'choose' && job?.state === 'failed') {
              <section class="notice notice--sm notice--err" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Stopped</span></div>
                <div class="notice__txt">
                  @if (job!.failedBecause === 'system' && job!.current) {
                    <h3 id="bk-n" tabindex="-1">The bulk export stopped at {{ job!.current }}.</h3>
                    <p>VITALS couldn’t write that system’s file, so nothing was kept. The error is in the log for Administrators. Start again; if it stops at the same system, export that system on its own to see what’s wrong.</p>
                  } @else if (job!.failedBecause === 'storage') {
                    <h3 id="bk-n" tabindex="-1">The bulk export stopped: its .zip couldn’t be written.</h3>
                    <p>The server’s disk may be full, or VITALS can’t write its bulk exports folder, so nothing was kept. The error is in the log for Administrators. Start again once that is fixed.</p>
                  } @else {
                    <h3 id="bk-n" tabindex="-1">The bulk export stopped before its first system.</h3>
                    <p>VITALS couldn’t list the systems or read the export theme, so nothing was kept. The error is in the log for Administrators. Start again.</p>
                  }
                </div>
              </section>
            } @else if (view() === 'choose' && job?.state === 'removed' && job?.removedBecause === 'expired') {
              <section class="notice notice--sm notice--new" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="clock" /><span class="notice__small">Removed</span></div>
                <div class="notice__txt">
                  <h3 id="bk-n" tabindex="-1">The last bulk export is no longer available.</h3>
                  <p>It was made on {{ at(job!.finishedAt) }} by {{ job!.startedBy }} and removed a day later, as every bulk export is. Start a new one; it takes a few minutes.</p>
                </div>
              </section>
            }
          </div>

          @if (view() === 'choose') {
            <div class="xgrid">
              <div class="xopts">
                <p class="modal__lede">One <span class="mono">.zip</span> with a file for every system, each with its components and knowledge entries. It runs in the background and can take a few minutes.</p>
                <fieldset class="fmtpick" [disabled]="starting()">
                  <legend class="flabel">Format of each system’s file</legend>
                  @for (f of formats; track f.value) {
                    <label class="fcard">
                      <input type="radio" name="bfmt" [value]="f.value" [checked]="format() === f.value" (change)="format.set(f.value)" />
                      <span class="ftype" aria-hidden="true">{{ f.value }}</span>
                      <span class="fcard__name">{{ f.label }} <span class="fcard__ext">.{{ f.value }}</span></span>
                      <span class="fcard__good">{{ f.good }}</span>
                      <span class="fcard__lamp" aria-hidden="true"></span>
                    </label>
                  }
                </fieldset>
                <fieldset class="inclpick">
                  <legend class="flabel">Include</legend>
                  <div class="incl">
                    <button class="switch" type="button" role="switch" [attr.aria-checked]="archived()" aria-labelledby="bk-arch-n" aria-describedby="bk-arch-d" [disabled]="starting()" (click)="archived.set(!archived())"><span class="switch__track" aria-hidden="true"></span></button>
                    <span class="incl__name" id="bk-arch-n">Archived systems</span>
                    <span class="incl__sub" id="bk-arch-d">{{ archivedText() }}</span>
                  </div>
                  <div class="incl is-fixed">
                    <span class="incl__fixed" aria-hidden="true"><app-icon name="lock" size="xs" /></span>
                    <span class="incl__name">Attachments and sensitive fields</span>
                    <span class="incl__sub">Always left out of a bulk export. Export a system on its own to include them.</span>
                  </div>
                </fieldset>
              </div>
              <aside class="xlabel" aria-labelledby="bl-h">
                <div class="xlabel__strip"><h3 id="bl-h">In the .zip</h3><span>{{ chosen().label }}</span></div>
                <div class="xlabel__file">
                  <span class="ftype ftype--img" aria-hidden="true">zip</span>
                  <span class="xlabel__name">{{ zipName() }}</span>
                  <span class="xlabel__what">Kept for a day, or until it’s downloaded</span>
                </div>
                <ol class="xlines">
                  @for (line of lines(); track line.title) {
                    <li class="xline" [class.is-off]="!line.on">
                      <span class="xline__lamp" aria-hidden="true"></span>
                      <span class="xline__t">{{ line.title }}@if (!line.on) {<span class="sr-only">, left out</span>}</span>
                      <span class="xline__d">{{ line.detail }}</span>
                    </li>
                  }
                </ol>
                <p class="xlabel__foot"><app-icon name="info" size="xs" /><span>One bulk export runs at a time. You can close this window while it runs.</span></p>
              </aside>
            </div>
          } @else if (job) {
            <section class="job" aria-labelledby="job-h">
              <div class="job__strip"><h3 id="job-h">Bulk export · {{ label(job.format) }}</h3><span>Started {{ time(job.startedAt) }} by {{ job.startedBy }}</span></div>
              <div class="job__body">
                <div class="job__count">
                  <span class="job__n" aria-hidden="true">{{ job.done }}<small> of {{ job.total }}</small></span>
                  @if (view() === 'ready') {
                    <span class="job__now"><strong>Finished</strong> at {{ time(job.finishedAt) }}, {{ took(job.startedAt, job.finishedAt) }}</span>
                  } @else if (job.current) {
                    <span class="job__now">Now: <strong>{{ job.current }}</strong></span>
                  } @else {
                    <span class="job__now">Listing the systems…</span>
                  }
                </div>
                <div>
                  <div
                    class="jobmeter"
                    [class.is-done]="view() === 'ready'"
                    role="progressbar"
                    aria-labelledby="job-h"
                    aria-valuemin="0"
                    [attr.aria-valuemax]="job.total"
                    [attr.aria-valuenow]="job.done"
                    [attr.aria-valuetext]="job.done + ' of ' + job.total + ' systems'"
                    [style.--ticks]="ticks().length"
                  >
                    @for (tick of ticks(); track $index) {
                      <i [class.on]="tick === 'on'" [class.now]="tick === 'now'"></i>
                    }
                  </div>
                  <div class="jobmeter__k" aria-hidden="true"><span>{{ job.includeArchived ? 'Every system' : 'Active systems' }}</span><span>{{ job.total }} in all</span></div>
                </div>
                @if (view() === 'running') {
                  <p class="job__note"><app-icon name="info" size="xs" /><span>You can close this window. The export keeps running, and Bulk export on the Systems list shows when it’s ready.</span></p>
                } @else {
                  <ul class="zip" aria-label="In the .zip">
                    <li><span class="ftype ftype--sm" aria-hidden="true">{{ job.format }}</span><span class="mono">{{ job.systemFiles }} system {{ job.systemFiles === 1 ? 'file' : 'files' }}</span><small>{{ label(job.format) }}</small></li>
                    <li><span class="ftype ftype--sm" aria-hidden="true">json</span><span class="mono">vitals-export.json</span><small>{{ size(job.jsonBytes) }}</small></li>
                    <li><span class="ftype ftype--sm" aria-hidden="true">txt</span><span class="mono">README.txt</span><small>{{ size(job.readmeBytes) }}</small></li>
                  </ul>
                }
              </div>
            </section>
          }
        </div>
        <div class="modal__foot">
          <span class="xfoot__status" role="status">
            @if (downloading()) {
              Downloading <span class="mono">{{ job?.fileName }}</span>
            }
          </span>
          <button class="btn" type="button" #closeButton (click)="close()">{{ view() === 'choose' ? 'Cancel' : 'Close' }}</button>
          @if (view() !== 'running') {
            <button class="btn btn--primary" type="submit" #go [attr.aria-disabled]="starting() || downloading() ? 'true' : null">
              @if (starting() || downloading()) {
                <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>{{ starting() ? 'Starting…' : 'Downloading…' }}</span>
              } @else {
                <app-icon [name]="view() === 'ready' ? 'download' : 'zip'" /><span>{{ goText() }}</span>
              }
            </button>
          }
        </div>
      </form>
    </dialog>
  `,
})
export class BulkExportDialog {
  protected readonly bulk = inject(BulkExports);
  private readonly http = inject(HttpClient);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly closeButton = viewChild.required<ElementRef<HTMLButtonElement>>('closeButton');

  protected readonly formats = BULK_FORMATS;
  protected readonly format = signal<ExportFormat>('html');
  protected readonly archived = signal(false);
  protected readonly starting = signal(false);
  protected readonly downloading = signal(false);
  protected readonly problem = signal<{ title: string; detail: string } | null>(null);
  protected readonly register = signal<Register | null>(null);

  /** Someone else's bulk export, which was running when this person tried to start one. */
  protected readonly theirs = signal<{ startedBy: string; startedAt: string } | null>(null);

  private release: (() => void) | null = null;

  /** What the dialog shows: the choices, the running job, or the finished file. */
  protected readonly view = computed<'choose' | 'running' | 'ready'>(() => {
    const state = this.bulk.job()?.state;
    return state === 'running' ? 'running' : state === 'ready' ? 'ready' : 'choose';
  });

  protected readonly chosen = computed(() => BULK_FORMATS.find((f) => f.value === this.format())!);
  protected readonly zipName = computed(() => `vitals-export-${isoDay(this.now())}.zip`);

  protected readonly archivedText = computed(() => {
    const register = this.register();
    if (!register) {
      return 'Marked “Archived” in their title blocks';
    }

    return register.archived === 0 ? 'No archived systems' : `${register.archived} archived: ${this.names(register)}`;
  });

  protected readonly goText = computed(() => {
    const job = this.bulk.job();
    if (this.view() === 'ready') {
      return 'Download .zip';
    }

    return job?.state === 'failed' ? 'Start again' : job?.state === 'removed' && job.removedBecause === 'expired' ? 'Start a new export' : 'Start export';
  });

  /** The label's lines (the sample's renderBulkLabel). */
  protected readonly lines = computed<LabelLine[]>(() => {
    const register = this.register();
    const ext = this.format();
    const archived = this.archived();
    const files = register ? register.active + (archived ? register.archived : 0) : null;
    const examples = register?.first.map((name) => `${exportStem(name, '').slice(0, -1)}.${ext}`) ?? [];
    const lines: LabelLine[] = [
      {
        title: files === null ? 'A file for each system' : `${files} system ${files === 1 ? 'file' : 'files'}`,
        detail: `${examples.length > 0 ? `${examples.join(', ')}${files !== null && files > examples.length ? ' and the rest' : ''}, ` : ''}each with its components and knowledge entries`,
        on: true,
      },
      { title: 'vitals-export.json', detail: 'Every record in the vitals.export/v1 envelope, ready to import later', on: true },
      { title: 'README.txt', detail: 'What’s inside, when it was made and by whom', on: true },
    ];
    if (register && register.archived > 0) {
      lines.push(archived ? { title: 'Archived systems', detail: `${this.names(register)}, marked “Archived” in ${register.archived === 1 ? 'its title block' : 'their title blocks'}`, on: true } : { title: 'Archived systems', detail: `Left out (${register.archived})`, on: false });
    }

    lines.push({ title: 'Attachments, sensitive fields', detail: 'Left out of bulk exports', on: false });
    return lines;
  });

  /** The plate's ticks: one a system (shared out when there are more than MAX_TICKS), lit as they are done. */
  protected readonly ticks = computed<('on' | 'now' | 'off')[]>(() => {
    const job = this.bulk.job();
    if (!job) {
      return [];
    }

    const count = Math.max(1, Math.min(job.total, MAX_TICKS));
    const done = job.state === 'ready' ? count : job.total === 0 ? 0 : Math.floor((job.done * count) / job.total);
    return Array.from({ length: count }, (_, i) => (i < done ? 'on' : i === done && job.state === 'running' && job.total > 0 ? 'now' : 'off'));
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => this.release?.());

    // While the dialog is open, a job that finishes or stops says so where the focus is: on its notice.
    let before = this.bulk.job();
    effect(() => {
      const job = this.bulk.job();
      if (this.release && before?.state === 'running' && job?.id === before.id && (job.state === 'ready' || job.state === 'failed')) {
        this.theirs.set(null);
        this.focusNotice();
      }

      before = job;
    });
  }

  /** Opens on the newest bulk export: its choices, the running job, or its file. */
  async open(): Promise<void> {
    this.problem.set(null);
    this.theirs.set(null);
    this.format.set('html');
    this.archived.set(false);
    this.release?.();
    this.release = this.bulk.watch();
    this.dialog().nativeElement.showModal();
    let first: HTMLElement | null = null;
    afterNextRender(
      () => {
        first = this.defaultTarget;
        first?.focus();
      },
      { injector: this.injector },
    );
    void this.readRegister();
    try {
      await this.bulk.refresh();
    } catch (error) {
      this.problem.set({ title: 'The last bulk export couldn’t be read.', detail: actionFailure(error, 'read the bulk export') });
    }

    // The view may have changed with the newest job; the focus moves with it unless the person has moved it meanwhile.
    afterNextRender(
      () => {
        const active = document.activeElement;
        if (active === first || active === this.dialog().nativeElement || active === document.body) {
          this.defaultTarget?.focus();
        }
      },
      { injector: this.injector },
    );
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.problem.set(null);
    this.theirs.set(null);
    this.release?.();
    this.release = null;
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.starting() || this.downloading()) {
      return;
    }

    if (this.view() === 'ready') {
      await this.download();
    } else if (this.view() === 'choose') {
      await this.start();
    }
  }

  private async start(): Promise<void> {
    this.problem.set(null);
    this.starting.set(true);
    try {
      const { job, theirs } = await this.bulk.start(this.format(), this.archived());
      this.theirs.set(theirs ? { startedBy: job.startedBy, startedAt: job.startedAt } : null);
      if (theirs) {
        this.focusNotice();
      } else {
        afterNextRender(() => this.closeButton().nativeElement.focus(), { injector: this.injector });
      }
    } catch (error) {
      this.problem.set({ title: 'The bulk export didn’t start.', detail: actionFailure(error, 'start a bulk export') });
      this.focusNotice();
    } finally {
      this.starting.set(false);
    }
  }

  private async download(): Promise<void> {
    const job = this.bulk.job();
    if (!job) {
      return;
    }

    this.problem.set(null);
    this.downloading.set(true);
    try {
      const fileName = await this.bulk.download(job);
      this.toasts.show(`Downloaded ${fileName}. The file is removed from the server.`);
      this.close();
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        await this.bulk.refresh().catch(() => undefined);
      }

      this.problem.set({ title: 'The .zip wasn’t downloaded.', detail: actionFailure(error, 'download the bulk export') });
      this.focusNotice();
    } finally {
      this.downloading.set(false);
    }
  }

  protected label(format: string): string {
    return BULK_FORMATS.find((f) => f.value === format)?.label ?? format;
  }

  protected size(bytes: number | null | undefined): string {
    return fileSize(bytes ?? 0);
  }

  protected time(moment: string | null | undefined): string {
    return moment ? formatTime(new Date(moment)) : '';
  }

  protected at(moment: string | null | undefined): string {
    return moment ? when(moment) : '';
  }

  protected took(from: string, to: string | null | undefined): string {
    return to ? took(from, to) : '';
  }

  /** "PeopleTrack", "PeopleTrack and Grants Tracker", "A, B, C and 2 more". */
  private names(register: Register): string {
    const shown = register.archivedNames.slice(0, 3);
    const more = register.archived - shown.length;
    if (more > 0) {
      return `${shown.join(', ')} and ${more} more`;
    }

    return shown.length <= 1 ? (shown[0] ?? '') : `${shown.slice(0, -1).join(', ')} and ${shown.at(-1)}`;
  }

  /** How many systems there are, the first two names, and the archived ones, for the label. */
  private async readRegister(): Promise<void> {
    try {
      const [active, archived] = await Promise.all([
        firstValueFrom(this.http.get<SystemListPage>(`${apiBase}/systems`, { params: { pageSize: 2 } })),
        firstValueFrom(this.http.get<SystemListPage>(`${apiBase}/systems`, { params: { archived: true, pageSize: 3 } })),
      ]);
      this.register.set({ active: active.total, first: active.items.map((s) => s.name), archived: archived.total, archivedNames: archived.items.map((s) => s.name) });
    } catch {
      // The label says less without the counts; the export itself doesn't need them.
      this.register.set(null);
    }
  }

  /** The running job's Close, the finished file's Download, or the chosen format. */
  private get defaultTarget(): HTMLElement | null {
    const dialog = this.dialog().nativeElement;
    return this.view() === 'running' ? this.closeButton().nativeElement : this.view() === 'ready' ? dialog.querySelector<HTMLElement>('button[type="submit"]') : dialog.querySelector<HTMLElement>('input[name="bfmt"]:checked');
  }


  private focusNotice(): void {
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLElement>('#bk-n')?.focus(), { injector: this.injector });
  }
}
~~~~

Create `client/src/app/systems/bulk-export.service.ts`:

~~~~typescript
import { HttpClient, HttpErrorResponse, type HttpResponse } from '@angular/common/http';
import { DestroyRef, Injectable, InjectionToken, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type Schemas } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Downloads, type ExportFormat, fileNameOf } from '../records/export.service';
import { ToastService } from '../shared/toast.service';

export type BulkExport = Schemas['BulkExportResponse'];

/** How often a running bulk export is asked after, in milliseconds. */
export const BULK_POLL_MS = new InjectionToken<number>('BULK_POLL_MS', { factory: () => 1500 });

/** The longest wait between asks after failed ones (they back off, doubling, up to this). */
export const BULK_BACKOFF_MAX_MS = 30_000;

/** A start: the job that runs now, and whether it is someone else's (a bulk export was already running). */
export interface BulkStart {
  readonly job: BulkExport;
  readonly theirs: boolean;
}

/** What a stopped bulk export's toast says, by why it stopped. */
export function stoppedText(job: BulkExport): string {
  return job.failedBecause === 'system' && job.current
    ? `The bulk export stopped at ${job.current}. Start it again from Bulk export on the Systems list.`
    : job.failedBecause === 'storage'
      ? 'The bulk export stopped: its .zip couldn’t be written. The error is in the log for Administrators.'
      : 'The bulk export stopped before its first system. The error is in the log for Administrators.';
}

/**
 * Bulk export (sub-project 3 spec 3c), for Administrators: the newest job of the instance (`GET exports/bulk/latest`),
 * starting one (`POST exports/bulk`), and its .zip (`GET exports/bulk/{id}/file`, sent once). While a job runs it is
 * asked after every 1.5 seconds, whoever is looking, so the Systems list's button and the dialog follow it; failed asks
 * back off up to 30 seconds, a job the server no longer knows (it restarted) is read again as the newest, and an answer
 * older than the last one is ignored. A ready file is read again when its day is up. When a job finishes or stops a
 * toast says so, unless the dialog is open and says so itself (<see cref="watch"/>). Signing out forgets it all.
 */
@Injectable({ providedIn: 'root' })
export class BulkExports {
  private readonly http = inject(HttpClient);
  private readonly downloads = inject(Downloads);
  private readonly toasts = inject(ToastService);
  private readonly pollMs = inject(BULK_POLL_MS);
  private readonly latest = signal<BulkExport | null>(null);
  private timer: ReturnType<typeof setTimeout> | null = null;
  private delay = this.pollMs;
  private asked = 0;
  private answered = 0;
  private watchers = 0;

  /** The newest bulk export, or null when there has been none (or it hasn't been read yet). */
  readonly job = this.latest.asReadonly();

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stopTimer());
    const auth = inject(AuthService);
    effect(() => {
      if (!auth.user()) {
        untracked(() => this.forget());
      }
    });
  }

  /** Reads the newest bulk export, and follows it while it runs. */
  async refresh(): Promise<BulkExport | null> {
    const asked = ++this.asked;
    const { job } = await firstValueFrom(this.http.get<Schemas['LatestBulkExportResponse']>(`${apiBase}/exports/bulk/latest`));
    this.answer(asked, job ?? null);
    return job ?? null;
  }

  /**
   * Starts a bulk export. When one already runs (someone else's), that one is followed instead and comes back as
   * theirs; when it finished in between, the start is tried once more.
   */
  async start(format: ExportFormat, includeArchived: boolean): Promise<BulkStart> {
    for (let attempt = 0; ; attempt++) {
      const asked = ++this.asked;
      try {
        const job = await firstValueFrom(this.http.post<BulkExport>(`${apiBase}/exports/bulk`, { format, includeArchived }));
        this.answer(asked, job);
        return { job, theirs: false };
      } catch (error) {
        if (!(error instanceof HttpErrorResponse && error.status === 409)) {
          throw error;
        }

        const running = await this.refresh();
        if (running?.state === 'running') {
          return { job: running, theirs: true };
        }

        if (attempt > 0) {
          throw error;
        }
      }
    }
  }

  /** Downloads the finished .zip (the server then removes it) and reads the job again. */
  async download(job: BulkExport): Promise<string> {
    const response: HttpResponse<Blob> = await firstValueFrom(this.http.get(`${apiBase}/exports/bulk/${encodeURIComponent(job.id)}/file`, { observe: 'response', responseType: 'blob' }));
    const fileName = fileNameOf(response.headers.get('Content-Disposition')) ?? job.fileName ?? 'vitals-export.zip';
    this.downloads.save({ fileName, blob: response.body ?? new Blob() });
    await this.refresh().catch(() => undefined);
    return fileName;
  }

  /** The dialog is open and says itself when the job finishes or stops: no toast meanwhile. Returns the release. */
  watch(): () => void {
    this.watchers++;
    let released = false;
    return () => {
      if (!released) {
        released = true;
        this.watchers--;
      }
    };
  }

  /** An answer, unless a newer one has already been taken. */
  private answer(asked: number, job: BulkExport | null): void {
    if (asked < this.answered) {
      return;
    }

    this.answered = asked;
    this.delay = this.pollMs;
    this.adopt(job);
  }

  private adopt(job: BulkExport | null): void {
    const before = this.latest();
    this.latest.set(job);
    if (job && before?.id === job.id && before.state === 'running' && this.watchers === 0) {
      if (job.state === 'ready') {
        this.toasts.show(`The bulk export is ready: ${job.fileName}. Download it from Bulk export on the Systems list.`);
      } else if (job.state === 'failed') {
        this.toasts.show(stoppedText(job));
      }
    }

    this.stopTimer();
    if (job?.state === 'running') {
      this.later(() => this.poll(job.id), this.delay);
    } else if (job?.state === 'ready' && job.expiresAt) {
      // Read again when its day is up, so the button doesn't offer a file the server has removed.
      // (A timer can wait about 24 days at most; a file's day is far shorter.)
      this.later(() => void this.refresh().catch(() => undefined), Math.min(2_147_483_647, Math.max(0, Date.parse(job.expiresAt) - Date.now()) + 1000));
    }
  }

  private poll(id: string): void {
    const asked = ++this.asked;
    firstValueFrom(this.http.get<BulkExport>(`${apiBase}/exports/bulk/${encodeURIComponent(id)}`)).then(
      (job) => this.answer(asked, job),
      (error: unknown) => {
        if (!(error instanceof HttpErrorResponse)) {
          return;
        }

        if (error.status === 404) {
          // The server no longer knows it (it restarted, or it is long past): the newest job is the one to show.
          void this.refresh().catch(() => this.forget());
        } else if (error.status === 0 || error.status >= 500) {
          // A dropped request or a server error: asked again, a little later each time.
          this.delay = Math.min(BULK_BACKOFF_MAX_MS, this.delay * 2);
          this.later(() => this.poll(id), this.delay);
        }

        // Signed out, or no longer allowed: it stops.
      },
    );
  }

  private forget(): void {
    this.stopTimer();
    this.asked++;
    this.answered = this.asked;
    this.latest.set(null);
  }

  private later(work: () => void, ms: number): void {
    this.stopTimer();
    this.timer = setTimeout(() => {
      this.timer = null;
      work();
    }, ms);
  }

  private stopTimer(): void {
    if (this.timer !== null) {
      clearTimeout(this.timer);
      this.timer = null;
    }
  }
}
~~~~

In `client/src/app/systems/systems-list.html`, replace:

~~~~html
    </div>
    @if (canEdit()) {
      <div class="actions"><button class="btn btn--primary" type="button" (click)="create.open()"><app-icon name="plus" />New system</button></div>
    }
  </div>
  <app-create-dialog #create kind="system" />

~~~~

with:

~~~~html
    </div>
    @if (canEdit() || isAdmin()) {
      <div class="actions">
        @if (isAdmin()) {
          @let job = bulk.job();
          <button class="btn" type="button" aria-haspopup="dialog" (click)="openBulk()">
            <app-icon name="zip" />Bulk export
            @if (job?.state === 'running') {
              <span class="jobchip"><span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span aria-hidden="true">{{ job!.done }}/{{ job!.total }}</span><span class="sr-only">, running: {{ job!.done }} of {{ job!.total }} systems</span></span>
            } @else if (job?.state === 'ready') {
              <span class="jobchip is-ready"><span class="sr-only">, </span>Ready</span>
            }
          </button>
        }
        @if (canEdit()) {
          <button class="btn btn--primary" type="button" (click)="create.open()"><app-icon name="plus" />New system</button>
        }
      </div>
    }
  </div>
  <app-create-dialog #create kind="system" />
  @if (isAdmin()) {
    <app-bulk-export-dialog />
  }

~~~~

In `client/src/app/systems/systems-list.ts`, replace:

~~~~typescript
import { HttpClient, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
~~~~

with:

~~~~typescript
import { HttpClient, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, signal, untracked, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
~~~~

and replace:

~~~~typescript
import { ToastService } from '../shared/toast.service';

~~~~

with:

~~~~typescript
import { ToastService } from '../shared/toast.service';
import { BulkExportDialog } from './bulk-export-dialog';
import { BulkExports } from './bulk-export.service';

~~~~

and replace:

~~~~typescript
  selector: 'app-systems-list',
  imports: [CreateDialog, Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

with:

~~~~typescript
  selector: 'app-systems-list',
  imports: [BulkExportDialog, CreateDialog, Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

and replace:

~~~~typescript
  });
  protected readonly type = signal('');
~~~~

with:

~~~~typescript
  });

  /** Administrators export every system at once (Bulk export), and see how the newest bulk export is going. */
  protected readonly isAdmin = computed(() => (this.auth.user()?.roles ?? []).includes('Administrator'));
  protected readonly bulk = inject(BulkExports);
  private readonly bulkDialog = viewChild(BulkExportDialog);
  protected readonly type = signal('');
~~~~

and replace:

~~~~typescript
  constructor() {
    // The pager doesn't keep the page in range when the total shrinks (records archived or deleted meanwhile).
~~~~

with:

~~~~typescript
  constructor() {
    // An Administrator sees how the newest bulk export is going on the Bulk export button.
    if (this.isAdmin()) {
      this.bulk.refresh().catch(() => undefined);
    }

    // The pager doesn't keep the page in range when the total shrinks (records archived or deleted meanwhile).
~~~~

and replace:

~~~~typescript
  protected readonly failure = computed(() => (this.list.error() ? loadFailure(this.list.error()) : null));

~~~~

with:

~~~~typescript
  protected readonly failure = computed(() => (this.list.error() ? loadFailure(this.list.error()) : null));

  protected openBulk(): void {
    void this.bulkDialog()?.open();
  }

~~~~

In `client/src/styles/exports.css`, replace:

~~~~css
  .xmenu [role="menuitem"]:focus-visible { outline: var(--line-2) solid CanvasText; }
}
~~~~

with:

~~~~css
  .xmenu [role="menuitem"]:focus-visible { outline: var(--line-2) solid CanvasText; }
}

/* ---------------------------------------------------------------------
   BULK EXPORT (3c): the Systems list's job chip, the dialog's fixed row, and the job plate with one tick per system
   (the approved sample export-dialog.html, "Bulk export"). A long list of systems shares its ticks out, at most 48.
   --------------------------------------------------------------------- */
.incl.is-fixed .incl__name { color: var(--c-steel); }
.incl__fixed { display: grid; place-items: center; width: var(--switch-w); height: var(--switch-h); grid-row: 1 / span 2; color: var(--c-steel); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); }
.jobchip {
  display: inline-flex; align-items: center; gap: var(--s-1); margin-left: var(--s-1); padding: 0 var(--s-1);
  border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel);
  font: 500 var(--fs-mono-sm)/1.6 var(--f-mono); color: var(--c-ink);
}
.jobchip.is-ready { background: var(--c-amber); border-color: var(--c-amber-line); color: var(--c-on-amber); font: 700 var(--fs-3xs)/1.8 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
.job { border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); overflow: hidden; background: var(--c-raised); }
.job__strip { display: flex; justify-content: space-between; gap: var(--s-2) var(--s-4); flex-wrap: wrap; padding: var(--s-1) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); font: 600 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.job__strip h3 { font: inherit; }
.job__body { padding: var(--s-4); display: flex; flex-direction: column; gap: var(--s-3); }
.job__count { display: flex; align-items: baseline; gap: var(--s-2) var(--s-3); flex-wrap: wrap; }
.job__n { font: 700 var(--fs-3xl)/0.9 var(--f-label); font-variant-numeric: tabular-nums; }
.job__n small { font-size: var(--fs-xl); color: var(--c-steel); }
.job__now { font-size: var(--fs-md); }
.job__now strong { font-weight: 600; }
.jobmeter { display: grid; grid-template-columns: repeat(var(--ticks, 12), minmax(0, 1fr)); gap: var(--line-2); padding: var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); }
.jobmeter i { height: var(--job-tick-h); background: var(--c-hairline); border-radius: var(--line); }
.jobmeter i.on { background: var(--c-amber); }
.jobmeter i.now { background: var(--c-amber-soft); box-shadow: inset 0 0 0 var(--line) var(--c-amber-line); animation: lamp 1.2s var(--ease) infinite; }
.jobmeter.is-done i { background: var(--c-go); }
.jobmeter__k { display: flex; justify-content: space-between; gap: var(--s-2); font: 600 var(--fs-3xs)/1.4 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.job__note { display: flex; gap: var(--s-2); align-items: flex-start; font-size: var(--fs-sm); color: var(--c-steel); }
.job__note .ico { margin-top: var(--s-0); flex: none; }
.zip { border-top: var(--line) solid var(--c-hairline); }
.zip li { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-2) var(--s-3); align-items: center; padding: var(--s-1) 0; border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
.zip .mono { overflow-wrap: anywhere; }
.zip small { color: var(--c-steel); font-size: var(--fs-xs); }
@media (forced-colors: active) {
  .jobchip.is-ready { border-bottom: var(--line) solid; }
  .jobmeter i { forced-color-adjust: none; background: Canvas; outline: var(--line) solid GrayText; }
  .jobmeter i.on, .jobmeter.is-done i { background: CanvasText; outline: 0; }
  .jobmeter i.now { background: Highlight; }
}
@media (prefers-reduced-motion: reduce) {
  .jobmeter i.now { animation: none; }
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
~~~~

Expected:

~~~~text
      Tests  648 passed (648)
All files pass linting.
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add client/src/app/systems/bulk-export-dialog.ts client/src/app/systems/bulk-export.service.ts client/src/app/systems/systems-list.html client/src/app/systems/systems-list.ts client/src/styles/exports.css
git add client/src/app/systems/bulk-export-dialog.spec.ts client/src/app/systems/bulk-export.service.spec.ts client/src/app/systems/systems-list.spec.ts client/src/app/systems/testing.ts
git commit -q -F - <<'EOF'
feat(client): Bulk export on the Systems list for Administrators, with the job plate and the finished .zip

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 5: Playwright exports every system as an Administrator

Spec 3 §6: bulk export end to end, as an Administrator, with axe on the dialog in light and dark. The test chooses
Markdown and archived systems, starts the job, waits for the file, downloads it, and reads the .zip (with a small
reader of its own, from the central directory): a file a system, PeopleTrack marked archived, the envelopes and the
README, no folders, and no secret value anywhere. The axe tests check the dialog as it opens and once a JSON export has
finished, then download it, so the specs that follow find no file waiting.

**Files:**
- Create: `client/e2e/bulk.spec.ts`

- [ ] **Step 1: The test**

Create `client/e2e/bulk.spec.ts`:

~~~~typescript
import { readFileSync } from 'node:fs';
import { inflateRawSync } from 'node:zlib';
import { type Page, expect, test } from '@playwright/test';
import { SAMPLE_SECRET, chooseTheme, expectAccessible, signIn } from './support';

/** A .zip's entries by name, read from its central directory (stored or deflated, as .NET writes them). */
function unzip(zip: Buffer): Map<string, Buffer> {
  const end = zip.lastIndexOf(Buffer.from([0x50, 0x4b, 0x05, 0x06]));
  const count = zip.readUInt16LE(end + 10);
  let at = zip.readUInt32LE(end + 16);
  const entries = new Map<string, Buffer>();
  for (let i = 0; i < count; i++) {
    const method = zip.readUInt16LE(at + 10);
    const size = zip.readUInt32LE(at + 20);
    const nameLength = zip.readUInt16LE(at + 28);
    const skip = nameLength + zip.readUInt16LE(at + 30) + zip.readUInt16LE(at + 32);
    const name = zip.toString('utf8', at + 46, at + 46 + nameLength);
    const local = zip.readUInt32LE(at + 42);
    const start = local + 30 + zip.readUInt16LE(local + 26) + zip.readUInt16LE(local + 28);
    const data = zip.subarray(start, start + size);
    entries.set(name, method === 8 ? inflateRawSync(data) : data);
    at += 46 + skip;
  }

  return entries;
}

/** Opens "Export all systems" from the Systems list's Bulk export button. */
async function openBulkExport(page: Page) {
  await page.goto('/systems');
  await page.getByRole('button', { name: /^Bulk export/ }).click();
  const dialog = page.getByRole('dialog', { name: 'Export all systems' });
  await expect(dialog).toBeVisible();
  return dialog;
}

/** Starts a bulk export in the open dialog and waits until its file is ready. */
async function startAndWait(dialog: ReturnType<Page['getByRole']>) {
  await dialog.getByRole('button', { name: /^Start/ }).click();
  await expect(dialog.getByRole('heading', { name: /^vitals-export-\d{4}-\d{2}-\d{2}\.zip is ready/ })).toBeVisible({ timeout: 60_000 });
}

test('bulk export: an Administrator exports every system, the archived ones too, as one .zip, downloaded once', async ({ page }) => {
  await signIn(page);
  const dialog = await openBulkExport(page);
  await expect(dialog.getByRole('radio', { name: /HTML/ })).toBeFocused();
  await expect(dialog.locator('#bk-arch-d')).toContainText('PeopleTrack');
  await dialog.getByRole('radio', { name: /Markdown/ }).check();
  await dialog.getByRole('switch', { name: 'Archived systems' }).click();
  await expect(dialog.locator('.xline').first()).toContainText('Harbor-HR.md');

  await startAndWait(dialog);
  await expect(page.getByRole('button', { name: /^Bulk export/ })).toContainText('Ready');
  await expect(dialog.locator('.zip li')).toHaveText([/md\s*\d+ system files\s*Markdown/, /json\s*vitals-export\.json/, /txt\s*README\.txt/]);
  await expect(dialog.getByRole('heading', { name: /is ready/ })).toBeFocused();

  const [download] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download .zip' }).click()]);
  expect(download.suggestedFilename()).toMatch(/^vitals-export-\d{4}-\d{2}-\d{2}\.zip$/);
  const entries = unzip(readFileSync((await download.path())!));
  expect([...entries.keys()]).toEqual(expect.arrayContaining(['Harbor-HR.md', 'SQLCLUS01.md', 'PeopleTrack.md', 'vitals-export.json', 'README.txt']));
  expect([...entries.keys()].every((name) => !name.includes('/'))).toBe(true);
  expect(entries.get('PeopleTrack.md')!.toString('utf8')).toContain('Archived');
  expect(entries.get('README.txt')!.toString('utf8')).toContain('Attachments and sensitive fields (secrets and certificates) are always left out of a bulk export');
  const envelopes = JSON.parse(entries.get('vitals-export.json')!.toString('utf8')) as { record: { name: string }; options: { includeSensitive: boolean } }[];
  expect(envelopes.map((e) => e.record.name)).toEqual(expect.arrayContaining(['Harbor HR', 'PeopleTrack']));
  expect(envelopes.every((e) => !e.options.includeSensitive)).toBe(true);
  for (const [name, content] of entries) {
    expect(content.toString('utf8'), name).not.toContain(SAMPLE_SECRET);
  }

  await expect(dialog).toBeHidden();
  await expect(page.locator('.toast').filter({ hasText: `Downloaded ${download.suggestedFilename()}. The file is removed from the server.` })).toBeVisible();
  await expect(page.getByRole('button', { name: /^Bulk export/ })).toHaveText('Bulk export');
});

for (const theme of ['Light', 'Dark'] as const) {
  test(`the bulk export dialog meets WCAG 2.2 A and AA in ${theme}, choosing and finished`, async ({ page }) => {
    await signIn(page);
    await chooseTheme(page, theme);
    const dialog = await openBulkExport(page);
    await expectAccessible(page);

    await dialog.getByRole('radio', { name: /JSON/ }).check();
    await startAndWait(dialog);
    await expectAccessible(page);

    // Downloaded, so the next tests' Systems list has no finished file waiting.
    const [download] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download .zip' }).click()]);
    expect(download.suggestedFilename()).toMatch(/\.zip$/);
    await expect(dialog).toBeHidden();
  });
}
~~~~

- [ ] **Step 2: Run it**

Run:

~~~~bash
(cd client && npx eslint e2e && npm run e2e -- e2e/bulk.spec.ts 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
  3 passed
~~~~

- [ ] **Step 3: Commit**

Commit:

~~~~bash
git add client/e2e/bulk.spec.ts
git commit -q -F - <<'EOF'
test(e2e): a bulk export of every system downloaded and read; axe on the dialog, choosing and finished

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---

### Task 6: The README and the design log

Records Decisions 39 to 44, the folder setting and the single-instance limits.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: The README**

In `README.md`, replace:

~~~~markdown
Administrators set the export theme on the Export theme page (`/settings/export-theme`, from the account menu on their name): the organization name and a logo (PNG or JPEG, up to 1 MB) in every page's header, the accent behind white text (it needs 4.5:1 contrast), the heading and body fonts from the ones VITALS ships, a footer line, and Letter or A4 paper, with a live preview. HTML, PDF and Word exports and on-call summaries are made in it; Markdown and JSON don't change. The theme is stored in the database's settings, and the logo with the attachments.

```bash
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"json","includeSensitive":false}' -o harbor.json $B/records/$ID/export
~~~~

with:

~~~~markdown
Administrators set the export theme on the Export theme page (`/settings/export-theme`, from the account menu on their name): the organization name and a logo (PNG or JPEG, up to 1 MB) in every page's header, the accent behind white text (it needs 4.5:1 contrast), the heading and body fonts from the ones VITALS ships, a footer line, and Letter or A4 paper, with a live preview. HTML, PDF and Word exports and on-call summaries are made in it; Markdown and JSON don't change. The theme is stored in the database's settings, and the logo with the attachments.

Administrators export every system at once with Bulk export on the Systems list: one `.zip` with a file for each system in the chosen format (with its components and knowledge entries; archived systems only when asked for), `vitals-export.json` (every system's `vitals.export/v1` envelope, in a list) and `README.txt`. Attachments and sensitive fields are always left out. It runs in the background, one at a time, and the button shows how far it has got; the finished file waits in `Storage:BulkExportsPath` until it is downloaded once or a day has passed. Starting it and downloading it are in the audit log (`BulkExport`).

```bash
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"json","includeSensitive":false}' -o harbor.json $B/records/$ID/export
~~~~

and replace:

~~~~markdown
curl -s -b jar $B/settings/export-theme
```
~~~~

with:

~~~~markdown
curl -s -b jar $B/settings/export-theme
JOB=$(curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"pdf","includeArchived":false}' $B/exports/bulk | jq -r .id)
until [ "$(curl -s -b jar $B/exports/bulk/$JOB | jq -r .state)" != running ]; do sleep 2; done
curl -s -b jar -OJ $B/exports/bulk/$JOB/file
```
~~~~

and replace:

~~~~markdown

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme page) and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel. On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

~~~~

with:

~~~~markdown

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme page) and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel; Administrators export every system at once from the Systems list (Bulk export). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

~~~~

and replace:

~~~~markdown
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests need ports 5180 and 4200 free (stop your own `dotnet run` first). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).

~~~~

with:

~~~~markdown
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used; a bulk export of every system), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests need ports 5180 and 4200 free (stop your own `dotnet run` first). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments and bulk exports folders, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).

~~~~

and replace:

~~~~markdown
| `Storage:AttachmentsPath` | `App_Data/attachments` | The folder attachments are stored in, under generated names. A relative path is relative to the API project folder. |
| `Storage:MaxAttachmentBytes` | `26214400` (25 MB) | The largest file. An upload has this limit (plus 64 KB for the form) instead of `Api:Limits:MaxRequestBodyBytes`. At most 1 GB. |
~~~~

with:

~~~~markdown
| `Storage:AttachmentsPath` | `App_Data/attachments` | The folder attachments are stored in, under generated names. A relative path is relative to the API project folder. |
| `Storage:BulkExportsPath` | `App_Data/bulk-exports` | The folder a bulk export's `.zip` waits in until it is downloaded or a day has passed. It must be a folder of its own: startup stops when it is, holds or is held by the attachments folder, when it holds VITALS itself, or when it holds a file that isn't a bulk export's (hidden and system files such as `.DS_Store` and `Thumbs.db`, and subfolders, don't count). A relative path is relative to the API project folder. |
| `Storage:MaxAttachmentBytes` | `26214400` (25 MB) | The largest file. An upload has this limit (plus 64 KB for the form) instead of `Api:Limits:MaxRequestBodyBytes`. At most 1 GB. |
~~~~

and replace:

~~~~markdown
- Set `Storage:AttachmentsPath` to an absolute folder outside the application folder, so a redeployment that replaces the application folder cannot delete the attachments, and outside any folder a web server publishes. The API creates the folder if needed and does not start when it cannot write there. Back it up with the database: the database holds each file's name and hash, the folder holds its content. Watch its free space: nothing limits how much the editors upload in total.
- Behind IIS, raise the request filtering limit (`maxAllowedContentLength` in `web.config`, 30 MB by default) to at least `Storage:MaxAttachmentBytes` plus 64 KB, or larger uploads are refused before they reach VITALS.
~~~~

with:

~~~~markdown
- Set `Storage:AttachmentsPath` to an absolute folder outside the application folder, so a redeployment that replaces the application folder cannot delete the attachments, and outside any folder a web server publishes. The API creates the folder if needed and does not start when it cannot write there. Back it up with the database: the database holds each file's name and hash, the folder holds its content. Watch its free space: nothing limits how much the editors upload in total.
- Set `Storage:BulkExportsPath` to an absolute folder of its own outside the application folder, with room for a bulk export of every system (one with less than 256 MB free fails at once). Bulk exports are kept in memory by the one instance VITALS runs as: a restart forgets them (a finished file is then swept a day later), and a second instance would not see the first one's. A bulk export's file is removed once a download of it has been sent in full; a proxy that buffers responses can make a failed download look sent, so start another if that happens.
- Behind IIS, raise the request filtering limit (`maxAllowedContentLength` in `web.config`, 30 MB by default) to at least `Storage:MaxAttachmentBytes` plus 64 KB, or larger uploads are refused before they reach VITALS.
~~~~

- [ ] **Step 2: The design log**

In `docs/design-log.md`, replace:

~~~~markdown
- The account menu shows only to Administrators until the admin area exists.
~~~~

with:

~~~~markdown
- The account menu shows only to Administrators until the admin area exists.

## 2026-10-07: Sub-project 3c-2 (exports: bulk export)

**A bulk export is every system in one format, as one .zip.** A file for each system, named after it (`Harbor-HR.pdf`, "-2" after a name already taken), each with its components and knowledge entries; `vitals-export.json`, a list of every system's `vitals.export/v1` envelope (as a JSON export makes it, with the format `json`); and `README.txt`, saying what is inside, when it was made, by whom and what is left out. Attachments and sensitive fields are always left out (spec 3 section 7a); archived systems only when asked for, marked "Archived" as a single export marks them. A system deleted while the job runs is skipped. The envelopes are written to a scratch file as each system is exported, so memory doesn't grow with the estate. *Why:* spec 3 section 3c; the review found that holding every envelope in memory grows with the number of systems.

**A background job, one at a time, kept in memory.** `POST exports/bulk` makes the job, records it in the audit log (`BulkExport`, Create, with the format and the archived choice), then hands it to a hosted worker (a channel read by a `BackgroundService`); a second start while one runs is a 409 naming the running job (`runningJobId`). The worker exports the systems as the person who started it (the current user, for the files' "Exported by", is theirs for that flow of work only), in the stored theme, into `{id}.zip.part`, renamed once whole. `GET exports/bulk/{id}` and `GET exports/bulk/latest` (an addition: the Systems list and the dialog read the newest job without knowing its id) report the state: running (done of total, and the system now), ready (the file, its size, what is in it, when it is removed), failed (why: `system`, at which system; `storage`, the .zip couldn't be written, the disk full or the folder not writable; `start`, the systems or the theme couldn't be read; the error itself is logged) or removed (`downloaded`, `expired` or `replaced`). The jobs live in memory, which fits the one instance VITALS runs as (spec 1 section 9): a restart forgets them, and a second instance wouldn't see the first one's. The last 20 are remembered. *Why:* spec 3 sections 3c, 5 and 8.

**The file waits a day, in a folder of its own, and is sent once.** `Storage:BulkExportsPath` (default `App_Data/bulk-exports`) holds the files, under names the job store gives (`{id}.zip`, `{id}.zip.part`, `{id}.envelopes.part`); only files with those names are ever deleted. The storage options refuse a folder that overlaps the attachments folder (it is, holds or is held by it); startup refuses one that holds VITALS itself or any file that isn't a bulk export's (so a setting that names `App_Data`, beside the database, stops startup instead of exposing the database to the sweep), not counting hidden and system files such as `.DS_Store` or `Thumbs.db`, or subfolders; and it checks it can write there. `GET exports/bulk/{id}/file` opens the file (shared for deleting), records an Export audit event (format, archived choice, how many systems, the file's name) and sends it never cached; once the response has been sent in full the file is removed, so it is downloaded once; an interrupted download leaves it. A file nobody downloads is removed a day after it was finished, exactly when anyone next asks after it, and otherwise by the sweep every ten minutes, which also removes bulk export files nobody knows that are a day old. Starting a new bulk export removes a finished file still waiting. A bulk export with less than 256 MB free in its folder fails at once (`storage`). *Why:* spec 3 section 3c; the review found that a mistaken folder could have let the sweep delete attachments or the database.

**The Systems list's Bulk export, for Administrators.** A button with the job's chip (a spinner and "7/12" while it runs, "Ready" when the file waits) opens "Export all systems", as the approved sample: the format of each system's file, archived systems on or off, the fixed "Attachments and sensitive fields" row, and the label of what the .zip holds; then the job plate, a tick for each system (shared out over at most 48), which can be closed while it runs; then the finished file, its contents, and "Download .zip", after which a toast says the file is removed from the server. A job that stopped says why and offers "Start again"; a file removed after a day says so and offers "Start a new export". A start refused because someone else's runs follows theirs and says so. The client asks after a running job every 1.5 seconds (backing off to 30 seconds after failed asks), reads the newest job again when the server no longer knows the one it follows, ignores answers older than one it has, reads a waiting file again when its day is up, toasts when a job finishes or stops unless the dialog is open (which moves the focus to its notice instead), and forgets it all when the person signs out. The plate's labels say "Active systems" or "Every system" and how many, not the first and last system's names. *Why:* the approved sample `export-dialog.html` ("Bulk export"); the client review.

**PDF layout is shared, one at a time.** A bulk export of PDFs or Word files holds the PDF layout lock (3c-1) for each system in turn and yields between systems, so an export someone makes meanwhile waits at most one system's layout. *Why:* the review's note on the lock.

**Accepted for now (3c-2):**
- One instance only: jobs are in memory and files in a local folder. A restart forgets a finished file (its download is a 404; the sweep removes it a day later).
- A file is removed once its response has been sent in full. A proxy that buffers whole responses can make a download that then fails look sent; the Administrator starts another.
- The .zip is downloaded through the app as one blob, so a very large estate's .zip is held in the browser's memory before it is saved.
- There is no cap on a bulk export's total size (spec 3 section 8 asks for one on large exports) beyond the free-space check.
~~~~

- [ ] **Step 3: Commit**

Commit:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: README covers bulk export; 3c-2 decisions in the design log

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---

## Sub-project 3c-2 exit criteria

Run, with ports 5180 and 4200 free:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   189, Skipped:     0, Total:   189
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   668, Skipped:     0, Total:   668
Passed!  - Failed:     0, Passed:   761, Skipped:     0, Total:   761
      Tests  648 passed (648)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  78 passed
~~~~

- `dotnet build` reports 0 warnings; the four .NET test projects and the client's unit tests pass with the counts above; lint is clean, the types match the API (`check:api`), `index.html` has no inline script and no script uses `eval` or `new Function`; Playwright passes every test.
- An Administrator exports every system as one .zip in Playwright and the download is read; the bulk export dialog meets WCAG 2.2 A and AA in light and dark, choosing and finished.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plan's code was reviewed while it was written (Decision 44), and the dialog's states and the Systems list's button were compared with the approved sample.
- [ ] `docs/design-log.md` has the 3c-2 section (Task 6) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** _to be filled in: the branch, the base it started from, and the pull request._
- **Final counts:** _to be filled in._
- **Divergences:** _to be filled in._
- **Reviews:** none beyond the review while the plan was written, as Michael chose on 2026-10-05.

## Next: sub-project 4 (search)

Sub-project 3 is complete with this plan: exports in five formats, the on-call summary, the export theme and bulk export. Sub-project 4 is search (the rail's Search is still a placeholder).

- **For sub-project 4:**
  - Spec 3 §7 leaves exports of search results to sub-project 4: `ExportBuilder` builds one record's export, `BulkExportZip` takes any list of systems' bundles, and `BulkExports` runs one job at a time, so an export of a result list could reuse the job with a list of ids in place of `SystemsAsync`.
  - The records' lookup (`GET records/lookup`, the record picker) already finds systems, components and databases by name and records by host name; search will want the same matching, across more fields.
- **For Michael:**
  - `GET exports/bulk/latest` is an endpoint beyond spec 3's table, so the Systems list and the dialog find the newest job without its id.
  - A bulk export's file is removed once its download has been sent in full (spec: "until it has been downloaded"); behind a proxy that buffers whole responses a failed download can look sent, and the Administrator starts another.
  - Bulk exports run on one instance only (spec 3 §8): a second instance would not see the first one's jobs, and a restart forgets them.
  - A bulk export needs 256 MB free in `Storage:BulkExportsPath`, and there is no cap on its total size (spec 3 §8 asks for one); with less free it fails at once.
  - `Storage:BulkExportsPath` must be a folder of its own: VITALS doesn't start when it holds a file that isn't a bulk export's (hidden and system files and subfolders aside), so nothing else there can ever be swept.
- **Accepted in 3c-2** (in the design log): see its "Accepted for now (3c-2)" list.
