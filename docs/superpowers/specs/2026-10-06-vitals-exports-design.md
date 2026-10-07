# VITALS sub-project 3: exports. Design spec

Date: 2026-10-06 · Status: approved in conversation · Sources:
- `docs/VITALS Build Guide.md` ("Output formats")
- the Foundation spec, `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md` ("spec 1"; §9 records the export decisions made then)
- the sub-project 2 spec, `docs/superpowers/specs/2026-10-05-vitals-record-editor-viewer-design.md` ("spec 2")
- `docs/design-log.md`

## 1. Context

Sub-projects 1 and 2 are complete (PRs #1–#24). Systems, components, knowledge entries, links, attachments and database platforms can be read and edited in the app.

The guide asks for documentation that people who don't use VITALS can read: "A user picks a system, chooses what to include (components, knowledge entries, attachments, sensitive fields), and exports. Every export renders from the stored record. The same content order and headings appear in every format."

The guide's formats:
- stand-alone HTML (one file, styles and images embedded, readable offline and printable);
- Markdown;
- Word (.docx);
- PDF;
- JSON (full, stable and versioned, so a later import is possible).

Its principle is "one source, many outputs".

Already decided in spec 1 §9:
- The server builds one neutral document model, and every format renders from it.
- HTML is a single file with embedded CSS and base64 images.
- Word uses the Open XML SDK, and PDF uses PDFsharp/MigraDoc (MIT).
- JSON carries the schema id `vitals.export/v1`.
- Sensitive fields are left out unless chosen, and exports that include them carry a visible notice.

## 2. Decisions made with the product owner (2026-10-06)

| Question | Decision |
|---|---|
| The guide's optional extras | **All three are in:** an on-call one-pager, a bulk export of all systems, and export themes. |
| Secret values in exports | **Never.** Exports carry secret and certificate metadata (name, where it is used, location such as a vault path, owner, expiry) and say "Value stored in VITALS". "Include sensitive fields" decides whether secrets and certificates appear at all. |
| Keeping exports | **Log only.** Each export is generated on demand and downloaded, never stored. The audit log records who exported what, in which format, with which options. |
| Where the theme is set | **A small Administrator page now** ("Export theme"), with a live preview. It joins the admin area when that sub-project arrives. |
| Order | **3a:** document model, JSON, Markdown, HTML, export dialog. **3b:** Word and PDF. **3c:** on-call one-pager, bulk export, theme page. |

## 3. Phases

Each phase ends with a pull request that leaves a working app. Each phase is done when its plan's own checks pass: build with 0 warnings, all tests, lint, `check:api`, the build checks and Playwright. There are no review rounds and no screenshot sign-off (Michael, 2026-10-05).

**Samples first.** Before the 3a plan, HTML samples in Direction A go in `docs/design-samples/sub-project-3/` for approval:
- the export dialog;
- one exported system as stand-alone HTML. Its look also sets the Word and PDF layouts.
- the on-call one-pager;
- the Export theme page.

### 3a. The document model, JSON, Markdown and HTML

- **The export document:** one server-side model built from the stored record.
  - It starts with a title block holding the plate's facts: name, kind, system, type, class, owner, template, last review and next review due, pinned fields, and the archived marker.
  - Then come the template's sections in their order, record-only fields, components (optional), knowledge entries (optional), links, and attachments (optional).
  - Empty fields and sections are left out, as on the reading page.
- **JSON:** the record itself, written directly from the stored data rather than from the export document, so it stays complete and importable.
  - **Envelope:** `{ "schema": "vitals.export/v1", "exportedAt", "exportedBy", "options", "containsSensitive", "record", "components"?, "knowledgeEntries"?, "links", "attachments"? }`.
  - **Attachments:** listed as metadata with their SHA-256. File bytes are never inlined.
  - **Schema:** a JSON Schema for v1 is published at `GET exports/schema/v1` and kept in the repository. Changing the format means a new version.
- **Markdown:** a `.md` file.
  - With attachments included, it is a `.zip` holding the `.md` and an `attachments/` folder, and images are referenced relatively.
  - Text that isn't rich text is escaped. Rich text becomes Markdown (headings, lists, links, code, bold, italic).
- **HTML:** one stand-alone file with the theme's CSS inline and images as `data:` URIs. It is readable offline and printable, with print CSS for page breaks.
  - It carries its own `<meta http-equiv="Content-Security-Policy">` allowing no script.
- **The export dialog**, on system and component pages:
  - **Format:** HTML, Markdown, JSON (and Word and PDF from 3b).
  - **Include:** components (systems only), knowledge entries, attachments, and sensitive fields (secrets and certificates, metadata only).
  - **Sensitive notice:** a notice plate appears when sensitive fields are included.
  - **Download:** the file is downloaded with a safe name, such as `Harbor-HR-2026-10-06.html`.
- **Audit:** every export writes an `Export` audit event: record, format, options, and whether sensitive fields were included.

### 3b. Word and PDF

- **Word (.docx):** built with the Open XML SDK from the export document.
  - It uses real Word heading styles (so the navigation pane and a table of contents work), Word tables for key/value blocks and tables, numbered and bulleted lists, and inline images.
  - Document properties hold the title and author.
- **PDF:** built with PDFsharp/MigraDoc from the export document.
  - Every page has a header (the record name, plus the organization from the theme) and a footer (page x of y, the export date, and the theme's footer line).
  - When sensitive fields are included, the sensitive notice appears on every page.
  - Fonts are embedded: the app's self-hosted fonts, or the theme's.

### 3c. The extras

- **On-call one-pager:** a short export per system or component. It follows the on-call panel's rules (spec 2 §3):
  - contacts;
  - production URL and environments;
  - the three newest knowledge entries;
  - what has expired or expires within 30 days;
  - for a database server, the systems that need it.

  It comes in every format except JSON, with "Export on-call summary" on the on-call panel. It never includes sensitive fields beyond the expiry list.
- **Bulk export** (Administrators only): every system, in one chosen format, as a `.zip`.
  - It holds one file per system, with components and knowledge entries, plus `vitals-export.json` (the JSON envelope for every record) and a `README.txt` saying what is inside and when it was made.
  - Archived systems are included only if the Administrator chooses.
  - **A background job:** it can be slow, so `POST exports/bulk` starts it and `GET exports/bulk/{id}` reports progress and then serves the download.
    - A finished file is kept in a temporary folder until it has been downloaded or a day has passed, whichever comes first; a clean-up job removes it.
    - One bulk job runs at a time.
  - The Systems list shows a "Bulk export" button to Administrators.
- **Export theme** (Administrators only): a page with a live preview of a sample export. It sets:
  - an organization name;
  - a logo (PNG or JPEG, stored like an attachment);
  - an accent colour, with WCAG contrast checked against white text;
  - the body and heading fonts, chosen from those the app ships;
  - a footer line, such as "Riverton County IT · Internal use".

  The theme applies to HTML, Word and PDF. The default matches Direction A. The theme is stored in `AppSettings` (key `ExportTheme`), with the logo as a file in the attachments store that no record owns.

## 4. Architecture

- **`Vitals.Core`: the export document model.**
  - `ExportDocument`, `ExportSection`, and blocks: heading, paragraph, rich text, key/value, table, list, image, notice, page-break hint.
  - **Field-type exports:** each `IFieldType` gains `Export(definition, value, context)`, which returns blocks, beside `Validate`, `GetSearchText` and `GetIndexTerms`. Adding a field type means one more `Export`; renderers never see field types.
  - **Rich text:** a converter turns the sanitized rich-text subset into blocks.
- **`Vitals.Data`: `ExportBuilder`.**
  - It loads the record, its template snapshot, and the chosen components, knowledge entries, links and attachments, with sensitive fields included or left out as chosen.
  - It builds the `ExportDocument` and `ExportContext`. Attachment bytes are read through `IAttachmentStore`, capped per image and per export.
  - It never reads `SecretValues`.
- **`Vitals.Export`: a new project, one renderer per format.**
  - `MarkdownRenderer`, `HtmlRenderer`, `DocxRenderer`, `PdfRenderer` and `JsonExporter` (the last from the stored record).
  - Renderers depend only on `Vitals.Core`'s model and the theme.
  - Package licences are checked when they are added (MIT or similar): Open XML SDK, PDFsharp/MigraDoc.
- **API endpoints:**

  | Endpoint | Who | What it does |
  |---|---|---|
  | `POST records/{id}/export` | Readers | Body `{ format, includeComponents, includeKnowledge, includeAttachments, includeSensitive }`. Returns the file as an attachment with a safe name, `nosniff` and `no-store`. |
  | `POST records/{id}/export/on-call` | Readers | Body `{ format }`. |
  | `GET exports/schema/v1` | Anyone signed in | The JSON Schema. |
  | `POST exports/bulk` | Administrators | Starts a bulk job. |
  | `GET exports/bulk/{id}` | Administrators | The job's status. |
  | `GET exports/bulk/{id}/file` | Administrators | The finished file. |
  | `GET settings/export-theme` | Readers | The theme, for the preview and for renderers. |
  | `PUT settings/export-theme` | Administrators | Changes the theme. |
  | `PUT settings/export-theme/logo` | Administrators | Uploads the logo. |

  Exports are POSTs, so they pass the antiforgery check. They are documented in OpenAPI by the existing conventions and listed in `EndpointProtectionTests`.
- **Client:**
  - an export dialog (`records/export-dialog`);
  - "Export on-call summary" on the on-call panel;
  - Bulk export (Systems list, Administrators);
  - the Export theme page (`/settings/export-theme`, Administrators), linked from the user menu until the admin area exists.

  Downloads go through `HttpClient` as blobs, so the antiforgery header is sent and errors can be shown.

## 5. Errors and safety

- **Secret values never reach the exporter.** `ExportBuilder` reads no secret values. A test seeds a secret value and checks that it appears in no format's output, in a single export or a bulk one.
- **Sensitive fields:** secrets and certificates are left out unless chosen. When they are included:
  - every format shows the notice "Contains sensitive fields: secrets and certificates (metadata only)". HTML, Markdown and Word show it at the top, and PDF on every page.
  - JSON sets `containsSensitive: true`.
  - The audit event records it.
- **Rich text:** it is sanitized when saved (spec 1 §4.4) and again when it is converted to blocks.
  - HTML exports carry a no-script Content-Security-Policy.
  - Markdown escapes everything that isn't rich text, and links keep only `http`, `https` and `mailto` (spec 2 §6).
- **Images:**
  - **Allowed:** PNG, JPEG, GIF and WebP from the record's own attachments.
  - **Caps:** about 5 MB per image and 25 MB per export. An image over a cap becomes "See attachment <name>".
  - SVG is never embedded.
- **File names:** the record name with only safe characters, plus the date and the extension. They are sent with `Content-Disposition: attachment`.
- **Archived records** can be exported and are marked "Archived" in the title block.
- **Errors:**
  - 404 for an unknown record;
  - 400 at the field for an unknown format or option;
  - a render failure is logged and returns a 500 with a plain title, and the dialog offers "Try again";
  - a bulk job reports `failed` with its reason and can be started again;
  - 409 if a bulk job is already running.
- **Rate limits:** exports share the unsafe-request rate limit of 120 per minute per user. Bulk exports are limited to one at a time.

## 6. Testing

- **Core:** each field type's `Export` is tested with empty, normal and edge values, and the rich-text-to-blocks converter is tested.
- **Data:** the `ExportBuilder` options (components, knowledge, attachments, sensitive), empty fields left out, section order, archived records, image caps, and that no secret value is read.
- **Export:** Markdown and HTML golden files for Harbor HR and SQLCLUS01. Word is checked by opening the `.docx` with the Open XML SDK (heading styles, tables, images). PDF is checked by extracting its text (title, sections, the notice on every page when sensitive). JSON is checked against the v1 schema. The secret test runs across every format.
- **Api:** roles for every endpoint (`EndpointProtectionTests`), options and 400s, safe file names and headers, audit events, bulk jobs (start, progress, download, expiry, one at a time, 409), and the theme (contrast check, logo upload).
- **Client:** unit tests for the dialog, the on-call button, bulk export and the theme page.
- **Playwright:**
  - export Harbor HR as HTML and as PDF, and check the downloads;
  - an on-call summary;
  - axe on the dialog and the theme page in light and dark;
  - bulk export, which runs as an Administrator.

## 7. Out of scope

- Importing JSON. The format is designed so it can come later.
- Scheduled or emailed exports (sub-project 5 may add them).
- Exports of search results (sub-project 4).
- Storing exports, and an export history beyond the audit log.
- Per-user themes.

## 7a. Samples approved (2026-10-06)

The samples in `docs/design-samples/sub-project-3/` were approved by Michael on 2026-10-06, together with these choices:
- **Paper size:** the theme has a Letter or A4 choice, with Letter as the default. It applies to PDF, Word and HTML print styles.
- **HTML fonts:** HTML exports embed the app's fonts (about 250 KB), so a file looks the same offline. Word names the fonts and falls back to Arial Narrow, Arial and Consolas.
- **Bulk export** always leaves out attachments and sensitive fields.
- **The on-call summary** shows each problem's fix, not just its title. The renderer caps contacts, servers and problems so the summary always fits one printed page, and says "and N more in VITALS" when something is cut.
- **Export theme** is reached from a new account menu on the user's name (Administrators only) until the admin area exists.
- **The theme's accent** is the dark fill behind white text (default `#111B27`), checked for contrast. Amber and red keep their expiry meaning and can't be themed.
- **Logos** are PNG or JPEG up to 1 MB.
- **Page breaks:** none are forced; a heading always stays with what follows it.
- **After a download** the dialog stays open with "Download again". A slow export can be stopped.

## 8. Open points for the plans

- **PDF fonts:** MigraDoc needs TTF/OTF files. Decide in 3b which font files the app ships (the `@fontsource` packages ship WOFF/WOFF2), and check their licences (OFL).
- **Bulk job hosting:** a hosted background service with an in-memory queue, which fits a single instance (spec 1 §9). Record the multi-instance limitation.
- **Large records:** cap the total size of an export and say so if it is reached.

## 9. Bulk export of chosen systems (decided with Michael on 2026-10-07)

This section changes the bulk export of §3 "3c" and §4.
- **Choosing systems:** the Systems list gets row checkboxes, with "Select all on this page" and "Select all N matching the filters". The selection bar's "Export N systems" opens the bulk export dialog for exactly those systems. The selection works with the list's filters, so "all class A" or "all Infrastructure" takes two clicks.
- **Who can export:**
  - **Readers** can bulk export a chosen set of systems. They could already export each one singly, and the same rules apply: no attachments or sensitive fields, and each one is audited.
  - **"Every system"** stays Administrators only. It is reached from the Systems list's Bulk export button, as the approved sample shows.
- **Jobs:**
  - Each person can have one job at a time; a second request while one is running gets a 409 for that person.
  - The server runs jobs one at a time, in order. A job waiting its turn shows "Waiting" with its place in line.
  - A person sees and downloads only their own jobs; Administrators see only their own too.
  - Finished files are kept until downloaded or for a day, as before.
- **API:**
  - `POST exports/bulk` takes `{ format, systemIds?, includeArchived }`. With `systemIds` (1 to 1,000 ids of systems the caller can read), Readers can use it. Without them, it means every system and needs an Administrator.
  - `GET exports/bulk/{id}` and `GET exports/bulk/{id}/file` serve only the job's owner.
- **Contents:** the `.zip` and its `README.txt` list the chosen systems. A chosen system that was deleted or archived in the meantime is reported in the README rather than failing the job.
- **Samples:** before the build, the Systems list sample (`docs/design-samples/sub-project-2a/systems-list.html`) and the bulk export part of `docs/design-samples/sub-project-3/export-dialog.html` are updated to show selection and the queue, for approval.

