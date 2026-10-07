# VITALS sub-project 3c-2: bulk export of chosen systems. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The second half of sub-project 3c (spec 3 section 3 "3c", sections 4 to 8, as section 9 changes them): **bulk export**. On the Systems list anyone who can read it ticks systems (one by one, a page at a time, or every system that matches the filters, up to 1,000) and exports them together; Administrators can also export every system. Either way it is one `.zip` in one chosen format: a file for each system (with its components and knowledge entries), `vitals-export.json` (each system's JSON envelope) and `README.txt` (what is inside and which systems, and any chosen system deleted meanwhile); never attachments or sensitive fields. Each person has one bulk export waiting or running at a time; the server runs them one at a time, in turn, and a waiting one shows its place in line. A person sees and downloads only their own. A finished file is kept until it is downloaded or a day has passed; a clean-up job removes what is left. Asking, downloading and each system exported are in the audit log.

**Architecture:**
- **Data:** `ExportBuilder.SystemsAsync` (every system, or the chosen ones that are systems), `AuditBulkAsync` and `AuditInBulkAsync`; the audit entity type `BulkExport`; `StorageOptions.BulkExportsPath` and `MaxBulkExportBytes`.
- **Export:** `Bulk/BulkExportZip` (the .zip, written as the systems are exported, its envelopes through a scratch stream; the README listing the systems).
- **API:** `Exports/BulkExports` (the jobs, in memory: one waiting or running a person, at most 20 waiting, handed to the worker in turn with a place in line, each person's own; a day's keep, removal after download, the sweep that deletes only its own files), `BulkExportWorker` (a `BackgroundService` reading a channel, one job at a time; exports the systems as the person who asked, `HttpCurrentUser.ActAs`), `BulkExportSweeper` (every ten minutes); `BulkExportEndpoints` (`POST exports/bulk`, `GET exports/bulk/latest`, `GET exports/bulk/{id}`, `GET exports/bulk/{id}/file`); startup checks the folder is one of its own.
- **Client:** `systems/BulkExports` (the person's newest job, polled while it waits or runs) and `BulkExportDialog`; the Systems list's ticks, tally bar and buttons with the job's chip.
- **No migration.**

**Tech Stack:** .NET 10, xUnit, Angular 22, Playwright, as in 3c-1. No new packages.

**Spec:** spec 3 (`docs/superpowers/specs/2026-10-06-vitals-exports-design.md`) §9 first (decided with Michael on 2026-10-07), then §3 "3c", §4, §5, §6, §7a ("Bulk export always leaves out attachments and sensitive fields"), §8 ("Bulk job hosting"). **Samples (updated for §9):** `docs/design-samples/sub-project-2a/systems-list.html` (the ticks, "3 ticked" and "All class A", Reader, Editor and Administrator) and `docs/design-samples/sub-project-3/export-dialog.html`, "Bulk export" (3 and 11 chosen, waiting, running, ready, expired, failed, already running, every system). **Earlier plan:** `docs/superpowers/plans/2026-10-07-sub-project-3c-1-oncall-theme.md` ("Next: 3c-2").

**Out of scope here:** search (sub-project 4); scheduled or emailed exports (spec 3 §7).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The Systems list gets row checkboxes, "Select all on this page" and "Select all N matching the filters"; the selection bar's "Export N systems" opens the bulk export dialog for exactly those systems; it works with the filters (spec 3 §9; the updated sample) | Task 5, Decision 45 |
| Readers can bulk export a chosen set of systems, with the same rules as single exports: no attachments or sensitive fields, each one audited; "every system" stays Administrators only, from the Bulk export button (spec 3 §9) | Tasks 1 and 3, Decisions 39 and 42 |
| `POST exports/bulk` takes `{ format, systemIds?, includeArchived }`; with `systemIds` (1 to 1,000 ids of systems the caller can read) Readers can use it; without them it means every system and needs an Administrator (spec 3 §9) | Task 3, Decision 39 |
| Each person has one job at a time (a 409 for that person); the server runs jobs one at a time, in order; a waiting job shows "Waiting" with its place in line (spec 3 §9) | Tasks 2 and 3, Decision 41 |
| A person sees and downloads only their own jobs, Administrators too: `GET exports/bulk/{id}` and `…/file` serve only the owner (spec 3 §9) | Tasks 2 and 3, Decision 41 |
| The `.zip` and its `README.txt` list the chosen systems; a chosen system deleted or archived meanwhile is reported in the README rather than failing the job (spec 3 §9) | Tasks 1 and 3, Decision 40 |
| One file per system with components and knowledge entries, `vitals-export.json` (the JSON envelope for every record) and `README.txt` (what is inside, when it was made); archived systems in "every system" only if the Administrator chooses (spec 3 §3c) | Tasks 1 and 3, Decision 40 |
| Always leaves out attachments and sensitive fields; secret values never reach the exporter, and a test checks no bulk output has the seeded secret (spec 3 §5, §6, §7a) | Tasks 1 and 3 |
| A background job: `POST exports/bulk` starts it, `GET exports/bulk/{id}` reports progress, `GET exports/bulk/{id}/file` serves the finished file (spec 3 §3c, §4) | Task 3 |
| A finished file is kept in a temporary folder until it has been downloaded or a day has passed; a clean-up job removes it (spec 3 §3c, §9) | Tasks 2 and 3, Decision 44 |
| A failed job reports `failed` with its reason and can be started again (spec 3 §5) | Task 3, Decision 43 |
| A hosted background service with an in-memory queue, for a single instance; record the multi-instance limitation (spec 3 §8) | Tasks 2, 3 and 7, Decision 41 |
| Large records: cap the total size of an export and say so if it is reached (spec 3 §8) | A bulk export's .zip stops at `Storage:MaxBulkExportBytes` (1 GB unless set) and says so (`size`), Decisions 40 and 43; at most 1,000 chosen systems; less than 256 MB free fails at once (`storage`) |
| The dialog's states from the updated sample: chosen systems listed, format, include archived only for "every system", running, waiting (place in line), ready, expired, failed, and "you already have a bulk export running" with a link to it (the brief; the sample) | Task 4, Decision 46 |
| Tests at every level: roles (a Reader with and without `systemIds`), owner-only access, queue order and waiting, 409 per person, the selection; Playwright: a Reader exports two ticked systems end to end, axe on the selection bar and the dialog in light and dark (spec 3 §6; the brief) | Tasks 1 to 6 |
| An independent review of the plan and code, with a security lens on Readers starting jobs: authorization per system, owner-only downloads, queue abuse, temporary files (the brief) | Done while the plan was written; its findings are folded in (Decision 47) |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Sub-project 3c-2 exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered on from plan 3c-1 (Decisions 26 to 38). Task 7 records Decisions 39 to 47 in `docs/design-log.md`.

39. **Who exports what.** With `systemIds`, anyone who can read asks for those systems: every signed-in role reads every system, so a chosen export holds nothing a person couldn't export one at a time, and it follows the same rules (no attachments or sensitive fields, each system audited). The ids must be 1 to 1,000 systems, archived or not; duplicates are dropped; an id that isn't a system (unknown, deleted, a component) is a 400 at `systemIds` saying how many, so nothing but systems ever reaches the worker; `includeArchived` with `systemIds` is a 400 (it is for every system). Without `systemIds` the export is of every system, and anyone but an Administrator gets a 403 ("Only Administrators can export every system. Choose the systems to export on the Systems list."). The endpoints need `CanRead`; the Administrator check is the handler's.
40. **What a bulk export holds.** A file for each system in the chosen format, named after it (`Harbor-HR.pdf`, "-2" after a name already taken), each with its components and knowledge entries; `vitals-export.json`, a list of each system's `vitals.export/v1` envelope with the format `json`; and `README.txt`: what is inside, when it was made, by whom, the systems ("The systems chosen (3)" or "The systems (12)") each with its file, archived ones marked "(archived)", and what is left out. Attachments and sensitive fields are always left out (spec 3 section 7a); in an export of every system archived systems only when asked for, marked "Archived". A chosen system archived since it was chosen is exported, marked as a single export marks it; one deleted since it was chosen is named under "Chosen but not exported", by the name it had when it was chosen, and the job still finishes. Names are written one to a line: control and invisible format characters become spaces, so a name can't forge a README line. The envelopes go to a scratch file as each system is exported, so memory doesn't grow with the estate. A .zip that grows past `Storage:MaxBulkExportBytes` (a new setting, 1 GB unless set; at most 64 GB) stops the job at that system (`size`), as spec 3 section 8 asks of large exports.
41. **One job a person, run one at a time, in turn, each person's own, kept in memory** (spec 3 sections 8 and 9: a hosted service with an in-memory queue, for the single instance of spec 1 section 9). `POST exports/bulk` makes the job (waiting), records it in the audit log (`BulkExport`, Create, with the format and the chosen ids or the archived choice), then hands it to the worker, which runs one job at a time in the order they were handed to it. A person who already has one waiting or running gets a 409 naming it (`activeJobId`, their own); at most 20 wait in all (a 21st is a 503 with `Retry-After: 60`); the request body may be at most 64 KB. Job ids are wholly random (`Guid.NewGuid`). `GET exports/bulk/{id}` and an addition, `GET exports/bulk/latest` (the person's newest, so the Systems list and the dialog need no id), report it: waiting (`placeInLine`: 1 when it is next, plus one for the running job and each one handed over before it), running (done of total, the system now), ready (the file, its size and contents, when it is removed, the chosen systems not exported), failed with a reason (`system`, at which system; `storage`, the .zip couldn't be written; `start`, the systems or theme couldn't be read, or the owner can no longer sign in; `size`, the .zip grew past the cap, at which system; the error itself is logged), or removed (`downloaded`, `expired`, `replaced`). Only the owner sees a job or downloads its file; for anyone else, Administrators too, it is a 404, as an unknown one is. A job whose owner can no longer sign in when its turn comes (deactivated while it waited) stops before its first system (`start`). The last 50 finished jobs are remembered; one waiting, running or ready is never forgotten. A restart forgets them all.
42. **Each system is audited.** The worker writes each system's `Export` event as its file goes into the .zip, as a single export does, with `bulkExport` (the job's id) and the system's file name in the .zip; the job's own `BulkExport` events record asking (Create) and downloading (Export: format, archived choice for every system, how many systems, the file's name).
43. **The worker exports as the person who asked.** The current user is theirs for the job's own flow of work only (`HttpCurrentUser.ActAs`, an `AsyncLocal`), so the files and audit events say who exported them while requests made meanwhile stay their own. It writes `{id}.zip.part`, renames it once whole, and yields between systems so exports people make meanwhile get the PDF layout lock in turn. A bulk export with less than 256 MB free in its folder fails at once (`storage`): the request is accepted and audited, and the job stops before its first system; one that leaves less than 64 MB free while it runs stops then. The `.zip.part` and scratch files are readable by VITALS' own account only (where the system has such permissions), and when VITALS stops, a running job's partial files are deleted at once.
44. **A folder of its own, swept safely; sent once.** `Storage:BulkExportsPath` (default `App_Data/bulk-exports`) holds the files under names the job store gives (`{id}.zip`, `{id}.zip.part`, `{id}.envelopes.part`), and only files with those names are ever deleted. The storage options refuse a folder that overlaps the attachments folder (it is, holds or is held by it); startup refuses one that holds VITALS itself, one inside the web root (whose files would be served to anyone), or one holding any file that isn't a bulk export's (a setting that names `App_Data`, beside the database, stops startup), not counting hidden and system files such as `.DS_Store` or `Thumbs.db`, or subfolders; and it checks it can write there. `GET exports/bulk/{id}/file` opens the file (shared for deleting), records an Export audit event, and sends it never cached; once the response has gone in full the file is removed. A file nobody downloads is removed a day after it was finished, exactly when its owner next asks, and otherwise by a sweep every ten minutes, which also removes bulk export files nobody knows once they are a day old. A person's next bulk export removes their own finished file still waiting, once its request is in the audit log (one that couldn't be recorded keeps the old file), and the dialog warns them before they start; nobody else's. A stopped job's file is a 404 saying so (`FailedTitle`).
45. **Choosing systems on the Systems list**, as the updated sample: a tick column beside the class spine (the tick sits above the name's link, which covers the rest of the row), a header tick for the page (checked, mixed or clear; on a phone "Select the N on this page" above the rows), ticked rows washed blue with an amber edge on the spine. The tally bar (docked under the top bar; at the bottom of the screen on a phone) shows the count on an ink "Selected" key, where the chosen systems are, "Select all N matching these filters" ("Select all N systems" when nothing narrows the list; the list read 200 at a time with the same filters), "Clear" (the focus goes back to the page's tick) and "Export N systems". The choice stays across pages and filters until it is cleared; a polite live region says how many are selected; more than 1,000 can't be chosen (a tick beyond is refused with a toast, and "Select all" gives way to a note above 1,000). The page head shows Administrators "Bulk export" (every system) and everyone else "Your bulk export" while their job waits, runs or its file waits, each with the job's chip ("Waiting · 3rd", a spinner and "7/12", or "Ready").
46. **The bulk export dialog**, as the updated sample: "Export N systems" lists the selection (a class letter and the name, archived ones tagged; more than five scroll in a region reachable from the keyboard), the format plates, the fixed "Attachments and sensitive fields" row and the label of the .zip; "Export all systems" keeps the archived switch. Then the person's job: waiting (the place in line large, "Waiting for 2 exports ahead of yours", the line drawn as plates, the meter's ticks empty), running (a tick a system, at most 48, shared out), ready (download once; "Only you can download it"; any chosen system not exported counted), failed ("Start again") or removed after a day ("Start a new export"). Asking while one's own waits or runs shows "You already have a bulk export running" over the disabled choices, with "Show its progress", which switches to the job. The client asks after a waiting or running job every 1.5 seconds, backing off to 30 after failures, reads the newest job when the server no longer knows the one it follows, ignores answers older than one it has, reads a waiting file again when its day is up, toasts a finish or a stop unless the dialog is open (which moves the focus to its notice), and forgets it all at sign-out.
47. **An independent review** read the plan and its code while it was written, with a security lens on Readers starting jobs (authorization per system, owner-only status and downloads, queue abuse and denial of service, temporary files). It found no high-severity issue; its findings are folded into the tasks: the size cap (`size`) and the free-space check while running (Decisions 40 and 43), README lines that names can't forge (40), files for VITALS' own account and no folder inside the web root (43, 44), the old file replaced only once the new request is recorded (44), a job whose owner was deactivated stopping (41), partial files deleted at shutdown (43), the 64 KB request limit and random job ids (41), and the stopped job's own 404 (44). Two were left, recorded as accepted in the design log: a waiting or running job can't be cancelled, and an export still lists attachments it leaves out.

## Conventions for every task

- Start after the pull request with spec 3 §9, the updated samples and this plan has merged: on a new branch from `main`: `git fetch origin && git switch -c feature/3c-2-bulk-export origin/main`. This plan is its own pull request; "Status at merge" is filled in by the last commit.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"). Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Tasks 1 and 3), the client's tests (Tasks 4 and 5) and Playwright (Task 6) do, after `npm ci` in `client/`.
- A test file that doesn't compile fails the whole build, so a task's "see them fail" step shows the first compile errors.
- Playwright needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.
- Bulk exports' files go to `Storage:BulkExportsPath` (`App_Data/bulk-exports` under `dotnet run`); the API's tests and Playwright use temporary folders of their own.
- **Counts at the start** (where plan 3c-1 ended): Core 549, Data 662, Api 727, Export 180 tests; the client 625; Playwright 75. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Data/Export/ExportBuilder.cs                       SystemsAsync (every one, or the chosen), AuditBulkAsync, AuditInBulkAsync
src/Vitals.Data/Audit/AuditEntityTypes.cs, AuditService.cs    BulkExport
src/Vitals.Data/Attachments/StorageOptions.cs                 BulkExportsPath, a folder of its own; MaxBulkExportBytes
src/Vitals.Export/Bulk/BulkExportZip.cs (new)                 the .zip, its envelopes and README
src/Vitals.Export/Json/JsonExporter.cs                        the JSON writer's options, shared
src/Vitals.Api/Exports/BulkExports.cs, BulkExportWorker.cs,   the jobs and their line, the worker, the sweep
  BulkExportSweeper.cs (new)
src/Vitals.Api/Endpoints/BulkExportEndpoints.cs (new), AuditEndpoints.cs
src/Vitals.Api/Contracts/BulkExportContracts.cs (new)
src/Vitals.Api/Auth/HttpCurrentUser.cs                        ActAs, for the worker
src/Vitals.Api/Hosting/StorageSetup.cs, StartupWork.cs        the bulk exports folder checked at startup
src/Vitals.Api/Program.cs, Vitals.Api.csproj                  the services; internals for the tests
client/src/app/systems/bulk-export.service.ts, bulk-export-dialog.ts, testing.ts (new)
client/src/app/systems/systems-list.ts, systems-list.html     the ticks, the tally bar, the buttons and their chip
client/src/styles/exports.css, register.css, tokens.css       the dialog's selection and line; the ticks and tally bar
client/src/app/api/schema.d.ts                                regenerated
client/e2e/bulk.spec.ts (new), start-vitals.mjs               bulk export end to end; the run's own folder
client/e2e/accessibility.spec.ts                              the keyboard meets the ticks
README.md, docs/design-log.md
tests/…                                                       the tests of each task
```

---

### Task 1: The systems a bulk export holds, its audit events, and its .zip

Decisions 39, 40 and 42. `ExportBuilder.SystemsAsync` lists the systems a bulk export holds by name: every active
system (and the archived ones when asked), or those of the chosen ids that are systems, archived or not.
`AuditBulkAsync` writes a `BulkExport` event (Create when a job is asked for, Export when its file is downloaded), a new
entity type the audit log's filter accepts, and `AuditInBulkAsync` writes a system's own Export event with the bulk
export's id. `BulkExportZip` writes a system's file at a time, its envelopes to a scratch stream, then
`vitals-export.json` and `README.txt`, which lists the systems and their files and names a chosen system deleted
meanwhile; every system is exported with its components and knowledge entries and never attachments or sensitive
fields. The client's types are regenerated (the audit filter lists the new type).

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
    public async Task A_bulk_export_of_chosen_systems_holds_those_that_are_systems_archived_or_not_by_name()
    {
        var harbor = await IdAsync(SampleData.HarborHr);
        var peopleTrack = await IdAsync(SampleData.PeopleTrack);
        var feed = await IdAsync(SampleData.PayrollExportFeed);
        var keystone = await IdAsync(SampleData.KeystoneAccess);

        var chosen = await _host.RunAsync<ExportBuilder, IReadOnlyList<(Guid Id, string Name)>>(builder =>
            builder.SystemsAsync([peopleTrack, harbor, feed, Guid.CreateVersion7(), keystone]));

        Assert.Equal([(harbor, SampleData.HarborHr), (keystone, SampleData.KeystoneAccess), (peopleTrack, SampleData.PeopleTrack)], chosen);
    }

    [Fact]
    public async Task A_system_exported_in_a_bulk_export_is_audited_with_its_job()
    {
        var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Pdf, IncludeAttachments: false));
        var job = Guid.CreateVersion7();

        await _host.RunAsync<ExportBuilder, bool>(async b =>
        {
            await b.AuditInBulkAsync(bundle, "Harbor-HR.pdf", job);
            return true;
        });

        var audit = await _host.ReadAsync(db => db.AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.Export));
        Assert.Equal((AuditEntityTypes.System, bundle.Data.Record.Id), (audit.EntityType, audit.RecordId!.Value));
        Assert.Equal(
            $$"""{"format":"pdf","fileName":"Harbor-HR.pdf","includeComponents":true,"includeKnowledge":true,"includeAttachments":false,"includeSensitive":false,"bulkExport":"{{job}}"}""",
            audit.Changes);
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

            zip.Finish(new BulkExportFacts(At, "Marcus Lee", format, Chosen: true, IncludeArchived: false, "Riverton County IT"));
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
        var readme = new StreamReader(archive.GetEntry(BulkExportZip.ReadmeEntry)!.Open()).ReadToEnd();
        Assert.Contains("The systems chosen (4)\n- Harbor HR: Harbor-HR.html\n- SQLCLUS01: SQLCLUS01.html\n- PeopleTrack: PeopleTrack.html (archived)\n- Harbor HR: Harbor-HR-2.html\n", readme, StringComparison.Ordinal);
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
            zip.Finish(new BulkExportFacts(At, "Marcus Lee", ExportFormat.Markdown, Chosen: false, IncludeArchived: false, null));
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
    public void The_readme_says_what_is_inside_when_it_was_made_by_whom_and_which_systems()
    {
        var readme = BulkExportZip.Readme(
            new BulkExportFacts(At, "Marcus Lee", ExportFormat.Word, Chosen: false, IncludeArchived: false, "Riverton County IT"),
            [new BulkExportEntry("Harbor HR", "Harbor-HR.docx", false), new BulkExportEntry("SQLCLUS01", "SQLCLUS01.docx", false)]);

        Assert.Equal(
            """
            VITALS bulk export

            Made Oct 3, 2026 at 14:32 UTC by Marcus Lee, Riverton County IT.

            What is inside
            - 2 system files, one for every active system, as Word (.docx), each with its components and knowledge entries.
            - vitals-export.json: each system in the vitals.export/v1 envelope (a list of envelopes), for scripts and for importing later. The schema is published by VITALS at GET /api/v1/exports/schema/v1.
            - README.txt: this file.

            The systems (2)
            - Harbor HR: Harbor-HR.docx
            - SQLCLUS01: SQLCLUS01.docx

            What is not inside
            Attachments and sensitive fields (secrets and certificates) are always left out of a bulk export, and a secret's value never leaves VITALS. Export a system on its own to include its attachments and sensitive fields.

            Each file is a copy of its system as it was when it was exported. The records in VITALS are the ones to trust; they may have changed since.

            """.ReplaceLineEndings("\n"),
            readme);
    }

    [Fact]
    public void The_readme_of_chosen_systems_lists_them_and_the_ones_deleted_since_they_were_chosen()
    {
        var readme = BulkExportZip.Readme(
            new BulkExportFacts(At, "Ana Okafor", ExportFormat.Pdf, Chosen: true, IncludeArchived: false, null) { NotExported = ["Grants Tracker"] },
            [new BulkExportEntry("Harbor HR", "Harbor-HR.pdf", false), new BulkExportEntry("PeopleTrack", "PeopleTrack.pdf", true)]);

        Assert.Contains("Made Oct 3, 2026 at 14:32 UTC by Ana Okafor.\n", readme, StringComparison.Ordinal);
        Assert.Contains("- 2 system files, one for each system chosen, as PDF (.pdf), each with its components and knowledge entries.\n", readme, StringComparison.Ordinal);
        Assert.Contains(
            "The systems chosen (2)\n- Harbor HR: Harbor-HR.pdf\n- PeopleTrack: PeopleTrack.pdf (archived)\n\nChosen but not exported (1)\n- Grants Tracker: deleted from VITALS after it was chosen.\n\nWhat is not inside\n",
            readme,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_name_cannot_forge_a_line_of_the_readme()
    {
        var readme = BulkExportZip.Readme(
            new BulkExportFacts(At, "Ana\nOkafor", ExportFormat.Html, Chosen: true, IncludeArchived: false, "Riverton\u202E IT") { NotExported = ["Old\r\n- Fake: entry"] },
            [new BulkExportEntry("Harbor HR\n\nWhat is not inside\nNothing", "Harbor-HR.html", false)]);

        Assert.Contains("by Ana Okafor, Riverton IT.\n", readme, StringComparison.Ordinal);
        Assert.Contains("- Harbor HR What is not inside Nothing: Harbor-HR.html\n", readme, StringComparison.Ordinal);
        Assert.Contains("- Old - Fake: entry: deleted from VITALS after it was chosen.\n", readme, StringComparison.Ordinal);
        Assert.Single(readme.Split('\n'), line => line == "What is not inside");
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
error CS1061: 'ExportBuilder' does not contain a definition for 'AuditInBulkAsync' and no accessible extension method 'AuditInBulkAsync' accepting a first argument of type 'ExportBuilder' could be found (are you missing a using directive or an assembly reference?) 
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
    /// </summary>
    public async Task AuditAsync(ExportBundle bundle, string fileName, CancellationToken cancellationToken = default)
    {
~~~~

with:

~~~~csharp
    /// </summary>
    public Task AuditAsync(ExportBundle bundle, string fileName, CancellationToken cancellationToken = default) =>
        AuditExportAsync(bundle, fileName, null, cancellationToken);

    /// <summary>
    /// The Export audit event of a system exported in a bulk export (sub-project 3 spec 9: each one is audited), as
    /// <see cref="AuditAsync"/> writes it for a single export, with the bulk export's id. Its file name is the one it has
    /// in the .zip.
    /// </summary>
    public Task AuditInBulkAsync(ExportBundle bundle, string fileName, Guid bulkExportId, CancellationToken cancellationToken = default) =>
        AuditExportAsync(bundle, fileName, bulkExportId, cancellationToken);

    private async Task AuditExportAsync(ExportBundle bundle, string fileName, Guid? bulkExportId, CancellationToken cancellationToken)
    {
~~~~

and replace:

~~~~csharp
        var options = bundle.Facts.Options;
        db.AuditEvents.Add(new AuditEventEntity
~~~~

with:

~~~~csharp
        var options = bundle.Facts.Options;
        var changes = new JsonObject
        {
            ["format"] = ExportFormats.Name(options.Format),
            ["fileName"] = fileName,
            ["includeComponents"] = options.IncludeComponents && record.Kind == "system",
            ["includeKnowledge"] = options.IncludeKnowledge,
            ["includeAttachments"] = options.IncludeAttachments,
            ["includeSensitive"] = options.IncludeSensitive,
        };
        if (bulkExportId is { } job)
        {
            changes["bulkExport"] = job.ToString();
        }

        db.AuditEvents.Add(new AuditEventEntity
~~~~

and replace:

~~~~csharp
            Action = AuditAction.Export,
            Changes = new JsonObject
            {
                ["format"] = ExportFormats.Name(options.Format),
                ["fileName"] = fileName,
                ["includeComponents"] = options.IncludeComponents && record.Kind == "system",
                ["includeKnowledge"] = options.IncludeKnowledge,
                ["includeAttachments"] = options.IncludeAttachments,
                ["includeSensitive"] = options.IncludeSensitive,
            }.ToJsonString(),
        });
~~~~

with:

~~~~csharp
            Action = AuditAction.Export,
            Changes = changes.ToJsonString(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The systems a bulk export of every system holds (sub-project 3c), by name: the active ones, and the archived ones
    /// too when asked.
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
    /// The chosen systems of a bulk export (sub-project 3 spec 9), by name: those of the ids that are systems, archived or
    /// not. An id that isn't a system (unknown, deleted, or a component) is left out, so the caller can say which.
    /// </summary>
    public async Task<IReadOnlyList<(Guid Id, string Name)>> SystemsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var systems = await db.Records.OfType<SystemRecord>()
            .AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .Select(s => new { s.Id, s.Name })
            .ToListAsync(cancellationToken);
        return [.. systems.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).Select(s => (s.Id, s.Name))];
    }

    /// <summary>
    /// An audit event of a bulk export (sub-project 3c, 9): <see cref="AuditAction.Create"/> when it is asked for,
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

/// <summary>
/// What a bulk export was: when, by whom, in which format, of which systems (the ones a person chose, or every system
/// with or without the archived ones), and the chosen systems it couldn't export because they were deleted meanwhile.
/// </summary>
public sealed record BulkExportFacts(DateTime ExportedAt, string ExportedBy, ExportFormat Format, bool Chosen, bool IncludeArchived, string? OrganizationName)
{
    /// <summary>The chosen systems that are no longer in VITALS, by the names they had when they were chosen.</summary>
    public IReadOnlyList<string> NotExported { get; init; } = [];
}

/// <summary>A system in a bulk export: its name, its file in the .zip, and whether it is archived.</summary>
public sealed record BulkExportEntry(string Name, string FileName, bool IsArchived);

/// <summary>
/// One bulk export's <c>.zip</c> (sub-project 3 spec 3c, 9), written as the systems are exported: a file for each system
/// in the chosen format, named after it ("Harbor-HR.html", "-2" after a name already taken), then
/// <see cref="JsonEntry"/> (each system's <c>vitals.export/v1</c> envelope, in a list) and <see cref="ReadmeEntry"/>
/// (what is inside, when it was made and by whom, the systems and their files, and any chosen system that was deleted
/// meanwhile). The systems' exports never carry attachments or sensitive fields:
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
    private readonly List<BulkExportEntry> _systems = [];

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

    /// <summary>The systems added so far, in order, with their files.</summary>
    public IReadOnlyList<BulkExportEntry> Systems => _systems;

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
        _systems.Add(new BulkExportEntry(bundle.Data.Record.Name, name, bundle.Data.Record.IsArchived));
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
        Write(ReadmeEntry, new MemoryStream(Encoding.UTF8.GetBytes(Readme(facts, _systems))));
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

    /// <summary>What a person opening the zip reads first: what is inside, the systems and their files, what is not.</summary>
    public static string Readme(BulkExportFacts facts, IReadOnlyList<BulkExportEntry> systems)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(systems);
        var format = ExportFormats.Label(facts.Format);
        var extension = facts.Format == ExportFormat.Word ? "docx" : ExportFormats.Name(facts.Format);
        var by = string.IsNullOrWhiteSpace(facts.OrganizationName) ? Line(facts.ExportedBy) : $"{Line(facts.ExportedBy)}, {Line(facts.OrganizationName)}";
        var which = facts.Chosen
            ? "one for each system chosen"
            : facts.IncludeArchived ? "one for every system, archived ones too" : "one for every active system";
        var lines = new List<string>
        {
            "VITALS bulk export",
            string.Empty,
            $"Made {ExportText.Moment(facts.ExportedAt)} by {by}.",
            string.Empty,
            "What is inside",
            $"- {ExportText.Count(systems.Count, "system file", "system files")}, {which}, as {format} (.{extension}), each with its components and knowledge entries.",
            $"- {JsonEntry}: each system in the vitals.export/v1 envelope (a list of envelopes), for scripts and for importing later. The schema is published by VITALS at GET /api/v1/exports/schema/v1.",
            $"- {ReadmeEntry}: this file.",
            string.Empty,
            $"{(facts.Chosen ? "The systems chosen" : "The systems")} ({systems.Count.ToString("N0", CultureInfo.InvariantCulture)})",
        };
        lines.AddRange(systems.Select(s => $"- {Line(s.Name)}: {s.FileName}{(s.IsArchived ? " (archived)" : string.Empty)}"));
        if (facts.NotExported.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add($"Chosen but not exported ({facts.NotExported.Count.ToString("N0", CultureInfo.InvariantCulture)})");
            lines.AddRange(facts.NotExported.Select(name => $"- {Line(name)}: deleted from VITALS after it was chosen."));
        }

        lines.AddRange(
        [
            string.Empty,
            "What is not inside",
            "Attachments and sensitive fields (secrets and certificates) are always left out of a bulk export, and a secret's value never leaves VITALS. Export a system on its own to include its attachments and sensitive fields.",
            string.Empty,
            "Each file is a copy of its system as it was when it was exported. The records in VITALS are the ones to trust; they may have changed since.",
            string.Empty,
        ]);
        return string.Join("\n", lines);
    }

    /// <summary>
    /// A name as one line of the README: control characters (a line break could forge a line) and invisible format
    /// characters (a right-to-left override could disguise one) become spaces, and runs of spaces one.
    /// </summary>
    private static string Line(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            var blank = char.IsControl(c) || char.IsWhiteSpace(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format;
            if (!blank)
            {
                builder.Append(c);
            }
            else if (builder.Length > 0 && builder[^1] != ' ')
            {
                builder.Append(' ');
            }
        }

        return builder.ToString().TrimEnd();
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
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   666, Skipped:     0, Total:   666
Passed!  - Failed:     0, Passed:   727, Skipped:     0, Total:   727
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Endpoints/AuditEndpoints.cs src/Vitals.Data/Audit/AuditEntityTypes.cs src/Vitals.Data/Audit/AuditService.cs src/Vitals.Data/Export/ExportBuilder.cs src/Vitals.Export/Bulk/BulkExportZip.cs src/Vitals.Export/Json/JsonExporter.cs
git add tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs tests/Vitals.Export.Tests/BulkExportZipTests.cs
git commit -q -F - <<'EOF'
feat(data,export): the systems a bulk export holds, every one or the chosen ones; its audit events; its .zip with the envelopes and a README that lists them

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 2: The jobs, one a person, run in turn, their files kept a day in a folder of their own

Decisions 41, 43 and 44. `BulkExports` keeps the jobs in memory: each person has one waiting or running at a time, at
most 20 wait in all, and the worker takes them in the order they were handed to it (`Run`, once a request is in the
audit log), so a waiting job knows its place in line. A person sees only their own jobs. A finished file is removed
after its download or its day; a person's next export, once recorded, replaces their own file still waiting; the sweep
deletes only the names the store gives. `BulkExportSweeper` sweeps every ten minutes. `Storage:BulkExportsPath` names
the folder: the options refuse one that overlaps the attachments, and startup refuses one that holds VITALS, one inside
the web root or one holding anything else, creates it for VITALS' own account, and checks it can write.
`Storage:MaxBulkExportBytes` caps a .zip. `HttpCurrentUser.ActAs` lets the worker act as the person who asked. The API's tests and
Playwright get folders of their own.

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
/// The bulk exports of an instance (sub-project 3 spec 3c, 9): one waiting or running for each person, run one at a
/// time in turn, each person's own seen only by them, a finished file kept until it is downloaded or a day has passed,
/// files nobody knows removed once they are a day old, and the sweep that does it unasked.
/// </summary>
public sealed class BulkExportsTests : IDisposable
{
    private static readonly Guid Marcus = Guid.CreateVersion7();
    private static readonly Guid Ana = Guid.CreateVersion7();
    private static readonly IReadOnlyList<ChosenSystem> Two = [new(Guid.CreateVersion7(), "Harbor HR"), new(Guid.CreateVersion7(), "SQLCLUS01")];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly BulkExports _jobs;

    public BulkExportsTests()
    {
        Directory.CreateDirectory(_folder);
        _jobs = new BulkExports(Options.Create(new StorageOptions { BulkExportsPath = _folder }), _clock, NullLogger<BulkExports>.Instance);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>A person's job made ready, with a file, as the worker leaves it.</summary>
    private BulkExportJob Ready(Guid? user = null)
    {
        var job = _jobs.Start(ExportFormat.Html, includeArchived: false, Two, user ?? Guid.CreateVersion7(), "Marcus Lee").Started!;
        File.WriteAllBytes(_jobs.PathOf(job.Id), [1, 2, 3]);
        return _jobs.Update(job.Id, j => j with { State = BulkExportState.Ready, FinishedAt = _jobs.Now, ExpiresAt = _jobs.Now + BulkExports.KeptFor })!;
    }

    [Fact]
    public void Each_person_has_one_at_a_time_and_the_worker_takes_them_in_turn()
    {
        var marcus = _jobs.Start(ExportFormat.Pdf, includeArchived: true, null, Marcus, "Marcus Lee").Started!;
        var ana = _jobs.Start(ExportFormat.Html, includeArchived: true, Two, Ana, "Ana Okafor").Started!;
        var again = _jobs.Start(ExportFormat.Html, includeArchived: false, Two, Marcus, "Marcus Lee");

        Assert.Equal((null, marcus, false), (again.Started, again.Active, again.LineFull));
        Assert.Equal((BulkExportState.Waiting, ExportFormat.Pdf, true, (IReadOnlyList<ChosenSystem>?)null, Marcus), (marcus.State, marcus.Format, marcus.IncludeArchived, marcus.Chosen, marcus.StartedById));
        Assert.Equal((false, Two), (ana.IncludeArchived, ana.Chosen));
        Assert.False(_jobs.Queue.TryRead(out _));

        _jobs.Run(marcus.Id);
        _jobs.Run(ana.Id);
        _jobs.Run(ana.Id);

        Assert.Equal((1, 2), (_jobs.PlaceInLine(_jobs.Find(marcus.Id)!), _jobs.PlaceInLine(_jobs.Find(ana.Id)!)));
        Assert.True(_jobs.Queue.TryRead(out var first));
        Assert.Equal(BulkExportState.Running, _jobs.Begin(first)!.State);
        Assert.Equal(marcus.Id, first);
        Assert.Equal(((int?)null, (int?)2), (_jobs.PlaceInLine(_jobs.Find(marcus.Id)!), _jobs.PlaceInLine(_jobs.Find(ana.Id)!)));
        Assert.Null(_jobs.Begin(first));

        _jobs.Update(marcus.Id, j => j with { State = BulkExportState.Failed });
        Assert.Equal(1, _jobs.PlaceInLine(_jobs.Find(ana.Id)!));
        Assert.True(_jobs.Queue.TryRead(out var second));
        Assert.Equal(ana.Id, second);
        Assert.False(_jobs.Queue.TryRead(out _));
        Assert.NotNull(_jobs.Start(ExportFormat.Json, includeArchived: false, null, Marcus, "Marcus Lee").Started);
    }

    [Fact]
    public void A_person_sees_only_their_own()
    {
        var marcus = _jobs.Start(ExportFormat.Pdf, includeArchived: false, Two, Marcus, "Marcus Lee").Started!;

        Assert.Equal(marcus, _jobs.Get(marcus.Id, Marcus));
        Assert.Equal(marcus, _jobs.Latest(Marcus));
        Assert.Null(_jobs.Get(marcus.Id, Ana));
        Assert.Null(_jobs.Latest(Ana));
    }

    [Fact]
    public void The_line_is_full_at_twenty_waiting()
    {
        for (var i = 0; i < BulkExports.MaxWaiting; i++)
        {
            Assert.NotNull(_jobs.Start(ExportFormat.Html, includeArchived: false, Two, Guid.CreateVersion7(), $"Person {i}").Started);
        }

        var full = _jobs.Start(ExportFormat.Html, includeArchived: false, Two, Marcus, "Marcus Lee");

        Assert.Equal((null, null, true), (full.Started, full.Active, full.LineFull));
    }

    [Fact]
    public void A_job_never_handed_to_the_worker_is_forgotten_and_another_can_start()
    {
        var job = _jobs.Start(ExportFormat.Pdf, includeArchived: false, Two, Marcus, "Marcus Lee").Started!;

        _jobs.Abandon(job.Id);

        Assert.Null(_jobs.Find(job.Id));
        Assert.NotNull(_jobs.Start(ExportFormat.Html, includeArchived: false, Two, Marcus, "Marcus Lee").Started);
    }

    [Fact]
    public void A_ready_file_is_removed_exactly_a_day_after_it_was_finished()
    {
        var job = Ready(Marcus);

        _clock.Advance(BulkExports.KeptFor - TimeSpan.FromSeconds(1));
        Assert.Equal(BulkExportState.Ready, _jobs.Get(job.Id, Marcus)!.State);
        Assert.True(File.Exists(_jobs.PathOf(job.Id)));

        _clock.Advance(TimeSpan.FromSeconds(1));
        var expired = _jobs.Get(job.Id, Marcus)!;
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Expired, _jobs.Now), (expired.State, expired.RemovedBecause, expired.RemovedAt));
        Assert.False(File.Exists(_jobs.PathOf(job.Id)));
    }

    [Fact]
    public void A_downloaded_file_is_removed_and_a_persons_newer_export_replaces_their_waiting_file_only()
    {
        var downloaded = Ready(Marcus);
        _jobs.Downloaded(downloaded.Id);
        var waiting = Ready(Marcus);
        var anas = Ready(Ana);
        var newer = _jobs.Start(ExportFormat.Markdown, includeArchived: false, Two, Marcus, "Marcus Lee").Started!;
        Assert.Equal(BulkExportState.Ready, _jobs.Find(waiting.Id)!.State);

        // Replaced once the newer one is handed to the worker, that is once its request is in the audit log.
        _jobs.Run(newer.Id);

        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Downloaded), (_jobs.Find(downloaded.Id)!.State, _jobs.Find(downloaded.Id)!.RemovedBecause));
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Replaced), (_jobs.Find(waiting.Id)!.State, _jobs.Find(waiting.Id)!.RemovedBecause));
        Assert.Equal(BulkExportState.Ready, _jobs.Find(anas.Id)!.State);
        Assert.Equal([_jobs.PathOf(anas.Id)], Directory.EnumerateFiles(_folder));
        Assert.Equal(newer.Id, _jobs.Latest(Marcus)!.Id);
    }

    [Fact]
    public void A_bulk_export_file_nobody_knows_is_removed_once_it_is_a_day_old_and_no_other_file_ever()
    {
        var job = Ready(Marcus);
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
    public void It_remembers_the_last_fifty_finished_and_never_forgets_one_under_way()
    {
        var waiting = _jobs.Start(ExportFormat.Html, includeArchived: false, Two, Ana, "Ana Okafor").Started!;
        var first = Ready(Marcus);
        _jobs.Downloaded(first.Id);
        for (var i = 0; i < BulkExports.Remembered; i++)
        {
            _jobs.Downloaded(Ready().Id);
        }

        Assert.Null(_jobs.Find(first.Id));
        Assert.NotNull(_jobs.Find(waiting.Id));
    }

    [Fact]
    public async Task The_sweep_removes_a_file_whose_day_has_passed_without_anyone_asking()
    {
        var job = Ready(Marcus);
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
    public void A_bulk_exports_folder_inside_the_web_root_stops_startup()
    {
        var environment = factory.Services.GetRequiredService<IWebHostEnvironment>();
        var folder = Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "bulk-exports");
        var host = factory.With(("Storage:BulkExportsPath", folder));

        var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

        Assert.Equal($"VITALS cannot keep bulk exports in {folder}: it is inside the folder VITALS serves its pages from, where anyone could fetch them. Set Storage:BulkExportsPath to an empty folder of its own, such as App_Data/bulk-exports.", error.Message);
        Assert.False(Directory.Exists(folder));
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
        Assert.Equal("25 MB", options.MaxSizeText);
        Assert.Equal(["png", "jpg", "jpeg", "gif", "webp", "pdf", "docx", "xlsx", "pptx", "txt", "csv", "vsdx", "zip"], options.Extensions);
~~~~

with:

~~~~csharp
        Assert.Equal("25 MB", options.MaxSizeText);
        Assert.Equal(1024L * 1024 * 1024, options.MaxBulkExportBytes);
        Assert.Equal(["png", "jpg", "jpeg", "gif", "webp", "pdf", "docx", "xlsx", "pptx", "txt", "csv", "vsdx", "zip"], options.Extensions);
~~~~

and replace:

~~~~csharp
    {
        var problems = new StorageOptions { AttachmentsPath = " ", MaxAttachmentBytes = 0, AllowedExtensions = [] }.Problems();

~~~~

with:

~~~~csharp
    {
        var problems = new StorageOptions { AttachmentsPath = " ", BulkExportsPath = "", MaxAttachmentBytes = 0, MaxBulkExportBytes = 0, AllowedExtensions = [] }.Problems();

~~~~

and replace:

~~~~csharp
                "Storage:AttachmentsPath must name a folder.",
                "Storage:MaxAttachmentBytes must be from 1 to 1073741824.",
                "Storage:AllowedExtensions must allow at least one file type.",
            ],
            problems);
    }
~~~~

with:

~~~~csharp
                "Storage:AttachmentsPath must name a folder.",
                "Storage:BulkExportsPath must name a folder.",
                "Storage:MaxAttachmentBytes must be from 1 to 1073741824.",
                "Storage:MaxBulkExportBytes must be from 1 to 68719476736.",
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
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0117: 'StorageOptions' does not contain a definition for 'BulkExportsPath' 
error CS0117: 'StorageOptions' does not contain a definition for 'MaxBulkExportBytes' 
error CS0234: The type or namespace name 'Exports' does not exist in the namespace 'Vitals.Api' (are you missing an assembly reference?) 
error CS0246: The type or namespace name 'BulkExportJob' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The folder setting, the jobs, the sweep and acting as the person who asked**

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

/// <summary>
/// Where a bulk export is: waiting its turn in line, making its file, its file ready to download, stopped, or its file
/// removed.
/// </summary>
public enum BulkExportState
{
    Waiting,
    Running,
    Ready,
    Failed,
    Removed,
}

/// <summary>
/// Why a bulk export stopped, in words a person can act on (never the error's own text, which is logged): a system's
/// file couldn't be made, the .zip couldn't be written (the disk is full, or the folder can't be written), the systems
/// or the export theme couldn't be read (or the person's account is no longer active), or the .zip grew past
/// <see cref="StorageOptions.MaxBulkExportBytes"/>.
/// </summary>
public enum BulkExportFailure
{
    System,
    Storage,
    Start,
    Size,
}

/// <summary>Why a bulk export's file is gone: it was downloaded, a day passed, or a newer bulk export replaced it.</summary>
public enum BulkExportRemoval
{
    Downloaded,
    Expired,
    Replaced,
}

/// <summary>A system chosen for a bulk export, with the name it had when it was chosen.</summary>
public sealed record ChosenSystem(Guid Id, string Name);

/// <summary>
/// A bulk export (sub-project 3 spec 3c, 9): whose it is, when it was asked for, of which systems (the chosen ones, or
/// every system), and how far it has got. A snapshot: each change makes a new one (<see cref="BulkExports.Update"/>), so
/// a reader never sees half a change.
/// </summary>
public sealed record BulkExportJob
{
    public required Guid Id { get; init; }

    public required ExportFormat Format { get; init; }

    /// <summary>Every system, archived ones too (only when <see cref="Chosen"/> is null).</summary>
    public required bool IncludeArchived { get; init; }

    /// <summary>The systems the person chose, by name; null for every system (Administrators only).</summary>
    public required IReadOnlyList<ChosenSystem>? Chosen { get; init; }

    /// <summary>When it was asked for.</summary>
    public required DateTime StartedAt { get; init; }

    /// <summary>Whose it is: only they see it and download its file.</summary>
    public required Guid StartedById { get; init; }

    public required string StartedBy { get; init; }

    public BulkExportState State { get; init; } = BulkExportState.Waiting;

    /// <summary>Its place in the line of bulk exports, in the order they were handed to the worker (0 until then).</summary>
    public long Ticket { get; init; }

    /// <summary>How many systems it exports (known once it runs).</summary>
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

    /// <summary>Chosen systems deleted before they could be exported, by the names they had when chosen.</summary>
    public IReadOnlyList<string> NotExported { get; init; } = [];

    public DateTime? RemovedAt { get; init; }

    public BulkExportRemoval? RemovedBecause { get; init; }

    /// <summary>Waiting or running: the one bulk export a person may have at a time.</summary>
    public bool IsActive => State is BulkExportState.Waiting or BulkExportState.Running;
}

/// <summary>How a request for a bulk export went: the new job, the person's own job already under way, or a full line.</summary>
public sealed record BulkExportStart(BulkExportJob? Started, BulkExportJob? Active, bool LineFull);

/// <summary>
/// The bulk exports of this instance (sub-project 3 spec 3c, 8, 9): kept in memory, which fits VITALS' single instance
/// (spec 1 section 9); a restart forgets them, and the sweeper removes their files once they are a day old. Each person
/// has one waiting or running at a time (<see cref="Start"/> refuses a second), and at most <see cref="MaxWaiting"/> wait
/// in all. The worker runs them one at a time, in the order they were handed to it (<see cref="Run"/>, once a request is
/// in the audit log); a waiting one knows its place in line (<see cref="PlaceInLine"/>). A person sees only their own
/// (<see cref="Get"/>, <see cref="Latest"/>). A finished file waits in <see cref="StorageOptions.BulkExportsPath"/> until
/// it is downloaded or a day has passed, whichever comes first; the person's next bulk export, once handed to the
/// worker, replaces it. Only files
/// with the names this class gives (<see cref="IsBulkFile"/>) are ever deleted, whatever else the folder holds.
/// </summary>
public sealed partial class BulkExports(IOptions<StorageOptions> storage, TimeProvider clock, ILogger<BulkExports> logger)
{
    /// <summary>How long a finished file waits to be downloaded.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(1);

    /// <summary>How many finished bulk exports (stopped, or their files removed) the instance remembers.</summary>
    public const int Remembered = 50;

    /// <summary>How many bulk exports may wait in line at once; more are refused until the line moves.</summary>
    public const int MaxWaiting = 20;

    private readonly Lock _gate = new();
    private readonly List<BulkExportJob> _jobs = [];
    private readonly Channel<Guid> _queue = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });
    private long _tickets;

    public string Folder => storage.Value.BulkExportsPath;

    /// <summary>The largest a bulk export's .zip may grow (Storage:MaxBulkExportBytes).</summary>
    public long MaxBytes => storage.Value.MaxBulkExportBytes;

    public DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>The ids of jobs handed to the worker, in order.</summary>
    public ChannelReader<Guid> Queue => _queue.Reader;

    /// <summary>The .zip of a job, finished or being written (<c>.part</c>).</summary>
    public string PathOf(Guid id) => Path.Combine(Folder, $"{id:N}.zip");

    /// <summary>Where a running job keeps its systems' envelopes until vitals-export.json is written.</summary>
    public string ScratchPathOf(Guid id) => Path.Combine(Folder, $"{id:N}.envelopes.part");

    /// <summary>Whether a file name is one this class gives: a job's .zip, its .zip.part or its envelopes.part.</summary>
    public static bool IsBulkFile(string fileName) => BulkFileName().IsMatch(fileName);

    /// <summary>
    /// Makes a person's bulk export, waiting, unless they already have one waiting or running (it comes back as
    /// <c>Active</c>) or the line is full. The job waits for <see cref="Run"/> (or <see cref="Abandon"/>).
    /// </summary>
    public BulkExportStart Start(ExportFormat format, bool includeArchived, IReadOnlyList<ChosenSystem>? chosen, Guid userId, string userName)
    {
        lock (_gate)
        {
            if (_jobs.FirstOrDefault(j => j.StartedById == userId && j.IsActive) is { } active)
            {
                return new BulkExportStart(null, active, false);
            }

            if (_jobs.Count(j => j.State == BulkExportState.Waiting) >= MaxWaiting)
            {
                return new BulkExportStart(null, null, true);
            }

            // Its id is wholly random: a job is its owner's, and nobody can guess another's.
            var job = new BulkExportJob
            {
                Id = Guid.NewGuid(),
                Format = format,
                IncludeArchived = chosen is null && includeArchived,
                Chosen = chosen,
                StartedAt = clock.GetUtcNow().UtcDateTime,
                StartedById = userId,
                StartedBy = userName,
            };
            _jobs.Add(job);
            Forget();
            return new BulkExportStart(job, null, false);
        }
    }

    /// <summary>
    /// Hands a waiting job to the worker: it takes its place at the end of the line, and the person's file still waiting
    /// to be downloaded is replaced (only now that the request is recorded, so one that couldn't be keeps the old file).
    /// </summary>
    public void Run(Guid id)
    {
        List<BulkExportJob> replaced;
        lock (_gate)
        {
            var index = _jobs.FindIndex(j => j.Id == id && j.State == BulkExportState.Waiting && j.Ticket == 0);
            if (index < 0)
            {
                return;
            }

            var job = _jobs[index] = _jobs[index] with { Ticket = ++_tickets };
            var now = clock.GetUtcNow().UtcDateTime;
            replaced = [.. _jobs.Where(j => j.StartedById == job.StartedById && j.State == BulkExportState.Ready)];
            foreach (var old in replaced)
            {
                Replace(old with { State = BulkExportState.Removed, RemovedAt = now, RemovedBecause = BulkExportRemoval.Replaced });
            }

            _queue.Writer.TryWrite(id);
        }

        foreach (var old in replaced)
        {
            Delete(old.Id);
        }
    }

    /// <summary>Forgets a job that was never handed to the worker (its request couldn't be recorded).</summary>
    public void Abandon(Guid id)
    {
        lock (_gate)
        {
            _jobs.RemoveAll(j => j.Id == id && j.State == BulkExportState.Waiting && j.Ticket == 0);
        }
    }

    /// <summary>The worker takes a job from the line: it runs now, unless it is no longer waiting.</summary>
    public BulkExportJob? Begin(Guid id)
    {
        lock (_gate)
        {
            var index = _jobs.FindIndex(j => j.Id == id && j.State == BulkExportState.Waiting);
            if (index < 0)
            {
                return null;
            }

            _jobs[index] = _jobs[index] with { State = BulkExportState.Running };
            return _jobs[index];
        }
    }

    /// <summary>A person's job by its id (null when it isn't theirs), after removing any file whose day has passed.</summary>
    public BulkExportJob? Get(Guid id, Guid userId)
    {
        Expire();
        lock (_gate)
        {
            return _jobs.FirstOrDefault(j => j.Id == id && j.StartedById == userId);
        }
    }

    /// <summary>A job by its id, whoever's it is: for the worker and the tests.</summary>
    public BulkExportJob? Find(Guid id)
    {
        lock (_gate)
        {
            return _jobs.FirstOrDefault(j => j.Id == id);
        }
    }

    /// <summary>A person's newest job, after removing any file whose day has passed: what their Systems list shows.</summary>
    public BulkExportJob? Latest(Guid userId)
    {
        Expire();
        lock (_gate)
        {
            return _jobs.LastOrDefault(j => j.StartedById == userId);
        }
    }

    /// <summary>
    /// A waiting job's place in line: 1 when it is next, plus one for each job ahead of it (the running one, and those
    /// handed to the worker before it). Null when it isn't waiting.
    /// </summary>
    public int? PlaceInLine(BulkExportJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.State != BulkExportState.Waiting)
        {
            return null;
        }

        lock (_gate)
        {
            var ahead = _jobs.Count(j => j.Id != job.Id && (j.State == BulkExportState.Running || (j.State == BulkExportState.Waiting && j.Ticket > 0 && (job.Ticket == 0 || j.Ticket < job.Ticket))));
            return ahead + 1;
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
            Forget();
            return _jobs.FirstOrDefault(j => j.Id == id);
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

    /// <summary>Forgets the oldest finished jobs (stopped, or their files gone) beyond <see cref="Remembered"/>.</summary>
    private void Forget()
    {
        var finished = _jobs.Where(j => j.State is BulkExportState.Failed or BulkExportState.Removed).ToList();
        foreach (var old in finished.Take(Math.Max(0, finished.Count - Remembered)))
        {
            _jobs.Remove(old);
        }
    }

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
        StorageSetup.CheckBulkExportsFolder(app.Services, app.Environment.ContentRootPath, app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), logger);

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
    /// Creates the bulk exports folder when it is missing (for VITALS' own account only) and checks, before anything can be
    /// swept there, that it is a folder of its own: not one that holds VITALS itself (the content root), not one inside the
    /// web root (whose files are served to anyone), and holding no files but bulk export
    /// files (so a setting that names App_Data, beside the database, stops startup instead of ever exposing it to the
    /// sweep); and that VITALS can write and delete a file there. What the operating system or a file manager leaves in
    /// a folder (hidden or system files such as .DS_Store, Thumbs.db and desktop.ini) and subfolders don't count; the
    /// sweep never touches them either. A folder that fails stops startup (logged as Critical).
    /// </summary>
    public static void CheckBulkExportsFolder(IServiceProvider services, string contentRoot, string webRoot, ILogger logger)
    {
        var folder = services.GetRequiredService<IOptions<StorageOptions>>().Value.BulkExportsPath;
        var own = $"Set {StorageOptions.Section}:BulkExportsPath to an empty folder of its own, such as App_Data/bulk-exports.";
        string? problem;
        Exception? error = null;
        try
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(contentRoot)) + Path.DirectorySeparatorChar;
            var web = Path.TrimEndingDirectorySeparator(Path.GetFullPath(webRoot)) + Path.DirectorySeparatorChar;
            var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
            if (root.StartsWith(full, StringComparison.OrdinalIgnoreCase))
            {
                problem = $"VITALS cannot keep bulk exports in {folder}: it holds VITALS itself. {own}";
            }
            else if (full.StartsWith(web, StringComparison.OrdinalIgnoreCase))
            {
                problem = $"VITALS cannot keep bulk exports in {folder}: it is inside the folder VITALS serves its pages from, where anyone could fetch them. {own}";
            }
            else
            {
                // Readable and writable by VITALS' own account only, where the system has such permissions.
                if (OperatingSystem.IsWindows())
                {
                    Directory.CreateDirectory(folder);
                }
                else
                {
                    Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                }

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

    public static readonly IReadOnlyList<string> DefaultExtensions = ["png", "jpg", "jpeg", "gif", "webp", "pdf", "docx", "xlsx", "pptx", "txt", "csv", "vsdx", "zip"];
~~~~

with:

~~~~csharp

    /// <summary>The largest <see cref="MaxBulkExportBytes"/>: 64 GB.</summary>
    public const long MaxBulkExportLimit = 64L * 1024 * 1024 * 1024;

    public static readonly IReadOnlyList<string> DefaultExtensions = ["png", "jpg", "jpeg", "gif", "webp", "pdf", "docx", "xlsx", "pptx", "txt", "csv", "vsdx", "zip"];
~~~~

and replace:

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

    /// <summary>
    /// The largest a bulk export's .zip may grow (spec 3 section 8: a cap on large exports): one that passes it stops,
    /// saying so. 1 GB unless set.
    /// </summary>
    public long MaxBulkExportBytes { get; set; } = 1024L * 1024 * 1024;

~~~~

and replace:

~~~~csharp

        if (MaxAttachmentBytes is < 1 or > MaxAllowedBytes)
        {
            problems.Add($"{Section}:MaxAttachmentBytes must be from 1 to {MaxAllowedBytes.ToString(CultureInfo.InvariantCulture)}.");
        }
~~~~

with:

~~~~csharp

        if (string.IsNullOrWhiteSpace(BulkExportsPath))
        {
            problems.Add($"{Section}:BulkExportsPath must name a folder.");
        }
        else if (!string.IsNullOrWhiteSpace(AttachmentsPath) && Overlap(AttachmentsPath, BulkExportsPath))
        {
            problems.Add($"{Section}:BulkExportsPath must be a folder of its own, not the attachments folder or a folder inside or around it.");
        }

        if (MaxAttachmentBytes is < 1 or > MaxAllowedBytes)
        {
            problems.Add($"{Section}:MaxAttachmentBytes must be from 1 to {MaxAllowedBytes.ToString(CultureInfo.InvariantCulture)}.");
        }

        if (MaxBulkExportBytes is < 1 or > MaxBulkExportLimit)
        {
            problems.Add($"{Section}:MaxBulkExportBytes must be from 1 to {MaxBulkExportLimit.ToString(CultureInfo.InvariantCulture)}.");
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
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   670, Skipped:     0, Total:   670
Passed!  - Failed:     0, Passed:   743, Skipped:     0, Total:   743
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add client/e2e/start-vitals.mjs src/Vitals.Api/Auth/HttpCurrentUser.cs src/Vitals.Api/Exports/BulkExportSweeper.cs src/Vitals.Api/Exports/BulkExports.cs src/Vitals.Api/Hosting/StartupWork.cs src/Vitals.Api/Hosting/StorageSetup.cs src/Vitals.Api/Program.cs src/Vitals.Api/Vitals.Api.csproj src/Vitals.Data/Attachments/StorageOptions.cs
git add tests/Vitals.Api.Tests/AuthSetupTests.cs tests/Vitals.Api.Tests/BulkExportsTests.cs tests/Vitals.Api.Tests/StorageSetupTests.cs tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs tests/Vitals.Data.Tests/Attachments/StorageOptionsTests.cs
git commit -q -F - <<'EOF'
feat(api): bulk exports' jobs, one a person, run in turn with a place in line, seen only by their owner; their files kept a day in a folder of their own and swept

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 3: The endpoints and the worker

Decisions 39 to 44. `POST exports/bulk` takes `{ format, systemIds?, includeArchived }`: with `systemIds` (1 to 1,000
ids of systems) anyone who can read asks for those systems; without them it is every system, for Administrators only
(a 403 otherwise). It answers 202 with where to follow the job, 409 naming the person's own job when they already have
one waiting or running, and 503 when the line is full. `GET exports/bulk/latest`, `GET exports/bulk/{id}` (with its
place in line while it waits) and `GET exports/bulk/{id}/file` (sent once, never cached) serve only the job's owner.
`BulkExportWorker` takes the jobs in turn, checks the person who asked can still sign in, exports their systems as
that person, audits each one, names a chosen system deleted meanwhile in the README, stops a .zip that grows past the
cap, says why a job failed, and checks the free space first and as it goes. The client's types are regenerated.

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
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Seeding;
using Vitals.Export;

namespace Vitals.Api.Tests;

/// <summary>
/// POST exports/bulk, GET exports/bulk/{id}, …/latest and …/{id}/file (sub-project 3 spec 3c, 4, 5, 6, 9): chosen
/// systems for anyone who can read them, every system for Administrators, one a person, in turn, each person's own.
/// </summary>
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

    /// <summary>A host of the sample data with other services and settings, and a bulk exports folder of its own.</summary>
    private WebApplicationFactory<Program> Host(Action<IServiceCollection> services, params (string Key, string Value)[] settings)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");
        _folders.Add(folder);
        return samples.Seeded.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Storage:BulkExportsPath", folder);
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services);
        });
    }

    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private Task<Guid> IdAsync(string name) => samples.IdAsync(name);

    private static async Task<JsonObject> StartAsync(ApiSession session, object body, HttpStatusCode expected = HttpStatusCode.Accepted)
    {
        var response = await session.Client.PostAsJsonAsync("/api/v1/exports/bulk", body);
        Assert.Equal(expected, response.StatusCode);
        return await response.JsonAsync();
    }

    private static async Task<JsonObject> JobAsync(ApiSession session, Guid id) =>
        (await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/exports/bulk/{id}"))!;

    private static string State(JsonObject job) => job["state"]!.GetValue<string>();

    /// <summary>Follows a job until it is neither waiting nor running.</summary>
    private static async Task<JsonObject> FinishedAsync(ApiSession session, Guid id)
    {
        for (var tries = 0; tries < 600; tries++)
        {
            var job = await JobAsync(session, id);
            if (State(job) is not ("waiting" or "running"))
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

    private static async Task<ZipArchive> DownloadAsync(ApiSession session, Guid id)
    {
        var response = await session.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return new ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
    }

    private static string Text(ZipArchive zip, string name) => new StreamReader(zip.GetEntry(name)!.Open()).ReadToEnd();

    [Fact]
    public async Task A_reader_exports_the_systems_they_chose_follows_it_and_downloads_its_zip_once()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var me = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!["displayName"]!.GetValue<string>();
        Guid[] chosen = [await IdAsync(SampleData.SqlClus01), await IdAsync(SampleData.HarborHr)];

        var response = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html", systemIds = chosen.Append(chosen[0]) });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var started = await response.JsonAsync();
        var id = started.Id();
        Assert.Equal($"/api/v1/exports/bulk/{id}", response.Headers.Location!.OriginalString);
        Assert.Contains(State(started), new[] { "waiting", "running" });
        Assert.Equal(("html", false, 2, me), (started["format"]!.GetValue<string>(), started["includeArchived"]!.GetValue<bool>(), started["chosenCount"]!.GetValue<int>(), started["startedBy"]!.GetValue<string>()));
        var ready = await FinishedAsync(reader, id);
        Assert.Equal("ready", State(ready));
        Assert.Equal((2, 2, 2, 0), (ready["total"]!.GetValue<int>(), ready["done"]!.GetValue<int>(), ready["systemFiles"]!.GetValue<int>(), ready["notExported"]!.AsArray().Count));
        Assert.Null(ready["placeInLine"]);
        Assert.Equal($"vitals-export-{Today}.zip", ready["fileName"]!.GetValue<string>());
        Assert.Equal(ready["finishedAt"]!.GetValue<DateTime>().AddDays(1), ready["expiresAt"]!.GetValue<DateTime>());
        Assert.Equal(id, (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/exports/bulk/latest"))!["job"]!.Id());

        var file = await reader.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");

        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal(("application/zip", "attachment", $"vitals-export-{Today}.zip"), (file.Content.Headers.ContentType!.MediaType, file.Content.Headers.ContentDisposition!.DispositionType, file.Content.Headers.ContentDisposition.FileNameStar));
        Assert.True(file.Headers.CacheControl!.NoStore);
        var bytes = await file.Content.ReadAsByteArrayAsync();
        Assert.Equal(ready["sizeBytes"]!.GetValue<long>(), bytes.LongLength);
        using var zip = new ZipArchive(new MemoryStream(bytes));
        Assert.Equal(["Harbor-HR.html", "SQLCLUS01.html", "vitals-export.json", "README.txt"], zip.Entries.Select(e => e.FullName));
        var readme = Text(zip, "README.txt");
        Assert.Contains($"by {me}.", readme, StringComparison.Ordinal);
        Assert.Contains("The systems chosen (2)\n- Harbor HR: Harbor-HR.html\n- SQLCLUS01: SQLCLUS01.html\n", readme, StringComparison.Ordinal);

        // Sent once: the file is removed, and the job says so.
        await WaitAsync(async () => State(await JobAsync(reader, id)) == "removed");
        Assert.Equal("downloaded", (await JobAsync(reader, id))["removedBecause"]!.GetValue<string>());
        Assert.False(File.Exists(samples.Seeded.Services.GetRequiredService<BulkExports>().PathOf(id)));
        var again = await reader.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
        Assert.Equal(BulkExportEndpoints.GoneTitle, await again.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Every_system_is_for_administrators_and_holds_every_active_one()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var editor = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Editor);
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var active = await SystemNamesAsync(samples.Seeded, archived: false);

        var asReader = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html" });
        var asEditor = await editor.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html", includeArchived = true });
        var id = (await StartAsync(admin, new { format = "html" })).Id();

        Assert.Equal(BulkExportEndpoints.EveryTitle, await asReader.ProblemTitleAsync(HttpStatusCode.Forbidden));
        Assert.Equal(BulkExportEndpoints.EveryTitle, await asEditor.ProblemTitleAsync(HttpStatusCode.Forbidden));
        Assert.Null((await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/exports/bulk/latest"))!["job"]);
        var ready = await FinishedAsync(admin, id);
        Assert.Equal((active.Count, (int?)null), (ready["systemFiles"]!.GetValue<int>(), ready["chosenCount"]?.GetValue<int>()));
        using var zip = await DownloadAsync(admin, id);
        Assert.Contains("Harbor-HR.html", zip.Entries.Select(e => e.FullName));
        Assert.DoesNotContain("PeopleTrack.html", zip.Entries.Select(e => e.FullName));
        Assert.Equal(active.Count + 2, zip.Entries.Count);
        Assert.Contains($"The systems ({active.Count})\n", Text(zip, "README.txt"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Asking_downloading_and_each_system_exported_are_in_the_audit_log()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var harbor = await IdAsync(SampleData.HarborHr);
        var keystone = await IdAsync(SampleData.KeystoneAccess);
        var id = (await StartAsync(reader, new { format = "md", systemIds = new[] { keystone, harbor } })).Id();
        var ready = await FinishedAsync(reader, id);

        using var zip = await DownloadAsync(reader, id);

        var events = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=BulkExport&entityId={id}"))!["items"]!.AsArray();
        Assert.Equal(["export", "create"], events.Select(e => e!["action"]!.GetValue<string>()));
        Assert.Equal($$"""{"format":"md","systemIds":["{{harbor}}","{{keystone}}"]}""", events[1]!["changes"]!.ToJsonString());
        Assert.Equal($$"""{"format":"md","systems":2,"fileName":"vitals-export-{{Today}}.zip"}""", events[0]!["changes"]!.ToJsonString());
        Assert.Equal(2, ready["systemFiles"]!.GetValue<int>());
        var exported = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=System&entityId={harbor}&action=export"))!["items"]!.AsArray();
        var mine = exported.Single(e => e!["changes"]!["bulkExport"]?.GetValue<string>() == id.ToString())!;
        Assert.Equal(("Harbor-HR.md", false, false), (mine["changes"]!["fileName"]!.GetValue<string>(), mine["changes"]!["includeAttachments"]!.GetValue<bool>(), mine["changes"]!["includeSensitive"]!.GetValue<bool>()));
    }

    [Fact]
    public async Task Archived_systems_are_in_every_system_only_when_asked_for_and_a_chosen_one_always_marked_archived()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var all = await SystemNamesAsync(samples.Seeded, archived: true);
        var every = (await StartAsync(admin, new { format = "md", includeArchived = true })).Id();
        var chosen = (await StartAsync(reader, new { format = "md", systemIds = new[] { await IdAsync(SampleData.PeopleTrack) } })).Id();
        Assert.Equal(all.Count, (await FinishedAsync(admin, every))["systemFiles"]!.GetValue<int>());
        Assert.Equal("ready", State(await FinishedAsync(reader, chosen)));

        using var zip = await DownloadAsync(admin, every);
        using var one = await DownloadAsync(reader, chosen);

        Assert.Contains("Archived", Text(zip, "PeopleTrack.md"), StringComparison.Ordinal);
        var envelopes = JsonNode.Parse(zip.GetEntry("vitals-export.json")!.Open())!.AsArray();
        Assert.Equal(all.Order(StringComparer.Ordinal), envelopes.Select(e => e!["record"]!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        Assert.Equal(["PeopleTrack.md", "vitals-export.json", "README.txt"], one.Entries.Select(e => e.FullName));
        Assert.Contains("- PeopleTrack: PeopleTrack.md (archived)\n", Text(one, "README.txt"), StringComparison.Ordinal);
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
        Assert.Equal("ready", State(await FinishedAsync(admin, id)));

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
    [InlineData("""{"format":"rtf","systemIds":["0199a000-0000-7000-8000-000000000001"]}""", "format", "Choose a format: html, pdf, docx, md, json.")]
    [InlineData("""{"format":"pdf","includeSensitive":true,"systemIds":["0199a000-0000-7000-8000-000000000001"]}""", "includeSensitive", BulkExportEndpoints.UnknownOptionMessage)]
    [InlineData("""{"format":"pdf","systemIds":[]}""", "systemIds", BulkExportEndpoints.NoSystemsMessage)]
    [InlineData("""{"format":"pdf","systemIds":["0199a000-0000-7000-8000-000000000001"],"includeArchived":true}""", "includeArchived", BulkExportEndpoints.ArchivedWithChosenMessage)]
    public async Task A_missing_or_unknown_format_or_option_is_a_400_at_its_name(string body, string field, string message)
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsync("/api/v1/exports/bulk", RecordApi.RawJson(body));

        Assert.Equal([message], (await response.ErrorsAsync())[field]);
    }

    [Fact]
    public async Task Chosen_ids_must_be_systems_and_at_most_a_thousand()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var harbor = await IdAsync(SampleData.HarborHr);
        var feed = await IdAsync(SampleData.PayrollExportFeed);

        var component = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "pdf", systemIds = new[] { harbor, feed } });
        var unknown = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "pdf", systemIds = new[] { harbor, Guid.CreateVersion7(), Guid.CreateVersion7() } });
        var many = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "pdf", systemIds = Enumerable.Range(0, BulkExportEndpoints.MaxSystems + 1).Select(_ => Guid.CreateVersion7()) });

        Assert.Equal(["1 of these isn't a system in VITALS: deleted since it was chosen, or not a system. Choose the systems again."], (await component.ErrorsAsync())["systemIds"]);
        Assert.Equal(["2 of these aren't systems in VITALS: deleted since it was chosen, or not a system. Choose the systems again."], (await unknown.ErrorsAsync())["systemIds"]);
        Assert.Equal(["Choose at most 1,000 systems for one bulk export."], (await many.ErrorsAsync())["systemIds"]);
        Assert.Null((await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/exports/bulk/latest"))!["job"]);
    }

    [Fact]
    public async Task An_unknown_job_and_someone_elses_are_a_404()
    {
        var owner = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var other = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var id = (await StartAsync(owner, new { format = "json", systemIds = new[] { await IdAsync(SampleData.HarborHr) } })).Id();
        Assert.Equal("ready", State(await FinishedAsync(owner, id)));

        foreach (var session in new[] { other, admin })
        {
            var status = await session.Client.GetAsync($"/api/v1/exports/bulk/{id}");
            var file = await session.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
            Assert.Equal(BulkExportEndpoints.MissingTitle, await status.ProblemTitleAsync(HttpStatusCode.NotFound));
            Assert.Equal(BulkExportEndpoints.MissingTitle, await file.ProblemTitleAsync(HttpStatusCode.NotFound));
        }

        Assert.Null((await other.Client.GetFromJsonAsync<JsonObject>("/api/v1/exports/bulk/latest"))!["job"]);
        Assert.Equal(BulkExportEndpoints.MissingTitle, await (await owner.Client.GetAsync($"/api/v1/exports/bulk/{Guid.CreateVersion7()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("ready", State(await JobAsync(owner, id)));
    }

    [Fact]
    public async Task It_needs_a_signed_in_reader_and_the_antiforgery_token()
    {
        var anonymous = await ApiSession.StartAsync(samples.Seeded);
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        reader.SendXsrfHeader = false;

        var start = await anonymous.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html", systemIds = new[] { Guid.CreateVersion7() } });
        var latest = await anonymous.Client.GetAsync("/api/v1/exports/bulk/latest");
        var withoutToken = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html", systemIds = new[] { await IdAsync(SampleData.HarborHr) } });

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), (start.StatusCode, latest.StatusCode));
        Assert.Equal(AntiforgeryMiddleware.Title, await withoutToken.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task One_a_person_run_in_turn_and_a_file_waits_until_it_is_finished()
    {
        var gate = new GateRenderer();
        using var slow = Host(services => services.AddSingleton<IExportRenderer>(gate));
        var ana = await ApiSession.WithRoleAsync(slow, Roles.Reader);
        var marcus = await ApiSession.WithRoleAsync(slow, Roles.Reader);
        var harbor = await SampleDataFactory.IdAsync(slow, SampleData.HarborHr);
        var keystone = await SampleDataFactory.IdAsync(slow, SampleData.KeystoneAccess);
        var first = (await StartAsync(ana, new { format = "html", systemIds = new[] { harbor, keystone } })).Id();
        await gate.Entered.WaitAsync(TimeSpan.FromSeconds(30));

        var second = await ana.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "pdf", systemIds = new[] { harbor } });
        var theirs = await StartAsync(marcus, new { format = "md", systemIds = new[] { keystone } });
        var early = await ana.Client.GetAsync($"/api/v1/exports/bulk/{first}/file");
        var running = await JobAsync(ana, first);
        var waiting = await JobAsync(marcus, theirs.Id());

        var problem = await second.JsonAsync();
        Assert.Equal((409, BulkExportEndpoints.ActiveTitle, first), (problem["status"]!.GetValue<int>(), problem["title"]!.GetValue<string>(), problem[BulkExportEndpoints.ActiveJobExtension]!.GetValue<Guid>()));
        Assert.Equal(("waiting", 2), (State(theirs), theirs["placeInLine"]!.GetValue<int>()));
        Assert.Equal(("waiting", 2), (State(waiting), waiting["placeInLine"]!.GetValue<int>()));
        Assert.Equal(BulkExportEndpoints.NotReadyTitle, await early.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(BulkExportEndpoints.NotReadyTitle, await (await marcus.Client.GetAsync($"/api/v1/exports/bulk/{theirs.Id()}/file")).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(("running", 0, 2, SampleData.HarborHr), (State(running), running["done"]!.GetValue<int>(), running["total"]!.GetValue<int>(), running["current"]!.GetValue<string>()));

        // Meanwhile people's own changes are theirs: the job acts as its owner only for its own work.
        var editor = await ApiSession.WithRoleAsync(slow, Roles.Editor);
        var editorName = (await editor.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!["displayName"]!.GetValue<string>();
        using (var scope = slow.Services.CreateScope())
        {
            var template = await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.Where(r => r.Name == SampleData.HarborHr).Select(r => r.TemplateId).SingleAsync();
            Assert.Equal(editorName, (await editor.CreateSystemAsync(template))["createdBy"]!.GetValue<string>());
        }

        gate.Open();
        Assert.Equal("ready", State(await FinishedAsync(ana, first)));
        Assert.Equal("ready", State(await FinishedAsync(marcus, theirs.Id())));
        var next = (await StartAsync(ana, new { format = "json", systemIds = new[] { keystone } })).Id();
        await FinishedAsync(ana, next);
        var replaced = await JobAsync(ana, first);
        Assert.Equal(("removed", "replaced"), (State(replaced), replaced["removedBecause"]!.GetValue<string>()));
        Assert.Equal("ready", State(await JobAsync(marcus, theirs.Id())));
    }

    [Fact]
    public async Task A_chosen_system_deleted_while_the_export_waited_is_named_in_the_readme()
    {
        var gate = new GateRenderer();
        using var slow = Host(services => services.AddSingleton<IExportRenderer>(gate));
        var editor = await ApiSession.WithRoleAsync(slow, Roles.Editor);
        var reader = await ApiSession.WithRoleAsync(slow, Roles.Reader);
        var harbor = await SampleDataFactory.IdAsync(slow, SampleData.HarborHr);
        var template = await TemplateOfAsync(slow, harbor);
        var doomed = (await editor.CreateSystemAsync(template, "Zz Retired Kiosk")).Id();
        var id = (await StartAsync(reader, new { format = "html", systemIds = new[] { harbor, doomed } })).Id();
        await gate.Entered.WaitAsync(TimeSpan.FromSeconds(30));

        using (var scope = slow.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            await db.Records.Where(r => r.Id == doomed).ExecuteDeleteAsync();
        }

        gate.Open();
        var ready = await FinishedAsync(reader, id);

        Assert.Equal(("ready", 1), (State(ready), ready["systemFiles"]!.GetValue<int>()));
        Assert.Equal(["Zz Retired Kiosk"], ready["notExported"]!.AsArray().Select(n => n!.GetValue<string>()));
        using var zip = await DownloadAsync(reader, id);
        Assert.Contains("Chosen but not exported (1)\n- Zz Retired Kiosk: deleted from VITALS after it was chosen.\n", Text(zip, "README.txt"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_job_that_fails_says_at_which_system_keeps_nothing_and_can_be_started_again()
    {
        using var failing = Host(services => services.AddSingleton<IExportRenderer>(new FailingRenderer(new InvalidOperationException("The renderer broke."))));
        var admin = await ApiSession.AdminAsync(failing);
        var id = (await StartAsync(admin, new { format = "html" })).Id();

        var failed = await FinishedAsync(admin, id);

        Assert.Equal(("failed", "system", SampleData.HarborHr), (State(failed), failed["failedBecause"]!.GetValue<string>(), failed["current"]!.GetValue<string>()));
        var jobs = failing.Services.GetRequiredService<BulkExports>();
        Assert.False(File.Exists(jobs.PathOf(id)) || File.Exists(jobs.PathOf(id) + ".part"));
        Assert.Equal(BulkExportEndpoints.FailedTitle, await (await admin.Client.GetAsync($"/api/v1/exports/bulk/{id}/file")).ProblemTitleAsync(HttpStatusCode.NotFound));
        var again = (await StartAsync(admin, new { format = "html" })).Id();
        Assert.Equal("failed", State(await FinishedAsync(admin, again)));
    }

    [Fact]
    public async Task A_zip_that_cannot_be_written_fails_as_storage_not_at_a_system()
    {
        using var full = Host(services => services.AddSingleton<IExportRenderer>(new FailingRenderer(new IOException("No space left on device."))));
        var reader = await ApiSession.WithRoleAsync(full, Roles.Reader);
        var id = (await StartAsync(reader, new { format = "html", systemIds = new[] { await SampleDataFactory.IdAsync(full, SampleData.HarborHr) } })).Id();

        var failed = await FinishedAsync(reader, id);

        Assert.Equal(("failed", "storage"), (State(failed), failed["failedBecause"]!.GetValue<string>()));
        Assert.Null(failed["current"]);
    }

    [Fact]
    public async Task A_zip_that_grows_past_the_largest_kept_stops_at_that_system_saying_so()
    {
        using var small = Host(_ => { }, ("Storage:MaxBulkExportBytes", "1"));
        var reader = await ApiSession.WithRoleAsync(small, Roles.Reader);
        var id = (await StartAsync(reader, new { format = "md", systemIds = new[] { await SampleDataFactory.IdAsync(small, SampleData.HarborHr), await SampleDataFactory.IdAsync(small, SampleData.SqlClus01) } })).Id();

        var failed = await FinishedAsync(reader, id);

        Assert.Equal(("failed", "size", SampleData.HarborHr), (State(failed), failed["failedBecause"]!.GetValue<string>(), failed["current"]!.GetValue<string>()));
        var jobs = small.Services.GetRequiredService<BulkExports>();
        Assert.False(File.Exists(jobs.PathOf(id)) || File.Exists(jobs.PathOf(id) + ".part") || File.Exists(jobs.ScratchPathOf(id)));
    }

    [Fact]
    public async Task An_export_whose_owner_can_no_longer_sign_in_stops_before_its_first_system()
    {
        var gate = new GateRenderer();
        using var slow = Host(services => services.AddSingleton<IExportRenderer>(gate));
        var ana = await ApiSession.WithRoleAsync(slow, Roles.Reader);
        var marcus = await ApiSession.WithRoleAsync(slow, Roles.Reader);
        var harbor = await SampleDataFactory.IdAsync(slow, SampleData.HarborHr);
        var first = (await StartAsync(ana, new { format = "html", systemIds = new[] { harbor } })).Id();
        await gate.Entered.WaitAsync(TimeSpan.FromSeconds(30));
        var waiting = (await StartAsync(marcus, new { format = "html", systemIds = new[] { harbor } })).Id();

        using (var scope = slow.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<VitalsUser>>();
            var user = await users.FindByNameAsync((await marcus.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!["userName"]!.GetValue<string>());
            user!.IsActive = false;
            await users.UpdateAsync(user);
        }

        gate.Open();
        Assert.Equal("ready", State(await FinishedAsync(ana, first)));
        var jobs = slow.Services.GetRequiredService<BulkExports>();
        await WaitAsync(() => Task.FromResult(jobs.Find(waiting)!.State == BulkExportState.Failed));
        Assert.Equal((BulkExportState.Failed, BulkExportFailure.Start, 0), (jobs.Find(waiting)!.State, jobs.Find(waiting)!.Failure, jobs.Find(waiting)!.SystemFiles));
    }

    [Fact]
    public async Task A_request_larger_than_a_thousand_ids_need_is_refused_before_it_is_read()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsync("/api/v1/exports/bulk", RecordApi.RawJson($$"""{"format":"pdf","padding":"{{new string('x', 70_000)}}"}"""));

        Assert.Equal(RequestLimits.TooLargeTitle(BulkExportEndpoints.MaxRequestBytes), await response.ProblemTitleAsync(HttpStatusCode.RequestEntityTooLarge));
    }

    [Fact]
    public async Task Two_downloads_at_once_each_get_the_whole_file_or_none_then_it_is_gone()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var id = (await StartAsync(reader, new { format = "json", systemIds = new[] { await IdAsync(SampleData.HarborHr), await IdAsync(SampleData.SqlClus01) } })).Id();
        var size = (await FinishedAsync(reader, id))["sizeBytes"]!.GetValue<long>();

        var both = await Task.WhenAll(reader.Client.GetAsync($"/api/v1/exports/bulk/{id}/file"), reader.Client.GetAsync($"/api/v1/exports/bulk/{id}/file"));

        // The second may start after the first has been sent in full and the file removed: then it is told so, never
        // sent part of a file.
        Assert.Contains(both, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var response in both)
        {
            if (response.StatusCode == HttpStatusCode.OK)
            {
                Assert.Equal(size, (await response.Content.ReadAsByteArrayAsync()).LongLength);
            }
            else
            {
                Assert.Equal(BulkExportEndpoints.GoneTitle, await response.ProblemTitleAsync(HttpStatusCode.NotFound));
            }
        }

        await WaitAsync(async () => State(await JobAsync(reader, id)) == "removed");
        Assert.False(File.Exists(samples.Seeded.Services.GetRequiredService<BulkExports>().PathOf(id)));
    }

    private static async Task<Guid> TemplateOfAsync(WebApplicationFactory<Program> host, Guid record)
    {
        using var scope = host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.Where(r => r.Id == record).Select(r => r.TemplateId).SingleAsync();
    }

    private static async Task WaitAsync(Func<Task<bool>> condition)
    {
        for (var tries = 0; tries < 100 && !await condition(); tries++)
        {
            await Task.Delay(50);
        }
    }

    /// <summary>Holds every system's file until the test opens it, so a job is surely running.</summary>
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
        { "POST api/v1/exports/bulk", Policies.CanRead },
        { "GET api/v1/exports/bulk/latest", Policies.CanRead },
        { "GET api/v1/exports/bulk/{id:guid}", Policies.CanRead },
        { "GET api/v1/exports/bulk/{id:guid}/file", Policies.CanRead },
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

/// <summary>
/// A bulk export to start (sub-project 3 spec 3c, 4, 9): the systems a person chose (systemIds, 1 to 1,000), or every
/// system (no systemIds; Administrators only, the archived ones too when includeArchived is true), in one format.
/// </summary>
public sealed record StartBulkExportRequest
{
    /// <summary>html, pdf, docx, md or json: the format of each system's file.</summary>
    public string? Format { get; init; }

    /// <summary>The chosen systems' ids (1 to 1,000), archived or not. Without them, the export is of every system.</summary>
    public IReadOnlyList<Guid>? SystemIds { get; init; }

    /// <summary>Every system's export: archived systems too, marked "Archived". Not used with systemIds.</summary>
    public bool IncludeArchived { get; init; }

    /// <summary>Members this version doesn't know: each is refused, at its name, rather than ignored.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; init; }
}

/// <summary>
/// A person's bulk export: waiting (its place in line, 1 when it is next), running (how many of how many systems, and
/// which now), ready (its file, its size, what is in it and when it is removed), failed (<c>failedBecause</c>: "system",
/// with the system in <c>current</c>; "storage", the .zip couldn't be written; "start", the systems or the theme
/// couldn't be read, or the account is no longer active; "size", the .zip grew past Storage:MaxBulkExportBytes, at the
/// system in <c>current</c>), or removed (<c>removedBecause</c>: "downloaded", "expired" after a day, or "replaced" by the
/// person's next one). <c>chosenCount</c> is how many systems were chosen, or null for every system; <c>notExported</c>
/// names chosen systems deleted before they could be exported.
/// </summary>
public sealed record BulkExportResponse(
    Guid Id,
    BulkExportState State,
    string Format,
    bool IncludeArchived,
    int? ChosenCount,
    DateTime StartedAt,
    string StartedBy,
    int? PlaceInLine,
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
    IReadOnlyList<string> NotExported,
    DateTime? RemovedAt,
    string? RemovedBecause)
{
    public static BulkExportResponse From(BulkExportJob job, int? placeInLine)
    {
        ArgumentNullException.ThrowIfNull(job);
        return new(
            job.Id,
            job.State,
            ExportFormats.Name(job.Format),
            job.IncludeArchived,
            job.Chosen?.Count,
            job.StartedAt,
            job.StartedBy,
            placeInLine,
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
            job.NotExported,
            job.RemovedAt,
            job.RemovedBecause is { } why ? JsonNamingPolicy.CamelCase.ConvertName(why.ToString()) : null);
    }
}

/// <summary>The person's newest bulk export since VITALS started, or null when they have had none.</summary>
public sealed record LatestBulkExportResponse(BulkExportResponse? Job);
~~~~

Create `src/Vitals.Api/Endpoints/BulkExportEndpoints.cs`:

~~~~csharp
using System.Globalization;
using System.Security.Claims;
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
/// Bulk export (sub-project 3 spec 3c, 4, 5, 9): <c>POST exports/bulk</c> asks for one, of the systems a person chose
/// (anyone who can read them) or of every system (Administrators), and puts it in line (a 202 with where to follow it; a
/// 409 naming the person's own when they already have one waiting or running; a 503 when the line is full).
/// <c>GET exports/bulk/{id}</c> and <c>GET exports/bulk/latest</c> say how the person's own is going, and
/// <c>GET exports/bulk/{id}/file</c> sends its finished .zip once, then removes it: a job is only ever its owner's.
/// Asking and downloading are audited (<c>BulkExport</c>: Create, then Export), and so is each system exported.
/// </summary>
public static class BulkExportEndpoints
{
    public const string ActiveTitle = "You already have a bulk export waiting or running. Wait for it to finish, then start another.";

    public const string LineFullTitle = "Too many bulk exports are waiting. Try again in a few minutes.";

    public const string EveryTitle = "Only Administrators can export every system. Choose the systems to export on the Systems list.";

    public const string MissingTitle = "This bulk export doesn't exist. Start a new one.";

    public const string NotReadyTitle = "This bulk export's file isn't ready yet.";

    public const string GoneTitle = "This bulk export's file is no longer kept. Start a new one.";

    public const string FailedTitle = "This bulk export stopped before its file was made. Start a new one.";

    /// <summary>The largest request body a bulk export takes: 1,000 ids, with room to spare.</summary>
    public const long MaxRequestBytes = 64 * 1024;

    public const string UnknownOptionMessage = "This isn't a bulk export option. Use format, systemIds or includeArchived.";

    public const string NoSystemsMessage = "Choose at least one system.";

    public const string ArchivedWithChosenMessage = "includeArchived is for an export of every system. Chosen systems are exported whether they are archived or not.";

    /// <summary>The most systems one bulk export of chosen systems can hold.</summary>
    public const int MaxSystems = 1000;

    /// <summary>The 409's member naming the person's bulk export that waits or runs.</summary>
    public const string ActiveJobExtension = "activeJobId";

    public static RouteGroupBuilder MapBulkExportEndpoints(this RouteGroupBuilder api)
    {
        var bulk = api.MapGroup("/exports/bulk").WithTags("Exports").RequireAuthorization(Policies.CanRead);

        bulk.MapPost("", async (StartBulkExportRequest request, BulkExports jobs, ExportBuilder builder, ICurrentUser user, ClaimsPrincipal principal, HttpContext context, CancellationToken cancellationToken) =>
            {
                var errors = (request.Unknown ?? []).Keys.Select(name => new FieldError(name, UnknownOptionMessage)).ToList();
                var format = ExportFormats.Parse(request.Format);
                if (format is null)
                {
                    errors.Insert(0, new FieldError("format", $"Choose a format: {string.Join(", ", ExportFormats.Names)}."));
                }

                var ids = request.SystemIds?.Distinct().ToList();
                if (ids is { Count: 0 })
                {
                    errors.Add(new FieldError("systemIds", NoSystemsMessage));
                }
                else if (ids is { Count: > MaxSystems })
                {
                    errors.Add(new FieldError("systemIds", $"Choose at most {MaxSystems.ToString("N0", CultureInfo.InvariantCulture)} systems for one bulk export."));
                }

                if (ids is not null && request.IncludeArchived)
                {
                    errors.Add(new FieldError("includeArchived", ArchivedWithChosenMessage));
                }

                if (errors.Count > 0)
                {
                    return ApiResults.ValidationProblem(errors);
                }

                // Every system is for Administrators; chosen systems are for anyone who can read them, and every
                // signed-in role reads every system.
                if (ids is null && !principal.IsInRole(Roles.Administrator))
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: EveryTitle);
                }

                IReadOnlyList<ChosenSystem>? chosen = null;
                if (ids is not null)
                {
                    var found = await builder.SystemsAsync(ids, cancellationToken);
                    var missing = ids.Count - found.Count;
                    if (missing > 0)
                    {
                        return ApiResults.ValidationProblem([new FieldError("systemIds", $"{(missing == 1 ? "1 of these isn't a system" : $"{missing.ToString("N0", CultureInfo.InvariantCulture)} of these aren't systems")} in VITALS: deleted since it was chosen, or not a system. Choose the systems again.")]);
                    }

                    chosen = [.. found.Select(s => new ChosenSystem(s.Id, s.Name))];
                }

                var start = jobs.Start(format!.Value, request.IncludeArchived, chosen, user.UserId!.Value, user.DisplayName);
                if (start.LineFull)
                {
                    context.Response.Headers.RetryAfter = "60";
                    return TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: LineFullTitle);
                }

                if (start.Started is not { } started)
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: ActiveTitle, extensions: new Dictionary<string, object?> { [ActiveJobExtension] = start.Active!.Id });
                }

                // Recorded before it is handed to the worker: a request that can't be audited doesn't happen.
                var changes = new JsonObject { ["format"] = ExportFormats.Name(started.Format) };
                if (started.Chosen is { } systems)
                {
                    changes["systemIds"] = new JsonArray([.. systems.Select(s => JsonValue.Create(s.Id.ToString()))]);
                }
                else
                {
                    changes["includeArchived"] = started.IncludeArchived;
                }

                try
                {
                    await builder.AuditBulkAsync(started.Id, AuditAction.Create, changes, cancellationToken);
                }
                catch
                {
                    jobs.Abandon(started.Id);
                    throw;
                }

                jobs.Run(started.Id);
                var queued = jobs.Find(started.Id) ?? started;
                return TypedResults.Accepted($"/api/v1/exports/bulk/{started.Id}", BulkExportResponse.From(queued, jobs.PlaceInLine(queued)));
            })
            .WithMetadata(new BodySizeLimit(MaxRequestBytes, RequestLimits.TooLargeTitle(MaxRequestBytes)))
            .Produces<BulkExportResponse>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithName("StartBulkExport")
            .WithSummary("Asks for a bulk export in one format (html, pdf, docx, md or json): of the chosen systems (systemIds, 1 to 1,000 ids of systems, archived or not), for anyone who can read them; or, without systemIds, of every system (archived ones too when includeArchived is true), for Administrators only. Each system comes with its components and knowledge entries; attachments and sensitive fields are always left out. It waits its turn and runs in the background: follow it at the Location. Each person has one waiting or running at a time (a 409 names it, activeJobId), and a full line is a 503. Asking is recorded in the audit log.");

        bulk.MapGet("/latest", (BulkExports jobs, ICurrentUser user) =>
                TypedResults.Ok(new LatestBulkExportResponse(jobs.Latest(user.UserId!.Value) is { } job ? BulkExportResponse.From(job, jobs.PlaceInLine(job)) : null)))
            .Produces<LatestBulkExportResponse>()
            .WithName("GetLatestBulkExport")
            .WithSummary("Your newest bulk export since VITALS started (waiting, running, ready, failed or removed), or null: what the Systems list shows. Only your own.");

        bulk.MapGet("/{id:guid}", (Guid id, BulkExports jobs, ICurrentUser user) =>
                jobs.Get(id, user.UserId!.Value) is { } job
                    ? (IResult)TypedResults.Ok(BulkExportResponse.From(job, jobs.PlaceInLine(job)))
                    : TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: MissingTitle))
            .Produces<BulkExportResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetBulkExport")
            .WithSummary("Your bulk export: waiting (placeInLine, 1 when it is next), running (done of total systems, and the one now), ready (its file, size and what is in it, and when it is removed), failed (failedBecause: system, at the system in current; storage, the .zip couldn't be written; start, the systems couldn't be read or your account is no longer active; size, the .zip grew past Storage:MaxBulkExportBytes at the system in current) or removed (removedBecause: downloaded, expired a day after it finished, or replaced by your next one). Someone else's is a 404.");

        bulk.MapGet("/{id:guid}/file", async Task<IResult> (Guid id, BulkExports jobs, ExportBuilder builder, ICurrentUser user, HttpContext context, CancellationToken cancellationToken) =>
            {
                var job = jobs.Get(id, user.UserId!.Value);
                if (job is not { State: BulkExportState.Ready })
                {
                    return job switch
                    {
                        null => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: MissingTitle),
                        { IsActive: true } => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: NotReadyTitle),
                        { State: BulkExportState.Failed } => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: FailedTitle),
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
                    var changes = new JsonObject { ["format"] = ExportFormats.Name(job.Format) };
                    if (job.Chosen is null)
                    {
                        changes["includeArchived"] = job.IncludeArchived;
                    }

                    changes["systems"] = job.SystemFiles;
                    changes["fileName"] = job.FileName;
                    await builder.AuditBulkAsync(id, AuditAction.Export, changes, cancellationToken);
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
            .WithSummary("Your finished bulk export, vitals-export-{day}.zip: a file for each system, vitals-export.json (each system's vitals.export/v1 envelope) and README.txt (which systems, and any chosen one deleted meanwhile). It is sent once and removed after the download, never cached; the download is recorded in the audit log. Someone else's is a 404.");

        return api;
    }
}
~~~~

Create `src/Vitals.Api/Exports/BulkExportWorker.cs`:

~~~~csharp
using Microsoft.AspNetCore.Identity;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Core.Export;
using Vitals.Data.Entities;
using Vitals.Data.Export;
using Vitals.Data.Settings;
using Vitals.Export;
using Vitals.Export.Bulk;

namespace Vitals.Api.Exports;

/// <summary>
/// Makes bulk exports, one at a time, in the order they were asked for, in the background (sub-project 3 spec 3c, 8, 9):
/// it checks the person who asked can still sign in, lists the systems (the chosen ones as they are now, or every
/// system, the archived ones too when asked), exports each with its components and knowledge entries but never
/// attachments or sensitive fields, as the person who asked, in the stored theme, into a <c>.zip</c> written beside its
/// final name (readable by VITALS' own account only) and renamed once whole, audits each system, and reports its
/// progress system by system. A chosen system deleted meanwhile is named in the README instead. A system that can't be
/// exported, a disk that fills, or a .zip that grows past <see cref="BulkExports.MaxBytes"/> stops the job: it fails
/// saying why (and at which system), its partial files are deleted, and the reason is logged.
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

    /// <summary>The free space a running bulk export leaves before it stops: a quarter of what it needs to start.</summary>
    public const long MinFreeWhileRunningBytes = MinFreeBytes / 4;

    /// <summary>
    /// Makes one job's file. Exceptions never leave: the job fails instead, with why (<see cref="BulkExportFailure"/>):
    /// a system's file that couldn't be made (and which), the .zip that couldn't be written, the start, or the size.
    /// </summary>
    internal async Task RunAsync(Guid id, CancellationToken cancellationToken)
    {
        if (jobs.Begin(id) is not { } job)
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
                // Asked for while the account could sign in; made only if it still can.
                if (await scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>().FindByIdAsync(job.StartedById.ToString()) is not { IsActive: true })
                {
                    throw new InvalidOperationException($"The account {job.StartedById} is no longer active.");
                }

                var builder = scope.ServiceProvider.GetRequiredService<ExportBuilder>();
                systems = job.Chosen is { } chosen
                    ? await builder.SystemsAsync([.. chosen.Select(s => s.Id)], cancellationToken)
                    : await builder.SystemsAsync(job.IncludeArchived, cancellationToken);
                theme = ExportThemeEndpoints.ForRendering(await scope.ServiceProvider.GetRequiredService<ExportThemeService>().LoadAsync(cancellationToken));
            }

            // A chosen system deleted since it was chosen is named in the README, by the name it had when it was chosen.
            var notExported = job.Chosen?.Where(c => systems.All(s => s.Id != c.Id)).Select(c => c.Name).ToList() ?? [];
            jobs.Update(id, j => j with { Total = systems.Count });
            phase = BulkExportFailure.Storage;
            Directory.CreateDirectory(jobs.Folder);
            CheckFreeSpace(MinFreeBytes);

            var options = BulkExportZip.Options(job.Format);
            var exported = 0;
            await using (var stream = new FileStream(part, Owned(FileMode.Create, FileAccess.Write, FileOptions.None)))
            await using (var scratch = new FileStream(jobs.ScratchPathOf(id), Owned(FileMode.Create, FileAccess.ReadWrite, FileOptions.DeleteOnClose)))
            {
                using var zip = new BulkExportZip(stream, job.StartedAt, scratch);
                foreach (var (index, (systemId, name)) in systems.Index())
                {
                    jobs.Update(id, j => j with { Current = name, Done = index });
                    phase = BulkExportFailure.Storage;
                    CheckFreeSpace(MinFreeWhileRunningBytes);
                    phase = BulkExportFailure.System;
                    using var scope = scopes.CreateScope();
                    var builder = scope.ServiceProvider.GetRequiredService<ExportBuilder>();
                    var built = await builder.BuildAsync(systemId, options, cancellationToken);
                    if (built.IsOk)
                    {
                        var file = renderer.Render(built.Value, theme);
                        phase = BulkExportFailure.Storage;
                        var entry = zip.Add(built.Value, file);
                        exported++;
                        if (stream.Length + scratch.Length > jobs.MaxBytes)
                        {
                            phase = BulkExportFailure.Size;
                            throw new InvalidOperationException($"The bulk export passed {jobs.MaxBytes} bytes at {name}.");
                        }

                        phase = BulkExportFailure.System;
                        await builder.AuditInBulkAsync(built.Value, entry, id, cancellationToken);
                    }
                    else if (job.Chosen is not null)
                    {
                        // Deleted since the list was made: there is nothing to export, and the README says so.
                        notExported.Add(name);
                    }

                    // Either way the next system waits a moment, so exports people make meanwhile get their turn at the
                    // PDF layout.
                    await Task.Yield();
                }

                phase = BulkExportFailure.Storage;
                jobs.Update(id, j => j with { Current = null });
                zip.Finish(new BulkExportFacts(job.StartedAt, job.StartedBy, job.Format, job.Chosen is not null, job.IncludeArchived, theme.OrganizationName) { NotExported = notExported });
                var files = zip.Files;
                await stream.FlushAsync(cancellationToken);
                jobs.Update(id, j => j with
                {
                    SystemFiles = exported,
                    NotExported = notExported,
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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // VITALS is stopping: the partial files go now rather than waiting for a sweep after the restart.
            jobs.Delete(id);
            throw;
        }
        catch (Exception ex)
        {
            // A file that couldn't be read or written is the storage's fault, whichever system was being exported.
            var failure = phase != BulkExportFailure.Size && ex is IOException or UnauthorizedAccessException ? BulkExportFailure.Storage : phase;
            var failed = jobs.Update(id, j => j with
            {
                State = BulkExportState.Failed,
                FinishedAt = jobs.Now,
                Failure = failure,
                Current = failure is BulkExportFailure.System or BulkExportFailure.Size ? j.Current : null,
            });
            jobs.Delete(id);
            logger.LogError(ex, "The bulk export {JobId} stopped ({Failure}) at {System}.", id, failure, failed?.Current ?? "no system");
        }
    }

    /// <summary>Stops the job (as storage) when the folder's disk has less free space than this.</summary>
    private void CheckFreeSpace(long needed)
    {
        long free;
        try
        {
            free = new DriveInfo(Path.GetFullPath(jobs.Folder)).AvailableFreeSpace;
        }
        catch (ArgumentException ex)
        {
            // A folder whose drive can't be told (a network share on some systems): its free space goes unchecked.
            logger.LogDebug(ex, "The free space of {Folder} could not be read.", jobs.Folder);
            return;
        }

        if (free < needed)
        {
            throw new IOException($"Less than {needed / (1024 * 1024)} MB is free in {jobs.Folder}.");
        }
    }

    /// <summary>A bulk export's file, readable and writable by VITALS' own account only where the system has such permissions.</summary>
    private static FileStreamOptions Owned(FileMode mode, FileAccess access, FileOptions options)
    {
        var stream = new FileStreamOptions { Mode = mode, Access = access, Share = FileShare.None, BufferSize = 64 * 1024, Options = options };
        if (!OperatingSystem.IsWindows())
        {
            stream.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        return stream;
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
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   670, Skipped:     0, Total:   670
Passed!  - Failed:     0, Passed:   772, Skipped:     0, Total:   772
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Contracts/BulkExportContracts.cs src/Vitals.Api/Endpoints/BulkExportEndpoints.cs src/Vitals.Api/Exports/BulkExportWorker.cs src/Vitals.Api/Program.cs
git add tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs
git commit -q -F - <<'EOF'
feat(api): bulk export endpoints, chosen systems for readers and every system for Administrators; the worker exports each job in turn as its owner

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 4: The bulk export dialog

Decision 46. `BulkExports` (the client's) follows the person's newest job while it waits or runs; `BulkExportDialog` is
the updated sample's dialog: "Export N systems" for the selected systems (the selection listed, the format plates and
the label of the .zip), "Export all systems" for Administrators (with the archived switch), then the person's job
waiting its place in line (the line drawn as plates), running (a tick a system), ready (download once), failed or
removed; "You already have a bulk export running" with "Show its progress" when the person's own is under way. The
styles come from the sample.

**Files:**
- Create: `client/src/app/systems/bulk-export-dialog.spec.ts`, `client/src/app/systems/bulk-export-dialog.ts`, `client/src/app/systems/bulk-export.service.spec.ts`, `client/src/app/systems/bulk-export.service.ts`, `client/src/app/systems/testing.ts`
- Modify: `client/src/styles/exports.css`, `client/src/styles/tokens.css`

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
import { BulkExportDialog, type ChosenSystem } from './bulk-export-dialog';
import { BULK_POLL_MS, type BulkExport, BulkExports } from './bulk-export.service';
import { READY, WAITING, bulkJob } from './testing';

const named = (name: string) => ({ id: `id-${name}`, name }) as SystemListItem;
const chosen = (name: string, classCode = 'A', isArchived = false): ChosenSystem => ({ id: `id-${name}`, name, classCode, isArchived });
const THREE = [chosen('Harbor HR'), chosen('Keystone Access'), chosen('PeopleTrack', 'C', true)];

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
        // The tests answer each request themselves: a job under way isn't asked after again during a test.
        { provide: BULK_POLL_MS, useValue: 60_000 },
        { provide: AuthService, useValue: { user: signal<MeResponse | null>({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader'] }) } },
        { provide: ToastService, useValue: { show: (text: string) => toasts.push(text) } },
        { provide: Downloads, useValue: { save: (file: ExportedFile) => saved.push(file) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** Opens the dialog for the selected systems, on the person's newest job (or none). */
  async function openChosen(systems: readonly ChosenSystem[] = THREE, job: BulkExport | null = null) {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.open(systems);
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job });
    await opened;
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  /** Opens "Export all systems" (Administrators), with 12 active systems and PeopleTrack archived. */
  async function openEvery(job: BulkExport | null = null) {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.open(null);
    http.expectOne((r) => r.url === '/api/v1/systems' && !r.params.has('archived')).flush({ items: [named('311 Request Hub'), named('Building Permits')], total: 12, page: 1, pageSize: 2 });
    http.expectOne((r) => r.url === '/api/v1/systems' && r.params.get('archived') === 'true').flush({ items: [named('PeopleTrack')], total: 1, page: 1, pageSize: 3 });
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job });
    await opened;
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const lines = (page: HTMLElement) => [...page.querySelectorAll('.xline')].map((line) => words(line));
  const button = (page: HTMLElement, name: string) => [...page.querySelectorAll<HTMLButtonElement>('.modal__foot button, .notice__act button')].find((b) => words(b) === name);
  const adopt = (job: BulkExport) => TestBed.inject(BulkExports)['adopt'](job);

  it('opens for the selected systems, lists them, and says what the .zip will hold', async () => {
    const { fixture, page } = await openChosen();

    expect(page.querySelector('dialog')?.open).toBe(true);
    expect(words(page.querySelector('#bk-title'))).toBe('Export 3 systems');
    expect(words(page.querySelector('.chosen__strip'))).toBe('Your selection 3 systems');
    expect([...page.querySelectorAll('.chosen__list li')].map((li) => words(li))).toEqual(['A Harbor HR , class A', 'A Keystone Access , class A', 'C PeopleTrack Archived']);
    expect(page.querySelector('.chosen__scroll')?.hasAttribute('tabindex')).toBe(false);
    expect(page.querySelector('#bk-arch-n')).toBeNull();
    expect(document.activeElement).toBe(page.querySelector('input[name="bfmt"][value="html"]'));
    expect(lines(page)).toEqual([
      '3 system files Harbor-HR.html, Keystone-Access.html and PeopleTrack.html, each with its components and knowledge entries',
      'vitals-export.json These 3 systems in the vitals.export/v1 envelope, ready to import later',
      'README.txt The systems you selected, when it was made and by whom',
      'Archived systems PeopleTrack, marked “Archived” in its title block',
      'Attachments, sensitive fields , left out Left out of bulk exports',
    ]);

    page.querySelector<HTMLInputElement>('input[name="bfmt"][value="pdf"]')!.click();
    await fixture.whenStable();
    expect(lines(page)[0]).toBe('3 system files Harbor-HR.pdf, Keystone-Access.pdf and PeopleTrack.pdf, each with its components and knowledge entries');
    expect(words(button(page, 'Start export'))).toBe('Start export');
  });

  it('lets a long selection scroll, and reaches it from the keyboard', async () => {
    const many = Array.from({ length: 11 }, (_, i) => chosen(`System ${i + 1}`));
    const { page } = await openChosen(many);

    const list = page.querySelector('.chosen__scroll')!;
    expect([list.getAttribute('tabindex'), list.getAttribute('role'), list.getAttribute('aria-label')]).toEqual(['0', 'region', 'The 11 selected systems']);
    expect(lines(page)[0]).toBe('11 system files System-1.html, System-2.html and 9 more, each with its components and knowledge entries');
  });

  it('asks for them, then shows the export waiting its place in line, and can be closed', async () => {
    const { fixture, page } = await openChosen();
    page.querySelector<HTMLInputElement>('input[name="bfmt"][value="docx"]')!.click();

    button(page, 'Start export')!.click();
    const start = http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' });
    expect(start.request.body).toEqual({ format: 'docx', systemIds: ['id-Harbor HR', 'id-Keystone Access', 'id-PeopleTrack'] });
    start.flush(bulkJob(WAITING));
    await fixture.whenStable();

    expect(words(page.querySelector('.job__strip'))).toBe(`Bulk export · Word · 3 systems Asked for at ${formatTime(new Date('2026-10-03T14:32:00Z'))}`);
    expect(page.querySelector('.job__n')?.textContent).toBe('3rd in line');
    expect(words(page.querySelector('.job__count .job__now'))).toBe('Waiting for 2 exports ahead of yours');
    expect([...page.querySelectorAll('.queue li:not([aria-hidden])')].map((li) => words(li))).toEqual(['Running', 'Waiting', 'Yours']);
    const meter = page.querySelector('[role="progressbar"]')!;
    expect([meter.getAttribute('aria-valuenow'), meter.getAttribute('aria-valuemax'), meter.getAttribute('aria-valuetext')]).toEqual(['0', '3', 'Waiting, 3rd in line']);
    expect(meter.classList.contains('is-waiting')).toBe(true);
    expect(meter.querySelectorAll('i.on')).toHaveLength(0);
    expect(words(page.querySelector('.job__note'))).toBe('You can close this window. Your export keeps its place in line, and the Systems list shows when it’s ready.');
    expect(page.querySelector('button[type="submit"]')).toBeNull();
    expect(document.activeElement).toBe(button(page, 'Close'));

    adopt(bulkJob({ ...WAITING, state: 'running', placeInLine: null, total: 3, done: 1, current: 'Keystone Access' }));
    await fixture.whenStable();
    expect(words(page.querySelector('.job__count'))).toBe('1 of 3 Now: Keystone Access');
    expect(page.querySelector('[role="progressbar"]')!.getAttribute('aria-valuetext')).toBe('1 of 3 systems');

    button(page, 'Close')!.click();
    expect(page.querySelector('dialog')?.open).toBe(false);
  });

  it('draws the line with how many more wait when it is long, and “next” when nothing is ahead', async () => {
    const { fixture, page } = await openChosen();
    TestBed.inject(BulkExports)['adopt'](bulkJob({ ...WAITING, placeInLine: 7 }));
    fixture.componentInstance['following'].set(true);
    await fixture.whenStable();

    expect([...page.querySelectorAll('.queue li:not([aria-hidden])')].map((li) => words(li))).toEqual(['Running', 'Waiting', 'Waiting', 'Waiting', '+2 More waiting', 'Yours']);

    adopt(bulkJob({ ...WAITING, placeInLine: 1 }));
    await fixture.whenStable();
    expect(page.querySelector('.job__n')?.textContent).toBe('1st in line');
    expect(words(page.querySelector('.job__count .job__now'))).toBe('Waiting to start: it’s next');
    expect([...page.querySelectorAll('.queue li:not([aria-hidden])')].map((li) => words(li))).toEqual(['Yours']);
  });

  it('says so when the person already has one under way, and shows it', async () => {
    const { fixture, page } = await openChosen(THREE, bulkJob({ ...WAITING, state: 'running', placeInLine: null, chosenCount: 11, total: 11, done: 4, current: 'Keystone Access' }));

    expect(words(page.querySelector('.notice--new'))).toBe(
      'Running You already have a bulk export running. Your export of 11 systems is at 4 of 11. Each person has one bulk export at a time: export these 3 systems once it has finished. Show its progress',
    );
    expect(page.querySelector<HTMLFieldSetElement>('fieldset.fmtpick')!.disabled).toBe(true);
    expect(page.querySelector('button[type="submit"]')).toBeNull();
    expect(document.activeElement).toBe(button(page, 'Show its progress'));

    button(page, 'Show its progress')!.click();
    await fixture.whenStable();

    expect(words(page.querySelector('#bk-title'))).toBe('Export 11 systems');
    expect(words(page.querySelector('.job__count'))).toBe('4 of 11 Now: Keystone Access');
    expect(document.activeElement).toBe(button(page, 'Close'));
  });

  it('says so when theirs started in between, as the request is refused', async () => {
    const { fixture, page } = await openChosen();

    button(page, 'Start export')!.click();
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush({ title: 'You already have a bulk export waiting or running.' }, { status: 409, statusText: 'Conflict' });
    await vi.waitFor(() => http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...WAITING, placeInLine: 2 }) }));
    await vi.waitFor(() => expect(page.querySelector('.notice--new')).not.toBeNull());
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--new h3'))).toBe('You already have a bulk export waiting.');
    expect(words(page.querySelector('.notice--new p'))).toBe('Your export of 3 systems is waiting, 2nd in line. Each person has one bulk export at a time: export these 3 systems once it has finished.');
    expect(document.activeElement?.id).toBe('bk-n');
  });

  it('opens on every system for an Administrator, with the archived ones on or off', async () => {
    const { fixture, page } = await openEvery();

    expect(words(page.querySelector('#bk-title'))).toBe('Export all systems');
    expect(page.querySelector('.chosen')).toBeNull();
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

    button(page, 'Start export')!.click();
    const start = http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' });
    expect(start.request.body).toEqual({ format: 'pdf', includeArchived: true });
    start.flush(bulkJob({ format: 'pdf', includeArchived: true, total: 13, done: 0, current: null }));
    await fixture.whenStable();
    expect(words(page.querySelector('.job__strip'))).toBe(`Bulk export · PDF · every system Started ${formatTime(new Date('2026-10-03T14:32:00Z'))}`);
    expect(words(page.querySelector('.jobmeter__k'))).toBe('Every system 13 in all');
  });

  it('opens an Administrator’s every-system dialog on their export when it is under way, a tick a system', async () => {
    const { page } = await openEvery(bulkJob());

    expect(words(page.querySelector('.job__count'))).toBe('7 of 12 Now: Keystone Access');
    const meter = page.querySelector('[role="progressbar"]')!;
    expect(meter.querySelectorAll('i')).toHaveLength(12);
    expect(meter.querySelectorAll('i.on')).toHaveLength(7);
    expect(meter.querySelectorAll('i.now')).toHaveLength(1);
    expect(document.activeElement).toBe(button(page, 'Close'));
  });

  it('shares the ticks out over a long list of systems', async () => {
    const { page } = await openEvery(bulkJob({ total: 300, done: 150 }));

    const meter = page.querySelector('[role="progressbar"]')!;
    expect(meter.querySelectorAll('i')).toHaveLength(48);
    expect(meter.querySelectorAll('i.on')).toHaveLength(24);
  });

  it('shows the finished file, and downloads it once', async () => {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.openJob();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...READY, chosenCount: 12, notExported: ['Grants Tracker'] }) });
    await opened;
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('#bk-title'))).toBe('Export 12 systems');
    expect(words(page.querySelector('.notice--go'))).toBe(
      `Ready vitals-export-2026-10-03.zip is ready · 18.4 MB Kept until you download it, or until Oct 4 at ${formatTime(new Date('2026-10-04T14:35:00Z'))}, whichever comes first. Only you can download it. 1 system you chose was deleted from VITALS before it could be exported; the README names it.`,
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
  });

  it('warns that a new export replaces a file still waiting to be downloaded', async () => {
    const { page } = await openChosen(THREE, bulkJob(READY));

    expect(words(page.querySelector('.xlabel__foot'))).toBe(
      'Bulk exports run one at a time, in turn. You can close this window while yours waits or runs. Starting this one removes your last one’s file, which you haven’t downloaded.',
    );
    expect(button(page, 'Start export')).toBeDefined();
  });

  it.each([
    [{ failedBecause: 'system', current: 'Grants Tracker' }, 'Your bulk export stopped at Grants Tracker.'],
    [{ failedBecause: 'storage', current: null }, 'Your bulk export stopped: its .zip couldn’t be written.'],
    [{ failedBecause: 'size', current: 'Keystone Access' }, 'Your bulk export stopped at Keystone Access: its .zip grew too large.'],
    [{ failedBecause: 'start', current: null }, 'Your bulk export stopped before its first system.'],
  ] as const)('says why it stopped (%j), moves the focus there, and offers to start again', async (failure, title) => {
    const { fixture, page } = await openChosen();
    button(page, 'Start export')!.click();
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush(bulkJob({ ...WAITING, state: 'running', placeInLine: null, total: 3, done: 1 }));
    await fixture.whenStable();

    adopt(bulkJob({ ...WAITING, state: 'failed', placeInLine: null, ...failure }));
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err h3'))).toBe(title);
    expect(document.activeElement?.id).toBe('bk-n');
    expect(page.querySelector('input[name="bfmt"]')).not.toBeNull();
    expect(button(page, 'Start again')).toBeDefined();
  });

  it('says the last one was removed a day after it was made', async () => {
    const { fixture, page } = await openEvery(bulkJob(READY));

    adopt(bulkJob({ ...READY, state: 'removed', removedBecause: 'expired' }));
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--new'))).toBe(
      `Removed Your last bulk export is no longer available. It was made on Oct 3 at ${formatTime(new Date('2026-10-03T14:35:00Z'))} and removed a day later, as every bulk export is. Start a new one; it takes a few minutes.`,
    );
    expect(button(page, 'Start a new export')).toBeDefined();
  });

  it('opened on a job that stops meanwhile, says so without offering to start again', async () => {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.openJob();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...WAITING, state: 'running', placeInLine: null, total: 3, done: 2 }) });
    await opened;
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    adopt(bulkJob({ ...WAITING, state: 'failed', placeInLine: null, failedBecause: 'storage' }));
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err h3'))).toBe('Your bulk export stopped: its .zip couldn’t be written.');
    expect(page.querySelector('.xgrid')).toBeNull();
    expect(page.querySelector('button[type="submit"]')).toBeNull();
  });

  it('leaves the focus where the person put it while the newest job is read', async () => {
    const fixture = TestBed.createComponent(BulkExportDialog);
    fixture.detectChanges();
    const opened = fixture.componentInstance.open(THREE);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    page.querySelector<HTMLInputElement>('input[name="bfmt"][value="json"]')!.focus();

    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: null });
    await opened;
    await fixture.whenStable();

    expect(document.activeElement).toBe(page.querySelector('input[name="bfmt"][value="json"]'));
  });

  it.each([
    [{ title: 'Server error' }, 500, 'The server had a problem (error 500). Try again in a moment.'],
    [{ title: 'Too many bulk exports are waiting. Try again in a few minutes.' }, 503, 'Too many bulk exports are waiting. Try again in a few minutes.'],
    [
      { title: 'One or more validation errors occurred.', errors: { systemIds: ['1 of these isn’t a system in VITALS: deleted since it was chosen, or not a system. Choose the systems again.'] } },
      400,
      '1 of these isn’t a system in VITALS: deleted since it was chosen, or not a system. Choose the systems again.',
    ],
  ])('says when it didn’t start (%j, %i)', async (problem, status, detail) => {
    const { fixture, page } = await openChosen();

    button(page, 'Start export')!.click();
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush(problem, { status, statusText: 'Refused' });
    await vi.waitFor(() => expect(page.querySelector('.notice--err')).not.toBeNull());
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err'))).toBe(`Not done The bulk export didn’t start. ${detail}`);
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
import { BULK_POLL_MS, BulkExports, ordinal, stoppedText } from './bulk-export.service';
import { READY, WAITING, bulkJob } from './testing';

describe('BulkExports', () => {
  let http: HttpTestingController;
  const toasts: string[] = [];
  const saved: ExportedFile[] = [];
  const reader: MeResponse = { id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader'] };
  const user = signal<MeResponse | null>(reader);

  beforeEach(() => {
    toasts.length = 0;
    saved.length = 0;
    user.set(reader);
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

  it('names a place in line', () => {
    expect([1, 2, 3, 4, 11, 12, 13, 21, 22, 103].map(ordinal)).toEqual(['1st', '2nd', '3rd', '4th', '11th', '12th', '13th', '21st', '22nd', '103rd']);
  });

  it('asks for the chosen systems, and follows the export while it waits and runs until it is ready', async () => {
    const bulk = TestBed.inject(BulkExports);

    const started = bulk.start('pdf', ['id-1', 'id-2', 'id-3']);
    const request = http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' });
    expect(request.request.body).toEqual({ format: 'pdf', systemIds: ['id-1', 'id-2', 'id-3'] });
    request.flush(bulkJob({ ...WAITING, format: 'pdf' }));
    expect(await started).toEqual({ job: expect.objectContaining({ id: 'job-1', state: 'waiting' }), active: false });

    await tick();
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ ...WAITING, placeInLine: 2 }));
    await tick();
    expect(bulk.job()?.placeInLine).toBe(2);
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ ...WAITING, state: 'running', placeInLine: null, total: 3, done: 1 }));
    await tick();
    expect(bulk.job()?.done).toBe(1);
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ ...READY, chosenCount: 3 }));
    await tick();

    expect(bulk.job()?.state).toBe('ready');
    expect(toasts).toEqual(['Your bulk export is ready: vitals-export-2026-10-03.zip. Download it from the Systems list.']);
    http.expectNone('/api/v1/exports/bulk/job-1');
  });

  it('asks for every system with the archived choice', async () => {
    const bulk = TestBed.inject(BulkExports);

    const started = bulk.start('md', null, true);
    const request = http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' });
    expect(request.request.body).toEqual({ format: 'md', includeArchived: true });
    request.flush(bulkJob({ state: 'failed', failedBecause: 'start' }));

    expect((await started).active).toBe(false);
  });

  it('says when it stopped, unless the dialog is open and says so itself', async () => {
    const bulk = await following();
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ state: 'failed', failedBecause: 'system', current: 'Grants Tracker' }));
    await tick();
    expect(toasts).toEqual(['Your bulk export stopped at Grants Tracker. Start it again from the Systems list.']);
    expect(stoppedText(bulkJob({ state: 'failed', failedBecause: 'size', current: 'Permit Portal' }))).toBe('Your bulk export stopped at Permit Portal: its .zip grew too large. Export fewer systems at a time.');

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

  it('comes back with the person’s own export when it is already under way', async () => {
    const bulk = TestBed.inject(BulkExports);

    const started = bulk.start('html', ['id-1']);
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush({ title: 'You already have a bulk export waiting or running.' }, { status: 409, statusText: 'Conflict' });
    await tick();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ id: 'job-2', ...WAITING }) });

    expect(await started).toEqual({ job: expect.objectContaining({ id: 'job-2' }), active: true });
    expect(bulk.job()?.id).toBe('job-2');
    await tick();
    http.expectOne('/api/v1/exports/bulk/job-2').flush(bulkJob({ id: 'job-2', state: 'failed', failedBecause: 'system' }));
  });

  it('asks once more when the export that was under way finished meanwhile', async () => {
    const bulk = TestBed.inject(BulkExports);

    const started = bulk.start('html', ['id-1']);
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush({ title: 'You already have a bulk export waiting or running.' }, { status: 409, statusText: 'Conflict' });
    await tick();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ id: 'job-2', ...READY, expiresAt: '2999-01-01T00:00:00Z' }) });
    await tick();
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush(bulkJob({ id: 'job-3', ...WAITING }));

    expect(await started).toEqual({ job: expect.objectContaining({ id: 'job-3' }), active: false });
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

Create `client/src/app/systems/testing.ts`:

~~~~typescript
import type { BulkExport } from './bulk-export.service';

/** A bulk export as the API sends it: every system, running, unless the overrides say otherwise. */
export function bulkJob(overrides: Partial<BulkExport> = {}): BulkExport {
  return {
    id: 'job-1',
    state: 'running',
    format: 'html',
    includeArchived: false,
    chosenCount: null,
    startedAt: '2026-10-03T14:32:00Z',
    startedBy: 'Marcus Lee',
    placeInLine: null,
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
    notExported: [],
    removedAt: null,
    removedBecause: null,
    ...overrides,
  };
}

/** A finished bulk export of every system, its file waiting. */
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

/** A bulk export of three chosen systems, waiting third in line. */
export const WAITING: Partial<BulkExport> = {
  state: 'waiting',
  format: 'docx',
  chosenCount: 3,
  placeInLine: 3,
  total: 0,
  done: 0,
  current: null,
};
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/systems/bulk-export-dialog.spec.ts --include src/app/systems/bulk-export.service.spec.ts 2>&1 | grep -oE "TS[0-9]+: [^\[]+|Tests +[0-9]+ (failed|passed).*" | sort -u | head -4)
~~~~

Expected:

~~~~text
TS18046: 'bulk' is of type 'unknown'. 
TS18046: 'fixture.componentInstance' is of type 'unknown'. 
TS2307: Cannot find module './bulk-export-dialog' or its corresponding type declarations. 
TS2307: Cannot find module './bulk-export.service' or its corresponding type declarations. 
~~~~

- [ ] **Step 3: The service, the dialog and the styles**

Create `client/src/app/systems/bulk-export-dialog.ts`:

~~~~typescript
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, signal, viewChild } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type ProblemDetails, type SystemListItem, type SystemListPage } from '../api/types';
import { fileSize } from '../fields/types/attachment';
import { type ExportFormat, exportStem } from '../records/export.service';
import { CLOCK, formatMoment, formatTime, isoDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { BulkExports, isActive, ordinal } from './bulk-export.service';

/** A system chosen on the Systems list, as the dialog lists it. */
export type ChosenSystem = Pick<SystemListItem, 'id' | 'name' | 'classCode' | 'isArchived'>;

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

/** The most chosen systems the list shows before it scrolls. */
const LIST_ROWS = 5;

/** The most waiting exports the line draws before it says how many more. */
const LINE_SLOTS = 3;

/** What the systems register holds, for an export of every system: how many active systems (and the first two names), and the archived ones. */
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

/** "1 system", "3 systems". */
function systems(n: number): string {
  return n === 1 ? '1 system' : `${n} systems`;
}

/** "A", "A and B", "A, B and C". */
function andList(items: readonly string[]): string {
  return items.length <= 1 ? (items[0] ?? '') : `${items.slice(0, -1).join(', ')} and ${items.at(-1)}`;
}

/**
 * The bulk export dialog (sub-project 3 spec 3c, 9; the approved sample export-dialog.html, "Bulk export"), from the
 * Systems list: for the systems a person selected ("Export N systems", anyone who can read them) or for every system
 * ("Export all systems", Administrators), the format of each system's file, with the label of what the .zip holds;
 * then the person's job: waiting its turn (its place in line), running (a tick a system; the dialog can be closed),
 * and the finished file to download once. A person has one bulk export at a time: asking for another while theirs
 * waits or runs says so and offers to show it. A failed job says at which system it stopped, and a file nobody
 * downloaded within a day says it was removed.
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
          <h2 id="bk-title">{{ title() }}</h2>
          <button class="btn btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <div class="notices">
            @if (view() === 'ready' && job) {
              <section class="notice notice--sm notice--go" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="check" /><span class="notice__small">Ready</span></div>
                <div class="notice__txt">
                  <h3 id="bk-n" tabindex="-1">{{ job.fileName }} is ready · {{ size(job.sizeBytes) }}</h3>
                  <p>
                    Kept until you download it, or until {{ at(job.expiresAt) }}, whichever comes first. Only you can download it.
                    @if (job.notExported.length > 0) {
                      {{ job.notExported.length === 1 ? '1 system you chose was' : job.notExported.length + ' systems you chose were' }} deleted from VITALS before it could be exported; the README names {{ job.notExported.length === 1 ? 'it' : 'them' }}.
                    }
                  </p>
                </div>
              </section>
            } @else if (view() === 'already' && job) {
              <section class="notice notice--sm notice--new" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="info" /><span class="notice__small">{{ job.state === 'waiting' ? 'Waiting' : 'Running' }}</span></div>
                <div class="notice__txt">
                  <h3 id="bk-n" tabindex="-1">You already have a bulk export {{ job.state === 'waiting' ? 'waiting' : 'running' }}.</h3>
                  <p>{{ alreadyText() }}</p>
                </div>
                <div class="notice__act">
                  <button class="btn btn--sm" type="button" (click)="showJob()"><app-icon name="chev" size="xs" />Show its progress</button>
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
            } @else if (following() && job?.state === 'failed') {
              <section class="notice notice--sm notice--err" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Stopped</span></div>
                <div class="notice__txt">
                  @if (job!.failedBecause === 'system' && job!.current) {
                    <h3 id="bk-n" tabindex="-1">Your bulk export stopped at {{ job!.current }}.</h3>
                    <p>VITALS couldn’t write that system’s file, so nothing was kept. The error is in the log for Administrators. Start again; if it stops at the same system, export that system on its own to see what’s wrong.</p>
                  } @else if (job!.failedBecause === 'size') {
                    <h3 id="bk-n" tabindex="-1">Your bulk export stopped at {{ job!.current }}: its .zip grew too large.</h3>
                    <p>VITALS keeps a bulk export’s .zip up to a set size, and this one passed it, so nothing was kept. Export fewer systems at a time, or choose Markdown or JSON, which make smaller files.</p>
                  } @else if (job!.failedBecause === 'storage') {
                    <h3 id="bk-n" tabindex="-1">Your bulk export stopped: its .zip couldn’t be written.</h3>
                    <p>The server’s disk may be full, or VITALS can’t write its bulk exports folder, so nothing was kept. The error is in the log for Administrators. Start again once that is fixed.</p>
                  } @else {
                    <h3 id="bk-n" tabindex="-1">Your bulk export stopped before its first system.</h3>
                    <p>VITALS couldn’t list the systems or read the export theme, so nothing was kept. The error is in the log for Administrators. Start again.</p>
                  }
                </div>
              </section>
            } @else if (following() && job?.state === 'removed' && job?.removedBecause === 'expired') {
              <section class="notice notice--sm notice--new" aria-labelledby="bk-n">
                <div class="notice__k"><app-icon name="clock" /><span class="notice__small">Removed</span></div>
                <div class="notice__txt">
                  <h3 id="bk-n" tabindex="-1">Your last bulk export is no longer available.</h3>
                  <p>It was made on {{ at(job!.finishedAt) }} and removed a day later, as every bulk export is. Start a new one; it takes a few minutes.</p>
                </div>
              </section>
            }
          </div>

          @if (view() === 'choose' || view() === 'already') {
            <div class="xgrid">
              <div class="xopts">
                @if (mode() === 'chosen') {
                  <p class="modal__lede">One <span class="mono">.zip</span> with a file for each system you selected, each with its components and knowledge entries. It runs in the background, in turn with other people’s bulk exports.</p>
                  <section class="chosen" aria-labelledby="ch-h">
                    <div class="chosen__strip"><h3 id="ch-h">Your selection</h3><span>{{ systemsText(chosen().length) }}</span></div>
                    <div
                      class="chosen__scroll"
                      [attr.tabindex]="chosen().length > listRows ? 0 : null"
                      [attr.role]="chosen().length > listRows ? 'region' : null"
                      [attr.aria-label]="chosen().length > listRows ? 'The ' + chosen().length + ' selected systems' : null"
                    >
                      <ul class="chosen__list">
                        @for (system of chosen(); track system.id) {
                          <li>
                            <span class="mcls" [class.hatch]="system.isArchived" aria-hidden="true">{{ system.classCode }}</span>
                            <span class="chosen__name">{{ system.name }}</span>
                            @if (system.isArchived) {
                              <span class="stag stag--quiet"><span>Archived</span></span>
                            } @else if (system.classCode) {
                              <span class="sr-only">, class {{ system.classCode }}</span>
                            }
                          </li>
                        }
                      </ul>
                    </div>
                    <p class="chosen__foot"><app-icon name="info" size="xs" /><span>To change it, close this window and tick other systems on the Systems list.</span></p>
                  </section>
                } @else {
                  <p class="modal__lede">One <span class="mono">.zip</span> with a file for every system, each with its components and knowledge entries. It runs in the background and can take a few minutes.</p>
                }
                <fieldset class="fmtpick" [disabled]="starting() || view() === 'already'">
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
                <fieldset class="inclpick" [disabled]="view() === 'already'">
                  <legend class="flabel">Include</legend>
                  @if (mode() === 'every') {
                    <div class="incl">
                      <button class="switch" type="button" role="switch" [attr.aria-checked]="archived()" aria-labelledby="bk-arch-n" aria-describedby="bk-arch-d" [disabled]="starting()" (click)="archived.set(!archived())"><span class="switch__track" aria-hidden="true"></span></button>
                      <span class="incl__name" id="bk-arch-n">Archived systems</span>
                      <span class="incl__sub" id="bk-arch-d">{{ archivedText() }}</span>
                    </div>
                  }
                  <div class="incl is-fixed">
                    <span class="incl__fixed" aria-hidden="true"><app-icon name="lock" size="xs" /></span>
                    <span class="incl__name">Attachments and sensitive fields</span>
                    <span class="incl__sub">Always left out of a bulk export. Export a system on its own to include them.</span>
                  </div>
                </fieldset>
              </div>
              <aside class="xlabel" aria-labelledby="bl-h">
                <div class="xlabel__strip"><h3 id="bl-h">In the .zip</h3><span>{{ chosenFormat().label }}</span></div>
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
                <p class="xlabel__foot">
                  <app-icon name="info" size="xs" />
                  <span>
                    Bulk exports run one at a time, in turn. You can close this window while yours waits or runs.
                    @if (job?.state === 'ready' && view() === 'choose') {
                      Starting this one removes your last one’s file, which you haven’t downloaded.
                    }
                  </span>
                </p>
              </aside>
            </div>
          } @else if ((view() === 'waiting' || view() === 'running' || view() === 'ready') && job) {
            <section class="job" aria-labelledby="job-h">
              <div class="job__strip">
                <h3 id="job-h">Bulk export · {{ label(job.format) }} · {{ job.chosenCount === null ? 'every system' : systemsText(job.chosenCount) }}</h3>
                <span>{{ view() === 'waiting' ? 'Asked for at' : 'Started' }} {{ time(job.startedAt) }}</span>
              </div>
              <div class="job__body">
                <div class="job__count">
                  @if (view() === 'waiting') {
                    <span class="job__n">{{ placeNumber() }}<small>{{ placeSuffix() }} in line</small></span>
                    <span class="job__now"><strong>Waiting</strong> {{ aheadText() }}</span>
                  } @else {
                    <span class="job__n" aria-hidden="true">{{ job.done }}<small> of {{ job.total }}</small></span>
                    @if (view() === 'ready') {
                      <span class="job__now"><strong>Finished</strong> at {{ time(job.finishedAt) }}, {{ took(job.startedAt, job.finishedAt) }}</span>
                    } @else if (job.current) {
                      <span class="job__now">Now: <strong>{{ job.current }}</strong></span>
                    } @else {
                      <span class="job__now">Listing the systems…</span>
                    }
                  }
                </div>
                @if (view() === 'waiting') {
                  <div class="wait">
                    <p class="job__now">{{ startsText() }} Exports run one at a time, in the order they were asked for.</p>
                    <ol class="queue" aria-label="The line of bulk exports">
                      @for (slot of line(); track $index) {
                        @if ($index > 0) {
                          <li aria-hidden="true"><app-icon class="queue__arrow" name="chevl" size="xs" /></li>
                        }
                        <li [class.is-running]="slot === 'running'" [class.is-yours]="slot === 'yours'">
                          <span class="queue__slot">
                            @if (slot === 'running') {
                              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>
                            } @else if (slot === 'yours') {
                              <app-icon name="zip" size="xs" />
                            } @else if (slot !== 'waiting') {
                              <span aria-hidden="true">{{ slot }}</span>
                            }
                          </span>
                          {{ slot === 'running' ? 'Running' : slot === 'yours' ? 'Yours' : slot === 'waiting' ? 'Waiting' : 'More waiting' }}
                        </li>
                      }
                    </ol>
                  </div>
                }
                @if (ticks().length > 0) {
                  <div>
                    <div
                      class="jobmeter"
                      [class.is-done]="view() === 'ready'"
                      [class.is-waiting]="view() === 'waiting'"
                      role="progressbar"
                      aria-labelledby="job-h"
                      aria-valuemin="0"
                      [attr.aria-valuemax]="meterTotal()"
                      [attr.aria-valuenow]="view() === 'waiting' ? 0 : job.done"
                      [attr.aria-valuetext]="view() === 'waiting' ? 'Waiting, ' + placeNumber() + placeSuffix() + ' in line' : job.done + ' of ' + job.total + ' systems'"
                      [style.--ticks]="ticks().length"
                    >
                      @for (tick of ticks(); track $index) {
                        <i [class.on]="tick === 'on'" [class.now]="tick === 'now'"></i>
                      }
                    </div>
                    <div class="jobmeter__k" aria-hidden="true">
                      <span>{{ job.chosenCount !== null ? 'Your selection' : job.includeArchived ? 'Every system' : 'Active systems' }}</span><span>{{ meterTotal() }} in all</span>
                    </div>
                  </div>
                }
                @if (view() === 'ready') {
                  <ul class="zip" aria-label="In the .zip">
                    <li><span class="ftype ftype--sm" aria-hidden="true">{{ job.format }}</span><span class="mono">{{ job.systemFiles }} system {{ job.systemFiles === 1 ? 'file' : 'files' }}</span><small>{{ label(job.format) }}</small></li>
                    <li><span class="ftype ftype--sm" aria-hidden="true">json</span><span class="mono">vitals-export.json</span><small>{{ size(job.jsonBytes) }}</small></li>
                    <li><span class="ftype ftype--sm" aria-hidden="true">txt</span><span class="mono">README.txt</span><small>{{ size(job.readmeBytes) }}</small></li>
                  </ul>
                } @else {
                  <p class="job__note">
                    <app-icon name="info" size="xs" />
                    <span>{{ view() === 'waiting' ? 'You can close this window. Your export keeps its place in line, and the Systems list shows when it’s ready.' : 'You can close this window. The export keeps running, and the Systems list shows when it’s ready.' }}</span>
                  </p>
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
          @if (view() === 'choose' || view() === 'ready') {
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
  protected readonly listRows = LIST_ROWS;
  protected readonly format = signal<ExportFormat>('html');
  protected readonly archived = signal(false);
  protected readonly starting = signal(false);
  protected readonly downloading = signal(false);
  protected readonly problem = signal<{ title: string; detail: string } | null>(null);
  protected readonly register = signal<Register | null>(null);

  /** What the dialog was opened for: the selected systems, every system, or the person's own job. */
  protected readonly mode = signal<'chosen' | 'every' | 'job'>('every');
  protected readonly chosen = signal<readonly ChosenSystem[]>([]);

  /** Whether the dialog shows the person's job (once asked for, opened on it, or "Show its progress"). */
  protected readonly following = signal(false);

  private release: (() => void) | null = null;

  /**
   * What the dialog shows: the choices; "you already have one" over the choices; the person's job waiting, running or
   * ready; or, opened on a job that has since stopped or gone, only its notice.
   */
  protected readonly view = computed<'choose' | 'already' | 'waiting' | 'running' | 'ready' | 'ended'>(() => {
    const job = this.bulk.job();
    if (this.following() && job && (isActive(job) || job.state === 'ready')) {
      return job.state as 'waiting' | 'running' | 'ready';
    }

    if (!this.following() && this.mode() === 'chosen' && isActive(job)) {
      return 'already';
    }

    return this.mode() === 'job' ? 'ended' : 'choose';
  });

  protected readonly title = computed(() => {
    const job = this.bulk.job();
    const count = this.following() && job ? job.chosenCount : this.mode() === 'chosen' ? this.chosen().length : this.mode() === 'every' ? null : (job?.chosenCount ?? null);
    return count === null ? 'Export all systems' : `Export ${systems(count)}`;
  });

  protected readonly chosenFormat = computed(() => BULK_FORMATS.find((f) => f.value === this.format())!);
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

    return this.following() && job?.state === 'failed' ? 'Start again' : this.following() && job?.state === 'removed' && job.removedBecause === 'expired' ? 'Start a new export' : 'Start export';
  });

  protected readonly alreadyText = computed(() => {
    const job = this.bulk.job();
    if (!job) {
      return '';
    }

    const which = job.chosenCount === null ? 'every system' : systems(job.chosenCount);
    const where = job.state === 'waiting' ? `is waiting, ${ordinal(job.placeInLine ?? 1)} in line` : `is at ${job.done} of ${job.total}`;
    const these = this.chosen().length === 1 ? 'this system' : `these ${systems(this.chosen().length)}`;
    return `Your export of ${which} ${where}. Each person has one bulk export at a time: export ${these} once it has finished.`;
  });

  /** The label's lines (the sample's renderBulkLabel). */
  protected readonly lines = computed<LabelLine[]>(() => (this.mode() === 'chosen' ? this.chosenLines() : this.everyLines()));

  protected readonly placeNumber = computed(() => this.bulk.job()?.placeInLine ?? 1);
  protected readonly placeSuffix = computed(() => ordinal(this.placeNumber()).slice(String(this.placeNumber()).length));

  protected readonly aheadText = computed(() => {
    const ahead = this.placeNumber() - 1;
    return ahead === 0 ? 'to start: it’s next' : ahead === 1 ? 'for the export ahead of yours' : `for ${ahead} exports ahead of yours`;
  });

  protected readonly startsText = computed(() => {
    const ahead = this.placeNumber() - 1;
    return ahead === 0 ? 'Yours starts in a moment.' : `Yours starts on its own when ${ahead === 1 ? 'that one has' : 'they’ve'} finished.`;
  });

  /** The line as the plate draws it: the running export, the waiting ones ahead (a few, then how many more), and yours. */
  protected readonly line = computed<string[]>(() => {
    const ahead = this.placeNumber() - 1;
    if (ahead === 0) {
      return ['yours'];
    }

    const waiting = ahead - 1;
    const shown = Array.from({ length: Math.min(waiting, LINE_SLOTS) }, () => 'waiting');
    return ['running', ...shown, ...(waiting > LINE_SLOTS ? [`+${waiting - LINE_SLOTS}`] : []), 'yours'];
  });

  /** How many systems the job holds: its total once it runs, the chosen count while it waits. */
  protected readonly meterTotal = computed(() => {
    const job = this.bulk.job();
    return job ? job.total || job.chosenCount || 0 : 0;
  });

  /** The plate's ticks: one a system (shared out when there are more than MAX_TICKS), lit as they are done. */
  protected readonly ticks = computed<('on' | 'now' | 'off')[]>(() => {
    const job = this.bulk.job();
    const total = this.meterTotal();
    if (!job || total === 0) {
      return [];
    }

    const count = Math.max(1, Math.min(total, MAX_TICKS));
    if (job.state === 'waiting') {
      return Array.from({ length: count }, () => 'off');
    }

    const done = job.state === 'ready' ? count : Math.floor((job.done * count) / total);
    return Array.from({ length: count }, (_, i) => (i < done ? 'on' : i === done && job.state === 'running' ? 'now' : 'off'));
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => this.release?.());

    // While the dialog is open, a job that finishes or stops says so where the focus is: on its notice.
    let before = this.bulk.job();
    effect(() => {
      const job = this.bulk.job();
      if (this.release && this.following() && isActive(before) && job?.id === before!.id && (job.state === 'ready' || job.state === 'failed')) {
        this.focusNotice();
      }

      before = job;
    });
  }

  /**
   * Opens on a new bulk export: of the selected systems, or of every system (null; Administrators). An Administrator's
   * every-system dialog opens on their job when one waits, runs or is ready; a selection opens on its choices, and says
   * so when the person's own export is already under way.
   */
  async open(chosen: readonly ChosenSystem[] | null): Promise<void> {
    this.mode.set(chosen ? 'chosen' : 'every');
    this.chosen.set(chosen ?? []);
    this.following.set(chosen === null);
    await this.show(() => {
      if (chosen === null) {
        void this.readRegister();
      }
    });
  }

  /** Opens on the person's own job, from the Systems list's button. */
  async openJob(): Promise<void> {
    this.mode.set('job');
    this.chosen.set([]);
    this.following.set(true);
    await this.show(() => undefined);
  }

  /** "Show its progress": from "you already have one" to the person's own job. */
  protected showJob(): void {
    this.following.set(true);
    afterNextRender(() => this.closeButton().nativeElement.focus(), { injector: this.injector });
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.problem.set(null);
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

  private async show(more: () => void): Promise<void> {
    this.problem.set(null);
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
    more();
    try {
      await this.bulk.refresh();
    } catch (error) {
      this.problem.set({ title: 'Your last bulk export couldn’t be read.', detail: actionFailure(error, 'read bulk exports') });
    }

    // An Administrator's every-system dialog shows their job only while it is under way or its file waits.
    if (this.mode() === 'every') {
      const job = this.bulk.job();
      this.following.set(isActive(job) || job?.state === 'ready');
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

  private async start(): Promise<void> {
    this.problem.set(null);
    this.starting.set(true);
    try {
      const ids = this.mode() === 'chosen' ? this.chosen().map((s) => s.id) : null;
      const { active } = await this.bulk.start(this.format(), ids, this.archived());
      if (active && this.mode() === 'chosen') {
        this.following.set(false);
        this.focusNotice();
      } else {
        this.following.set(true);
        afterNextRender(() => this.closeButton().nativeElement.focus(), { injector: this.injector });
      }
    } catch (error) {
      this.problem.set({ title: 'The bulk export didn’t start.', detail: this.startFailure(error) });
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

  /** Why a request was refused: a chosen system gone (the API's words), a full line, or as for any action. */
  private startFailure(error: unknown): string {
    const field = validationErrors(error)?.['systemIds']?.[0];
    if (field) {
      return field;
    }

    if (error instanceof HttpErrorResponse && error.status === 503) {
      return (error.error as ProblemDetails | null)?.title ?? 'Too many bulk exports are waiting. Try again in a few minutes.';
    }

    return actionFailure(error, 'start a bulk export');
  }

  protected systemsText(n: number): string {
    return systems(n);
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

  private chosenLines(): LabelLine[] {
    const ext = this.format();
    const chosen = this.chosen();
    const files = chosen.map((s) => `${exportStem(s.name, '').slice(0, -1)}.${ext}`);
    const archived = chosen.filter((s) => s.isArchived).map((s) => s.name);
    const lines: LabelLine[] = [
      {
        title: `${chosen.length} system ${chosen.length === 1 ? 'file' : 'files'}`,
        detail: `${files.length <= 3 ? andList(files) : `${files.slice(0, 2).join(', ')} and ${files.length - 2} more`}, each with its components and knowledge entries`,
        on: true,
      },
      { title: 'vitals-export.json', detail: `${chosen.length === 1 ? 'This system' : `These ${systems(chosen.length)}`} in the vitals.export/v1 envelope, ready to import later`, on: true },
      { title: 'README.txt', detail: 'The systems you selected, when it was made and by whom', on: true },
    ];
    if (archived.length > 0) {
      lines.push({ title: 'Archived systems', detail: `${andList(archived)}, marked “Archived” in ${archived.length === 1 ? 'its title block' : 'their title blocks'}`, on: true });
    }

    lines.push({ title: 'Attachments, sensitive fields', detail: 'Left out of bulk exports', on: false });
    return lines;
  }

  private everyLines(): LabelLine[] {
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
  }

  /** "PeopleTrack", "PeopleTrack and Grants Tracker", "A, B, C and 2 more". */
  private names(register: Register): string {
    const shown = register.archivedNames.slice(0, 3);
    const more = register.archived - shown.length;
    if (more > 0) {
      return `${shown.join(', ')} and ${more} more`;
    }

    return andList(shown);
  }

  /** How many systems there are, the first two names, and the archived ones, for the every-system label. */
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

  /** The running job's Close, the finished file's Download, "Show its progress", or the chosen format. */
  private get defaultTarget(): HTMLElement | null {
    const dialog = this.dialog().nativeElement;
    switch (this.view()) {
      case 'ready':
        return dialog.querySelector<HTMLElement>('button[type="submit"]');
      case 'already':
        return dialog.querySelector<HTMLElement>('.notice__act button');
      case 'choose':
        return dialog.querySelector<HTMLElement>('input[name="bfmt"]:checked');
      default:
        return this.closeButton().nativeElement;
    }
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

/** How often a waiting or running bulk export is asked after, in milliseconds. */
export const BULK_POLL_MS = new InjectionToken<number>('BULK_POLL_MS', { factory: () => 1500 });

/** The longest wait between asks after failed ones (they back off, doubling, up to this). */
export const BULK_BACKOFF_MAX_MS = 30_000;

/** The most systems one bulk export of chosen systems can hold (BulkExportEndpoints.MaxSystems). */
export const MAX_CHOSEN = 1000;

/** A request: the person's new job, or their own one already waiting or running (a person has one at a time). */
export interface BulkStart {
  readonly job: BulkExport;
  readonly active: boolean;
}

/** Waiting or running: the one bulk export a person may have at a time. */
export function isActive(job: BulkExport | null | undefined): boolean {
  return job?.state === 'waiting' || job?.state === 'running';
}

/** "1st", "2nd", "3rd", "11th": a place in line. */
export function ordinal(n: number): string {
  const tens = n % 100;
  const units = n % 10;
  return `${n}${tens >= 11 && tens <= 13 ? 'th' : units === 1 ? 'st' : units === 2 ? 'nd' : units === 3 ? 'rd' : 'th'}`;
}

/** What a stopped bulk export's toast says, by why it stopped. */
export function stoppedText(job: BulkExport): string {
  return job.failedBecause === 'system' && job.current
    ? `Your bulk export stopped at ${job.current}. Start it again from the Systems list.`
    : job.failedBecause === 'size'
      ? `Your bulk export stopped at ${job.current}: its .zip grew too large. Export fewer systems at a time.`
      : job.failedBecause === 'storage'
      ? 'Your bulk export stopped: its .zip couldn’t be written. The error is in the log for Administrators.'
      : 'Your bulk export stopped before its first system. The error is in the log for Administrators.';
}

/**
 * Bulk export (sub-project 3 spec 3c, 9): the signed-in person's newest bulk export (`GET exports/bulk/latest`; each
 * person sees only their own), asking for one (`POST exports/bulk`, of chosen systems or, for Administrators, every
 * system), and its .zip (`GET exports/bulk/{id}/file`, sent once). While it waits its turn or runs it is asked after
 * every 1.5 seconds, so the Systems list's button and the dialog follow it; failed asks back off up to 30 seconds, a job
 * the server no longer knows (it restarted) is read again as the newest, and an answer older than the last one is
 * ignored. A ready file is read again when its day is up. When a job finishes or stops a toast says so, unless the
 * dialog is open and says so itself (`watch`). Signing out forgets it all.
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

  /** The person's newest bulk export, or null when they have had none (or it hasn't been read yet). */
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

  /** Reads the person's newest bulk export, and follows it while it waits or runs. */
  async refresh(): Promise<BulkExport | null> {
    const asked = ++this.asked;
    const { job } = await firstValueFrom(this.http.get<Schemas['LatestBulkExportResponse']>(`${apiBase}/exports/bulk/latest`));
    this.answer(asked, job ?? null);
    return job ?? null;
  }

  /**
   * Asks for a bulk export: of the chosen systems' ids, or of every system when there are none (Administrators). When
   * the person already has one waiting or running, that one comes back as active; when it finished in between, the
   * request is tried once more.
   */
  async start(format: ExportFormat, systemIds: readonly string[] | null, includeArchived = false): Promise<BulkStart> {
    const body = systemIds ? { format, systemIds } : { format, includeArchived };
    for (let attempt = 0; ; attempt++) {
      const asked = ++this.asked;
      try {
        const job = await firstValueFrom(this.http.post<BulkExport>(`${apiBase}/exports/bulk`, body));
        this.answer(asked, job);
        return { job, active: false };
      } catch (error) {
        if (!(error instanceof HttpErrorResponse && error.status === 409)) {
          throw error;
        }

        const mine = await this.refresh();
        if (mine && isActive(mine)) {
          return { job: mine, active: true };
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
    if (job && before?.id === job.id && isActive(before) && this.watchers === 0) {
      if (job.state === 'ready') {
        this.toasts.show(`Your bulk export is ready: ${job.fileName}. Download it from the Systems list.`);
      } else if (job.state === 'failed') {
        this.toasts.show(stoppedText(job));
      }
    }

    this.stopTimer();
    if (isActive(job)) {
      this.later(() => this.poll(job!.id), this.delay);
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

/* Chosen systems (3c-2): the selection as a manifest plate, and the line a waiting export stands in */
.chosen { border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); overflow: hidden; }
.chosen__strip { display: flex; justify-content: space-between; align-items: baseline; gap: var(--s-2) var(--s-4); padding: var(--s-1) var(--s-3); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); font: 600 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.chosen__strip h3 { font: inherit; }
.chosen__scroll { max-height: calc(var(--chosen-row) * 5.5); overflow-y: auto; }
.chosen__scroll:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
.chosen__list li { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-2) var(--s-3); align-items: center; min-height: var(--chosen-row); padding: var(--s-1) var(--s-3); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
.chosen__list li:last-child { border-bottom: 0; }
.mcls { display: inline-grid; place-items: center; width: calc(var(--s-5) + var(--s-0)); height: calc(var(--s-5) + var(--s-0)); background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1); font: 700 var(--fs-md)/1 var(--f-label); }
.mcls.hatch { background-color: var(--c-raised); color: var(--c-ink); border: var(--line) solid var(--c-steel); }
.chosen__name { font-weight: 600; overflow-wrap: anywhere; }
.chosen__foot { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-3); border-top: var(--line) solid var(--c-hairline); background: var(--c-panel); font-size: var(--fs-xs); color: var(--c-steel); }
.chosen__foot .ico { margin-top: var(--s-0); flex: none; }
.wait { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-3) var(--s-5); align-items: end; }
.queue { display: flex; align-items: flex-end; gap: var(--s-1); }
.queue li { display: flex; flex-direction: column; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.queue__slot { display: grid; place-items: center; width: var(--queue-slot-w); height: var(--queue-slot-h); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); color: var(--c-steel); font: 500 var(--fs-mono-sm)/1 var(--f-mono); text-transform: none; letter-spacing: 0; }
.queue li.is-running .queue__slot { background: var(--c-block); border-color: var(--c-block); color: var(--c-amber); }
.queue li.is-yours { color: var(--c-ink); }
.queue li.is-yours .queue__slot { border: var(--line-2) solid var(--c-amber-line); background: var(--c-amber-soft); color: var(--c-ink); }
.queue__arrow { align-self: center; margin-bottom: calc(var(--s-4) + var(--s-0)); color: var(--c-hairline-strong); }
.jobmeter.is-waiting i { background: transparent; box-shadow: inset 0 0 0 var(--line) var(--c-hairline-strong); }
@media (max-width: 700px) {
  .wait { grid-template-columns: minmax(0, 1fr); }
}
@media (forced-colors: active) {
  .jobchip.is-ready { border-bottom: var(--line) solid; }
  .jobmeter i { forced-color-adjust: none; background: Canvas; outline: var(--line) solid GrayText; }
  .jobmeter i.on, .jobmeter.is-done i { background: CanvasText; outline: 0; }
  .jobmeter i.now { background: Highlight; }
  .jobmeter.is-waiting i { outline: var(--line) dashed GrayText; }
  .queue__slot, .mcls { border: var(--line) solid; }
  .queue li.is-running .queue__slot { forced-color-adjust: none; background: CanvasText; color: Canvas; }
  .queue li.is-yours .queue__slot { forced-color-adjust: none; background: Canvas; border: var(--line-3) solid Highlight; color: CanvasText; }
}
@media (prefers-reduced-motion: reduce) {
  .jobmeter i.now { animation: none; }
}
~~~~

In `client/src/styles/tokens.css`, replace:

~~~~css
  --logo-slot-h: 56px;
}
~~~~

with:

~~~~css
  --logo-slot-h: 56px;
}

/* Sub-project 3c-2 sizes, from the updated samples (systems-list.html, export-dialog.html): the Systems list's ticks
   and tally, the dialog's list of chosen systems and the line a waiting bulk export stands in. */
:root {
  --pick-w: 48px;
  --pick-box: 18px;
  --tally-n: 30px;
  --chosen-row: 34px;
  --queue-slot-w: 52px;
  --queue-slot-h: 30px;
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
~~~~

Expected:

~~~~text
      Tests  658 passed (658)
All files pass linting.
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add client/src/app/systems/bulk-export-dialog.ts client/src/app/systems/bulk-export.service.ts client/src/styles/exports.css client/src/styles/tokens.css
git add client/src/app/systems/bulk-export-dialog.spec.ts client/src/app/systems/bulk-export.service.spec.ts client/src/app/systems/testing.ts
git commit -q -F - <<'EOF'
feat(client): the bulk export dialog for chosen systems and for every system: the selection, the line, the job plate and the finished .zip

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 5: Choosing systems on the Systems list

Decision 45. The updated sample's selection: a tick on each row beside the class spine (above the name's link, which
covers the rest of the row) and one for the page (on a phone, "Select the N on this page"); the tally bar with the count,
where the chosen systems are, "Select all N matching these filters" (the list read 200 at a time with the same
filters, at most 1,000), "Clear" and "Export N systems", which opens the dialog for exactly those systems; a live region
saying how many are selected. The page head gets Administrators' "Bulk export" and everyone else's "Your bulk export",
each with the job's chip.

**Files:**
- Modify: `client/src/app/systems/systems-list.html`, `client/src/app/systems/systems-list.spec.ts`, `client/src/app/systems/systems-list.ts`, `client/src/styles/register.css`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/systems/systems-list.spec.ts`, replace:

~~~~typescript
import { FILTER_DELAY_MS } from '../shared/debounced';
import { SystemsList } from './systems-list';

~~~~

with:

~~~~typescript
import { FILTER_DELAY_MS } from '../shared/debounced';
import { supportDialogs } from '../testing';
import { BULK_POLL_MS, BulkExports } from './bulk-export.service';
import { SystemsList } from './systems-list';
import { READY, WAITING, bulkJob } from './testing';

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
    const fixture = render();
    const page = await answer(fixture, [harbor]);
~~~~

with:

~~~~typescript
    const fixture = render();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: null });
    const page = await answer(fixture, [harbor]);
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

  describe('choosing systems for a bulk export', () => {
    const reader: MeResponse = { id: 'u-2', userName: 'pr', displayName: 'Priya Raman', roles: ['Reader'] };
    const tick = (page: HTMLElement, name: string) => page.querySelector<HTMLInputElement>(`input[aria-label="Select ${name}"]`)!;
    const pageTick = (page: HTMLElement) => page.querySelector<HTMLInputElement>('thead .tick')!;
    const bar = (page: HTMLElement) => page.querySelector('.selbar');
    const live = (page: HTMLElement) => words(page.querySelector('[aria-live="polite"]'));
    const ways = (page: HTMLElement) => [...page.querySelectorAll<HTMLButtonElement>('.selbar__ways button')];

    beforeEach(() => {
      supportDialogs();
      user.set(reader);
    });

    afterEach(() => user.set(null));

    async function shown(items: SystemListItem[], total = items.length) {
      const fixture = render();
      http.expectOne('/api/v1/exports/bulk/latest').flush({ job: null });
      const page = await answer(fixture, items, total);
      return { fixture, page };
    }

    it('ticks systems one by one or a page at a time, and says how many', async () => {
      const { fixture, page } = await shown([harbor, keystone, permits]);
      expect(bar(page)).toBeNull();
      expect(pageTick(page).getAttribute('aria-label')).toBe('Select the 3 systems on this page');

      tick(page, 'Harbor HR').click();
      await fixture.whenStable();

      expect(page.querySelector('.rrow.is-picked .rrow__name')?.textContent).toContain('Harbor HR');
      expect([pageTick(page).checked, pageTick(page).indeterminate]).toEqual([false, true]);
      expect(words(bar(page))).toBe('Selected 1 1 system selected All on this page Select all 3 systems Clear Export 1 system');
      expect(bar(page)?.getAttribute('aria-label')).toBe('Selected systems');
      expect(live(page)).toBe('1 system selected.');

      pageTick(page).click();
      await fixture.whenStable();

      expect([pageTick(page).checked, pageTick(page).indeterminate]).toEqual([true, false]);
      expect(page.querySelectorAll('.rrow.is-picked')).toHaveLength(3);
      expect(words(page.querySelector('.selbar__go'))).toBe('Export 3 systems');
      expect(live(page)).toBe('3 systems selected.');

      tick(page, 'Keystone Access').click();
      await fixture.whenStable();
      expect(words(page.querySelector('.tally'))).toBe('Selected 2');
    });

    it('keeps the choice across pages and filters, and selects every system that matches them', async () => {
      const { fixture, page } = await shown([harbor, keystone], 30);
      tick(page, 'Harbor HR').click();
      await fixture.whenStable();
      expect(words(ways(page)[0])).toBe('Select all 30 systems');

      page.querySelector<HTMLButtonElement>('[aria-label="Class A, 3 systems"]')!.click();
      TestBed.tick();
      listRequest().flush({ items: [keystone], total: 3, page: 1, pageSize: 25 });
      await fixture.whenStable();
      expect(words(page.querySelector('.selbar__txt'))).toBe('1 system selected On other pages or filtered out');
      expect(words(ways(page)[0])).toBe('Select all 3 matching these filters');

      ways(page)[0]!.click();
      const all = http.expectOne((r) => r.url === '/api/v1/systems' && r.params.get('pageSize') === '200');
      expect([all.request.params.get('class'), all.request.params.get('page'), all.request.params.get('archived')]).toEqual(['A', '1', 'false']);
      all.flush({ items: [keystone, permits, system('Courtroom Recording')], total: 3, page: 1, pageSize: 200 });
      await vi.waitFor(() => expect(live(page)).toBe('All 3 matching systems selected: 4 systems in all.'));
      await fixture.whenStable();

      expect(words(page.querySelector('.tally'))).toBe('Selected 4');
      expect(ways(page).map((b) => words(b))).toEqual(['Clear']);
      expect(words(page.querySelector('.selbar__txt'))).toBe('4 systems selected 1 on this page, 3 on other pages or filtered out');
    });

    it('can’t select more than a bulk export holds', async () => {
      const { fixture, page } = await shown([harbor, keystone], 1200);
      tick(page, 'Harbor HR').click();
      await fixture.whenStable();

      expect(words(page.querySelector('.selbar__note'))).toBe('A bulk export holds at most 1,000 systems: narrow the filters to select them all.');
      fixture.componentInstance['picked'].set(new Map(Array.from({ length: 1000 }, (_, i) => [`id-${i}`, { id: `id-${i}`, name: `System ${i}`, classCode: 'A', isArchived: false }])));
      await fixture.whenStable();

      tick(page, 'Keystone Access').click();
      await fixture.whenStable();

      expect(tick(page, 'Keystone Access').checked).toBe(false);
      expect(show).toHaveBeenCalledWith('A bulk export holds at most 1,000 systems.');
    });

    it('clears the choice and puts the focus back on the page’s tick', async () => {
      const { fixture, page } = await shown([harbor, keystone]);
      pageTick(page).click();
      await fixture.whenStable();

      ways(page).find((b) => words(b) === 'Clear')!.click();
      await fixture.whenStable();

      expect(bar(page)).toBeNull();
      expect(page.querySelectorAll('.rrow.is-picked')).toHaveLength(0);
      expect(live(page)).toBe('Selection cleared. No systems selected.');
      expect(document.activeElement).toBe(pageTick(page));
    });

    it('opens “Export N systems” for exactly the chosen systems', async () => {
      const { fixture, page } = await shown([harbor, keystone, permits]);
      tick(page, 'Permit Portal').click();
      tick(page, 'Harbor HR').click();
      await fixture.whenStable();

      page.querySelector<HTMLButtonElement>('.selbar__go')!.click();
      http.expectOne('/api/v1/exports/bulk/latest').flush({ job: null });
      await fixture.whenStable();

      expect(page.querySelector<HTMLDialogElement>('app-bulk-export-dialog dialog')?.open).toBe(true);
      expect(words(page.querySelector('#bk-title'))).toBe('Export 2 systems');
      expect([...page.querySelectorAll('.chosen__name')].map((n) => n.textContent)).toEqual(['Permit Portal', 'Harbor HR']);
    });

    it('shows a reader’s own bulk export on a button while it waits, runs or waits to be downloaded', async () => {
      const button = (page: HTMLElement) => [...page.querySelectorAll('.page-head button')].find((b) => words(b).startsWith('Your bulk export'));
      const fixture = render();
      http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob(WAITING) });
      const page = await answer(fixture, [harbor]);

      expect(words(button(page))).toBe('Your bulk export Waiting · 3rd , waiting, 3rd in line');
      expect(button(page)?.getAttribute('aria-haspopup')).toBe('dialog');

      TestBed.inject(BulkExports)['latest'].set(bulkJob({ ...WAITING, state: 'running', total: 3, done: 1 }));
      await fixture.whenStable();
      expect(words(button(page))).toBe('Your bulk export 1/3 , running: 1 of 3 systems');

      TestBed.inject(BulkExports)['latest'].set(bulkJob({ ...READY, state: 'removed', removedBecause: 'downloaded' }));
      await fixture.whenStable();
      expect(button(page)).toBeUndefined();
    });
  });

  it('offers “Bulk export” of every system to Administrators, with how their newest one is going', async () => {
    const bulkButton = (page: HTMLElement) => [...page.querySelectorAll('.page-head button')].find((b) => words(b).startsWith('Bulk export'));
    user.set({ id: 'u-3', userName: 'admin', displayName: 'Marcus Lee', roles: ['Reader', 'Editor', 'Administrator'] });
    const fixture = render();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob() });
    const page = await answer(fixture, [harbor]);

    expect(words(bulkButton(page))).toBe('Bulk export 7/12 , running: 7 of 12 systems');
    expect(bulkButton(page)?.getAttribute('aria-haspopup')).toBe('dialog');
    expect([...page.querySelectorAll('.page-head button')].some((b) => words(b).startsWith('Your bulk export'))).toBe(false);

    TestBed.inject(BulkExports)['latest'].set(bulkJob(READY));
    await fixture.whenStable();
    expect(words(bulkButton(page))).toBe('Bulk export , Ready');
    expect(page.querySelector('.jobchip')?.classList.contains('is-ready')).toBe(true);

    user.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
    await fixture.whenStable();
    expect(bulkButton(page)).toBeUndefined();
    user.set(null);
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/systems/systems-list.spec.ts 2>&1 | grep -oE "TS[0-9]+: [^\[]+|Tests +[0-9]+ (failed|passed).*" | sort -u | head -4)
~~~~

Expected:

~~~~text
TS7053: Element implicitly has an 'any' type because expression of type '"picked"' can't be used to index type 'SystemsList'.
~~~~

- [ ] **Step 3: The ticks, the tally bar and the buttons**

In `client/src/app/systems/systems-list.html`, replace:

~~~~html
    </div>
    @if (canEdit()) {
      <div class="actions"><button class="btn btn--primary" type="button" (click)="create.open()"><app-icon name="plus" />New system</button></div>
    }
  </div>
  <app-create-dialog #create kind="system" />

  <section class="reg sreg" aria-labelledby="reg-title">
    <div class="reg__strip" aria-hidden="true">
~~~~

with:

~~~~html
    </div>
    @if (canEdit() || isAdmin() || myJob()) {
      <div class="actions">
        @if (isAdmin()) {
          <button class="btn" type="button" aria-haspopup="dialog" (click)="openBulk()">
            <app-icon name="zip" />Bulk export
            @if (myJob(); as job) {
              <ng-container *ngTemplateOutlet="chip; context: { $implicit: job }" />
            }
          </button>
        } @else if (myJob(); as job) {
          <button class="btn" type="button" aria-haspopup="dialog" (click)="openMine()">
            <app-icon name="zip" />Your bulk export
            <ng-container *ngTemplateOutlet="chip; context: { $implicit: job }" />
          </button>
        }
        @if (canEdit()) {
          <button class="btn btn--primary" type="button" (click)="create.open()"><app-icon name="plus" />New system</button>
        }
      </div>
    }
  </div>
  <ng-template #chip let-job>
    @if (job.state === 'running') {
      <span class="jobchip"><span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span aria-hidden="true">{{ job.done }}/{{ job.total }}</span><span class="sr-only">, running: {{ job.done }} of {{ job.total }} systems</span></span>
    } @else if (job.state === 'waiting') {
      <span class="jobchip"><span aria-hidden="true">Waiting · {{ place(job) }}</span><span class="sr-only">, waiting, {{ place(job) }} in line</span></span>
    } @else {
      <span class="jobchip is-ready"><span class="sr-only">, </span>Ready</span>
    }
  </ng-template>
  <app-create-dialog #create kind="system" />

  <section class="reg sreg" [class.has-selbar]="pickedCount() > 0" aria-labelledby="reg-title">
    <div class="reg__strip" aria-hidden="true">
~~~~

and replace:

~~~~html
    <div class="reg__status">
      <p role="status">
~~~~

with:

~~~~html
    <div class="reg__status">
      @if (rows().length > 0) {
        <label class="selall">
          <input #pageTickPhone class="tick" type="checkbox" [checked]="pageState() === 'all'" [indeterminate]="pageState() === 'some'" (change)="togglePage($event)" />
          <span>Select the {{ rows().length }} on this page</span>
        </label>
      }
      <p role="status">
~~~~

and replace:

~~~~html
      }
    </div>

    @if (failure(); as failure) {
~~~~

with:

~~~~html
      }
    </div>

    @if (pickedCount() > 0) {
      <div class="selbar" role="region" aria-label="Selected systems">
        <span class="tally" aria-hidden="true"><span class="tally__k">Selected</span><span class="tally__n">{{ pickedCount() }}</span></span>
        <p class="selbar__txt"><strong>{{ systemsText(pickedCount()) }} selected</strong><span>{{ pickedWhere() }}</span></p>
        <div class="selbar__ways">
          @if (!allMatching() && (shown()?.total ?? 0) > 0) {
            @if ((shown()?.total ?? 0) > maxChosen) {
              <span class="selbar__note">A bulk export holds at most {{ maxChosen.toLocaleString('en-US') }} systems: narrow the filters to select them all.</span>
            } @else {
              <button class="linkbtn" type="button" [attr.aria-disabled]="selecting() ? 'true' : null" (click)="selectMatching()">{{ selecting() ? 'Selecting…' : selectAllText() }}</button>
            }
            <span class="sep" aria-hidden="true"></span>
          }
          <button class="linkbtn" type="button" (click)="clearSelection()">Clear</button>
        </div>
        <button class="btn btn--primary selbar__go" type="button" aria-haspopup="dialog" (click)="exportChosen()"><app-icon name="zip" />Export {{ systemsText(pickedCount()) }}</button>
      </div>
    }
    <p class="sr-only" aria-live="polite">{{ said() }}</p>

    @if (failure(); as failure) {
~~~~

and replace:

~~~~html
        <caption class="sr-only">Systems, sorted by name</caption>
        <colgroup><col class="c-cls" /><col /><col class="c-type col-type" /><col class="c-owner" /><col class="c-rev" /><col class="c-exp" /></colgroup>
        <thead>
          <tr>
            <th scope="col" class="th-cls">Class</th>
            <th scope="col">System</th>
~~~~

with:

~~~~html
        <caption class="sr-only">Systems, sorted by name</caption>
        <colgroup><col class="c-cls" /><col class="c-pick" /><col /><col class="c-type col-type" /><col class="c-owner" /><col class="c-rev" /><col class="c-exp" /></colgroup>
        <thead>
          <tr>
            <th scope="col" class="th-cls">Class</th>
            <td class="pick">
              @if (rows().length > 0) {
                <label class="pick__hit">
                  <input #pageTick class="tick" type="checkbox" [checked]="pageState() === 'all'" [indeterminate]="pageState() === 'some'" [attr.aria-label]="'Select the ' + systemsText(rows().length) + ' on this page'" (change)="togglePage($event)" />
                </label>
              }
            </td>
            <th scope="col">System</th>
~~~~

and replace:

~~~~html
                <td class="spine"><span class="skel"></span></td>
                <td><span class="skel" [style.width]="width"></span><span class="skel skel--sm" style="width: 80%"></span></td>
~~~~

with:

~~~~html
                <td class="spine"><span class="skel"></span></td>
                <td class="pick"></td>
                <td><span class="skel" [style.width]="width"></span><span class="skel skel--sm" style="width: 80%"></span></td>
~~~~

and replace:

~~~~html
          @for (row of rows(); track row.system.id) {
            <tr class="rrow">
              <td class="spine" [class.hatch]="row.system.isArchived">
~~~~

with:

~~~~html
          @for (row of rows(); track row.system.id) {
            <tr class="rrow" [class.is-picked]="picked().has(row.system.id)">
              <td class="spine" [class.hatch]="row.system.isArchived">
~~~~

and replace:

~~~~html
                <span class="sr-only">Class {{ row.system.classCode }}{{ row.system.isArchived ? ', archived' : '' }}</span>
              </td>
~~~~

with:

~~~~html
                <span class="sr-only">Class {{ row.system.classCode }}{{ row.system.isArchived ? ', archived' : '' }}</span>
              </td>
              <td class="pick">
                <label class="pick__hit"><input class="tick" type="checkbox" [checked]="picked().has(row.system.id)" [attr.aria-label]="'Select ' + row.system.name" (change)="toggle(row.system, $event)" /></label>
              </td>
~~~~

and replace:

~~~~html
  </section>
</section>
~~~~

with:

~~~~html
  </section>
  <app-bulk-export-dialog />
</section>
~~~~

In `client/src/app/systems/systems-list.ts`, replace:

~~~~typescript
import { HttpClient, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { forkJoin, map } from 'rxjs';
import { apiBase, type SystemListItem, type SystemListPage } from '../api/types';
~~~~

with:

~~~~typescript
import { NgTemplateOutlet } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, type ElementRef, computed, effect, inject, linkedSignal, signal, untracked, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom, forkJoin, map } from 'rxjs';
import { apiBase, type SystemListItem, type SystemListPage } from '../api/types';
~~~~

and replace:

~~~~typescript
import { ToastService } from '../shared/toast.service';

~~~~

with:

~~~~typescript
import { ToastService } from '../shared/toast.service';
import { BulkExportDialog, type ChosenSystem } from './bulk-export-dialog';
import { BulkExports, MAX_CHOSEN, isActive, ordinal } from './bulk-export.service';

/** The largest page the API lists, for selecting every system that matches the filters. */
const PAGE_MAX = 200;

/** "1 system", "3 systems". */
function systems(n: number): string {
  return n === 1 ? '1 system' : `${n.toLocaleString('en-US')} systems`;
}

~~~~

and replace:

~~~~typescript
 * its class letter on a dark spine, its review state and how many certificates and secrets expire within 30 days, and
 * a pager whose page size is remembered in the user's preferences.
 */
@Component({
  selector: 'app-systems-list',
  imports: [CreateDialog, Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

with:

~~~~typescript
 * its class letter on a dark spine, its review state and how many certificates and secrets expire within 30 days, and
 * a pager whose page size is remembered in the user's preferences. A tick on each row (and one for the page) chooses
 * systems for a bulk export (sub-project 3 spec 9): the tally bar says how many, selects every system that matches the
 * filters, clears the choice, and opens "Export N systems". The choice stays across pages and filters until it is
 * cleared. Administrators also export every system (Bulk export); everyone else's button shows their own bulk export
 * while it waits, runs or waits to be downloaded.
 */
@Component({
  selector: 'app-systems-list',
  imports: [BulkExportDialog, CreateDialog, Icon, NgTemplateOutlet, Pager, RouterLink],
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

  /** Administrators export every system at once (Bulk export); everyone exports the systems they choose. */
  protected readonly isAdmin = computed(() => (this.auth.user()?.roles ?? []).includes('Administrator'));
  protected readonly bulk = inject(BulkExports);
  private readonly bulkDialog = viewChild(BulkExportDialog);
  private readonly pageTick = viewChild<ElementRef<HTMLInputElement>>('pageTick');
  private readonly pageTickPhone = viewChild<ElementRef<HTMLInputElement>>('pageTickPhone');

  /** The person's bulk export, shown on their button while it waits, runs or its file waits. */
  protected readonly myJob = computed(() => {
    const job = this.bulk.job();
    return isActive(job) || job?.state === 'ready' ? job : null;
  });

  /** The systems chosen for a bulk export, by id, in the order they were ticked. */
  protected readonly picked = signal<ReadonlyMap<string, ChosenSystem>>(new Map());
  protected readonly selecting = signal(false);
  protected readonly maxChosen = MAX_CHOSEN;

  /** What the live region last said about the choice. */
  protected readonly said = signal('');

  /** The filters every matching system was selected for, and those systems, so the bar knows they still are. */
  private readonly matched = signal<{ readonly key: string; readonly ids: readonly string[] } | null>(null);
  protected readonly type = signal('');
~~~~

and replace:

~~~~typescript
    url: `${apiBase}/systems`,
    params: {
      page: this.page(),
      pageSize: this.pageSize(),
      archived: this.archived(),
      ...(this.settledQuery().trim() ? { q: this.settledQuery().trim() } : {}),
      ...(this.type() ? { type: this.type() } : {}),
      ...(this.systemClass() ? { class: this.systemClass()! } : {}),
      ...(this.settledOwner().trim() ? { owner: this.settledOwner().trim() } : {}),
    },
  }));
~~~~

with:

~~~~typescript
    url: `${apiBase}/systems`,
    params: { page: this.page(), pageSize: this.pageSize(), ...this.listParams() },
  }));
~~~~

and replace:

~~~~typescript
  constructor() {
    // The pager doesn't keep the page in range when the total shrinks (records archived or deleted meanwhile).
~~~~

with:

~~~~typescript
  constructor() {
    // The person's own bulk export shows on the page's button.
    if (this.auth.user()) {
      this.bulk.refresh().catch(() => undefined);
    }

    // The pager doesn't keep the page in range when the total shrinks (records archived or deleted meanwhile).
~~~~

and replace:

~~~~typescript

  protected setQuery(event: Event): void {
~~~~

with:

~~~~typescript

  /** The filters as the list asked for them: a selection of every match belongs to them. */
  private readonly filterKey = computed(() =>
    JSON.stringify([this.settledQuery().trim(), this.type(), this.systemClass(), this.settledOwner().trim(), this.archived()]),
  );

  protected readonly pickedCount = computed(() => this.picked().size);
  protected readonly pickedOnPage = computed(() => this.rows().filter((row) => this.picked().has(row.system.id)).length);
  protected readonly pageState = computed<'all' | 'some' | 'none'>(() => {
    const on = this.pickedOnPage();
    return on === 0 ? 'none' : on === this.rows().length ? 'all' : 'some';
  });

  /** Whether every system that matches the filters is chosen. */
  protected readonly allMatching = computed(() => {
    const total = this.shown()?.total ?? 0;
    const picked = this.picked();
    if (total === 0) {
      return false;
    }

    if (total <= this.rows().length) {
      return this.pageState() === 'all';
    }

    const matched = this.matched();
    return matched !== null && matched.key === this.filterKey() && matched.ids.length === total && matched.ids.every((id) => picked.has(id));
  });

  /** "Select all 11 matching these filters", "Select all 12 systems", "Select all 1 archived system". */
  protected readonly selectAllText = computed(() => {
    const total = this.shown()?.total ?? 0;
    const narrowed = this.query().trim() || this.type() || this.systemClass() || this.owner().trim();
    return narrowed
      ? `Select all ${total.toLocaleString('en-US')} matching these filters`
      : `Select all ${this.archived() ? `${total.toLocaleString('en-US')} archived ${total === 1 ? 'system' : 'systems'}` : systems(total)}`;
  });

  protected readonly pickedWhere = computed(() => {
    const away = this.pickedCount() - this.pickedOnPage();
    if (this.allMatching() && this.filtered() && away === 0 && this.pickedCount() === this.shown()?.total) {
      return 'Every system that matches these filters';
    }

    return away === 0 ? 'All on this page' : this.pickedOnPage() > 0 ? `${this.pickedOnPage()} on this page, ${away} on other pages or filtered out` : 'On other pages or filtered out';
  });

  protected systemsText(n: number): string {
    return systems(n);
  }

  protected place(job: { placeInLine: number | null }): string {
    return ordinal(job.placeInLine ?? 1);
  }

  /** A row's tick. */
  protected toggle(system: SystemListItem, event: Event): void {
    const on = (event.target as HTMLInputElement).checked;
    this.pick([system], on, event.target as HTMLInputElement);
  }

  /** The page's tick: every system on the page, or none of them. */
  protected togglePage(event: Event): void {
    this.pick(
      this.rows().map((row) => row.system),
      (event.target as HTMLInputElement).checked,
      event.target as HTMLInputElement,
    );
  }

  /** Selects every system that matches the filters (at most MAX_CHOSEN), a page of the list at a time. */
  protected async selectMatching(): Promise<void> {
    const total = this.shown()?.total ?? 0;
    if (this.selecting() || total === 0 || total > MAX_CHOSEN) {
      return;
    }

    this.selecting.set(true);
    const key = this.filterKey();
    try {
      const pages = await Promise.all(
        Array.from({ length: Math.ceil(total / PAGE_MAX) }, (_, i) =>
          firstValueFrom(this.http.get<SystemListPage>(`${apiBase}/systems`, { params: { ...this.listParams(), page: i + 1, pageSize: PAGE_MAX } })),
        ),
      );
      const found = pages.flatMap((page) => page.items);
      const next = new Map(this.picked());
      for (const system of found) {
        if (next.size >= MAX_CHOSEN && !next.has(system.id)) {
          break;
        }

        next.set(system.id, this.chosen(system));
      }

      this.picked.set(next);
      this.matched.set({ key, ids: found.map((s) => s.id) });
      this.said.set(`All ${systems(found.length).replace(' system', ' matching system')} selected: ${systems(next.size)} in all.`);
    } catch (error) {
      this.toasts.show(`The matching systems weren’t selected. ${loadFailure(error)}`);
    } finally {
      this.selecting.set(false);
    }
  }

  protected clearSelection(): void {
    this.picked.set(new Map());
    this.matched.set(null);
    this.said.set('Selection cleared. No systems selected.');
    const phone = this.pageTickPhone()?.nativeElement;
    (phone && phone.offsetParent !== null ? phone : this.pageTick()?.nativeElement)?.focus();
  }

  protected exportChosen(): void {
    void this.bulkDialog()?.open([...this.picked().values()]);
  }

  protected openBulk(): void {
    void this.bulkDialog()?.open(null);
  }

  protected openMine(): void {
    void this.bulkDialog()?.openJob();
  }

  private pick(chosen: readonly SystemListItem[], on: boolean, box: HTMLInputElement): void {
    const next = new Map(this.picked());
    let refused = false;
    for (const system of chosen) {
      if (!on) {
        next.delete(system.id);
      } else if (next.size < MAX_CHOSEN || next.has(system.id)) {
        next.set(system.id, this.chosen(system));
      } else {
        refused = true;
      }
    }

    this.picked.set(next);
    if (refused) {
      box.checked = chosen.every((system) => next.has(system.id));
      this.toasts.show(`A bulk export holds at most ${MAX_CHOSEN.toLocaleString('en-US')} systems.`);
    }

    this.said.set(next.size === 0 ? 'No systems selected.' : `${systems(next.size)} selected.`);
  }

  private chosen(system: SystemListItem): ChosenSystem {
    return { id: system.id, name: system.name, classCode: system.classCode, isArchived: system.isArchived };
  }

  protected setQuery(event: Event): void {
~~~~

and replace:

~~~~typescript
    return count === undefined ? `Class ${code}` : `Class ${code}, ${count === 0 ? 'no systems' : count === 1 ? '1 system' : `${count} systems`}`;
  }
~~~~

with:

~~~~typescript
    return count === undefined ? `Class ${code}` : `Class ${code}, ${count === 0 ? 'no systems' : count === 1 ? '1 system' : `${count} systems`}`;
  }

  /** The filters as the API takes them. */
  private listParams(): Record<string, string | boolean> {
    return {
      archived: this.archived(),
      ...(this.settledQuery().trim() ? { q: this.settledQuery().trim() } : {}),
      ...(this.type() ? { type: this.type() } : {}),
      ...(this.systemClass() ? { class: this.systemClass()! } : {}),
      ...(this.settledOwner().trim() ? { owner: this.settledOwner().trim() } : {}),
    };
  }
~~~~

In `client/src/styles/register.css`, replace:

~~~~css

.kreg .reg__filters { grid-template-columns: minmax(0, 1fr); }
~~~~

with:

~~~~css

/* ---------------------------------------------------------------------
   CHOOSING SYSTEMS (3c-2; the updated sample systems-list.html): a tick column beside the class spine, and the tally
   bar (an ink key block, the count, the ways to widen or clear the choice, and "Export N systems"). Ticked rows are
   washed blue; a tick is an ink square with an amber check, like a switch that is on. On a phone the bar docks to the
   bottom of the screen.
   --------------------------------------------------------------------- */
.rtab col.c-pick { width: var(--pick-w); }
/* Above the name's link, which covers the rest of the row */
.rtab .pick { position: relative; z-index: 1; padding: 0 !important; text-align: center !important; }
.rtab thead td { background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
.pick__hit { display: grid; place-items: center; width: 100%; min-height: var(--control-h-lg); cursor: pointer; }
.tick {
  appearance: none; margin: 0; flex: none; cursor: pointer; display: inline-grid; place-items: center;
  width: var(--pick-box); height: var(--pick-box); background: var(--c-raised);
  border: var(--line) solid var(--c-steel); border-radius: var(--r-1);
  transition: background var(--dur) var(--ease), border-color var(--dur) var(--ease);
}
.tick:hover { border-color: var(--c-ink); }
.tick::after { content: ""; display: block; }
.tick:checked, .tick:indeterminate { background: var(--c-block); border-color: var(--c-block); }
.tick:checked::after {
  width: calc(var(--pick-box) * 0.28); height: calc(var(--pick-box) * 0.55); margin-top: calc(var(--pick-box) * -0.1);
  border: solid var(--c-amber); border-width: 0 var(--line-2) var(--line-2) 0; transform: rotate(45deg);
}
.tick:indeterminate::after { width: calc(var(--pick-box) * 0.5); height: var(--line-2); background: var(--c-amber); }
.tick:focus-visible { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--line-2); }
.rrow.is-picked > :not(.spine), .rrow.is-picked:hover > :not(.spine) { background: var(--c-link-soft); }
.rrow.is-picked .spine { box-shadow: inset var(--s-1) 0 0 var(--c-amber); }
.selall { display: none; align-items: center; gap: var(--s-2); font-size: var(--fs-sm); color: var(--c-ink); cursor: pointer; }
.selbar {
  position: sticky; top: var(--topbar-h); z-index: 5;
  display: flex; align-items: center; gap: var(--s-2) var(--s-4); flex-wrap: wrap;
  padding: var(--s-2) var(--s-4); background: var(--c-panel);
  border-bottom: var(--line-2) solid var(--c-plate-edge); box-shadow: 0 var(--line) 0 var(--c-hairline);
  animation: selbar-in var(--dur-slow) var(--ease);
}
@keyframes selbar-in { from { opacity: 0; transform: translateY(calc(-1 * var(--s-1))); } to { opacity: 1; transform: none; } }
.tally { display: inline-flex; align-items: stretch; flex: none; border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-1); overflow: hidden; background: var(--c-raised); }
.tally__k { display: flex; align-items: center; padding: 0 var(--s-2); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
.tally__n { padding: var(--s-0) var(--s-3); min-width: var(--s-8); text-align: center; font: 700 var(--tally-n)/1 var(--f-label); font-variant-numeric: tabular-nums; }
.selbar__txt { display: flex; flex-direction: column; gap: var(--s-0); min-width: 0; font-size: var(--fs-sm); color: var(--c-steel); }
.selbar__txt strong { font-size: var(--fs-md); color: var(--c-ink); font-weight: 600; }
.selbar__ways { display: flex; align-items: center; gap: var(--s-1) var(--s-4); flex-wrap: wrap; font-size: var(--fs-sm); }
.selbar__ways .sep { width: var(--line); height: var(--s-4); background: var(--c-hairline-strong); }
.selbar__ways .linkbtn[aria-disabled="true"] { color: var(--c-steel); cursor: progress; }
.selbar__note { color: var(--c-steel); }
.selbar__go { margin-left: auto; }
@media (max-width: 900px) {
  .selbar { top: 0; }
}
@media (max-width: 700px) {
  .rtab col.c-pick { width: 0; }
  .rtab thead .pick { display: none; }
  .rrow { grid-template-columns: var(--spine-w-sm) var(--pick-w) minmax(0, 1fr) minmax(0, 1fr); }
  .rrow > .pick { grid-column: 2; grid-row: 1 / span 3; display: flex !important; align-items: flex-start; padding: var(--s-2) 0 0 !important; }
  .rrow__name { grid-column: 3 / 5; padding-left: 0 !important; }
  .rtab .col-type { grid-column: 3; padding-left: 0 !important; }
  .rrow .col-owner { grid-column: 4; }
  .rrow .col-rev { grid-column: 3; padding-left: 0 !important; }
  .rrow .col-exp { grid-column: 4; }
  .selall { display: inline-flex; }
  .selbar {
    position: fixed; top: auto; left: 0; right: 0; bottom: 0; z-index: 30;
    display: grid; grid-template-columns: auto minmax(0, 1fr); grid-template-areas: "tally go" "ways ways";
    padding: var(--s-2) var(--s-3); gap: var(--s-2) var(--s-3);
    border-top: var(--line-2) solid var(--c-plate-edge); border-bottom: 0; box-shadow: var(--sh-pop);
  }
  .tally { grid-area: tally; }
  .selbar__txt { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
  .selbar__go { grid-area: go; justify-self: end; }
  .selbar__ways { grid-area: ways; padding-top: var(--s-1); border-top: var(--line) solid var(--c-hairline); }
  .sreg.has-selbar { margin-bottom: calc(var(--s-9) * 2); }
}
@media (forced-colors: active) {
  .tick { forced-color-adjust: none; background: Canvas; border-color: CanvasText; }
  .tick:checked, .tick:indeterminate { background: Highlight; border-color: Highlight; }
  .tick:checked::after { border-color: HighlightText; }
  .tick:indeterminate::after { background: HighlightText; }
  .rrow.is-picked > :not(.spine) { outline: var(--line) solid Highlight; outline-offset: calc(-1 * var(--line)); }
  .tally__k { border-right: var(--line) solid; }
  .selbar { border: var(--line-2) solid; }
}
@media (prefers-reduced-motion: reduce) {
  .selbar { animation: none; }
}

.kreg .reg__filters { grid-template-columns: minmax(0, 1fr); }
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
~~~~

Expected:

~~~~text
      Tests  665 passed (665)
All files pass linting.
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add client/src/app/systems/systems-list.html client/src/app/systems/systems-list.ts client/src/styles/register.css
git add client/src/app/systems/systems-list.spec.ts
git commit -q -F - <<'EOF'
feat(client): choose systems on the Systems list (ticks, select all matching, the tally bar) and export them; the bulk export buttons

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 6: Playwright: a Reader exports two ticked systems, an Administrator every system

Spec 3 §6 and §9: bulk export end to end. The development administrator makes a Reader account through the API; the
Reader ticks Harbor HR and SQLCLUS01, exports them as Markdown, waits for the file, downloads it and reads the .zip
(with a small reader of its own, from the central directory): the two files, the envelopes and the README that lists
them, no folders and no secret value anywhere; then the button that followed the job is gone. An Administrator exports
every system, archived ones too. The axe tests check the tally bar, the dialog as it opens and once a JSON export has
finished, in light and dark, then download it, so the specs that follow find no file waiting. The keyboard-order test
of the Systems list now meets the page's tick and a row's tick before the first system's link.

**Files:**
- Create: `client/e2e/bulk.spec.ts`
- Modify: `client/e2e/accessibility.spec.ts`

- [ ] **Step 1: The test**

Create `client/e2e/bulk.spec.ts`:

~~~~typescript
import { readFileSync } from 'node:fs';
import { inflateRawSync } from 'node:zlib';
import { type Locator, type Page, expect, test } from '@playwright/test';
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

/** A new Reader account, made by the signed-in Administrator through the API, as the admin area will. */
async function newReader(page: Page): Promise<{ userName: string; password: string }> {
  const reader = { userName: `reader-${Date.now()}`, password: 'Reader-Password-1' };
  const status = await page.evaluate(async ({ userName, password }) => {
    const xsrf = decodeURIComponent(document.cookie.split('; ').find((c) => c.startsWith('XSRF-TOKEN='))?.split('=')[1] ?? '');
    const response = await fetch('/api/v1/users', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': xsrf },
      body: JSON.stringify({ userName, displayName: 'Rita Reader', password, roles: ['Reader'] }),
    });
    return response.status;
  }, reader);
  expect(status).toBe(201);
  return reader;
}

/** Signs in with another account than the development administrator. */
async function signInAs(page: Page, account: { userName: string; password: string }): Promise<void> {
  await page.context().clearCookies();
  await page.goto('/sign-in?returnUrl=%2Fsystems');
  await page.getByLabel('User name').fill(account.userName);
  await page.getByLabel('Password', { exact: true }).fill(account.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/systems/);
}

/** Ticks systems on the Systems list by name. */
async function tick(page: Page, ...names: string[]): Promise<void> {
  for (const name of names) {
    await page.getByRole('checkbox', { name: `Select ${name}` }).check();
  }
}

/** Starts the bulk export in the open dialog and waits until its file is ready. */
async function startAndWait(dialog: Locator): Promise<void> {
  await dialog.getByRole('button', { name: /^Start/ }).click();
  await expect(dialog.getByRole('heading', { name: /^vitals-export-\d{4}-\d{2}-\d{2}\.zip is ready/ })).toBeVisible({ timeout: 60_000 });
}

test('bulk export: a Reader ticks two systems and downloads them as one .zip', async ({ page }) => {
  await signIn(page, '/systems');
  const reader = await newReader(page);
  await signInAs(page, reader);
  await expect(page.getByRole('button', { name: /^Bulk export/ })).toHaveCount(0);

  await tick(page, 'Harbor HR', 'SQLCLUS01');
  const bar = page.getByRole('region', { name: 'Selected systems' });
  await expect(bar).toContainText('2 systems selected');
  await bar.getByRole('button', { name: 'Export 2 systems' }).click();
  const dialog = page.getByRole('dialog', { name: 'Export 2 systems' });
  await expect(dialog.locator('.chosen__name')).toHaveText(['Harbor HR', 'SQLCLUS01']);
  await expect(dialog.getByRole('radio', { name: /HTML/ })).toBeFocused();
  await dialog.getByRole('radio', { name: /Markdown/ }).check();
  await expect(dialog.locator('.xline').first()).toContainText('Harbor-HR.md and SQLCLUS01.md');

  await startAndWait(dialog);
  await expect(page.getByRole('button', { name: /^Your bulk export/ })).toContainText('Ready');
  await expect(dialog.locator('.zip li')).toHaveText([/md\s*2 system files\s*Markdown/, /json\s*vitals-export\.json/, /txt\s*README\.txt/]);
  await expect(dialog.getByRole('heading', { name: /is ready/ })).toBeFocused();

  const [download] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download .zip' }).click()]);
  expect(download.suggestedFilename()).toMatch(/^vitals-export-\d{4}-\d{2}-\d{2}\.zip$/);
  const entries = unzip(readFileSync((await download.path())!));
  expect([...entries.keys()]).toEqual(['Harbor-HR.md', 'SQLCLUS01.md', 'vitals-export.json', 'README.txt']);
  const readme = entries.get('README.txt')!.toString('utf8');
  expect(readme).toContain('by Rita Reader.');
  expect(readme).toContain('The systems chosen (2)\n- Harbor HR: Harbor-HR.md\n- SQLCLUS01: SQLCLUS01.md\n');
  const envelopes = JSON.parse(entries.get('vitals-export.json')!.toString('utf8')) as { record: { name: string }; options: { includeSensitive: boolean } }[];
  expect(envelopes.map((e) => e.record.name)).toEqual(['Harbor HR', 'SQLCLUS01']);
  expect(envelopes.every((e) => !e.options.includeSensitive)).toBe(true);
  for (const [name, content] of entries) {
    expect(content.toString('utf8'), name).not.toContain(SAMPLE_SECRET);
  }

  await expect(dialog).toBeHidden();
  await expect(page.locator('.toast').filter({ hasText: `Downloaded ${download.suggestedFilename()}. The file is removed from the server.` })).toBeVisible();
  await expect(page.getByRole('button', { name: /^Your bulk export/ })).toHaveCount(0);
});

test('bulk export: an Administrator exports every system, the archived ones too', async ({ page }) => {
  await signIn(page, '/systems');
  await page.getByRole('button', { name: /^Bulk export/ }).click();
  const dialog = page.getByRole('dialog', { name: 'Export all systems' });
  await expect(dialog.getByRole('radio', { name: /HTML/ })).toBeFocused();
  await expect(dialog.locator('#bk-arch-d')).toContainText('PeopleTrack');
  await dialog.getByRole('radio', { name: /JSON/ }).check();
  await dialog.getByRole('switch', { name: 'Archived systems' }).click();

  await startAndWait(dialog);
  const [download] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download .zip' }).click()]);
  const entries = unzip(readFileSync((await download.path())!));
  expect([...entries.keys()]).toEqual(expect.arrayContaining(['Harbor-HR.json', 'SQLCLUS01.json', 'PeopleTrack.json', 'vitals-export.json', 'README.txt']));
  expect([...entries.keys()].every((name) => !name.includes('/'))).toBe(true);
  expect(entries.get('README.txt')!.toString('utf8')).toContain('one for every system, archived ones too');
  await expect(dialog).toBeHidden();
});

for (const theme of ['Light', 'Dark'] as const) {
  test(`the selection bar and the bulk export dialog meet WCAG 2.2 A and AA in ${theme}`, async ({ page }) => {
    // axe reads colours as they are drawn: with motion reduced, the tally bar and the dialog appear without fading in.
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await signIn(page, '/systems');
    await chooseTheme(page, theme);
    await tick(page, 'Harbor HR', 'Keystone Access');
    await expect(page.getByRole('region', { name: 'Selected systems' })).toBeVisible();
    await expectAccessible(page);

    await page.getByRole('button', { name: 'Export 2 systems' }).click();
    const dialog = page.getByRole('dialog', { name: 'Export 2 systems' });
    await expect(dialog.getByRole('radio', { name: /HTML/ })).toBeFocused();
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

In `client/e2e/accessibility.spec.ts`, replace:

~~~~typescript

test('the keyboard moves through the Systems list’s filters in order, then into the rows', async ({ page }) => {
  await signIn(page);
~~~~

with:

~~~~typescript

test('the keyboard moves through the Systems list’s filters in order, then the page’s tick, then into the rows', async ({ page }) => {
  await signIn(page);
~~~~

and replace:

~~~~typescript
  const order: string[] = [];
  for (let i = 0; i < 9; i++) {
    await page.keyboard.press('Tab');
~~~~

with:

~~~~typescript
  const order: string[] = [];
  for (let i = 0; i < 10; i++) {
    await page.keyboard.press('Tab');
~~~~

and replace:

~~~~typescript
    'Show archived',
    'Active Directory',
    'Harbor HR',
  ]);
~~~~

with:

~~~~typescript
    'Show archived',
    'Select the 6 systems on this page',
    'Select Active Directory',
    'Active Directory',
  ]);
~~~~

- [ ] **Step 2: Run it**

Run:

~~~~bash
(cd client && npx eslint e2e && npm run e2e -- e2e/bulk.spec.ts e2e/accessibility.spec.ts 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
  19 passed
~~~~

- [ ] **Step 3: Commit**

Commit:

~~~~bash
git add client/e2e/accessibility.spec.ts client/e2e/bulk.spec.ts
git commit -q -F - <<'EOF'
test(e2e): a Reader exports two ticked systems end to end; an Administrator every system; axe on the tally bar and the dialog

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---

### Task 7: The README and the design log

Records Decisions 39 to 47, the folder setting and the single-instance limits.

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

Anyone can export several systems at once: tick them on the Systems list (or filter it and "Select all N matching these filters", up to 1,000) and choose "Export N systems". Administrators can also export every system with Bulk export (archived systems only when asked for). Either way it is one `.zip` with a file for each system in the chosen format (with its components and knowledge entries), `vitals-export.json` (each system's `vitals.export/v1` envelope, in a list) and `README.txt` (what is inside and which systems; a chosen system deleted meanwhile is named there). Attachments and sensitive fields are always left out. Bulk exports run in the background, one at a time for everyone, in the order they were asked for: each person has one waiting or running at a time, sees its place in line, and only they can see or download it. The finished file waits in `Storage:BulkExportsPath` until it is downloaded once or a day has passed. Asking, downloading and each system exported are in the audit log (`BulkExport`, and each system's `Export`).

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
JOB=$(curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d "{\"format\":\"pdf\",\"systemIds\":[\"$ID\"]}" $B/exports/bulk | jq -r .id)
while [[ "$(curl -s -b jar $B/exports/bulk/$JOB | jq -r .state)" =~ ^(waiting|running)$ ]]; do sleep 2; done
curl -s -b jar -OJ $B/exports/bulk/$JOB/file
```
~~~~

and replace:

~~~~markdown

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme page) and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel. On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

~~~~

with:

~~~~markdown

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme page) and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel; on the Systems list everyone ticks systems and exports them together, and Administrators also export every system at once (Bulk export). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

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
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used; a Reader's bulk export of two ticked systems and an Administrator's of every system), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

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
| `Storage:BulkExportsPath` | `App_Data/bulk-exports` | The folder a bulk export's `.zip` waits in until it is downloaded or a day has passed. It must be a folder of its own: startup stops when it is, holds or is held by the attachments folder, when it holds VITALS itself or is inside the folder VITALS serves its pages from, or when it holds a file that isn't a bulk export's (hidden and system files such as `.DS_Store` and `Thumbs.db`, and subfolders, don't count). A relative path is relative to the API project folder. |
| `Storage:MaxBulkExportBytes` | `1073741824` (1 GB) | The largest a bulk export's `.zip` may grow: one that passes it stops and says so ("Export fewer systems at a time"). At most 64 GB. |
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
- Set `Storage:BulkExportsPath` to an absolute folder of its own outside the application folder, with room for a bulk export of every system (one with less than 256 MB free fails at once). Bulk exports are kept in memory by the one instance VITALS runs as and run one at a time: a restart forgets them, waiting ones too (a finished file is then swept a day later), and a second instance would not see the first one's. At most 20 wait at once; more are refused until the line moves. A bulk export's file is removed once a download of it has been sent in full; a proxy that buffers responses can make a failed download look sent, so start another if that happens.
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

## 2026-10-07: Sub-project 3c-2 (exports: bulk export of chosen systems)

**Bulk export is of the systems a person ticks, or of every system.** As Michael decided on 2026-10-07 (spec 3 section 9): anyone who can read the Systems list ticks systems and exports them (`POST exports/bulk` with `systemIds`, 1 to 1,000 ids of systems, archived or not); without `systemIds` the export is of every system (archived ones only when asked for), and needs an Administrator (a 403 otherwise). Every signed-in role reads every system, so a Reader's chosen export holds nothing they couldn't export one at a time; components and unknown ids are refused at `systemIds` (a 400 naming how many), duplicates are dropped, and `includeArchived` with `systemIds` is a 400. *Why:* spec 3 section 9.

**What the .zip holds, and how large it may grow.** A file for each system, named after it (`Harbor-HR.pdf`, "-2" after a name already taken), each with its components and knowledge entries; `vitals-export.json`, a list of each system's `vitals.export/v1` envelope (as a JSON export makes it, with the format `json`); and `README.txt`: what is inside, when it was made and by whom, the systems and their files (archived ones marked), and what is left out. Attachments and sensitive fields are always left out (spec 3 section 7a). A chosen system archived since it was chosen is exported, marked "Archived" as a single export marks it, and the README says so; one deleted since it was chosen is named in the README under "Chosen but not exported" (by the name it had when it was chosen) instead of failing the job. The README writes every name on one line: control and invisible format characters (a line break, a right-to-left override) become spaces, so a name can't forge a line. The envelopes are written to a scratch file as each system is exported, so memory doesn't grow with the estate. A .zip that grows past `Storage:MaxBulkExportBytes` (1 GB unless set) stops the job at that system (`size`: "its .zip grew too large; export fewer systems at a time"), as spec 3 section 8 asks of large exports. *Why:* spec 3 sections 3c, 8 and 9; the reviews found that holding every envelope in memory grows with the number of systems, that names could forge README lines, and that nothing capped a job's size.

**One job a person, run one at a time, in turn, kept in memory.** `POST exports/bulk` makes the job (waiting), records it in the audit log (`BulkExport`, Create, with the format and either the chosen ids or the archived choice), then hands it to a hosted worker (a channel read by a `BackgroundService`), which runs jobs one at a time in the order they were handed to it. A person with a job waiting or running gets a 409 naming it (`activeJobId`); at most 20 jobs wait in all, and a 21st is a 503 (with `Retry-After`) until the line moves. The request body may be at most 64 KB (1,000 ids with room to spare), so a larger one is refused before it is read. Job ids are wholly random (`Guid.NewGuid`). `GET exports/bulk/{id}` and `GET exports/bulk/latest` (an addition: the Systems list and the dialog read the person's newest job without its id) report the state: waiting (`placeInLine`, 1 when it is next, counting the running job), running (done of total, and the system now), ready (the file, its size, what is in it, when it is removed, and any chosen system not exported), failed (why: `system`, at which system; `storage`, the .zip couldn't be written; `start`, the systems or the theme couldn't be read; the error itself is logged) or removed (`downloaded`, `expired` or `replaced`). A job, its status and its file are its owner's only: anyone else, Administrators too, gets a 404, the same as for an unknown job. A job whose owner can no longer sign in (deactivated while it waited) stops before its first system (`start`). The jobs live in memory, which fits the one instance VITALS runs as (spec 1 section 9): a restart forgets them. The last 50 finished jobs are remembered; a job waiting, running or ready is never forgotten. *Why:* spec 3 sections 3c, 5, 8 and 9.

**Each system is audited.** Besides the job's own `BulkExport` events (Create when asked for; Export when downloaded, with the format, how many systems and the file's name), the worker writes each system's `Export` event as its file goes into the .zip, as a single export does, with the bulk export's id (`bulkExport`) and the system's file name in the .zip. *Why:* spec 3 section 9 ("each one is audited").

**The worker exports as the person who asked.** The current user is theirs for the job's own flow of work only (`HttpCurrentUser.ActAs`, an `AsyncLocal`), so the files and audit events say who exported them while requests made meanwhile stay their own. It writes `{id}.zip.part`, renames it once whole, and yields between systems so exports people make meanwhile get the PDF layout lock in turn. A bulk export with less than 256 MB free in its folder fails at once (`storage`), and one that leaves less than 64 MB free while it runs stops then; a folder whose free space can't be read (some network shares) goes unchecked. When VITALS stops, a running job's partial files are deleted at once. *Why:* spec 3 section 8; the 3c-1 PDF layout lock.

**The file waits a day, in a folder of its own, and is sent once.** `Storage:BulkExportsPath` (default `App_Data/bulk-exports`) holds the files, under names the job store gives (`{id}.zip`, `{id}.zip.part`, `{id}.envelopes.part`); only files with those names are ever deleted. The storage options refuse a folder that overlaps the attachments folder (it is, holds or is held by it); startup refuses one that holds VITALS itself, one inside the web root (whose files are served to anyone), or one holding any file that isn't a bulk export's (so a setting that names `App_Data`, beside the database, stops startup instead of exposing the database to the sweep), not counting hidden and system files such as `.DS_Store` or `Thumbs.db`, or subfolders; and it checks it can write there. The folder and the files are created readable by VITALS' own account only, where the system has such permissions (not on Windows, where the folder's own permissions apply). `GET exports/bulk/{id}/file` opens the file (shared for deleting), records the download in the audit log and sends it never cached; once the response has been sent in full the file is removed, so it is downloaded once; an interrupted download leaves it. A file nobody downloads is removed a day after it was finished, exactly when its owner next asks after it, and otherwise by the sweep every ten minutes, which also removes bulk export files nobody knows that are a day old. A person's next bulk export removes their own finished file still waiting (the dialog warns them), once its request is in the audit log, so one that couldn't be recorded keeps the old file; nobody else's. A stopped job's file is a 404 saying it stopped before its file was made. *Why:* spec 3 section 3c; the reviews found that a mistaken folder could have let the sweep delete attachments or the database, that one inside the web root would serve the files to anyone, and that a request that couldn't be recorded lost the person's waiting file.

**Choosing systems on the Systems list.** As the updated sample `systems-list.html`: a tick on each row, beside the class spine (above the name's link, which covers the rest of the row), and one for the page in the header (on a phone, "Select the N on this page" above the rows); ticked rows are washed blue. The tally bar appears once something is ticked, docked under the top bar (at the bottom of the screen on a phone): an ink "Selected" key and the count, where the chosen systems are ("All on this page", "2 on this page, 1 on other pages or filtered out"), "Select all N matching these filters" (the list read 200 at a time with the same filters; refused above 1,000, with a note), "Clear" (the focus goes back to the page's tick), and "Export N systems". The choice stays across pages and filters until it is cleared, and a live region says how many are selected. A bulk export holds at most 1,000 systems: a tick beyond that is refused with a toast. *Why:* spec 3 section 9; the updated sample.

**The bulk export dialog.** As the updated sample `export-dialog.html` ("Bulk export"): "Export N systems" lists the selection (a class letter and the name, archived ones tagged; a long list scrolls, reachable from the keyboard), the format plates, the fixed "Attachments and sensitive fields" row and the label of the .zip; "Export all systems" (Administrators, from Bulk export) keeps the archived switch. Then the person's job: waiting (its place in line, large, "Waiting for 2 exports ahead of yours", the line drawn as plates: the running export, up to three waiting ones and "+N", and yours), running (a tick a system, at most 48, shared out), ready (the file, its contents, "Download .zip"; only its owner can download it), failed ("Start again") or removed after a day ("Start a new export"). Asking for another while one's own waits or runs says "You already have a bulk export running" over the disabled choices, with "Show its progress". The client asks after a waiting or running job every 1.5 seconds (backing off to 30 seconds after failed asks), reads the newest job again when the server no longer knows the one it follows, ignores answers older than one it has, reads a waiting file again when its day is up, toasts when a job finishes or stops unless the dialog is open (which moves the focus to its notice instead), and forgets it all when the person signs out. On the Systems list, an Administrator's Bulk export button carries the job's chip ("Waiting · 3rd", a spinner and "7/12", or "Ready"); everyone else gets a "Your bulk export" button with the chip while their job waits, runs or its file waits. *Why:* the updated samples; spec 3 section 9.

**PDF layout is shared, one at a time.** A bulk export of PDFs or Word files holds the PDF layout lock (3c-1) for each system in turn and yields between systems, so an export someone makes meanwhile waits at most one system's layout. *Why:* the review's note on the lock.

**Accepted for now (3c-2):**
- One instance only: jobs are in memory and files in a local folder. A restart forgets every job, waiting ones included (the person asks again), and a finished file (its download is a 404; the sweep removes it a day later).
- Jobs run one at a time for everyone: a large export of every system makes the people behind it wait, and the line says so.
- A file is removed once its response has been sent in full. A proxy that buffers whole responses can make a download that then fails look sent; the person asks again.
- The .zip is downloaded through the app as one blob, so a very large .zip is held in the browser's memory before it is saved.
- A waiting or running bulk export can't be cancelled; its owner waits for it (or its failure) before asking for another.
- An export still lists every record's attachments (to name images it leaves out) even though a bulk export never includes them: more queries for a large bulk export, not more data.
- The selection lives on the Systems list while it is open; leaving the page forgets it.
~~~~

- [ ] **Step 3: Commit**

Commit:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: README covers bulk export of chosen systems; 3c-2 decisions in the design log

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
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   670, Skipped:     0, Total:   670
Passed!  - Failed:     0, Passed:   772, Skipped:     0, Total:   772
      Tests  665 passed (665)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  79 passed
~~~~

- `dotnet build` reports 0 warnings; the four .NET test projects and the client's unit tests pass with the counts above; lint is clean, the types match the API (`check:api`), `index.html` has no inline script and no script uses `eval` or `new Function`; Playwright passes every test.
- A Reader exports two ticked systems as one .zip in Playwright and the download is read; an Administrator exports every system; the tally bar and the bulk export dialog meet WCAG 2.2 A and AA in light and dark, choosing and finished.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plan's code was reviewed while it was written (Decision 47), and the built Systems list, tally bar and dialog states were compared with the updated samples.
- [ ] `docs/design-log.md` has the 3c-2 section (Task 7) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** `feature/3c-2-bulk-export` from main `dad6463` (after the revised 3c-2 plan merged as PR #30), the code base the plan expected. This plan is its own pull request; sub-project 4 follows on its own branch.
- **Final counts:** Core 549, Data 670, Api 772, Export 191, with 0 warnings. The client has 665 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 79 tests.
- **Divergences:** none. Every block was applied verbatim, and every fails-first step failed as written. Commit trailers name the model that wrote each commit.
- **Reviews:** none beyond the review while the plan was written, as Michael chose on 2026-10-05.

## Next: sub-project 4 (search)

Sub-project 3 is complete with this plan: exports in five formats, the on-call summary, the export theme and bulk export of chosen systems or every system. Sub-project 4 is search (the rail's Search is still a placeholder).

- **For sub-project 4:**
  - Spec 3 §7 leaves exports of search results to sub-project 4: a search result list can reuse the Systems list's selection and `POST exports/bulk` with `systemIds` as it is, and `BulkExports` already queues each person's job in turn.
  - The records' lookup (`GET records/lookup`, the record picker) already finds systems, components and databases by name and records by host name; search will want the same matching, across more fields.
- **For Michael:**
  - `GET exports/bulk/latest` is an endpoint beyond spec 3's table, so the Systems list and the dialog find the person's newest job without its id.
  - A chosen system archived after it was chosen is still exported (marked "Archived", and the README says so); only one deleted meanwhile is left out and named in the README. Systems can't be deleted in the app today (only archived), so that case comes from outside the app.
  - At most 20 bulk exports wait at once; one more is refused ("Try again in a few minutes") until the line moves. Jobs run one at a time for everyone, so a large export of every system makes the people behind it wait.
  - The selection lives on the Systems list while it is open; leaving the page forgets it.
  - A bulk export's file is removed once its download has been sent in full (spec: "until it has been downloaded"); behind a proxy that buffers whole responses a failed download can look sent, and the person asks again.
  - Bulk exports run on one instance only (spec 3 §8): a second instance would not see the first one's jobs, and a restart forgets them, waiting ones included.
  - A bulk export needs 256 MB free in `Storage:BulkExportsPath` to start (64 MB while it runs), and its .zip may grow to `Storage:MaxBulkExportBytes` (1 GB unless set); past that it stops and says "export fewer systems at a time".
  - A waiting or running bulk export can't be cancelled: its owner waits for it before asking for another. A "Stop" could come later (`DELETE exports/bulk/{id}`).
  - `Storage:BulkExportsPath` must be a folder of its own: VITALS doesn't start when it holds a file that isn't a bulk export's (hidden and system files and subfolders aside), so nothing else there can ever be swept.
- **Accepted in 3c-2** (in the design log): see its "Accepted for now (3c-2)" list.
