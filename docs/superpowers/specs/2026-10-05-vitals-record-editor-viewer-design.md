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

## 3. Phases and screens

Each phase ends with a pull request that leaves a working app. Each phase starts with HTML samples, in Direction A, of any screen the sample doesn't already show. They go in `docs/design-samples/` for the product owner's approval before anything is built (design log: "UI styling is approved before it is built"; the sign-in page set the quality bar).

### 2a. Reading

- **The rail:** Systems and Knowledge work. Dashboard and Search stay placeholders until sub-projects 5 and 4. The start page is the Systems list until the dashboard exists.
- **Systems list** (`/systems`):
  - **Filters:** part of the name or an alias, type, class, part of the owner's name or email, and an "Archived" switch.
  - **Rows:** class letter, name (with short description), type, owner, last review (age, marked when overdue), and how many certificates and secrets expire within 30 days.
  - **Paging:** the page size is a per-user preference (`pageSizes.systems`).
  - *Sample needed.*
- **System page** (`/systems/:id`): the sample's record page, which includes:
  - the data plate header (class letter, name, type, owner, last review and next review due, pinned fields such as the ServiceNow CI);
  - the section outline with `#section` anchors;
  - every section and field of the template and the record, each field shown by its type. Empty fields and sections are hidden on the reading page, so readers never scroll past blanks.
  - components, links (both directions, with inverse labels), attachments (images inline, others as download links), knowledge entries (all six on Harbor HR, including those on its components, newest first) and the on-call panel (support contacts and the production URL, with copy buttons).
- **Component page** (`/components/:id`): the same layout, with "Part of <system>" in the header and its own components if it has any (two levels at most). *Sample needed (a variation of the record page).*
- **Revealing a secret value** (Editors and Administrators):
  - "Reveal value" shows the value with a copy button and a countdown, and hides it after 30 seconds.
  - Every reveal is audited by the API.
  - Readers see "Value stored" without the button.
- **Mark reviewed** (Editors): a button with an optional note. It records a review and refreshes the review dates in the header.
- **Knowledge list** (`/knowledge`):
  - **Contents:** every knowledge entry, newest first. Each row has its number, title, record (system › component) and date.
  - **Filter:** by number ("KB-0031" or "31") or part of the title. Paged, with a per-user page size (`pageSizes.knowledge`).
  - **Opening an entry:** `/knowledge/:id` opens the entry on its record's page, scrolled to it and expanded.
  - *Sample needed.*
- **Theme switcher:** System / Light / Dark in the shell, saved to `me/preferences` (`theme`) so it follows the user across browsers. It is applied as `<html data-theme>` at sign-in.
- **Stale antiforgery token** (open since 5b): a 400 whose problem says the antiforgery token is missing or invalid makes the client fetch a fresh token (`GET auth/antiforgery`) and retry the request once. This applies to unsafe methods only. A second failure is shown as an error.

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
- **Conflicts:**
  - A 409 with `currentConcurrencyStamp` means someone else saved first. The page says who and when, keeps the user's edits, and offers "Review their changes" (reload theirs beside yours, per field) or "Keep editing".
  - A 409 without a stamp shows its title and keeps the edits.
- **Secret values:** the record is saved first, then each new value is sent with `PUT` (4a). If a value fails after the record saved, the page says which secret wasn't stored and keeps the value in the form so the user can retry.
- **Template upgrade:**
  - When a record's template has a newer version, the record page offers "Review template update".
  - The review shows the fields added, the fields removed (whose data becomes "added to this record only") and renamed fields, then accepts with `upgrade-template`.
- **Archive and restore** (Editors): from the record page, with a confirmation that names what is archived (the system and its components, as one batch). Archived records read normally, carry a banner, and offer "Restore".
- **Unsaved changes:** a guard on route changes, `beforeunload`, and sign-out.

### 2c. The rest

- **Knowledge entries:** "Add knowledge entry" and Edit from the record page, using the sample's dialog: title, symptoms, cause and solution (rich text), and tags. Each saves on its own and never conflicts with an open record edit.
- **Attachments:**
  - Upload from the record page and from the edit page's attachment fields, with progress and the API's refusals (type, size, content) shown plainly.
  - Delete when the record no longer uses the file.
  - Rich-text images use `attachment:{id}`.
- **Links:** add (type, target record picked by name) and remove from the record page.
- **End-to-end tests:** the 2b and 2c flows join the Playwright suite (section 7).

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
- **Preferences:** a small service reads `me/preferences` after sign-in, applies `theme`, and saves changes with `PUT`. Changes are batched briefly; user edits are last-write-wins (design log). List page sizes are stored by list key, and unknown keys are preserved (spec 1 §4.5).

## 5. API additions

All three are in 2a. They are documented in OpenAPI by the existing conventions, open to Readers, listed in `EndpointProtectionTests`, and followed by regenerated client types.

1. **`GET systems?q=`:** matches part of a system's name or any alias, ignoring case.
   - **The new column:** aliases are stored as JSON, which queries must never look inside (spec 1 §3). So each record gets a derived, lower-case `SearchName` column holding its name and aliases, kept in step on every save by the record service.
   - **The migration** for both providers fills the column for existing rows.
   - `q` is trimmed, and its length is capped.
2. **`expiringSoon` on each systems-list item:** the number of certificates and secrets due within 30 days, for the system and its components, read from `ExpiryWatches`. Archived records are left out.
3. **`GET knowledge?q=&page=&pageSize=`:** knowledge entries across all records, newest first.
   - `q` matches a number ("KB-0031", "kb-31" or "31") exactly, or part of a title ignoring case.
   - Each item has its id, number, title, the record's id, name and kind, the parent system's name for a component, and the entry's date.
   - Entries on archived records are left out unless `archived=true`.

Nothing else on the server changes in 2a. 2b and 2c use the existing endpoints. If a gap shows up during planning, it is added in that phase's plan and recorded in its decisions.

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
  - `expiringSoon` at the 30-day boundary, with components and archived records;
  - roles;
  - the migration on SQLite and the SQL Server model check.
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
    2. filter Systems to Harbor HR and open it;
    3. see its six knowledge entries;
    4. reveal the sample secret and see it hide again;
    5. mark it reviewed;
    6. switch to Dark, sign out and in, and find Dark still set.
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

- **Name filter:** `SearchName` as a column versus a small projection table. The plan picks one with the migration in hand and records why.
- **Reveal permissions:** whether Readers may reveal secret values is settled by the existing API (Editors and Administrators only, 4a). The client follows it.
- **Rich text editor:** Tiptap's packages and their licences, and their compatibility with the Content-Security-Policy and with Angular 22 zoneless, are checked at the start of 2b.
