# VITALS sub-project 2b-1: editing, the forms, the editors and the edit page. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The first half of sub-project 2b (editing), split as spec 2 §9 suggests for a phase this size:
- **Forms foundation:** Angular's signal forms over a "draft" of the record; each field type's editor registered next to its display and loaded when first needed; the 2b samples' styles.
- **An editor for each of the 17 field types:** text, numbers, dates, checkboxes, links, IP addresses, host names, external references, links to a system, attachments, contacts, servers, certificates, secrets (with a new value), lists and tables (rows added, removed and moved), and rich text in Tiptap, kept to the server's sanitized subset and out of the main bundle; unknown types read-only.
- **The edit page** (`/systems/:id/edit`, `/components/:id/edit`): the sample's edit screen with Identity, every section and field (required ones marked, empty ones shown), the outline with each section's state, the unsaved-changes list and the save bar; one "Save changes" that sends the whole record; the API's problems placed on their fields by path and counted in the outline; new secret values stored after the record, a refused one kept to try again; the "Edit" button on the record page.
- **Unsaved changes:** leaving the page, closing the tab, Discard and Sign out ask first.

The rest of 2b (New system and Add component, "Add field to this record", conflicts and the review of someone else's changes, the template update, archive and restore, and the Playwright flow with axe) is in the second plan, `docs/superpowers/plans/2026-10-05-sub-project-2b2-create-conflicts-templates-archive.md`, on the same branch.

**Architecture:**
- **Forms.** `form()` from `@angular/forms/signals` runs over a `RecordDraft` signal (`records/edit/edit-model.ts`): the record's columns as their inputs hold them and every field's value as a draft (`fields/drafts.ts`: empty parts filled in, ids on every object value and row). Editors bind native inputs with `[formField]`, or set their node's `value` for custom controls (a checkbox that stays unset, the secret value, rich text). What is sent is the draft cleaned (`cleanValue`): blank parts left out, empty values `null`, values of unknown types exactly as stored.
- **Editors.** `FIELD_TYPES` gains `editor` (a lazy loader) and `toDraft` per type. `FieldEditor` loads the editor and creates it with `ViewContainerRef.createComponent(type, { bindings: [inputBinding(…)] })`, so its inputs stay live; inside a list or a table an editor shows its input alone, named by `ariaLabel`. Every editor extends `FieldEditorBase` (`field`, `control`, `marks`, `ariaLabel`).
- **Errors.** The API is the only validator on the edit page. A refused save's `errors` are placed on their nodes by path (`records/edit/error-paths.ts`; objects and rows by id, so a moved row keeps its problem) through a `validateTree` rule, each with a snapshot of its value, and stand until the value changes. The editors show their node's `errors()`; the page lists them (`errorSummary()`) with the section, row and part, and counts them per section in the outline.
- **Edit page.** One `EditPage` for both kinds (route data `kind`), providing `EditContext` (record id, attachments, pending secret values) and `RecordContext` to the editors. It reads the record once (`httpResource`), keeps the record as read or last saved (`baseline`), its draft (`start`) and the person's draft, and works out changes, marks and section states from them. Writes go through `RecordsService` and `SecretsService.store`.
- **Tests.** Vitest in Node (jsdom): each editor through `FieldEditor` with a real form (`fields/editors/testing.ts`), the model and paths as pure functions, the page with `RouterTestingHarness` and `HttpTestingController` (`records/edit/testing.ts`).

**Tech Stack:** as plan 2a-2, plus `@angular/forms` 22.2.1 (MIT; its dependencies `zod` 4 and `@standard-schema/spec` are MIT and unused) and Tiptap 3.31.4: `@tiptap/core`, `@tiptap/pm`, `@tiptap/starter-kit`, `@tiptap/extensions`, `@tiptap/extension-link`, `@tiptap/extension-table`, `@tiptap/extension-image` (all MIT; ProseMirror's packages, `linkifyjs`, `orderedmap`, `rope-sequence` and `w3c-keyname` they bring are MIT too). No Tiptap Pro or cloud package. Every one pinned exactly.

**Spec:** `docs/superpowers/specs/2026-10-05-vitals-record-editor-viewer-design.md` ("spec 2"): §2, §3 "2b. Editing", §4, §6, §7, §9. **Approved samples:** `docs/design-samples/sub-project-2b/edit-states.html` (and its shared styles) and the edit screen of `docs/design-samples/direction-a-nameplate.html#edit`. **Foundation spec:** `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md` ("spec 1"), §4.2–4.4 (templates, the record document, the field types and the rich-text subset), §4.7 (secrets), §10, §11. **Design log:** `docs/design-log.md`, the 2a sections. **Previous plans:** `docs/superpowers/plans/2026-10-05-sub-project-2a1-reading-api-and-fields.md` ("Notes for plan 2a-2", the 2b part) and `docs/superpowers/plans/2026-10-05-sub-project-2a2-reading-screens.md` ("Next: 2b (editing)").

**Out of scope here:** the 2b-2 plan's screens (above); knowledge entries, uploads and links (2c); the template editor and administration (a later sub-project). No server change: 2b uses the existing endpoints.

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| Edit page `/systems/:id/edit`, `/components/:id/edit`: the sample's edit screen, the section outline with error counts, every field type's editor incl. lists and tables (rows added, removed and reordered), rich text in Tiptap limited to spec 1 §4.4's subset, required fields marked, one "Save changes" (spec 2 §3) | Tasks 1–7; Decisions 1–6 |
| `@angular/forms` isn't a dependency yet: choose signal forms or reactive forms and record why (spec 2 §3 "Forms", §9) | Task 1, Decision 1 |
| Tiptap's packages and licences, the Content-Security-Policy and Angular 22 zoneless checked before it is adopted (spec 2 §6, §9) | Task 5, Decision 4; the policy itself is exercised end to end in plan 2b-2 (its Playwright task) |
| Malformed values block the save; the API's errors placed on their fields by path (spec 1 §10), the outline shows each section's count; empty required fields don't block (spec 2 §3; design log "Required is a completeness rule") | Tasks 6–7, Decision 3 |
| New object values (servers, contacts, certificates, secrets, list items, table rows) get their id from the client (`crypto.randomUUID()`), which the server keeps (spec 2 §3) | Task 1 (`newId`, `objectDraft`), Tasks 3–4 |
| Secret values: the record first, then each new value with `PUT records/{id}/secrets/{fieldKey}/{valueId}`; a value that fails after the record saved says which secret, and stays to retry (spec 2 §3; spec 1 §4.7) | Task 3 (the editor), Task 7 (sending), Decision 5 |
| Unsaved changes: a guard on route changes, `beforeunload`, sign-out; nothing stored in the browser (spec 2 §2, §3) | Task 8, Decision 7 |
| 403 hides actions by role and says so when the API still refuses; 404 "doesn't exist or was deleted"; network and 5xx say what failed (spec 2 §6) | Task 7 (Edit hidden from Readers and on archived records; the page says why it can't edit; refusals in a notice) |
| Every route has a title and moves focus to its heading (spec 2 §4) | Task 7 (`Edit system`, `Edit component`; `h1[data-focus]`) |
| Client tests: each editor with empty, normal and edge values; the unsaved-changes guard; error placement by path (spec 2 §7) | Tasks 2–8 |
| Mount editors with `ViewContainerRef.createComponent(type, { bindings })` (or a form-field input), since `NgComponentOutlet` can't bind outputs; load editors lazily (`editor: () => import(…)`) so Tiptap stays out of the main bundle (2a-1 "Notes for plan 2a-2") | Task 1 (`FieldEditor`), Decision 2 |
| Each `FIELD_TYPES` entry gains an editor next to its display; the edit page's sections laid out from the layout, empty fields shown (2a-2 "Next: 2b") | Tasks 1–6 |
| `prepareRichText` and the second sanitizer layer stay as they are for reading (2a-2 "Next: 2b") | Unchanged; the editor's own output is restricted by its schema (Task 5) |
| Edit on the record page's toolbar, hidden by role as Mark reviewed is (2a-2 "Next: 2b") | Task 7 |
| Writes: thin services, `firstValueFrom`, errors through `actionFailure`; the antiforgery retry covers 2b's requests (2a-2 "Next: 2b") | Task 6 (`RecordsService`, `SecretsService.store`, `validationErrors`, `conflictOf`) |
| `SecretValue` is the place to show a value that failed to store (2a-2 "Next: 2b") | The secret editor shows it (Task 3), next to the value it keeps; the record page's `SecretValue` shows only stored values, so a failure belongs where the value can be retried |
| The shell's `signOut` waits for preferences; it will also ask the edit page (2a-2 "Next: 2b") | Task 8 |
| Patterns 2a set: native `<dialog>` with `showModal()`, tested with `supportDialogs()`; `httpResource.update` after a write; `RecordContext` for displays; lazy routes (2a-2 "Next: 2b") | Task 8 (leave dialog), Task 7 (lazy route, `RecordContext`) |
| A 409 with `currentConcurrencyStamp` follows spec 2 §3 "Conflicts" (2a-2 "Next: 2b") | Plan 2b-2. Until then (Task 7) the edit page says someone else saved and keeps the edits |
| Create dialog, "Add field to this record", the template upgrade review, archive and restore, the Playwright 2b flow and axe on the new screens (spec 2 §3, §7) | Plan 2b-2 |
| Carried from the Foundation and 2a (data-protection keys, forwarded headers, SQL Server 2016+, the secret key and attachments outside the app folder, re-encryption, audit retention, disk quota, orphaned files, Scalar's fonts, the build-time OpenAPI run writing to `~/.aspnet`, ports 5180/4200 for the end-to-end tests, the first run on Windows) | Not in 2b; carried in plan 2b-2's "Next: 2c" |

## Decisions this plan makes (not settled by the spec or the design log)

Plan 2b-2's last task records them, and its own, in `docs/design-log.md`.

1. **Forms: Angular's signal forms**, `@angular/forms/signals` from `@angular/forms` 22.2.1, which marks its API `@publicApi 22.0` (stable; only the WebMCP integration is experimental). `form(draft)` gives a typed tree of fields over the record's draft; editors bind native inputs with `[formField]` and read their node's `errors()`; the page uses `errorSummary()` for the list of problems and `focusBoundControl()` to take people to one. Reactive forms were the other choice: they would need a `ControlValueAccessor` for every editor, `FormGroup`s built and rebuilt to the shape of each record, and observables bridged into this zoneless, signal-based app. The draft is plain data in a signal, so comparing it with the record as read (unsaved changes, "Edited" marks) is a function of two values, not of form state. `@angular/forms` depends on `zod` 4 and `@standard-schema/spec` (both MIT); the app imports neither, and the production build leaves them out.
2. **Each field type has a draft and an editor in the registry.** `toDraft(value, field, types)` gives the value as its editor works on it, with every part its inputs bind to: '' for empty text, `null` for an empty number or an unanswered checkbox (opening and saving a record never turns "not answered" into "no"), objects with all their text parts and an id (`crypto.randomUUID()` for a new one), a server's IP addresses as one text ("10.20.4.11, 10.20.4.12", which the server splits again), lists and tables as drafts of their items and cells. A list of an item type this version can't edit, a table with a column it can't, and a value of an unknown type are kept exactly as stored, shown read-only and sent back untouched. `cleanValue` makes a draft what is sent: blank text left out, an object with nothing but its id is no value, empty items dropped, and `hasStoredValue` (read-only) removed. `editor` is a loader (`() => import('./editors/text')…`): the edit page's chunk doesn't contain the editors, and Tiptap is only fetched with a rich-text field. Contacts, servers, certificates and secrets edit a whole list themselves (as their displays show a whole list), so a list hands them its node; other lists and tables show one editor per item or cell, named by `ariaLabel` ("Repositories, item 2, Address", "Port, row 1").
3. **The API is the only judge of values on the edit page.** The page has no validation rules of its own, so it can't disagree with the server. A refused save's `errors` (`values.environments[<id>].ips[1]`) are parsed into steps; each finds its node in the form: properties by name, objects and rows by `id` (ignoring case; the API writes GUIDs in lower case), plain items by index, stopping at the nearest node the draft has (a server's `ips[1]` is its one IP input; a path the page doesn't show lands on the form). A plain list's index counts the items a save sends, so blank items (left out of the request) are skipped when it is placed. Each problem keeps the steps to its node and a snapshot of its value, and a `validateTree` rule follows the steps again whenever it runs: a problem stands until its value changes, goes when its row or field goes (a removed node is never read), and a new save starts clean. The list at the top names each problem "Section · row n" and its part's label ("IP address", from `fields/part-labels.ts`, shared with the editors), leaves out a field's label when it is alone in its section (the sample's "Environments · row 1"), and its links put focus on the input. The outline counts a section's problems; Identity counts the columns'.
4. **Rich text: Tiptap 3.31.4, configured to the server's subset.** StarterKit with headings 3 and 4 only and strike, underline, horizontal rule, trailing node and its own link left out; a link extension that keeps only `href`, with addresses limited to http, https, mailto and `attachment:`; tables written as rows and cells only (no widths, styles or `colgroup`); images only from `img[src^="attachment:"]`, shown in the editor from `/api/v1/attachments/{id}` while the value keeps `attachment:{id}`. Anything pasted outside the schema is dropped by Tiptap before it reaches the draft, and the server sanitizes again on save. `injectCSS: false`: the few rules ProseMirror needs are in `edit.css`, so nothing is injected into the page. Tiptap and ProseMirror use no `eval` or `new Function` (checked in the built chunk; `npm run build` now fails if any script does), and its events only set signals, which suits zoneless change detection. The editor writes '' for an empty document, and takes a value set from outside (Discard, a merge) without counting it as typing. The toolbar is the sample's (bold, italic, two lists, link, code), one tab stop with the arrow keys moving along it; a link's address is typed in a row under the toolbar, not a browser prompt. The chunk is about 450 kB (120 kB compressed), loaded only when a page shows a rich-text field.
5. **New secret values never travel with the record.** The secret editor keeps a typed value in `PendingSecrets` (the edit page's memory, by field key and secret id), never in the draft. "Save changes" saves the record first (and skips that when only secret values changed), then sends each value; a stored one says so on its card, and a refused one stays, with the API's reason, "Try again" on its card and in the save bar, and "Discard the new value". A secret removed from the record takes its typed value with it. A new secret with nothing but a value (no name) would be left out of the request, so the page doesn't save it and says "Name this secret" on its name instead. The value's input asks password managers to leave it alone (`autocomplete="new-password"` and their "ignore" attributes). Values are never logged, put in an address or kept anywhere else, and go when the page goes.
6. **The edit page's layout.** Identity (the columns) comes first, then the template's sections and the record's own, in the layout's order, with every field, empty ones included, and pinned fields in their sections. Fields that sit in the grid share it until a block (servers, contacts, certificates, secrets, tables) comes between; a block alone in its section (servers, support contacts) is titled by the section, with the field's help under the title, as in the sample. Marks next to labels: required (`*`), "This record only", "Edited" (the field would send something different from what was read), and "Empty" for a required field still empty. The outline shows, per section, its problems, then required fields to fill, then "Edited", "Empty" or "OK", and "Required fields: N of M filled". Aliases are typed with commas, as in the sample (so an alias can't hold a comma); the short description counts to 500, the API's limit (the sample's 160 was illustrative). The owner is a card until "Change" (or a problem) opens its name and email, which stay open while a problem in them is fixed. Identity's keys and ids can't meet a field's or section's: its section key is `id-section`, its columns are `column-name`… among the changes and in the review of someone else's changes, and their wrappers are `w-column-name`… (keys are letters and digits only). Edits typed while a save is on its way stay on the page, as changes to the saved record. A component's class reads "Class A, set by Harbor HR". After a save the record's page opens with "Saved N changes to Harbor HR." (unless something was typed while it saved: then the page stays, and the toast adds "What you typed since isn't saved yet."); a save with nothing changed says "There are no changes to save." Readers, and archived records, get a message saying why the record can't be edited here, with a link back.
7. **Unsaved changes ask first.** `UnsavedChanges` (root) holds the screen with unsaved work; the edit routes' `canDeactivate` guard, the shell's Sign out and the page's own `beforeunload` ask it. The page answers with the sample's "Leave without saving?" dialog (Stay has focus; Escape is Stay), listing the changes; once someone chose to sign out, the navigation to the sign-in page doesn't ask again (and if signing out fails, the next one does). "Discard changes" asks the same way ("Discard your changes?"). A session that ends while editing asks too, so typed text can be copied before signing in again.
8. **The registry is provided by the record screens**, not by the app's config: the editors' slots and drafts would otherwise have taken the first page's bundle close to its 500 kB budget. The record page, the edit page and (in plan 2b-2) the template update page provide it; the initial bundle is about 455 kB.

## Conventions for every task

- Start from `main` (2a merged in PRs #15–#17, the 2b samples in #18) on a new branch `feature/2b-editing`. Both 2b plans run on that branch: 2b-1, then 2b-2; one pull request covers both.
- Run all commands from the repo root (the folder that holds `Vitals.slnx`); client commands say `cd client` in a subshell, so the next block starts at the root again.
- Start every shell with `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1`, and make sure `node --version` is 24.15 or later (for example `nvm use 24`). If `client/node_modules` is missing, run `(cd client && npm ci)` once. Tasks 1 and 5 install packages and need the npm registry.
- ESLint must report nothing, and `npm run build` must print no `WARNING`. Fix warnings; never suppress them.
- Commit with `git add` and explicit paths. Never `git add -A` or `git add .`.
- Commit messages end with the trailer `Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>`; an agent executing the plan names its own model there.
- No server changes and no migrations: `dotnet build` and the .NET tests are unchanged (Core 429, Data 588, Api 666) and still need no Node.js.
- Client files: `client/src/app/<area>/`, one component per file, kebab-case names without type suffixes, standalone and OnPush, state in signals. Styles go in the global `client/src/styles/edit.css` (component styles have a 4 kB budget).
- When a step says "In `file`, replace", the text to find occurs exactly once in the file; "Replace the whole of `file`" means exactly that.
- **Counts at the start:** the client has 349 tests. The expected outputs below show each task's count.

## File map (created or changed in this plan)

```
client/package.json, package-lock.json                       @angular/forms, Tiptap
client/scripts/check-index.mjs                               no eval or new Function in any built script
client/src/styles/tokens.css, edit.css, styles.css           the 2b samples' styles
client/src/app/shared/icon.ts, expiry-tag.ts, problems.ts, system-choices.service.ts, unsaved-changes.ts
client/src/app/fields/  field-type.ts, field-types.ts        the editor and draft of each type
                        drafts.ts, edit-context.ts, part-labels.ts, field-editor.ts, secrets.service.ts
                        editors/  editor-base, items, unknown, text, number, date, checkbox, url,
                                  external-reference, record-link, attachment, contact, server,
                                  certificate, secret, list, table, rich-text, testing
client/src/app/records/ records.service.ts, record-page.{ts,html}
                        edit/  edit-model, error-paths, edit-page.{ts,html}, identity-section, edit-section,
                               edit-outline, leave-dialog, testing
client/src/app/app.routes.ts, app.config.ts, shell/shell.ts
```

---

### Task 1: Forms foundation: signal forms, drafts and the editor slot

`@angular/forms` joins the client (Decision 1). Each field type gets a draft (`toDraft`) and an editor loader in the registry; until Tasks 2–5 add the real editors, every known type loads the read-only editor that unknown types use. `FieldEditor` mounts an editor with live inputs (Decision 2); `FieldEditorBase`, `FieldMarksView` and `FieldErrorsView` are what every editor shares; `PendingSecrets` holds new secret values in memory (Decision 5). The 2b samples' styles are ported into `edit.css` (their shared block, minus the rules the 2a stylesheets already have and the samples' own controls; the samples' two `> .ico` rules become `> app-icon .ico`, as in 2a), with their sizes in `tokens.css`, and the icons the editors use join `Icon`.

**Files:**
- Create: `client/src/app/fields/drafts.ts`, `client/src/app/fields/edit-context.ts`, `client/src/app/fields/editors/editor-base.ts`, `client/src/app/fields/editors/unknown.ts`, `client/src/app/fields/field-editor.ts`, `client/src/styles/edit.css`
- Modify: `client/package-lock.json`, `client/package.json`, `client/src/app/fields/field-type.ts`, `client/src/app/fields/field-types.ts`, `client/src/app/shared/icon.ts`, `client/src/styles.css`, `client/src/styles/tokens.css`
- Test: `client/src/app/fields/editors/testing.ts`, `client/src/app/fields/drafts.spec.ts`, `client/src/app/fields/field-editor.spec.ts`

- [ ] **Step 1: Add the packages, pinned**

```bash
(cd client && { npm install --save-exact --no-audit --no-fund @angular/forms@22.2.1 > /dev/null 2>&1 || echo "npm install failed: run it again without the redirect to see why"; } && git diff --stat package.json | tail -1)
```

This needs the npm registry. It adds one dependency to `package.json`, and `@angular/forms`'s dependencies (`zod`, `@standard-schema/spec`) to `package-lock.json`.

Expected:

```text
 1 file changed, 1 insertion(+)
```

- [ ] **Step 2: Write the failing tests**

Create `client/src/app/fields/editors/testing.ts`:

```ts
import { ChangeDetectionStrategy, Component, type Signal, type WritableSignal, input, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { type FieldTree, form, submit } from '@angular/forms/signals';
import type { Attachment } from '../../api/types';
import { EditContext, PendingSecrets } from '../edit-context';
import { FieldEditor } from '../field-editor';
import { type EditField, FIELD_TYPE_REGISTRY, type FieldMarks, entryOf } from '../field-type';

/** The draft an editor test edits: one field, "f". */
export interface TestDraft {
  values: Record<string, unknown>;
}

/** Shows one FieldEditor the way the edit page does, for the editor tests. */
@Component({
  selector: 'app-editor-host',
  imports: [FieldEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<app-field-editor [field]="field()" [control]="control()" [marks]="marks()" [ariaLabel]="ariaLabel()" />`,
})
export class EditorHost {
  readonly field = input.required<EditField>();
  readonly control = input.required<FieldTree<unknown>>();
  readonly marks = input<FieldMarks | null>(null);
  readonly ariaLabel = input<string | null>(null);
}

/** An EditContext for tests: a record id, its attachments and the page's pending secret values. */
export class TestEditContext extends EditContext {
  readonly recordId: Signal<string> = signal('rec-1');
  readonly attachments: WritableSignal<readonly Attachment[]> = signal([]);
  readonly secrets = new PendingSecrets();
  readonly retrySecrets = vi.fn();
}

export interface RenderedEditor {
  readonly element: HTMLElement;
  readonly model: WritableSignal<TestDraft>;
  readonly form: FieldTree<TestDraft>;
  readonly control: FieldTree<unknown>;
  /** The field's draft value now. */
  value(): unknown;
  /** Lets the page settle after a change. */
  settle(): Promise<void>;
}

/**
 * Renders the editor of a type for a stored value (made into a draft by the registry, as the page does). The test's
 * TestBed must provide the field types (FIELD_TYPE_REGISTRY) and what the editor injects (EditContext, lookups…).
 */
export async function renderEditor(
  type: string,
  value: unknown,
  options: { settings?: Record<string, unknown> | null; label?: string; help?: string | null; required?: boolean; marks?: FieldMarks | null; ariaLabel?: string | null } = {},
): Promise<RenderedEditor> {
  const field: EditField = { key: 'f', label: options.label ?? 'Field', type, settings: options.settings ?? null, help: options.help ?? null, required: options.required ?? false };
  const types = TestBed.inject(FIELD_TYPE_REGISTRY);
  const model = signal<TestDraft>({ values: { f: entryOf(types, type).toDraft(value, field, types) } });
  const tree = TestBed.runInInjectionContext(() => form(model));
  const control = (tree.values as unknown as Record<string, FieldTree<unknown>>)['f']!;
  const fixture = TestBed.createComponent(EditorHost);
  fixture.componentRef.setInput('field', field);
  fixture.componentRef.setInput('control', control);
  fixture.componentRef.setInput('marks', options.marks ?? null);
  fixture.componentRef.setInput('ariaLabel', options.ariaLabel ?? null);
  await fixture.whenStable();
  return {
    element: fixture.nativeElement as HTMLElement,
    model,
    form: tree,
    control,
    value: () => model().values['f'],
    settle: () => fixture.whenStable(),
  };
}

/** Places the API's messages on nodes, as the page does after a refused save. */
export async function placeErrors(tree: FieldTree<unknown>, errors: readonly { readonly node: FieldTree<unknown>; readonly message: string }[]): Promise<void> {
  await submit(tree, {
    action: async () => errors.map((error) => ({ kind: 'server', message: error.message, fieldTree: error.node })),
    ignoreValidators: 'all',
  });
}

/** Types into an input or text area as a person does. */
export function typeInto(input: HTMLInputElement | HTMLTextAreaElement, text: string): void {
  input.value = text;
  input.dispatchEvent(new Event('input'));
}
```

Create `client/src/app/fields/drafts.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { booleanDraft, cleanValue, copyDraft, ipsDraft, newId, numberDraft, objectDraft, sameValue, textDraft } from './drafts';
import { PendingSecrets } from './edit-context';
import type { FieldShape } from './field-type';
import { FIELD_TYPES, UNKNOWN_FIELD_TYPE } from './field-types';

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

describe('drafts', () => {
  it('gives new values a random id of their own', () => {
    const a = newId();
    expect(a).toMatch(GUID);
    expect(newId()).not.toBe(a);
  });

  it('holds texts, numbers and yes-or-no values the way their inputs do', () => {
    expect(textDraft(null)).toBe('');
    expect(textDraft(undefined)).toBe('');
    expect(textDraft(' Northwind ')).toBe(' Northwind ');
    expect(textDraft(2100)).toBe('2100');
    expect(numberDraft(2100)).toBe(2100);
    expect(numberDraft('42')).toBe(42);
    expect(numberDraft('')).toBeNull();
    expect(numberDraft('lots')).toBeNull();
    expect(booleanDraft(false)).toBe(false);
    expect(booleanDraft('yes')).toBeNull();
    expect(ipsDraft(['10.20.4.11', '10.20.4.12'])).toBe('10.20.4.11, 10.20.4.12');
    expect(ipsDraft('10.0.0.1 10.0.0.2')).toBe('10.0.0.1 10.0.0.2');
    expect(ipsDraft(null)).toBe('');
  });

  it('fills an object value’s parts and keeps its id and anything else it carries', () => {
    expect(objectDraft({ id: 'c-1', name: 'HRIS Team', hasStoredValue: true }, ['name', 'role'])).toEqual({
      id: 'c-1',
      name: 'HRIS Team',
      role: '',
      hasStoredValue: true,
    });
    expect(objectDraft(null, ['url', 'label'])).toEqual({ id: expect.stringMatching(GUID), url: '', label: '' });
  });

  it('sends nothing for blank text, empty objects, empty items and empty lists', () => {
    expect(cleanValue('  ')).toBeNull();
    expect(cleanValue(' x ')).toBe(' x ');
    expect(cleanValue({ id: 'u-1', url: '', label: ' ' })).toBeNull();
    expect(cleanValue({ id: 'u-1', url: 'https://x.example', label: '' })).toEqual({ id: 'u-1', url: 'https://x.example' });
    expect(cleanValue([{ id: 'a', host: '' }, { id: 'b', host: 'h' }])).toEqual([{ id: 'b', host: 'h' }]);
    expect(cleanValue([{ id: 'a', host: '' }])).toBeNull();
    expect(cleanValue({ id: 's-1', name: 'svc', hasStoredValue: true })).toEqual({ id: 's-1', name: 'svc' });
    expect(cleanValue({ attachmentIds: [] })).toBeNull();
  });

  it('keeps 0 and false, which are values', () => {
    expect(cleanValue(0)).toBe(0);
    expect(cleanValue(false)).toBe(false);
    expect(cleanValue(null)).toBeNull();
    expect(cleanValue(undefined)).toBeNull();
    expect(cleanValue(Number.NaN)).toBeNull();
  });

  it('compares what drafts send, whatever the order of their parts', () => {
    expect(sameValue({ id: '1', a: 'x', b: '' }, { b: null, a: 'x', id: '1' })).toBe(true);
    expect(sameValue('', null)).toBe(true);
    expect(sameValue([{ id: '1', host: 'a' }, { id: '2', host: 'b' }], [{ id: '2', host: 'b' }, { id: '1', host: 'a' }])).toBe(false);
    expect(sameValue('a', 'a ')).toBe(false);
  });

  it('copies a draft so that changing the copy leaves the original alone', () => {
    const original = { values: { list: [{ id: '1', host: 'a' }] } };
    const copy = copyDraft(original);
    copy.values.list[0]!.host = 'b';
    expect(original.values.list[0]!.host).toBe('a');
  });
});

describe('each type’s draft', () => {
  const draft = (type: string, value: unknown, settings: Record<string, unknown> | null = null) => {
    const field: FieldShape = { key: 'f', label: 'F', type, settings };
    return (FIELD_TYPES[type] ?? UNKNOWN_FIELD_TYPE).toDraft(value, field, FIELD_TYPES);
  };

  it.each([
    ['text', null, ''],
    ['richText', '<p>Hi</p>', '<p>Hi</p>'],
    ['number', 5, 5],
    ['date', null, ''],
    ['checkbox', true, true],
    ['ipAddress', '10.0.0.1', '10.0.0.1'],
    ['hostName', null, ''],
  ])('%s holds %j as %j', (type, value, expected) => {
    expect(draft(type, value)).toEqual(expected);
  });

  it('reads a plain string as a link’s address', () => {
    expect(draft('url', 'https://portal.example')).toEqual({ id: expect.stringMatching(GUID), url: 'https://portal.example', label: '' });
  });

  it('fills every part of the object types', () => {
    expect(draft('server', { id: 's', host: 'h', ips: ['1.1.1.1'] })).toEqual({ id: 's', host: 'h', ips: '1.1.1.1', role: '', environment: '', url: '', notes: '' });
    expect(draft('contact', { id: 'c', name: 'Dana', isInternal: true })).toEqual({ id: 'c', name: 'Dana', role: '', phone: '', email: '', directoryUrl: '', isInternal: true });
    expect(draft('externalReference', null)).toEqual({ id: expect.stringMatching(GUID), source: '', externalId: '', name: '', url: '' });
    expect(draft('attachment', null)).toEqual({ attachmentIds: [] });
    expect(draft('secret', { id: 's', name: 'svc', hasStoredValue: true })).toMatchObject({ id: 's', name: 'svc', hasStoredValue: true, location: '' });
  });

  it('makes a list’s items drafts of its item type, and keeps a list of an unknown type as it is', () => {
    expect(draft('list', [{ id: 'u', url: 'https://a.example' }], { itemType: 'url' })).toEqual([{ id: 'u', url: 'https://a.example', label: '' }]);
    expect(draft('list', ['a', null], { itemType: 'text' })).toEqual(['a', '']);
    expect(draft('list', [{ x: 1 }], { itemType: 'hologram' })).toEqual([{ x: 1 }]);
    expect(draft('list', null, { itemType: 'text' })).toEqual([]);
  });

  it('gives each table row an id and every column’s cell, and keeps a table with an unknown column as it is', () => {
    const columns = [
      { key: 'port', label: 'Port', type: 'number' },
      { key: 'host', label: 'Host', type: 'hostName' },
    ];
    expect(draft('table', [{ port: 443 }], { columns })).toEqual([{ id: expect.stringMatching(GUID), port: 443, host: '' }]);
    expect(draft('table', [{ id: 'r', x: 1 }], { columns: [{ key: 'x', label: 'X', type: 'hologram' }] })).toEqual([{ id: 'r', x: 1 }]);
  });

  it('keeps a value of a type it doesn’t know as it is', () => {
    expect(draft('hologram', { anything: true })).toEqual({ anything: true });
    expect(draft('hologram', undefined)).toBeNull();
  });
});

describe('PendingSecrets', () => {
  it('keeps typed values until they are stored, refused or discarded', () => {
    const secrets = TestBed.runInInjectionContext(() => new PendingSecrets());
    secrets.type('secrets', 'ABC', 'p@ss');
    expect(secrets.get('secrets', 'abc')).toEqual({ fieldKey: 'secrets', valueId: 'ABC', value: 'p@ss', state: 'typed', problem: null });
    expect(secrets.unsent()).toHaveLength(1);

    secrets.failed('secrets', 'ABC', 'The server had a problem (error 500).');
    expect(secrets.get('secrets', 'ABC')).toMatchObject({ state: 'failed', value: 'p@ss', problem: 'The server had a problem (error 500).' });

    secrets.stored('secrets', 'ABC');
    expect(secrets.get('secrets', 'ABC')).toMatchObject({ state: 'stored', value: '' });
    expect(secrets.unsent()).toEqual([]);

    secrets.type('secrets', 'def', 'x');
    secrets.type('secrets', 'def', '');
    expect(secrets.get('secrets', 'def')).toBeUndefined();

    secrets.type('secrets', 'g', 'y');
    secrets.keep((fieldKey, valueId) => valueId !== 'g');
    expect(secrets.get('secrets', 'g')).toBeUndefined();

    secrets.discard();
    expect(secrets.all()).toEqual([]);
  });
});
```

Create `client/src/app/fields/field-editor.spec.ts`:

```ts
import { type Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { EditContext } from './edit-context';
import { UnknownEditor } from './editors/unknown';
import { FIELD_TYPE_REGISTRY, type FieldTypes } from './field-type';
import { FIELD_TYPES } from './field-types';
import { TestEditContext, renderEditor } from './editors/testing';
import { words } from '../testing';

describe('FieldEditor', () => {
  const loads = vi.fn<() => Promise<Type<unknown>>>();

  beforeEach(() => {
    loads.mockReset();
    loads.mockImplementation(() => Promise.resolve(UnknownEditor));
    const types: FieldTypes = { ...FIELD_TYPES, text: { ...FIELD_TYPES['text']!, editor: loads } };
    TestBed.configureTestingModule({
      providers: [
        { provide: FIELD_TYPE_REGISTRY, useValue: types },
        { provide: EditContext, useClass: TestEditContext },
      ],
    });
  });

  it('loads the type’s editor when it is first shown and binds the field to it', async () => {
    const { element } = await renderEditor('text', 'Nightly', { label: 'Schedule' });

    expect(loads).toHaveBeenCalledTimes(1);
    expect(words(element.querySelector('.flabel'))).toBe('Schedule');
    expect(element.querySelector('pre')?.textContent).toBe('"Nightly"');
  });

  it('keeps the editor and follows the value as it changes', async () => {
    const rendered = await renderEditor('text', 'Nightly', { label: 'Schedule' });
    rendered.model.set({ values: { f: 'Hourly' } });
    await rendered.settle();

    expect(loads).toHaveBeenCalledTimes(1);
    expect(rendered.element.querySelector('pre')?.textContent).toBe('"Hourly"');
  });

  it('shows a value of a type it doesn’t know read-only, as it is stored', async () => {
    const { element } = await renderEditor('hologram', { beams: 3 }, { label: 'Projector' });

    expect(words(element)).toContain('Projector');
    expect(element.querySelector('pre')?.textContent).toBe('{\n  "beams": 3\n}');
    expect(words(element.querySelector('.help'))).toBe('This version of VITALS can’t edit a “hologram” value, so it is kept as it is stored.');
    expect(element.querySelector('input, textarea, select')).toBeNull();
  });

  it('names a read-only value inside a list or table by its accessible name', async () => {
    const { element } = await renderEditor('hologram', 1, { ariaLabel: 'Projector, row 2' });

    expect(element.querySelector('.flabel')).toBeNull();
    expect(words(element.querySelector('.sr-only'))).toBe('Projector, row 2');
  });
});
```

- [ ] **Step 3: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/fields/drafts.spec.ts --include src/app/fields/field-editor.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./drafts"
```

- [ ] **Step 4: Implement**

Create `client/src/app/fields/drafts.ts`:

```ts
import { asArray, asRecord } from './values';

/**
 * Values as the editors work on them ("drafts"). A draft has every part its editor binds to: an empty text is '', an
 * empty link is `{ id, url: '', label: '' }`, and every object value and table row carries an id. New ones get theirs
 * here (`crypto.randomUUID()`); the server keeps a valid id it is sent (spec 2, section 3), which is how the page knows a
 * new secret's id for storing its value. `cleanValue` turns a draft back into what is sent: blank parts left out, and
 * nothing at all for an empty value.
 */

/** A new id for an object value or a table row. */
export function newId(): string {
  return crypto.randomUUID();
}

/** A text as its input holds it: '' when there is none. Anything else stored there is shown as text. */
export function textDraft(value: unknown): string {
  return typeof value === 'string' ? value : value === null || value === undefined ? '' : String(value);
}

/** A number as its input holds it: null when there is none. */
export function numberDraft(value: unknown): number | null {
  if (typeof value === 'number' && Number.isFinite(value)) {
    return value;
  }

  return typeof value === 'string' && value.trim() !== '' && Number.isFinite(Number(value)) ? Number(value) : null;
}

/** A yes-or-no value: null until it is set. */
export function booleanDraft(value: unknown): boolean | null {
  return typeof value === 'boolean' ? value : null;
}

/**
 * An object value with its text parts as strings and an id. Parts the type doesn't list (such as a secret's
 * `hasStoredValue`) are kept, so nothing is lost on the way through.
 */
export function objectDraft(value: unknown, parts: readonly string[]): Record<string, unknown> {
  const source = asRecord(value) ?? {};
  const draft: Record<string, unknown> = { ...source, id: typeof source['id'] === 'string' && source['id'] !== '' ? source['id'] : newId() };
  for (const part of parts) {
    draft[part] = textDraft(source[part]);
  }

  return draft;
}

/** The text parts of each object-shaped type (spec 1, 4.4). */
export const OBJECT_PARTS = {
  url: ['url', 'label'],
  externalReference: ['source', 'externalId', 'name', 'url'],
  recordLink: ['recordId', 'linkType'],
  contact: ['name', 'role', 'phone', 'email', 'directoryUrl'],
  server: ['host', 'role', 'environment', 'url', 'notes'],
  certificate: ['subject', 'issuer', 'thumbprint', 'expiresOn', 'installedOn', 'renewalNotes'],
  secret: ['name', 'usedBy', 'location', 'owner', 'expiresOn'],
} as const satisfies Readonly<Record<string, readonly string[]>>;

/** A server's IP addresses as one text, "10.20.4.11, 10.20.4.12" (the server splits it again on save). */
export function ipsDraft(value: unknown): string {
  return typeof value === 'string' ? value : asArray(value).filter((ip): ip is string => typeof ip === 'string').join(', ');
}

/** Read-model parts the server works out itself and ignores on a save. */
const READ_ONLY_PARTS = new Set(['hasStoredValue']);

/**
 * What a draft sends: blank text (white space only) is left out, read-only parts are dropped, an object with nothing in
 * it but its id is no value, empty items are dropped from a list and an empty list is no value. Numbers and yes-or-no
 * values are kept as they are, false and 0 included. Null means "no value".
 */
export function cleanValue(value: unknown): unknown {
  if (typeof value === 'string') {
    return value.trim() === '' ? null : value;
  }

  if (Array.isArray(value)) {
    const items = value.map(cleanValue).filter((item) => item !== null);
    return items.length > 0 ? items : null;
  }

  if (value !== null && typeof value === 'object') {
    const clean: Record<string, unknown> = {};
    for (const [key, part] of Object.entries(value)) {
      const kept = READ_ONLY_PARTS.has(key) ? null : cleanValue(part);
      if (kept !== null) {
        clean[key] = kept;
      }
    }

    return Object.keys(clean).some((key) => key !== 'id') ? clean : null;
  }

  return value === undefined || (typeof value === 'number' && !Number.isFinite(value)) ? null : value;
}

/** Whether two drafts send the same thing (object members compared whatever their order). */
export function sameValue(a: unknown, b: unknown): boolean {
  return JSON.stringify(canonical(cleanValue(a))) === JSON.stringify(canonical(cleanValue(b)));
}

function canonical(value: unknown): unknown {
  if (Array.isArray(value)) {
    return value.map(canonical);
  }

  if (value !== null && typeof value === 'object') {
    return Object.fromEntries(Object.keys(value).sort().map((key) => [key, canonical((value as Record<string, unknown>)[key])]));
  }

  return value;
}

/** A copy of a draft that shares nothing with it, so the page's starting point never changes as people type. */
export function copyDraft<T>(draft: T): T {
  return structuredClone(draft);
}
```

Create `client/src/app/fields/edit-context.ts`:

```ts
import { type Signal, computed, signal } from '@angular/core';
import type { Attachment } from '../api/types';

/** Where a new secret value is on its way: typed on the page, refused when it was sent, or stored. */
export type PendingState = 'typed' | 'failed' | 'stored';

/** A secret value typed on the edit page, addressed as the API addresses it: field key and the secret's id. */
export interface PendingSecret {
  readonly fieldKey: string;
  readonly valueId: string;
  readonly value: string;
  readonly state: PendingState;
  /** Why it wasn't stored, when it was refused. */
  readonly problem: string | null;
}

/**
 * New secret values typed on the edit page (spec 2, section 3). They are never part of the record's values: the page
 * saves the record first, then sends each one with `PUT records/{id}/secrets/{fieldKey}/{valueId}`. They live only
 * here, in memory, and go when the page goes; nothing is kept in the browser.
 */
export class PendingSecrets {
  private readonly entries = signal<ReadonlyMap<string, PendingSecret>>(new Map());

  /** Every value typed, refused or just stored. */
  readonly all = computed(() => [...this.entries().values()]);

  /** The values still to send: typed, or refused and kept for another try. */
  readonly unsent = computed(() => this.all().filter((entry) => entry.state !== 'stored'));

  get(fieldKey: string, valueId: string): PendingSecret | undefined {
    return this.entries().get(keyOf(fieldKey, valueId));
  }

  /** Records what was typed; an empty value takes the entry away. */
  type(fieldKey: string, valueId: string, value: string): void {
    this.change((entries) => {
      if (value === '') {
        entries.delete(keyOf(fieldKey, valueId));
      } else {
        entries.set(keyOf(fieldKey, valueId), { fieldKey, valueId, value, state: 'typed', problem: null });
      }
    });
  }

  /** The value was stored: it leaves the page, and the editor says so. */
  stored(fieldKey: string, valueId: string): void {
    this.change((entries) => entries.set(keyOf(fieldKey, valueId), { fieldKey, valueId, value: '', state: 'stored', problem: null }));
  }

  /** Sending the value failed: it stays on the page for another try. */
  failed(fieldKey: string, valueId: string, problem: string): void {
    this.change((entries) => {
      const entry = entries.get(keyOf(fieldKey, valueId));
      if (entry) {
        entries.set(keyOf(fieldKey, valueId), { ...entry, state: 'failed', problem });
      }
    });
  }

  /** Forgets one value ("Discard the new value"), or all of them. */
  discard(fieldKey?: string, valueId?: string): void {
    this.change((entries) => (fieldKey && valueId ? entries.delete(keyOf(fieldKey, valueId)) : entries.clear()));
  }

  /** Keeps only the entries that still match a secret in the record (a removed secret takes its value with it). */
  keep(present: (fieldKey: string, valueId: string) => boolean): void {
    this.change((entries) => {
      for (const [key, entry] of entries) {
        if (!present(entry.fieldKey, entry.valueId)) {
          entries.delete(key);
        }
      }
    });
  }

  private change(apply: (entries: Map<string, PendingSecret>) => unknown): void {
    const next = new Map(this.entries());
    apply(next);
    this.entries.set(next);
  }
}

function keyOf(fieldKey: string, valueId: string): string {
  return `${fieldKey}/${valueId.toLowerCase()}`;
}

/**
 * What the editors on one edit page share, provided by that page: the record's id and its attachments (an attachment
 * field offers the record's files), the secret values typed so far, and sending the refused ones again.
 */
export abstract class EditContext {
  abstract readonly recordId: Signal<string>;
  abstract readonly attachments: Signal<readonly Attachment[]>;
  abstract readonly secrets: PendingSecrets;

  /** Sends the secret values that were refused again ("Try again"). */
  abstract retrySecrets(): void;
}
```

Create `client/src/app/fields/editors/editor-base.ts`:

```ts
import { ChangeDetectionStrategy, Component, Directive, input } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import type { EditField, FieldMarks } from '../field-type';
import { uniqueId } from '../values';

/**
 * What every editor is given (FieldEditor binds these): the field, its node in the page's form (Angular signal forms,
 * `form()` over the record's draft), the marks next to its label, and, inside a list or a table, the accessible name it
 * goes by instead of a visible label. The node's `value` is the draft; its `errors()` are the API's messages for it.
 */
@Directive()
export abstract class FieldEditorBase {
  readonly field = input.required<EditField>();
  readonly control = input.required<FieldTree<unknown>>();
  readonly marks = input<FieldMarks | null>(null);

  /** Set inside a list or a table: the editor shows its input alone, named by this. */
  readonly ariaLabel = input<string | null>(null);

  /** Ids of this editor's elements (labels, help and messages refer to them). */
  protected readonly id = uniqueId('fe');
}

/** The node of one part of an object value ("host" of a server). */
export function part(control: FieldTree<unknown>, name: string): FieldTree<unknown> | undefined {
  return (control as unknown as Record<string, FieldTree<unknown> | undefined>)[name];
}

/** The node of one item of a list or row of a table. */
export function item(control: FieldTree<unknown>, index: number): FieldTree<unknown> | undefined {
  return (control as unknown as Record<number, FieldTree<unknown> | undefined>)[index];
}

/** A node typed as the input it is bound to expects (a text input binds a string). */
export function as<T>(control: FieldTree<unknown> | undefined): FieldTree<T> {
  return control as unknown as FieldTree<T>;
}

/** The messages on a node: the API's errors for it, placed by path after a save was refused. */
export function messagesOf(control: FieldTree<unknown> | undefined): string[] {
  return control ? control().errors().map((error) => error.message ?? 'Check this value.') : [];
}

/** The marks next to a field's label: *, "This record only", "Edited", and "Empty" for a required field still empty. */
@Component({
  selector: 'app-field-marks',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (marks(); as marks) {
      @if (marks.required) {
        <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span>
      }
      @if (marks.local) {
        <span class="local"><app-icon name="plus" size="xs" />This record only</span>
      }
      @if (marks.edited) {
        <span class="edited">Edited</span>
      }
      @if (marks.todo) {
        <span class="todo">Empty</span>
      }
    }
  `,
  styles: `:host { display: contents; }`,
})
export class FieldMarksView {
  readonly marks = input<FieldMarks | null>(null);
}

/** A field's messages under its input, in one paragraph whose id the input's aria-describedby names. */
@Component({
  selector: 'app-field-errors',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (errors().length > 0) {
      <p class="ferror" [id]="for()"><app-icon name="alert" size="xs" /><span>{{ errors().join(' ') }}</span></p>
    }
  `,
  styles: `:host { display: contents; }`,
})
export class FieldErrorsView {
  readonly errors = input<readonly string[]>([]);

  /** The id the paragraph takes (the editor's id plus "-err"). */
  readonly for = input.required<string>();
}

/** The ids an input's aria-describedby names: its help, its counter and its messages, the ones that are there. */
export function describedBy(...ids: (string | false | null | undefined)[]): string | null {
  const present = ids.filter((id): id is string => typeof id === 'string' && id.length > 0);
  return present.length > 0 ? present.join(' ') : null;
}
```

Create `client/src/app/fields/editors/unknown.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, messagesOf } from './editor-base';

/**
 * A value this page can't edit: a type this version of VITALS doesn't know (after a downgrade, say), or a list or table
 * whose items it doesn't know. It is shown as it is stored, read-only, and saved back untouched (spec 1, 4.4).
 */
@Component({
  selector: 'app-unknown-editor',
  imports: [FieldErrorsView, FieldMarksView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="field" [class.is-local]="marks()?.local">
      @if (ariaLabel(); as name) {
        <span class="sr-only">{{ name }}</span>
      } @else {
        <span class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></span>
      }
      <pre class="raw">{{ json() }}</pre>
      <p class="help">This version of VITALS can’t edit a “{{ field().type }}” value, so it is kept as it is stored.</p>
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
  `,
})
export class UnknownEditor extends FieldEditorBase {
  protected readonly json = computed(() => JSON.stringify(this.control()().value(), null, 2) ?? 'null');
  protected readonly errors = computed(() => messagesOf(this.control()));
}
```

Create `client/src/app/fields/field-editor.ts`:

```ts
import { ChangeDetectionStrategy, Component, PendingTasks, ViewContainerRef, computed, effect, inject, input, inputBinding, untracked, viewChild } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { type EditField, FIELD_TYPE_REGISTRY, type FieldMarks, entryOf } from './field-type';

/**
 * Edits one value by its field's type: it asks the registry for the type's editor, loads it the first time (the rich
 * text editor is a chunk of its own) and creates it here with its inputs bound (`ViewContainerRef.createComponent` with
 * `inputBinding`, which, unlike NgComponentOutlet, keeps them live). Unknown types get the read-only editor.
 */
@Component({
  selector: 'app-field-editor',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<ng-container #slot />`,
  styles: `:host { display: block; min-width: 0; }`,
})
export class FieldEditor {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);
  private readonly pending = inject(PendingTasks);
  private readonly slot = viewChild.required('slot', { read: ViewContainerRef });

  readonly field = input.required<EditField>();
  readonly control = input.required<FieldTree<unknown>>();
  readonly marks = input<FieldMarks | null>(null);
  readonly ariaLabel = input<string | null>(null);

  private readonly type = computed(() => this.field().type);

  constructor() {
    // A new editor only when the type changes; the inputs follow the field, its node and its marks as they change.
    effect((onCleanup) => {
      const type = this.type();
      const slot = this.slot();
      let current = true;
      onCleanup(() => {
        current = false;
        slot.clear();
      });

      untracked(() =>
        this.pending.run(async () => {
          const editor = await entryOf(this.registry, type).editor();
          if (current) {
            slot.createComponent(editor, {
              bindings: [
                inputBinding('field', this.field),
                inputBinding('control', this.control),
                inputBinding('marks', this.marks),
                inputBinding('ariaLabel', this.ariaLabel),
              ],
            });
          }
        }),
      );
    });
  }
}
```

In `client/src/app/fields/field-type.ts`, replace:

```ts
}

/**
 * Where a field sits on the record page: `inline` in the two-column grid of labelled values, `wide` across both
```

with:

```ts
}

/**
 * A field as its editor needs it: the shape, its help text, whether the template requires it, and whether it is alone
 * in its section, so that the section's title names it and the editor shows no label of its own (the sample's servers
 * and support contacts).
 */
export interface EditField extends FieldShape {
  readonly help?: string | null;
  readonly required?: boolean;
  readonly alone?: boolean;
}

/**
 * The marks next to a field's label on the edit page: required, added to this record only, changed since it was
 * loaded, and required but still empty (on a record that was just created).
 */
export interface FieldMarks {
  readonly required: boolean;
  readonly local: boolean;
  readonly edited: boolean;
  readonly todo: boolean;
}

/**
 * Where a field sits on the record page: `inline` in the two-column grid of labelled values, `wide` across both
```

In `client/src/app/fields/field-type.ts`, replace:

```ts
export type FieldLayout = 'inline' | 'wide' | 'block';

/**
 * A field type as the client knows it, mirroring the server's registry (`GET field-types`): the component that shows a
 * value, the same "has a value" rule the server's completeness check uses, and where the field sits. The editor
 * component joins it in 2b.
 */
export interface FieldTypeEntry {
```

with:

```ts
export type FieldLayout = 'inline' | 'wide' | 'block';

/** Loads a type's editor the first time the edit page shows one, so the rich-text editor stays out of the main bundle. */
export type EditorLoader = () => Promise<Type<unknown>>;

/**
 * A field type as the client knows it, mirroring the server's registry (`GET field-types`): the component that shows a
 * value, the same "has a value" rule the server's completeness check uses, where the field sits, the editor that
 * changes it (loaded when needed), and the value as that editor works on it (fields/drafts.ts).
 */
export interface FieldTypeEntry {
```

In `client/src/app/fields/field-type.ts`, replace:

```ts
  /** Where the field sits; a list also needs the registry, to ask its item type. */
  readonly layout: (field: FieldShape, types: FieldTypes) => FieldLayout;
}
```

with:

```ts
  /** Where the field sits; a list also needs the registry, to ask its item type. */
  readonly layout: (field: FieldShape, types: FieldTypes) => FieldLayout;
  readonly editor: EditorLoader;
  /** The stored value as the editor works on it; lists and tables ask the registry about their items and cells. */
  readonly toDraft: (value: unknown, field: FieldShape, types: FieldTypes) => unknown;
}
```

In `client/src/app/fields/field-type.ts`, replace:

```ts
export const FIELD_TYPE_REGISTRY = new InjectionToken<FieldTypes>('FIELD_TYPE_REGISTRY');

/** A type this build doesn't know: its stored JSON, read-only, across the grid. */
export const UNKNOWN_FIELD_TYPE: FieldTypeEntry = {
  display: UnknownDisplay,
  isEmpty: (value) => value === null || value === undefined,
  layout: () => 'wide',
};
```

with:

```ts
export const FIELD_TYPE_REGISTRY = new InjectionToken<FieldTypes>('FIELD_TYPE_REGISTRY');

/** The read-only editor: a value whose type can't be edited here is kept exactly as it is stored. */
export const readOnlyEditor: EditorLoader = () => import('./editors/unknown').then((m) => m.UnknownEditor);

/** A type this build doesn't know: its stored JSON, read-only, across the grid, and sent back untouched. */
export const UNKNOWN_FIELD_TYPE: FieldTypeEntry = {
  display: UnknownDisplay,
  isEmpty: (value) => value === null || value === undefined,
  layout: () => 'wide',
  editor: readOnlyEditor,
  toDraft: (value) => value ?? null,
};
```

In `client/src/app/fields/field-type.ts`, replace:

```ts
  return Object.hasOwn(types, type) ? types[type]! : UNKNOWN_FIELD_TYPE;
}
```

with:

```ts
  return Object.hasOwn(types, type) ? types[type]! : UNKNOWN_FIELD_TYPE;
}

/** Whether the registry knows a type (an unknown one is kept as it is stored). */
export function isKnownType(types: FieldTypes, type: string): boolean {
  return Object.hasOwn(types, type);
}
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
import { type Provider, inject } from '@angular/core';
import { FIELD_TYPE_REGISTRY, type FieldLayout, type FieldShape, type FieldTypeEntry, type FieldTypes, UNKNOWN_FIELD_TYPE, entryOf } from './field-type';
import { AttachmentDisplay } from './types/attachment';
import { CertificateDisplay } from './types/certificate';
```

with:

```ts
import { type Provider, inject } from '@angular/core';
import { booleanDraft, ipsDraft, newId, numberDraft, OBJECT_PARTS, objectDraft, textDraft } from './drafts';
import { FIELD_TYPE_REGISTRY, type FieldLayout, type FieldShape, type FieldTypeEntry, type FieldTypes, UNKNOWN_FIELD_TYPE, entryOf, isKnownType, readOnlyEditor } from './field-type';
import { AttachmentDisplay } from './types/attachment';
import { CertificateDisplay } from './types/certificate';
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
import { SecretDisplay } from './types/secret';
import { ServerDisplay } from './types/server';
import { TableDisplay } from './types/table';
import { TextDisplay } from './types/text';
import { UrlDisplay } from './types/url';
```

with:

```ts
import { SecretDisplay } from './types/secret';
import { ServerDisplay } from './types/server';
import { TableDisplay, columnsOf } from './types/table';
import { TextDisplay } from './types/text';
import { UrlDisplay } from './types/url';
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
const block = (): FieldLayout => 'block';

/**
 * The client's field-type registry, keyed by the type keys of `GET field-types` (sub-project 2 spec 4). It mirrors the
 * server's: each entry shows a value, says whether a value is empty by the server's own completeness rule, and says
 * where the field sits. A type added on the server needs one entry here (and its editor in 2b).
 */
export const FIELD_TYPES: FieldTypes = {
  text: {
    display: TextDisplay,
    isEmpty: blank,
    layout: (field) => (settingsOf(field)['multiline'] === true ? 'wide' : 'inline'),
  },
  // The server counts any non-empty text as a value, white space included (RichTextFieldType.HasValue).
  richText: { display: RichTextDisplay, isEmpty: (value) => typeof value !== 'string' || value.length === 0, layout: wide },
  number: { display: NumberDisplay, isEmpty: (value) => typeof value !== 'number', layout: inline },
  // Unlike the server (which counts only a parseable date), a malformed legacy date is a value: the page shows it as it is.
  date: { display: DateDisplay, isEmpty: blank, layout: inline },
  checkbox: { display: CheckboxDisplay, isEmpty: (value) => typeof value !== 'boolean', layout: inline },
  url: { display: UrlDisplay, isEmpty: (value) => (member(value, 'url') ?? text(value)) === null, layout: inline },
  ipAddress: { display: IpAddressDisplay, isEmpty: blank, layout: inline },
  hostName: { display: HostNameDisplay, isEmpty: blank, layout: inline },
  externalReference: { display: ExternalReferenceDisplay, isEmpty: (value) => member(value, 'externalId') === null, layout: inline },
  recordLink: { display: RecordLinkDisplay, isEmpty: (value) => member(value, 'recordId') === null, layout: inline },
  attachment: { display: AttachmentDisplay, isEmpty: (value) => asArray(asRecord(value)?.['attachmentIds']).length === 0, layout: wide },
  contact: { display: ContactDisplay, isEmpty: (value) => member(value, 'name') === null, layout: block },
  server: { display: ServerDisplay, isEmpty: (value) => member(value, 'host') === null, layout: block },
  certificate: { display: CertificateDisplay, isEmpty: (value) => member(value, 'subject') === null, layout: block },
  secret: { display: SecretDisplay, isEmpty: (value) => member(value, 'name') === null, layout: block },
  list: {
    display: ListDisplay,
    isEmpty: (value) => asArray(value).length === 0,
    layout: (field, types) => (entryOf(types, itemShape(field).type).layout(itemShape(field), types) === 'block' ? 'block' : 'wide'),
  },
  table: { display: TableDisplay, isEmpty: (value) => asArray(value).length === 0, layout: block },
};
```

with:

```ts
const block = (): FieldLayout => 'block';

const asText = (value: unknown) => textDraft(value);
const asObject = (parts: readonly string[]) => (value: unknown) => objectDraft(value, parts);

/** A list's items as their editors work on them; a list whose item type can't be edited is kept as it is. */
function listDraft(value: unknown, field: FieldShape, types: FieldTypes): unknown {
  const item = itemShape(field);
  if (!isKnownType(types, item.type) || item.type === 'list' || item.type === 'table') {
    return value ?? null;
  }

  return asArray(value).map((element) => entryOf(types, item.type).toDraft(element, item, types));
}

/** A table's rows, each with an id and every column's cell; a table with a column it doesn't know is kept as it is. */
function tableDraft(value: unknown, field: FieldShape, types: FieldTypes): unknown {
  const columns = columnsOf(field);
  if (columns.length === 0 || columns.some((column) => !isKnownType(types, column.type))) {
    return value ?? null;
  }

  return asArray(value).map((row) => {
    const source = asRecord(row) ?? {};
    const draft: Record<string, unknown> = { ...source, id: typeof source['id'] === 'string' && source['id'] !== '' ? source['id'] : newId() };
    for (const column of columns) {
      draft[column.key] = entryOf(types, column.type).toDraft(source[column.key], column, types);
    }

    return draft;
  });
}

/**
 * The client's field-type registry, keyed by the type keys of `GET field-types` (sub-project 2 spec 4). It mirrors the
 * server's: each entry shows a value, says whether a value is empty by the server's own completeness rule, says where
 * the field sits, loads the editor that changes it and gives the value as that editor works on it. A type added on the
 * server needs one entry here, with its display and its editor.
 */
export const FIELD_TYPES: FieldTypes = {
  text: {
    display: TextDisplay,
    editor: readOnlyEditor,
    isEmpty: blank,
    layout: (field) => (settingsOf(field)['multiline'] === true ? 'wide' : 'inline'),
    toDraft: asText,
  },
  // The server counts any non-empty text as a value, white space included (RichTextFieldType.HasValue).
  richText: {
    display: RichTextDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => typeof value !== 'string' || value.length === 0,
    layout: wide,
    toDraft: asText,
  },
  number: {
    display: NumberDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => typeof value !== 'number',
    layout: inline,
    toDraft: numberDraft,
  },
  // Unlike the server (which counts only a parseable date), a malformed legacy date is a value: the page shows it as it is.
  date: {
    display: DateDisplay,
    editor: readOnlyEditor,
    isEmpty: blank,
    layout: inline,
    toDraft: asText,
  },
  checkbox: {
    display: CheckboxDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => typeof value !== 'boolean',
    layout: inline,
    toDraft: booleanDraft,
  },
  url: {
    display: UrlDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => (member(value, 'url') ?? text(value)) === null,
    layout: inline,
    // A plain string is the address (the server accepts one too).
    toDraft: (value) => objectDraft(typeof value === 'string' ? { url: value } : value, OBJECT_PARTS.url),
  },
  ipAddress: {
    display: IpAddressDisplay,
    editor: readOnlyEditor,
    isEmpty: blank,
    layout: inline,
    toDraft: asText,
  },
  hostName: {
    display: HostNameDisplay,
    editor: readOnlyEditor,
    isEmpty: blank,
    layout: inline,
    toDraft: asText,
  },
  externalReference: {
    display: ExternalReferenceDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'externalId') === null,
    layout: inline,
    toDraft: asObject(OBJECT_PARTS.externalReference),
  },
  recordLink: {
    display: RecordLinkDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'recordId') === null,
    layout: inline,
    toDraft: asObject(OBJECT_PARTS.recordLink),
  },
  attachment: {
    display: AttachmentDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => asArray(asRecord(value)?.['attachmentIds']).length === 0,
    layout: wide,
    toDraft: (value) => ({ ...asRecord(value), attachmentIds: asArray(asRecord(value)?.['attachmentIds']).filter((id): id is string => typeof id === 'string') }),
  },
  contact: {
    display: ContactDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'name') === null,
    layout: block,
    toDraft: (value) => ({ ...objectDraft(value, OBJECT_PARTS.contact), isInternal: booleanDraft(asRecord(value)?.['isInternal']) }),
  },
  server: {
    display: ServerDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'host') === null,
    layout: block,
    toDraft: (value) => ({ ...objectDraft(value, OBJECT_PARTS.server), ips: ipsDraft(asRecord(value)?.['ips']) }),
  },
  certificate: {
    display: CertificateDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'subject') === null,
    layout: block,
    toDraft: asObject(OBJECT_PARTS.certificate),
  },
  secret: {
    display: SecretDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'name') === null,
    layout: block,
    toDraft: asObject(OBJECT_PARTS.secret),
  },
  list: {
    display: ListDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => asArray(value).length === 0,
    layout: (field, types) => (entryOf(types, itemShape(field).type).layout(itemShape(field), types) === 'block' ? 'block' : 'wide'),
    toDraft: listDraft,
  },
  table: {
    display: TableDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => asArray(value).length === 0,
    layout: block,
    toDraft: tableDraft,
  },
};
```

In `client/src/app/shared/icon.ts`, replace:

```ts
export type IconName =
  | 'alert' | 'archive' | 'book' | 'cert' | 'check' | 'chev' | 'chevl' | 'copy' | 'dash' | 'down' | 'ext'
  | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'key' | 'layers' | 'link' | 'lock' | 'monitor'
  | 'moon' | 'retry' | 'search' | 'sun' | 'systems' | 'x';

/**
```

with:

```ts
export type IconName =
  | 'alert' | 'archive' | 'arrow' | 'bold' | 'book' | 'cert' | 'check' | 'chev' | 'chevl' | 'code' | 'copy' | 'dash'
  | 'dn' | 'down' | 'edit' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'italic' | 'key' | 'layers'
  | 'link' | 'list' | 'lock' | 'monitor' | 'moon' | 'olist' | 'plus' | 'retry' | 'search' | 'sun' | 'systems'
  | 'template' | 'trash' | 'up' | 'user' | 'x';

/**
```

In `client/src/app/shared/icon.ts`, replace:

```ts
        @case ('alert') { <svg:path d="M12 3.5L2.5 20h19z"/><svg:path d="M12 10v4.5M12 17.3v.2"/> }
        @case ('archive') { <svg:rect x="3" y="4" width="18" height="5" rx="1"/><svg:path d="M5 9v11h14V9M10 13h4"/> }
        @case ('book') { <svg:path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><svg:path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/><svg:path d="M9 7h6"/> }
        @case ('cert') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M7 8h10M7 11.5h5"/><svg:circle cx="16" cy="14" r="2.5"/><svg:path d="M14.5 16l-.5 4.5 2-1 2 1-.5-4.5"/> }
```

with:

```ts
        @case ('alert') { <svg:path d="M12 3.5L2.5 20h19z"/><svg:path d="M12 10v4.5M12 17.3v.2"/> }
        @case ('archive') { <svg:rect x="3" y="4" width="18" height="5" rx="1"/><svg:path d="M5 9v11h14V9M10 13h4"/> }
        @case ('arrow') { <svg:path d="M4 12h15M13 6l6 6-6 6"/> }
        @case ('bold') { <svg:path d="M7 4h6a4 4 0 0 1 0 8H7zM7 12h7a4 4 0 0 1 0 8H7z"/> }
        @case ('book') { <svg:path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><svg:path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/><svg:path d="M9 7h6"/> }
        @case ('cert') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M7 8h10M7 11.5h5"/><svg:circle cx="16" cy="14" r="2.5"/><svg:path d="M14.5 16l-.5 4.5 2-1 2 1-.5-4.5"/> }
```

In `client/src/app/shared/icon.ts`, replace:

```ts
        @case ('chev') { <svg:path d="M9 6l6 6-6 6"/> }
        @case ('chevl') { <svg:path d="M15 6l-6 6 6 6"/> }
        @case ('copy') { <svg:rect x="8" y="8" width="12" height="12" rx="1"/><svg:path d="M16 8V4H4v12h4"/> }
        @case ('dash') { <svg:rect x="3" y="3" width="7.5" height="9" rx="1"/><svg:rect x="13.5" y="3" width="7.5" height="5" rx="1"/><svg:rect x="13.5" y="11" width="7.5" height="10" rx="1"/><svg:rect x="3" y="15" width="7.5" height="6" rx="1"/> }
        @case ('down') { <svg:path d="M6 9l6 6 6-6"/> }
        @case ('ext') { <svg:path d="M14 4h6v6M20 4l-9 9M18 14v6H4V6h6"/> }
        @case ('eye') { <svg:path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><svg:circle cx="12" cy="12" r="3"/> }
```

with:

```ts
        @case ('chev') { <svg:path d="M9 6l6 6-6 6"/> }
        @case ('chevl') { <svg:path d="M15 6l-6 6 6 6"/> }
        @case ('code') { <svg:path d="M8 7l-5 5 5 5M16 7l5 5-5 5"/> }
        @case ('copy') { <svg:rect x="8" y="8" width="12" height="12" rx="1"/><svg:path d="M16 8V4H4v12h4"/> }
        @case ('dash') { <svg:rect x="3" y="3" width="7.5" height="9" rx="1"/><svg:rect x="13.5" y="3" width="7.5" height="5" rx="1"/><svg:rect x="13.5" y="11" width="7.5" height="10" rx="1"/><svg:rect x="3" y="15" width="7.5" height="6" rx="1"/> }
        @case ('dn') { <svg:path d="M12 5v14M6 13l6 6 6-6"/> }
        @case ('down') { <svg:path d="M6 9l6 6 6-6"/> }
        @case ('edit') { <svg:path d="M4 20h4L19 9l-4-4L4 16v4z"/><svg:path d="M13.5 6.5l4 4"/> }
        @case ('ext') { <svg:path d="M14 4h6v6M20 4l-9 9M18 14v6H4V6h6"/> }
        @case ('eye') { <svg:path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><svg:circle cx="12" cy="12" r="3"/> }
```

In `client/src/app/shared/icon.ts`, replace:

```ts
        @case ('filter') { <svg:path d="M4 5h16l-6 7.5V19l-4 2v-8.5z"/> }
        @case ('history') { <svg:path d="M3.5 12a8.5 8.5 0 1 0 2.6-6.1L3.5 8.5"/><svg:path d="M3.5 3.5v5h5"/><svg:path d="M12 8v4l3 2"/> }
        @case ('key') { <svg:circle cx="8" cy="15" r="4"/><svg:path d="M11 12l9-9M16.5 6.5l3 3M14 9l2 2"/> }
        @case ('layers') { <svg:path d="M12 3l9 5-9 5-9-5z"/><svg:path d="M3 13l9 5 9-5"/> }
        @case ('link') { <svg:path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><svg:path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/> }
        @case ('lock') { <svg:rect x="5" y="11" width="14" height="10" rx="1"/><svg:path d="M8 11V7a4 4 0 0 1 8 0v4"/> }
        @case ('monitor') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M8 20h8M12 16v4"/> }
        @case ('moon') { <svg:path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/> }
        @case ('retry') { <svg:path d="M20 12a8 8 0 1 1-2.3-5.7"/><svg:path d="M20 4v5h-5"/> }
        @case ('search') { <svg:circle cx="11" cy="11" r="6.5"/><svg:path d="M20 20l-4.2-4.2"/> }
        @case ('sun') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M12 2.5v2M12 19.5v2M4.6 4.6l1.4 1.4M18 18l1.4 1.4M2.5 12h2M19.5 12h2M4.6 19.4L6 18M18 6l1.4-1.4"/> }
        @case ('systems') { <svg:rect x="3" y="4" width="18" height="7" rx="1"/><svg:rect x="3" y="13" width="18" height="7" rx="1"/><svg:path d="M7 7.5h.01M7 16.5h.01M11 7.5h6M11 16.5h6"/> }
        @case ('x') { <svg:path d="M6 6l12 12M18 6L6 18"/> }
      }
```

with:

```ts
        @case ('filter') { <svg:path d="M4 5h16l-6 7.5V19l-4 2v-8.5z"/> }
        @case ('history') { <svg:path d="M3.5 12a8.5 8.5 0 1 0 2.6-6.1L3.5 8.5"/><svg:path d="M3.5 3.5v5h5"/><svg:path d="M12 8v4l3 2"/> }
        @case ('italic') { <svg:path d="M11 4h8M5 20h8M15 4L9 20"/> }
        @case ('key') { <svg:circle cx="8" cy="15" r="4"/><svg:path d="M11 12l9-9M16.5 6.5l3 3M14 9l2 2"/> }
        @case ('layers') { <svg:path d="M12 3l9 5-9 5-9-5z"/><svg:path d="M3 13l9 5 9-5"/> }
        @case ('link') { <svg:path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><svg:path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/> }
        @case ('list') { <svg:path d="M9 6h11M9 12h11M9 18h11M4.5 6h.01M4.5 12h.01M4.5 18h.01"/> }
        @case ('lock') { <svg:rect x="5" y="11" width="14" height="10" rx="1"/><svg:path d="M8 11V7a4 4 0 0 1 8 0v4"/> }
        @case ('monitor') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M8 20h8M12 16v4"/> }
        @case ('moon') { <svg:path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/> }
        @case ('olist') { <svg:path d="M10 6h10M10 12h10M10 18h10M4 4.5h1.5V9M4 14h2.5L4 18h2.5"/> }
        @case ('plus') { <svg:path d="M12 5v14M5 12h14"/> }
        @case ('retry') { <svg:path d="M20 12a8 8 0 1 1-2.3-5.7"/><svg:path d="M20 4v5h-5"/> }
        @case ('search') { <svg:circle cx="11" cy="11" r="6.5"/><svg:path d="M20 20l-4.2-4.2"/> }
        @case ('sun') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M12 2.5v2M12 19.5v2M4.6 4.6l1.4 1.4M18 18l1.4 1.4M2.5 12h2M19.5 12h2M4.6 19.4L6 18M18 6l1.4-1.4"/> }
        @case ('systems') { <svg:rect x="3" y="4" width="18" height="7" rx="1"/><svg:rect x="3" y="13" width="18" height="7" rx="1"/><svg:path d="M7 7.5h.01M7 16.5h.01M11 7.5h6M11 16.5h6"/> }
        @case ('template') { <svg:rect x="3" y="3" width="18" height="18" rx="1"/><svg:path d="M3 9h18M9 9v12"/> }
        @case ('trash') { <svg:path d="M4 7h16M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3"/> }
        @case ('up') { <svg:path d="M12 19V5M6 11l6-6 6 6"/> }
        @case ('user') { <svg:circle cx="12" cy="8" r="4"/><svg:path d="M4 21a8 8 0 0 1 16 0"/> }
        @case ('x') { <svg:path d="M6 6l12 12M18 6L6 18"/> }
      }
```

In `client/src/styles.css`, replace:

```css
@import './styles/register.css';
@import './styles/record.css';
```

with:

```css
@import './styles/register.css';
@import './styles/record.css';
@import './styles/edit.css';
```

Create `client/src/styles/edit.css`:

```css
/*
 * The editing screens, ported unchanged from the approved 2b samples (docs/design-samples/sub-project-2b/, shared by all
 * four): the edit page and its editors, the save bar and outline, notice plates, the create, archive and restore
 * dialogs, the review of someone else's changes, and the template change notice. Rules the 2a stylesheets already
 * have are left out; the samples' own chrome (sample controls) is not ported. Control borders use --c-steel.
 */
/* =====================================================================
   EDIT PAGE (from Direction A's #edit; control borders use --c-steel)
   ===================================================================== */
.edit { display: grid; grid-template-columns: minmax(0, 1fr) var(--outline-w); gap: var(--s-6); align-items: start; }
.edit__form { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
.edit-head {
  display: flex; align-items: center; gap: var(--s-3) var(--s-4); flex-wrap: wrap;
  padding: var(--s-3) var(--s-4); background: var(--c-raised);
  border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2);
}
.edit-head h1 { font: 700 var(--fs-2xl)/1 var(--f-label); }
.edit-head h1:focus { outline: none; }
.edit-head__meta { font-size: var(--fs-sm); color: var(--c-steel); }
.edit-head .actions { margin-left: auto; }
.cls--set { background: var(--c-raised); color: var(--c-ink); border: var(--line) dashed var(--c-steel); }

.fset { background: var(--c-raised); border: var(--line) solid var(--c-hairline); border-radius: var(--r-2); box-shadow: var(--sh-1); scroll-margin-top: calc(var(--topbar-h) + var(--s-4)); min-width: 0; }
.fset--local { border: var(--line-2) dashed var(--c-link); }
.fset__head { display: flex; align-items: center; gap: var(--s-2) var(--s-3); flex-wrap: wrap; padding: var(--s-3) var(--s-5); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); border-radius: var(--r-2) var(--r-2) 0 0; }
.fset__desc { font-size: var(--fs-sm); color: var(--c-steel); width: 100%; }
.fset__body { padding: var(--s-5); display: flex; flex-direction: column; gap: var(--s-5); }
.fset__end { margin-left: auto; display: inline-flex; gap: var(--s-2); align-items: center; flex-wrap: wrap; }
.fgrid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-5); }
.fgrid .span-2 { grid-column: 1 / -1; }
.field { display: flex; flex-direction: column; gap: var(--s-1); min-width: 0; border: 0; padding: 0; margin: 0; scroll-margin-top: calc(var(--topbar-h) + var(--s-6)); }
.field > legend { padding: 0; margin-bottom: var(--s-1); float: left; width: 100%; }
.field > legend + * { clear: both; }
.field.is-local { border-left: var(--line-2) dashed var(--c-link); padding-left: var(--s-3); }
.flabel { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; }
.req { color: var(--c-red); font-family: var(--f-body); font-weight: 700; }
.input { min-width: 0; }
.input.mono { font-family: var(--f-mono); font-size: var(--fs-mono); }
.input[readonly] { background: var(--c-panel); color: var(--c-steel); }
.input[aria-invalid="true"], .textarea[aria-invalid="true"] { border-color: var(--c-red); box-shadow: inset var(--line-3) 0 0 var(--c-red); }
.input[aria-invalid="true"]:focus, .textarea[aria-invalid="true"]:focus { box-shadow: inset var(--line-3) 0 0 var(--c-red), 0 0 0 var(--line) var(--c-focus), var(--ring); }
.ferror { display: flex; align-items: flex-start; gap: var(--s-1); color: var(--c-red); font-size: var(--fs-sm); font-weight: 600; }
.ferror .ico { margin-top: var(--s-0); }
.ferror a { color: inherit; }
.counter { margin-left: auto; font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); text-transform: none; letter-spacing: 0; }
.counter.is-over { color: var(--c-red); font-weight: 500; }
.affix { display: flex; min-width: 0; }
.affix .input { border-top-right-radius: 0; border-bottom-right-radius: 0; }
.affix__end { display: flex; align-items: center; padding: 0 var(--s-3); border: var(--line) solid var(--c-steel); border-left: 0; border-radius: 0 var(--r-1) var(--r-1) 0; background: var(--c-panel); color: var(--c-steel); font-size: var(--fs-sm); white-space: nowrap; }
.affix .btn { border-radius: 0 var(--r-1) var(--r-1) 0; border-left: 0; height: auto; }
.check { display: flex; align-items: flex-start; gap: var(--s-2); font-size: var(--fs-md); }
.check input { width: var(--icon-sm); height: var(--icon-sm); margin: var(--s-0) 0 0; accent-color: var(--c-link); flex: none; }
.check small { display: block; color: var(--c-steel); font-size: var(--fs-sm); }
.radios { display: flex; gap: var(--s-4); flex-wrap: wrap; min-height: var(--control-h); align-items: center; }

/* Marks next to a label */
.edited, .todo {
  display: inline-flex; align-items: center; gap: var(--s-1);
  font: 600 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink);
}
.edited::before { content: ""; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
.todo { color: var(--c-steel); }
.todo::before { content: ""; width: var(--s-2); height: var(--s-2); border: var(--line) dashed var(--c-steel); }

/* Class plates: the letter and its review cycle */
.classpick { display: flex; gap: var(--s-2); flex-wrap: wrap; }
.classpick label { position: relative; display: block; }
.classpick input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
.classpick span {
  display: grid; place-items: center; align-content: center; gap: var(--s-1);
  width: var(--classplate); height: var(--classplate);
  border: var(--line) solid var(--c-steel); border-radius: var(--r-1);
  font: 700 var(--fs-2xl)/0.8 var(--f-label); color: var(--c-ink); background: var(--c-raised);
}
.classpick small { font: 400 var(--fs-3xs)/1 var(--f-mono); color: var(--c-steel); }
.classpick label:hover span { border-color: var(--c-ink); }
.classpick input:checked + span { background: var(--c-block); color: var(--c-on-block); border-color: var(--c-block); }
.classpick input:checked + span small { color: var(--c-on-block-dim); }
.classpick input:focus-visible + span { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
.classpick input:disabled + span { opacity: 0.6; }
.classpick--sm span { width: var(--cls-md); height: var(--cls-md); font-size: var(--fs-xl); }

/* Rich text editor (Tiptap in the app) */
.rtx { border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); }
.rtx:hover { border-color: var(--c-ink); }
.rtx:focus-within { border-color: var(--c-focus); box-shadow: 0 0 0 var(--line) var(--c-focus), var(--ring); }
.rtx__bar { display: flex; gap: var(--s-0); padding: var(--s-1); border-bottom: var(--line) solid var(--c-hairline); background: var(--c-panel); flex-wrap: wrap; border-radius: var(--r-1) var(--r-1) 0 0; }
.rtx__btn { display: grid; place-items: center; width: var(--control-h-sm); height: var(--control-h-sm); border: 0; border-radius: var(--r-1); background: transparent; color: var(--c-ink); }
.rtx__btn:hover { background: var(--c-row-hover); }
.rtx__btn:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
.rtx__sep { width: var(--line); background: var(--c-hairline); margin: var(--s-1); }
.rtx__area { padding: var(--s-3); min-height: calc(var(--control-h) * 3); display: flex; flex-direction: column; gap: var(--s-2); font-size: var(--fs-md); }
.rtx__area:focus { outline: var(--line-2) solid transparent; }
.rtx__area:empty::before { content: attr(data-placeholder); color: var(--c-steel); }

/* Contacts */
.contacts { display: flex; flex-direction: column; gap: var(--s-2); }
.contact { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-3); align-items: center; padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); }
.contact__name { font-weight: 600; font-size: var(--fs-md); }
.contact__meta { font-size: var(--fs-sm); color: var(--c-steel); overflow-wrap: anywhere; }
.contact .avatar { width: var(--cls-md); height: var(--cls-md); }
.contact.is-new { border-style: dashed; border-color: var(--c-go); background: var(--c-go-soft); }

/* Editable server table */
.etable { width: 100%; border-collapse: collapse; }
.etable th { text-align: left; padding: 0 var(--s-2) var(--s-2) 0; font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); white-space: nowrap; }
.etable td { padding: 0 var(--s-2) var(--s-2) 0; vertical-align: top; }
.etable td:last-child, .etable th:last-child { padding-right: 0; }
.etable .input { height: var(--control-h-sm); padding: 0 var(--s-2); }
.etable .input.mono { font-size: var(--fs-mono-sm); }
.etable .select select { height: var(--control-h-sm); font-size: var(--fs-sm); }
.etable .ferror { margin-top: var(--s-1); font-size: var(--fs-xs); }
.etable .col-env { width: 15%; }
.etable .col-host { width: 27%; }
.etable .col-ip { width: 15%; }
.etable .col-act { width: var(--control-h-sm); }
.etable tr { scroll-margin-top: calc(var(--topbar-h) + var(--s-6)); }

/* Certificate and secret editors */
.cardfield { border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); min-width: 0; scroll-margin-top: calc(var(--topbar-h) + var(--s-6)); }
.cardfield__head { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; padding: var(--s-2) var(--s-3); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); border-radius: var(--r-1) var(--r-1) 0 0; }
.cardfield__body { padding: var(--s-4); }
.cardfield__end { margin-left: auto; display: inline-flex; gap: var(--s-2); align-items: center; flex-wrap: wrap; }
.cardfield.is-failed { border-color: var(--c-red); box-shadow: inset var(--line-3) 0 0 var(--c-red); }
.vstate { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; }
.vstate__note { font-size: var(--fs-sm); color: var(--c-steel); }
.vfail { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-3); padding: var(--s-3) var(--s-4); margin-bottom: var(--s-3); border: var(--line) solid var(--c-red); border-left-width: var(--s-1); border-radius: var(--r-1); background: var(--c-red-soft); font-size: var(--fs-sm); }
.vfail > app-icon .ico { color: var(--c-red); grid-row: 1 / span 3; margin-top: var(--s-0); }
.vfail strong { font-size: var(--fs-md); }
.vfail .actions { margin-top: var(--s-2); }
.vok { display: flex; align-items: center; gap: var(--s-2); padding: var(--s-2) var(--s-3); margin-bottom: var(--s-3); border: var(--line) solid var(--c-go); border-radius: var(--r-1); background: var(--c-go-soft); font-size: var(--fs-sm); font-weight: 600; }
.vok .ico { color: var(--c-go); }

.emptybox { display: flex; align-items: center; justify-content: space-between; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-3) var(--s-4); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); color: var(--c-steel); font-size: var(--fs-sm); }
.subfield { display: flex; flex-direction: column; gap: var(--s-3); }
.subfield__k { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; }

.addfield {
  display: flex; align-items: center; justify-content: center; gap: var(--s-2); width: 100%;
  padding: var(--s-3); border: var(--line) dashed var(--c-steel); border-radius: var(--r-2);
  background: transparent; color: var(--c-link); font-weight: 600; font-size: var(--fs-md);
}
.addfield:hover { border-color: var(--c-link); background: var(--c-link-soft); }

/* Save bar */
.savebar {
  position: sticky; bottom: var(--s-3); z-index: 12;
  display: flex; align-items: center; gap: var(--s-3); flex-wrap: wrap;
  padding: var(--s-3) var(--s-4); background: var(--c-raised);
  border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-pop);
}
.savebar__status { display: flex; align-items: center; gap: var(--s-2) var(--s-3); flex-wrap: wrap; font-size: var(--fs-md); min-width: 0; }
.dirty { display: inline-flex; align-items: center; gap: var(--s-2); font-weight: 600; }
.dirty::before { content: ""; width: var(--s-3); height: var(--s-3); flex: none; background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
.clean { display: inline-flex; align-items: center; gap: var(--s-2); color: var(--c-steel); }
.clean::before { content: ""; width: var(--s-3); height: var(--s-3); flex: none; background: var(--c-hairline); border: var(--line) solid var(--c-hairline-strong); }
.errcount { display: inline-flex; align-items: center; gap: var(--s-1); color: var(--c-red); font-weight: 600; font-size: var(--fs-sm); }
.savebar .actions { margin-left: auto; }

/* Section outline with counts */
.outline { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); }
.outline ol > li > a { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-2); align-items: center; padding: var(--s-2) var(--s-4); color: var(--c-ink); text-decoration: none; font-size: var(--fs-sm); border-bottom: var(--line) solid var(--c-hairline); }
.outline ol > li:last-child > a { border-bottom: 0; }
.outline ol > li > a:hover { background: var(--c-row-hover); }
.outline ol > li > a:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
.outline .rsec__no { width: var(--s-5); }
.outline__local { color: var(--c-link); }
.st { display: inline-flex; align-items: center; gap: var(--s-1); font-size: var(--fs-xs); font-weight: 600; white-space: nowrap; }
.st--ok { color: var(--c-go); }
.st--err { color: var(--c-red); }
.st--edit { color: var(--c-ink); }
.st--edit::before { content: ""; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
.st--todo { color: var(--c-steel); }
.st--todo::before { content: ""; width: var(--s-2); height: var(--s-2); border: var(--line) dashed var(--c-steel); }
.panel { background: var(--c-raised); border: var(--line) solid var(--c-hairline); border-radius: var(--r-2); box-shadow: var(--sh-1); min-width: 0; }
.panel__head { display: flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-3) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); border-radius: var(--r-2) var(--r-2) 0 0; }
.panel__title { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.panel__foot { display: flex; align-items: center; justify-content: space-between; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-2) var(--s-4); border-top: var(--line) solid var(--c-hairline); background: var(--c-panel); color: var(--c-steel); font-size: var(--fs-sm); border-radius: 0 0 var(--r-2) var(--r-2); }

/* The unsaved-changes indicator in the edit header, and its list */
.dirtychip {
  display: inline-flex; align-items: center; gap: var(--s-2); height: var(--control-h-sm); padding: 0 var(--s-2);
  border: var(--line) solid transparent; border-radius: var(--r-1); background: transparent; color: var(--c-ink);
  font-size: var(--fs-sm); font-weight: 600;
}
.dirtychip::before { content: ""; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
.dirtychip .ico { color: var(--c-steel); transition: transform var(--dur) var(--ease); }
.dirtychip[aria-expanded="true"] .ico { transform: rotate(180deg); }
.dirtychip:hover { border-color: var(--c-steel); }
.changes { width: 100%; display: flex; flex-direction: column; border-top: var(--line) solid var(--c-hairline); padding-top: var(--s-2); }
.changes li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-2); align-items: baseline; padding: var(--s-1) 0; font-size: var(--fs-sm); }
.changes li::before { content: ""; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
.changes .was { color: var(--c-steel); }
.chgpath { font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }

/* Danger button: used only where work is thrown away */
.btn--danger { color: var(--c-red); border-color: var(--c-red); }
.btn--danger:hover { color: var(--c-red); border-color: var(--c-red); background: var(--c-red-soft); }

/* Busy */
/* Busy: three lamps that light in turn (static when motion is reduced) */
.spin { display: inline-flex; gap: var(--s-0); flex: none; }
.spin i { width: var(--lamp); height: var(--lamp); background: currentColor; opacity: 0.3; animation: lamp 0.9s var(--ease) infinite; }
.spin i:nth-child(2) { animation-delay: 0.15s; }
.spin i:nth-child(3) { animation-delay: 0.3s; }
@keyframes lamp { 0%, 60%, 100% { opacity: 0.3; } 30% { opacity: 1; } }
@media (prefers-reduced-motion: reduce) { .spin i { opacity: 1; } }
.btn--primary[aria-disabled="true"] { opacity: 0.85; }
fieldset.plain { border: 0; padding: 0; margin: 0; min-width: 0; display: flex; flex-direction: column; gap: var(--s-5); }
fieldset.plain:disabled .input, fieldset.plain:disabled .tplcard, fieldset.plain:disabled .classpick span, fieldset.plain:disabled .tree__opt { opacity: 0.7; }

/* =====================================================================
   NOTICE PLATES
   One banner shape for everything 2b has to say about a record: a key
   block on the left that says what kind of notice it is, the message,
   and its actions. The archived banner from 2a is the model.
   ===================================================================== */
.notice {
  display: grid; grid-template-columns: auto minmax(0, 1fr) auto; align-items: stretch;
  border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2);
  background: var(--c-raised); box-shadow: var(--sh-1); overflow: hidden;
}
.notice__k {
  display: flex; flex-direction: column; align-items: center; justify-content: center; gap: var(--s-1);
  min-width: var(--plate-block); padding: var(--s-3) var(--s-4); text-align: center;
  border-right: var(--line-2) solid var(--c-plate-edge);
  background: var(--c-block); color: var(--c-on-block);
}
.notice__big { font: 700 var(--fs-notice)/0.85 var(--f-label); font-variant-numeric: tabular-nums; letter-spacing: 0.01em; }
.notice__big small { font-size: var(--fs-xl); }
.notice__small { font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
.notice__txt { padding: var(--s-3) var(--s-4); display: flex; flex-direction: column; gap: var(--s-1); font-size: var(--fs-md); min-width: 0; }
.notice__txt h2 { font: 600 var(--fs-base)/1.35 var(--f-body); }
.notice__txt h2:focus { outline: none; }
.notice__txt p { color: var(--c-steel); font-size: var(--fs-sm); max-width: var(--prose-w); }
.notice__act { display: flex; align-items: center; justify-content: flex-end; gap: var(--s-2); flex-wrap: wrap; padding: var(--s-3) var(--s-4); }
.notice--err .notice__k { background: var(--c-red); color: var(--c-on-red); }
.notice--warn .notice__k { background: var(--c-amber); color: var(--c-on-amber); }
.notice--go .notice__k { background: var(--c-go); color: var(--c-on-go); }
.notice--new .notice__k { background: var(--c-panel); color: var(--c-ink); }
.notice__slot {
  display: grid; place-items: center; width: var(--spine-w); height: var(--spine-w);
  border: var(--line-2) dashed var(--c-steel); border-radius: var(--r-1); background: var(--c-raised);
  font: 700 var(--fs-lg)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-ink);
}
.notice__who {
  display: grid; place-items: center; width: var(--spine-w); height: var(--spine-w);
  background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1);
  font: 700 var(--fs-spine)/1 var(--f-label); letter-spacing: var(--tracking-label);
}
.notice__rev { display: inline-flex; align-items: center; gap: var(--s-1); }
.notice__rev .old { color: var(--c-on-block-dim); font-size: var(--fs-2xl); }
.notice__rev .ico { width: var(--icon-md); height: var(--icon-md); color: var(--c-on-block-dim); }
.notice--go .notice__rev .old, .notice--go .notice__rev .ico { color: var(--c-on-go); opacity: 0.8; }

/* Path-linked lists inside notices (errors, moved values) */
.plist { display: flex; flex-direction: column; margin-top: var(--s-1); border-top: var(--line) solid var(--c-hairline); }
.plist li { display: grid; grid-template-columns: minmax(0, var(--plist-k)) minmax(0, 1fr); gap: var(--s-1) var(--s-3); align-items: baseline; padding: var(--s-2) 0; border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-md); }
.plist li:last-child { border-bottom: 0; }
.plist a { font-weight: 600; }
.plist .msg { color: var(--c-ink); }
.plist--err .msg { color: var(--c-red); font-weight: 600; }
.plist .val { font-family: var(--f-mono); font-size: var(--fs-mono); }
.notice__txt .note { color: var(--c-steel); font-size: var(--fs-sm); }

/* =====================================================================
   DIALOGS (2b additions)
   ===================================================================== */
.modal .field { gap: var(--s-1); }
.modal__lede { font-size: var(--fs-md); }
.dlg-err { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-red); border-left-width: var(--s-1); border-radius: var(--r-1); background: var(--c-red-soft); font-size: var(--fs-sm); }
.dlg-err .ico { color: var(--c-red); margin-top: var(--s-0); }

/* Template cards: radio plates with the sections the template adds */
.tplpick { display: grid; grid-template-columns: repeat(auto-fit, minmax(var(--tplcard-min), 1fr)); gap: var(--s-2); border: 0; padding: 0; margin: 0; min-width: 0; }
.tplpick > legend { padding: 0; margin-bottom: var(--s-2); float: left; width: 100%; grid-column: 1 / -1; }
.tplcard {
  position: relative; display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-1) var(--s-3); align-items: start;
  padding: var(--s-3); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer;
}
.tplcard input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
.tplcard:hover { border-color: var(--c-ink); }
.tplcard__code { display: grid; place-items: center; width: calc(var(--cls-md) + var(--s-2)); height: var(--cls-md); background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1); font: 700 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); }
.tplcard__name { display: block; font-weight: 600; font-size: var(--fs-md); line-height: 1.3; }
.tplcard__ver { font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); margin-left: var(--s-1); }
.tplcard__desc { display: block; font-size: var(--fs-sm); color: var(--c-steel); line-height: 1.4; margin-top: var(--s-0); }
.tplcard__adds { grid-column: 2 / -1; display: flex; flex-wrap: wrap; gap: var(--s-1); align-items: center; font-size: var(--fs-xs); color: var(--c-steel); }
.tplcard__lamp { width: var(--lamp); height: var(--lamp); margin-top: var(--s-2); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); }
.tplcard:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); background: var(--c-link-soft); }
.tplcard:has(input:checked) .tplcard__lamp { background: var(--c-amber); border-color: var(--c-amber-line); }
.tplcard:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
.sectag { display: inline-flex; align-items: center; padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); color: var(--c-ink); font: 600 var(--fs-2xs)/1.5 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.tplpick--3 .tplcard { grid-template-columns: auto minmax(0, 1fr) auto; }

.dlg-row { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-5); align-items: start; }

/* Placement tree: where the new component goes */
.tree { display: flex; flex-direction: column; border: 0; padding: 0; margin: 0; min-width: 0; }
.tree > legend { padding: 0; margin-bottom: var(--s-2); float: left; width: 100%; }
.tree__opt { position: relative; display: flex; align-items: center; gap: var(--s-2); min-height: var(--control-h); padding: var(--s-1) var(--s-3); border: var(--line) solid transparent; border-radius: var(--r-1); cursor: pointer; font-size: var(--fs-md); }
.tree__opt input { width: var(--icon-sm); height: var(--icon-sm); margin: 0; accent-color: var(--c-link); flex: none; }
.tree__opt:hover { background: var(--c-row-hover); }
.tree__opt:has(input:checked) { border-color: var(--c-link); background: var(--c-link-soft); }
.tree__opt .cls { width: var(--icon-md); height: var(--icon-md); font-size: var(--fs-sm); }
.tree__opt .kind { margin-left: auto; }
.tree__opt--child { margin-left: var(--tree-indent); }
.tree__opt--child::before { content: ""; position: absolute; left: calc(var(--s-3) + var(--icon-sm) / 2 - var(--tree-indent)); top: 0; bottom: 50%; width: calc(var(--tree-indent) - var(--icon-sm) / 2 + var(--s-1)); border-left: var(--line) solid var(--c-steel); border-bottom: var(--line) solid var(--c-steel); }
.tree__opt--child:not(:last-of-type)::after { content: ""; position: absolute; left: calc(var(--s-3) + var(--icon-sm) / 2 - var(--tree-indent)); top: 50%; bottom: 0; border-left: var(--line) solid var(--c-steel); }
.tree__new { display: inline-flex; align-items: center; gap: var(--s-1); padding: 0 var(--s-1); border: var(--line) dashed var(--c-link); border-radius: var(--r-1); color: var(--c-link); background: var(--c-raised); font: 600 var(--fs-2xs)/1.6 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }

/* =====================================================================
   CONFLICT REVIEW: theirs beside yours, one choice per field
   ===================================================================== */
.review { display: flex; flex-direction: column; gap: var(--s-5); max-width: var(--review-max); width: 100%; }
.review-head { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4); align-items: center; padding: var(--s-4); background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); }
.review-head h1 { font: 700 var(--fs-2xl)/1.05 var(--f-label); }
.review-head h1:focus { outline: none; }
.review-head p { color: var(--c-steel); font-size: var(--fs-md); margin-top: var(--s-1); max-width: var(--prose-w); }
.review-head p strong { color: var(--c-ink); }
.keyline { display: flex; flex-wrap: wrap; gap: var(--s-2) var(--s-5); margin-top: var(--s-3); font-size: var(--fs-sm); }
.keyline > span { display: inline-flex; align-items: center; gap: var(--s-2); }
.cmpk { display: inline-flex; align-items: center; padding: var(--s-0) var(--s-2); border-radius: var(--r-1); font: 700 var(--fs-3xs)/1.4 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; background: var(--c-block); color: var(--c-on-block); }
.cmpk--yours { background: var(--c-raised); color: var(--c-ink); border: var(--line) solid var(--c-plate-edge); }

.cmpgroup { background: var(--c-raised); border: var(--line) solid var(--c-hairline); border-radius: var(--r-2); box-shadow: var(--sh-1); }
.cmpgroup--decide { border: var(--line-2) solid var(--c-plate-edge); }
.cmpgroup__head { display: flex; align-items: center; gap: var(--s-2) var(--s-3); flex-wrap: wrap; padding: var(--s-3) var(--s-5); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); border-radius: var(--r-2) var(--r-2) 0 0; }
.cmpgroup__head h2 { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.cmpgroup__head p { width: 100%; font-size: var(--fs-sm); color: var(--c-steel); }
.cmpgroup__end { margin-left: auto; font-size: var(--fs-sm); font-weight: 600; display: inline-flex; align-items: center; gap: var(--s-2); }
.cmp { border: 0; margin: 0; padding: var(--s-4) var(--s-5); border-bottom: var(--line) solid var(--c-hairline); min-width: 0; scroll-margin-top: calc(var(--topbar-h) + var(--s-4)); }
.cmp:last-child { border-bottom: 0; }
.cmp > legend { float: left; width: 100%; padding: 0; margin-bottom: var(--s-3); display: flex; align-items: baseline; gap: var(--s-1) var(--s-3); flex-wrap: wrap; }
.cmp > legend + * { clear: both; }
.cmp__field { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.cmp__where { font-size: var(--fs-sm); color: var(--c-steel); }
.cmp__opts { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-3); }
.cmp__opt {
  position: relative; display: flex; flex-direction: column; min-width: 0;
  border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer;
  transition: border-color var(--dur) var(--ease), box-shadow var(--dur) var(--ease);
}
.cmp__opt input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
.cmp__opt:hover { border-color: var(--c-ink); }
.cmp__head { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; padding: var(--s-2) var(--s-3); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); border-radius: var(--r-1) var(--r-1) 0 0; font-size: var(--fs-sm); color: var(--c-steel); }
.cmp__val { flex: 1; display: block; padding: var(--s-3); font-size: var(--fs-md); overflow-wrap: anywhere; }
.cmp__val > span { display: block; }
.cmp__val > span + span { margin-top: var(--s-2); }
.cmp__val > .cmprow { display: grid; }
.cmp__val > .cmprow + .cmprow { margin-top: var(--s-1); }
.cmp__val .mono { font-size: var(--fs-mono); }
.cmp__val .muted { font-style: italic; }
.cmp__foot { display: flex; align-items: center; gap: var(--s-2); padding: var(--s-2) var(--s-3); border-top: var(--line) solid var(--c-hairline); font-size: var(--fs-md); font-weight: 600; color: var(--c-link); }
.cmp__lamp { width: var(--lamp); height: var(--lamp); flex: none; border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); }
.cmp__state { visibility: hidden; margin-left: auto; font: 600 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
.cmp__opt:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); }
.cmp__opt:has(input:checked) .cmp__head { background: var(--c-block); color: var(--c-on-block); border-bottom-color: var(--c-block); }
.cmp__opt:has(input:checked) .cmp__head .cmpk { background: var(--c-raised); color: var(--c-ink); }
.cmp__opt:has(input:checked) .cmp__foot { color: var(--c-ink); background: var(--c-link-soft); }
.cmp__opt:has(input:checked) .cmp__lamp { background: var(--c-amber); border-color: var(--c-amber-line); }
.cmp__opt:has(input:checked) .cmp__state { visibility: visible; color: var(--c-ink); }
.cmp__opt:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--line-2); }
.cmp__opts:has(input:checked) .cmp__opt:not(:has(input:checked)) .cmp__val { color: var(--c-steel); }
.cmp.is-missing .cmp__opt { border-color: var(--c-red); }
.cmp__err { margin-top: var(--s-2); }
.diff { background: var(--c-mark-bg); color: var(--c-mark-ink); box-shadow: inset 0 calc(-1 * var(--line-2)) 0 var(--c-amber); padding: 0 var(--s-0); border-radius: var(--r-1); }
.cmp__opts:has(input:checked) .cmp__opt:not(:has(input:checked)) .diff { background: transparent; color: inherit; box-shadow: inset 0 calc(-1 * var(--line)) 0 var(--c-steel); }
.cmprow { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-2); align-items: baseline; }
.cmprow .avatar { width: var(--icon-md); height: var(--icon-md); font-size: var(--fs-2xs); }
.addmark { font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-go); border: var(--line) solid var(--c-go); border-radius: var(--r-1); padding: var(--s-0) var(--s-1); background: var(--c-go-soft); }

/* =====================================================================
   TEMPLATE UPDATE: a change notice, v1 to v2
   ===================================================================== */
.ecn { background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); overflow: hidden; }
.ecn__body { display: grid; grid-template-columns: var(--plate-block) minmax(0, 1fr); }
.ecn__rev { display: flex; flex-direction: column; justify-content: space-between; gap: var(--s-2); padding: var(--s-3); background: var(--c-block); color: var(--c-on-block); border-right: var(--line-2) solid var(--c-plate-edge); }
.ecn__rev-k { font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-on-block-dim); }
.ecn__vers { display: grid; grid-template-columns: auto auto auto; align-items: center; justify-content: center; gap: var(--s-1); }
.ecn__v { font: 700 var(--fs-plate)/0.82 var(--f-label); text-align: center; }
.ecn__v--old { color: var(--c-on-block-dim); font-size: var(--fs-plate-sm); }
.ecn__vers .ico { width: var(--icon-md); height: var(--icon-md); color: var(--c-on-block-dim); }
.ecn__main { min-width: 0; display: flex; flex-direction: column; }
.ecn__title { padding: var(--s-4) var(--s-5); border-bottom: var(--line) solid var(--c-hairline); display: flex; flex-direction: column; gap: var(--s-2); }
.ecn__title h1 { font: 700 var(--fs-3xl)/0.95 var(--f-label); letter-spacing: 0.005em; }
.ecn__title h1:focus { outline: none; }
.ecn__title p { max-width: var(--prose-w); }
.ecn__grid { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: var(--line); background: var(--c-hairline); margin: 0; flex: 1; }
.ecn__grid .cell dd { font: 700 var(--fs-xl)/1.1 var(--f-label); }
.ecn__grid .cell dd small { font: 400 var(--fs-sm)/1.3 var(--f-body); color: var(--c-steel); display: block; }

.chg { width: 100%; border-collapse: collapse; table-layout: fixed; font-size: var(--fs-md); }
.chg col.c-mark { width: var(--col-mark); }
.chg col.c-field { width: var(--col-chg-field); }
.chg thead th { text-align: left; padding: var(--s-2) var(--s-4); font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
.chg thead th:first-child { padding: var(--s-2) 0; }
.chg tbody td, .chg tbody th { padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); vertical-align: top; text-align: left; font-weight: 400; }
.chg tbody tr:last-child > * { border-bottom: 0; }
.chg .mk { padding: var(--s-3) 0 !important; text-align: center; border-right: var(--line) solid var(--c-hairline); }
.mkblk { display: inline-grid; place-items: center; width: var(--icon-md); height: var(--icon-md); border-radius: var(--r-1); font: 700 var(--fs-md)/1 var(--f-mono); }
.mk--add .mkblk { background: var(--c-go-soft); color: var(--c-go); border: var(--line) solid var(--c-go); }
.mk--del .mkblk { background: var(--c-red-soft); color: var(--c-red); border: var(--line) solid var(--c-red); }
.mk--chg .mkblk { background: var(--c-amber-soft); color: var(--c-ink); border: var(--line) solid var(--c-amber-line); }
.chg__name { display: block; font-weight: 600; }
.chg__meta { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-2); align-items: center; margin-top: var(--s-1); font-size: var(--fs-sm); color: var(--c-steel); }
.tcode { display: inline-flex; align-items: center; padding: 0 var(--s-1); border-radius: var(--r-1); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-label); }
.attrs { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-3); margin: var(--s-2) 0 0; font-size: var(--fs-sm); }
.attrs dt { padding-top: var(--s-0); }
.attrs dd { margin: 0; display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-2); align-items: baseline; }
.attrs del { color: var(--c-steel); text-decoration-thickness: var(--line); }
.attrs ins { text-decoration: none; font-weight: 600; color: var(--c-ink); }
.attrs .ico { color: var(--c-steel); align-self: center; }
.effect { display: flex; flex-direction: column; gap: var(--s-1); }
.effect strong { font-weight: 600; }
.effect .val { display: inline-block; font: 400 var(--fs-mono)/1.5 var(--f-mono); background: var(--c-code-bg); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); padding: 0 var(--s-1); overflow-wrap: anywhere; }
.effect__k { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.effect__k--keep { color: var(--c-go); }
.effect__k--move { color: var(--c-link); }
.effect__k--fill { color: var(--c-steel); }
.effect__k--fix { color: var(--c-red); }
.lossless { display: flex; gap: var(--s-3); align-items: flex-start; padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-go); border-left-width: var(--s-1); border-radius: var(--r-1); background: var(--c-go-soft); font-size: var(--fs-sm); }
.lossless .ico { color: var(--c-go); margin-top: var(--s-0); }
.lossless strong { display: block; font-size: var(--fs-md); }

/* =====================================================================
   ARCHIVE AND RESTORE: the manifest of what moves together
   ===================================================================== */
.manifest { border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); overflow: hidden; background: var(--c-raised); }
.manifest__strip { display: flex; justify-content: space-between; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-1) var(--s-3); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); font: 600 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.manifest ol > li { display: grid; grid-template-columns: var(--spine-w-sm) minmax(0, 1fr) auto; align-items: stretch; border-bottom: var(--line) solid var(--c-hairline); }
.manifest ol > li:last-child { border-bottom: 0; }
.mf__spine { display: grid; place-items: center; background: var(--c-rail); color: var(--c-rail-ink-strong); border-right: var(--line-2) solid var(--c-plate-edge); font: 700 var(--fs-xl)/1 var(--f-label); }
.mf__spine.hatch { background-color: var(--c-raised); background-image: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line-2), transparent var(--line-2) var(--hatch)); color: var(--c-ink); }
.mf__spine--child { background: var(--c-panel); color: var(--c-steel); font: 400 var(--fs-md)/1 var(--f-mono); }
.mf__name { padding: var(--s-2) var(--s-3); min-width: 0; }
.mf__name strong { display: block; font-weight: 600; }
.mf__name span { font-size: var(--fs-sm); color: var(--c-steel); }
.mf__kind { display: flex; align-items: center; padding: var(--s-2) var(--s-3); }
.mf--child .mf__name { padding-left: var(--s-5); position: relative; }
.mf--child .mf__name::before { content: ""; position: absolute; left: var(--s-2); top: 0; bottom: 50%; width: var(--s-2); border-left: var(--line) solid var(--c-hairline-strong); border-bottom: var(--line) solid var(--c-hairline-strong); }
.keepchange { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--line); background: var(--c-hairline); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); margin: 0; overflow: hidden; }
.keepchange > div { background: var(--c-panel); padding: var(--s-3); }
.keepchange dt { display: flex; align-items: center; gap: var(--s-1); margin-bottom: var(--s-2); }
.keepchange dd { margin: 0; }
.keepchange ul { display: flex; flex-direction: column; gap: var(--s-1); font-size: var(--fs-sm); }
.keepchange li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-2); align-items: baseline; }
.keepchange li::before { content: ""; width: var(--s-1); height: var(--s-1); background: var(--c-steel); transform: translateY(calc(-1 * var(--s-0))); }
.callout--warn > app-icon .ico { color: var(--c-ink); }
.callout--go { border-color: var(--c-go); background: var(--c-go-soft); }
.callout--go > app-icon .ico { color: var(--c-go); }

/* =====================================================================
   2b RESPONSIVE
   ===================================================================== */
@media (max-width: 1100px) {
  .edit { grid-template-columns: minmax(0, 1fr); }
  .outline { display: none; }
}
@media (max-width: 900px) {
  .fset, .field, .cardfield, .cmp, .etable tr { scroll-margin-top: var(--s-4); }
  .ecn__grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
@media (max-width: 760px) {
  .notice { grid-template-columns: auto minmax(0, 1fr); }
  .notice__act { grid-column: 1 / -1; justify-content: flex-start; border-top: var(--line) solid var(--c-hairline); }
  .notice__k { min-width: 0; padding: var(--s-3); }
  .cmp__opts { grid-template-columns: minmax(0, 1fr); }
  .plist li { grid-template-columns: minmax(0, 1fr); }
  .dlg-row { grid-template-columns: minmax(0, 1fr); }
}
@media (max-width: 700px) {
  .fgrid { grid-template-columns: minmax(0, 1fr); }
  .fset__body { padding: var(--s-4); }
  .fset__head { padding: var(--s-3) var(--s-4); }
  .savebar { bottom: 0; border-radius: 0; margin: 0 calc(-1 * var(--s-4)); }
  .savebar .actions { margin-left: 0; width: 100%; }
  .savebar .actions .btn { flex: 1; }
  .edit-head .actions { margin-left: 0; }
  .etable thead { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  .etable, .etable tbody, .etable tr, .etable td { display: block; width: 100%; }
  .etable tr { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: var(--s-2); padding: var(--s-3) 0; border-bottom: var(--line) solid var(--c-hairline); }
  .etable td { padding: 0; }
  .etable td.col-host, .etable td.col-role, .etable td.col-url { grid-column: 1 / -1; width: auto; }
  .etable td.col-act { grid-column: 1 / -1; width: auto; }
  .etable td[data-label]::before { content: attr(data-label); display: block; margin-bottom: var(--s-1); font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
  .cmp, .cmpgroup__head { padding: var(--s-3) var(--s-4); }
  .chg, .chg tbody { display: block; }
  .chg colgroup, .chg thead { display: none; }
  .chg tbody tr { display: grid; grid-template-columns: var(--col-mark) minmax(0, 1fr); border-bottom: var(--line) solid var(--c-hairline); }
  .chg tbody tr:last-child { border-bottom: 0; }
  .chg tbody tr > * { display: block; border-bottom: 0 !important; }
  .chg .mk { grid-row: 1 / span 2; }
  .chg tbody td.chg__eff { grid-column: 2; padding-top: 0; }
  .ecn__body { grid-template-columns: minmax(0, 1fr); }
  .ecn__rev { flex-direction: row; align-items: center; border-right: 0; border-bottom: var(--line-2) solid var(--c-plate-edge); padding: var(--s-2) var(--s-4); }
  .ecn__v { font-size: var(--fs-3xl); }
  .ecn__v--old { font-size: var(--fs-2xl); }
  .ecn__title { padding: var(--s-3) var(--s-4); }
  .ecn__title h1 { font-size: var(--fs-2xl); }
  .keepchange { grid-template-columns: minmax(0, 1fr); }
  .review-head { grid-template-columns: minmax(0, 1fr); padding: var(--s-3) var(--s-4); }
  .contact { grid-template-columns: minmax(0, 1fr) auto; }
  .contact .avatar { display: none; }
}
@media (max-width: 520px) {
  .notice { grid-template-columns: minmax(0, 1fr); }
  .notice__k { flex-direction: row; justify-content: flex-start; gap: var(--s-3); padding: var(--s-2) var(--s-3); border-right: 0; border-bottom: var(--line-2) solid var(--c-plate-edge); }
  .notice__act { grid-column: 1; }
  .notice__big { font-size: var(--fs-2xl); }
  .notice__ico { width: var(--icon-md); height: var(--icon-md); }
  .notice__slot, .notice__who { width: var(--cls-md); height: var(--cls-md); font-size: var(--fs-lg); }
  .notice__slot { font-size: var(--fs-2xs); }
  .notice__txt { padding: var(--s-3); }
  .notice__act .btn { flex: 1 1 auto; }
  .modal__foot .help { width: 100%; }
  .modal__foot .btn { flex: 1 1 auto; }
  .modal__body { padding: var(--s-4); }
  .modal__head { padding: var(--s-3) var(--s-4); }
  .modal__foot { padding: var(--s-3) var(--s-4); }
  .manifest ol > li { grid-template-columns: var(--spine-w-sm) minmax(0, 1fr); }
  .mf__kind { grid-column: 2; padding-top: 0; }
  .tree__opt .kind { display: none; }
  .edit-head h1 { font-size: var(--fs-xl); }
}

@media (forced-colors: active) {
  .notice__k, .notice__who, .notice__slot, .tcode, .cmpk, .tplcard__code, .mf__spine, .ecn__rev, .mkblk { border: var(--line) solid; }
  .dirty::before, .edited::before, .st--edit::before, .dirtychip::before, .changes li::before, .keepchange li::before { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; }
  .tplcard:has(input:checked), .cmp__opt:has(input:checked), .tree__opt:has(input:checked) { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
  .tplcard:has(input:checked) .tplcard__lamp, .cmp__opt:has(input:checked) .cmp__lamp { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
  .classpick input:checked + span { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
  .tplcard:has(input:focus-visible), .cmp__opt:has(input:focus-visible), .classpick input:focus-visible + span { outline: var(--line-2) solid CanvasText; outline-offset: var(--line-2); }
  .diff { forced-color-adjust: none; background: Highlight; color: HighlightText; }
  .input[aria-invalid="true"], .cmp.is-missing .cmp__opt, .cardfield.is-failed { border-width: var(--line-2); }
  .spin i { forced-color-adjust: none; background: CanvasText; }
  .mf__spine.hatch { forced-color-adjust: none; background: repeating-linear-gradient(-45deg, GrayText 0 var(--line-2), Canvas var(--line-2) var(--hatch)); color: CanvasText; }
}

/* Small 2b additions */
.notice__ico { width: var(--s-7); height: var(--s-7); }
.rtx__area code, .cmp__val code { font-family: var(--f-mono); font-size: var(--fs-mono-sm); background: var(--c-code-bg); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); padding: 0 var(--s-1); }
.notices { display: flex; flex-direction: column; gap: var(--s-3); }
.notices:empty { display: none; }
.ferror__fix { display: block; margin-top: var(--s-0); font-weight: 400; color: var(--c-ink); }
.arch__txt strong:focus { outline: none; }
```

In `client/src/styles/tokens.css`, replace:

```css
  --col-date: 168px;
}
```

with:

```css
  --col-date: 168px;
}

/* Sub-project 2b sizes, from the 2b samples (docs/design-samples/sub-project-2b/, approved 2026-10-05). Nothing above is
   changed. */
:root {
  --classplate: 56px;
  --fs-notice: 40px;
  --tree-indent: 28px;
  --review-max: 1180px;
  --col-mark: 44px;
  --col-chg-field: 300px;
  --changes-w: 420px;
  --tplcard-min: 220px;
  --plist-k: 300px;
}
```

- [ ] **Step 5: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  373 passed (373)
All files pass linting.
index.html has no inline scripts or event handlers.
```

- [ ] **Step 6: Commit**

```bash
git add client/package-lock.json \
  client/package.json \
  client/src/app/fields/drafts.spec.ts \
  client/src/app/fields/drafts.ts \
  client/src/app/fields/edit-context.ts \
  client/src/app/fields/editors/editor-base.ts \
  client/src/app/fields/editors/testing.ts \
  client/src/app/fields/editors/unknown.ts \
  client/src/app/fields/field-editor.spec.ts \
  client/src/app/fields/field-editor.ts \
  client/src/app/fields/field-type.ts \
  client/src/app/fields/field-types.ts \
  client/src/app/shared/icon.ts \
  client/src/styles.css \
  client/src/styles/edit.css \
  client/src/styles/tokens.css
git commit -m "feat(client): forms foundation: signal forms, drafts, the editor slot in the field-type registry, the 2b styles

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: Editors for text, numbers, dates, checkboxes, links and external references

The plain editors, each with its label and marks, help, and the API's messages under its input (`aria-invalid`, `aria-describedby`), and each shown alone inside a list or a table. `[formField]` binds the inputs to the draft; it doesn't allow `min`, `max` or `maxlength` attributes beside it, so a number's limits are the server's to check. A checkbox stays unset until ticked or cleared (Decision 2). `part-labels.ts` names the parts of object values, for the editors and for the error list.

**Files:**
- Create: `client/src/app/fields/editors/checkbox.ts`, `client/src/app/fields/editors/date.ts`, `client/src/app/fields/editors/external-reference.ts`, `client/src/app/fields/editors/number.ts`, `client/src/app/fields/editors/text.ts`, `client/src/app/fields/editors/url.ts`, `client/src/app/fields/part-labels.ts`
- Modify: `client/src/app/fields/field-types.ts`, `client/src/styles/edit.css`
- Test: `client/src/app/fields/editors/testing.ts`, `client/src/app/fields/editors/plain-editors.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/fields/editors/testing.ts`, replace:

```ts
}

/** Types into an input or text area as a person does. */
export function typeInto(input: HTMLInputElement | HTMLTextAreaElement, text: string): void {
```

with:

```ts
}

/** The node of one part of an object value, for placing messages in tests. */
export function part(control: FieldTree<unknown>, name: string): FieldTree<unknown> {
  return (control as unknown as Record<string, FieldTree<unknown>>)[name]!;
}

/** Types into an input or text area as a person does. */
export function typeInto(input: HTMLInputElement | HTMLTextAreaElement, text: string): void {
```

Create `client/src/app/fields/editors/plain-editors.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { words } from '../../testing';
import { EditContext } from '../edit-context';
import { provideFieldTypes } from '../field-types';
import { TestEditContext, part, placeErrors, renderEditor, typeInto } from './testing';

describe('the plain editors', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideFieldTypes(), { provide: EditContext, useClass: TestEditContext }] });
  });

  it('edits text with its label, marks and help, and writes what is typed into the draft', async () => {
    const editor = await renderEditor('text', 'Northwind', {
      label: 'Vendor name',
      help: 'The company, as on the contract.',
      marks: { required: true, local: false, edited: true, todo: false },
    });
    const input = editor.element.querySelector<HTMLInputElement>('input')!;

    expect(words(editor.element.querySelector('label'))).toBe('Vendor name * (required) Edited');
    expect(editor.element.querySelector('label')!.getAttribute('for')).toBe(input.id);
    expect(input.value).toBe('Northwind');
    expect(input.getAttribute('aria-describedby')).toBe(`${input.id}-help`);

    typeInto(input, 'Northwind Cloud Systems');
    expect(editor.value()).toBe('Northwind Cloud Systems');
  });

  it('counts characters against a limit, and uses a text area for multiline text', async () => {
    const limited = await renderEditor('text', 'abc', { settings: { maxLength: 5 } });
    expect(words(limited.element.querySelector('.counter'))).toBe('3 / 5');
    typeInto(limited.element.querySelector('input')!, 'abcdefg');
    await limited.settle();
    expect(limited.element.querySelector('.counter')!.classList).toContain('is-over');

    const notes = await renderEditor('text', 'Line one\nLine two', { settings: { multiline: true } });
    expect(notes.element.querySelector('textarea')!.value).toBe('Line one\nLine two');
  });

  it('shows the API’s message on the input it is about', async () => {
    const editor = await renderEditor('hostName', 'hrapp_i01');
    await placeErrors(editor.form, [{ node: editor.control, message: 'hrapp_i01 is not a valid host name.' }]);
    await editor.settle();
    const input = editor.element.querySelector('input')!;

    expect(input.classList).toContain('mono');
    expect(input.getAttribute('aria-invalid')).toBe('true');
    expect(words(editor.element.querySelector(`#${input.getAttribute('aria-describedby')}`))).toBe('hrapp_i01 is not a valid host name.');

    typeInto(input, 'hrapp-i01');
    await editor.settle();
    expect(input.getAttribute('aria-invalid')).toBeNull();
    expect(editor.element.querySelector('.ferror')).toBeNull();
  });

  it('shows the input alone, named for its place, inside a list or a table', async () => {
    const editor = await renderEditor('ipAddress', '10.20.4.11', { ariaLabel: 'IP address, row 2' });

    expect(editor.element.querySelector('label')).toBeNull();
    expect(editor.element.querySelector('input')!.getAttribute('aria-label')).toBe('IP address, row 2');
  });

  it('edits a number', async () => {
    const editor = await renderEditor('number', 2100, { label: 'License count', settings: { min: 0 } });
    const input = editor.element.querySelector<HTMLInputElement>('input')!;

    expect(input.type).toBe('number');
    typeInto(input, '2150');
    expect(editor.value()).toBe(2150);
    typeInto(input, '');
    expect(editor.value()).toBeNull();
  });

  it('edits a date with the browser’s date input', async () => {
    const editor = await renderEditor('date', '2027-06-30', { label: 'Renewal date' });
    const input = editor.element.querySelector<HTMLInputElement>('input')!;

    expect(input.type).toBe('date');
    expect(input.value).toBe('2027-06-30');
    typeInto(input, '2028-06-30');
    expect(editor.value()).toBe('2028-06-30');
  });

  it('leaves a yes-or-no value unset until it is ticked or cleared', async () => {
    const editor = await renderEditor('checkbox', null, { label: 'Has a test system' });
    const box = editor.element.querySelector<HTMLInputElement>('input[type=checkbox]')!;

    expect(editor.value()).toBeNull();
    expect(box.checked).toBe(false);
    expect(box.getAttribute('aria-labelledby')).toBe(`${box.id}-label`);
    expect(words(editor.element.querySelector(`#${box.id}-label`))).toBe('Has a test system');

    box.click();
    expect(editor.value()).toBe(true);
    box.click();
    expect(editor.value()).toBe(false);
  });

  it('edits a link’s text and address, each with its own messages', async () => {
    const editor = await renderEditor('url', { id: 'u-1', url: 'support.northwind', label: 'Northwind support portal' }, { label: 'Support portal' });
    await placeErrors(editor.form, [{ node: part(editor.control, 'url'), message: 'Enter a full address starting with http:// or https://.' }]);
    await editor.settle();

    expect(words(editor.element.querySelector('legend'))).toBe('Support portal');
    const [labelInput, address] = [...editor.element.querySelectorAll<HTMLInputElement>('input')];
    expect(words(editor.element.querySelector(`label[for="${labelInput!.id}"]`))).toBe('Link text');
    expect(words(editor.element.querySelector(`label[for="${address!.id}"]`))).toBe('Address');
    expect(address!.getAttribute('aria-invalid')).toBe('true');
    expect(labelInput!.getAttribute('aria-invalid')).toBeNull();

    typeInto(address!, 'https://support.northwind.example');
    expect(editor.value()).toEqual({ id: 'u-1', url: 'https://support.northwind.example', label: 'Northwind support portal' });
  });

  it('edits an external reference’s ID, name and address, and keeps its source', async () => {
    const editor = await renderEditor('externalReference', { id: 'x-1', source: 'ServiceNow CI', externalId: 'CI0004127', name: 'Harbor HR Production' }, {
      label: 'ServiceNow CI',
      settings: { source: 'ServiceNow CI' },
    });
    const inputs = [...editor.element.querySelectorAll<HTMLInputElement>('input')];

    expect(inputs.map((input) => words(editor.element.querySelector(`label[for="${input.id}"]`)))).toEqual(['ID', 'Name', 'Address']);
    expect(inputs.map((input) => input.value)).toEqual(['CI0004127', 'Harbor HR Production', '']);
    typeInto(inputs[0]!, 'CI0004128');
    expect(editor.value()).toMatchObject({ id: 'x-1', source: 'ServiceNow CI', externalId: 'CI0004128' });
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/fields/editors/plain-editors.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
      Tests  9 failed (9)
```

Every type still loads the read-only editor of Task 1, so the new tests find no inputs.

- [ ] **Step 3: Implement**

Create `client/src/app/fields/editors/checkbox.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, describedBy, messagesOf } from './editor-base';

/**
 * Yes or no. Until someone ticks or clears it the value stays unset (null), as stored, so opening and saving a record
 * never turns "not answered" into "no".
 */
@Component({
  selector: 'app-checkbox-editor',
  imports: [FieldErrorsView, FieldMarksView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <input type="checkbox" class="checkbox" [checked]="checked()" [attr.aria-label]="name" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="invalid() ? id + '-err' : null" (change)="toggle($event)" />
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <div class="field" [class.is-local]="marks()?.local">
        <span class="flabel" [id]="id + '-label'">{{ field().label }}<app-field-marks [marks]="marks()" /></span>
        <label class="check radios">
          <input type="checkbox" [id]="id" [checked]="checked()" [attr.aria-labelledby]="id + '-label'" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="describedBy()" (change)="toggle($event)" />
          <span aria-hidden="true">Yes</span>
        </label>
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    }
  `,
})
export class CheckboxEditor extends FieldEditorBase {
  protected readonly checked = computed(() => this.control()().value() === true);
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() => describedBy(this.field().help && `${this.id}-help`, this.invalid() && `${this.id}-err`));

  protected toggle(event: Event): void {
    this.control()().value.set((event.target as HTMLInputElement).checked);
  }
}
```

Create `client/src/app/fields/editors/date.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf } from './editor-base';

/** A calendar date, picked with the browser's date input ("2027-06-30", as the API stores it). */
@Component({
  selector: 'app-date-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <input class="input" type="date" [formField]="date()" [attr.aria-label]="name" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="invalid() ? id + '-err' : null" />
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <div class="field" [class.is-local]="marks()?.local">
        <label class="flabel" [for]="id">{{ field().label }}<app-field-marks [marks]="marks()" /></label>
        <input class="input" type="date" [id]="id" [formField]="date()" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="describedBy()" />
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    }
  `,
})
export class DateEditor extends FieldEditorBase {
  protected readonly date = computed(() => as<string>(this.control()));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() => describedBy(this.field().help && `${this.id}-help`, this.invalid() && `${this.id}-err`));
}
```

Create `client/src/app/fields/editors/external-reference.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { partLabel } from '../part-labels';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf, part } from './editor-base';

/**
 * An ID in another system, such as a ServiceNow CI: the ID, its name there and an address to open it. The source
 * ("ServiceNow CI") comes from the field's settings, and the server fills it in.
 */
@Component({
  selector: 'app-external-reference-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <div class="fgrid fgrid--tight">
        @for (key of keys; track key) {
          <div class="field" [class.span-2]="key === 'url'">
            <input class="input" [class.mono]="key !== 'name'" [formField]="input(key)" [attr.placeholder]="key === 'url' ? 'https://' : null" [attr.aria-label]="name + ', ' + labelOf(key)" [attr.aria-invalid]="partErrors(key).length > 0 || null" [attr.aria-describedby]="partErrors(key).length > 0 ? id + '-' + key + '-err' : null" autocomplete="off" />
            <app-field-errors [for]="id + '-' + key + '-err'" [errors]="partErrors(key)" />
          </div>
        }
      </div>
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <fieldset class="field" [class.is-local]="marks()?.local" [attr.aria-describedby]="describedBy()">
        <legend class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></legend>
        <div class="fgrid">
          @for (key of keys; track key) {
            <div class="field" [class.span-2]="key === 'url'">
              <label class="help" [for]="id + '-' + key">{{ labelOf(key) }}</label>
              <input class="input" [class.mono]="key !== 'name'" [id]="id + '-' + key" [formField]="input(key)" [attr.placeholder]="key === 'url' ? 'https://' : null" [attr.aria-invalid]="partErrors(key).length > 0 || null" [attr.aria-describedby]="partErrors(key).length > 0 ? id + '-' + key + '-err' : null" autocomplete="off" />
              <app-field-errors [for]="id + '-' + key + '-err'" [errors]="partErrors(key)" />
            </div>
          }
        </div>
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </fieldset>
    }
  `,
})
export class ExternalReferenceEditor extends FieldEditorBase {
  protected readonly keys = ['externalId', 'name', 'url'] as const;
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly describedBy = computed(() => describedBy(this.field().help && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));

  protected input(key: string) {
    return as<string>(part(this.control(), key));
  }

  protected labelOf(key: string): string {
    return partLabel('externalReference', key);
  }

  protected partErrors(key: string): string[] {
    return messagesOf(part(this.control(), key));
  }

}
```

Create `client/src/app/fields/editors/number.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf } from './editor-base';

/** A number, whole or decimal. The field's limits (settings `min` and `max`) are checked by the server on save. */
@Component({
  selector: 'app-number-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <input class="input" type="number" step="any" [formField]="number()" [attr.aria-label]="name" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="invalid() ? id + '-err' : null" />
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <div class="field" [class.is-local]="marks()?.local">
        <label class="flabel" [for]="id">{{ field().label }}<app-field-marks [marks]="marks()" /></label>
        <input class="input" type="number" step="any" [id]="id" [formField]="number()" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="describedBy()" />
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    }
  `,
})
export class NumberEditor extends FieldEditorBase {
  protected readonly number = computed(() => as<number | null>(this.control()));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() => describedBy(this.field().help && `${this.id}-help`, this.invalid() && `${this.id}-err`));
}
```

Create `client/src/app/fields/editors/text.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { settingsOf } from '../values';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf } from './editor-base';

/**
 * Text on one line, or several when the field is marked multiline. Host names and IP addresses use the same editor in
 * the monospaced face they are read in. A field with a length limit counts the characters as they are typed.
 */
@Component({
  selector: 'app-text-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <input class="input" [class.mono]="mono()" [formField]="text()" [attr.aria-label]="name" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="invalid() ? id + '-err' : null" autocomplete="off" />
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <div class="field" [class.is-local]="marks()?.local">
        <label class="flabel" [for]="id">
          {{ field().label }}<app-field-marks [marks]="marks()" />
          @if (maxLength(); as max) {
            <span class="counter" [class.is-over]="length() > max" [id]="id + '-count'">{{ length() }} / {{ max }}</span>
          }
        </label>
        @if (multiline()) {
          <textarea class="textarea" [id]="id" rows="3" [formField]="text()" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="describedBy()"></textarea>
        } @else {
          <input class="input" [class.mono]="mono()" [id]="id" [formField]="text()" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="describedBy()" autocomplete="off" />
        }
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    }
  `,
})
export class TextEditor extends FieldEditorBase {
  protected readonly text = computed(() => as<string>(this.control()));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly multiline = computed(() => this.field().type === 'text' && settingsOf(this.field())['multiline'] === true);
  protected readonly mono = computed(() => this.field().type === 'hostName' || this.field().type === 'ipAddress');
  protected readonly maxLength = computed(() => {
    const max = settingsOf(this.field())['maxLength'];
    return typeof max === 'number' && max > 0 ? max : null;
  });

  protected readonly length = computed(() => {
    const value = this.text()().value();
    return typeof value === 'string' ? value.length : 0;
  });

  protected readonly describedBy = computed(() =>
    describedBy(this.field().help && `${this.id}-help`, this.maxLength() !== null && `${this.id}-count`, this.invalid() && `${this.id}-err`),
  );
}
```

Create `client/src/app/fields/editors/url.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { partLabel } from '../part-labels';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf, part } from './editor-base';

/** A link: the text people see and the address it opens (http or https; the server checks it). */
@Component({
  selector: 'app-url-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <div class="fgrid fgrid--tight">
        <div class="field">
          <input class="input" [formField]="labelText()" [attr.aria-label]="name + ', ' + labels.label" [attr.aria-invalid]="labelErrors().length > 0 || null" [attr.aria-describedby]="labelErrors().length > 0 ? id + '-label-err' : null" autocomplete="off" />
          <app-field-errors [for]="id + '-label-err'" [errors]="labelErrors()" />
        </div>
        <div class="field">
          <input class="input mono" [formField]="address()" placeholder="https://" [attr.aria-label]="name + ', ' + labels.url" [attr.aria-invalid]="urlErrors().length > 0 || null" [attr.aria-describedby]="urlErrors().length > 0 ? id + '-url-err' : null" autocomplete="off" />
          <app-field-errors [for]="id + '-url-err'" [errors]="urlErrors()" />
        </div>
      </div>
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <fieldset class="field" [class.is-local]="marks()?.local" [attr.aria-describedby]="describedBy()">
        <legend class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></legend>
        <div class="fgrid">
          <div class="field">
            <label class="help" [for]="id + '-label'">{{ labels.label }}</label>
            <input class="input" [id]="id + '-label'" [formField]="labelText()" [attr.aria-invalid]="labelErrors().length > 0 || null" [attr.aria-describedby]="labelErrors().length > 0 ? id + '-label-err' : null" autocomplete="off" />
            <app-field-errors [for]="id + '-label-err'" [errors]="labelErrors()" />
          </div>
          <div class="field">
            <label class="help" [for]="id + '-url'">{{ labels.url }}</label>
            <input class="input mono" [id]="id + '-url'" [formField]="address()" placeholder="https://" [attr.aria-invalid]="urlErrors().length > 0 || null" [attr.aria-describedby]="urlErrors().length > 0 ? id + '-url-err' : null" autocomplete="off" />
            <app-field-errors [for]="id + '-url-err'" [errors]="urlErrors()" />
          </div>
        </div>
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </fieldset>
    }
  `,
})
export class UrlEditor extends FieldEditorBase {
  protected readonly labels = { label: partLabel('url', 'label'), url: partLabel('url', 'url') };
  protected readonly labelText = computed(() => as<string>(part(this.control(), 'label')));
  protected readonly address = computed(() => as<string>(part(this.control(), 'url')));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly labelErrors = computed(() => messagesOf(part(this.control(), 'label')));
  protected readonly urlErrors = computed(() => messagesOf(part(this.control(), 'url')));
  protected readonly describedBy = computed(() => describedBy(this.field().help && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));
}
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  text: {
    display: TextDisplay,
    editor: readOnlyEditor,
    isEmpty: blank,
    layout: (field) => (settingsOf(field)['multiline'] === true ? 'wide' : 'inline'),
```

with:

```ts
  text: {
    display: TextDisplay,
    editor: () => import('./editors/text').then((m) => m.TextEditor),
    isEmpty: blank,
    layout: (field) => (settingsOf(field)['multiline'] === true ? 'wide' : 'inline'),
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  number: {
    display: NumberDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => typeof value !== 'number',
    layout: inline,
```

with:

```ts
  number: {
    display: NumberDisplay,
    editor: () => import('./editors/number').then((m) => m.NumberEditor),
    isEmpty: (value) => typeof value !== 'number',
    layout: inline,
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  date: {
    display: DateDisplay,
    editor: readOnlyEditor,
    isEmpty: blank,
    layout: inline,
```

with:

```ts
  date: {
    display: DateDisplay,
    editor: () => import('./editors/date').then((m) => m.DateEditor),
    isEmpty: blank,
    layout: inline,
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  checkbox: {
    display: CheckboxDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => typeof value !== 'boolean',
    layout: inline,
```

with:

```ts
  checkbox: {
    display: CheckboxDisplay,
    editor: () => import('./editors/checkbox').then((m) => m.CheckboxEditor),
    isEmpty: (value) => typeof value !== 'boolean',
    layout: inline,
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  url: {
    display: UrlDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => (member(value, 'url') ?? text(value)) === null,
    layout: inline,
```

with:

```ts
  url: {
    display: UrlDisplay,
    editor: () => import('./editors/url').then((m) => m.UrlEditor),
    isEmpty: (value) => (member(value, 'url') ?? text(value)) === null,
    layout: inline,
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  ipAddress: {
    display: IpAddressDisplay,
    editor: readOnlyEditor,
    isEmpty: blank,
    layout: inline,
```

with:

```ts
  ipAddress: {
    display: IpAddressDisplay,
    editor: () => import('./editors/text').then((m) => m.TextEditor),
    isEmpty: blank,
    layout: inline,
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  hostName: {
    display: HostNameDisplay,
    editor: readOnlyEditor,
    isEmpty: blank,
    layout: inline,
```

with:

```ts
  hostName: {
    display: HostNameDisplay,
    editor: () => import('./editors/text').then((m) => m.TextEditor),
    isEmpty: blank,
    layout: inline,
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  externalReference: {
    display: ExternalReferenceDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'externalId') === null,
    layout: inline,
```

with:

```ts
  externalReference: {
    display: ExternalReferenceDisplay,
    editor: () => import('./editors/external-reference').then((m) => m.ExternalReferenceEditor),
    isEmpty: (value) => member(value, 'externalId') === null,
    layout: inline,
```

Create `client/src/app/fields/part-labels.ts`:

```ts
/**
 * The names of the parts of the object-shaped types, as their editors label them and as the edit page names a part an
 * error is about ("Environments · row 1 · IP address"). The keys are the parts' keys in the value (spec 1, 4.4).
 */
export const PART_LABELS: Readonly<Record<string, Readonly<Record<string, string>>>> = {
  url: { label: 'Link text', url: 'Address' },
  externalReference: { externalId: 'ID', name: 'Name', url: 'Address', source: 'Source' },
  recordLink: { recordId: 'System', linkType: 'Link type' },
  attachment: { attachmentIds: 'Files' },
  contact: { name: 'Name', role: 'Role', phone: 'Phone', email: 'Email', directoryUrl: 'Directory link', isInternal: 'Internal' },
  server: { environment: 'Environment', host: 'Host name', ips: 'IP address', role: 'Role', url: 'URL', notes: 'Notes' },
  certificate: { subject: 'Subject', issuer: 'Issuer', thumbprint: 'Thumbprint', expiresOn: 'Expires', installedOn: 'Installed on', renewalNotes: 'Renewal notes' },
  secret: { name: 'Name', usedBy: 'Used by', location: 'Vault location', owner: 'Owner', expiresOn: 'Expires' },
};

/** The label of a part of a type's value: "Host name" for a server's "host"; the key itself for one it doesn't list. */
export function partLabel(type: string, part: string): string {
  return (Object.hasOwn(PART_LABELS, type) && Object.hasOwn(PART_LABELS[type]!, part) ? PART_LABELS[type]![part] : undefined) ?? part;
}
```

In `client/src/styles/edit.css`, replace:

```css
.ferror__fix { display: block; margin-top: var(--s-0); font-weight: 400; color: var(--c-ink); }
.arch__txt strong:focus { outline: none; }
```

with:

```css
.ferror__fix { display: block; margin-top: var(--s-0); font-weight: 400; color: var(--c-ink); }
.arch__txt strong:focus { outline: none; }

/* Added for the built editors: parts of one value side by side in a list row or a table cell */
.fgrid--tight { gap: var(--s-2); }
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  382 passed (382)
All files pass linting.
index.html has no inline scripts or event handlers.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/fields/editors/checkbox.ts \
  client/src/app/fields/editors/date.ts \
  client/src/app/fields/editors/external-reference.ts \
  client/src/app/fields/editors/number.ts \
  client/src/app/fields/editors/plain-editors.spec.ts \
  client/src/app/fields/editors/testing.ts \
  client/src/app/fields/editors/text.ts \
  client/src/app/fields/editors/url.ts \
  client/src/app/fields/field-types.ts \
  client/src/app/fields/part-labels.ts \
  client/src/styles/edit.css
git commit -m "feat(client): editors for text, numbers, dates, checkboxes, links and external references

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: Editors for contacts, servers, certificates, secrets, attachments and links to a system

The editors of object values, which also edit a whole list of their type (as their displays show one): contacts as the sample's cards, opened with Edit (new ones and ones with a problem open at once); servers as the sample's editable table, with each server's notes under its row; certificates and secrets as cards. The secret editor keeps a new value out of the record (Decision 5). `ItemsEditorBase` and `ItemActions` share adding, moving and removing, and where focus goes afterwards; rows are told apart by their item's id. An attachment field chooses among the record's files (uploads come with 2c); a link to a system chooses an active system by name (`SystemChoices`, which the edit page provides (Task 7), so each edit page reads them afresh) and keeps a component it already points at. `ExpiryStamp` is the cards' small "Expires 12 d" tag.

**Files:**
- Create: `client/src/app/fields/editors/attachment.ts`, `client/src/app/fields/editors/certificate.ts`, `client/src/app/fields/editors/contact.ts`, `client/src/app/fields/editors/items.ts`, `client/src/app/fields/editors/record-link.ts`, `client/src/app/fields/editors/secret.ts`, `client/src/app/fields/editors/server.ts`, `client/src/app/shared/system-choices.service.ts`
- Modify: `client/src/app/fields/field-types.ts`, `client/src/app/shared/expiry-tag.ts`, `client/src/styles/edit.css`
- Test: `client/src/app/fields/editors/testing.ts`, `client/src/app/fields/editors/composite-editors.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/fields/editors/testing.ts`, replace:

```ts
  type: string,
  value: unknown,
  options: { settings?: Record<string, unknown> | null; label?: string; help?: string | null; required?: boolean; marks?: FieldMarks | null; ariaLabel?: string | null } = {},
): Promise<RenderedEditor> {
  const field: EditField = { key: 'f', label: options.label ?? 'Field', type, settings: options.settings ?? null, help: options.help ?? null, required: options.required ?? false };
  const types = TestBed.inject(FIELD_TYPE_REGISTRY);
  const model = signal<TestDraft>({ values: { f: entryOf(types, type).toDraft(value, field, types) } });
  const tree = TestBed.runInInjectionContext(() => form(model));
  const control = (tree.values as unknown as Record<string, FieldTree<unknown>>)['f']!;
```

with:

```ts
  type: string,
  value: unknown,
  options: {
    settings?: Record<string, unknown> | null;
    label?: string;
    help?: string | null;
    required?: boolean;
    alone?: boolean;
    marks?: FieldMarks | null;
    ariaLabel?: string | null;
    /** The value is a list of items of the type, handed to its editor whole (as a list field does). */
    list?: boolean;
  } = {},
): Promise<RenderedEditor> {
  const field: EditField = {
    key: 'f',
    label: options.label ?? 'Field',
    type,
    settings: options.settings ?? null,
    help: options.help ?? null,
    required: options.required ?? false,
    alone: options.alone ?? false,
  };
  const types = TestBed.inject(FIELD_TYPE_REGISTRY);
  const draft = options.list
    ? (Array.isArray(value) ? value : []).map((element) => entryOf(types, type).toDraft(element, field, types))
    : entryOf(types, type).toDraft(value, field, types);
  const model = signal<TestDraft>({ values: { f: draft } });
  const tree = TestBed.runInInjectionContext(() => form(model));
  const control = (tree.values as unknown as Record<string, FieldTree<unknown>>)['f']!;
```

Create `client/src/app/fields/editors/composite-editors.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import type { Attachment, LookupValue } from '../../api/types';
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { RecordNames } from '../../shared/record-names.service';
import { SystemChoices } from '../../shared/system-choices.service';
import { words } from '../../testing';
import { EditContext } from '../edit-context';
import { provideFieldTypes } from '../field-types';
import { TestEditContext, part, placeErrors, renderEditor, typeInto } from './testing';

const lookup = (code: string, label: string, isActive = true): LookupValue => ({ code, label, sortOrder: 10, isActive, reviewCycleDays: null, inverseLabel: null });
const values: Record<string, LookupValue[]> = {
  Environment: [lookup('Production', 'Production'), lookup('Integration', 'Integration'), lookup('Training', 'Training', false)],
  LinkType: [lookup('depends-on', 'Depends on'), lookup('replaced-by', 'Replaced by')],
};

const DANA = { id: 'c-1', name: 'Dana Whitfield', role: 'System owner', phone: 'x4412', email: 'dana.whitfield@riverton.example', isInternal: true };
const HRIS = { id: 'c-2', name: 'HRIS Team', role: 'Primary support (team)', phone: 'x4400', isInternal: true };

describe('the composite editors', () => {
  let context: TestEditContext;
  const find = vi.fn();

  beforeEach(() => {
    find.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideFieldTypes(),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EditContext, useClass: TestEditContext },
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: LookupsService, useValue: { values: (category: string) => values[category] ?? [], label: (_c: string, code: string) => code } },
        { provide: RecordNames, useValue: { find } },
        SystemChoices,
      ],
    });
    context = TestBed.inject(EditContext) as TestEditContext;
  });

  describe('contacts', () => {
    it('shows each contact as a card, in the order to call them', async () => {
      const editor = await renderEditor('contact', [DANA, HRIS], { list: true, label: 'Support contacts', alone: true });
      const cards = [...editor.element.querySelectorAll('li.contact')];

      expect(cards.map((card) => words(card.querySelector('.contact__name')))).toEqual(['Dana Whitfield', 'HRIS Team']);
      expect(words(cards[0]!.querySelector('.contact__meta'))).toBe('System owner · x4412 · dana.whitfield@riverton.example · Internal');
      expect(words(cards[0]!.querySelector('.avatar'))).toBe('DW');
      expect(editor.element.querySelector('.subfield__k')).toBeNull();
      expect(cards[0]!.querySelector('[aria-label="Move Dana Whitfield up"]')).toBeNull();
      expect(cards[0]!.querySelector('[aria-label="Move Dana Whitfield down"]')).not.toBeNull();
    });

    it('moves, edits, adds and removes contacts', async () => {
      const editor = await renderEditor('contact', [DANA, HRIS], { list: true, label: 'Support contacts' });

      editor.element.querySelector<HTMLButtonElement>('[aria-label="Move Dana Whitfield down"]')!.click();
      await editor.settle();
      expect((editor.value() as { name: string }[]).map((c) => c.name)).toEqual(['HRIS Team', 'Dana Whitfield']);

      editor.element.querySelector<HTMLButtonElement>('[aria-label="Edit HRIS Team"]')!.click();
      await editor.settle();
      const role = editor.element.querySelector<HTMLInputElement>('li.cardfield input[id$="-role"]')!;
      expect(role.value).toBe('Primary support (team)');
      typeInto(role, 'Primary support');
      expect((editor.value() as { role: string }[])[0]!.role).toBe('Primary support');

      const add = [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Add contact')!;
      add.click();
      await editor.settle();
      const added = (editor.value() as { id: string; name: string }[])[2]!;
      expect(added.name).toBe('');
      expect(added.id).toMatch(/^[0-9a-f-]{36}$/);
      expect(document.activeElement?.id).toMatch(/-2-name$/);

      editor.element.querySelector<HTMLButtonElement>('[aria-label="Remove contact 3"]')!.click();
      await editor.settle();
      expect((editor.value() as unknown[]).length).toBe(2);
    });

    it('opens a contact the API found a problem in, with the message on its input', async () => {
      const editor = await renderEditor('contact', [DANA], { list: true });
      const email = part(part(editor.control, '0'), 'email');
      await placeErrors(editor.form, [{ node: email, message: 'Enter a valid email address.' }]);
      await editor.settle();
      const input = editor.element.querySelector<HTMLInputElement>('input[id$="-email"]')!;

      expect(input.getAttribute('aria-invalid')).toBe('true');
      expect(words(editor.element.querySelector(`#${input.getAttribute('aria-describedby')}`))).toBe('Enter a valid email address.');
    });

    it('offers to add the first contact when there are none', async () => {
      const editor = await renderEditor('contact', [], { list: true });

      expect(words(editor.element.querySelector('.emptybox'))).toBe('No contacts yet. Add who to call first; the on-call panel lists them in this order. Add contact');
    });
  });

  describe('servers', () => {
    const P01 = { id: 's-1', host: 'hrapp-p01.corp.riverton.example', ips: ['10.20.4.11'], role: 'App', environment: 'Production', url: 'https://harbor.riverton.example' };

    it('shows the servers as the sample’s table and writes what is typed', async () => {
      const editor = await renderEditor('server', [P01], { list: true, label: 'Servers', alone: true });
      const row = editor.element.querySelector('tbody tr')!;
      const select = row.querySelector('select')!;

      expect(words(editor.element.querySelector('thead'))).toBe('Environment Host name * (required) IP address Role URL Notes, order and remove');
      expect([...select.options].map((o) => o.textContent?.trim())).toEqual(['—', 'Production', 'Integration']);
      expect(select.value).toBe('Production');
      expect(row.querySelector<HTMLInputElement>('input[id$="-ips"]')!.value).toBe('10.20.4.11');

      typeInto(row.querySelector<HTMLInputElement>('input[id$="-ips"]')!, '10.20.4.11, 10.20.4.12');
      expect((editor.value() as { ips: string }[])[0]!.ips).toBe('10.20.4.11, 10.20.4.12');
    });

    it('keeps a retired environment a server already has', async () => {
      const editor = await renderEditor('server', [{ ...P01, environment: 'Training' }], { list: true });

      expect([...editor.element.querySelector('select')!.options].map((o) => o.value)).toEqual(['', 'Production', 'Integration', 'Training']);
    });

    it('opens a server’s notes under its row', async () => {
      const editor = await renderEditor('server', [P01], { list: true });
      expect(editor.element.querySelector('textarea')).toBeNull();

      const toggle = editor.element.querySelector<HTMLButtonElement>('[aria-label="Notes, row 1"]')!;
      expect(toggle.getAttribute('aria-expanded')).toBe('false');
      toggle.click();
      await editor.settle();
      typeInto(editor.element.querySelector('textarea')!, 'Patched monthly.');
      expect((editor.value() as { notes: string }[])[0]!.notes).toBe('Patched monthly.');
    });

    it('puts a message about one IP address on the addresses’ input', async () => {
      const editor = await renderEditor('server', [P01], { list: true });
      await placeErrors(editor.form, [{ node: part(part(editor.control, '0'), 'ips'), message: '10.20.4.311 is not a valid IPv4 address.' }]);
      await editor.settle();

      expect(editor.element.querySelector('input[id$="-ips"]')!.getAttribute('aria-invalid')).toBe('true');
      expect(words(editor.element.querySelector('td.col-ip .ferror'))).toBe('10.20.4.311 is not a valid IPv4 address.');
    });

    it('adds a server with an id of its own, and offers the first one when there are none', async () => {
      const editor = await renderEditor('server', [], { list: true });
      expect(words(editor.element.querySelector('.emptybox'))).toContain('No servers yet.');

      editor.element.querySelector<HTMLButtonElement>('.emptybox button')!.click();
      await editor.settle();
      expect(JSON.parse(JSON.stringify(editor.value()))).toEqual([{ id: expect.stringMatching(/^[0-9a-f-]{36}$/), host: '', ips: '', role: '', environment: '', url: '', notes: '' }]);
      expect(document.activeElement?.id).toMatch(/-0-host$/);
    });
  });

  describe('certificates', () => {
    it('shows each certificate as a card with its days tag, and adds one', async () => {
      const editor = await renderEditor('certificate', [{ id: 'k-1', subject: 'harbor.riverton.example', issuer: 'Sectigo RSA OV', expiresOn: '2026-10-15' }], {
        list: true,
        label: 'Certificates',
      });
      const card = editor.element.querySelector('.cardfield')!;

      expect(words(card.querySelector('.cardfield__head'))).toContain('Certificate harbor.riverton.example Expires 12 d');
      expect(card.querySelector<HTMLInputElement>('input[type=date]')!.value).toBe('2026-10-15');
      expect(words(editor.element.querySelector('.subfield__k'))).toBe('Certificates');

      [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Add certificate')!.click();
      await editor.settle();
      expect((editor.value() as unknown[]).length).toBe(2);
      expect(words(editor.element.querySelectorAll('.cardfield')[1]!.querySelector('.cs__name'))).toBe('New certificate');
    });
  });

  describe('secrets', () => {
    const SFTP = { id: '5eed0000-0000-7000-8000-0000000000a1', name: 'svc_harbor_sftp', usedBy: 'Payroll export', location: 'kv/harbor/sftp', expiresOn: '2026-10-31', hasStoredValue: true };

    it('keeps a new value out of the record, on the page, until it is saved', async () => {
      const editor = await renderEditor('secret', [SFTP], { list: true, label: 'Secrets' });
      expect(words(editor.element.querySelector('.vstate'))).toBe('Value stored Replace value');

      [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Replace value')!.click();
      await editor.settle();
      const value = editor.element.querySelector<HTMLInputElement>('input[id$="-value"]')!;
      expect(value.type).toBe('password');
      expect(document.activeElement).toBe(value);
      expect(words(editor.element.querySelector(`#${value.getAttribute('aria-describedby')}`))).toBe(
        'Stored, encrypted, when you save. The current value stays until then.',
      );

      typeInto(value, 'n3w-secret');
      expect(context.secrets.get('f', SFTP.id)).toMatchObject({ value: 'n3w-secret', state: 'typed' });
      expect(JSON.stringify(editor.value())).not.toContain('n3w-secret');

      const show = [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Show')!;
      show.click();
      await editor.settle();
      expect(value.type).toBe('text');
      expect(show.getAttribute('aria-pressed')).toBe('true');
    });

    it('offers to store a value for a secret that has none', async () => {
      const editor = await renderEditor('secret', [{ ...SFTP, hasStoredValue: false }], { list: true });
      const store = editor.element.querySelector<HTMLInputElement>('.cardfield__body .check input')!;

      expect(words(store.closest('label'))).toBe('Store the value in VITALS Encrypted. Every reveal is logged with the viewer’s name.');
      store.click();
      await editor.settle();
      expect(editor.element.querySelector('input[id$="-value"]')).not.toBeNull();
    });

    it('says when a value wasn’t stored, keeps it, and sends it again on “Try again”', async () => {
      context.secrets.type('f', SFTP.id, 'n3w-secret');
      context.secrets.failed('f', SFTP.id, 'The server had a problem (error 500).');
      const editor = await renderEditor('secret', [SFTP], { list: true });

      expect(editor.element.querySelector('.cardfield')!.classList).toContain('is-failed');
      expect(words(editor.element.querySelector('.vfail'))).toContain('The new value wasn’t stored The rest of the record was saved, but sending this value failed: The server had a problem (error 500).');
      expect(editor.element.querySelector<HTMLInputElement>('input[id$="-value"]')!.value).toBe('n3w-secret');

      [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Try again')!.click();
      expect(context.retrySecrets).toHaveBeenCalled();
    });

    it('says when a value was just stored', async () => {
      context.secrets.stored('f', SFTP.id);
      const editor = await renderEditor('secret', [SFTP], { list: true });

      expect(words(editor.element.querySelector('.vok'))).toBe('Stored the new value of svc_harbor_sftp just now.');

      // Another new value can follow.
      [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Replace value')!.click();
      await editor.settle();
      expect(editor.element.querySelector('.vok')).toBeNull();
      expect(document.activeElement).toBe(editor.element.querySelector('input[id$="-value"]'));
    });

    it('keeps password managers away from the value', async () => {
      const editor = await renderEditor('secret', [{ ...SFTP, hasStoredValue: false }], { list: true });
      editor.element.querySelector<HTMLInputElement>('.cardfield__body .check input')!.click();
      await editor.settle();
      const value = editor.element.querySelector<HTMLInputElement>('input[id$="-value"]')!;

      expect(value.getAttribute('autocomplete')).toBe('new-password');
      expect(['data-1p-ignore', 'data-lpignore', 'data-bwignore'].every((name) => value.hasAttribute(name))).toBe(true);
    });
  });

  describe('attachments', () => {
    const file = (id: string, fileName: string): Attachment =>
      ({ id, recordId: 'rec-1', fileName, contentType: 'image/png', sizeBytes: 48_000, uploadedAt: '2026-09-01T00:00:00Z', uploadedBy: 'Marcus Lee' }) as Attachment;

    it('chooses among the record’s files, and keeps an id the record has no file for', async () => {
      context.attachments.set([file('a-1', 'harbor-architecture.png'), file('a-2', 'runbook.pdf')]);
      const editor = await renderEditor('attachment', { attachmentIds: ['a-1', 'gone-1'] }, { label: 'Diagrams' });
      const boxes = [...editor.element.querySelectorAll<HTMLInputElement>('input[type=checkbox]')];

      expect(boxes.map((box) => words(box.closest('label')))).toEqual([
        'harbor-architecture.png 47 KB',
        'runbook.pdf 47 KB',
        'A file this record no longer has (gone-1)',
      ]);
      expect(boxes.map((box) => box.checked)).toEqual([true, false, true]);

      boxes[1]!.click();
      boxes[2]!.click();
      expect(editor.value()).toEqual({ attachmentIds: ['a-1', 'a-2'] });
    });
  });

  describe('links to a system', () => {
    it('chooses a system by name and a link type, and names a component it already points at', async () => {
      find.mockResolvedValue({ id: 'comp-1', name: 'Payroll export feed', kind: 'component' });
      const http = TestBed.inject(HttpTestingController);
      const rendered = renderEditor('recordLink', { id: 'l-1', recordId: 'comp-1', linkType: 'depends-on' }, { label: 'Upstream system' });
      const systems = await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/systems' && r.params.get('pageSize') === '200'));
      systems.flush({
        items: [{ id: 'sys-1', name: 'Active Directory' }, { id: 'sys-2', name: 'Keystone Access' }],
        total: 2,
        page: 1,
        pageSize: 200,
      });
      const editor = await rendered;
      await editor.settle();
      const [record, type] = [...editor.element.querySelectorAll('select')];

      expect([...record!.options].map((o) => o.textContent?.trim())).toEqual(['Choose a system', 'Active Directory', 'Keystone Access', 'Payroll export feed (component)']);
      expect(record!.value).toBe('comp-1');
      expect([...type!.options].map((o) => o.textContent?.trim())).toEqual(['No link type', 'Depends on', 'Replaced by']);

      record!.value = 'sys-2';
      record!.dispatchEvent(new Event('input'));
      record!.dispatchEvent(new Event('change'));
      expect(editor.value()).toMatchObject({ id: 'l-1', recordId: 'sys-2', linkType: 'depends-on' });
      http.verify();
    });
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/fields/editors/composite-editors.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "../../shared/system-choices.service"
```

- [ ] **Step 3: Implement**

Create `client/src/app/fields/editors/attachment.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { EditContext } from '../edit-context';
import { fileSize } from '../types/attachment';
import { asArray, asRecord } from '../values';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, describedBy, item, messagesOf, part } from './editor-base';

/**
 * Which of the record's files the field shows (`{ attachmentIds }`). Files are uploaded to the record itself; this
 * chooses among them. An id the record no longer has a file for is kept, and said so, until it is cleared.
 */
@Component({
  selector: 'app-attachment-editor',
  imports: [FieldErrorsView, FieldMarksView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="field" [class.is-local]="marks()?.local" [attr.aria-describedby]="describedBy()">
      @if (ariaLabel(); as name) {
        <legend class="sr-only">{{ name }}</legend>
      } @else {
        <legend class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></legend>
      }
      @if (choices().length === 0) {
        <div class="emptybox"><span>This record has no files yet.</span></div>
      } @else {
        <ul class="choices">
          @for (choice of choices(); track choice.id; let i = $index) {
            <li>
              <label class="check">
                <input type="checkbox" [checked]="choice.chosen" (change)="toggle(choice.id, $event)" [attr.aria-invalid]="choice.errors.length > 0 || null" [attr.aria-describedby]="choice.errors.length > 0 ? id + '-' + i + '-err' : null" />
                <span>
                  {{ choice.name }}
                  @if (choice.size) {
                    <small>{{ choice.size }}</small>
                  }
                </span>
              </label>
              <app-field-errors [for]="id + '-' + i + '-err'" [errors]="choice.errors" />
            </li>
          }
        </ul>
      }
      @if (field().help && !ariaLabel()) {
        <p class="help" [id]="id + '-help'">{{ field().help }}</p>
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </fieldset>
  `,
})
export class AttachmentEditor extends FieldEditorBase {
  private readonly context = inject(EditContext);

  private readonly ids = computed(() => asArray(asRecord(this.control()().value())?.['attachmentIds']).filter((id): id is string => typeof id === 'string'));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly describedBy = computed(() => describedBy(this.field().help && !this.ariaLabel() && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));

  /** The record's files, ticked when the field shows them, then any id the record has no file for. */
  protected readonly choices = computed(() => {
    const chosen = this.ids();
    const list = part(this.control(), 'attachmentIds');
    const errorsAt = (id: string) => {
      const index = chosen.findIndex((c) => c.toLowerCase() === id.toLowerCase());
      return index < 0 || !list ? [] : messagesOf(item(list, index));
    };
    const files = this.context.attachments().map((file) => ({
      id: file.id,
      name: file.fileName,
      size: fileSize(file.sizeBytes),
      chosen: chosen.some((id) => id.toLowerCase() === file.id.toLowerCase()),
      errors: errorsAt(file.id),
    }));
    const missing = chosen
      .filter((id) => !files.some((file) => file.id.toLowerCase() === id.toLowerCase()))
      .map((id) => ({ id, name: `A file this record no longer has (${id})`, size: null, chosen: true, errors: errorsAt(id) }));
    return [...files, ...missing];
  });

  protected toggle(id: string, event: Event): void {
    const checked = (event.target as HTMLInputElement).checked;
    const others = this.ids().filter((chosen) => chosen.toLowerCase() !== id.toLowerCase());
    this.control()().value.update((value) => ({ ...asRecord(value), attachmentIds: checked ? [...others, id] : others }));
  }
}
```

Create `client/src/app/fields/editors/certificate.ts`:

```ts
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { type FieldTree, FormField } from '@angular/forms/signals';
import { ExpiryStamp } from '../../shared/expiry-tag';
import { Icon } from '../../shared/icon';
import { member } from '../values';
import { FieldErrorsView, FieldMarksView } from './editor-base';
import { ItemActions, ItemsEditorBase } from './items';

/** The parts of a certificate's form, in the sample's order; the last two go across both columns. */
const PARTS = [
  { key: 'subject', mono: true, required: true, wide: false, date: false },
  { key: 'issuer', mono: false, required: false, wide: false, date: false },
  { key: 'thumbprint', mono: true, required: false, wide: false, date: false },
  { key: 'expiresOn', mono: false, required: true, wide: false, date: true },
  { key: 'installedOn', mono: true, required: false, wide: true, date: false },
] as const;

/** Certificates as the sample's cards: subject, issuer, thumbprint, expiry, where it is installed and how it is renewed. */
@Component({
  selector: 'app-certificate-editor',
  imports: [ExpiryStamp, FieldErrorsView, FieldMarksView, FormField, Icon, ItemActions],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="subfield" [class.is-local]="marks()?.local">
      @if (!ariaLabel() && !field().alone) {
        <div class="subfield__k"><span class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></span></div>
      }
      @if (nodes().length === 0) {
        <div class="emptybox"><span>No certificates.</span></div>
      }
      @for (row of rows(); track row.key; let i = $index) {
        @let node = row.node;
        <div class="cardfield" [id]="id + '-' + i" role="group" [attr.aria-labelledby]="id + '-' + i + '-name'">
          <div class="cardfield__head">
            <app-icon name="cert" />
            <span class="kind">Certificate</span>
            <span class="cs__name" [id]="id + '-' + i + '-name'">{{ subjectOf(node) || 'New certificate' }}</span>
            <span class="cardfield__end">
              @if (expiresOf(node); as expires) {
                <app-expiry-stamp [expiresOn]="expires" />
              }
              @if (isList()) {
                <app-item-actions [index]="i" [count]="nodes().length" [what]="subjectOf(node) || 'certificate ' + (i + 1)" (moved)="move(i, $event)" (removed)="remove(i)" />
              }
            </span>
          </div>
          <div class="cardfield__body fgrid">
            @for (part of parts; track part.key) {
              <div class="field" [class.span-2]="part.wide">
                <label class="flabel" [for]="inputId(i, part.key)">
                  {{ labelOf(part.key) }}
                  @if (part.required) {
                    <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span>
                  }
                </label>
                <input class="input" [class.mono]="part.mono" [attr.type]="part.date ? 'date' : null" [id]="inputId(i, part.key)" [formField]="text(node, part.key)" [attr.aria-invalid]="partErrors(node, part.key).length > 0 || null" [attr.aria-describedby]="partErrors(node, part.key).length > 0 ? inputId(i, part.key) + '-err' : null" autocomplete="off" />
                <app-field-errors [for]="inputId(i, part.key) + '-err'" [errors]="partErrors(node, part.key)" />
              </div>
            }
            <div class="field span-2">
              <label class="flabel" [for]="inputId(i, 'renewalNotes')">{{ labelOf('renewalNotes') }}</label>
              <textarea class="textarea" rows="2" [id]="inputId(i, 'renewalNotes')" [formField]="text(node, 'renewalNotes')" [attr.aria-invalid]="partErrors(node, 'renewalNotes').length > 0 || null" [attr.aria-describedby]="partErrors(node, 'renewalNotes').length > 0 ? inputId(i, 'renewalNotes') + '-err' : null"></textarea>
              <app-field-errors [for]="inputId(i, 'renewalNotes') + '-err'" [errors]="partErrors(node, 'renewalNotes')" />
            </div>
          </div>
        </div>
      }
      @if (isList()) {
        <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add certificate</button></div>
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
  `,
})
export class CertificateEditor extends ItemsEditorBase {
  protected readonly itemType = 'certificate';
  protected readonly firstPart = 'subject';
  protected readonly parts = PARTS;

  protected subjectOf(node: FieldTree<unknown>): string {
    return member(node().value(), 'subject') ?? '';
  }

  /** The expiry date, when it is one, for the days tag in the card's head. */
  protected expiresOf(node: FieldTree<unknown>): string | null {
    const expires = member(node().value(), 'expiresOn');
    return expires && /^\d{4}-\d{2}-\d{2}$/.test(expires) ? expires : null;
  }
}
```

Create `client/src/app/fields/editors/contact.ts`:

```ts
import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { type FieldTree, FormField } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { asRecord, member } from '../values';
import { FieldErrorsView, FieldMarksView, part } from './editor-base';
import { ItemActions, ItemsEditorBase } from './items';

const TEXT_PARTS = ['name', 'role', 'phone', 'email', 'directoryUrl'] as const;

/** "DW" for Dana Whitfield. */
export function initials(name: string | null): string {
  return (name ?? '')
    .split(/\s+/)
    .filter((word) => word.length > 0)
    .slice(0, 2)
    .map((word) => word[0]!.toUpperCase())
    .join('');
}

/** "System owner · x4412 · dana.whitfield@riverton.example · Internal". */
export function contactMeta(value: unknown): string {
  const internal = asRecord(value)?.['isInternal'];
  return [member(value, 'role'), member(value, 'phone'), member(value, 'email'), internal === true ? 'Internal' : internal === false ? 'External' : null]
    .filter((part) => part !== null)
    .join(' · ');
}

/**
 * Contacts: a list of them in the order to call them (the sample's cards, moved with the arrows), each opened with Edit
 * into its form. A new contact, and any contact the API found a problem in, opens at once. A single contact field is
 * its form.
 */
@Component({
  selector: 'app-contact-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField, Icon, ItemActions, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (isList()) {
      <div class="subfield" [class.is-local]="marks()?.local">
        @if (!ariaLabel() && !field().alone) {
          <div class="subfield__k">
            <span class="flabel" [id]="id + '-label'">{{ field().label }}<app-field-marks [marks]="marks()" /></span>
          </div>
        }
        @if (nodes().length === 0) {
          <div class="emptybox">
            <span>No contacts yet. Add who to call first; the on-call panel lists them in this order.</span>
            <button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add contact</button>
          </div>
        } @else {
          <ul class="contacts" [attr.aria-label]="ariaLabel() ?? field().label">
            @for (row of rows(); track row.key; let i = $index) {
              @let node = row.node;
              @if (isOpen(node)) {
                <li class="cardfield" [id]="id + '-' + i">
                  <div class="cardfield__head">
                    <app-icon name="user" />
                    <span class="kind">Contact</span>
                    <span class="cs__name">{{ nameOf(node) || 'New contact' }}</span>
                    <span class="cardfield__end">
                      <app-item-actions [index]="i" [count]="nodes().length" [what]="nameOf(node) || 'contact ' + (i + 1)" (moved)="move(i, $event)" (removed)="remove(i)" />
                    </span>
                  </div>
                  <div class="cardfield__body fgrid">
                    <ng-container *ngTemplateOutlet="form; context: { $implicit: node, i }" />
                    <div class="span-2"><button class="btn btn--sm" type="button" (click)="close(node, i)" [disabled]="hasErrors(node)">Done</button></div>
                  </div>
                </li>
              } @else {
                <li class="contact" [id]="id + '-' + i">
                  <span class="avatar" aria-hidden="true">{{ initialsOf(node) }}</span>
                  <div>
                    <p class="contact__name">{{ nameOf(node) }}</p>
                    <p class="contact__meta">{{ metaOf(node) }}</p>
                  </div>
                  <app-item-actions [index]="i" [count]="nodes().length" [what]="nameOf(node)" (moved)="move(i, $event)" (removed)="remove(i)">
                    <button class="btn btn--icon btn--quiet" type="button" data-edit [attr.aria-label]="'Edit ' + nameOf(node)" (click)="open(node, i)"><app-icon name="edit" /></button>
                  </app-item-actions>
                </li>
              }
            }
          </ul>
          <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add contact</button></div>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    } @else {
      <fieldset class="field" [class.is-local]="marks()?.local">
        <legend class="flabel">{{ ariaLabel() ?? field().label }}<app-field-marks [marks]="marks()" /></legend>
        <div class="fgrid">
          <ng-container *ngTemplateOutlet="form; context: { $implicit: control(), i: 0 }" />
        </div>
        @if (field().help) {
          <p class="help">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </fieldset>
    }

    <ng-template #form let-node let-i="i">
      @for (key of parts; track key) {
        <div class="field">
          <label class="flabel" [for]="inputId(i, key)">
            {{ labelOf(key) }}
            @if (key === 'name') {
              <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span>
            }
          </label>
          <input class="input" [class.mono]="key === 'phone' || key === 'directoryUrl'" [id]="inputId(i, key)" [formField]="text(node, key)" [attr.aria-invalid]="partErrors(node, key).length > 0 || null" [attr.aria-describedby]="partErrors(node, key).length > 0 ? inputId(i, key) + '-err' : null" [attr.type]="key === 'email' ? 'email' : null" autocomplete="off" />
          <app-field-errors [for]="inputId(i, key) + '-err'" [errors]="partErrors(node, key)" />
        </div>
      }
      <div class="field">
        <span class="flabel">{{ labelOf('isInternal') }}</span>
        <label class="check radios">
          <input type="checkbox" [checked]="internal(node)" (change)="setInternal(node, $event)" />
          <span>Works for the county</span>
        </label>
      </div>
    </ng-template>
  `,
})
export class ContactEditor extends ItemsEditorBase {
  protected readonly itemType = 'contact';
  protected readonly firstPart = 'name';
  protected readonly parts = TEXT_PARTS;
  private readonly opened = signal<ReadonlySet<FieldTree<unknown>>>(new Set());

  protected nameOf(node: FieldTree<unknown>): string {
    return member(node().value(), 'name') ?? '';
  }

  protected initialsOf(node: FieldTree<unknown>): string {
    return initials(this.nameOf(node));
  }

  protected metaOf(node: FieldTree<unknown>): string {
    return contactMeta(node().value());
  }

  protected internal(node: FieldTree<unknown>): boolean {
    return asRecord(node().value())?.['isInternal'] === true;
  }

  protected setInternal(node: FieldTree<unknown>, event: Event): void {
    part(node, 'isInternal')!().value.set((event.target as HTMLInputElement).checked);
  }

  /** Whether the API found a problem anywhere in this contact. */
  protected hasErrors(node: FieldTree<unknown>): boolean {
    return node().errorSummary().length > 0;
  }

  /** A contact shows its form when it is new, opened with Edit, or has a problem to fix. */
  protected isOpen(node: FieldTree<unknown>): boolean {
    return this.opened().has(node) || this.nameOf(node) === '' || this.hasErrors(node);
  }

  /** A new contact stays open while it is filled in, until Done. */
  protected override add(): void {
    super.add();
    const added = this.nodes().at(-1);
    if (added) {
      this.opened.update((open) => new Set(open).add(added));
    }
  }

  protected open(node: FieldTree<unknown>, index: number): void {
    this.opened.update((open) => new Set(open).add(node));
    this.focusLater(`#${this.inputId(index, 'name')}`);
  }

  /** Closes a contact's form, and puts focus back on its Edit button. */
  protected close(node: FieldTree<unknown>, index: number): void {
    this.opened.update((open) => {
      const next = new Set(open);
      next.delete(node);
      return next;
    });
    this.focusLater(`#${this.id}-${index} [data-edit]`);
  }
}
```

Create `client/src/app/fields/editors/items.ts`:

```ts
import { ChangeDetectionStrategy, Component, Directive, ElementRef, Injector, afterNextRender, computed, inject, input, output, viewChild } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { FIELD_TYPE_REGISTRY, entryOf } from '../field-type';
import { partLabel } from '../part-labels';
import { asArray, asRecord } from '../values';
import { FieldEditorBase, as, item, messagesOf, part } from './editor-base';

/** The nodes of a list's items, in order. Signal forms follows each item, so a moved item keeps its node and messages. */
export function itemNodes(control: FieldTree<unknown>): FieldTree<unknown>[] {
  return asArray(control().value()).map((_, index) => item(control, index)!);
}

/** Adds an item at the end. */
export function addItem(control: FieldTree<unknown>, value: unknown): void {
  control().value.update((items) => [...asArray(items), value]);
}

/** Removes the item at an index. */
export function removeItem(control: FieldTree<unknown>, index: number): void {
  control().value.update((items) => asArray(items).filter((_, i) => i !== index));
}

/** Moves the item at an index up (-1) or down (+1). */
export function moveItem(control: FieldTree<unknown>, index: number, delta: -1 | 1): void {
  control().value.update((items) => {
    const list = [...asArray(items)];
    const target = index + delta;
    if (target < 0 || target >= list.length) {
      return list;
    }

    [list[index], list[target]] = [list[target], list[index]];
    return list;
  });
}

/**
 * Move up, move down and remove, for one item of a list or row of a table (the sample's arrows and bin). The first item
 * has no "up" and the last no "down"; a moved item keeps focus on the arrow that moved it, or on the other one when it
 * reaches an end.
 */
@Component({
  selector: 'app-item-actions',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="nowrap">
      @if (index() > 0) {
        <button class="btn btn--icon btn--quiet" type="button" #up [attr.aria-label]="'Move ' + what() + ' up'" (click)="move(-1)"><app-icon name="up" /></button>
      } @else {
        <span class="btn--icon btn--gap" aria-hidden="true"></span>
      }
      @if (index() < count() - 1) {
        <button class="btn btn--icon btn--quiet" type="button" #down [attr.aria-label]="'Move ' + what() + ' down'" (click)="move(1)"><app-icon name="dn" /></button>
      } @else {
        <span class="btn--icon btn--gap" aria-hidden="true"></span>
      }
      <ng-content />
      <button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="'Remove ' + what()" (click)="removed.emit()"><app-icon [name]="bin() ? 'trash' : 'x'" /></button>
    </span>
  `,
  styles: `:host { display: contents; }`,
})
export class ItemActions {
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly up = viewChild<ElementRef<HTMLButtonElement>>('up');
  private readonly down = viewChild<ElementRef<HTMLButtonElement>>('down');

  readonly index = input.required<number>();
  readonly count = input.required<number>();

  /** What the buttons move and remove: "row 2", "Dana Whitfield". */
  readonly what = input.required<string>();

  /** A bin rather than a cross, for table rows (as in the sample). */
  readonly bin = input(false);

  readonly moved = output<-1 | 1>();
  readonly removed = output<void>();

  protected move(delta: -1 | 1): void {
    this.moved.emit(delta);
    afterNextRender(
      () => {
        const same = delta < 0 ? this.up() : this.down();
        const other = delta < 0 ? this.down() : this.up();
        (same ?? other)?.nativeElement.focus();
        if (!same && !other) {
          this.host.nativeElement.parentElement?.focus();
        }
      },
      { injector: this.injector },
    );
  }
}

/**
 * What the editors of contacts, servers, certificates and secrets share: one of them, or a list of them (the list
 * editor hands such a list over whole, as the reading page does), with Add, move and remove, and focus put where the
 * person expects it afterwards.
 */
@Directive()
export abstract class ItemsEditorBase extends FieldEditorBase {
  private readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly injector = inject(Injector);
  protected readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** The type of the items ("server"). */
  protected abstract readonly itemType: string;

  /** The part a new item's form starts at ("host"). */
  protected abstract readonly firstPart: string;

  protected readonly isList = computed(() => Array.isArray(this.control()().value()));
  protected readonly nodes = computed(() => (this.isList() ? itemNodes(this.control()) : [this.control()]));

  /**
   * The items with the key their row is told apart by: the item's id when it has one (so a row keeps its inputs when
   * the record is read again after a save), otherwise its place. Read here, with the nodes, while they are current.
   */
  protected readonly rows = computed(() => {
    const values = this.isList() ? asArray(this.control()().value()) : [this.control()().value()];
    return this.nodes().map((node, index) => {
      const id = asRecord(values[index])?.['id'];
      return { node, key: typeof id === 'string' ? id : index };
    });
  });
  protected readonly errors = computed(() => messagesOf(this.control()));

  protected labelOf(key: string): string {
    return partLabel(this.itemType, key);
  }

  protected text(node: FieldTree<unknown>, key: string): FieldTree<string> {
    return as<string>(part(node, key));
  }

  protected partErrors(node: FieldTree<unknown>, key: string): string[] {
    return messagesOf(part(node, key));
  }

  /** The id of an item's input for a part ("fe-3-0-host"), which labels, messages and focus refer to. */
  protected inputId(index: number, key: string): string {
    return `${this.id}-${index}-${key}`;
  }

  protected add(): void {
    const shape = { key: this.field().key, label: this.field().label, type: this.itemType };
    addItem(this.control(), entryOf(this.types, this.itemType).toDraft(null, shape, this.types));
    this.focusLater(`#${this.inputId(this.nodes().length - 1, this.firstPart)}`);
  }

  protected move(index: number, delta: -1 | 1): void {
    moveItem(this.control(), index, delta);
  }

  /** Removes an item, and puts focus on the Add button that is left. */
  protected remove(index: number): void {
    removeItem(this.control(), index);
    this.focusLater('[data-add]');
  }

  protected focusLater(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
```

Create `client/src/app/fields/editors/record-link.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { RecordNames } from '../../shared/record-names.service';
import { SystemChoices } from '../../shared/system-choices.service';
import { partLabel } from '../part-labels';
import { member } from '../values';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf, part } from './editor-base';

/**
 * A reference to another record (`{ recordId, linkType }`): a system chosen by name, and how it is related. The choice
 * lists active systems; a value that points at a component or an archived system keeps it, under its name.
 */
@Component({
  selector: 'app-record-link-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="field" [class.is-local]="marks()?.local" [attr.aria-describedby]="describedBy()">
      @if (ariaLabel(); as name) {
        <legend class="sr-only">{{ name }}</legend>
      } @else {
        <legend class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></legend>
      }
      <div class="fgrid" [class.fgrid--tight]="ariaLabel()">
        <div class="field">
          <label [class]="ariaLabel() ? 'sr-only' : 'help'" [for]="id + '-record'">{{ labels.recordId }}</label>
          <span class="select select--block">
            <select [id]="id + '-record'" [formField]="recordId()" [attr.aria-invalid]="recordErrors().length > 0 || null" [attr.aria-describedby]="recordErrors().length > 0 ? id + '-record-err' : null">
              <option value="">Choose a system</option>
              @for (choice of choices(); track choice.id) {
                <option [value]="choice.id">{{ choice.name }}</option>
              }
            </select>
            <app-icon name="down" size="xs" />
          </span>
          <app-field-errors [for]="id + '-record-err'" [errors]="recordErrors()" />
        </div>
        <div class="field">
          <label [class]="ariaLabel() ? 'sr-only' : 'help'" [for]="id + '-type'">{{ labels.linkType }}</label>
          <span class="select select--block">
            <select [id]="id + '-type'" [formField]="linkType()" [attr.aria-invalid]="typeErrors().length > 0 || null" [attr.aria-describedby]="typeErrors().length > 0 ? id + '-type-err' : null">
              <option value="">No link type</option>
              @for (type of linkTypes(); track type.code) {
                <option [value]="type.code">{{ type.label }}</option>
              }
            </select>
            <app-icon name="down" size="xs" />
          </span>
          <app-field-errors [for]="id + '-type-err'" [errors]="typeErrors()" />
        </div>
      </div>
      @if (systems.failed()) {
        <p class="help">The list of systems didn’t load. <button class="linkbtn" type="button" (click)="systems.reload()">Try again</button></p>
      }
      @if (field().help && !ariaLabel()) {
        <p class="help" [id]="id + '-help'">{{ field().help }}</p>
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </fieldset>
  `,
})
export class RecordLinkEditor extends FieldEditorBase {
  protected readonly systems = inject(SystemChoices);
  private readonly lookups = inject(LookupsService);
  private readonly names = inject(RecordNames);

  protected readonly labels = { recordId: partLabel('recordLink', 'recordId'), linkType: partLabel('recordLink', 'linkType') };
  protected readonly recordId = computed(() => as<string>(part(this.control(), 'recordId')));
  protected readonly linkType = computed(() => as<string>(part(this.control(), 'linkType')));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly recordErrors = computed(() => messagesOf(part(this.control(), 'recordId')));
  protected readonly typeErrors = computed(() => messagesOf(part(this.control(), 'linkType')));
  protected readonly describedBy = computed(() => describedBy(this.field().help && !this.ariaLabel() && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));

  /** The name of the record the value points at, when it isn't an active system. */
  private readonly other = signal<{ readonly id: string; readonly name: string } | null>(null);

  private readonly current = computed(() => member(this.control()().value(), 'recordId'));

  protected readonly choices = computed(() => {
    const systems = this.systems.systems();
    const current = this.current();
    const other = this.other();
    return current && !systems.some((s) => s.id.toLowerCase() === current.toLowerCase())
      ? [...systems, { id: current, name: other?.id === current ? other.name : current }]
      : systems;
  });

  protected readonly linkTypes = computed(() => {
    const current = member(this.control()().value(), 'linkType');
    return this.lookups.values('LinkType').filter((type) => type.isActive || type.code === current);
  });

  constructor() {
    super();
    effect(() => {
      const current = this.current();
      if (current && this.systems.systems().length > 0 && !this.systems.systems().some((s) => s.id.toLowerCase() === current.toLowerCase())) {
        void this.names.find(current).then((found) => {
          if (found) {
            this.other.set({ id: current, name: found.kind === 'component' ? `${found.name} (component)` : found.name });
          }
        });
      }
    });
  }
}
```

Create `client/src/app/fields/editors/secret.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { type FieldTree, FormField } from '@angular/forms/signals';
import { ExpiryStamp } from '../../shared/expiry-tag';
import { Icon } from '../../shared/icon';
import { EditContext } from '../edit-context';
import { asRecord, member } from '../values';
import { FieldErrorsView, FieldMarksView } from './editor-base';
import { ItemActions, ItemsEditorBase } from './items';

/** The parts of a secret's form, in the sample's order. */
const PARTS = [
  { key: 'name', mono: true, required: true, date: false },
  { key: 'usedBy', mono: false, required: false, date: false },
  { key: 'location', mono: true, required: false, date: false },
  { key: 'expiresOn', mono: false, required: false, date: true },
  { key: 'owner', mono: false, required: false, date: false },
] as const;

/**
 * Secrets as the sample's cards: name, used by, vault location, expiry and owner, and the value. The value is never
 * part of the record: one typed here waits on the page (EditContext.secrets) until the record is saved, and is then
 * stored on its own. A value that wasn't stored stays here, with what went wrong and "Try again".
 */
@Component({
  selector: 'app-secret-editor',
  imports: [ExpiryStamp, FieldErrorsView, FieldMarksView, FormField, Icon, ItemActions],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="subfield" [class.is-local]="marks()?.local">
      @if (!ariaLabel() && !field().alone) {
        <div class="subfield__k"><span class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></span></div>
      }
      @if (nodes().length === 0) {
        <div class="emptybox"><span>No secrets.</span></div>
      }
      @for (row of rows(); track row.key; let i = $index) {
        @let node = row.node;
        <div class="cardfield" [class.is-failed]="pending(node)?.state === 'failed'" [id]="id + '-' + i" role="group" [attr.aria-labelledby]="id + '-' + i + '-name'">
          <div class="cardfield__head">
            <app-icon name="key" />
            <span class="kind">Secret</span>
            <span class="cs__name" [id]="id + '-' + i + '-name'">{{ nameOf(node) || 'New secret' }}</span>
            <span class="cardfield__end">
              @if (pending(node)?.state === 'failed') {
                <span class="stag stag--crit"><span><app-icon name="alert" size="xs" />Value not stored</span></span>
              }
              @if (expiresOf(node); as expires) {
                <app-expiry-stamp [expiresOn]="expires" />
              }
              @if (isList()) {
                <app-item-actions [index]="i" [count]="nodes().length" [what]="nameOf(node) || 'secret ' + (i + 1)" (moved)="move(i, $event)" (removed)="remove(i)" />
              }
            </span>
          </div>
          <div class="cardfield__body fgrid">
            @for (part of parts; track part.key) {
              <div class="field">
                <label class="flabel" [for]="inputId(i, part.key)">
                  {{ labelOf(part.key) }}
                  @if (part.required) {
                    <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span>
                  }
                </label>
                <input class="input" [class.mono]="part.mono" [attr.type]="part.date ? 'date' : null" [id]="inputId(i, part.key)" [formField]="text(node, part.key)" [attr.aria-invalid]="partErrors(node, part.key).length > 0 || null" [attr.aria-describedby]="partErrors(node, part.key).length > 0 ? inputId(i, part.key) + '-err' : null" autocomplete="off" />
                <app-field-errors [for]="inputId(i, part.key) + '-err'" [errors]="partErrors(node, part.key)" />
              </div>
            }
            <div class="field span-2">
              <span class="flabel">Value</span>
              @let state = pending(node)?.state;
              @if (state === 'failed') {
                <div class="vfail" role="alert">
                  <app-icon name="alert" />
                  <strong [id]="inputId(i, 'value') + '-fail'" tabindex="-1">The new value wasn’t stored</strong>
                  <span>The rest of the record was saved, but sending this value failed: {{ pending(node)?.problem }} VITALS still holds the old value. Your new value is kept below until you leave this page.</span>
                  <span class="actions"><button class="btn btn--sm" type="button" (click)="context.retrySecrets()"><app-icon name="retry" size="xs" />Try again</button></span>
                </div>
              } @else if (state === 'stored') {
                <p class="vok" role="status"><app-icon name="check" size="xs" />Stored the new value of {{ nameOf(node) }} just now.</p>
              }
              @if (state === 'stored' || (state === undefined && hasStoredValue(node) && !opened(node))) {
                <div class="vstate">
                  <span class="stag stag--quiet"><span><app-icon name="lock" size="xs" />Value stored</span></span>
                  <button class="btn btn--sm" type="button" (click)="open(node, i)">Replace value</button>
                </div>
              } @else if (state === undefined && !opened(node)) {
                <label class="check">
                  <input type="checkbox" (change)="open(node, i)" />
                  <span>Store the value in VITALS<small>Encrypted. Every reveal is logged with the viewer’s name.</small></span>
                </label>
              } @else {
                <label class="help" [for]="inputId(i, 'value')">New value</label>
                <div class="affix">
                  <input class="input mono" [type]="shown(node) ? 'text' : 'password'" [id]="inputId(i, 'value')" [value]="pending(node)?.value ?? ''" (input)="typeValue(node, $event)" autocomplete="new-password" data-1p-ignore data-lpignore="true" data-bwignore spellcheck="false" [attr.aria-describedby]="inputId(i, 'value') + '-help'" />
                  <button class="btn" type="button" [attr.aria-pressed]="shown(node)" (click)="toggleShown(node)">
                    <app-icon [name]="shown(node) ? 'eyeoff' : 'eye'" /><span>{{ shown(node) ? 'Hide' : 'Show' }}</span>
                  </button>
                </div>
                <p class="help" [id]="inputId(i, 'value') + '-help'">
                  {{ state === 'failed' ? 'Kept in this page only. It is not stored anywhere until “Try again” succeeds.' : 'Stored, encrypted, when you save. The current value stays until then.' }}
                </p>
              }
            </div>
          </div>
        </div>
      }
      @if (isList()) {
        <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add secret</button></div>
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
  `,
})
export class SecretEditor extends ItemsEditorBase {
  protected readonly context = inject(EditContext);

  protected readonly itemType = 'secret';
  protected readonly firstPart = 'name';
  protected readonly parts = PARTS;

  /** Secrets whose value input is open (Replace value, or Store the value). */
  private readonly openValues = signal<ReadonlySet<string>>(new Set());

  /** Secrets whose new value is shown in clear, until "Hide". */
  private readonly clear = signal<ReadonlySet<string>>(new Set());

  /** The record's field the secrets live in: its key addresses their stored values. */
  private readonly fieldKey = computed(() => this.field().key);

  protected nameOf(node: FieldTree<unknown>): string {
    return member(node().value(), 'name') ?? '';
  }

  private idOf(node: FieldTree<unknown>): string {
    return member(node().value(), 'id') ?? '';
  }

  protected hasStoredValue(node: FieldTree<unknown>): boolean {
    return asRecord(node().value())?.['hasStoredValue'] === true;
  }

  protected expiresOf(node: FieldTree<unknown>): string | null {
    const expires = member(node().value(), 'expiresOn');
    return expires && /^\d{4}-\d{2}-\d{2}$/.test(expires) ? expires : null;
  }

  protected pending(node: FieldTree<unknown>) {
    return this.context.secrets.get(this.fieldKey(), this.idOf(node));
  }

  protected opened(node: FieldTree<unknown>): boolean {
    return this.openValues().has(this.idOf(node));
  }

  protected shown(node: FieldTree<unknown>): boolean {
    return this.clear().has(this.idOf(node));
  }

  /** Opens the value input (after "Replace value" or "Store the value in VITALS") and puts focus in it. */
  protected open(node: FieldTree<unknown>, index: number): void {
    if (this.pending(node)?.state === 'stored') {
      this.context.secrets.discard(this.fieldKey(), this.idOf(node));
    }

    this.openValues.update((ids) => new Set(ids).add(this.idOf(node)));
    this.focusLater(`#${this.inputId(index, 'value')}`);
  }

  protected typeValue(node: FieldTree<unknown>, event: Event): void {
    this.context.secrets.type(this.fieldKey(), this.idOf(node), (event.target as HTMLInputElement).value);
  }

  protected toggleShown(node: FieldTree<unknown>): void {
    const id = this.idOf(node);
    this.clear.update((ids) => {
      const next = new Set(ids);
      if (next.has(id)) {
        next.delete(id);
      } else {
        next.add(id);
      }

      return next;
    });
  }
}
```

Create `client/src/app/fields/editors/server.ts`:

```ts
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { type FieldTree, FormField } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { member } from '../values';
import { FieldErrorsView, FieldMarksView } from './editor-base';
import { ItemActions, ItemsEditorBase } from './items';

/** The columns of the server table, with the classes the sample sizes them by. */
const COLUMNS = [
  { key: 'host', css: 'col-host', mono: true },
  { key: 'ips', css: 'col-ip', mono: true },
  { key: 'role', css: 'col-role', mono: false },
  { key: 'url', css: 'col-url', mono: true },
] as const;

/**
 * Servers, as the sample's editable table: environment, host name, IP addresses (several separated by commas), role and
 * URL on one row, moved with the arrows. A server's notes open under its row. A single server field is one row.
 */
@Component({
  selector: 'app-server-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField, Icon, ItemActions, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="subfield" [class.is-local]="marks()?.local">
      @if (!ariaLabel() && !field().alone) {
        <div class="subfield__k"><span class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></span></div>
      }
      @if (nodes().length === 0) {
        <div class="emptybox">
          <span>No servers yet. Add the production servers first; the on-call panel shows the first production URL.</span>
          <button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add server</button>
        </div>
      } @else {
        <table class="etable">
          <caption class="sr-only">{{ ariaLabel() ?? field().label }}</caption>
          <thead>
            <tr>
              <th class="col-env" scope="col">{{ labelOf('environment') }}</th>
              <th class="col-host" scope="col">{{ labelOf('host') }} <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></th>
              <th class="col-ip" scope="col">{{ labelOf('ips') }}</th>
              <th scope="col">{{ labelOf('role') }}</th>
              <th scope="col">{{ labelOf('url') }}</th>
              <th class="col-act" scope="col"><span class="sr-only">Notes, order and remove</span></th>
            </tr>
          </thead>
          @for (row of rows(); track row.key; let i = $index) {
            @let node = row.node;
            <tbody>
              <tr [id]="id + '-' + i">
                <td class="col-env" [attr.data-label]="labelOf('environment')">
                  <span class="select select--block">
                    <select [formField]="text(node, 'environment')" [attr.aria-label]="labelOf('environment') + ', row ' + (i + 1)" [attr.aria-invalid]="partErrors(node, 'environment').length > 0 || null" [id]="inputId(i, 'environment')" [attr.aria-describedby]="partErrors(node, 'environment').length > 0 ? inputId(i, 'environment') + '-err' : null">
                      <option value="">—</option>
                      @for (environment of environments(node); track environment.code) {
                        <option [value]="environment.code">{{ environment.label }}</option>
                      }
                    </select>
                    <app-icon name="down" size="xs" />
                  </span>
                  <app-field-errors [for]="inputId(i, 'environment') + '-err'" [errors]="partErrors(node, 'environment')" />
                </td>
                @for (column of columns; track column.key) {
                  <td [class]="column.css" [attr.data-label]="labelOf(column.key)">
                    <input class="input" [class.mono]="column.mono" [id]="inputId(i, column.key)" [formField]="text(node, column.key)" [attr.aria-label]="labelOf(column.key) + ', row ' + (i + 1)" [attr.aria-invalid]="partErrors(node, column.key).length > 0 || null" [attr.aria-describedby]="partErrors(node, column.key).length > 0 ? inputId(i, column.key) + '-err' : null" autocomplete="off" />
                    <app-field-errors [for]="inputId(i, column.key) + '-err'" [errors]="partErrors(node, column.key)" />
                  </td>
                }
                <td class="col-act">
                  @if (isList()) {
                    <app-item-actions [index]="i" [count]="nodes().length" [what]="'row ' + (i + 1)" [bin]="true" (moved)="move(i, $event)" (removed)="remove(i)">
                      <ng-container *ngTemplateOutlet="notesButton; context: { $implicit: node, i }" />
                    </app-item-actions>
                  } @else {
                    <ng-container *ngTemplateOutlet="notesButton; context: { $implicit: node, i }" />
                  }
                </td>
              </tr>
              @if (notesShown(node)) {
                <tr class="etable__notes">
                  <td colspan="6" [attr.data-label]="labelOf('notes')">
                    <textarea class="textarea" rows="2" [id]="inputId(i, 'notes')" [formField]="text(node, 'notes')" [attr.aria-label]="labelOf('notes') + ', row ' + (i + 1)" [attr.aria-invalid]="partErrors(node, 'notes').length > 0 || null" [attr.aria-describedby]="partErrors(node, 'notes').length > 0 ? inputId(i, 'notes') + '-err' : null"></textarea>
                    <app-field-errors [for]="inputId(i, 'notes') + '-err'" [errors]="partErrors(node, 'notes')" />
                  </td>
                </tr>
              }
            </tbody>
          }
        </table>
        @if (isList()) {
          <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add server</button></div>
        }
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>

    <ng-template #notesButton let-node let-i="i">
      <button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="labelOf('notes') + ', row ' + (i + 1)" [attr.aria-expanded]="notesShown(node)" [attr.aria-controls]="notesShown(node) ? inputId(i, 'notes') : null" (click)="toggleNotes(node, i)">
        <app-icon name="edit" />
      </button>
    </ng-template>
  `,
})
export class ServerEditor extends ItemsEditorBase {
  private readonly lookups = inject(LookupsService);

  protected readonly itemType = 'server';
  protected readonly firstPart = 'host';
  protected readonly columns = COLUMNS;
  private readonly openNotes = signal<ReadonlySet<FieldTree<unknown>>>(new Set());

  /** The active environments to choose from, and the server's own even if it has been retired since. */
  protected environments(node: FieldTree<unknown>): readonly { readonly code: string; readonly label: string }[] {
    const current = member(node().value(), 'environment');
    const offered = this.lookups.values('Environment').filter((environment) => environment.isActive || environment.code === current);
    return current && !offered.some((environment) => environment.code === current) ? [...offered, { code: current, label: current }] : offered;
  }

  protected notesShown(node: FieldTree<unknown>): boolean {
    return this.openNotes().has(node) || member(node().value(), 'notes') !== null || this.partErrors(node, 'notes').length > 0;
  }

  protected toggleNotes(node: FieldTree<unknown>, index: number): void {
    const open = !this.openNotes().has(node);
    this.openNotes.update((nodes) => {
      const next = new Set(nodes);
      if (open) {
        next.add(node);
      } else {
        next.delete(node);
      }

      return next;
    });
    if (open) {
      this.focusLater(`#${this.inputId(index, 'notes')}`);
    }
  }
}
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  recordLink: {
    display: RecordLinkDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'recordId') === null,
    layout: inline,
```

with:

```ts
  recordLink: {
    display: RecordLinkDisplay,
    editor: () => import('./editors/record-link').then((m) => m.RecordLinkEditor),
    isEmpty: (value) => member(value, 'recordId') === null,
    layout: inline,
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  attachment: {
    display: AttachmentDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => asArray(asRecord(value)?.['attachmentIds']).length === 0,
    layout: wide,
```

with:

```ts
  attachment: {
    display: AttachmentDisplay,
    editor: () => import('./editors/attachment').then((m) => m.AttachmentEditor),
    isEmpty: (value) => asArray(asRecord(value)?.['attachmentIds']).length === 0,
    layout: wide,
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  contact: {
    display: ContactDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'name') === null,
    layout: block,
```

with:

```ts
  contact: {
    display: ContactDisplay,
    editor: () => import('./editors/contact').then((m) => m.ContactEditor),
    isEmpty: (value) => member(value, 'name') === null,
    layout: block,
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  server: {
    display: ServerDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'host') === null,
    layout: block,
```

with:

```ts
  server: {
    display: ServerDisplay,
    editor: () => import('./editors/server').then((m) => m.ServerEditor),
    isEmpty: (value) => member(value, 'host') === null,
    layout: block,
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  certificate: {
    display: CertificateDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'subject') === null,
    layout: block,
```

with:

```ts
  certificate: {
    display: CertificateDisplay,
    editor: () => import('./editors/certificate').then((m) => m.CertificateEditor),
    isEmpty: (value) => member(value, 'subject') === null,
    layout: block,
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  secret: {
    display: SecretDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => member(value, 'name') === null,
    layout: block,
```

with:

```ts
  secret: {
    display: SecretDisplay,
    editor: () => import('./editors/secret').then((m) => m.SecretEditor),
    isEmpty: (value) => member(value, 'name') === null,
    layout: block,
```

In `client/src/app/shared/expiry-tag.ts`, replace:

```ts
  );
}
```

with:

```ts
  );
}

/**
 * The small "Expires 12 d" tag of an editor's card head (the 2b samples): shown only within 30 days or once past, red up
 * to 7 days, amber up to 30.
 */
@Component({
  selector: 'app-expiry-stamp',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (days() <= 30) {
      <span class="stag" [class.stag--crit]="days() <= 7" [class.stag--warn]="days() > 7">
        <span>{{ days() < 0 ? 'Expired' : 'Expires' }}</span><span>{{ shown() }} d</span>
      </span>
    }
  `,
})
export class ExpiryStamp {
  private readonly now = inject(CLOCK);

  /** The expiry date, "2026-10-15". */
  readonly expiresOn = input.required<string>();

  protected readonly days = computed(() => daysFrom(this.now(), this.expiresOn()));
  protected readonly shown = computed(() => Math.abs(this.days()));
}
```

Create `client/src/app/shared/system-choices.service.ts`:

```ts
import { httpResource } from '@angular/common/http';
import { Injectable, computed } from '@angular/core';
import { apiBase, type SystemListPage } from '../api/types';

/** The most systems the API returns in one page. */
const MOST = 200;

/**
 * The active systems by name, for a "Link to a system" field's choice: read when an editor on the page first needs
 * them, once per edit page (which provides this), so systems created or archived since are known next time. The API's
 * largest page (200) covers a department's catalogue; a field linked to a record not among them (a component, or an
 * archived system) keeps it and names it.
 */
@Injectable()
export class SystemChoices {
  private readonly page = httpResource<SystemListPage>(() => ({ url: `${apiBase}/systems`, params: { pageSize: MOST } }));

  readonly systems = computed(() => (this.page.hasValue() ? (this.page.value()?.items ?? []).map((s) => ({ id: s.id, name: s.name })) : []));
  readonly failed = computed(() => this.page.status() === 'error');

  reload(): void {
    this.page.reload();
  }
}
```

In `client/src/styles/edit.css`, replace:

```css
/* Added for the built editors: parts of one value side by side in a list row or a table cell */
.fgrid--tight { gap: var(--s-2); }
```

with:

```css
/* Added for the built editors: parts of one value side by side in a list row or a table cell */
.fgrid--tight { gap: var(--s-2); }

/* Added for the built editors: the shared pieces the samples style elsewhere (the avatar of the top bar, nowrap), the
   space a missing move arrow keeps, a server's notes under its row, and an attachment field's files */
.nowrap { white-space: nowrap; }
.avatar {
  width: var(--avatar); height: var(--avatar); display: grid; place-items: center; flex: none;
  background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1);
  font: 700 var(--fs-md)/1 var(--f-label); letter-spacing: var(--tracking-label);
}
.btn--gap { display: inline-block; vertical-align: middle; }
.etable__notes td { padding-top: 0; }
.choices { display: flex; flex-direction: column; gap: var(--s-2); }
@media (max-width: 700px) {
  .etable tr.etable__notes { display: block; padding-top: 0; }
  /* On a phone the environment and the IP addresses share a row at full width (the sample's column widths shrank them) */
  .etable td.col-env, .etable td.col-ip { width: auto; }
}
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  399 passed (399)
All files pass linting.
index.html has no inline scripts or event handlers.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/fields/editors/attachment.ts \
  client/src/app/fields/editors/certificate.ts \
  client/src/app/fields/editors/composite-editors.spec.ts \
  client/src/app/fields/editors/contact.ts \
  client/src/app/fields/editors/items.ts \
  client/src/app/fields/editors/record-link.ts \
  client/src/app/fields/editors/secret.ts \
  client/src/app/fields/editors/server.ts \
  client/src/app/fields/editors/testing.ts \
  client/src/app/fields/field-types.ts \
  client/src/app/shared/expiry-tag.ts \
  client/src/app/shared/system-choices.service.ts \
  client/src/styles/edit.css
git commit -m "feat(client): editors for contacts, servers, certificates, secrets, attachments and links to a system

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: Editors for lists and tables

A list of servers, contacts, certificates or secrets is handed to that type's editor whole; any other list is a row per item, each with its type's editor, moved with the arrows. A table edits its cells by their columns' types. A list or table this version can't edit is shown read-only and kept as it is.

**Files:**
- Create: `client/src/app/fields/editors/list.ts`, `client/src/app/fields/editors/table.ts`
- Modify: `client/src/app/fields/editors/items.ts`, `client/src/app/fields/field-types.ts`, `client/src/styles/edit.css`
- Test: `client/src/app/fields/editors/collection-editors.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/fields/editors/collection-editors.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import type { LookupValue } from '../../api/types';
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { words } from '../../testing';
import { EditContext } from '../edit-context';
import { provideFieldTypes } from '../field-types';
import { TestEditContext, part, placeErrors, renderEditor, typeInto } from './testing';

const environments: LookupValue[] = [{ code: 'Production', label: 'Production', sortOrder: 10, isActive: true, reviewCycleDays: null, inverseLabel: null }];
const plain = (value: unknown) => JSON.parse(JSON.stringify(value)) as unknown;

describe('lists and tables', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideFieldTypes(),
        { provide: EditContext, useClass: TestEditContext },
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: LookupsService, useValue: { values: () => environments, label: (_c: string, code: string) => code } },
      ],
    });
  });

  it('edits a list of links one row each, named for their place', async () => {
    const editor = await renderEditor(
      'list',
      [
        { id: 'r-1', url: 'https://git.riverton.example/hr/harbor-sync', label: 'harbor-sync' },
        { id: 'r-2', url: 'https://git.riverton.example/hr/payroll-export' },
      ],
      { label: 'Repositories', settings: { itemType: 'url' }, help: 'Where the code lives.' },
    );
    const rows = [...editor.element.querySelectorAll('li.lrow')];

    expect(words(editor.element.querySelector('legend'))).toBe('Repositories');
    expect(rows).toHaveLength(2);
    expect(rows[1]!.querySelector('input.mono')!.getAttribute('aria-label')).toBe('Repositories, item 2, Address');
    expect(words(editor.element.querySelector('.help'))).toBe('Where the code lives.');

    typeInto(rows[1]!.querySelector<HTMLInputElement>('input:not(.mono)')!, 'payroll-export');
    expect(plain(editor.value())).toEqual([
      { id: 'r-1', url: 'https://git.riverton.example/hr/harbor-sync', label: 'harbor-sync' },
      { id: 'r-2', url: 'https://git.riverton.example/hr/payroll-export', label: 'payroll-export' },
    ]);
  });

  it('adds, moves and removes a list’s items', async () => {
    const editor = await renderEditor('list', ['10.20.4.11'], { label: 'Allowed addresses', settings: { itemType: 'ipAddress' } });

    [...editor.element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Add IP address')!.click();
    await editor.settle();
    await vi.waitFor(() => expect(document.activeElement?.getAttribute('aria-label')).toBe('Allowed addresses, item 2'));
    typeInto(document.activeElement as HTMLInputElement, '10.20.4.12');

    editor.element.querySelector<HTMLButtonElement>('[aria-label="Move item 2 up"]')!.click();
    await editor.settle();
    expect(editor.value()).toEqual(['10.20.4.12', '10.20.4.11']);

    editor.element.querySelector<HTMLButtonElement>('[aria-label="Remove item 1"]')!.click();
    await editor.settle();
    expect(editor.value()).toEqual(['10.20.4.11']);
  });

  it('hands a list of servers to the server editor whole', async () => {
    const editor = await renderEditor('list', [{ id: 's-1', host: 'hrapp-p01', environment: 'Production' }], {
      label: 'Servers',
      settings: { itemType: 'server' },
      alone: true,
    });

    expect(editor.element.querySelector('app-server-editor table.etable')).not.toBeNull();
    expect(editor.element.querySelector<HTMLInputElement>('input[id$="-host"]')!.value).toBe('hrapp-p01');
  });

  it('keeps a list whose item type it doesn’t know as it is', async () => {
    const editor = await renderEditor('list', [{ beams: 3 }], { label: 'Projectors', settings: { itemType: 'hologram' } });

    expect(editor.element.querySelector('pre')?.textContent).toContain('"beams": 3');
    expect(editor.element.querySelector('input')).toBeNull();
  });

  const columns = [
    { key: 'port', label: 'Port', type: 'number' },
    { key: 'host', label: 'Host', type: 'hostName' },
    { key: 'open', label: 'Open', type: 'checkbox' },
  ];

  it('edits a table’s cells by their columns’ types', async () => {
    const editor = await renderEditor('table', [{ id: 't-1', port: 443, host: 'harbor.riverton.example', open: true }], { label: 'Ports', settings: { columns } });
    const row = editor.element.querySelector('tbody tr')!;

    expect([...editor.element.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Port', 'Host', 'Open', 'Order and remove']);
    expect(row.querySelector<HTMLInputElement>('input[type=number]')!.value).toBe('443');
    expect(row.querySelector<HTMLInputElement>('input[type=checkbox]')!.checked).toBe(true);
    expect(row.querySelector('input.mono')!.getAttribute('aria-label')).toBe('Host, row 1');

    typeInto(row.querySelector<HTMLInputElement>('input[type=number]')!, '8443');
    expect(plain(editor.value())).toEqual([{ id: 't-1', port: 8443, host: 'harbor.riverton.example', open: true }]);
  });

  it('adds a row with an id and every cell, and shows a cell’s message in it', async () => {
    const editor = await renderEditor('table', [], { label: 'Ports', settings: { columns } });
    expect(words(editor.element.querySelector('.emptybox'))).toBe('No rows yet. Add row');

    editor.element.querySelector<HTMLButtonElement>('.emptybox button')!.click();
    await editor.settle();
    expect(plain(editor.value())).toEqual([{ id: expect.stringMatching(/^[0-9a-f-]{36}$/), port: null, host: '', open: null }]);

    await placeErrors(editor.form, [{ node: part(part(editor.control, '0'), 'host'), message: 'harbor_x is not a valid host name.' }]);
    await editor.settle();
    expect(words(editor.element.querySelector('tbody .ferror'))).toBe('harbor_x is not a valid host name.');
  });

  it('keeps a table with a column it doesn’t know as it is', async () => {
    const editor = await renderEditor('table', [{ id: 't-1', x: 1 }], { label: 'Odd', settings: { columns: [{ key: 'x', label: 'X', type: 'hologram' }] } });

    expect(editor.element.querySelector('pre')).not.toBeNull();
    expect(editor.element.querySelector('table')).toBeNull();
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/fields/editors/collection-editors.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
      Tests  5 failed | 2 passed (7)
```

Lists and tables still load the read-only editor of Task 1; the two tests that pass check what stays read-only.

- [ ] **Step 3: Implement**

In `client/src/app/fields/editors/items.ts`, replace:

```ts
  }

  protected focusLater(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
```

with:

```ts
  }

  /** Puts focus on an element once it is on the page (an item's editor may still be loading). */
  protected focusLater(selector: string): void {
    afterNextRender(() => this.focusWhenThere(selector, 20), { injector: this.injector });
  }

  private focusWhenThere(selector: string, tries: number): void {
    const target = this.host.nativeElement.querySelector<HTMLElement>(selector);
    if (target) {
      target.focus();
    } else if (tries > 0) {
      setTimeout(() => this.focusWhenThere(selector, tries - 1), 25);
    }
  }
}
```

Create `client/src/app/fields/editors/list.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Icon } from '../../shared/icon';
import { FieldEditor } from '../field-editor';
import { type EditField, FIELD_TYPE_REGISTRY, entryOf, isKnownType } from '../field-type';
import { itemShape } from '../types/list';
import { FieldErrorsView, FieldMarksView, describedBy } from './editor-base';
import { ItemActions, ItemsEditorBase, addItem } from './items';
import { UnknownEditor } from './unknown';

/** What "Add …" adds, by item type. */
const NOUNS: Readonly<Record<string, string>> = {
  text: 'line',
  richText: 'entry',
  number: 'number',
  date: 'date',
  url: 'link',
  ipAddress: 'IP address',
  hostName: 'host name',
  externalReference: 'reference',
  recordLink: 'link to a system',
  attachment: 'files',
};

/**
 * A list of one type of value. Items whose type brings its own table or cards (servers, contacts, certificates and
 * secrets) are edited by that type's editor, all together, as the reading page shows them; any other item is a row
 * with its own editor, moved with the arrows. A list whose item type this version can't edit is kept as it is.
 */
@Component({
  selector: 'app-list-editor',
  imports: [FieldEditor, FieldErrorsView, FieldMarksView, Icon, ItemActions, UnknownEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (!editable()) {
      <app-unknown-editor [field]="field()" [control]="control()" [marks]="marks()" [ariaLabel]="ariaLabel()" />
    } @else if (block()) {
      <app-field-editor [field]="itemField()" [control]="control()" [marks]="marks()" [ariaLabel]="ariaLabel()" />
    } @else {
      <fieldset class="field" [class.is-local]="marks()?.local" [attr.aria-describedby]="describedBy()">
        @if (ariaLabel(); as name) {
          <legend class="sr-only">{{ name }}</legend>
        } @else {
          <legend class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></legend>
        }
        @if (nodes().length === 0) {
          <div class="emptybox">
            <span>Nothing in this list yet.</span>
            <button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add {{ noun() }}</button>
          </div>
        } @else {
          <ol class="lrows">
            @for (row of rows(); track row.key; let i = $index) {
              @let node = row.node;
              <li class="lrow" [id]="id + '-' + i">
                <app-field-editor [field]="itemField()" [control]="node" [ariaLabel]="field().label + ', item ' + (i + 1)" />
                <app-item-actions [index]="i" [count]="nodes().length" [what]="'item ' + (i + 1)" (moved)="move(i, $event)" (removed)="remove(i)" />
              </li>
            }
          </ol>
          <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add {{ noun() }}</button></div>
        }
        @if (field().help && !ariaLabel()) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </fieldset>
    }
  `,
})
export class ListEditor extends ItemsEditorBase {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);

  private readonly item = computed(() => itemShape(this.field()));
  protected readonly itemType = 'list';
  protected readonly firstPart = '';

  /** The items' field: the list's own key, label and help, with the item type and its settings. */
  protected readonly itemField = computed<EditField>(() => ({ ...this.field(), type: this.item().type, settings: this.item().settings }));

  protected readonly editable = computed(() => isKnownType(this.registry, this.item().type) && this.item().type !== 'list' && this.item().type !== 'table');
  protected readonly block = computed(() => entryOf(this.registry, this.item().type).layout(this.item(), this.registry) === 'block');
  protected readonly noun = computed(() => NOUNS[this.item().type] ?? 'item');
  protected readonly describedBy = computed(() => describedBy(this.field().help && !this.ariaLabel() && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));

  /** Adds an empty item of the list's type and puts focus in it. */
  protected override add(): void {
    addItem(this.control(), entryOf(this.registry, this.item().type).toDraft(null, this.item(), this.registry));
    this.focusLater(`#${this.id}-${this.nodes().length - 1} :is(input, select, textarea, [contenteditable])`);
  }
}
```

Create `client/src/app/fields/editors/table.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { newId } from '../drafts';
import { FieldEditor } from '../field-editor';
import { FIELD_TYPE_REGISTRY, entryOf, isKnownType } from '../field-type';
import { columnsOf } from '../types/table';
import { FieldErrorsView, FieldMarksView, part } from './editor-base';
import { ItemActions, ItemsEditorBase, addItem } from './items';
import { UnknownEditor } from './unknown';

/**
 * A table: rows of typed cells, each cell edited by its column's editor, rows added, moved and removed as in the
 * sample's server table. A table with a column this version doesn't know is kept as it is.
 */
@Component({
  selector: 'app-table-editor',
  imports: [FieldEditor, FieldErrorsView, FieldMarksView, Icon, ItemActions, UnknownEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (!editable()) {
      <app-unknown-editor [field]="field()" [control]="control()" [marks]="marks()" [ariaLabel]="ariaLabel()" />
    } @else {
      <div class="subfield" [class.is-local]="marks()?.local">
        @if (!ariaLabel() && !field().alone) {
          <div class="subfield__k"><span class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></span></div>
        }
        @if (nodes().length === 0) {
          <div class="emptybox">
            <span>No rows yet.</span>
            <button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add row</button>
          </div>
        } @else {
          <table class="etable">
            <caption class="sr-only">{{ ariaLabel() ?? field().label }}</caption>
            <thead>
              <tr>
                @for (column of columns(); track column.key) {
                  <th scope="col">{{ column.label }}</th>
                }
                <th class="col-act" scope="col"><span class="sr-only">Order and remove</span></th>
              </tr>
            </thead>
            <tbody>
              @for (row of rows(); track row.key; let i = $index) {
                @let node = row.node;
                <tr [id]="id + '-' + i">
                  @for (column of columns(); track column.key) {
                    <td [attr.data-label]="column.label">
                      <app-field-editor [field]="column" [control]="cell(node, column.key)" [ariaLabel]="column.label + ', row ' + (i + 1)" />
                    </td>
                  }
                  <td class="col-act">
                    <app-item-actions [index]="i" [count]="nodes().length" [what]="'row ' + (i + 1)" [bin]="true" (moved)="move(i, $event)" (removed)="remove(i)" />
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add row</button></div>
        }
        @if (field().help && !ariaLabel()) {
          <p class="help">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    }
  `,
})
export class TableEditor extends ItemsEditorBase {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);

  protected readonly itemType = 'table';
  protected readonly firstPart = '';
  protected readonly columns = computed(() => columnsOf(this.field()));
  protected readonly editable = computed(() => this.columns().length > 0 && this.columns().every((column) => isKnownType(this.registry, column.type)));

  protected cell(node: FieldTree<unknown>, key: string): FieldTree<unknown> {
    return part(node, key)!;
  }

  /** Adds an empty row, with an id and every column's cell, and puts focus in its first cell. */
  protected override add(): void {
    const row: Record<string, unknown> = { id: newId() };
    for (const column of this.columns()) {
      row[column.key] = entryOf(this.registry, column.type).toDraft(null, column, this.registry);
    }

    addItem(this.control(), row);
    this.focusLater(`#${this.id}-${this.nodes().length - 1} :is(input, select, textarea)`);
  }
}
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  list: {
    display: ListDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => asArray(value).length === 0,
    layout: (field, types) => (entryOf(types, itemShape(field).type).layout(itemShape(field), types) === 'block' ? 'block' : 'wide'),
```

with:

```ts
  list: {
    display: ListDisplay,
    editor: () => import('./editors/list').then((m) => m.ListEditor),
    isEmpty: (value) => asArray(value).length === 0,
    layout: (field, types) => (entryOf(types, itemShape(field).type).layout(itemShape(field), types) === 'block' ? 'block' : 'wide'),
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  table: {
    display: TableDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => asArray(value).length === 0,
    layout: block,
```

with:

```ts
  table: {
    display: TableDisplay,
    editor: () => import('./editors/table').then((m) => m.TableEditor),
    isEmpty: (value) => asArray(value).length === 0,
    layout: block,
```

In `client/src/styles/edit.css`, replace:

```css
  .etable td.col-env, .etable td.col-ip { width: auto; }
}
```

with:

```css
  .etable td.col-env, .etable td.col-ip { width: auto; }
}

/* Added for the built editors: the rows of a list of plain values */
.lrows { display: flex; flex-direction: column; gap: var(--s-2); }
.lrow { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-2); align-items: start; }
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  406 passed (406)
All files pass linting.
index.html has no inline scripts or event handlers.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/fields/editors/collection-editors.spec.ts \
  client/src/app/fields/editors/items.ts \
  client/src/app/fields/editors/list.ts \
  client/src/app/fields/editors/table.ts \
  client/src/app/fields/field-types.ts \
  client/src/styles/edit.css
git commit -m "feat(client): editors for lists and tables, with rows added, moved and removed

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: Rich text in Tiptap, under the Content-Security-Policy

Tiptap joins the client, pinned (Decision 4), and the last placeholder in the registry goes. The registry moves from the app's config to the record page (Decision 8), so the editors' slots don't grow the first page's bundle. `check-index.mjs` also fails the build if any script builds code from text, which the app's policy refuses.

**Files:**
- Create: `client/src/app/fields/editors/rich-text.ts`
- Modify: `client/package-lock.json`, `client/package.json`, `client/scripts/check-index.mjs`, `client/src/app/app.config.ts`, `client/src/app/fields/field-types.ts`, `client/src/app/records/record-page.ts`, `client/src/styles/edit.css`
- Test: `client/src/app/fields/editors/rich-text.spec.ts`

- [ ] **Step 1: Add the packages, pinned**

```bash
(cd client && { npm install --save-exact --no-audit --no-fund @tiptap/core@3.31.4 @tiptap/pm@3.31.4 @tiptap/starter-kit@3.31.4 @tiptap/extensions@3.31.4 @tiptap/extension-link@3.31.4 @tiptap/extension-table@3.31.4 @tiptap/extension-image@3.31.4 > /dev/null 2>&1 || echo "npm install failed: run it again without the redirect to see why"; } && git diff --stat package.json | tail -1)
```

This needs the npm registry. It adds seven dependencies to `package.json`; `package-lock.json` gets them and what they bring (Tiptap's other extensions, ProseMirror's packages, `linkifyjs`, `orderedmap`, `rope-sequence`, `w3c-keyname`; all MIT).

Expected:

```text
 1 file changed, 7 insertions(+)
```

Every package the editor brings is MIT:

```bash
(cd client && node -e "
const fs = require('fs');
const names = [
  ...fs.readdirSync('node_modules/@tiptap').map((name) => '@tiptap/' + name),
  ...fs.readdirSync('node_modules').filter((name) => /^(prosemirror-.*|linkifyjs|orderedmap|rope-sequence|w3c-keyname)$/.test(name)),
];
const licences = {};
for (const name of names) {
  const licence = require('./node_modules/' + name + '/package.json').license;
  licences[licence] = (licences[licence] ?? 0) + 1;
}
console.log(names.length + ' packages:', JSON.stringify(licences));
")
```

Expected:

```text
44 packages: {"MIT":44}
```

- [ ] **Step 2: Write the failing tests**

Create `client/src/app/fields/editors/rich-text.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import type { Editor } from '@tiptap/core';
import { words } from '../../testing';
import { EditContext } from '../edit-context';
import { provideFieldTypes } from '../field-types';
import { TestEditContext, placeErrors, renderEditor } from './testing';

/** The Tiptap editor behind the editable area (Tiptap keeps it on the element). */
function tiptap(element: HTMLElement): Editor {
  return (element.querySelector('.ProseMirror') as unknown as { editor: Editor }).editor;
}

describe('the rich-text editor', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideFieldTypes(), { provide: EditContext, useClass: TestEditContext }] });
  });

  it('shows the value in an editable area named by the field’s label, with the sample’s toolbar', async () => {
    const editor = await renderEditor('richText', '<p>Northwind hosts the application.</p><ul><li><p>Payroll export</p></li></ul>', {
      label: 'Long description',
      help: 'What the system does.',
    });
    const area = editor.element.querySelector<HTMLElement>('.rtx__area')!;

    expect(area.getAttribute('contenteditable')).toBe('true');
    expect(area.getAttribute('role')).toBe('textbox');
    expect(words(editor.element.querySelector(`#${area.getAttribute('aria-labelledby')}`))).toBe('Long description');
    expect(words(editor.element.querySelector(`#${area.getAttribute('aria-describedby')}`))).toBe('What the system does.');
    expect(words(area)).toBe('Northwind hosts the application. Payroll export');
    expect([...editor.element.querySelectorAll('.rtx__btn')].map((b) => b.getAttribute('aria-label'))).toEqual(['Bold', 'Italic', 'Bulleted list', 'Numbered list', 'Add link', 'Code']);
    expect([...editor.element.querySelectorAll('.rtx__btn')].map((b) => b.getAttribute('tabindex'))).toEqual(['0', '-1', '-1', '-1', '-1', '-1']);
    expect(editor.element.ownerDocument.querySelector('style[data-tiptap-style]')).toBeNull();
  });

  it('writes what is typed into the draft, and an empty text as nothing', async () => {
    const editor = await renderEditor('richText', '');
    tiptap(editor.element).commands.setContent('<p>Clock drift on the badge readers.</p>', { emitUpdate: true });
    expect(editor.value()).toBe('<p>Clock drift on the badge readers.</p>');

    tiptap(editor.element).commands.clearContent(true);
    expect(editor.value()).toBe('');
  });

  it('keeps to the server’s sanitized subset whatever is pasted', async () => {
    const editor = await renderEditor('richText', '');
    tiptap(editor.element).commands.setContent(
      '<h1 style="color:red">Title</h1><h3>Steps</h3><p>Go <a href="javascript:alert(1)">here</a> or <a href="https://status.northwind.example" target="_blank">status</a>.' +
        '<s>old</s><u>under</u></p><img src="https://elsewhere.example/x.png"><img src="attachment:0199b1a0-0000-7000-8000-00000000d1a6" alt="Diagram">' +
        '<table><tr><th>Port</th></tr><tr><td>443</td></tr></table><pre><code>dig harbor</code></pre><blockquote><p>Quote</p></blockquote>',
      { emitUpdate: true },
    );
    const html = editor.value() as string;

    expect(html).toContain('<p>Title</p><h3>Steps</h3>');
    expect(html).toContain('Go here or <a href="https://status.northwind.example">status</a>.oldunder</p>');
    expect(html).not.toContain('elsewhere.example');
    expect(html).toContain('<img src="attachment:0199b1a0-0000-7000-8000-00000000d1a6" alt="Diagram">');
    expect(html).toContain('<table><tbody><tr><th><p>Port</p></th></tr><tr><td><p>443</p></td></tr></tbody></table>');
    expect(html).toContain('<pre><code>dig harbor</code></pre><blockquote><p>Quote</p></blockquote>');
    expect(html).not.toMatch(/style=|target=|rel=|colgroup|<s>|<u>|<h1/);
    expect(html.endsWith('<blockquote><p>Quote</p></blockquote>')).toBe(true);
  });

  it('shows a record’s image from the API in the editor, without changing the value', async () => {
    const editor = await renderEditor('richText', '<img src="attachment:0199B1A0-0000-7000-8000-00000000D1A6" alt="Diagram">');

    expect(editor.element.querySelector('.rtx__area img')!.getAttribute('src')).toBe('/api/v1/attachments/0199b1a0-0000-7000-8000-00000000d1a6');
    expect(editor.value()).toBe('<img src="attachment:0199B1A0-0000-7000-8000-00000000D1A6" alt="Diagram">');
  });

  it('takes a value set from outside without counting it as typing', async () => {
    const editor = await renderEditor('richText', '<p>Before</p>');
    editor.model.set({ values: { f: '<p>After discard</p>' } });
    await editor.settle();

    expect(words(editor.element.querySelector('.rtx__area'))).toBe('After discard');
    expect(editor.value()).toBe('<p>After discard</p>');
  });

  it('moves along the toolbar with the arrow keys', async () => {
    const editor = await renderEditor('richText', '');
    const buttons = [...editor.element.querySelectorAll<HTMLButtonElement>('.rtx__btn')];
    buttons[0]!.focus();
    buttons[0]!.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
    await editor.settle();

    expect(document.activeElement).toBe(buttons[5]);
    expect(buttons[5]!.getAttribute('tabindex')).toBe('0');
    expect(buttons[0]!.getAttribute('tabindex')).toBe('-1');
  });

  it('links the selection to an address typed in its row', async () => {
    const editor = await renderEditor('richText', '<p>status page</p>');
    tiptap(editor.element).commands.selectAll();
    [...editor.element.querySelectorAll<HTMLButtonElement>('.rtx__btn')][4]!.click();
    await editor.settle();
    const href = editor.element.querySelector<HTMLInputElement>('.rtx__link input')!;
    expect(words(editor.element.querySelector(`label[for="${href.id}"]`))).toBe('Link address');

    href.value = 'status.northwind.example';
    [...editor.element.querySelectorAll<HTMLButtonElement>('.rtx__link button')].find((b) => words(b) === 'Apply')!.click();
    await editor.settle();
    expect(editor.value()).toBe('<p><a href="https://status.northwind.example">status page</a></p>');
    expect(editor.element.querySelector('.rtx__link')).toBeNull();
  });

  it('marks the field when the API found a problem in it', async () => {
    const editor = await renderEditor('richText', '<p>x</p>');
    await placeErrors(editor.form, [{ node: editor.control, message: 'This text is too long.' }]);
    await editor.settle();

    expect(editor.element.querySelector('.rtx')!.classList).toContain('is-invalid');
    expect(editor.element.querySelector('.rtx__area')!.getAttribute('aria-invalid')).toBe('true');
    expect(words(editor.element.querySelector('.ferror'))).toBe('This text is too long.');
  });
});
```

- [ ] **Step 3: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/fields/editors/rich-text.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
      Tests  8 failed (8)
```

Rich text still loads the read-only editor of Task 1, so the new tests find no editor.

- [ ] **Step 4: Implement**

In `client/scripts/check-index.mjs`, replace:

```js
// Runs after every production build (npm run build, and so dotnet publish). The API serves the app with a
// Content-Security-Policy that allows no inline scripts (src/Vitals.Api/Http/SecurityHeaders.cs), so index.html must
// have none: no <script> without src, and no event-handler attributes. Angular adds one when it inlines critical CSS
// (an onload handler), which is why angular.json turns inlineCritical off.
import { readFileSync } from 'node:fs';

const file = new URL('../dist/vitals/browser/index.html', import.meta.url);
const html = readFileSync(file, 'utf8');
const problems = [];
for (const tag of html.match(/<script\b[^>]*>/gi) ?? []) {
```

with:

```js
// Runs after every production build (npm run build, and so dotnet publish). The API serves the app with a
// Content-Security-Policy that allows no inline scripts and no eval (src/Vitals.Api/Http/SecurityHeaders.cs), so:
// - index.html must have none: no <script> without src, and no event-handler attributes. Angular adds one when it
//   inlines critical CSS (an onload handler), which is why angular.json turns inlineCritical off;
// - no script may build code from text (eval, new Function), which 'self' without 'unsafe-eval' refuses. The rich-text
//   editor (Tiptap and ProseMirror) was checked for this when it was adopted (sub-project 2b); this keeps it so.
import { readFileSync, readdirSync } from 'node:fs';

const folder = new URL('../dist/vitals/browser/', import.meta.url);
const html = readFileSync(new URL('index.html', folder), 'utf8');
const problems = [];
for (const tag of html.match(/<script\b[^>]*>/gi) ?? []) {
```

In `client/scripts/check-index.mjs`, replace:

```js
console.log('index.html has no inline scripts or event handlers.');
```

with:

```js
console.log('index.html has no inline scripts or event handlers.');

const evaluating = readdirSync(folder)
  .filter((name) => name.endsWith('.js'))
  .filter((name) => /\bnew Function\(|(?<![\w$.])eval\(/.test(readFileSync(new URL(name, folder), 'utf8')));
if (evaluating.length > 0) {
  console.error(`These scripts build code from text (eval or new Function), which the Content-Security-Policy refuses: ${evaluating.join(', ')}`);
  process.exit(1);
}

console.log('No script uses eval or new Function.');
```

In `client/src/app/app.config.ts`, replace:

```ts
import { authErrorInterceptor } from './auth/auth-error.interceptor';
import { AuthService } from './auth/auth.service';
import { provideFieldTypes } from './fields/field-types';
import { PreferencesService } from './preferences/preferences.service';
import { VitalsTitleStrategy } from './title-strategy';
```

with:

```ts
import { authErrorInterceptor } from './auth/auth-error.interceptor';
import { AuthService } from './auth/auth.service';
import { PreferencesService } from './preferences/preferences.service';
import { VitalsTitleStrategy } from './title-strategy';
```

In `client/src/app/app.config.ts`, replace:

```ts
    { provide: TitleStrategy, useClass: VitalsTitleStrategy },
    apiHttpProviders,
    provideFieldTypes(),
    provideAppInitializer(startSession),
  ],
```

with:

```ts
    { provide: TitleStrategy, useClass: VitalsTitleStrategy },
    apiHttpProviders,
    provideAppInitializer(startSession),
  ],
```

Create `client/src/app/fields/editors/rich-text.ts`:

```ts
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { Editor } from '@tiptap/core';
import { Image } from '@tiptap/extension-image';
import { Link } from '@tiptap/extension-link';
import { Table, TableCell, TableHeader, TableRow } from '@tiptap/extension-table';
import { Placeholder } from '@tiptap/extensions';
import { StarterKit } from '@tiptap/starter-kit';
import { apiBase } from '../../api/types';
import { Icon, type IconName } from '../../shared/icon';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, describedBy, messagesOf } from './editor-base';

/** Link addresses the server keeps (spec 1, 11): web, mail and a record's own files. */
const ALLOWED_LINK = /^(https?:|mailto:|attachment:)/i;

const ATTACHMENT = /^attachment:([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})$/i;

/**
 * Images are only ever a record's own files (`attachment:{id}`, spec 1, 4.4). The editor shows the file from the API and
 * keeps the `attachment:` address in what it writes; an image from anywhere else isn't read in at all.
 */
const AttachmentImage = Image.extend({
  parseHTML() {
    return [{ tag: 'img[src^="attachment:"]' }];
  },
  addNodeView() {
    return ({ node }) => {
      const image = document.createElement('img');
      const id = ATTACHMENT.exec(String(node.attrs['src'] ?? ''))?.[1];
      if (id) {
        image.src = `${apiBase}/attachments/${id.toLowerCase()}`;
      }

      image.alt = String(node.attrs['alt'] ?? '');
      return { dom: image };
    };
  },
});

/** Links carry their address and nothing else (no target, rel or class), which is all the server keeps. */
const AddressLink = Link.extend({
  addAttributes() {
    return { href: { default: null, parseHTML: (element: HTMLElement) => element.getAttribute('href') } };
  },
});

/** A table is written as rows and cells only: no column widths or inline styles, which the server would drop anyway. */
const PlainTable = Table.extend({
  renderHTML() {
    return ['table', ['tbody', 0]];
  },
});

/**
 * The editor's schema: exactly the server's sanitized subset (spec 1, 4.4: p, h3, h4, strong, em, code, pre, ul, ol,
 * li, a[href], blockquote, table, thead, tbody, tr, th, td, br, img[src=attachment:]). Anything pasted outside it is
 * dropped by the schema before it reaches the record, and the server sanitizes again on save.
 */
export function richTextExtensions(placeholder: string) {
  return [
    StarterKit.configure({
      heading: { levels: [3, 4] },
      strike: false,
      underline: false,
      horizontalRule: false,
      trailingNode: false,
      link: false,
    }),
    AddressLink.configure({
      openOnClick: false,
      autolink: true,
      linkOnPaste: true,
      defaultProtocol: 'https',
      // Links open safely when they are read (fields/rich-text.ts); here they are only addresses.
      HTMLAttributes: { target: null, rel: null, class: null },
      isAllowedUri: (url) => ALLOWED_LINK.test(url),
    }),
    PlainTable.configure({ resizable: false }),
    TableRow,
    TableHeader,
    TableCell,
    AttachmentImage.configure({ inline: false, allowBase64: false }),
    Placeholder.configure({ placeholder }),
  ];
}

interface ToolbarButton {
  readonly label: string;
  readonly icon: IconName;
  readonly active: (editor: Editor) => boolean;
  readonly run: (editor: Editor) => void;
}

/** The sample's toolbar: bold and italic, the two lists, then link and code. */
const TOOLBAR: readonly (ToolbarButton | 'sep')[] = [
  { label: 'Bold', icon: 'bold', active: (e) => e.isActive('bold'), run: (e) => e.chain().focus().toggleBold().run() },
  { label: 'Italic', icon: 'italic', active: (e) => e.isActive('italic'), run: (e) => e.chain().focus().toggleItalic().run() },
  'sep',
  { label: 'Bulleted list', icon: 'list', active: (e) => e.isActive('bulletList'), run: (e) => e.chain().focus().toggleBulletList().run() },
  { label: 'Numbered list', icon: 'olist', active: (e) => e.isActive('orderedList'), run: (e) => e.chain().focus().toggleOrderedList().run() },
  'sep',
  { label: 'Add link', icon: 'link', active: (e) => e.isActive('link'), run: () => undefined },
  { label: 'Code', icon: 'code', active: (e) => e.isActive('code'), run: (e) => e.chain().focus().toggleCode().run() },
];

/**
 * Rich text in Tiptap (MIT, loaded only with the edit page's rich-text fields), limited to the server's sanitized subset.
 * It writes the HTML into the draft as it changes ('' when empty) and takes a new value from outside (Discard, a
 * merge) without counting it as an edit. The toolbar is one tab stop; the arrow keys move along it.
 */
@Component({
  selector: 'app-rich-text-editor',
  imports: [FieldErrorsView, FieldMarksView, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="field" [class.is-local]="marks()?.local">
      @if (!ariaLabel()) {
        <span class="flabel" [id]="id + '-label'">{{ field().label }}<app-field-marks [marks]="marks()" /></span>
      }
      <div class="rtx" [class.is-invalid]="errors().length > 0">
        <div class="rtx__bar" role="toolbar" [attr.aria-label]="'Formatting for ' + (ariaLabel() ?? field().label)">
          @for (button of toolbar; track $index) {
            @if (button === 'sep') {
              <span class="rtx__sep" aria-hidden="true"></span>
            } @else {
              <button class="rtx__btn" type="button" [attr.aria-label]="button.label" [attr.aria-pressed]="pressed()[$index]" [tabindex]="$index === stop() ? 0 : -1" (mousedown)="$event.preventDefault()" (click)="press(button, $index)" (keydown)="moveAlong($event)">
                <app-icon [name]="button.icon" />
              </button>
            }
          }
        </div>
        @if (linking()) {
          <div class="rtx__link">
            <div class="field">
              <label class="help" [for]="id + '-href'">Link address</label>
              <input class="input input--sm mono" [id]="id + '-href'" #href type="url" placeholder="https://" [value]="linkHref()" (keydown.enter)="applyLink(href.value, $event)" (keydown.escape)="closeLink()" />
            </div>
            <button class="btn btn--sm" type="button" (click)="applyLink(href.value)">Apply</button>
            @if (linkHref()) {
              <button class="btn btn--sm" type="button" (click)="applyLink('')">Remove link</button>
            }
            <button class="btn btn--sm btn--quiet" type="button" (click)="closeLink()">Cancel</button>
          </div>
        }
        <div #area></div>
      </div>
      @if (field().help && !ariaLabel()) {
        <p class="help" [id]="id + '-help'">{{ field().help }}</p>
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
  `,
})
export class RichTextEditor extends FieldEditorBase {
  private readonly area = viewChild.required<ElementRef<HTMLElement>>('area');
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  protected readonly toolbar = TOOLBAR;
  protected readonly errors = computed(() => messagesOf(this.control()));

  /** The toolbar's one tab stop (its first button until the arrow keys move it). */
  protected readonly stop = signal(0);

  /** Whether each toolbar button's format is on where the cursor is. */
  protected readonly pressed = signal<readonly (boolean | null)[]>(TOOLBAR.map(() => null));

  protected readonly linking = signal(false);
  protected readonly linkHref = signal('');

  private editor: Editor | null = null;

  /** The last HTML the editor itself wrote, so its own changes coming back aren't loaded into it again. */
  private written: string | null = null;

  private readonly describedBy = computed(() => describedBy(this.field().help && !this.ariaLabel() && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));

  constructor() {
    super();
    afterNextRender(() => this.create());
    inject(DestroyRef).onDestroy(() => this.editor?.destroy());

    // A value set from outside the editor (Discard, a merge, the record reloaded) replaces what it shows.
    effect(() => {
      const value = this.text();
      if (this.editor && value !== this.written) {
        untracked(() => {
          this.written = value;
          this.editor?.commands.setContent(value, { emitUpdate: false });
        });
      }
    });

    // The editable area's name, description and state follow the field.
    effect(() => {
      const attributes = this.attributes();
      untracked(() => this.editor?.setOptions({ editorProps: { attributes } }));
    });
  }

  private readonly text = computed(() => {
    const value = this.control()().value();
    return typeof value === 'string' ? value : '';
  });

  private readonly attributes = computed<Record<string, string>>(() => {
    const attributes: Record<string, string> = { class: 'rtx__area rte', role: 'textbox', 'aria-multiline': 'true' };
    const name = this.ariaLabel();
    if (name) {
      attributes['aria-label'] = name;
    } else {
      attributes['aria-labelledby'] = `${this.id}-label`;
    }

    const described = this.describedBy();
    if (described) {
      attributes['aria-describedby'] = described;
    }

    if (this.errors().length > 0) {
      attributes['aria-invalid'] = 'true';
    }

    return attributes;
  });

  private create(): void {
    this.written = this.text();
    this.editor = new Editor({
      element: this.area().nativeElement,
      extensions: richTextExtensions('Write here. Paragraphs, lists, links and code.'),
      content: this.written,
      // Nothing is injected into the page: the few rules ProseMirror needs are in styles/edit.css.
      injectCSS: false,
      editorProps: { attributes: this.attributes() },
      onUpdate: ({ editor }) => {
        this.written = editor.isEmpty ? '' : editor.getHTML();
        this.control()().value.set(this.written);
      },
      onTransaction: ({ editor }) => this.pressed.set(TOOLBAR.map((button) => (button === 'sep' ? null : button.active(editor)))),
    });
  }

  protected press(button: ToolbarButton, index: number): void {
    this.stop.set(index);
    if (!this.editor) {
      return;
    }

    if (button.icon === 'link') {
      this.linkHref.set(String(this.editor.getAttributes('link')['href'] ?? ''));
      this.linking.set(true);
      afterNextRender(() => this.host.nativeElement.querySelector<HTMLInputElement>(`#${this.id}-href`)?.focus(), { injector: this.injector });
      return;
    }

    button.run(this.editor);
  }

  /** Links the selection to an address (or takes the link off when the address is empty), and goes back to the text. */
  protected applyLink(href: string, event?: Event): void {
    event?.preventDefault();
    const address = href.trim();
    const chain = this.editor?.chain().focus().extendMarkRange('link');
    if (!address) {
      chain?.unsetLink().run();
    } else if (ALLOWED_LINK.test(address) || !/^[a-z][a-z0-9+.-]*:/i.test(address)) {
      chain?.setLink({ href: ALLOWED_LINK.test(address) ? address : `https://${address}` }).run();
    }

    this.linking.set(false);
  }

  protected closeLink(): void {
    this.linking.set(false);
    this.editor?.commands.focus();
  }

  /** Left and right (and Home and End) move along the toolbar. */
  protected moveAlong(event: KeyboardEvent): void {
    const buttons = [...this.host.nativeElement.querySelectorAll<HTMLButtonElement>('.rtx__btn')];
    const current = buttons.indexOf(event.target as HTMLButtonElement);
    if (current < 0) {
      return;
    }

    const next =
      event.key === 'ArrowRight' ? (current + 1) % buttons.length
      : event.key === 'ArrowLeft' ? (current - 1 + buttons.length) % buttons.length
      : event.key === 'Home' ? 0
      : event.key === 'End' ? buttons.length - 1
      : null;
    if (next !== null) {
      event.preventDefault();
      buttons[next]!.focus();
      this.stop.set(TOOLBAR.indexOf(TOOLBAR.filter((b) => b !== 'sep')[next]!));
    }
  }
}
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
import { type Provider, inject } from '@angular/core';
import { booleanDraft, ipsDraft, newId, numberDraft, OBJECT_PARTS, objectDraft, textDraft } from './drafts';
import { FIELD_TYPE_REGISTRY, type FieldLayout, type FieldShape, type FieldTypeEntry, type FieldTypes, UNKNOWN_FIELD_TYPE, entryOf, isKnownType, readOnlyEditor } from './field-type';
import { AttachmentDisplay } from './types/attachment';
import { CertificateDisplay } from './types/certificate';
```

with:

```ts
import { type Provider, inject } from '@angular/core';
import { booleanDraft, ipsDraft, newId, numberDraft, OBJECT_PARTS, objectDraft, textDraft } from './drafts';
import { FIELD_TYPE_REGISTRY, type FieldLayout, type FieldShape, type FieldTypeEntry, type FieldTypes, UNKNOWN_FIELD_TYPE, entryOf, isKnownType } from './field-type';
import { AttachmentDisplay } from './types/attachment';
import { CertificateDisplay } from './types/certificate';
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  richText: {
    display: RichTextDisplay,
    editor: readOnlyEditor,
    isEmpty: (value) => typeof value !== 'string' || value.length === 0,
    layout: wide,
```

with:

```ts
  richText: {
    display: RichTextDisplay,
    // Tiptap is loaded with this editor only, so it stays out of the main bundle.
    editor: () => import('./editors/rich-text').then((m) => m.RichTextEditor),
    isEmpty: (value) => typeof value !== 'string' || value.length === 0,
    layout: wide,
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { AuthService } from '../auth/auth.service';
import { FIELD_TYPE_REGISTRY } from '../fields/field-type';
import { RecordContext } from '../fields/record-context';
import { formatDay } from '../shared/dates';
```

with:

```ts
import { AuthService } from '../auth/auth.service';
import { FIELD_TYPE_REGISTRY } from '../fields/field-type';
import { provideFieldTypes } from '../fields/field-types';
import { RecordContext } from '../fields/record-context';
import { formatDay } from '../shared/dates';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
  selector: 'app-record-page',
  imports: [AttachmentsList, ComponentsTable, Icon, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, ReviewDialog, RouterLink],
  providers: [{ provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './record-page.html',
```

with:

```ts
  selector: 'app-record-page',
  imports: [AttachmentsList, ComponentsTable, Icon, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './record-page.html',
```

In `client/src/styles/edit.css`, replace:

```css
.lrows { display: flex; flex-direction: column; gap: var(--s-2); }
.lrow { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-2); align-items: start; }
```

with:

```css
.lrows { display: flex; flex-direction: column; gap: var(--s-2); }
.lrow { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-2); align-items: start; }

/* Added for the rich-text editor (Tiptap): the rules ProseMirror needs, which Tiptap would otherwise inject into the
   page, the placeholder, a pressed format, a field with a problem, and the link address row */
.ProseMirror { position: relative; word-wrap: break-word; white-space: pre-wrap; white-space: break-spaces; font-variant-ligatures: none; font-feature-settings: "liga" 0; }
.ProseMirror [contenteditable="false"] { white-space: normal; }
.ProseMirror [contenteditable="false"] [contenteditable="true"] { white-space: pre-wrap; }
.ProseMirror pre { white-space: pre-wrap; }
img.ProseMirror-separator { display: inline !important; border: none !important; margin: 0 !important; width: 0 !important; height: 0 !important; }
.ProseMirror-gapcursor { display: none; pointer-events: none; position: absolute; margin: 0; }
.ProseMirror-gapcursor::after { content: ""; display: block; position: absolute; top: calc(-1 * var(--line-2)); width: var(--s-5); border-top: var(--line) solid var(--c-ink); animation: pm-cursor-blink 1.1s steps(2, start) infinite; }
@keyframes pm-cursor-blink { to { visibility: hidden; } }
.ProseMirror-focused .ProseMirror-gapcursor { display: block; }
.ProseMirror-hideselection *::selection { background: transparent; }
.ProseMirror-hideselection * { caret-color: transparent; }
.rtx__area.rte { max-width: none; }
.rtx__area.rte > * + * { margin-top: 0; }
.rtx__area p.is-editor-empty:first-child::before { content: attr(data-placeholder); float: left; height: 0; pointer-events: none; color: var(--c-steel); }
.rtx__area .tableWrapper { overflow-x: auto; }
.rtx__btn[aria-pressed="true"] { background: var(--c-block); color: var(--c-on-block); }
.rtx.is-invalid { border-color: var(--c-red); box-shadow: inset var(--line-3) 0 0 var(--c-red); }
.rtx__link { display: flex; align-items: flex-end; gap: var(--s-2); flex-wrap: wrap; padding: var(--s-2); border-bottom: var(--line) solid var(--c-hairline); background: var(--c-panel); }
.rtx__link .field { flex: 1 1 var(--qbox-w); }
@media (forced-colors: active) {
  .rtx__btn[aria-pressed="true"] { forced-color-adjust: none; background: Highlight; color: HighlightText; }
}
```

- [ ] **Step 5: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  414 passed (414)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 6: Commit**

```bash
git add client/package-lock.json \
  client/package.json \
  client/scripts/check-index.mjs \
  client/src/app/app.config.ts \
  client/src/app/fields/editors/rich-text.spec.ts \
  client/src/app/fields/editors/rich-text.ts \
  client/src/app/fields/field-types.ts \
  client/src/app/records/record-page.ts \
  client/src/styles/edit.css
git commit -m "feat(client): rich text in Tiptap, kept to the server's sanitized subset and out of the main bundle

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: The edit page's model: the draft, its sections and changes, the save, the API's error paths

Pure functions the page is built on (Decisions 3 and 6): the record's draft, its sections for editing (fields added on the page included), what changed, the whole-record request, and the API's paths parsed, resolved to form nodes and named. `RecordsService` holds the record writes 2b uses; `SecretsService.store` sends a new value; `validationErrors` and `conflictOf` read a refused save.

**Files:**
- Create: `client/src/app/records/edit/edit-model.ts`, `client/src/app/records/edit/error-paths.ts`, `client/src/app/records/records.service.ts`
- Modify: `client/src/app/fields/secrets.service.ts`, `client/src/app/shared/problems.ts`
- Test: `client/src/app/records/edit/edit-model.spec.ts`, `client/src/app/records/records.service.spec.ts`, `client/src/app/shared/problems.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/records/edit/edit-model.spec.ts`:

```ts
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { form } from '@angular/forms/signals';
import { FIELD_TYPES } from '../../fields/field-types';
import { feed, field, harbor, section } from '../testing';
import { type RecordDraft, aliasList, changesOf, editSections, recordDraft, updateRequest } from './edit-model';
import { describePath, nodeAt, parsePath, placeErrors, standing } from './error-paths';

/** Harbor HR with its own Operations section, as the API sends it (layout and extra definitions agree). */
function harborHr() {
  return harbor({
    extraSections: [{ key: 'operations', title: 'Operations', order: 90 }],
    extraFields: [{ key: 'maintenanceWindow', section: 'operations', label: 'Maintenance window', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false }],
  });
}

describe('the edit page’s model', () => {
  it('makes a draft of every field of the layout, empty ones included', () => {
    const draft = recordDraft(harborHr(), FIELD_TYPES);

    expect(draft).toMatchObject({ name: 'Harbor HR', aliases: 'HRIS, Harbor', typeCode: 'Vended', classCode: 'A', ownerName: 'Dana Whitfield' });
    expect(draft.values['renewalDate']).toBe('');
    expect(draft.values['licenseCount']).toBeNull();
    expect(draft.values['environments']).toEqual([
      expect.objectContaining({ id: 's1', ips: '10.20.4.11', notes: '' }),
      expect.objectContaining({ id: 's2', ips: '10.30.4.11' }),
    ]);
    expect(draft.values['maintenanceWindow']).toBe('Sundays 02:00–04:00 Central');
  });

  it('reads aliases typed with commas', () => {
    expect(aliasList(' HRIS, ,Harbor ,the HR system,')).toEqual(['HRIS', 'Harbor', 'the HR system']);
  });

  it('lays out the template’s sections and the record’s own, pinned fields included, with servers and contacts alone', () => {
    const sections = editSections(harborHr(), recordDraft(harborHr(), FIELD_TYPES), FIELD_TYPES);

    expect(sections.map((s) => s.title)).toEqual(['Overview', 'Environments', 'Support contacts', 'Vendor', 'License and contract', 'Certificates and secrets', 'Operations']);
    expect(sections[0]!.items.map((i) => [i.field.key, i.layout])).toEqual([
      ['serviceNowCi', 'inline'],
      ['longDescription', 'wide'],
    ]);
    expect(sections[1]!.items[0]!.field.alone).toBe(true);
    expect(sections[5]!.items.map((i) => i.field.alone)).toEqual([false, false]);
    expect(sections[6]).toMatchObject({ local: true, items: [expect.objectContaining({ local: true })] });
  });

  it('shows fields and sections added on the page, and drops a record-only field removed there', () => {
    const draft = recordDraft(harborHr(), FIELD_TYPES);
    draft.extraSections = [...draft.extraSections, { key: 'disasterRecovery', title: 'Disaster recovery', order: 95 }];
    draft.extraFields = [{ key: 'rto', section: 'disasterRecovery', label: 'Recovery time', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false }];
    const sections = editSections(harborHr(), draft, FIELD_TYPES);

    expect(sections.map((s) => s.title).slice(-1)).toEqual(['Disaster recovery']);
    expect(sections.some((s) => s.title === 'Operations')).toBe(false);
    expect(sections.at(-1)!.items[0]!.field).toMatchObject({ key: 'rto', source: 'record' });
  });

  it('lists what changed: columns, values that send something different, and typed secret values', () => {
    const before = recordDraft(harborHr(), FIELD_TYPES);
    const after: RecordDraft = structuredClone(before);
    after.aliases = 'HRIS,Harbor';
    after.ownerEmail = 'dana@riverton.example';
    after.values['contractNumber'] = '';
    after.values['vendorName'] = 'Northwind';
    (after.values['environments'] as { ips: string }[])[0]!.ips = '10.20.4.31';
    const sections = editSections(harborHr(), after, FIELD_TYPES);

    expect(changesOf(before, after, sections, [{ fieldKey: 'secrets', valueId: 'a2', name: 'Northwind API client secret' }])).toEqual([
      { key: 'column-ownerName', section: 'Identity', label: 'Owner' },
      { key: 'environments', section: 'Environments', label: 'Servers' },
      { key: 'vendorName', section: 'Vendor', label: 'Vendor name' },
      { key: 'secret:secrets/a2', section: 'Certificates and secrets', label: 'Value of Northwind API client secret' },
    ]);
  });

  it('sends every member, every field’s value cleaned, and no class for a component', () => {
    const draft = recordDraft(harborHr(), FIELD_TYPES);
    draft.shortDescription = '  ';
    draft.values['vendorName'] = 'Northwind';
    const request = updateRequest('system', harborHr(), draft, FIELD_TYPES);

    expect(request).toMatchObject({ name: 'Harbor HR', shortDescription: null, aliases: ['HRIS', 'Harbor'], typeCode: 'Vended', classCode: 'A', concurrencyStamp: 'stamp' });
    expect(request.extraFields.map((f) => f.key)).toEqual(['maintenanceWindow']);
    expect(request.values).toMatchObject({ vendorName: 'Northwind', contractNumber: null, renewalDate: null, licenseCount: null, secrets: null });
    expect((request.values['environments'] as unknown[])[0]).toEqual({ id: 's1', host: 'hrapp-p01.corp.riverton.example', ips: '10.20.4.11', role: 'App', environment: 'Production', url: 'https://harbor.riverton.example' });
    expect(Object.keys(request.values)).toHaveLength(11);

    const component = updateRequest('component', feed(), recordDraft(feed(), FIELD_TYPES), FIELD_TYPES);
    expect('classCode' in component).toBe(false);
    expect((component.values['secrets'] as object[])[0]).not.toHaveProperty('hasStoredValue');
  });

  it('sends a value of a type it doesn’t know exactly as stored', () => {
    const odd = harbor({ layout: [section('x', 'X', [field('beam', 'x', 'Beam', 'hologram')])], values: { beam: { power: 3, label: '' } } });
    expect(updateRequest('system', odd, recordDraft(odd, FIELD_TYPES), FIELD_TYPES).values).toEqual({ beam: { power: 3, label: '' } });
  });
});

describe('the API’s error paths', () => {
  it('reads properties, ids and indexes', () => {
    expect(parsePath('values.environments[0199b1a0-0000-7000-8000-0000000000aa].ips[1]')).toEqual([
      { prop: 'values' },
      { prop: 'environments' },
      { id: '0199b1a0-0000-7000-8000-0000000000aa' },
      { prop: 'ips' },
      { index: 1 },
    ]);
    expect(parsePath('name')).toEqual([{ prop: 'name' }]);
  });

  it('places each message on its input, or the nearest one the page has', () => {
    const model = signal(recordDraft(harborHr(), FIELD_TYPES));
    const tree = TestBed.runInInjectionContext(() => form(model));
    const values = tree.values as unknown as Record<string, Record<number, Record<string, unknown>>>;

    expect(nodeAt(tree, 'values.environments[S2].host')).toBe(values['environments']![1]!['host']);
    expect(nodeAt(tree, 'values.environments[s1].ips[1]')).toBe(values['environments']![0]!['ips']);
    expect(nodeAt(tree, 'aliases[3]')).toBe(tree.aliases);
    expect(nodeAt(tree, 'values.gone.part')).toBe(tree.values);
    expect(nodeAt(tree, 'document')).toBe(tree);

    const placed = placeErrors(tree, { 'values.vendorName': ['Too long.', 'Odd.'], name: ['Enter a name.'] });
    expect(standing(tree, placed).map((e) => [e.path, e.message])).toEqual([
      ['values.vendorName', 'Too long.'],
      ['values.vendorName', 'Odd.'],
      ['name', 'Enter a name.'],
    ]);
    expect(standing(tree, placed)[2]!.fieldTree).toBe(tree.name);

    // A problem stands until its value changes.
    tree.name().value.set('Harbor HR Cloud');
    expect(standing(tree, placed).map((e) => e.path)).toEqual(['values.vendorName', 'values.vendorName']);
  });

  it('keeps a problem on its row when rows move, and drops it when the row goes', () => {
    const model = signal(recordDraft(harborHr(), FIELD_TYPES));
    const tree = TestBed.runInInjectionContext(() => form(model));
    const values = tree.values as unknown as Record<string, Record<number, Record<string, unknown>>>;
    const placed = placeErrors(tree, { 'values.environments[s2].host': ['harbor_x is not a valid host name.'] });

    const environments = () => model().values['environments'] as unknown[];
    model.update((draft) => ({ ...draft, values: { ...draft.values, environments: [...environments()].reverse() } }));
    expect(standing(tree, placed).map((e) => e.fieldTree)).toEqual([values['environments']![0]!['host']]);

    model.update((draft) => ({ ...draft, values: { ...draft.values, environments: environments().slice(1) } }));
    expect(standing(tree, placed)).toEqual([]);
  });

  it('counts a plain list’s items as the API does, without the blank ones', () => {
    const record = harbor({ layout: [section('net', 'Network', [field('dns', 'net', 'DNS servers', 'list', { settings: { itemType: 'ipAddress' } })])], values: { dns: ['10.0.0.1', 'bad'] } });
    const model = signal(recordDraft(record, FIELD_TYPES));
    const tree = TestBed.runInInjectionContext(() => form(model));
    model.update((draft) => ({ ...draft, values: { dns: ['10.0.0.1', '', 'bad'] } }));

    const placed = placeErrors(tree, { 'values.dns[1]': ['bad is not a valid IP address.'] });
    const dns = tree.values as unknown as Record<string, Record<number, unknown>>;
    expect(standing(tree, placed).map((e) => [e.path, e.fieldTree])).toEqual([['values.dns[2]', dns['dns']![2]]]);
  });

  it('names the place a problem is in the edit page’s words', () => {
    const draft = recordDraft(harborHr(), FIELD_TYPES);
    const sections = editSections(harborHr(), draft, FIELD_TYPES);
    const name = (path: string) => describePath(path, sections, draft);

    expect(name('values.environments[s1].ips[0]')).toEqual({ where: ['Environments', 'row 1'], label: 'IP address', section: 'environments' });
    expect(name('values.certificates[k1].expiresOn')).toEqual({ where: ['Certificates and secrets', 'Certificates', 'row 1'], label: 'Expires', section: 'certificatesAndSecrets' });
    expect(name('values.serviceNowCi.externalId')).toEqual({ where: ['Overview', 'ServiceNow CI'], label: 'ID', section: 'overview' });
    expect(name('values.vendorName')).toEqual({ where: ['Vendor'], label: 'Vendor name', section: 'vendor' });
    expect(name('ownerEmail')).toEqual({ where: ['Identity'], label: 'Owner', section: 'id-section' });
    expect(name('extraFields[0].key')).toEqual({ where: ['Added to this record'], label: 'Maintenance window', section: null });
    expect(name('extraFields[5].key')).toEqual({ where: ['Added to this record'], label: 'A field', section: null });
    expect(name('placement.parentComponentId')).toEqual({ where: [], label: 'placement.parentComponentId', section: null });
  });
});
```

Create `client/src/app/records/records.service.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SecretsService } from '../fields/secrets.service';
import { RecordsService } from './records.service';
import { feed, harbor } from './testing';

describe('RecordsService and storing secret values', () => {
  let http: HttpTestingController;
  let records: RecordsService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    records = TestBed.inject(RecordsService);
  });

  afterEach(() => http.verify());

  it('sends each write to its endpoint', async () => {
    const saved = records.update('component', 'c/1', { name: 'x' } as never);
    const put = http.expectOne('/api/v1/components/c%2F1');
    expect(put.request.method).toBe('PUT');
    put.flush(feed());
    expect((await saved).name).toBe('Payroll export feed');

    const created = records.createComponent('sys-1', { name: 'Benefits carrier feed', templateId: 't' });
    const post = http.expectOne('/api/v1/systems/sys-1/components');
    expect(post.request.method).toBe('POST');
    post.flush(feed());
    await created;

    const archived = records.archive('system', 'sys-1');
    const remove = http.expectOne('/api/v1/systems/sys-1');
    expect(remove.request.method).toBe('DELETE');
    remove.flush(harbor({ isArchived: true }));
    expect((await archived).isArchived).toBe(true);

    const restored = records.restore('sys-1');
    http.expectOne({ method: 'POST', url: '/api/v1/records/sys-1/restore' }).flush(harbor());
    await restored;

    const upgraded = records.upgradeTemplate('sys-1', 'stamp-1');
    const upgrade = http.expectOne({ method: 'POST', url: '/api/v1/records/sys-1/upgrade-template' });
    expect(upgrade.request.body).toEqual({ concurrencyStamp: 'stamp-1' });
    upgrade.flush({ record: harbor(), errors: {} });
    expect((await upgraded).errors).toEqual({});
  });

  it('stores a secret’s new value under its field and id', async () => {
    const stored = TestBed.inject(SecretsService).store('rec-1', 'secrets', 'a1', 'n3w');
    const put = http.expectOne({ method: 'PUT', url: '/api/v1/records/rec-1/secrets/secrets/a1' });
    expect(put.request.body).toEqual({ value: 'n3w' });
    put.flush(null, { status: 204, statusText: 'No Content' });
    await stored;
  });
});
```

In `client/src/app/shared/problems.spec.ts`, replace:

```ts
import { HttpErrorResponse } from '@angular/common/http';
import { actionFailure, isNotFound, loadFailure } from './problems';

function failure(status: number, title?: string): HttpErrorResponse {
```

with:

```ts
import { HttpErrorResponse } from '@angular/common/http';
import { actionFailure, conflictOf, isNotFound, loadFailure, validationErrors } from './problems';

function failure(status: number, title?: string): HttpErrorResponse {
```

In `client/src/app/shared/problems.spec.ts`, replace:

```ts
    expect(isNotFound(failure(500))).toBe(false);
  });
});
```

with:

```ts
    expect(isNotFound(failure(500))).toBe(false);
  });

  it('reads a refused save’s problems by path', () => {
    const refused = new HttpErrorResponse({ status: 400, error: { title: 'One or more validation errors occurred.', errors: { 'values.vendorName': ['Too long.'] } } });

    expect(validationErrors(refused)).toEqual({ 'values.vendorName': ['Too long.'] });
    expect(validationErrors(failure(400, 'The antiforgery token is missing or out of date.'))).toBeNull();
    expect(validationErrors(failure(409))).toBeNull();
  });

  it('tells someone else’s save from a refusal to show as it is', () => {
    const stale = new HttpErrorResponse({ status: 409, error: { title: 'Someone else changed this record.', currentConcurrencyStamp: 'new-stamp' } });

    expect(conflictOf(stale)).toEqual({ stamp: 'new-stamp', title: 'Someone else changed this record.' });
    expect(conflictOf(failure(409, 'This record is archived. Restore it before changing it.'))).toEqual({
      stamp: null,
      title: 'This record is archived. Restore it before changing it.',
    });
    expect(conflictOf(failure(500))).toBeNull();
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/edit/edit-model.spec.ts --include src/app/records/records.service.spec.ts --include src/app/shared/problems.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./edit-model"
```

- [ ] **Step 3: Implement**

In `client/src/app/fields/secrets.service.ts`, replace:

```ts
import { apiBase, type RevealedSecret } from '../api/types';

/** Reading a stored secret value. Every reveal is audited by the API; the answer is never cached. */
@Injectable({ providedIn: 'root' })
export class SecretsService {
```

with:

```ts
import { apiBase, type RevealedSecret } from '../api/types';

/**
 * Stored secret values: reading one (every reveal is audited by the API; the answer is never cached) and storing a new
 * one, which the edit page does after the record is saved (the secret must be in the saved record first).
 */
@Injectable({ providedIn: 'root' })
export class SecretsService {
```

In `client/src/app/fields/secrets.service.ts`, replace:

```ts
    return revealed.value;
  }
}
```

with:

```ts
    return revealed.value;
  }

  /** PUT records/{id}/secrets/{fieldKey}/{valueId}: stores a new value, encrypted (Editors and Administrators). */
  async store(recordId: string, fieldKey: string, valueId: string, value: string): Promise<void> {
    const path = [recordId, 'secrets', fieldKey, valueId].map(encodeURIComponent).join('/');
    await firstValueFrom(this.http.put<void>(`${apiBase}/records/${path}`, { value }));
  }
}
```

Create `client/src/app/records/edit/edit-model.ts`:

```ts
import type { LayoutField, RecordResponse, Schemas } from '../../api/types';
import { cleanValue, copyDraft, sameValue } from '../../fields/drafts';
import { type EditField, type FieldLayout, type FieldTypes, entryOf, isKnownType } from '../../fields/field-type';
import { columnsOf } from '../../fields/types/table';
import { itemShape } from '../../fields/types/list';
import { LEAD_FIELD } from '../record-layout';

export type SectionDefinition = Schemas['SectionDefinitionResponse'];
export type FieldDefinition = Schemas['FieldDefinitionResponse'];
export type UpdateSystemRequest = Schemas['UpdateSystemRequest'];
export type UpdateComponentRequest = Schemas['UpdateComponentRequest'];

/**
 * The record as the edit page edits it (spec 2, section 3): its columns as their inputs hold them, every field's value
 * as a draft (fields/drafts.ts) and its own sections and fields. Angular signal forms' `form()` runs over this.
 */
export interface RecordDraft {
  name: string;
  shortDescription: string;
  /** "HRIS, Harbor, the HR system": typed with commas, as in the sample. */
  aliases: string;
  typeCode: string;
  classCode: string;
  ownerName: string;
  ownerEmail: string;
  values: Record<string, unknown>;
  extraSections: SectionDefinition[];
  extraFields: FieldDefinition[];
}

/** The record's columns, which the edit page's first section ("Identity") edits. */
export const COLUMNS = ['name', 'aliases', 'shortDescription', 'typeCode', 'classCode', 'ownerName', 'ownerEmail'] as const;
export type Column = (typeof COLUMNS)[number];

/** How the edit page names the columns (in changes, and when the API refuses one). */
export const COLUMN_LABELS: Readonly<Record<Column, string>> = {
  name: 'Name',
  aliases: 'Aliases',
  shortDescription: 'Short description',
  typeCode: 'Type',
  classCode: 'Class',
  ownerName: 'Owner',
  ownerEmail: 'Owner',
};

/** The first section's key and title: the record's columns. No section key can be this (keys are letters and digits). */
export const IDENTITY = { key: 'id-section', title: 'Identity' } as const;

/** A column's key among the changes and differences (`column-name`): no field key can be one (keys are letters and digits). */
export function columnKey(column: string): string {
  return `column-${column}`;
}

/** The longest short description the API keeps. */
export const SHORT_DESCRIPTION_MAX = 500;

/** "HRIS, Harbor, the HR system". */
export function aliasesText(aliases: readonly string[]): string {
  return aliases.join(', ');
}

/** The aliases typed, trimmed, without blanks. */
export function aliasList(text: string): string[] {
  return text
    .split(',')
    .map((alias) => alias.trim())
    .filter((alias) => alias.length > 0);
}

/** A field on the edit page, with where it sits and what marks it gets. */
export interface EditItem {
  readonly field: EditField & Pick<LayoutField, 'order' | 'pinned' | 'source'>;
  readonly layout: FieldLayout;
  /** Added to this record only. */
  readonly local: boolean;
}

/** A section of the edit page. */
export interface EditSection {
  readonly key: string;
  readonly title: string;
  readonly local: boolean;
  readonly items: readonly EditItem[];
}

/** The record's fields, read from its layout, with the record's own fields as the draft now has them. */
function fieldsOf(record: Pick<RecordResponse, 'layout'>, draft: Pick<RecordDraft, 'extraFields'>): (LayoutField & { readonly order: number })[] {
  const own = new Map(draft.extraFields.map((field) => [field.key, field]));
  const fields: LayoutField[] = record.layout
    .flatMap((section) => section.fields)
    .filter((field) => field.source === 'template' || own.has(field.key));
  for (const field of draft.extraFields) {
    if (!fields.some((f) => f.key === field.key)) {
      fields.push({ ...field, source: 'record' });
    }
  }

  return fields;
}

/**
 * The sections of the edit page after Identity: the template's and the record's own, in the layout's order, each with
 * its fields in order. Unlike the reading page, empty fields are shown (they are what people fill in), pinned fields
 * sit in their sections, and a field the template requires is marked. Fields and sections added on this page (Add
 * field) join the layout at once; a record-only section left with no fields is not shown.
 */
export function editSections(record: Pick<RecordResponse, 'layout'>, draft: Pick<RecordDraft, 'extraFields' | 'extraSections'>, types: FieldTypes): EditSection[] {
  const sections = new Map<string, { key: string; title: string; order: number; local: boolean }>();
  for (const section of record.layout) {
    if (section.source === 'template' || draft.extraSections.some((s) => s.key === section.key)) {
      sections.set(section.key, { key: section.key, title: section.title, order: section.order, local: section.source === 'record' });
    }
  }

  for (const section of draft.extraSections) {
    if (!sections.has(section.key)) {
      sections.set(section.key, { key: section.key, title: section.title, order: section.order, local: true });
    }
  }

  const fields = fieldsOf(record, draft);
  return [...sections.values()]
    .sort((a, b) => a.order - b.order)
    .map((section) => {
      const own = fields.filter((field) => field.section === section.key).sort((a, b) => a.order - b.order);
      const alone = own.length === 1 && entryOf(types, own[0]!.type).layout(own[0]!, types) === 'block';
      return {
        key: section.key,
        title: section.title,
        local: section.local,
        items: own.map((field) => ({
          field: { ...field, alone },
          layout: field.key === LEAD_FIELD && field.type === 'richText' ? 'wide' : entryOf(types, field.type).layout(field, types),
          local: field.source === 'record',
        })),
      };
    })
    .filter((section) => section.items.length > 0 || !section.local);
}

/** The draft of a record as it was read: every field of its layout has its editor's value. */
export function recordDraft(record: RecordResponse, types: FieldTypes): RecordDraft {
  const draft: RecordDraft = {
    name: record.name,
    shortDescription: record.shortDescription ?? '',
    aliases: aliasesText(record.aliases),
    typeCode: record.typeCode ?? '',
    classCode: record.classCode ?? '',
    ownerName: record.ownerName ?? '',
    ownerEmail: record.ownerEmail ?? '',
    values: {},
    extraSections: record.extraSections.map((section) => ({ ...section })),
    extraFields: record.extraFields.map((field) => ({ ...field })),
  };
  for (const field of record.layout.flatMap((section) => section.fields)) {
    draft.values[field.key] = entryOf(types, field.type).toDraft(copyDraft(record.values[field.key]), field, types);
  }

  return draft;
}

/** A field's draft value for a field added on the page: empty. */
export function emptyValue(field: FieldDefinition, types: FieldTypes): unknown {
  return entryOf(types, field.type).toDraft(null, field, types);
}

/** One unsaved change, as the edit page lists it: where it is and what it is. */
export interface Change {
  /** The field key, `column-{column}` for a column (`columnKey`), or `secret:{fieldKey}/{id}` for a secret's new value. */
  readonly key: string;
  readonly section: string;
  readonly label: string;
}

/**
 * What differs between the record as it was read and the draft: each column (the owner's name and email count as one
 * change), each field whose value would send something different, each field added on the page, and each secret value
 * typed. A field whose type can't be edited never counts.
 */
export function changesOf(
  before: RecordDraft,
  after: RecordDraft,
  sections: readonly EditSection[],
  secrets: readonly { readonly fieldKey: string; readonly valueId: string; readonly name: string }[] = [],
): Change[] {
  const changes: Change[] = [];
  for (const column of ['name', 'aliases', 'shortDescription', 'typeCode', 'classCode'] as const) {
    const same = column === 'aliases' ? sameValue(aliasList(before.aliases), aliasList(after.aliases)) : sameValue(before[column], after[column]);
    if (!same) {
      changes.push({ key: columnKey(column), section: IDENTITY.title, label: COLUMN_LABELS[column] });
    }
  }

  if (!sameValue(before.ownerName, after.ownerName) || !sameValue(before.ownerEmail, after.ownerEmail)) {
    changes.push({ key: columnKey('ownerName'), section: IDENTITY.title, label: COLUMN_LABELS.ownerName });
  }

  const added = new Set(after.extraFields.filter((field) => !before.extraFields.some((f) => f.key === field.key)).map((field) => field.key));
  for (const section of sections) {
    for (const { field } of section.items) {
      if (added.has(field.key) || !sameValue(before.values[field.key], after.values[field.key])) {
        changes.push({ key: field.key, section: section.title, label: field.label });
      }
    }
  }

  for (const removed of before.extraFields.filter((field) => !after.extraFields.some((f) => f.key === field.key))) {
    changes.push({ key: removed.key, section: 'Removed', label: removed.label });
  }

  for (const secret of secrets) {
    const section = sections.find((s) => s.items.some((item) => item.field.key === secret.fieldKey));
    changes.push({ key: `secret:${secret.fieldKey}/${secret.valueId}`, section: section?.title ?? '', label: `Value of ${secret.name || 'a secret'}` });
  }

  return changes;
}

/** A value as the save sends it: what the draft holds, cleaned; a value this version can't edit, exactly as stored. */
function sentValue(field: LayoutField | FieldDefinition, value: unknown, types: FieldTypes): unknown {
  const editable =
    field.type === 'list'
      ? isKnownType(types, itemShape(field).type) && !['list', 'table'].includes(itemShape(field).type)
      : field.type === 'table'
        ? columnsOf(field).length > 0 && columnsOf(field).every((column) => isKnownType(types, column.type))
        : isKnownType(types, field.type);
  return editable ? cleanValue(value) : (value ?? null);
}

/** The whole-record save (PUT): every member is sent; values the draft leaves empty are sent as null. */
export function updateRequest(
  kind: 'system' | 'component',
  record: Pick<RecordResponse, 'layout' | 'concurrencyStamp'>,
  draft: RecordDraft,
  types: FieldTypes,
): UpdateSystemRequest | UpdateComponentRequest {
  const values: Record<string, unknown> = {};
  for (const field of fieldsOf(record, draft)) {
    values[field.key] = sentValue(field, draft.values[field.key], types);
  }

  const common = {
    name: draft.name,
    shortDescription: blankToNull(draft.shortDescription),
    aliases: aliasList(draft.aliases),
    typeCode: blankToNull(draft.typeCode),
    ownerName: blankToNull(draft.ownerName),
    ownerEmail: blankToNull(draft.ownerEmail),
    values,
    extraSections: draft.extraSections,
    extraFields: draft.extraFields,
    concurrencyStamp: record.concurrencyStamp,
  };
  return kind === 'system' ? { ...common, classCode: blankToNull(draft.classCode) } : common;
}

function blankToNull(text: string): string | null {
  return text.trim() === '' ? null : text;
}
```

Create `client/src/app/records/edit/error-paths.ts`:

```ts
import type { FieldTree, ReadonlyFieldTree, ValidationError } from '@angular/forms/signals';
import { cleanValue } from '../../fields/drafts';
import { partLabel } from '../../fields/part-labels';
import { columnsOf } from '../../fields/types/table';
import { itemShape } from '../../fields/types/list';
import { asArray, asRecord } from '../../fields/values';
import { COLUMN_LABELS, type Column, type EditSection, IDENTITY, type RecordDraft } from './edit-model';

/**
 * Where the API says a problem is (spec 1, 10): `name`, `values.vendorName`, `values.supportPortal.url`,
 * `values.environments[<id>].ips[1]`, `values.ports[<row id>].port`, `extraFields[0].key`. Object values and table rows
 * are addressed by their id, so a path still finds its item after people reorder the list; plain lists by index.
 */
export type PathStep = { readonly prop: string } | { readonly id: string } | { readonly index: number };

const STEP = /([^.[\]]+)|\[([^\]]+)\]/g;

export function parsePath(path: string): PathStep[] {
  const steps: PathStep[] = [];
  for (const [, prop, bracket] of path.matchAll(STEP)) {
    if (prop !== undefined) {
      steps.push({ prop });
    } else if (bracket !== undefined) {
      steps.push(/^\d+$/.test(bracket) ? { index: Number(bracket) } : { id: bracket });
    }
  }

  return steps;
}

/** The index of the item with this id (compared ignoring case, as the API writes GUIDs in lower case). */
function indexOfId(items: readonly unknown[], id: string): number {
  return items.findIndex((item) => {
    const own = asRecord(item)?.['id'];
    return typeof own === 'string' && own.toLowerCase() === id.toLowerCase();
  });
}

type Tree = ReadonlyFieldTree<unknown>;

/**
 * One step down from a node, when the draft has what the step names: the child and the step in the draft's terms. The
 * API counts a plain list's items after the blank ones were left out (`cleanValue`), so `fromApi` turns its index into
 * the draft's.
 */
function stepInto(node: Tree, step: PathStep, fromApi: boolean): { readonly node: Tree; readonly step: PathStep } | null {
  const value = node().value();
  const children = node as unknown as Record<string | number, Tree | undefined>;
  if ('prop' in step) {
    const record = asRecord(value);
    const child = record && Object.hasOwn(record, step.prop) ? children[step.prop] : undefined;
    return child ? { node: child, step } : null;
  }

  if (!Array.isArray(value)) {
    return null;
  }

  const index = 'id' in step ? indexOfId(value, step.id) : fromApi ? value.flatMap((item, i) => (cleanValue(item) === null ? [] : [i]))[step.index] : step.index;
  const child = index !== undefined && index >= 0 && index < value.length ? children[index] : undefined;
  return child ? { node: child, step: 'id' in step ? step : { index: index! } } : null;
}

/** Follows the API's path as far as the draft goes: the node it reaches and the steps taken, in the draft's terms. */
function resolve(tree: Tree, path: string): { readonly node: Tree; readonly trail: readonly PathStep[] } {
  let node = tree;
  const trail: PathStep[] = [];
  for (const step of parsePath(path)) {
    const next = stepInto(node, step, true);
    if (!next) {
      break;
    }

    node = next.node;
    trail.push(next.step);
  }

  return { node, trail };
}

/**
 * The node of the form a path points at, or the nearest one above it that the draft has: a server's `ips[1]` is the
 * server's one IP input, and a path to something the page doesn't show lands on the form itself.
 */
export function nodeAt(tree: FieldTree<unknown>, path: string): FieldTree<unknown> {
  return resolve(tree, path).node as FieldTree<unknown>;
}

/** The node at the end of a trail, or null once something on the way is gone (an item removed, a field taken off). */
function follow(tree: Tree, trail: readonly PathStep[]): Tree | null {
  let node = tree;
  for (const step of trail) {
    const next = stepInto(node, step, false);
    if (!next) {
      return null;
    }

    node = next.node;
  }

  return node;
}

function pathOf(steps: readonly PathStep[]): string {
  return steps.map((step) => ('prop' in step ? `.${step.prop}` : 'id' in step ? `[${step.id}]` : `[${step.index}]`)).join('').replace(/^\./, '');
}

/**
 * A problem the API reported: the path it is at in the draft's terms (a plain list's index counts the blank items too),
 * the steps to the node it is placed on, and the value that node had then. It stands until that value changes (then
 * it is the person's new value, which the API hasn't judged yet) or the node goes (its item removed).
 */
export interface PlacedError {
  readonly path: string;
  readonly message: string;
  readonly trail: readonly PathStep[];
  readonly snapshot: string | undefined;
}

/** A placed problem as signal forms shows it on its node (`errors()`) and in the form's `errorSummary()`. */
export interface ServerError extends ValidationError.WithFieldTree {
  readonly kind: 'server';
  readonly message: string;
  readonly path: string;
}

export function isServerError(error: ValidationError): error is ServerError {
  return error.kind === 'server' && typeof (error as Partial<ServerError>).path === 'string';
}

/** The API's errors (a 400's `errors`, or an upgrade's), each message placed on its node. */
export function placeErrors(tree: Tree, errors: Readonly<Record<string, readonly string[]>>): PlacedError[] {
  return Object.entries(errors).flatMap(([path, messages]) => {
    const { node, trail } = resolve(tree, path);
    const steps = parsePath(path);
    const at = pathOf([...trail, ...steps.slice(trail.length)]);
    return messages.map((message) => ({ path: at, message, trail, snapshot: JSON.stringify(node().value()) }));
  });
}

/** The placed problems whose nodes are still there with the values the API refused, as signal forms errors. */
export function standing(tree: Tree, placed: readonly PlacedError[]): ServerError[] {
  return placed.flatMap((error) => {
    const node = follow(tree, error.trail);
    return node && JSON.stringify(node().value()) === error.snapshot ? [{ kind: 'server' as const, message: error.message, path: error.path, fieldTree: node }] : [];
  });
}

/** How the edit page names the place a problem is: "Environments · row 1" and "IP address". */
export interface PathName {
  /** The section, then the field (unless it is alone in its section), then the row. */
  readonly where: readonly string[];
  readonly label: string;
  /** The section the problem is in (its outline entry counts it), or null when it is in none. */
  readonly section: string | null;
}

/** Names the place a path points at, in the words of the edit page. */
export function describePath(path: string, sections: readonly EditSection[], draft: RecordDraft): PathName {
  const steps = parsePath(path);
  const first = steps[0];
  if (first && 'prop' in first && (Object.hasOwn(COLUMN_LABELS, first.prop) as boolean)) {
    return { where: [IDENTITY.title], label: COLUMN_LABELS[first.prop as Column], section: IDENTITY.key };
  }

  if (first && 'prop' in first && (first.prop === 'extraFields' || first.prop === 'extraSections')) {
    const index = steps[1] && 'index' in steps[1] ? steps[1].index : -1;
    const own = first.prop === 'extraFields' ? draft.extraFields[index]?.label : draft.extraSections[index]?.title;
    return { where: ['Added to this record'], label: own ?? (first.prop === 'extraFields' ? 'A field' : 'A section'), section: null };
  }

  const key = first && 'prop' in first && first.prop === 'values' && steps[1] && 'prop' in steps[1] ? steps[1].prop : null;
  const section = key ? sections.find((s) => s.items.some((item) => item.field.key === key)) : undefined;
  const field = section?.items.find((item) => item.field.key === key)?.field;
  if (!section || !field) {
    return { where: [], label: path, section: null };
  }

  const rest = steps.slice(2);
  const named = field.alone ? [section.title] : [section.title, field.label];
  if (rest.length === 0) {
    return { where: [section.title], label: field.label, section: section.key };
  }

  const next = rest[0]!;
  if ('prop' in next) {
    return { where: named, label: partLabel(field.type, next.prop), section: section.key };
  }

  const items = asArray(draft.values[field.key]);
  const index = 'id' in next ? indexOfId(items, next.id) : next.index;
  const isTable = field.type === 'table';
  const isPlain = !isTable && !['contact', 'server', 'certificate', 'secret'].includes(itemShape(field).type);
  const row = `${isPlain ? 'item' : 'row'} ${index >= 0 ? index + 1 : '?'}`;
  const part = rest[1] && 'prop' in rest[1] ? rest[1].prop : null;
  if (!part) {
    return { where: named, label: row.charAt(0).toUpperCase() + row.slice(1), section: section.key };
  }

  const label = isTable ? (columnsOf(field).find((column) => column.key === part)?.label ?? part) : partLabel(itemShape(field).type, part);
  return { where: [...named, row], label, section: section.key };
}
```

Create `client/src/app/records/records.service.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type RecordResponse, type Schemas } from '../api/types';

export type RecordKind = 'system' | 'component';
export type CreateSystemRequest = Schemas['CreateSystemRequest'];
export type CreateComponentRequest = Schemas['CreateComponentRequest'];
export type UpgradeTemplateResponse = Schemas['UpgradeTemplateResponse'];

function collection(kind: RecordKind): string {
  return kind === 'system' ? 'systems' : 'components';
}

/**
 * Writing systems and components (spec 5): create, the whole-record save, archive, restore and the template upgrade.
 * Thin, as ReviewsService is: each call is one request, and its failure is the HttpErrorResponse for the page to read
 * (shared/problems.ts). The antiforgery retry covers every one of them.
 */
@Injectable({ providedIn: 'root' })
export class RecordsService {
  private readonly http = inject(HttpClient);

  /** GET systems/{id} or components/{id}: the record as it is now. */
  get(kind: RecordKind, id: string): Promise<RecordResponse> {
    return firstValueFrom(this.http.get<RecordResponse>(`${apiBase}/${collection(kind)}/${encodeURIComponent(id)}`));
  }

  /** PUT systems/{id} or components/{id}: saves the whole record. */
  update(kind: RecordKind, id: string, request: Schemas['UpdateSystemRequest'] | Schemas['UpdateComponentRequest']): Promise<RecordResponse> {
    return firstValueFrom(this.http.put<RecordResponse>(`${apiBase}/${collection(kind)}/${encodeURIComponent(id)}`, request));
  }

  /** POST systems: a new system on its template's current version. */
  createSystem(request: CreateSystemRequest): Promise<RecordResponse> {
    return firstValueFrom(this.http.post<RecordResponse>(`${apiBase}/systems`, request));
  }

  /** POST systems/{id}/components: a new component of the system. */
  createComponent(systemId: string, request: CreateComponentRequest): Promise<RecordResponse> {
    return firstValueFrom(this.http.post<RecordResponse>(`${apiBase}/systems/${encodeURIComponent(systemId)}/components`, request));
  }

  /** DELETE systems/{id} or components/{id}: archives it with its components, as one batch. */
  archive(kind: RecordKind, id: string): Promise<RecordResponse> {
    return firstValueFrom(this.http.delete<RecordResponse>(`${apiBase}/${collection(kind)}/${encodeURIComponent(id)}`));
  }

  /** POST records/{id}/restore: brings it back with the components archived together with it. */
  restore(id: string): Promise<RecordResponse> {
    return firstValueFrom(this.http.post<RecordResponse>(`${apiBase}/records/${encodeURIComponent(id)}/restore`, null));
  }

  /** POST records/{id}/upgrade-template: the record on its template's newest version, and values that break its rules. */
  upgradeTemplate(id: string, concurrencyStamp: string): Promise<UpgradeTemplateResponse> {
    return firstValueFrom(this.http.post<UpgradeTemplateResponse>(`${apiBase}/records/${encodeURIComponent(id)}/upgrade-template`, { concurrencyStamp }));
  }
}
```

In `client/src/app/shared/problems.ts`, replace:

```ts
import { HttpErrorResponse } from '@angular/common/http';
import type { ProblemDetails } from '../api/types';

/**
```

with:

```ts
import { HttpErrorResponse } from '@angular/common/http';
import type { ConflictProblem, ProblemDetails } from '../api/types';

/**
```

In `client/src/app/shared/problems.ts`, replace:

```ts
  return null;
}
```

with:

```ts
  return null;
}

/** A refused save's problems by path (a 400 with `errors`), or null for any other failure. */
export function validationErrors(error: unknown): Readonly<Record<string, readonly string[]>> | null {
  if (!(error instanceof HttpErrorResponse) || error.status !== 400 || !error.error || typeof error.error !== 'object') {
    return null;
  }

  const errors = (error.error as { errors?: unknown }).errors;
  return errors && typeof errors === 'object' && Object.keys(errors).length > 0 ? (errors as Record<string, readonly string[]>) : null;
}

/**
 * A 409: someone else saved first when it carries the record's current stamp (spec 2, section 3, "Conflicts"), or a
 * refusal to show as it is (archived meanwhile, a name taken). Null for any other failure.
 */
export function conflictOf(error: unknown): { readonly stamp: string | null; readonly title: string } | null {
  if (!(error instanceof HttpErrorResponse) || error.status !== 409) {
    return null;
  }

  const problem = (error.error && typeof error.error === 'object' ? error.error : {}) as ConflictProblem;
  return {
    stamp: typeof problem.currentConcurrencyStamp === 'string' ? problem.currentConcurrencyStamp : null,
    title: titleOf(error) ?? 'Someone else changed this record.',
  };
}
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  430 passed (430)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/fields/secrets.service.ts \
  client/src/app/records/edit/edit-model.spec.ts \
  client/src/app/records/edit/edit-model.ts \
  client/src/app/records/edit/error-paths.ts \
  client/src/app/records/records.service.spec.ts \
  client/src/app/records/records.service.ts \
  client/src/app/shared/problems.spec.ts \
  client/src/app/shared/problems.ts
git commit -m "feat(client): the edit page's model: the record's draft, its sections, its changes, the save request and the API's error paths

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: The edit page

The sample's edit screen (Decision 6): Identity, every section, the outline, the unsaved-changes list and the save bar; the API's problems placed and listed (Decision 3); new secret values sent after the record, with a notice when one isn't stored (Decision 5). The record page gets "Edit". Until plan 2b-2, a 409 with a stamp says someone else saved and keeps the edits.

**Files:**
- Create: `client/src/app/records/edit/edit-outline.ts`, `client/src/app/records/edit/edit-page.html`, `client/src/app/records/edit/edit-page.ts`, `client/src/app/records/edit/edit-section.ts`, `client/src/app/records/edit/identity-section.ts`
- Modify: `client/src/app/app.routes.ts`, `client/src/app/records/record-page.html`
- Test: `client/src/app/records/edit/testing.ts`, `client/src/app/records/edit/edit-page.spec.ts`, `client/src/app/records/record-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/records/edit/testing.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { LookupValue, MeResponse, RecordResponse } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { RecordNames } from '../../shared/record-names.service';
import { ToastService } from '../../shared/toast.service';
import { EditPage } from './edit-page';

const lookup = (code: string, label: string, reviewCycleDays: number | null = null): LookupValue => ({ code, label, sortOrder: 10, isActive: true, reviewCycleDays, inverseLabel: null });

/** The lookups of the sample data. */
export const LOOKUPS: Readonly<Record<string, LookupValue[]>> = {
  SystemType: [lookup('Vended', 'Vended'), lookup('Developed', 'Developed')],
  SystemClass: [lookup('A', 'A', 90), lookup('B', 'B', 180), lookup('C', 'C', 365), lookup('D', 'D', 365)],
  Environment: [lookup('Production', 'Production'), lookup('Integration', 'Integration'), lookup('Development', 'Development')],
  LinkType: [lookup('depends-on', 'Depends on')],
};

/** The signed-in user (an Editor unless a test says otherwise), and the toasts shown. */
export const editUser = signal<MeResponse | null>(null);
export const shownToasts = vi.fn();

/** The record page, standing in for the real one where the edit page goes after a save. */
@Component({ selector: 'app-record-stub', template: '<h1>Record page</h1>' })
class RecordStub {}

/** What the edit page needs in a test: HTTP to answer, its routes, a fixed today, lookups, a user and toasts. */
export function editPageProviders() {
  editUser.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
  shownToasts.mockReset();
  return [
    provideHttpClient(),
    provideHttpClientTesting(),
    provideRouter(
      [
        { path: 'systems/:id/edit', component: EditPage, data: { kind: 'system' } },
        { path: 'components/:id/edit', component: EditPage, data: { kind: 'component' } },
        { path: 'systems/:id', component: RecordStub },
        { path: 'components/:id', component: RecordStub },
      ],
      withComponentInputBinding(),
    ),
    { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
    {
      provide: LookupsService,
      useValue: {
        values: (category: string) => LOOKUPS[category] ?? [],
        find: (category: string, code: string | null) => (LOOKUPS[category] ?? []).find((value) => value.code === code),
        label: (_category: string, code: string) => code,
        failed: () => false,
        reload: () => undefined,
      },
    },
    { provide: RecordNames, useValue: { find: vi.fn().mockResolvedValue(null) } },
    { provide: AuthService, useValue: { user: editUser } },
    { provide: ToastService, useValue: { show: shownToasts } },
  ];
}

/** Opens a record's edit page and answers its reads (the record, its files, and a component's system). */
export async function openEditPage(
  harness: RouterTestingHarness,
  record: RecordResponse,
  options: { readonly system?: RecordResponse } = {},
): Promise<HTMLElement> {
  const http = TestBed.inject(HttpTestingController);
  const kind = record.kind === 'system' ? 'systems' : 'components';
  void harness.navigateByUrl(`/${kind}/${record.id}/edit`);
  await vi.waitFor(() => http.expectOne(`/api/v1/${kind}/${record.id}`).flush(record), { interval: 1 });
  http.expectOne(`/api/v1/records/${record.id}/attachments`).flush([]);
  if (options.system) {
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${options.system!.id}`).flush(options.system!), { interval: 1 });
  }

  await harness.fixture.whenStable();
  // The editors load lazily; the page is ready once each field has one.
  await vi.waitFor(() => {
    const page = harness.routeNativeElement!;
    expect([...page.querySelectorAll('app-field-editor')].every((editor) => editor.children.length > 0)).toBe(true);
  });
  await harness.fixture.whenStable();
  return harness.routeNativeElement!;
}
```

Create `client/src/app/records/edit/edit-page.spec.ts`:

```ts
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { RecordResponse } from '../../api/types';
import { typeInto } from '../../fields/editors/testing';
import { words } from '../../testing';
import { FEED_ID, HARBOR_ID, SFTP_SECRET_ID, feed, harbor } from '../testing';
import { editPageProviders, editUser, openEditPage, shownToasts } from './testing';

/** Harbor HR as the API sends it: its own Operations section is in its layout and its definitions alike. */
function harborHr(overrides: Partial<RecordResponse> = {}): RecordResponse {
  return harbor({
    extraSections: [{ key: 'operations', title: 'Operations', order: 90 }],
    extraFields: [{ key: 'maintenanceWindow', section: 'operations', label: 'Maintenance window', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false }],
    ...overrides,
  });
}

describe('EditPage', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: editPageProviders() });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  function button(page: HTMLElement, name: string): HTMLButtonElement {
    return [...page.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === name)!;
  }

  it('shows the whole record as a form: Identity, then every section with its fields, empty ones included', async () => {
    const page = await openEditPage(harness, harborHr());

    expect(TestBed.inject(Title).getTitle()).toBe('Editing Harbor HR · VITALS');
    expect(words(page.querySelector('.crumbs'))).toBe('Systems Harbor HR Edit');
    expect(words(page.querySelector('.edit-head'))).toBe('A Editing Harbor HR Template: Vended System (v1) · 1 field added to this record View record');
    expect([...page.querySelectorAll('.fset .rsec__title')].map((h) => h.textContent?.trim())).toEqual([
      'Identity', 'Overview', 'Environments', 'Support contacts', 'Vendor', 'License and contract', 'Certificates and secrets', 'Operations',
    ]);
    expect(page.querySelector<HTMLInputElement>('#id-name')!.value).toBe('Harbor HR');
    expect(page.querySelector<HTMLInputElement>('#id-aliases')!.value).toBe('HRIS, Harbor');
    expect(page.querySelector<HTMLInputElement>('#w-column-classCode input[aria-label="Class A, reviewed every 90 days"]')!.checked).toBe(true);
    expect(words(page.querySelector('#w-column-ownerName'))).toBe('Owner DW Dana Whitfield dana.whitfield@riverton.example Change');
    expect(page.querySelector<HTMLInputElement>('#w-renewalDate input')!.value).toBe('');
    expect(words(page.querySelector('#es-environments .fset__head'))).toBe('03 Environments');
    expect(page.querySelector('#es-operations')!.classList).toContain('fset--local');
    expect(words(page.querySelector('#es-operations .fset__desc'))).toBe('Not part of the Vended System template. Other records don’t get these fields.');
    expect([...page.querySelectorAll('.outline li')].map((li) => words(li))).toEqual([
      '01 Identity OK', '02 Overview OK', '03 Environments OK', '04 Support contacts OK', '05 Vendor OK', '06 License and contract Empty', '07 Certificates and secrets OK', '08 Operations OK',
    ]);
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes Last saved 3 days ago by Marcus Lee');
  });

  it('marks what changed: the field, its section, the outline and the unsaved changes', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
    await harness.fixture.whenStable();

    expect(words(page.querySelector('#w-vendorName label'))).toBe('Vendor name Edited');
    expect(words(page.querySelector('#es-vendor .fset__end'))).toBe('Edited');
    expect(words(page.querySelectorAll('.outline li')[4]!)).toBe('05 Vendor Edited');
    expect(words(page.querySelector('.savebar__status'))).toBe('1 unsaved change Last saved 3 days ago by Marcus Lee');

    const chip = page.querySelector<HTMLButtonElement>('.dirtychip')!;
    chip.click();
    await harness.fixture.whenStable();
    expect(chip.getAttribute('aria-expanded')).toBe('true');
    expect(words(page.querySelector('#changes'))).toBe('Vendor Vendor name');
  });

  it('saves the whole record and opens its page', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
    button(page, 'Save changes').click();

    const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }));
    expect(put.request.body).toMatchObject({ name: 'Harbor HR', classCode: 'A', concurrencyStamp: 'stamp', values: expect.objectContaining({ vendorName: 'Northwind' }) });
    put.flush(harborHr({ values: { ...harborHr().values, vendorName: 'Northwind' }, concurrencyStamp: 'stamp-2' }));
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR_ID}`));

    expect(shownToasts).toHaveBeenCalledWith('Saved 1 change to Harbor HR.');
  });

  it('keeps what was typed while a save was on its way', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#w-vendorName input')!, 'Northwind ');
    button(page, 'Save changes').click();
    const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }));
    typeInto(page.querySelector('#w-maintenanceWindow input')!, 'Saturdays');
    put.flush(harborHr({ values: { ...harborHr().values, vendorName: 'Northwind' }, concurrencyStamp: 'stamp-2' }));
    await vi.waitFor(() => expect(shownToasts).toHaveBeenCalledWith('Saved 1 change to Harbor HR. What you typed since isn’t saved yet.'));
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR_ID}/edit`);
    expect(page.querySelector<HTMLInputElement>('#w-maintenanceWindow input')!.value).toBe('Saturdays');
    // The value as the server saved it ("Northwind", trimmed) isn't a change.
    expect(page.querySelector<HTMLInputElement>('#w-vendorName input')!.value).toBe('Northwind');
    expect(words(page.querySelector('.savebar__status'))).toMatch(/^1 unsaved change/);
  });

  it('places the API’s problems on their fields, lists them, counts them in the outline and keeps the edits', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#es-environments input[id$="-0-ips"]')!, '10.20.4.311');
    button(page, 'Save changes').click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(
      {
        title: 'One or more validation errors occurred.',
        status: 400,
        errors: { 'values.environments[s1].ips[0]': ['10.20.4.311 is not a valid IPv4 address.'], ownerEmail: ['Enter a valid email address.'] },
      },
      { status: 400, statusText: 'Bad Request' },
    );
    await harness.fixture.whenStable();

    expect(words(page.querySelector('#err-summary'))).toBe(
      '2 To fix Harbor HR wasn’t saved. 2 values need fixing. Your change is still here. Fix these values, then save again. ' +
        'Environments · row 1 IP address 10.20.4.311 is not a valid IPv4 address. Identity Owner Enter a valid email address.',
    );
    expect(document.activeElement?.id).toBe('errors-title');
    const ips = page.querySelector<HTMLInputElement>('#es-environments input[id$="-0-ips"]')!;
    expect(ips.value).toBe('10.20.4.311');
    expect(ips.getAttribute('aria-invalid')).toBe('true');
    expect(words(page.querySelectorAll('.outline li')[2]!)).toBe('03 Environments 1 error');
    expect(words(page.querySelector('#es-environments .fset__end'))).toBe('1 error');
    expect(page.querySelector('#id-owner-email')!.getAttribute('aria-invalid')).toBe('true');
    expect(words(page.querySelector('.savebar__status'))).toContain('2 errors to fix');

    page.querySelector<HTMLAnchorElement>('#err-summary .plist a')!.click();
    expect(document.activeElement).toBe(ips);

    typeInto(ips, '10.20.4.31');
    await harness.fixture.whenStable();
    expect(ips.getAttribute('aria-invalid')).toBeNull();
    expect(words(page.querySelectorAll('.outline li')[2]!)).toBe('03 Environments Edited');
    expect(words(page.querySelector('#errors-title'))).toBe('Harbor HR wasn’t saved. 1 value needs fixing.');

    // The owner's form stays open while its problem is fixed.
    const email = page.querySelector<HTMLInputElement>('#id-owner-email')!;
    typeInto(email, 'dana@riverton.example');
    await harness.fixture.whenStable();
    expect(page.querySelector('#id-owner-email')).toBe(email);
    expect(page.querySelector('#err-summary')).toBeNull();
  });

  it('drops a problem with the row it was on, and the page goes on working', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#es-environments input[id$="-0-ips"]')!, '10.20.4.311');
    button(page, 'Save changes').click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(
      { title: 'One or more validation errors occurred.', status: 400, errors: { 'values.environments[s1].ips[0]': ['10.20.4.311 is not a valid IPv4 address.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await harness.fixture.whenStable();
    expect(words(page.querySelectorAll('.outline li')[2]!)).toBe('03 Environments 1 error');

    page.querySelector<HTMLButtonElement>('#es-environments button[aria-label="Remove row 1"]')!.click();
    await harness.fixture.whenStable();

    expect(page.querySelectorAll('#es-environments tbody tr:not(.etable__notes)')).toHaveLength(1);
    expect(words(page.querySelectorAll('.outline li')[2]!)).toBe('03 Environments Edited');
    expect(page.querySelector('#err-summary')).toBeNull();
    typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
    await harness.fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toContain('2 unsaved changes');
  });

  it('says why a save was refused when it isn’t about a value, and keeps the edits', async () => {
    const page = await openEditPage(harness, harborHr());
    typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
    button(page, 'Save changes').click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(
      { title: 'This record is archived. Restore it before changing it.', status: 409 },
      { status: 409, statusText: 'Conflict' },
    );
    await harness.fixture.whenStable();

    expect(words(page.querySelector('[aria-labelledby="failure-title"]'))).toBe('Not saved Harbor HR wasn’t saved This record is archived. Restore it before changing it.');
    expect(page.querySelector<HTMLInputElement>('#w-vendorName input')!.value).toBe('Northwind');
    expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR_ID}/edit`);
  });

  it('saves nothing when nothing changed', async () => {
    const page = await openEditPage(harness, harborHr());
    button(page, 'Save changes').click();
    await harness.fixture.whenStable();

    expect(shownToasts).toHaveBeenCalledWith('There are no changes to save.');
  });

  it('stores a new secret value after the record, and keeps one that wasn’t stored to try again', async () => {
    const page = await openEditPage(harness, feed(), { system: harborHr() });
    expect(words(page.querySelector('#w-column-classCode, .fset .vstate'))).toBe('A Class A, set by Harbor HR. Reviewed every 90 days.');
    expect(words(page.querySelector('.crumbs'))).toBe('Systems Harbor HR Payroll export feed Edit');

    button(page, 'Replace value').click();
    await harness.fixture.whenStable();
    typeInto(page.querySelector<HTMLInputElement>('#w-secrets input[id$="-value"]')!, 'n3w-p@ss');
    await harness.fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toContain('1 unsaved change');
    button(page, 'Save changes').click();

    // Only the value changed, so the record isn't saved again.
    const store = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/records/${FEED_ID}/secrets/secrets/${SFTP_SECRET_ID}` }));
    expect(store.request.body).toEqual({ value: 'n3w-p@ss' });
    store.flush({ title: 'The server had a problem.' }, { status: 500, statusText: 'Server Error' });
    await vi.waitFor(() => expect(page.querySelector('#notstored-title')).not.toBeNull());
    await harness.fixture.whenStable();

    expect(words(page.querySelector('[aria-labelledby="notstored-title"]'))).toBe(
      'Not stored Payroll export feed saved, but one secret value wasn’t stored The new value of svc_harbor_sftp is still on this page, not in VITALS. Try again before you leave. Go to svc_harbor_sftp',
    );
    expect(words(page.querySelector('.savebar__status'))).toMatch(/^1 secret value not stored Everything else saved at /);
    expect(page.querySelector<HTMLInputElement>('#w-secrets input[id$="-value"]')!.value).toBe('n3w-p@ss');

    [...page.querySelectorAll<HTMLButtonElement>('.savebar button')].find((b) => words(b) === 'Try again')!.click();
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/records/${FEED_ID}/secrets/secrets/${SFTP_SECRET_ID}` }))).flush(null, {
      status: 204,
      statusText: 'No Content',
    });
    await vi.waitFor(() => expect(shownToasts).toHaveBeenCalledWith('Stored the new secret value.'));
    await harness.fixture.whenStable();
    expect(words(page.querySelector('.vok'))).toBe('Stored the new value of svc_harbor_sftp just now.');
    expect(words(page.querySelector('.savebar__status'))).toMatch(/^No unsaved changes/);
  });

  it('saves the record first, then its new secret values', async () => {
    const page = await openEditPage(harness, feed(), { system: harborHr() });
    typeInto(page.querySelector('#w-protocol input')!, 'SFTP (port 2222)');
    button(page, 'Replace value').click();
    await harness.fixture.whenStable();
    typeInto(page.querySelector<HTMLInputElement>('#w-secrets input[id$="-value"]')!, 'n3w-p@ss');
    button(page, 'Save changes').click();

    const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/components/${FEED_ID}` }));
    expect(JSON.stringify(put.request.body)).not.toContain('n3w-p@ss');
    put.flush(feed({ values: { ...feed().values, protocol: 'SFTP (port 2222)' }, concurrencyStamp: 'stamp-2' }));
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/records/${FEED_ID}/secrets/secrets/${SFTP_SECRET_ID}` }))).flush(null, { status: 204, statusText: 'No Content' });
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe(`/components/${FEED_ID}`));

    expect(shownToasts).toHaveBeenCalledWith('Saved 2 changes to Payroll export feed.');
  });

  it('won’t save a new secret value until its secret has a name', async () => {
    const page = await openEditPage(harness, feed(), { system: harborHr() });
    button(page, 'Add secret').click();
    await harness.fixture.whenStable();
    const store = [...page.querySelectorAll<HTMLInputElement>('#w-secrets input[type="checkbox"]')].at(-1)!;
    store.click();
    await harness.fixture.whenStable();
    typeInto([...page.querySelectorAll<HTMLInputElement>('#w-secrets input[id$="-value"]')].at(-1)!, 's3cret');
    await harness.fixture.whenStable();
    button(page, 'Save changes').click();
    await harness.fixture.whenStable();

    http.expectNone({ method: 'PUT' });
    expect(words(page.querySelector('#err-summary .plist'))).toBe('Certificates and secrets · row 2 Name Name this secret, so its new value has somewhere to be stored.');
    const name = [...page.querySelectorAll<HTMLInputElement>('#w-secrets input[id$="-name"]')].at(-1)!;
    expect(name.getAttribute('aria-invalid')).toBe('true');

    typeInto(name, 'svc_payroll_backup');
    button(page, 'Save changes').click();
    const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/components/${FEED_ID}` }));
    const secrets = put.request.body.values.secrets as { id: string; name: string }[];
    expect(secrets.map((secret) => secret.name)).toEqual(['svc_harbor_sftp', 'svc_payroll_backup']);
    put.flush(feed({ values: { ...feed().values, secrets }, concurrencyStamp: 'stamp-2' }));
    const value = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/records/${FEED_ID}/secrets/secrets/${secrets[1]!.id}` }));
    expect(value.request.body).toEqual({ value: 's3cret' });
    value.flush(null, { status: 204, statusText: 'No Content' });
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe(`/components/${FEED_ID}`));
  });

  it('says why a record can’t be edited here: a Reader, or an archived record', async () => {
    editUser.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', roles: ['Reader'] });
    const page = await openEditPage(harness, harborHr());
    expect(words(page.querySelector('.regmsg__body'))).toBe('Harbor HR can’t be edited here Your role can’t edit records. Ask a VITALS administrator if you need to. View record');
    expect(page.querySelector('form')).toBeNull();
  });

  it('says an archived record can’t be edited', async () => {
    const page = await openEditPage(harness, harborHr({ isArchived: true }));
    expect(words(page.querySelector('.regmsg__body p'))).toBe('This system is archived. Restore it before changing it.');
  });

  it('says when the record doesn’t exist', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/edit`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush({ title: 'Not found' }, { status: 404, statusText: 'Not Found' });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([]);
    await harness.fixture.whenStable();

    expect(words(harness.routeNativeElement!.querySelector('h1'))).toBe('This record doesn’t exist or was deleted');
  });
});
```

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
  });

  it('asks for an optional note and says when the next review will be due', async () => {
    const page = await open();
```

with:

```ts
  });

  const editLink = (page: HTMLElement) => [...page.querySelectorAll<HTMLAnchorElement>('.toolbar a.btn')].find((a) => a.textContent?.trim() === 'Edit');

  it('offers Editors “Edit”, which opens the edit page', async () => {
    expect(editLink(await open())?.getAttribute('href')).toBe(`/systems/${HARBOR_ID}/edit`);
  });

  it('keeps “Edit” from archived records', async () => {
    expect(editLink(await open(harbor({ isArchived: true })))).toBeUndefined();
  });

  it('keeps “Edit” from Readers', async () => {
    user.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', roles: ['Reader'] });
    expect(editLink(await open())).toBeUndefined();
  });

  it('asks for an optional note and says when the next review will be due', async () => {
    const page = await open();
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/edit/edit-page.spec.ts --include src/app/records/record-page.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./edit-page"
```

- [ ] **Step 3: Implement**

In `client/src/app/app.routes.ts`, replace:

```ts
import { SignIn } from './sign-in/sign-in';

/** A system's page and a component's page are one screen, told which kind they show. */
const recordPage = () => import('./records/record-page').then((m) => m.RecordPage);

/**
```

with:

```ts
import { SignIn } from './sign-in/sign-in';

/** A system's page and a component's page are one screen, told which kind they show; so are their edit pages. */
const recordPage = () => import('./records/record-page').then((m) => m.RecordPage);
const editPage = () => import('./records/edit/edit-page').then((m) => m.EditPage);

/**
```

In `client/src/app/app.routes.ts`, replace:

```ts
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component' },
      { path: 'knowledge', loadComponent: () => import('./knowledge/knowledge-list').then((m) => m.KnowledgeList), title: 'Knowledge' },
      {
```

with:

```ts
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System' },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component' },
      { path: 'components/:id/edit', loadComponent: editPage, data: { kind: 'component' }, title: 'Edit component' },
      { path: 'knowledge', loadComponent: () => import('./knowledge/knowledge-list').then((m) => m.KnowledgeList), title: 'Knowledge' },
      {
```

Create `client/src/app/records/edit/edit-outline.ts`:

```ts
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Icon } from '../../shared/icon';

/** Where a section stands: its problems, its required fields still empty, whether it changed, whether it is empty. */
export interface SectionStatus {
  readonly errors: number;
  readonly todo: number;
  readonly edited: boolean;
  readonly empty: boolean;
}

/** An entry of the outline. */
export interface OutlineEntry {
  readonly key: string;
  readonly number: string;
  readonly title: string;
  readonly local: boolean;
  readonly status: SectionStatus;
}

/**
 * The edit page's outline (the sample's "Sections" panel): each section with where it stands, problems first ("2
 * errors"), then required fields still to fill, then "Edited", "Empty" or "OK"; and how many required fields are
 * filled. Choosing a section goes to it.
 */
@Component({
  selector: 'app-edit-outline',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <aside class="outline panel" aria-labelledby="outline-title">
      <div class="panel__head"><h2 class="panel__title" id="outline-title">Sections</h2></div>
      <ol>
        @for (entry of entries(); track entry.key) {
          <li>
            <a [href]="'#es-' + entry.key" (click)="go($event, entry.key)">
              <span class="rsec__no">{{ entry.number }}</span>
              <span [class.outline__local]="entry.local">{{ entry.title }}</span>
              @let s = entry.status;
              @if (s.errors > 0) {
                <span class="st st--err"><app-icon name="alert" size="xs" />{{ s.errors }} {{ s.errors === 1 ? 'error' : 'errors' }}</span>
              } @else if (s.todo > 0) {
                <span class="st st--todo">{{ s.todo }} to fill</span>
              } @else if (s.edited) {
                <span class="st st--edit">Edited</span>
              } @else if (s.empty) {
                <span class="st muted">Empty</span>
              } @else {
                <span class="st st--ok"><app-icon name="check" size="xs" />OK</span>
              }
            </a>
          </li>
        }
      </ol>
      <div class="panel__foot"><span>Required fields: {{ filled() }} of {{ required() }} filled</span></div>
    </aside>
  `,
})
export class EditOutline {
  readonly entries = input.required<readonly OutlineEntry[]>();
  readonly required = input.required<number>();
  readonly filled = input.required<number>();

  /** A section was chosen (its key); the page scrolls to it and puts focus on its title. */
  readonly jump = output<string>();

  protected go(event: Event, key: string): void {
    event.preventDefault();
    this.jump.emit(key);
  }
}
```

Create `client/src/app/records/edit/edit-page.html`:

```html
@if (notFound()) {
  <section class="screen" aria-labelledby="missing-title">
    <div class="reg">
      <div class="regmsg">
        <span class="slot" aria-hidden="true">?</span>
        <div class="regmsg__body">
          <h1 class="page-title" id="missing-title" tabindex="-1" data-focus>This record doesn’t exist or was deleted</h1>
          <p>Check the link, or find the {{ kind() }} on the Systems list.</p>
          <div class="actions"><a class="btn btn--primary" routerLink="/systems"><app-icon name="systems" />Go to Systems</a></div>
        </div>
      </div>
    </div>
  </section>
} @else if (loadProblem(); as problem) {
  <section class="screen" aria-labelledby="failed-title">
    <div class="reg">
      <div class="regmsg">
        <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
        <div class="regmsg__body" role="alert">
          <h1 class="page-title" id="failed-title" tabindex="-1" data-focus>This {{ kind() }} didn’t load</h1>
          <p>{{ problem }}</p>
          <div class="actions"><button class="btn" type="button" (click)="read.reload()"><app-icon name="retry" />Try again</button></div>
        </div>
      </div>
    </div>
  </section>
} @else if (baseline(); as r) {
  <section class="screen" aria-labelledby="edit-title">
    <nav class="crumbs" aria-label="Breadcrumb">
      <a routerLink="/systems">Systems</a>
      @if (r.kind === 'component' && r.systemId) {
        <app-icon name="chev" size="xs" /><a [routerLink]="['/systems', r.systemId]">{{ r.systemName }}</a>
      }
      <app-icon name="chev" size="xs" /><a [routerLink]="recordLink()">{{ r.name }}</a>
      <app-icon name="chev" size="xs" /><span aria-current="page">Edit</span>
    </nav>

    @if (!canEdit() || r.isArchived) {
      <div class="reg">
        <div class="regmsg">
          <span class="slot" aria-hidden="true"><app-icon name="lock" size="md" /></span>
          <div class="regmsg__body">
            <h1 class="page-title" id="edit-title" tabindex="-1" data-focus>{{ r.name }} can’t be edited here</h1>
            <p>{{ r.isArchived ? 'This ' + r.kind + ' is archived. Restore it before changing it.' : 'Your role can’t edit records. Ask a VITALS administrator if you need to.' }}</p>
            <div class="actions"><a class="btn btn--primary" [routerLink]="recordLink()">View {{ r.kind === 'system' ? 'record' : 'component' }}</a></div>
          </div>
        </div>
      </div>
    } @else {
      <div class="edit">
        <form class="edit__form" novalidate (submit)="save($event)">
          <div class="edit-head">
            <span class="cls cls--md" aria-hidden="true">{{ r.kind === 'system' ? draft().classCode || '?' : (system()?.classCode ?? '?') }}</span>
            <div>
              <p class="eyebrow">Editing</p>
              <h1 id="edit-title" tabindex="-1" data-focus>{{ r.name }}</h1>
            </div>
            <p class="edit-head__meta">
              Template: <strong>{{ r.templateName }} (v{{ r.templateVersion }})</strong>
              @if (r.kind === 'component') {
                · Part of {{ r.systemName }}
              } @else if (draft().extraFields.length > 0) {
                · {{ draft().extraFields.length === 1 ? '1 field' : draft().extraFields.length + ' fields' }} added to this record
              }
            </p>
            @if (changes().length > 0) {
              <button class="dirtychip" type="button" aria-controls="changes" [attr.aria-expanded]="changesOpen()" (click)="changesOpen.set(!changesOpen())">
                {{ changes().length === 1 ? '1 unsaved change' : changes().length + ' unsaved changes' }}<app-icon name="down" size="xs" />
              </button>
            }
            <div class="actions"><a class="btn btn--sm" [routerLink]="recordLink()">View {{ r.kind === 'system' ? 'record' : 'component' }}</a></div>
            @if (changes().length > 0) {
              <ul class="changes" id="changes" aria-label="Unsaved changes" [hidden]="!changesOpen()">
                @for (change of changes(); track change.key) {
                  <li><span><span class="chgpath">{{ change.section }}</span>{{ ' ' }}<a [href]="'#w-' + change.key" (click)="goToChange($event, change)">{{ change.label }}</a></span></li>
                }
              </ul>
            }
          </div>

          <div class="notices">
            @if (errors().length > 0) {
              <section class="notice notice--err" id="err-summary" aria-labelledby="errors-title">
                <div class="notice__k"><span class="notice__big">{{ errors().length }}</span><span class="notice__small">To fix</span></div>
                <div class="notice__txt">
                  <h2 id="errors-title" tabindex="-1">{{ r.name }} wasn’t saved. {{ errors().length === 1 ? '1 value needs' : errors().length + ' values need' }} fixing.</h2>
                  <p>{{ changes().length === 1 ? 'Your change is still here.' : 'Your ' + changes().length + ' changes are still here.' }} Fix {{ errors().length === 1 ? 'this value' : 'these values' }}, then save again.</p>
                  <ul class="plist plist--err">
                    @for (shown of errors(); track $index) {
                      <li>
                        <span>
                          @if (shown.name.where.length > 0) {
                            <span class="chgpath">{{ shown.name.where.join(' · ') }}</span>{{ ' ' }}
                          }
                          <a href="#" (click)="goToError($event, shown)">{{ shown.name.label }}</a>
                        </span>
                        <span class="msg">{{ shown.error.message }}</span>
                      </li>
                    }
                  </ul>
                </div>
              </section>
            }
            @if (failure(); as failed) {
              <section class="notice notice--err" aria-labelledby="failure-title">
                <div class="notice__k"><app-icon name="alert" size="md" /><span class="notice__small">Not saved</span></div>
                <div class="notice__txt">
                  <h2 id="failure-title" tabindex="-1">{{ failed.title }}</h2>
                  <p>{{ failed.text }}</p>
                </div>
              </section>
            }
            @if (notStored().length > 0 && savedAt()) {
              <section class="notice notice--err" aria-labelledby="notstored-title">
                <div class="notice__k"><app-icon name="key" size="md" /><span class="notice__small">Not stored</span></div>
                <div class="notice__txt">
                  <h2 id="notstored-title" tabindex="-1">{{ r.name }} saved, but {{ notStored().length === 1 ? 'one secret value wasn’t' : notStored().length + ' secret values weren’t' }} stored</h2>
                  <p>
                    The new value of
                    @for (secret of notStored(); track secret.valueId; let last = $last) {
                      <span class="mono">{{ secret.name || 'a secret' }}</span>{{ last ? '' : ', ' }}
                    }
                    is still on this page, not in VITALS. Try again before you leave.
                  </p>
                </div>
                <div class="notice__act">
                  <button class="btn" type="button" (click)="goToSecret(notStored()[0]!.fieldKey)">Go to {{ notStored()[0]!.name || 'the secret' }}</button>
                </div>
              </section>
            }
          </div>

          <app-identity-section [draft]="form" [kind]="r.kind" [system]="system()" [edited]="changedColumns()" [status]="status(identityKey)" />

          @for (section of sections(); track section.key; let i = $index) {
            <app-edit-section [section]="section" [number]="number(i)" [values]="form.values" [marks]="marks()" [status]="status(section.key)" [templateName]="r.templateName" />
          }

          <div class="savebar" role="region" aria-label="Save">
            <div class="savebar__status">
              @if (saving()) {
                <span class="dirty"><span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Saving…</span>
              } @else if (secretsOnly()) {
                <span class="dirty">{{ notStored().length === 1 ? '1 secret value' : notStored().length + ' secret values' }} not stored</span>
                <span class="muted">Everything else saved at {{ savedAt() }}</span>
              } @else if (dirty()) {
                <span class="dirty">{{ changes().length === 1 ? '1 unsaved change' : changes().length + ' unsaved changes' }}</span>
              } @else {
                <span class="clean">No unsaved changes</span>
              }
              @if (errors().length > 0 && !saving()) {
                <a class="errcount" href="#err-summary" (click)="goToSummary($event)"><app-icon name="alert" size="xs" />{{ errors().length === 1 ? '1 error' : errors().length + ' errors' }} to fix</a>
              }
              @if (!saving() && !secretsOnly()) {
                <span class="muted">{{ lastSaved() }}</span>
              }
            </div>
            <div class="actions">
              @if (secretsOnly()) {
                <button class="btn" type="button" (click)="discardUnstored()">Discard the new value</button>
                <button class="btn btn--primary" type="button" [attr.aria-disabled]="saving()" (click)="retrySecrets()">Try again</button>
              } @else {
                <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving()">Save changes</button>
              }
            </div>
          </div>
        </form>
        <app-edit-outline [entries]="outline()" [required]="required().length" [filled]="filled()" (jump)="jump($event)" />
      </div>
    }
  </section>
} @else {
  <section class="screen" aria-labelledby="loading-title">
    <h1 class="sr-only" id="loading-title" tabindex="-1" data-focus (focus)="loadingFocused = true">Loading the {{ kind() }}</h1>
    <p class="muted" role="status">Loading…</p>
  </section>
}
```

Create `client/src/app/records/edit/edit-page.ts`:

```ts
import { DOCUMENT } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, afterRenderEffect, computed, effect, forwardRef, inject, input, signal, untracked } from '@angular/core';
import { form, validateTree } from '@angular/forms/signals';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import { type Attachment, apiBase, type RecordResponse } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { cleanValue, copyDraft, sameValue } from '../../fields/drafts';
import { EditContext, PendingSecrets } from '../../fields/edit-context';
import { FIELD_TYPE_REGISTRY, type FieldMarks, entryOf } from '../../fields/field-type';
import { provideFieldTypes } from '../../fields/field-types';
import { RecordContext } from '../../fields/record-context';
import { SecretsService } from '../../fields/secrets.service';
import { asArray, member } from '../../fields/values';
import { CLOCK, ago, daysFrom, formatTime } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { actionFailure, conflictOf, isNotFound, loadFailure, validationErrors } from '../../shared/problems';
import { SystemChoices } from '../../shared/system-choices.service';
import { ToastService } from '../../shared/toast.service';
import { type RecordKind, RecordsService } from '../records.service';
import { COLUMNS, type Change, IDENTITY, type RecordDraft, changesOf, editSections, recordDraft, updateRequest } from './edit-model';
import { EditOutline, type OutlineEntry, type SectionStatus } from './edit-outline';
import { EditSectionView } from './edit-section';
import { type PathName, type PlacedError, type ServerError, describePath, isServerError, placeErrors, standing } from './error-paths';
import { IdentitySection } from './identity-section';

const EMPTY: RecordDraft = { name: '', shortDescription: '', aliases: '', typeCode: '', classCode: '', ownerName: '', ownerEmail: '', values: {}, extraSections: [], extraFields: [] };

/** A problem on the page, with the words the error summary names it by. */
export interface ShownError {
  readonly error: ServerError;
  readonly name: PathName;
}

/** A save that failed for a reason that isn't about a value: the API's reason, or what went wrong. */
interface Failure {
  readonly title: string;
  readonly text: string;
}

/**
 * The edit page (/systems/:id/edit, /components/:id/edit; spec 2, section 3, "2b. Editing"): the whole record as a form,
 * the sample's edit screen. The record is read once and made into a draft (edit-model.ts); Angular signal forms runs
 * over the draft, each field edited by its type's editor (FieldEditor). "Save changes" sends the whole record (PUT);
 * the API's problems are placed on their fields by path and listed at the top, and each section's count shows in the
 * outline; empty required fields never block a save. New secret values are stored after the record, one by one; one
 * that isn't stored stays on the page to try again. After a save the record's page opens, with a toast.
 */
@Component({
  selector: 'app-edit-page',
  imports: [EditOutline, EditSectionView, Icon, IdentitySection, RouterLink],
  providers: [
    provideFieldTypes(),
    { provide: EditContext, useExisting: forwardRef(() => EditPage) },
    { provide: RecordContext, useExisting: forwardRef(() => EditPage) },
    SystemChoices,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './edit-page.html',
})
export class EditPage extends EditContext implements RecordContext {
  private readonly document = inject(DOCUMENT);
  private readonly title = inject(Title);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);
  private readonly records = inject(RecordsService);
  private readonly secretValues = inject(SecretsService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);
  protected readonly types = inject(FIELD_TYPE_REGISTRY);

  /** From the route: the record's id, and whether it is a system or a component. */
  readonly id = input.required<string>();
  readonly kind = input.required<RecordKind>();

  protected readonly read = httpResource<RecordResponse>(() => `${apiBase}/${this.kind() === 'system' ? 'systems' : 'components'}/${encodeURIComponent(this.id())}`);

  /** A component's system: its class, and its owner when the component has none. */
  protected readonly systemRead = httpResource<RecordResponse>(() => {
    const record = this.read.hasValue() ? this.read.value() : undefined;
    return record?.kind === 'component' && record.systemId ? `${apiBase}/systems/${record.systemId}` : undefined;
  });

  private readonly files = httpResource<Attachment[]>(() => `${apiBase}/records/${encodeURIComponent(this.id())}/attachments`);

  /** The record as it was read or last saved: what the draft is compared with, and the stamp the save sends. */
  protected readonly baseline = signal<RecordResponse | null>(null);

  /** The draft of the baseline: unsaved changes are the draft's differences from it. */
  private readonly start = signal<RecordDraft>(EMPTY);

  /** The record as the person is changing it. */
  protected readonly draft = signal<RecordDraft>(EMPTY);

  /** The API's problems from the last refused save, each on its field until its value changes. */
  private readonly placed = signal<readonly PlacedError[]>([]);

  /** The page's form: signal forms over the draft. The API's problems are its only errors (the server is the judge). */
  protected readonly form = form(this.draft, (root) => validateTree(root, ({ fieldTree }) => standing(fieldTree, this.placed())));

  readonly secrets = new PendingSecrets();
  readonly recordId = computed(() => this.id());
  readonly attachments = computed(() => (this.files.hasValue() ? this.files.value() : []));
  protected readonly identityKey = IDENTITY.key;

  protected readonly saving = signal(false);
  protected readonly failure = signal<Failure | null>(null);
  protected readonly changesOpen = signal(false);

  /** When the record's values were saved but a secret value wasn't: the time the record was saved. */
  protected readonly savedAt = signal<string | null>(null);

  protected readonly system = computed(() => (this.systemRead.hasValue() ? this.systemRead.value() : undefined));
  protected readonly notFound = computed(() => isNotFound(this.read.error()));
  protected readonly loadProblem = computed(() => (this.read.error() && !this.notFound() ? loadFailure(this.read.error()) : null));

  protected readonly canEdit = computed(() => {
    const roles = this.auth.user()?.roles ?? [];
    return roles.includes('Editor') || roles.includes('Administrator');
  });

  protected readonly sections = computed(() => {
    const record = this.baseline();
    return record ? editSections(record, this.draft(), this.types) : [];
  });

  /** Secret values still to send, named by their secrets as the draft has them now. */
  private readonly unsentSecrets = computed(() =>
    this.secrets.unsent().map((secret) => {
      const item = asArray(this.draft().values[secret.fieldKey]).find((value) => member(value, 'id')?.toLowerCase() === secret.valueId.toLowerCase());
      return { ...secret, name: member(item, 'name') ?? '' };
    }),
  );

  protected readonly changes = computed<Change[]>(() => changesOf(this.start(), this.draft(), this.sections(), this.unsentSecrets()));
  protected readonly dirty = computed(() => this.changes().length > 0);

  /** The API's problems still standing, named for the error summary. */
  protected readonly errors = computed<ShownError[]>(() =>
    this.form()
      .errorSummary()
      .filter(isServerError)
      .map((error) => ({ error, name: describePath(error.path, this.sections(), this.draft()) })),
  );

  /** Secrets whose new value wasn't stored. */
  protected readonly notStored = computed(() => this.unsentSecrets().filter((secret) => secret.state === 'failed'));

  private readonly changedKeys = computed(() => new Set(this.changes().map((change) => change.key)));

  /** The columns changed, for Identity's "Edited" marks (the owner's name and email are one change). */
  protected readonly changedColumns = computed(() => {
    const keys = new Set(this.changes().filter((change) => change.key.startsWith('column-')).map((change) => change.key.slice('column-'.length)));
    if (keys.has('ownerName')) {
      keys.add('ownerEmail');
    }

    return keys;
  });

  /** Only secret values are left to send, after the record itself was saved: the save bar offers "Try again". */
  protected readonly secretsOnly = computed(
    () => this.savedAt() !== null && this.notStored().length > 0 && this.changes().every((change) => change.key.startsWith('secret:')),
  );

  /** Each field's marks: required, this record only, edited, and "Empty" when required and still empty. */
  protected readonly marks = computed(() => {
    const items = new Map(this.sections().flatMap((section) => section.items.map((item) => [item.field.key, item] as const)));
    const changed = this.changedKeys();
    const draft = this.draft();
    return (key: string): FieldMarks => {
      const item = items.get(key);
      const required = item?.field.required ?? false;
      return {
        required,
        local: item?.local ?? false,
        edited: changed.has(key),
        todo: required && !!item && this.isEmpty(item.field, draft.values[key]),
      };
    };
  });

  protected readonly statuses = computed(() => {
    const statuses = new Map<string, SectionStatus>();
    const errors = this.errors();
    const changes = this.changes();
    const draft = this.draft();
    statuses.set(IDENTITY.key, {
      errors: errors.filter((e) => e.name.section === IDENTITY.key).length,
      todo: [draft.name, ...(this.kind() === 'system' ? [draft.typeCode, draft.classCode] : [])].filter((value) => value.trim() === '').length,
      edited: changes.some((change) => change.section === IDENTITY.title),
      empty: false,
    });
    for (const section of this.sections()) {
      statuses.set(section.key, {
        errors: errors.filter((e) => e.name.section === section.key).length,
        todo: section.items.filter((item) => item.field.required && this.isEmpty(item.field, draft.values[item.field.key])).length,
        edited: section.items.some((item) => this.changedKeys().has(item.field.key)),
        empty: section.items.every((item) => this.isEmpty(item.field, draft.values[item.field.key])),
      });
    }

    return statuses;
  });

  protected readonly outline = computed<OutlineEntry[]>(() => [
    { key: IDENTITY.key, number: '01', title: IDENTITY.title, local: false, status: this.status(IDENTITY.key) },
    ...this.sections().map((section, index) => ({
      key: section.key,
      number: this.number(index),
      title: section.title,
      local: section.local,
      status: this.status(section.key),
    })),
  ]);

  protected readonly required = computed(() => this.sections().flatMap((s) => s.items).filter((item) => item.field.required));
  protected readonly filled = computed(() => this.required().filter((item) => !this.isEmpty(item.field, this.draft().values[item.field.key])).length);

  /** "Last saved 3 days ago by Marcus Lee". */
  protected readonly lastSaved = computed(() => {
    const record = this.baseline();
    return record ? `Last saved ${ago(-daysFrom(this.now(), record.updatedAt))} by ${record.updatedBy}` : '';
  });

  protected readonly recordLink = computed(() => [this.kind() === 'system' ? '/systems' : '/components', this.id()]);

  /** Set when the loading heading had focus (the shell puts it there): the edit page's heading gets it once it arrives. */
  protected loadingFocused = false;

  constructor() {
    super();

    // The record arrives: it becomes the page's starting point (once per record; a save sets it from then on).
    effect(() => {
      const record = this.read.hasValue() ? this.read.value() : undefined;
      if (record && untracked(this.baseline)?.id !== record.id) {
        untracked(() => this.load(record));
      }
    });

    effect(() => {
      const record = this.baseline();
      if (record) {
        this.title.setTitle(`Editing ${record.name}${record.kind === 'component' ? ` · ${record.systemName}` : ''} · VITALS`);
      }
    });

    // A secret removed from the record takes its typed value with it.
    effect(() => {
      const values = this.draft().values;
      untracked(() =>
        this.secrets.keep((fieldKey, valueId) => {
          const value = values[fieldKey];
          return (Array.isArray(value) ? value : [value]).some((item) => member(item, 'id')?.toLowerCase() === valueId.toLowerCase());
        }),
      );
    });

    afterRenderEffect(() => {
      const settled = this.baseline() !== null || this.notFound() || this.loadProblem() !== null;
      if (settled && this.loadingFocused) {
        untracked(() => {
          this.loadingFocused = false;
          const active = this.document.activeElement;
          if (active === null || active === this.document.body) {
            this.host.nativeElement.querySelector<HTMLElement>('h1[data-focus]')?.focus({ preventScroll: true });
          }
        });
      }
    });
  }

  /** Makes a record the page's starting point: its draft, with nothing changed and no problems. */
  private load(record: RecordResponse): void {
    const draft = recordDraft(record, this.types);
    this.baseline.set(record);
    this.start.set(draft);
    this.draft.set(copyDraft(draft));
    this.placed.set([]);
  }

  protected status(key: string): SectionStatus {
    return this.statuses().get(key) ?? { errors: 0, todo: 0, edited: false, empty: false };
  }

  /** "02" for the first section after Identity. */
  protected number(index: number): string {
    return String(index + 2).padStart(2, '0');
  }

  private isEmpty(field: { readonly type: string; readonly key: string; readonly label: string; readonly settings?: Readonly<Record<string, unknown>> | null }, value: unknown): boolean {
    return entryOf(this.types, field.type).isEmpty(cleanValue(value), field);
  }

  /** Saves the record, then any new secret values; the record's page opens when everything was stored. */
  protected async save(event?: Event): Promise<void> {
    event?.preventDefault();
    const record = this.baseline();
    if (!record || this.saving()) {
      return;
    }

    const count = this.changes().length;
    if (count === 0) {
      this.toasts.show('There are no changes to save.');
      return;
    }

    this.saving.set(true);
    this.failure.set(null);
    this.placed.set([]);
    try {
      // A new secret with nothing but its value would be left out of the record, and its value would have nowhere to go.
      const nameless = this.namelessSecrets();
      if (Object.keys(nameless).length > 0) {
        this.placed.set(placeErrors(this.form, nameless));
        this.focusLater('#errors-title');
        return;
      }

      let saved = record;
      let typedSince = false;
      if (this.changes().some((change) => !change.key.startsWith('secret:'))) {
        const sending = this.draft();
        const sent = updateRequest(this.kind(), record, sending, this.types);
        try {
          saved = await this.records.update(this.kind(), this.id(), sent);
        } catch (error) {
          this.refused(error, record);
          return;
        }

        // What was typed while the save was on its way stays, as changes to the saved record.
        const later = this.draft();
        typedSince = JSON.stringify(updateRequest(this.kind(), record, later, this.types)) !== JSON.stringify(sent);
        this.load(saved);
        if (typedSince) {
          this.draft.set(typedOnto(this.draft(), sending, later));
        }
      }

      if (await this.storeSecrets(saved)) {
        this.toasts.show(`Saved ${count === 1 ? '1 change' : `${count} changes`} to ${saved.name}.${typedSince ? ' What you typed since isn’t saved yet.' : ''}`);
        if (!typedSince) {
          await this.router.navigate(this.recordLink());
        }
      } else {
        this.savedAt.set(formatTime(new Date(saved.updatedAt)));
        this.focusLater('#notstored-title');
      }
    } finally {
      this.saving.set(false);
    }
  }

  /** The new secret values whose secrets have nothing else in them yet, so a save would leave them out; by path. */
  private namelessSecrets(): Record<string, string[]> {
    const problems: Record<string, string[]> = {};
    for (const secret of this.secrets.unsent()) {
      const value = this.draft().values[secret.fieldKey];
      const item = (Array.isArray(value) ? value : [value]).find((i) => member(i, 'id')?.toLowerCase() === secret.valueId.toLowerCase());
      if (item !== undefined && cleanValue(item) === null) {
        const at = Array.isArray(value) ? `values.${secret.fieldKey}[${secret.valueId}].name` : `values.${secret.fieldKey}.name`;
        problems[at] = ['Name this secret, so its new value has somewhere to be stored.'];
      }
    }

    return problems;
  }

  /** A refused save: problems go on their fields, anything else is said at the top. The edits stay. */
  private refused(error: unknown, record: RecordResponse): void {
    const problems = validationErrors(error);
    if (problems) {
      this.placed.set(placeErrors(this.form, problems));
      this.focusLater('#errors-title');
      return;
    }

    const conflict = conflictOf(error);
    this.failure.set({
      title: `${record.name} wasn’t saved`,
      text: conflict?.stamp
        ? 'Someone else saved this record while you were editing. Your changes are still here; open the record in a new tab to see theirs.'
        : conflict
          ? conflict.title
          : actionFailure(error, 'edit records'),
    });
    this.focusLater('#failure-title');
  }

  /** Sends each new secret value; true when every one was stored. One that fails stays on the page with the reason. */
  private async storeSecrets(record: RecordResponse): Promise<boolean> {
    let all = true;
    for (const secret of this.secrets.unsent()) {
      try {
        await this.secretValues.store(record.id, secret.fieldKey, secret.valueId, secret.value);
        this.secrets.stored(secret.fieldKey, secret.valueId);
      } catch (error) {
        this.secrets.failed(secret.fieldKey, secret.valueId, actionFailure(error, 'store secret values'));
        all = false;
      }
    }

    return all;
  }

  /** "Try again" for the secret values that weren't stored. */
  retrySecrets(): void {
    const record = this.baseline();
    if (!record || this.saving()) {
      return;
    }

    this.saving.set(true);
    void this.storeSecrets(record).then((all) => {
      this.saving.set(false);
      if (all) {
        this.savedAt.set(null);
        this.toasts.show('Stored the new secret value.');
      }
    });
  }

  /** "Discard the new value": forgets the secret values that weren't stored. */
  protected discardUnstored(): void {
    for (const secret of this.notStored()) {
      this.secrets.discard(secret.fieldKey, secret.valueId);
    }

    this.savedAt.set(null);
  }

  /** Goes to a section (the outline, the changes list): scrolls to it and puts focus on its title. */
  protected jump(key: string): void {
    const section = this.document.getElementById(`es-${key}`);
    section?.scrollIntoView?.({ block: 'start' });
    this.document.getElementById(`eh-${key}`)?.focus({ preventScroll: true });
  }

  /** Goes to a changed field's first input, or to its section when it has none. */
  protected goToChange(event: Event, change: Change): void {
    event.preventDefault();
    const key = change.key.startsWith('secret:') ? change.key.slice('secret:'.length).split('/')[0]! : change.key;
    const input = this.document.getElementById(`w-${key}`)?.querySelector<HTMLElement>('input, select, textarea, [contenteditable="true"], button');
    if (input) {
      input.focus();
    } else {
      this.jump(this.sections().find((section) => section.items.some((item) => item.field.key === key))?.key ?? IDENTITY.key);
    }
  }

  /** Goes to the input a problem is about (or to its field or section when it has no input of its own). */
  protected goToError(event: Event, shown: ShownError): void {
    event.preventDefault();
    const before = this.document.activeElement;
    shown.error.fieldTree().focusBoundControl();
    if (this.document.activeElement === before) {
      this.jump(shown.name.section ?? IDENTITY.key);
    }
  }

  /** The save bar's "3 errors to fix": the list at the top. */
  protected goToSummary(event: Event): void {
    event.preventDefault();
    this.document.getElementById('err-summary')?.scrollIntoView?.({ block: 'start' });
    this.document.getElementById('errors-title')?.focus({ preventScroll: true });
  }

  /** Goes to a secret whose value wasn't stored. */
  protected goToSecret(fieldKey: string): void {
    const field = this.document.getElementById(`w-${fieldKey}`);
    const failed = field?.querySelector<HTMLElement>('.cardfield.is-failed input[id$="-value"]');
    if (failed) {
      failed.focus();
    } else {
      field?.scrollIntoView?.({ block: 'start' });
    }
  }

  private focusLater(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}

/** The saved record's draft with what changed between `sent` and `later` (typed while the save was on its way) put back. */
function typedOnto(saved: RecordDraft, sent: RecordDraft, later: RecordDraft): RecordDraft {
  const result = copyDraft(saved);
  for (const column of COLUMNS) {
    if (sent[column] !== later[column]) {
      result[column] = later[column];
    }
  }

  for (const key of new Set([...Object.keys(sent.values), ...Object.keys(later.values)])) {
    if (!sameValue(sent.values[key], later.values[key])) {
      result.values[key] = copyDraft(later.values[key]);
    }
  }

  if (JSON.stringify([sent.extraFields, sent.extraSections]) !== JSON.stringify([later.extraFields, later.extraSections])) {
    result.extraFields = copyDraft(later.extraFields);
    result.extraSections = copyDraft(later.extraSections);
  }

  return result;
}
```

Create `client/src/app/records/edit/edit-section.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { FieldEditor } from '../../fields/field-editor';
import type { FieldMarks } from '../../fields/field-type';
import { Icon } from '../../shared/icon';
import type { EditItem, EditSection } from './edit-model';
import type { SectionStatus } from './edit-outline';

/** A run of fields shown the same way: in the two-column grid, or one block (a table or cards) on its own. */
type EditGroup = { readonly kind: 'grid'; readonly items: readonly EditItem[] } | { readonly kind: 'block'; readonly item: EditItem };

/**
 * One section of the edit page (the sample's fieldsets): its number and title, "This record only" for the record's own,
 * where it stands (problems, "Edited"), and its fields, each edited by its type. Fields that sit in the grid share it
 * until a block (servers, contacts, certificates, secrets, tables) comes between. A section that holds only servers or
 * contacts is titled by the section, with the field's help under the title, as in the sample.
 */
@Component({
  selector: 'app-edit-section',
  imports: [FieldEditor, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let s = section();
    <section class="fset" [class.fset--local]="s.local" [id]="'es-' + s.key" [attr.aria-labelledby]="'eh-' + s.key">
      <div class="fset__head">
        <span class="rsec__no">{{ number() }}</span>
        <h2 class="rsec__title" [id]="'eh-' + s.key" tabindex="-1">{{ s.title }}</h2>
        @if (alone()?.field?.required) {
          <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span>
        }
        @if (s.local) {
          <span class="local"><app-icon name="plus" size="xs" />This record only</span>
        }
        <span class="fset__end">
          @if (status().errors > 0) {
            <span class="st st--err"><app-icon name="alert" size="xs" />{{ status().errors }} {{ status().errors === 1 ? 'error' : 'errors' }}</span>
          } @else if (status().edited) {
            <span class="edited">Edited</span>
          }
        </span>
        @if (s.local) {
          <p class="fset__desc">Not part of the {{ templateName() }} template. Other records don’t get these fields.</p>
        } @else if (alone()?.field?.help; as help) {
          <p class="fset__desc">{{ help }}</p>
        }
      </div>
      <div class="fset__body">
        @for (group of groups(); track $index) {
          @if (group.kind === 'grid') {
            <div class="fgrid">
              @for (item of group.items; track item.field.key) {
                <app-field-editor [id]="'w-' + item.field.key" [class.span-2]="item.layout !== 'inline'" [field]="item.field" [control]="control(item)" [marks]="marks()(item.field.key)" />
              }
            </div>
          } @else {
            <app-field-editor [id]="'w-' + group.item.field.key" [field]="group.item.field" [control]="control(group.item)" [marks]="marks()(group.item.field.key)" />
          }
        }
      </div>
    </section>
  `,
})
export class EditSectionView {
  readonly section = input.required<EditSection>();

  /** "02", "03"… (Identity is 01). */
  readonly number = input.required<string>();

  /** The form's `values` node: each field's node is under its key. */
  readonly values = input.required<FieldTree<Record<string, unknown>>>();

  /** The marks of each field, by key. */
  readonly marks = input.required<(key: string) => FieldMarks>();
  readonly status = input.required<SectionStatus>();

  /** The record's template, named in a record-only section's note. */
  readonly templateName = input.required<string>();

  /** The section's one field, when it is a block alone in the section (servers, contacts). */
  protected readonly alone = computed(() => {
    const items = this.section().items;
    return items.length === 1 && items[0]!.field.alone ? items[0]! : null;
  });

  protected readonly groups = computed<EditGroup[]>(() => {
    const groups: EditGroup[] = [];
    for (const item of this.section().items) {
      const last = groups.at(-1);
      if (item.layout === 'block') {
        groups.push({ kind: 'block', item });
      } else if (last?.kind === 'grid') {
        groups[groups.length - 1] = { kind: 'grid', items: [...last.items, item] };
      } else {
        groups.push({ kind: 'grid', items: [item] });
      }
    }

    return groups;
  });

  protected control(item: EditItem): FieldTree<unknown> {
    return (this.values() as unknown as Record<string, FieldTree<unknown>>)[item.field.key]!;
  }
}
```

Create `client/src/app/records/edit/identity-section.ts`:

```ts
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, linkedSignal } from '@angular/core';
import { type FieldTree, FormField } from '@angular/forms/signals';
import type { RecordResponse } from '../../api/types';
import { FieldErrorsView, FieldMarksView, messagesOf } from '../../fields/editors/editor-base';
import { initials } from '../../fields/editors/contact';
import type { FieldMarks } from '../../fields/field-type';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { IDENTITY, type RecordDraft, SHORT_DESCRIPTION_MAX } from './edit-model';
import type { SectionStatus } from './edit-outline';

/**
 * The edit page's first section, Identity: the record's columns, as the sample has them. Name, aliases (with commas),
 * the short description with its count, the type, the class plates with their review cycles (a component's class is
 * its system's, and says so) and the owner, shown as a card until Change opens it.
 */
@Component({
  selector: 'app-identity-section',
  imports: [FieldErrorsView, FieldMarksView, FormField, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="fset" [id]="'es-' + key" [attr.aria-labelledby]="'eh-' + key">
      <div class="fset__head">
        <span class="rsec__no">01</span>
        <h2 class="rsec__title" [id]="'eh-' + key" tabindex="-1">{{ title }}</h2>
        <span class="fset__end">
          @if (status().errors > 0) {
            <span class="st st--err"><app-icon name="alert" size="xs" />{{ status().errors }} {{ status().errors === 1 ? 'error' : 'errors' }}</span>
          } @else if (status().edited) {
            <span class="edited">Edited</span>
          }
        </span>
      </div>
      <div class="fset__body">
        <div class="fgrid">
          <div class="field" id="w-column-name">
            <label class="flabel" for="id-name">Name<app-field-marks [marks]="mark('name', true)" /></label>
            <input class="input" id="id-name" [formField]="draft().name" [attr.aria-invalid]="invalid('name') || null" [attr.aria-describedby]="invalid('name') ? 'id-name-err' : null" autocomplete="off" />
            <app-field-errors for="id-name-err" [errors]="errorsOf('name')" />
          </div>
          <div class="field" id="w-column-aliases">
            <label class="flabel" for="id-aliases">Aliases<app-field-marks [marks]="mark('aliases')" /></label>
            <input class="input" id="id-aliases" [formField]="draft().aliases" [attr.aria-invalid]="invalid('aliases') || null" [attr.aria-describedby]="invalid('aliases') ? 'id-aliases-help id-aliases-err' : 'id-aliases-help'" autocomplete="off" />
            <p class="help" id="id-aliases-help">Other names people use, separated by commas. The Systems list finds a system by any of them.</p>
            <app-field-errors for="id-aliases-err" [errors]="errorsOf('aliases')" />
          </div>
          <div class="field span-2" id="w-column-shortDescription">
            <label class="flabel" for="id-short">
              Short description<app-field-marks [marks]="mark('shortDescription')" />
              <span class="counter" [class.is-over]="shortLength() > shortMax" id="id-short-count">{{ shortLength() }} / {{ shortMax }}</span>
            </label>
            <input class="input" id="id-short" [formField]="draft().shortDescription" [attr.aria-invalid]="invalid('shortDescription') || null" [attr.aria-describedby]="'id-short-help id-short-count' + (invalid('shortDescription') ? ' id-short-err' : '')" autocomplete="off" />
            <p class="help" id="id-short-help">One sentence. Shown in the Systems list and in search.</p>
            <app-field-errors for="id-short-err" [errors]="errorsOf('shortDescription')" />
          </div>
          <fieldset class="field" id="w-column-typeCode" [attr.aria-describedby]="invalid('typeCode') ? 'id-type-err' : null">
            <legend class="flabel">Type<app-field-marks [marks]="mark('typeCode', kind() === 'system')" /></legend>
            <div class="radios">
              @for (type of types(); track type.code) {
                <label class="check"><input type="radio" [formField]="draft().typeCode" [value]="type.code" />{{ type.label }}</label>
              }
            </div>
            <app-field-errors for="id-type-err" [errors]="errorsOf('typeCode')" />
          </fieldset>
          @if (kind() === 'system') {
            <fieldset class="field" id="w-column-classCode" [attr.aria-describedby]="'id-class-help' + (invalid('classCode') ? ' id-class-err' : '')">
              <legend class="flabel">Class<app-field-marks [marks]="mark('classCode', true)" /></legend>
              <div class="classpick">
                @for (plate of classes(); track plate.code) {
                  <label>
                    <input type="radio" [formField]="draft().classCode" [value]="plate.code" [attr.aria-label]="plate.spoken" />
                    <span aria-hidden="true">{{ plate.code }}<small>{{ plate.cycle }}</small></span>
                  </label>
                }
              </div>
              <p class="help" id="id-class-help">Sets the review cycle.</p>
              <app-field-errors for="id-class-err" [errors]="errorsOf('classCode')" />
            </fieldset>
          } @else {
            <div class="field">
              <span class="flabel">Class</span>
              <p class="vstate">
                <span class="cls" aria-hidden="true">{{ systemClass() ?? '?' }}</span>
                <span>{{ inheritedClass() }}</span>
              </p>
            </div>
          }
          <div class="field" id="w-column-ownerName">
            <span class="flabel" id="id-owner-label">Owner<app-field-marks [marks]="mark('ownerName')" /></span>
            @if (ownerOpen()) {
              <div class="cardfield" role="group" aria-labelledby="id-owner-label">
                <div class="cardfield__body fgrid">
                  <div class="field">
                    <label class="flabel" for="id-owner-name">Name</label>
                    <input class="input" id="id-owner-name" [formField]="draft().ownerName" [attr.aria-invalid]="invalid('ownerName') || null" [attr.aria-describedby]="invalid('ownerName') ? 'id-owner-name-err' : null" autocomplete="off" />
                    <app-field-errors for="id-owner-name-err" [errors]="errorsOf('ownerName')" />
                  </div>
                  <div class="field">
                    <label class="flabel" for="id-owner-email">Email</label>
                    <input class="input" type="email" id="id-owner-email" [formField]="draft().ownerEmail" [attr.aria-invalid]="invalid('ownerEmail') || null" [attr.aria-describedby]="invalid('ownerEmail') ? 'id-owner-email-err' : null" autocomplete="off" />
                    <app-field-errors for="id-owner-email-err" [errors]="errorsOf('ownerEmail')" />
                  </div>
                  <div class="span-2"><button class="btn btn--sm" type="button" (click)="closeOwner()" [disabled]="invalid('ownerName') || invalid('ownerEmail')">Done</button></div>
                </div>
              </div>
            } @else if (ownerName()) {
              <div class="contact" role="group" aria-labelledby="id-owner-label">
                <span class="avatar" aria-hidden="true">{{ ownerInitials() }}</span>
                <div>
                  <p class="contact__name">{{ ownerName() }}</p>
                  <p class="contact__meta">{{ ownerEmail() }}</p>
                </div>
                <button class="btn btn--sm" type="button" data-owner-button (click)="openOwner()" [attr.aria-label]="'Change the owner, ' + ownerName()">Change</button>
              </div>
            } @else {
              <div class="emptybox">
                <span>{{ inheritedOwner() ?? 'No owner yet.' }}</span>
                <button class="btn btn--sm" type="button" data-owner-button (click)="openOwner()"><app-icon name="plus" size="xs" />{{ kind() === 'component' ? 'Set an owner' : 'Add owner' }}</button>
              </div>
            }
          </div>
        </div>
      </div>
    </section>
  `,
})
export class IdentitySection {
  private readonly lookups = inject(LookupsService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly key = IDENTITY.key;
  protected readonly title = IDENTITY.title;
  protected readonly shortMax = SHORT_DESCRIPTION_MAX;

  /** The page's form: the record's draft. */
  readonly draft = input.required<FieldTree<RecordDraft>>();
  readonly kind = input.required<'system' | 'component'>();

  /** A component's system (its class, and its owner when the component has none). */
  readonly system = input<RecordResponse | undefined>();

  /** The columns changed since the record was read. */
  readonly edited = input<ReadonlySet<string>>(new Set());
  readonly status = input.required<SectionStatus>();

  /** The owner's form shows after Change, and once the API found a problem in it (it stays open while that is fixed). */
  private readonly openedOwner = linkedSignal<boolean, boolean>({
    source: () => this.invalid('ownerName') || this.invalid('ownerEmail'),
    computation: (problem, previous) => problem || (previous?.value ?? false),
  });

  protected readonly types = computed(() => {
    const current = this.draft().typeCode().value();
    return this.lookups.values('SystemType').filter((type) => type.isActive || type.code === current);
  });

  protected readonly classes = computed(() => {
    const current = this.draft().classCode().value();
    return this.lookups
      .values('SystemClass')
      .filter((value) => value.isActive || value.code === current)
      .map((value) => ({
        code: value.code,
        cycle: value.reviewCycleDays ? `${value.reviewCycleDays} d` : '—',
        spoken: value.reviewCycleDays ? `Class ${value.label}, reviewed every ${value.reviewCycleDays} days` : `Class ${value.label}`,
      }));
  });

  protected readonly systemClass = computed(() => this.system()?.classCode ?? null);

  protected readonly inheritedClass = computed(() => {
    const system = this.system();
    if (!system) {
      return 'Set by its system.';
    }

    const cycle = this.lookups.find('SystemClass', system.classCode)?.reviewCycleDays;
    return `Class ${system.classCode ?? '?'}, set by ${system.name}.${cycle ? ` Reviewed every ${cycle} days.` : ''}`;
  });

  protected readonly inheritedOwner = computed(() => {
    const system = this.system();
    return this.kind() === 'component' && system?.ownerName ? `Uses ${system.name}’s owner, ${system.ownerName}.` : null;
  });

  protected readonly ownerName = computed(() => this.draft().ownerName().value().trim());
  protected readonly ownerEmail = computed(() => this.draft().ownerEmail().value().trim());
  protected readonly ownerInitials = computed(() => initials(this.ownerName()));
  protected readonly shortLength = computed(() => this.draft().shortDescription().value().length);

  protected readonly ownerOpen = this.openedOwner.asReadonly();

  protected errorsOf(column: 'name' | 'aliases' | 'shortDescription' | 'typeCode' | 'classCode' | 'ownerName' | 'ownerEmail'): string[] {
    return messagesOf(this.draft()[column] as FieldTree<unknown>);
  }

  protected invalid(column: 'name' | 'aliases' | 'shortDescription' | 'typeCode' | 'classCode' | 'ownerName' | 'ownerEmail'): boolean {
    return this.errorsOf(column).length > 0;
  }

  protected mark(column: string, required = false): FieldMarks {
    return { required, local: false, edited: this.edited().has(column), todo: false };
  }

  protected openOwner(): void {
    this.openedOwner.set(true);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#id-owner-name')?.focus(), { injector: this.injector });
  }

  protected closeOwner(): void {
    this.openedOwner.set(false);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('[data-owner-button]')?.focus(), { injector: this.injector });
  }
}
```

In `client/src/app/records/record-page.html`, replace:

```html
            <app-icon name="check" /><span>{{ reviewedToday() ? 'Reviewed today' : 'Mark reviewed' }}</span>
          </button>
        }
      </div>
```

with:

```html
            <app-icon name="check" /><span>{{ reviewedToday() ? 'Reviewed today' : 'Mark reviewed' }}</span>
          </button>
          <a class="btn btn--primary" [routerLink]="['/' + (r.kind === 'system' ? 'systems' : 'components'), r.id, 'edit']"><app-icon name="edit" />Edit</a>
        }
      </div>
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  447 passed (447)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/app.routes.ts \
  client/src/app/records/edit/edit-outline.ts \
  client/src/app/records/edit/edit-page.html \
  client/src/app/records/edit/edit-page.spec.ts \
  client/src/app/records/edit/edit-page.ts \
  client/src/app/records/edit/edit-section.ts \
  client/src/app/records/edit/identity-section.ts \
  client/src/app/records/edit/testing.ts \
  client/src/app/records/record-page.html \
  client/src/app/records/record-page.spec.ts
git commit -m "feat(client): the edit page: the record as a form, saved whole, the API's problems on their fields and new secret values stored after

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 8: Unsaved changes ask first

The sample's leave prompt, asked by the edit routes' guard, the shell's Sign out and "Discard changes"; the browser's own prompt on closing or reloading the tab (Decision 7).

**Files:**
- Create: `client/src/app/records/edit/leave-dialog.ts`, `client/src/app/shared/unsaved-changes.ts`
- Modify: `client/src/app/app.routes.ts`, `client/src/app/records/edit/edit-page.html`, `client/src/app/records/edit/edit-page.ts`, `client/src/app/shell/shell.ts`
- Test: `client/src/app/records/edit/testing.ts`, `client/src/app/records/edit/edit-page.spec.ts`, `client/src/app/shared/unsaved-changes.spec.ts`, `client/src/app/shell/shell.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/records/edit/testing.ts`, replace:

```ts
import { RecordNames } from '../../shared/record-names.service';
import { ToastService } from '../../shared/toast.service';
import { EditPage } from './edit-page';
```

with:

```ts
import { RecordNames } from '../../shared/record-names.service';
import { ToastService } from '../../shared/toast.service';
import { unsavedChangesGuard } from '../../shared/unsaved-changes';
import { EditPage } from './edit-page';
```

In `client/src/app/records/edit/testing.ts`, replace:

```ts
    provideRouter(
      [
        { path: 'systems/:id/edit', component: EditPage, data: { kind: 'system' } },
        { path: 'components/:id/edit', component: EditPage, data: { kind: 'component' } },
        { path: 'systems/:id', component: RecordStub },
        { path: 'components/:id', component: RecordStub },
```

with:

```ts
    provideRouter(
      [
        { path: 'systems/:id/edit', component: EditPage, data: { kind: 'system' }, canDeactivate: [unsavedChangesGuard] },
        { path: 'components/:id/edit', component: EditPage, data: { kind: 'component' }, canDeactivate: [unsavedChangesGuard] },
        { path: 'systems/:id', component: RecordStub },
        { path: 'components/:id', component: RecordStub },
```

In `client/src/app/records/edit/edit-page.spec.ts`, replace:

```ts
import type { RecordResponse } from '../../api/types';
import { typeInto } from '../../fields/editors/testing';
import { words } from '../../testing';
import { FEED_ID, HARBOR_ID, SFTP_SECRET_ID, feed, harbor } from '../testing';
import { editPageProviders, editUser, openEditPage, shownToasts } from './testing';
```

with:

```ts
import type { RecordResponse } from '../../api/types';
import { typeInto } from '../../fields/editors/testing';
import { supportDialogs, words } from '../../testing';
import { FEED_ID, HARBOR_ID, SFTP_SECRET_ID, feed, harbor } from '../testing';
import { editPageProviders, editUser, openEditPage, shownToasts } from './testing';
```

In `client/src/app/records/edit/edit-page.spec.ts`, replace:

```ts
  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: editPageProviders() });
    http = TestBed.inject(HttpTestingController);
```

with:

```ts
  beforeEach(async () => {
    supportDialogs();
    TestBed.configureTestingModule({ providers: editPageProviders() });
    http = TestBed.inject(HttpTestingController);
```

In `client/src/app/records/edit/edit-page.spec.ts`, replace:

```ts
    expect(words(harness.routeNativeElement!.querySelector('h1'))).toBe('This record doesn’t exist or was deleted');
  });
});
```

with:

```ts
    expect(words(harness.routeNativeElement!.querySelector('h1'))).toBe('This record doesn’t exist or was deleted');
  });

  describe('unsaved changes', () => {
    async function changed(): Promise<HTMLElement> {
      const page = await openEditPage(harness, harborHr());
      typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
      await harness.fixture.whenStable();
      return page;
    }

    it('asks before leaving, and stays when asked to', async () => {
      const page = await changed();
      const router = TestBed.inject(Router);
      const leaving = router.navigateByUrl('/systems/other');
      const dialog = page.querySelector('dialog')!;
      await vi.waitFor(() => expect(dialog.hasAttribute('open')).toBe(true));
      expect(words(dialog)).toBe(
        'Leave without saving? You have 1 unsaved change to Harbor HR. VITALS doesn’t keep drafts, so leaving throws them away. Vendor Vendor name Leave and discard Stay',
      );
      expect(document.activeElement).toBe(button(dialog, 'Stay'));

      button(dialog, 'Stay').click();
      expect(await leaving).toBe(false);
      expect(router.url).toBe(`/systems/${HARBOR_ID}/edit`);
      expect(page.querySelector<HTMLInputElement>('#w-vendorName input')!.value).toBe('Northwind');
    });

    it('leaves and throws the changes away when asked to', async () => {
      const page = await changed();
      const router = TestBed.inject(Router);
      const leaving = router.navigateByUrl(`/systems/${HARBOR_ID}`);
      await vi.waitFor(() => expect(page.querySelector('dialog')!.hasAttribute('open')).toBe(true));

      button(page.querySelector('dialog')!, 'Leave and discard').click();
      expect(await leaving).toBe(true);
      expect(router.url).toBe(`/systems/${HARBOR_ID}`);
    });

    it('leaves without asking when nothing changed', async () => {
      await openEditPage(harness, harborHr());
      expect(await TestBed.inject(Router).navigateByUrl(`/systems/${HARBOR_ID}`)).toBe(true);
    });

    it('discards the changes after asking, and puts back what is saved', async () => {
      const page = await changed();
      button(page, 'Discard changes').click();
      await harness.fixture.whenStable();
      const dialog = page.querySelector('dialog')!;
      expect(words(dialog.querySelector('h2'))).toBe('Discard your changes?');

      button(dialog, 'Discard changes').click();
      await vi.waitFor(() => expect(page.querySelector<HTMLInputElement>('#w-vendorName input')!.value).toBe('Northwind Cloud Systems'));
      await harness.fixture.whenStable();
      expect(words(page.querySelector('.savebar__status'))).toMatch(/^No unsaved changes/);
      expect(document.activeElement?.id).toBe('edit-title');
    });

    it('asks the browser to confirm closing the tab only when there are changes', async () => {
      const page = await openEditPage(harness, harborHr());
      const quiet = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(quiet);
      expect(quiet.defaultPrevented).toBe(false);

      typeInto(page.querySelector('#w-vendorName input')!, 'Northwind');
      const asking = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(asking);
      expect(asking.defaultPrevented).toBe(true);
    });
  });
});
```

Create `client/src/app/shared/unsaved-changes.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { UnsavedChanges, type UnsavedWork } from './unsaved-changes';

describe('UnsavedChanges', () => {
  function work(dirty: boolean, leave: boolean): UnsavedWork & { asked: number } {
    const w = { asked: 0, hasUnsavedChanges: () => dirty, confirmLeave: async () => (w.asked++, leave) };
    return w;
  }

  it('lets people leave when nothing is unsaved', async () => {
    const unsaved = TestBed.inject(UnsavedChanges);
    expect(await unsaved.canLeave()).toBe(true);

    const clean = work(false, false);
    unsaved.register(clean);
    expect(await unsaved.canLeave()).toBe(true);
    expect(clean.asked).toBe(0);
  });

  it('asks the screen with unsaved work each time', async () => {
    const unsaved = TestBed.inject(UnsavedChanges);
    const staying = work(true, false);
    const done = unsaved.register(staying);
    expect(await unsaved.canLeave()).toBe(false);
    expect(await unsaved.canLeave()).toBe(false);
    expect(staying.asked).toBe(2);
    done();

    const leaving = work(true, true);
    unsaved.register(leaving);
    expect(await unsaved.canLeave()).toBe(true);
    expect(leaving.asked).toBe(1);
  });

  it('doesn’t ask the navigation after Sign out again, unless signing out failed', async () => {
    const unsaved = TestBed.inject(UnsavedChanges);
    const leaving = work(true, true);
    unsaved.register(leaving);

    expect(await unsaved.release()).toBe(true);
    expect(await unsaved.canLeave()).toBe(true);
    expect(leaving.asked).toBe(1);
    expect(await unsaved.canLeave()).toBe(true);
    expect(leaving.asked).toBe(2);

    expect(await unsaved.release()).toBe(true);
    unsaved.keep();
    expect(await unsaved.canLeave()).toBe(true);
    expect(leaving.asked).toBe(4);
  });

  it('forgets a screen when it goes', async () => {
    const unsaved = TestBed.inject(UnsavedChanges);
    const done = unsaved.register(work(true, false));
    done();
    expect(await unsaved.canLeave()).toBe(true);
  });
});
```

In `client/src/app/shell/shell.spec.ts`, replace:

```ts
import { AuthService } from '../auth/auth.service';
import { PreferencesService, type Theme } from '../preferences/preferences.service';
import { Placeholder } from './placeholder';
import { Shell } from './shell';
```

with:

```ts
import { AuthService } from '../auth/auth.service';
import { PreferencesService, type Theme } from '../preferences/preferences.service';
import { UnsavedChanges } from '../shared/unsaved-changes';
import { Placeholder } from './placeholder';
import { Shell } from './shell';
```

In `client/src/app/shell/shell.spec.ts`, replace:

```ts
  });

  it('signs out and goes to the sign-in page, which says the user is signed out', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
```

with:

```ts
  });

  it('asks about unsaved changes before signing out, and stays signed in when asked to', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const confirmLeave = vi.fn().mockResolvedValue(false);
    TestBed.inject(UnsavedChanges).register({ hasUnsavedChanges: () => true, confirmLeave });
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar .btn')!.click();
    await fixture.whenStable();

    expect(confirmLeave).toHaveBeenCalled();
    expect(signOut).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    expect((fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar .btn')!.disabled).toBe(false);
  });

  it('signs out and goes to the sign-in page, which says the user is signed out', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/edit/edit-page.spec.ts --include src/app/shared/unsaved-changes.spec.ts --include src/app/shell/shell.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "../../shared/unsaved-changes"
```

- [ ] **Step 3: Implement**

In `client/src/app/app.routes.ts`, replace:

```ts
import { authGuard, signedOutGuard } from './auth/auth.guard';
import { Placeholder } from './shell/placeholder';
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';
```

with:

```ts
import { authGuard, signedOutGuard } from './auth/auth.guard';
import { Placeholder } from './shell/placeholder';
import { unsavedChangesGuard } from './shared/unsaved-changes';
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';
```

In `client/src/app/app.routes.ts`, replace:

```ts
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System' },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component' },
      { path: 'components/:id/edit', loadComponent: editPage, data: { kind: 'component' }, title: 'Edit component' },
      { path: 'knowledge', loadComponent: () => import('./knowledge/knowledge-list').then((m) => m.KnowledgeList), title: 'Knowledge' },
      {
```

with:

```ts
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System' },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component' },
      { path: 'components/:id/edit', loadComponent: editPage, data: { kind: 'component' }, title: 'Edit component', canDeactivate: [unsavedChangesGuard] },
      { path: 'knowledge', loadComponent: () => import('./knowledge/knowledge-list').then((m) => m.KnowledgeList), title: 'Knowledge' },
      {
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
                <button class="btn btn--primary" type="button" [attr.aria-disabled]="saving()" (click)="retrySecrets()">Try again</button>
              } @else {
                <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving()">Save changes</button>
              }
```

with:

```html
                <button class="btn btn--primary" type="button" [attr.aria-disabled]="saving()" (click)="retrySecrets()">Try again</button>
              } @else {
                @if (dirty()) {
                  <button class="btn" type="button" [attr.aria-disabled]="saving()" (click)="saving() || discard()">Discard changes</button>
                }
                <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving()">Save changes</button>
              }
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
        <app-edit-outline [entries]="outline()" [required]="required().length" [filled]="filled()" (jump)="jump($event)" />
      </div>
    }
  </section>
```

with:

```html
        <app-edit-outline [entries]="outline()" [required]="required().length" [filled]="filled()" (jump)="jump($event)" />
      </div>
      <app-leave-dialog [name]="r.name" [changes]="changes()" />
    }
  </section>
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
import { DOCUMENT } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, afterRenderEffect, computed, effect, forwardRef, inject, input, signal, untracked } from '@angular/core';
import { form, validateTree } from '@angular/forms/signals';
import { Title } from '@angular/platform-browser';
```

with:

```ts
import { DOCUMENT } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, afterRenderEffect, computed, effect, forwardRef, inject, input, signal, untracked, viewChild } from '@angular/core';
import { form, validateTree } from '@angular/forms/signals';
import { Title } from '@angular/platform-browser';
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
import { SystemChoices } from '../../shared/system-choices.service';
import { ToastService } from '../../shared/toast.service';
import { type RecordKind, RecordsService } from '../records.service';
import { COLUMNS, type Change, IDENTITY, type RecordDraft, changesOf, editSections, recordDraft, updateRequest } from './edit-model';
```

with:

```ts
import { SystemChoices } from '../../shared/system-choices.service';
import { ToastService } from '../../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../../shared/unsaved-changes';
import { type RecordKind, RecordsService } from '../records.service';
import { COLUMNS, type Change, IDENTITY, type RecordDraft, changesOf, editSections, recordDraft, updateRequest } from './edit-model';
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
import { type PathName, type PlacedError, type ServerError, describePath, isServerError, placeErrors, standing } from './error-paths';
import { IdentitySection } from './identity-section';

const EMPTY: RecordDraft = { name: '', shortDescription: '', aliases: '', typeCode: '', classCode: '', ownerName: '', ownerEmail: '', values: {}, extraSections: [], extraFields: [] };
```

with:

```ts
import { type PathName, type PlacedError, type ServerError, describePath, isServerError, placeErrors, standing } from './error-paths';
import { IdentitySection } from './identity-section';
import { LeaveDialog } from './leave-dialog';

const EMPTY: RecordDraft = { name: '', shortDescription: '', aliases: '', typeCode: '', classCode: '', ownerName: '', ownerEmail: '', values: {}, extraSections: [], extraFields: [] };
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
 * the API's problems are placed on their fields by path and listed at the top, and each section's count shows in the
 * outline; empty required fields never block a save. New secret values are stored after the record, one by one; one
 * that isn't stored stays on the page to try again. After a save the record's page opens, with a toast.
 */
@Component({
  selector: 'app-edit-page',
  imports: [EditOutline, EditSectionView, Icon, IdentitySection, RouterLink],
  providers: [
    provideFieldTypes(),
```

with:

```ts
 * the API's problems are placed on their fields by path and listed at the top, and each section's count shows in the
 * outline; empty required fields never block a save. New secret values are stored after the record, one by one; one
 * that isn't stored stays on the page to try again. After a save the record's page opens, with a toast. Leaving with
 * unsaved changes (another page, closing the tab, signing out) asks first; nothing is kept in the browser.
 */
@Component({
  selector: 'app-edit-page',
  imports: [EditOutline, EditSectionView, Icon, IdentitySection, LeaveDialog, RouterLink],
  providers: [
    provideFieldTypes(),
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './edit-page.html',
})
export class EditPage extends EditContext implements RecordContext {
  private readonly document = inject(DOCUMENT);
  private readonly title = inject(Title);
```

with:

```ts
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './edit-page.html',
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
})
export class EditPage extends EditContext implements RecordContext, UnsavedWork {
  private readonly document = inject(DOCUMENT);
  private readonly title = inject(Title);
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  private readonly now = inject(CLOCK);
  protected readonly types = inject(FIELD_TYPE_REGISTRY);

  /** From the route: the record's id, and whether it is a system or a component. */
```

with:

```ts
  private readonly now = inject(CLOCK);
  protected readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly leaveDialog = viewChild(LeaveDialog);

  /** From the route: the record's id, and whether it is a system or a component. */
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  constructor() {
    super();

    // The record arrives: it becomes the page's starting point (once per record; a save sets it from then on).
```

with:

```ts
  constructor() {
    super();
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));

    // The record arrives: it becomes the page's starting point (once per record; a save sets it from then on).
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  }

  /** Makes a record the page's starting point: its draft, with nothing changed and no problems. */
  private load(record: RecordResponse): void {
```

with:

```ts
  }

  hasUnsavedChanges(): boolean {
    return this.dirty();
  }

  /** Asks before the page goes ("Leave without saving?"); true to leave. */
  confirmLeave(): Promise<boolean> {
    return this.leaveDialog()?.ask('leave') ?? Promise.resolve(true);
  }

  /** Closing or reloading the tab with unsaved changes: the browser asks with its own words. */
  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.dirty()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  /** "Discard changes": after asking, the record as it was read (or last saved) comes back, and nothing is pending. */
  protected async discard(): Promise<void> {
    if (!(await (this.leaveDialog()?.ask('discard') ?? Promise.resolve(false)))) {
      return;
    }

    const record = this.baseline();
    if (record) {
      this.load(record);
    }

    this.secrets.discard();
    this.failure.set(null);
    this.savedAt.set(null);
    this.focusLater('#edit-title');
  }

  /** Makes a record the page's starting point: its draft, with nothing changed and no problems. */
  private load(record: RecordResponse): void {
```

Create `client/src/app/records/edit/leave-dialog.ts`:

```ts
import { ChangeDetectionStrategy, Component, ElementRef, computed, input, signal, viewChild } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { Change } from './edit-model';

/** What the dialog asks: leaving the page, or discarding the changes and staying. */
export type LeaveQuestion = 'leave' | 'discard';

/**
 * "Leave without saving?" (the sample's leave prompt), and the same question for "Discard changes". It lists the
 * unsaved changes and says that VITALS keeps no drafts. "Stay" (or "Keep editing") has focus, and Escape and the close
 * button mean the same.
 */
@Component({
  selector: 'app-leave-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="leave-title" aria-describedby="leave-text" (close)="closed()">
      <div class="modal__head">
        <h2 id="leave-title">{{ question() === 'leave' ? 'Leave without saving?' : 'Discard your changes?' }}</h2>
        <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="answer(false)"><app-icon name="x" /></button>
      </div>
      <div class="modal__body">
        <p id="leave-text">
          You have {{ count() }} to {{ name() }}.
          {{ question() === 'leave' ? 'VITALS doesn’t keep drafts, so leaving throws them away.' : 'Discarding puts back what is saved.' }}
        </p>
        <ul class="changes" aria-label="Unsaved changes">
          @for (change of changes(); track change.key) {
            <li><span><span class="chgpath">{{ change.section }}</span>{{ ' ' }}{{ change.label }}</span></li>
          }
        </ul>
      </div>
      <div class="modal__foot">
        <button class="btn btn--danger" type="button" (click)="answer(true)">{{ question() === 'leave' ? 'Leave and discard' : 'Discard changes' }}</button>
        <button class="btn btn--primary" type="button" #stay (click)="answer(false)">{{ question() === 'leave' ? 'Stay' : 'Keep editing' }}</button>
      </div>
    </dialog>
  `,
})
export class LeaveDialog {
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly stay = viewChild.required<ElementRef<HTMLButtonElement>>('stay');

  /** The record's name. */
  readonly name = input.required<string>();
  readonly changes = input.required<readonly Change[]>();

  protected readonly question = signal<LeaveQuestion>('leave');
  protected readonly count = computed(() => (this.changes().length === 1 ? '1 unsaved change' : `${this.changes().length} unsaved changes`));

  private resolve: ((leave: boolean) => void) | null = null;

  /** Opens the dialog; true when the person chose to leave (or discard). */
  ask(question: LeaveQuestion): Promise<boolean> {
    this.resolve?.(false);
    this.question.set(question);
    const dialog = this.dialog().nativeElement;
    if (!dialog.open) {
      dialog.showModal();
    }

    this.stay().nativeElement.focus();
    return new Promise((resolve) => (this.resolve = resolve));
  }

  protected answer(leave: boolean): void {
    const resolve = this.resolve;
    this.resolve = null;
    this.dialog().nativeElement.close();
    resolve?.(leave);
  }

  /** Escape closes the dialog: that is "Stay". */
  protected closed(): void {
    this.resolve?.(false);
    this.resolve = null;
  }
}
```

Create `client/src/app/shared/unsaved-changes.ts`:

```ts
import { Injectable, inject } from '@angular/core';
import type { CanDeactivateFn } from '@angular/router';

/** A screen holding work that isn't saved (the edit page): whether it has any, and asking the person before it goes. */
export interface UnsavedWork {
  hasUnsavedChanges(): boolean;

  /** Asks whether to leave and throw the changes away (the leave dialog); true to leave. */
  confirmLeave(): Promise<boolean>;
}

/**
 * Protecting unsaved edits (spec 2, sections 2 and 3): leaving the page, closing the tab and signing out ask first.
 * The screen with unsaved work registers here; the route guard, the shell's Sign out and the screen's own
 * `beforeunload` ask it. Once someone chose to sign out, the navigation that follows (to the sign-in page) doesn't ask
 * again; if signing out fails, the next one does. Nothing is kept in the browser: leaving throws the changes away.
 */
@Injectable({ providedIn: 'root' })
export class UnsavedChanges {
  private work: UnsavedWork | null = null;
  private released: UnsavedWork | null = null;

  /** Registers the screen's work; the returned function unregisters it (when the screen goes). */
  register(work: UnsavedWork): () => void {
    this.work = work;
    this.released = null;
    return () => {
      if (this.work === work) {
        this.work = null;
        this.released = null;
      }
    };
  }

  /** True when there is nothing unsaved, or the person chose to leave it (now, or just before, with `release`). */
  async canLeave(): Promise<boolean> {
    const work = this.work;
    if (work && work === this.released) {
      this.released = null;
      return true;
    }

    return !work || !work.hasUnsavedChanges() || work.confirmLeave();
  }

  /** Asks as `canLeave` does; when the person chose to leave, the next navigation doesn't ask again (Sign out). */
  async release(): Promise<boolean> {
    const leave = await this.canLeave();
    this.released = leave ? this.work : null;
    return leave;
  }

  /** The leaving `release` allowed didn't happen (signing out failed): the next navigation asks again. */
  keep(): void {
    this.released = null;
  }
}

/** The route guard of the edit pages: a navigation away asks first when there are unsaved changes. */
export const unsavedChangesGuard: CanDeactivateFn<unknown> = () => inject(UnsavedChanges).canLeave();
```

In `client/src/app/shell/shell.ts`, replace:

```ts
import { ThemeSwitch } from '../preferences/theme-switch';
import { Toasts } from '../shared/toasts';

/** The signed-in frame: the rail with the main screens, the top bar with the user, and the current screen. */
```

with:

```ts
import { ThemeSwitch } from '../preferences/theme-switch';
import { Toasts } from '../shared/toasts';
import { UnsavedChanges } from '../shared/unsaved-changes';

/** The signed-in frame: the rail with the main screens, the top bar with the user, and the current screen. */
```

In `client/src/app/shell/shell.ts`, replace:

```ts
  protected readonly auth = inject(AuthService);
  private readonly preferences = inject(PreferencesService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
```

with:

```ts
  protected readonly auth = inject(AuthService);
  private readonly preferences = inject(PreferencesService);
  private readonly unsaved = inject(UnsavedChanges);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
```

In `client/src/app/shell/shell.ts`, replace:

```ts
    this.signingOut.set(true);
    try {
      // A preference changed a moment ago is saved while the session still exists.
      await this.preferences.flush();
      await this.auth.signOut();
      // The sign-in page confirms it ("You're signed out.").
      await this.router.navigateByUrl(`/sign-in?reason=${signInReasons.signedOut}`);
    } finally {
      this.signingOut.set(false);
```

with:

```ts
    this.signingOut.set(true);
    try {
      // Unsaved edits on the screen ask first; staying cancels the sign-out.
      if (!(await this.unsaved.release())) {
        return;
      }

      let left = false;
      try {
        // A preference changed a moment ago is saved while the session still exists.
        await this.preferences.flush();
        await this.auth.signOut();
        // The sign-in page confirms it ("You're signed out.").
        left = await this.router.navigateByUrl(`/sign-in?reason=${signInReasons.signedOut}`);
      } finally {
        if (!left) {
          this.unsaved.keep();
        }
      }
    } finally {
      this.signingOut.set(false);
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  457 passed (457)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/app.routes.ts \
  client/src/app/records/edit/edit-page.html \
  client/src/app/records/edit/edit-page.spec.ts \
  client/src/app/records/edit/edit-page.ts \
  client/src/app/records/edit/leave-dialog.ts \
  client/src/app/records/edit/testing.ts \
  client/src/app/shared/unsaved-changes.spec.ts \
  client/src/app/shared/unsaved-changes.ts \
  client/src/app/shell/shell.spec.ts \
  client/src/app/shell/shell.ts
git commit -m "feat(client): unsaved changes ask before leaving the page, closing the tab, discarding or signing out

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Plan 2b-1 exit criteria (the forms, editors and edit page of spec 2 §9's 2b)

Run, with ports 5180 and 4200 free:

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   429, Skipped:     0, Total:   429
Passed!  - Failed:     0, Passed:   588, Skipped:     0, Total:   588
Passed!  - Failed:     0, Passed:   666, Skipped:     0, Total:   666
      Tests  457 passed (457)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  21 passed
```

- `dotnet build` reports 0 warnings; Core 429, Data 588, Api 666 tests pass (no server change); the client's 457 unit tests pass, lint is clean, the types match the API, `index.html` has no inline script and no script uses `eval` or `new Function`; the 21 end-to-end tests of 2a still pass.
- `dotnet build` and `dotnet test` still work without Node.js.
- The first page's bundle stays under its 500 kB budget (`npm run build` prints no `WARNING`); the editors, Tiptap and the edit page are chunks of their own.

## Status at merge (recorded after execution)

- **Delivery:** plan 2b-1 ships as its own pull request from `feature/2b-editing`. Plan 2b-2 follows on a branch from main after it merges.
- **Final counts:** Core 429, Data 588, Api 666, with 0 warnings. The client has 457 tests, lint is clean and `check:api` is up to date. The build's checks pass: no inline script, no `eval` or `new Function`, and bundles within budget. Playwright passes 21 tests.
- **Divergences:** none in the code. Every task was applied verbatim, and every fails-first step failed as written. Commit trailers name the model that wrote each commit. The first `npm run e2e` failed because this machine had no Playwright headless shell; `npm run e2e:install` fixed it.
- **Reviews:** none, as Michael chose on 2026-10-05. The plan's code was reviewed while it was written.
- **Still open:** see "Next: plan 2b-2".

## Next: plan 2b-2

`docs/superpowers/plans/2026-10-05-sub-project-2b2-create-conflicts-templates-archive.md`, on the same branch, builds on what this plan leaves:
- **The edit page's state** is in `EditPage`: `baseline` (the record as read or last saved), `start` (its draft), `draft` (the person's), `placed` (the API's problems), `secrets` (`PendingSecrets`, typed secret values). A save goes through `save()`, which sends `updateRequest(kind, record, draft, types)` with the baseline's stamp; a 409 with a stamp currently says someone else saved and keeps the edits, where the review of their changes goes.
- **Fields added on the page** only need to join the draft's `extraFields` (and `extraSections` for a new section): `editSections(record, draft, types)` lays them out and `updateRequest` sends them.
- **The leave dialog** (`LeaveDialog`) and `UnsavedChanges` cover every way off the page; new screens that hold typed work register with `UnsavedChanges` the same way.
- **The record page's toolbar** has Edit; Add component and Archive join it, hidden by role; Restore goes on the archived banner and "Review template update" in a notice.
- **The registry** is provided by the record screens (Decision 8): a new screen that shows fields provides `provideFieldTypes()` itself.
