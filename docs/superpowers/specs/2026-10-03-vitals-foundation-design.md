# VITALS Foundation: design spec

Date: 2026-10-03 · Status: approved in conversation, pending written review · Source: `docs/VITALS Build Guide.md`

## 1. Context and decomposition

VITALS is too large for one spec. It is split into sub-projects, each with its own spec, plan, and build cycle:

| # | Sub-project | Depends on |
|---|---|---|
| 0 | Visual design samples (`docs/design-samples/`), reviewed before any UI styling is built | none |
| 1 | **Foundation** (this spec): solution, data model, field-type registry, core API, local sign-in, seed data, tests | none |
| 2 | Record editor and viewer (Angular) | 0, 1 |
| 3 | Exports: Markdown and JSON, then HTML, Word, PDF | 1 |
| 4 | Search (Lucene.NET) | 1 |
| 5 | Dashboard and reminder jobs | 1, 2 |
| 6 | SSO (Entra ID), role refinement, audit history view | 1 |

Decisions for later sub-projects that the Foundation must not block are recorded in section 9.

## 2. Goals of the Foundation

- A new developer clones the repo, runs one command, and gets a running API that serves the Angular app, with seed data and a local admin account.
- The flexible field model is complete: every field type in the build guide exists, validates, reports searchable text, and reports expiry dates.
- Systems, components, templates, knowledge entries, reviews, and links can be created, read, updated, and deleted through a versioned, documented API.
- Local sign-in works with three roles enforced on every endpoint.
- Every change to records and templates is captured in an audit table (the history UI comes in sub-project 6).

Non-goals for the Foundation: any styled UI, exports, search, dashboard, reminders, SSO, attachment upload UI.

The Foundation is the largest sub-project. Its implementation plan is phased, with a working, tested state at the end of each phase:
1. Solution scaffold, core model, field-type registry
2. Persistence and projections
3. API and local authentication
4. Secrets, attachments, audit
5. Seeding and the Angular scaffold

## 3. Technology and layout

```
VITALS/
  Vitals.slnx              solution (.NET 10 default XML format)
  src/Vitals.Api/          ASP.NET Core Web API (.NET 10); serves built Angular from wwwroot
  src/Vitals.Core/         domain model, field-type registry, validation (no EF, no ASP.NET)
  src/Vitals.Data/         EF Core DbContext, entity configuration, seed data
  src/Vitals.Data.Sqlite/  migrations for SQLite
  src/Vitals.Data.SqlServer/ migrations for SQL Server
  client/                  Angular (current major), standalone components, signals, no NgModules
  tests/Vitals.Core.Tests/ xUnit
  tests/Vitals.Api.Tests/  xUnit + WebApplicationFactory against SQLite
  docs/design-log.md       short decision log
```

- **One command:** `dotnet run --project src/Vitals.Api`. In Development, `Microsoft.AspNetCore.SpaProxy` starts the Angular dev server (`npm start`, proxying `/api` to the API) automatically. `dotnet publish` runs the Angular production build and copies it into `wwwroot`.
- **Database:** provider chosen by configuration (`Database:Provider` = `Sqlite` | `SqlServer`). SQLite is the default for development and tests. Each provider has its own migrations assembly. No provider-specific SQL in queries; JSON is stored as text and never queried inside the database.
- **IDs:** `Guid` version 7 for all entities. Never rely on ID order for sorting (SQL Server orders `uniqueidentifier` differently); sort by explicit columns.
- **Dates and times:** timestamps are UTC `DateTime`; calendar dates (expiry, review due, renewal) are `DateOnly`. No `DateTimeOffset` columns (the SQLite provider cannot compare or order them in queries). A global value converter marks every `DateTime` read from the database as `DateTimeKind.Utc` (SQLite returns `Unspecified`).
- **Startup order** (normal runs): load configuration → resolve the secret key (generate in Development if missing) → apply migrations → seed reference data → seed admin → seed sample data (which encrypts sample secret values, so the key must exist first).
- **Environments:** `Development` (local), `Testing` (used by `Vitals.Api.Tests`; in-memory SQLite, in-memory secret key, `Seed:SampleData=false` unless a test opts in, no user-secrets), and `Production`.
- **Build-time OpenAPI:** `Microsoft.Extensions.ApiDescription.Server` writes the OpenAPI document during build, so client type generation never needs a running API. That tool executes `Program.cs`, so all startup work (migrations, seeding, secret-key checks, SpaProxy) is skipped when the entry assembly is `GetDocument.Insider`; the build never touches a database.
- **First run:** the API project has the standard MSBuild target that runs `npm install` in `client/` when `node_modules` is missing, so `dotnet run` really is the only command.
- **API documentation:** OpenAPI document from `Microsoft.AspNetCore.OpenApi` at `/openapi/v1.json`; **Scalar** (`Scalar.AspNetCore`) serves the interactive reference at `/scalar`. Enabled in Development; in other environments, enabled for Administrators only (configurable).
- **Angular client types:** generated with `openapi-typescript` from the OpenAPI document into `client/src/app/api/schema.d.ts` by an npm script. Services are thin and use `httpResource` / `resource` for reads and `HttpClient` for writes.
- **Angular in the Foundation:** project scaffold only (standalone bootstrap, routing, a sign-in page and an empty shell, with minimal structural CSS). No visual styling until a design direction is approved.

## 4. Data model

### 4.1 Records: systems and components

One table `Records`, mapped with EF Core table-per-hierarchy into `SystemRecord` and `ComponentRecord`. A single table lets knowledge entries, expiry watches, attachments, links, reviews, and audit refer to "a record" uniformly.

| Column | Systems | Components | Notes |
|---|---|---|---|
| Id | ✓ | ✓ | |
| Kind | `System` | `Component` | discriminator |
| SystemId | null | ✓ | root system of a component |
| ParentComponentId | null | optional | set for a sub-component; max depth 2 (system → component → sub-component), enforced in the domain |
| Name | ✓ | ✓ | required; unique among siblings (rule below) |
| ShortDescription | ✓ | ✓ | plain text, ≤ 500 chars |
| Aliases | ✓ | ✓ | JSON array of strings |
| TypeCode | ✓ | optional | lookup `SystemType` (seeded: Vended, Developed); required for systems, optional for components (a developed feed can belong to a vended system) |
| ClassCode | ✓ | null | lookup `SystemClass` (seeded: A, B, C, D) |
| OwnerName, OwnerEmail | ✓ | optional | free entry (the owner need not be a VITALS user); reminder emails go to OwnerEmail |
| TemplateId, TemplateVersion | ✓ | ✓ | the template version the record currently follows |
| Document | ✓ | ✓ | JSON text, see 4.3 |
| LastReviewedAt, LastReviewedBy | ✓ | ✓ | denormalized from latest Review |
| NextReviewDue | ✓ | ✓ | stored, with defined recompute triggers (see 4.6) |
| SortOrder | | ✓ | order among siblings |
| IsArchived | ✓ | ✓ | soft delete; archived records are hidden from lists by default. Archiving a system archives its components; restoring restores them |
| CreatedAt/By, UpdatedAt/By | ✓ | ✓ | |
| ConcurrencyStamp | ✓ | ✓ | `Guid`; EF concurrency token (portable across providers). Regenerated only by writes of editor-owned content (rule below) |

**Editor-owned vs server-owned columns.** Editor-owned: Name, ShortDescription, Aliases, TypeCode, ClassCode, Owner*, Document, ParentComponentId, SortOrder. Only `PUT` of the record, `upgrade-template`, archive, and restore change these and regenerate `ConcurrencyStamp`. Server-owned: LastReviewed*, NextReviewDue, IsArchived of components cascaded from a system, audit columns. These are not in the write model. Writes that touch only server-owned columns leave the stamp alone. Those writes are reviews, `NextReviewDue` recomputes and secret values, so "Mark as reviewed" never makes someone's open edit fail with 409. Archive and restore of a system regenerate the system's stamp. Cascaded component changes regenerate each component's stamp, because a component that was archived must not accept an edit.

**Name uniqueness** is enforced in the domain service, not by a database index (nullable scope columns and collations behave differently across providers). Comparison is trimmed and case-insensitive (`StringComparison.OrdinalIgnoreCase`). Scope: systems are unique among non-archived systems; components are unique among non-archived siblings under the same parent (the system, or the parent component). Restoring an archived record re-checks the rule.

**Moving components:** a component may change `ParentComponentId` within the same system (depth rule re-checked). Moving a component to another system is out of scope for the Foundation.

Deliberately **not** a column: ServiceNow CI or any external system ID. These are captured with the **External reference** field type (4.4) and can be required and pinned by a template.

### 4.2 Templates

- `Templates`: Id, Name, AppliesTo (`System` | `Component`), Description, CurrentVersion, IsArchived, audit columns.
- `TemplateVersions`: TemplateId, Version (int), Definition (JSON), CreatedAt/By. Saving a template creates a new version; versions are immutable. `PUT templates/{id}` must carry the `expectedVersion` it was edited from; a stale value returns 409, so two administrators cannot both create version N+1.
- **Definition JSON:**
  ```json
  {
    "sections": [ { "key": "vendor", "title": "Vendor", "order": 30 } ],
    "fields": [
      {
        "key": "serviceNowCi", "section": "overview", "label": "ServiceNow CI",
        "type": "externalReference", "settings": { "source": "ServiceNow CI" },
        "help": "Configuration item ID and name, entered by hand.",
        "required": false, "order": 5, "pinned": true
      }
    ]
  }
  ```
- **Core sections.** The sections `overview` (Overview), `environments` (Environments), and `supportContacts` (Support contacts) are added automatically to every template's effective layout; a definition may override their title and order but need not declare them. Every template, regardless of definition, includes three locked core fields that the guide's baseline requires: `longDescription` (rich text, section Overview), `environments` (list of Server, section Environments), and `supportContacts` (list of Contact, section Support contacts). Templates may change their labels, help text, order, and required flag, but cannot remove them. Code relies on these keys (reminders read `supportContacts`).
- **Seeded templates.** Every seeded template has a **Certificates and secrets** section with `certificates` (list of certificate) and `secrets` (list of secret). These are ordinary template fields, not locked core fields.
  - **Vended System** (system). Vendor section: vendor name, support portal URL, contract number, renewal date (watched), escalation notes. License and contract section: license count, license model, notes. External reference "ServiceNow CI": optional, pinned.
  - **Developed System** (system). Repositories (list of URL), Build and deploy (rich text), ServiceNow CI (optional, pinned). Dependencies between systems use `RecordLinks` (4.5), not a field.
  - **`recordLink` field vs `RecordLinks`:** `RecordLinks` is the canonical relationship and appears on both records. The `recordLink` field type is a one-way reference inside a record's own content (for example "Upstream system" in an Interface table) and is not mirrored on the target.
  - **Interface** (component). Direction, protocol, endpoint host, schedule, transfer settings (rich text).
  - **Integration** (component). Integrated product, protocol (for example SAML, OIDC, REST), endpoint URL, configuration notes (rich text).
  - **Scheduled Job** (component). Schedule, host, run account, failure handling (rich text).

### 4.3 Record document

```json
{
  "schemaVersion": 1,
  "values": { "longDescription": "<p>…</p>", "environments": [ { "id": "…", "host": "hrapp-p01.corp.riverton.gov", "ips": ["10.20.4.11"], "role": "App", "environment": "Production", "url": "https://harbor.riverton.gov", "notes": "" } ] },
  "extraSections": [ { "key": "operations", "title": "Operations", "order": 90 } ],
  "extraFields":   [ { "key": "maintenanceWindow", "section": "operations", "label": "Maintenance window", "type": "text", "required": false, "order": 10 } ]
}
```

- `values` is keyed by field key. A field's effective definition is the template version's definition, or the record's `extraFields` entry ("added to this record only"). A record-only field key may not equal a template field key in the record's template version (400 on save).
- **Item identity:** every object-shaped value (contact, server, secret, certificate, url, recordLink, externalReference), whether a single field value or a list item, and every table row carries a stable `id` (Guid). The server assigns ids that are missing. Secrets, expiry watches, and validation errors refer to a value by `(fieldKey, id)`.
- **Template upgrade:** a record moves to a newer template version only when an editor accepts it (`POST /records/{id}/upgrade-template`).
  - Fields the new version adds appear empty.
  - Fields the new version removes, if they hold a value, are copied into `extraFields` with their old definition. If their section was also removed, it is copied into `extraSections`. No data is lost.
  - If a record-only field has the same key as a field the new version adds, and the types match, the value is adopted by the template field and the record-only definition is dropped.
  - If the types differ, the value moves to a renamed record-only field. The same applies when a template field the record holds has a different type in the target version (possible when a key was removed and later re-added).
    - The new key is the base key, trimmed so the result fits in 64 characters, plus `Record`. If that key is taken, `Record2`, `Record3` and so on are used.
    - Any `SecretValues` rows are re-keyed to the new field key in the same transaction.
  - A record on an older version keeps working indefinitely.
- **Effective layout** = template sections and fields ∪ extra sections and fields, ordered by `order`.

### 4.4 Field-type registry

Field types live in `Vitals.Core` as classes implementing one interface, registered by key. Adding a type later means one new class plus one Angular editor component; no schema change.

```csharp
public interface IFieldType
{
    string Key { get; }                    // "text", "certificate", …
    string DisplayName { get; }
    string Description { get; }            // shown in the "Add field" picker
    bool IsSensitive { get; }              // secrets: excluded from exports unless asked (see Sensitivity below)
    bool IsScalar { get; }                 // may be a table column
    Type SettingsType { get; }             // C# class for per-field settings, e.g. list item type, external reference source
    IEnumerable<FieldError> ValidateSettings(JsonObject? settings, FieldPath path);  // run on template and record-only field saves
    JsonNode? Normalize(JsonNode? value, FieldDefinition def);                       // trim, sanitize, drop unknown properties, assign ids; null = no value
    IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition def, FieldPath path, IFieldValidationContext context);
    bool HasValue(JsonNode? value, FieldDefinition def);                             // for the required (completeness) flag
    IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition def);     // text + weight hint
    IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition def);
    IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition def);      // host, ip, environment, external id, link type
}
```

Rendering to export formats is added to the same classes in sub-project 3. `GET field-types` publishes each type's settings as JSON Schema generated from `SettingsType` with `System.Text.Json.Schema.JsonSchemaExporter` (no third-party schema library).

**Types and value shapes:**

| Key | Value | Validation | Watched dates | Index terms |
|---|---|---|---|---|
| `text` | string | max length (setting) | | |
| `richText` | sanitized HTML string | allowlist sanitizer (p, h3, h4, strong, em, code, pre, ul, ol, li, a[href], blockquote, table, thead, tbody, tr, th, td, br, img[src=attachment:]) | | |
| `number` | number | min/max (settings) | | |
| `date` | `YYYY-MM-DD` | valid date | if setting `watch: true` | |
| `checkbox` | bool | | | |
| `url` | `{ url, label }` | absolute http/https | | |
| `ipAddress` | string | IPv4 or IPv6 | | ip |
| `hostName` | string | RFC 1123 host name | | host |
| `contact` | `{ name, role, phone, email, directoryUrl, isInternal }` | name required; email format; URL format | | |
| `server` | `{ host, ips[], role, environment, url, notes }` | host and each IP validated; environment must be a configured environment | | host, ip, environment |
| `secret` | `{ name, usedBy, location, owner, expiresOn }` (+ `hasStoredValue` in the read model only) | name required | expiresOn | |
| `certificate` | `{ subject, issuer, thumbprint, expiresOn, installedOn, renewalNotes }` | subject and expiresOn required | expiresOn | host (installedOn when it is a host name) |
| `attachment` | `{ attachmentIds[] }` | ids exist and belong to the record | | |
| `list` | array of items of one type (setting `itemType`) | each item by its type | from items | from items |
| `table` | array of rows; columns are typed (setting `columns[]`, each a field definition of a scalar type) | each cell by its type | from cells | from cells |
| `recordLink` | `{ recordId, linkType }` | record exists | | |
| `externalReference` | `{ id, source, externalId, name, url }` (`id` is the value's own identity, as for every object value; `externalId` is the ID in the other system, e.g. `CI0004127`) | externalId required once name or url is filled; url absolute http/https. For the required flag, the value is non-empty only when `externalId` is set (`source` is prefilled from settings and does not count) | | externalId |

Notes:
- `secret` values never contain the secret itself. The value, when stored, lives in `SecretValues` (4.7) keyed by record id, field key, and value id. `hasStoredValue` is **not stored** in the document; the read model computes it from `SecretValues`, and the server ignores it on write. Setting a secret value therefore never changes the record's `ConcurrencyStamp`.
- `list` and `table` items may not themselves be `list` or `table` (one level of repetition).
- `table` columns are limited to scalar types: text, number, date, checkbox, url, ipAddress, hostName, externalReference. Composite types (contact, server, secret, certificate) repeat with `list`, not `table`.
- When a secret value (single field or list item) disappears from the document on save, its `SecretValues` row is deleted in the same transaction and audited as `Delete`.
- Values whose field type is unknown to the running build (for example after a downgrade) pass through unvalidated and are shown read-only. A template or record-only definition that *introduces* an unknown type is rejected with 400.
- **Required never blocks a save.** A field's `required` flag is a completeness rule: a required field is satisfied by a non-empty value (non-blank string, non-empty list, or a composite value). Saving with required fields empty succeeds; the record read model returns `missingRequired: [fieldKey…]` and the record is listed as incomplete (dashboard, sub-project 5). This keeps "create a record in a few minutes" true and matches the guide's "records with required fields empty" queue. What *does* block a save (400): a value that is malformed for its type, including the parts a composite type itself needs once any part is filled (a contact needs a name; a certificate needs subject and expiry; a secret needs a name).
- **Field keys** match `^[a-z][A-Za-z0-9]{0,63}$` and are unique within the effective layout. Item ids are unique within a field (400 on duplicates).
- **Changing a field's type:** a new template version may not give a key a different `type` (or a list's `itemType`, or a table's column types) from the one it had in **any earlier version** of that template (400: "Add a new field instead of changing the type of an existing one"). The upgrade rule in 4.3 still handles mismatches defensively. Labels, help, order, section, required, pinned, and non-type settings may change freely.
- **Sensitivity:** `IsSensitive` governs exports and value display only. The secret type contributes its name, used-by, and location to search text (so "svc_harbor_sftp" is findable); secret values are never part of any document, index, or export unless the user explicitly includes sensitive fields in an export (sub-project 3).

### 4.5 Supporting entities

- **KnowledgeEntries:** Id, Number (long, displayed `KB-0031`), RecordId (system or component), Title (required), Symptoms, Cause, Solution (required; rich text), Tags (JSON array), audit columns, ConcurrencyStamp. Saved independently of the record, so adding one never conflicts with an open edit.
- **Counters:** Name (key), Value (long). Portable replacement for database sequences. The next knowledge-entry number is taken inside the save transaction with a single `UPDATE Counters SET Value = Value + 1 WHERE Name = 'KnowledgeEntry'` (EF `ExecuteUpdate`) followed by a read; `KnowledgeEntries.Number` has a unique index, and the save retries once on a unique-index violation.
- **Reviews:** Id, RecordId, ReviewedAt, ReviewedBy, Note. Creating a review updates the record's LastReviewed* and NextReviewDue.
- **RecordLinks:** Id, FromRecordId, ToRecordId, LinkTypeCode (lookup `LinkType`, seeded: depends-on, integrates-with, replaced-by), Note. Shown on both records (inverse labels: "Required by", "Integrated with", "Replaces").
- **Attachments:** Id, RecordId, FileName, ContentType, SizeBytes, Sha256, StoragePath, UploadedAt/By. The Foundation provides upload and download endpoints with validation. The UI comes in sub-project 2.
  - Files are stored on disk under `Storage:AttachmentsPath`, using a generated name rather than the uploaded name.
  - Limits come from configuration: `Storage:MaxAttachmentBytes` (default 25 MB) and `Storage:AllowedExtensions` (default: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip).
  - Upload checks the file signature against the extension.
  - Downloads send `X-Content-Type-Options: nosniff` and `Content-Disposition: attachment`. The exception is png, jpeg, gif and webp, which are served inline so they can be shown in records.
  - SVG and HTML are not allowed.
- **Lookups:** one table `LookupValues` (Category, Code, Label, SortOrder, IsActive, ReviewCycleDays nullable). Administrators edit them.
  - Categories: `SystemType`, `SystemClass` (with ReviewCycleDays: A 90, B 180, C 365, D 365), `Environment` (Development, Integration, Production), `LinkType`.
  - A code in use cannot be deleted, only deactivated (409 otherwise).
  - Inactive codes stay valid on existing values but are not offered for new ones.
- **Settings:** table `AppSettings` (Key, JSON Value) for app-wide settings: default review cycle (365 days), expiry reminder windows ([90, 30, 7]), and later SMTP and schedule settings.
- **UserPreferences:** UserId, JSON (`{ "theme": "system|light|dark", "pageSizes": { "<listKey>": 25 } }`). Unknown keys are preserved so the client can add preferences without a server change.

### 4.6 Projections (derived tables, rebuilt on every save)

When a record is saved, a projector walks the effective fields and rewrites these rows for that record in the same transaction:

- **ExpiryWatches:** RecordId, SystemId, FieldKey, ItemId, Kind (`Certificate` | `Secret` | `Date`), Name, ExpiresOn. Feeds the dashboard and reminder job (sub-project 5), whatever template or record the field lives in.
- **FieldIndex:** RecordId, SystemId, FieldKey, TermKind (`Host` | `Ip` | `Environment` | `ExternalId` | `LinkType`), Value (normalized lower-case). Feeds search filters, exact lookups and "is this lookup code in use" checks. Readers must always filter by TermKind.

**NextReviewDue** = LastReviewedAt (or CreatedAt if never reviewed) + the class's ReviewCycleDays (components inherit their system's class; default from settings if none). It is stored for sorting and filtering, and recomputed by one domain service on these triggers:
- saving or reviewing a record (that record);
- changing a system's class (the system and all its components);
- changing a class's ReviewCycleDays or the default review cycle (every affected record, in-process; a few hundred systems makes this trivial).

**System rollup:** the system read model includes an `expiring` list drawn from `ExpiryWatches` for the system and all its components, so a system page can show every certificate and secret under it (for example `svc_harbor_sftp`, which lives on the Payroll export feed component).

### 4.7 Secrets

- **SecretValues:** Id, RecordId, FieldKey, ItemId, Ciphertext, Nonce, Tag, KeyId, UpdatedAt/By.
- AES-256-GCM. Keys come from configuration (`Secrets:Keys:{keyId}` base64, `Secrets:ActiveKeyId`), supplied by environment variables or user-secrets, never committed. In Development only, if no key exists, the app generates one into user-secrets on first run and logs that it did. Tests supply an in-memory key and never touch user-secrets.
- Endpoints: `PUT/DELETE records/{id}/secrets/{fieldKey}/{valueId}` to set or clear a value (Editor); `POST …/reveal` (Editor and Administrator; Readers cannot reveal). `valueId` is the secret value's `id` (4.3), whether it is a single field or a list item. The secret must already exist in the saved document (404 otherwise), so the editor saves the record first and then stores the value; the edit UI sequences this automatically. Every reveal writes an audit event with user, time, record, and field.
- Values are never returned by record endpoints, never indexed, and never written to logs.

### 4.8 Audit

An EF Core `SaveChanges` interceptor writes **AuditEvents** for entity changes; domain actions that are not plain entity changes (`Reveal`, `Review`, `UpgradeTemplate`, `Archive`, `Restore`) are written explicitly by their services in the same transaction. Bulk `NextReviewDue` recomputes load and save entities normally (no `ExecuteUpdate`), so they stay audited; at a few hundred records this is cheap. Event fields: (Id, At, UserId, UserName, EntityType, EntityId, RecordId, Action `Create|Update|Delete|Reveal|Review|UpgradeTemplate|Archive|Restore`, Changes JSON with old and new values per property; for `Document`, a JSON diff of changed field keys). Covers records, templates, knowledge entries, reviews, links, attachments, secret values (set, clear, reveal: who and when, never ciphertext or plaintext), lookups, settings, and users and role assignments (never password hashes). Read endpoint in the Foundation; the history view comes later.

## 5. API

Base path `/api/v1`. JSON. Cookie authentication. All unsafe methods, **including `auth/login`**, require an antiforgery token (Angular's built-in XSRF support: cookie `XSRF-TOKEN`, header `X-XSRF-TOKEN`). `GET auth/antiforgery` issues the cookie; the client calls it at startup and again immediately after login and logout succeed (tokens are bound to the user identity, and the login response still carries the anonymous identity).

| Area | Endpoints | Roles |
|---|---|---|
| Auth | `GET auth/antiforgery`, `POST auth/login`, `POST auth/logout`, `GET me` | anonymous / any |
| Preferences | `GET me/preferences`, `PUT me/preferences` | any signed-in |
| Systems | `GET systems` (paged; filters type, class, owner, template, archived), `GET systems/{id}`, `POST systems`, `PUT systems/{id}`, `DELETE systems/{id}` (archive) | read: Reader; write: Editor |
| Components | `GET systems/{id}/components` (tree), `GET components/{id}`, `POST systems/{id}/components`, `PUT components/{id}`, `DELETE components/{id}` (archive, with its sub-components) | as above |
| Restore | `POST records/{id}/restore` | Editor |
| Template upgrade | `POST records/{id}/upgrade-template` | Editor |
| Templates | `GET templates`, `GET templates/{id}`, `GET templates/{id}/versions/{v}`, `POST templates`, `PUT templates/{id}` (new version), `DELETE templates/{id}` (archive; blocked while any non-archived record uses it) | read: Reader; write: Administrator |
| Field types | `GET field-types` (key, name, description, settings schema, sensitivity) | Reader |
| Knowledge | `GET records/{id}/knowledge-entries` (on a system, `?includeComponents=true` adds its components' entries, each tagged with its component), `POST records/{id}/knowledge-entries`, `GET/PUT/DELETE knowledge-entries/{id}` | read: Reader; write: Editor |
| Reviews | `GET records/{id}/reviews`, `POST records/{id}/reviews` | read: Reader; write: Editor |
| Links | `GET records/{id}/links`, `POST records/{id}/links`, `DELETE links/{id}` | read: Reader; write: Editor |
| Attachments | `POST records/{id}/attachments` (multipart), `GET attachments/{id}`, `DELETE attachments/{id}` | read: Reader; write: Editor |
| Secrets | `PUT records/{id}/secrets/{fieldKey}/{valueId}`, `DELETE …`, `POST …/reveal` | Editor (reveal: Editor, Administrator) |
| Lookups, settings | `GET lookups/{category}`, `PUT lookups/{category}`, `GET/PUT settings` (keys under `Seed:` are internal and never returned or writable) | read: Reader; write: Administrator |
| Users | `GET users`, `POST users`, `PUT users/{id}` (roles, active), `POST users/{id}/reset-password` | Administrator |
| Audit | `GET records/{id}/audit`, `GET audit` (filters) | Reader for record audit; Administrator for global |

- **Record read model:** record columns + effective layout (sections and field definitions with `source: template|record`) + values + `pinnedFields` + component summaries + knowledge entry count + `concurrencyStamp`. The client renders entirely from this; it never needs to fetch the template separately.
- **Record write model:** columns + `values` + `extraSections` + `extraFields` + `concurrencyStamp`. The server validates every value against its effective definition.
- **Concurrency:** a stale `concurrencyStamp` returns `409 Conflict` with ProblemDetails `title: "Someone else changed this record"` and the current stamp, and nothing is written.
- **Validation errors:** `400` ValidationProblemDetails; `errors` keyed by field path (`values.environments[<itemId>].ips[1]`, `values.longDescription`, `name`). Object values and table rows are addressed by their `id`, so paths survive reordering; arrays of primitives (such as a server's `ips`) keep indexes.
- **Paging:** `?page=1&pageSize=25` (max 200); responses include `total`. The client takes pageSize from user preferences.
- Errors never leak stack traces outside Development.

## 6. Authentication and roles (Foundation scope)

- ASP.NET Core Identity with EF Core stores, local accounts only in this sub-project; password hashing by Identity defaults; lockout after 5 failed attempts for 15 minutes.
- Cookie auth: HttpOnly, Secure, SameSite=Lax; sliding expiration 8 hours. API returns 401/403 instead of redirects.
- Roles: `Reader`, `Editor`, `Administrator` as Identity roles. Editor implies Reader; Administrator implies Editor. Authorization policies `CanRead`, `CanEdit`, `CanAdminister`.
- `Auth:Mode` setting exists with values `Local | Sso | Hybrid`; only `Local` is implemented now. The login endpoint and user model are shaped so SSO users (sub-project 6) map to the same roles via a configured group-to-role table.
- HTTPS redirection and HSTS outside Development.

## 7. Seed data

Seeding runs at startup after migrations. It has three independent parts with separate gates:

| Part | Environments | Gate (idempotent) |
|---|---|---|
| **Reference data**: lookups, settings defaults, `Counters` rows, the five templates (4.2) | all | by **reference-data version**: `AppSettings["Seed:ReferenceDataVersion"]` records the last version applied. Each version's items are inserted once, when that version is first applied; seeded templates use fixed Guids. Items an administrator later deletes or renames are never re-created. A future release that adds reference data bumps the version and inserts only the new items. |
| **Admin account**: user name `admin`, role Administrator, password from `Seed:AdminPassword` | all | only when no users exist **and** `Seed:AdminPassword` is set; `appsettings.Development.json` sets it to a value that satisfies Identity's password rules (documented in README); production must set it explicitly or no admin is created. A rejected password fails startup with Identity's error messages, never silently. |
| **Sample data**: three systems from `docs/design-samples/content-brief.md` | where `Seed:SampleData = true` (true only in `appsettings.Development.json`) | only when the `Records` table is empty |

Sample systems:
- **Harbor HR** (Vended, A). Includes:
  - Three components: Payroll export feed (Interface, Developed), Nightly roster sync (Scheduled Job, Developed) and SAML sign-in connector (Integration, Vended).
  - The six knowledge entries.
  - The TLS certificate and the Northwind API secret on the system.
  - `svc_harbor_sftp` on the Payroll export feed component.
  - The record-only "Maintenance window" field.
- **Permit Portal** (Developed, A), with a stale review.
- **Keystone Access** (Vended, A), with a Management console component (Integration) holding a certificate expiring soon.

Sample knowledge-entry placement: KB-0031 → Payroll export feed; KB-0027 → SAML sign-in connector; KB-0024 → Nightly roster sync; KB-0019, KB-0012, KB-0008 → Harbor HR itself (the system page lists all six via `includeComponents`). Sample links: the brief's link targets (Riverton ERP, Active Directory, PeopleTrack) are seeded as minimal stub systems (Vended, class C, short description only) so the links resolve.

After sample data is inserted, `Counters.KnowledgeEntry` is set to the highest seeded knowledge-entry number. Dates in sample data are computed relative to the current date, so the sample states (expiring, overdue) stay true over time. Sample secret values are obviously fake strings.

## 8. Testing

- **Vitals.Core.Tests:** every field type's validation (valid, invalid, required, edge cases such as IPv6 and IDN host names), search-text and watched-date extraction, list/table recursion, the template-upgrade merge (no data loss), NextReviewDue computation, rich-text sanitizer (script, event handlers, javascript: URLs removed).
- **Vitals.Api.Tests:** WebApplicationFactory with SQLite in memory: role enforcement per endpoint group, record create/update with validation errors at the right paths, concurrency conflict, projections rebuilt on save, secret set/reveal with audit event, antiforgery required on unsafe methods.
- Ranking and export tests arrive with sub-projects 3 and 4; Playwright end-to-end tests with sub-project 2.
- `dotnet test` runs everything; no external services required.

## 9. Decisions recorded for later sub-projects

- **Search (4):** Lucene.NET 4.8 in process; index folder under app data; one index document per system, component, knowledge entry, field value, attachment; boosts name/alias ×10, KB title ×6, component name ×5, short field values ×2, long text ×1; fuzzy and prefix matching; highlighter snippets. Single-instance assumption documented.
- **Exports (3):** server-side neutral document model rendered by Markdown, HTML (single file, embedded CSS and base64 images), Word (Open XML SDK), PDF (**PDFsharp/MigraDoc**, MIT). JSON export serializes the record directly with schema id `vitals.export/v1`. Sensitive fields excluded unless chosen, and exports that include them carry a visible notice.
- **Rich-text editor (2):** Tiptap, producing the sanitized HTML subset in 4.4.
- **Reminders (5):** hosted background service, configurable schedule, MailKit over SMTP, recipients = OwnerEmail + internal `supportContacts` only; reminder log with acknowledgement.
- **SSO (6):** Microsoft.Identity.Web, OpenID Connect with Entra ID, group-claim-to-role mapping.

## 10. Error handling summary

| Situation | Behaviour |
|---|---|
| Malformed field value | 400 with path-keyed errors; nothing saved |
| Required field empty | save succeeds; reported in `missingRequired` |
| Duplicate name among siblings (create, rename, or restore) | 409 "A system named Harbor HR already exists" (or component equivalent) |
| Template version changes an existing field's type | 400 |
| Secret value for an id not in the saved document | 404 |
| Stale edit | 409 with current stamp; nothing saved |
| Component depth > 2 | 400 "Components can nest two levels deep" |
| Template archive while in use | 409 listing the count of records using it |
| Unknown field type | 400 only when a template or record-only definition introduces it; existing values of an unknown type pass through unvalidated and are shown read-only |
| Stale template edit | 409 when `expectedVersion` is not the current version |
| Deleting a lookup code in use | 409; deactivate it instead |
| Attachment too large or disallowed type | 400 with the limit or allowed types named |
| Secret key missing outside Development | app fails at startup with a clear message |

## 11. Clarifications made while building Phase 1

Code review during Phase 1 settled the following points. They take precedence over earlier wording in this spec.

**Templates and core fields (4.2)**
- A template may change `pinned` on core fields as well as label, help, order and required.
- Core fields keep their core section and settings. A template may re-declare a core field without settings; the core settings apply.

**Template upgrade (4.3)**
- A record-only section is dropped when the new version adds a template section with the same key. Its fields simply appear in the template section.
- Record-only fields whose section disappears get the section copied in. If the section can't be found, its title is the key and its order is 1000.
- Upgrades are idempotent.
- Stored keys that are invalid are not renamed.
- The upgrade endpoint must not refuse because carried values fail stricter settings. It returns the upgraded record with its errors.

**Field types (4.4)**
- **Limits:**
  - text: `maxLength` defaults to 4,000 and cannot exceed it
  - text parts of object-shaped values: 500 characters (`server.notes` and `certificate.renewalNotes`: 4,000)
  - rich text: 200,000 characters and a nesting depth of 100
- **Rich text parsing:** UTF-8 is pinned, so a declared charset in the markup is ignored. Parsing has a 2 s wall-clock budget, checked on each read of the input. Rejected input is never stored.
- **Link schemes:** only http, https, mailto and `attachment:{guid}`. Images may only use `attachment:`. Links containing a username or password are rejected.
- **Accepted input shapes:**
  - `url` also accepts a plain string
  - `server.ips` also accepts a comma- or space-separated string
  - attachment ids are de-duplicated as GUIDs
  - `recordLink.linkType` is optional and is checked against the `LinkType` lookup when present
- **IP addresses:** both index terms and the IPv4 validator use a canonical form. IPv4 is written as decimal octets and IPv6 is compressed. Hosts whose last label is all digits are rejected. IPv6 with brackets, ports or zone ids is rejected.
- **Search weight:** text up to 200 characters counts as short.
- **Tables:** columns have no `required` setting. A new template version may add table columns but never remove or retype them, whether in any earlier template version or in the record's own field.
- **Unknown types:** a value the running build cannot fully understand is kept from the stored record and is read-only on the server, even if the client leaves it out. This covers a field of unknown type, a list whose item type is unknown, and a table with a column of unknown type.

**Saving records (4.3, 5)**
- A value key that is not in the effective layout gives a 400. A `null` value for such a key is ignored.
- `schemaVersion` is always set by the server.

**Projections (4.6)**
- `ExpiryWatches.ItemId` can be null. Duplicates of (field key, item id) can occur, for example two watched date columns in one table row, so there is no unique key on them.

**Persistence (Phase 2a)**
- `LookupValues` has `InverseLabel`. It is required for `LinkType` values (for example "Required by" for "Depends on") and not allowed in other categories.
- Lookup categories and settings are versioned through `Counters` rows (`Lookup:{Category}`, `Settings`). Reads return the version, and a save must send back the version it read. A stale save is a 409 rather than last-writer-wins.
- Inactive Environment and LinkType codes are accepted inside documents, because a document can't tell an old value from a new one. Forms only offer active codes.

**Services (Phase 2b)**
- **Moving components:** `POST components/{id}/move` (parent component id, sort order, concurrency stamp) moves a component without re-validating its document. In the whole-record PUT, placement is an optional nested `placement` object; leaving it out keeps the component where it is. Placement errors on a save are reported under `placement.parentComponentId`.
- **Owner:** optional on systems. This departs from the §4.1 table. The dashboard flags systems without an owner, because reminders need `OwnerEmail`.
- **Knowledge entries:** `includeComponents` also includes a component's own sub-components.
- **Archived records:** an archived record is read-only. Edits, moves, reviews and knowledge-entry changes return 409. Links can be created or deleted while at least one end is active. Restore brings back exactly the components archived together with the record.
- **Upgrade:** upgrading to an archived template is allowed; only creating a record on one is refused. An upgrade saves value errors and returns them for the editor to fix. Structural errors make it 400, and nothing is saved.
- **Review dates:** recomputes run per system after the triggering change commits. They are never cancelled by the client, and failures are logged. The nightly reminder job repairs anything left behind.

**Additions to §10**

| Situation | Behaviour |
|---|---|
| Edit, move, review or knowledge-entry change on an archived record | 409. The message names the action, for example "Restore it before changing it." |
| Link create or delete where both ends are archived | 409 |
| Stale knowledge-entry save | 409 carrying the current stamp |
| Placing a component under an archived parent component | 400 at `placement.parentComponentId` |
| Creating a component under an archived system | 409 |

**API and sign-in (Phase 3a)**
- **Antiforgery:** login and logout responses carry a fresh token. Calling `GET auth/antiforgery` again also works.
- **Access:** every `/api/v1` endpoint needs at least the Reader role, including `me`, `me/preferences` and `auth/logout`, except health, `auth/antiforgery` and `auth/login`.
- **Cookies:** Secure everywhere except Development. Not persistent. Checked against the database on every request.
- **Passwords:** at least 12 characters.
- **Conflicts:** a 409 for a stale save carries `currentConcurrencyStamp`.
- **Version conflicts:** a stale save of a template, lookup category or settings is a 409 carrying `currentVersion`. Other 409s carry neither extension.
- **Component sort order:** must be 0 or more (`placement.sortOrder` on a save, `sortOrder` on a move).

**Secrets, audit and tests (Phase 4a)**
- **Tests and user-secrets:** API tests redirect user-secrets to a temporary folder for the whole run and supply their own key. The developer's store is never read or written.
- **Reveal answers:** 200 with the value, 404 when the secret isn't in the saved document, and 409 when the value can't be read (its key is missing, or the stored bytes were changed). Reveal responses are never cached.
- **Audit endpoints:** `GET records/{id}/audit` (Reader) shows the record's own events, and links that start from it. `GET audit` (Administrator) filters by entity type, entity id, user, action and date range.

**Seeding (Phase 5a)**
- **Reference data** is on in every environment unless `Seed:ReferenceData` is `false`; the API tests turn it off and add their own. Versions live in code and are applied oldest first, each in one transaction. A stored version that isn't a whole number of 0 or more stops startup.
- **Seeded templates** use the fixed ids `5eed0000-0000-7000-8000-00000000000N` (1 Vended System, 2 Developed System, 3 Interface, 4 Integration, 5 Scheduled Job). The two system templates make `supportContacts` required (confirmed by Michael); component templates leave it optional.
- **Sample data** needs `Seed:SampleData=true`. Outside Development it also needs `Seed:SampleDataOutsideDevelopment=true`, and a warning is logged, because it adds a known secret value.
- **Sample domains** are `riverton.example` and `northwind.example`, never a real top-level domain, so reminders can never reach a real address.

**The client (Phase 5b)**
- **Styling:** the Foundation's client is styled with Direction A's tokens, sign-in page and shell only, after Michael approved Direction A. Michael reviews both before the phase merges. This replaces spec 3's "minimal structural CSS" for those two screens.
- **HTTPS:** Development doesn't redirect to HTTPS, so the dev server's proxy reaches the API over plain HTTP. Outside Development, HTTPS redirection and HSTS apply as spec 6 says.
- **First run:** the first `dotnet run` installs the client's packages with `npm ci`. `dotnet build` and `dotnet test` never need Node.js.
- **Security headers:** every response carries them (design log, Phase 5b).

