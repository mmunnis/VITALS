# VITALS sub-project 2b-2: editing, creating, conflicts, template updates and archiving. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The second half of sub-project 2b (editing), on top of plan 2b-1 (`docs/superpowers/plans/2026-10-05-sub-project-2b1-editors-and-edit-page.md`), on the same branch:
- **New system and Add component:** the approved create dialog (template cards with what each adds, name, a system's type and class, a component's place), then the edit page with the required fields marked; a name that is taken says so and links to the system that has it.
- **"Add field to this record":** the approved dialog (type, then label, section, help text, and a list's items or a table's columns); a field added on the page can be taken off again before saving.
- **Conflicts:** a 409 with the current stamp reads the record again, says who saved and when, keeps the edits, and offers "Review their changes": theirs beside yours, field by field, then "Save with these choices".
- **Template update:** the record page offers a newer template version; the review screen compares the two versions and says what each change does to the record's values; Accept moves the record, then lists the values that moved, or opens the edit page with those that break the new rules.
- **Archive and restore:** confirmations that name the batch (the record and its components), what is kept and what loses its reminders; the archived banner with Restore.
- **End to end:** the 2b flow (create a system, edit it, see a validation error and a conflict, save), rich text under the app's Content-Security-Policy, axe on the edit page and every dialog in light and dark, the edit page's keyboard order, and screenshots of the new screens.
- **Documentation:** README and the design log; "Status at merge".

**Architecture:**
- **Dialogs** are native `<dialog>`s opened with `showModal()`, as `ReviewDialog` is: `CreateDialog` (`records/create-dialog.ts`, used by the Systems list and the record page), `AddFieldDialog` (`records/edit/add-field-dialog.ts`) and `ArchiveDialog` (`records/archive-dialog.ts`). The create and add-field dialogs use signal forms with `required` rules of their own (nothing exists yet that the API could check).
- **Conflicts.** `records/edit/conflict.ts` compares the record as first read, the person's draft and the record someone else saved (pure functions: `differences`, `merge`); `summaries.ts` puts any value in a few lines of text and marks the words that differ; `ConflictReview` shows them on the edit page in place of the form; the draft and the typed secret values stay in memory.
- **Template update.** `records/template-diff.ts` compares two `GET templates/{id}/versions/{v}` (core fields filled in) against the record's values; `TemplateUpdatePage` (`/systems/:id/template-update`, `/components/:id/template-update`) shows the change notice and accepts with `POST records/{id}/upgrade-template`, then hands what happened to the record or edit page through `Handover` (in memory, taken once).
- **Tests.** Vitest as in plan 2b-1; Playwright (`client/e2e/editing.spec.ts`) through `dotnet run` on data of its own, as in 2a.

**Tech Stack:** as plan 2b-1. No new packages.

**Spec:** spec 2 (`docs/superpowers/specs/2026-10-05-vitals-record-editor-viewer-design.md`) §2, §3 "2b. Editing", §6, §7. **Approved samples:** `docs/design-samples/sub-project-2b/{create-dialog,edit-states,template-update,archive-restore}.html`, and the "Add field to this record" dialog of `docs/design-samples/direction-a-nameplate.html#edit`. **Decisions of plan 2b-1** apply here too.

**Out of scope:** knowledge-entry dialogs, uploads and links (2c); the template editor and administration (a later sub-project); exports (3), search (4), the dashboard (5), history (6).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| New system (Systems list) and Add component (record page): a short dialog (template, name, type and class; for a component, template and name), then the edit page with the required fields marked; nothing half-made exists before Create (spec 2 §2, §3) | Task 1, Decision 9 |
| "Add field to this record": the sample's dialog, type, label, section, help text (spec 2 §3) | Task 2, Decision 10 |
| Conflicts: a 409 with `currentConcurrencyStamp` re-reads the record to learn who saved and when; the page says so, keeps the edits, offers "Review their changes" (theirs beside yours, field by field) or "Keep editing"; a 409 without a stamp shows its title and keeps the edits (spec 2 §3; 2a-2 "Next: 2b") | Task 3, Decision 11 (a 409 without a stamp: plan 2b-1, Task 7) |
| Template upgrade: "Review template update" when `templateCurrentVersion` is greater; the review compares `GET templates/{id}/versions/{v}` (no new endpoint): fields added, removed, and changed in label, section, help text or required; removed values become "added to this record only"; accept with `upgrade-template`; then the moved values listed from the upgraded record, or the edit page opened with the response's `errors` on their fields (spec 2 §3; spec 1 §4.3) | Task 4, Decision 12 |
| Archive and restore (Editors): from the record page, a confirmation that names what is archived (the system and its components, one batch); archived records read normally, carry a banner and offer Restore (spec 2 §3) | Task 5, Decision 13 |
| Actions left out in 2a come back with their features, in the record page's toolbar, hidden by role (2a-2 "Next: 2b") | Tasks 1, 4, 5 (Archive, Add component, Review template update, Restore; Edit came in plan 2b-1) |
| Playwright: the 2b flow (create a system, edit it, see a validation error and a conflict, save); axe the edit page and dialogs in light and dark; their screenshots in `e2e/screens.spec.ts` (spec 2 §7; 2a-2 "Next: 2b") | Task 6, Decision 14 |
| Tiptap works under the Content-Security-Policy (spec 2 §6, §9) | Task 6 (served with the API's policy in the browser) |
| Keyboard order through the edit page (spec 2 §7) | Task 6 |
| The design log and "Status at merge" updated (spec 2 §7) | Task 7; "Status at merge" below |
| An independent code and security review and screenshots shown to the product owner before the pull request (spec 2 §7 "Done") | Not done: Michael dropped both on 2026-10-05 (2a-2 "Status at merge"). The plans' code was reviewed while they were written; the exit criteria are the checks below |
| 2c reminders: `GET systems?q=` finds only systems, so the link picker needs a record lookup or is limited to systems; the Knowledge list's empty state goes back to "Choose 'Add knowledge entry'" (2a-2 "Next: 2b") | Carried to "Next: 2c". A "Link to a system" field (plan 2b-1) offers active systems only, and keeps a component it already points at |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered on from plan 2b-1's. Task 7 records them, and plan 2b-1's, in `docs/design-log.md`.

9. **The create dialog.** It offers the kind's active templates in the order they were made (their ids are time-ordered, so the seeded ones come first, as in the sample), each as a card with its code (the seeded templates' VND, DEV, IFC, INT and JOB, which have fixed ids; another's first three letters), its description and what it adds that the others don't (its sections, leaving out the core ones and any every offered template has; when it adds one section, what is in it, "· repositories, build and deploy"). A system's type follows the template's name ("Vended System" → Vended) until someone picks one; template, name, type and class are required by the dialog itself and said under each after a first try at Create. A component starts in the place it was asked from (a component's page puts it under that component) and goes last among its siblings. A 409 that says the name is taken goes on the name, with "Use a different name, or open Harbor HR to edit it." (found by `GET systems?q=`, for systems); any other refusal (an archived system or template, a place components can't go) is said at the top of the dialog. Create hands "just created" to the edit page through `Handover` (in memory, taken once, never in the address or the history, so Back and a reload don't repeat it), and the page marks the record as new ("New system", the "New record — fill in what you know" notice with how many required fields are empty and "Go to the first required field", "Created just now by …").
10. **"Add field to this record".** The first step is Direction A's tiles of types, from `GET field-types` (only the ones this version can edit), in the sample's order with its codes (List and Table are two tiles, since they ask different things); the second asks the label, the section (one of the record's, or "A new section…" with its title), help text, and for a list what each item is, for a table its columns (label and a type that fits in a cell). The field's key comes from its label in the API's form (`maintenanceWindow`), with a number when taken; a new section's key likewise (against all the record's sections, the hidden empty ones included); the field goes last in its section, a new section last on the page. The field joins the draft at once, empty, and takes focus; it is saved with the record. A field added on the page can be taken off again before saving ("Remove “…”"); one saved before stays (taking a saved field off would throw its value away).
11. **The review of someone else's changes.** On a 409 with a stamp the page reads the record again (`GET`), keeps every edit and shows a notice with who saved and when, how many of the same fields both changed, "Review their changes" and "Keep editing"; while it stands, the save bar says "Saving shows their changes first" and its button is "Review and save". The review compares, field by field, the record as first read, the person's form and theirs (the columns, the owner as one, every value as a save would send it): fields both changed differently need a choice; fields only they changed start with theirs ("Their values are used") and fields only the person changed with the person's ("Your values are kept"), and either can be switched. Each value is shown as a few lines of text (`summaryLines`: a contact "Dana Whitfield · System owner · x4412", a list one line per item, rich text one line per paragraph), with the words the other side doesn't have marked (a longest common subsequence of words and punctuation) and a new item marked "Added". "Save with these choices" (only once every field has one) puts the chosen values on their record, keeps the fields the person added to or took off the record on the page, and saves with their stamp; a second conflict starts again. The whole review stays on the edit page, so the form and its typed secret values stay in memory.
12. **The template update.** The record page shows the "has a newer version" notice to Editors on an active record, with "adds 3 fields, removes 2 and changes 5" once both versions are read; the plate's template cell says "Version 2 is available". The change notice compares the versions' fields with the core fields filled in (a version lists them only when it changes them) and says what each change does: an added field starts empty (its help text, or "Fill it in after the update."), or takes over the record's own field of that key and shape (`FieldShape.SameShape`), or moves the record's own value of another type; a removed field's value moves to a field of the record's own ("Nothing to keep" when empty); a changed label, section, help text or required flag keeps the value, and a value that no longer fits (another type, a list of another item type, a table without one of its columns: the server's `FieldShape.SameShape`) moves. Settings (such as a new length limit) aren't compared: values that break them come back from Accept. After Accept, `Handover` carries what moved (from the upgraded record's new record-only fields), which new fields are empty and the response's `errors` to the next page, once: the record page shows the green "now uses …" notice (focus on it), or the edit page places the errors on their fields with "One value breaks its rules". A 409 with a stamp reads the record again and asks to review once more.
13. **Archive and restore.** The record page's toolbar offers "Archive system" (or component) to Editors on an active record; the archived banner offers Restore. The confirmation lists the batch as the sample's manifest: the record (its type and knowledge entries) and every component under it (its type, the certificates and secrets it holds, and its template), what is kept and what changes, and the certificates and secrets that expire within 30 days and will get no reminders. Cancel has the focus. Restore lists the components archived with it (the archived record's `components`) and the date it was archived. Afterwards the page shows the record the API returned (`httpResource.update`), toasts and moves focus to the banner or the name. The banner says who archived the record and when from its "updated" columns (archiving is the last change an archived record takes) and what that means; refusals stay in the dialog.
14. **End-to-end tests** add `e2e/editing.spec.ts`: the 2b flow on a new system (so the 2a flow's Harbor HR is untouched); the conflict made by a second tab of the same session saving first; rich text edited with the page served under the API's Content-Security-Policy (`APP_POLICY`, the dev server sends none), failing on any violation; axe on the edit page, the edit page with problems, the create, add-field, leave and archive dialogs, the review of someone else's changes and the template change notice, in Light and Dark; and the edit page's tab order. The template update uses a version 2 of the Developed System template, made through the API (`addDevelopedVersion2`), so Permit Portal has an update while Harbor HR has none. `screens.spec.ts` adds the edit page, the create dialog, the template update and the archive confirmation; the flow saves a picture of the review.

## Conventions for every task

- As in plan 2b-1, on the same branch `feature/2b-editing` after its last task.
- Playwright's tests run with `npm run e2e` (Task 6), which needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.
- **Counts at the start:** the client has 457 tests (after plan 2b-1). The expected outputs below show each task's count.

## File map (created or changed in this plan)

```
client/src/app/api/types.ts                                  TemplateDetails, TemplateVersion, FieldTypeSummary
client/src/app/app.routes.ts                                 the template update's routes
client/src/app/fields/editors/record-link.ts                 select--lg
client/src/app/shared/templates.service.ts                   load(): the templates read afresh
client/src/app/shared/handover.ts                            "just created" and a template update's outcome, to the next page
client/src/app/systems/systems-list.{ts,html}                New system
client/src/app/records/  create-dialog, template-cards       the create dialog
                         template-diff, template-update-page the template update
                         archive-dialog                      archive and restore
                         record-page.{ts,html}, record-plate Add component, the update notice, Archive, Restore
                         edit/  add-field-dialog, new-field  "Add field to this record"
                                conflict, summaries, conflict-review   the review of someone else's changes
                                edit-model, edit-section, edit-page.{ts,html}
client/src/styles/edit.css                                   the type tiles, select--lg, notice notes
client/e2e/  editing.spec.ts, support.ts, screens.spec.ts    the 2b flow, the policy, axe, keyboard, screenshots
README.md, docs/design-log.md
```

---

### Task 1: New system and Add component

The approved create dialog (Decision 9), on the Systems list ("New system") and the record page ("Add component", on a system and on a component that sits directly under its system, since components nest two levels deep). The edit page says a record just created is new: `Handover` (in `shared/`) carries that from the dialog, in memory and once. `TemplatesService` reads the templates afresh for the dialog, which asks for the service only when it is used.

**Files:**
- Create: `client/src/app/records/create-dialog.ts`, `client/src/app/records/template-cards.ts`, `client/src/app/shared/handover.ts`
- Modify: `client/src/app/api/types.ts`, `client/src/app/records/edit/edit-page.html`, `client/src/app/records/edit/edit-page.ts`, `client/src/app/records/record-page.html`, `client/src/app/records/record-page.ts`, `client/src/app/shared/templates.service.ts`, `client/src/app/systems/systems-list.html`, `client/src/app/systems/systems-list.ts`
- Test: `client/src/app/records/create-dialog.spec.ts`, `client/src/app/records/edit/edit-page.spec.ts`, `client/src/app/records/record-page.spec.ts`, `client/src/app/shared/handover.spec.ts`, `client/src/app/systems/systems-list.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/records/create-dialog.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import type { RecordResponse, TemplateDetails, TemplateSummary } from '../api/types';
import { Handover } from '../shared/handover';
import { LookupsService } from '../shared/lookups.service';
import { TemplatesService } from '../shared/templates.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { LOOKUPS } from './edit/testing';
import { CreateDialog } from './create-dialog';
import { FEED_ID, HARBOR_ID, feed, harbor } from './testing';
import { suggestedType, templateCards } from './template-cards';

const VENDED = '5eed0000-0000-7000-8000-000000000001';
const DEVELOPED = '5eed0000-0000-7000-8000-000000000002';
const INTERFACE = '5eed0000-0000-7000-8000-000000000003';

function details(id: string, name: string, sections: [string, string][], fields: [string, string, string][], appliesTo: 'system' | 'component' = 'system'): TemplateDetails {
  return {
    id, name, appliesTo, description: `${name}, described.`, currentVersion: 1, isArchived: false, updatedAt: '2026-10-01T00:00:00Z', updatedBy: 'System',
    sections: sections.map(([key, title], i) => ({ key, title, order: 40 + i * 10 })),
    fields: fields.map(([key, section, label], i) => ({ key, section, label, type: 'text', settings: null, help: null, required: false, order: 10 + i, pinned: false })),
  };
}

const vended = details(VENDED, 'Vended System', [['vendor', 'Vendor'], ['license', 'License and contract'], ['certificatesAndSecrets', 'Certificates and secrets']], [['vendorName', 'vendor', 'Vendor name']]);
const developed = details(DEVELOPED, 'Developed System', [['development', 'Development'], ['certificatesAndSecrets', 'Certificates and secrets']], [
  ['repositories', 'development', 'Repositories'],
  ['buildAndDeploy', 'development', 'Build and deploy'],
]);
const iface = details(INTERFACE, 'Interface', [['interface', 'Interface']], [['direction', 'interface', 'Direction']], 'component');

const summary = (t: TemplateDetails): TemplateSummary => ({ id: t.id, name: t.name, appliesTo: t.appliesTo, description: t.description, currentVersion: 1, isArchived: false, updatedAt: t.updatedAt, updatedBy: 'System' });

describe('template cards', () => {
  it('say what each template adds that the others don’t, and what is in a single section', () => {
    expect(templateCards([vended, developed])).toEqual([
      { id: VENDED, name: 'Vended System', version: 1, description: 'Vended System, described.', code: 'VND', adds: ['Vendor', 'License and contract'], fields: null },
      { id: DEVELOPED, name: 'Developed System', version: 1, description: 'Developed System, described.', code: 'DEV', adds: ['Development'], fields: 'repositories, build and deploy' },
    ]);
    expect(templateCards([{ ...vended, id: 'x-1', name: 'Hosted Service' }])[0]!.code).toBe('HOS');
  });

  it('suggest the system type a template is named for', () => {
    expect(suggestedType('Vended System', LOOKUPS['SystemType']!)).toBe('Vended');
    expect(suggestedType('Hosted Service', LOOKUPS['SystemType']!)).toBeNull();
  });
});

@Component({
  selector: 'app-host',
  imports: [CreateDialog],
  template: `<app-create-dialog [kind]="kind()" [system]="system()" [parentId]="parentId()" />`,
})
class Host {
  readonly kind = signal<'system' | 'component'>('system');
  readonly system = signal<RecordResponse | null>(null);
  readonly parentId = signal<string | null>(null);
  readonly dialog = viewChild.required(CreateDialog);
}

describe('CreateDialog', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ToastService, useValue: { show } },
        { provide: LookupsService, useValue: { values: (category: string) => LOOKUPS[category] ?? [] } },
        { provide: TemplatesService, useValue: { load: async () => [vended, developed, iface].map(summary), find: (id: string) => (id === 't-interface' ? { name: 'Interface' } : undefined) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(kind: 'system' | 'component', system: RecordResponse | null = null, parentId: string | null = null) {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.kind.set(kind);
    fixture.componentInstance.system.set(system);
    fixture.componentInstance.parentId.set(parentId);
    await fixture.whenStable();
    fixture.componentInstance.dialog().open();
    const templates = kind === 'system' ? [vended, developed] : [iface];
    for (const template of templates) {
      (await vi.waitFor(() => http.expectOne(`/api/v1/templates/${template.id}`))).flush(template);
    }

    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function click(element: HTMLElement, name: string): void {
    [...element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === name)!.click();
  }

  it('asks for a system’s template, name, type and class', async () => {
    const { element } = await open('system');

    expect(words(element.querySelector('h2'))).toBe('New system');
    expect([...element.querySelectorAll('.tplcard')].map((card) => words(card))).toEqual([
      'VND Vended System v1 , version 1 Vended System, described. Adds Vendor License and contract',
      'DEV Developed System v1 , version 1 Developed System, described. Adds Development · repositories, build and deploy',
    ]);
    expect([...element.querySelectorAll('.radios label')].map((l) => words(l))).toEqual(['Vended', 'Developed']);
    expect([...element.querySelectorAll('.classpick input')].map((i) => i.getAttribute('aria-label'))).toEqual([
      'Class A, reviewed every 90 days', 'Class B, reviewed every 180 days', 'Class C, reviewed every 365 days', 'Class D, reviewed every 365 days',
    ]);
    await vi.waitFor(() => expect(document.activeElement).toBe(element.querySelector('.tplcard input')));
  });

  it('says what is missing, and creates nothing', async () => {
    const { fixture, element } = await open('system');
    click(element, 'Create system');
    await fixture.whenStable();

    expect([...element.querySelectorAll('.ferror')].map((p) => words(p))).toEqual(['Choose a template.', 'Enter a name.', 'Choose a type.', 'Choose a class.']);
    expect(document.activeElement).toBe(element.querySelector('.tplcard input'));
  });

  it('creates the system and opens its edit page, saying it is new', async () => {
    const { fixture, element } = await open('system');
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    element.querySelector<HTMLInputElement>('.tplcard input')!.click();
    const name = element.querySelector<HTMLInputElement>('#cr-name')!;
    name.value = 'Beacon Evidence';
    name.dispatchEvent(new Event('input'));
    element.querySelector<HTMLInputElement>('.classpick input')!.click();
    await fixture.whenStable();
    expect(element.querySelector<HTMLInputElement>('.radios input')!.checked).toBe(true);

    click(element, 'Create system');
    const post = await vi.waitFor(() => http.expectOne({ method: 'POST', url: '/api/v1/systems' }));
    expect(post.request.body).toEqual({ templateId: VENDED, name: 'Beacon Evidence', typeCode: 'Vended', classCode: 'A' });
    post.flush(harbor({ id: 'new-1', name: 'Beacon Evidence' }), { status: 201, statusText: 'Created' });
    await vi.waitFor(() => expect(navigate).toHaveBeenCalledWith(['/systems', 'new-1', 'edit']));
    expect(TestBed.inject(Handover).take('new-1', 'created')).toBe(true);

    expect(show).toHaveBeenCalledWith('Created Beacon Evidence.');
    expect(element.querySelector('dialog')!.hasAttribute('open')).toBe(false);
  });

  it('says when the name is taken, and links to the system that has it', async () => {
    const { fixture, element } = await open('system');
    element.querySelector<HTMLInputElement>('.tplcard input')!.click();
    const name = element.querySelector<HTMLInputElement>('#cr-name')!;
    name.value = 'harbor hr';
    name.dispatchEvent(new Event('input'));
    element.querySelector<HTMLInputElement>('.classpick input')!.click();
    click(element, 'Create system');
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: '/api/v1/systems' }))).flush(
      { title: 'A system named Harbor HR already exists.', status: 409 },
      { status: 409, statusText: 'Conflict' },
    );
    (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/systems' && r.params.get('q') === 'harbor hr'))).flush({
      items: [{ id: HARBOR_ID, name: 'Harbor HR' }],
      total: 1,
      page: 1,
      pageSize: 25,
    });
    await vi.waitFor(() => expect(element.querySelector('.ferror__fix')).not.toBeNull());
    await fixture.whenStable();

    expect(words(element.querySelector('#cr-name-err'))).toBe('A system named Harbor HR already exists. Use a different name, or open Harbor HR to edit it.');
    expect(element.querySelector('.ferror__fix a')!.getAttribute('href')).toBe(`/systems/${HARBOR_ID}`);
    expect(name.getAttribute('aria-invalid')).toBe('true');
    expect(document.activeElement).toBe(name);
  });

  it('says why a component wasn’t added when it isn’t about the name or template', async () => {
    const { fixture, element } = await open('component', harbor(), FEED_ID);
    element.querySelector<HTMLInputElement>('.tplcard input')!.click();
    const name = element.querySelector<HTMLInputElement>('#cr-name')!;
    name.value = 'Benefits carrier feed';
    name.dispatchEvent(new Event('input'));
    click(element, 'Create component');
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/systems/${HARBOR_ID}/components` }))).flush(
      { title: 'One or more validation errors occurred.', status: 400, errors: { 'placement.parentComponentId': ['Components nest at most two levels deep.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await vi.waitFor(() => expect(element.querySelector('.dlg-err')).not.toBeNull());
    expect(words(element.querySelector('.dlg-err'))).toBe('Components nest at most two levels deep.');

    click(element, 'Create component');
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/systems/${HARBOR_ID}/components` }))).flush(
      { title: 'This system is archived. Restore it before adding components.', status: 409 },
      { status: 409, statusText: 'Conflict' },
    );
    await vi.waitFor(() => expect(words(element.querySelector('.dlg-err'))).toBe('This system is archived. Restore it before adding components.'));
    await fixture.whenStable();
    expect(name.getAttribute('aria-invalid')).toBeNull();
  });

  it('adds a component where it was asked from, last among its siblings', async () => {
    const system = harbor();
    const { fixture, element } = await open('component', system, FEED_ID);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    expect(words(element.querySelector('#cr-lede'))).toBe(
      'A part of Harbor HR with a record of its own, such as a feed, a connection or a job. It takes Harbor HR’s class (A). Everything else goes on the next page.',
    );
    expect([...element.querySelectorAll('.tree__opt')].map((o) => words(o))).toEqual(['A Directly under Harbor HR System', 'Under Payroll export feed Interface']);
    expect(element.querySelectorAll<HTMLInputElement>('.tree__opt input')[1]!.checked).toBe(true);

    element.querySelector<HTMLInputElement>('.tplcard input')!.click();
    const name = element.querySelector<HTMLInputElement>('#cr-name')!;
    name.value = 'Benefits carrier feed';
    name.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    click(element, 'Create component');
    const post = await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/systems/${HARBOR_ID}/components` }));
    expect(post.request.body).toEqual({ templateId: INTERFACE, name: 'Benefits carrier feed', placement: { parentComponentId: FEED_ID, sortOrder: 0 } });
    post.flush(feed({ id: 'c-new', name: 'Benefits carrier feed' }), { status: 201, statusText: 'Created' });
    await vi.waitFor(() => expect(navigate).toHaveBeenCalledWith(['/components', 'c-new', 'edit']));
    expect(TestBed.inject(Handover).take('c-new', 'created')).toBe(true);
  });
});
```

In `client/src/app/records/edit/edit-page.spec.ts`, replace:

```ts
import type { RecordResponse } from '../../api/types';
import { typeInto } from '../../fields/editors/testing';
import { supportDialogs, words } from '../../testing';
import { FEED_ID, HARBOR_ID, SFTP_SECRET_ID, feed, harbor } from '../testing';
```

with:

```ts
import type { RecordResponse } from '../../api/types';
import { typeInto } from '../../fields/editors/testing';
import { Handover } from '../../shared/handover';
import { supportDialogs, words } from '../../testing';
import { FEED_ID, HARBOR_ID, SFTP_SECRET_ID, feed, harbor } from '../testing';
```

In `client/src/app/records/edit/edit-page.spec.ts`, replace:

```ts
  });

  it('says when the record doesn’t exist', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/edit`);
```

with:

```ts
  });

  it('says a record just created is new, and goes to its first required field', async () => {
    const fresh = harborHr({ name: 'Beacon Evidence', values: {}, createdBy: 'Marcus Lee' });
    const required = { ...fresh.layout[2]!, fields: fresh.layout[2]!.fields.map((f) => ({ ...f, required: true })) };
    const http = TestBed.inject(HttpTestingController);
    TestBed.inject(Handover).give(HARBOR_ID, 'created', true);
    void TestBed.inject(Router).navigateByUrl(`/systems/${HARBOR_ID}/edit`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush({ ...fresh, layout: fresh.layout.map((s, i) => (i === 2 ? required : s)) });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([]);
    await vi.waitFor(() => expect(harness.routeNativeElement!.querySelector('[aria-labelledby="new-title"]')).not.toBeNull());
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(words(page.querySelector('.edit-head'))).toBe('A New system Beacon Evidence Template: Vended System (v1) · Created just now View record');
    expect(words(page.querySelector('[aria-labelledby="new-title"]'))).toBe(
      'New Created just now New record — fill in what you know Beacon Evidence is saved, on Vended System v1. One required field is empty and marked below. ' +
        'You can save at any point; until it is filled, Beacon Evidence counts as incomplete. Go to the first required field',
    );
    expect(words(page.querySelectorAll('.outline li')[3]!)).toBe('04 Support contacts 1 to fill');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes Created just now by Marcus Lee');

    await vi.waitFor(() => expect(page.querySelector('#w-supportContacts .emptybox button')).not.toBeNull());
    button(page, 'Go to the first required field').click();
    expect(document.activeElement).toBe(page.querySelector('#w-supportContacts .emptybox button'));
  });

  it('says when the record doesn’t exist', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/edit`);
```

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
  });

  it('keeps “Edit” from archived records', async () => {
    expect(editLink(await open(harbor({ isArchived: true })))).toBeUndefined();
```

with:

```ts
  });

  it('offers “Add component” on a system, which opens the dialog for it', async () => {
    const page = await open();
    const add = [...page.querySelectorAll<HTMLButtonElement>('.toolbar button')].find((b) => b.textContent?.trim() === 'Add component')!;
    add.click();
    await harness.fixture.whenStable();

    const dialog = page.querySelector('app-create-dialog dialog')!;
    expect(dialog.hasAttribute('open')).toBe(true);
    expect(words(dialog.querySelector('h2'))).toBe('Add component');
    http.match((r) => r.url === '/api/v1/templates').forEach((r) => r.flush([]));
  });

  it('keeps “Edit” from archived records', async () => {
    expect(editLink(await open(harbor({ isArchived: true })))).toBeUndefined();
```

Create `client/src/app/shared/handover.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { Handover } from './handover';

describe('Handover', () => {
  it('gives what was left to the page of that record, once', () => {
    const handover = TestBed.inject(Handover);
    handover.give('0199B1A0-AAAA', 'created', true);

    expect(handover.take('other', 'created')).toBeNull();
    expect(handover.take('0199b1a0-aaaa', 'upgraded')).toBeNull();
    expect(handover.take('0199b1a0-aaaa', 'created')).toBe(true);
    expect(handover.take('0199b1a0-aaaa', 'created')).toBeNull();
  });

  it('keeps only the last thing left', () => {
    const handover = TestBed.inject(Handover);
    handover.give('a', 'created', true);
    handover.give('b', 'upgraded', { to: 2 });

    expect(handover.take('a', 'created')).toBeNull();
    expect(handover.take('b', 'upgraded')).toEqual({ to: 2 });
  });
});
```

In `client/src/app/systems/systems-list.spec.ts`, replace:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import type { LookupValue, SystemListItem } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
```

with:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import type { LookupValue, MeResponse, SystemListItem } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
```

In `client/src/app/systems/systems-list.spec.ts`, replace:

```ts
describe('SystemsList', () => {
  let http: HttpTestingController;
  const setPageSize = vi.fn();
```

with:

```ts
describe('SystemsList', () => {
  const user = signal<MeResponse | null>(null);
  let http: HttpTestingController;
  const setPageSize = vi.fn();
```

In `client/src/app/systems/systems-list.spec.ts`, replace:

```ts
        { provide: PreferencesService, useValue: { pageSize: () => 25, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
```

with:

```ts
        { provide: PreferencesService, useValue: { pageSize: () => 25, setPageSize } },
        { provide: ToastService, useValue: { show } },
        { provide: AuthService, useValue: { user } },
      ],
    });
```

In `client/src/app/systems/systems-list.spec.ts`, replace:

```ts
  }

  it('shows loading rows while the first page loads', () => {
    const fixture = render();
```

with:

```ts
  }

  it('offers “New system” to Editors only', async () => {
    const button = (page: HTMLElement) => [...page.querySelectorAll('.page-head button')].find((b) => words(b) === 'New system');
    user.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
    const fixture = render();
    const page = await answer(fixture, [harbor]);
    expect(button(page)).toBeDefined();

    user.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', roles: ['Reader'] });
    await fixture.whenStable();
    expect(button(page)).toBeUndefined();
    user.set(null);
  });

  it('shows loading rows while the first page loads', () => {
    const fixture = render();
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/create-dialog.spec.ts --include src/app/records/edit/edit-page.spec.ts --include src/app/records/record-page.spec.ts --include src/app/shared/handover.spec.ts --include src/app/systems/systems-list.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "../shared/handover"
```

- [ ] **Step 3: Implement**

In `client/src/app/api/types.ts`, replace:

```ts
export type LookupValue = Schemas['LookupValueResponse'];
export type TemplateSummary = Schemas['TemplateSummaryResponse'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
```

with:

```ts
export type LookupValue = Schemas['LookupValueResponse'];
export type TemplateSummary = Schemas['TemplateSummaryResponse'];
export type TemplateDetails = Schemas['TemplateResponse'];
export type TemplateVersion = Schemas['TemplateVersionResponse'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
```

Create `client/src/app/records/create-dialog.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, PendingTasks, afterNextRender, computed, inject, input, signal, viewChild } from '@angular/core';
import { type FieldTree, FormField, form, maxLength, required, validateTree } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { apiBase, type RecordResponse, type SystemListPage, type TemplateDetails } from '../api/types';
import { FieldErrorsView, messagesOf } from '../fields/editors/editor-base';
import { Handover } from '../shared/handover';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { actionFailure, conflictOf, validationErrors } from '../shared/problems';
import { TemplatesService } from '../shared/templates.service';
import { ToastService } from '../shared/toast.service';
import { type PlacedError, placeErrors, standing } from './edit/error-paths';
import { RecordsService } from './records.service';
import { type TemplateCard, suggestedType, templateCards } from './template-cards';

/** What the dialog asks for: four things for a system; template, name and place for a component. */
interface CreateDraft {
  templateId: string;
  name: string;
  typeCode: string;
  classCode: string;
  /** '' for directly under the system. */
  parentId: string;
}

const BLANK: CreateDraft = { templateId: '', name: '', typeCode: '', classCode: '', parentId: '' };

/** The choices whose problems the dialog shows under them. */
const SHOWN = new Set(['templateId', 'name', 'typeCode', 'classCode']);

/**
 * "New system" and "Add component" (spec 2, section 2: a short dialog, then the edit page): the approved create dialog.
 * It asks only what identifies the record (the template, with what it adds; the name; a system's type and class; a
 * component's place under its system) and creates it, then opens the edit page with the template's required fields
 * marked. Nothing half-made exists before Create. A name that is taken says so, and links to the record that has it.
 */
@Component({
  selector: 'app-create-dialog',
  imports: [FieldErrorsView, FormField, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal" [class.modal--lg]="kind() === 'component'" #dialog aria-labelledby="cr-title" aria-describedby="cr-lede" (close)="closed()">
      <form novalidate (submit)="create($event)">
        <div class="modal__head">
          <h2 id="cr-title">{{ kind() === 'system' ? 'New system' : 'Add component' }}</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (kind() === 'system') {
            <p class="modal__lede" id="cr-lede">Four things identify a system. Everything else goes on the next page, where the template’s required fields are marked.</p>
          } @else {
            <p class="modal__lede" id="cr-lede">
              A part of {{ system()?.name }} with a record of its own, such as a feed, a connection or a job. It takes {{ system()?.name }}’s class ({{ system()?.classCode }}). Everything else goes on the next page.
            </p>
          }
          @if (problem(); as problem) {
            <p class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
          }
          <fieldset class="plain" [disabled]="creating()">
            <fieldset class="tplpick" [class.tplpick--3]="cards().length > 2" [attr.aria-describedby]="shown(form.templateId).length > 0 ? 'cr-tpl-err' : null">
              <legend class="flabel">Template <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
              @if (loading()) {
                <p class="help">Loading the templates…</p>
              } @else if (loadFailed()) {
                <p class="help">The templates didn’t load. <button class="linkbtn" type="button" (click)="retryTemplates()">Try again</button></p>
              }
              @for (card of cards(); track card.id) {
                <label class="tplcard">
                  <input type="radio" [formField]="form.templateId" [value]="card.id" (change)="picked(card)" />
                  <span class="tplcard__code" aria-hidden="true">{{ card.code }}</span>
                  <span>
                    <span class="tplcard__name">{{ card.name }}<span class="tplcard__ver" aria-hidden="true">v{{ card.version }}</span><span class="sr-only">, version {{ card.version }}</span></span>
                    @if (card.description) {
                      <span class="tplcard__desc">{{ card.description }}</span>
                    }
                  </span>
                  <span class="tplcard__lamp" aria-hidden="true"></span>
                  @if (card.adds.length > 0) {
                    <span class="tplcard__adds">
                      Adds
                      @for (section of card.adds; track section) {
                        <span class="sectag">{{ section }}</span>
                      }
                      @if (card.fields) {
                        <span>· {{ card.fields }}</span>
                      }
                    </span>
                  }
                </label>
              }
              <app-field-errors for="cr-tpl-err" [errors]="shown(form.templateId)" />
            </fieldset>

            <div class="field">
              <label class="flabel" for="cr-name">Name <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
              <input class="input" id="cr-name" [formField]="form.name" autocomplete="off" spellcheck="false" [attr.aria-invalid]="shown(form.name).length > 0 || null" [attr.aria-describedby]="'cr-name-help' + (shown(form.name).length > 0 ? ' cr-name-err' : '')" />
              <p class="help" id="cr-name-help">
                {{ kind() === 'system' ? 'The name people know it by. Other names go in Aliases on the next page.' : 'What the team calls it, for example “Benefits carrier feed”.' }}
              </p>
              @if (taken(); as taken) {
                <p class="ferror" id="cr-name-err">
                  <app-icon name="alert" size="xs" />
                  <span>
                    {{ shown(form.name).join(' ') }}
                    <span class="ferror__fix">Use a different name, or <a [routerLink]="['/systems', taken.id]" (click)="close()">open {{ taken.name }}</a> to edit it.</span>
                  </span>
                </p>
              } @else {
                <app-field-errors for="cr-name-err" [errors]="shown(form.name)" />
              }
            </div>

            @if (kind() === 'system') {
              <div class="dlg-row">
                <fieldset class="field" aria-describedby="cr-type-help">
                  <legend class="flabel">Type <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
                  <div class="radios">
                    @for (type of types(); track type.code) {
                      <label class="check"><input type="radio" [formField]="form.typeCode" [value]="type.code" (change)="typeChosen = true" />{{ type.label }}</label>
                    }
                  </div>
                  <p class="help" id="cr-type-help">Follows the template you pick. Change it if the system is a mix.</p>
                  <app-field-errors for="cr-type-err" [errors]="shown(form.typeCode)" />
                </fieldset>
                <fieldset class="field" [attr.aria-describedby]="'cr-class-help' + (shown(form.classCode).length > 0 ? ' cr-class-err' : '')">
                  <legend class="flabel">Class <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
                  <div class="classpick">
                    @for (plate of classes(); track plate.code) {
                      <label>
                        <input type="radio" [formField]="form.classCode" [value]="plate.code" [attr.aria-label]="plate.spoken" />
                        <span aria-hidden="true">{{ plate.code }}<small>{{ plate.cycle }}</small></span>
                      </label>
                    }
                  </div>
                  <p class="help" id="cr-class-help">Sets how often it is reviewed.</p>
                  <app-field-errors for="cr-class-err" [errors]="shown(form.classCode)" />
                </fieldset>
              </div>
            } @else {
              <fieldset class="tree" aria-describedby="cr-place-help">
                <legend class="flabel">Place it</legend>
                <label class="tree__opt">
                  <input type="radio" [formField]="form.parentId" value="" />
                  <span class="cls" aria-hidden="true">{{ system()?.classCode }}</span><span>Directly under {{ system()?.name }}</span><span class="kind">System</span>
                </label>
                @for (parent of parents(); track parent.id) {
                  <label class="tree__opt tree__opt--child">
                    <input type="radio" [formField]="form.parentId" [value]="parent.id" />
                    <span>Under {{ parent.name }}</span><span class="kind">{{ parent.kind }}</span>
                  </label>
                }
                <p class="help" id="cr-place-help">Components nest two levels deep at most. You can move it later.</p>
              </fieldset>
            }
          </fieldset>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="creating() || null">
            @if (creating()) {
              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>Creating…</span>
            } @else {
              <app-icon name="plus" /><span>{{ kind() === 'system' ? 'Create system' : 'Create component' }}</span>
            }
          </button>
        </div>
      </form>
    </dialog>
  `,
})
export class CreateDialog {
  private readonly http = inject(HttpClient);
  private readonly records = inject(RecordsService);
  private readonly lookups = inject(LookupsService);
  private readonly toasts = inject(ToastService);
  private readonly router = inject(Router);
  private readonly handover = inject(Handover);
  private readonly injector = inject(Injector);
  private readonly pending = inject(PendingTasks);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** Asked for only when the dialog is used, so a page that offers it reads no templates until then. */
  private get templates(): TemplatesService {
    return this.injector.get(TemplatesService);
  }

  /** What it creates: a system, or a component of `system`. */
  readonly kind = input.required<'system' | 'component'>();

  /** For a component: its system (name, class and components). */
  readonly system = input<RecordResponse | null>(null);

  /** For a component: the component it starts under (opened from that component's page), or null for the system. */
  readonly parentId = input<string | null>(null);

  private readonly model = signal<CreateDraft>({ ...BLANK });
  private readonly placed = signal<readonly PlacedError[]>([]);

  protected readonly form = form(this.model, (draft) => {
    required(draft.templateId, { message: 'Choose a template.' });
    required(draft.name, { message: 'Enter a name.' });
    maxLength(draft.name, 200, { message: 'Use at most 200 characters.' });
    required(draft.typeCode, { message: 'Choose a type.', when: () => this.kind() === 'system' });
    required(draft.classCode, { message: 'Choose a class.', when: () => this.kind() === 'system' });
    validateTree(draft, ({ fieldTree }) => standing(fieldTree, this.placed()));
  });

  protected readonly creating = signal(false);
  protected readonly attempted = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly taken = signal<{ readonly id: string; readonly name: string } | null>(null);
  protected readonly loading = signal(false);
  protected readonly loadFailed = signal(false);
  protected readonly cards = signal<TemplateCard[]>([]);

  /** Set once the person picks a type, so a later template choice doesn't change it back. */
  protected typeChosen = false;

  protected readonly types = computed(() => this.lookups.values('SystemType').filter((type) => type.isActive));
  protected readonly classes = computed(() =>
    this.lookups
      .values('SystemClass')
      .filter((value) => value.isActive)
      .map((value) => ({
        code: value.code,
        cycle: value.reviewCycleDays ? `${value.reviewCycleDays} d` : '—',
        spoken: value.reviewCycleDays ? `Class ${value.label}, reviewed every ${value.reviewCycleDays} days` : `Class ${value.label}`,
      })),
  );

  /** The places a component can go: under its system, or under one of the system's top-level components. */
  protected readonly parents = computed(() =>
    (this.system()?.components ?? [])
      .filter((component) => !component.isArchived)
      .map((component) => ({ id: component.id, name: component.name, kind: this.templates.find(component.templateId)?.name ?? 'Component' })),
  );

  /** Opens the dialog, empty (a component starts under the place it was asked from). */
  open(): void {
    this.model.set({ ...BLANK, parentId: this.parentId() ?? '' });
    this.placed.set([]);
    this.attempted.set(false);
    this.problem.set(null);
    this.taken.set(null);
    this.typeChosen = false;
    this.dialog().nativeElement.showModal();
    void this.pending.run(() => this.loadTemplates());
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.creating.set(false);
  }

  /** The active templates for this kind of record, with their definitions (what each adds), in the order they were made. */
  protected async loadTemplates(): Promise<void> {
    this.loading.set(true);
    this.loadFailed.set(false);
    try {
      const all = await this.templates.load();
      const offered = all.filter((t) => t.appliesTo === this.kind() && !t.isArchived).sort((a, b) => a.id.localeCompare(b.id));
      const details = await Promise.all(offered.map((t) => firstValueFrom(this.http.get<TemplateDetails>(`${apiBase}/templates/${t.id}`))));
      this.cards.set(templateCards(details));
      afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLInputElement>('.tplcard input')?.focus(), { injector: this.injector });
    } catch {
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  protected retryTemplates(): void {
    void this.pending.run(() => this.loadTemplates());
  }

  /** A template was picked: a system's type follows it, unless the person already chose one. */
  protected picked(card: TemplateCard): void {
    const type = suggestedType(card.name, this.types());
    if (this.kind() === 'system' && type && !this.typeChosen) {
      this.form.typeCode().value.set(type);
    }
  }

  /** The messages to show on a part: after a first try at Create. */
  protected shown(node: FieldTree<unknown> | FieldTree<string>): string[] {
    return this.attempted() ? messagesOf(node as FieldTree<unknown>) : [];
  }

  protected async create(event: Event): Promise<void> {
    event.preventDefault();
    if (this.creating()) {
      return;
    }

    this.attempted.set(true);
    this.placed.set([]);
    this.problem.set(null);
    this.taken.set(null);
    if (this.form().invalid()) {
      this.form().errorSummary()[0]?.fieldTree().focusBoundControl();
      return;
    }

    const draft = this.model();
    this.creating.set(true);
    try {
      const created =
        this.kind() === 'system'
          ? await this.records.createSystem({ templateId: draft.templateId, name: draft.name, typeCode: draft.typeCode, classCode: draft.classCode })
          : await this.records.createComponent(this.system()!.id, {
              templateId: draft.templateId,
              name: draft.name,
              placement: { parentComponentId: draft.parentId || null, sortOrder: this.siblings(draft.parentId) },
            });
      this.close();
      this.toasts.show(`Created ${created.name}.`);
      this.handover.give(created.id, 'created', true);
      if (!(await this.router.navigate([created.kind === 'system' ? '/systems' : '/components', created.id, 'edit']))) {
        this.handover.take(created.id, 'created');
      }
    } catch (error) {
      await this.refused(error, draft.name);
    } finally {
      this.creating.set(false);
    }
  }

  /** How many components are already in the chosen place, so the new one goes last. */
  private siblings(parentId: string): number {
    const components = this.system()?.components ?? [];
    return parentId ? (components.find((c) => c.id === parentId)?.children.length ?? 0) : components.length;
  }

  private async refused(error: unknown, name: string): Promise<void> {
    const problems = validationErrors(error);
    const conflict = conflictOf(error);
    if (problems) {
      // Problems with the template, name, type or class go under them; any other (the place, say) is said above.
      const placed = placeErrors(this.form, problems);
      const shown = (error: PlacedError) => error.trail.length > 0 && SHOWN.has(error.path.split('.')[0]!);
      this.placed.set(placed.filter(shown));
      const rest = placed.filter((error) => !shown(error)).map((error) => error.message);
      this.problem.set(rest.length > 0 ? rest.join(' ') : null);
      this.form().errorSummary()[0]?.fieldTree().focusBoundControl();
    } else if (conflict && !/already exists/.test(conflict.title)) {
      // An archived system or template.
      this.problem.set(conflict.title);
    } else if (conflict) {
      // A name taken (spec 1, 10): said on the name, with a link to the system that has it.
      this.placed.set(placeErrors(this.form, { name: [conflict.title] }));
      this.form.name().focusBoundControl();
      if (this.kind() === 'system') {
        this.taken.set(await this.findSystem(name));
      }
    } else {
      this.problem.set(actionFailure(error, this.kind() === 'system' ? 'create systems' : 'add components'));
    }
  }

  /** The active system with this name (compared trimmed, ignoring case), if any. */
  private async findSystem(name: string): Promise<{ readonly id: string; readonly name: string } | null> {
    try {
      const page = await firstValueFrom(this.http.get<SystemListPage>(`${apiBase}/systems`, { params: { q: name.trim(), pageSize: 25 } }));
      return page.items.find((s) => s.name.trim().toLowerCase() === name.trim().toLowerCase()) ?? null;
    } catch {
      return null;
    }
  }
}
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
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
```

with:

```html
            <span class="cls cls--md" aria-hidden="true">{{ r.kind === 'system' ? draft().classCode || '?' : (system()?.classCode ?? '?') }}</span>
            <div>
              <p class="eyebrow">{{ created() ? (r.kind === 'system' ? 'New system' : 'New component') : 'Editing' }}</p>
              <h1 id="edit-title" tabindex="-1" data-focus>{{ r.name }}</h1>
            </div>
            <p class="edit-head__meta">
              Template: <strong>{{ r.templateName }} (v{{ r.templateVersion }})</strong>
              @if (created()) {
                · Created just now
              } @else if (r.kind === 'component') {
                · Part of {{ r.systemName }}
              } @else if (draft().extraFields.length > 0) {
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
          <div class="notices">
            @if (errors().length > 0) {
              <section class="notice notice--err" id="err-summary" aria-labelledby="errors-title">
```

with:

```html
          <div class="notices">
            @if (created()) {
              <section class="notice notice--new" aria-labelledby="new-title">
                <div class="notice__k"><span class="notice__slot" aria-hidden="true">New</span><span class="notice__small">Created just now</span></div>
                <div class="notice__txt">
                  <h2 id="new-title" tabindex="-1">New record — fill in what you know</h2>
                  <p>{{ r.name }} is saved, on {{ r.templateName }} v{{ r.templateVersion }}. {{ toFillText() }}</p>
                </div>
                @if (toFill().length > 0) {
                  <div class="notice__act"><button class="btn" type="button" (click)="goToFirstRequired()">Go to the first required field</button></div>
                }
              </section>
            }
            @if (errors().length > 0) {
              <section class="notice notice--err" id="err-summary" aria-labelledby="errors-title">
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
import { form, validateTree } from '@angular/forms/signals';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import { type Attachment, apiBase, type RecordResponse } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
```

with:

```ts
import { form, validateTree } from '@angular/forms/signals';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { type Attachment, apiBase, type RecordResponse } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
import { asArray, member } from '../../fields/values';
import { CLOCK, ago, daysFrom, formatTime } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { actionFailure, conflictOf, isNotFound, loadFailure, validationErrors } from '../../shared/problems';
```

with:

```ts
import { asArray, member } from '../../fields/values';
import { CLOCK, ago, daysFrom, formatTime } from '../../shared/dates';
import { Handover } from '../../shared/handover';
import { Icon } from '../../shared/icon';
import { actionFailure, conflictOf, isNotFound, loadFailure, validationErrors } from '../../shared/problems';
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
import { LeaveDialog } from './leave-dialog';

const EMPTY: RecordDraft = { name: '', shortDescription: '', aliases: '', typeCode: '', classCode: '', ownerName: '', ownerEmail: '', values: {}, extraSections: [], extraFields: [] };
```

with:

```ts
import { LeaveDialog } from './leave-dialog';

/** "Three required fields": counts as words, as the sample writes them. */
const NUMBERS: Readonly<Record<number, string>> = { 2: 'Two', 3: 'Three', 4: 'Four', 5: 'Five', 6: 'Six', 7: 'Seven', 8: 'Eight', 9: 'Nine', 10: 'Ten' };

const EMPTY: RecordDraft = { name: '', shortDescription: '', aliases: '', typeCode: '', classCode: '', ownerName: '', ownerEmail: '', values: {}, extraSections: [], extraFields: [] };
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  protected readonly identityKey = IDENTITY.key;

  protected readonly saving = signal(false);
  protected readonly failure = signal<Failure | null>(null);
```

with:

```ts
  protected readonly identityKey = IDENTITY.key;

  /** Opened straight after Create (the create dialog says so): the page says the record is new. */
  protected readonly created = signal(inject(Handover).take<boolean>(inject(ActivatedRoute).snapshot.paramMap.get('id'), 'created') === true);

  protected readonly saving = signal(false);
  protected readonly failure = signal<Failure | null>(null);
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  protected readonly filled = computed(() => this.required().filter((item) => !this.isEmpty(item.field, this.draft().values[item.field.key])).length);

  /** "Last saved 3 days ago by Marcus Lee". */
  protected readonly lastSaved = computed(() => {
    const record = this.baseline();
    return record ? `Last saved ${ago(-daysFrom(this.now(), record.updatedAt))} by ${record.updatedBy}` : '';
  });
```

with:

```ts
  protected readonly filled = computed(() => this.required().filter((item) => !this.isEmpty(item.field, this.draft().values[item.field.key])).length);

  /** "Last saved 3 days ago by Marcus Lee", or "Created just now by Marcus Lee" for a new record. */
  protected readonly lastSaved = computed(() => {
    const record = this.baseline();
    if (!record) {
      return '';
    }

    return this.created() ? `Created just now by ${record.createdBy}` : `Last saved ${ago(-daysFrom(this.now(), record.updatedAt))} by ${record.updatedBy}`;
  });

  /** The required fields still empty, in the page's order. */
  protected readonly toFill = computed(() => this.required().filter((item) => this.isEmpty(item.field, this.draft().values[item.field.key])));

  /** What the new record's notice says about its required fields. */
  protected readonly toFillText = computed(() => {
    const name = this.baseline()?.name ?? '';
    const count = this.toFill().length;
    return count === 0
      ? 'Fill in what you know; you can save at any point.'
      : `${count === 1 ? 'One required field is' : `${NUMBERS[count] ?? count} required fields are`} empty and marked below. You can save at any point; until ${count === 1 ? 'it is' : 'they are'} filled, ${name} counts as incomplete.`;
  });
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  }

  /** The save bar's "3 errors to fix": the list at the top. */
  protected goToSummary(event: Event): void {
```

with:

```ts
  }

  /** "Go to the first required field" (a new record's notice). */
  protected goToFirstRequired(): void {
    const first = this.toFill()[0];
    const input = first && this.document.getElementById(`w-${first.field.key}`)?.querySelector<HTMLElement>('input, select, textarea, [contenteditable="true"], button');
    if (input) {
      input.focus();
    } else if (first) {
      this.jump(this.sections().find((section) => section.items.includes(first))?.key ?? IDENTITY.key);
    }
  }

  /** The save bar's "3 errors to fix": the list at the top. */
  protected goToSummary(event: Event): void {
```

In `client/src/app/records/record-page.html`, replace:

```html
            <app-icon name="check" /><span>{{ reviewedToday() ? 'Reviewed today' : 'Mark reviewed' }}</span>
          </button>
          <a class="btn btn--primary" [routerLink]="['/' + (r.kind === 'system' ? 'systems' : 'components'), r.id, 'edit']"><app-icon name="edit" />Edit</a>
        }
```

with:

```html
            <app-icon name="check" /><span>{{ reviewedToday() ? 'Reviewed today' : 'Mark reviewed' }}</span>
          </button>
          @if (r.kind === 'system' || (r.parentComponentId === null && parentSystem())) {
            <button class="btn" type="button" (click)="createDialog.open()"><app-icon name="plus" />Add component</button>
          }
          <a class="btn btn--primary" [routerLink]="['/' + (r.kind === 'system' ? 'systems' : 'components'), r.id, 'edit']"><app-icon name="edit" />Edit</a>
        }
```

In `client/src/app/records/record-page.html`, replace:

```html
    </div>
    <app-review-dialog #reviewDialog [recordId]="r.id" [name]="r.name" [cycleDays]="cycleDays()" (reviewed)="reviewed($event)" />

    @if (lookups.failed()) {
```

with:

```html
    </div>
    <app-review-dialog #reviewDialog [recordId]="r.id" [name]="r.name" [cycleDays]="cycleDays()" (reviewed)="reviewed($event)" />
    <app-create-dialog #createDialog kind="component" [system]="r.kind === 'system' ? r : (parentSystem() ?? null)" [parentId]="r.kind === 'component' ? r.id : null" />

    @if (lookups.failed()) {
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { isNotFound, loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
import { OnCall } from './on-call';
```

with:

```ts
import { isNotFound, loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { CreateDialog } from './create-dialog';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
import { OnCall } from './on-call';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
@Component({
  selector: 'app-record-page',
  imports: [AttachmentsList, ComponentsTable, Icon, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
```

with:

```ts
@Component({
  selector: 'app-record-page',
  imports: [AttachmentsList, ComponentsTable, CreateDialog, Icon, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
```

Create `client/src/app/records/template-cards.ts`:

```ts
import type { TemplateDetails } from '../api/types';

/** The sections every template has (spec 1, 4.2): they add nothing to tell templates apart. */
const CORE_SECTIONS = new Set(['overview', 'environments', 'supportContacts']);

/** The short codes of the seeded templates (their ids are fixed, spec 1, 11), as the 2b samples print them. */
const SEEDED_CODES: Readonly<Record<string, string>> = {
  '5eed0000-0000-7000-8000-000000000001': 'VND',
  '5eed0000-0000-7000-8000-000000000002': 'DEV',
  '5eed0000-0000-7000-8000-000000000003': 'IFC',
  '5eed0000-0000-7000-8000-000000000004': 'INT',
  '5eed0000-0000-7000-8000-000000000005': 'JOB',
};

/** A template as the create dialog offers it (the sample's template cards). */
export interface TemplateCard {
  readonly id: string;
  readonly name: string;
  readonly version: number;
  readonly description: string | null;
  /** "VND": a seeded template's code, or the first three letters of another's name. */
  readonly code: string;
  /** The titles of the sections it adds that the other templates on offer don't all have. */
  readonly adds: readonly string[];
  /** When it adds one section: what is in it ("repositories, build and deploy"). */
  readonly fields: string | null;
}

/**
 * The cards of the templates on offer, in the order given: what each adds compared with the others, so people can
 * tell them apart at a glance. Sections every template has (the core ones, and any every template on offer shares,
 * such as "Certificates and secrets") are left out.
 */
export function templateCards(templates: readonly TemplateDetails[]): TemplateCard[] {
  const shared = (key: string) => templates.length > 1 && templates.every((t) => t.sections.some((s) => s.key === key));
  return templates.map((template) => {
    const adds = template.sections.filter((section) => !CORE_SECTIONS.has(section.key) && !shared(section.key)).sort((a, b) => a.order - b.order);
    const only = adds.length === 1 ? adds[0]! : null;
    const fields = only
      ? template.fields
          .filter((field) => field.section === only.key)
          .sort((a, b) => a.order - b.order)
          .map((field) => field.label.charAt(0).toLowerCase() + field.label.slice(1))
          .join(', ')
      : null;
    return {
      id: template.id,
      name: template.name,
      version: template.currentVersion,
      description: template.description,
      code: SEEDED_CODES[template.id.toLowerCase()] ?? template.name.replace(/[^A-Za-z]/g, '').slice(0, 3).toUpperCase(),
      adds: adds.map((section) => section.title),
      fields: fields || null,
    };
  });
}

/** The system type a template suggests: the type whose label starts its name ("Vended System" → Vended). */
export function suggestedType(templateName: string, types: readonly { readonly code: string; readonly label: string }[]): string | null {
  const first = templateName.trim().split(/\s+/)[0]?.toLowerCase();
  return types.find((type) => type.label.toLowerCase() === first)?.code ?? null;
}
```

Create `client/src/app/shared/handover.ts`:

```ts
import { Injectable } from '@angular/core';

/**
 * What one screen tells the next about the record it opens: that the record was just created, or what a template
 * update did to it. It is kept in memory and taken once, never put in the address, the history or the browser's storage,
 * so Back, Forward and a reload don't tell it again, and the values a template update moved don't stay behind.
 */
@Injectable({ providedIn: 'root' })
export class Handover {
  private held: { readonly recordId: string; readonly key: string; readonly value: unknown } | null = null;

  /** Leaves something for the page of this record that opens next; whatever was left before goes. */
  give(recordId: string, key: string, value: unknown): void {
    this.held = { recordId: recordId.toLowerCase(), key, value };
  }

  /** Takes what was left for this record under this key; null when nothing was. */
  take<T>(recordId: string | null, key: string): T | null {
    const held = this.held;
    if (!held || recordId?.toLowerCase() !== held.recordId || held.key !== key) {
      return null;
    }

    this.held = null;
    return held.value as T;
  }
}
```

In `client/src/app/shared/templates.service.ts`, replace:

```ts
import { httpResource } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { apiBase, type TemplateSummary } from '../api/types';
```

with:

```ts
import { HttpClient, httpResource } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type TemplateSummary } from '../api/types';
```

In `client/src/app/shared/templates.service.ts`, replace:

```ts
@Injectable({ providedIn: 'root' })
export class TemplatesService {
  private readonly list = httpResource<TemplateSummary[]>(() => ({ url: `${apiBase}/templates`, params: { includeArchived: true } }));
```

with:

```ts
@Injectable({ providedIn: 'root' })
export class TemplatesService {
  private readonly http = inject(HttpClient);
  private readonly list = httpResource<TemplateSummary[]>(() => ({ url: `${apiBase}/templates`, params: { includeArchived: true } }));
```

In `client/src/app/shared/templates.service.ts`, replace:

```ts
    return id && this.list.hasValue() ? this.list.value()?.find((t) => t.id === id) : undefined;
  }
}
```

with:

```ts
    return id && this.list.hasValue() ? this.list.value()?.find((t) => t.id === id) : undefined;
  }

  /** Every template, archived ones too, read afresh (the create dialog offers the active ones of a kind). */
  load(): Promise<TemplateSummary[]> {
    return firstValueFrom(this.http.get<TemplateSummary[]>(`${apiBase}/templates`, { params: { includeArchived: true } }));
  }
}
```

In `client/src/app/systems/systems-list.html`, replace:

```html
      <p class="page-sub">Every system the department runs. Type a name, or what people call it.</p>
    </div>
  </div>

  <section class="reg sreg" aria-labelledby="reg-title">
```

with:

```html
      <p class="page-sub">Every system the department runs. Type a name, or what people call it.</p>
    </div>
    @if (canEdit()) {
      <div class="actions"><button class="btn btn--primary" type="button" (click)="create.open()"><app-icon name="plus" />New system</button></div>
    }
  </div>
  <app-create-dialog #create kind="system" />

  <section class="reg sreg" aria-labelledby="reg-title">
```

In `client/src/app/systems/systems-list.ts`, replace:

```ts
import { forkJoin, map } from 'rxjs';
import { apiBase, type SystemListItem, type SystemListPage } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK, daysFrom, daysAgo, formatDay, severityOf } from '../shared/dates';
import { FILTER_DELAY_MS, debounced } from '../shared/debounced';
```

with:

```ts
import { forkJoin, map } from 'rxjs';
import { apiBase, type SystemListItem, type SystemListPage } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService } from '../preferences/preferences.service';
import { CreateDialog } from '../records/create-dialog';
import { CLOCK, daysFrom, daysAgo, formatDay, severityOf } from '../shared/dates';
import { FILTER_DELAY_MS, debounced } from '../shared/debounced';
```

In `client/src/app/systems/systems-list.ts`, replace:

```ts
@Component({
  selector: 'app-systems-list',
  imports: [Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './systems-list.html',
```

with:

```ts
@Component({
  selector: 'app-systems-list',
  imports: [CreateDialog, Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './systems-list.html',
```

In `client/src/app/systems/systems-list.ts`, replace:

```ts
export class SystemsList {
  private readonly http = inject(HttpClient);
  private readonly lookups = inject(LookupsService);
  private readonly preferences = inject(PreferencesService);
```

with:

```ts
export class SystemsList {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly lookups = inject(LookupsService);
  private readonly preferences = inject(PreferencesService);
```

In `client/src/app/systems/systems-list.ts`, replace:

```ts
  protected readonly query = signal(inject(ActivatedRoute).snapshot.queryParamMap.get('q') ?? '');
  protected readonly type = signal('');
  protected readonly systemClass = signal<string | null>(null);
```

with:

```ts
  protected readonly query = signal(inject(ActivatedRoute).snapshot.queryParamMap.get('q') ?? '');

  /** Editors and Administrators may create systems (the API decides each request). */
  protected readonly canEdit = computed(() => {
    const roles = this.auth.user()?.roles ?? [];
    return roles.includes('Editor') || roles.includes('Administrator');
  });
  protected readonly type = signal('');
  protected readonly systemClass = signal<string | null>(null);
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  470 passed (470)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/api/types.ts \
  client/src/app/records/create-dialog.spec.ts \
  client/src/app/records/create-dialog.ts \
  client/src/app/records/edit/edit-page.html \
  client/src/app/records/edit/edit-page.spec.ts \
  client/src/app/records/edit/edit-page.ts \
  client/src/app/records/record-page.html \
  client/src/app/records/record-page.spec.ts \
  client/src/app/records/record-page.ts \
  client/src/app/records/template-cards.ts \
  client/src/app/shared/handover.spec.ts \
  client/src/app/shared/handover.ts \
  client/src/app/shared/templates.service.ts \
  client/src/app/systems/systems-list.html \
  client/src/app/systems/systems-list.spec.ts \
  client/src/app/systems/systems-list.ts
git commit -m "feat(client): New system and Add component: the create dialog, then the edit page marks the new record's required fields

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: Add a field to this record

The approved type dialog and a second step for the field (Decision 10). The edit page gets the sample's "Add field to this record" button, sections know their order, and a field added on the page can be taken off again. Selects beside full-height inputs get the inputs' height (`select--lg`).

**Files:**
- Create: `client/src/app/records/edit/add-field-dialog.ts`, `client/src/app/records/edit/new-field.ts`
- Modify: `client/src/app/api/types.ts`, `client/src/app/fields/editors/record-link.ts`, `client/src/app/records/edit/edit-model.ts`, `client/src/app/records/edit/edit-page.html`, `client/src/app/records/edit/edit-page.ts`, `client/src/app/records/edit/edit-section.ts`, `client/src/styles/edit.css`
- Test: `client/src/app/records/edit/edit-page.spec.ts`, `client/src/app/records/edit/new-field.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/records/edit/edit-page.spec.ts`, replace:

```ts
  });

  describe('unsaved changes', () => {
    async function changed(): Promise<HTMLElement> {
```

with:

```ts
  });

  describe('adding a field to this record', () => {
    const fieldTypes = [
      { key: 'text', displayName: 'Text', description: 'Plain text, on one line or several.', isSensitive: false, isScalar: true, settingsSchema: {} },
      { key: 'list', displayName: 'List', description: 'A repeating list of one kind of value.', isSensitive: false, isScalar: false, settingsSchema: {} },
      { key: 'hologram', displayName: 'Hologram', description: 'Not known here.', isSensitive: false, isScalar: false, settingsSchema: {} },
    ];

    it('asks for a type, then its label and section, and adds the field empty to the record', async () => {
      const page = await openEditPage(harness, harborHr());
      button(page, 'Add field to this record').click();
      (await vi.waitFor(() => http.expectOne('/api/v1/field-types'))).flush(fieldTypes);
      await harness.fixture.whenStable();
      const dialog = page.querySelector('app-add-field-dialog dialog')!;

      expect(words(dialog.querySelector('#af-lede'))).toBe('The field is added to Harbor HR only. To add it to every Vended System, edit the template instead.');
      expect([...dialog.querySelectorAll('.type')].map((tile) => words(tile))).toEqual(['TXT Text Plain text, on one line or several.', 'LIST List A repeating list of one kind of value.']);

      (dialog.querySelector('.type') as HTMLButtonElement).click();
      await harness.fixture.whenStable();
      expect([...dialog.querySelectorAll<HTMLOptionElement>('#af-section option')].map((o) => o.textContent?.trim())).toEqual([
        'Overview', 'Environments', 'Support contacts', 'Vendor', 'License and contract', 'Certificates and secrets', 'Operations', 'A new section…',
      ]);
      button(dialog as HTMLElement, 'Add field').click();
      await harness.fixture.whenStable();
      expect(words(dialog.querySelector('.ferror'))).toBe('Enter a label.');

      typeInto(dialog.querySelector('#af-label')!, 'Disaster recovery site');
      const section = dialog.querySelector<HTMLSelectElement>('#af-section')!;
      section.value = '';
      section.dispatchEvent(new Event('input'));
      await harness.fixture.whenStable();
      typeInto(dialog.querySelector('#af-section-title')!, 'Continuity');
      button(dialog as HTMLElement, 'Add field').click();
      await harness.fixture.whenStable();

      expect(dialog.hasAttribute('open')).toBe(false);
      expect(words(page.querySelector('#es-continuity .fset__head'))).toBe(
        '09 Continuity This record only Edited Not part of the Vended System template. Other records don’t get these fields.',
      );
      await vi.waitFor(() => expect(document.activeElement).toBe(page.querySelector('#w-disasterRecoverySite input')));
      expect(words(page.querySelector('.edit-head__meta'))).toBe('Template: Vended System (v1) · 2 fields added to this record');
      expect(words(page.querySelector('.savebar__status'))).toContain('1 unsaved change');

      button(page, 'Remove “Disaster recovery site”').click();
      await harness.fixture.whenStable();
      expect(page.querySelector('#es-continuity')).toBeNull();
      expect(words(page.querySelector('.savebar__status'))).toContain('No unsaved changes');
    });
  });

  describe('unsaved changes', () => {
    async function changed(): Promise<HTMLElement> {
```

Create `client/src/app/records/edit/new-field.spec.ts`:

```ts
import { keyFor, newFieldDefinition } from './new-field';

describe('a new record-only field', () => {
  it('gets a key made from its label, unique on the record', () => {
    expect(keyFor('Maintenance window', new Set())).toBe('maintenanceWindow');
    expect(keyFor('  RTO (hours)', new Set())).toBe('rtoHours');
    expect(keyFor('2nd site', new Set())).toBe('ndSite');
    expect(keyFor('Café hours', new Set())).toBe('cafeHours');
    expect(keyFor('***', new Set())).toBe('field');
    expect(keyFor('Notes', new Set(['notes', 'notes2']))).toBe('notes3');
    expect(keyFor('x'.repeat(80), new Set())).toHaveLength(64);
  });

  it('goes last in an existing section, or in a new section last on the page', () => {
    const existing = {
      fieldKeys: new Set(['vendorName', 'notes']),
      sectionKeys: new Set(['vendor', 'operations', 'networks']),
      sections: [
        { key: 'vendor', order: 40, fieldOrders: [10, 20] },
        { key: 'operations', order: 90, fieldOrders: [10] },
      ],
    };

    expect(newFieldDefinition({ type: 'text', label: 'Notes', help: ' ', section: 'vendor', sectionTitle: '', itemType: '', columns: [] }, existing)).toEqual({
      field: { key: 'notes2', section: 'vendor', label: 'Notes', type: 'text', settings: null, help: null, required: false, order: 30, pinned: false },
      section: null,
    });

    expect(
      newFieldDefinition(
        { type: 'table', label: 'Firewall rules', help: 'Open ports.', section: '', sectionTitle: ' Network ', itemType: '', columns: [{ label: 'Port', type: 'number' }, { label: 'Port', type: 'text' }, { label: 'Id', type: 'text' }] },
        existing,
      ),
    ).toEqual({
      field: {
        key: 'firewallRules', section: 'network', label: 'Firewall rules', type: 'table', help: 'Open ports.', required: false, order: 10, pinned: false,
        settings: { columns: [{ key: 'port', label: 'Port', type: 'number' }, { key: 'port2', label: 'Port', type: 'text' }, { key: 'id2', label: 'Id', type: 'text' }] },
      },
      section: { key: 'network', title: 'Network', order: 100 },
    });

    // A section of the record's own that the page doesn't show (it has no fields) still has its key.
    expect(newFieldDefinition({ type: 'text', label: 'Peer', help: '', section: '', sectionTitle: 'Networks', itemType: '', columns: [] }, existing).section?.key).toBe('networks2');

    expect(newFieldDefinition({ type: 'list', label: 'Repositories', help: '', section: 'vendor', sectionTitle: '', itemType: 'url', columns: [] }, existing).field.settings).toEqual({ itemType: 'url' });
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/edit/edit-page.spec.ts --include src/app/records/edit/new-field.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./new-field"
```

- [ ] **Step 3: Implement**

In `client/src/app/api/types.ts`, replace:

```ts
export type TemplateDetails = Schemas['TemplateResponse'];
export type TemplateVersion = Schemas['TemplateVersionResponse'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
```

with:

```ts
export type TemplateDetails = Schemas['TemplateResponse'];
export type TemplateVersion = Schemas['TemplateVersionResponse'];
export type FieldTypeSummary = Schemas['FieldTypeSummary'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
```

In `client/src/app/fields/editors/record-link.ts`, replace:

```ts
        <div class="field">
          <label [class]="ariaLabel() ? 'sr-only' : 'help'" [for]="id + '-record'">{{ labels.recordId }}</label>
          <span class="select select--block">
            <select [id]="id + '-record'" [formField]="recordId()" [attr.aria-invalid]="recordErrors().length > 0 || null" [attr.aria-describedby]="recordErrors().length > 0 ? id + '-record-err' : null">
              <option value="">Choose a system</option>
```

with:

```ts
        <div class="field">
          <label [class]="ariaLabel() ? 'sr-only' : 'help'" [for]="id + '-record'">{{ labels.recordId }}</label>
          <span class="select select--block select--lg">
            <select [id]="id + '-record'" [formField]="recordId()" [attr.aria-invalid]="recordErrors().length > 0 || null" [attr.aria-describedby]="recordErrors().length > 0 ? id + '-record-err' : null">
              <option value="">Choose a system</option>
```

In `client/src/app/fields/editors/record-link.ts`, replace:

```ts
        <div class="field">
          <label [class]="ariaLabel() ? 'sr-only' : 'help'" [for]="id + '-type'">{{ labels.linkType }}</label>
          <span class="select select--block">
            <select [id]="id + '-type'" [formField]="linkType()" [attr.aria-invalid]="typeErrors().length > 0 || null" [attr.aria-describedby]="typeErrors().length > 0 ? id + '-type-err' : null">
              <option value="">No link type</option>
```

with:

```ts
        <div class="field">
          <label [class]="ariaLabel() ? 'sr-only' : 'help'" [for]="id + '-type'">{{ labels.linkType }}</label>
          <span class="select select--block select--lg">
            <select [id]="id + '-type'" [formField]="linkType()" [attr.aria-invalid]="typeErrors().length > 0 || null" [attr.aria-describedby]="typeErrors().length > 0 ? id + '-type-err' : null">
              <option value="">No link type</option>
```

Create `client/src/app/records/edit/add-field-dialog.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, PendingTasks, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { type FieldTree, FormField, applyEach, form, required } from '@angular/forms/signals';
import { firstValueFrom } from 'rxjs';
import { apiBase, type FieldTypeSummary } from '../../api/types';
import { FieldErrorsView, messagesOf } from '../../fields/editors/editor-base';
import { FIELD_TYPE_REGISTRY, isKnownType } from '../../fields/field-type';
import { Icon } from '../../shared/icon';
import type { EditSection, FieldDefinition, SectionDefinition } from './edit-model';
import { type NewField, newFieldDefinition } from './new-field';

/** The order and codes of the type tiles (Direction A's dialog); a type added later goes last, with its first letters. */
const TILES: readonly (readonly [string, string])[] = [
  ['text', 'TXT'], ['richText', 'RTF'], ['number', 'NUM'], ['date', 'DATE'], ['checkbox', 'Y/N'], ['url', 'URL'],
  ['ipAddress', 'IP'], ['hostName', 'HOST'], ['contact', 'CON'], ['server', 'SRV'], ['secret', 'SEC'], ['certificate', 'CERT'],
  ['attachment', 'FILE'], ['list', 'LIST'], ['table', 'TBL'], ['recordLink', 'LINK'], ['externalReference', 'REF'],
];

interface AddDraft {
  type: string;
  label: string;
  help: string;
  section: string;
  sectionTitle: string;
  itemType: string;
  columns: { label: string; type: string }[];
}

const BLANK: AddDraft = { type: '', label: '', help: '', section: '', sectionTitle: '', itemType: '', columns: [] };

/** What the dialog adds to the record's draft: the field, and the section it asked for. */
export interface AddedField {
  readonly field: FieldDefinition;
  readonly section: SectionDefinition | null;
}

/**
 * "Add field to this record" (spec 2, section 3; the approved dialog of Direction A's edit screen): first the type, as
 * tiles, then its label, section (one of the record's, or a new one), help text, and what a list holds or a table's
 * columns. The field is added to this record only; it is saved with the record.
 */
@Component({
  selector: 'app-add-field-dialog',
  imports: [FieldErrorsView, FormField, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--lg" #dialog aria-labelledby="af-title" (close)="closed()">
      <form novalidate (submit)="add($event)">
        <div class="modal__head">
          <h2 id="af-title">Add field to this record</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (!chosen()) {
            <p class="help" id="af-lede">The field is added to {{ name() }} only. To add it to every {{ templateName() }}, edit the template instead.</p>
            @if (failed()) {
              <p class="dlg-err" role="alert"><app-icon name="alert" /><span>The field types didn’t load. <button class="linkbtn" type="button" (click)="retry()">Try again</button></span></p>
            }
            <div class="types">
              @for (tile of tiles(); track tile.key) {
                <button class="type" type="button" (click)="choose(tile.key)">
                  <span class="type__code" aria-hidden="true">{{ tile.code }}</span>
                  <span><span class="type__name">{{ tile.name }}</span><span class="type__desc">{{ tile.description }}</span></span>
                </button>
              }
            </div>
          } @else {
            @let type = chosen()!;
            <div class="chosen-type">
              <span class="type__code" aria-hidden="true">{{ type.code }}</span>
              <p><strong>{{ type.name }}</strong> · added to {{ name() }} only</p>
            </div>
            <div class="fgrid">
              <div class="field">
                <label class="flabel" for="af-label">Label <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
                <input class="input" id="af-label" [formField]="form.label" autocomplete="off" [attr.aria-invalid]="shown(form.label).length > 0 || null" [attr.aria-describedby]="shown(form.label).length > 0 ? 'af-label-err' : null" />
                <app-field-errors for="af-label-err" [errors]="shown(form.label)" />
              </div>
              <div class="field">
                <label class="flabel" for="af-section">Section</label>
                <span class="select select--block select--lg">
                  <select id="af-section" [formField]="form.section">
                    @for (section of sections(); track section.key) {
                      <option [value]="section.key">{{ section.title }}</option>
                    }
                    <option value="">A new section…</option>
                  </select>
                  <app-icon name="down" size="xs" />
                </span>
              </div>
              @if (model().section === '') {
                <div class="field span-2">
                  <label class="flabel" for="af-section-title">New section’s title <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
                  <input class="input" id="af-section-title" [formField]="form.sectionTitle" autocomplete="off" [attr.aria-invalid]="shown(form.sectionTitle).length > 0 || null" [attr.aria-describedby]="shown(form.sectionTitle).length > 0 ? 'af-section-title-err' : null" />
                  <app-field-errors for="af-section-title-err" [errors]="shown(form.sectionTitle)" />
                </div>
              }
              @if (type.key === 'list') {
                <div class="field span-2">
                  <label class="flabel" for="af-item">Each item is <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
                  <span class="select select--block select--lg">
                    <select id="af-item" [formField]="form.itemType" [attr.aria-invalid]="shown(form.itemType).length > 0 || null" [attr.aria-describedby]="shown(form.itemType).length > 0 ? 'af-item-err' : null">
                      <option value="">Choose a type</option>
                      @for (item of itemTypes(); track item.key) {
                        <option [value]="item.key">{{ item.displayName }}</option>
                      }
                    </select>
                    <app-icon name="down" size="xs" />
                  </span>
                  <app-field-errors for="af-item-err" [errors]="shown(form.itemType)" />
                </div>
              }
              @if (type.key === 'table') {
                <fieldset class="field span-2">
                  <legend class="flabel">Columns <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
                  <ol class="cols">
                    @for (column of model().columns; track $index; let i = $index) {
                      <li>
                        <div class="field">
                          <input class="input" [formField]="form.columns[i]!.label" [attr.aria-label]="'Column ' + (i + 1) + ', label'" autocomplete="off" [attr.aria-invalid]="shown(form.columns[i]!.label).length > 0 || null" />
                          <app-field-errors [for]="'af-col-' + i + '-err'" [errors]="shown(form.columns[i]!.label)" />
                        </div>
                        <span class="select select--block select--lg">
                          <select [formField]="form.columns[i]!.type" [attr.aria-label]="'Column ' + (i + 1) + ', type'">
                            @for (scalar of columnTypes(); track scalar.key) {
                              <option [value]="scalar.key">{{ scalar.displayName }}</option>
                            }
                          </select>
                          <app-icon name="down" size="xs" />
                        </span>
                        <button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="'Remove column ' + (i + 1)" (click)="removeColumn(i)"><app-icon name="x" /></button>
                      </li>
                    }
                  </ol>
                  @if (attempted() && model().columns.length === 0) {
                    <p class="ferror"><app-icon name="alert" size="xs" /><span>Add at least one column.</span></p>
                  }
                  <div><button class="btn btn--sm" type="button" (click)="addColumn()"><app-icon name="plus" size="xs" />Add column</button></div>
                </fieldset>
              }
              <div class="field span-2">
                <label class="flabel" for="af-help">Help text<small>Optional</small></label>
                <input class="input" id="af-help" [formField]="form.help" autocomplete="off" aria-describedby="af-help-help" />
                <p class="help" id="af-help-help">Shown under the field, on the edit page.</p>
              </div>
            </div>
          }
        </div>
        <div class="modal__foot">
          @if (chosen()) {
            <button class="btn" type="button" (click)="back()"><app-icon name="chevl" />Other type</button>
          }
          <button class="btn" type="button" (click)="close()">Cancel</button>
          @if (chosen()) {
            <button class="btn btn--primary" type="submit"><app-icon name="plus" />Add field</button>
          }
        </div>
      </form>
    </dialog>
  `,
})
export class AddFieldDialog {
  private readonly http = inject(HttpClient);
  private readonly registry = inject(FIELD_TYPE_REGISTRY);
  private readonly injector = inject(Injector);
  private readonly pending = inject(PendingTasks);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** The record's name and template, for the dialog's words. */
  readonly name = input.required<string>();
  readonly templateName = input.required<string>();

  /** The record's sections now, and every field and section key it has (a new key must differ from them all). */
  readonly sections = input.required<readonly EditSection[]>();
  readonly fieldKeys = input.required<ReadonlySet<string>>();
  readonly sectionKeys = input.required<ReadonlySet<string>>();

  readonly added = output<AddedField>();

  private readonly types = signal<readonly FieldTypeSummary[]>([]);
  protected readonly failed = signal(false);
  protected readonly attempted = signal(false);
  protected readonly model = signal<AddDraft>({ ...BLANK });

  protected readonly form = form(this.model, (draft) => {
    required(draft.label, { message: 'Enter a label.' });
    required(draft.sectionTitle, { message: 'Enter a title for the new section.', when: ({ valueOf }) => valueOf(draft.section) === '' });
    required(draft.itemType, { message: 'Choose what each item is.', when: ({ valueOf }) => valueOf(draft.type) === 'list' });
    applyEach(draft.columns, (column) => required(column.label, { message: 'Enter a column label.' }));
  });

  /** The types this version can edit, as tiles in Direction A's order. */
  protected readonly tiles = computed(() =>
    this.types()
      .filter((type) => isKnownType(this.registry, type.key))
      .map((type) => {
        const tile = TILES.findIndex(([key]) => key === type.key);
        return { key: type.key, name: type.displayName, description: type.description, code: tile >= 0 ? TILES[tile]![1] : type.key.slice(0, 4).toUpperCase(), rank: tile >= 0 ? tile : TILES.length };
      })
      .sort((a, b) => a.rank - b.rank),
  );

  protected readonly chosen = computed(() => this.tiles().find((tile) => tile.key === this.model().type));
  protected readonly itemTypes = computed(() => this.types().filter((t) => isKnownType(this.registry, t.key) && t.key !== 'list' && t.key !== 'table'));
  protected readonly columnTypes = computed(() => this.types().filter((t) => isKnownType(this.registry, t.key) && t.isScalar));

  open(): void {
    this.model.set({ ...BLANK, section: this.sections().at(-1)?.key ?? '' });
    this.attempted.set(false);
    this.dialog().nativeElement.showModal();
    if (this.types().length === 0) {
      this.retry();
    } else {
      this.focusLater('.type');
    }
  }

  protected retry(): void {
    void this.pending.run(async () => {
      this.failed.set(false);
      try {
        this.types.set(await firstValueFrom(this.http.get<FieldTypeSummary[]>(`${apiBase}/field-types`)));
        this.focusLater('.type');
      } catch {
        this.failed.set(true);
      }
    });
  }

  protected choose(type: string): void {
    this.model.update((draft) => ({ ...draft, type, columns: type === 'table' ? [{ label: '', type: 'text' }] : [] }));
    this.focusLater('#af-label');
  }

  protected back(): void {
    this.model.update((draft) => ({ ...draft, type: '' }));
    this.attempted.set(false);
    this.focusLater('.type');
  }

  protected addColumn(): void {
    this.model.update((draft) => ({ ...draft, columns: [...draft.columns, { label: '', type: 'text' }] }));
    this.focusLater('.cols li:last-child input');
  }

  protected removeColumn(index: number): void {
    this.model.update((draft) => ({ ...draft, columns: draft.columns.filter((_, i) => i !== index) }));
  }

  protected shown(node: FieldTree<string>): string[] {
    return this.attempted() ? messagesOf(node as unknown as FieldTree<unknown>) : [];
  }

  protected add(event: Event): void {
    event.preventDefault();
    this.attempted.set(true);
    const draft = this.model();
    if (this.form().invalid() || (draft.type === 'table' && draft.columns.length === 0)) {
      this.form().errorSummary()[0]?.fieldTree().focusBoundControl();
      return;
    }

    const request: NewField = draft;
    this.added.emit(
      newFieldDefinition(request, {
        fieldKeys: this.fieldKeys(),
        sectionKeys: this.sectionKeys(),
        sections: this.sections().map((section) => ({ key: section.key, order: section.order, fieldOrders: section.items.map((item) => item.field.order) })),
      }),
    );
    this.close();
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.model.set({ ...BLANK });
  }

  private focusLater(selector: string): void {
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
```

In `client/src/app/records/edit/edit-model.ts`, replace:

```ts
  readonly key: string;
  readonly title: string;
  readonly local: boolean;
  readonly items: readonly EditItem[];
```

with:

```ts
  readonly key: string;
  readonly title: string;
  readonly order: number;
  readonly local: boolean;
  readonly items: readonly EditItem[];
```

In `client/src/app/records/edit/edit-model.ts`, replace:

```ts
        key: section.key,
        title: section.title,
        local: section.local,
        items: own.map((field) => ({
```

with:

```ts
        key: section.key,
        title: section.title,
        order: section.order,
        local: section.local,
        items: own.map((field) => ({
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
          @for (section of sections(); track section.key; let i = $index) {
            <app-edit-section [section]="section" [number]="number(i)" [values]="form.values" [marks]="marks()" [status]="status(section.key)" [templateName]="r.templateName" />
          }

          <div class="savebar" role="region" aria-label="Save">
            <div class="savebar__status">
```

with:

```html
          @for (section of sections(); track section.key; let i = $index) {
            <app-edit-section
              [section]="section"
              [number]="number(i)"
              [values]="form.values"
              [marks]="marks()"
              [status]="status(section.key)"
              [templateName]="r.templateName"
              [removable]="removable()"
              (removed)="removeField($event)"
            />
          }

          <button class="addfield" type="button" (click)="addField.open()"><app-icon name="plus" />Add field to this record</button>

          <div class="savebar" role="region" aria-label="Save">
            <div class="savebar__status">
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
      </div>
      <app-leave-dialog [name]="r.name" [changes]="changes()" />
    }
  </section>
```

with:

```html
      </div>
      <app-leave-dialog [name]="r.name" [changes]="changes()" />
      <app-add-field-dialog #addField [name]="r.name" [templateName]="r.templateName" [sections]="sections()" [fieldKeys]="fieldKeys()" [sectionKeys]="sectionKeys()" (added)="fieldAdded($event)" />
    }
  </section>
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
import { UnsavedChanges, type UnsavedWork } from '../../shared/unsaved-changes';
import { type RecordKind, RecordsService } from '../records.service';
import { COLUMNS, type Change, IDENTITY, type RecordDraft, changesOf, editSections, recordDraft, updateRequest } from './edit-model';
import { EditOutline, type OutlineEntry, type SectionStatus } from './edit-outline';
import { EditSectionView } from './edit-section';
```

with:

```ts
import { UnsavedChanges, type UnsavedWork } from '../../shared/unsaved-changes';
import { type RecordKind, RecordsService } from '../records.service';
import { AddFieldDialog, type AddedField } from './add-field-dialog';
import { COLUMNS, type Change, IDENTITY, type RecordDraft, changesOf, editSections, emptyValue, recordDraft, updateRequest } from './edit-model';
import { EditOutline, type OutlineEntry, type SectionStatus } from './edit-outline';
import { EditSectionView } from './edit-section';
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
@Component({
  selector: 'app-edit-page',
  imports: [EditOutline, EditSectionView, Icon, IdentitySection, LeaveDialog, RouterLink],
  providers: [
    provideFieldTypes(),
```

with:

```ts
@Component({
  selector: 'app-edit-page',
  imports: [AddFieldDialog, EditOutline, EditSectionView, Icon, IdentitySection, LeaveDialog, RouterLink],
  providers: [
    provideFieldTypes(),
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  }

  /** "Go to the first required field" (a new record's notice). */
  protected goToFirstRequired(): void {
```

with:

```ts
  }

  /** Every field key the record has: a field added here needs a key of its own. */
  protected readonly fieldKeys = computed(() => {
    const record = this.baseline();
    return new Set([...(record?.layout.flatMap((s) => s.fields.map((f) => f.key)) ?? []), ...this.draft().extraFields.map((f) => f.key), ...Object.keys(this.draft().values)]);
  });

  /** Every section key the record has, its own sections with no fields included. */
  protected readonly sectionKeys = computed(() => new Set([...(this.baseline()?.layout.map((s) => s.key) ?? []), ...this.draft().extraSections.map((s) => s.key)]));

  /** Fields added on this page, which can be taken off again before saving. */
  protected readonly removable = computed(() => {
    const saved = new Set(this.baseline()?.extraFields.map((field) => field.key) ?? []);
    return (key: string) => !saved.has(key) && this.draft().extraFields.some((field) => field.key === key);
  });

  /** "Add field to this record" added a field (and maybe its section): it joins the draft, empty, and takes focus. */
  protected fieldAdded(added: AddedField): void {
    this.draft.update((draft) => ({
      ...draft,
      extraSections: added.section ? [...draft.extraSections, added.section] : draft.extraSections,
      extraFields: [...draft.extraFields, added.field],
      values: { ...draft.values, [added.field.key]: emptyValue(added.field, this.types) },
    }));
    this.focusSoon(`#w-${added.field.key} app-field-editor :is(input, select, textarea, [contenteditable="true"], button)`);
  }

  /** Takes off a field added on this page, and its section when that was added with it and is now empty. */
  protected removeField(key: string): void {
    const savedSections = new Set(this.baseline()?.extraSections.map((section) => section.key) ?? []);
    this.draft.update((draft) => {
      const field = draft.extraFields.find((f) => f.key === key);
      const extraFields = draft.extraFields.filter((f) => f.key !== key);
      const values = { ...draft.values };
      delete values[key];
      const extraSections = draft.extraSections.filter(
        (section) => savedSections.has(section.key) || section.key !== field?.section || extraFields.some((f) => f.section === section.key),
      );
      return { ...draft, extraFields, extraSections, values };
    });
    this.focusLater('.addfield');
  }

  /** "Go to the first required field" (a new record's notice). */
  protected goToFirstRequired(): void {
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
```

with:

```ts
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }

  /** Puts focus on an element once it is on the page (a new field's editor loads first). */
  private focusSoon(selector: string): void {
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

In `client/src/app/records/edit/edit-section.ts`, replace:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { FieldEditor } from '../../fields/field-editor';
```

with:

```ts
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { FieldEditor } from '../../fields/field-editor';
```

In `client/src/app/records/edit/edit-section.ts`, replace:

```ts
@Component({
  selector: 'app-edit-section',
  imports: [FieldEditor, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
```

with:

```ts
@Component({
  selector: 'app-edit-section',
  imports: [FieldEditor, Icon, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
```

In `client/src/app/records/edit/edit-section.ts`, replace:

```ts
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
```

with:

```ts
            <div class="fgrid">
              @for (item of group.items; track item.field.key) {
                <div class="field" [id]="'w-' + item.field.key" [class.span-2]="item.layout !== 'inline'">
                  <app-field-editor [field]="item.field" [control]="control(item)" [marks]="marks()(item.field.key)" />
                  <ng-container *ngTemplateOutlet="remove; context: { $implicit: item }" />
                </div>
              }
            </div>
          } @else {
            <div class="field" [id]="'w-' + group.item.field.key">
              <app-field-editor [field]="group.item.field" [control]="control(group.item)" [marks]="marks()(group.item.field.key)" />
              <ng-container *ngTemplateOutlet="remove; context: { $implicit: group.item }" />
            </div>
          }
        }
      </div>
    </section>

    <ng-template #remove let-item>
      @if (removable()(item.field.key)) {
        <button class="linkbtn field-remove" type="button" (click)="removed.emit(item.field.key)">Remove “{{ item.field.label }}”</button>
      }
    </ng-template>
  `,
})
```

In `client/src/app/records/edit/edit-section.ts`, replace:

```ts
  readonly templateName = input.required<string>();

  /** The section's one field, when it is a block alone in the section (servers, contacts). */
  protected readonly alone = computed(() => {
```

with:

```ts
  readonly templateName = input.required<string>();

  /** Whether a field was added on this page (it can be taken off again before saving). */
  readonly removable = input<(key: string) => boolean>(() => false);

  /** A field added on this page is taken off again. */
  readonly removed = output<string>();

  /** The section's one field, when it is a block alone in the section (servers, contacts). */
  protected readonly alone = computed(() => {
```

Create `client/src/app/records/edit/new-field.ts`:

```ts
import type { FieldDefinition, SectionDefinition } from './edit-model';

/** The longest key the API accepts (spec 1, 4.4: `^[a-z][A-Za-z0-9]{0,63}$`). */
const KEY_MAX = 64;

/**
 * A key made from a label, as the API wants keys: "Maintenance window" → "maintenanceWindow"; a label with no letters
 * or digits gives "field". Taken keys get a number: "maintenanceWindow2".
 */
export function keyFor(label: string, taken: ReadonlySet<string>, fallback = 'field'): string {
  const words = label
    .normalize('NFKD')
    .replace(/[^A-Za-z0-9]+/g, ' ')
    .trim()
    .split(' ')
    .filter((word) => word.length > 0);
  let base = words.map((word, i) => (i === 0 ? word.toLowerCase() : word.charAt(0).toUpperCase() + word.slice(1).toLowerCase())).join('');
  base = base.replace(/^[^a-z]+/, '');
  if (!base) {
    base = fallback;
  }

  base = base.slice(0, KEY_MAX);
  let key = base;
  for (let n = 2; taken.has(key); n++) {
    key = `${base.slice(0, KEY_MAX - String(n).length)}${n}`;
  }

  return key;
}

/** What "Add field to this record" asks for. */
export interface NewField {
  readonly type: string;
  readonly label: string;
  readonly help: string;
  /** An existing section's key, or '' for a new section titled `sectionTitle`. */
  readonly section: string;
  readonly sectionTitle: string;
  /** A list's item type. */
  readonly itemType: string;
  /** A table's columns. */
  readonly columns: readonly { readonly label: string; readonly type: string }[];
}

/**
 * The record-only field (and section, when a new one was asked for) that "Add field to this record" adds: keys made
 * from the labels and unique on the record, the field last in its section, a new section last on the page.
 */
export function newFieldDefinition(
  input: NewField,
  existing: {
    readonly fieldKeys: ReadonlySet<string>;
    /** Every section key the record has, the ones the page doesn't show (with no fields) included. */
    readonly sectionKeys: ReadonlySet<string>;
    readonly sections: readonly { readonly key: string; readonly order: number; readonly fieldOrders: readonly number[] }[];
  },
): { readonly field: FieldDefinition; readonly section: SectionDefinition | null } {
  let section: SectionDefinition | null = null;
  let sectionKey = input.section;
  let order = 10;
  if (!sectionKey) {
    sectionKey = keyFor(input.sectionTitle, new Set([...existing.sectionKeys, ...existing.sections.map((s) => s.key)]), 'section');
    section = { key: sectionKey, title: input.sectionTitle.trim(), order: Math.max(0, ...existing.sections.map((s) => s.order)) + 10 };
  } else {
    order = Math.max(0, ...(existing.sections.find((s) => s.key === sectionKey)?.fieldOrders ?? [])) + 10;
  }

  const settings =
    input.type === 'list'
      ? { itemType: input.itemType }
      : input.type === 'table'
        ? {
            columns: input.columns.reduce<{ key: string; label: string; type: string }[]>(
              (columns, column) => [...columns, { key: keyFor(column.label, new Set([...columns.map((c) => c.key), 'id']), 'column'), label: column.label.trim(), type: column.type }],
              [],
            ),
          }
        : null;
  return {
    field: {
      key: keyFor(input.label, existing.fieldKeys),
      section: sectionKey,
      label: input.label.trim(),
      type: input.type,
      settings,
      help: input.help.trim() || null,
      required: false,
      order,
      pinned: false,
    },
    section,
  };
}
```

In `client/src/styles/edit.css`, replace:

```css
  .rtx__btn[aria-pressed="true"] { forced-color-adjust: none; background: Highlight; color: HighlightText; }
}
```

with:

```css
  .rtx__btn[aria-pressed="true"] { forced-color-adjust: none; background: Highlight; color: HighlightText; }
}

/* "Add field to this record", from Direction A's type dialog (docs/design-samples/direction-a-nameplate.html#edit) */
.types { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--s-2); }
.type { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-3); align-items: start; padding: var(--s-3); text-align: left; border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-ink); }
.type:hover { border-color: var(--c-link); background: var(--c-link-soft); }
.type__code { display: grid; place-items: center; width: calc(var(--cls-md) + var(--s-2)); height: var(--cls-md); background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1); font: 700 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); }
.type__name { display: block; font-weight: 600; font-size: var(--fs-md); }
.type__desc { display: block; font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.4; margin-top: var(--s-0); }
.chosen-type { display: flex; align-items: center; gap: var(--s-3); }
.cols { display: flex; flex-direction: column; gap: var(--s-2); }
.cols li { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 12rem) auto; gap: var(--s-2); align-items: start; }
.field-remove { align-self: flex-start; }
@media (max-width: 1100px) {
  .types { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
@media (max-width: 900px) {
  .types { grid-template-columns: minmax(0, 1fr); }
  .cols li { grid-template-columns: minmax(0, 1fr) auto; }
  .cols li .select { grid-column: 1; }
}
@media (forced-colors: active) {
  .type__code { border: var(--line) solid; }
}
/* A select beside the full-height inputs of a form (the add-field dialog, a link to a system) */
.select--lg select { height: var(--control-h-lg); font-size: var(--fs-base); }
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  473 passed (473)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/api/types.ts \
  client/src/app/fields/editors/record-link.ts \
  client/src/app/records/edit/add-field-dialog.ts \
  client/src/app/records/edit/edit-model.ts \
  client/src/app/records/edit/edit-page.html \
  client/src/app/records/edit/edit-page.spec.ts \
  client/src/app/records/edit/edit-page.ts \
  client/src/app/records/edit/edit-section.ts \
  client/src/app/records/edit/new-field.spec.ts \
  client/src/app/records/edit/new-field.ts \
  client/src/styles/edit.css
git commit -m "feat(client): add a field to this record: its type, label, section and help text, and lists' items and tables' columns

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: Conflicts: someone else's changes beside yours

The conflict notice and the review of their changes (Decision 11).

**Files:**
- Create: `client/src/app/records/edit/conflict-review.ts`, `client/src/app/records/edit/conflict.ts`, `client/src/app/records/edit/summaries.ts`
- Modify: `client/src/app/records/edit/edit-page.html`, `client/src/app/records/edit/edit-page.ts`
- Test: `client/src/app/records/edit/conflict.spec.ts`, `client/src/app/records/edit/edit-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/records/edit/conflict.spec.ts`:

```ts
import { FIELD_TYPES } from '../../fields/field-types';
import { harbor } from '../testing';
import { differences, merge } from './conflict';
import { type RecordDraft, editSections, recordDraft } from './edit-model';
import { summaryLines, wordDiff } from './summaries';

const field = (type: string, settings: Record<string, unknown> | null = null) => ({ key: 'f', label: 'F', type, settings });

describe('summaries of values', () => {
  it('put each type in a few plain lines', () => {
    expect(summaryLines(field('text'), '  ', FIELD_TYPES)).toEqual([]);
    expect(summaryLines(field('date'), '2027-06-30', FIELD_TYPES)).toEqual(['Jun 30, 2027']);
    expect(summaryLines(field('checkbox'), false, FIELD_TYPES)).toEqual(['No']);
    expect(summaryLines(field('richText'), '<p>One  two.</p><ul><li><p>Three</p></li></ul>', FIELD_TYPES)).toEqual(['One two.', 'Three']);
    expect(summaryLines(field('url'), { id: 'u', url: 'https://x.example', label: 'Portal' }, FIELD_TYPES)).toEqual(['Portal (https://x.example)']);
    expect(summaryLines(field('list', { itemType: 'contact' }), [{ id: 'c', name: 'Dana Whitfield', role: 'System owner', phone: 'x4412' }, { id: 'd', name: '' }], FIELD_TYPES)).toEqual([
      'Dana Whitfield · System owner · x4412',
    ]);
    expect(summaryLines(field('table', { columns: [{ key: 'p', label: 'Port', type: 'number' }, { key: 'h', label: 'Host', type: 'hostName' }] }), [{ id: 'r', p: 443 }], FIELD_TYPES)).toEqual(['443 · —']);
    expect(summaryLines(field('hologram'), { a: 1 }, FIELD_TYPES)).toEqual(['{"a":1}']);
  });

  it('mark the words one side has that the other doesn’t', () => {
    expect(wordDiff('Sundays 02:00–06:00 Central (vendor-managed, extended through December)', 'Sundays 01:00–05:00 Central (vendor-managed)')).toEqual([
      { text: 'Sundays ', changed: false },
      { text: '02', changed: true },
      { text: ':00–', changed: false },
      { text: '06', changed: true },
      { text: ':00 Central (vendor-managed', changed: false },
      { text: ', extended through December', changed: true },
      { text: ')', changed: false },
    ]);
    expect(wordDiff('same', 'same')).toEqual([{ text: 'same', changed: false }]);
  });
});

describe('someone else’s changes beside yours', () => {
  function drafts() {
    const record = harbor();
    const base = recordDraft(record, FIELD_TYPES);
    const mine: RecordDraft = structuredClone(base);
    const theirs: RecordDraft = structuredClone(base);
    return { record, base, mine, theirs };
  }

  it('sorts the fields that differ by who changed them, and leaves out what both changed the same way', () => {
    const { record, base, mine, theirs } = drafts();
    mine.values['vendorName'] = 'Northwind LLC';
    theirs.values['vendorName'] = 'Northwind Inc.';
    theirs.values['renewalDate'] = '2028-06-30';
    mine.ownerEmail = 'dana@riverton.example';
    mine.values['contractNumber'] = 'NW-1';
    theirs.values['contractNumber'] = 'NW-1';
    const sections = editSections(record, mine, FIELD_TYPES);

    expect(differences(base, mine, theirs, { mine: sections, theirs: sections }, FIELD_TYPES)).toEqual([
      { key: 'column-owner', label: 'Owner', section: 'Identity', changedBy: 'mine', base: ['Dana Whitfield · dana.whitfield@riverton.example'], mine: ['Dana Whitfield · dana@riverton.example'], theirs: ['Dana Whitfield · dana.whitfield@riverton.example'] },
      { key: 'vendorName', label: 'Vendor name', section: 'Vendor', changedBy: 'both', base: ['Northwind Cloud Systems'], mine: ['Northwind LLC'], theirs: ['Northwind Inc.'] },
      { key: 'renewalDate', label: 'Renewal date', section: 'Vendor', changedBy: 'theirs', base: [], mine: [], theirs: ['Jun 30, 2028'] },
    ]);
  });

  it('saves their record with your chosen values and the fields you added', () => {
    const { base, mine, theirs } = drafts();
    mine.values['vendorName'] = 'Northwind LLC';
    mine.ownerEmail = 'dana@riverton.example';
    theirs.values['vendorName'] = 'Northwind Inc.';
    theirs.values['renewalDate'] = '2028-06-30';
    mine.extraFields = [{ key: 'rto', section: 'vendor', label: 'Recovery time', type: 'text', settings: null, help: null, required: false, order: 90, pinned: false }];
    mine.values['rto'] = '4 hours';

    const result = merge(base, mine, theirs, new Map([['vendorName', 'mine'], ['renewalDate', 'theirs'], ['column-owner', 'mine']]));

    expect(result.values['vendorName']).toBe('Northwind LLC');
    expect(result.values['renewalDate']).toBe('2028-06-30');
    expect(result.ownerEmail).toBe('dana@riverton.example');
    expect(result.extraFields.map((f) => f.key)).toEqual(['rto']);
    expect(result.values['rto']).toBe('4 hours');
  });

  it('tells a field keyed like a column from the column', () => {
    const { base, mine, theirs } = drafts();
    base.values['owner'] = 'IT';
    mine.values['owner'] = 'Finance';
    mine.ownerName = 'Priya Raman';
    theirs.values['owner'] = 'HR';

    const result = merge(base, mine, theirs, new Map([['owner', 'mine']]));

    expect(result.values['owner']).toBe('Finance');
    expect(result.ownerName).toBe(theirs.ownerName);
  });
});
```

In `client/src/app/records/edit/edit-page.spec.ts`, replace:

```ts
  });

  describe('adding a field to this record', () => {
    const fieldTypes = [
```

with:

```ts
  });

  describe('someone else saved first', () => {
    it('says so, keeps the edits, and saves after a review of their changes beside yours', async () => {
      const page = await openEditPage(harness, harborHr());
      typeInto(page.querySelector('#w-vendorName input')!, 'Northwind LLC');
      typeInto(page.querySelector('#w-maintenanceWindow input')!, 'Sundays 01:00–05:00 Central');
      button(page, 'Save changes').click();
      (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(
        { title: 'Someone else changed this record. Reload it and make your changes again.', status: 409, currentConcurrencyStamp: 'stamp-2' },
        { status: 409, statusText: 'Conflict' },
      );
      const theirs = harborHr({
        values: { ...harborHr().values, vendorName: 'Northwind Inc.', renewalDate: '2028-06-30' },
        updatedBy: 'Dana Whitfield',
        updatedAt: '2026-10-03T19:14:00Z',
        concurrencyStamp: 'stamp-2',
      });
      (await vi.waitFor(() => http.expectOne({ method: 'GET', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(theirs);
      await vi.waitFor(() => expect(page.querySelector('#conflict-title')).not.toBeNull());
      await harness.fixture.whenStable();

      expect(words(page.querySelector('[aria-labelledby="conflict-title"] .notice__txt'))).toMatch(
        /^Dana Whitfield saved this record at \d{1,2}:14 [AP]M while you were editing Nothing was overwritten, and your 2 changes are still here\. Before you save, compare their changes with yours: you both changed 1 of the same fields\.$/,
      );
      expect(document.activeElement?.id).toBe('conflict-title');
      expect(page.querySelector<HTMLInputElement>('#w-vendorName input')!.value).toBe('Northwind LLC');
      expect(button(page, 'Review and save')).toBeDefined();

      button(page, 'Review their changes').click();
      await harness.fixture.whenStable();
      expect(document.activeElement?.id).toBe('review-title');
      expect([...page.querySelectorAll('.cmpgroup h2')].map((h) => words(h))).toEqual(['Changed by both of you', 'Changed only by Dana Whitfield', 'Changed only by you']);
      expect([...page.querySelectorAll('.cmp .cmp__field')].map((f) => words(f))).toEqual(['Vendor name', 'Renewal date', 'Maintenance window']);
      expect(words(page.querySelector('#cmp-vendorName legend'))).toBe('Vendor name Vendor · before either change: Northwind Cloud Systems');
      expect([...page.querySelectorAll('#cmp-vendorName .diff')].map((d) => d.textContent)).toEqual(['Inc.', 'LLC']);
      expect(words(page.querySelector('.review .savebar__status'))).toBe('1 field needs your choice 2 more are set for you');

      button(page, 'Save with these choices').click();
      await harness.fixture.whenStable();
      expect(page.querySelector('#cmp-vendorName')!.classList).toContain('is-missing');
      expect(document.activeElement).toBe(page.querySelector('#cmp-vendorName input'));

      page.querySelectorAll<HTMLInputElement>('#cmp-vendorName input')[1]!.click();
      await harness.fixture.whenStable();
      button(page, 'Save with these choices').click();
      const put = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }));
      expect(put.request.body).toMatchObject({
        concurrencyStamp: 'stamp-2',
        values: expect.objectContaining({ vendorName: 'Northwind LLC', renewalDate: '2028-06-30', maintenanceWindow: 'Sundays 01:00–05:00 Central' }),
      });
      put.flush({ ...theirs, concurrencyStamp: 'stamp-3' });
      await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR_ID}`));
    });
    it('asks before leaving while their changes are reviewed', async () => {
      const page = await openEditPage(harness, harborHr());
      typeInto(page.querySelector('#w-vendorName input')!, 'Northwind LLC');
      button(page, 'Save changes').click();
      (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(
        { title: 'Someone else changed this record. Reload it and make your changes again.', status: 409, currentConcurrencyStamp: 'stamp-2' },
        { status: 409, statusText: 'Conflict' },
      );
      (await vi.waitFor(() => http.expectOne({ method: 'GET', url: `/api/v1/systems/${HARBOR_ID}` }))).flush(harborHr({ updatedBy: 'Dana Whitfield', concurrencyStamp: 'stamp-2' }));
      await vi.waitFor(() => expect(page.querySelector('#conflict-title')).not.toBeNull());
      button(page, 'Review their changes').click();
      await harness.fixture.whenStable();

      const leaving = TestBed.inject(Router).navigateByUrl('/systems/other');
      const dialog = page.querySelector('dialog')!;
      await vi.waitFor(() => expect(dialog.hasAttribute('open')).toBe(true));
      button(dialog, 'Stay').click();
      expect(await leaving).toBe(false);
      expect(page.querySelector('#review-title')).not.toBeNull();
    });
  });

  describe('adding a field to this record', () => {
    const fieldTypes = [
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/edit/conflict.spec.ts --include src/app/records/edit/edit-page.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./conflict"
```

- [ ] **Step 3: Implement**

Create `client/src/app/records/edit/conflict-review.ts`:

```ts
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { initials } from '../../fields/editors/contact';
import { Icon } from '../../shared/icon';
import type { ChangedBy, Difference, Side } from './conflict';
import { type DiffPart, wordDiff } from './summaries';

/** "Five": counts as words, as the sample writes them. */
const WORDS: Readonly<Record<number, string>> = { 1: 'One field differs', 2: 'Two fields differ', 3: 'Three fields differ', 4: 'Four fields differ', 5: 'Five fields differ', 6: 'Six fields differ', 7: 'Seven fields differ', 8: 'Eight fields differ', 9: 'Nine fields differ', 10: 'Ten fields differ' };

interface Group {
  readonly changedBy: ChangedBy;
  readonly title: string;
  readonly text: string;
  readonly items: readonly Difference[];
}

/**
 * "Review their changes" (spec 2, section 3; the approved sample): someone else saved the record while the person was
 * editing, and this sets theirs beside the person's own, field by field. Fields both changed need a choice; fields only
 * one of them changed start with that one's value, and either can be switched. The words that differ are marked.
 * "Save with these choices" hands the choices to the edit page, which saves; nothing is saved before that.
 */
@Component({
  selector: 'app-conflict-review',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="review" aria-labelledby="review-title">
      <div class="review-head">
        <span class="notice__who" aria-hidden="true">{{ who() }}</span>
        <div>
          <p class="eyebrow">{{ recordName() }} · Someone else saved first</p>
          <h1 id="review-title" tabindex="-1" data-focus>Review changes</h1>
          <p>
            <strong>{{ by() }}</strong> saved {{ recordName() }} at {{ at() }}. You started editing at {{ startedAt() }}. {{ count() }} between their saved
            record and your form. Pick one value for each; nothing is saved until you choose “Save with these choices”.
          </p>
          <div class="keyline">
            <span><span class="cmpk">Theirs</span>Saved by {{ by() }} at {{ at() }}</span>
            <span><span class="cmpk cmpk--yours">Yours</span>Your form, not saved yet</span>
          </div>
        </div>
      </div>

      @for (group of groups(); track group.changedBy) {
        <section class="cmpgroup" [class.cmpgroup--decide]="group.changedBy === 'both'" [attr.aria-labelledby]="'cg-' + group.changedBy">
          <div class="cmpgroup__head">
            <h2 [id]="'cg-' + group.changedBy">{{ group.title }}</h2>
            <span class="cmpgroup__end">
              @if (group.changedBy === 'both') {
                {{ chosenCount() }} of {{ group.items.length }} chosen
              } @else if (group.changedBy === 'theirs') {
                Their values are used
              } @else {
                Your values are kept
              }
            </span>
            <p>{{ group.text }}</p>
          </div>
          @for (difference of group.items; track difference.key) {
            <fieldset class="cmp" [class.is-missing]="missing(difference)" [id]="'cmp-' + difference.key" [attr.aria-describedby]="missing(difference) ? 'cmp-' + difference.key + '-err' : null">
              <legend>
                <span class="cmp__field">{{ difference.label }}</span>
                <span class="cmp__where">{{ where(difference) }}</span>
              </legend>
              <div class="cmp__opts">
                @for (side of sides; track side) {
                  <label class="cmp__opt">
                    <input type="radio" [name]="'cmp-' + difference.key" [checked]="choices().get(difference.key) === side" (change)="choose(difference, side)" />
                    <span class="cmp__head">
                      <span class="cmpk" [class.cmpk--yours]="side === 'mine'">{{ side === 'mine' ? 'Yours' : 'Theirs' }}</span>
                      {{ headOf(difference, side) }}
                    </span>
                    <span class="cmp__val">
                      @let lines = side === 'mine' ? difference.mine : difference.theirs;
                      @if (lines.length === 0) {
                        <span class="muted">Empty</span>
                      }
                      @for (line of lines; track $index; let i = $index) {
                        <span>
                          @for (part of partsOf(difference, side, i); track $index) {
                            <span [class.diff]="part.changed">{{ part.text }}</span>
                          }
                          @if (added(difference, side, i)) {
                            {{ ' ' }}<span class="addmark">Added</span>
                          }
                        </span>
                      }
                    </span>
                    <span class="cmp__foot">
                      <span class="cmp__lamp" aria-hidden="true"></span>{{ side === 'mine' ? 'Keep yours' : 'Use theirs' }}<span class="cmp__state">Will be saved</span>
                    </span>
                  </label>
                }
              </div>
              @if (missing(difference)) {
                <p class="ferror cmp__err" [id]="'cmp-' + difference.key + '-err'"><app-icon name="alert" size="xs" /><span>Choose the value to keep.</span></p>
              }
            </fieldset>
          }
        </section>
      }

      <div class="savebar" role="region" aria-label="Save">
        <div class="savebar__status">
          @if (undecided() > 0) {
            <span class="dirty">{{ undecided() === 1 ? '1 field needs' : undecided() + ' fields need' }} your choice</span>
            <span class="muted">{{ preset() === 1 ? '1 more is' : preset() + ' more are' }} set for you</span>
          } @else {
            <span class="dirty">Every field has a value</span>
            <span class="muted">{{ differences().length === 1 ? '1 field' : differences().length + ' fields' }} to save</span>
          }
        </div>
        <div class="actions">
          <button class="btn" type="button" (click)="back.emit()">Back to editing</button>
          <button class="btn btn--primary" type="button" (click)="save()">Save with these choices</button>
        </div>
      </div>
    </section>
  `,
})
export class ConflictReview {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly recordName = input.required<string>();
  readonly differences = input.required<readonly Difference[]>();

  /** Who saved first, and when ("2:14 PM"); when the person started editing. */
  readonly by = input.required<string>();
  readonly at = input.required<string>();
  readonly startedAt = input.required<string>();

  readonly back = output<void>();
  readonly saved = output<ReadonlyMap<string, Side>>();

  protected readonly sides: readonly Side[] = ['theirs', 'mine'];
  protected readonly choices = signal<ReadonlyMap<string, Side>>(new Map());
  private readonly attempted = signal(false);

  protected readonly who = computed(() => initials(this.by()));
  protected readonly count = computed(() => WORDS[this.differences().length] ?? `${this.differences().length} fields differ`);

  protected readonly groups = computed<Group[]>(() => {
    const by = this.by();
    const groups: Group[] = [
      { changedBy: 'both', title: 'Changed by both of you', text: 'They and you changed these fields differently. Choose the value to keep.', items: [] },
      { changedBy: 'theirs', title: `Changed only by ${by}`, text: 'You didn’t touch these. Choose yours only to undo their change.', items: [] },
      { changedBy: 'mine', title: 'Changed only by you', text: 'They didn’t touch these fields.', items: [] },
    ];
    return groups.map((group) => ({ ...group, items: this.differences().filter((d) => d.changedBy === group.changedBy) })).filter((group) => group.items.length > 0);
  });

  protected readonly chosenCount = computed(() => this.differences().filter((d) => d.changedBy === 'both' && this.choices().has(d.key)).length);
  protected readonly undecided = computed(() => this.differences().filter((d) => !this.choices().has(d.key)).length);
  protected readonly preset = computed(() => this.differences().filter((d) => d.changedBy !== 'both').length);

  constructor() {
    // Each new set of differences starts from its defaults: theirs where only they changed, yours where only you did.
    effect(() => {
      const differences = this.differences();
      untracked(() => {
        this.choices.set(new Map(differences.filter((d) => d.changedBy !== 'both').map((d) => [d.key, d.changedBy === 'mine' ? 'mine' : 'theirs'] as const)));
        this.attempted.set(false);
      });
    });
  }

  protected where(difference: Difference): string {
    const before = difference.base.length === 1 && difference.base[0]!.length <= 80 ? difference.base[0] : difference.base.length === 0 ? 'empty' : null;
    return difference.changedBy === 'both' && before ? `${difference.section} · before either change: ${before}` : difference.section;
  }

  protected headOf(difference: Difference, side: Side): string {
    if (side === 'mine') {
      return difference.changedBy === 'theirs' ? 'Unchanged' : 'Not saved yet';
    }

    return difference.changedBy === 'mine' ? 'Unchanged' : `${this.by()} · ${this.at()}`;
  }

  /** A line of one side, with the words the other side doesn't have marked. */
  protected partsOf(difference: Difference, side: Side, index: number): DiffPart[] {
    const lines = side === 'mine' ? difference.mine : difference.theirs;
    const other = side === 'mine' ? difference.theirs : difference.mine;
    const line = lines[index]!;
    if (other.length === lines.length) {
      return wordDiff(line, other[index]!);
    }

    return [{ text: line, changed: !other.includes(line) }];
  }

  /** A line only this side has that wasn't there before: an item they (or you) added. */
  protected added(difference: Difference, side: Side, index: number): boolean {
    const lines = side === 'mine' ? difference.mine : difference.theirs;
    const other = side === 'mine' ? difference.theirs : difference.mine;
    return other.length !== lines.length && !other.includes(lines[index]!) && !difference.base.includes(lines[index]!);
  }

  protected choose(difference: Difference, side: Side): void {
    this.choices.update((choices) => new Map(choices).set(difference.key, side));
  }

  protected missing(difference: Difference): boolean {
    return this.attempted() && !this.choices().has(difference.key);
  }

  protected save(): void {
    this.attempted.set(true);
    const first = this.differences().find((d) => !this.choices().has(d.key));
    if (first) {
      afterNextRender(() => this.host.nativeElement.querySelector<HTMLInputElement>(`#cmp-${first.key} input`)?.focus(), { injector: this.injector });
      return;
    }

    this.saved.emit(this.choices());
  }
}
```

Create `client/src/app/records/edit/conflict.ts`:

```ts
import { copyDraft, sameValue } from '../../fields/drafts';
import type { FieldShape, FieldTypes } from '../../fields/field-type';
import { COLUMN_LABELS, type EditSection, IDENTITY, type RecordDraft, aliasList, columnKey } from './edit-model';
import { summaryLines } from './summaries';

/** Whose value a field keeps: the person's own (their form) or the one someone else saved. */
export type Side = 'mine' | 'theirs';

/** Who changed a field since the person started editing: both of them (differently), only the other person, or only them. */
export type ChangedBy = 'both' | 'theirs' | 'mine';

/** A field whose value differs between the person's form and the record someone else saved. */
export interface Difference {
  /** The field key, or `column-{column}` for a column ("column-name", "column-owner"): `columnKey`. */
  readonly key: string;
  readonly label: string;
  readonly section: string;
  readonly changedBy: ChangedBy;
  readonly base: readonly string[];
  readonly mine: readonly string[];
  readonly theirs: readonly string[];
}

const COLUMN_KEYS = ['name', 'aliases', 'shortDescription', 'typeCode', 'classCode', 'owner'] as const;

function columnValue(draft: RecordDraft, key: (typeof COLUMN_KEYS)[number]): unknown {
  return key === 'owner' ? { name: draft.ownerName, email: draft.ownerEmail } : key === 'aliases' ? aliasList(draft.aliases) : draft[key];
}

function columnLines(draft: RecordDraft, key: (typeof COLUMN_KEYS)[number]): string[] {
  const line = key === 'owner' ? [draft.ownerName.trim(), draft.ownerEmail.trim()].filter((p) => p).join(' · ') : key === 'aliases' ? aliasList(draft.aliases).join(', ') : draft[key].trim();
  return line ? [line] : [];
}

/**
 * What differs between the person's form (`mine`), the record someone else saved (`theirs`) and the record as the
 * person first read it (`base`), field by field (spec 2, section 3, "Conflicts"): fields both changed differently, which
 * need a choice; fields only the other person changed; and fields only the person changed. A field both changed the
 * same way isn't listed. Values are compared as a save sends them.
 */
export function differences(
  base: RecordDraft,
  mine: RecordDraft,
  theirs: RecordDraft,
  sections: { readonly mine: readonly EditSection[]; readonly theirs: readonly EditSection[] },
  types: FieldTypes,
): Difference[] {
  const found: Difference[] = [];
  const add = (key: string, label: string, section: string, b: unknown, m: unknown, t: unknown, lines: (draft: 'base' | 'mine' | 'theirs') => string[]) => {
    const mineChanged = !sameValue(b, m);
    const theirsChanged = !sameValue(b, t);
    if ((mineChanged || theirsChanged) && !sameValue(m, t)) {
      found.push({ key, label, section, changedBy: mineChanged && theirsChanged ? 'both' : theirsChanged ? 'theirs' : 'mine', base: lines('base'), mine: lines('mine'), theirs: lines('theirs') });
    }
  };

  const drafts = { base, mine, theirs };
  for (const key of COLUMN_KEYS) {
    const label = key === 'owner' ? COLUMN_LABELS.ownerName : COLUMN_LABELS[key];
    add(columnKey(key), label, IDENTITY.title, columnValue(base, key), columnValue(mine, key), columnValue(theirs, key), (side) => columnLines(drafts[side], key));
  }

  const fields = new Map<string, { readonly field: FieldShape; readonly section: string }>();
  for (const section of [...sections.mine, ...sections.theirs]) {
    for (const item of section.items) {
      if (!fields.has(item.field.key)) {
        fields.set(item.field.key, { field: item.field, section: section.title });
      }
    }
  }

  for (const [key, { field, section }] of fields) {
    add(key, field.label, section, base.values[key], mine.values[key], theirs.values[key], (side) => summaryLines(field, drafts[side].values[key], types));
  }

  return found;
}

/**
 * The record to save after the review: the one someone else saved, with the person's value for each field they chose
 * to keep, and the fields the person added to the record on this page (or took off it) as they left them.
 */
export function merge(base: RecordDraft, mine: RecordDraft, theirs: RecordDraft, choices: ReadonlyMap<string, Side>): RecordDraft {
  const result = copyDraft(theirs);
  for (const [key, side] of choices) {
    if (side !== 'mine') {
      continue;
    }

    const column = COLUMN_KEYS.find((c) => columnKey(c) === key);
    if (column === 'owner') {
      result.ownerName = mine.ownerName;
      result.ownerEmail = mine.ownerEmail;
    } else if (column) {
      result[column] = mine[column];
    } else {
      result.values[key] = copyDraft(mine.values[key]);
    }
  }

  const known = new Set(base.extraFields.map((field) => field.key));
  for (const field of mine.extraFields.filter((f) => !known.has(f.key) && !result.extraFields.some((r) => r.key === f.key))) {
    result.extraFields.push({ ...field });
    const section = mine.extraSections.find((s) => s.key === field.section);
    if (section && !result.extraSections.some((s) => s.key === section.key)) {
      result.extraSections.push({ ...section });
    }

    result.values[field.key] ??= copyDraft(mine.values[field.key]);
  }

  const removed = new Set(base.extraFields.filter((field) => !mine.extraFields.some((f) => f.key === field.key)).map((field) => field.key));
  result.extraFields = result.extraFields.filter((field) => !removed.has(field.key));
  for (const key of removed) {
    delete result.values[key];
  }

  return result;
}
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
      }
      <app-icon name="chev" size="xs" /><a [routerLink]="recordLink()">{{ r.name }}</a>
      <app-icon name="chev" size="xs" /><span aria-current="page">Edit</span>
    </nav>

    @if (!canEdit() || r.isArchived) {
      <div class="reg">
```

with:

```html
      }
      <app-icon name="chev" size="xs" /><a [routerLink]="recordLink()">{{ r.name }}</a>
      @if (reviewing()) {
        <app-icon name="chev" size="xs" /><button class="linkbtn" type="button" (click)="backToEditing()">Edit</button>
        <app-icon name="chev" size="xs" /><span aria-current="page">Review changes</span>
      } @else {
        <app-icon name="chev" size="xs" /><span aria-current="page">Edit</span>
      }
    </nav>

    <app-leave-dialog [name]="r.name" [changes]="changes()" />
    @if (!canEdit() || r.isArchived) {
      <div class="reg">
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
        </div>
      </div>
    } @else {
      <div class="edit">
```

with:

```html
        </div>
      </div>
    } @else if (reviewing() && conflict(); as theirs) {
      <app-conflict-review
        [recordName]="r.name"
        [differences]="conflicts()"
        [by]="theirs.updatedBy"
        [at]="conflictAt()"
        [startedAt]="startedAt()"
        (back)="backToEditing()"
        (saved)="saveChoices($event)"
      />
    } @else {
      <div class="edit">
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
              </section>
            }
            @if (errors().length > 0) {
              <section class="notice notice--err" id="err-summary" aria-labelledby="errors-title">
```

with:

```html
              </section>
            }
            @if (conflict() && conflictNotice()) {
              <section class="notice notice--warn" aria-labelledby="conflict-title">
                <div class="notice__k"><span class="notice__who" aria-hidden="true">{{ initialsOf(conflict()!.updatedBy) }}</span><span class="notice__small">Saved {{ conflictAt() }}</span></div>
                <div class="notice__txt">
                  <h2 id="conflict-title" tabindex="-1">{{ conflict()!.updatedBy }} saved this record at {{ conflictAt() }} while you were editing</h2>
                  <p>
                    Nothing was overwritten, and {{ changes().length === 1 ? 'your change is' : 'your ' + changes().length + ' changes are' }} still here. Before you save, compare their
                    changes with yours{{ bothChanged() > 0 ? ': you both changed ' + (bothChanged() === 1 ? '1 of the same fields' : bothChanged() + ' of the same fields') : '' }}.
                  </p>
                </div>
                <div class="notice__act">
                  <button class="btn btn--primary" type="button" (click)="review()">Review their changes</button>
                  <button class="btn" type="button" (click)="conflictNotice.set(false)">Keep editing</button>
                </div>
              </section>
            }
            @if (errors().length > 0) {
              <section class="notice notice--err" id="err-summary" aria-labelledby="errors-title">
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
              } @else if (dirty()) {
                <span class="dirty">{{ changes().length === 1 ? '1 unsaved change' : changes().length + ' unsaved changes' }}</span>
              } @else {
                <span class="clean">No unsaved changes</span>
```

with:

```html
              } @else if (dirty()) {
                <span class="dirty">{{ changes().length === 1 ? '1 unsaved change' : changes().length + ' unsaved changes' }}</span>
                @if (conflict(); as theirs) {
                  <span class="muted">{{ theirs.updatedBy }} saved at {{ conflictAt() }}. Saving shows their changes first.</span>
                }
              } @else {
                <span class="clean">No unsaved changes</span>
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
                <a class="errcount" href="#err-summary" (click)="goToSummary($event)"><app-icon name="alert" size="xs" />{{ errors().length === 1 ? '1 error' : errors().length + ' errors' }} to fix</a>
              }
              @if (!saving() && !secretsOnly()) {
                <span class="muted">{{ lastSaved() }}</span>
              }
```

with:

```html
                <a class="errcount" href="#err-summary" (click)="goToSummary($event)"><app-icon name="alert" size="xs" />{{ errors().length === 1 ? '1 error' : errors().length + ' errors' }} to fix</a>
              }
              @if (!saving() && !secretsOnly() && !conflict()) {
                <span class="muted">{{ lastSaved() }}</span>
              }
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
                  <button class="btn" type="button" [attr.aria-disabled]="saving()" (click)="saving() || discard()">Discard changes</button>
                }
                <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving()">Save changes</button>
              }
            </div>
```

with:

```html
                  <button class="btn" type="button" [attr.aria-disabled]="saving()" (click)="saving() || discard()">Discard changes</button>
                }
                <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving()">{{ conflict() ? 'Review and save' : 'Save changes' }}</button>
              }
            </div>
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
        <app-edit-outline [entries]="outline()" [required]="required().length" [filled]="filled()" (jump)="jump($event)" />
      </div>
      <app-leave-dialog [name]="r.name" [changes]="changes()" />
      <app-add-field-dialog #addField [name]="r.name" [templateName]="r.templateName" [sections]="sections()" [fieldKeys]="fieldKeys()" [sectionKeys]="sectionKeys()" (added)="fieldAdded($event)" />
    }
```

with:

```html
        <app-edit-outline [entries]="outline()" [required]="required().length" [filled]="filled()" (jump)="jump($event)" />
      </div>
      <app-add-field-dialog #addField [name]="r.name" [templateName]="r.templateName" [sections]="sections()" [fieldKeys]="fieldKeys()" [sectionKeys]="sectionKeys()" (added)="fieldAdded($event)" />
    }
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
import { AuthService } from '../../auth/auth.service';
import { cleanValue, copyDraft, sameValue } from '../../fields/drafts';
import { EditContext, PendingSecrets } from '../../fields/edit-context';
import { FIELD_TYPE_REGISTRY, type FieldMarks, entryOf } from '../../fields/field-type';
```

with:

```ts
import { AuthService } from '../../auth/auth.service';
import { cleanValue, copyDraft, sameValue } from '../../fields/drafts';
import { initials } from '../../fields/editors/contact';
import { EditContext, PendingSecrets } from '../../fields/edit-context';
import { FIELD_TYPE_REGISTRY, type FieldMarks, entryOf } from '../../fields/field-type';
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
import { type RecordKind, RecordsService } from '../records.service';
import { AddFieldDialog, type AddedField } from './add-field-dialog';
import { COLUMNS, type Change, IDENTITY, type RecordDraft, changesOf, editSections, emptyValue, recordDraft, updateRequest } from './edit-model';
import { EditOutline, type OutlineEntry, type SectionStatus } from './edit-outline';
```

with:

```ts
import { type RecordKind, RecordsService } from '../records.service';
import { AddFieldDialog, type AddedField } from './add-field-dialog';
import { type Side, differences, merge } from './conflict';
import { ConflictReview } from './conflict-review';
import { COLUMNS, type Change, IDENTITY, type RecordDraft, changesOf, editSections, emptyValue, recordDraft, updateRequest } from './edit-model';
import { EditOutline, type OutlineEntry, type SectionStatus } from './edit-outline';
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
@Component({
  selector: 'app-edit-page',
  imports: [AddFieldDialog, EditOutline, EditSectionView, Icon, IdentitySection, LeaveDialog, RouterLink],
  providers: [
    provideFieldTypes(),
```

with:

```ts
@Component({
  selector: 'app-edit-page',
  imports: [AddFieldDialog, ConflictReview, EditOutline, EditSectionView, Icon, IdentitySection, LeaveDialog, RouterLink],
  providers: [
    provideFieldTypes(),
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  protected readonly changesOpen = signal(false);

  /** When the record's values were saved but a secret value wasn't: the time the record was saved. */
  protected readonly savedAt = signal<string | null>(null);
```

with:

```ts
  protected readonly changesOpen = signal(false);

  /** Someone else saved the record while the person was editing (a 409 with the current stamp): what they saved. */
  protected readonly conflict = signal<RecordResponse | null>(null);

  /** Whether the conflict's notice is shown ("Keep editing" puts it away; saving still shows their changes first). */
  protected readonly conflictNotice = signal(false);

  /** "Review their changes": theirs beside the person's own, field by field. */
  protected readonly reviewing = signal(false);

  /** When the person started editing this record ("2:06 PM"). */
  protected readonly startedAt = signal('');

  /** When the record's values were saved but a secret value wasn't: the time the record was saved. */
  protected readonly savedAt = signal<string | null>(null);
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  protected readonly notStored = computed(() => this.unsentSecrets().filter((secret) => secret.state === 'failed'));

  private readonly changedKeys = computed(() => new Set(this.changes().map((change) => change.key)));
```

with:

```ts
  protected readonly notStored = computed(() => this.unsentSecrets().filter((secret) => secret.state === 'failed'));

  /** What differs between the person's form and the record someone else saved, field by field. */
  protected readonly conflicts = computed(() => {
    const theirs = this.conflict();
    if (!theirs) {
      return [];
    }

    const theirsDraft = recordDraft(theirs, this.types);
    return differences(this.start(), this.draft(), theirsDraft, { mine: this.sections(), theirs: editSections(theirs, theirsDraft, this.types) }, this.types);
  });

  protected readonly initialsOf = initials;
  protected readonly bothChanged = computed(() => this.conflicts().filter((d) => d.changedBy === 'both').length);
  protected readonly conflictAt = computed(() => {
    const theirs = this.conflict();
    return theirs ? formatTime(new Date(theirs.updatedAt)) : '';
  });

  private readonly changedKeys = computed(() => new Set(this.changes().map((change) => change.key)));
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  /** Asks before the page goes ("Leave without saving?"); true to leave. */
  confirmLeave(): Promise<boolean> {
    return this.leaveDialog()?.ask('leave') ?? Promise.resolve(true);
  }
```

with:

```ts
  /** Asks before the page goes ("Leave without saving?"); true to leave. */
  confirmLeave(): Promise<boolean> {
    return this.leaveDialog()?.ask('leave') ?? Promise.resolve(!this.dirty());
  }
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  /** Makes a record the page's starting point: its draft, with nothing changed and no problems. */
  private load(record: RecordResponse): void {
    const draft = recordDraft(record, this.types);
    this.baseline.set(record);
```

with:

```ts
  /** Makes a record the page's starting point: its draft, with nothing changed and no problems. */
  private load(record: RecordResponse): void {
    if (!this.startedAt()) {
      this.startedAt.set(formatTime(this.now()));
    }

    const draft = recordDraft(record, this.types);
    this.baseline.set(record);
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
    }

    const count = this.changes().length;
    if (count === 0) {
```

with:

```ts
    }

    if (this.conflict()) {
      this.review();
      return;
    }

    const count = this.changes().length;
    if (count === 0) {
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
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
```

with:

```ts
    const conflict = conflictOf(error);
    if (conflict?.stamp) {
      void this.conflictWith(record);
      return;
    }

    this.failure.set({ title: `${record.name} wasn’t saved`, text: conflict ? conflict.title : actionFailure(error, 'edit records') });
    this.focusLater('#failure-title');
  }

  /**
   * Someone else saved first: the record is read again to learn who and when (spec 2, section 3), and the page says so,
   * keeping every edit. Saving from here shows their changes first.
   */
  private async conflictWith(record: RecordResponse): Promise<void> {
    try {
      this.conflict.set(await this.records.get(this.kind(), record.id));
      this.conflictNotice.set(true);
      this.focusLater('#conflict-title');
    } catch (error) {
      this.failure.set({ title: `${record.name} wasn’t saved`, text: `Someone else saved this record while you were editing, and it couldn’t be read again: ${actionFailure(error, 'read records')}` });
      this.focusLater('#failure-title');
    }
  }

  /** "Review their changes". */
  protected review(): void {
    this.reviewing.set(true);
    this.focusLater('#review-title');
  }

  /** "Back to editing" from the review. */
  protected backToEditing(): void {
    this.reviewing.set(false);
    this.focusLater('#edit-title');
  }

  /**
   * "Save with these choices": the record someone else saved becomes the starting point, with the person's chosen
   * values on it, and that is saved with their stamp.
   */
  protected async saveChoices(choices: ReadonlyMap<string, Side>): Promise<void> {
    const theirs = this.conflict();
    if (!theirs) {
      return;
    }

    const theirsDraft = recordDraft(theirs, this.types);
    const merged = merge(this.start(), this.draft(), theirsDraft, choices);
    this.baseline.set(theirs);
    this.start.set(theirsDraft);
    this.draft.set(merged);
    this.placed.set([]);
    this.conflict.set(null);
    this.conflictNotice.set(false);
    this.reviewing.set(false);
    await this.save();
  }

  /** Sends each new secret value; true when every one was stored. One that fails stays on the page with the reason. */
  private async storeSecrets(record: RecordResponse): Promise<boolean> {
```

Create `client/src/app/records/edit/summaries.ts`:

```ts
import { cleanValue } from '../../fields/drafts';
import { type FieldShape, type FieldTypes, isKnownType } from '../../fields/field-type';
import { itemShape } from '../../fields/types/list';
import { columnsOf } from '../../fields/types/table';
import { asArray, asRecord, member, text } from '../../fields/values';
import { formatDay } from '../../shared/dates';

/** A day as people read it when it is one ("Jun 30, 2027"); anything else as it is. */
function day(value: string | null): string | null {
  return value && /^\d{4}-\d{2}-\d{2}$/.test(value) ? formatDay(value) : value;
}

function joined(...parts: (string | null)[]): string | null {
  const present = parts.filter((part): part is string => part !== null && part !== '');
  return present.length > 0 ? present.join(' · ') : null;
}

/** The paragraphs of rich text as plain text, one line each. */
function richTextLines(html: string): string[] {
  const template = document.createElement('template');
  template.innerHTML = html;
  return [...template.content.childNodes].map((node) => (node.textContent ?? '').replace(/\s+/g, ' ').trim()).filter((line) => line.length > 0);
}

/**
 * A value in a few lines of plain text, for setting two values side by side (the review of someone else's changes) and
 * for the template update's notes: "Dana Whitfield · System owner · x4412" for a contact, one line per item of a list
 * or row of a table, a paragraph per line of rich text. Empty values have no lines.
 */
export function summaryLines(field: FieldShape, value: unknown, types: FieldTypes): string[] {
  const clean = cleanValue(value);
  if (clean === null) {
    return [];
  }

  if (!isKnownType(types, field.type)) {
    return [JSON.stringify(clean)];
  }

  switch (field.type) {
    case 'richText':
      return typeof clean === 'string' ? richTextLines(clean) : [];
    case 'checkbox':
      return [clean === true ? 'Yes' : 'No'];
    case 'number':
      return [String(clean)];
    case 'date':
      return [day(text(clean)) ?? String(clean)];
    case 'list': {
      const item = itemShape(field);
      return asArray(clean).flatMap((element) => summaryLines(item, element, types).slice(0, 1));
    }

    case 'table': {
      const columns = columnsOf(field);
      return asArray(clean).map((row) => columns.map((column) => summaryLines(column, asRecord(row)?.[column.key], types)[0] ?? '—').join(' · '));
    }

    default: {
      const line = oneLine(field.type, clean);
      return line ? [line] : [];
    }
  }
}

function oneLine(type: string, value: unknown): string | null {
  switch (type) {
    case 'url':
      return member(value, 'label') && member(value, 'url') ? `${member(value, 'label')} (${member(value, 'url')})` : (member(value, 'url') ?? member(value, 'label'));
    case 'externalReference':
      return joined(member(value, 'externalId'), member(value, 'name'));
    case 'recordLink':
      return joined(member(value, 'recordId'), member(value, 'linkType'));
    case 'attachment': {
      const count = asArray(asRecord(value)?.['attachmentIds']).length;
      return count === 1 ? '1 file' : `${count} files`;
    }

    case 'contact':
      return joined(member(value, 'name'), member(value, 'role'), member(value, 'phone'));
    case 'server':
      return joined(member(value, 'host'), member(value, 'ips') ?? asArray(asRecord(value)?.['ips']).join(', '), member(value, 'environment'));
    case 'certificate':
      return joined(member(value, 'subject'), day(member(value, 'expiresOn')));
    case 'secret':
      return joined(member(value, 'name'), member(value, 'location'));
    default:
      return text(value) ?? (typeof value === 'object' ? JSON.stringify(value) : String(value));
  }
}

/** A run of a text, marked when the other side doesn't have it. */
export interface DiffPart {
  readonly text: string;
  readonly changed: boolean;
}

/** Words, runs of white space, and each other character on its own (so "06:00" differs from "04:00" in "06"). */
const TOKENS = /\s+|[\p{L}\p{N}]+|[^\s\p{L}\p{N}]/gu;

/** The most words two texts are compared by; longer ones are marked whole when they differ. */
const MOST_WORDS = 400;

/**
 * One side of two texts with the words the other side doesn't have marked (a longest common subsequence of words),
 * as the sample's review highlights "06:00" and ", extended through December".
 */
export function wordDiff(side: string, other: string): DiffPart[] {
  if (side === other) {
    return [{ text: side, changed: false }];
  }

  const a = side.match(TOKENS) ?? [];
  const b = other.match(TOKENS) ?? [];
  if (a.length > MOST_WORDS || b.length > MOST_WORDS) {
    return [{ text: side, changed: true }];
  }

  // lengths[i][j]: the longest common run of a[i..] and b[j..].
  const lengths = Array.from({ length: a.length + 1 }, () => new Array<number>(b.length + 1).fill(0));
  for (let i = a.length - 1; i >= 0; i--) {
    for (let j = b.length - 1; j >= 0; j--) {
      lengths[i]![j] = a[i] === b[j] ? lengths[i + 1]![j + 1]! + 1 : Math.max(lengths[i + 1]![j]!, lengths[i]![j + 1]!);
    }
  }

  const parts: DiffPart[] = [];
  const push = (word: string, changed: boolean) => {
    const last = parts.at(-1);
    if (last && last.changed === changed) {
      parts[parts.length - 1] = { text: last.text + word, changed };
    } else {
      parts.push({ text: word, changed });
    }
  };
  let i = 0;
  let j = 0;
  while (i < a.length) {
    if (j < b.length && a[i] === b[j]) {
      push(a[i]!, false);
      i++;
      j++;
    } else if (j < b.length && lengths[i]![j + 1]! >= lengths[i + 1]![j]!) {
      j++;
    } else {
      push(a[i]!, true);
      i++;
    }
  }

  return parts;
}
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  480 passed (480)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/records/edit/conflict-review.ts \
  client/src/app/records/edit/conflict.spec.ts \
  client/src/app/records/edit/conflict.ts \
  client/src/app/records/edit/edit-page.html \
  client/src/app/records/edit/edit-page.spec.ts \
  client/src/app/records/edit/edit-page.ts \
  client/src/app/records/edit/summaries.ts
git commit -m "feat(client): when someone else saved first: the edits are kept, and their changes are reviewed beside yours before saving

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: The template update

The newer-version notice, the change notice and what Accept leaves behind (Decision 12), handed to the next page through `Handover`.

**Files:**
- Create: `client/src/app/records/template-diff.ts`, `client/src/app/records/template-update-page.ts`
- Modify: `client/src/app/app.routes.ts`, `client/src/app/records/edit/edit-page.html`, `client/src/app/records/edit/edit-page.ts`, `client/src/app/records/record-page.html`, `client/src/app/records/record-page.ts`, `client/src/app/records/record-plate.ts`, `client/src/styles/edit.css`
- Test: `client/src/app/records/edit/edit-page.spec.ts`, `client/src/app/records/record-page.spec.ts`, `client/src/app/records/template-diff.spec.ts`, `client/src/app/records/template-update-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/records/edit/edit-page.spec.ts`, replace:

```ts
  });

  it('says when the record doesn’t exist', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/edit`);
```

with:

```ts
  });

  it('marks the values a template update found breaking the new rules', async () => {
    const upgraded = {
      templateName: 'Vended System', from: 1, to: 2, empty: [],
      moved: [{ key: 'licenseModel', where: 'License and contract', label: 'License model', value: 'Named users', why: 'Removed from the template.' }],
      errors: { 'values.vendorName': ['Must be 10 characters or fewer.'] },
    };
    TestBed.inject(Handover).give(HARBOR_ID, 'upgraded', upgraded);
    void TestBed.inject(Router).navigateByUrl(`/systems/${HARBOR_ID}/edit`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(harborHr({ templateVersion: 2, templateCurrentVersion: 2 }));
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([]);
    await vi.waitFor(() => expect(harness.routeNativeElement!.querySelector('#errors-title')).not.toBeNull());
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(words(page.querySelector('#err-summary .notice__txt'))).toBe(
      'Harbor HR now uses Vended System v2. One value breaks its rules. The update is saved. Fix this value, then save: Vendor Vendor name Must be 10 characters or fewer. ' +
        'One value moved to fields added to this record only: License model (Named users). They are marked “This record only” below.',
    );
    expect(page.querySelector('#w-vendorName input')!.getAttribute('aria-invalid')).toBe('true');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes 1 error to fix Updated just now by Marcus Lee');
  });

  it('says when the record doesn’t exist', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/edit`);
```

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { RouterTestingHarness } from '@angular/router/testing';
import type { Attachment, KnowledgeEntry, MeResponse, RecordLink, RecordResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
```

with:

```ts
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { Attachment, KnowledgeEntry, MeResponse, RecordLink, RecordResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Handover } from '../shared/handover';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
```

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
  });

  it('keeps “Edit” from archived records', async () => {
    expect(editLink(await open(harbor({ isArchived: true })))).toBeUndefined();
```

with:

```ts
  });

  it('offers Editors the template’s newer version, saying what it changes', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(harbor({ templateCurrentVersion: 2 }));
    http.match((r) => r.url.startsWith(`/api/v1/records/${HARBOR_ID}/`)).forEach((r) => r.flush([]));
    (await vi.waitFor(() => http.expectOne('/api/v1/templates/t-vended/versions/1'))).flush({
      templateId: 't-vended', version: 1, createdAt: '2026-09-01T00:00:00Z', createdBy: 'System', sections: [],
      fields: [{ key: 'vendorName', section: 'vendor', label: 'Vendor name', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false }],
    });
    http.expectOne('/api/v1/templates/t-vended/versions/2').flush({
      templateId: 't-vended', version: 2, createdAt: '2026-10-01T00:00:00Z', createdBy: 'System', sections: [],
      fields: [
        { key: 'vendorName', section: 'vendor', label: 'Vendor', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false },
        { key: 'vendorStatusPage', section: 'vendor', label: 'Vendor status page', type: 'url', settings: null, help: null, required: false, order: 20, pinned: false },
      ],
    });
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(words(page.querySelector('[aria-labelledby="tu-notice-title"]'))).toBe(
      '1 2 Template version Vended System has a newer version Harbor HR uses version 1. Version 2 adds 1 field and changes 1. See what it changes on Harbor HR before you accept; no values are lost. Review template update',
    );
    expect(page.querySelector('[aria-labelledby="tu-notice-title"] a')!.getAttribute('href')).toBe(`/systems/${HARBOR_ID}/template-update`);
    expect(words(page.querySelectorAll('.plate__grid .cell')[2]!)).toBe('Template Vended System (v1) Version 2 is available');
  });

  it('says what moved after a template update, and offers to fill in the new fields', async () => {
    const upgraded = {
      templateName: 'Vended System', from: 1, to: 2, errors: {},
      moved: [{ key: 'licenseModel', where: 'License and contract', label: 'License model', value: 'Named users, annual subscription', why: 'Removed from the template.' }],
      empty: ['Vendor status page', 'License terms'],
    };
    TestBed.inject(Handover).give(HARBOR_ID, 'upgraded', upgraded);
    void TestBed.inject(Router).navigateByUrl(`/systems/${HARBOR_ID}`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(harbor({ templateVersion: 2, templateCurrentVersion: 2 }));
    http.match((r) => r.url.startsWith(`/api/v1/records/${HARBOR_ID}/`)).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(words(page.querySelector('[aria-labelledby="done-title"]'))).toBe(
      '1 2 Updated Harbor HR now uses Vended System v2 One value moved to fields added to this record only, so nothing was lost: ' +
        'License and contract License model Named users, annual subscription · Removed from the template. Two new fields are empty: Vendor status page and License terms. ' +
        'Fill in the new fields Dismiss',
    );
    expect(document.activeElement?.id).toBe('done-title');

    [...page.querySelectorAll<HTMLButtonElement>('[aria-labelledby="done-title"] button')].find((b) => b.textContent?.trim() === 'Dismiss')!.click();
    await harness.fixture.whenStable();
    expect(page.querySelector('[aria-labelledby="done-title"]')).toBeNull();
  });

  it('keeps “Edit” from archived records', async () => {
    expect(editLink(await open(harbor({ isArchived: true })))).toBeUndefined();
```

Create `client/src/app/records/template-diff.spec.ts`:

```ts
import type { TemplateVersion } from '../api/types';
import { FIELD_TYPES } from '../fields/field-types';
import { templateChanges, typeCode } from './template-diff';
import { harbor } from './testing';

function version(n: number, sections: [string, string, number][], fields: Partial<TemplateVersion['fields'][number]>[]): TemplateVersion {
  return {
    templateId: 't-vended',
    version: n,
    createdAt: '2026-10-01T00:00:00Z',
    createdBy: 'Administrator',
    sections: sections.map(([key, title, order]) => ({ key, title, order })),
    fields: fields.map((f, i) => ({ key: 'k', section: 'vendor', label: 'L', type: 'text', settings: null, help: null, required: false, order: 10 + i, pinned: false, ...f })),
  };
}

describe('templateChanges', () => {
  const v1 = version(1, [['vendor', 'Vendor', 40], ['license', 'License and contract', 50]], [
    { key: 'vendorName', label: 'Vendor name' },
    { key: 'renewalDate', label: 'Renewal date', type: 'date' },
    { key: 'escalationNotes', label: 'Escalation notes' },
    { key: 'licenseCount', section: 'license', label: 'License count', type: 'number' },
    { key: 'licenseNotes', section: 'license', label: 'Notes' },
    { key: 'contractNumber', label: 'Contract number' },
  ]);
  const v2 = version(2, [['vendor', 'Vendor', 40], ['license', 'License and contract', 50], ['operations', 'Operations', 70]], [
    { key: 'vendorName', label: 'Vendor', required: true },
    { key: 'renewalDate', section: 'license', label: 'Renewal date', type: 'date' },
    { key: 'escalationNotes', label: 'Escalation path', help: 'Keep it to one line.' },
    { key: 'contractNumber', label: 'Contract number', type: 'externalReference' },
    { key: 'vendorStatusPage', label: 'Vendor status page', type: 'url', help: 'Where vendor outages are posted.' },
    { key: 'maintenanceWindow', section: 'operations', label: 'Maintenance window' },
    { key: 'longDescription', section: 'overview', label: 'Summary', type: 'richText' },
  ]);
  const record = harbor({
    values: {
      ...harbor().values,
      vendorName: 'Northwind Cloud Systems',
      renewalDate: '2027-06-30',
      escalationNotes: 'Tier 2, then the account manager.',
      licenseCount: 2100,
      contractNumber: 'NW-22-0193',
      maintenanceWindow: 'Sundays 02:00–04:00 Central',
    },
    extraFields: [{ key: 'maintenanceWindow', section: 'operations', label: 'Maintenance window', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false }],
  });
  const changes = templateChanges(record, v1, v2, FIELD_TYPES);

  it('lists the fields added, and what each does to the record', () => {
    expect(changes.added.map((c) => [c.label, c.section, c.newSection, c.effect.label, c.effect.text, c.effect.value])).toEqual([
      ['Vendor status page', 'Vendor', false, 'Starts empty', 'Where vendor outages are posted.', null],
      ['Maintenance window', 'Operations', true, 'Takes over Harbor HR’s own field', 'Harbor HR already has a Maintenance window field of its own. It becomes this template field, and its value stays:', 'Sundays 02:00–04:00 Central'],
    ]);
  });

  it('lists the fields removed: a value moves to the record, an empty field simply goes', () => {
    expect(changes.removed.map((c) => [c.label, c.effect.kind, c.effect.text, c.effect.value])).toEqual([
      ['License count', 'move', 'Its value stays in License and contract, as a field added to Harbor HR only:', '2100'],
      ['Notes', 'fill', 'Empty on Harbor HR, so the field simply goes.', null],
    ]);
  });

  it('lists the fields changed with what changed, core fields compared with their defaults', () => {
    expect(changes.changed.map((c) => [c.label, c.attributes.map((a) => `${a.name}: ${a.before} → ${a.after}`), c.effect.label, c.effect.text, c.effect.value])).toEqual([
      ['Vendor', ['Label: Vendor name → Vendor', 'Required: No → Yes'], 'Value stays', 'Harbor HR has a value, so the new requirement is already met:', 'Northwind Cloud Systems'],
      ['Renewal date', ['Section: Vendor → License and contract'], 'Value stays', 'It shows under License and contract instead:', 'Jun 30, 2027'],
      ['Escalation path', ['Label: Escalation notes → Escalation path', 'Help: None → Keep it to one line.'], 'Value stays', 'Harbor HR’s value keeps its place under the new label.', null],
      ['Contract number', ['Type: Text → Reference'], 'Moves to this record only', 'The new type can’t hold the current value, so it moves to a field added to Harbor HR only, and the template field starts empty:', 'NW-22-0193'],
      ['Summary', ['Label: Long description → Summary'], 'Value stays', 'Harbor HR’s value keeps its place under the new label.', null],
    ]);
    expect(changes.moving).toBe(2);
  });

  it('compares lists by their items and tables by their columns, as the server does', () => {
    const list = (itemType: string) => ({ type: 'list', settings: { itemType } });
    const table = (...columns: [string, string][]) => ({ type: 'table', settings: { columns: columns.map(([key, type]) => ({ key, label: key, type })) } });
    const before = version(1, [['vendor', 'Vendor', 40]], [{ key: 'hosts', label: 'Hosts', ...list('hostName') }, { key: 'ports', label: 'Ports', ...table(['port', 'number'], ['use', 'text']) }]);
    const after = version(2, [['vendor', 'Vendor', 40]], [
      { key: 'hosts', label: 'Hosts', ...list('server') },
      { key: 'ports', label: 'Ports', ...table(['port', 'number'], ['use', 'text'], ['owner', 'text']) },
      { key: 'peers', label: 'Peers', ...list('server') },
    ]);
    const own = { key: 'peers', section: 'vendor', label: 'Peers', type: 'list', settings: { itemType: 'text' }, help: null, required: false, order: 10, pinned: false };
    const changes = templateChanges(harbor({ values: { hosts: ['hr-app-01'], ports: [{ id: 'r1', port: 443 }], peers: ['a'] }, extraFields: [own] }), before, after, FIELD_TYPES);

    expect(changes.changed.map((c) => [c.label, c.attributes.map((a) => `${a.name}: ${a.before} → ${a.after}`), c.effect.kind])).toEqual([['Hosts', ['Type: List · Host name → List · Server'], 'move']]);
    expect(changes.added.map((c) => [c.label, c.effect.kind])).toEqual([['Peers', 'move']]);
  });

  it('names types as the notice prints them', () => {
    expect([typeCode('richText'), typeCode('url'), typeCode('externalReference')]).toEqual(['RICH TEXT', 'URL', 'REFERENCE']);
  });
});
```

Create `client/src/app/records/template-update-page.spec.ts`:

```ts
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { RecordResponse, TemplateVersion } from '../api/types';
import { Handover } from '../shared/handover';
import { words } from '../testing';
import { editPageProviders, shownToasts } from './edit/testing';
import { TemplateUpdatePage } from './template-update-page';
import { HARBOR_ID, harbor } from './testing';

function version(n: number, fields: TemplateVersion['fields']): TemplateVersion {
  return { templateId: 't-vended', version: n, createdAt: '2026-10-01T15:00:00Z', createdBy: 'Administrator', sections: [{ key: 'vendor', title: 'Vendor', order: 40 }], fields };
}

const field = (key: string, label: string, extra: Partial<TemplateVersion['fields'][number]> = {}): TemplateVersion['fields'][number] => ({
  key, section: 'vendor', label, type: 'text', settings: null, help: null, required: false, order: 10, pinned: false, ...extra,
});

const v1 = version(1, [field('vendorName', 'Vendor name'), field('contractNumber', 'Contract number')]);
const v2 = version(2, [field('vendorName', 'Vendor', { required: true }), field('vendorStatusPage', 'Vendor status page', { type: 'url' })]);

describe('TemplateUpdatePage', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        ...editPageProviders(),
        provideRouter(
          [
            { path: 'systems/:id/template-update', component: TemplateUpdatePage, data: { kind: 'system' } },
            { path: 'systems/:id', children: [] },
            { path: 'systems/:id/edit', children: [] },
          ],
          withComponentInputBinding(),
        ),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  async function open(record: RecordResponse = harbor({ templateCurrentVersion: 2, values: { ...harbor().values, contractNumber: 'NW-22-0193' } })): Promise<HTMLElement> {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/template-update`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(record);
    (await vi.waitFor(() => http.expectOne('/api/v1/templates/t-vended/versions/1'))).flush(v1);
    http.expectOne('/api/v1/templates/t-vended/versions/2').flush(v2);
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }

  it('says what the update does to the record, field by field', async () => {
    const page = await open();

    expect(words(page.querySelector('.ecn__title'))).toBe(
      'Harbor HR · Vended System Review template update Version 2 of Vended System changes some fields. Harbor HR is on version 1. This is what moving it to version 2 does to Harbor HR, field by field.',
    );
    expect([...page.querySelectorAll('.ecn__grid .cell')].map((c) => words(c))).toEqual([
      'Fields added 1 Each starts empty',
      'Fields removed 1 1 value moves to this record only',
      'Fields changed 1 No value moves',
      'Harbor HR’s values All kept 1 moves to a field added to this record only',
    ]);
    expect([...page.querySelectorAll('.rsec__title')].map((h) => words(h))).toEqual(['Fields added', 'Fields removed', 'Fields changed']);
    expect(words(page.querySelector('#h-removed')!.closest('section')!.querySelector('tbody'))).toBe(
      '− Removed Contract number TEXT Vendor Moves to this record only Its value stays in Vendor, as a field added to Harbor HR only: NW-22-0193',
    );
    expect(words(page.querySelector('.savebar'))).toBe('Accepting moves only Harbor HR. Other records on Vended System move when their editors accept. Not now Accept update');
  });

  it('accepts the update and opens the record page, telling it what moved', async () => {
    const page = await open();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    [...page.querySelectorAll<HTMLButtonElement>('.savebar button')].find((b) => words(b) === 'Accept update')!.click();
    const post = await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/upgrade-template` }));
    expect(post.request.body).toEqual({ concurrencyStamp: 'stamp' });
    post.flush({
      record: harbor({
        templateVersion: 2,
        templateCurrentVersion: 2,
        values: { ...harbor().values, contractNumber: 'NW-22-0193' },
        extraFields: [field('contractNumber', 'Contract number')],
      }),
      errors: {},
    });
    await vi.waitFor(() => expect(navigate).toHaveBeenCalled());

    expect(navigate).toHaveBeenCalledWith(['/systems', HARBOR_ID]);
    expect(TestBed.inject(Handover).take(HARBOR_ID, 'upgraded')).toEqual({
      templateName: 'Vended System',
      from: 1,
      to: 2,
      moved: [{ key: 'contractNumber', where: 'Vendor', label: 'Contract number', value: 'NW-22-0193', why: 'Removed from the template.' }],
      empty: ['Vendor status page'],
      errors: {},
    });
    expect(shownToasts).toHaveBeenCalledWith('Updated Harbor HR to Vended System v2.');
  });

  it('opens the edit page when values break the new rules', async () => {
    const page = await open();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    [...page.querySelectorAll<HTMLButtonElement>('.savebar button')].find((b) => words(b) === 'Accept update')!.click();
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/upgrade-template` }))).flush({
      record: harbor({ templateVersion: 2, templateCurrentVersion: 2 }),
      errors: { 'values.vendorName': ['Must be 10 characters or fewer.'] },
    });
    await vi.waitFor(() => expect(navigate).toHaveBeenCalled());

    expect(navigate.mock.calls[0]![0]).toEqual(['/systems', HARBOR_ID, 'edit']);
    expect(shownToasts).toHaveBeenCalledWith('Updated Harbor HR to Vended System v2. One value needs fixing.');
  });

  it('says when someone else changed the record first, and reads it again', async () => {
    const page = await open();
    [...page.querySelectorAll<HTMLButtonElement>('.savebar button')].find((b) => words(b) === 'Accept update')!.click();
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/upgrade-template` }))).flush(
      { title: 'Someone else changed this record.', currentConcurrencyStamp: 'stamp-2' },
      { status: 409, statusText: 'Conflict' },
    );
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(harbor({ templateCurrentVersion: 2, concurrencyStamp: 'stamp-2' }));
    await vi.waitFor(() => expect(words(page.querySelector('#tu-failure'))).toBe('Someone else changed Harbor HR since this page opened. The page now shows the update as it is; review it again.'));
  });

  it('says when the record is already on the newest version', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/template-update`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(harbor());
    await harness.fixture.whenStable();

    expect(words(harness.routeNativeElement!.querySelector('h1'))).toBe('Harbor HR is up to date');
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/edit/edit-page.spec.ts --include src/app/records/record-page.spec.ts --include src/app/records/template-diff.spec.ts --include src/app/records/template-update-page.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./template-diff"
```

- [ ] **Step 3: Implement**

In `client/src/app/app.routes.ts`, replace:

```ts
const recordPage = () => import('./records/record-page').then((m) => m.RecordPage);
const editPage = () => import('./records/edit/edit-page').then((m) => m.EditPage);

/**
```

with:

```ts
const recordPage = () => import('./records/record-page').then((m) => m.RecordPage);
const editPage = () => import('./records/edit/edit-page').then((m) => m.EditPage);
const templateUpdate = () => import('./records/template-update-page').then((m) => m.TemplateUpdatePage);

/**
```

In `client/src/app/app.routes.ts`, replace:

```ts
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System' },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component' },
      { path: 'components/:id/edit', loadComponent: editPage, data: { kind: 'component' }, title: 'Edit component', canDeactivate: [unsavedChangesGuard] },
      { path: 'knowledge', loadComponent: () => import('./knowledge/knowledge-list').then((m) => m.KnowledgeList), title: 'Knowledge' },
      {
```

with:

```ts
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System' },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/template-update', loadComponent: templateUpdate, data: { kind: 'system' }, title: 'Template update' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component' },
      { path: 'components/:id/edit', loadComponent: editPage, data: { kind: 'component' }, title: 'Edit component', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id/template-update', loadComponent: templateUpdate, data: { kind: 'component' }, title: 'Template update' },
      { path: 'knowledge', loadComponent: () => import('./knowledge/knowledge-list').then((m) => m.KnowledgeList), title: 'Knowledge' },
      {
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
                <div class="notice__k"><span class="notice__big">{{ errors().length }}</span><span class="notice__small">To fix</span></div>
                <div class="notice__txt">
                  <h2 id="errors-title" tabindex="-1">{{ r.name }} wasn’t saved. {{ errors().length === 1 ? '1 value needs' : errors().length + ' values need' }} fixing.</h2>
                  <p>{{ changes().length === 1 ? 'Your change is still here.' : 'Your ' + changes().length + ' changes are still here.' }} Fix {{ errors().length === 1 ? 'this value' : 'these values' }}, then save again.</p>
                  <ul class="plist plist--err">
                    @for (shown of errors(); track $index) {
```

with:

```html
                <div class="notice__k"><span class="notice__big">{{ errors().length }}</span><span class="notice__small">To fix</span></div>
                <div class="notice__txt">
                  @if (upgraded(); as up) {
                    <h2 id="errors-title" tabindex="-1">{{ r.name }} now uses {{ up.templateName }} v{{ up.to }}. {{ countWord(errors().length) }} {{ errors().length === 1 ? 'value breaks' : 'values break' }} its rules.</h2>
                    <p>The update is saved. Fix {{ errors().length === 1 ? 'this value' : 'these values' }}, then save:</p>
                  } @else {
                    <h2 id="errors-title" tabindex="-1">{{ r.name }} wasn’t saved. {{ errors().length === 1 ? '1 value needs' : errors().length + ' values need' }} fixing.</h2>
                    <p>{{ changes().length === 1 ? 'Your change is still here.' : 'Your ' + changes().length + ' changes are still here.' }} Fix {{ errors().length === 1 ? 'this value' : 'these values' }}, then save again.</p>
                  }
                  <ul class="plist plist--err">
                    @for (shown of errors(); track $index) {
```

In `client/src/app/records/edit/edit-page.html`, replace:

```html
                    }
                  </ul>
                </div>
              </section>
```

with:

```html
                    }
                  </ul>
                  @if (upgraded(); as up) {
                    @if (up.moved.length > 0) {
                      <p class="notice__note">
                        {{ countWord(up.moved.length) }} {{ up.moved.length === 1 ? 'value' : 'values' }} moved to fields added to this record only: {{ movedText() }}. They are marked “This record only” below.
                      </p>
                    }
                  }
                </div>
              </section>
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
import { EditSectionView } from './edit-section';
import { type PathName, type PlacedError, type ServerError, describePath, isServerError, placeErrors, standing } from './error-paths';
import { IdentitySection } from './identity-section';
import { LeaveDialog } from './leave-dialog';
```

with:

```ts
import { EditSectionView } from './edit-section';
import { type PathName, type PlacedError, type ServerError, describePath, isServerError, placeErrors, standing } from './error-paths';
import { type UpgradeOutcome, countWord } from '../template-update-page';
import { IdentitySection } from './identity-section';
import { LeaveDialog } from './leave-dialog';
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
  protected readonly identityKey = IDENTITY.key;

  /** Opened straight after Create (the create dialog says so): the page says the record is new. */
  protected readonly created = signal(inject(Handover).take<boolean>(inject(ActivatedRoute).snapshot.paramMap.get('id'), 'created') === true);
```

with:

```ts
  protected readonly identityKey = IDENTITY.key;

  /** Opened straight after a template update whose values break the new rules: those values are marked. */
  protected readonly upgraded = signal(inject(Handover).take<UpgradeOutcome>(inject(ActivatedRoute).snapshot.paramMap.get('id'), 'upgraded'));
  protected readonly countWord = countWord;

  /** "Contract number (NW-22-0193) and License model": the values a template update moved. */
  protected readonly movedText = computed(() => {
    const moved = (this.upgraded()?.moved ?? []).map((m) => (m.value ? `${m.label} (${m.value})` : m.label));
    return moved.length <= 1 ? (moved[0] ?? '') : `${moved.slice(0, -1).join(', ')} and ${moved.at(-1)}`;
  });

  /** Opened straight after Create (the create dialog says so): the page says the record is new. */
  protected readonly created = signal(inject(Handover).take<boolean>(inject(ActivatedRoute).snapshot.paramMap.get('id'), 'created') === true);
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
    }

    return this.created() ? `Created just now by ${record.createdBy}` : `Last saved ${ago(-daysFrom(this.now(), record.updatedAt))} by ${record.updatedBy}`;
  });
```

with:

```ts
    }

    return this.created()
      ? `Created just now by ${record.createdBy}`
      : this.upgraded()
        ? `Updated just now by ${record.updatedBy}`
        : `Last saved ${ago(-daysFrom(this.now(), record.updatedAt))} by ${record.updatedBy}`;
  });
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
    const draft = recordDraft(record, this.types);
    this.baseline.set(record);
    this.start.set(draft);
    this.draft.set(copyDraft(draft));
    this.placed.set([]);
  }
```

with:

```ts
    const draft = recordDraft(record, this.types);
    const first = this.baseline() === null;
    this.baseline.set(record);
    this.start.set(draft);
    this.draft.set(copyDraft(draft));
    this.placed.set([]);
    // The values a template update found breaking the new rules are marked, as a refused save's are.
    const upgraded = this.upgraded();
    if (first && upgraded && Object.keys(upgraded.errors).length > 0) {
      this.placed.set(placeErrors(this.form, upgraded.errors));
      this.focusLater('#errors-title');
    }
  }
```

In `client/src/app/records/edit/edit-page.ts`, replace:

```ts
    this.failure.set(null);
    this.placed.set([]);
    try {
      // A new secret with nothing but its value would be left out of the record, and its value would have nowhere to go.
```

with:

```ts
    this.failure.set(null);
    this.placed.set([]);
    this.upgraded.set(null);
    try {
      // A new secret with nothing but its value would be left out of the record, and its value would have nowhere to go.
```

In `client/src/app/records/record-page.html`, replace:

```html
    }

    @if (r.isArchived) {
      <div class="arch" role="region" aria-labelledby="arch-title">
```

with:

```html
    }

    @if (upgraded(); as up) {
      <section class="notice notice--go" aria-labelledby="done-title">
        <div class="notice__k" aria-hidden="true">
          <span class="notice__rev"><span class="notice__big old">{{ up.from }}</span><app-icon name="arrow" /><span class="notice__big">{{ up.to }}</span></span>
          <span class="notice__small">Updated</span>
        </div>
        <div class="notice__txt">
          <h2 id="done-title" tabindex="-1">{{ r.name }} now uses {{ up.templateName }} v{{ up.to }}</h2>
          @if (up.moved.length > 0) {
            <p>{{ countWord(up.moved.length) }} {{ up.moved.length === 1 ? 'value' : 'values' }} moved to fields added to this record only, so nothing was lost:</p>
            <ul class="plist">
              @for (moved of up.moved; track moved.key) {
                <li>
                  <strong><span class="chgpath">{{ moved.where }}</span>{{ ' ' }}{{ moved.label }}</strong>
                  <span class="msg">
                    @if (moved.value) {
                      <span class="val">{{ moved.value }}</span> ·
                    }
                    {{ moved.why }}
                  </span>
                </li>
              }
            </ul>
          } @else {
            <p>No value had to move, so nothing was lost.</p>
          }
          @if (up.empty.length > 0) {
            <p class="notice__note">
              {{ countWord(up.empty.length) }} new {{ up.empty.length === 1 ? 'field is' : 'fields are' }} empty: {{ up.empty.length === 1 ? up.empty[0] : up.empty.slice(0, -1).join(', ') + ' and ' + up.empty.at(-1) }}.
            </p>
          }
        </div>
        <div class="notice__act">
          @if (up.empty.length > 0 && canEdit()) {
            <a class="btn" [routerLink]="['/' + (r.kind === 'system' ? 'systems' : 'components'), r.id, 'edit']"><app-icon name="edit" />Fill in the new fields</a>
          }
          <button class="btn btn--quiet" type="button" (click)="upgraded.set(null)">Dismiss</button>
        </div>
      </section>
    } @else if (newerTemplate()) {
      <section class="notice" aria-labelledby="tu-notice-title">
        <div class="notice__k" aria-hidden="true">
          <span class="notice__rev"><span class="notice__big old">{{ r.templateVersion }}</span><app-icon name="arrow" /><span class="notice__big">{{ r.templateCurrentVersion }}</span></span>
          <span class="notice__small">Template version</span>
        </div>
        <div class="notice__txt">
          <h2 id="tu-notice-title">{{ r.templateName }} has a newer version</h2>
          <p>
            {{ r.name }} uses version {{ r.templateVersion }}. Version {{ r.templateCurrentVersion }} {{ updateSummary() }}. See what it changes on {{ r.name }} before you accept;
            no values are lost.
          </p>
        </div>
        <div class="notice__act">
          <a class="btn" [routerLink]="['/' + (r.kind === 'system' ? 'systems' : 'components'), r.id, 'template-update']"><app-icon name="template" />Review template update</a>
        </div>
      </section>
    }

    @if (r.isArchived) {
      <div class="arch" role="region" aria-labelledby="arch-title">
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { ActivatedRoute, NavigationSkipped, Router, RouterLink } from '@angular/router';
import { filter } from 'rxjs';
import { type AddedReview, apiBase, type Attachment, type KnowledgeEntry, type RecordLink, type RecordResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { FIELD_TYPE_REGISTRY } from '../fields/field-type';
```

with:

```ts
import { ActivatedRoute, NavigationSkipped, Router, RouterLink } from '@angular/router';
import { filter } from 'rxjs';
import { type AddedReview, apiBase, type Attachment, type KnowledgeEntry, type RecordLink, type RecordResponse, type TemplateVersion } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { FIELD_TYPE_REGISTRY } from '../fields/field-type';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { RecordContext } from '../fields/record-context';
import { formatDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
```

with:

```ts
import { RecordContext } from '../fields/record-context';
import { formatDay } from '../shared/dates';
import { Handover } from '../shared/handover';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { RecordSection } from './record-section';
import { ReviewDialog } from './review-dialog';

export type RecordKind = 'system' | 'component';
```

with:

```ts
import { RecordSection } from './record-section';
import { ReviewDialog } from './review-dialog';
import { templateChanges } from './template-diff';
import { type UpgradeOutcome, countWord } from './template-update-page';

export type RecordKind = 'system' | 'component';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
  });

  /** Set once this page's record has been marked reviewed; another record starts afresh. */
  protected readonly reviewedToday = linkedSignal({ source: () => this.id(), computation: () => false });
```

with:

```ts
  });

  /** Its template has a newer version an Editor can review (spec 2, section 3, "Template upgrade"). */
  protected readonly newerTemplate = computed(() => {
    const record = this.loaded();
    return !!record && this.canEdit() && !record.isArchived && record.templateCurrentVersion > record.templateVersion;
  });

  private readonly fromVersion = httpResource<TemplateVersion>(() => {
    const record = this.loaded();
    return record && this.newerTemplate() ? `${apiBase}/templates/${record.templateId}/versions/${record.templateVersion}` : undefined;
  });

  private readonly toVersion = httpResource<TemplateVersion>(() => {
    const record = this.loaded();
    return record && this.newerTemplate() ? `${apiBase}/templates/${record.templateId}/versions/${record.templateCurrentVersion}` : undefined;
  });

  /** "adds 3 fields, removes 2 and changes 5", once both versions have arrived. */
  protected readonly updateSummary = computed(() => {
    const record = this.loaded();
    const from = this.fromVersion.hasValue() ? this.fromVersion.value() : undefined;
    const to = this.toVersion.hasValue() ? this.toVersion.value() : undefined;
    if (!record || !from || !to) {
      return 'changes some fields';
    }

    const changes = templateChanges(record, from, to, this.types);
    const parts = [
      changes.added.length > 0 ? `adds ${changes.added.length === 1 ? '1 field' : `${changes.added.length} fields`}` : null,
      changes.removed.length > 0 ? `removes ${changes.removed.length}` : null,
      changes.changed.length > 0 ? `changes ${changes.changed.length}` : null,
    ].filter((part): part is string => part !== null);
    return parts.length === 0 ? 'changes no fields' : parts.length === 1 ? parts[0]! : `${parts.slice(0, -1).join(', ')} and ${parts.at(-1)}`;
  });

  /** Just updated to a newer template version (the template update page says so): what moved, what is empty. */
  protected readonly upgraded = signal(inject(Handover).take<UpgradeOutcome>(inject(ActivatedRoute).snapshot.paramMap.get('id'), 'upgraded'));
  protected readonly countWord = countWord;

  /** Set once this page's record has been marked reviewed; another record starts afresh. */
  protected readonly reviewedToday = linkedSignal({ source: () => this.id(), computation: () => false });
```

In `client/src/app/records/record-page.ts`, replace:

```ts
    });

    // An address with #sec-… or #kb-… goes to that section or entry once it is on the page. The outline is read so a
    // section that arrives later (links, attachments, knowledge entries) is still reached.
```

with:

```ts
    });

    // After a template update, its notice has the focus once it is on the page.
    let toldUpgraded = false;
    afterRenderEffect(() => {
      if (this.loaded() && this.upgraded() && !toldUpgraded) {
        toldUpgraded = true;
        untracked(() => this.host.nativeElement.querySelector<HTMLElement>('#done-title')?.focus({ preventScroll: true }));
      }
    });

    // An address with #sec-… or #kb-… goes to that section or entry once it is on the page. The outline is read so a
    // section that arrives later (links, attachments, knowledge entries) is still reached.
```

In `client/src/app/records/record-plate.ts`, replace:

```ts
    const template = this.templates.find(r.templateId);
    const type: Cell = { kind: 'text', label: 'Type', value: r.typeCode ? this.lookups.label('SystemType', r.typeCode) : 'Not set', sub: null };
    const templateCell: Cell = { kind: 'text', label: 'Template', value: `${r.templateName} (v${r.templateVersion})`, sub: template?.description ?? null };
    // As in the samples: pinned fields lead the first row with type and template; without them the owner does.
    const first = pinned.length > 0 ? [...pinned, type, templateCell, this.ownerCell()] : [this.ownerCell(), type, templateCell];
```

with:

```ts
    const template = this.templates.find(r.templateId);
    const type: Cell = { kind: 'text', label: 'Type', value: r.typeCode ? this.lookups.label('SystemType', r.typeCode) : 'Not set', sub: null };
    const newer = r.templateCurrentVersion > r.templateVersion ? `Version ${r.templateCurrentVersion} is available` : null;
    const templateCell: Cell = { kind: 'text', label: 'Template', value: `${r.templateName} (v${r.templateVersion})`, sub: newer ?? template?.description ?? null };
    // As in the samples: pinned fields lead the first row with type and template; without them the owner does.
    const first = pinned.length > 0 ? [...pinned, type, templateCell, this.ownerCell()] : [this.ownerCell(), type, templateCell];
```

Create `client/src/app/records/template-diff.ts`:

```ts
import type { RecordResponse, Schemas, TemplateVersion } from '../api/types';
import { cleanValue } from '../fields/drafts';
import type { FieldTypes } from '../fields/field-type';
import { columnsOf } from '../fields/types/table';
import { summaryLines } from './edit/summaries';

type FieldDefinition = Schemas['FieldDefinitionResponse'];
type SectionDefinition = Schemas['SectionDefinitionResponse'];

/**
 * The sections and fields every template has (spec 1, 4.2; CoreFields.cs). A version's definition lists them only when
 * it changes their label, help, order, required or pinned flag, so two versions are compared with them filled in.
 */
const CORE_SECTIONS: readonly SectionDefinition[] = [
  { key: 'overview', title: 'Overview', order: 10 },
  { key: 'environments', title: 'Environments', order: 20 },
  { key: 'supportContacts', title: 'Support contacts', order: 30 },
];

const CORE_FIELDS: readonly FieldDefinition[] = [
  { key: 'longDescription', section: 'overview', label: 'Long description', type: 'richText', settings: null, help: null, required: false, order: 10, pinned: false },
  { key: 'environments', section: 'environments', label: 'Servers', type: 'list', settings: { itemType: 'server' }, help: null, required: false, order: 10, pinned: false },
  { key: 'supportContacts', section: 'supportContacts', label: 'Support contacts', type: 'list', settings: { itemType: 'contact' }, help: null, required: false, order: 10, pinned: false },
];

/** A version's sections and fields with the core ones filled in (as the server's CoreFields.WithCore does). */
function effective(version: Pick<TemplateVersion, 'sections' | 'fields'>): { sections: Map<string, SectionDefinition>; fields: Map<string, FieldDefinition> } {
  const sections = new Map(version.sections.map((s) => [s.key, s]));
  for (const core of CORE_SECTIONS) {
    if (!sections.has(core.key)) {
      sections.set(core.key, core);
    }
  }

  const fields = new Map<string, FieldDefinition>();
  for (const field of version.fields) {
    const core = CORE_FIELDS.find((c) => c.key === field.key);
    fields.set(field.key, core ? { ...core, label: field.label, help: field.help, order: field.order, required: field.required, pinned: field.pinned } : field);
  }

  for (const core of CORE_FIELDS) {
    if (!fields.has(core.key)) {
      fields.set(core.key, core);
    }
  }

  return { sections, fields };
}

/** The kinds of effect a change has on the record's value, as the template change notice labels them. */
export type EffectKind = 'fill' | 'keep' | 'move';

/** What the update does to the record's value of one field. */
export interface Effect {
  readonly kind: EffectKind;
  /** "Starts empty", "Value stays", "Moves to this record only", "Takes over Harbor HR’s own field", "Nothing to keep". */
  readonly label: string;
  readonly text: string;
  /** The value, in one line, when the effect shows it. */
  readonly value: string | null;
}

/** An attribute that changed between the versions ("Label: Vendor name → Vendor"). */
export interface AttributeChange {
  readonly name: string;
  readonly before: string;
  readonly after: string;
}

/** One row of the change notice. */
export interface FieldChange {
  readonly key: string;
  readonly label: string;
  readonly type: string;
  /** Where the field is: its section in the new version (added, changed) or the old one (removed). */
  readonly section: string;
  /** Added with a section of its own: "Operations, a new section". */
  readonly newSection: boolean;
  readonly attributes: readonly AttributeChange[];
  readonly effect: Effect;
}

/** The template change notice: every field the new version adds, removes or changes, and what each does to the record. */
export interface TemplateChanges {
  readonly added: readonly FieldChange[];
  readonly removed: readonly FieldChange[];
  readonly changed: readonly FieldChange[];
  /** How many of the record's values move to fields added to it only (none are lost). */
  readonly moving: number;
}

const TYPE_NAMES: Readonly<Record<string, string>> = {
  text: 'Text', richText: 'Rich text', number: 'Number', date: 'Date', checkbox: 'Checkbox', url: 'URL', ipAddress: 'IP address',
  hostName: 'Host name', externalReference: 'Reference', recordLink: 'Link to a system', attachment: 'Attachment', contact: 'Contact',
  server: 'Server', certificate: 'Certificate', secret: 'Secret', list: 'List', table: 'Table',
};

/** A type as the notice names it: "Rich text", "Reference". */
export function typeName(type: string): string {
  return TYPE_NAMES[type] ?? type;
}

/** The short code of a type on the notice ("TEXT", "URL", "REFERENCE"), as the sample prints them. */
export function typeCode(type: string): string {
  return typeName(type).toUpperCase();
}

const yesNo = (value: boolean) => (value ? 'Yes' : 'No');

/**
 * Whether a value of one field fits another, as the server decides when it updates a record (`FieldShape.SameShape`):
 * the same type, a list of the same item type, or a table that keeps every column with its type. When it doesn't, the
 * value moves to a field of the record's own.
 */
export function sameShape(a: FieldDefinition, b: FieldDefinition): boolean {
  if (a.type !== b.type) {
    return false;
  }

  if (a.type === 'list') {
    return (a.settings?.['itemType'] ?? null) === (b.settings?.['itemType'] ?? null);
  }

  if (a.type === 'table') {
    const later = new Map(columnsOf(b).map((column) => [column.key, column.type]));
    return columnsOf(a).every((column) => later.get(column.key) === column.type);
  }

  return true;
}

/** "List · Server", "Table", "URL": a field's type as the notice names it, a list with its items' type. */
function shapeName(field: FieldDefinition): string {
  const item = field.type === 'list' ? field.settings?.['itemType'] : undefined;
  return typeof item === 'string' ? `List · ${typeName(item)}` : typeName(field.type);
}

/**
 * Compares the record's template version with the newest one (both from `GET templates/{id}/versions/{v}`; spec 2,
 * section 3, "Template upgrade") and says, field by field, what accepting does to this record: added fields start empty
 * or take over a field the record already has of its own; removed fields with a value move to fields added to the
 * record only (spec 1, 4.3: no data is lost); changed labels, sections, help and required flags keep the value, and a
 * field whose type differs (a key removed and added again) moves its value to a field of the record's own.
 */
export function templateChanges(record: Pick<RecordResponse, 'name' | 'values' | 'extraFields'>, from: TemplateVersion, to: TemplateVersion, types: FieldTypes): TemplateChanges {
  const before = effective(from);
  const after = effective(to);
  const name = record.name;
  const valueOf = (field: FieldDefinition) => summaryLines(field, record.values[field.key], types).join(' · ') || null;
  const has = (field: FieldDefinition) => cleanValue(record.values[field.key]) !== null;
  const titleIn = (map: Map<string, SectionDefinition>, key: string) => map.get(key)?.title ?? key;

  const added: FieldChange[] = [];
  const removed: FieldChange[] = [];
  const changed: FieldChange[] = [];
  let moving = 0;

  for (const field of after.fields.values()) {
    if (before.fields.has(field.key)) {
      continue;
    }

    const own = record.extraFields.find((f) => f.key === field.key);
    let effect: Effect;
    if (own && sameShape(own, field)) {
      effect = { kind: 'keep', label: `Takes over ${name}’s own field`, text: `${name} already has a ${own.label} field of its own. It becomes this template field, and its value stays:`, value: valueOf(own) };
    } else if (own && has(own)) {
      moving++;
      effect = { kind: 'move', label: 'Moves to this record only', text: `${name} has a field of its own with this key, of another type. Its value moves to a field added to ${name} only, and this one starts empty:`, value: valueOf(own) };
    } else {
      effect = { kind: 'fill', label: 'Starts empty', text: field.help ?? 'Fill it in after the update.', value: null };
    }

    added.push({ key: field.key, label: field.label, type: field.type, section: titleIn(after.sections, field.section), newSection: !before.sections.has(field.section), attributes: [], effect });
  }

  for (const field of before.fields.values()) {
    if (after.fields.has(field.key)) {
      continue;
    }

    const effect: Effect = has(field)
      ? { kind: 'move', label: 'Moves to this record only', text: `Its value stays in ${titleIn(before.sections, field.section)}, as a field added to ${name} only:`, value: valueOf(field) }
      : { kind: 'fill', label: 'Nothing to keep', text: `Empty on ${name}, so the field simply goes.`, value: null };
    if (effect.kind === 'move') {
      moving++;
    }

    removed.push({ key: field.key, label: field.label, type: field.type, section: titleIn(before.sections, field.section), newSection: false, attributes: [], effect });
  }

  for (const field of after.fields.values()) {
    const old = before.fields.get(field.key);
    if (!old) {
      continue;
    }

    const attributes: AttributeChange[] = [];
    if (old.label !== field.label) {
      attributes.push({ name: 'Label', before: old.label, after: field.label });
    }

    if (old.section !== field.section) {
      attributes.push({ name: 'Section', before: titleIn(before.sections, old.section), after: titleIn(after.sections, field.section) });
    }

    if ((old.help ?? '') !== (field.help ?? '')) {
      attributes.push({ name: 'Help', before: old.help ?? 'None', after: field.help ?? 'None' });
    }

    if (old.required !== field.required) {
      attributes.push({ name: 'Required', before: yesNo(old.required), after: yesNo(field.required) });
    }

    const retyped = !sameShape(old, field);
    if (retyped) {
      attributes.push({ name: 'Type', before: shapeName(old), after: shapeName(field) });
    }

    if (attributes.length === 0) {
      continue;
    }

    let effect: Effect;
    if (retyped && has(old)) {
      moving++;
      effect = { kind: 'move', label: 'Moves to this record only', text: `The new type can’t hold the current value, so it moves to a field added to ${name} only, and the template field starts empty:`, value: valueOf(old) };
    } else if (!field.required || old.required || !has(field)) {
      const section = attributes.find((a) => a.name === 'Section');
      effect =
        field.required && !old.required
          ? { kind: 'fill', label: 'Starts empty', text: `${name} has no value yet, so it counts as incomplete until one is filled in.`, value: null }
          : section
            ? { kind: 'keep', label: 'Value stays', text: `It shows under ${section.after} instead${has(field) ? ':' : '.'}`, value: has(field) ? valueOf(field) : null }
            : { kind: 'keep', label: 'Value stays', text: attributes.some((a) => a.name === 'Label') ? `${name}’s value keeps its place under the new label.` : `${name}’s value stays as it is.`, value: null };
    } else {
      effect = { kind: 'keep', label: 'Value stays', text: `${name} has a value, so the new requirement is already met:`, value: valueOf(field) };
    }

    changed.push({ key: field.key, label: field.label, type: field.type, section: titleIn(after.sections, field.section), newSection: false, attributes, effect });
  }

  return { added, removed, changed, moving };
}
```

Create `client/src/app/records/template-update-page.ts`:

```ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import { apiBase, type RecordResponse, type TemplateVersion } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { FIELD_TYPE_REGISTRY } from '../fields/field-type';
import { provideFieldTypes } from '../fields/field-types';
import { formatMoment } from '../shared/dates';
import { Handover } from '../shared/handover';
import { Icon } from '../shared/icon';
import { actionFailure, conflictOf, isNotFound, loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { summaryLines } from './edit/summaries';
import { type RecordKind, RecordsService } from './records.service';
import { type FieldChange, templateChanges, typeCode } from './template-diff';

/** What the record and edit pages are told after an update (`Handover`, `upgraded`): what moved, what is empty, what to fix. */
export interface UpgradeOutcome {
  readonly templateName: string;
  readonly from: number;
  readonly to: number;
  /** Values that moved to fields added to the record only: where, which field, the value and why. */
  readonly moved: readonly { readonly key: string; readonly where: string; readonly label: string; readonly value: string | null; readonly why: string }[];
  /** The new fields that start empty. */
  readonly empty: readonly string[];
  /** Values that break the new version's rules, by path (the edit page opens with them). */
  readonly errors: Readonly<Record<string, readonly string[]>>;
}

/** "Two", for the notices' counts. */
export function countWord(count: number): string {
  return ['No', 'One', 'Two', 'Three', 'Four', 'Five', 'Six', 'Seven', 'Eight', 'Nine', 'Ten'][count] ?? String(count);
}

/**
 * "Review template update" (/systems/:id/template-update, /components/:id/template-update; spec 2, section 3): the
 * approved change notice. It reads the record and both template versions, says field by field what moving the record
 * to the newest version does to its values (template-diff.ts: nothing is lost), and accepts with `upgrade-template`.
 * Then the record's page opens and lists the values that moved; or, when values break the new rules, the edit page
 * opens with them marked.
 */
@Component({
  selector: 'app-template-update-page',
  imports: [Icon, RouterLink],
  providers: [provideFieldTypes()],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (notFound()) {
      <section class="screen" aria-labelledby="tu-missing">
        <div class="reg">
          <div class="regmsg">
            <span class="slot" aria-hidden="true">?</span>
            <div class="regmsg__body">
              <h1 class="page-title" id="tu-missing" tabindex="-1" data-focus>This record doesn’t exist or was deleted</h1>
              <div class="actions"><a class="btn btn--primary" routerLink="/systems"><app-icon name="systems" />Go to Systems</a></div>
            </div>
          </div>
        </div>
      </section>
    } @else if (problem(); as problem) {
      <section class="screen" aria-labelledby="tu-failed">
        <div class="reg">
          <div class="regmsg">
            <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
            <div class="regmsg__body" role="alert">
              <h1 class="page-title" id="tu-failed" tabindex="-1" data-focus>The template update didn’t load</h1>
              <p>{{ problem }}</p>
              <div class="actions"><button class="btn" type="button" (click)="reload()"><app-icon name="retry" />Try again</button></div>
            </div>
          </div>
        </div>
      </section>
    } @else if (loaded(); as record) {
      <section class="screen" aria-labelledby="tu-title">
        <nav class="crumbs" aria-label="Breadcrumb">
          <a routerLink="/systems">Systems</a>
          @if (record.kind === 'component' && record.systemId) {
            <app-icon name="chev" size="xs" /><a [routerLink]="['/systems', record.systemId]">{{ record.systemName }}</a>
          }
          <app-icon name="chev" size="xs" /><a [routerLink]="recordLink()">{{ record.name }}</a>
          <app-icon name="chev" size="xs" /><span aria-current="page">Template update</span>
        </nav>

        @if (record.templateVersion >= record.templateCurrentVersion) {
          <div class="reg">
            <div class="regmsg">
              <span class="slot" aria-hidden="true"><app-icon name="check" size="md" /></span>
              <div class="regmsg__body">
                <h1 class="page-title" id="tu-title" tabindex="-1" data-focus>{{ record.name }} is up to date</h1>
                <p>It uses version {{ record.templateVersion }} of {{ record.templateName }}, the newest.</p>
                <div class="actions"><a class="btn btn--primary" [routerLink]="recordLink()">View {{ record.kind === 'system' ? 'record' : 'component' }}</a></div>
              </div>
            </div>
          </div>
        } @else if (!view()) {
          <p class="muted" role="status">Loading the two versions…</p>
        } @else {
          @let v = view()!;
          <header class="ecn">
            <div class="plate__strip" aria-hidden="true"><span>VITALS · Template change notice</span><span>{{ v.record.templateName }} · published {{ published() }}</span></div>
            <div class="ecn__body">
              <div class="ecn__rev" role="img" [attr.aria-label]="'From version ' + v.from.version + ' to version ' + v.to.version">
                <span class="ecn__rev-k">Version</span>
                <span class="ecn__vers"><span class="ecn__v ecn__v--old">{{ v.from.version }}</span><app-icon name="arrow" /><span class="ecn__v">{{ v.to.version }}</span></span>
                <span class="ecn__rev-k">{{ v.record.name }} → v{{ v.to.version }}</span>
              </div>
              <div class="ecn__main">
                <div class="ecn__title">
                  <p class="eyebrow">{{ v.record.name }} · {{ v.record.templateName }}</p>
                  <h1 id="tu-title" tabindex="-1" data-focus>Review template update</h1>
                  <p class="plate__desc">
                    Version {{ v.to.version }} of {{ v.record.templateName }} changes some fields. {{ v.record.name }} is on version {{ v.from.version }}. This is
                    what moving it to version {{ v.to.version }} does to {{ v.record.name }}, field by field.
                  </p>
                </div>
                <dl class="ecn__grid">
                  <div class="cell"><dt class="label">Fields added</dt><dd>{{ v.changes.added.length }}<small>{{ addedNote() }}</small></dd></div>
                  <div class="cell"><dt class="label">Fields removed</dt><dd>{{ v.changes.removed.length }}<small>{{ movedNote(v.changes.removed, 'to this record only') }}</small></dd></div>
                  <div class="cell"><dt class="label">Fields changed</dt><dd>{{ v.changes.changed.length }}<small>{{ movedNote(v.changes.changed, 'for a new type') }}</small></dd></div>
                  <div class="cell">
                    <dt class="label">{{ v.record.name }}’s values</dt>
                    <dd>All kept<small>{{ v.changes.moving === 0 ? 'None move' : v.changes.moving === 1 ? '1 moves to a field added to this record only' : v.changes.moving + ' move to fields added to this record only' }}</small></dd>
                  </div>
                </dl>
              </div>
            </div>
          </header>

          <div class="lossless">
            <app-icon name="check" size="md" />
            <div>
              <strong>Nothing on {{ v.record.name }} is lost.</strong>Values in removed fields, and values a field’s new type can’t hold, stay on {{ v.record.name }} as fields added
              to this record only, marked “This record only”.
            </div>
          </div>

          @if (failure(); as failure) {
            <p class="dlg-err" role="alert" id="tu-failure" tabindex="-1"><app-icon name="alert" /><span>{{ failure }}</span></p>
          }

          @for (table of tables(); track table.id) {
            @if (table.rows.length > 0) {
              <section class="rsec" [attr.aria-labelledby]="'h-' + table.id">
                <div class="rsec__head"><h2 class="rsec__title" [id]="'h-' + table.id">{{ table.title }}</h2><span class="count">{{ table.rows.length }}</span></div>
                <div class="rsec__body rsec__body--flush">
                  <table class="chg">
                    <colgroup><col class="c-mark" /><col class="c-field" /><col /></colgroup>
                    <thead>
                      <tr><th scope="col"><span class="sr-only">Change</span></th><th scope="col">{{ table.head }}</th><th scope="col">What happens on {{ v.record.name }}</th></tr>
                    </thead>
                    <tbody>
                      @for (row of table.rows; track row.key) {
                        <tr>
                          <td class="mk" [class]="'mk mk--' + table.mark">
                            <span class="mkblk" aria-hidden="true">{{ table.symbol }}</span><span class="sr-only">{{ table.spoken }}</span>
                          </td>
                          <th scope="row">
                            <span class="chg__name">{{ row.label }}</span>
                            <span class="chg__meta"><span class="tcode">{{ code(row.type) }}</span>{{ row.section }}{{ row.newSection ? ', a new section' : '' }}</span>
                            @if (row.attributes.length > 0) {
                              <dl class="attrs">
                                @for (attribute of row.attributes; track attribute.name) {
                                  <dt class="label">{{ attribute.name }}</dt>
                                  <dd><del>{{ attribute.before }}</del><app-icon name="arrow" size="xs" /><ins>{{ attribute.after }}</ins></dd>
                                }
                              </dl>
                            }
                          </th>
                          <td class="chg__eff">
                            <div class="effect">
                              <span class="effect__k" [class]="'effect__k effect__k--' + row.effect.kind">
                                @if (row.effect.kind === 'keep') {
                                  <app-icon name="check" size="xs" />
                                } @else if (row.effect.kind === 'move') {
                                  <app-icon name="arrow" size="xs" />
                                }
                                {{ row.effect.label }}
                              </span>
                              <span>
                                {{ row.effect.text }}
                                @if (row.effect.value) {
                                  <span class="val">{{ row.effect.value }}</span>
                                }
                              </span>
                            </div>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              </section>
            }
          }

          <div class="savebar" role="region" aria-label="Accept the update">
            <div class="savebar__status">
              @if (accepting()) {
                <span class="dirty"><span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Moving {{ v.record.name }} to version {{ v.to.version }}</span>
              } @else {
                <span>Accepting moves only {{ v.record.name }}. Other records on {{ v.record.templateName }} move when their editors accept.</span>
              }
            </div>
            <div class="actions">
              <a class="btn" [routerLink]="recordLink()">Not now</a>
              @if (canEdit() && !v.record.isArchived) {
                <button class="btn btn--primary" type="button" [attr.aria-disabled]="accepting() || null" (click)="accept()">
                  @if (accepting()) {
                    <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>Updating {{ v.record.name }}…</span>
                  } @else {
                    <span>Accept update</span>
                  }
                </button>
              }
            </div>
          </div>
        }
      </section>
    } @else {
      <section class="screen" aria-labelledby="tu-loading">
        <h1 class="sr-only" id="tu-loading" tabindex="-1" data-focus>Loading the template update</h1>
        <p class="muted" role="status">Loading…</p>
      </section>
    }
  `,
})
export class TemplateUpdatePage {
  private readonly records = inject(RecordsService);
  private readonly router = inject(Router);
  private readonly handover = inject(Handover);
  private readonly toasts = inject(ToastService);
  private readonly auth = inject(AuthService);
  private readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly id = input.required<string>();
  readonly kind = input.required<RecordKind>();

  private readonly record = httpResource<RecordResponse>(() => `${apiBase}/${this.kind() === 'system' ? 'systems' : 'components'}/${encodeURIComponent(this.id())}`);

  private readonly fromVersion = httpResource<TemplateVersion>(() => {
    const record = this.record.hasValue() ? this.record.value() : undefined;
    return record && record.templateVersion < record.templateCurrentVersion ? `${apiBase}/templates/${record.templateId}/versions/${record.templateVersion}` : undefined;
  });

  private readonly toVersion = httpResource<TemplateVersion>(() => {
    const record = this.record.hasValue() ? this.record.value() : undefined;
    return record && record.templateVersion < record.templateCurrentVersion ? `${apiBase}/templates/${record.templateId}/versions/${record.templateCurrentVersion}` : undefined;
  });

  protected readonly accepting = signal(false);
  protected readonly failure = signal<string | null>(null);

  protected readonly notFound = computed(() => isNotFound(this.record.error()));
  protected readonly problem = computed(() => {
    const error = this.record.error() ?? this.fromVersion.error() ?? this.toVersion.error();
    return error && !this.notFound() ? loadFailure(error) : null;
  });

  protected readonly canEdit = computed(() => {
    const roles = this.auth.user()?.roles ?? [];
    return roles.includes('Editor') || roles.includes('Administrator');
  });

  protected readonly loaded = computed(() => (this.record.hasValue() ? this.record.value() : undefined));

  /** The record with both versions and what the update changes on it, once all three have arrived. */
  protected readonly view = computed(() => {
    const record = this.loaded();
    const from = this.fromVersion.hasValue() ? this.fromVersion.value() : undefined;
    const to = this.toVersion.hasValue() ? this.toVersion.value() : undefined;
    return record && from && to ? { record, from, to, changes: templateChanges(record, from, to, this.types) } : null;
  });

  protected readonly tables = computed(() => {
    const v = this.view();
    if (!v) {
      return [];
    }

    return [
      { id: 'added', title: 'Fields added', head: `Field in version ${v.to.version}`, mark: 'add', symbol: '+', spoken: 'Added', rows: v.changes.added },
      { id: 'removed', title: 'Fields removed', head: `Field in version ${v.from.version}`, mark: 'del', symbol: '−', spoken: 'Removed', rows: v.changes.removed },
      { id: 'changed', title: 'Fields changed', head: 'Field and what changed', mark: 'chg', symbol: 'Δ', spoken: 'Changed', rows: v.changes.changed },
    ];
  });

  protected readonly published = computed(() => {
    const to = this.view()?.to;
    return to ? formatMoment(to.createdAt) : '';
  });

  protected readonly addedNote = computed(() => {
    const v = this.view();
    const name = v?.record.name ?? '';
    const takes = v?.changes.added.filter((change) => change.effect.label.startsWith('Takes over')).length ?? 0;
    return takes === 0 ? 'Each starts empty' : `${takes} take${takes === 1 ? 's' : ''} over ${name}’s own field${takes === 1 ? '' : 's'}`;
  });

  protected readonly recordLink = computed(() => [this.kind() === 'system' ? '/systems' : '/components', this.id()]);

  constructor() {
    const title = inject(Title);
    effect(() => {
      const record = this.record.hasValue() ? this.record.value() : undefined;
      if (record) {
        title.setTitle(`Template update · ${record.name} · VITALS`);
      }
    });
  }

  protected code(type: string): string {
    return typeCode(type);
  }

  protected movedNote(changes: readonly FieldChange[], how: string): string {
    const moving = changes.filter((change) => change.effect.kind === 'move').length;
    return moving === 0 ? 'No value moves' : `${moving} value${moving === 1 ? ' moves' : 's move'} ${how}`;
  }

  protected reload(): void {
    this.record.reload();
    this.fromVersion.reload();
    this.toVersion.reload();
  }

  /** Accepts the update (POST records/{id}/upgrade-template), then shows what moved or what to fix. */
  protected async accept(): Promise<void> {
    const v = this.view();
    if (!v || this.accepting()) {
      return;
    }

    this.accepting.set(true);
    this.failure.set(null);
    try {
      const result = await this.records.upgradeTemplate(v.record.id, v.record.concurrencyStamp);
      const outcome = this.outcome(v.record, result.record, v.changes, v.from.version, v.to.version, result.errors);
      const fix = Object.values(result.errors).flat().length;
      const target = [this.kind() === 'system' ? '/systems' : '/components', v.record.id, ...(fix > 0 ? ['edit'] : [])];
      this.toasts.show(`Updated ${v.record.name} to ${v.record.templateName} v${v.to.version}.${fix > 0 ? ` ${countWord(fix)} value${fix === 1 ? ' needs' : 's need'} fixing.` : ''}`);
      this.handover.give(v.record.id, 'upgraded', outcome);
      if (!(await this.router.navigate(target))) {
        this.handover.take(v.record.id, 'upgraded');
      }
    } catch (error) {
      const conflict = conflictOf(error);
      this.failure.set(
        conflict?.stamp ? `Someone else changed ${v.record.name} since this page opened. The page now shows the update as it is; review it again.` : actionFailure(error, 'update records to a new template version'),
      );
      if (conflict?.stamp) {
        this.record.reload();
      }

      afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#tu-failure')?.focus(), { injector: this.injector });
    } finally {
      this.accepting.set(false);
    }
  }

  /** What the record and edit pages say afterwards: the values that moved (new fields of the record's own), and why. */
  private outcome(
    before: RecordResponse,
    after: RecordResponse,
    changes: ReturnType<typeof templateChanges>,
    from: number,
    to: number,
    errors: Readonly<Record<string, readonly string[]>>,
  ): UpgradeOutcome {
    const known = new Set(before.extraFields.map((field) => field.key));
    const moved = after.extraFields
      .filter((field) => !known.has(field.key))
      .map((field) => ({
        key: field.key,
        where: after.layout.find((section) => section.key === field.section)?.title ?? field.section,
        label: field.label,
        value: summaryLines(field, after.values[field.key], this.types).join(' · ') || null,
        why: changes.removed.some((change) => change.key === field.key) ? 'Removed from the template.' : 'The template field’s type changed.',
      }));
    const empty = changes.added.filter((change) => change.effect.kind === 'fill').map((change) => change.label);
    return { templateName: before.templateName, from, to, moved, empty, errors };
  }
}
```

In `client/src/styles/edit.css`, replace:

```css
/* A select beside the full-height inputs of a form (the add-field dialog, a link to a system) */
.select--lg select { height: var(--control-h-lg); font-size: var(--fs-base); }
```

with:

```css
/* A select beside the full-height inputs of a form (the add-field dialog, a link to a system) */
.select--lg select { height: var(--control-h-lg); font-size: var(--fs-base); }
/* A notice's closing note (the sample's .note inside a notice, renamed: the app's .note is a message box) */
.notice__note { color: var(--c-steel); font-size: var(--fs-sm); }
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  493 passed (493)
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
  client/src/app/records/record-page.html \
  client/src/app/records/record-page.spec.ts \
  client/src/app/records/record-page.ts \
  client/src/app/records/record-plate.ts \
  client/src/app/records/template-diff.spec.ts \
  client/src/app/records/template-diff.ts \
  client/src/app/records/template-update-page.spec.ts \
  client/src/app/records/template-update-page.ts \
  client/src/styles/edit.css
git commit -m "feat(client): template updates: the record page offers the newer version, the change notice says what it does, and Accept shows what moved or what to fix

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: Archive and restore

The confirmations, the toolbar's Archive and the archived banner's Restore (Decision 13).

**Files:**
- Create: `client/src/app/records/archive-dialog.ts`
- Modify: `client/src/app/records/record-page.html`, `client/src/app/records/record-page.ts`
- Test: `client/src/app/records/record-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
  });

  it('keeps “Edit” from archived records', async () => {
    expect(editLink(await open(harbor({ isArchived: true })))).toBeUndefined();
```

with:

```ts
  });

  it('archives the system with its components after naming them, and restores the same batch', async () => {
    const page = await open();
    const button = (name: string) => [...page.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.trim() === name)!;
    button('Archive system').click();
    await harness.fixture.whenStable();
    const dialog = page.querySelector('app-archive-dialog dialog')!;

    expect(dialog.hasAttribute('open')).toBe(true);
    expect(words(dialog.querySelector('#ar-lede'))).toBe('Harbor HR and its 1 component are archived together, as one batch. They stay readable, and restoring Harbor HR brings both back.');
    expect([...dialog.querySelectorAll('.manifest li')].map((li) => words(li))).toEqual([
      'A Harbor HR Vended System',
      'Payroll export feed Developed · holds svc_harbor_sftp Interface',
    ]);
    expect(words(dialog.querySelector('.callout'))).toBe(
      'Two items expire within 30 days and will get no reminders The certificate harbor.riverton.example expires Oct 15. The secret svc_harbor_sftp on Payroll export feed expires Oct 31.',
    );
    expect(document.activeElement?.textContent?.trim()).toBe('Cancel');

    button('Archive Harbor HR').click();
    const remove = await vi.waitFor(() => http.expectOne({ method: 'DELETE', url: `/api/v1/systems/${HARBOR_ID}` }));
    remove.flush(harbor({ isArchived: true, updatedBy: 'Marcus Lee', updatedAt: '2026-10-03T15:00:00Z' }));
    await vi.waitFor(() => expect(page.querySelector('.arch')).not.toBeNull());
    await harness.fixture.whenStable();

    expect(words(page.querySelector('.arch'))).toBe(
      'Archived This system is archived Marcus Lee archived Harbor HR and its 1 component on Oct 3, 2026. They read as before, but nothing on them can change until they are restored. ' +
        'They are left out of the Systems list unless “Show archived” is on, and out of expiry reminders. Restore',
    );
    expect(show).toHaveBeenCalledWith('Archived Harbor HR and its 1 component.');
    expect(document.activeElement?.id).toBe('arch-title');

    button('Restore').click();
    await harness.fixture.whenStable();
    expect(words(dialog.querySelector('#ar-lede'))).toBe('Restores Harbor HR and the 1 component archived with it.');
    expect(words(dialog.querySelector('.manifest__strip'))).toBe('Archived together on Oct 3, 2026 2 records');
    button('Restore Harbor HR').click();
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/restore` }))).flush(
      { title: 'A system named Harbor HR already exists.', status: 409 },
      { status: 409, statusText: 'Conflict' },
    );
    await vi.waitFor(() => expect(words(dialog.querySelector('.dlg-err'))).toBe('A system named Harbor HR already exists.'));
    expect(dialog.hasAttribute('open')).toBe(true);
  });

  it('keeps “Edit” from archived records', async () => {
    expect(editLink(await open(harbor({ isArchived: true })))).toBeUndefined();
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/record-page.spec.ts 2>&1 | grep -m1 -E "^✘ \[ERROR\]|^ +Tests ")
```

Expected:

```text
      Tests  1 failed | 29 passed (30)
```

The record page's other tests already pass; the new one fails until Step 3.

- [ ] **Step 3: Implement**

Create `client/src/app/records/archive-dialog.ts`:

```ts
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { ComponentNode, RecordResponse } from '../api/types';
import { CLOCK, daysFrom, formatMoment, formatShortDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { actionFailure } from '../shared/problems';
import { TemplatesService } from '../shared/templates.service';
import { countWord } from './template-update-page';
import { RecordsService } from './records.service';
import { WATCH_DAYS } from './record-plate';

/** One line of the manifest: the record, then each component under it. */
interface ManifestRow {
  readonly id: string;
  readonly name: string;
  readonly child: boolean;
  readonly detail: string | null;
  readonly kind: string;
}

/**
 * Archive and restore (spec 2, section 3; the approved archive-and-restore sample). The confirmation names exactly what
 * goes together, as one batch (the record and the components under it, with what each holds), what is kept and what
 * changes, and the certificates and secrets that will get no reminders. Restore brings back the same batch. Cancel has
 * the focus; the API's refusal (a name taken meanwhile, a system still archived) stays in the dialog.
 */
@Component({
  selector: 'app-archive-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let r = record();
    <dialog class="modal" [class.modal--sm]="mode() === 'restore'" #dialog aria-labelledby="ar-title" aria-describedby="ar-lede" (close)="problem.set(null)">
      <form novalidate (submit)="go($event)">
        <div class="modal__head">
          <h2 id="ar-title">{{ mode() === 'archive' ? 'Archive' : 'Restore' }} {{ r.name }}?</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p class="modal__lede" id="ar-lede">{{ lede() }}</p>
          @if (problem(); as problem) {
            <p class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
          }
          <div class="manifest">
            <div class="manifest__strip" aria-hidden="true">
              <span>{{ mode() === 'archive' ? 'Archived together' : 'Archived together on ' + archivedOn() }}</span>
              <span>{{ rows().length === 1 ? '1 record' : rows().length + ' records' }}</span>
            </div>
            <ol [attr.aria-label]="mode() === 'archive' ? 'What will be archived' : 'What will be restored'">
              @for (row of rows(); track row.id) {
                <li [class.mf--child]="row.child">
                  <span class="mf__spine" [class.mf__spine--child]="row.child" [class.hatch]="mode() === 'restore'" aria-hidden="true">{{ row.child ? '' : classCode() }}</span>
                  <span class="mf__name">
                    <strong>{{ row.name }}</strong>
                    @if (mode() === 'archive' && row.detail) {
                      <span>{{ row.detail }}</span>
                    }
                  </span>
                  <span class="mf__kind"><span class="kind">{{ row.kind }}</span></span>
                </li>
              }
            </ol>
          </div>
          @if (mode() === 'archive') {
            <dl class="keepchange">
              <div>
                <dt class="label"><app-icon name="check" size="xs" />Kept as they are</dt>
                <dd>
                  <ul>
                    <li>Every field and value, including stored secret values</li>
                    <li>Links, in both directions</li>
                    <li>Knowledge entries and attachments</li>
                    <li>History, with this archive in it</li>
                  </ul>
                </dd>
              </div>
              <div>
                <dt class="label"><app-icon name="archive" size="xs" />What changes</dt>
                <dd>
                  <ul>
                    <li>{{ rows().length === 1 ? 'It leaves' : 'They leave' }} the Systems list unless “Show archived” is on</li>
                    <li>Nothing on {{ rows().length === 1 ? 'it' : 'them' }} can be edited until {{ rows().length === 1 ? 'it is' : 'they are' }} restored</li>
                    <li>{{ rows().length === 1 ? 'Its' : 'Their' }} certificates and secrets stop counting toward expiry reminders</li>
                  </ul>
                </dd>
              </div>
            </dl>
            @if (soon().length > 0) {
              <div class="callout callout--warn">
                <app-icon name="alert" size="md" />
                <div>
                  <strong>{{ countWord(soon().length) }} {{ soon().length === 1 ? 'item expires' : 'items expire' }} within {{ watchDays }} days and will get no reminders</strong>
                  @for (item of soon(); track $index) {
                    The {{ item.kind }} <span class="mono">{{ item.name }}</span>{{ item.where ? ' on ' + item.where : '' }} {{ item.past ? 'expired' : 'expires' }} {{ item.date }}.
                  }
                </div>
              </div>
            }
          } @else {
            <p>
              {{ rows().length === 1 ? 'It returns' : 'They return' }} to the Systems list, can be edited again, and {{ rows().length === 1 ? 'its' : 'their' }} certificates and
              secrets count toward expiry reminders again.
            </p>
          }
        </div>
        <div class="modal__foot">
          @if (mode() === 'archive') {
            <span class="help">Recorded in {{ r.name }}’s history with your name.</span>
          }
          <button class="btn" type="button" #cancel (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="busy() || null">
            @if (busy()) {
              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>{{ mode() === 'archive' ? 'Archiving…' : 'Restoring…' }}</span>
            } @else {
              <app-icon [name]="mode() === 'archive' ? 'archive' : 'retry'" /><span>{{ mode() === 'archive' ? 'Archive' : 'Restore' }} {{ r.name }}</span>
            }
          </button>
        </div>
      </form>
    </dialog>
  `,
})
export class ArchiveDialog {
  private readonly records = inject(RecordsService);
  private readonly lookups = inject(LookupsService);
  private readonly templates = inject(TemplatesService);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly cancel = viewChild.required<ElementRef<HTMLButtonElement>>('cancel');

  readonly record = input.required<RecordResponse>();

  /** A component's system: its class letter heads the manifest. */
  readonly system = input<RecordResponse | undefined>();

  /** The record after the API archived or restored it. */
  readonly done = output<RecordResponse>();

  protected readonly mode = signal<'archive' | 'restore'>('archive');
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly countWord = countWord;
  protected readonly watchDays = WATCH_DAYS;

  protected readonly classCode = computed(() => this.record().classCode ?? this.system()?.classCode ?? '');
  protected readonly archivedOn = computed(() => formatMoment(this.record().updatedAt));

  protected readonly rows = computed<ManifestRow[]>(() => {
    const r = this.record();
    const holds = (id: string) => {
      const names = r.expiring.filter((item) => item.recordId === id && item.kind !== 'date').map((item) => item.name);
      return names.length > 0 ? `holds ${names.join(', ')}` : null;
    };
    const type = (code: string | null) => (code ? this.lookups.label('SystemType', code) : null);
    const own = r.kind === 'system' ? r.knowledgeEntryCountWithComponents : r.knowledgeEntryCount;
    const entries = own === 0 ? null : `${own === 1 ? '1 knowledge entry' : `${own} knowledge entries`}${r.components.length > 0 && r.knowledgeEntryCountWithComponents > r.knowledgeEntryCount ? ', including its components’' : ''}`;
    const rows: ManifestRow[] = [{ id: r.id, name: r.name, child: false, detail: [type(r.typeCode), entries].filter((p) => p).join(' · ') || null, kind: r.kind === 'system' ? 'System' : r.templateName }];
    const visit = (nodes: readonly ComponentNode[]) => {
      for (const node of nodes) {
        rows.push({ id: node.id, name: node.name, child: true, detail: [type(node.typeCode), holds(node.id)].filter((p) => p).join(' · ') || null, kind: this.templates.find(node.templateId)?.name ?? 'Component' });
        visit(node.children);
      }
    };
    visit(r.components);
    return rows;
  });

  protected readonly lede = computed(() => {
    const name = this.record().name;
    const others = this.rows().length - 1;
    const parts = this.record().kind === 'system' ? 'components' : 'sub-components';
    if (this.mode() === 'restore') {
      return others === 0 ? `Restores ${name}.` : `Restores ${name} and the ${others === 1 ? '1 ' + parts.slice(0, -1) : others + ' ' + parts} archived with it.`;
    }

    return others === 0
      ? `${name} is archived. It stays readable, and restoring ${name} brings it back.`
      : `${name} and its ${others === 1 ? '1 ' + parts.slice(0, -1) : others + ' ' + parts} are archived together, as one batch. They stay readable, and restoring ${name} brings ${others === 1 ? 'both' : `all ${countWord(others + 1).toLowerCase()}`} back.`;
  });

  /** Certificates and secrets that expire within 30 days (or have expired): archiving stops their reminders. */
  protected readonly soon = computed(() => {
    const r = this.record();
    return r.expiring
      .filter((item) => item.kind !== 'date' && daysFrom(this.now(), item.expiresOn) <= WATCH_DAYS)
      .map((item) => ({
        kind: item.kind === 'certificate' ? 'certificate' : 'secret',
        name: item.name,
        where: item.recordId === r.id ? null : item.recordName,
        past: daysFrom(this.now(), item.expiresOn) < 0,
        date: formatShortDay(item.expiresOn),
      }));
  });

  /** Opens the confirmation to archive (or, for an archived record, to restore); Cancel has the focus. */
  open(mode: 'archive' | 'restore'): void {
    this.mode.set(mode);
    this.problem.set(null);
    this.dialog().nativeElement.showModal();
    afterNextRender(() => this.cancel().nativeElement.focus(), { injector: this.injector });
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected async go(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }

    const r = this.record();
    this.busy.set(true);
    this.problem.set(null);
    try {
      const result = this.mode() === 'archive' ? await this.records.archive(r.kind, r.id) : await this.records.restore(r.id);
      this.close();
      this.done.emit(result);
    } catch (error) {
      this.problem.set(actionFailure(error, this.mode() === 'archive' ? 'archive records' : 'restore records'));
    } finally {
      this.busy.set(false);
    }
  }
}
```

In `client/src/app/records/record-page.html`, replace:

```html
      <div class="actions">
        @if (canEdit() && !r.isArchived) {
          <button class="btn" type="button" [disabled]="reviewedToday()" (click)="reviewDialog.open()">
            <app-icon name="check" /><span>{{ reviewedToday() ? 'Reviewed today' : 'Mark reviewed' }}</span>
```

with:

```html
      <div class="actions">
        @if (canEdit() && !r.isArchived) {
          <button class="btn" type="button" (click)="archiveDialog.open('archive')"><app-icon name="archive" />Archive {{ r.kind }}</button>
          <button class="btn" type="button" [disabled]="reviewedToday()" (click)="reviewDialog.open()">
            <app-icon name="check" /><span>{{ reviewedToday() ? 'Reviewed today' : 'Mark reviewed' }}</span>
```

In `client/src/app/records/record-page.html`, replace:

```html
    </div>
    <app-review-dialog #reviewDialog [recordId]="r.id" [name]="r.name" [cycleDays]="cycleDays()" (reviewed)="reviewed($event)" />
    <app-create-dialog #createDialog kind="component" [system]="r.kind === 'system' ? r : (parentSystem() ?? null)" [parentId]="r.kind === 'component' ? r.id : null" />
```

with:

```html
    </div>
    <app-review-dialog #reviewDialog [recordId]="r.id" [name]="r.name" [cycleDays]="cycleDays()" (reviewed)="reviewed($event)" />
    <app-archive-dialog #archiveDialog [record]="r" [system]="parentSystem()" (done)="archiveChanged($event)" />
    <app-create-dialog #createDialog kind="component" [system]="r.kind === 'system' ? r : (parentSystem() ?? null)" [parentId]="r.kind === 'component' ? r.id : null" />
```

In `client/src/app/records/record-page.html`, replace:

```html
        <div class="arch__k hatch" aria-hidden="true"><span>Archived</span></div>
        <div class="arch__txt">
          <strong id="arch-title">This {{ r.kind }} is archived</strong>
          <p>It reads as before, but nothing on it can change until it is restored. Its certificates and secrets no longer count toward expiry reminders.</p>
        </div>
      </div>
    }
```

with:

```html
        <div class="arch__k hatch" aria-hidden="true"><span>Archived</span></div>
        <div class="arch__txt">
          <strong id="arch-title" tabindex="-1">This {{ r.kind }} is archived</strong>
          <p>{{ archivedText() }}</p>
        </div>
        @if (canEdit()) {
          <div class="arch__act"><button class="btn" type="button" (click)="archiveDialog.open('restore')"><app-icon name="retry" />Restore</button></div>
        }
      </div>
    }
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { provideFieldTypes } from '../fields/field-types';
import { RecordContext } from '../fields/record-context';
import { formatDay } from '../shared/dates';
import { Handover } from '../shared/handover';
import { Icon } from '../shared/icon';
```

with:

```ts
import { provideFieldTypes } from '../fields/field-types';
import { RecordContext } from '../fields/record-context';
import { formatDay, formatMoment } from '../shared/dates';
import { Handover } from '../shared/handover';
import { Icon } from '../shared/icon';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { isNotFound, loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { CreateDialog } from './create-dialog';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
```

with:

```ts
import { isNotFound, loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { ArchiveDialog } from './archive-dialog';
import { CreateDialog } from './create-dialog';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
@Component({
  selector: 'app-record-page',
  imports: [AttachmentsList, ComponentsTable, CreateDialog, Icon, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
```

with:

```ts
@Component({
  selector: 'app-record-page',
  imports: [ArchiveDialog, AttachmentsList, ComponentsTable, CreateDialog, Icon, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
```

In `client/src/app/records/record-page.ts`, replace:

```ts
  }

  /** A review was recorded: the plate shows the new dates at once, and focus returns to the record's name. */
  protected reviewed(added: AddedReview): void {
```

with:

```ts
  }

  /**
   * What the archived banner says: who archived the record and its components, when, and what that means. (Archiving
   * is the last change an archived record has, so its "updated" columns say who and when.)
   */
  protected readonly archivedText = computed(() => {
    const r = this.loaded();
    if (!r) {
      return '';
    }

    const count = r.components.reduce((n, c) => n + 1 + c.children.length, 0);
    const parts = r.kind === 'system' ? 'component' : 'sub-component';
    const what = count === 0 ? r.name : `${r.name} and its ${count === 1 ? `1 ${parts}` : `${count} ${parts}s`}`;
    const they = count === 0 ? ['It reads', 'it', 'it is', 'It is'] : ['They read', 'them', 'they are', 'They are'];
    return `${r.updatedBy} archived ${what} on ${formatMoment(r.updatedAt)}. ${they[0]} as before, but nothing on ${they[1]} can change until ${they[2]} restored. ${they[3]} left out of the Systems list unless “Show archived” is on, and out of expiry reminders.`;
  });

  /** The record was archived or restored: the page shows it as it is now, and says so. */
  protected archiveChanged(changed: RecordResponse): void {
    const count = changed.components.reduce((n, c) => n + 1 + c.children.length, 0);
    this.record.update(() => changed);
    this.toasts.show(
      changed.isArchived
        ? `Archived ${changed.name}${count === 0 ? '' : ` and its ${count === 1 ? '1 component' : `${count} components`}`}.`
        : `Restored ${changed.name}.`,
    );
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(changed.isArchived ? '#arch-title' : '#rec-title')?.focus(), { injector: this.injector });
  }

  /** A review was recorded: the plate shows the new dates at once, and focus returns to the record's name. */
  protected reviewed(added: AddedReview): void {
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|eval|WARNING|ERROR")
```

Expected:

```text
      Tests  494 passed (494)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/records/archive-dialog.ts \
  client/src/app/records/record-page.html \
  client/src/app/records/record-page.spec.ts \
  client/src/app/records/record-page.ts
git commit -m "feat(client): archive and restore, with a confirmation that names the batch, what is kept and what loses its reminders

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: End-to-end tests: the 2b flow, the policy, axe and screenshots

Decision 14. Stop any `dotnet run` of your own first: the tests need ports 5180 and 4200.

**Files:**
- Create: `client/e2e/editing.spec.ts`
- Modify: `client/e2e/screens.spec.ts`, `client/e2e/support.ts`

- [ ] **Step 1: Write the tests**

In `client/e2e/support.ts`, replace:

```ts
  expect(found, found.join('\n\n')).toEqual([]);
}
```

with:

```ts
  expect(found, found.join('\n\n')).toEqual([]);
}

/** The app's Content-Security-Policy, as the API sends it (src/Vitals.Api/Http/SecurityHeaders.cs, AppPolicy). */
export const APP_POLICY =
  "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; " +
  "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

/** The seeded Developed System template (spec 1, 11: seeded templates have fixed ids). */
export const DEVELOPED_SYSTEM = '5eed0000-0000-7000-8000-000000000002';

/**
 * Gives the Developed System template a version 2, through the API, as a template editor will (once per run): it adds
 * a field, takes "Build and deploy" away and renames "Repositories". Permit Portal, a Developed System of the sample
 * data, then has an update to review.
 */
export async function addDevelopedVersion2(page: Page): Promise<void> {
  const status = await page.evaluate(async (id) => {
    const current = (await (await fetch(`/api/v1/templates/${id}`)).json()) as { currentVersion: number; sections: unknown[]; fields: { key: string; label: string }[] };
    if (current.currentVersion > 1) {
      return 200;
    }

    const xsrf = decodeURIComponent(document.cookie.split('; ').find((c) => c.startsWith('XSRF-TOKEN='))?.split('=')[1] ?? '');
    const fields = current.fields
      .filter((field) => field.key !== 'buildAndDeploy')
      .map((field) => (field.key === 'repositories' ? { ...field, label: 'Source repositories' } : field));
    fields.push({ key: 'runbook', section: 'development', label: 'Runbook', type: 'url', help: 'Where the on-call steps are written down.', order: 30 } as never);
    const response = await fetch(`/api/v1/templates/${id}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': xsrf },
      body: JSON.stringify({ expectedVersion: current.currentVersion, sections: current.sections, fields }),
    });
    return response.status;
  }, DEVELOPED_SYSTEM);
  expect(status).toBe(200);
}

/** Opens a system's edit page from its record page, as a person would. */
export async function openEdit(page: Page, name: string): Promise<void> {
  await page.goto('/systems');
  await page.getByRole('link', { name, exact: true }).click();
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
  await page.getByRole('link', { name: 'Edit', exact: true }).click();
  await expect(page.locator('#edit-title')).toHaveText(name);
  // The editors load with the page; it is ready once each field has one.
  await expect(page.locator('app-field-editor:empty')).toHaveCount(0);
}
```

Create `client/e2e/editing.spec.ts`:

```ts
import { mkdirSync } from 'node:fs';
import { type Page, expect, test } from '@playwright/test';
import { APP_POLICY, addDevelopedVersion2, chooseTheme, expectAccessible, openEdit, openHarbor, signIn } from './support';

/** The 2b flow of sub-project 2 spec 7: create a system, edit it, see a validation error and a conflict, and save. */
test('editing: create a system, edit it, see a validation error and a conflict, and save', async ({ page }) => {
  await signIn(page);

  // 1. Create a system: the dialog, then its edit page with the template's required fields marked.
  await page.getByRole('button', { name: 'New system' }).click();
  const dialog = page.getByRole('dialog', { name: 'New system' });
  await dialog.locator('.tplcard').filter({ hasText: 'Vended System' }).click();
  await dialog.getByRole('textbox', { name: /^Name/ }).fill('Beacon Evidence');
  await dialog.getByLabel('Class B, reviewed every 180 days').check();
  await expect(dialog.getByRole('radio', { name: 'Vended', exact: true })).toBeChecked();
  await dialog.getByRole('button', { name: 'Create system' }).click();
  await expect(page).toHaveURL(/\/systems\/[^/]+\/edit$/);
  await expect(page.getByRole('heading', { name: 'New record — fill in what you know' })).toBeVisible();
  await expect(page.locator('.outline li').filter({ hasText: 'Support contacts' })).toContainText('1 to fill');

  // 2. Edit it: a short description, and a server whose IP address is mistyped.
  await page.getByRole('textbox', { name: 'Short description' }).fill('Evidence management for the county’s cases.');
  await page.getByRole('button', { name: 'Add server' }).click();
  await page.getByLabel('Host name, row 1').fill('beacon-p01.corp.riverton.example');
  await page.getByLabel('IP address, row 1').fill('10.40.1.300');
  await page.getByRole('button', { name: 'Save changes' }).click();

  // 3. The API refuses it: the problem is on its field, listed at the top and counted in the outline.
  await expect(page.locator('#err-summary')).toContainText('Beacon Evidence wasn’t saved. 1 value needs fixing.');
  await expect(page.locator('#err-summary')).toContainText('Environments · row 1 IP address');
  await expect(page.getByLabel('IP address, row 1')).toHaveAttribute('aria-invalid', 'true');
  await expect(page.locator('.outline li').filter({ hasText: 'Environments' })).toContainText('1 error');
  await page.getByLabel('IP address, row 1').fill('10.40.1.30');
  await expect(page.locator('#err-summary')).toHaveCount(0);

  // 4. Someone else (here, another tab) saves first: a conflict, kept edits, and their changes beside ours.
  const other = await page.context().newPage();
  await other.goto(page.url());
  await other.getByRole('textbox', { name: 'Vendor name' }).fill('Axon Enterprise');
  await other.getByRole('button', { name: 'Save changes' }).click();
  await expect(other).toHaveURL(/\/systems\/[^/]+$/);
  await other.close();

  await page.getByRole('textbox', { name: 'Vendor name' }).fill('Axon');
  await page.getByRole('button', { name: 'Save changes' }).click();
  await expect(page.getByRole('heading', { name: /^Administrator saved this record at .+ while you were editing$/ })).toBeVisible();
  await expect(page.getByRole('textbox', { name: 'Vendor name' })).toHaveValue('Axon');
  await page.getByRole('button', { name: 'Review their changes' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Review changes' })).toBeVisible();
  await expect(page.locator('.cmpgroup--decide')).toContainText('Vendor name');
  mkdirSync('e2e-screenshots', { recursive: true });
  await page.screenshot({ path: 'e2e-screenshots/review-changes-1440-light.png', fullPage: true });
  await page.locator('#cmp-vendorName').getByRole('radio', { name: /Use theirs/ }).check();

  // 5. Save: the record's page opens with everything saved.
  await page.getByRole('button', { name: 'Save with these choices' }).click();
  await expect(page).toHaveURL(/\/systems\/[^/]+$/);
  await expect(page.getByText('Saved 2 changes to Beacon Evidence.')).toBeVisible();
  await expect(page.getByRole('heading', { level: 1, name: 'Beacon Evidence' })).toBeVisible();
  await expect(page.locator('.plate')).toContainText('Evidence management for the county’s cases.');
  await expect(page.locator('#sec-environments')).toContainText('beacon-p01.corp.riverton.example');
  await expect(page.locator('#sec-vendor')).toContainText('Axon Enterprise');
});

test('rich text works under the app’s Content-Security-Policy', async ({ page }) => {
  const refused: string[] = [];
  page.on('console', (message) => {
    if (/Content Security Policy/i.test(message.text())) {
      refused.push(message.text());
    }
  });
  await page.addInitScript(() => {
    document.addEventListener('securitypolicyviolation', (event) => console.error(`Content Security Policy: ${event.violatedDirective} ${event.blockedURI}`));
  });
  // The page is served with the policy the API puts on it (the dev server sends none).
  await page.route(/\/edit$/, async (route) => {
    const response = await route.fetch();
    await route.fulfill({ response, headers: { ...response.headers(), 'content-security-policy': APP_POLICY } });
  });

  await signIn(page);
  await openHarbor(page);
  await page.goto(`${page.url()}/edit`);
  const text = page.getByRole('textbox', { name: 'Long description' });
  await text.click();
  await page.keyboard.press('Control+End');
  await page.keyboard.press('Meta+ArrowDown');
  await page.keyboard.type(' Checked under the policy.');
  await page.getByRole('toolbar', { name: 'Formatting for Long description' }).getByRole('button', { name: 'Bulleted list' }).click();
  await expect(text.locator('ul li')).toContainText('Checked under the policy.');
  await expect(page.locator('.savebar')).toContainText('1 unsaved change');
  expect(refused).toEqual([]);
});

/** Each 2b screen and dialog, and the states that add something to look at. */
const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  { name: 'the edit page', open: (page) => openEdit(page, 'Harbor HR') },
  {
    name: 'the edit page with the API’s problems on their fields',
    open: async (page) => {
      await openEdit(page, 'Harbor HR');
      await page.getByLabel('IP address, row 1').fill('10.20.4.311');
      await page.getByRole('button', { name: 'Save changes' }).click();
      await expect(page.locator('#err-summary')).toBeVisible();
    },
  },
  {
    name: 'the create dialog',
    open: async (page) => {
      await page.goto('/systems');
      await page.getByRole('button', { name: 'New system' }).click();
      await expect(page.getByRole('dialog', { name: 'New system' }).locator('.tplcard').first()).toBeVisible();
    },
  },
  {
    name: 'the add-field dialog',
    open: async (page) => {
      await openEdit(page, 'Harbor HR');
      await page.getByRole('button', { name: 'Add field to this record' }).click();
      await page.getByRole('dialog', { name: 'Add field to this record' }).getByRole('button', { name: /^Text / }).click();
      await expect(page.locator('#af-label')).toBeVisible();
    },
  },
  {
    name: 'the leave prompt',
    open: async (page) => {
      await openEdit(page, 'Harbor HR');
      await page.getByRole('textbox', { name: 'Vendor name' }).fill('Northwind');
      await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Knowledge' }).click();
      await expect(page.getByRole('dialog', { name: 'Leave without saving?' })).toBeVisible();
    },
  },
  {
    name: 'someone else’s changes beside yours',
    open: async (page) => {
      await openEdit(page, 'Permit Portal');
      const other = await page.context().newPage();
      await other.goto(page.url());
      await other.getByRole('textbox', { name: 'Short description' }).fill(`Permits, fees and inspections online (${Date.now()}).`);
      await other.getByRole('button', { name: 'Save changes' }).click();
      await expect(other).toHaveURL(/\/systems\/[^/]+$/);
      await other.close();
      await page.getByRole('textbox', { name: 'Short description' }).fill('Online permits for residents and contractors.');
      await page.getByRole('button', { name: 'Save changes' }).click();
      await page.getByRole('button', { name: 'Review their changes' }).click();
      await expect(page.getByRole('heading', { level: 1, name: 'Review changes' })).toBeVisible();
    },
  },
  {
    name: 'the template change notice',
    open: async (page) => {
      await addDevelopedVersion2(page);
      await page.goto('/systems');
      await page.getByRole('link', { name: 'Permit Portal', exact: true }).click();
      await page.getByRole('link', { name: 'Review template update' }).click();
      await expect(page.getByRole('heading', { level: 1, name: 'Review template update' })).toBeVisible();
    },
  },
  {
    name: 'the archive confirmation',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('button', { name: 'Archive system' }).click();
      await expect(page.getByRole('dialog', { name: 'Archive Harbor HR?' })).toBeVisible();
    },
  },
];

for (const theme of ['Light', 'Dark'] as const) {
  for (const screen of screens) {
    test(`${screen.name} meets WCAG 2.2 A and AA in ${theme}`, async ({ page }) => {
      await signIn(page);
      await chooseTheme(page, theme);
      await screen.open(page);
      await expectAccessible(page);
    });
  }
}

test('the keyboard moves through the edit page in order: its head, then Identity’s fields', async ({ page }) => {
  await signIn(page);
  await openEdit(page, 'Harbor HR');
  await page.locator('#edit-title').focus();
  const names: string[] = [];
  for (let i = 0; i < 5; i++) {
    await page.keyboard.press('Tab');
    names.push(await page.evaluate(() => {
      const el = document.activeElement as HTMLInputElement;
      return el.type === 'radio' ? `radio ${el.value}` : el.id || (el.textContent ?? '').replace(/\s+/g, ' ').trim();
    }));
  }

  expect(names).toEqual(['View record', 'id-name', 'id-aliases', 'id-short', 'radio Vended']);
});
```

In `client/e2e/screens.spec.ts`, replace:

```ts
import { mkdirSync } from 'node:fs';
import { type Page, expect, test } from '@playwright/test';
import { chooseTheme, openHarbor, openPayrollFeed, signIn } from './support';

/**
 * Pictures of every 2a screen, wide and on a phone, light and dark, in e2e-screenshots/, to put beside the approved
 * samples in docs/design-samples/sub-project-2a/ (sub-project 2 spec 7: the product owner sees them before the pull
 * request). Nothing is compared automatically.
 */
const folder = 'e2e-screenshots';
```

with:

```ts
import { mkdirSync } from 'node:fs';
import { type Page, expect, test } from '@playwright/test';
import { addDevelopedVersion2, chooseTheme, openEdit, openHarbor, openPayrollFeed, signIn } from './support';

/**
 * Pictures of every 2a and 2b screen, wide and on a phone, light and dark, in e2e-screenshots/, to put beside the
 * approved samples in docs/design-samples/sub-project-2a/ and sub-project-2b/. Nothing is compared automatically.
 */
const folder = 'e2e-screenshots';
```

In `client/e2e/screens.spec.ts`, replace:

```ts
    },
  },
];
```

with:

```ts
    },
  },
  { name: 'edit-page', open: (page) => openEdit(page, 'Harbor HR') },
  {
    name: 'create-dialog',
    open: async (page) => {
      await page.goto('/systems');
      await page.getByRole('button', { name: 'New system' }).click();
      await expect(page.getByRole('dialog', { name: 'New system' }).locator('.tplcard').first()).toBeVisible();
    },
  },
  {
    name: 'template-update',
    open: async (page) => {
      await addDevelopedVersion2(page);
      await page.goto('/systems');
      await page.getByRole('link', { name: 'Permit Portal', exact: true }).click();
      await page.getByRole('link', { name: 'Review template update' }).click();
      await expect(page.getByRole('heading', { level: 1, name: 'Review template update' })).toBeVisible();
    },
  },
  {
    name: 'archive-confirmation',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('button', { name: 'Archive system' }).click();
      await expect(page.getByRole('dialog', { name: 'Archive Harbor HR?' })).toBeVisible();
    },
  },
];
```

- [ ] **Step 2: Run them**

The run builds the API and the client and starts them on data of their own, as in 2a (a minute or two). The tests share one sample database and run in file order (accessibility, editing, reading, screens): the 2b flow creates a system of its own, and the template update's version 2 of the Developed System template is made once, by whichever test needs it first.

```bash
(cd client && npm run e2e 2>&1 | grep -E "^ +(✓|✘) |^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
ls client/e2e-screenshots | wc -l | tr -d " "
```

Expected:

```text
  ✓   1 [chromium] › e2e/accessibility.spec.ts:48:9 › the Systems list meets WCAG 2.2 A and AA in Light
  ✓   2 [chromium] › e2e/accessibility.spec.ts:48:9 › the Systems list with no matches meets WCAG 2.2 A and AA in Light
  ✓   3 [chromium] › e2e/accessibility.spec.ts:48:9 › a system’s page meets WCAG 2.2 A and AA in Light
  ✓   4 [chromium] › e2e/accessibility.spec.ts:48:9 › a component’s page with a value revealed meets WCAG 2.2 A and AA in Light
  ✓   5 [chromium] › e2e/accessibility.spec.ts:48:9 › the Mark reviewed dialog meets WCAG 2.2 A and AA in Light
  ✓   6 [chromium] › e2e/accessibility.spec.ts:48:9 › the Knowledge list, filtered by a number meets WCAG 2.2 A and AA in Light
  ✓   7 [chromium] › e2e/accessibility.spec.ts:48:9 › the Systems list meets WCAG 2.2 A and AA in Dark
  ✓   8 [chromium] › e2e/accessibility.spec.ts:48:9 › the Systems list with no matches meets WCAG 2.2 A and AA in Dark
  ✓   9 [chromium] › e2e/accessibility.spec.ts:48:9 › a system’s page meets WCAG 2.2 A and AA in Dark
  ✓  10 [chromium] › e2e/accessibility.spec.ts:48:9 › a component’s page with a value revealed meets WCAG 2.2 A and AA in Dark
  ✓  11 [chromium] › e2e/accessibility.spec.ts:48:9 › the Mark reviewed dialog meets WCAG 2.2 A and AA in Dark
  ✓  12 [chromium] › e2e/accessibility.spec.ts:48:9 › the Knowledge list, filtered by a number meets WCAG 2.2 A and AA in Dark
  ✓  13 [chromium] › e2e/accessibility.spec.ts:57:5 › the keyboard moves through the Systems list’s filters in order, then into the rows
  ✓  14 [chromium] › e2e/accessibility.spec.ts:83:5 › the keyboard reaches a record page’s outline, then its sections’ controls
  ✓  15 [chromium] › e2e/accessibility.spec.ts:97:5 › focus stays visible in forced-colors mode
  ✓  16 [chromium] › e2e/editing.spec.ts:6:5 › editing: create a system, edit it, see a validation error and a conflict, and save
  ✓  17 [chromium] › e2e/editing.spec.ts:65:5 › rich text works under the app’s Content-Security-Policy
  ✓  18 [chromium] › e2e/editing.spec.ts:171:9 › the edit page meets WCAG 2.2 A and AA in Light
  ✓  19 [chromium] › e2e/editing.spec.ts:171:9 › the edit page with the API’s problems on their fields meets WCAG 2.2 A and AA in Light
  ✓  20 [chromium] › e2e/editing.spec.ts:171:9 › the create dialog meets WCAG 2.2 A and AA in Light
  ✓  21 [chromium] › e2e/editing.spec.ts:171:9 › the add-field dialog meets WCAG 2.2 A and AA in Light
  ✓  22 [chromium] › e2e/editing.spec.ts:171:9 › the leave prompt meets WCAG 2.2 A and AA in Light
  ✓  23 [chromium] › e2e/editing.spec.ts:171:9 › someone else’s changes beside yours meets WCAG 2.2 A and AA in Light
  ✓  24 [chromium] › e2e/editing.spec.ts:171:9 › the template change notice meets WCAG 2.2 A and AA in Light
  ✓  25 [chromium] › e2e/editing.spec.ts:171:9 › the archive confirmation meets WCAG 2.2 A and AA in Light
  ✓  26 [chromium] › e2e/editing.spec.ts:171:9 › the edit page meets WCAG 2.2 A and AA in Dark
  ✓  27 [chromium] › e2e/editing.spec.ts:171:9 › the edit page with the API’s problems on their fields meets WCAG 2.2 A and AA in Dark
  ✓  28 [chromium] › e2e/editing.spec.ts:171:9 › the create dialog meets WCAG 2.2 A and AA in Dark
  ✓  29 [chromium] › e2e/editing.spec.ts:171:9 › the add-field dialog meets WCAG 2.2 A and AA in Dark
  ✓  30 [chromium] › e2e/editing.spec.ts:171:9 › the leave prompt meets WCAG 2.2 A and AA in Dark
  ✓  31 [chromium] › e2e/editing.spec.ts:171:9 › someone else’s changes beside yours meets WCAG 2.2 A and AA in Dark
  ✓  32 [chromium] › e2e/editing.spec.ts:171:9 › the template change notice meets WCAG 2.2 A and AA in Dark
  ✓  33 [chromium] › e2e/editing.spec.ts:171:9 › the archive confirmation meets WCAG 2.2 A and AA in Dark
  ✓  34 [chromium] › e2e/editing.spec.ts:180:5 › the keyboard moves through the edit page in order: its head, then Identity’s fields
  ✓  35 [chromium] › e2e/reading.spec.ts:5:5 › reading: find Harbor HR by an alias, read it, reveal a secret, mark it reviewed, and keep the theme
  ✓  36 [chromium] › e2e/reading.spec.ts:63:5 › knowledge: find an entry by its number and open it on its record’s page
  ✓  37 [chromium] › e2e/screens.spec.ts:66:9 › screenshots at 1440×900, Light
  ✓  38 [chromium] › e2e/screens.spec.ts:66:9 › screenshots at 1440×900, Dark
  ✓  39 [chromium] › e2e/screens.spec.ts:66:9 › screenshots at 390×844, Light
  ✓  40 [chromium] › e2e/screens.spec.ts:66:9 › screenshots at 390×844, Dark
  40 passed
33
```

The 33 pictures are the eight screens (the four 2a ones, the edit page, the create dialog, the template update and the archive confirmation) at 1440 and 390 wide in Light and Dark, and the review of someone else's changes from the flow. Put them beside the samples (`docs/design-samples/sub-project-2b/`) when changing a screen; nothing is compared automatically. On macOS the shutdown may print a `libc++abi … mutex lock failed` line; it is harmless.

- [ ] **Step 3: Commit**

```bash
git add client/e2e/editing.spec.ts \
  client/e2e/screens.spec.ts \
  client/e2e/support.ts
git commit -m "test(client): the 2b flow end to end, rich text under the app's policy, and axe on the edit page and dialogs in light and dark

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: README and design log

The README says what the client now does; the design log gets the 2b decisions.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: README**

The client paragraph names the editing screens, a new paragraph says how the edit page works, the end-to-end row names the 2b flow, and the security paragraph names the build's new check.

In `README.md`, replace:

```markdown
## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out") and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editing comes next (sub-project 2b); Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:
```

with:

```markdown
## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out") and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Knowledge entries, uploads and links come next (sub-project 2c); Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:
```

In `README.md`, replace:

```markdown
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens, with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests need ports 5180 and 4200 free (stop your own `dotnet run` first). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).
```

with:

```markdown
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests need ports 5180 and 4200 free (stop your own `dotnet run` first). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).
```

In `README.md`, replace:

```markdown
The client's types for the API are generated from the OpenAPI document that every `dotnet build` writes to `artifacts/openapi/Vitals.Api.json`, and the generated file is committed. After changing an endpoint or a contract, run `dotnet build Vitals.slnx`, then `npm run generate:api` in `client/`, and commit the result. `npm run check:api` (after a build) fails when someone forgot; a CI pipeline should run it.

The client keeps no tokens of its own. The sign-in cookie is HttpOnly; Angular reads the `XSRF-TOKEN` cookie and sends it back as `X-XSRF-TOKEN` on every POST, PUT and DELETE, and the app fetches a new token at startup and after signing in and out. A 401 from the API sends the user to the sign-in page, which returns them where they were.
```

with:

```markdown
The client's types for the API are generated from the OpenAPI document that every `dotnet build` writes to `artifacts/openapi/Vitals.Api.json`, and the generated file is committed. After changing an endpoint or a contract, run `dotnet build Vitals.slnx`, then `npm run generate:api` in `client/`, and commit the result. `npm run check:api` (after a build) fails when someone forgot; a CI pipeline should run it.

The edit page shows the whole record as a form, built with Angular's signal forms (`@angular/forms/signals`) over a copy of the record, and saves it whole. Each field type has an editor next to its display in `client/src/app/fields/`, loaded the first time a page needs it; rich text is edited with Tiptap (MIT), which loads only with the edit page's rich-text fields and keeps to the HTML the server keeps. The API decides what is valid: its problems are placed on their fields by path and counted in the outline, and an empty required field never stops a save. New secret values are stored after the record is saved, one by one, and stay on the page if one fails. Leaving the page, closing the tab or signing out with unsaved changes asks first; nothing is kept in the browser.

The client keeps no tokens of its own. The sign-in cookie is HttpOnly; Angular reads the `XSRF-TOKEN` cookie and sends it back as `X-XSRF-TOKEN` on every POST, PUT and DELETE, and the app fetches a new token at startup and after signing in and out. A 401 from the API sends the user to the sign-in page, which returns them where they were.
```

In `README.md`, replace:

```markdown
Publishing builds the Angular client for production (`npm ci` if needed, then `npm run build`) and puts it in `out/wwwroot`. `appsettings.Development.json` is left out, so a server never gets the development administrator password or the sample data, whatever environment it is started in. `out/wwwroot/3rdpartylicenses.txt` lists the licences of the client's packages, the fonts' SIL Open Font License among them. The API serves the client's files and answers every other path without a file extension with `index.html`, so a link such as `/systems/…` opens the app there. Paths under `/api`, `/openapi` and `/scalar` never do (nor do variants such as `//api/…`, `/api./…`, `/api;x/…`, or paths with an escaped `%2F` or `%5C`): an unknown API route is still a 404 problem. `index.html` is never cached; the build's own files (`main-…`, `chunk-…`, `styles-…`, `polyfills-…` and the hashed files in `media/`) are cached for a year. Only GET and HEAD get the app.

Every response carries `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: same-origin`, `Cross-Origin-Opener-Policy: same-origin`, a `Permissions-Policy` that switches off the camera, microphone, geolocation, payment and USB, and a Content-Security-Policy. The app's pages may load scripts, fonts, images and data only from VITALS itself (styles may be inline, because Angular adds component styles that way); `npm run build` fails if `index.html` ever gets an inline script, which that policy would block. API responses, the OpenAPI document included, may load nothing. The API reference (Scalar) may also run its own inline scripts and load its fonts from fonts.scalar.com, but still talks only to VITALS. Outside Development only administrators see it.

## Configuration
```

with:

```markdown
Publishing builds the Angular client for production (`npm ci` if needed, then `npm run build`) and puts it in `out/wwwroot`. `appsettings.Development.json` is left out, so a server never gets the development administrator password or the sample data, whatever environment it is started in. `out/wwwroot/3rdpartylicenses.txt` lists the licences of the client's packages, the fonts' SIL Open Font License among them. The API serves the client's files and answers every other path without a file extension with `index.html`, so a link such as `/systems/…` opens the app there. Paths under `/api`, `/openapi` and `/scalar` never do (nor do variants such as `//api/…`, `/api./…`, `/api;x/…`, or paths with an escaped `%2F` or `%5C`): an unknown API route is still a 404 problem. `index.html` is never cached; the build's own files (`main-…`, `chunk-…`, `styles-…`, `polyfills-…` and the hashed files in `media/`) are cached for a year. Only GET and HEAD get the app.

Every response carries `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: same-origin`, `Cross-Origin-Opener-Policy: same-origin`, a `Permissions-Policy` that switches off the camera, microphone, geolocation, payment and USB, and a Content-Security-Policy. The app's pages may load scripts, fonts, images and data only from VITALS itself (styles may be inline, because Angular adds component styles that way); `npm run build` fails if `index.html` ever gets an inline script, or a script builds code from text (`eval`, `new Function`), which that policy would block. API responses, the OpenAPI document included, may load nothing. The API reference (Scalar) may also run its own inline scripts and load its fonts from fonts.scalar.com, but still talks only to VITALS. Outside Development only administrators see it.

## Configuration
```

- [ ] **Step 2: Design log**

The decisions of both 2b plans, short, newest last, in the log's own style.

In `docs/design-log.md`, replace:

```markdown
- A knowledge entry's added date is shown in local time; review and change dates are UTC days, as the API counts them.
- The end-to-end tests need ports 5180 and 4200 free, and their script is verified on macOS only (Windows process groups and signals differ).
```

with:

```markdown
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
```

- [ ] **Step 3: Commit**

```bash
git add README.md \
  docs/design-log.md
git commit -m "docs: README covers the editing screens; 2b decisions in the design log

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Sub-project 2b exit criteria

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
      Tests  494 passed (494)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  40 passed
```

- `dotnet build` reports 0 warnings; Core 429, Data 588, Api 666 tests pass (no server change); the client's 494 unit tests pass, lint is clean, the types match the API, `index.html` has no inline script and no script uses `eval` or `new Function`; Playwright passes 40 tests (2a's 21, and 2b's: the flow, rich text under the policy, 16 axe checks, the edit page's keyboard order).
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The pictures in `client/e2e-screenshots/` are there to put beside the samples when a screen changes.
- [ ] `docs/design-log.md` has the 2b section (Task 7) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** plan 2b-1 merged as PR #19. Plan 2b-2 ran on `feature/2b2-create-conflicts` from main after that merge (the code base the plan expected), and ships as its own pull request.
- **Final counts:** Core 429, Data 588, Api 666, with 0 warnings. The client has 494 tests, lint is clean and `check:api` is up to date. The build's checks pass: no inline script and no `eval`. Playwright passes 40 tests: the 2a and 2b flows, the rich-text policy test, 28 axe checks in light and dark, keyboard order and screenshots.
- **Divergences:** none in the code. Every task was applied verbatim, and every fails-first step failed as written. Commit trailers name the model that wrote each commit.
- **Reviews:** none, as Michael chose on 2026-10-05. The plan's code was reviewed while it was written.
- **Still open:** see "Next: 2c". In short:
  - a record-only field can't be removed once it has been saved;
  - changed template settings aren't listed in the change notice;
  - the link picker offers active systems only;
  - the open items carried from the Foundation and 2a.

## Next: 2c (knowledge entries, uploads and links)

- **Knowledge entries:** the add and edit dialogs on a record's page (spec 2 §3 "2c"); the Knowledge list's empty state goes back to "Choose 'Add knowledge entry'" (2a-2, Decision 12). Their rich text can reuse `RichTextEditor` (`fields/editors/rich-text.ts`) with its toolbar and the server's subset; it loads on its own.
- **Uploads:** an attachment field and the record's Attachments panel get an upload (the API's `POST records/{id}/attachments`, its size and extension rules); the attachment editor (plan 2b-1) only chooses among files the record already has. Images in rich text (`attachment:{id}`) can then be added from the toolbar.
- **Links between records:** the record page's Links panel gets add and remove. `GET systems?q=` finds only systems, so a picker for components needs a record lookup by name (a new endpoint, or a `kind` on the systems list); the "Link to a system" field (plan 2b-1) offers active systems only (up to 200) and keeps a component it already points at.
- **Patterns 2b set:** dialogs are native `<dialog>`s with signal forms where they ask for input (`CreateDialog`, `AddFieldDialog`); the API's 400 `errors` go on their fields with `placeErrors`/`standing` (`records/edit/error-paths.ts`); writes go through `RecordsService`; the next page is told what happened through `Handover`, never router state; screens that hold typed work register with `UnsavedChanges`.
- **Carried from 2b:** fields are compared whole in the review of someone else's changes (a list isn't merged item by item); a record-only field can't be taken off once saved; template settings aren't listed in the change notice; a password manager may still offer to save a typed secret value.
- **Carried from the Foundation and 2a:** before the first server install, persist the data-protection keys, handle forwarded headers from known proxies only, use SQL Server 2016 or later, and keep the secret key and attachments folder outside the application folder; re-encrypting secret values with a new key, audit retention, a link in the To record's history, checking `attachment:` images in rich text on the server, a disk quota and orphaned files; the build-time OpenAPI run writes a data-protection key to `~/.aspnet`; a preference change followed within 0.4 s by a full page reload is lost; the end-to-end tests need ports 5180 and 4200 and are verified on macOS only; the first run on Windows (SQL Server, `dotnet run`, SpaProxy); Scalar's fonts from fonts.scalar.com and an API-only launch profile.
