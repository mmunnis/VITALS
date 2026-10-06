# VITALS sub-project 2: record editor and viewer. Design spec

Date: 2026-10-05 · Status: approved in conversation, pending written review · Sources: `docs/VITALS Build Guide.md`, `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md` (the Foundation spec, "spec 1" below), `docs/design-log.md`, `docs/design-samples/direction-a-nameplate.html` (the approved design, "the sample" below)

## 1. Context

The Foundation (sub-project 1) is complete (PRs #1–#13). It delivered:
- **Data and API:** the data model, the 17 field types, every API endpoint, local sign-in with three roles, audit, encrypted secret values, attachments, and seed data with three sample systems.
- **Client:** an Angular 22 client with the Legend plate sign-in page, an empty signed-in shell and Direction A's tokens.

Sub-project 2 builds the screens people use every day: finding a system, reading it, and editing it. The guide's users need to:
- create a record from a template in minutes;
- add fields the template lacks;
- record problems and fixes;
- find answers fast during an outage;
- see what is stale or expiring.

Sub-project 2 covers the reading, recording and editing parts. The dashboard (sub-project 5), search (4), exports (3) and the history view (6) stay in their own sub-projects.

## 2. Decisions made with the product owner

| Question | Decision |
|---|---|
| Template editor and admin screens (lookups, settings, users) | **Their own sub-project, later.** Sub-project 2 reads and edits records. The API covers administration until then. |
| How editing works | **A separate edit page**, as in the sample: "Edit record" opens the whole record as a form with a section outline and one "Save changes". Knowledge entries and "Mark reviewed" work straight from the record page. |
| Creating a record | **A short dialog, then the edit page.** The dialog asks for the template, name, type and class (for a component: template and name). Create saves the record and opens the edit page with the required fields marked. Nothing half-made exists before Create. |
| Protecting unsaved edits | **Warn before leaving.** Leaving the page, closing the tab or signing out with unsaved changes asks first. Nothing is stored in the browser. |
| Finding a system before search exists | **The Systems list filters by name and aliases** (a small API addition). |
| Delivery order | **Read first, then edit:** 2a reading, 2b editing, 2c the rest (section 3). |
| Knowledge list in 2a | **Yes:** every knowledge entry, newest first, filtered by number or title (a small API addition). |
| The 2a samples (`docs/design-samples/sub-project-2a/`) | **Approved.** A component shows its own support contacts and owner when it has them, and its system's otherwise, marked "from <system>". The organization name in the samples ("Riverton County IT") is left out until there is a setting for it. The Systems list shows which alias matched, and colors each expiring count by its soonest date. |

## 3. Phases and screens

Each phase ends with a pull request that leaves a working app. Each phase starts with HTML samples, in Direction A, of any screen the sample doesn't already show. They go in `docs/design-samples/` for the product owner's approval before anything is built (design log: "UI styling is approved before it is built"; the sign-in page set the quality bar).

### 2a. Reading

- **The rail:** Systems and Knowledge work. Dashboard and Search stay placeholders until sub-projects 5 and 4. The start page is the Systems list until the dashboard exists.
- **Systems list** (`/systems`), as in the approved sample `systems-list.html`:
  - **Filters:** part of the name or an alias, type, class, part of the owner's name or email, and an "Archived" switch.
  - **Rows:** class letter with its review cycle, name (with short description, or "Also known as <alias>" when the filter matched an alias), type, owner, last review (age; "Overdue" and "Due in" tags), and how many certificates and secrets have expired or expire within 30 days. The count takes the severity color of its soonest date (up to 7 days critical, up to 30 warning).
  - **Paging:** the page size is a per-user preference (`pageSizes.systems`).
- **System page** (`/systems/:id`): the sample's record page, which includes:
  - the data plate header (class letter, name, type, owner, last review and next review due, pinned fields such as the ServiceNow CI);
  - the section outline with `#section` anchors;
  - every section and field of the template and the record, each field shown by its type. Empty fields and sections are hidden on the reading page, so readers never scroll past blanks.
  - components, links (both directions, with inverse labels), attachments (images inline, others as download links) and knowledge entries (all six on Harbor HR, including those on its components, newest first).
  - **The on-call panel**, as in the sample:
    - **Production URL:** the first server in the core `environments` field whose environment code is `Production` and that has a URL. It comes with a copy button, and the panel line is left out when there is none.
    - **Who to call:** the `supportContacts`, in order, with role and phone.
    - **Top problems:** the three newest knowledge entries.
    - **Watch:** certificates and secrets that have expired or expire within 30 days, from the record's `expiring` list.
    - **Not in 2a:** the sample's "Export on-call summary" belongs to exports (sub-project 3). A vendor status line appears only if the template has such a field; no special rule is added for it.
- **Component page** (`/components/:id`), as in the approved sample `component-page.html`: the same layout, with "Part of <system>" in the header, the class letter labelled "Set by <system>", and its own components if it has any (two levels at most). The owner and the on-call panel's "Who to call" use the component's own owner and support contacts when it has them, and otherwise the system's, marked "from <system>".
- **Revealing a secret value** (Editors and Administrators):
  - "Reveal value" shows the value with a copy button and a countdown, and hides it after 30 seconds.
  - Every reveal is audited by the API.
  - Readers see "Value stored" without the button.
- **Mark reviewed** (Editors): a button with an optional note. It records a review and refreshes the review dates in the header.
- **Knowledge list** (`/knowledge`):
  - **Contents:** every knowledge entry, newest first. Each row has its number, title, record (system › component) and date.
  - **Filter:** by number ("KB-0031" or "31") or part of the title. Paged, with a per-user page size (`pageSizes.knowledge`).
  - **Opening an entry:** `/knowledge/:id` opens the entry on its record's page, scrolled to it and expanded.
  - As in the approved sample `knowledge-list.html`, the filter says how it read the input ("Looking for KB-0031 and titles that contain '31'").
- **Theme switcher:** System / Light / Dark in the shell, saved to `me/preferences` (`theme`) so it follows the user across browsers. It is applied as `<html data-theme>` as soon as the session is known: at startup when the user is already signed in, and after sign-in.
- **Stale antiforgery token** (open since 5b): a 400 whose problem title is exactly `AntiforgeryMiddleware.Title` ("The antiforgery token is missing or out of date. …", `src/Vitals.Api/Auth/Antiforgery.cs`) makes the client fetch a fresh token (`GET auth/antiforgery`) and retry the request once. This applies to unsafe methods only. A second failure is shown as an error. The title is the contract; a test on each side pins it.

### 2b. Editing

- **New system** (Systems list) and **Add component** (record page): the create dialog (section 2), then the edit page.
- **Edit page** (`/systems/:id/edit`, `/components/:id/edit`): the sample's edit screen, which includes:
  - the section outline with error counts;
  - every field type's editor, including lists and tables (rows added, removed and reordered);
  - rich text in Tiptap, limited to the sanitized subset of spec 1 §4.4;
  - required fields marked;
  - "Add field to this record" (the sample's dialog: type, label, section, help text);
  - one "Save changes".
- **Validation:**
  - Malformed values block the save. The API's errors are placed on their fields by path (spec 1 §10), and the outline shows each section's error count.
  - Empty required fields don't block the save (design log: "Required is a completeness rule").
- **New object values** (servers, contacts, certificates, secrets, list items): the client gives each one its id (`crypto.randomUUID()`); the server keeps a valid client id (`ObjectValue`). That is how the client knows a new secret's `valueId` for the follow-up `PUT`.
- **Forms:** `@angular/forms` isn't a dependency yet. The 2b plan chooses between Angular's signal forms and reactive forms, and records why.
- **Conflicts:**
  - A 409 with `currentConcurrencyStamp` means someone else saved first. The client re-fetches the record to learn who saved and when (`updatedBy`, `updatedAt`). The page says so, keeps the user's edits, and offers "Review their changes" (theirs shown beside yours, field by field) or "Keep editing".
  - A 409 without a stamp shows its title and keeps the edits.
- **Secret values:** the record is saved first, then each new value is sent with `PUT` (4a). If a value fails after the record saved, the page says which secret wasn't stored and keeps the value in the form so the user can retry.
- **Template upgrade:**
  - When a record's template has a newer version (`templateCurrentVersion` is greater than the record's), the record page offers "Review template update".
  - **The review screen** compares the two template versions (`GET templates/{id}/versions/{v}`), so it needs no new endpoint. It shows fields added, fields removed, and fields whose label, section, help text or required flag changed. Values in removed fields become "added to this record only", and no data is lost (spec 1 §4.3). Then it accepts with `upgrade-template`.
  - **After the upgrade:**
    - **Moved values:** if a value had to move to a record-only field because the new version's type didn't match, the server decides that during the upgrade. The page then lists those fields from the upgraded record.
    - **Errors:** if the response carries `errors` (values that don't meet the new version's rules), the edit page opens with those errors on their fields.
- **Archive and restore** (Editors): from the record page, with a confirmation that names what is archived (the system and its components, as one batch). Archived records read normally, carry a banner, and offer "Restore".
- **Unsaved changes:** a guard on route changes, `beforeunload`, and sign-out.

### 2c. The rest

- **Knowledge entries:** "Add knowledge entry" and Edit from the record page, using the sample's dialog: title, symptoms, cause and solution (rich text), and tags. Each saves on its own and never conflicts with an open record edit.
- **Attachments:**
  - Upload from the record page and from the edit page's attachment fields, with progress and the API's refusals (type, size, content) shown plainly.
  - Delete when the record no longer uses the file.
  - Rich-text images use `attachment:{id}`.
- **Links:** add (type, then the target picked with the record picker) and remove, from the record page.
- **The record picker** (decided with Michael on 2026-10-06) searches three things and shows each result with its kind:
  - systems, by name or alias;
  - components, including databases, shown as "Payroll database · SQLCLUS01";
  - host names (server hosts, DNS aliases and a cluster's generic host name), shown as "hrsql-p01 · server in Harbor HR › Payroll export feed".

  A link always points at a record, so choosing a host name links to the record that lists it. The "Link to a system" field uses the same picker.
- **Database platforms:** section 3a below.
- **End-to-end tests:** the 2b and 2c flows join the Playwright suite (section 7).

### 3a. Database platforms (2c, decided with Michael on 2026-10-06)

Database servers and clusters are often shared by many systems. Some are clustered behind a generic host name, some are physical and some are virtual, and one server or cluster can hold many databases. They are modelled with what VITALS already has: records, components, links and the host-name index.

- **A third system type, Infrastructure,** next to Vended and Developed. Database servers and clusters are systems of this type, so the Systems list's type filter shows them on their own.
- **The Database server template** (a system template, Infrastructure):
  - **Pinned in the header:** "Clustered" (checkbox) and "Generic host name" (host name; the name that fronts a cluster).
  - **DNS aliases:** a list of host names that point at the server or cluster as a whole.
  - **Engine and version:** text, for example "SQL Server 2022".
  - **Instances:** a table of instance name and port.
  - **Core fields** as in every template. Environments lists the servers behind it, using the server columns this template chooses (below). Support contacts, and certificates and secrets, are included as well.
- **The Database template** (a component template), one component per database, so a server or cluster can hold any number. Its fields are:
  - database name;
  - purpose;
  - data owner;
  - backup schedule;
  - retention;
  - restore procedure (rich text);
  - maintenance window;
  - certificates and secrets.
- **Applications link to the databases they use,** for example Harbor HR "Depends on" the Payroll database. Links show on both sides, so a database server's page shows which systems depend on each of its databases.
- **The Server field type gains two optional properties, for every record:**
  - `platform`: `physical` or `virtual`;
  - `aliases`: DNS aliases, as a list of host names that are validated and indexed like `host`.

  Existing values are unaffected.
- **A new setting on the Server field type, `columns`,** chooses which of host, aliases, platform, IP, role, environment, URL and notes a template shows. The default is today's set (host, IP, role, environment, URL, notes). The Database server template shows host, aliases, platform and environment, so no IP, role or URL is asked for.
- **Host-name search:** the generic host name, every server behind it and every DNS alias go into the host index (`FieldIndex`, `Host`), so the record picker finds the database server's record from any of them.
- **Reference data version 2** adds:
  - the Infrastructure system type;
  - the two templates, with fixed ids `5eed0000-0000-7000-8000-000000000006` (Database server) and `…07` (Database).

  It is applied once to existing databases, like version 1 (Phase 5a). Items an administrator later deletes are never re-created.
- **Sample data:** new development databases also get "SQLCLUS01", a two-node virtual cluster with a generic host name and a DNS alias, holding the "Payroll database". Harbor HR links to that database.
- **Existing records:** nothing moves on its own. A database recorded only as a server row stays as it is until someone creates a Database component for it.
- **Later:** other kinds of shared infrastructure (load balancers, file servers, application server farms) can be added as further Infrastructure templates through the template API or the admin sub-project.

## 4. Client architecture

- **Areas:** `client/src/app/` gains `systems/` (list), `records/` (record page, component page, edit page, create dialog), `knowledge/` (list, entry dialog) and `fields/` (field types), next to the existing `auth/`, `shell/` and `sign-in/`. Components are standalone, OnPush and signal-based (5b Decision 1).
- **The field-type registry:**
  - It mirrors the server's registry. `fields/` has one unit per field type, with a display component (2a) and an editor component (2b), registered by the type key from `GET field-types`.
  - The record page and the edit page loop over the template snapshot's sections and fields, plus the record-only fields, and ask the registry how to show each one. Lists and tables reuse the per-type pieces for their items and columns.
  - An unknown type key shows its stored JSON read-only, with a note, rather than failing the page.
  - Adding a field type later means one server type and one entry here.
- **Reads:** `httpResource` with relative URLs under `apiBase` and the generated types (`Schemas[...]`). Loading, error and empty states are shown in place. **Writes:** `HttpClient` in thin per-area services. There is no global store: each screen owns its state as signals and passes the loaded record down.
- **Shared pieces:**
  - **Markup:** the plate header, the class letter, date labels (age and "expires in 6 days", coloured by severity: up to 7 days critical, up to 30 warning, up to 90 upcoming), copy buttons, dialogs, banners and empty states.
  - **Styles:** ported from the sample's CSS into `styles/` and small components, all on the existing tokens.
  - **Control borders:** they use `--c-steel` app-wide, as the sign-in page does (WCAG 1.4.11), and the design log records the change.
- **Routes:**
  - Reading: `/systems`, `/systems/:id`, `/components/:id`, `/knowledge`, `/knowledge/:id`
  - Editing (2b): `/systems/:id/edit` and `/components/:id/edit`
  - Every route has a title and moves focus to its heading, as the shell does now.
- **Preferences:** a small service reads `me/preferences` once the session is known, applies `theme`, and saves changes with `PUT`. Changes are batched briefly, and the last write wins, as `UserPreferencesService` does. List page sizes are stored by list key, and unknown keys are preserved (spec 1 §4.5).

## 5. API additions

All three are in 2a. They are documented in OpenAPI by the existing conventions and open to Readers. The new endpoint is listed in `EndpointProtectionTests`, and the client types are regenerated.

1. **`GET systems?q=`:** matches part of a system's name or any alias, ignoring case.
   - **Filtered in memory:** `RecordService.ListSystemsAsync` already reads the list's summary columns into memory and filters there; the owner filter works this way. Adding `Aliases` to that read lets `q` match names and aliases in C#. Nothing queries inside JSON in the database (spec 1 §3), and no new column or migration is needed.
   - **Limits:** `q` is trimmed, and its length is capped. At the size of a department's catalogue (hundreds of systems), an in-memory filter is fine; search (sub-project 4) takes over beyond that.
2. **`aliases`, `expiringSoon` and `soonestExpiry` on each systems-list item.** `aliases` lets the list say which alias matched. `soonestExpiry` is the earliest `ExpiresOn` among the counted items, or null, and colors the count. **`expiringSoon`:** the number of certificates and secrets that have expired or expire within 30 days (`ExpiresOn <= today + 30`, where today is the UTC day, as for review dates), for the system and its components, read from `ExpiryWatches`. Archived components are left out of an active system's count. In the Archived view, an archived system counts its own items and those of the components archived with it.
3. **`GET knowledge-entries?q=&page=&pageSize=`:** knowledge entries across all records, newest first. It is added to the existing `/knowledge-entries` group, which fits the API's conventions.
   - `q` matches a number ("KB-0031", "kb-31" or "31") exactly, or part of a title ignoring case.
   - Each item has its id, number, title, the record's id, name and kind, the parent system's name for a component, and the entry's `createdAt`. "Newest first" means by `createdAt`, then by number.
   - Entries on archived records are left out; the 2a screen has no archived switch.

Nothing else on the server changes in 2a, and 2b uses the existing endpoints.

**2c additions:**
4. **`GET records/lookup?q=&limit=`:** the record picker (section 3, 2c). Readers can use it.
   - **Matching:** it finds active systems and components by part of the name or an alias, and host names by the start of the name or the whole name.
   - **Results:** each has the record's id, name and kind, the parent system's name for a component, its template's name, and, for a host match, the host name that matched and the field it came from.
   - **Limits:** `q` is trimmed and capped as `GET systems?q=` is. The page size is small (20 by default).
5. **The Server field type's `platform`, `aliases` and `columns` setting** (section 3a). These go in `Vitals.Core`, and display and editor support goes in the client.
6. **Reference data version 2 and the sample database cluster** (section 3a).

If another gap shows up during planning, it is added in that phase's plan and recorded in its decisions.

## 6. Errors and safety

**Errors on screen:**
- **401:** the user signs in and comes back (exists).
- **403:** actions the user's role can't take are hidden (`AuthService.user().roles`). If the API still refuses, the message says the user's role can't do it.
- **404:** "This record doesn't exist or was deleted", with a link back to Systems.
- **Network failures and 5xx:** the panel says what failed and offers "Try again". The page around it keeps working.
- **400 validation (2b):** shown on the fields by path. **409 (2b):** see section 3.
- **Stale antiforgery token:** refreshed and retried once (section 3, 2a).

**Safety:**
- **Revealed secret values** live only in the revealing component's signal. They are cleared after 30 seconds, on navigation and on sign-out, and never logged, stored or put in a URL. Copy uses `navigator.clipboard`.
- **Rich text** is sanitized by the server and rendered through Angular's sanitizer as a second layer. Nothing bypasses it. `attachment:{id}` images map to `/api/v1/attachments/{id}`.
- **Links:** URL fields become links only for `http`, `https` and `mailto`, with `rel="noopener noreferrer"` and a new tab for `http`/`https`. Any other scheme is shown as text.
- **Content-Security-Policy:** the 5b policy is unchanged (5b Decision 12). Nothing loads from another origin, and there are no inline scripts. Tiptap must work under it; that is checked in 2b before it is adopted.
- **Roles:** the client hides actions by role for clarity only. The API decides every request.

## 7. Testing and "done"

- **.NET tests** for the API additions:
  - the filters and paging;
  - aliases matched ignoring case;
  - knowledge numbers in every accepted form;
  - `expiringSoon` and `soonestExpiry` at the 30-day boundary, with already-expired items, components and archived records;
  - roles.
- **Client unit tests (Vitest):**
  - each field type's display (and editor in 2b): empty, normal and edge values;
  - the registry and the unknown-type fallback;
  - the preferences service and the antiforgery retry;
  - the reveal lifecycle (shown, hidden after 30 seconds, cleared on navigation and sign-out);
  - the link-scheme check;
  - every screen's loading, error and empty states;
  - in 2b: the unsaved-changes guard, error placement by path and conflict handling.
- **Accessibility:**
  - the existing lint rules;
  - axe checks on each new screen in light and dark during the Playwright runs;
  - keyboard order through the list, the record page and the edit page;
  - visible focus in forced-colors mode.
- **Playwright end-to-end tests:** they start in 2a and run against `dotnet run` with their own temporary database, secret key, attachments folder and home folder, using the sample data. Nothing touches the developer's data, user-secrets or `~/.aspnet`.
  - **2a flow:**
    1. sign in;
    2. filter Systems by the alias and open Harbor HR;
    3. see its six knowledge entries and `svc_harbor_sftp` in its expiring list;
    4. open the Payroll export feed component, where the sample secret value is stored;
    5. reveal it and see it hide again;
    6. mark Harbor HR reviewed;
    7. switch to Dark, sign out and in, and find Dark still set.
  - **2b** adds: create a system, edit it, see a validation error and a conflict, and save.
  - **2c** adds: upload an image and see it inline, and add a knowledge entry.
- **Done for each phase:**
  - `dotnet build` has 0 warnings and every .NET and client test passes;
  - lint and `check:api` are clean, and Playwright passes;
  - an independent code review and security review, with their fixes applied;
  - screenshots of the built screens beside the approved samples, shown to the product owner before the pull request;
  - the design log and the plan's "Status at merge" updated;
  - then a "ready to merge" message with the PR link.

## 8. Out of scope

- The dashboard (sub-project 5), search and its ranking (4), exports (3) and the history view and SSO (6).
- The template editor, lookups, settings and user administration (a later sub-project).
- Offline use, drafts stored in the browser, and real-time collaboration.

## 9. Open points to settle in the phase plans

- **2c samples approved** (2026-10-06, `docs/design-samples/sub-project-2c/`), together with these choices:
  - **Size and type checks:** the browser refuses a wrong file type or an over-limit size before uploading. A small endpoint, open to Readers, tells the client the allowed extensions and the size limit.
  - **Uploads into an attachment field** are stored at once. Discarding the edit leaves the file in the record's Attachments.
  - **Alt text is required** when an image is inserted into rich text.
  - **On-call panels:** a database server's panel lists "Systems that need it", and a database's panel lists "Required by", both gathered from the databases' reverse links.
  - **Two uploads run at a time.**
  - **The picker** hides the record itself, tags records that are already linked, and refuses a duplicate link of the same type.
- **2c samples first (done):** the upload states, the record picker and the database server's page and edit form get HTML samples for Michael's approval before the 2c plan. The "Add knowledge entry" dialog is already in the approved sample.

- **Size of 2a:** 2a is large: three small API additions plus a new list, two record pages, the field-type displays, the Knowledge list, the theme, the retry, and Playwright and axe. Its plan uses internal checkpoints (API, then the shared pieces and field displays, then the screens, then the end-to-end tests), each committed with the suite green. If the plan exceeds about 12 tasks, it is split into 2a-1 and 2a-2.

- **Forms (2b):** signal forms or reactive forms (section 3, 2b).
- **Rich text editor:** Tiptap's packages and their licences, and their compatibility with the Content-Security-Policy and with Angular 22 zoneless, are checked at the start of 2b.
