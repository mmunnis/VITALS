# VITALS: running on two or more servers, plan 1: shared storage. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The first half of the multi-server deployment task (the multi-server spec, sections 3.1, 3.2, 4, 5 and 6): what each server used to keep to itself moves into the database every server shares. One migration adds the four new tables (`DataProtectionKeys`, `AttachmentChunks`, `BulkExportJobs`, `BulkExportChunks`). Attachments and the export theme's logo are kept in the database in 4 MB chunks, written in one transaction and read a chunk at a time, with every existing check on uploads unchanged; deleting an attachment removes its file in the same transaction. A one-off background pass moves the files kept on disk before into the database, one server at a time under a lease, checking each file's size and SHA-256; a file that is missing or has changed is listed as unavailable ("File unavailable" on the record's page) until it is uploaded again, and nothing on disk is ever deleted. The data-protection keys behind sign-in cookies and antiforgery tokens are kept in the database under one application name, optionally encrypted with a certificate. Before any of that, the end-to-end run's ports become configurable, so a run can stay clear of a VITALS already using 5180 and 4200. Plan 2 moves the bulk export line into the database and adds the startup lock, forwarded headers, the readiness check, the two-server tests and the README, on the same branch.

**Architecture:**
- **Data:** `Entities/MultiServerEntities.cs` and `Configurations/MultiServerConfigurations.cs` (the four tables; the bulk export enums move here from the API); the `MultiServer` migration for both providers; `Attachments/DatabaseAttachmentStore` (chunked writes in one transaction, the caller's when it has one; reads through `Attachments/ChunkedReadStream`, which loads one chunk at a time and can seek; deletes in the caller's transaction); `IAttachmentStore` becomes asynchronous and gains `WhichExistAsync`; `DiskAttachmentStore` stays only as the reader of the old folder; `Attachments/AttachmentMove` (the one-off move, its lease a counter row); `AttachmentService`, `ExportThemeService`, `AttachmentTextPass` and `ExportBuilder` use the new store.
- **API:** `Hosting/AttachmentMoveService` (runs the move in the background until it has finished); `Hosting/DataProtectionSetup` (the EF Core key store, the application name, the certificate, the warning); startup no longer creates or checks the attachments folder; `AttachmentResponse.available`.
- **Client:** an unavailable file in the Attachments panel ("File unavailable: upload it again"); the API types regenerated; the end-to-end script starts the API (`dotnet run`, no launch profile) and the dev server (`npm start`) on the ports `VITALS_E2E_API_PORT` and `VITALS_E2E_WEB_PORT` name.

**Tech Stack:** .NET 10, EF Core 10, xUnit, Angular 22 and Playwright, as before. New package, pinned centrally: Microsoft.AspNetCore.DataProtection.EntityFrameworkCore 10.0.12 (MIT; it brings Microsoft.AspNetCore.DataProtection 10.0.12, the version the shared framework already carries).

**Spec:** `docs/superpowers/specs/2026-10-07-vitals-multi-server-design.md` ("the multi-server spec"): sections 3.1, 3.2, 4, 5 and 6; the exports spec (`docs/superpowers/specs/2026-10-06-vitals-exports-design.md`) sections 3c, 8 and 9; spec 1 section 4.5. **Samples:** none (the one new state on a screen is a tag on the existing Attachments panel; see Decision 70). **Next:** plan 2 (`docs/superpowers/plans/2026-10-07-multi-server-2-servers.md`), the same branch and pull request.

**Out of scope here:** the bulk export line, the startup lock, forwarded headers, readiness and the README (plan 2); shared rate limits, object storage, a shared search index and container manifests (the multi-server spec, section 7).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| Data-protection keys in a `DataProtectionKeys` table through ASP.NET Core's EF Core key store (`PersistKeysToDbContext`); the application name set explicitly (`VITALS`) on every server (the multi-server spec, 3.1) | Tasks 2 and 7, Decision 71 |
| Optional encryption at rest with `DataProtection:CertificateThumbprint`, or a certificate path and password; without it plain XML, and the README says backups then hold them (3.1) | Task 7 (plan 2 Task 14 for the README), Decision 71 |
| Existing key files imported once, so people stay signed in across the upgrade (3.1) | **Not done:** Decision 71 (the application name changes, so nothing they protected could be read; Michael's call, see plan 2 "Next") |
| Tests keep their in-memory keys (3.1) | Task 7 (`Testing:DatabaseKeys` asks for database keys) |
| `AttachmentChunks` (attachment, chunk index, bytes; 4 MB chunks); `Attachments` keeps name, type, size and SHA-256 (3.2) | Tasks 2 and 3, Decision 67 |
| `DatabaseAttachmentStore` implements `IAttachmentStore`; writing chunk by chunk while counting SHA-256 and size, every existing check still applied; reading chunk by chunk, no request holding a whole file; deleting in the same transaction (3.2, 5) | Tasks 3 and 4, Decisions 67 and 68 |
| Text extraction for search, exports and the attachment limits endpoint unchanged, reading through the store (3.2) | Task 4 |
| The one-off move from `Storage:AttachmentsPath`: one server under a lease, SHA-256 checked; a missing or changed file logged, left alone, its record showing "file unavailable" until uploaded again; disk files never deleted; the log says when the folder can go (3.2) | Tasks 5 and 6, Decisions 69 and 70 |
| `Storage:AttachmentsPath` only used for the move; startup no longer needs the folder (3.2) | Task 4 |
| One migration for both providers adds the four tables; no existing table loses data (4) | Task 2 |
| A failed upload leaves no chunks behind (5) | Tasks 3 and 4 |
| Downloads keep their headers (5) | Task 4 (the existing endpoint tests, unchanged) |
| Tests: the store at chunk boundaries, hash and size, streaming, delete, a failed upload; the move: success, a changed file, a missing file, running twice; all existing attachment, export, bulk and search tests on the database store (6) | Tasks 3 to 6 |
| The EF Core data-protection package's version and licence checked and pinned exactly (the brief) | Task 2, Decision 66 |
| The end-to-end run's ports configurable, defaults unchanged (the brief) | Task 1, Decision 72 |
| An independent review of the plans and code, with a security lens on chunked storage, the move, leases and takeovers, the startup lock, forwarded headers and the keys (the brief) | Done while the plans were written; findings folded in (plan 2, Decision 80) |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | Plan 2's exit criteria |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered on from plan 4a-2 (Decisions 58 to 64). Plan 2 continues from 73, and its last task records the decisions of both plans in `docs/design-log.md`.

65. **Order.** Shared storage first (this plan), then the line, the lock and what a load balancer needs (plan 2). Each task leaves every suite green: the database store is built beside the disk store (Task 3) before everything switches to it (Task 4), and so is the bulk export line in plan 2.
66. **Package.** Microsoft.AspNetCore.DataProtection.EntityFrameworkCore 10.0.12, the version of the other ASP.NET Core packages VITALS pins, published under the MIT licence (`requireLicenseAcceptance` is set, as for every Microsoft package); it depends only on Microsoft.AspNetCore.DataProtection 10.0.12 and Microsoft.EntityFrameworkCore 10.0.12. `VitalsDbContext` implements its `IDataProtectionKeyContext`, so `Vitals.Data` references it. No other package is added: SQL Server's client (for the startup lock in plan 2) already comes with EF Core's SQL Server provider.
67. **Files in the database.** A file is kept in `AttachmentChunks` as chunks of exactly 4 MB (`DatabaseAttachmentStore.ChunkBytes`), the last one shorter; an empty file is one empty chunk, so every stored file has a chunk 0. Chunks are keyed by `(FileId, ChunkIndex)`, where `FileId` is the file's storage name (a version 7 Guid, as the disk store named files): an attachment's `StoragePath`, or the export theme logo's id. They are not keyed by the attachment, because a file is written before its row exists and a logo has no row; so there is no foreign key either. Writing reads the upload 4 MB at a time, counting size and SHA-256, inserting each chunk with a parameterised `INSERT` (EF maps the Guid as SQLite's upper-case text, the same as its own queries), all in one transaction: the store's own, or the caller's when it has one open (the sample data's upload commits or rolls back with the sample data). Past the size limit, or on any error, the store's transaction is rolled back, or, inside the caller's, its chunks are deleted. Reading first lists the chunks' lengths (checking they are whole and in order; a damaged file is logged and read as missing), then returns a `ChunkedReadStream`: it knows its length, can seek (the content checks read a file's start and end), loads one chunk at a time through the caller's context when the reader gets there, and treats a chunk that has gone or changed size as an `IOException`, never an early end. The stream reads through the caller's context, so it is read before that context does anything else, as every caller does (a download's response, an upload's checks, an export's copy, a logo's bytes). Deleting removes the chunks through the caller's context, in its transaction; `AttachmentService.DeleteAsync` deletes the row, its text and its chunks in one.
68. **The store's interface** becomes asynchronous: `SaveAsync`, `OpenReadAsync`, `DeleteAsync`, and `WhichExistAsync` (which of a record's files can be read, one query). `DiskAttachmentStore` no longer implements it: it stays, unchanged otherwise, as the reader of the old folder (and the way tests set one up), with `Exists` and `HasFiles`. Startup neither creates nor checks `Storage:AttachmentsPath` any more; the option's validation (it must name a folder, apart from the bulk exports folder) stays, since the move reads it.
69. **The move.** `AttachmentMove` runs at every start, in the background (`AttachmentMoveService`), until the counter `Attachments:MovedToDatabase` exists. With nothing to move it finishes at once, on any server. Otherwise it runs only on a server whose old folder exists and holds files (otherwise "not here": a server added after the upgrade never decides every file is missing), and only while it holds the lease: the counter `Attachments:MoveLease` holds when the lease ends (in ticks, with a random part under a millisecond so two servers never hold the same value), taken and renewed (before each file) by a conditional update, given back when it finishes or VITALS stops, five minutes long. Each attachment (oldest first), then the theme's logos (the saved one and those waiting for a save), whose file isn't in the database yet is copied in one transaction and kept only when its size and SHA-256 (a logo: its size) are the recorded ones; a file deleted or replaced while it was copied leaves nothing behind. A missing, unreadable or changed file is logged as a warning and left where it is. When every file has been dealt with, the finished counter is written and a warning-level line says how many moved, how many couldn't, and that the folder is no longer read and can go once checked; VITALS never deletes it or its files. Until the move has finished, a file not in the database yet is read from the old folder (so a single server's attachments keep working during the move), a record lists such a file as available when it is on this server's disk, and search's one-off text pass leaves a file it can't find for a later start instead of recording it as missing.
70. **"File unavailable".** The spec asks that a file the move couldn't copy shows as unavailable on its record. `AttachmentResponse` gains `available` (always sent); the Attachments panel lists an unavailable file with the files (never in the gallery, since there is nothing to show), with an amber tag "File unavailable: upload it again" where Download would be, and keeps Delete. There is no design sample for this one tag: it reuses the panel's own "Used in" tag in the design's amber, and is flagged for Michael (plan 2, "Next").
71. **Data-protection keys.** Every host but the API's tests keeps its keys in `DataProtectionKeys` (`PersistKeysToDbContext<VitalsDbContext>`), with the application name `VITALS`; the tests keep in-memory keys unless a test sets `Testing:DatabaseKeys=true` (the two-server tests do), and so does the build's run that writes the OpenAPI document (it has no database). `DataProtection:CertificateThumbprint` (looked up in the CurrentUser and LocalMachine personal stores, with its private key) or `DataProtection:CertificatePath` and `DataProtection:CertificatePassword` (a PFX, loaded with an ephemeral key set where the platform allows) encrypts the keys at rest; both set, a missing file, a wrong password, a certificate without its private key, or a thumbprint not found stops startup with the reason. Without a certificate the API warns at every start outside Development (and the tests): anyone who can read the database or a backup could sign in as anyone. **Key files kept before are not imported**, though the spec asks for it: until now the application name was each server's install folder (ASP.NET Core's default), every protected value carries that name, and the shared name `VITALS` that every server must use can't read them, so an import would keep nobody signed in; it would also have put keys unencrypted into the table under a certificate. Everyone signs in again once after the upgrade (sessions are never longer than 8 hours anyway). Michael decides whether that is acceptable (plan 2, "Next").
72. **The end-to-end run's ports.** `VITALS_E2E_API_PORT` and `VITALS_E2E_WEB_PORT` (5180 and 4200 unless set; whole numbers from 1024 to 65535, different from each other; otherwise the script stops before starting anything). SpaProxy's dev server port is fixed at build time (`spa.proxy.json`), so the script starts the API with `dotnet run --no-launch-profile` (the environment and address come from the script, as before) and, once the API listens (by then `dotnet run` has run `npm ci` if needed), the dev server with `npm start -- --port`; the dev server's proxy already reads the API's address from `ASPNETCORE_URLS`. Both stay in the script's process group, and stopping waits for both ports to be free before the run's folder is removed. `playwright.config.ts` reads `VITALS_E2E_WEB_PORT` for its base address and the port it waits for.

## Conventions for every task

- Start from `main` after the spec's pull request has merged, on a new branch: `git fetch origin && git switch -c feature/deploy-multi-server origin/main`. If search 4b has merged by then, the branch starts after it: where a block below no longer matches (4b touches the client's search screens, `SearchContracts`, the README's search section and the design log), adapt the block to the code as it is and say so under "Status at merge". Commit both plans first: `git add docs/superpowers/plans/2026-10-07-multi-server-1-storage.md docs/superpowers/plans/2026-10-07-multi-server-2-servers.md && git commit -m "docs(plan): running on two or more servers: shared storage, the line, the lock and what a load balancer needs"` (with the trailer). Plans 1 and 2 are one pull request; plan 2's last task fills in "Status at merge".
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"). Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js. Tasks 1 and 6 run client commands, after `npm ci` in `client/` and, for Playwright, `npm run e2e:install` once.
- A test file that doesn't compile fails the whole build, so a task's "see them fail" step shows the first compile errors.
- Migrations are made by the pinned `dotnet-ef` tool (Task 2); the commands need no database. Their file names carry the time they were made, so they differ from run to run; their contents don't.
- `client/src/app/api/schema.d.ts` is regenerated with `npm run generate:api` (Task 6), never edited by hand.
- **Ports:** Playwright runs below use 5380 and 4400 (`VITALS_E2E_API_PORT`, `VITALS_E2E_WEB_PORT`, Task 1), so they don't meet a VITALS on 5180 and 4200. Any free ports will do.
- **Counts at the start** (where plan 4a-2 ended): Search 99, Export 191, Core 565, Data 707, Api 810 tests; the client 665; Playwright 79. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
client/e2e/start-vitals.mjs, client/playwright.config.ts            the run's ports; the API and the dev server started apart
src/Vitals.Data/Entities/MultiServerEntities.cs,                     the four tables (and the bulk export enums, moved from the API)
  Configurations/MultiServerConfigurations.cs (new), VitalsDbContext.cs
src/Vitals.Data.Sqlite/Migrations, src/Vitals.Data.SqlServer/        the MultiServer migration (made by dotnet-ef)
  Migrations
src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs,              files in chunks; reading a chunk at a time; the move
  ChunkedReadStream.cs, AttachmentMove.cs (new); AttachmentStore.cs,
  AttachmentService.cs, StorageOptions.cs
src/Vitals.Data/Settings/ExportThemeService.cs,                      the store's callers, asynchronous
  Search/AttachmentTextPass.cs, Export/ExportBuilder.cs,
  ServiceCollectionExtensions.cs
src/Vitals.Api/Hosting/AttachmentMoveService.cs,                     the move in the background; the keys
  DataProtectionSetup.cs (new); StartupWork.cs, StorageSetup.cs,
  Auth/AuthSetup.cs, Program.cs, Contracts/AttachmentContracts.cs,
  Contracts/BulkExportContracts.cs, Exports/BulkExports.cs
client/src/app/records/attachments/attachments-panel.ts,             "File unavailable"; the types regenerated
  styles/files.css, api/schema.d.ts
Directory.Packages.props, src/Vitals.Data/Vitals.Data.csproj, README.md
tests/…                                                              the tests of each task
```

---

### Task 1: The end-to-end run's ports can be chosen

Decision 72. Playwright's run starts the API and the dev server on the ports `VITALS_E2E_API_PORT` and
`VITALS_E2E_WEB_PORT` name (5180 and 4200 unless set), so it can run while another VITALS uses the usual ports. There is
no unit test for the script: the check is that a bad port is refused before anything starts, and that a spec passes on
other ports.

**Files:**
- Modify: `README.md`, `client/e2e/start-vitals.mjs`, `client/playwright.config.ts`

- [ ] **Step 1: The script, the configuration and the README**

In `README.md`, replace:

~~~~markdown
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used; a Reader's bulk export of two ticked systems and an Administrator's of every system), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests need ports 5180 and 4200 free (stop your own `dotnet run` first). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments and bulk exports folders, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).
~~~~

with:

~~~~markdown
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` and the dev server with `npm start`, on data of their own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used; a Reader's bulk export of two ticked systems and an Administrator's of every system), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests start the API on port 5180 and the dev server on 4200, so those need to be free: stop your own `dotnet run` first, or give the run other ports (`VITALS_E2E_API_PORT=5380 VITALS_E2E_WEB_PORT=4400 npm run e2e`). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments and bulk exports folders, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).
~~~~

Replace the whole of `client/e2e/start-vitals.mjs` with:

~~~~js
// Starts VITALS for the end-to-end tests the way a developer does, with `dotnet run` (the API) and `npm start` (the
// Angular dev server, which sends /api to the API), but on data of its own: a new temporary folder holds the SQLite
// database, the attachments, the bulk exports' files, the search index, a secret key made for this run and the home folder
// (data-protection keys, user-secrets), so nothing touches the developer's database, user-secrets or ~/.aspnet. The
// development environment adds the sample data and the admin account. Playwright starts this script and stops it after
// the run; the folder is removed then. The API listens on VITALS_E2E_API_PORT (5180 unless set) and the dev server on
// VITALS_E2E_WEB_PORT (4200 unless set, as playwright.config.ts reads it), so a run can stay clear of a VITALS already
// running on the usual ports.
import { spawn, execFileSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { mkdirSync, mkdtempSync, realpathSync, rmSync } from 'node:fs';
import { createServer } from 'node:net';
import { homedir, tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');

/** A port from the environment, or its default; anything but a whole number from 1024 to 65535 stops the run. */
function portFrom(name, fallback) {
  const value = process.env[name];
  if (value === undefined || value === '') {
    return fallback;
  }

  const port = Number(value);
  if (!Number.isInteger(port) || port < 1024 || port > 65535) {
    console.error(`${name} must be a port number from 1024 to 65535, not "${value}".`);
    process.exit(1);
  }

  return port;
}

const apiPort = portFrom('VITALS_E2E_API_PORT', 5180);
const webPort = portFrom('VITALS_E2E_WEB_PORT', 4200);
if (apiPort === webPort) {
  console.error('VITALS_E2E_API_PORT and VITALS_E2E_WEB_PORT must be different ports.');
  process.exit(1);
}

/** Whether something listens on the port, on IPv4 or IPv6 (localhost may be either). */
async function inUse(port) {
  for (const host of ['127.0.0.1', '::1']) {
    const busy = await new Promise((done) => {
      const probe = createServer()
        .once('error', (error) => done(error.code === 'EADDRINUSE'))
        .once('listening', () => probe.close(() => done(false)))
        .listen(port, host);
    });
    if (busy) {
      return true;
    }
  }

  return false;
}

for (const port of [apiPort, webPort]) {
  if (await inUse(port)) {
    console.error(`Port ${port} is in use. Stop the other VITALS (or whatever uses it), or choose other ports with VITALS_E2E_API_PORT and VITALS_E2E_WEB_PORT, and run the tests again.`);
    process.exit(1);
  }
}

const run = mkdtempSync(join(tmpdir(), 'vitals-e2e-'));
const home = join(run, 'home');
mkdirSync(home);
mkdirSync(join(run, 'attachments'));
mkdirSync(join(run, 'bulk-exports'));

// dotnet may live under the real home folder (~/.dotnet); the app host needs to find it once HOME moves.
const dotnet = realpathSync(execFileSync(process.platform === 'win32' ? 'where' : 'which', ['dotnet'], { encoding: 'utf8' }).split(/\r?\n/)[0]);

const env = {
  ...process.env,
  HOME: home,
  USERPROFILE: home,
  APPDATA: join(home, 'AppData'),
  DOTNET_ROOT: process.env.DOTNET_ROOT ?? dirname(dotnet),
  // Packages already restored stay where they are; the run doesn't download them again into its own home.
  NUGET_PACKAGES: process.env.NUGET_PACKAGES ?? join(homedir(), '.nuget', 'packages'),
  DOTNET_CLI_TELEMETRY_OPTOUT: '1',
  // The new home is a first run for the .NET CLI: no welcome text, and no HTTPS development certificate (the run is
  // plain HTTP, and the certificate store is the developer's).
  DOTNET_NOLOGO: '1',
  DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
  // No build servers that outlive the run and keep using its home folder.
  MSBUILDDISABLENODEREUSE: '1',
  DOTNET_CLI_USE_MSBUILD_SERVER: '0',
  UseSharedCompilation: 'false',
  // What the tests rely on, whatever the developer's shell says. The dev server's proxy (proxy.conf.mjs) reads the
  // API's address from ASPNETCORE_URLS too.
  ASPNETCORE_ENVIRONMENT: 'Development',
  ASPNETCORE_URLS: `http://localhost:${apiPort}`,
  Database__Provider: 'Sqlite',
  Seed__SampleData: 'true',
  Seed__AdminPassword: 'Vitals-Admin-1',
  ConnectionStrings__Vitals: `Data Source=${join(run, 'vitals.db')}`,
  Storage__AttachmentsPath: join(run, 'attachments'),
  Storage__BulkExportsPath: join(run, 'bulk-exports'),
  Search__IndexPath: join(run, 'search'),
  Secrets__ActiveKeyId: 'e2e',
  Secrets__Keys__e2e: randomBytes(32).toString('base64'),
};

// Without a launch profile, so SpaProxy doesn't start a dev server of its own on 4200: this script starts it, on the
// chosen port, once the API listens (by then dotnet run has installed the client's packages when they were missing).
// Both stay in this script's process group, so Playwright's stop signal (playwright.config.ts, gracefulShutdown)
// reaches them as well as this script.
const children = [];
children.push(spawn('dotnet', ['run', '--project', join(repo, 'src', 'Vitals.Api'), '--no-launch-profile'], { cwd: repo, env, stdio: 'inherit' }));

let stopping = false;
async function stop(code) {
  if (stopping) {
    return;
  }

  stopping = true;
  const running = children.filter((child) => child.exitCode === null && child.signalCode === null);
  const exited = Promise.all(running.map((child) => new Promise((done) => child.once('exit', done))));
  for (const child of running) {
    child.kill('SIGTERM');
  }

  await Promise.race([exited, new Promise((done) => setTimeout(done, 10_000))]);
  for (const child of running) {
    child.kill('SIGKILL');
  }

  // The API and the dev server stop a moment after their parents; their folder goes once both ports are free (or after
  // 20 seconds), so nothing writes into it after it is removed.
  for (let i = 0; i < 40 && ((await inUse(apiPort)) || (await inUse(webPort))); i++) {
    await new Promise((done) => setTimeout(done, 500));
  }

  rmSync(run, { recursive: true, force: true });
  process.exit(code);
}

process.on('SIGINT', () => stop(0));
process.on('SIGTERM', () => stop(0));
children[0].on('exit', (code) => stop(code ?? 1));

while (!stopping && !(await inUse(apiPort))) {
  await new Promise((done) => setTimeout(done, 500));
}

if (!stopping) {
  const web = spawn('npm', ['start', '--', '--port', String(webPort)], { cwd: join(repo, 'client'), env, stdio: 'inherit' });
  children.push(web);
  web.on('exit', (code) => stop(code ?? 1));
}
~~~~

In `client/playwright.config.ts`, replace:

~~~~ts
/**
 * End-to-end tests (sub-project 2 spec 7): `npm run e2e`. Playwright starts VITALS with `dotnet run` on data of its own
 * (e2e/start-vitals.mjs), drives Chromium through http://localhost:4200 and stops VITALS afterwards. The tests share one
 * sample database, so they run one at a time. Install the browser once with `npm run e2e:install`.
 */
~~~~

with:

~~~~ts
/**
 * The dev server's port: VITALS_E2E_WEB_PORT, or 4200. e2e/start-vitals.mjs checks it (and VITALS_E2E_API_PORT, the
 * API's, 5180 unless set) and stops the run when it isn't a port number.
 */
const webPort = Number(process.env['VITALS_E2E_WEB_PORT'] || 4200);

/**
 * End-to-end tests (sub-project 2 spec 7): `npm run e2e`. Playwright starts VITALS with `dotnet run` and the Angular dev
 * server on data of their own (e2e/start-vitals.mjs), drives Chromium through http://localhost:4200 (or the port
 * VITALS_E2E_WEB_PORT names) and stops VITALS afterwards. The tests share one sample database, so they run one at a
 * time. Install the browser once with `npm run e2e:install`.
 */
~~~~

In `client/playwright.config.ts`, replace:

~~~~ts
  use: {
    baseURL: 'http://localhost:4200',
    trace: 'retain-on-failure',
~~~~

with:

~~~~ts
  use: {
    baseURL: `http://localhost:${webPort}`,
    trace: 'retain-on-failure',
~~~~

In `client/playwright.config.ts`, replace:

~~~~ts
    // The Angular dev server listens once its first build is done, on 127.0.0.1 or ::1 depending on the machine.
    port: 4200,
    reuseExistingServer: false,
~~~~

with:

~~~~ts
    // The Angular dev server listens once its first build is done, on 127.0.0.1 or ::1 depending on the machine.
    port: webPort,
    reuseExistingServer: false,
~~~~

- [ ] **Step 2: Check it refuses a bad port, and runs on other ports**

Run:

~~~~bash
(cd client && npm ci > /dev/null 2>&1 && VITALS_E2E_API_PORT=80 node e2e/start-vitals.mjs 2>&1; echo "exit $?")
~~~~

Expected:

~~~~text
VITALS_E2E_API_PORT must be a port number from 1024 to 65535, not "80".
exit 1
~~~~

Run:

~~~~bash
(cd client && VITALS_E2E_API_PORT=5380 VITALS_E2E_WEB_PORT=4400 npx playwright test e2e/reading.spec.ts 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected (the API on 5380 and the dev server on 4400; both stop, and the run's folder is removed, when Playwright finishes):

~~~~text
  2 passed
~~~~

- [ ] **Step 3: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add README.md
git add client/e2e/start-vitals.mjs
git add client/playwright.config.ts
git commit -q -F - <<'EOF'
test(client): the end-to-end run's ports can be chosen (VITALS_E2E_API_PORT, VITALS_E2E_WEB_PORT; 5180 and 4200 unless set)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: The four tables, one migration for both providers

Decisions 66 and 67. `DataProtectionKeys` (ASP.NET Core's EF Core key store's own entity), `AttachmentChunks`,
`BulkExportJobs` and `BulkExportChunks`, with the bulk export enums moving from the API to `Vitals.Data.Entities` so the
job's table can hold them. A person's one waiting or running job is enforced by a unique index on a nullable column that
holds the owner only while the job is active (SQL Server leaves the nulls out of a unique index by itself). None of the
four is audited: file contents and the line are audited as the uploads and bulk exports they belong to, and keys must
never be copied anywhere.

**Files:**
- Create: `src/Vitals.Data/Configurations/MultiServerConfigurations.cs`, `src/Vitals.Data/Entities/MultiServerEntities.cs`
- Modify: `Directory.Packages.props`, `src/Vitals.Api/Contracts/BulkExportContracts.cs`, `src/Vitals.Api/Exports/BulkExports.cs`, `src/Vitals.Data/Vitals.Data.csproj`, `src/Vitals.Data/VitalsDbContext.cs`
- Test: `tests/Vitals.Data.Tests/Model/MultiServerModelTests.cs`, `tests/Vitals.Api.Tests/BulkExportsTests.cs`, `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`, `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`

- [ ] **Step 1: The failing tests**

In `tests/Vitals.Api.Tests/BulkExportsTests.cs`, replace:

~~~~csharp
using Vitals.Data.Attachments;
~~~~

with:

~~~~csharp
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
~~~~

In `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
~~~~

In `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`, replace:

~~~~csharp
            typeof(AttachmentTextEntity), typeof(SearchChangeEntity), // search's own: the file's upload is audited, and the feed is bookkeeping
            typeof(IdentityRole<Guid>), typeof(IdentityRoleClaim<Guid>), typeof(IdentityUserClaim<Guid>), typeof(IdentityUserLogin<Guid>), typeof(IdentityUserToken<Guid>),
~~~~

with:

~~~~csharp
            typeof(AttachmentTextEntity), typeof(SearchChangeEntity), // search's own: the file's upload is audited, and the feed is bookkeeping
            typeof(AttachmentChunkEntity), typeof(BulkExportJobEntity), typeof(BulkExportChunkEntity), // file contents and the line: uploads and bulk exports are audited as themselves
            typeof(DataProtectionKey), // keys that must never be copied anywhere, the audit log included
            typeof(IdentityRole<Guid>), typeof(IdentityRoleClaim<Guid>), typeof(IdentityUserClaim<Guid>), typeof(IdentityUserLogin<Guid>), typeof(IdentityUserToken<Guid>),
~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
    [
        "AppSettings", "AttachmentText", "Attachments", "AuditEvents", "Counters", "ExpiryWatches", "FieldIndex", "KnowledgeEntries",
        "LookupValues", "RecordLinks", "Records", "Reviews", "SearchChanges", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
~~~~

with:

~~~~csharp
    [
        "AppSettings", "AttachmentChunks", "AttachmentText", "Attachments", "AuditEvents", "BulkExportChunks", "BulkExportJobs", "Counters",
        "DataProtectionKeys", "ExpiryWatches", "FieldIndex", "KnowledgeEntries", "LookupValues", "RecordLinks", "Records", "Reviews",
        "SearchChanges", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
    }
~~~~

with:

~~~~csharp
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
    }
~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
~~~~

with:

~~~~csharp
        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
~~~~

Create `tests/Vitals.Data.Tests/Model/MultiServerModelTests.cs`:

~~~~csharp
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Export;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Model;

/// <summary>
/// The tables that let several servers share one database (the multi-server spec, 3 and 4): files in chunks, the bulk
/// export line and its files, and the data-protection keys.
/// </summary>
public sealed class MultiServerModelTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task A_files_chunks_are_kept_whole_and_each_place_holds_one()
    {
        var file = Guid.CreateVersion7();
        var big = new byte[4 * 1024 * 1024];
        Random.Shared.NextBytes(big);
        await using (var db = _database.CreateContext())
        {
            db.AttachmentChunks.AddRange(new AttachmentChunkEntity { FileId = file, ChunkIndex = 0, Data = big }, new AttachmentChunkEntity { FileId = file, ChunkIndex = 1, Data = [1, 2, 3] });
            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            db.AttachmentChunks.Add(new AttachmentChunkEntity { FileId = file, ChunkIndex = 1, Data = [4] });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var read = _database.CreateContext();
        Assert.Equal(big, await read.AttachmentChunks.Where(c => c.FileId == file && c.ChunkIndex == 0).Select(c => c.Data).SingleAsync());
        Assert.Equal([big.LongLength, 3L], await read.AttachmentChunks.Where(c => c.FileId == file).OrderBy(c => c.ChunkIndex).Select(c => (long)c.Data.Length).ToListAsync());
    }

    [Fact]
    public async Task A_person_has_one_waiting_or_running_bulk_export_and_any_number_of_finished_ones()
    {
        var owner = Guid.CreateVersion7();
        await using (var db = _database.CreateContext())
        {
            db.BulkExportJobs.AddRange(Job(owner, 1, active: true), Job(owner, 2, active: false), Job(owner, 3, active: false), Job(Guid.CreateVersion7(), 4, active: true));
            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            db.BulkExportJobs.Add(Job(owner, 5, active: true));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var read = _database.CreateContext();
        var first = await read.BulkExportJobs.SingleAsync(j => j.Sequence == 1);
        Assert.Equal((4, ExportFormat.Pdf, BulkExportState.Waiting, "Zz Retired Kiosk"), (await read.BulkExportJobs.CountAsync(), first.Format, first.State, Assert.Single(first.NotExported)));
    }

    [Fact]
    public async Task A_bulk_exports_chunks_belong_to_one_attempt_of_its_job()
    {
        var job = Guid.CreateVersion7();
        await using (var db = _database.CreateContext())
        {
            db.BulkExportChunks.AddRange(
                new BulkExportChunkEntity { JobId = job, Attempt = 1, ChunkIndex = 0, Data = [1] },
                new BulkExportChunkEntity { JobId = job, Attempt = 2, ChunkIndex = 0, Data = [2] });
            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            db.BulkExportChunks.Add(new BulkExportChunkEntity { JobId = job, Attempt = 2, ChunkIndex = 0, Data = [3] });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var read = _database.CreateContext();
        Assert.Equal([1, 2], await read.BulkExportChunks.Where(c => c.JobId == job).OrderBy(c => c.Attempt).Select(c => (int)c.Data[0]).ToListAsync());
    }

    [Fact]
    public async Task Data_protection_keys_are_kept_as_their_xml()
    {
        await using (var db = _database.CreateContext())
        {
            db.DataProtectionKeys.Add(new DataProtectionKey { FriendlyName = "key-1", Xml = "<key id=\"1\" />" });
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        Assert.Equal(("key-1", "<key id=\"1\" />"), await read.DataProtectionKeys.Select(k => ValueTuple.Create(k.FriendlyName, k.Xml)).SingleAsync());
    }

    private static BulkExportJobEntity Job(Guid owner, long sequence, bool active) => new()
    {
        Id = Guid.NewGuid(),
        Sequence = sequence,
        OwnerId = owner,
        OwnerName = "Ana Lima",
        ActiveOwnerId = active ? owner : null,
        Format = ExportFormat.Pdf,
        State = active ? BulkExportState.Waiting : BulkExportState.Removed,
        StartedAt = TestData.Now,
        NotExported = ["Zz Retired Kiosk"],
    };
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E " error " | sed -E "s/ \[[^]]*\]$//; s#^.*/(src|tests)/#\1/#" | sort -u | head -3
~~~~

Expected (the first compile errors: the entities don't exist yet):

~~~~text
tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs(2,28): error CS0234: The type or namespace name 'DataProtection' does not exist in the namespace 'Microsoft.AspNetCore' (are you missing an assembly reference?)
tests/Vitals.Data.Tests/Model/MultiServerModelTests.cs(1,28): error CS0234: The type or namespace name 'DataProtection' does not exist in the namespace 'Microsoft.AspNetCore' (are you missing an assembly reference?)
tests/Vitals.Data.Tests/Model/MultiServerModelTests.cs(98,20): error CS0246: The type or namespace name 'BulkExportJobEntity' could not be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: The package, the entities, their configuration and the context**

In `Directory.Packages.props`, replace:

~~~~xml
    <PackageVersion Include="Lucene.Net.Highlighter" Version="4.8.0-beta00018" />
    <PackageVersion Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.12" />
~~~~

with:

~~~~xml
    <PackageVersion Include="Lucene.Net.Highlighter" Version="4.8.0-beta00018" />
    <PackageVersion Include="Microsoft.AspNetCore.DataProtection.EntityFrameworkCore" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.12" />
~~~~

In `src/Vitals.Api/Contracts/BulkExportContracts.cs`, replace:

~~~~csharp
using Vitals.Core.Export;
~~~~

with:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Data.Entities;
~~~~

In `src/Vitals.Api/Exports/BulkExports.cs`, replace:

~~~~csharp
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
~~~~

with:

~~~~csharp
using Vitals.Data.Attachments;
using Vitals.Data.Entities;

namespace Vitals.Api.Exports;
~~~~

Create `src/Vitals.Data/Configurations/MultiServerConfigurations.cs`:

~~~~csharp
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class DataProtectionKeyConfiguration : IEntityTypeConfiguration<DataProtectionKey>
{
    public void Configure(EntityTypeBuilder<DataProtectionKey> builder) => builder.ToTable("DataProtectionKeys");
}

internal sealed class AttachmentChunkConfiguration : IEntityTypeConfiguration<AttachmentChunkEntity>
{
    public void Configure(EntityTypeBuilder<AttachmentChunkEntity> builder)
    {
        builder.ToTable("AttachmentChunks");
        builder.HasKey(c => new { c.FileId, c.ChunkIndex });
    }
}

internal sealed class BulkExportJobConfiguration : IEntityTypeConfiguration<BulkExportJobEntity>
{
    public void Configure(EntityTypeBuilder<BulkExportJobEntity> builder)
    {
        builder.ToTable("BulkExportJobs");
        builder.HasKey(j => j.Id);
        builder.Property(j => j.Id).ValueGeneratedNever();
        builder.Property(j => j.OwnerName).HasMaxLength(ColumnLengths.UserName);
        builder.Property(j => j.LeaseOwner).HasMaxLength(ColumnLengths.Name);
        builder.Property(j => j.Current).HasMaxLength(ColumnLengths.Name);
        builder.Property(j => j.FileName).HasMaxLength(ColumnLengths.FileName);

        // One waiting or running job a person, whichever server took the request (SQL Server leaves the nulls out).
        builder.HasIndex(j => j.ActiveOwnerId).IsUnique();
        builder.HasIndex(j => new { j.State, j.Sequence });
        builder.HasIndex(j => new { j.OwnerId, j.Sequence });
    }
}

internal sealed class BulkExportChunkConfiguration : IEntityTypeConfiguration<BulkExportChunkEntity>
{
    public void Configure(EntityTypeBuilder<BulkExportChunkEntity> builder)
    {
        builder.ToTable("BulkExportChunks");
        builder.HasKey(c => new { c.JobId, c.Attempt, c.ChunkIndex });
    }
}
~~~~

Create `src/Vitals.Data/Entities/MultiServerEntities.cs`:

~~~~csharp
using Vitals.Core.Export;

namespace Vitals.Data.Entities;

/// <summary>
/// A piece of a stored file (an attachment, or the export theme's logo), so every server reads the same files (the
/// multi-server spec, 3.2): 4 MB each but the last, in order from 0. <see cref="FileId"/> is the file's name in the
/// store (an attachment's <c>StoragePath</c>, or the logo's id), not a key of another table: a file's pieces are written
/// before its row exists, and a logo has no row of its own.
/// </summary>
public sealed class AttachmentChunkEntity
{
    public Guid FileId { get; set; }

    public int ChunkIndex { get; set; }

    public required byte[] Data { get; set; }
}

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
/// Storage:MaxBulkExportBytes.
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

/// <summary>
/// A bulk export (sub-project 3 spec 3c, 9; the multi-server spec, 3.3), kept in the database so every server sees the
/// same line: whose it is, of which systems, and how far it has got. A worker on any server runs it while it holds the
/// job's lease (<see cref="LeaseOwner"/> until <see cref="LeaseUntil"/>), renewing it as it goes; each time a worker
/// takes the job <see cref="Attempt"/> goes up by one, and only that attempt may change it or store its file;
/// <see cref="Takeovers"/> counts the takes after a lease ran out.
/// </summary>
public sealed class BulkExportJobEntity
{
    public Guid Id { get; set; }

    /// <summary>Its place in the line: the order jobs were asked for (the bulk export line's counter).</summary>
    public long Sequence { get; set; }

    /// <summary>Whose it is: only they see it and download its file.</summary>
    public Guid OwnerId { get; set; }

    public required string OwnerName { get; set; }

    /// <summary>The owner while the job waits or runs, null otherwise: unique, so a person has one at a time.</summary>
    public Guid? ActiveOwnerId { get; set; }

    public ExportFormat Format { get; set; }

    /// <summary>Every system, archived ones too (only when <see cref="Chosen"/> is null).</summary>
    public bool IncludeArchived { get; set; }

    /// <summary>The chosen systems as JSON (<c>[{"id":…,"name":…}]</c>, by the names they had when chosen); null for every system.</summary>
    public string? Chosen { get; set; }

    public BulkExportState State { get; set; }

    /// <summary>The server whose worker holds the lease (for the logs), while it runs.</summary>
    public string? LeaseOwner { get; set; }

    /// <summary>When the lease ends unless it is renewed; another server may take the job after that.</summary>
    public DateTime? LeaseUntil { get; set; }

    /// <summary>How many times a worker has taken it (0 while it waits for the first).</summary>
    public int Attempt { get; set; }

    /// <summary>How many times it was taken over after its server stopped without giving it back (its lease ran out).</summary>
    public int Takeovers { get; set; }

    public int Total { get; set; }

    public int Done { get; set; }

    /// <summary>The system being exported now, or the one whose file couldn't be made.</summary>
    public string? Current { get; set; }

    public BulkExportFailure? Failure { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public string? FileName { get; set; }

    public long? SizeBytes { get; set; }

    public int SystemFiles { get; set; }

    public long JsonBytes { get; set; }

    public long ReadmeBytes { get; set; }

    /// <summary>Chosen systems deleted before they could be exported, by the names they had when chosen.</summary>
    public List<string> NotExported { get; set; } = [];

    public DateTime? RemovedAt { get; set; }

    public BulkExportRemoval? RemovedBecause { get; set; }
}

/// <summary>
/// A piece of a finished bulk export's .zip (4 MB each but the last, in order from 0), written by one attempt of its
/// job. No key ties it to the job: a worker that lost its lease may still be writing, and the sweep removes every piece
/// no running or ready attempt owns.
/// </summary>
public sealed class BulkExportChunkEntity
{
    public Guid JobId { get; set; }

    public int Attempt { get; set; }

    public int ChunkIndex { get; set; }

    public required byte[] Data { get; set; }
}
~~~~

In `src/Vitals.Data/Vitals.Data.csproj`, replace:

~~~~xml
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" />
~~~~

with:

~~~~xml
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.DataProtection.EntityFrameworkCore" />
    <PackageReference Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" />
~~~~

In `src/Vitals.Data/VitalsDbContext.cs`, replace:

~~~~csharp
using Microsoft.AspNetCore.Identity;
~~~~

with:

~~~~csharp
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
~~~~

In `src/Vitals.Data/VitalsDbContext.cs`, replace:

~~~~csharp
/// UTC DateTime timestamps, DateOnly calendar dates and enums stored as strings. ASP.NET Core Identity's tables
/// (users, roles and their claims, logins and tokens) live here too.
/// </summary>
public sealed class VitalsDbContext(DbContextOptions<VitalsDbContext> options)
    : IdentityDbContext<VitalsUser, IdentityRole<Guid>, Guid>(options)
{
~~~~

with:

~~~~csharp
/// UTC DateTime timestamps, DateOnly calendar dates and enums stored as strings. ASP.NET Core Identity's tables
/// (users, roles and their claims, logins and tokens) live here too, and so do the data-protection keys every server
/// shares (<see cref="IDataProtectionKeyContext"/>).
/// </summary>
public sealed class VitalsDbContext(DbContextOptions<VitalsDbContext> options)
    : IdentityDbContext<VitalsUser, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
~~~~

In `src/Vitals.Data/VitalsDbContext.cs`, replace:

~~~~csharp
    /// <summary>Domain actions to record for the next save (see <see cref="AuditInterceptor"/>).</summary>
~~~~

with:

~~~~csharp
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<AttachmentChunkEntity> AttachmentChunks => Set<AttachmentChunkEntity>();

    public DbSet<BulkExportJobEntity> BulkExportJobs => Set<BulkExportJobEntity>();

    public DbSet<BulkExportChunkEntity> BulkExportChunks => Set<BulkExportChunkEntity>();

    /// <summary>Domain actions to record for the next save (see <see cref="AuditInterceptor"/>).</summary>
~~~~

- [ ] **Step 4: The migration, for both providers**

Run:

~~~~bash
dotnet tool restore > /dev/null
dotnet tool run dotnet-ef migrations add MultiServer --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations 2>&1 | tail -1
dotnet tool run dotnet-ef migrations add MultiServer --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations 2>&1 | tail -1
grep -c "CreateTable\|CreateIndex" src/Vitals.Data.Sqlite/Migrations/*_MultiServer.cs src/Vitals.Data.SqlServer/Migrations/*_MultiServer.cs | sed -E "s/[0-9]{14}_//" | sort
grep -h "SqlServer:Identity\|Sqlite:Autoincrement\|filter:" src/Vitals.Data.Sqlite/Migrations/*_MultiServer.cs src/Vitals.Data.SqlServer/Migrations/*_MultiServer.cs | sed -E "s/^ +//"
~~~~

Expected (each provider gets `<timestamp>_MultiServer.cs` and `<timestamp>_MultiServer.Designer.cs`, and its `VitalsDbContextModelSnapshot.cs` gains the four entities; `Up` creates the four tables and three indexes on `BulkExportJobs`, one of them unique and, on SQL Server, filtered to the rows with an active owner; `DataProtectionKeys.Id` is given by the database; `Down` drops all four):

~~~~text
Done. To undo this action, use 'ef migrations remove'
Done. To undo this action, use 'ef migrations remove'
src/Vitals.Data.SqlServer/Migrations/MultiServer.cs:7
src/Vitals.Data.Sqlite/Migrations/MultiServer.cs:7
.Annotation("Sqlite:Autoincrement", true),
.Annotation("SqlServer:Identity", "1, 1"),
filter: "[ActiveOwnerId] IS NOT NULL");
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
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   711, Skipped:     0, Total:   711
Passed!  - Failed:     0, Passed:   810, Skipped:     0, Total:   810
~~~~

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Data.SqlServer/Migrations
git add src/Vitals.Data.Sqlite/Migrations
git add src/Vitals.Data/Configurations/MultiServerConfigurations.cs
git add src/Vitals.Data/Entities/MultiServerEntities.cs
git add tests/Vitals.Data.Tests/Model/MultiServerModelTests.cs
git add Directory.Packages.props
git add src/Vitals.Api/Contracts/BulkExportContracts.cs
git add src/Vitals.Api/Exports/BulkExports.cs
git add src/Vitals.Data/Vitals.Data.csproj
git add src/Vitals.Data/VitalsDbContext.cs
git add tests/Vitals.Api.Tests/BulkExportsTests.cs
git add tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs
git add tests/Vitals.Data.Tests/Migrations/MigrationTests.cs
git commit -q -F - <<'EOF'
feat(data): the DataProtectionKeys, AttachmentChunks, BulkExportJobs and BulkExportChunks tables (MultiServer migration, both providers)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: `DatabaseAttachmentStore`: files in 4 MB chunks

Decision 67. The store is built beside the disk store, not yet used by anything: a file written a chunk at a time in
one transaction (or the caller's), with its size and SHA-256; read through `ChunkedReadStream`, a chunk at a time;
deleted through the caller's context. The tests cross the chunk boundaries (4 MB less one, exactly 4 MB, one byte more,
two chunks and a bit), and check the size limit, a failed upload, the caller's transaction, seeking, a file whose
chunks aren't whole, a file deleted while it is read, and that only the store's own names are ever read or deleted.

**Files:**
- Create: `src/Vitals.Data/Attachments/ChunkedReadStream.cs`, `src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs`
- Test: `tests/Vitals.Data.Tests/Attachments/ChunkedReadStreamTests.cs`, `tests/Vitals.Data.Tests/Attachments/DatabaseAttachmentStoreTests.cs`

- [ ] **Step 1: The failing tests**

Create `tests/Vitals.Data.Tests/Attachments/ChunkedReadStreamTests.cs`:

~~~~csharp
using Vitals.Data.Attachments;

namespace Vitals.Data.Tests.Attachments;

/// <summary>Reading a file stored in chunks: one chunk at a time, only when the reader gets there.</summary>
public sealed class ChunkedReadStreamTests
{
    private static readonly byte[][] Chunks = [[0, 1, 2, 3], [4, 5, 6, 7], [8, 9]];

    private readonly List<int> _loaded = [];

    private ChunkedReadStream Open(Func<int, byte[]?>? load = null)
    {
        load ??= index => Chunks[index];
        return new ChunkedReadStream(10, 4, index => { _loaded.Add(index); return load(index); }, (index, _) => { _loaded.Add(index); return Task.FromResult(load(index)); });
    }

    [Fact]
    public async Task It_reads_each_chunk_once_and_only_when_the_reader_gets_there()
    {
        await using var stream = Open();
        var buffer = new byte[3];

        Assert.Equal(3, await stream.ReadAsync(buffer));
        Assert.Equal([0], _loaded);
        Assert.Equal(1, await stream.ReadAsync(buffer));
        Assert.Equal([0], _loaded);

        using var rest = new MemoryStream();
        await stream.CopyToAsync(rest);

        Assert.Equal([4, 5, 6, 7, 8, 9], rest.ToArray());
        Assert.Equal([0, 1, 2], _loaded);
        Assert.Equal((10, 3), (stream.Length, stream.ChunksRead));
    }

    [Fact]
    public void It_seeks_from_the_start_the_current_place_and_the_end()
    {
        using var stream = Open();

        stream.Seek(-1, SeekOrigin.End);
        Assert.Equal(9, stream.ReadByte());
        stream.Position = 4;
        Assert.Equal(4, stream.ReadByte());
        stream.Seek(2, SeekOrigin.Current);
        Assert.Equal(7, stream.ReadByte());
        stream.Position = 12;
        Assert.Equal(-1, stream.ReadByte());
        Assert.Equal([2, 1], _loaded);
        Assert.Throws<IOException>(() => stream.Seek(-11, SeekOrigin.End));
        Assert.Throws<NotSupportedException>(() => stream.Write([1], 0, 1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_chunk_gone_or_of_the_wrong_size_is_an_error_not_an_early_end(bool gone)
    {
        using var stream = Open(index => index == 1 ? (gone ? null : [4, 5]) : Chunks[index]);
        stream.Position = 5;

        Assert.Throws<IOException>(() => stream.ReadByte());
    }
}
~~~~

Create `tests/Vitals.Data.Tests/Attachments/DatabaseAttachmentStoreTests.cs`:

~~~~csharp
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Attachments;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Attachments;

/// <summary>Files in the database, in 4 MB chunks (the multi-server spec, 3.2 and 6).</summary>
public sealed class DatabaseAttachmentStoreTests : IDisposable
{
    private const int Chunk = DatabaseAttachmentStore.ChunkBytes;

    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private static byte[] Bytes(int length)
    {
        var bytes = new byte[length];
        Random.Shared.NextBytes(bytes);
        return bytes;
    }

    private async Task<List<long>> ChunkSizesAsync()
    {
        await using var db = _database.CreateContext();
        return await db.AttachmentChunks.OrderBy(c => c.FileId).ThenBy(c => c.ChunkIndex).Select(c => (long)c.Data.Length).ToListAsync();
    }

    [Theory]
    [InlineData(1, new long[] { 1 })]
    [InlineData(Chunk - 1, new long[] { Chunk - 1 })]
    [InlineData(Chunk, new long[] { Chunk })]
    [InlineData(Chunk + 1, new long[] { Chunk, 1 })]
    [InlineData((2 * Chunk) + 5, new long[] { Chunk, Chunk, 5 })]
    public async Task A_file_is_kept_in_4_MB_chunks_with_its_size_and_hash_and_reads_back_whole(int length, long[] chunks)
    {
        var content = Bytes(length);
        StoredFile stored;
        await using (var db = _database.CreateContext())
        {
            stored = (await new DatabaseAttachmentStore(db).SaveAsync(new MemoryStream(content), maxBytes: 3L * Chunk))!;
        }

        Assert.Matches("^[0-9a-f]{32}$", stored.StoragePath);
        Assert.Equal((length, Convert.ToHexStringLower(SHA256.HashData(content))), (stored.SizeBytes, stored.Sha256));
        Assert.Equal(chunks, await ChunkSizesAsync());
        await using (var db = _database.CreateContext())
        {
            await using var read = (await new DatabaseAttachmentStore(db).OpenReadAsync(stored.StoragePath))!;
            using var copy = new MemoryStream();
            await read.CopyToAsync(copy);
            Assert.Equal(length, read.Length);
            Assert.Equal(content, copy.ToArray());
        }
    }

    [Fact]
    public async Task An_empty_file_is_one_empty_chunk_and_reads_as_empty()
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);

        var stored = (await store.SaveAsync(new MemoryStream(), maxBytes: 10))!;

        Assert.Equal(0, stored.SizeBytes);
        Assert.Equal([0L], await ChunkSizesAsync());
        await using var read = (await store.OpenReadAsync(stored.StoragePath))!;
        Assert.Equal((0, -1), (read.Length, read.ReadByte()));
    }

    [Fact]
    public async Task A_file_over_the_limit_keeps_nothing_and_one_at_the_limit_is_kept()
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);

        Assert.Null(await store.SaveAsync(new MemoryStream(Bytes(Chunk + 1)), maxBytes: Chunk));
        Assert.Empty(await ChunkSizesAsync());

        Assert.Equal(Chunk, (await store.SaveAsync(new MemoryStream(Bytes(Chunk)), maxBytes: Chunk))!.SizeBytes);
    }

    [Fact]
    public async Task A_failed_upload_leaves_nothing_behind()
    {
        await using var db = _database.CreateContext();

        var error = await Assert.ThrowsAsync<IOException>(() => new DatabaseAttachmentStore(db).SaveAsync(new BrokenStream(Chunk + 10), maxBytes: 3L * Chunk));

        Assert.Equal("The client went away.", error.Message);
        Assert.Empty(await ChunkSizesAsync());
    }

    [Fact]
    public async Task Inside_the_callers_transaction_a_file_is_kept_or_dropped_with_it()
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);
        var kept = (await store.SaveAsync(new MemoryStream(Bytes(10)), maxBytes: 100))!;

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await store.SaveAsync(new MemoryStream(Bytes(10)), maxBytes: 100);
            await store.DeleteAsync(kept.StoragePath);
            Assert.Null(await store.OpenReadAsync(kept.StoragePath));
            await transaction.RollbackAsync();
        }

        Assert.Equal([10L], await ChunkSizesAsync());
        Assert.NotNull(await store.OpenReadAsync(kept.StoragePath));

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            Assert.Null(await store.SaveAsync(new MemoryStream(Bytes(101)), maxBytes: 100));
            await transaction.CommitAsync();
        }

        Assert.Equal([10L], await ChunkSizesAsync());
    }

    [Fact]
    public async Task A_stored_file_seeks_and_deletes_and_a_missing_one_is_no_error()
    {
        var content = Bytes((2 * Chunk) + 100);
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);
        var stored = (await store.SaveAsync(new MemoryStream(content), maxBytes: 3L * Chunk))!;

        await using (var read = (await store.OpenReadAsync(stored.StoragePath))!)
        {
            read.Position = read.Length - 4;
            var tail = new byte[10];
            Assert.Equal(4, read.Read(tail));
            Assert.Equal(content[^4..], tail[..4]);
            read.Seek(Chunk - 2, SeekOrigin.Begin);
            Assert.Equal(4, await read.ReadAtLeastAsync(tail.AsMemory(0, 4), 4));
            Assert.Equal(content[(Chunk - 2)..(Chunk + 2)], tail[..4]);
        }

        await store.DeleteAsync(stored.StoragePath);
        await store.DeleteAsync(stored.StoragePath);

        Assert.Null(await store.OpenReadAsync(stored.StoragePath));
        Assert.Empty(await ChunkSizesAsync());
    }

    [Fact]
    public async Task A_file_whose_chunks_are_not_whole_is_not_read()
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);
        var stored = (await store.SaveAsync(new MemoryStream(Bytes(Chunk + 10)), maxBytes: 3L * Chunk))!;

        await db.AttachmentChunks.Where(c => c.ChunkIndex == 0).ExecuteDeleteAsync();

        Assert.Null(await store.OpenReadAsync(stored.StoragePath));
    }

    [Fact]
    public async Task A_file_deleted_while_it_is_read_fails_rather_than_ending_early()
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);
        var stored = (await store.SaveAsync(new MemoryStream(Bytes(Chunk + 10)), maxBytes: 3L * Chunk))!;
        await using var read = (await store.OpenReadAsync(stored.StoragePath))!;
        Assert.Equal(1, read.Read(new byte[1]));

        await store.DeleteAsync(stored.StoragePath);
        read.Position = Chunk;

        await Assert.ThrowsAsync<IOException>(async () => await read.ReadExactlyAsync(new byte[1]));
    }

    [Theory]
    [InlineData("../vitals.dev.db")]
    [InlineData("0199B1A0000070008000000000000001")]
    [InlineData("harbor-architecture.png")]
    [InlineData("0199b1a0000070008000000000000001\n")]
    public async Task Only_generated_names_are_read_or_deleted(string storagePath)
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);

        await Assert.ThrowsAsync<ArgumentException>(() => store.OpenReadAsync(storagePath));
        await Assert.ThrowsAsync<ArgumentException>(() => store.DeleteAsync(storagePath));
    }

    /// <summary>Gives <paramref name="good"/> bytes, then fails, like a client that disconnects in the middle of an upload.</summary>
    private sealed class BrokenStream(int good) : Stream
    {
        private int _sent;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => _sent; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_sent >= good)
            {
                throw new IOException("The client went away.");
            }

            var n = Math.Min(count, good - _sent);
            buffer.AsSpan(offset, n).Fill(1);
            _sent += n;
            return n;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E " error " | sed -E "s/ \[[^]]*\]$//; s#^.*/(src|tests)/#\1/#" | sort -u | head -3
~~~~

Expected (the first compile errors):

~~~~text
tests/Vitals.Data.Tests/Attachments/ChunkedReadStreamTests.cs(12,13): error CS0246: The type or namespace name 'ChunkedReadStream' could not be found (are you missing a using directive or an assembly reference?)
tests/Vitals.Data.Tests/Attachments/DatabaseAttachmentStoreTests.cs(11,31): error CS0103: The name 'DatabaseAttachmentStore' does not exist in the current context
tests/Vitals.Data.Tests/Attachments/DatabaseAttachmentStoreTests.cs(33,17): error CS0182: An attribute argument must be a constant expression, typeof expression or array creation expression of an attribute parameter type
~~~~

- [ ] **Step 3: The stream and the store**

Create `src/Vitals.Data/Attachments/ChunkedReadStream.cs`:

~~~~csharp
namespace Vitals.Data.Attachments;

/// <summary>
/// A file stored in the database in chunks of the same size (all but the last), read one chunk at a time as the reader
/// moves through it, so reading a file never holds more than one chunk in memory. It can seek (uploads are checked by
/// their start and end) and knows its length. A chunk that isn't there any more, or isn't the size it should be,
/// is an <see cref="IOException"/>: the file was deleted or replaced while it was read.
/// </summary>
public sealed class ChunkedReadStream : Stream
{
    private readonly int _chunkSize;
    private readonly Func<int, byte[]?> _load;
    private readonly Func<int, CancellationToken, Task<byte[]?>> _loadAsync;
    private readonly long _length;
    private byte[]? _chunk;
    private int _chunkIndex = -1;
    private long _position;
    private bool _disposed;

    /// <param name="length">The file's length: the chunks' lengths added up.</param>
    /// <param name="chunkSize">The size of every chunk but the last.</param>
    /// <param name="load">Reads a chunk by its index (for <see cref="Read(Span{byte})"/>); null when it is gone.</param>
    /// <param name="loadAsync">The same, without blocking.</param>
    public ChunkedReadStream(long length, int chunkSize, Func<int, byte[]?> load, Func<int, CancellationToken, Task<byte[]?>> loadAsync)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkSize);
        (_length, _chunkSize, _load, _loadAsync) = (length, chunkSize, load, loadAsync);
    }

    public override bool CanRead => !_disposed;

    public override bool CanSeek => !_disposed;

    public override bool CanWrite => false;

    public override long Length => _length;

    public override long Position
    {
        get => _position;
        set => Seek(value, SeekOrigin.Begin);
    }

    /// <summary>How many chunks have been read so far (a chunk read again after a seek counts again).</summary>
    public int ChunksRead { get; private set; }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (buffer.Length == 0 || _position >= _length)
        {
            return 0;
        }

        var index = (int)(_position / _chunkSize);
        if (index != _chunkIndex)
        {
            Use(index, _load(index));
        }

        return CopyTo(buffer);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (buffer.Length == 0 || _position >= _length)
        {
            return 0;
        }

        var index = (int)(_position / _chunkSize);
        if (index != _chunkIndex)
        {
            Use(index, await _loadAsync(index, cancellationToken));
        }

        return CopyTo(buffer.Span);
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var target = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => _length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin)),
        };
        if (target < 0)
        {
            throw new IOException("A stored file can't be read before its start.");
        }

        _position = target;
        return target;
    }

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        (_disposed, _chunk) = (true, null);
        base.Dispose(disposing);
    }

    private void Use(int index, byte[]? chunk)
    {
        var expected = Math.Min(_chunkSize, _length - ((long)index * _chunkSize));
        if (chunk is null || chunk.LongLength != expected)
        {
            throw new IOException($"Chunk {index} of a stored file is missing or not {expected} bytes: the file was deleted or replaced while it was read.");
        }

        (_chunk, _chunkIndex) = (chunk, index);
        ChunksRead++;
    }

    private int CopyTo(Span<byte> buffer)
    {
        var offset = (int)(_position - ((long)_chunkIndex * _chunkSize));
        var count = Math.Min(buffer.Length, _chunk!.Length - offset);
        _chunk.AsSpan(offset, count).CopyTo(buffer);
        _position += count;
        return count;
    }
}
~~~~

Create `src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs`:

~~~~csharp
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Data.Entities;

namespace Vitals.Data.Attachments;

/// <summary>
/// Files in the database (the multi-server spec, 3.2), so every server reads the same ones: each file in
/// <c>AttachmentChunks</c>, 4 MB a chunk, under a name the store generates (a new version 7 Guid, 32 hex digits), never
/// the uploaded name. Only names of that shape are ever read or deleted.
/// <list type="bullet">
/// <item>Writing reads the upload a chunk at a time, counting its size and SHA-256, and stops at the size limit; the
/// chunks are written in one transaction (the caller's, when it has one open), so a file that fails or is too large
/// leaves nothing behind. An empty file is one empty chunk.</item>
/// <item>Reading returns a <see cref="ChunkedReadStream"/>: a chunk at a time, through the caller's context, so the
/// stream is read before that context is used for anything else (as every caller does: an upload's checks, a download's
/// response, an export's copy).</item>
/// <item>Deleting removes the chunks through the caller's context, so in the caller's transaction when it has one.</item>
/// </list>
/// </summary>
public sealed partial class DatabaseAttachmentStore(VitalsDbContext db, ILogger<DatabaseAttachmentStore>? logger = null)
{
    /// <summary>The size of every chunk but a file's last.</summary>
    public const int ChunkBytes = 4 * 1024 * 1024;

    private readonly ILogger log = logger ?? NullLogger<DatabaseAttachmentStore>.Instance;

    /// <summary>Stores <paramref name="content"/> under a new name. Returns null, keeping nothing, when it is longer than <paramref name="maxBytes"/>.</summary>
    public Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default) =>
        WriteAsync(Guid.CreateVersion7().ToString("N"), content, maxBytes, keep: null, cancellationToken);

    /// <summary>The stored file, open for reading, or null when it is missing (or damaged, which is logged).</summary>
    public async Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fileId = IdOf(storagePath);
        var chunks = await db.AttachmentChunks
            .AsNoTracking()
            .Where(c => c.FileId == fileId)
            .OrderBy(c => c.ChunkIndex)
            .Select(c => new { c.ChunkIndex, Length = (long)c.Data.Length })
            .ToListAsync(cancellationToken);
        if (chunks.Count == 0)
        {
            return null;
        }

        var whole = chunks.Select((c, i) => c.ChunkIndex == i && (c.Length == ChunkBytes || i == chunks.Count - 1)).All(ok => ok);
        if (!whole)
        {
            log.LogError("The stored file {StoragePath} is damaged: its chunks are not whole and in order.", storagePath);
            return null;
        }

        return new ChunkedReadStream(
            chunks.Sum(c => c.Length),
            ChunkBytes,
            index => Chunk(fileId, index).SingleOrDefault(),
            (index, cancel) => Chunk(fileId, index).SingleOrDefaultAsync(cancel));
    }

    /// <summary>Deletes a stored file's chunks, in the caller's transaction when it has one. A file already gone is not an error.</summary>
    public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fileId = IdOf(storagePath);
        return db.AttachmentChunks.Where(c => c.FileId == fileId).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// Writes <paramref name="content"/> under <paramref name="storagePath"/> a chunk at a time, in one transaction, and
    /// keeps it only when it is no longer than <paramref name="maxBytes"/> and <paramref name="keep"/> (if given) accepts
    /// what was written. Returns what was kept, or null.
    /// </summary>
    internal async Task<StoredFile?> WriteAsync(string storagePath, Stream content, long maxBytes, Func<StoredFile, bool>? keep, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var fileId = IdOf(storagePath);
        IDbContextTransaction? owned = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[ChunkBytes];
            long total = 0;
            var index = 0;
            int read;
            do
            {
                read = await content.ReadAtLeastAsync(buffer, ChunkBytes, throwOnEndOfStream: false, cancellationToken);
                total += read;
                if (total > maxBytes)
                {
                    await DiscardAsync(owned, fileId);
                    return null;
                }

                if (read > 0 || index == 0)
                {
                    hash.AppendData(buffer, 0, read);
                    var data = read == ChunkBytes ? buffer : buffer[..read];
                    await db.Database.ExecuteSqlAsync($"INSERT INTO AttachmentChunks (FileId, ChunkIndex, Data) VALUES ({fileId}, {index}, {data})", cancellationToken);
                    index++;
                }
            }
            while (read == ChunkBytes);

            var stored = new StoredFile(storagePath, total, Convert.ToHexStringLower(hash.GetHashAndReset()));
            if (keep is not null && !keep(stored))
            {
                await DiscardAsync(owned, fileId);
                return null;
            }

            if (owned is not null)
            {
                await owned.CommitAsync(cancellationToken);
            }

            return stored;
        }
        catch
        {
            // Whatever stopped the write is the error to report, not a failure to clean up after it.
            try
            {
                await DiscardAsync(owned, fileId);
            }
            catch (Exception cleanUp)
            {
                log.LogWarning(cleanUp, "The chunks of the unwanted file {StoragePath} could not be removed.", storagePath);
            }

            throw;
        }
        finally
        {
            if (owned is not null)
            {
                await owned.DisposeAsync();
            }
        }
    }

    /// <summary>The id of a name this store generates; anything else is refused, so a changed name can't reach another file.</summary>
    internal static Guid IdOf(string storagePath) => GeneratedName().IsMatch(storagePath)
        ? Guid.ParseExact(storagePath, "N")
        : throw new ArgumentException($"'{storagePath}' is not a storage name this store generated.", nameof(storagePath));

    private IQueryable<byte[]> Chunk(Guid fileId, int index) =>
        db.AttachmentChunks.AsNoTracking().Where(c => c.FileId == fileId && c.ChunkIndex == index).Select(c => c.Data);

    /// <summary>Undoes a write: the store's own transaction is rolled back; in the caller's, its chunks are deleted.</summary>
    private async Task DiscardAsync(IDbContextTransaction? owned, Guid fileId)
    {
        if (owned is not null)
        {
            await owned.RollbackAsync(CancellationToken.None);
        }
        else
        {
            await db.AttachmentChunks.Where(c => c.FileId == fileId).ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    [GeneratedRegex(@"^[0-9a-f]{32}\z")]
    private static partial Regex GeneratedName();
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
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   731, Skipped:     0, Total:   731
Passed!  - Failed:     0, Passed:   810, Skipped:     0, Total:   810
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Data/Attachments/ChunkedReadStream.cs
git add src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs
git add tests/Vitals.Data.Tests/Attachments/ChunkedReadStreamTests.cs
git add tests/Vitals.Data.Tests/Attachments/DatabaseAttachmentStoreTests.cs
git commit -q -F - <<'EOF'
feat(data): DatabaseAttachmentStore: files in 4 MB chunks, written in one transaction with their size and hash, read a chunk at a time

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: Attachments and the logo kept in the database

Decision 68. `IAttachmentStore` becomes asynchronous and the database store is the one registered (scoped, sharing the
request's context); `DiskAttachmentStore` stops implementing it. `AttachmentService` deletes a row, its text and its
file in one transaction; the export theme's logo, the one-off text pass and exports read through the new interface, and
an export goes on without a file deleted while it was read. Startup no longer creates or checks the attachments folder.
Every existing test of attachments, exports, the theme, seeding and search now runs on the database store: where a test
looked at files in a folder, it looks at chunks.

**Files:**
- Modify: `client/e2e/start-vitals.mjs`, `src/Vitals.Api/Hosting/StartupWork.cs`, `src/Vitals.Api/Hosting/StorageSetup.cs`, `src/Vitals.Data/Attachments/AttachmentService.cs`, `src/Vitals.Data/Attachments/AttachmentStore.cs`, `src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs`, `src/Vitals.Data/Attachments/StorageOptions.cs`, `src/Vitals.Data/Export/ExportBuilder.cs`, `src/Vitals.Data/Search/AttachmentTextPass.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`, `src/Vitals.Data/Settings/ExportThemeService.cs`
- Test: `tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs`, `tests/Vitals.Api.Tests/StorageSetupTests.cs`, `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, `tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs`, `tests/Vitals.Data.Tests/Search/AttachmentTextTests.cs`, `tests/Vitals.Data.Tests/Search/ChangeFeedTests.cs`, `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, `tests/Vitals.Data.Tests/Settings/ExportThemeServiceTests.cs`

- [ ] **Step 1: The tests on the database store, and a failing one**

The existing tests switch to the database store, and one more checks that a row, its text and its file are deleted
together or not at all.

In `tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs`, replace:

~~~~csharp
using Microsoft.AspNetCore.Mvc.Testing;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data.Attachments;
~~~~

with:

~~~~csharp
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Attachments;
~~~~

In `tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs`, replace:

~~~~csharp
        var (editor, system) = await SystemAsync();
        var filesBefore = Directory.Exists(factory.AttachmentsPath) ? Directory.GetFiles(factory.AttachmentsPath).Length : 0;
        using var form = Form("harbor-architecture.png", PngBytes);
~~~~

with:

~~~~csharp
        var (editor, system) = await SystemAsync();
        var filesBefore = await StoredChunksAsync();
        using var form = Form("harbor-architecture.png", PngBytes);
~~~~

In `tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs`, replace:

~~~~csharp
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>(Url(system)))!);
        Assert.Equal(filesBefore, Directory.GetFiles(factory.AttachmentsPath).Length);
    }
~~~~

with:

~~~~csharp
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>(Url(system)))!);
        Assert.Equal(filesBefore, await StoredChunksAsync());
    }

    private async Task<int> StoredChunksAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().AttachmentChunks.CountAsync();
    }
~~~~

In `tests/Vitals.Api.Tests/StorageSetupTests.cs`, replace:

~~~~csharp
    [Fact]
    public void Test_hosts_keep_attachments_in_the_factorys_temporary_folder_which_startup_creates()
    {
~~~~

with:

~~~~csharp
    [Fact]
    public void Test_hosts_name_a_temporary_folder_for_the_old_attachments_which_startup_leaves_alone()
    {
~~~~

In `tests/Vitals.Api.Tests/StorageSetupTests.cs`, replace:

~~~~csharp
        Assert.Equal(25 * 1024 * 1024, options.MaxAttachmentBytes);
        Assert.True(Directory.Exists(factory.AttachmentsPath));
        Assert.Empty(Directory.GetFileSystemEntries(factory.AttachmentsPath));
    }
~~~~

with:

~~~~csharp
        Assert.Equal(25 * 1024 * 1024, options.MaxAttachmentBytes);
        Assert.False(Directory.Exists(factory.AttachmentsPath));
    }
~~~~

In `tests/Vitals.Api.Tests/StorageSetupTests.cs`, replace:

~~~~csharp
    [Fact]
    public void An_attachments_folder_that_cannot_be_written_stops_startup()
    {
        // Root can write anywhere, so a folder without write permission stops nothing.
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
~~~~

with:

~~~~csharp
    [Fact]
    public async Task An_old_attachments_folder_that_cannot_be_written_no_longer_stops_startup()
    {
        // Root can write anywhere, so the folder would be writable anyway.
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
~~~~

In `tests/Vitals.Api.Tests/StorageSetupTests.cs`, replace:

~~~~csharp
        {
            var logs = new LogCollector();
            var host = factory.With(("Storage:AttachmentsPath", Path.Combine(locked, "attachments")))
                .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

            var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

            Assert.Equal($"VITALS cannot write attachments to {Path.Combine(locked, "attachments")}. Set Storage:AttachmentsPath to a folder it can write.", error.Message);
            Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical && e.Category == StartupWork.LoggerName);
        }
~~~~

with:

~~~~csharp
        {
            await using var host = factory.With(("Storage:AttachmentsPath", Path.Combine(locked, "attachments")));

            Assert.Equal(System.Net.HttpStatusCode.OK, (await host.CreateClient().GetAsync("/api/v1/health")).StatusCode);
            Assert.False(Directory.Exists(Path.Combine(locked, "attachments")));
        }
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        Storage.AttachmentsPath = _root;
        return new(db, new DiskAttachmentStore(Options.Create(Storage)), Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
    }
~~~~

with:

~~~~csharp
        Storage.AttachmentsPath = _root;
        return new(db, new DatabaseAttachmentStore(db), Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
    }
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
    private string[] StoredFiles() => Directory.Exists(_root) ? Directory.GetFiles(_root) : [];
~~~~

with:

~~~~csharp
    /// <summary>The names of the stored files (a file's chunks share its name).</summary>
    private string[] StoredFiles()
    {
        using var db = Database.CreateContext();
        return [.. db.AttachmentChunks.Select(c => c.FileId).Distinct().AsEnumerable().Select(id => id.ToString("N"))];
    }

    private byte[] StoredBytes(string name)
    {
        using var db = Database.CreateContext();
        return [.. db.AttachmentChunks.Where(c => c.FileId == Guid.ParseExact(name, "N")).OrderBy(c => c.ChunkIndex).AsEnumerable().SelectMany(c => c.Data)];
    }

    private void DeleteStored(string name)
    {
        using var db = Database.CreateContext();
        db.AttachmentChunks.Where(c => c.FileId == Guid.ParseExact(name, "N")).ExecuteDelete();
    }
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        var file = Assert.Single(StoredFiles());
        Assert.Equal(PngBytes, await File.ReadAllBytesAsync(file));
        Assert.DoesNotContain("harbor", Path.GetFileName(file), StringComparison.Ordinal);
    }
~~~~

with:

~~~~csharp
        var file = Assert.Single(StoredFiles());
        Assert.Equal(PngBytes, StoredBytes(file));
        Assert.DoesNotContain("harbor", file, StringComparison.Ordinal);
    }
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
    [Fact]
    public async Task The_audit_events_never_contain_the_generated_name_of_the_stored_file()
    {
        var system = await CreateSystemAsync();
        var attachment = await UploadPngAsync(system.Id);
        var storedName = Path.GetFileName(Assert.Single(StoredFiles()));
        await using (var db = Context())
~~~~

with:

~~~~csharp
    [Fact]
    public async Task An_attachments_row_its_text_and_its_file_are_deleted_in_one_transaction()
    {
        var system = await CreateSystemAsync();
        var attachment = await UploadPngAsync(system.Id);
        await using (var db = Context())
        {
            var service = new AttachmentService(db, new FlakyStore(new DatabaseAttachmentStore(db)) { FailToDelete = true }, Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);

            await Assert.ThrowsAsync<IOException>(() => service.DeleteAsync(attachment.Id));
        }

        await using var read = Context();
        Assert.Equal(attachment.Id, Assert.Single((await Attachments(read).ListAsync(system.Id)).Value!).Id);
        Assert.NotEmpty(await read.AttachmentText.Where(t => t.AttachmentId == attachment.Id).ToListAsync());
        Assert.Single(StoredFiles());
    }

    [Fact]
    public async Task The_audit_events_never_contain_the_generated_name_of_the_stored_file()
    {
        var system = await CreateSystemAsync();
        var attachment = await UploadPngAsync(system.Id);
        var storedName = Assert.Single(StoredFiles());
        await using (var db = Context())
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        await using var db = Context();
        var service = new AttachmentService(db, new UnreadableStore(new DiskAttachmentStore(Options.Create(Storage))), Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
~~~~

with:

~~~~csharp
        await using var db = Context();
        var service = new AttachmentService(db, new UnreadableStore(new DatabaseAttachmentStore(db)), Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        await using var db = Context();
        var store = new FlakyStore(new DiskAttachmentStore(Options.Create(Storage))) { FailToRead = true, FailToDelete = true };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, log);
~~~~

with:

~~~~csharp
        await using var db = Context();
        var store = new FlakyStore(new DatabaseAttachmentStore(db)) { FailToRead = true, FailToDelete = true };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, log);
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        await using var db = Context();
        var store = new FlakyStore(new DiskAttachmentStore(Options.Create(Storage))) { FailToDelete = true };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, log);
~~~~

with:

~~~~csharp
        await using var db = Context();
        var store = new FlakyStore(new DatabaseAttachmentStore(db)) { FailToDelete = true };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, log);
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        await using var db = Context();
        var store = new FlakyStore(new DiskAttachmentStore(Options.Create(Storage))) { OnRead = cancel.Cancel };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
~~~~

with:

~~~~csharp
        await using var db = Context();
        var store = new FlakyStore(new DatabaseAttachmentStore(db)) { OnRead = cancel.Cancel };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        File.Delete(Assert.Single(StoredFiles()));
        Assert.Equal(AttachmentService.FileMissingMessage, (await Attachments(db).OpenAsync(attachment.Id)).Message);
~~~~

with:

~~~~csharp
        DeleteStored(Assert.Single(StoredFiles()));
        Assert.Equal(AttachmentService.FileMissingMessage, (await Attachments(db).OpenAsync(attachment.Id)).Message);
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
    /// <summary>A disk store that can fail to read back what it stored, or to delete it.</summary>
    private sealed class FlakyStore(IAttachmentStore inner) : IAttachmentStore
~~~~

with:

~~~~csharp
    /// <summary>A store that can fail to read back what it stored, or to delete it.</summary>
    private sealed class FlakyStore(IAttachmentStore inner) : IAttachmentStore
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        public Stream? OpenRead(string storagePath)
        {
            OnRead?.Invoke();
            return FailToRead ? throw new IOException("The disk went away.") : inner.OpenRead(storagePath);
        }

        public void Delete(string storagePath)
        {
            if (FailToDelete)
            {
                throw new IOException("The file is locked.");
            }

            inner.Delete(storagePath);
        }
    }

    /// <summary>Stores files, but cannot read them back, like a disk that fails after the write.</summary>
    private sealed class UnreadableStore(IAttachmentStore inner) : IAttachmentStore
    {
        public Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default) => inner.SaveAsync(content, maxBytes, cancellationToken);

        public Stream? OpenRead(string storagePath) => throw new IOException("The disk went away.");

        public void Delete(string storagePath) => inner.Delete(storagePath);
    }
~~~~

with:

~~~~csharp
        public Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default)
        {
            OnRead?.Invoke();
            return FailToRead ? throw new IOException("The disk went away.") : inner.OpenReadAsync(storagePath, cancellationToken);
        }

        public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default) =>
            FailToDelete ? throw new IOException("The file is locked.") : inner.DeleteAsync(storagePath, cancellationToken);
    }

    /// <summary>Stores files, but cannot read them back, like storage that fails after the write.</summary>
    private sealed class UnreadableStore(IAttachmentStore inner) : IAttachmentStore
    {
        public Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default) => inner.SaveAsync(content, maxBytes, cancellationToken);

        public Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default) => throw new IOException("The disk went away.");

        public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default) => inner.DeleteAsync(storagePath, cancellationToken);
    }
~~~~

In `tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs`, replace:

~~~~csharp
    {
        File.WriteAllBytes(Assert.Single(Directory.GetFiles(_host.AttachmentsPath)), [0x89, 0x50, 0x4E, 0x47]);
~~~~

with:

~~~~csharp
    {
        byte[] shorter = [0x89, 0x50, 0x4E, 0x47];
        await _host.ReadAsync(db => db.AttachmentChunks.ExecuteUpdateAsync(s => s.SetProperty(c => c.Data, shorter)));
~~~~

In `tests/Vitals.Data.Tests/Search/AttachmentTextTests.cs`, replace:

~~~~csharp
    private AttachmentService Attachments(VitalsDbContext db) =>
        new(db, new DiskAttachmentStore(_storage), _storage, TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);

    private AttachmentTextPass Pass(VitalsDbContext db) =>
        new(db, new DiskAttachmentStore(_storage), TextExtractor, Clock, NullLogger<AttachmentTextPass>.Instance);
~~~~

with:

~~~~csharp
    private AttachmentService Attachments(VitalsDbContext db) =>
        new(db, new DatabaseAttachmentStore(db), _storage, TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);

    private AttachmentTextPass Pass(VitalsDbContext db) =>
        new(db, new DatabaseAttachmentStore(db), TextExtractor, Clock, NullLogger<AttachmentTextPass>.Instance);
~~~~

In `tests/Vitals.Data.Tests/Search/AttachmentTextTests.cs`, replace:

~~~~csharp
        {
            var pass = new AttachmentTextPass(db, new DiskAttachmentStore(_storage), new StopsVitals(stopping), Clock, NullLogger<AttachmentTextPass>.Instance);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pass.RunAsync(stopping.Token));
~~~~

with:

~~~~csharp
        {
            var pass = new AttachmentTextPass(db, new DatabaseAttachmentStore(db), new StopsVitals(stopping), Clock, NullLogger<AttachmentTextPass>.Instance);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pass.RunAsync(stopping.Token));
~~~~

In `tests/Vitals.Data.Tests/Search/AttachmentTextTests.cs`, replace:

~~~~csharp
    {
        var store = new DiskAttachmentStore(_storage);
        var stored = content is null ? null : await store.SaveAsync(new MemoryStream(content), _storage.Value.MaxAttachmentBytes, CancellationToken.None);
        await using var db = Context();
        var attachment = new AttachmentEntity
~~~~

with:

~~~~csharp
    {
        await using var db = Context();
        var stored = content is null ? null : await new DatabaseAttachmentStore(db).SaveAsync(new MemoryStream(content), _storage.Value.MaxAttachmentBytes, CancellationToken.None);
        var attachment = new AttachmentEntity
~~~~

In `tests/Vitals.Data.Tests/Search/ChangeFeedTests.cs`, replace:

~~~~csharp
    private AttachmentService Attachments(VitalsDbContext db, IOptions<StorageOptions> storage) =>
        new(db, new DiskAttachmentStore(storage), storage, TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
}
~~~~

with:

~~~~csharp
    private AttachmentService Attachments(VitalsDbContext db, IOptions<StorageOptions> storage) =>
        new(db, new DatabaseAttachmentStore(db), storage, TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
}
~~~~

In `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, replace:

~~~~csharp
        Assert.Equal((SampleData.ArchitectureFileName, "image/png", true), (attachment.FileName, attachment.ContentType, attachment.Inline));
        await using var stored = File.OpenRead(Assert.Single(Directory.GetFiles(_host.AttachmentsPath)));
        Assert.True(FileTypes.Find("png")!.Matches(stored));
    }
~~~~

with:

~~~~csharp
        Assert.Equal((SampleData.ArchitectureFileName, "image/png", true), (attachment.FileName, attachment.ContentType, attachment.Inline));
        var stored = await _host.ReadAsync(db => db.AttachmentChunks.Select(c => c.Data).SingleAsync());
        Assert.True(FileTypes.Find("png")!.Matches(new MemoryStream(stored)));
    }
~~~~

In `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`, replace:

~~~~csharp
        Assert.Equal(events, await _host.ReadAsync(db => db.AuditEvents.CountAsync()));
        Assert.Empty(Directory.Exists(_host.AttachmentsPath) ? Directory.GetFiles(_host.AttachmentsPath) : []);
    }
~~~~

with:

~~~~csharp
        Assert.Equal(events, await _host.ReadAsync(db => db.AuditEvents.CountAsync()));
        Assert.Equal(0, await _host.ReadAsync(db => db.AttachmentChunks.CountAsync()));
    }
~~~~

In `tests/Vitals.Data.Tests/Settings/ExportThemeServiceTests.cs`, replace:

~~~~csharp
    private ExportThemeService Service(VitalsDbContext db) =>
        new(db, new DiskAttachmentStore(Options.Create(new StorageOptions { AttachmentsPath = _root })), _clock, _user, _log);
~~~~

with:

~~~~csharp
    private ExportThemeService Service(VitalsDbContext db) =>
        new(db, new DatabaseAttachmentStore(db), _clock, _user, _log);
~~~~

In `tests/Vitals.Data.Tests/Settings/ExportThemeServiceTests.cs`, replace:

~~~~csharp
    private string[] Files() => Directory.Exists(_root) ? [.. Directory.GetFiles(_root).Select(Path.GetFileName).OfType<string>()] : [];
~~~~

with:

~~~~csharp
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
~~~~

In `tests/Vitals.Data.Tests/Settings/ExportThemeServiceTests.cs`, replace:

~~~~csharp
        Assert.Equal(Png, loaded.LogoContent);
        await using (var opened = await RunAsync(async s => (await s.OpenLogoAsync()).Value!.Content))
        {
            using var copy = new MemoryStream();
            await opened.CopyToAsync(copy);
            Assert.Equal(Png, copy.ToArray());
        }
~~~~

with:

~~~~csharp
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
~~~~

In `tests/Vitals.Data.Tests/Settings/ExportThemeServiceTests.cs`, replace:

~~~~csharp
    {
        var path = Guid.CreateVersion7().ToString("N");
        Directory.CreateDirectory(_root);
        await File.WriteAllBytesAsync(Path.Combine(_root, path), Png);
        await using (var db = Context())
        {
            var template = TestData.Template();
~~~~

with:

~~~~csharp
    {
        string path;
        await using (var db = Context())
        {
            path = (await new DatabaseAttachmentStore(db).SaveAsync(new MemoryStream(Png), Png.Length))!.StoragePath;
            var template = TestData.Template();
~~~~

In `tests/Vitals.Data.Tests/Settings/ExportThemeServiceTests.cs`, replace:

~~~~csharp
        await SaveAsync(Riverton with { LogoId = logo.Id });
        File.Delete(Path.Combine(_root, Assert.Single(Files())));
~~~~

with:

~~~~csharp
        await SaveAsync(Riverton with { LogoId = logo.Id });
        DeleteFile(Assert.Single(Files()));
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E " error " | sed -E "s/ \[[^]]*\]$//; s#^.*/(src|tests)/#\1/#" | sort -u | head -3
~~~~

Expected (the first compile errors: the interface is still the old one):

~~~~text
tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs(442,63): error CS0535: 'AttachmentServiceTests.FlakyStore' does not implement interface member 'IAttachmentStore.Delete(string)'
tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs(442,63): error CS0535: 'AttachmentServiceTests.FlakyStore' does not implement interface member 'IAttachmentStore.OpenRead(string)'
tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs(463,68): error CS0535: 'AttachmentServiceTests.UnreadableStore' does not implement interface member 'IAttachmentStore.Delete(string)'
~~~~

- [ ] **Step 3: The asynchronous store, the services, startup and the run's folder**

In `client/e2e/start-vitals.mjs`, replace:

~~~~js
// Angular dev server, which sends /api to the API), but on data of its own: a new temporary folder holds the SQLite
// database, the attachments, the bulk exports' files, the search index, a secret key made for this run and the home folder
// (data-protection keys, user-secrets), so nothing touches the developer's database, user-secrets or ~/.aspnet. The
// development environment adds the sample data and the admin account. Playwright starts this script and stops it after
// the run; the folder is removed then. The API listens on VITALS_E2E_API_PORT (5180 unless set) and the dev server on
// VITALS_E2E_WEB_PORT (4200 unless set, as playwright.config.ts reads it), so a run can stay clear of a VITALS already
// running on the usual ports.
import { spawn, execFileSync } from 'node:child_process';
~~~~

with:

~~~~js
// Angular dev server, which sends /api to the API), but on data of its own: a new temporary folder holds the SQLite
// database (attachments included), the bulk exports' files, the search index, a secret key made for this run and the
// home folder (data-protection keys, user-secrets), so nothing touches the developer's database, user-secrets or
// ~/.aspnet. The development environment adds the sample data and the admin account. Playwright starts this script and
// stops it after the run; the folder is removed then. The API listens on VITALS_E2E_API_PORT (5180 unless set) and the
// dev server on VITALS_E2E_WEB_PORT (4200 unless set, as playwright.config.ts reads it), so a run can stay clear of a
// VITALS already running on the usual ports.
import { spawn, execFileSync } from 'node:child_process';
~~~~

In `client/e2e/start-vitals.mjs`, replace:

~~~~js
mkdirSync(home);
mkdirSync(join(run, 'attachments'));
mkdirSync(join(run, 'bulk-exports'));
~~~~

with:

~~~~js
mkdirSync(home);
mkdirSync(join(run, 'bulk-exports'));
~~~~

In `client/e2e/start-vitals.mjs`, replace:

~~~~js
  ConnectionStrings__Vitals: `Data Source=${join(run, 'vitals.db')}`,
  Storage__AttachmentsPath: join(run, 'attachments'),
~~~~

with:

~~~~js
  ConnectionStrings__Vitals: `Data Source=${join(run, 'vitals.db')}`,
  // The folder attachments were kept in before they moved into the database: none here, and never the developer's.
  Storage__AttachmentsPath: join(run, 'attachments'),
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
    /// <summary>
    /// The startup order of spec 3: the secret key (created in Development when there is none), the attachments folder,
    /// the bulk exports folder and the search index folder (created and checked), the database (kept alive when in memory, its folder created when it is a SQLite file),
    /// migrations, the roles, the reference data, the admin account, the sample data (Seed:SampleData, which stores a
~~~~

with:

~~~~csharp
    /// <summary>
    /// The startup order of spec 3: the secret key (created in Development when there is none), the bulk exports folder
    /// and the search index folder (created and checked), the database (kept alive when in memory, its folder created when it is a SQLite file),
    /// migrations, the roles, the reference data, the admin account, the sample data (Seed:SampleData, which stores a
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
        SecretKeySetup.Resolve(app, logger);
        StorageSetup.CheckAttachmentsFolder(app.Services, logger);
        StorageSetup.CheckBulkExportsFolder(app.Services, app.Environment.ContentRootPath, app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), logger);
~~~~

with:

~~~~csharp
        SecretKeySetup.Resolve(app, logger);
        StorageSetup.CheckBulkExportsFolder(app.Services, app.Environment.ContentRootPath, app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), logger);
~~~~

In `src/Vitals.Api/Hosting/StorageSetup.cs`, replace:

~~~~csharp
/// content root (the API project folder under <c>dotnet run</c>, as for the SQLite database), and checked when the host
/// starts, so a setting that allows SVG or HTML, or a type VITALS cannot check, stops startup with the reason. Startup
/// also checks that the folder can be written.
/// </summary>
~~~~

with:

~~~~csharp
/// content root (the API project folder under <c>dotnet run</c>, as for the SQLite database), and checked when the host
/// starts, so a setting that allows SVG or HTML, or a type VITALS cannot check, stops startup with the reason.
/// Attachments are kept in the database; <c>AttachmentsPath</c> is only read by the one-off move of the files kept there
/// before, so startup neither creates nor needs it. Startup checks that the bulk exports folder can be written.
/// </summary>
~~~~

In `src/Vitals.Api/Hosting/StorageSetup.cs`, replace:

~~~~csharp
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
~~~~

with:

~~~~csharp
        return builder;
    }
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
/// size limit, and content that matches the extension. The content type comes from the extension, never from the
/// upload. The file is stored under a generated name, its text is read for search (sub-project 4 spec 4a: a row a page
/// in AttachmentText, or the reason it wasn't read; a file whose text can't be read is still kept), then its row and
/// its text are saved together (and audited); if that save fails the file is removed again. Deleting an attachment
/// deletes its text with it. Archived records are read-only: their attachments can be listed and downloaded, not added
/// or deleted. None of this touches the record itself (its stamp, UpdatedAt and archive batch stay as they are).
/// </summary>
~~~~

with:

~~~~csharp
/// size limit, and content that matches the extension. The content type comes from the extension, never from the
/// upload. The file is stored under a generated name (in the database, a chunk at a time: the multi-server spec, 3.2),
/// its text is read for search (sub-project 4 spec 4a: a row a page in AttachmentText, or the reason it wasn't read; a
/// file whose text can't be read is still kept), then its row and its text are saved together (and audited); if that
/// save fails the file is removed again. Deleting an attachment deletes its text and its file with it, in one
/// transaction. Archived records are read-only: their attachments can be listed and downloaded, not added or deleted.
/// None of this touches the record itself (its stamp, UpdatedAt and archive batch stay as they are).
/// </summary>
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
        // From here on the file is on disk: whatever goes wrong, it must not stay there without its row.
        AttachmentEntity attachment;
        try
        {
            if (Refusal(stored, type) is { } refusal)
            {
                DeleteQuietly(stored.StoragePath);
                return OperationResult<AttachmentDetails>.Invalid(FilePath, refusal);
~~~~

with:

~~~~csharp
        // From here on the file is stored: whatever goes wrong, it must not stay there without its row.
        AttachmentEntity attachment;
        try
        {
            if (await RefusalAsync(stored, type, cancellationToken) is { } refusal)
            {
                await DeleteQuietlyAsync(stored.StoragePath);
                return OperationResult<AttachmentDetails>.Invalid(FilePath, refusal);
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
        {
            DeleteQuietly(stored.StoragePath);
            throw;
~~~~

with:

~~~~csharp
        {
            await DeleteQuietlyAsync(stored.StoragePath);
            throw;
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
        if (store.OpenRead(attachment.StoragePath) is not { } content)
        {
~~~~

with:

~~~~csharp
        if (await store.OpenReadAsync(attachment.StoragePath, cancellationToken) is not { } content)
        {
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
    /// <summary>
    /// Deletes an attachment that the record no longer uses (in an attachment field, or as an image in rich text). The
    /// row goes first, then the file, so a row never points at a missing file; a file that cannot be deleted is logged
    /// and left behind.
    /// </summary>
~~~~

with:

~~~~csharp
    /// <summary>
    /// Deletes an attachment that the record no longer uses (in an attachment field, or as an image in rich text): its
    /// row, its text and its file go in one transaction, so a row never points at a missing file and no file outlives
    /// its row.
    /// </summary>
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
        db.Attachments.Remove(attachment);
        try
~~~~

with:

~~~~csharp
        db.Attachments.Remove(attachment);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
        try
        {
            store.Delete(attachment.StoragePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The file of deleted attachment {AttachmentId} ({StoragePath}) could not be deleted.", attachment.Id, attachment.StoragePath);
        }

        return OperationResult<Guid>.Ok(id);
~~~~

with:

~~~~csharp
        await store.DeleteAsync(attachment.StoragePath, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return OperationResult<Guid>.Ok(id);
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
    {
        await using var content = store.OpenRead(storagePath) ?? throw new IOException("A file that was just stored could not be read back.");
        try
~~~~

with:

~~~~csharp
    {
        await using var content = await store.OpenReadAsync(storagePath, cancellationToken) ?? throw new IOException("A file that was just stored could not be read back.");
        try
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
    /// </summary>
    private void DeleteQuietly(string storagePath)
    {
        try
        {
            store.Delete(storagePath);
        }
~~~~

with:

~~~~csharp
    /// </summary>
    private async Task DeleteQuietlyAsync(string storagePath)
    {
        try
        {
            await store.DeleteAsync(storagePath, CancellationToken.None);
        }
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
    /// <summary>Why a stored upload cannot be kept, or null.</summary>
    private string? Refusal(StoredFile stored, FileType type)
    {
~~~~

with:

~~~~csharp
    /// <summary>Why a stored upload cannot be kept, or null.</summary>
    private async Task<string?> RefusalAsync(StoredFile stored, FileType type, CancellationToken cancellationToken)
    {
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
        using var content = store.OpenRead(stored.StoragePath) ?? throw new IOException("A file that was just stored could not be read back.");
        return type.Matches(content) ? null : $"The file's content is not a .{type.Extension} file.";
~~~~

with:

~~~~csharp
        await using var content = await store.OpenReadAsync(stored.StoragePath, cancellationToken) ?? throw new IOException("A file that was just stored could not be read back.");
        return type.Matches(content) ? null : $"The file's content is not a .{type.Extension} file.";
~~~~

In `src/Vitals.Data/Attachments/AttachmentStore.cs`, replace:

~~~~csharp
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
public sealed partial class DiskAttachmentStore(IOptions<StorageOptions> options, ILogger<DiskAttachmentStore>? logger = null) : IAttachmentStore
{
~~~~

with:

~~~~csharp
/// <summary>A file a store wrote: its generated name, its size and the SHA-256 of its content (lower-case hex).</summary>
public sealed record StoredFile(string StoragePath, long SizeBytes, string Sha256);

/// <summary>
/// Where attachment files live (spec 4.5; the multi-server spec, 3.2): in the database (<see cref="DatabaseAttachmentStore"/>),
/// so every server reads the same files. Files are stored under names the store generates, never the uploaded name, so
/// an upload can never choose or overwrite a file.
/// </summary>
public interface IAttachmentStore
{
    /// <summary>Stores <paramref name="content"/> under a new name. Returns null, keeping nothing, when it is longer than <paramref name="maxBytes"/>.</summary>
    Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default);

    /// <summary>The stored file, open for reading (it can seek and knows its length), or null when it is missing.</summary>
    Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default);

    /// <summary>Deletes a stored file, in the caller's transaction when it has one. A file that is already gone is not an error.</summary>
    Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default);
}

/// <summary>
/// The folder attachments were kept in before VITALS kept them in the database (<see cref="StorageOptions.AttachmentsPath"/>),
/// one file per attachment, named with a version 7 Guid (32 hex digits, no extension). It is only read now, by the
/// one-off move of those files into the database; only names of that shape are ever opened, so a changed
/// <c>StoragePath</c> in the database cannot reach another file. (Saving and deleting stay for tests that set up an old
/// folder.)
/// </summary>
public sealed partial class DiskAttachmentStore(IOptions<StorageOptions> options, ILogger<DiskAttachmentStore>? logger = null)
{
~~~~

In `src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs`, replace:

~~~~csharp
/// </summary>
public sealed partial class DatabaseAttachmentStore(VitalsDbContext db, ILogger<DatabaseAttachmentStore>? logger = null)
{
~~~~

with:

~~~~csharp
/// </summary>
public sealed partial class DatabaseAttachmentStore(VitalsDbContext db, ILogger<DatabaseAttachmentStore>? logger = null) : IAttachmentStore
{
~~~~

In `src/Vitals.Data/Attachments/StorageOptions.cs`, replace:

~~~~csharp
/// <summary>
/// Storage (spec 4.5): where attachments are kept on disk, how large they may be and which file types are allowed.
/// <see cref="AllowedExtensions"/> left unset means <see cref="DefaultExtensions"/>; set, it replaces them (case and a
~~~~

with:

~~~~csharp
/// <summary>
/// Storage (spec 4.5): how large attachments may be and which file types are allowed (the files themselves are kept in
/// the database), where they were kept on disk before, and where bulk exports are made.
/// <see cref="AllowedExtensions"/> left unset means <see cref="DefaultExtensions"/>; set, it replaces them (case and a
~~~~

In `src/Vitals.Data/Attachments/StorageOptions.cs`, replace:

~~~~csharp
    /// <summary>A relative path is relative to the API project folder (the content root), as for the SQLite database.</summary>
    public string AttachmentsPath { get; set; } = "App_Data/attachments";
~~~~

with:

~~~~csharp
    /// <summary>
    /// The folder attachments were kept in before they moved into the database: read once, by the move of its files into
    /// the database, and never written or deleted. A relative path is relative to the API project folder (the content
    /// root), as for the SQLite database.
    /// </summary>
    public string AttachmentsPath { get; set; } = "App_Data/attachments";
~~~~

In `src/Vitals.Data/Export/ExportBuilder.cs`, replace:

~~~~csharp
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (copy.Length + read > size)
            {
                logger.LogWarning("The file of attachment {AttachmentId} is larger than its recorded size; it was left out of an export.", id);
                return null;
            }

            copy.Write(buffer, 0, read);
        }
~~~~

with:

~~~~csharp
        int read;
        try
        {
            while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (copy.Length + read > size)
                {
                    logger.LogWarning("The file of attachment {AttachmentId} is larger than its recorded size; it was left out of an export.", id);
                    return null;
                }

                copy.Write(buffer, 0, read);
            }
        }
        catch (IOException ex)
        {
            // Deleted while it was read: the export goes on without it.
            logger.LogWarning(ex, "The file of attachment {AttachmentId} could not be read; it was left out of an export.", id);
            return null;
        }
~~~~

In `src/Vitals.Data/Search/AttachmentTextPass.cs`, replace:

~~~~csharp
        {
            opened = store.OpenRead(attachment.StoragePath);
        }
~~~~

with:

~~~~csharp
        {
            opened = await store.OpenReadAsync(attachment.StoragePath, cancellationToken);
        }
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
    /// keys are read from configuration (Secrets:ActiveKeyId, Secrets:Keys) when they are first needed; the API resolves
    /// <see cref="SecretKeyRing"/> at startup, so a missing or malformed key stops it there. Attachments are stored on disk
    /// as <see cref="StorageOptions"/> says; the API binds those options from the Storage section and checks them at startup.
    /// The host registers the <see cref="Core.Search.IAttachmentTextExtractor"/> that reads uploads' text for search.
~~~~

with:

~~~~csharp
    /// keys are read from configuration (Secrets:ActiveKeyId, Secrets:Keys) when they are first needed; the API resolves
    /// <see cref="SecretKeyRing"/> at startup, so a missing or malformed key stops it there. Attachments are stored in the
    /// database (<see cref="DatabaseAttachmentStore"/>), within the limits <see cref="StorageOptions"/> sets; the API binds
    /// those options from the Storage section and checks them at startup.
    /// The host registers the <see cref="Core.Search.IAttachmentTextExtractor"/> that reads uploads' text for search.
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddSingleton<SecretProtector>();
        services.TryAddSingleton<IAttachmentStore, DiskAttachmentStore>();
        services.AddLogging();
~~~~

with:

~~~~csharp
        services.TryAddSingleton<SecretProtector>();
        services.AddLogging();
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<AttachmentService>();
~~~~

with:

~~~~csharp
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<IAttachmentStore, DatabaseAttachmentStore>();
        services.TryAddScoped<AttachmentService>();
~~~~

In `src/Vitals.Data/Settings/ExportThemeService.cs`, replace:

~~~~csharp
        if (Open(logo) is not { } content)
        {
~~~~

with:

~~~~csharp
        if (await OpenAsync(logo, cancellationToken) is not { } content)
        {
~~~~

In `src/Vitals.Data/Settings/ExportThemeService.cs`, replace:

~~~~csharp
        // From here on the file is on disk: whatever goes wrong, it must not stay there unrecorded.
        StoredLogo upload;
        try
        {
            if (Refusal(saved, type, name, pictureCheck) is { } refusal)
            {
                DeleteQuietly(saved.StoragePath);
                return OperationResult<ExportThemeLogo>.Invalid(FilePath, refusal);
~~~~

with:

~~~~csharp
        // From here on the file is stored: whatever goes wrong, it must not stay there unrecorded.
        StoredLogo upload;
        try
        {
            if (await RefusalAsync(saved, type, name, pictureCheck, cancellationToken) is { } refusal)
            {
                await DeleteQuietlyAsync(saved.StoragePath);
                return OperationResult<ExportThemeLogo>.Invalid(FilePath, refusal);
~~~~

In `src/Vitals.Data/Settings/ExportThemeService.cs`, replace:

~~~~csharp
        {
            DeleteQuietly(saved.StoragePath);
            throw;
~~~~

with:

~~~~csharp
        {
            await DeleteQuietlyAsync(saved.StoragePath);
            throw;
~~~~

In `src/Vitals.Data/Settings/ExportThemeService.cs`, replace:

~~~~csharp
    /// <summary>Why a stored upload can't be a logo, or null.</summary>
    private string? Refusal(StoredFile saved, FileType type, string name, Func<byte[], string, string?>? pictureCheck)
    {
~~~~

with:

~~~~csharp
    /// <summary>Why a stored upload can't be a logo, or null.</summary>
    private async Task<string?> RefusalAsync(StoredFile saved, FileType type, string name, Func<byte[], string, string?>? pictureCheck, CancellationToken cancellationToken)
    {
~~~~

In `src/Vitals.Data/Settings/ExportThemeService.cs`, replace:

~~~~csharp
        using var content = store.OpenRead(saved.StoragePath) ?? throw new IOException("A file that was just stored could not be read back.");
        if (!type.Matches(content))
~~~~

with:

~~~~csharp
        await using var content = await store.OpenReadAsync(saved.StoragePath, cancellationToken) ?? throw new IOException("A file that was just stored could not be read back.");
        if (!type.Matches(content))
~~~~

In `src/Vitals.Data/Settings/ExportThemeService.cs`, replace:

~~~~csharp
        content.Position = 0;
        content.CopyTo(copy);
        return pictureCheck(copy.ToArray(), type.ContentType);
    }

    /// <summary>The logo's file, open for reading, or null (logged) when it is missing or can't be opened.</summary>
    private Stream? Open(ExportThemeLogo logo)
    {
        try
        {
            if (store.OpenRead(logo.Id.ToString("N")) is { } stream)
            {
~~~~

with:

~~~~csharp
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
~~~~

In `src/Vitals.Data/Settings/ExportThemeService.cs`, replace:

~~~~csharp
    {
        await using var stream = Open(logo);
        if (stream is null)
~~~~

with:

~~~~csharp
    {
        await using var stream = await OpenAsync(logo, cancellationToken);
        if (stream is null)
~~~~

In `src/Vitals.Data/Settings/ExportThemeService.cs`, replace:

~~~~csharp
        DeleteQuietly(path);
    }

    /// <summary>Removes a file nothing points at. A failure is logged: the save or refusal it follows is the answer.</summary>
    private void DeleteQuietly(string storagePath)
    {
        try
        {
            store.Delete(storagePath);
        }
~~~~

with:

~~~~csharp
        await DeleteQuietlyAsync(path);
    }

    /// <summary>Removes a file nothing points at. A failure is logged: the save or refusal it follows is the answer.</summary>
    private async Task DeleteQuietlyAsync(string storagePath)
    {
        try
        {
            await store.DeleteAsync(storagePath, CancellationToken.None);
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
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   732, Skipped:     0, Total:   732
Passed!  - Failed:     0, Passed:   810, Skipped:     0, Total:   810
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/e2e/start-vitals.mjs
git add src/Vitals.Api/Hosting/StartupWork.cs
git add src/Vitals.Api/Hosting/StorageSetup.cs
git add src/Vitals.Data/Attachments/AttachmentService.cs
git add src/Vitals.Data/Attachments/AttachmentStore.cs
git add src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs
git add src/Vitals.Data/Attachments/StorageOptions.cs
git add src/Vitals.Data/Export/ExportBuilder.cs
git add src/Vitals.Data/Search/AttachmentTextPass.cs
git add src/Vitals.Data/ServiceCollectionExtensions.cs
git add src/Vitals.Data/Settings/ExportThemeService.cs
git add tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs
git add tests/Vitals.Api.Tests/StorageSetupTests.cs
git add tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs
git add tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs
git add tests/Vitals.Data.Tests/Search/AttachmentTextTests.cs
git add tests/Vitals.Data.Tests/Search/ChangeFeedTests.cs
git add tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs
git add tests/Vitals.Data.Tests/Settings/ExportThemeServiceTests.cs
git commit -q -F - <<'EOF'
feat(data): attachments and the export theme's logo are kept in the database; deleting one removes its file in the same transaction; startup no longer needs the attachments folder

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 5: The one-off move of the files kept on disk

Decision 69. `AttachmentMove` copies the files of `Storage:AttachmentsPath` into the database, checked, one server at a
time; `AttachmentMoveService` runs it in the background until it has finished; the store reads a file not moved yet
from disk until then, and search's text pass waits for the move before it calls a file missing. The data tests cover a
move with attachments and a logo, a changed and a missing file, running twice, a lease another server holds and that
runs out, the fall-back to disk, a server without the folder, and a database with nothing to move; an API test starts a
server over an old folder and downloads the moved file.

**Files:**
- Create: `src/Vitals.Api/Hosting/AttachmentMoveService.cs`, `src/Vitals.Data/Attachments/AttachmentMove.cs`
- Modify: `src/Vitals.Api/Program.cs`, `src/Vitals.Data/Attachments/AttachmentStore.cs`, `src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs`, `src/Vitals.Data/Search/AttachmentTextPass.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`, `src/Vitals.Data/Settings/ExportThemeService.cs`
- Test: `tests/Vitals.Api.Tests/AttachmentMoveServiceTests.cs`, `tests/Vitals.Data.Tests/Attachments/AttachmentMoveTests.cs`, `tests/Vitals.Data.Tests/Search/AttachmentTextTests.cs`

- [ ] **Step 1: The failing tests**

Create `tests/Vitals.Api.Tests/AttachmentMoveServiceTests.cs`:

~~~~csharp
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>A server started over the folder attachments were kept in moves its files into the database (the multi-server spec, 3.2).</summary>
public class AttachmentMoveServiceTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private static async Task<T> InScopeAsync<T>(WebApplicationFactory<Program> host, Func<VitalsDbContext, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<VitalsDbContext>());
    }

    private static async Task UntilAsync(WebApplicationFactory<Program> host, Func<VitalsDbContext, Task<bool>> condition)
    {
        for (var tries = 0; tries < 200 && !await InScopeAsync(host, condition); tries++)
        {
            await Task.Delay(50);
        }

        Assert.True(await InScopeAsync(host, condition));
    }

    [Fact]
    public async Task A_server_started_over_the_old_folder_moves_its_files_and_serves_them_from_the_database()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        var attachments = ("Storage:AttachmentsPath", (string?)Path.Combine(folder, "attachments"));
        try
        {
            Guid attachmentId;
            await using (var before = factory.With(database, attachments))
            {
                // The database as it was before the move: a file on disk, its row, and the move not done.
                var templates = await before.ReferenceDataAsync();
                var editor = await ApiSession.WithRoleAsync(before, Roles.Editor);
                var system = (await editor.CreateSystemAsync(templates.System)).Id();
                await UntilAsync(before, db => AttachmentMove.IsFinishedAsync(db));
                var stored = (await before.Services.GetRequiredService<DiskAttachmentStore>().SaveAsync(new MemoryStream(Png), 1_000))!;
                attachmentId = await InScopeAsync(before, async db =>
                {
                    var attachment = new AttachmentEntity
                    {
                        RecordId = system,
                        FileName = "diagram.png",
                        ContentType = "image/png",
                        SizeBytes = Png.Length,
                        Sha256 = Convert.ToHexStringLower(SHA256.HashData(Png)),
                        StoragePath = stored.StoragePath,
                        UploadedAt = DateTime.UtcNow,
                        UploadedBy = "Test",
                    };
                    db.Attachments.Add(attachment);
                    await db.SaveChangesAsync();
                    await db.Counters.Where(c => c.Name == AttachmentMove.FinishedCounter).ExecuteDeleteAsync();
                    return attachment.Id;
                });
            }

            await using var after = factory.With(database, attachments);
            var reader = await ApiSession.WithRoleAsync(after, Roles.Reader);
            await UntilAsync(after, db => AttachmentMove.IsFinishedAsync(db));

            Assert.Equal(1, await InScopeAsync(after, db => db.AttachmentChunks.CountAsync()));
            var download = await reader.Client.GetAsync($"/api/v1/attachments/{attachmentId}");
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
            Assert.Equal(Png, await download.Content.ReadAsByteArrayAsync());
            Assert.Single(Directory.GetFiles(Path.Combine(folder, "attachments")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
~~~~

Create `tests/Vitals.Data.Tests/Attachments/AttachmentMoveTests.cs`:

~~~~csharp
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Attachments;

/// <summary>
/// The one-off move of the files kept on disk into the database (the multi-server spec, 3.2 and 6): moved and checked,
/// a missing or changed file left alone, never twice, one server at a time.
/// </summary>
public sealed class AttachmentMoveTests : RecordTestBase, IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private readonly StorageOptions _storage = new() { AttachmentsPath = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}") };
    private readonly TestLogger<AttachmentMove> _log = new();

    public void Dispose()
    {
        if (Directory.Exists(_storage.AttachmentsPath))
        {
            Directory.Delete(_storage.AttachmentsPath, recursive: true);
        }
    }

    private DiskAttachmentStore Disk => new(Options.Create(_storage));

    private AttachmentMove Move(VitalsDbContext db, StorageOptions? storage = null) => new(
        db,
        new DatabaseAttachmentStore(db),
        new DiskAttachmentStore(Options.Create(storage ?? _storage)),
        new ExportThemeService(db, new DatabaseAttachmentStore(db), Clock, User, NullLogger<ExportThemeService>.Instance),
        Options.Create(storage ?? _storage),
        Clock,
        _log);

    private async Task<AttachmentMoveResult> RunAsync(StorageOptions? storage = null)
    {
        await using var db = Context();
        return await Move(db, storage).RunAsync();
    }

    /// <summary>An attachment as one uploaded before the move: its file on disk, its row recording <paramref name="recorded"/> (its own content unless given).</summary>
    private async Task<string> OnDiskAsync(Guid recordId, string fileName, byte[]? content, byte[]? recorded = null)
    {
        var stored = content is null ? null : await Disk.SaveAsync(new MemoryStream(content), 1_000_000);
        recorded ??= content ?? Png;
        await using var db = Context();
        db.Attachments.Add(new AttachmentEntity
        {
            RecordId = recordId,
            FileName = fileName,
            ContentType = "image/png",
            SizeBytes = recorded.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(recorded)),
            StoragePath = stored?.StoragePath ?? Guid.CreateVersion7().ToString("N"),
            UploadedAt = TestData.Now.AddDays(-30),
            UploadedBy = "Test",
        });
        await db.SaveChangesAsync();
        return db.Attachments.Local.Single().StoragePath;
    }

    private async Task<byte[]?> ReadAsync(string storagePath, bool fromDiskToo = false)
    {
        await using var db = Context();
        await using var stream = await new DatabaseAttachmentStore(db, fromDiskToo ? Disk : null).OpenReadAsync(storagePath);
        if (stream is null)
        {
            return null;
        }

        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        return copy.ToArray();
    }

    [Fact]
    public async Task Files_on_disk_move_into_the_database_checked_and_stay_on_disk()
    {
        var system = await CreateSystemAsync();
        var diagram = await OnDiskAsync(system.Id, "diagram.png", Png);
        var runbook = await OnDiskAsync(system.Id, "runbook.txt", "Restart the export."u8.ToArray());
        var logo = (await Disk.SaveAsync(new MemoryStream(Png), 1_000_000))!.StoragePath;
        await using (var db = Context())
        {
            db.AppSettings.Add(new AppSettingEntity
            {
                Key = ExportThemeService.ThemeKey,
                Value = new JsonObject { ["logo"] = new JsonObject { ["id"] = Guid.ParseExact(logo, "N"), ["fileName"] = "logo.png", ["contentType"] = "image/png", ["sizeBytes"] = Png.Length } }.ToJsonString(),
            });
            await db.SaveChangesAsync();
        }

        var result = await RunAsync();

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Finished, 3, 0), result);
        Assert.Equal(Png, await ReadAsync(diagram));
        Assert.Equal("Restart the export."u8.ToArray(), await ReadAsync(runbook));
        Assert.Equal(Png, await ReadAsync(logo));
        Assert.Equal(3, Directory.GetFiles(_storage.AttachmentsPath).Length);
        await using var read = Context();
        Assert.True(await AttachmentMove.IsFinishedAsync(read));
        Assert.Contains(_log.Entries, e => e.Level == LogLevel.Warning && e.Message.StartsWith("Moved 3 attachment files from ", StringComparison.Ordinal) && e.Message.Contains("then it can be removed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_missing_or_changed_file_is_left_alone_and_shows_as_unavailable()
    {
        var system = await CreateSystemAsync();
        var changed = await OnDiskAsync(system.Id, "diagram.png", Png, recorded: [.. Png, 0]);
        var missing = await OnDiskAsync(system.Id, "runbook.png", content: null);
        var good = await OnDiskAsync(system.Id, "rack.png", Png);

        Assert.Equal(Png, await ReadAsync(changed, fromDiskToo: true));
        var result = await RunAsync();

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Finished, 1, 2), result);
        Assert.Null(await ReadAsync(changed, fromDiskToo: true));
        Assert.Null(await ReadAsync(missing, fromDiskToo: true));
        Assert.Equal(Png, await ReadAsync(good));
        Assert.True(File.Exists(Path.Combine(_storage.AttachmentsPath, changed)));
        Assert.Single(_log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("is not the file that was uploaded", StringComparison.Ordinal));
        Assert.Single(_log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("is missing from", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Once_it_has_finished_it_never_runs_again()
    {
        var system = await CreateSystemAsync();
        await OnDiskAsync(system.Id, "diagram.png", Png);
        Assert.Equal(AttachmentMoveOutcome.Finished, (await RunAsync()).Outcome);
        var later = await OnDiskAsync(system.Id, "later.png", Png);

        var again = await RunAsync();

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.AlreadyDone, 0, 0), again);
        Assert.Null(await ReadAsync(later, fromDiskToo: true));
    }

    [Fact]
    public async Task One_server_moves_at_a_time_and_another_takes_over_once_its_lease_runs_out()
    {
        var system = await CreateSystemAsync();
        var diagram = await OnDiskAsync(system.Id, "diagram.png", Png);
        await using (var db = Context())
        {
            db.Counters.Add(new CounterEntity { Name = AttachmentMove.LeaseCounter, Value = (Clock.GetUtcNow() + TimeSpan.FromMinutes(4)).UtcTicks });
            await db.SaveChangesAsync();
        }

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Busy, 0, 0), await RunAsync());
        Assert.Null(await ReadAsync(diagram));

        Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Finished, 1, 0), await RunAsync());
        Assert.Equal(Png, await ReadAsync(diagram));
        await using var read = Context();
        Assert.Equal(0, (await read.Counters.SingleAsync(c => c.Name == AttachmentMove.LeaseCounter)).Value);
    }

    [Fact]
    public async Task Until_it_has_finished_a_file_not_moved_yet_is_read_from_disk()
    {
        var system = await CreateSystemAsync();
        var diagram = await OnDiskAsync(system.Id, "diagram.png", Png);

        Assert.Equal(Png, await ReadAsync(diagram, fromDiskToo: true));
        Assert.Null(await ReadAsync(diagram));
        await RunAsync();

        File.Delete(Path.Combine(_storage.AttachmentsPath, diagram));
        Assert.Equal(Png, await ReadAsync(diagram, fromDiskToo: true));
    }

    [Fact]
    public async Task A_server_without_the_folder_leaves_the_move_to_one_that_has_it()
    {
        var system = await CreateSystemAsync();
        var diagram = await OnDiskAsync(system.Id, "diagram.png", Png);
        var elsewhere = new StorageOptions { AttachmentsPath = _storage.AttachmentsPath + "-not-here" };

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.NotHere, 0, 1), await RunAsync(elsewhere));
        Directory.CreateDirectory(elsewhere.AttachmentsPath);
        Assert.Equal(AttachmentMoveOutcome.NotHere, (await RunAsync(elsewhere)).Outcome);
        Directory.Delete(elsewhere.AttachmentsPath);

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Finished, 1, 0), await RunAsync());
        Assert.Equal(Png, await ReadAsync(diagram));
    }

    [Fact]
    public async Task With_nothing_to_move_it_finishes_on_any_server()
    {
        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Finished, 0, 0), await RunAsync());
        await using var db = Context();
        Assert.True(await AttachmentMove.IsFinishedAsync(db));
        Assert.DoesNotContain(_log.Entries, e => e.Level >= LogLevel.Warning);
    }
}
~~~~

In `tests/Vitals.Data.Tests/Search/AttachmentTextTests.cs`, replace:

~~~~csharp
    [Fact]
    public async Task The_pass_records_a_file_missing_from_storage()
    {
        var system = await CreateSystemAsync();
        var missing = await AddWithoutTextAsync(system.Id, "notes.txt", content: null);

        await using (var db = Context())
        {
            Assert.Equal(1, await Pass(db).RunAsync());
~~~~

with:

~~~~csharp
    [Fact]
    public async Task The_pass_records_a_file_missing_from_storage_once_files_have_moved_into_the_database()
    {
        var system = await CreateSystemAsync();
        var missing = await AddWithoutTextAsync(system.Id, "notes.txt", content: null);

        // Until the move from disk has finished, the file may be on another server's disk: it waits for a later start.
        await using (var db = Context())
        {
            Assert.Equal(0, await Pass(db).RunAsync());
        }

        Assert.Empty(await TextOfAsync(missing));
        await using (var db = Context())
        {
            db.Counters.Add(new CounterEntity { Name = AttachmentMove.FinishedCounter, Value = 0 });
            await db.SaveChangesAsync();
            Assert.Equal(1, await Pass(db).RunAsync());
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E " error " | sed -E "s/ \[[^]]*\]$//; s#^.*/(src|tests)/#\1/#" | sort -u | head -3
~~~~

Expected (the first compile errors):

~~~~text
tests/Vitals.Api.Tests/AttachmentMoveServiceTests.cs(50,48): error CS0103: The name 'AttachmentMove' does not exist in the current context
tests/Vitals.Api.Tests/AttachmentMoveServiceTests.cs(67,60): error CS0103: The name 'AttachmentMove' does not exist in the current context
tests/Vitals.Api.Tests/AttachmentMoveServiceTests.cs(74,43): error CS0103: The name 'AttachmentMove' does not exist in the current context
~~~~

- [ ] **Step 3: The move, its service, the fall-back and the text pass**

Create `src/Vitals.Api/Hosting/AttachmentMoveService.cs`:

~~~~csharp
using Vitals.Data.Attachments;

namespace Vitals.Api.Hosting;

/// <summary>
/// Runs the one-off move of the attachment files kept on disk before into the database (<see cref="AttachmentMove"/>),
/// in the background after startup. While another server holds the move's lease, or this server doesn't have the folder
/// the files were kept in, it checks again every minute, so it takes over if that server stops; a run that fails is
/// logged and tried again a minute later. Once the move has finished, on any server, it does nothing more.
/// </summary>
public sealed class AttachmentMoveService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<AttachmentMoveService> logger) : BackgroundService
{
    public static readonly TimeSpan RetryEvery = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        var told = AttachmentMoveOutcome.AlreadyDone;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<AttachmentMove>().RunAsync(stoppingToken);
                if (result.Outcome is AttachmentMoveOutcome.AlreadyDone or AttachmentMoveOutcome.Finished)
                {
                    return;
                }

                if (told != result.Outcome)
                {
                    told = result.Outcome;
                    if (result.Outcome == AttachmentMoveOutcome.NotHere)
                    {
                        logger.LogWarning(
                            "{Count} attachment files aren't in the database yet, and the folder they were kept in ({Setting}) isn't on this server or is empty: the server that has it moves them. Until then they show as unavailable on this one. This server checks again every minute.",
                            result.Unavailable,
                            "Storage:AttachmentsPath");
                    }
                    else
                    {
                        logger.LogInformation("Another server is moving attachments into the database; this one checks again every minute.");
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Attachments could not be moved into the database; trying again in a minute. Until they are, they are read from the folder they were kept in.");
            }

            try
            {
                await Task.Delay(RetryEvery, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
    builder.Services.AddHostedService<BulkExportSweeper>();
}
~~~~

with:

~~~~csharp
    builder.Services.AddHostedService<BulkExportSweeper>();
    builder.Services.AddHostedService<AttachmentMoveService>();
}
~~~~

Create `src/Vitals.Data/Attachments/AttachmentMove.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vitals.Data.Entities;
using Vitals.Data.Settings;

namespace Vitals.Data.Attachments;

/// <summary>How a run of the move went.</summary>
public enum AttachmentMoveOutcome
{
    /// <summary>It had finished before (on this server or another): nothing to do.</summary>
    AlreadyDone,

    /// <summary>Another server is moving the files (it holds the lease); try again later.</summary>
    Busy,

    /// <summary>
    /// Files wait to be moved, but this server doesn't have the folder they were kept in (or it is empty): a server that
    /// has it moves them. Try again later.
    /// </summary>
    NotHere,

    /// <summary>Every file was moved, or found missing or changed; the move won't run again.</summary>
    Finished,
}

/// <summary>What a run of the move did: how it went, how many files it moved and how many it couldn't.</summary>
public sealed record AttachmentMoveResult(AttachmentMoveOutcome Outcome, int Moved, int Unavailable);

/// <summary>
/// The one-off move of the files kept on disk before attachments moved into the database (the multi-server spec, 3.2):
/// every attachment, and the export theme's logos (the theme's and those waiting for a save), whose file isn't in the
/// database yet is copied from <see cref="StorageOptions.AttachmentsPath"/> into it, oldest first, each in one
/// transaction, and kept only when its size and SHA-256 are the ones its row recorded (a logo's size). A file that is
/// missing or has changed is logged and left alone: its attachment shows as unavailable until an editor uploads it
/// again. Files on disk are never deleted. Only a server that has the folder (with something in it) moves files, so a
/// server added after the upgrade never decides they are all missing. One server moves at a time: it holds a lease (a
/// counter holding when the lease ends, taken and renewed by a conditional update) and renews it before each file;
/// another server takes over once a lease has run out. Stopping VITALS gives the lease back. When every file has been
/// dealt with (or there was nothing to move) the move is recorded as finished, and from then on it costs one query a
/// start.
/// </summary>
public sealed class AttachmentMove(
    VitalsDbContext db,
    DatabaseAttachmentStore store,
    DiskAttachmentStore disk,
    ExportThemeService theme,
    IOptions<StorageOptions> options,
    TimeProvider clock,
    ILogger<AttachmentMove> logger)
{
    /// <summary>The counter that exists once the move has finished.</summary>
    public const string FinishedCounter = "Attachments:MovedToDatabase";

    /// <summary>The counter holding when the current lease ends (in ticks; 0 when nobody holds it).</summary>
    public const string LeaseCounter = "Attachments:MoveLease";

    /// <summary>How long a lease lasts unless it is renewed (it is renewed before each file).</summary>
    public static readonly TimeSpan LeaseLength = TimeSpan.FromMinutes(5);

    private long _lease;

    /// <summary>Whether the move has finished (on any server).</summary>
    public static Task<bool> IsFinishedAsync(VitalsDbContext db, CancellationToken cancellationToken = default) =>
        db.Counters.AnyAsync(c => c.Name == FinishedCounter, cancellationToken);

    /// <summary>
    /// Moves the files that aren't in the database yet, unless the move has finished, another server is moving them,
    /// or this server doesn't have the folder they were kept in.
    /// </summary>
    public async Task<AttachmentMoveResult> RunAsync(CancellationToken cancellationToken = default)
    {
        if (await IsFinishedAsync(db, cancellationToken))
        {
            return new AttachmentMoveResult(AttachmentMoveOutcome.AlreadyDone, 0, 0);
        }

        var waiting = (await PendingAsync(cancellationToken)).Count;
        if (waiting > 0 && !disk.HasFiles)
        {
            return new AttachmentMoveResult(AttachmentMoveOutcome.NotHere, 0, waiting);
        }

        if (!await TakeLeaseAsync(cancellationToken))
        {
            return new AttachmentMoveResult(AttachmentMoveOutcome.Busy, 0, 0);
        }

        var (moved, unavailable) = (0, 0);
        try
        {
            // Again under the lease: a server that held it before may have moved some meanwhile.
            foreach (var file in await PendingAsync(cancellationToken))
            {
                if (!await RenewLeaseAsync(cancellationToken))
                {
                    logger.LogWarning("Another server took over moving attachments into the database; this one stopped.");
                    return new AttachmentMoveResult(AttachmentMoveOutcome.Busy, moved, unavailable);
                }

                if (await MoveAsync(file.Id, file.StoragePath, file.SizeBytes, file.Sha256, cancellationToken))
                {
                    moved++;
                }
                else
                {
                    unavailable++;
                }
            }

            db.Counters.Add(new CounterEntity { Name = FinishedCounter, Value = moved });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // A server whose lease this one took after it ran out finished first.
                db.ChangeTracker.Clear();
            }
        }
        catch
        {
            await ReleaseLeaseAsync();
            throw;
        }

        await ReleaseLeaseAsync();
        if (moved + unavailable > 0)
        {
            logger.LogWarning(
                "Moved {Moved} attachment files from {Folder} into the database; {Unavailable} could not be moved (see the warnings above) and show as unavailable until they are uploaded again. VITALS no longer reads {Folder}: keep a copy until the attachments have been checked, then it can be removed.",
                moved,
                options.Value.AttachmentsPath,
                unavailable,
                options.Value.AttachmentsPath);
        }

        return new AttachmentMoveResult(AttachmentMoveOutcome.Finished, moved, unavailable);
    }

    /// <summary>The files not in the database yet: attachments, oldest first, then the theme's logos.</summary>
    private async Task<List<(Guid? Id, string StoragePath, long SizeBytes, string? Sha256)>> PendingAsync(CancellationToken cancellationToken)
    {
        var inDatabase = (await db.AttachmentChunks.AsNoTracking().Where(c => c.ChunkIndex == 0).Select(c => c.FileId).ToListAsync(cancellationToken)).ToHashSet();
        var attachments = await db.Attachments.AsNoTracking()
            .OrderBy(a => a.UploadedAt)
            .Select(a => new { a.Id, a.StoragePath, a.SizeBytes, a.Sha256 })
            .ToListAsync(cancellationToken);
        return [.. attachments.Select(a => (Id: (Guid?)a.Id, a.StoragePath, a.SizeBytes, Sha256: (string?)a.Sha256))
            .Concat((await theme.StoredLogosAsync(cancellationToken)).Select(l => (Id: (Guid?)null, StoragePath: l.Id.ToString("N"), l.SizeBytes, Sha256: (string?)null)))
            .Where(f => !Guid.TryParseExact(f.StoragePath, "N", out var id) || !inDatabase.Contains(id))];
    }

    /// <summary>Copies one file into the database, keeping it only when it is the file its row recorded. False when it couldn't be.</summary>
    private async Task<bool> MoveAsync(Guid? attachmentId, string storagePath, long sizeBytes, string? sha256, CancellationToken cancellationToken)
    {
        Stream? content;
        try
        {
            content = disk.OpenRead(storagePath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The file {StoragePath} could not be read from {Folder}, so it was not moved into the database and shows as unavailable.", storagePath, options.Value.AttachmentsPath);
            return false;
        }

        if (content is null)
        {
            logger.LogWarning("The file {StoragePath} is missing from {Folder}, so it was not moved into the database and shows as unavailable.", storagePath, options.Value.AttachmentsPath);
            return false;
        }

        StoredFile? kept;
        await using (content)
        {
            kept = await store.WriteAsync(
                storagePath,
                content,
                sizeBytes,
                written => written.SizeBytes == sizeBytes && (sha256 is null || string.Equals(written.Sha256, sha256, StringComparison.OrdinalIgnoreCase)),
                cancellationToken);
        }

        if (kept is null)
        {
            logger.LogWarning("The file {StoragePath} in {Folder} is not the file that was uploaded (its size or SHA-256 differs), so it was not moved into the database and shows as unavailable.", storagePath, options.Value.AttachmentsPath);
            return false;
        }

        // An attachment deleted (or a logo replaced) while its file was copied leaves nothing behind.
        var stillUsed = attachmentId is { } id
            ? await db.Attachments.AnyAsync(a => a.Id == id && a.StoragePath == storagePath, cancellationToken)
            : (await theme.StoredLogosAsync(cancellationToken)).Any(l => l.Id.ToString("N") == storagePath);
        if (!stillUsed)
        {
            await store.DeleteAsync(storagePath, cancellationToken);
        }

        return true;
    }

    private async Task<bool> TakeLeaseAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcTicks;
        var held = await db.Counters.AsNoTracking().Where(c => c.Name == LeaseCounter).Select(c => (long?)c.Value).SingleOrDefaultAsync(cancellationToken);
        if (held > now)
        {
            return false;
        }

        var lease = NewLease();
        if (held is null)
        {
            db.Counters.Add(new CounterEntity { Name = LeaseCounter, Value = lease });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Another server took it first.
                db.ChangeTracker.Clear();
                return false;
            }

            db.ChangeTracker.Clear();
        }
        else if (await db.Counters.Where(c => c.Name == LeaseCounter && c.Value == held).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, lease), cancellationToken) == 0)
        {
            return false;
        }

        _lease = lease;
        return true;
    }

    private async Task<bool> RenewLeaseAsync(CancellationToken cancellationToken)
    {
        var lease = NewLease();
        if (await db.Counters.Where(c => c.Name == LeaseCounter && c.Value == _lease).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, lease), cancellationToken) == 0)
        {
            return false;
        }

        _lease = lease;
        return true;
    }

    /// <summary>Lets another server take the lease at once (when it is still this one's).</summary>
    private async Task ReleaseLeaseAsync()
    {
        try
        {
            await db.Counters.Where(c => c.Name == LeaseCounter && c.Value == _lease).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, 0L), CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The lease on moving attachments into the database could not be given back; another server takes over when it runs out.");
        }
    }

    /// <summary>When a lease taken now ends, in ticks, with a random part below a millisecond so two servers never hold the same value.</summary>
    private long NewLease()
    {
        var until = (clock.GetUtcNow() + LeaseLength).UtcTicks;
        return until - (until % TimeSpan.TicksPerMillisecond) + Random.Shared.NextInt64(1, TimeSpan.TicksPerMillisecond);
    }
}
~~~~

In `src/Vitals.Data/Attachments/AttachmentStore.cs`, replace:

~~~~csharp
    public string Root => Path.GetFullPath(options.Value.AttachmentsPath);
~~~~

with:

~~~~csharp
    public string Root => Path.GetFullPath(options.Value.AttachmentsPath);

    /// <summary>Whether the folder is on this server and holds anything.</summary>
    public bool HasFiles => Directory.Exists(Root) && Directory.EnumerateFileSystemEntries(Root).Any();
~~~~

In `src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs`, replace:

~~~~csharp
/// <item>Deleting removes the chunks through the caller's context, so in the caller's transaction when it has one.</item>
/// </list>
/// </summary>
public sealed partial class DatabaseAttachmentStore(VitalsDbContext db, ILogger<DatabaseAttachmentStore>? logger = null) : IAttachmentStore
{
~~~~

with:

~~~~csharp
/// <item>Deleting removes the chunks through the caller's context, so in the caller's transaction when it has one.</item>
/// <item>Until the one-off move of the files kept on disk before has finished (<see cref="AttachmentMove"/>), a file
/// not in the database yet is read from that folder (<paramref name="legacy"/>), as it was before.</item>
/// </list>
/// </summary>
public sealed partial class DatabaseAttachmentStore(VitalsDbContext db, DiskAttachmentStore? legacy = null, ILogger<DatabaseAttachmentStore>? logger = null) : IAttachmentStore
{
~~~~

In `src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs`, replace:

~~~~csharp
    /// <summary>The stored file, open for reading, or null when it is missing (or damaged, which is logged).</summary>
    public async Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default)
~~~~

with:

~~~~csharp
    /// <summary>
    /// The stored file, open for reading, or null when it is missing (or damaged, which is logged). While the move of the
    /// files kept on disk before hasn't finished, a file not in the database yet is read from disk.
    /// </summary>
    public async Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default)
~~~~

In `src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs`, replace:

~~~~csharp
        {
            return null;
        }
~~~~

with:

~~~~csharp
        {
            return legacy is not null && !await AttachmentMove.IsFinishedAsync(db, cancellationToken) ? legacy.OpenRead(storagePath) : null;
        }
~~~~

In `src/Vitals.Data/Search/AttachmentTextPass.cs`, replace:

~~~~csharp
/// replaces the claim, in one save with its change feed row, so
/// the index picks it up. A file missing from storage is recorded as Failed with the reason. The attachment deleted
/// meanwhile makes that one save fail, and the pass goes on. Once every attachment has text it finds nothing to do,
~~~~

with:

~~~~csharp
/// replaces the claim, in one save with its change feed row, so
/// the index picks it up. A file missing from storage is recorded as Failed with the reason, once the move of files
/// from disk into the database has finished (until then the file may be on another server's disk, so it is left for a
/// later start, and its claim given back). The attachment deleted
/// meanwhile makes that one save fail, and the pass goes on. Once every attachment has text it finds nothing to do,
~~~~

In `src/Vitals.Data/Search/AttachmentTextPass.cs`, replace:

~~~~csharp
            var busy = rows.SingleOrDefault();
            var claim = busy ?? new AttachmentTextEntity { AttachmentId = id, Page = 0 };
~~~~

with:

~~~~csharp
            var busy = rows.SingleOrDefault();
            var busyReason = busy?.Reason;
            var claim = busy ?? new AttachmentTextEntity { AttachmentId = id, Page = 0 };
~~~~

In `src/Vitals.Data/Search/AttachmentTextPass.cs`, replace:

~~~~csharp
            ExtractedText text;
            try
~~~~

with:

~~~~csharp
            ExtractedText? text;
            try
~~~~

In `src/Vitals.Data/Search/AttachmentTextPass.cs`, replace:

~~~~csharp
                throw;
            }
~~~~

with:

~~~~csharp
                throw;
            }

            if (text is null)
            {
                // Not in the database yet, and not on this server's disk: give the file back for a later start.
                if (busy is null)
                {
                    db.AttachmentText.Remove(claim);
                }
                else
                {
                    (claim.Status, claim.Reason) = (ExtractionStatus.Busy, busyReason);
                }

                await db.SaveChangesAsync(CancellationToken.None);
                continue;
            }
~~~~

In `src/Vitals.Data/Search/AttachmentTextPass.cs`, replace:

~~~~csharp
    private async Task<ExtractedText> ReadAsync(AttachmentEntity attachment, CancellationToken cancellationToken)
    {
~~~~

with:

~~~~csharp
    /// <summary>The file's text, or null when its file isn't readable here yet (the move from disk hasn't finished).</summary>
    private async Task<ExtractedText?> ReadAsync(AttachmentEntity attachment, CancellationToken cancellationToken)
    {
~~~~

In `src/Vitals.Data/Search/AttachmentTextPass.cs`, replace:

~~~~csharp
        await using var content = opened;
        if (content is null)
~~~~

with:

~~~~csharp
        await using var content = opened;
        if (content is null && !await AttachmentMove.IsFinishedAsync(db, cancellationToken))
        {
            return null;
        }

        if (content is null)
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<IAttachmentStore, DatabaseAttachmentStore>();
        services.TryAddScoped<AttachmentService>();
~~~~

with:

~~~~csharp
        services.TryAddScoped<AuditService>();
        services.TryAddSingleton<DiskAttachmentStore>();
        services.TryAddScoped<DatabaseAttachmentStore>();
        services.TryAddScoped<IAttachmentStore>(provider => provider.GetRequiredService<DatabaseAttachmentStore>());
        services.TryAddScoped<AttachmentMove>();
        services.TryAddScoped<AttachmentService>();
~~~~

In `src/Vitals.Data/Settings/ExportThemeService.cs`, replace:

~~~~csharp
        return new LoadedExportTheme(content is null ? theme with { Logo = null } : theme, content);
    }
~~~~

with:

~~~~csharp
        return new LoadedExportTheme(content is null ? theme with { Logo = null } : theme, content);
    }

    /// <summary>The logos whose files are kept: the theme's, and those uploaded and waiting for a save.</summary>
    public async Task<IReadOnlyList<ExportThemeLogo>> StoredLogosAsync(CancellationToken cancellationToken = default)
    {
        var current = Values(await ReadAsync<StoredTheme>(ThemeKey, cancellationToken)).Logo;
        var uploads = await db.AppSettings.AsNoTracking().Where(s => s.Key.StartsWith(LogoUploadPrefix)).Select(s => s.Value).ToListAsync(cancellationToken);
        return [.. uploads.Select(value => Parse<StoredLogo>(value)?.ToLogo()).Prepend(current).OfType<ExportThemeLogo>().DistinctBy(l => l.Id)];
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
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   739, Skipped:     0, Total:   739
Passed!  - Failed:     0, Passed:   811, Skipped:     0, Total:   811
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Api/Hosting/AttachmentMoveService.cs
git add src/Vitals.Data/Attachments/AttachmentMove.cs
git add tests/Vitals.Api.Tests/AttachmentMoveServiceTests.cs
git add tests/Vitals.Data.Tests/Attachments/AttachmentMoveTests.cs
git add src/Vitals.Api/Program.cs
git add src/Vitals.Data/Attachments/AttachmentStore.cs
git add src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs
git add src/Vitals.Data/Search/AttachmentTextPass.cs
git add src/Vitals.Data/ServiceCollectionExtensions.cs
git add src/Vitals.Data/Settings/ExportThemeService.cs
git add tests/Vitals.Data.Tests/Search/AttachmentTextTests.cs
git commit -q -F - <<'EOF'
feat(data): the one-off move of attachment files from disk into the database, one server at a time under a lease, each checked by its size and SHA-256; files not moved yet are read from disk until it finishes

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 6: "File unavailable"

Decision 70. A record's attachments say whether each file can be read (`available`), from one query for the record's
files; the Attachments panel lists an unavailable one with the files, tagged, with nothing to open or download. The
client's types are regenerated, and the specs' attachment fixtures gain `available: true`.

**Files:**
- Modify: `client/src/app/records/attachments/attachments-panel.ts`, `client/src/styles/files.css`, `src/Vitals.Api/Contracts/AttachmentContracts.cs`, `src/Vitals.Data/Attachments/AttachmentService.cs`, `src/Vitals.Data/Attachments/AttachmentStore.cs`, `src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs`
- Test: `client/src/app/fields/types/attachment.spec.ts`, `client/src/app/records/attachments/attachments-panel.spec.ts`, `client/src/app/records/attachments/uploads.spec.ts`, `client/src/app/records/export-dialog.spec.ts`, `client/src/app/records/record-page.spec.ts`, `tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs`, `tests/Vitals.Data.Tests/Attachments/AttachmentMoveTests.cs`, `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`

- [ ] **Step 1: The failing tests**

In `client/src/app/fields/types/attachment.spec.ts`, replace:

~~~~ts
  uploadedBy: 'Marcus Lee',
};
~~~~

with:

~~~~ts
  uploadedBy: 'Marcus Lee',
  available: true,
};
~~~~

In `client/src/app/records/attachments/attachments-panel.spec.ts`, replace:

~~~~ts
  id: '0199b1a0-0000-7000-8000-00000000d1a6', recordId: HARBOR_ID, fileName: 'harbor-architecture.png', contentType: 'image/png',
  sizeBytes: 188_416, sha256: 'ab', inline: true, uploadedAt: '2026-09-02T15:00:00Z', uploadedBy: 'Dana Whitfield',
};
~~~~

with:

~~~~ts
  id: '0199b1a0-0000-7000-8000-00000000d1a6', recordId: HARBOR_ID, fileName: 'harbor-architecture.png', contentType: 'image/png',
  sizeBytes: 188_416, sha256: 'ab', inline: true, uploadedAt: '2026-09-02T15:00:00Z', uploadedBy: 'Dana Whitfield', available: true,
};
~~~~

In `client/src/app/records/attachments/attachments-panel.spec.ts`, replace:

~~~~ts
    expect(page.querySelector('.files a')?.hasAttribute('download')).toBe(true);
  });
~~~~

with:

~~~~ts
    expect(page.querySelector('.files a')?.hasAttribute('download')).toBe(true);
  });

  it('lists an unavailable file with the files, with nothing to open or download but Delete', async () => {
    const { fixture, page } = await render();
    fixture.componentInstance.files.set([{ ...diagram, available: false }, runbook]);
    await fixture.whenStable();

    expect(page.querySelector('.figure')).toBeNull();
    expect(words(page.querySelector('.files li'))).toBe('PNG harbor-architecture.png PNG image · 184 KB Added Sep 2 by Dana Whitfield Used in Long description File unavailable: upload it again');
    expect(page.querySelector('.files li button')?.getAttribute('aria-label')).toBe('Delete harbor-architecture.png');
    expect(page.querySelectorAll('.files a')).toHaveLength(1);
    expect(page.querySelector('.files a')?.getAttribute('href')).toBe(`/api/v1/attachments/${runbook.id}`);
  });
~~~~

In `client/src/app/records/attachments/uploads.spec.ts`, replace:

~~~~ts
const file = (name: string, size = 1000) => new File([new Uint8Array(size)], name);
const attachment = (name: string): Attachment => ({ id: `a-${name}`, recordId: RECORD, fileName: name, contentType: 'application/pdf', sizeBytes: 1000, sha256: 'x', inline: false, uploadedAt: '2026-10-03T12:00:00Z', uploadedBy: 'Marcus Lee' });
~~~~

with:

~~~~ts
const file = (name: string, size = 1000) => new File([new Uint8Array(size)], name);
const attachment = (name: string): Attachment => ({ id: `a-${name}`, recordId: RECORD, fileName: name, contentType: 'application/pdf', sizeBytes: 1000, sha256: 'x', inline: false, uploadedAt: '2026-10-03T12:00:00Z', uploadedBy: 'Marcus Lee', available: true });
~~~~

In `client/src/app/records/export-dialog.spec.ts`, replace:

~~~~ts
  uploadedBy: 'Dana Whitfield',
});
~~~~

with:

~~~~ts
  uploadedBy: 'Dana Whitfield',
  available: true,
});
~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
  id: '0199b1a0-0000-7000-8000-00000000d1a6', recordId: HARBOR_ID, fileName: 'harbor-architecture.png', contentType: 'image/png',
  sizeBytes: 188_416, sha256: 'ab', inline: true, uploadedAt: '2026-09-30T15:00:00Z', uploadedBy: 'Marcus Lee',
};
~~~~

with:

~~~~ts
  id: '0199b1a0-0000-7000-8000-00000000d1a6', recordId: HARBOR_ID, fileName: 'harbor-architecture.png', contentType: 'image/png',
  sizeBytes: 188_416, sha256: 'ab', inline: true, uploadedAt: '2026-09-30T15:00:00Z', uploadedBy: 'Marcus Lee', available: true,
};
~~~~

In `tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs`, replace:

~~~~csharp
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);
        Assert.Equal(attachment.Id(), Assert.Single((await reader.Client.GetFromJsonAsync<JsonArray>(Url(system)))!)!.Id());
        var download = await reader.Client.GetAsync($"/api/v1/attachments/{attachment.Id()}");
~~~~

with:

~~~~csharp
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);
        var listed = Assert.Single((await reader.Client.GetFromJsonAsync<JsonArray>(Url(system)))!)!;
        Assert.Equal((attachment.Id(), true, true), (listed.Id(), listed["available"]!.GetValue<bool>(), attachment["available"]!.GetValue<bool>()));
        var download = await reader.Client.GetAsync($"/api/v1/attachments/{attachment.Id()}");
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentMoveTests.cs`, replace:

~~~~csharp
    }

    [Fact]
    public async Task Files_on_disk_move_into_the_database_checked_and_stay_on_disk()
~~~~

with:

~~~~csharp
    }

    private async Task<List<string>> ListAsync(Guid recordId)
    {
        await using var db = Context();
        var service = new AttachmentService(db, new DatabaseAttachmentStore(db, Disk), Options.Create(_storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
        return [.. (await service.ListAsync(recordId)).Value!.Select(a => $"{a.FileName} {a.Available}").Order(StringComparer.Ordinal)];
    }

    [Fact]
    public async Task Files_on_disk_move_into_the_database_checked_and_stay_on_disk()
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentMoveTests.cs`, replace:

~~~~csharp
        Assert.Single(_log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("is missing from", StringComparison.Ordinal));
    }
~~~~

with:

~~~~csharp
        Assert.Single(_log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("is missing from", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_record_lists_a_file_that_could_not_be_moved_as_unavailable()
    {
        var system = await CreateSystemAsync();
        await OnDiskAsync(system.Id, "changed.png", Png, recorded: [.. Png, 0]);
        await OnDiskAsync(system.Id, "missing.png", content: null);
        await OnDiskAsync(system.Id, "good.png", Png);

        var before = await ListAsync(system.Id);
        await RunAsync();
        var after = await ListAsync(system.Id);

        Assert.Equal(["changed.png True", "good.png True", "missing.png False"], before);
        Assert.Equal(["changed.png False", "good.png True", "missing.png False"], after);
    }
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
            FailToDelete ? throw new IOException("The file is locked.") : inner.DeleteAsync(storagePath, cancellationToken);
    }
~~~~

with:

~~~~csharp
            FailToDelete ? throw new IOException("The file is locked.") : inner.DeleteAsync(storagePath, cancellationToken);

        public Task<IReadOnlySet<string>> WhichExistAsync(IReadOnlyCollection<string> storagePaths, CancellationToken cancellationToken = default) =>
            inner.WhichExistAsync(storagePaths, cancellationToken);
    }
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default) => inner.DeleteAsync(storagePath, cancellationToken);
    }
~~~~

with:

~~~~csharp
        public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default) => inner.DeleteAsync(storagePath, cancellationToken);

        public Task<IReadOnlySet<string>> WhichExistAsync(IReadOnlyCollection<string> storagePaths, CancellationToken cancellationToken = default) =>
            inner.WhichExistAsync(storagePaths, cancellationToken);
    }
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E " error " | sed -E "s/ \[[^]]*\]$//; s#^.*/(src|tests)/#\1/#" | sort -u | head -3
~~~~

Expected (the first compile errors):

~~~~text
tests/Vitals.Data.Tests/Attachments/AttachmentMoveTests.cs(89,93): error CS1061: 'AttachmentDetails' does not contain a definition for 'Available' and no accessible extension method 'Available' accepting a first argument of type 'AttachmentDetails' could be found (are you missing a using directive or an assembly reference?)
tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs(462,19): error CS1061: 'IAttachmentStore' does not contain a definition for 'WhichExistAsync' and no accessible extension method 'WhichExistAsync' accepting a first argument of type 'IAttachmentStore' could be found (are you missing a using directive or an assembly reference?)
tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs(475,19): error CS1061: 'IAttachmentStore' does not contain a definition for 'WhichExistAsync' and no accessible extension method 'WhichExistAsync' accepting a first argument of type 'IAttachmentStore' could be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: Availability in the store, the service, the contract and the panel**

In `client/src/app/records/attachments/attachments-panel.ts`, replace:

~~~~ts
 * files to download, each saying where the record uses it. Deleting asks first, and a file still in use says where
 * instead.
 */
~~~~

with:

~~~~ts
 * files to download, each saying where the record uses it. Deleting asks first, and a file still in use says where
 * instead. A file that couldn't be moved into the database (the multi-server spec, 3.2) is listed with the files, as
 * unavailable, with nothing to open or download, until an editor uploads it again.
 */
~~~~

In `client/src/app/records/attachments/attachments-panel.ts`, replace:

~~~~ts
              <span class="file__act">
                <a class="btn btn--sm" [href]="file.url" download><app-icon name="download" size="xs" />Download<span class="sr-only"> {{ file.attachment.fileName }}</span></a>
                @if (canEdit()) {
~~~~

with:

~~~~ts
              <span class="file__act">
                @if (file.attachment.available) {
                  <a class="btn btn--sm" [href]="file.url" download><app-icon name="download" size="xs" />Download<span class="sr-only"> {{ file.attachment.fileName }}</span></a>
                } @else {
                  <span class="file__gone">File unavailable: upload it again</span>
                }
                @if (canEdit()) {
~~~~

In `client/src/app/records/attachments/attachments-panel.ts`, replace:

~~~~ts
  protected readonly images = computed(() => this.shown().filter((f) => f.attachment.inline && INLINE.has(extensionOf(f.attachment.fileName))));
  protected readonly others = computed(() => this.shown().filter((f) => !this.images().includes(f)));
~~~~

with:

~~~~ts
  protected readonly images = computed(() => this.shown().filter((f) => f.attachment.available && f.attachment.inline && INLINE.has(extensionOf(f.attachment.fileName))));
  protected readonly others = computed(() => this.shown().filter((f) => !this.images().includes(f)));
~~~~

In `client/src/styles/files.css`, replace:

~~~~css
/* The field that holds files on the edit page */
~~~~

with:

~~~~css
/* A file that couldn't be moved into the database: nothing to open until it is uploaded again. */
.file__gone {
  display: inline-flex; align-items: center; padding: 0 var(--s-1);
  border: var(--line) solid var(--c-amber-line); border-radius: var(--r-1); background: var(--c-amber-soft);
  color: var(--c-ink); font-size: var(--fs-xs); white-space: nowrap;
}

/* The field that holds files on the edit page */
~~~~

In `src/Vitals.Api/Contracts/AttachmentContracts.cs`, replace:

~~~~csharp
/// <param name="Inline">True for PNG, JPEG, GIF and WebP images, which browsers may show in place; everything else downloads.</param>
public sealed record AttachmentResponse(
~~~~

with:

~~~~csharp
/// <param name="Inline">True for PNG, JPEG, GIF and WebP images, which browsers may show in place; everything else downloads.</param>
/// <param name="Available">False when its file couldn't be moved into the database (it was missing or had changed): it can't be downloaded until an editor uploads it again.</param>
public sealed record AttachmentResponse(
~~~~

In `src/Vitals.Api/Contracts/AttachmentContracts.cs`, replace:

~~~~csharp
    DateTime UploadedAt,
    string UploadedBy)
{
    public static AttachmentResponse From(AttachmentDetails a) =>
        new(a.Id, a.RecordId, a.FileName, a.ContentType, a.SizeBytes, a.Sha256, a.Inline, a.UploadedAt, a.UploadedBy);
}
~~~~

with:

~~~~csharp
    DateTime UploadedAt,
    string UploadedBy,
    bool Available)
{
    public static AttachmentResponse From(AttachmentDetails a) =>
        new(a.Id, a.RecordId, a.FileName, a.ContentType, a.SizeBytes, a.Sha256, a.Inline, a.UploadedAt, a.UploadedBy, a.Available);
}
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
/// <summary>An attachment's metadata. <see cref="Inline"/>: browsers may show it in place (PNG, JPEG, GIF and WebP images).</summary>
public sealed record AttachmentDetails(
~~~~

with:

~~~~csharp
/// <summary>
/// An attachment's metadata. <see cref="Inline"/>: browsers may show it in place (PNG, JPEG, GIF and WebP images).
/// <see cref="Available"/>: its file can be read; false for a file the move into the database found missing or changed,
/// until an editor uploads it again.
/// </summary>
public sealed record AttachmentDetails(
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
    DateTime UploadedAt,
    string UploadedBy);
~~~~

with:

~~~~csharp
    DateTime UploadedAt,
    string UploadedBy,
    bool Available = true);
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
    /// <summary>A record's attachments, newest first.</summary>
    public async Task<OperationResult<IReadOnlyList<AttachmentDetails>>> ListAsync(Guid recordId, CancellationToken cancellationToken = default)
~~~~

with:

~~~~csharp
    /// <summary>A record's attachments, newest first, each saying whether its file can be read.</summary>
    public async Task<OperationResult<IReadOnlyList<AttachmentDetails>>> ListAsync(Guid recordId, CancellationToken cancellationToken = default)
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
        var attachments = await db.Attachments.AsNoTracking().Where(a => a.RecordId == recordId).ToListAsync(cancellationToken);
        return OperationResult<IReadOnlyList<AttachmentDetails>>.Ok(attachments
            .OrderByDescending(a => a.UploadedAt)
            .ThenBy(a => a.FileName, StringComparer.OrdinalIgnoreCase)
            .Select(ToDetails)
            .ToList());
~~~~

with:

~~~~csharp
        var attachments = await db.Attachments.AsNoTracking().Where(a => a.RecordId == recordId).ToListAsync(cancellationToken);
        var available = await store.WhichExistAsync([.. attachments.Select(a => a.StoragePath)], cancellationToken);
        return OperationResult<IReadOnlyList<AttachmentDetails>>.Ok(attachments
            .OrderByDescending(a => a.UploadedAt)
            .ThenBy(a => a.FileName, StringComparer.OrdinalIgnoreCase)
            .Select(a => ToDetails(a) with { Available = available.Contains(a.StoragePath) })
            .ToList());
~~~~

In `src/Vitals.Data/Attachments/AttachmentStore.cs`, replace:

~~~~csharp
    Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default);
}
~~~~

with:

~~~~csharp
    Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default);

    /// <summary>Which of these files can be read (names that aren't the store's never can).</summary>
    Task<IReadOnlySet<string>> WhichExistAsync(IReadOnlyCollection<string> storagePaths, CancellationToken cancellationToken = default);
}
~~~~

In `src/Vitals.Data/Attachments/AttachmentStore.cs`, replace:

~~~~csharp
    public Stream? OpenRead(string storagePath)
~~~~

with:

~~~~csharp
    /// <summary>Whether a file of this name is in the folder.</summary>
    public bool Exists(string storagePath) => File.Exists(PathOf(storagePath));

    public Stream? OpenRead(string storagePath)
~~~~

In `src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs`, replace:

~~~~csharp
        return db.AttachmentChunks.Where(c => c.FileId == fileId).ExecuteDeleteAsync(cancellationToken);
    }
~~~~

with:

~~~~csharp
        return db.AttachmentChunks.Where(c => c.FileId == fileId).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// Which of these files can be read: those in the database and, until the move has finished, those still only on
    /// disk. One query for the database's.
    /// </summary>
    public async Task<IReadOnlySet<string>> WhichExistAsync(IReadOnlyCollection<string> storagePaths, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(storagePaths);
        var names = storagePaths.Where(p => GeneratedName().IsMatch(p)).Distinct(StringComparer.Ordinal).ToList();
        var ids = names.Select(p => Guid.ParseExact(p, "N")).ToList();
        var stored = await db.AttachmentChunks.AsNoTracking().Where(c => c.ChunkIndex == 0 && ids.Contains(c.FileId)).Select(c => c.FileId).ToListAsync(cancellationToken);
        var found = stored.Select(id => id.ToString("N")).ToHashSet(StringComparer.Ordinal);
        if (legacy is not null && found.Count < names.Count && !await AttachmentMove.IsFinishedAsync(db, cancellationToken))
        {
            found.UnionWith(names.Where(p => !found.Contains(p) && legacy.Exists(p)));
        }

        return found;
    }
~~~~

Then regenerate the client's types and run the client's checks:

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
(cd client && npm run generate:api > /dev/null && git diff --stat -- src/app/api/schema.d.ts | tail -1 && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1)
~~~~

Expected (`schema.d.ts` gains `available: boolean;` on `AttachmentResponse`; the client has one more test):

~~~~text
    0 Error(s)
    0 Warning(s)
 1 file changed, 1 insertion(+)
      Tests  666 passed (666)
All files pass linting.
src/app/api/schema.d.ts matches the API.
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
Passed!  - Failed:     0, Passed:   811, Skipped:     0, Total:   811
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/api/schema.d.ts
git add client/src/app/fields/types/attachment.spec.ts
git add client/src/app/records/attachments/attachments-panel.spec.ts
git add client/src/app/records/attachments/attachments-panel.ts
git add client/src/app/records/attachments/uploads.spec.ts
git add client/src/app/records/export-dialog.spec.ts
git add client/src/app/records/record-page.spec.ts
git add client/src/styles/files.css
git add src/Vitals.Api/Contracts/AttachmentContracts.cs
git add src/Vitals.Data/Attachments/AttachmentService.cs
git add src/Vitals.Data/Attachments/AttachmentStore.cs
git add src/Vitals.Data/Attachments/DatabaseAttachmentStore.cs
git add tests/Vitals.Api.Tests/AttachmentEndpointsTests.cs
git add tests/Vitals.Data.Tests/Attachments/AttachmentMoveTests.cs
git add tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs
git commit -q -F - <<'EOF'
feat: an attachment whose file couldn't be moved into the database is listed as unavailable (available in the API; "File unavailable" on the record's page); client types regenerated

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 7: Data-protection keys in the database

Decision 71. The keys behind sign-in cookies and antiforgery tokens are kept in `DataProtectionKeys` under the
application name `VITALS`, so what one server protects another reads; a certificate encrypts them at rest, and a
setting that names no usable certificate stops startup saying why; without a certificate the API warns at every start
outside Development. The tests make a self-signed certificate of their own.

**Files:**
- Create: `src/Vitals.Api/Hosting/DataProtectionSetup.cs`
- Modify: `src/Vitals.Api/Auth/AuthSetup.cs`, `src/Vitals.Api/Hosting/StartupWork.cs`
- Test: `tests/Vitals.Api.Tests/DataProtectionTests.cs`, `tests/Vitals.Api.Tests/StartupLoggingTests.cs`

- [ ] **Step 1: The failing tests**

Create `tests/Vitals.Api.Tests/DataProtectionTests.cs`:

~~~~csharp
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Data;

namespace Vitals.Api.Tests;

/// <summary>
/// The data-protection keys every server shares, in the database (the multi-server spec, 3.1): one server reads what
/// another protected, and a certificate encrypts them at rest.
/// </summary>
public sealed class DataProtectionTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>, IDisposable
{
    private const string Purpose = "Vitals.Api.Tests.DataProtection";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private (string, string?) Database => ("ConnectionStrings:Vitals", $"Data Source={Path.Combine(_folder, "vitals.db")};Pooling=False");

    private WebApplicationFactory<Program> Server(params (string Key, string? Value)[] settings) =>
        factory.With([Database, (DataProtectionSetup.DatabaseKeysInTestsKey, "true"), .. settings]);

    private static IDataProtector Protector(WebApplicationFactory<Program> host) =>
        host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

    private static async Task<List<string>> KeysAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().DataProtectionKeys.Select(k => k.Xml!).ToListAsync();
    }

    /// <summary>A self-signed certificate with its private key, in a PFX file with a password.</summary>
    private string CertificateFile(string password)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=VITALS data protection test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "keys.pfx");
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, password));
        return path;
    }

    [Fact]
    public async Task What_one_server_protects_another_reads_and_the_keys_are_in_the_database()
    {
        await using var first = Server();
        await using var second = Server();

        var protectedOnFirst = Protector(first).Protect("signed in on the first server");

        Assert.Equal("signed in on the first server", Protector(second).Unprotect(protectedOnFirst));
        Assert.NotEmpty(await KeysAsync(first));
        Assert.All(await KeysAsync(first), xml => Assert.Contains("<value>", xml, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_certificate_encrypts_the_keys_at_rest_and_every_server_with_it_reads_them()
    {
        var pfx = CertificateFile("pfx-Pass-1");
        await using var first = Server(("DataProtection:CertificatePath", pfx), ("DataProtection:CertificatePassword", "pfx-Pass-1"));
        await using var second = Server(("DataProtection:CertificatePath", pfx), ("DataProtection:CertificatePassword", "pfx-Pass-1"));

        var protectedOnFirst = Protector(first).Protect("signed in on the first server");

        Assert.Equal("signed in on the first server", Protector(second).Unprotect(protectedOnFirst));
        Assert.All(await KeysAsync(first), xml =>
        {
            Assert.Contains("EncryptedXmlDecryptor", xml, StringComparison.Ordinal);
            Assert.DoesNotContain("<value>", xml, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("missing", "DataProtection:CertificatePath is {missing}, but there is no such file.")]
    [InlineData("both", "Set DataProtection:CertificateThumbprint or DataProtection:CertificatePath, not both.")]
    [InlineData("thumbprint", "DataProtection:CertificateThumbprint is 00112233445566778899AABBCCDDEEFF00112233, but no certificate with that thumbprint and its private key is in the CurrentUser or LocalMachine personal (My) store that VITALS' account can read.")]
    [InlineData("password", "DataProtection:CertificatePath is {pfx}, but it can't be read as a PFX (PKCS #12) file with DataProtection:CertificatePassword.")]
    public void A_certificate_setting_that_names_no_usable_certificate_stops_startup_saying_why(string problem, string message)
    {
        var pfx = CertificateFile("pfx-Pass-1");
        var missing = Path.Combine(_folder, "nothing.pfx");
        (string, string?)[] settings = problem switch
        {
            "missing" => [("DataProtection:CertificatePath", missing)],
            "both" => [("DataProtection:CertificatePath", pfx), ("DataProtection:CertificateThumbprint", "00112233445566778899AABBCCDDEEFF00112233")],
            "thumbprint" => [("DataProtection:CertificateThumbprint", "00 11 22 33 44 55 66 77 88 99 aa bb cc dd ee ff 00 11 22 33")],
            _ => [("DataProtection:CertificatePath", pfx), ("DataProtection:CertificatePassword", "wrong")],
        };

        var error = Assert.Throws<InvalidOperationException>(() => Server(settings).CreateClient());

        Assert.Equal(message.Replace("{missing}", missing, StringComparison.Ordinal).Replace("{pfx}", pfx, StringComparison.Ordinal), error.Message);
    }
}
~~~~

In `tests/Vitals.Api.Tests/StartupLoggingTests.cs`, replace:

~~~~csharp
        var warning = Assert.Single(logs.Entries, e => e.Level == LogLevel.Warning && e.Category == StartupWork.LoggerName);
        Assert.Contains("HTTPS", warning.Message, StringComparison.Ordinal);
        Assert.Contains("sign-in", warning.Message, StringComparison.Ordinal);
    }
~~~~

with:

~~~~csharp
        var warning = Assert.Single(logs.Entries, e => e.Level == LogLevel.Warning && e.Category == StartupWork.LoggerName && e.Message.Contains("HTTPS", StringComparison.Ordinal));
        Assert.Contains("sign-in", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Outside_development_keys_kept_unencrypted_log_a_warning_and_a_certificate_setting_none()
    {
        var plain = new LogCollector();
        var encrypted = new LogCollector();
        var pfx = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}.pfx");
        using (var rsa = System.Security.Cryptography.RSA.Create(2048))
        {
            var request = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=VITALS test", rsa, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            File.WriteAllBytes(pfx, certificate.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pfx, "pfx-Pass-1"));
        }

        try
        {
            _ = Hosted("Production", plain, ("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString())).Services;
            _ = Hosted("Production", encrypted, ("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString()), ("DataProtection:CertificatePath", pfx), ("DataProtection:CertificatePassword", "pfx-Pass-1")).Services;
        }
        finally
        {
            File.Delete(pfx);
        }

        var warning = Assert.Single(plain.Entries, e => e.Level == LogLevel.Warning && e.Category == StartupWork.LoggerName && e.Message.Contains("unencrypted", StringComparison.Ordinal));
        Assert.Contains("DataProtection:CertificateThumbprint", warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(encrypted.Entries, e => e.Message.Contains("unencrypted", StringComparison.Ordinal));
    }
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E " error " | sed -E "s/ \[[^]]*\]$//; s#^.*/(src|tests)/#\1/#" | sort -u | head -3
~~~~

Expected (the first compile errors):

~~~~text
tests/Vitals.Api.Tests/DataProtectionTests.cs(34,34): error CS0103: The name 'DataProtectionSetup' does not exist in the current context
~~~~

- [ ] **Step 3: The key store, the certificate and the warning**

In `src/Vitals.Api/Auth/AuthSetup.cs`, replace:

~~~~csharp
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
~~~~

with:

~~~~csharp
using Microsoft.AspNetCore.Identity;
~~~~

In `src/Vitals.Api/Auth/AuthSetup.cs`, replace:

~~~~csharp
        // Tests never write keys to the developer's profile.
        if (builder.Environment.IsEnvironment(DatabaseSetup.TestingEnvironment))
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
        }

        return builder;
    }
~~~~

with:

~~~~csharp
        // The keys behind the cookies and tokens, shared by every server.
        return builder.AddVitalsDataProtection();
    }
~~~~

Create `src/Vitals.Api/Hosting/DataProtectionSetup.cs`:

~~~~csharp
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Vitals.Data;

namespace Vitals.Api.Hosting;

/// <summary>
/// DataProtection: the settings for the keys that protect sign-in cookies and antiforgery tokens (the multi-server
/// spec, 3.1). Either a certificate in the server's store (<see cref="CertificateThumbprint"/>) or a PFX file
/// (<see cref="CertificatePath"/> and <see cref="CertificatePassword"/>) encrypts the keys at rest; without one they are
/// kept as plain XML in the database.
/// </summary>
public sealed class DataProtectionSettings
{
    public const string Section = "DataProtection";

    public string? CertificateThumbprint { get; set; }

    public string? CertificatePath { get; set; }

    public string? CertificatePassword { get; set; }
}

/// <summary>
/// The data-protection keys every server shares (the multi-server spec, 3.1): kept in the database
/// (<c>DataProtectionKeys</c>, through ASP.NET Core's EF Core key store) under one application name, VITALS, so a
/// cookie or antiforgery token one server made is read by every other; encrypted at rest with a certificate when one is
/// configured. The API's tests keep in-memory keys, unless a test sets <see cref="DatabaseKeysInTestsKey"/>. Keys kept
/// in files before aren't imported: the application name was each server's install folder, so nothing they protected
/// (sign-in cookies, antiforgery tokens) could be read under the shared name anyway; people sign in again once.
/// </summary>
public static class DataProtectionSetup
{
    public const string ApplicationName = "VITALS";

    /// <summary>The Testing environment keeps in-memory keys unless this is true (tests of several servers sharing keys).</summary>
    public const string DatabaseKeysInTestsKey = "Testing:DatabaseKeys";

    /// <summary>Whether this host keeps its keys in the database (always, but for tests that don't ask for it).</summary>
    public static bool UsesDatabase(IHostEnvironment environment, IConfiguration configuration) =>
        !environment.IsEnvironment(DatabaseSetup.TestingEnvironment) || configuration.GetValue<bool>(DatabaseKeysInTestsKey);

    /// <summary>
    /// Registers the key store. A certificate setting that names no usable certificate stops startup here, with the
    /// reason, rather than at the first sign-in.
    /// </summary>
    public static WebApplicationBuilder AddVitalsDataProtection(this WebApplicationBuilder builder)
    {
        if (BuildTimeDocument.IsGenerating || !UsesDatabase(builder.Environment, builder.Configuration))
        {
            // Tests never write keys anywhere, and the build's run that writes the OpenAPI document has no database.
            builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
            return builder;
        }

        var settings = builder.Configuration.GetSection(DataProtectionSettings.Section).Get<DataProtectionSettings>() ?? new DataProtectionSettings();
        var protection = builder.Services.AddDataProtection().SetApplicationName(ApplicationName).PersistKeysToDbContext<VitalsDbContext>();
        if (Certificate(settings) is { } certificate)
        {
            protection.ProtectKeysWithCertificate(certificate);
        }

        return builder;
    }

    /// <summary>
    /// Outside Development (and the tests), warns at every start when the keys are kept unencrypted: anyone who can read
    /// the database or a backup of it could then make a sign-in cookie.
    /// </summary>
    public static void WarnWhenKeysAreUnencrypted(IHostEnvironment environment, IConfiguration configuration, ILogger logger)
    {
        var settings = configuration.GetSection(DataProtectionSettings.Section).Get<DataProtectionSettings>();
        if (!environment.IsDevelopment() && !environment.IsEnvironment(DatabaseSetup.TestingEnvironment)
            && string.IsNullOrWhiteSpace(settings?.CertificateThumbprint) && string.IsNullOrWhiteSpace(settings?.CertificatePath))
        {
            logger.LogWarning(
                "The keys that protect sign-in cookies are kept unencrypted in the database: anyone who can read the database or a backup of it could sign in as anyone. Set {Thumbprint} (or {Path} and {Password}) to encrypt them with a certificate.",
                $"{DataProtectionSettings.Section}:CertificateThumbprint",
                $"{DataProtectionSettings.Section}:CertificatePath",
                $"{DataProtectionSettings.Section}:CertificatePassword");
        }
    }

    /// <summary>The certificate that encrypts the keys, or null when none is configured.</summary>
    internal static X509Certificate2? Certificate(DataProtectionSettings settings)
    {
        var thumbprint = settings.CertificateThumbprint?.Replace(" ", string.Empty, StringComparison.Ordinal).Trim().ToUpperInvariant();
        var path = settings.CertificatePath?.Trim();
        if (!string.IsNullOrEmpty(thumbprint) && !string.IsNullOrEmpty(path))
        {
            throw new InvalidOperationException($"Set {DataProtectionSettings.Section}:CertificateThumbprint or {DataProtectionSettings.Section}:CertificatePath, not both.");
        }

        if (!string.IsNullOrEmpty(thumbprint))
        {
            foreach (var location in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
            {
                using var store = new X509Store(StoreName.My, location);
                try
                {
                    store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                }
                catch (CryptographicException)
                {
                    continue;
                }

                if (store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false).FirstOrDefault(c => c.HasPrivateKey) is { } found)
                {
                    return found;
                }
            }

            throw new InvalidOperationException($"{DataProtectionSettings.Section}:CertificateThumbprint is {thumbprint}, but no certificate with that thumbprint and its private key is in the CurrentUser or LocalMachine personal (My) store that VITALS' account can read.");
        }

        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        if (!File.Exists(path))
        {
            throw new InvalidOperationException($"{DataProtectionSettings.Section}:CertificatePath is {path}, but there is no such file.");
        }

        X509Certificate2 certificate;
        try
        {
            // Never written to the account's key store where the platform allows (macOS doesn't).
            certificate = X509CertificateLoader.LoadPkcs12FromFile(path, settings.CertificatePassword, OperatingSystem.IsMacOS() ? X509KeyStorageFlags.DefaultKeySet : X509KeyStorageFlags.EphemeralKeySet);
        }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException($"{DataProtectionSettings.Section}:CertificatePath is {path}, but it can't be read as a PFX (PKCS #12) file with {DataProtectionSettings.Section}:CertificatePassword.", ex);
        }

        return certificate.HasPrivateKey
            ? certificate
            : throw new InvalidOperationException($"{DataProtectionSettings.Section}:CertificatePath is {path}, but the certificate in it has no private key.");
    }
}
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
        WarnWhenNotServedOverHttps(app, logger);
        SecretKeySetup.Resolve(app, logger);
~~~~

with:

~~~~csharp
        WarnWhenNotServedOverHttps(app, logger);
        DataProtectionSetup.WarnWhenKeysAreUnencrypted(app.Environment, app.Configuration, logger);
        SecretKeySetup.Resolve(app, logger);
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
Passed!  - Failed:     0, Passed:    99, Skipped:     0, Total:    99
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
Passed!  - Failed:     0, Passed:   818, Skipped:     0, Total:   818
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Api/Hosting/DataProtectionSetup.cs
git add tests/Vitals.Api.Tests/DataProtectionTests.cs
git add src/Vitals.Api/Auth/AuthSetup.cs
git add src/Vitals.Api/Hosting/StartupWork.cs
git add tests/Vitals.Api.Tests/StartupLoggingTests.cs
git commit -q -F - <<'EOF'
feat(api): data-protection keys in the database under one application name, so every server reads every cookie; optional certificate encryption (DataProtection:CertificateThumbprint or CertificatePath), and a warning when the keys are kept unencrypted

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Plan 1 checkpoint

Plan 2 follows on the same branch. Its exit criteria run every suite, the client's checks and Playwright; at this point
the .NET suites pass with the counts of Task 7's Step 4, and the client's with Task 6's.

## Status at merge (recorded after execution)

- **Delivery:** with plan 2 on `feature/deploy-multi-server`. Built from main `c810f73`, then rebased onto main `eee9c7c` after search 4b merged (PR #34). This plan's tasks needed no adapting to 4b.
- **Rebase:** no conflicts in this plan's commits. `client/src/app/api/schema.d.ts` merged cleanly, and regenerating it after the rebase changed nothing. The MultiServer migration's snapshots needed no change: `HasPendingModelChanges()` is false on both providers. Task 1's ports reach 4b's end-to-end tests, which use relative URLs.
- **Final counts and divergences:** see plan 2's "Status at merge" (Search 112, Export 191, Core 571, Data 740, Api 865, 0 warnings; the client 738; Playwright 103).
- **Michael's decisions (2026-10-07):**
  - Everyone signs in again once after the upgrade (Decision 71).
  - "File unavailable" reuses the amber "Used in" tag (Decision 70).
  - The `available` flag and the other extras stay.
- **Reviews:** none beyond the review while the plans were written, as Michael chose on 2026-10-05.
