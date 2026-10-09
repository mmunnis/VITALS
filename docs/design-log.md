# VITALS design log

Short entries, newest last. Each says what was decided and why. Full detail lives in the specs under `docs/superpowers/specs/`.

## 2026-10-03

**Split the build into sub-projects.** Visual samples, Foundation, Editor/Viewer, Exports, Search, Dashboard and reminders, SSO and audit. Each one gets its own spec, plan and build cycle. *Why:* the guide describes six independent subsystems, and specs that are each small enough to review produce better results.

**UI styling is approved before it is built.** Three visual directions are prototyped as stand-alone HTML in `docs/design-samples/`. No styled Angular UI is built until one is chosen. *Why:* requested by Michael.

**Flexible fields: JSON document plus derived index tables.** A record has a few real columns plus a versioned JSON document of field values. On every save, small plain tables (`ExpiryWatches`, `FieldIndex`) are rebuilt for automation and filters. *Why:* row-per-value (EAV) makes composite and repeating types painful. Querying inside JSON is not portable between SQLite and SQL Server. Derived tables give portable queries without constraining the document.

**Field types are classes in a registry.** Each type validates, extracts search text and expiry dates, and (later) renders itself. *Why:* adding a type is then one class plus one editor, with no schema change.

**Systems and components share one `Records` table.** *Why:* knowledge entries, links, reviews, attachments, expiry and audit can all refer to "a record" without duplicating code. Components nest at most two levels.

**External system IDs (such as the ServiceNow CI) are a field type, not a column.** The new `externalReference` type can be required and pinned to the record header by a template. *Why:* VITALS is a generic tool. A record must not depend on ServiceNow. This departs from the guide's baseline table on purpose.

**Templates are versioned. Records upgrade only when an editor accepts.** Fields removed by a new template version keep their data as "added to this record only". *Why:* "a record keeps working if its template changes later" with no silent data loss.

**Three locked core fields in every template:** long description, environments (servers) and support contacts. *Why:* they are baseline in the guide, and reminders depend on support contacts.

**Owner is free text (name and email), not a user account.** *Why:* owners may never sign in to VITALS, but they still need reminders.

**SQLite for development and tests, SQL Server by configuration.** Each provider gets its own migrations assembly. *Why:* zero setup on any developer machine, with SQL Server still the production target.

**Search: Lucene.NET in process.** *Why:* field boosting, typo tolerance and snippets with no extra server to run. SQL full-text search is not portable and has no typo tolerance.

**PDF: PDFsharp/MigraDoc (MIT).** *Why:* no license conditions. QuestPDF's Community license depends on organization type and revenue.

**API docs: OpenAPI + Scalar** at `/scalar`. *Why:* requested by Michael.

**Secrets: AES-256-GCM with key IDs, values in their own table.** *Why:* keys can be rotated. Values can't leak through record reads, search or exports. Every reveal is audited.

**Concurrency: whole-record saves with a stamp. Knowledge entries and reviews save on their own.** *Why:* edits never overwrite each other silently, and quick notes never conflict with an open edit.

**"Required" is a completeness rule, not a save blocker.** A save with required fields empty still succeeds. The record reports `missingRequired` and shows up as incomplete on the dashboard. Malformed values still block the save. *Why:* records must be quick to start, and the guide asks for a dashboard of records with required fields empty, which only makes sense if such records can exist.

**A new template version cannot change the type of an existing field.** Authors add a new field instead. *Why:* changing the type would leave existing values invalid and the records impossible to save.

**Reference data is seeded once per reference-data version, and seeded templates have fixed IDs.** *Why:* items an administrator deletes or renames must not reappear when the app restarts.

**Visual design: Direction A, Nameplate.** Approved by Michael on 2026-10-03. The reference is `docs/design-samples/direction-a-nameplate.html`. Its token block (colors, type and spacing) is the starting point for the Angular theme in sub-project 2. *Why:* chosen by the product owner from three directions.

**Templates may add table columns but never remove them.** A new template version may add columns. It may not drop a column that existed in any earlier version, and it may not change a column's type. *Why:* records keep cell data only for known columns, so dropping a column would silently lose data on the next save. This is the same rule as "a field's type never changes".

**Rich text is parsed under a time budget.** Rich text is parsed as UTF-8, with a fixed 2-second limit on parsing and an exact check of how deeply tags nest. Rejected input is never stored. *Why:* a malicious paste could otherwise tie up the server's CPU, and Word pastes declare windows-1252, which would garble the text. Phase 3 should still add request size and rate limits at the API.

**Unknown field types are kept and read-only.** A value whose type the running build doesn't know is carried forward from the stored record, even when the client leaves it out. Lists and tables whose item or column type is unknown keep their data. *Why:* after a downgrade, no data may be lost or silently rewritten.

**Length limits on text inside composite values.** Names, hosts, IDs and similar parts of contacts, servers, secrets, certificates, links and references are limited to 500 characters. Notes are limited to 4,000. *Why:* the values feed indexed tables (`FieldIndex`, `ExpiryWatches`), and SQL Server limits index keys to 1,700 bytes. Adding limits after data exists would make stored records impossible to save.

**Table columns have no "required" setting.** *Why:* it was accepted but had no effect. Nothing had shipped, so removing it was free.

**A null for an unknown value key is treated as absent.** *Why:* clients often null out fields that were removed.

## 2026-10-03: Phase 2 (persistence)

**Domain services live in `Vitals.Data`.** Saving, numbering, review dates and projections run in services such as `RecordService` and `TemplateService` that take the `DbContext`. The API calls these services. *Why:* a separate application project would add ceremony for a small team. Core stays pure, so the services are the only place that sees both EF and Core.

**Services return an `OperationResult<T>`, not exceptions.** Its status is Ok, Invalid, NotFound or Conflict, and it carries path-keyed errors. *Why:* Phase 3 maps each status straight to 200, 400, 404 or 409, and expected outcomes don't belong in exceptions.

**Time comes from `TimeProvider`, and the acting user from `ICurrentUser`.** *Why:* tests can control both. Phase 3 supplies the signed-in user.

**The attachment metadata table arrives in Phase 2, and upload and storage in Phase 4.** *Why:* the validation snapshot has to answer "does this attachment belong to this record?" correctly from the start.

**API wiring (startup migrations, connection strings) waits for Phase 3.** *Why:* Phase 2 is a tested library. The host changes once, together with authentication.

**Each provider's migrations have a design-time factory.** *Why:* `dotnet ef` never runs the API's startup, so making migrations never needs a database or a secret key.

**No cascading deletes. Every foreign key is Restrict.** *Why:* records are only ever soft-deleted (archived). SQL Server also rejects multiple cascade paths, and `RecordLinks` has two keys pointing at `Records`.

**A record points at an exact template version, with the key (TemplateId, TemplateVersion).** *Why:* a record can never refer to a version that doesn't exist.

**Links are unique per (from, to, link type), and a record can't link to itself.** *Why:* duplicate links carry no meaning, and adding a unique index is only cheap before data exists.

**A lookup code is "in use" wherever it appears: on records, in record links, or inside record content through the field index.** *Why:* deleting a link type or environment that a document still uses would make every later save of that record fail.

**Lookup codes keep the stored spelling, and records store the lookup's spelling** (from Phase 2b). *Why:* SQLite compares text case-sensitively and SQL Server doesn't by default. Storing the canonical spelling makes both behave the same.

**User names written to `CreatedBy`/`UpdatedBy` go through one helper that trims them and cuts them to 200 characters.** *Why:* SQLite ignores column lengths, so tests can't catch an over-long name. SQL Server would fail at runtime, which matters once SSO supplies display names.

**Key sizes are checked against SQL Server's limits in a test, without a database.** *Why:* SQL Server isn't available on the Mac where the code is built. Index keys must stay under 1,700 bytes (900 for clustered keys).

**A stored definition this build can't fully understand is accepted only if its settings come back unchanged.** *Why:* otherwise a client could add an unknown column to an existing table and slip invalid settings in with it. That would lock the table read-only for good. (A link inside a list whose item type is unknown reports no link-type term. This is accepted as an extreme edge case.)

**Saves report a conflict only when someone else really changed the data.** A concurrency failure, or a database error after which the version has moved, is a 409. Every other database error is raised as a genuine error. *Why:* deadlocks, timeouts and truncation must not be disguised as "someone else changed this". The shared `Versions.SaveAsync` helper is the pattern Phase 2b follows.

**Lookup categories and settings carry a version.** *Why:* an administrator saving an out-of-date list must not silently erase another administrator's changes.

**Link types store their inverse label** (for example "Required by" for "Depends on"). *Why:* administrators can add link types, and each needs a label for the other side of the link.

**SQLite compares lookup codes case-insensitively (NOCASE, ASCII only); SQL Server keeps its default case-insensitive collation.** *Why:* this is a safety net under the service's own case-insensitive check.

**Accepted races:**
- two templates created at the same moment with the same name
- a code deleted while a record that uses it is being saved
- a template getting a new version while it is being archived

*Why:* all three are rare at this scale, and there is no portable way to prevent them without heavy locking.

**Unreadable stored settings fall back to their defaults.** *Why:* the app keeps working even if a row is hand-edited badly.

**Inactive codes are accepted inside documents.** *Why:* documents can't tell old values from new ones. Only forms filter to active codes.

## 2026-10-03: Phase 2b (record services)

**A stale save gets a 409 that carries the current stamp.** Server-owned writes (reviews, review-date recomputes) retry once after a collision. *Why:* the editor can reload without guessing, and quick actions never break an open edit.

**Review dates are recomputed one system at a time.** Failures are logged and listed, and never thrown from the save that triggered them. The nightly reminder job (sub-project 5) re-runs the full recompute as a backstop. *Why:* "nothing goes stale quietly". One busy record must not leave every other record's due date stale.

**Placement is optional in a record save, and moving has its own operation.** Leaving placement out keeps the component where it is. `MoveAsync` checks the stamp but doesn't re-validate the document. *Why:* a form or script that leaves the fields out must never move a component by accident. Reordering must work even when a record holds values that fail newer template settings.

**Archive stamps a batch id; restore brings back exactly that batch.** This is a new `ArchiveBatch` migration. *Why:* matching on timestamps would silently break the first time any later code touches an archived record.

**Archived records are read-only, but links to them are allowed.** Creating or deleting a link is refused only when both ends are archived. *Why:* "replaced by PeopleTrack (retired 2022)" has to be recordable.

**Upgrading to an archived template is allowed; only creating a record on one is refused.** *Why:* a restored record must be able to reach its template's newest version.

**Owner is optional on systems.** This departs from the spec's table. The dashboard's incomplete list (sub-project 5) should flag systems without an owner, because reminders need `OwnerEmail`. *Why:* the guide says users may leave baseline fields blank.

**Knowledge-entry numbers are never reused.** Deleting an entry is permanent. If the counter row is missing, numbering continues from the highest stored number. *Why:* KB numbers are cited in tickets and conversation, so an old number must never point at a different entry.

**More accepted races and limits (Phase 2b):**
- Two records created, renamed or restored at the same moment with the same name can both succeed. As with templates, there is no portable unique index.
- An editor's save and an administrator's cycle change can interleave, leaving one record with a date from the old cycle until its next save or review, or the nightly backstop.
- "Is it archived?" checks are read-then-write. A component, knowledge entry, review or link added at the very moment its record is archived is still saved.
- Two people moving components under each other at the same moment can create a parent loop. The component tree then shows such orphans at the top level so they stay visible, and one move repairs it.
- On SQL Server, a deadlock during knowledge-entry numbering can hide the original exception. It is still an exception, never a wrong or duplicate number.

*Why:* each is rare at this scale, none loses data silently, and preventing them portably would need heavy locking.

**Archived records are read-only.** Edits, reviews and knowledge-entry changes on an archived record return 409. Links can still change while at least one end is active. *Why:* an archive is a frozen snapshot, but other systems still need to say they replaced a retired one.

## 2026-10-04: Phase 3a (API host and local sign-in)

**The development administrator account is created in Phase 3, not Phase 5.** *Why:* the API has to be usable, and testable through Scalar, as soon as sign-in exists. Reference and sample data stay in Phase 5.

**Identity's `LockoutEnd` is stored as a UTC `DateTime`.** *Why:* this keeps the "no DateTimeOffset columns" rule, which SQLite needs for ordering, without exceptions. Identity's own tables keep their cascading deletes, the one exception to "every foreign key is Restrict".

**Session cookies are HttpOnly, SameSite=Lax and Secure everywhere except Development.** They are not persistent: closing the browser signs the user out. They are checked against the database on every request, so deactivating a user or changing roles takes effect immediately. Signing out ends every session of that user. *Why:* this suits a shared IT tool used on shared machines.

**Every `/api/v1` endpoint needs at least the Reader role**, apart from health, the antiforgery token and login. `me`, preferences and logout also need Reader. This is stricter than spec §5's "any signed-in". *Why:* an account with no role should not be able to do anything.

**Sign-in failures are all 401.** "Deactivated" is shown only to someone who entered the right password. Wrong passwords count toward lockout even for deactivated accounts. Unknown user names are checked against a dummy hash, so their timing matches real accounts. One exception is accepted: after 5 failed guesses a real account answers "locked", which reveals that it exists (and locks out its owner). *Why:* this reveals as little as practical about which accounts exist, and keeps lockout from being bypassed.

**A conflict response carries `currentConcurrencyStamp`.** *Why:* the name matches the `concurrencyStamp` field the client sends, so the client can reload or retry without guessing.

**Request limits:** a 4 MB request body (rich text can be large) and 120 changes per minute per user (per address when signed out). Both are configurable. *Why:* the rich-text CPU budget is bounded per value, and this bounds it per client.

**The API reference is configurable: Everyone, Administrators or Nobody.** It defaults to Everyone in Development and Administrators elsewhere. *Why:* the spec's gating, without a code change per environment.

**Passwords need at least 12 characters** (Identity's other complexity rules apply). *Why:* the minimum is cheap to raise before any accounts exist, and Phase 4 adds secrets.

**Accepted until Phase 4 audit:**
- An administrator can take over any account, including another administrator's, by resetting its password. Audit will record every reset.
- Edits to users are last-write-wins. The last-administrator rule is still serialised, so the app can never be left without an administrator.
- An attacker can keep a single administrator locked out (5 guesses every 15 minutes). Keep at least two active administrators.

**Every endpoint declares its responses in OpenAPI** (success type and status, validation problem, 401/403/404/409/429), and the document declares a cookie security scheme. *Why:* Phase 5 generates the TypeScript client from this document, so untyped endpoints would mean an untyped client.

## 2026-10-04: Phase 3b (domain endpoints)

**Request and response shapes are flat.** `values`, `extraFields`, `sections` and `fields` sit next to the other properties. *Why:* the services' error paths (`values.environments[<id>].ips[0]`) then match the request's property names exactly, so the editor can place each message on its input.

**Saves (PUT) must send every field;** only a component's `placement` may be left out. A missing field is a 400, and an explicit `null` for content is a 400 at that field. *Why:* a missing field must never silently clear a value or turn into a stale-stamp 409.

**Repeated keys in free-form JSON** (`values`, `settings`, preferences) are a 400 at that location. *Why:* a JSON object with two copies of a key would crash the server or store an ambiguous definition that can never change.

**Lookups return inactive values to every reader,** each flagged active or inactive. Forms only offer active ones. *Why:* someone reading an old record needs the label for an inactive environment or link type.

**DELETE archives systems, components and templates, and returns 200 with the archived item. It really deletes knowledge entries and links (204).** *Why:* records are only ever archived, while knowledge entries and links are simple facts with no history to keep.

**Reviews and links return 201 with a `Location` pointing at the record's list.** *Why:* neither has a single-item route, and none is needed.

**Integers are documented as plain integers in OpenAPI.** The API still accepts numbers sent as strings. *Why:* the generated TypeScript client gets `number`, not `number | string`.

**Known gaps:**
- Templates can't yet be renamed, have their description changed, or be un-archived; the service doesn't support it.
- A missing required field gives a 400 without per-field errors.
- A misspelled optional property is ignored.

**Version conflicts carry `currentVersion`.** A stale save of a template, lookup category or settings returns 409 with `currentVersion` (the counterpart of `currentConcurrencyStamp` for records and knowledge entries). Other 409s, such as "code in use", "name taken" or "archived", carry neither. *Why:* the client has to know whether to reload or keep the user's edits and change something.

**A component's sort order must be 0 or more.** *Why:* negative orders are a client bug, not a way to sort first.

**The OpenAPI document describes free-form JSON as open objects, 409s as a `ConflictProblem` with both extensions, enums as strings, and always-sent response members as required.** *Why:* Phase 5 generates the TypeScript client from it. An empty-object type or invisible conflict fields would force casts everywhere.

**Antiforgery is checked before the request body is read.** *Why:* a request with no token gets the antiforgery 400, not a misleading binding error.

**More known gaps:**
- Numbers sent as strings are still accepted.
- `GET systems` filters in memory, which is fine at a few hundred systems.
- Lookup sort orders and template `order` values may be negative; only component placement is checked.

## 2026-10-04: Phase 4 (audit, secrets, attachments)

**Every audited change writes its audit event in the same save, through a SaveChanges interceptor.** Old and new values are recorded per property; for a record's document, only the changed field keys. Passwords, password hashes, security stamps and secret values are never written, and neither are key ids or storage file names. Tests fail when a new entity or property hasn't been classified for audit. *Why:* history can't drift from the data, and nothing sensitive ends up in it.

**Domain actions (Archive, Restore, Review, UpgradeTemplate, Reveal, PasswordReset) label the event they cause rather than writing a second one.** *Why:* one event per change keeps history readable.

**The audit log has no retention limit and no foreign keys yet.** *Why:* events must outlive what they describe. Retention is a later operational decision.

**Record history:** a record shows its own events. A link appears in the history of the record it starts from, and a system's history doesn't include its components' events. *Why:* simple, predictable queries. Wider history views can come with the UI.

**Secret keys:**
- Development creates a key in user-secrets on first run. The file is written in one step, owner-only from the start, and locked against a second process.
- Testing uses a key from configuration.
- Everywhere else a missing key stops startup.
- A warning names stored values whose key is gone.

*Why:* there should never be a silent fallback to an unprotected value.

**Readers can't reveal secrets. Editors and administrators can, even on archived records,** and every reveal is audited before the value is returned. An unreadable value is a 409, with the reason logged. *Why:* recovering a credential from a retired system is a legitimate need, and the audit trail covers it.

**Re-encrypting stored values when the active key changes is left open.** *Why:* reading with old key ids already works. A re-encryption job can come later.

**Attachments:**
- An upload over the limit is a 413 rather than the spec's 400. Both name the limit.
- Allowed types can be extended (bmp, tif, tiff, doc, xls, ppt, msg, log, md). SVG, HTML and other active content can never be allowed.
- Office files with an oversized ZIP directory are refused.
- Downloads are always `no-store`.
- `GET records/{id}/attachments` lists a record's files.

*Why:* safe defaults that an administrator can't accidentally make unsafe.

**The upload endpoint reads the antiforgery token from the header only, never from the form body.** *Why:* the token is checked before any part of the upload is read, so no multipart body is parsed for an unverified request.

**Left open for later phases:**
- Settings that hold secrets (the SMTP password) must be redacted before sub-project 5.
- External-login linking must be audited before SSO (sub-project 6).
- Checking images inside rich text against the record's attachments.
- A disk quota for attachments.

**Secret format:**
- Each encrypted value is bound to its record and item through associated data (`vitals-secret-v1:{recordId}:{itemId}`).
- The field key is deliberately left out, so an upgrade can rename the field without re-encrypting.
- A fixed known-answer test pins the format, so a change can't make stored values unreadable.

*Accepted:* someone with direct database write access could swap two ciphertexts between fields of the same record that share an item id. That access already allows far worse.

**More accepted races and limits (Phase 4a):**
- A clear that races a record save can give a confusing 409 that carries the client's own stamp; retrying works.
- A set that races a save can leave a value whose secret was just removed. It can't be revealed, and the next save deletes it.
- Failed reveal attempts (an unreadable value) are logged but not audited.
- If Identity ever re-hashes a password at sign-in, that shows up as an update by the user with the password redacted. It is not a password change.

*Why:* each is rare, none exposes a value, and preventing them would need locking across services.

**The audit log is indexed by (entity type, entity id) and by (entity id, time).** *Why:* the log is never pruned, so filtering by item must not scan the table.

**Tests never read or write the developer's user-secrets store.** The API test project redirects the user-secrets location to a temporary folder for the whole run (`APPDATA`), and the key setup refuses to fall back to the real store during a test run (`VITALS_TEST_RUN`). *Why:* a test once wrote a development key into the real store by accident, and tests in the Development environment were still reading it. The store holds real credentials, so isolation has to be structural, not a matter of care.

**ZIP-based uploads (Office files and plain .zip) are checked without decompressing anything.** The ZIP directory is read once and limited to 10,000 entries and 4 MB. Any Zip64 marker is refused, and so is any Office package containing a VBA macro project (`vbaProject.bin`). *Why:* a crafted Zip64 header could otherwise slip past the size guard and use a lot of server memory, and macros have no place in documentation files.

**File names are cleaned:** control and format characters are removed, including bidi controls and zero-width characters, and trailing dots and spaces are trimmed until nothing changes. *Why:* names are shown to people, and invisible characters can disguise an extension.

**Accepted for now (attachments):**
- There is no total storage quota. Watch free space; uploads are rate-limited per editor.
- Another record's rich text can reference an attachment, and that doesn't stop the attachment being deleted.
- A crash between writing a file and saving its row can leave an unreferenced file on disk. It can't be reached through the app; a clean-up job can come later.

## 2026-10-04: Phase 5a (seeding)

**Seeding lives in Vitals.Data; the API only decides when it runs.** `ReferenceDataSeeder` and `SampleDataSeeder` are scoped services, and startup runs them in the order of spec 3: migrations, roles, reference data, admin, sample data. *Why:* the Data tests can drive them with the real registrations.

**Reference data is applied one version at a time, adding only what is missing.** Versions are code, oldest first; a release that adds reference data appends a version and never edits an earlier one. Each version is one transaction: a lookup is matched by code ignoring case, a setting or counter by key, a template by its fixed id. Then the version is recorded in `Seed:ReferenceDataVersion`. *Why:* items an administrator deleted or renamed must never come back, and a half-applied version must never look complete.

**Seeding tolerates a second instance doing the same work.** A failure is accepted when the other instance's result is found afterwards; otherwise seeding tries once more and then stops startup, reporting both errors. *Why:* two instances can start together, and on SQL Server one may be chosen as a deadlock victim before the other commits.

**The system templates make support contacts required; component templates don't.** Confirmed by Michael. *Why:* reminders go to support contacts, and the design samples report a system with none as incomplete. A new system without contacts, including the sample stub systems, counts as incomplete from the start.

**Inverse link labels are "Required by", "Integrated with" and "Replaces".** *Why:* "Required by" matches the code and tests since Phase 2a; the spec now says the same.

**The API tests turn both kinds of seeding off.** *Why:* tests add the lookups and templates they need themselves, so they never depend on seed content. Seeding tests turn it on.

**Sample knowledge entries and reviews are inserted directly; everything else goes through the services.** Records, links, the archive of PeopleTrack, the secret value and the diagram are validated, projected and audited as usual. Entries and reviews need fixed numbers, dates and authors, so they are inserted with the record's review dates computed exactly as `ReviewService` does. The diagram is uploaded last, because a file on disk is not rolled back with the transaction. *Why:* the sample data must look the way the design samples do, without bypassing the checks on anything that has them.

**Sample dates move with today.** The brief is written as if today were 2026-10-03; every date keeps its distance from the real (UTC) date when the sample data is added. *Why:* "expiring in 6 days" and "122 days overdue" stay true.

**Sample data outside Development needs a second, explicit setting** (`Seed:SampleDataOutsideDevelopment=true`) and logs a warning. *Why:* it adds a known secret value; a demonstration server may still want it, but never by accident.

**Sample addresses use `riverton.example`.** *Why:* `riverton.gov` is a real top-level domain, and reminders (sub-project 5) could otherwise email a real address.

**Accepted for now (seeding):**
- If the sample data's commit fails after the diagram was stored, the file stays in the attachments folder without a row (development only, unreachable through the app).
- Sample dates use the UTC day, as review dates do. When the dashboard defines "today" in local time, a developer seeding in the evening may see "7 days" where the brief says 6.
- `appsettings.Development.json` (the development admin password and the sample-data switch) is still copied to the build output. Phase 5b keeps it out of published output; a server must never run in the Development environment.

## 2026-10-04: Phase 5b (the Angular client)

**Angular 22, standalone and zoneless, with signals and OnPush; Vitest for unit tests.** No NgModules, no `zone.js`, no `@angular/forms` yet. Every direct dependency is pinned exactly and `package-lock.json` is committed. *Why:* these are the current major's defaults, and exact pins make `npm ci` reproducible. Angular 22 needs Node.js 24.15 or later.

**Client types are generated from the OpenAPI document and committed.** `npm run generate:api` writes `src/app/api/schema.d.ts`; `npm run check:api` fails when the committed file is out of date, ignoring line endings. *Why:* the client can never drift from the API silently, and generating needs no running API.

**The session lives in a signal, never in browser storage.** Startup fetches the antiforgery token and then `me`; signing in and out refresh the token. A 401 from the API sends the user to sign in and back, and the return URL must be a path inside the app. *Why:* the sign-in cookie is HttpOnly, and an open redirect after sign-in is a phishing aid.

**The theme is Direction A's token block, copied unchanged, with the fonts served by VITALS itself.** Only the sign-in page and the shell are styled, and Michael reviews both before the phase merges. *Why:* the design is approved, and no font request should leave the server.

**One command: `dotnet run` starts the API and the Angular dev server (SpaProxy).** The `http` profile comes first and Development no longer redirects to HTTPS, so a fresh clone needs no certificate. The build-time OpenAPI run and the test hosts never start the dev server. *Why:* spec 2's "clone, run one command"; spec 6 asks for HTTPS outside Development only.

**`npm ci` runs only for `dotnet run` and `dotnet publish`, when the lockfile is newer than the installed packages.** *Why:* `dotnet build` and `dotnet test` must work without Node.js, in CI and on backend-only machines.

**`dotnet publish` builds the client into `wwwroot` and leaves `appsettings.Development.json` out.** *Why:* a server must never pick up the development admin password or the sample-data switch. The `bin/` build output still contains it, so only published output is ever deployed.

**The API serves the client with a fallback to `index.html`, never for `/api`, `/openapi` or `/scalar`.** Only GET and HEAD fall back, only for paths without a file extension, and encoded slashes or disguised first segments (`/api.`, `/api;x`) never get the app. `index.html` is not cached; the build's hashed files are cached for a year. *Why:* API clients must keep getting problem JSON, and a deploy must reach browsers at once.

**Every response carries security headers.** `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: same-origin`, `Cross-Origin-Opener-Policy: same-origin`, a restrictive `Permissions-Policy`, and a Content-Security-Policy per kind of path. The app's policy allows no inline script and nothing from another origin, but allows inline styles because Angular adds component styles that way. `/api` and `/openapi` get `default-src 'none'`; Scalar gets the app's policy plus its inline script and fonts. A header an endpoint sets itself is kept (the attachment sandbox). `npm run build` fails if `index.html` gets an inline script. *Why:* defence in depth for an app that holds secrets, without breaking Angular or the API reference.

**Accepted for now (client):**
- A stale antiforgery token (400) isn't refreshed and retried yet (sub-project 2).
- Input and button borders (`--c-hairline-strong`) are below the 3:1 contrast WCAG asks of component boundaries (2.15:1 light, 1.81:1 dark). All text passes. Changing the token is a design decision for sub-project 2.
- Scalar's policy allows inline scripts on `/scalar` and fonts from fonts.scalar.com.
- HSTS uses the default 30 days without `includeSubDomains`; a year, forwarded headers and data-protection key persistence come with deployment.

## 2026-10-04: The sign-in page (Legend plate)

**The sign-in page is the Legend plate design.** Michael rejected the first, plain sign-in card and chose Legend plate from three Direction A samples in `docs/design-samples/sign-in/`. VITALS is spelled out on a dark plate, one stencil letter per row with its word, and the form sits on a quiet panel beside it. On a phone the legend folds into a strip of six letters. *Why:* every screen, the first one included, should look like this product and no other.

**A refused sign-in also says "If it still fails, wait 15 minutes, then ask a VITALS administrator."** Chosen by Michael. The text is the same for every refusal, so it reveals nothing about any account. *Why:* someone who is locked out knows what to do instead of trying again.

**The sign-in page explains why it opened.** The `reason` query parameter can be `expired` (a 401 while the user was working: "Your session ended. Sign in to go back to <screen>.") or `signed-out` ("You're signed out."). Any other value is ignored. The screen's name comes only from the app's own route titles, never from the URL's text. A visitor who opens a deep link while signed out gets only a return URL, with no message. *Why:* people under time pressure should know whether they did something wrong; and a crafted link must not be able to put its own words on the page.

**The development tape shows only in development builds** (`isDevMode()`, under `ng serve` and `dotnet run`), never in a published build. *Why:* nobody should mistake a test server for the real one. A server-side environment flag can replace this when test servers run published builds.

**Input and button borders on the sign-in page use `--c-steel`.** It reaches at least 4.8:1 against every background, light and dark. The tokens themselves are unchanged. *Why:* WCAG 1.4.11 asks for 3:1 on control boundaries, and `--c-hairline-strong` reaches only 2.15:1 (light) and 1.81:1 (dark). The rest of the app decides this in sub-project 2.

**Query parameters on the sign-in page are only read when they are single strings.** A repeated `returnUrl` or `reason` is ignored, and after a successful sign-in a failed navigation falls back to `/` instead of showing an error. *Why:* the security review found that a repeated `returnUrl` broke the page and could show "sign-in failed" while the user was actually signed in.

**Accepted for now (sign-in):**
- The organization name in the sample ("Riverton County IT") isn't shown, because nothing tells an anonymous visitor the organization's name yet.
- The page shows the server's address and the client version, both already visible to anyone who loads the page.


## 2026-10-05: Sub-project 2a-1 (API additions and field displays)

**The Systems list filters names and aliases in memory.** `RecordService.ListSystemsAsync` already reads the summary columns and filters there, so `q` needs no new column or migration. A system can have at most 50 aliases. *Why:* nothing queries inside JSON in the database (spec 1 §3), and a department's catalogue is small. Search (sub-project 4) takes over beyond that.

**Number filters accept only ASCII digits.** *Why:* `\d` in .NET matches any Unicode digit, which `long.Parse` rejects; full-width digits gave a 500.

**Reading pages show values through a field-type registry provided as an injection token.** Unknown type keys show their stored JSON, read-only. *Why:* a new field type is one entry on each side, and tests can replace the registry.

**Rich text gets a second sanitizing layer in the client.** It keeps only the server's tags, `href` on links and `src`/`alt` on images. Links open in a new tab with `rel="noopener noreferrer"`, and `attachment:{guid}` images map to `/api/v1/attachments/{guid}`. *Why:* defence in depth if bad markup ever got past the server.

**Only `http`, `https` and `mailto` become links.** A `mailto:` keeps only a plain address. *Why:* no script URLs, and no hidden `bcc` or pre-filled body.

**Preferences are saved 400 ms after the last change, one save at a time, and never overwrite keys the client didn't read.** *Why:* the theme switch must not flood the API or revert itself.

**A stale antiforgery token is refreshed once and the request retried once.** The refresh is shared by concurrent requests, and it applies only to unsafe same-origin `/api/` requests refused with the exact title. *Why:* sessions outlive tokens. The refused attempt never reached a handler, so retrying is safe.

**Accepted for now (2a-1):**
- If another tab signs in as someone else, a retried write or a preference save completes as that user. Only one person uses a browser at a time.
- A preference changed less than 0.4 s before a full page reload is lost.

## 2026-10-05: Sub-project 2a-2 (reading screens and end-to-end tests)

Decisions of 2a-1 (the field-type registry, rich text, links, preferences, the antiforgery retry) are above.

**The reading page shows only what has a value.** Sections follow the layout's order; pinned fields sit in the header only; the core long description leads its section without a label; servers, contacts, certificates, secrets and tables stand on their own, other fields share a two-column grid; empty fields are offered behind "N empty fields hidden · Show", and a section with nothing in it is left out. Record-only fields and sections are marked "This record only". *Why:* readers never scroll past blanks (spec 2, section 3), and the approved samples lay records out this way.

**A revealed secret value lives only in its component's signal, for 30 seconds by the clock.** The value is dropped at zero, on "Hide now", when navigation starts, at sign-out, when the browser hides or leaves the page, when another secret takes its place and when the component goes away; a reveal answered after any of these is dropped too. It is never logged, stored or put in an address, and copying it toasts without it. *Why:* spec 2, section 6; and a value left on a shared screen is a leak.

**An archived record watches nothing.** Its plate says "None" for what expires soon and its on-call panel says archived records are left out of expiry reminders, as the approved component sample shows; the Systems list's Archived view still counts each archived system's items, as spec 2 section 5 asks. *Why:* the record page speaks for reminders, and the list for what an archived system holds.

**Control borders are `--c-steel` in the whole app.** Buttons, inputs, selects and the switch use it, as the sign-in page does. *Why:* WCAG 1.4.11 asks for 3:1 on control boundaries; `--c-hairline-strong` reaches 2.15:1 (light) and 1.81:1 (dark). The tokens are unchanged.

**The Systems list's class filter takes one class at a time.** The class cells show how many active systems each class has, and the strip shows how many are active and archived; both come from small count requests (`pageSize=1`). *Why:* `GET systems` filters by one class, and a filter by several classes isn't needed yet.

**A name filter longer than 100 characters is a 400 at `q`** (systems and knowledge), rather than being cut short. *Why:* a silently shortened filter would show results for something the person didn't type.

**The knowledge list filters in memory and carries each entry's tags.** As `GET systems` does, its columns are read and then filtered, sorted and paged in C#, and entries on archived records are left out. *Why:* text compares the same way on SQLite and SQL Server, and the approved sample shows the tags.

**Actions that belong to later phases are not shown yet.** New system, Edit, Add knowledge entry, Restore, Export and View history come with 2b, 2c, 3 and 6. The organization name in the samples is left out until a setting holds it. *Why:* a button that does nothing is worse than no button.

**End-to-end tests run `dotnet run` on data of their own.** `client/e2e/start-vitals.mjs` gives each run a temporary folder with its own SQLite database, attachments, secret key and home folder, sets the settings the tests rely on whatever the shell says, keeps .NET's build servers from outliving the run, and removes the folder once the API and the dev server have stopped; Playwright 1.63.0 is pinned, and its browser is installed with `npm run e2e:install`. axe checks every 2a screen in light and dark against WCAG 2.2 A and AA. `dotnet build` and `dotnet test` still need no Node.js. *Why:* spec 2, section 7; nothing may touch a developer's data, user-secrets or `~/.aspnet`.

**Accepted for now (2a-2):**
- The Systems list can't show when a record was archived (the list has no such column); archived rows say "Archived".
- A copied secret value stays on the clipboard; a browser can't clear it reliably.
- Rows of the Systems and Knowledge lists are whole-row links, so text in a row can't be selected by dragging.
- A knowledge entry's added date is shown in local time; review and change dates are UTC days, as the API counts them.
- The end-to-end tests need ports 5180 and 4200 free, and their script is verified on macOS only (Windows process groups and signals differ).


## 2026-10-05: Sub-project 2b (editing)

**The edit page uses Angular's signal forms** (`@angular/forms/signals`, stable since Angular 22.0), over a copy of the record (its "draft"). Each field type has an editor next to its display; the page mounts it with `ViewContainerRef.createComponent` and keeps its inputs bound, and loads it the first time a page needs one. *Why:* signal forms fit the zoneless, signal-based app without observables or `ControlValueAccessor` plumbing, bind native inputs to the draft directly, and carry errors and focus per field. Reactive forms would have needed both for every editor. `@angular/forms` brings zod and `@standard-schema/spec` (MIT) as dependencies; the app uses neither, and neither reaches the bundle.

**The API is the only judge of values on the edit page.** Its problems are placed on their fields by path (objects and rows by id, so a moved row keeps its problem), listed at the top with the section, row and part they are in, and counted in the outline; each stands until its value changes. Empty required fields are marked and counted, but never stop a save. *Why:* one set of rules, on the server, can't drift; required is a completeness rule (Foundation decision). The create dialog checks its four required choices itself, because nothing exists yet to save.

**Rich text is edited with Tiptap 3.31.4** (`@tiptap/core`, `pm`, `starter-kit`, `extensions`, `extension-link`, `extension-table`, `extension-image`; MIT, as are ProseMirror and linkifyjs; no Pro or cloud packages). Its schema is the server's sanitized subset: headings 3 and 4, links with only an address (http, https, mailto, attachment), tables without widths or styles, and images only from the record's own files (`attachment:{id}`, shown from the API while editing). It injects no styles (the rules ProseMirror needs are in `edit.css`), uses no `eval`, and is loaded only with a rich-text field. *Why:* spec 1 names Tiptap; the app's Content-Security-Policy allows no inline scripts or `eval`, and an end-to-end test edits rich text under that policy. `npm run build` now also fails if any script uses `eval` or `new Function`.

**The field-type registry is provided by the record screens, not the app.** *Why:* with the editors' slots it would have pushed the sign-in page's bundle past its 500 kB budget; the screens that show fields provide it.

**New secret values never travel with the record.** They are kept in memory on the edit page and sent one by one (`PUT records/{id}/secrets/{fieldKey}/{valueId}`) after the record is saved; a secret's id is made by the client, so the value knows where to go. A value that wasn't stored stays on the page with the reason and "Try again". *Why:* spec 1 §4.7; a value must never sit in the record's request, a log, an address or the browser's storage.

**Someone else's save is reviewed field by field.** A 409 with the current stamp reads the record again; the page keeps the person's edits and offers "Review their changes": fields both changed need a choice, fields only one of them changed keep that one's value (and can be switched), and the words that differ are marked. "Save with these choices" saves onto their record with their stamp. *Why:* spec 2 §3, and nothing anyone typed is lost silently.

**A template update is worked out on the client from the two versions** (`GET templates/{id}/versions/{v}`), with the core fields' defaults filled in, so no new endpoint is needed. What moved and what to fix after Accept are handed to the next page in memory and taken once (`Handover`, as is "just created" after Create), never put in the address, the history or the browser's storage, so Back and a reload don't repeat them. *Why:* spec 2 §3; record values don't stay behind in the browser.

**Leaving with unsaved changes asks first:** another page (a route guard), closing or reloading the tab (`beforeunload`, the browser's own words), Discard, and Sign out; a session that ends asks too, so typed text can be copied before signing in again. *Why:* spec 2 §2; nothing is kept in the browser.

**Small rules of the editing screens:**
- The create dialog offers a kind's active templates in the order they were made (the seeded ones first), with what each adds that the others don't; a system's type follows the template's name until someone picks one; a new component goes last in the place chosen.
- "Add field to this record" makes the field's key from its label; a field added on the page can be taken off again before saving, and one saved earlier stays.
- A "Link to a system" field offers the active systems by name (up to 200, the API's largest page); a value pointing at a component or an archived system keeps it, under its name. Searching for components comes with 2c's record lookup.
- An attachment field chooses among the record's files; uploading comes with 2c.
- A server's notes open under its row; an external reference's address and a secret's owner are editable too, though the samples show neither.

**Accepted for now (2b):**
- Fields are compared whole in the review of someone else's changes; a list is set side by side, not merged item by item.
- A record-only field can be added but not taken off once saved.
- Template settings (such as a new length limit) are not listed in the change notice; values that break them show up after Accept, on the edit page.
- A browser's password manager may still offer to save a secret value typed on the edit page; the value's input asks it not to (`autocomplete="new-password"` and the managers' own "ignore" attributes).
- The archived banner names who changed the record last and when, which is who archived it unless something changed since (restore and archive are the only changes an archived record takes).


## 2026-10-06: Sub-project 2c (knowledge entries, uploads, links and database platforms)

**Servers show the columns their template chooses.** The server type has a setting, `columns` (host, DNS aliases, platform, IP, role, environment, URL, notes; host always), and its default is the set every server field had before. Parts a template leaves out are still kept and checked. A template sets it on the core Environments field through that list's item settings: a re-declared core list keeps its own item settings when its item type stays the same. *Why:* spec 2 section 3a; a database server's nodes need no IP, role or URL, and no record loses a value because its template stopped asking.

**A server can have DNS aliases and a platform.** Aliases are host names (at most 50), typed as chips or as one line, trimmed, with repeats dropped ignoring case; they are checked, searched and indexed (`FieldIndex`, Host) like the server's own host. The platform is `physical` or `virtual`. *Why:* spec 2 section 3a; the record picker finds a server by any name that points at it.

**Reference data version 2 adds the Infrastructure type and the Database server and Database templates** (ids `…06` and `…07`). The Database template also has an Instance field, which the approved sample shows; the database server's Instances table keeps ports as text (a port is a name, not an amount: 1433, never 1,433). A database at version 1 gets only these items, once. *Why:* spec 2 section 3a; reference data is added a version at a time and never re-created.

**The sample data gains SQLCLUS01,** a two-node virtual SQL Server cluster on the Database server template (a generic host name, two DNS aliases, a server with a DNS alias of its own, two instances), holding the Payroll database on the Database template. Harbor HR and its Payroll export feed depend on the database, SQLCLUS01 depends on Active Directory, and three knowledge entries (KB-0039, KB-0041, KB-0045) and a review match the approved sample `database-server.html`. *Why:* spec 2 section 3a; the record picker's host-name search and the database pages need something to show.

**The record picker's lookup (`GET records/lookup`) reads names in memory and host names from `FieldIndex`.** Systems, then components, whose name or an alias contains the text (names that start with it first), then host names that start with it: active records only, at most `limit` (20) of each, nothing under 2 characters, at most 100. Host names are matched in the database by their lower-case start (EF escapes the LIKE wildcards; the tests check it on SQLite), in a fixed order and capped at 1,000 rows; each is described from its record (a server, a server's DNS alias, or another field, the server first when several fields name it). *Why:* spec 2 section 5 item 4; nothing is queried inside JSON, and a two-letter search must not read the catalogue's documents.

**`GET attachments/limits` tells any reader the size limit and the allowed types,** so the browser refuses a wrong type or an oversized file before sending it. The API still checks every upload. *Why:* spec 2 section 9.

**A link names the other record's system, class and template, and a system can list its components' links (`includeComponents`).** *Why:* a link reads "DB Payroll database · SQLCLUS01", and a database server's page gathers its databases' "Required by" in one request.

**The record picker is one component, used by "Add link" and by "Link to a system".** It waits for typing to pause (0.2 s), drops answers to older searches, groups results as systems, components and databases, and host names, and says where a host sits ("DNS alias of sqlclus01-n1, a server in SQLCLUS01"). The record itself is left out, whether found by name or by a host name; records already linked are tagged. Up, down, Enter and Escape work as in a combobox. *Why:* spec 2 sections 3 and 9.

**A "Link to a system" field finds its record with the same picker,** so it can point at a component or a database too; the list of active systems it offered before is gone. A field links one way: only its record shows it. *Why:* spec 2 section 3 "2c".

**Adding a link refuses the same link twice before sending it** (same record, same type, this direction), and says how the link reads on both records. Links save on their own. The Links panel shows to Editors even when empty, so they can add the first. *Why:* spec 2 section 9; the API refuses duplicates too.

**Database servers and databases are known by the seeded templates' ids, or by those templates' names.** A database server's page shows its databases as the sample's rack, after its servers, each with the systems and components that need it (incoming "Depends on" links); its plate counts them, and its on-call panel says where to connect (the generic host name) and which systems need it. A database's page says who needs it, where to connect (its server's generic host name, its instance and port) and how many steps its restore procedure has. "Add database" opens Add component with the Database template chosen. *Why:* spec 2 sections 3a and 9; an administrator may have had a template called "Database" before version 2.

**Small rules of the 2c record pages:**
- A pinned contact shows on the plate as its name, with its role and phone under it.
- A section whose only field is rich text named as the section is shows it as prose, without a label (a database's restore procedure).
- With nothing expiring within 30 days, the on-call panel names the next certificate or secret to expire.
- A host name's tag says ALIAS when its field is about aliases ("DNS aliases"), HOST otherwise.
- A dialog's own element takes no place in the page's column.

**Knowledge entries are added and edited in the sample's drawer.** Title and solution are required (the solution's is said after a try at saving, as rich text shows its messages at once); symptoms, cause and solution use the edit page's rich-text editor (no images: an entry has no files of its own); tags are one line, split at commas. On a system, the entry can go on one of its components. Each saves on its own. Someone else's save of the same entry keeps what was typed and offers their version. Closing with typed text asks first, as leaving the page or signing out does (the record routes now have the unsaved-changes guard). After a save the page goes to the entry, open. *Why:* spec 2 section 3 "2c"; spec 1 section 4.5.

**Uploads go two at a time, each with its meter, from one queue for the whole app.** A file is checked against the limits first; the API's refusals are said in plain words with what to do (a PDF that isn't one, the size limit), and are read out as they happen; a network failure, a server error, a busy server (429) or a lapsed session stops the file, which can be tried again from the beginning. When every file is in, the list clears itself; otherwise it stays until cleared. An upload goes on when its page is left, and the file still arrives on its record; closing the tab while files are on their way asks first, and signing out stops them. A file dropped where nothing takes files is ignored rather than opened by the browser. *Why:* spec 2 sections 3 and 9; the sample's intake list; a file chosen is not lost to a click elsewhere.

**The Attachments panel shows images in place and other files to download, each saying where the record uses it.** A file is "used" wherever any text in a field names its id, exactly as the API decides when it refuses a delete; a file in use says where instead of offering Delete. *Why:* spec 2 section 3; one rule on both sides.

**An attachment field uploads straight to the record and holds what it uploaded;** taking a file out of the field keeps it in the record's attachments, and discarding the edit leaves uploaded files there too. Saving waits until the field's uploads are in. **Insert image** (edit page only) puts one of the record's images, or a new upload, at the cursor as `attachment:{id}`, with alt text required; it takes one PNG, JPEG, GIF or WebP image at a time, and offers only the record's own files. *Why:* spec 2 section 9.

**The 2c flows join the end-to-end tests:** a link to SQLCLUS01 found by a server's DNS alias, seen on both records and removed; the SQLCLUS01 and Payroll database pages; a knowledge entry added and edited; files uploaded, refused and deleted; an image inserted into rich text. Axe checks each new screen and dialog in light and dark, and the screenshots cover the new screens. *Why:* spec 2 section 7.

**Accepted for now (2c):**
- Host names are indexed as typed (lower case): an internationalised name typed in its `xn--` form, or the other way round, isn't found.
- The lookup reads every active record's name and aliases; search (sub-project 4) takes over beyond a department's catalogue.
- A database server's page reads each of its databases' records for the rack's facts (one request each, four at a time).
- A link between two components of the same system is listed on both sides when a system lists its components' links.
- Pinned fields stay in the plate only, as on every record page, though the database sample also shows them in their section; the plate keeps its Template and Next review cells.
- A knowledge entry can't be deleted from the page yet (the API can).
- Upload limits are read once per session (again only if that read failed); a change to them shows after a reload.
- A file an attachment field was uploading when its edit page was left arrives in the record's attachments, not in the field.
- Neither the page nor the server checks that an `attachment:` image in rich text is one of the record's own files (Insert image only offers those); every reader can read every attachment anyway.
- The lookup's escaping of LIKE wildcards is tested on SQLite; on SQL Server it rests on EF's translation.
- The end-to-end tests share one database and run in file order: the knowledge flow adds a seventh entry to Harbor HR after the reading flow has counted six.

## 2026-10-06: Sub-project 3a (exports: the document model, JSON, Markdown, HTML and the export dialog)

**One export document, built from the stored record, and one renderer per format.** `Vitals.Core` holds the model (`ExportDocument`: a title block, then sections of blocks: paragraphs, rich-text headings, lists, code, quotes, label-and-value rows, tables, certificate and secret cards, images, file lists, components and knowledge entries). `Vitals.Data`'s `ExportBuilder` builds it, and the stored data JSON writes, from the record service, knowledge entries, links and attachments. The new `Vitals.Export` project holds the renderers (`HtmlRenderer`, `MarkdownRenderer`, `JsonExporter`), which see only the model and the theme. There is no page-break block: none is forced, and a heading keeps with what follows it. *Why:* sub-project 3 spec 4; Word and PDF (3b) render the same document.

**Each field type exports its own values** (`IFieldType.Export(value, definition, context)`, in the order of the type's other methods): a label and its value by default; servers and contacts as the sample's tables (servers grouped by environment, in the template's chosen columns that any server fills); certificates and secrets as cards, only with sensitive fields; other lists one item a line; a table field its table under its label. Pinned fields go in the title block, and a section that is just one rich text reads as prose, as on the record page. *Why:* spec 3 section 4; adding a field type means one more `Export`.

**Rich text is sanitized again and turned into blocks.** Only the stored subset survives; its h3 and h4 become the text's own two heading levels (Markdown `#####`/`######`, HTML h5/h6); links keep http, https and mailto; an `attachment:` link becomes its text and the file's name; an `attachment:` image shows only when it is one of the record's own images, otherwise its alt text. *Why:* spec 3 section 5.

**Sensitive fields are secrets and certificates, alone or in a list.** Left out, they are absent from every format (JSON included); the document shows the sample's "left out" plate where their first section would be, and the contents say so. Included, every format but JSON shows the notice at the top, the printed HTML repeats it in every page's header, JSON sets `containsSensitive`, and a secret says "Value stored in VITALS" or "No value stored" (`hasStoredValue` in JSON, the API's own name for it). The builder never reads a secret's value; a test seeds one and looks for it in every format. *Why:* spec 3 sections 2 and 5.

**Attachments.** HTML carries PNG, JPEG, GIF and WebP images as `data:` URIs, up to 5 MB each and 25 MB in all; the rest, and images past a cap, are listed by name ("Too large for this file; in VITALS"). Markdown with attachments is a `.zip` of the `.md` and `attachments/` (every file, up to 25 MB in all; names made safe and unique), with images linked in place. JSON lists metadata with each file's SHA-256, never content. A file whose size isn't the size its row says is left out. Images in rich text follow the Attachments choice. *Why:* spec 3 sections 3a and 5.

**JSON is the record as stored, in a versioned envelope** (`schema`, `exportedAt`, `exportedBy`, `options`, `containsSensitive`, `record`, and `components`, `knowledgeEntries` and `attachments` when chosen, `links` always). Its JSON Schema (draft-07, `src/Vitals.Export/Json/vitals.export.v1.schema.json`) is served at `GET exports/schema/v1`, and every export in the tests is checked against it with NJsonSchema (MIT; JsonSchema.Net was not taken: its licence is the Open Source Maintenance Fee EULA). *Why:* spec 3 section 3a; a later import can rely on it.

**HTML is one file in the approved sample's look.** Its stylesheet is the sample's export theme stylesheet (`export.css`), with the theme's accent and fonts and `@page` rules written per export (CSS strings escaped); the app's fonts are embedded as latin WOFF2 (nine faces, about 145 KB, from @fontsource, SIL Open Font License); a Content-Security-Policy meta allows no script, no requests, no forms and no base address. `ExportTheme.Default` is Direction A with no organization, on Letter paper, so 3c only adds the theme page. Times are UTC ("Oct 3, 2026 at 14:32 UTC"): the server doesn't know the reader's time zone. *Why:* spec 3 sections 3a and 7a.

**Markdown escapes every piece of text.** Characters that could start markup (the backslash, the backtick, `* _ [ ] < > | ~ & ! $ #`) are backslash-escaped, line starts that would make a list, heading or code block are escaped, code spans and fences are longer than any backtick run inside, and link targets are the checked address. *Why:* spec 3 section 5.

**File names, the endpoint and the audit event.** A file is named after the record (ASCII letters and digits, accents dropped, at most 80 characters), the UTC day and the extension: `Harbor-HR-2026-10-06.html`. `POST records/{id}/export` is open to Readers, a POST so it passes the antiforgery check and shares the rate limit of changes; a missing or unknown format is a 400 at `format`, an unknown member a 400 at its name, an unknown record a 404, and a file that can't be made is logged and answered with a 500 whose title says to try again. The file is an attachment, never cached (`no-store`). Each export writes an `Export` audit event (the record, the format, the file name and the options) once the file is made. *Why:* spec 3 sections 3a, 4 and 5.

**The export dialog** (everyone who can read the record, from Export beside Edit) follows the approved sample: format plates (HTML, Markdown, JSON; Word and PDF in 3b), Include switches with what each holds on this record, the sensitive notice, and the label of what the file will hold, in its order, under its name. The file comes through HttpClient as a blob, so the antiforgery header goes with it; a problem sent as a blob is read as JSON, so a stale token is retried and the dialog can say what failed. A slow export can be stopped (Stop, or the Close button, while it is made); after a download the dialog stays open with "Download again". The download is saved as plain bytes (`application/octet-stream`). *Why:* spec 3 sections 3a, 4 and 7a.

**Accepted for now (3a):**
- An export is built in memory: an HTML file with 25 MB of images needs several times that while it is made.
- The dialog counts a component's certificates and secrets from the page's expiry list, so a component secret without an expiry date isn't counted in "1 certificate and 2 secrets".
- The dialog predicts the file's name from the record's own files: a system whose only files are on its components downloads a `.zip` the label called `.md` (the Done notice names the file the API sent).
- Chrome lets a second Escape close a busy dialog; the export then stops and says so, as Stop does.
- A component's links are listed under the component, not as rows of its own sections (the sample's "Depends on" row in the Interface table).
- The sample's monospaced contract number isn't reproduced: a text field doesn't say it holds an ID.
- The HTML golden files leave out the stylesheet, which has tests of its own.
- Field values of a type this build doesn't know are shown as their JSON.

## 2026-10-07: Sub-project 3b (exports: Word and PDF)

**Word with the Open XML SDK, PDF with PDFsharp and MigraDoc, both from the export document.** `DocxRenderer` and `PdfRenderer` in `Vitals.Export` render the same document as HTML and Markdown, in the same order with the same headings, and take the export theme (organization, logo, accent, fonts, footer line, Letter or A4). Packages, pinned centrally: DocumentFormat.OpenXml 3.5.1 (MIT) and PDFsharp-MigraDoc 6.2.4 (MIT, with PDFsharp 6.2.4 and two Microsoft packages); PdfPig 0.1.16 (Apache-2.0) reads PDFs back in the tests only. *Why:* spec 3 sections 3b and 4; spec 1 section 9 chose the libraries.

**The PDF is the sample's printed page.** The theme's paper and the sample's margins; page 1 opens with the running head, the plate, the sensitive notice when it applies, and contents with page numbers; from page 2 a header with the record and the organization; every page a footer with "Exported … by …", the footer line and "Page x of y", and with sensitive fields the notice over an amber rule in its header. Sections, components, knowledge entries and cards are bookmarks. A heading keeps with what follows; a data table's header row repeats and a row never splits; plates, cards, entries and figures keep to a page when they fit. MigraDoc can't shade part of a line, so the section number plates are drawn after layout; it can't put a table in a cell, so a field holding a table is drawn under its label, and a table inside a cell becomes lines. Data table columns are sized as a browser would, from the text measured in the embedded fonts. *Why:* spec 3 sections 3b and 7a; the sample's print rules and mapping notes.

**Word follows the sample's mapping.** Title for the record (in the VITALS Plate table), Heading 1 for sections, Heading 2 for components, knowledge entries ("KB-0031" first) and certificates and secrets (the expiry tag a shaded run), Heading 3 for a component's parts; VITALS Fields and VITALS Table tables (the header row repeats, short rows never split), nested where a value holds a table; Word numbering for lists; inline pictures scaled to the text width with their alt text; the notice a shaded one-cell table at the top; a table-of-contents field written with its entries, which Word updates when it opens the file (it asks first); no header on page 1, the record and organization from page 2, "Page x of y" in the footer; the title, author, subject and company in the document properties. *Why:* spec 3 section 3b; the sample's mapping notes.

**The app's fonts as TrueType, from their own releases.** PDFsharp needs TTF or OTF and the app's `@fontsource` files are WOFF2, so eight faces come from jpt/barlow 1.422, uswds/public-sans v2.001 and evilmartians/mono v1.1.0 (SIL Open Font License 1.1, the licences already beside the WOFF2 files and now copied into every build's output), with their SHA-256 checked when fetched and by a test. A font resolver, set once for the process, maps each family's regular, semibold and bold to them (italics are slanted); PDFs embed the subsets they use, and a character a face lacks is drawn in Martian Mono or as "?". Word names the fonts, with Arial Narrow, Arial and Consolas as the alternates in its font table. *Why:* spec 3 sections 7a and 8.

**A value too long for a row flows under its label.** A table row never splits across pages (MigraDoc cuts off what doesn't fit; Word hides it in a row kept whole), so only short values (at most 800 characters and 16 lines, no picture or table) sit in a fields table, card, knowledge entry or the plate; a longer one follows under its label and runs over pages, and a data table with a cell over 1,200 characters is written as lines. *Why:* nothing in a record may be lost from a printed export.

**Images in Word and PDF.** Word places PNG, JPEG and GIF, PDF PNG and JPEG (all PDFsharp reads); the builder reads only those, within HTML's caps. A picture's size is read from its header first, and one over 10,000 pixels a side, 20 megapixels or 80 MB decoded is "See attachment …", as is one PDFsharp can't open, and a PDF's pictures may decode to 240 MB together, so a small file can't make the server decode gigabytes. *Why:* spec 3 section 5.

**Text and links stay inert.** Every piece of text is written as text (the Open XML SDK escapes it; characters XML can't hold are dropped); links are http, https or mailto only (external relationships in Word, URI links in the PDF); the .docx has no macros, external template, `altChunk` or fields but its contents, PAGE and NUMPAGES; the PDF has no script or launch actions. Long words get invisible break points in a PDF so they wrap inside their cell. *Why:* spec 3 section 5.

**The dialog offers all five formats** in the sample's order (HTML, PDF, Word, Markdown, JSON), and says what a PDF and a Word file hold: "Letter pages, with page numbers", "Word headings, so the navigation pane works", images "on the page" or "in the document", and for a PDF that the sensitive notice is on every page. *Why:* spec 3 section 3a; the approved dialog sample.

**Accepted for now (3b):**
- Word asks whether to update the document's fields when it opens an export (the contents' page numbers); a reader that doesn't update fields shows the contents without them.
- The .docx names its fonts rather than embedding them: without them installed, Word uses its substitutes and LibreOffice its own.
- A character outside the shipped fonts (Latin; Martian Mono also Cyrillic, arrows and check marks) is a "?" in a PDF: Greek, CJK and emoji among them.
- The PDFsharp package's `PdfSharp.WPFonts.dll` (Segoe WP font data, Microsoft's fonts) is in the build output but **left out of published output** (the `ExcludeSegoeWPFonts` target in `Vitals.Api.csproj`). Only PDFsharp's sample and test helpers reference it, and VITALS resolves its own OFL fonts. A published app with the file removed exported Harbor HR as a 9-page PDF and as Word.
- The PDF isn't tagged for screen readers.
- GIF and WebP aren't placed in a PDF, nor WebP in Word: they are listed by name.
- The PDF's plate and notice leave out the sample's small icons and the "In this file" lamps; the Word plate draws the lamps as characters.
- The .docx's core properties are in the part System.IO.Packaging names (`/package/services/metadata/core-properties/….psmdcp`), which Word and LibreOffice read.
- There are no golden files for Word or PDF: their bytes change with the packages; the tests read them instead.


## 2026-10-07: Sub-project 3c-1 (exports: the on-call summary and the export theme)

**The export theme is a setting, its logo an unowned file.** The theme is stored in AppSettings (`ExportTheme`, JSON) with a version like the other settings (a save names the version it read; a stale one is a 409 with the current version). The logo is a file in the attachments store that no record owns, named by the logo's id. Uploading a logo keeps it waiting (`ExportThemeLogoUpload:{id}`, not audited) until a save names it, as the sample has it ("Save the theme to use it"); a save settles every upload it saw, and deletes the files nothing uses any more (never one an attachment owns). The theme's saves are audited as setting changes. A stored value that breaks a rule reads as its default, part by part; a logo whose file can't be read is logged and left out, and exports go on. *Why:* spec 3 sections 3c and 4; the review found that a single waiting upload could race a save.

**What a theme may hold** (`ThemeRules` in `Vitals.Core`): an organization of at most 80 characters and a footer line of at most 120, each one line of visible text (no line breaks, control or format characters such as bidirectional overrides and zero-width spaces, noncharacters or half surrogate pairs); an accent `#RRGGBB` white text has 4.5:1 or more contrast on (WCAG 2.2 AA; ratios are shown rounded down, so 4.46 never reads "4.5:1"); Barlow Condensed or Public Sans for headings and body; Letter or A4; a PNG or JPEG logo of at most 1 MB and 2,000 pixels a side that PDFsharp decodes. Every renderer still makes the theme safe again before using it. *Why:* spec 3 section 7a.

**The theme's endpoints.** `GET settings/export-theme` (everyone who can read: the dialog's paper, the page), `PUT settings/export-theme` and `PUT settings/export-theme/logo` (Administrators; one multipart part named `file`, a 413 over 1 MB and its framing), and `GET settings/export-theme/logo` (everyone who can read; the saved logo, inline, never sniffed, sandboxed, never cached; 404 when there is none), which the page shows. *Why:* spec 3 section 4; the fourth endpoint lets the page show the saved logo without carrying it in every read of the theme.

**The Export theme page** follows the approved sample: organization and logo, the accent with its contrast checked as it is typed (and before saving), the fonts as specimen plates, the footer line, and a live preview of Harbor HR's first page drawn with the export's own stylesheet (`src/Vitals.Export/Html/export.css`, built as the `export-preview` stylesheet and linked when the page first opens). Spec 3 section 7a puts the paper in the theme but the sample has no control for it, so a fifth section, "Paper", offers Letter and A4 as plates like the fonts. A logo is uploaded when it is chosen and used when the theme is saved; SVG, other types and files over 1 MB are refused before they are sent, and Save waits while one uploads. Unsaved changes are protected as an edit page's are: leaving the page or signing out asks first ("Leave without saving?", the edit page's dialog), and closing the tab lets the browser ask. Someone else's save is a notice with "Load the saved theme". The preview's stylesheet isn't renamed by each build, so the API sends `export-preview.css` with `no-cache`. *Why:* the approved sample `export-theme.html`; spec 3 section 7a.

**An account menu for Administrators.** An Administrator's name in the top bar opens a menu (Administration: Export theme; Sign out), as the theme sample shows; everyone else keeps the Sign out button, as the export dialog sample shows. The initial bundle's warning budget rises from 500 kB to 550 kB: the menu and the settings stylesheet (the menu's styles are global, so the shell stays inside its component style budget) bring the initial bundle to 507.8 kB (117 kB transferred). The "Administration" heading is a group's label inside the menu, and Sign out stays focusable while signing out. *Why:* spec 3 section 7a ("a new account menu on the user's name, Administrators only").

**The export dialog names the theme's paper** ("A4 pages, with page numbers"), reading the theme once. *Why:* 3b's "Next".

**The on-call summary uses the on-call panel's rules** (`OnCallBuilder`): the first Production server with a web address, the support contacts (a component without any shows its system's, saying so), the three newest knowledge entries with their solutions as one run of text, the certificates and secrets that have expired or expire within 30 days or else the next one (none on an archived record), and for a database server or database where to connect and the systems that need it, from the databases' "depends on" links. The servers are the export's own table. A database's "Connect to" is its system's generic host name whatever the system's template, as the record page shows it; a port is a number or text, anything else is left out, as on the page. Days to an expiry are counted from today's date in UTC, as a record's export counts them; the panel counts from the browser's day, so within a few hours of midnight they can differ by one. It never reads a secret's value. *Why:* spec 3 section 3c; spec 2 section 3.

**The PDF always fits one printed page.** `OnCallPage` clips every text to a length a page holds and caps the lists at the sample's five contacts, eight servers and three problems (and four watched dates and five systems); while the PDF of that, laid out by MigraDoc on the theme's paper in its fonts, is longer than a page, the caps and the fixes' length come down a step at a time, and the last two steps also clip every text but a phone number to half its length. A word wider than the room it has (64 W's for a name, an address without dots) gets a break point after every character, so it wraps at the edge instead of running off the page; words that fit are never broken. The tests lay out the longest summary there can be, with spaces and as unbroken words, with a logo and the longest organization and footer, on both papers in both fonts: it is one page, nothing crosses the margin, and it fits before the last step. Every format renders that same page and says "and N more in VITALS" under a list it cut. A database server with a production URL shows it under where to connect. A logo is decoded once a summary, not at every step. *Why:* spec 3 section 7a; the review's probes.

**PDF layout runs one at a time.** PDFsharp's font caches aren't safe across threads: two exports made at once came out laid out differently (words run together, a page longer than it fits; it showed as the occasional failure of 3b's PDF tests once more tests ran in parallel). Everything that lays out or measures text with PDFsharp (a PDF, a Word table's widths, an on-call page's fit) or decodes a logo with it holds one lock (`PdfFonts.Layout`); a test makes 24 summaries at once and checks each is laid out as one made alone. *Why:* found while verifying 3c; it affects 3b's exports too.

**Four formats, the sample's look.** PDF (MigraDoc tables; the tags, class squares and KB plates are shaded paragraphs; the sample's margins of 10 and 13 mm; who exported it and "Check VITALS for anything newer" in the foot), HTML (the sample's markup and its on-call rules, `on-call.css`, after the export's stylesheet; one page when printed), Word (tables a person can edit, shaded runs, no fields, so Word never asks to update any) and Markdown. JSON is refused. The files are named `Harbor-HR-on-call-2026-10-07.pdf`. Phone numbers are text, as everywhere in exports (links are http, https or mailto only). *Why:* spec 3 section 3c; the samples `on-call-summary.html` and `export-dialog.html`.

**`POST records/{id}/export/on-call`** (everyone who can read): `{ "format" }`, any other member a 400 at its name, made in the stored theme, sent as an attachment never cached, audited as an `Export` with `"summary": "on-call"`. The on-call panel's "Export on-call summary" opens the sample's menu of four formats; the file downloads and a toast names it. *Why:* spec 3 section 4.

**Links are checked again where they are written.** HTML and Markdown exports now write a link only when its address is http, https or mailto, as Word and PDF already did, whatever the export document holds. They write the address as the record has it (escaped), not the checked form, which would add slashes and change 3a's files; the check and the CSP stop anything else. *Why:* the review's lens on generated documents.

**One handler path for both exports.** The record export and the on-call summary share how a file is made, logged when it can't be (a 500 that says to try again, not audited), audited, and sent never cached. *Why:* so the two can't drift apart.

**Accepted for now (3c-1):**
- Uploads no save uses wait until the next save (each at most 1 MB).
- One page is guaranteed for the PDF only. The Word summary uses the PDF's cuts, but Word lays it out itself (and substitutes fonts a reader lacks), so it may run to a second page; HTML has the same cuts and the PDF's page size and margins when printed, but no test counts its printed pages.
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

## 2026-10-07: Sub-project 4a (search: the index and the API)

**Lucene.NET 4.8.0-beta00018, Analysis.Common and Highlighter, pinned.** They bring Lucene.Net.Memory and Lucene.Net.Queries (the same version) and J2N 2.1.0; all are Apache-2.0 (Lucene.NET's licence file also carries the notices of code it includes: Unicode data, BSD, MIT, and one helper class under the Microsoft Limited Public License). Lucene.Net.QueryParser and Lucene.Net.Facet are not used. PdfPig 0.1.16 and the Open XML SDK 3.5.1, pinned before, now ship in `Vitals.Search`. *Why:* spec 4 sections 2 and 8; queries are built from analyzed words, and counts come from doc values.

**Attachments' text is read at upload, within caps, and saved with the file.** A row a page (a PDF page, a Word page as Word last laid it out, an Excel sheet with its name, a slide; a text, CSV, Markdown or log file is one page) in `AttachmentText`, or one row with the reason. Caps: 1 MB of text, 15 seconds (what was read is kept; a reader still going 5 seconds later is abandoned), files over 64 MB not read, 64 MB unpacked in all (Flate, LZW and run-length streams in PDFs are sized before they are unpacked; Office packages are checked before the Open XML SDK opens them and read as streams, a chunk of text at a time), two files at a time (a file that waits more than 20 seconds for a turn is left Busy, and read when VITALS next starts). Reading never fails an upload; a file that can't be read is found by its name. *Why:* spec 4 sections 2 and 3; the review measured a 770 KB PDF using 3.4 GB and a 250 MB text node 1.5 GB before these caps.

**A one-off pass reads the files uploaded before search, claiming each first.** It runs in the background at every start, reads the files without text and those left Busy, and finds nothing to do once every file has text. Each file is claimed with a committed "Reading it didn't finish" row, replaced by its text; stopping VITALS mid-file gives the claim back. *Why:* spec 4 section 3; a second server leaves a claimed file alone, and a file that stops VITALS isn't read at every start.

**Every change search shows writes a change feed row in the same save.** A SaveChanges interceptor on every context, as the audit's: systems and components (created, deleted, or changed in what search reads: archive, restore, move and template upgrade included; a review writes none), knowledge entries, uploads and deletes, and attachments' text. A save tried again drops the rows it had added. *Why:* spec 4 section 4; nothing can change without the feed knowing.

**The feed's numbers are the database's, read with gaps.** An identity (SQL Server) or AUTOINCREMENT (SQLite) number; each server's cursor keeps the last number applied and the numbers below it not seen yet, reads those again each poll, and gives one up after 10 minutes (past 200 gaps the closest are joined). Applying a row indexes its system again from the database as it is now, so late or repeated rows do no harm. After a rebuild the missing numbers among the newest 1,000 are gaps. *Why:* spec 4 section 8; transactions commit in their own order and SQL Server's identity skips, and a counter locked by every save would make every save wait for every other.

**The feed keeps a week.** Each server trims rows older than a week once an hour, 1,000 at a time, after raising the `Search:TrimmedThrough` counter; a server whose index applied less rebuilds (checked again after each read, in case another server trimmed meanwhile). The feed's highest number is its newest row's or the trimmed-through number. *Why:* spec 4 section 4; without the highest number a feed trimmed empty made every poll rebuild.

**Each server has its own index, with its state committed inside it.** `Search:IndexPath` (default `App_Data/search`), the index in its `lucene` folder (the only thing deleted there), created for VITALS' own account, never in the web root or around VITALS itself. The format version, the rebuild generation and the feed cursor are the index's own commit data (in Lucene's `segments_N`, beside its other files) rather than a separate file, so they can never disagree with it. An index that can't be read is made again; one another process holds is retried with back-off, and searches meanwhile say it is being rebuilt. *Why:* spec 4 sections 4 and 8.

**The indexer.** Every second it applies up to 500 rows, indexing each system touched again whole (a system's name and class are in its components', entries' and files' documents), 25 systems at a time; it rebuilds when the index has no finished build, another format, an older generation than `Search:RebuildGeneration`, is further behind than the feed keeps, or ahead of the database. A rebuild empties the index and commits it unfinished first, so a server stopped halfway rebuilds again; searches answer meanwhile from what is there. Hourly it merges away replaced documents. A record whose values can't be read is indexed by its name, logged, and never stops the rest. *Why:* spec 4 sections 4 and 5.

**What a document holds.** One for each system and component, field value (a list's items one by one), knowledge entry, attachment name and attachment page; each carries its record's name, system and parent, its system's type and class (the guide's "system type" and class filters, so a component and everything on it go with its system), its own template, owner and environments (its own servers'), and whether it is archived, codes in lower case. Words come from each field type's `GetSearchText` and exact terms from `GetIndexTerms` (plus thumbprints and KB numbers); field labels aren't searched; secret values are never read. *Why:* spec 4 section 3; a list's items are what people look for ("svc_harbor_sftp").

**The query is words, phrases and exclusions, and nothing else.** At most 200 characters (a 400 otherwise); words past the sixteenth left out and counted. No Lucene syntax is ever parsed: the query is built from the analyzer's words (runs of letters and digits, lower case, accents folded, no stemming). *Why:* spec 4 sections 2 and 5.

**Ranking.** BM25 with the spec 1 boosts in five fields; from four letters a word also matches as a prefix (half its weight) and with a typo, two from eight letters (0.4), each expanding to 50 terms at most; exact terms (hosts, DNS aliases, addresses, KB numbers, thumbprints, external ids) score 10,000, so they come first; one or two words need one to match, three or more at least half; phrases must match and exclusions mustn't. A field's average length is taken over the documents that have it. Equal scores are ordered by id. *Why:* spec 4 section 3; with Lucene 4.8's average over every document a knowledge entry's title counted as fourteen times too long and lost to a short field value.

**Results.** Each hit: kind, title, its record, where it matched, a snippet (the best 180 characters of the first part with a match, every character escaped before matches are marked with `<mark>`; prefixes and typos expanded once a request, never against a hit's own text), the reason ("Name", "Alias", "Host name", "KB title", "In Servers", "In runbook.pdf, page 3"), whether an exact term matched, and a strength from 1 to 4. Counts: each filter's values over the hits that pass every other filter; kinds, types, classes and environments with every value, templates in use, owners with hits (ignoring case), active and archived. Up to 100 a page and the first 1,000 results; filters of at most 50 values. *Why:* spec 4 sections 3 and 5; the review found that highlighting a 4-letter prefix in a long page could exceed Lucene's 1,024 clauses (a 500) and that reading whole 1 MB pages for snippets cost seconds.

**Quick results, the endpoints and their limit.** `GET search/quick` gives up to three systems and components, entries and attachments, and for one word up to three hosts by their start. `GET search` and `GET search/quick` are for every reader; `POST search/rebuild` for Administrators (202 with the new generation, audited as a setting). Searches have a rate limit apart from changes, `Api:Limits:SearchRequestsPerWindow` (300 a minute a person). *Why:* spec 4 sections 3 and 5; quick results ask as a person types.

**The 50 ms budget is the index's.** A test indexes 500 systems with 5,000 knowledge entries (11,000 documents) on disk and checks that each of eleven typical queries answers within 50 ms at the median, searches and quick results (a few milliseconds on the development machine), and that the worst query a reader can send answers within a second. *Why:* spec 4 section 4; building that estate through the database would take minutes.

**An independent review read the plans and code as they were written.** Its findings are folded in: the PDF and Office memory caps, two extractions at a time, the pass's claims, joined gaps, parameterised gap reads, trimming in batches and checked after reading, the feed's highest number, the highlighter's single expansion and the shorter stored text, a bad record never stopping indexing, retrying an index another process holds, merging away replaced documents, owners counted ignoring case. *Why:* the brief's security lens (hostile files, the feed's correctness, query injection, snippet escaping, secret values).

**Accepted for now (4a):**
- Out-of-order commits on SQL Server are tested by simulation on SQLite (no SQL Server where VITALS is built); the cursor assumes no save's transaction lasts 10 minutes.
- Two servers rank the same hits a little differently until replaced documents are merged away (hourly): Lucene counts them in its statistics. They find the same hits.
- A match past a long page's first 50,000 characters is found, but its snippet shows the page's start.
- A reader abandoned at the time limit keeps using the processor until it ends (within the caps), holding one of the two turns; a file that waits more than 20 seconds for a turn is searchable by name until VITALS next starts.
- Every server runs the one-off pass's first query at each start (the claims keep a file from being read twice).
- Pictures in PDFs (DCT, JPX, JBIG2, CCITT) are counted after they are decoded; reading text doesn't decode them.
- Word pages follow where Word last laid the document out; a document saved by another program is one page.
- Locking between two processes is tested within one process; the README asks for the index on local disk.
- The index's files follow the server account's default permissions (the folder is created for VITALS' account only).
- There is no sort but best match, and a host name in a snippet has each of its words marked.
- Owners are counted under the first spelling met.
- Each server trims the feed hourly without coordinating with the others; the batches keep that cheap.

## 2026-10-07: Sub-project 4b (search: the screens)

**The API gives the screens what the samples show.** A hit's record says its system's type (the lookup's label), its owner and its template (id and name); a hit says its `context`, a record's short description or a knowledge entry's first text (at most about 180 characters, cut at a word), shown when its name or title matched rather than the name again; `GET search/quick` says how many hits the query has (`total`, the kind counts summed, as `GET search` counts them) and how many each group has. With Michael's 4b decisions (spec 4 section 9) both also say how long this server's index took (`tookMs`, measured around the index alone), and every hit says how many of the query's words and phrases it matched (`termsMatched` of `termsTotal`), its `date` (a knowledge entry's, when it was added, as the record page dates it; an upload's; a record's last change for the record and its fields), a file's `sizeBytes`, and for a hit on a server or a host name its `host`: the name that matched (a DNS alias when one did), the server's environment as the lookup labels it, its addresses, and for an alias the server it points at. *Why:* the samples' "Vended system › Class A › Dana Whitfield", "3 of 5", "See all 27 results", "29 ms", "Both terms", "PDF · 640 KB", "Sep 12, 2026" and "DNS alias of sqlclus01-n1, a server in SQLCLUS01 · Production"; one request a keystroke.

**A host's first label is an exact host name when it has a digit.** `hrsql-p01` finds `hrsql-p01.corp.riverton.example` exactly and first, with the "Exact · Host name" stamp, in the Search page and the quick results (where it names the whole host). The index keeps the label as a second exact term that remembers its whole name. A first label with no digit stays a word: `harbor` of a host `harbor.riverton.example` (a certificate's or a host name field's) would otherwise put that host above Harbor HR for "harbor hr", and `sqlprod` above anything named so. The index's format is 2, so every server rebuilds its index once. *Why:* spec 4 section 9; the digit keeps machine names exact without turning words into hosts.

**Sorting: best match, newest, system name.** `sort=newest` orders by the document's date and `sort=system` by the system's name (lower case), each best match first among equals; anything else is a validation problem, and the quick results are always best match. The Search page's Sort menu (Direction A's Search screen) sits between the count and "Show"; a choice goes to the first page and keeps the filters, and the URL carries `sort` only when it isn't best match. Under another sort the foot says "Newest first" or "By system name, best match first within each", and an exact match no longer says it is listed first. *Why:* spec 4 section 9; Direction A's Sort menu.

**Each hit's terms are counted in the index, not guessed.** For a query of two words or more, each word's own part of the expanded query (its exact terms, the word, its prefixes and typos) is read once a segment and stepped through the page's hits; phrases always match. The page shows "Both terms", "All 3 terms" or "2 of 3 terms" under the stamp. *Why:* the sample's detail line; the same matching the search used, at the cost of one scorer a word a segment.

**Snippets are never HTML in the page.** The client reads a snippet as runs of text: only the exact tags `<mark>` and `</mark>` and the five escapes the API writes mean anything; any other `<` stays text. The templates show each run as text inside `<mark>` or not; there is no `innerHTML` and no `bypassSecurityTrust…` anywhere in search. Titles, places, contexts, host lines and labels are text the client marks itself. *Why:* spec 4 section 5 escapes on the server; the client adds a second wall, so a bug in either never becomes markup.

**Close spellings are told on the client.** A mark is "as typed" when a word in it starts with a word of the query (folded as the index folds them); it is cut to that start ("Harb" of "Harbor"), and marks a separator splits are joined when the query has them together ("hrsql-p01", a quoted phrase). A hit whose marks are all close spellings gets the dashed stamp; when every hit on the page is one, the line under the box says "No exact match for harbr. Showing close spellings: harbor." with "Search for exactly “harbr”" (the word quoted). The API has no "Search instead for" suggestion, so the page offers none. *Why:* the samples' dashed stamp and line, without another API field.

**The URL is the search.** `/search?q=…&kind=…&type=…&class=…&template=…&owner=…&environment=…&archived=true&sort=newest&page=2`, the API's own names and values, only what is set. What a URL says is only ever text: the query cut to 200 characters, each filter to 50 values of at most 200, a sort the API doesn't know is best match, a page that isn't a whole number from 1 is page 1, a page past the first 1,000 results asks for the last one there is; the API checks the rest. Every change is a navigation (Back goes back through them); a page past the end, or past the first 1,000 results, goes to the last page there is (in place of the address); an edit in the box survives a filter change; a new query keeps the filters and the sort and goes to page 1, a filter or a sort goes to page 1, Clear and "Search for exactly" start afresh. *Why:* spec 4 section 3 ("shared and bookmarked").

**The Search page, as the sample.** Filters on the left (folded into a panel under 900 px): kinds, system types and environments as check boxes with counts (grey at 0), classes as plates, templates and owners as selects ("Any template"), and Include archived (a switch: "1 more result", from the archived count). Applied filters are chips that remove themselves. The line over the results says how many there are and how long the search took ("14 results · 29 ms"), with Sort and Show. Each result: its tag (a field's by its type: Server, DNS alias, URL, Contact, Secret, Certificate), the KB number or the page or sheet, its title linked to its record's page (at the entry, at the attachments), where it sits (a host's environment last), its text (for a hit on a host's name or address what it is and where: "Server in Harbor HR · Production · 10.20.6.30"; for a file found by its name its kind and size), the meter from `strength`, the reason stamp, "Listed first" for an exact match or the terms matched; other pages of a file on the same page of results fold into "Also on pages 5 and 8". Rows per page ("Show") with the size saved as `pageSizes.search` (25 unless set, 100 at most), the pager under the results, the focus on the results after a page change, and "Showing the first 1,000 of 1,234" past the API's limit (the pages stop where the API does: 33 pages of 30). The results and the line under the box are always for the search they answer, while the next one loads. The browser's title starts with the query ("payroll · Search · VITALS"), so it is in the browser's history as the address already is; the page's box has a shorter placeholder on a phone. *Why:* spec 4 sections 3 and 9; the approved samples.

**The empty page says what to type in general words.** Its legend shows plates to read, not searches to run: "a system’s name", "an alias", "a host name", "an IP address", "a KB number", "words from an error message", "words in a runbook", and the syntax as `"two words"` and `word -other`; "Check the spelling" (here and in the quick results) no longer names Harbor HR. *Why:* spec 4 section 9: a real estate has none of the sample data's names.

**No results says what to try.** Removing a filter, each applied filter with how many results there are without it, or else clearing them all with how many results there are without any (one-hit searches, at most 9, only in this state; a count that fails is unknown, never 0); fewer words for a query of three or more (a hit needs half of them), each a search to try; archived records, with how many match; the spelling. *Why:* the sample's "Filtered to nothing" and "Only archived".

**The top bar's box.** A combobox and grouped listbox, as the record picker: after 2 characters and 120 ms it asks `GET search/quick`, an answer to text since changed is dropped (and nothing of it can be chosen, by keyboard or mouse), a group with an exact match comes first, groups show "of N" when there are more, hosts (by the start of their name) have their own group, and the last row is always the Search page ("See all 22 results for “harb”", or "Search again, including archived records" when nothing matched). A knowledge entry found by its title or number shows where it is and its date; a file found by its name, its kind and size; a host, what it is, where, its environment, its address when that matched, and for a DNS alias the server it points at. Arrows, Enter, Escape (the list, then the box), Tab; none of them while an input method composes. Each row says to a screen reader what it is, where, why it matched and, for text inside a body or file, that text; a host row starts with the host. "/" and Ctrl K (⌘ K on a Mac; the key's place too, for other keyboard layouts) focus it from anywhere, except while typing in a text field, a select or rich text, while an input method composes, or with a dialog open; Ctrl Shift K and Alt / are left alone. Where the box isn't shown (a phone's Search page) they go to the page's own box. The box loads just after the frame (`@defer (on immediate)`, drawn inert until then): the initial bundle stays under its 550 kB budget. *Why:* spec 4 sections 3 and 4; the sample; searches' own rate limit.

**On a phone the box opens the search sheet, a true modal dialog.** Under 700 px, focusing, tapping or typing in the top bar's box opens a native `<dialog>` shown with `showModal()`: a box of its own with Cancel, the results, and its own polite region, over the whole screen. The page behind is inert and doesn't scroll; Tab and Shift Tab go round the sheet's controls rather than out to the browser; Escape and Cancel close it, keeping what was typed, and the focus goes back to the top bar's box (which doesn't open the sheet again until it is tapped or typed in); choosing a result closes it; a window that grows wider than a phone closes it. Under 520 px the top bar's box has a row of its own, and on the Search page it is left out (that page has its own box). *Why:* spec 4 section 9; a screen reader can no longer reach the page behind it.

**Field hits open their record's page at the top.** Knowledge entries open at their anchor and attachments at the record's attachments; the record page has no anchor for a single field yet. *Why:* the hit carries the field's key and section title, not the section's anchor.

**The samples' words for two reasons.** "Short description" and "Tags" from the API read "In short description" and "In tags". *Why:* the samples.

**Lucene.NET's licence is accepted.** Lucene.NET is under the Apache License 2.0; its licence file also carries the notices of code it includes, among them one helper class (`LimitedConcurrencyLevelTaskScheduler`) under the Microsoft Limited Public License, whose platform clause limits that code to Microsoft run-time technology such as .NET, which VITALS runs on. Michael accepted it on 2026-10-07; the README's Layout says so. *Why:* spec 4 section 9; spec 4 asked for MIT or Apache-2.0 packages, and this is the one notice beyond them.

**An independent review read the plan and code as they were written,** with a security lens on snippet rendering, URL-carried queries and the keyboard shortcuts, and, for the 4b decisions, on the new response fields (host names, addresses, environments and alias targets are values every reader already reads on the record's page; a secret's value never reaches the index), the sort parameter (a closed set, refused otherwise) and the snippets (unchanged). Found and fixed while the plan was written: an answer to older text could be shown and opened while the newer search waited; Enter and the arrows acted during an input method's composition; a page past the end showed nothing, and page sizes that don't divide 1,000 offered a page the API doesn't serve; host rows didn't say their host to a screen reader; a failed count read as "no results without it"; the line under the box and the marks described the last answer under a new query; the focus was lost after a suggested filter's chip; a page past the first 1,000 results stayed in the address; "Use fewer words" was offered where fewer can't find more; Ctrl K missed other keyboard layouts; a query cut at 200 could split an emoji; the exact group wasn't first; "Use fewer words", "Without any, N results match", the browser's title and the phone's placeholder were missing; a screen reader heard "dNS aliases of"; for the 4b decisions it found the new fields, the sort parameter and snippet escaping sound (a server's names, addresses and environment come with the record every reader gets, whatever columns its page shows; a secret's value never reaches them), and found and fixed: a context cut at 180 characters could split an emoji; a single-label DNS alias could be reported as the server whose first label it shares; the terms count relied silently on the query's clause order; an empty `sort` was refused; "Opening …" wasn't said after the phone's sheet closed; the sheet put the focus in its box after the tap rather than within it (a phone's keyboard may not come up); narrowing the window to a phone's left the dropdown open. *Why:* the brief.

**Accepted for now (4b):**
- Close spellings are judged from the marks on the page of results, not across every result.
- The initial bundle has about 3 kB left under its budget.
- Pages of one file fold into one result only within a page of results, so a page can show fewer rows than its size.
- The quick results' "nothing matches" text sits outside the listbox (the sample has it inside), so the listbox holds only options.
- A host's line doesn't repeat the server's role (the sample's "Database (export staging)"), and its address isn't set in the monospaced face; a match in the role still shows in the snippet.
- The hosts group has no "of N": the quick results give the first three hosts only.
- The quick results are always best match first; only the Search page sorts.
- "Newest" mixes dates of different kinds: an entry's when it was added, a file's upload, a record's last change.
- Until a server has rebuilt its index to format 2 (seconds after it starts), results from the old index show no date or file size.
- The system-name sort compares lower-case names byte by byte, so an accented name sorts after z.
- A host's first label is exact only when it has a digit, a narrowing of spec 4 section 9 that Michael is asked to confirm.
- The phone's sheet was checked in Chromium at phone sizes, not on a phone's own browser.

## 2026-10-07: Running on two or more servers

**Data-protection keys are in the database, under one application name.** ASP.NET Core's EF Core key store (`Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` 10.0.12, MIT, pinned) keeps them in `DataProtectionKeys`, and every server uses the application name `VITALS`, so a cookie or antiforgery token one server made is read by every other. A certificate (`DataProtection:CertificateThumbprint`, or `CertificatePath` and `CertificatePassword`) encrypts them at rest; a setting that names no usable certificate stops startup, and without one the API warns at every start outside Development. The tests keep in-memory keys unless a test asks for database keys. Key files kept before are not imported: the application name used to be each server's install folder, so nothing they protected could be read under the shared name; everyone signs in again once after the upgrade. *Why:* the multi-server spec, 3.1; the review found that an import could keep nobody signed in, and that imported keys would have stayed unencrypted under a certificate.

**Attachments are in the database, 4 MB a chunk.** `DatabaseAttachmentStore` writes an upload a chunk at a time while counting its size and SHA-256, in one transaction (the caller's when it has one, so the sample data's upload commits or rolls back with it), and stops at the size limit; the checks after it (content signature, text for search) are as before, and a refused file's chunks are deleted. Reading returns a stream that loads one chunk at a time through the caller's context, can seek and knows its length; deleting an attachment removes its row, text and chunks in one transaction. Chunks are keyed by the file's storage name (an attachment's `StoragePath`, or a logo's id), not by the attachment, because they are written before the row exists and a logo has no row. *Why:* the multi-server spec, 3.2.

**The files kept on disk before move into the database once, on one server.** `AttachmentMove` runs in the background at every start until it has finished: on a server whose `Storage:AttachmentsPath` exists and holds files, under a lease (a counter holding when it ends, taken and renewed before each file by a conditional update; another server takes over when it runs out, and stopping gives it back), it copies each attachment and logo not in the database yet, in one transaction each, kept only when its size and SHA-256 are the recorded ones. A missing or changed file is logged and left alone, and the attachment is listed with `available: false` ("File unavailable" on the record's page) until it is uploaded again. Until the move has finished, a file not moved yet is read from disk, and search's one-off text pass leaves a file it can't find for a later start. Disk files are never deleted; the log says when the folder can go. *Why:* the multi-server spec, 3.2; the review found that a server without the folder could otherwise have marked every file missing for good.

**The bulk export line is in the database.** `BulkExportJobs` holds each job (owner, format, chosen systems, place in line, state, lease, attempt, progress, file facts), `BulkExportChunks` its finished `.zip` (4 MB a chunk, by job and attempt). Starting and taking a job each raise the line's counter row first in their transaction, which serialises them across servers (the second waits for the first to commit, under READ COMMITTED with or without row versioning) and gives a start its place in line; a unique index on the active owner is a second safety net. One waiting or running job a person (409), twenty waiting (503), the request's audit event and the replacing of the person's waiting file all commit together. A worker on each server takes the oldest job (or one whose lease ran out) only while no job holds a live lease, so one runs at a time; it renews its two-minute lease every 30 seconds, and each take raises the job's attempt, so only the holder can record progress, fail it, store its file or finish it. A server that stops cleanly puts its job back at the front of the line; one that dies is taken over when its lease runs out, and the job starts again from the beginning (its systems' `Export` events are recorded again); a job taken over three times after its server died fails, but a rolling restart never fails one. Failing or giving back a job only touches its file when that attempt still held it. The `.zip` is still made in the server's own folder (with the free-space checks), then stored; it is ready only when every chunk is there. Any server streams it; it is removed once downloaded, a day after it finished (shown as removed from that moment), or when the person's next export replaces it, and its chunks stay an hour more so a download under way finishes. The sweep (every server, every ten minutes, each step one statement) deletes chunks no running or ready attempt owns and forgets finished jobs after a week. *Why:* the multi-server spec, 3.3; the review's lens on leases and takeovers.

**Startup work runs under a lock.** Migrations, roles, reference data, the admin account and sample data run while `IStartupLock` is held: on SQL Server `sp_getapplock` (exclusive, session-owned, resource `VITALS:Startup`, apart from EF Core's own migration lock) on an unpooled connection of its own, waiting up to `Startup:LockTimeoutSeconds` (300); a result below 0 stops startup with a critical log line saying why. On SQLite it is nothing to wait for. The seeders' tolerance of a second instance stays as a second safety net. *Why:* the multi-server spec, 3.5.

**Forwarded headers from listed proxies only.** `Proxy:KnownProxies` (addresses; an IPv4 one also as its IPv4-mapped IPv6 form) and `Proxy:KnownNetworks` (CIDR) are the only sources believed for `X-Forwarded-For` and `X-Forwarded-Proto`, `Proxy:ForwardLimit` (1) proxies deep; ASP.NET Core's default trust of loopback is cleared, and with none listed the middleware isn't added. It runs first, so HTTPS redirection, HSTS, Secure cookies and the per-address rate limit see what the proxy saw. *Why:* the multi-server spec, 3.6.

**`GET api/v1/health/ready`** answers 503 (`starting`) until the startup work is done and the server's search index has been built or brought up to date once, then 200 (`ready`), and 503 again while the server stops so a load balancer drains it; anyone may call it, it is never cached, and neither it nor `GET api/v1/health` redirects plain HTTP to HTTPS (a probe would count the redirect as down). *Why:* the multi-server spec, 3.6.

**The end-to-end run's ports can be chosen.** `VITALS_E2E_API_PORT` and `VITALS_E2E_WEB_PORT` (5180 and 4200 unless set); the script starts the API with `dotnet run` (no launch profile, so SpaProxy stays out) and the dev server with `npm start` on its port once the API listens. *Why:* a run must be able to stay clear of a VITALS already running on the usual ports.

**An independent review read the plans and code as they were written,** in two rounds, with a security lens on chunked storage, the file move, leases and takeovers, the startup lock, forwarded-header trust and data-protection keys. Its findings are folded in: the move only on a server with the folder, no key import, the line's counter row ensured and checked, a cheap check before taking the lock, a cap on takeovers that a clean restart doesn't count, takes conditioned on the lease as read, a grace before removed files' chunks go, chunk counts checked before a file is ready, failing or giving back a job never deleting another attempt's file, cancellations that surface as other errors, the lock's return code, command timeout and release, the plain-key warning, a moved file re-checked against its row, an export going on without a file deleted while it was read, readiness while stopping, health probes never redirected, and tests for loopback trust, a client-written forwarded address, work done inside the startup lock and a takeover that cleans up.

**Accepted for now (multi-server):**
- Rate limits count per server; the README says how to divide them.
- SQL Server is tested only through its model, the startup lock's SQL and how its answer is read: there is no SQL Server where VITALS is built. The line's tests of two servers asking or taking at once run on SQLite, where every write transaction waits for the one before anyway, so they don't prove the counter row's lock; the "first run on Windows" list has the lock, two servers starting and taking at once with READ_COMMITTED_SNAPSHOT on and off, and a timing of a 1 GB bulk export download.
- A server that lost its lease without knowing yet can record one more system's `Export` event before it stops.
- The 503 while stopping lasts only until the server stops listening: a load balancer should drain a server before it is stopped.
- Leases compare times written by different servers' clocks: keep them in sync. A lease is two minutes, so a skew of seconds does no harm.
- A job taken over is exported again from the start, so its first systems' `Export` audit events appear twice.
- A crash between storing an upload's chunks and saving its row leaves chunks nothing reads (as files on disk could be left before).
- A file's chunks are read with a blocking query when a caller reads synchronously (an upload's content check reads a few bytes that way).
- A certificate can't be rotated without signing everyone out once (only one certificate decrypts the keys).

## 2026-10-08: Trusting load balancers without their addresses

**`Proxy:TrustPrivateNetworks` believes forwarded headers from any private or loopback address.** That means 10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16, 127.0.0.0/8, fc00::/7 and ::1, alongside listing proxies by address or network, which is still the stricter option. It is off by default. *Why:* Michael pointed out that installers usually don't know or control their load balancers' addresses. VITALS uses the headers only to recognise HTTPS (without them a TLS-terminating load balancer causes a redirect loop) and to count signed-out requests per client for the rate limit. Someone on the internal network who can reach a server directly could fake either, but neither grants access, and account lockout still protects passwords.

## 2026-10-08: Sub-project 5a (the dashboard)

**An account has an email address, and Only mine matches it.** Administrators set it with the users API (`email` in `POST users`, and in `PUT users/{id}`, which must send it, null or empty to clear it; checked as one address, at most 256 characters, set without changing the security stamp, so nobody is signed out); `GET users` shows it. `GET dashboard` says the account's address (`email`, lower case) and whether the panels were narrowed (`mine`); an account without one gets everything, and the page turns "Only mine" off with "Your account has no email address, so VITALS can’t tell which records are yours. An Administrator can add one." *Why:* spec 5 section 3 ("matched by the account's email"); accounts had no address, and single sign-on (sub-project 6) will supply one.

**Who a record belongs to is a projection, `RecordContacts`.** Each save rebuilds a record's owner (when it has a name or an email) and its support contacts in order, internal or external, with their email addresses lower-cased (invariant). Only mine is a record whose owner or internal support contact has the account's address, or a component of such a system; external contacts never match. The page's "N systems you own or support" counts the systems with any matching active record. Only mine leaves "Recently updated by you" as it is: it is the person's already. *Why:* spec 5 section 3 ("RecordContacts, refreshed on every save"); the owner's row makes the match exact and the same on SQLite and SQL Server, whatever the collation.

**Required fields left empty are a projection too, `MissingFields`.** Each save rebuilds them with their labels and their place in the layout, by the rule a save reports as `missingRequired` (a test checks they agree). *Why:* the Incomplete panel counts every record's gaps; reading every record's document and template at each dashboard would grow with the estate.

**The `Dashboard` migration** adds `RecordContacts` and `MissingFields` (foreign keys Restrict, not audited: the record's save is) and indexes the audit log by person, record, time and action, replacing the index on the person alone. Sub-project 5b adds its own tables in a migration of its own. *Why:* each phase is one pull request; "Recently updated by you" is answered from that index.

**A one-off pass fills the projections for records saved before them.** At startup, under the startup lock and after the migrations, once a database (`Dashboard:Rows` in `Counters`): a system with its components in one save, read again and written once more when a save meanwhile replaced rows the pass read; a record that can't be read is logged and left without rows, and never stops the rest; a pass that stops part way runs again at the next start. A failure is logged and doesn't stop startup. *Why:* spec 5 section 3 ("a one-off pass fills it for existing records"); the review found that one bad record would otherwise stop the pass at every start, under the lock.

**The dashboard's rules.** Days are counted from today's UTC date, as review dates are. Expiring soon: watched dates up to 90 days ahead and every one already past, soonest first (one that expired long ago stays first until it is renewed); critical up to 7 days or past, warning up to 30, upcoming up to 90, edges included. Needs review: past the review date when `NextReviewDue` is before today; with a threshold of N days, also records whose last review (or, never reviewed, creation) is N days ago or more; overdue first, most overdue first, then oldest first; a component is on its system's class's cycle, or the default. Incomplete: required fields left empty on any record; for systems, no owner email, and no knowledge entries on the system or its active components; most gaps first. Recently updated by you: the person's latest change to each active record from the audit log (exports and reveals aren't changes), how many UTC days ago, said in a few words: a record's own event speaks for its save, fields by their sections' titles, its columns as Identity, as the edit page groups them ("Changed Identity and Environments", "Marked as reviewed", "Added KB-0031", "Uploaded runbook.pdf"). Archived records are left out of every panel. *Why:* spec 5 section 3 "5a"; the approved sample.

**`GET dashboard`** (everyone who can read) answers the four panels with their totals in one request, each paged on its own (`expiringPage`, `expiringPageSize`, … `recentPageSize`; 1 to 100 rows, 5 unless set), with `mine` and `reviewThresholdDays` (0 to 3,650; 0 is off). Each row names its record (id, kind, name, and its system's id, name and class). An expiring row also has its field key and item id, for 5b's acknowledgements. *Why:* spec 5 section 3 ("API").

**The page.** `/` goes to `/dashboard`, a screen loaded when first opened (the initial bundle stays at 546.77 kB, under its 550 kB budget), and the rail's Dashboard is live. It asks for the dashboard once the person's preferences are read (`ready`), so Only mine and the threshold apply from the first answer, and keeps showing a panel's last page while the next loads. Each panel is a component of its own, so each stays inside the 4 kB component style budget. Preferences: `dashboard.mine`, `dashboard.reviewThresholdDays`, and `pageSizes["dashboard.expiring"]` (and `review`, `incomplete`, `recent`), offered as 5, 10, 25 and 50 and cut to 100. A changed page size says "Rows per page saved for you."; the threshold says "Saved". After a page change the focus stays on the pager once the page has arrived; a page past a panel's end (its rows went meanwhile) goes to the last page there is. If the first answer fails, the panels make way for the notice and Try again. Editors get New system and the ways to fill gaps (the edit page; the record's knowledge panel); Readers read. *Why:* spec 5 section 3; the approved sample; 4b's note on the initial bundle.

**Acknowledge waits for 5b.** The sample's Acknowledge buttons and acknowledged rows aren't drawn yet; a button that does nothing is worse than none (2a's rule). *Why:* acknowledging is 5b's.

**Where the page differs from the sample.** The eyebrow is the day only: the organization's name is only in the export theme. An expiring item links to its system, and names its component, as the sample does. A watched date is "Watched date", named by its field's label. "No contact" when there is neither an owner nor an internal contact. A record never reviewed says "Never · added Jan 14, 2026". Needs review's column is "Record", as components are in it. A system without an owner email says "so its owner gets no reminders" (the sample says "so no one gets its reminders", which isn't so once 5b sends to internal contacts too). *Why:* what VITALS knows, and saying it accurately.

**Performance.** A test builds 500 systems with four components each (two watched dates, an owner and two contacts each, a third with a required field empty) and 10,000 changes, and checks that the whole dashboard with Only mine and a threshold answers within a quarter of a second at the median (about 20 ms on the development machine). Expiring soon and Recently updated are paged in the database; Needs review and Incomplete read a few columns of the active records and page in memory. *Why:* spec 5's "hundreds of systems".

**An independent review read the plan and code as they were written,** with a lens on the date and threshold rules, the Only mine matching and performance. It found the date rules and their SQL sound on both providers (checked at midnight), and Only mine sound; in a second round it read the plans (replaying every step of both against the commits, which they reproduce exactly), the screens and the end-to-end test. Found and fixed: the one-off pass stopped at one unreadable record, at every start, under the lock, and could race a save (now per record and per system, read again once); its startup test passed without the pass (now a database from before the dashboard, started again); the audit index didn't cover the action filter; a page's layouts read every version of a template; Only mine was matched in memory against a list (now a set, and in SQL for Needs review); the systems count left out systems supported only through a component; a page size remembered over 100 made the dashboard fail; an archived component made its system count as the person's; a page past a panel's end left it empty with no way back; the panels said "Loading…" forever after a first answer that failed; "Recently updated" counted local days where the rest counts UTC days; the end-to-end test put the shared data back only when it passed (now always, through the API); tests of exports and reveals, a template upgrade's missing fields, and the focus after a page change.

**Accepted for now (5a):**
- Upgrading needs the servers on the older version stopped first (the README says so): a server still on it saves records without their dashboard rows, and a save landing while the pass fills a record that had no rows yet could leave them twice until the record's next save.
- Only mine leaves "Recently updated by you" as it is, though spec 5 says it narrows every panel.
- The threshold says "Saved" when it is chosen; the preference is saved a moment later (as every preference is).
- An account's email is set through the users API only, until an administration page exists.
- An item that expired long ago stays at the top of Expiring soon until it is renewed.
- A panel that is asked for its next page asks for all four again (one request, about 20 ms).
- The API's tests count days from the real UTC date: run across midnight UTC they could fail.
- A preference changed less than 0.4 s before a reload is lost (as since 2a-1).

## 2026-10-08: Sub-project 5b (reminders)

**Email goes through MailKit 4.18.1, pinned, in a small project of its own, `Vitals.Email`.** MailKit and MimeKit are under the MIT licence; they bring BouncyCastle.Cryptography 2.7.0 (MIT too). `IEmailSender` connects once and sends one message to one address at a time, so a refused address fails only its own digest; a relay's failure is said in plain words (what happened, what to do, and what the relay said, never a password), with whether it ends the connection. Tests use an in-process SMTP server on 127.0.0.1 and a fake sender; nothing in the tests or the end-to-end run can reach a real relay. *Why:* spec 5 section 3 ("MailKit (MIT, pinned) behind `IEmailSender`").

**The schedule is a daily time in the server's time zone, not a cron expression.** `Reminders:RunAt` (07:00 unless set) on the server's clock, every day. A run is due once today's time has passed and today's run hasn't happened, so a server that was down at the run time runs it when it starts; a day missed altogether isn't made up the next morning (that morning's run sends whatever is due by then). A run is named by the UTC day of its scheduled time, so servers agree on it whatever their zones, and a day never has two; a time a clock change skips is taken an hour later. *Why:* spec 5 asks for "a configurable schedule"; one email a day at a chosen time is what a digest needs, a time field is what the approved sample shows, and a cron expression would let an Administrator send several digests a day by mistake.

**One server runs each day's reminders, through a lease.** Every server runs the job, which looks once a minute. The first to insert the day's `ReminderRuns` row (unique by day) runs it, holding a five-minute lease that it renews every minute and inside the transaction that records the run's digests; another server takes over a run whose lease has lapsed, with a conditional update, so only one can. *Why:* spec 5 section 3 ("claims each daily run with a database lease (the bulk export pattern), so exactly one server runs it"); the review found that a run longer than its lease could be taken over while still sending, hence the heartbeat.

**Everything a run sends is recorded before it is sent, and nothing is sent twice.** A run first brings review dates up to date, then plans (a pure planner: what opens, closes, moves and is due, and to whom), and records in one transaction each person's digest, as rendered (subject, text and HTML), with its items marked as sent at their windows. Only then does it send: a digest is marked Sending just before it goes and Delivered or Failed after. A digest left Sending by a server that stopped is marked Unconfirmed and never sent again, as it may have arrived. A digest that failed is tried again at the next runs as the message it was (three tries in all, then Gave up); when the relay can't be reached, the run's digests wait, saying why, without a try counted against anyone. Before a digest goes, it is withdrawn if every item in it has since been acknowledged or closed; a digest still waiting when the person's next one is made is merged into it (Withdrawn, "merged"). *Why:* spec 5 section 3 ("a crashed run is taken over without double-sending"; "failures are recorded per digest and retried at the next run").

**Who gets reminders.** A record's owner and its internal support contacts with an email address, and for a component its system's too: only those two roles, so never an external or vendor contact; addresses are checked, lower-cased and taken once, the owner first. One digest a person a day, its items grouped by system. An item with nobody to send to stays due, so the first person added gets it. *Why:* spec 5 section 3; the review asked for an allowlist of roles, not a blocklist.

**Windows and repeats.** A date is due at the smallest window it has crossed (the windows, then the day itself) unless a reminder already went, or someone acknowledged it, at that window or a smaller one: a date first seen 20 days ahead gets one reminder (30 days), not two. A review is due once its date has passed, then every repeat until the record is reviewed. An item closes when its date is renewed or removed (in that save, by the person who saved), its record is reviewed (in the review) or archived, or its review date moves to today or later (the run closes these); a review date that moves but is still past keeps the item and its reminders. Windows are counted on UTC days, as the dashboard counts them. *Why:* spec 5 section 3 "5b"'s rules; the dashboard and the email must agree.

**Acknowledging.** Editors and Administrators acknowledge an item from the dashboard, the record's page or the email's link, with a required note of up to 500 characters: a date is quiet until its next window (after the day itself, until it is renewed), a review for one repeat. A date or review no reminder went for yet can be acknowledged too (its item opens then). Each acknowledgement keeps who, when and the note, and is audited (`ReminderAcknowledgement`); the dashboard's Recently updated doesn't count it as a change to the record. *Why:* spec 5 section 3 "5b".

**`POST reminders/acknowledge` instead of `POST reminders/{id}/acknowledge`.** The request names the record, what the reminder is about (`expiry` with its field and item, or `review`) and its date, as the dashboard and the record page know them. *Why:* a date can be acknowledged before any reminder went for it, when there is no reminder id yet; the spec's path assumed one. The other endpoints are the spec's: `GET records/{id}/reminders` (Readers), `GET reminders` (the log, Administrators), `GET` and `PUT settings/reminders` and `POST settings/reminders/test` (Administrators).

**The settings and the password.** The settings are stored as one `AppSettings` row (`Reminders`) and the windows where they always were (`ExpiryReminderWindows`); a change is audited as the rows change and needs the version read. The password has a row of its own, encrypted with AES-256-GCM under the secret values' active key and bound to its row (`vitals-setting-v1:Reminders:SmtpPassword`), never returned (only `passwordSet`), never logged, and recorded in the audit log as `{"password":{"redacted":true}}`. A saved password goes only to the relay it was saved for: a change to the host, port, security or user name needs it again (or its removal). A password in the configuration is used only when the host, port, security and user name are configured too, so the page can't point it at another server (otherwise it is ignored, and the page says so). Signing in needs STARTTLS or TLS. Settings under `Reminders` in the configuration win and are read-only on the page; a configured value that isn't valid is ignored and the page says so. Reminders can be turned on only with a relay, a sender's address and the public address. *Why:* spec 5 section 3; the design log's note that the SMTP password must be redacted before this sub-project.

**Send a test email** goes to the Administrator's own account address (none, and the page says how to add one), through the relay on the page, saved or not (with the saved password when the relay is the saved one), and is logged with who sent it. *Why:* the approved sample; it takes no address, so it can't be used to send mail anywhere else.

**Email links don't bypass sign-in.** Each item links to its record (`/systems/{id}` or `/components/{id}`) and its Acknowledge link adds `?acknowledge={reminder id}`; the link carries no token. Someone signed out signs in first and lands there; the record page then opens the dialog for an Editor, tells a Reader that only Editors can acknowledge reminders, and says when the reminder was acknowledged or closed meanwhile, isn't on this record, or the record is archived. *Why:* spec 5 section 3 ("opened by the email's link, after sign-in").

**The `Reminders` migration** adds `ReminderItems` (one open item per date or review, by a unique open key), `ReminderAcknowledgements`, `ReminderDeliveries` with `ReminderDeliveryItems`, and `ReminderRuns` (unique by day), for both providers. Digests and runs are kept for a year; items and acknowledgements stay with their records. *Why:* spec 5 section 3 (5a's migration already added `RecordContacts`).

**The screens.** The Acknowledge dialog (from the dashboard's Expiring soon and Needs review rows, and a record's Reminders section), each record's Reminders section and the plate's reminder tag, the Reminder settings page and the Reminders log page, from an Administrator's account menu, all loaded when first opened: the initial bundle is 548.92 kB, under its 550 kB budget, and each component's styles under 4 kB. The log is filtered and paged as a register is, its page size remembered (`pageSizes["reminders.log"]`). *Why:* the approved samples in `docs/design-samples/sub-project-5/`.

**See what a reminder email looks like** (added at Michael's request on 2026-10-08, after the plans): the settings page links to `/settings/reminders/preview`, as the sample does, which shows the digest the run would send the signed-in Administrator if it went now (`GET reminders/preview`, Administrators: the run's own planning and digest, read-only, nothing recorded, sent or audited), or a made-up example in the windows and repeat in force when nothing would go to them, labelled Example. The subject, the HTML part in an `iframe` sandboxed with no permissions (`sandbox=""`: no scripts, an origin of its own; its `srcdoc` document also inherits the app's Content-Security-Policy) and the plain text side by side, stacked on a phone; the page loads when first opened. The frame's document is set directly, as Angular's sanitizer would strip the inline styles an email is made of (the HTML is VITALS's own renderer's, every record value escaped); `DomSanitizer` would also have put the initial bundle over its budget. Review dates are taken as saved (a run recomputes them first), an item a run would open has a made-up id in its Acknowledge link, and links start with `https://vitals.example.org` until the public address is set. axe can't enter a frame that runs no scripts (it waits for good), so the end-to-end test checks the page without the frame and the email's HTML on a page of its own. *Why:* Michael chose to keep the approved sample's link.

**Where the screens differ from the samples.** No organization name in the pages' text (it is only in the export theme). A system's footnote lists every component with how many reminders each has open. Times are in the reader's own time zone; the run time is the server's and says which zone. The log has one line per digest (with how many tries), not one per try. *Why:* what VITALS knows, and saying it accurately.

**An independent review read the plans and code as they were written,** with a security lens. Found and fixed: a saved password would have gone to a changed relay (now only to the relay it was saved for); signing in over plain text was allowed (now STARTTLS or TLS); subjects carried whole record names (now capped); a run's day was the server's local day (now the UTC day of its scheduled time); changing the windows didn't count as a settings change for the version; review items whose date moved were closed and reopened; recipients were found by leaving out external contacts rather than by taking owners and internal contacts; the log's address filter had no index; a relay's password could appear in a serialized relay; a run longer than its lease could be taken over while sending (now a heartbeat); digests held back by a relay problem were sent beside the next day's (now merged); a retry sent items acknowledged meanwhile (now withdrawn); the digests count could drift on takeover; moves were unconditional updates; job tests raced their background loops. In a third round, on the screens and the end-to-end tests: a password in the configuration went to whatever relay the page named (now only with the whole relay configured); the end-to-end run inherited the developer's own `Reminders__*` settings, which could have sent the sample data's digests through a real relay (now left out); the test's mail relay could stay open when signing in failed; an email's link to an archived record told an Editor only Editors could acknowledge (now it says the record is archived); two claims in these notes didn't match the code.

**Accepted for now (5b):**
- The log is filtered in memory from the period's rows (a year at most): fine for a department's volume, to be paged in the database if it grows.
- An Administrator can send test emails to their own address as often as the rate limit allows; each is logged.
- Every server must be in the same time zone, as the run time is the server's.
- A server on an older version, until stopped, neither sends nor closes reminders when a date is renewed (the next run closes them).
- Times shown to readers are in their own zone, the run time in the server's: across zones they read differently.
- A record's Reminders section shows everyone who can read it why a digest wasn't delivered, in the relay's words (which may name an internal host): it helps whoever fixes the record's contacts.
- The Acknowledge dialog on a record's page names the person by name among the recipients, not "you": the page doesn't know the person's address (the dashboard does).

## 2026-10-08: Sub-project 6a (the admin screens: Administration, Users, Lookups and Settings)

**When each account last signed in.** `VitalsUser.LastSignInAt` (UTC, null until the first sign-in) is written by a successful sign-in straight to the row, so it changes neither the account's concurrency stamp (an Administrator's edit at that moment still succeeds) nor the audit log, which leaves it out like the security stamp. A refused sign-in records nothing. `GET me` says the account's `email`. *Why:* spec 6a section 3.5; a sign-in is not a change to the account.

**The rules of an Administrator's changes.** Nobody can deactivate their own account, remove their own Administrator role or reset their own password (a 409 that says what to do instead), and the last active Administrator can't be deactivated or lose the role. Every change to accounts first writes the Administrator role's row, so changes run one at a time: two Administrators can't demote each other at once, nor two accounts take one address. No two accounts share an email address, compared as Identity normalizes them (a 400 at `email` naming the account that has it); an account that shares one from before keeps it until it changes. Deactivating gives the account a new security stamp, so its sessions end at their next request. *Why:* spec 6a sections 3.2 and 3.5.

**Passwords VITALS makes.** A new account and a reset get, unless the request gives one, three words from 1,103 everyday words and a number from 10 to 99, joined by hyphens, the first word capitalized ("Tidal-ferry-cobalt-47"), chosen with `RandomNumberGenerator`: about 37 bits, easy to read out, and within Identity's rules, which ask for a capital (the sample's has none). The response carries it once (`CreatedUserResponse`, 201; `PasswordResetResponse`, 200 where a reset answered 204 before), with `Cache-Control: no-store`; it is never stored as it is, logged or audited. The screens show it once, in the dialog, and drop it when the dialog closes. *Why:* spec 6a section 3.7; 37 bits is plenty behind the sign-in lockout for a password its owner is asked to change.

**Changing your own password.** `POST me/password` (current and new) for everyone signed in, from the account menu: a wrong current password counts towards the lockout, the same password again or one that breaks the rules is a 400, and every other session ends while this one is signed in again. Audited as the account's change by its owner, the password redacted. *Why:* spec 6a section 3.7.

**Who the Administrators are.** `GET administrators` (everyone who can read) names the active Administrators, for the explanation a non-admin gets at `/admin` and the account page's note on your own account. *Why:* spec 6a section 3.7.

**The accounts register and an account's page.** `GET users` filters by text (name, user name or email), highest role, status and whether there's an email, pages, and counts every account; each account says when it was created and, deactivated, when and by whom, from the audit log. `GET users/by-name/{userName}` is an account's page: the account, its password's last change (made, reset or changed by its owner, from the audit log) and the active records whose owner or internal contact has its email (what Only mine matches). *Why:* spec 6a section 3.2 and the approved sample; facts the audit log holds need no new column.

**Recent activity and the suggested email.** `GET users/{id}/activity?take=20`: the account's last changes from the audit log, the events one save wrote as one change (an account's roles join its own save; a save the read's limit cut short is left out rather than shown in part), each with what it was about in words and a key to link with. `GET users/{id}/suggested-email`: for an account without an address, the one its active records give for its name (owner or internal contact; names compared in .NET, so non-ASCII names match on SQLite too), unless another account has it. *Why:* spec 6a sections 3.2, 3.5 and 3.7.

**The organization's name and the public address are Settings.** `organizationName` (one line, at most 80 characters) and `publicAddress` (a bare origin: a path, query or user name is refused; stored as its origin) sit with the default review cycle under the settings' version. While reminders are on the address can't be emptied. Configuration sets it with `PublicAddress` (or `Reminders:PublicBaseUrl`, its old key), which wins and is shown read-only. At startup an address stored with the reminder settings moves once to Settings; one that isn't a bare address doesn't, and the log says so without its text. `GET organization` says the name to anyone, signed in or not. The export theme keeps its own organization; its renderers take Settings' when it has none. *Why:* spec 6a sections 3.4, 3.5 and 3.7; the review found the theme page would otherwise have saved a copy of the name as its own.

**Lookup usage and the overview.** `GET lookups/{category}/usage` (Administrators): each value's uses, archived records included (they keep a value from being deleted), the list's last change, and for system classes the active systems' review facts with today's UTC date, so the page can say which reviews a changed cycle moves and which become overdue. `GET admin/overview` (Administrators): what each admin page holds and its last change, in one request. *Why:* the approved samples' readouts.

**The Administration area.** The rail's Admin item opens `/admin` for everyone: Administrators get the overview, anyone else an explanation naming the Administrators. The admin pages are for Administrators only (the guard sends others to `/admin`). The account menu is on everyone's name: who you are, your role ladder, Change your password (a dialog loaded when first opened) and Sign out. The export theme and reminder pages moved from `/settings/…` to `/admin/…`; the old addresses redirect to the same fixed paths, keeping the query and fragment. Templates are on the overview, read-only and without a page, until 6b. *Why:* spec 6a sections 3.1 and 3.7.

**The organization's name on the screens.** The sign-in page's legend header ("VITALS" when there is none), the dashboard's date line and every record's plate show it, read once from `GET organization`; a save on the Settings page shows the new one everywhere at once. *Why:* spec 6a section 3.4.

**The bundle and the styles.** The sign-in page now loads when first opened, as the admin pages do, which keeps the first screen's bundle at 535.0 kB, under its 550 kB budget (548.9 kB before 6a; the Admin item, the account menu and the organization's name added the rest). Pages are made of small components (the overview's rows, the lookup lists' plates, a value's order and code, a class's cycle, how a link reads, where the name appears, a password shown once) so each component's styles stay under 4 kB. *Why:* the budgets.

**Users and an account's page.** The register, filtered as the sample does (text, role buttons with counts, status, email), its page size remembered (`pageSizes.users`), says what a missing account email costs (only Only mine and the Administrator's own test email; reminders go to the addresses on records) with the address the records suggest. An account's page shows its role ladder in the plate's class block, its facts, the notices (deactivated, no email, your own account) and its last 20 changes under the reader's days. New user and Edit are one dialog: the user name is suggested from the name (first initial and surname, accents dropped) until typed; one role is chosen and saved with the roles it includes; your own Administrator role is locked; an edit, a deactivation or a reactivation reads the account again and changes only what it means to. A password shown once stays until Done or Close (Escape doesn't close it). Deactivate lists the records whose reminders still go to the address and, refused because it would leave no active Administrator, says so with Close and Reload. Reactivate sets a new password too unless unticked. *Why:* spec 6a sections 3.2 and 3.7 and the approved sample.

**Lookups.** `/admin/lookups/{list}` (system classes unless named): a list is saved whole with the version read (sort orders 10, 20, …). Someone else's save in between is a conflict whose changes stay listed in the save bar until Reload; a value left out while in use is refused as the API says. Move up and Move down keep the focus on the moved value and a live region says where it went; the grip drags. A value's uses link to Search filtered by it, archived records included. After a save, every screen's lookup lists are read again. *Why:* spec 6a section 3.3 and the approved sample.

**Settings.** `/admin/settings`: each field is checked when left and on save; the public address is required only while reminders are on, read-only when the configuration sets it, and its link preview opens it only once it passes. The default cycle says which classes use it. *Why:* spec 6a section 3.4 and the approved sample.

**Where the screens differ from the approved samples.** Generated passwords start with a capital (Identity's rules). Move up and Move down sit side by side at 30 px, not stacked at 17 px, for WCAG 2.2's 24 px target size, which axe enforces; the Order column is wider for it. How a link type reads uses "Record A" and "Record B", not sample systems' names; the Settings page's plate scene shows "A system". The leave dialog is the one the other settings pages use ("Leave and discard", "Stay"), not "Discard and open Environments". A refused deactivation's button reloads the account, not "the list". On your own account page, "Change your password" opens the account menu's dialog rather than a toast pointing there. The export line on the Settings page says the theme's name is used, "or this one when the theme has none" (Decision 120: the theme no longer copies it). *Why:* accessibility, Identity's rules, and saying what VITALS does.

**The end-to-end tests.** An Administrator creates Jordan Castillo's account (Permit Portal's owner in the sample data, so Only mine has records to find; not Dana, whom the dashboard test uses), Jordan signs in with Only mine on offer, a reset ends Jordan's session and only the new password works, and once deactivated Jordan can't sign in; System types' Vended is renamed and moved with the keyboard, the leave dialog asks, and the Systems list offers the new label; the organization's name shows on the sign-in page; the admin pages and dialogs meet WCAG 2.2 A and AA in Light and Dark (the dialogs once their opening animation ends). The test puts the types and settings back for the tests after it. *Why:* spec 6a section 3.6.

**An independent review read the plans and code as they were written,** with a security lens, in two rounds. On the API: a suggested email missed non-ASCII names on SQLite (names are now compared in .NET); the public address's move kept a user name in the address and logged the old value (it now moves only a bare address and logs only the host); the export theme saved a copy of the organization's name as its own (its renderers now fall back instead); activity cut a save in half at its limit (a cut save is now left out); an Administrator could reset their own password and lose their session (now refused, with Change your password named); the address checks gained edge-case tests. On the screens: an edit, a deactivation or a reactivation sent the whole account as the page had read it, so it could undo another Administrator's change made since (each now reads the account again and changes only what it means to); an answer without a password showed an empty "shown once" box (now said as a failure); reading the account again after a reset could take the shown password off the screen if that read failed (the page now reads it again when the dialog closes); Escape closed a shown password (now only Done or Close does); your own account's note said you were the only Administrator until the list of them arrived; on Lookups, what was said about one list stayed when another opened, a save that finished after another list opened wrote into it, and edits made while saving were lost (each fixed); Settings took any 409 for someone else's save; a backslash passed the address check; and five things for screen readers (the password's context on Copy, the locked-role note, a non-standard role, the Offered switch's name, a live region that spoke at every keystroke) and the focus after a dialog whose button went with the change. *Why:* the brief; Michael's 2026-10-05 rule keeps reviews to this one, while the plans are written, rather than rounds after.

**Accepted for now (6a), for Michael to confirm:**
- Accounts have no version: two Administrators changing the same account's same detail at the same moment, the last save wins (each save reads the account first, so only a change made in that moment is lost).
- Generated passwords are about 37 bits (three words and a number), and nothing forces a change at first sign-in: the reset says to change it, and the lockout makes guessing it online impractical. Four words would make about 47 bits.
- The capital on the first word, and resets answering 200 (with the password) where they answered 204.
- Templates are on the overview, read-only, with no page until 6b.
- An account's activity says which sections of a record changed, not which fields.
- The sign-in page loads on its own (a few kilobytes after the first screen) to keep the first screen's bundle under budget.
