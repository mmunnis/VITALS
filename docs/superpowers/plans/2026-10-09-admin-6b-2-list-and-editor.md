# VITALS 6b, plan 2: the Templates list and the template editor. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The 6b screens up to publishing, on plan 1's API (the admin screens spec, sections 4.2 and 4.3, and the samples' choices). **Templates** (`/admin/templates`): the register with each template's code, version (a revision pair: the published version solid, its draft dashed), draft and records by version; archived templates behind a switch; New template (a draft), Archive and Restore. **A template's page** (`/admin/templates/{id}`) with its head and three views: **Fields**, the editor (sections added, renamed, moved and removed when empty; fields added with the type tiles, moved by buttons or dragging, removed in place with Put back), saving itself a moment after each change with a version check; **a field's settings** (label, key, type, section, help, Required, Pinned, its type's own settings, the core-field lock, the key and type fixed once published); and **Preview**, the edit page of a new record made with the draft. Unit tests for every part. Each screen matches its approved sample in light, dark and at 390 px, and loads when first opened.

**Architecture:**
- **The list (Task 1):** `admin/templates/templates-api.ts` (every template call), `template-words.ts`, `rev-pair.ts` (the revision pair), `templates-page.*`, `new-template-dialog.ts`, `template-starts.ts`, `archive-template-dialog.ts`; `admin.routes.ts` gains `templates`; the overview's Templates row links to it, and an account's activity says publishing and discarding.
- **The editor (Task 2):** `draft-model.ts` (the draft as the editor holds it, and its changes), `draft-store.ts` (reads, holds and saves the draft), `template-page.*`, `template-head.ts`, `template-section.*`, `field-row.ts`, `gone-row.ts`, `draft-bar.ts`, `draft-notices.ts`, `details-dialog.ts`, `discard-dialog.ts`, `draft-leave-dialog.ts`, `field-kinds.ts`.
- **A field's settings (Tasks 3 and 4):** `field-panel.*`, `no-field-panel.ts`, `field-dialog.*` (Add field and Choose another type), `type-settings.*` with `text-settings.ts`, `number-settings.ts`, `table-columns.*`, `server-columns.ts`, `link-types.ts` and `settings-words.ts`.
- **Preview (Task 5):** `preview-form.ts`, `template-preview.*`, `field-preview.ts`, drawn with the edit page's own sections and editors; `fields/field-type.ts` and `editors/editor-base.ts` gain the preview's marks.

**Tech Stack:** Angular 22 (standalone, signals, zoneless, `httpResource`, signal forms), Vitest, as before. No new package.

**Spec:** the admin screens spec, `docs/superpowers/specs/2026-10-08-vitals-admin-screens-design.md`, sections 4.2, 4.3 and 4.6. **Samples (approved by Michael on 2026-10-09):** `docs/design-samples/admin-6b/templates-list.html` (the register, archived, New template with a taken name, created, Archive, Restore, a phone in dark) and `template-editor.html` (editing, each type's settings, Add field, a list's item type, problems, a conflict, Discard, a new template, Preview, Records). **Plan 1:** `2026-10-09-admin-6b-1-api.md` (Tasks 1 to 6, Decisions 134 to 143), which this plan follows.

**Out of scope here:** the Records view and Review and publish (plan 3).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The list: name, systems or components, current version, a Draft mark, records by version; archived behind a switch; New template; Archive and Restore (spec 4.2) | Task 1, Decision 144 |
| New templates start as a draft (choice 1); codes are the create dialog's (choice 6) | Task 1, Decision 144 |
| Sections: add, rename, reorder (buttons and dragging), remove when empty; core sections renamed and moved, not removed; keys hidden (spec 4.3, choice 5) | Task 2, Decision 147 |
| Fields: added with the "Add field to this record" type picker; moved between sections and reordered; label, key (from the label, fixed once published), help, Required, Pinned (spec 4.3) | Tasks 2 and 3, Decisions 147 and 148 |
| A removed field stays in place, hatched, with Put back, until publishing (choice 5) | Task 2, Decision 147 |
| Each type's own settings: text length, number range, a list's item type (fixed once published), a table's columns, a server's columns, allowed link types (spec 4.3, choices 3 and 4) | Task 4, Decision 149 |
| Core fields relabelled, not removed, retyped or moved out of their section (spec 4.3) | Task 3, Decision 148 |
| A field's type can't change once published; a new field's type can (choice 4) | Task 3, Decision 148 |
| Validation errors on their section or field by path; a draft saves with problems; "Review and publish" takes you to them (spec 4.3, choice 1) | Tasks 2 and 3, Decision 146 |
| Saved as you go, version-checked; Discard draft (spec 4.4) | Task 2, Decisions 145 and 146 |
| Three views; name and description save at once, unversioned (choice 6) | Task 2, Decision 145 |
| Live preview of the edit form (spec 4.3) | Task 5, Decision 150 |
| Unit tests for every part (spec 4.7) | Every task |
| Lazy-loaded screens; the budgets (the brief) | Tasks 1 to 5, Decision 156 in plan 3 |
| Screens match the approved samples in light, dark and at 390 px (the brief) | Every task; differences in Decision 157 in plan 3 |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plan 1's (134 to 143).

144. **The Templates list** (Task 1). `/admin/templates` (`GET templates/register`): systems' templates, then components', in a register like the Systems list. Each row opens from anywhere on it; its spine holds the template's code (the create dialog's, or the first three letters of a new template's name), dashed while nothing is published and hatched when archived; then its name and description, its version as a revision pair (the published version a solid block; its draft the same block, dashed and empty) with who published it and who saved the draft, and how many records use each version, older versions in amber, each opening the template's Records view. The switch shows archived templates. New template asks for a name (unique among active ones; a taken name is said under the field) and systems or components, says what it starts with, and opens the new draft. Archive lists the records made with it (the first 50) that keep working; Restore says it is offered again. The overview's Templates row now links here; an account's activity says Published and "Discarded the draft". *Why:* spec 4.2 and the templates sample.
145. **A template's page** (Task 2). `/admin/templates/{id}` with `?view=preview` or `?view=records`; the views are a tab list the arrow keys move along. The head shows the revision pair with captions, what it is for and its code, its name, who published its version and when, how many records use it and how many are behind, and who started its draft; Name and description opens a dialog that saves at once. With no draft the published version shows read-only and Edit template starts one (saved at once); an archived template says so and can't be changed. Leaving with changes that couldn't be saved asks first. *Why:* spec 4.3 and 4.4, choice 6, and the editor sample.
146. **Saving as you go** (Task 2). `DraftStore` holds the draft and saves it 800 ms after the last change, one save at a time, with the stamp it read (and, the first time, the version it starts from). Its states are saved, saving, failed (Try again), conflict (someone else saved first: nothing was saved, the changes stay on screen and Reload the draft takes theirs) and gone (published or discarded meanwhile). The problems that come back with each save are placed on their section or field by the order the draft was sent in. The save bar says the state, counts the changes since the version the draft started from (and lists them), counts the problems (opening a notice that links to each), and has Discard draft and Review and publish, which saves first and shows the problems instead when there are any. *Why:* spec 4.3 and 4.4 and choice 1.
147. **Sections and fields** (Task 2). Sections show their number, title (renamed in place; a new one's key is made and never shown), Core, New or Renamed, and how many fields; Move up and Move down; Remove only when empty and not a core section. Fields show Move up and Move down (the focus stays on the moved button, and a live region says where it went) and their left edge drags them within their section; their type's code, label, type, key and marks (core, new, changed, required, pinned, what they were called). A published field the draft removed stays in its place, hatched and struck through, with Put back, until publishing. *Why:* spec 4.3, choice 5, and the editor sample.
148. **A field's settings and Add field** (Task 3). Choosing a field opens its settings beside the list (under its row below 1,100 px): where it is, its label (saying what it was), its key (following the label until typed, unique among the draft's keys and every published one, with "Take it from the label again"; once a version has published it, fixed with its type, and the panel says since when), its type (a new field can choose another), its section, help, Required and Pinned, its type's own settings, how it looks on the edit page, and Remove field (a published one says records keep its values). A core field says why it stays and can't leave its section. Add field opens the type tiles, then asks for the label, key, section, what a list holds or a table's columns, and help; the field is added, chosen and announced. *Why:* spec 4.3, choices 4 and 5, and the editor sample.
149. **Each type's own settings** (Task 4). As `Vitals.Core` defines them: a text's longest and lines; a number's smallest and largest; whether a date is watched; an external reference's system; a list's item type (until published) and its items' settings; a table's columns (label, key from it, type; a published column keeps its key and type; Move up and Move down; Remove); which parts of a server a list of servers shows and in what order (the host always, first), with how the table reads, new columns marked; the link types a "Link to a system" allows (each with how the other record reads it; a new field allows every active one). A type without settings says so. Each setting's problem shows on its input. *Why:* spec 4.3, choices 3 and 4, and the editor sample's panels.
150. **Preview** (Task 5). The Preview view draws the edit page of a new record made with the draft with the edit page's own sections and editors, inert (nothing typed is kept), with what the draft adds ("New in v4") and changes ("Changed") marked and an outline of the sections with how many fields each has and how many are new; the field chosen in Fields is outlined. A field's settings end with "On the edit page": the field drawn by its editor, live as its settings change. *Why:* spec 4.3 ("live preview") and the editor sample.

## Conventions for every task

- Plan 1 comes first, on the same branch (`feature/admin-6b`). Plans 1 to 3 are one pull request.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH`, after `npm ci` in `client/`. Commit trailers name the model that wrote the commit (the plans show `Claude Opus 5.5`; put your own).
- The client's tests run in Node with jsdom (`npm test`): a spec that imports a file not yet written fails the whole run, so a task's "see them fail" step shows the first compile errors.
- `npm run build` must stay free of warnings: the first screen's bundle under 550 kB, each component's styles under 4 kB.
- **Counts at the start** (after plan 1): Email 30, Search 112, Export 191, Core 595, Data 973, Api 984 tests; the client 945; Playwright 126.

## File map (created or changed in this plan)

```
client/src/app/admin/templates/templates-api.ts, template-words.ts, rev-pair.ts,
  templates-page.*, new-template-dialog.ts, template-starts.ts,
  archive-template-dialog.ts, testing.ts (new)                               the list (Task 1)
client/src/app/admin/admin.routes.ts, admin-overview-page.ts, activity-words.ts,
  api/types.ts                                                               routes, the overview's row, activity
client/src/app/admin/templates/draft-model.ts, draft-store.ts, template-page.*,
  template-head.ts, template-section.*, field-row.ts, gone-row.ts,
  draft-bar.ts, draft-notices.ts, details-dialog.ts, discard-dialog.ts,
  draft-leave-dialog.ts, field-kinds.ts (new)                                the editor (Task 2)
client/src/app/admin/templates/field-panel.*, no-field-panel.ts,
  field-dialog.* (new)                                                       a field's settings, Add field (Task 3)
client/src/app/admin/templates/type-settings.*, text-settings.ts,
  number-settings.ts, table-columns.*, server-columns.ts, link-types.ts,
  settings-words.ts (new)                                                    each type's settings (Task 4)
client/src/app/admin/templates/preview-form.ts, template-preview.*,
  field-preview.ts (new); fields/field-type.ts, editors/editor-base.ts,
  styles/edit.css                                                            Preview (Task 5)
```

---

### Task 1: The Templates list

Decision 144. `TemplatesApi` makes every template call the editor needs; the register reads `GET templates/register` and shows each template's code, version, draft and records by version, with archived ones behind a switch. New template opens the new draft (its page arrives in Task 2); Archive and Restore say what changes. The overview's Templates row links here, and an account's activity says publishing and discarding.

**Files:**
- Create: `client/src/app/admin/templates/archive-template-dialog.ts`, `client/src/app/admin/templates/new-template-dialog.ts`, `client/src/app/admin/templates/rev-pair.ts`, `client/src/app/admin/templates/template-starts.ts`, `client/src/app/admin/templates/template-words.ts`, `client/src/app/admin/templates/templates-api.ts`, `client/src/app/admin/templates/templates-page.css`, `client/src/app/admin/templates/templates-page.html`, `client/src/app/admin/templates/templates-page.ts`
- Modify: `client/src/app/admin/activity-words.ts`, `client/src/app/admin/admin-overview-page.ts`, `client/src/app/admin/admin.routes.ts`, `client/src/app/api/types.ts`
- Test: `client/src/app/admin/activity-words.spec.ts`, `client/src/app/admin/admin-overview-page.spec.ts`, `client/src/app/admin/templates/template-words.spec.ts`, `client/src/app/admin/templates/templates-page.spec.ts`, `client/src/app/admin/templates/testing.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/admin/activity-words.spec.ts`, replace:

~~~~ts
    expect(activityRow({ ...base, action: 'create', entityType: 'Template', subject: 'Vended System', subjectKey: 't-1' })).toMatchObject({ kind: 'Template', link: null });
~~~~

with:

~~~~ts
    expect(activityRow({ ...base, action: 'create', entityType: 'Template', subject: 'Vended System', subjectKey: 't-1' })).toMatchObject({ kind: 'Template', link: ['/admin/templates', 't-1'] });
    expect(activityRow({ ...base, action: 'publish', entityType: 'Template', subject: 'Vended System', subjectKey: 't-1', detail: 'Version 4' })).toMatchObject({ event: 'Published', tone: 'create', subject: 'Vended System', note: 'Version 4' });
    expect(activityRow({ ...base, action: 'delete', entityType: 'TemplateDraft', subject: 'Vended System', subjectKey: 't-1' })).toMatchObject({ event: 'Discarded the draft', kind: 'Template', link: ['/admin/templates', 't-1'] });
~~~~

In `client/src/app/admin/admin-overview-page.spec.ts`, replace:

~~~~ts
    expect([...page.querySelectorAll('.dir__title')].map((t) => words(t))).toEqual(['Users', 'Lookups', 'Templates Read only for now', 'Settings', 'Export theme', 'Reminder settings', 'Reminders log']);
    expect([...page.querySelectorAll('.dir__title a')].map((a) => a.getAttribute('href'))).toEqual(['/admin/users', '/admin/lookups', '/admin/settings', '/admin/export-theme', '/admin/reminders', '/admin/reminders/log']);
~~~~

with:

~~~~ts
    expect([...page.querySelectorAll('.dir__title')].map((t) => words(t))).toEqual(['Users', 'Lookups', 'Templates', 'Settings', 'Export theme', 'Reminder settings', 'Reminders log']);
    expect([...page.querySelectorAll('.dir__title a')].map((a) => a.getAttribute('href'))).toEqual(['/admin/users', '/admin/lookups', '/admin/templates', '/admin/settings', '/admin/export-theme', '/admin/reminders', '/admin/reminders/log']);
~~~~

In `client/src/app/admin/admin-overview-page.spec.ts`, replace:

~~~~ts
    expect(row(page, 'Templates').querySelector('a')).toBeNull();
~~~~

with:

~~~~ts
    expect([...row(page, 'Templates').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Templates 7', 'Records on an older version 2']);
~~~~

Create `client/src/app/admin/templates/template-words.spec.ts`:

~~~~ts
import { NOW, at } from '../testing';
import { archivedWords, byWho, draftWords, publishedWords, records, revisionWords, versionTags } from './template-words';
import { registerItem } from './testing';

describe('template words', () => {
  it('says who published a version, and when', () => {
    expect(publishedWords(registerItem(), 'Marcus Lee', NOW)).toBe('Published Jun 12, 2026 by Sam Whitaker');
    expect(publishedWords(registerItem({ publishedBy: 'Marcus Lee', publishedAt: at(10, 3, 14, 41) }), 'Marcus Lee', NOW)).toBe('Published today at 14:41 by you');
    expect(publishedWords(registerItem({ currentVersion: 1, publishedBy: 'System', publishedAt: at(1, 14, 9, 0, 2025) }), 'Marcus Lee', NOW)).toBe('Published Jan 14, 2025, when VITALS was installed');
    expect(publishedWords(registerItem({ currentVersion: 2, publishedBy: 'System' }), 'Marcus Lee', NOW)).toBe('Published Jun 12, 2026 by VITALS');
    expect(publishedWords(registerItem({ currentVersion: 0, publishedAt: null, publishedBy: null }), 'Marcus Lee', NOW)).toBe('Not published yet');
  });

  it('says who saved a draft last, and who archived a template', () => {
    expect(draftWords({ updatedAt: at(10, 3, 14, 30), updatedBy: 'Marcus Lee' }, 'Marcus Lee', NOW)).toEqual({ by: 'you', when: 'saved today at 14:30' });
    expect(draftWords({ updatedAt: at(9, 30, 11, 0), updatedBy: 'Sam Whitaker' }, 'Marcus Lee', NOW)).toEqual({ by: 'Sam Whitaker', when: 'saved Sep 30' });
    expect(archivedWords(registerItem({ archivedAt: at(4, 2), archivedBy: 'Sam Whitaker' }), 'Marcus Lee', NOW)).toBe('Archived Apr 2, 2026 by Sam Whitaker');
    expect(byWho('System', 'Marcus Lee')).toBe('VITALS');
  });

  it('counts the records on each version, older versions marked', () => {
    expect(versionTags(registerItem())).toEqual({
      tags: [
        { version: 3, count: 5, old: false, label: '5 systems on version 3' },
        { version: 2, count: 2, old: true, label: '2 systems on version 2, an older version' },
      ],
      note: '2 on an older version',
    });
    expect(versionTags(registerItem({ appliesTo: 'component', currentVersion: 1, records: [{ version: 1, records: 3 }] })).note).toBe('All 3 on the current version');
    expect(versionTags(registerItem({ currentVersion: 1, records: [{ version: 1, records: 1 }] })).note).toBe('All on the current version');
    expect(versionTags(registerItem({ records: [] }))).toEqual({ tags: [], note: 'No records' });
    expect(versionTags(registerItem({ currentVersion: 0, records: [] }))).toEqual({ tags: [], note: 'Not offered yet. Publish version 1 first.' });
    expect(records(1, 'component')).toBe('1 component');
  });

  it('says the revision pair', () => {
    expect(revisionWords(3, 4)).toBe('Version 3, with a draft of version 4');
    expect(revisionWords(0, 1)).toBe('Not published yet, with a draft of version 1');
    expect(revisionWords(2, null)).toBe('Version 2');
  });
});
~~~~

Create `client/src/app/admin/templates/templates-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import type { MeResponse, TemplateRegister } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { SEEDED_TEMPLATES } from '../../shared/template-codes';
import { ToastService } from '../../shared/toast.service';
import { supportDialogs, words } from '../../testing';
import { MARCUS, NOW } from '../testing';
import { TemplatesPage } from './templates-page';
import { REGISTER, registerItem, templateRecord, templateRecords } from './testing';

describe('TemplatesPage', () => {
  const user = signal<MeResponse | null>(MARCUS);
  const show = vi.fn();
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(fixture: { whenStable(): Promise<unknown> }): Promise<void> {
    await tick();
    await fixture.whenStable();
  }

  /** Lets the page react, while a request is still waiting for its answer. */
  async function tick(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  async function render(register: TemplateRegister = REGISTER) {
    const fixture = TestBed.createComponent(TemplatesPage);
    TestBed.tick();
    http.expectOne((r) => r.url === '/api/v1/templates/register' && r.params.get('includeArchived') === 'true').flush(register);
    await settle(fixture);
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const rows = (page: HTMLElement) => [...page.querySelectorAll('tbody tr')].map((row) => words(row));

  it('lists the templates, systems first, with their versions, drafts and records by version', async () => {
    const { page } = await render();

    expect(words(page.querySelector('.reg__strip'))).toContain('7 active · 1 archived');
    expect(words(page.querySelector('.reg__status p'))).toBe('7 templates · 2 with a draft open');
    expect(rows(page)).toEqual([
      'Systems 3 · Each one appears in the Systems list',
      'DBS Database server Database server A database server or cluster that other systems share. v 1 Published May 20, 2026 by you v1 1 All on the current version Archive…',
      'DEV Developed System Developed System A system the county builds and runs. v 2 Published Mar 3, 2026 by you v2 4 All 4 on the current version Archive…',
      'VND Vended System Vended System A system a vendor builds and supports: vendor, contract and license details. v 3 v 4 Published Jun 12, 2026 by Sam Whitaker Draft By you , saved today at 14:30 v3 5 v2 2 2 on an older version Archive…',
      'Components 4 · Each one is part of a system',
      'DB Database Database One database on a database server. v 1 Published May 20, 2026 by you v1 3 All 3 on the current version Archive…',
      'INT Integration Integration A connection to another product. v 1 Published Jan 14, 2025, when VITALS was installed v1 2 All 2 on the current version Archive…',
      'IFC Interface Interface A feed or file transfer between two systems. v 1 v 2 Published Jan 14, 2025, when VITALS was installed Draft By Sam Whitaker , saved Sep 30 v1 3 All 3 on the current version Archive…',
      'JOB Scheduled Job Scheduled Job A job that runs on a schedule. v 1 Published Jan 14, 2025, when VITALS was installed v1 2 All 2 on the current version Archive…',
    ]);
    const vended = page.querySelectorAll('tbody tr')[3]!;
    expect(vended.querySelector('.rev')!.getAttribute('aria-label')).toBe('Version 3, with a draft of version 4');
    expect([...vended.querySelectorAll('.vtag')].map((tag) => [tag.getAttribute('aria-label'), tag.classList.contains('vtag--old'), tag.getAttribute('href')])).toEqual([
      ['5 systems on version 3', false, `/admin/templates/${SEEDED_TEMPLATES.vendedSystem}?view=records`],
      ['2 systems on version 2, an older version', true, `/admin/templates/${SEEDED_TEMPLATES.vendedSystem}?view=records`],
    ]);
    expect(vended.querySelector('.t-act button')!.getAttribute('aria-label')).toBe('Archive Vended System…');
  });

  it('shows archived templates behind the switch, hatched, with Restore', async () => {
    const { fixture, page } = await render();
    const toggle = page.querySelector<HTMLButtonElement>('.switch')!;
    expect(words(toggle)).toBe('Show archived (1)');

    toggle.click();
    await settle(fixture);

    expect(toggle.getAttribute('aria-checked')).toBe('true');
    expect(words(page.querySelector('.reg__status p'))).toBe('7 templates · 2 with a draft open · 1 archived shown');
    const appliance = [...page.querySelectorAll('tbody tr')].find((row) => row.textContent?.includes('Network Appliance'))!;
    expect(appliance.querySelector('.spine')!.classList.contains('hatch')).toBe(true);
    expect(words(appliance.querySelector('.archtag'))).toBe('Archived Apr 2, 2026 by Sam Whitaker');
    expect(words(appliance.querySelector('.t-act'))).toBe('Restore…');
  });

  it('says a new template isn’t offered until version 1 is published, and links to its draft', async () => {
    const created = registerItem({ id: 't-cloud', name: 'Cloud Service', description: null, currentVersion: 0, publishedAt: null, publishedBy: null, records: [], draft: { baseVersion: 0, createdAt: NOW.toISOString(), createdBy: 'Marcus Lee', updatedAt: NOW.toISOString(), updatedBy: 'Marcus Lee' } });
    const { page } = await render({ active: 1, archived: 0, items: [created] });
    const row = page.querySelectorAll('tbody tr')[1]!;

    expect(words(row)).toBe('CLO Cloud Service Cloud Service No description yet – v 1 Not published yet Draft By you , saved today at 14:32 Not offered yet. Publish version 1 first.');
    expect(row.querySelector('.spine')!.classList.contains('spine--new')).toBe(true);
    expect(row.querySelector('.t-act button')).toBeNull();
    expect(row.querySelector('.rrow__name a')!.getAttribute('href')).toBe('/admin/templates/t-cloud');
  });

  it('creates a new template as a draft and opens it', async () => {
    const { fixture, page } = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    page.querySelector<HTMLButtonElement>('.page-head .btn--primary')!.click();
    await settle(fixture);
    const dialog = page.querySelector('dialog')!;
    expect(words(dialog.querySelector('app-template-starts'))).toBe('It starts with 4 sections · 5 fields 01 Overview Long description Core 02 Environments Servers Core 03 Support contacts Support contacts Core 04 Certificates and secrets Certificates, Secrets Yours to change');

    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    await settle(fixture);
    expect(words(dialog.querySelector('#nt-name-err'))).toBe('Enter a name.');

    const name = dialog.querySelector<HTMLInputElement>('#nt-name')!;
    name.value = 'Cloud Service';
    name.dispatchEvent(new Event('input'));
    dialog.querySelector<HTMLInputElement>('input[value=component]')!.click();
    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    const request = http.expectOne('/api/v1/templates/drafts');
    expect(request.request.body).toEqual({ name: 'Cloud Service', appliesTo: 'component' });
    request.flush({ template: registerItem({ id: 't-cloud', name: 'Cloud Service' }), draft: null, baseVersion: 0, base: null, publishedFields: [] });
    await settle(fixture);

    expect(show).toHaveBeenCalledWith('Cloud Service created as a draft. Publish version 1 to offer it.');
    expect(navigate).toHaveBeenCalledWith(['/admin/templates', 't-cloud']);
  });

  it('says when an active template has the name', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('.page-head .btn--primary')!.click();
    await settle(fixture);
    const dialog = page.querySelector('dialog')!;
    const name = dialog.querySelector<HTMLInputElement>('#nt-name')!;
    name.value = 'interface';
    name.dispatchEvent(new Event('input'));

    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    http
      .expectOne('/api/v1/templates/drafts')
      .flush({ errors: { name: ['An active template is already called Interface. Choose another name.'] } }, { status: 400, statusText: 'Bad Request' });
    await settle(fixture);

    expect(words(dialog.querySelector('#nt-name-err'))).toBe('An active template is already called Interface. Choose another name.');
    expect(name.getAttribute('aria-invalid')).toBe('true');
    expect(dialog.hasAttribute('open')).toBe(true);
  });

  it('archives a template, listing the records that keep working', async () => {
    const { fixture, page } = await render();
    const integration = [...page.querySelectorAll('tbody tr')].find((row) => row.textContent?.includes('Integration'))!;
    integration.querySelector<HTMLButtonElement>('.t-act button')!.click();
    await tick();
    http.expectOne((r) => r.url === `/api/v1/templates/${SEEDED_TEMPLATES.integration}/records` && r.params.get('pageSize') === '50').flush(
      templateRecords(
        [
          templateRecord({ id: 'c-saml', kind: 'component', name: 'SAML sign-in connector', classCode: null, templateVersion: 1, system: { id: 's-harbor', name: 'Harbor HR', classCode: 'A' } }),
          templateRecord({ id: 'c-dir', kind: 'component', name: 'Directory sync connector', classCode: null, templateVersion: 1, system: { id: 's-key', name: 'Keystone Access', classCode: 'A' } }),
        ],
        { currentVersion: 1 },
      ),
    );
    await settle(fixture);
    const dialog = page.querySelector('dialog')!;

    expect(words(dialog.querySelector('h2'))).toBe('Archive Integration?');
    expect(words(dialog.querySelector('.modal__lede'))).toBe('Integration won’t be offered when someone adds a component. The 2 components made with it keep working, on version 1.');
    expect([...dialog.querySelectorAll('.manifest li')].map((li) => words(li))).toEqual(['INT SAML sign-in connector Part of Harbor HR v1', 'INT Directory sync connector Part of Keystone Access v1']);
    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    http.expectOne({ method: 'DELETE', url: `/api/v1/templates/${SEEDED_TEMPLATES.integration}` }).flush(registerItem());
    await tick();

    expect(show).toHaveBeenCalledWith('Integration archived. Its 2 components keep working.');
    http.expectOne((r) => r.url === '/api/v1/templates/register').flush(REGISTER);
    await settle(fixture);
    expect(page.querySelector('.switch')!.getAttribute('aria-checked')).toBe('true');
  });

  it('restores an archived template, or says why it can’t', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('.switch')!.click();
    await settle(fixture);
    const appliance = [...page.querySelectorAll('tbody tr')].find((row) => row.textContent?.includes('Network Appliance'))!;
    appliance.querySelector<HTMLButtonElement>('.t-act button')!.click();
    await settle(fixture);
    const dialog = page.querySelector('dialog')!;

    expect(words(dialog.querySelector('.modal__lede'))).toBe('It’s offered again when someone adds a system, as version 1, and it can be edited again.');
    expect(words(dialog.querySelector('.manifest'))).toBe('Archived Apr 2, 2026 by Sam Whitaker No records NET Network Appliance Firewalls, load balancers and switches. Systems');
    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    http
      .expectOne({ method: 'POST', url: '/api/v1/templates/t-net/restore' })
      .flush({ title: 'An active template is already called Network Appliance. Rename it first, then restore this one.' }, { status: 409, statusText: 'Conflict' });
    await settle(fixture);
    expect(words(dialog.querySelector('.dlg-err'))).toBe('An active template is already called Network Appliance. Rename it first, then restore this one.');

    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    http.expectOne({ method: 'POST', url: '/api/v1/templates/t-net/restore' }).flush(registerItem());
    await tick();
    expect(show).toHaveBeenCalledWith('Network Appliance restored. It’s offered for new systems again.');
    http.expectOne((r) => r.url === '/api/v1/templates/register').flush(REGISTER);
    await settle(fixture);
  });

  it('says when the register didn’t load', async () => {
    const fixture = TestBed.createComponent(TemplatesPage);
    TestBed.tick();
    http.expectOne((r) => r.url === '/api/v1/templates/register').flush(null, { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    expect(words(fixture.nativeElement.querySelector('.regmsg'))).toBe('The templates didn’t load The server had a problem (error 500). Try again in a moment. Try again');
  });
});
~~~~

Create `client/src/app/admin/templates/testing.ts`:

~~~~ts
import type { TemplateRecord, TemplateRecords, TemplateRegister, TemplateRegisterItem } from '../../api/types';
import { SEEDED_TEMPLATES } from '../../shared/template-codes';
import { at } from '../testing';

/** A template as the register lists it: Vended System, version 3 published by Sam Whitaker, used by 5 + 2 systems. */
export function registerItem(overrides: Partial<TemplateRegisterItem> = {}): TemplateRegisterItem {
  return {
    id: SEEDED_TEMPLATES.vendedSystem,
    name: 'Vended System',
    appliesTo: 'system',
    description: 'A system a vendor builds and supports: vendor, contract and license details.',
    currentVersion: 3,
    publishedAt: at(6, 12, 9, 0),
    publishedBy: 'Sam Whitaker',
    isArchived: false,
    archivedAt: null,
    archivedBy: null,
    records: [
      { version: 3, records: 5 },
      { version: 2, records: 2 },
    ],
    draft: null,
    ...overrides,
  };
}

/** The templates sample's register: three system templates and four component templates, and Network Appliance archived. */
export const REGISTER: TemplateRegister = {
  active: 7,
  archived: 1,
  items: [
    registerItem({ id: SEEDED_TEMPLATES.databaseServer, name: 'Database server', description: 'A database server or cluster that other systems share.', currentVersion: 1, publishedAt: at(5, 20), publishedBy: 'Marcus Lee', records: [{ version: 1, records: 1 }] }),
    registerItem({ id: SEEDED_TEMPLATES.developedSystem, name: 'Developed System', description: 'A system the county builds and runs.', currentVersion: 2, publishedAt: at(3, 3), publishedBy: 'Marcus Lee', records: [{ version: 2, records: 4 }] }),
    registerItem({ id: 't-net', name: 'Network Appliance', description: 'Firewalls, load balancers and switches.', currentVersion: 1, publishedAt: at(2, 9), isArchived: true, archivedAt: at(4, 2), archivedBy: 'Sam Whitaker', records: [] }),
    registerItem({ draft: { baseVersion: 3, createdAt: at(10, 1, 9, 0), createdBy: 'Marcus Lee', updatedAt: at(10, 3, 14, 30), updatedBy: 'Marcus Lee' } }),
    registerItem({ id: SEEDED_TEMPLATES.database, name: 'Database', appliesTo: 'component', description: 'One database on a database server.', currentVersion: 1, publishedAt: at(5, 20), publishedBy: 'Marcus Lee', records: [{ version: 1, records: 3 }] }),
    registerItem({ id: SEEDED_TEMPLATES.integration, name: 'Integration', appliesTo: 'component', description: 'A connection to another product.', currentVersion: 1, publishedAt: at(1, 14, 9, 0, 2025), publishedBy: 'System', records: [{ version: 1, records: 2 }] }),
    registerItem({
      id: SEEDED_TEMPLATES.interface,
      name: 'Interface',
      appliesTo: 'component',
      description: 'A feed or file transfer between two systems.',
      currentVersion: 1,
      publishedAt: at(1, 14, 9, 0, 2025),
      publishedBy: 'System',
      records: [{ version: 1, records: 3 }],
      draft: { baseVersion: 1, createdAt: at(9, 30, 10, 0), createdBy: 'Sam Whitaker', updatedAt: at(9, 30, 11, 0), updatedBy: 'Sam Whitaker' },
    }),
    registerItem({ id: SEEDED_TEMPLATES.scheduledJob, name: 'Scheduled Job', appliesTo: 'component', description: 'A job that runs on a schedule.', currentVersion: 1, publishedAt: at(1, 14, 9, 0, 2025), publishedBy: 'System', records: [{ version: 1, records: 2 }] }),
  ],
};

/** A record made with a template: Courtroom Recording, a class A system on version 2. */
export function templateRecord(overrides: Partial<TemplateRecord> = {}): TemplateRecord {
  return {
    id: 'r-courtroom',
    kind: 'system',
    name: 'Courtroom Recording',
    classCode: 'A',
    ownerName: 'Ana Okafor',
    system: null,
    templateVersion: 2,
    updatedAt: at(7, 10),
    updatedBy: 'Ana Okafor',
    ...overrides,
  };
}

/** A page of records made with a template. */
export function templateRecords(items: TemplateRecord[], overrides: Partial<TemplateRecords> = {}): TemplateRecords {
  return { items, total: items.length, page: 1, pageSize: 25, allRecords: items.length, onOlderVersions: items.filter((r) => r.templateVersion < 3).length, currentVersion: 3, ...overrides };
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests |\[ERROR\] TS[0-9]+" | sed -E "s/ \[plugin.*//" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] TS2305: Module '"../../api/types"' has no exported member 'TemplateRecord'.
✘ [ERROR] TS2305: Module '"../../api/types"' has no exported member 'TemplateRecords'.
✘ [ERROR] TS2305: Module '"../../api/types"' has no exported member 'TemplateRegister'.
✘ [ERROR] TS2305: Module '"../../api/types"' has no exported member 'TemplateRegisterItem'.
~~~~

- [ ] **Step 3: The register, New template, Archive and Restore**

In `client/src/app/admin/activity-words.ts`, replace:

~~~~ts
      return { event: 'Exported', tone: 'export' };
~~~~

with:

~~~~ts
      return { event: 'Exported', tone: 'export' };
    case 'publish':
      return { event: 'Published', tone: 'create' };
~~~~

In `client/src/app/admin/activity-words.ts`, replace:

~~~~ts
    }
    case 'LookupValue':
~~~~

with:

~~~~ts
    }
    case 'Template':
      return { ...base, kind: KINDS['Template']!, subject: item.subject ?? 'A template', link: item.subjectKey ? ['/admin/templates', item.subjectKey] : null, path: null };
    case 'TemplateDraft':
      return { ...base, event: 'Discarded the draft', kind: KINDS['Template']!, subject: item.subject ?? 'A template', link: item.subjectKey ? ['/admin/templates', item.subjectKey] : null, path: null };
    case 'LookupValue':
~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
            link: null,
            tag: 'Read only for now',
            icon: { shared: 'template' },
            purpose: 'The sections and fields each kind of record starts with, and every version of each. Editing them comes next.',
~~~~

with:

~~~~ts
            link: '/admin/templates',
            icon: { shared: 'template' },
            purpose: 'The sections and fields each kind of record starts with: edited as a draft, published as the next version.',
~~~~

In `client/src/app/admin/admin.routes.ts`, replace:

~~~~ts
    title: 'Lookups',
  },
  {
~~~~

with:

~~~~ts
    title: 'Lookups',
  },
  { path: 'templates', loadComponent: () => import('./templates/templates-page').then((m) => m.TemplatesPage), canActivate: [adminGuard], title: 'Templates' },
  {
~~~~

Create `client/src/app/admin/templates/archive-template-dialog.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, type ElementRef, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { TemplateRecords, TemplateRegisterItem } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { actionFailure, loadFailure } from '../../shared/problems';
import { templateCode } from '../../shared/template-codes';
import { ToastService } from '../../shared/toast.service';
import { TemplatesApi } from './templates-api';
import { archivedWords, records, unitOf } from './template-words';

/** How many of the records made with a template the archive dialog lists. */
export const ARCHIVE_LISTED = 50;

/**
 * Archive and Restore (the admin screens spec 4.2 and the templates sample): what changes and what doesn't. Archiving
 * lists the records made with the template, which keep working on their versions; the template is no longer offered and
 * can't be changed until it is restored. Restoring offers it again, by its name, unless an active template has taken it.
 */
@Component({
  selector: 'app-archive-template-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal" [class.modal--sm]="restoring()" #dialog aria-labelledby="ar-title" aria-describedby="ar-lede" (cancel)="cancel($event)" (close)="closed.emit()">
      <form novalidate (submit)="go($event)">
        <div class="modal__head">
          <h2 id="ar-title">{{ restoring() ? 'Restore' : 'Archive' }} {{ template().name }}?</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (problem(); as problem) {
            <div class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></div>
          }
          @if (restoring()) {
            <p class="modal__lede" id="ar-lede">It’s offered again when someone adds {{ template().appliesTo === 'system' ? 'a system' : 'a component' }}, as version {{ template().currentVersion }}, and it can be edited again.</p>
            <div class="manifest">
              <div class="manifest__strip" aria-hidden="true"><span>{{ archived() }}</span><span>{{ total() === 0 ? 'No records' : count() }}</span></div>
              <ol aria-label="Template to restore">
                <li>
                  <span class="mf__spine hatch" aria-hidden="true">{{ code() }}</span>
                  <span class="mf__name"><strong>{{ template().name }}</strong><span>{{ template().description || 'No description' }}</span></span>
                  <span class="mf__kind"><span class="kind">{{ template().appliesTo === 'system' ? 'Systems' : 'Components' }}</span></span>
                </li>
              </ol>
            </div>
          } @else {
            <p class="modal__lede" id="ar-lede">
              {{ template().name }} won’t be offered when someone adds {{ template().appliesTo === 'system' ? 'a system' : 'a component' }}.
              @if (total() === 0) {
                No {{ unit()[0] }} uses it.
              } @else {
                The {{ count() }} made with it {{ total() === 1 ? 'keeps' : 'keep' }} working{{ versions() }}.
              }
            </p>
            @if (list(); as list) {
              @if (list.items.length > 0) {
                <div class="manifest">
                  <div class="manifest__strip" aria-hidden="true"><span>{{ unit()[1] }} made with {{ template().name }}</span><span>{{ list.allRecords }} {{ list.allRecords === 1 ? 'record' : 'records' }} · {{ stripVersions() }}</span></div>
                  <ol [attr.aria-label]="unitTitle() + ' made with ' + template().name">
                    @for (r of list.items; track r.id) {
                      <li>
                        <span class="mf__spine" aria-hidden="true">{{ r.kind === 'system' ? (r.classCode ?? '–') : code() }}</span>
                        <span class="mf__name"><strong>{{ r.name }}</strong><span>{{ r.system ? 'Part of ' + r.system.name : r.ownerName ? 'Class ' + (r.classCode ?? '–') + ' · ' + r.ownerName : 'Class ' + (r.classCode ?? '–') }}</span></span>
                        <span class="mf__kind"><span class="stag stag--quiet"><span>v{{ r.templateVersion }}</span></span></span>
                      </li>
                    }
                  </ol>
                </div>
                @if (list.total > list.items.length) {
                  <p class="help">And {{ list.total - list.items.length }} more.</p>
                }
              }
            } @else if (loading()) {
              <p class="muted" role="status">Finding the records made with it…</p>
            }
            <dl class="keepchange">
              <div>
                <dt class="label"><app-icon name="check" size="xs" />Kept as they are</dt>
                <dd>
                  <ul>
                    @if (total() > 0) {
                      <li>{{ which() }}, with every value, link and knowledge entry</li>
                      <li>Their edit pages, exports and search results</li>
                    }
                    <li>Every version of {{ template().name }}, and its history</li>
                  </ul>
                </dd>
              </div>
              <div>
                <dt class="label"><app-icon name="archive" size="xs" />What changes</dt>
                <dd>
                  <ul>
                    <li>“Add {{ unit()[0] }}” no longer offers it</li>
                    <li>It leaves this list unless “Show archived” is on</li>
                    <li>It can’t be edited until it’s restored</li>
                  </ul>
                </dd>
              </div>
            </dl>
          }
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" data-cancel (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="busy() ? 'true' : null">
            <app-icon [name]="restoring() ? 'retry' : 'archive'" />{{ busy() ? (restoring() ? 'Restoring…' : 'Archiving…') : (restoring() ? 'Restore ' : 'Archive ') + template().name }}
          </button>
        </div>
      </form>
    </dialog>
  `,
})
export class ArchiveTemplateDialog {
  private readonly api = inject(TemplatesApi);
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly toasts = inject(ToastService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  readonly template = input.required<TemplateRegisterItem>();

  /** Done: true when the template was archived, false when restored. */
  readonly done = output<boolean>();
  readonly closed = output();

  protected readonly list = signal<TemplateRecords | null>(null);
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);

  protected readonly restoring = computed(() => this.template().isArchived);
  protected readonly code = computed(() => templateCode(this.template().id, this.template().name));
  protected readonly unit = computed(() => unitOf(this.template().appliesTo));
  protected readonly unitTitle = computed(() => this.unit()[1].charAt(0).toUpperCase() + this.unit()[1].slice(1));
  protected readonly total = computed(() => this.template().records.reduce((sum, r) => sum + r.records, 0));
  protected readonly count = computed(() => records(this.total(), this.template().appliesTo));
  protected readonly archived = computed(() => archivedWords(this.template(), this.auth.user()?.displayName, this.now()));

  /** ", on version 1", ", on versions 2 and 3": where the records are. */
  protected readonly versions = computed(() => {
    const on = this.template().records.map((r) => r.version).sort((a, b) => a - b);
    if (on.length === 0) {
      return '';
    }

    return on.length === 1 ? `, on version ${on[0]}` : `, on versions ${on.slice(0, -1).join(', ')} and ${on.at(-1)}`;
  });

  /** "all on v1", "on v2 and v3": the manifest strip's versions. */
  protected readonly stripVersions = computed(() => {
    const on = this.template().records.map((r) => `v${r.version}`).sort();
    return on.length === 1 ? `all on ${on[0]}` : `on ${on.slice(0, -1).join(', ')} and ${on.at(-1)}`;
  });

  /** "The component", "Both components", "All 7 systems": what is kept. */
  protected readonly which = computed(() => {
    const [one, many] = this.unit();
    const total = this.total();
    return total === 1 ? `The ${one}` : total === 2 ? `Both ${many}` : `All ${total} ${many}`;
  });

  constructor() {
    afterNextRender(() => {
      this.dialog().nativeElement.showModal();
      this.dialog().nativeElement.querySelector<HTMLElement>('[data-cancel]')?.focus();
    });
    afterNextRender(() => void this.load());
  }

  private async load(): Promise<void> {
    if (this.restoring() || this.total() === 0) {
      return;
    }

    this.loading.set(true);
    try {
      this.list.set(await this.api.records(this.template().id, 1, ARCHIVE_LISTED, null));
    } catch (error) {
      this.problem.set(loadFailure(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected async go(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }

    const template = this.template();
    const restoring = this.restoring();
    this.busy.set(true);
    this.problem.set(null);
    try {
      if (restoring) {
        await this.api.restore(template.id);
        this.toasts.show(`${template.name} restored. It’s offered for new ${this.unit()[1]} again.`);
      } else {
        await this.api.archive(template.id);
        this.toasts.show(this.total() === 0 ? `${template.name} archived.` : `${template.name} archived. Its ${this.count()} ${this.total() === 1 ? 'keeps' : 'keep'} working.`);
      }

      this.busy.set(false);
      this.done.emit(!restoring);
      this.dialog().nativeElement.close();
    } catch (error) {
      this.busy.set(false);
      this.problem.set(actionFailure(error, restoring ? 'restore templates' : 'archive templates'));
    }
  }

  protected close(): void {
    if (!this.busy()) {
      this.dialog().nativeElement.close();
    }
  }

  protected cancel(event: Event): void {
    if (this.busy()) {
      event.preventDefault();
    }
  }
}
~~~~

Create `client/src/app/admin/templates/new-template-dialog.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, type ElementRef, afterNextRender, inject, Injector, output, signal, viewChild } from '@angular/core';
import type { TemplateAppliesTo } from '../../api/types';
import { Icon } from '../../shared/icon';
import { actionFailure, validationErrors } from '../../shared/problems';
import { ToastService } from '../../shared/toast.service';
import { TemplateStarts } from './template-starts';
import { TemplatesApi } from './templates-api';

/**
 * New template (the admin screens spec 4.2 and 4.6, and the templates sample's dialog): its name, unique among active
 * templates, and its kind, which can't change later; and what it starts with, the core fields every record has and a
 * Certificates and secrets section. It opens as a draft: nobody can choose it until version 1 is published.
 */
@Component({
  selector: 'app-new-template-dialog',
  imports: [Icon, TemplateStarts],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal" #dialog aria-labelledby="nt-title" (cancel)="cancel($event)" (close)="closed.emit()">
      <form novalidate (submit)="create($event)">
        <div class="modal__head">
          <h2 id="nt-title">New template</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (problem(); as problem) {
            <div class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></div>
          }
          <div class="field">
            <label class="flabel" for="nt-name">Name <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
            <input class="input" id="nt-name" autocomplete="off" maxlength="200" [value]="name()" (input)="typed($event)" [attr.aria-invalid]="nameError() ? 'true' : null" [attr.aria-describedby]="nameError() ? 'nt-name-err nt-name-h' : 'nt-name-h'" />
            <p class="help" id="nt-name-h">What people pick when they add a record, such as “Cloud Service”. No two active templates share a name.</p>
            @if (nameError(); as error) {
              <p class="ferror" id="nt-name-err"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
            }
          </div>
          <fieldset class="kindpick">
            <legend class="flabel">For <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
            <label class="rplate"><input type="radio" name="nt-kind" value="system" [checked]="kind() === 'system'" (change)="kind.set('system')" /><b><app-icon name="systems" />Systems</b><small>Things people look up: each has a class, an owner and review dates, and is listed under Systems.</small></label>
            <label class="rplate"><input type="radio" name="nt-kind" value="component" [checked]="kind() === 'component'" (change)="kind.set('component')" /><b><app-icon name="layers" />Components</b><small>Parts of a system, such as a feed, a job or a database. Each has its own page under its system.</small></label>
          </fieldset>
          <p class="help">The kind can’t change later.</p>
          <app-template-starts />
          <p class="help">Every record has the core fields, so search, the on-call summary and the dashboard can rely on them. You can relabel them, not remove them. Add the rest in the editor.</p>
        </div>
        <div class="modal__foot">
          <p class="help">It opens as a draft until you publish version 1.</p>
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="busy() ? 'true' : null"><app-icon name="plus" />{{ busy() ? 'Creating…' : 'Create draft' }}</button>
        </div>
      </form>
    </dialog>
  `,
  styles: `
    .kindpick { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-2); border: 0; padding: 0; margin: 0; min-width: 0; }
    .kindpick > legend { padding: 0; margin-bottom: var(--s-2); float: left; width: 100%; grid-column: 1 / -1; }
    .rplate b .ico { color: var(--c-steel); }
    .rplate { position: relative; display: flex; flex-direction: column; gap: var(--s-1); padding: var(--s-3); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer; }
    .rplate input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
    .rplate b { display: flex; align-items: center; gap: var(--s-2); font-size: var(--fs-md); font-weight: 600; }
    .rplate b::after { content: ''; margin-left: auto; width: var(--lamp); height: var(--lamp); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); }
    .rplate small { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; }
    .rplate:hover { border-color: var(--c-ink); }
    .rplate:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); background: var(--c-link-soft); }
    .rplate:has(input:checked) b::after { background: var(--c-amber); border-color: var(--c-amber-line); }
    .rplate:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
    .modal__foot .help { margin-right: auto; }
    @media (max-width: 760px) { .kindpick { grid-template-columns: minmax(0, 1fr); } }
    @media (forced-colors: active) {
      .rplate:has(input:checked) { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
      .rplate:has(input:checked) b::after { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
    }
    @media (max-width: 520px) {
      .modal__foot .help { width: 100%; }
      .modal__foot .btn { flex: 1 1 auto; }
    }
  `,
})
export class NewTemplateDialog {
  private readonly api = inject(TemplatesApi);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** The new template's id: its draft opens. */
  readonly created = output<string>();
  readonly closed = output();

  protected readonly name = signal('');
  protected readonly kind = signal<TemplateAppliesTo>('system');
  protected readonly nameError = signal<string | null>(null);
  protected readonly problem = signal<string | null>(null);
  protected readonly busy = signal(false);

  constructor() {
    afterNextRender(() => {
      this.dialog().nativeElement.showModal();
      this.dialog().nativeElement.querySelector<HTMLInputElement>('#nt-name')?.focus();
    });
  }

  protected typed(event: Event): void {
    this.name.set((event.target as HTMLInputElement).value);
    this.nameError.set(null);
  }

  protected async create(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }

    const name = this.name().trim();
    if (!name) {
      this.refuse('Enter a name.');
      return;
    }

    this.busy.set(true);
    this.problem.set(null);
    try {
      const editor = await this.api.create(name, this.kind());
      this.toasts.show(`${editor.template.name} created as a draft. Publish version 1 to offer it.`);
      this.created.emit(editor.template.id);
      this.dialog().nativeElement.close();
    } catch (error) {
      const errors = validationErrors(error);
      if (errors?.['name']?.[0]) {
        this.refuse(errors['name'][0]);
      } else {
        this.problem.set(actionFailure(error, 'create templates'));
      }
    } finally {
      this.busy.set(false);
    }
  }

  protected close(): void {
    if (!this.busy()) {
      this.dialog().nativeElement.close();
    }
  }

  protected cancel(event: Event): void {
    if (this.busy()) {
      event.preventDefault();
    }
  }

  private refuse(message: string): void {
    this.nameError.set(message);
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLInputElement>('#nt-name')?.focus(), { injector: this.injector });
  }
}
~~~~

Create `client/src/app/admin/templates/rev-pair.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../../shared/icon';
import { revisionWords } from './template-words';

/**
 * The revision pair (the 6b samples' one new shape): a published version is a solid block; the draft, the next version,
 * is the same block drawn as an empty dashed slot, there but not real yet. Nothing published is a dashed "–". With
 * captions it is the editor's head ("Published", "Draft", "None yet"); `filled` plays the draft filling in (publishing).
 */
@Component({
  selector: 'app-rev-pair',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="rev" [class.rev--sm]="size() === 'sm'" [class.rev--caps]="captions()" role="img" [attr.aria-label]="said()">
      @if (current() > 0) {
        <span class="rev__v" [class.is-filled]="filled()"><small>v</small>{{ current() }}</span>
      } @else {
        <span class="rev__v rev__v--none">–</span>
      }
      @if (draft(); as draft) {
        <app-icon name="arrow" />
        <span class="rev__v rev__v--draft"><small>v</small>{{ draft }}</span>
      }
      @if (captions()) {
        <span class="rev__k">{{ current() > 0 ? (draft() ? 'Published' : 'Published · no draft') : 'None yet' }}</span>
        @if (draft()) {
          <span class="rev__k rev__k--draft">Draft</span>
        }
      }
    </span>
  `,
  styles: `
    :host { display: inline-flex; flex: none; --rev-h: 44px; --rev-h-sm: 30px; }
    .rev { display: inline-flex; align-items: center; gap: var(--s-1); vertical-align: middle; }
    .rev > .ico { color: var(--c-steel); }
    .rev__v { display: inline-flex; align-items: baseline; justify-content: center; gap: var(--s-0); min-width: var(--rev-h); height: var(--rev-h); padding: var(--s-1) var(--s-2) 0; border: var(--line-2) solid var(--c-block); border-radius: var(--r-1); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-2xl)/1 var(--f-label); font-variant-numeric: tabular-nums; }
    .rev__v small { font-size: var(--fs-sm); color: var(--c-on-block-dim); }
    .rev__v--draft { background: var(--c-raised); color: var(--c-ink); border-style: dashed; border-color: var(--c-amber-line); }
    .rev__v--draft small { color: var(--c-steel); }
    .rev__v--none { background: transparent; color: var(--c-steel); border-style: dashed; border-color: var(--c-hairline-strong); }
    .rev--sm .rev__v { min-width: var(--rev-h-sm); height: var(--rev-h-sm); padding: var(--s-1) var(--s-1) 0; font-size: var(--fs-lg); }
    .rev--sm .rev__v small { font-size: var(--fs-2xs); }
    .rev--sm > .ico { width: var(--icon-xs); height: var(--icon-xs); }
    .rev--caps { display: inline-grid; grid-template-columns: auto auto auto; gap: var(--s-1); justify-items: center; }
    .rev__k { grid-column: 1; font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); white-space: nowrap; }
    .rev__k--draft { grid-column: 3; }
    .rev--caps:not(:has(.rev__v--draft)) { grid-template-columns: auto; }
    .rev__v.is-filled { animation: fillin 900ms var(--ease) both; }
    @keyframes fillin {
      0%, 60% { background: var(--c-raised); color: var(--c-ink); border-style: dashed; border-color: var(--c-amber-line); }
      100% { background: var(--c-block); color: var(--c-on-block); border-style: solid; border-color: var(--c-block); }
    }
    @media (prefers-reduced-motion: reduce) { .rev__v.is-filled { animation: none; } }
  `,
})
export class RevPair {
  /** The current version; 0 when nothing is published. */
  readonly current = input.required<number>();
  /** The draft's version, or null when there is no draft. */
  readonly draft = input<number | null>(null);
  readonly size = input<'sm' | 'lg'>('lg');
  readonly captions = input(false);
  readonly filled = input(false);

  protected readonly said = computed(() => revisionWords(this.current(), this.draft()));
}
~~~~

Create `client/src/app/admin/templates/template-starts.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { Icon } from '../../shared/icon';

/** What a new template starts with (TemplateService.BlankDefinition): the core sections, then Certificates and secrets. */
const STARTS = [
  { title: 'Overview', fields: 'Long description', core: true },
  { title: 'Environments', fields: 'Servers', core: true },
  { title: 'Support contacts', fields: 'Support contacts', core: true },
  { title: 'Certificates and secrets', fields: 'Certificates, Secrets', core: false },
] as const;

/** New template's "It starts with": four sections, the three core ones locked, and five fields. */
@Component({
  selector: 'app-template-starts',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="starts__strip"><span id="nt-starts-k">It starts with</span><span>4 sections · 5 fields</span></div>
    <ol aria-labelledby="nt-starts-k">
      @for (section of starts; track section.title; let i = $index) {
        <li>
          <span class="starts__no" aria-hidden="true">0{{ i + 1 }}</span>
          <span class="starts__sec"><strong>{{ section.title }}</strong><span>{{ section.fields }}</span></span>
          @if (section.core) {
            <span class="starts__lock"><app-icon name="lock" size="xs" />Core</span>
          } @else {
            <span class="starts__lock">Yours to change</span>
          }
        </li>
      }
    </ol>
  `,
  styles: `
    :host { display: block; border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); overflow: hidden; background: var(--c-raised); }
    .starts__strip { display: flex; justify-content: space-between; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-1) var(--s-3); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); font: 600 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    li { display: grid; grid-template-columns: var(--spine-w-sm) minmax(0, 1fr) auto; align-items: stretch; border-bottom: var(--line) solid var(--c-hairline); }
    li:last-child { border-bottom: 0; }
    .starts__no { display: grid; place-items: center; background: var(--c-panel); border-right: var(--line) solid var(--c-hairline); font: 500 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); }
    .starts__sec { padding: var(--s-2) var(--s-3); min-width: 0; }
    .starts__sec strong { display: block; font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .starts__sec span { display: block; font-size: var(--fs-sm); color: var(--c-steel); }
    .starts__lock { display: flex; align-items: center; gap: var(--s-1); padding: var(--s-2) var(--s-3); font-size: var(--fs-xs); color: var(--c-steel); white-space: nowrap; }
    @media (max-width: 520px) {
      li { grid-template-columns: var(--spine-w-sm) minmax(0, 1fr); }
      .starts__lock { grid-column: 2; padding-top: 0; }
    }
  `,
})
export class TemplateStarts {
  protected readonly starts = STARTS;
}
~~~~

Create `client/src/app/admin/templates/template-words.ts`:

~~~~ts
import type { TemplateAppliesTo, TemplateRegisterItem } from '../../api/types';
import { dayWords, longDate, timeOf } from '../admin-words';

/** The name VITALS writes for its own work: the templates it installs were published by "System". */
export const SYSTEM_NAME = 'System';

/** "system" and "systems", or "component" and "components". */
export function unitOf(kind: TemplateAppliesTo): readonly [string, string] {
  return kind === 'system' ? ['system', 'systems'] : ['component', 'components'];
}

/** "1 system", "7 components". */
export function records(n: number, kind: TemplateAppliesTo): string {
  const [one, many] = unitOf(kind);
  return `${n.toLocaleString('en-US')} ${n === 1 ? one : many}`;
}

/** Who did it: "you", VITALS for its own work, or the person's name. */
export function byWho(name: string, me: string | undefined): string {
  return name === me ? 'you' : name === SYSTEM_NAME ? 'VITALS' : name;
}

/** When, for a moment named on these pages: "today at 14:41", or "Jun 12, 2026". */
export function whenWords(at: string, now: Date): string {
  const moment = new Date(at);
  return dayWords(moment, now) === 'today' ? `today at ${timeOf(moment)}` : longDate(moment);
}

/**
 * The current version's line: "Published Jun 12, 2026 by Sam Whitaker", "Published Jan 14, 2025, when VITALS was
 * installed" (VITALS's own version 1), or "Not published yet".
 */
export function publishedWords(item: Pick<TemplateRegisterItem, 'currentVersion' | 'publishedAt' | 'publishedBy'>, me: string | undefined, now: Date): string {
  if (item.currentVersion === 0 || !item.publishedAt || !item.publishedBy) {
    return 'Not published yet';
  }

  const when = whenWords(item.publishedAt, now);
  return item.publishedBy === SYSTEM_NAME && item.currentVersion === 1
    ? `Published ${when}, when VITALS was installed`
    : `Published ${when} by ${byWho(item.publishedBy, me)}`;
}

/** The draft's line: who saved it last, and when ("saved today at 14:30", "saved Sep 30"). */
export function draftWords(draft: { readonly updatedAt: string; readonly updatedBy: string }, me: string | undefined, now: Date): { readonly by: string; readonly when: string } {
  const at = new Date(draft.updatedAt);
  const day = dayWords(at, now);
  return { by: byWho(draft.updatedBy, me), when: `saved ${day === 'today' ? `today at ${timeOf(at)}` : day}` };
}

/** "Archived Apr 2, 2026 by Sam Whitaker". */
export function archivedWords(item: Pick<TemplateRegisterItem, 'archivedAt' | 'archivedBy'>, me: string | undefined, now: Date): string {
  return item.archivedAt && item.archivedBy ? `Archived ${whenWords(item.archivedAt, now)} by ${byWho(item.archivedBy, me)}` : 'Archived';
}

/** One version's records, as the register's tags show them. */
export interface VersionTag {
  readonly version: number;
  readonly count: number;
  readonly old: boolean;
  /** "5 systems on version 3", "2 systems on version 2, an older version". */
  readonly label: string;
}

/** The register's "Records by version": a tag per version, and what they add up to. */
export function versionTags(item: Pick<TemplateRegisterItem, 'currentVersion' | 'records' | 'appliesTo'>): { readonly tags: readonly VersionTag[]; readonly note: string } {
  if (item.currentVersion === 0) {
    return { tags: [], note: 'Not offered yet. Publish version 1 first.' };
  }

  const total = item.records.reduce((sum, r) => sum + r.records, 0);
  if (total === 0) {
    return { tags: [], note: 'No records' };
  }

  const older = item.records.filter((r) => r.version < item.currentVersion).reduce((sum, r) => sum + r.records, 0);
  const tags = item.records.map((r) => {
    const old = r.version < item.currentVersion;
    return { version: r.version, count: r.records, old, label: `${records(r.records, item.appliesTo)} on version ${r.version}${old ? ', an older version' : ''}` };
  });
  const note = older > 0 ? `${older} on an older version` : total === 1 ? 'All on the current version' : `All ${total} on the current version`;
  return { tags, note };
}

/** "Version 3, with a draft of version 4", "Not published yet, with a draft of version 1": the revision pair, said. */
export function revisionWords(current: number, draft: number | null): string {
  return `${current > 0 ? `Version ${current}` : 'Not published yet'}${draft !== null ? `, with a draft of version ${draft}` : ''}`;
}
~~~~

Create `client/src/app/admin/templates/templates-api.ts`:

~~~~ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  type SaveTemplateDraftRequest,
  type TemplateAppliesTo,
  type TemplateDetails,
  type TemplateEditor,
  type TemplateRecords,
  type TemplateReview,
  type TemplateSummary,
  apiBase,
} from '../../api/types';

/**
 * The template editor's requests (the admin screens spec 4.5), for Administrators: a new template as a draft, its name
 * and description, archiving and restoring, the draft (read, saved with its stamp, discarded), the publish review,
 * publishing, bringing in a version published meanwhile, and the records made with a template.
 */
@Injectable({ providedIn: 'root' })
export class TemplatesApi {
  private readonly http = inject(HttpClient);

  /** A new template, which starts as a draft. */
  create(name: string, appliesTo: TemplateAppliesTo): Promise<TemplateEditor> {
    return firstValueFrom(this.http.post<TemplateEditor>(`${apiBase}/templates/drafts`, { name, appliesTo }));
  }

  details(id: string, name: string, description: string | null): Promise<TemplateSummary> {
    return firstValueFrom(this.http.put<TemplateSummary>(`${apiBase}/templates/${id}/details`, { name, description }));
  }

  archive(id: string): Promise<TemplateSummary> {
    return firstValueFrom(this.http.delete<TemplateSummary>(`${apiBase}/templates/${id}`));
  }

  restore(id: string): Promise<TemplateSummary> {
    return firstValueFrom(this.http.post<TemplateSummary>(`${apiBase}/templates/${id}/restore`, {}));
  }

  editor(id: string): Promise<TemplateEditor> {
    return firstValueFrom(this.http.get<TemplateEditor>(`${apiBase}/templates/${id}/draft`));
  }

  saveDraft(id: string, request: SaveTemplateDraftRequest): Promise<TemplateEditor> {
    return firstValueFrom(this.http.put<TemplateEditor>(`${apiBase}/templates/${id}/draft`, request));
  }

  discard(id: string, stamp: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${apiBase}/templates/${id}/draft`, { params: { concurrencyStamp: stamp } }));
  }

  review(id: string): Promise<TemplateReview> {
    return firstValueFrom(this.http.get<TemplateReview>(`${apiBase}/templates/${id}/draft/review`));
  }

  publish(id: string, stamp: string): Promise<TemplateDetails> {
    return firstValueFrom(this.http.post<TemplateDetails>(`${apiBase}/templates/${id}/draft/publish`, { concurrencyStamp: stamp }));
  }

  bringIn(id: string, stamp: string, version: number): Promise<TemplateEditor> {
    return firstValueFrom(this.http.post<TemplateEditor>(`${apiBase}/templates/${id}/draft/bring-in`, { concurrencyStamp: stamp, version }));
  }

  records(id: string, page: number, pageSize: number, olderThan: number | null): Promise<TemplateRecords> {
    const params: Record<string, number> = { page, pageSize };
    if (olderThan !== null) {
      params['olderThan'] = olderThan;
    }

    return firstValueFrom(this.http.get<TemplateRecords>(`${apiBase}/templates/${id}/records`, { params }));
  }
}
~~~~

Create `client/src/app/admin/templates/templates-page.css`:

~~~~css
:host { display: block; --col-tver: 268px; --col-trecs: 236px; --col-tact: 112px; }
.treg .reg__status { min-height: calc(var(--control-h) + var(--s-3)); }
.treg .reg__status .switch { height: var(--control-h-sm); font-size: var(--fs-sm); }
.treg__loading { padding: var(--s-5); }
.ttab col.c-ver { width: var(--col-tver); }
.ttab col.c-recs { width: var(--col-trecs); }
.ttab col.c-act { width: var(--col-tact); }
.spine__code { display: block; font: 700 var(--fs-xl)/1 var(--f-label); letter-spacing: var(--tracking-label); }
.spine--new { background: var(--c-raised); color: var(--c-ink); }
.spine--new .spine__code { display: inline-grid; place-items: center; padding: var(--s-1) var(--s-1) 0; border: var(--line-2) dashed var(--c-amber-line); border-radius: var(--r-1); }
.tdesc { display: block; margin-top: var(--s-1); font-size: var(--fs-sm); color: var(--c-steel); line-height: 1.4; max-width: var(--prose-w); }
.tver { display: flex; flex-direction: column; align-items: flex-start; gap: var(--s-1); }
.tver__sub { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; }
.tver__sub b { color: var(--c-ink); font-weight: 600; }
.draft { display: inline-flex; align-items: center; gap: var(--s-1); white-space: nowrap; font: 700 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink); }
.draft::before { content: ""; width: var(--s-2); height: var(--s-2); flex: none; background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
.vtags { position: relative; z-index: 1; display: flex; flex-wrap: wrap; gap: var(--s-1); }
.t-act .btn { position: relative; z-index: 1; }
.vtag { text-decoration: none; }
.vtag:hover { box-shadow: inset 0 calc(-1 * var(--line-2)) 0 currentColor; }
.vtag > span:first-child { min-width: var(--s-6); justify-content: center; text-transform: none; }
.vtag--old { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
.vtag--old > span + span { border-left-color: var(--c-amber-line); }
.vtags__note { flex-basis: 100%; font-size: var(--fs-xs); color: var(--c-steel); }
.tnone { font-size: var(--fs-sm); color: var(--c-steel); }
.rrow.is-off .tdesc { color: var(--c-steel); }
.t-act .btn--quiet { color: var(--c-steel); }
.t-act .btn--quiet:hover { color: var(--c-ink); background: var(--c-row-hover); }
.archtag { display: inline-flex; align-items: center; margin-left: var(--s-2); padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); color: var(--c-steel); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; vertical-align: middle; }
.grp th { padding: var(--s-2) var(--s-4) !important; background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); border-top: var(--line-2) solid var(--c-plate-edge); text-align: left; font: 700 var(--fs-sm)/1.2 var(--f-label) !important; letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink); }
tbody:first-of-type .grp th { border-top: 0; }
.grp th span { margin-left: var(--s-2); font: 400 var(--fs-xs)/1.2 var(--f-body); text-transform: none; letter-spacing: 0; color: var(--c-steel); }
@media (max-width: 1280px) { :host { --col-trecs: 200px; --col-tver: 208px; } }
@media (max-width: 760px) {
  .ttab .rrow { grid-template-columns: var(--spine-w-sm) minmax(0, 1fr); }
  .ttab .grp { display: block; border-bottom: var(--line) solid var(--c-hairline); }
  .ttab .grp th { display: block; white-space: normal; }
  .ttab .grp th span { display: block; margin: var(--s-0) 0 0; }
  .ttab .rrow > .spine { grid-row: 1 / span 4; }
  .ttab .rrow > td { grid-column: 2; }
  .ttab .rrow .col-name { padding-top: var(--s-3) !important; }
  .ttab .rrow .t-act { padding-bottom: var(--s-3) !important; text-align: left; }
  .ttab .rrow .t-act:empty { display: none; }
  .ttab td[data-label]::before { content: attr(data-label); display: block; margin-bottom: var(--s-1); font: 600 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
  .spine__code { font-size: var(--fs-md); }
  .archtag { margin: var(--s-1) 0 0; }
}
@media (forced-colors: active) {
  .draft::before { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; }
  .spine--new .spine__code { border-color: CanvasText; }
}
~~~~

Create `client/src/app/admin/templates/templates-page.html`:

~~~~html
<section class="screen" aria-labelledby="t-title">
  <div class="page-head">
    <div>
      <p class="eyebrow"><a routerLink="/admin">Administration</a> <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p>
      <h1 class="page-title" id="t-title" tabindex="-1" data-focus>Templates</h1>
      <p class="page-sub">The sections and fields each kind of record starts with. Changes go into a draft that only Administrators see; publishing it makes the next version.</p>
    </div>
    <div class="actions"><button class="btn btn--primary" type="button" (click)="creating.set(true)"><app-icon name="plus" />New template</button></div>
  </div>

  <section class="reg treg" aria-labelledby="reg-title">
    <div class="reg__strip" aria-hidden="true"><span>VITALS · Templates register</span><span>A record keeps the version it was made with until its editor accepts an update</span><span>{{ active() }} active · {{ archived() }} archived</span></div>
    <h2 class="sr-only" id="reg-title">Templates</h2>
    @if (failure(); as failure) {
      <div class="regmsg">
        <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
        <div class="regmsg__body" role="alert">
          <h3>The templates didn’t load</h3>
          <p>{{ failure }}</p>
          <div class="actions"><button class="btn" type="button" (click)="register.reload()"><app-icon name="retry" />Try again</button></div>
        </div>
      </div>
    } @else if (register.hasValue()) {
      <div class="reg__status">
        <p>
          <strong>{{ active() }} {{ active() === 1 ? 'template' : 'templates' }}</strong>
          @if (drafts() > 0) {
            · {{ drafts() }} with a draft open
          }
          @if (showArchived() && archived() > 0) {
            · {{ archived() }} archived shown
          }
        </p>
        <button class="switch" type="button" role="switch" [attr.aria-checked]="showArchived()" (click)="showArchived.set(!showArchived())"><span class="switch__track" aria-hidden="true"></span><span>Show archived ({{ archived() }})</span></button>
      </div>
      <table class="rtab ttab">
        <caption class="sr-only">Templates, systems first, then components</caption>
        <colgroup><col class="c-cls" /><col /><col class="c-ver" /><col class="c-recs" /><col class="c-act" /></colgroup>
        <thead>
          <tr><th scope="col" class="th-cls">Code</th><th scope="col">Template</th><th scope="col">Version</th><th scope="col">Records by version</th><th scope="col"><span class="sr-only">Archive or restore</span></th></tr>
        </thead>
        @for (group of groups(); track group.kind) {
          <tbody>
            <tr class="grp"><th scope="colgroup" colspan="5">{{ group.title }} <span>{{ group.rows.length }} · {{ group.note }}</span></th></tr>
            @for (row of group.rows; track row.item.id) {
              @let t = row.item;
              <tr class="rrow" [class.is-off]="t.isArchived">
                <th scope="row" class="spine" [class.hatch]="t.isArchived" [class.spine--new]="t.currentVersion === 0">
                  <span class="spine__code" aria-hidden="true">{{ row.code }}</span><span class="sr-only">{{ t.name }}</span>
                </th>
                <td class="col-name tname">
                  <span class="rrow__name"><a [routerLink]="['/admin/templates', t.id]">{{ t.name }}</a></span>
                  @if (row.archived; as archived) {
                    <span class="archtag">{{ archived }}</span>
                  }
                  <span class="tdesc">{{ t.description || 'No description yet' }}</span>
                </td>
                <td class="col-ver" data-label="Version">
                  <div class="tver">
                    <app-rev-pair [current]="t.currentVersion" [draft]="row.draft" size="sm" />
                    <span class="tver__sub">{{ row.published }}</span>
                    @if (row.draftBy; as d) {
                      <span class="draft">Draft</span>
                      <span class="tver__sub">By <b>{{ d.by }}</b>, {{ d.when }}</span>
                    }
                  </div>
                </td>
                <td class="col-recs" data-label="Records by version">
                  @if (row.versions.tags.length === 0) {
                    <span class="tnone">{{ row.versions.note }}</span>
                  } @else {
                    <div class="vtags">
                      @for (tag of row.versions.tags; track tag.version) {
                        <a class="stag vtag" [class.vtag--old]="tag.old" [routerLink]="['/admin/templates', t.id]" [queryParams]="{ view: 'records' }" [attr.aria-label]="tag.label"><span>v{{ tag.version }}</span><span>{{ tag.count }}</span></a>
                      }
                      <span class="vtags__note">{{ row.versions.note }}</span>
                    </div>
                  }
                </td>
                <td class="t-act">
                  @if (t.isArchived) {
                    <button class="btn btn--sm" type="button" (click)="archiving.set(t)"><app-icon name="retry" size="xs" />Restore…</button>
                  } @else if (t.currentVersion > 0) {
                    <button class="btn btn--sm btn--quiet" type="button" [attr.aria-label]="'Archive ' + t.name + '…'" (click)="archiving.set(t)"><app-icon name="archive" size="xs" />Archive…</button>
                  }
                </td>
              </tr>
            }
          </tbody>
        }
      </table>
      <div class="reg__foot"><span>Archived templates aren’t offered for new records. Records that use one keep working.</span><span>Every publish, archive and restore goes in the audit log</span></div>
    } @else {
      <p class="muted treg__loading" role="status">Loading the templates…</p>
    }
  </section>
</section>

@if (creating()) {
  <app-new-template-dialog (created)="created($event)" (closed)="creating.set(false)" />
}
@if (archiving(); as template) {
  <app-archive-template-dialog [template]="template" (done)="changed($event)" (closed)="archiving.set(null)" />
}
~~~~

Create `client/src/app/admin/templates/templates-page.ts`:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { type TemplateRegister, type TemplateRegisterItem, apiBase } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { loadFailure } from '../../shared/problems';
import { templateCode } from '../../shared/template-codes';
import { ArchiveTemplateDialog } from './archive-template-dialog';
import { NewTemplateDialog } from './new-template-dialog';
import { RevPair } from './rev-pair';
import { archivedWords, draftWords, publishedWords, versionTags } from './template-words';

/** One template, ready to show. */
interface Row {
  readonly item: TemplateRegisterItem;
  readonly code: string;
  readonly draft: number | null;
  readonly published: string;
  readonly draftBy: { readonly by: string; readonly when: string } | null;
  readonly archived: string | null;
  readonly versions: ReturnType<typeof versionTags>;
}

const GROUPS = [
  { kind: 'system', title: 'Systems', note: 'Each one appears in the Systems list' },
  { kind: 'component', title: 'Components', note: 'Each one is part of a system' },
] as const;

/**
 * Templates (`/admin/templates`, the admin screens spec 4.2 and the approved sample templates-list.html): the register
 * of templates, systems' first, then components', each opening from anywhere on its row, with its code on the dark spine (dashed while nothing is
 * published, hatched when archived), its name and description, its version as a revision pair with who published it
 * (and its draft, who saved it last), and how many records use each version, older versions in amber, each linking to
 * the template's Records view. Archived templates show behind a switch. New template asks for a name and a kind and opens
 * the new template's draft; Archive and Restore say what changes and what doesn't.
 */
@Component({
  selector: 'app-templates-page',
  imports: [ArchiveTemplateDialog, Icon, NewTemplateDialog, RevPair, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './templates-page.html',
  styleUrl: './templates-page.css',
})
export class TemplatesPage {
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly showArchived = signal(false);
  protected readonly register = httpResource<TemplateRegister>(() => ({ url: `${apiBase}/templates/register`, params: { includeArchived: true } }));
  protected readonly failure = computed(() => (this.register.error() ? loadFailure(this.register.error()) : null));

  /** The dialog open now: New template, or Archive or Restore of a template. */
  protected readonly creating = signal(false);
  protected readonly archiving = signal<TemplateRegisterItem | null>(null);

  protected readonly rows = computed<Row[]>(() => {
    const me = this.auth.user()?.displayName;
    const now = this.now();
    return (this.register.hasValue() ? this.register.value().items : []).map((item) => ({
      item,
      code: templateCode(item.id, item.name),
      draft: item.draft ? item.draft.baseVersion + 1 : null,
      published: publishedWords(item, me, now),
      draftBy: item.draft ? draftWords(item.draft, me, now) : null,
      archived: item.isArchived ? archivedWords(item, me, now) : null,
      versions: versionTags(item),
    }));
  });

  protected readonly groups = computed(() =>
    GROUPS.map((group) => ({ ...group, rows: this.rows().filter((row) => row.item.appliesTo === group.kind && (this.showArchived() || !row.item.isArchived)) })).filter(
      (group) => group.rows.length > 0,
    ),
  );

  protected readonly active = computed(() => (this.register.hasValue() ? this.register.value().active : 0));
  protected readonly archived = computed(() => (this.register.hasValue() ? this.register.value().archived : 0));
  protected readonly drafts = computed(() => this.rows().filter((row) => row.draft !== null && !row.item.isArchived).length);

  /** After New template: the new template's draft. */
  protected created(id: string): void {
    this.creating.set(false);
    void this.router.navigate(['/admin/templates', id]);
  }

  /** After Archive or Restore: the register again (an archived template shown where it is), the focus on the title. */
  protected changed(archived: boolean): void {
    this.archiving.set(null);
    if (archived) {
      this.showArchived.set(true);
    }

    this.register.reload();
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#t-title')?.focus(), { injector: this.injector });
  }
}
~~~~

In `client/src/app/api/types.ts`, replace:

~~~~ts

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
~~~~

with:

~~~~ts

/** Templates (6b): the register, the records made with a template, drafts, the publish review. */
export type TemplateRegister = Schemas['TemplateRegisterResponse'];
export type TemplateRegisterItem = Schemas['TemplateRegisterItemResponse'];
export type TemplateRecords = Schemas['TemplateRecordsResponse'];
export type TemplateRecord = Schemas['TemplateRecordResponse'];
export type TemplateEditor = Schemas['TemplateEditorResponse'];
export type TemplateDraft = Schemas['TemplateDraftResponse'];
export type TemplateDefinition = Schemas['TemplateDefinitionResponse'];
export type PublishedField = Schemas['PublishedFieldResponse'];
export type DraftProblem = Schemas['DraftProblemResponse'];
export type SaveTemplateDraftRequest = Schemas['SaveTemplateDraftRequest'];
export type TemplateReview = Schemas['TemplateReviewResponse'];
export type FieldImpact = Schemas['FieldImpactResponse'];
export type MergeNote = Schemas['MergeNoteResponse'];
export type NewerVersion = Schemas['NewerVersionResponse'];
export type TemplateAppliesTo = Schemas['TemplateAppliesTo'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
~~~~

- [ ] **Step 4: Run them and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  957 passed (957)
All files pass linting.
                    | Initial total          | 535.01 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open `/admin/templates` in light and dark, wide and at 390 px, with archived templates shown and hidden, New template (and a name that's taken), Archive and Restore, beside `docs/design-samples/admin-6b/templates-list.html` (#list, #archived, #new, #new-taken, #archive, #restore). They should match in layout, words and states; the differences the plans choose are Decision 157's (plan 3).

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/activity-words.ts client/src/app/admin/admin-overview-page.ts client/src/app/admin/admin.routes.ts client/src/app/admin/templates/archive-template-dialog.ts client/src/app/admin/templates/new-template-dialog.ts client/src/app/admin/templates/rev-pair.ts client/src/app/admin/templates/template-starts.ts client/src/app/admin/templates/template-words.ts client/src/app/admin/templates/templates-api.ts client/src/app/admin/templates/templates-page.css client/src/app/admin/templates/templates-page.html client/src/app/admin/templates/templates-page.ts client/src/app/api/types.ts
git add client/src/app/admin/activity-words.spec.ts client/src/app/admin/admin-overview-page.spec.ts client/src/app/admin/templates/template-words.spec.ts client/src/app/admin/templates/templates-page.spec.ts client/src/app/admin/templates/testing.ts
git commit -q -F - <<'EOF'
feat(client): the Templates list, with New template, Archive and Restore

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: The template editor: its page, the draft, sections and fields

Decisions 145 to 147. `DraftStore` reads the editor's state and saves the draft as it changes; the page shows the head, the views, the sections and fields with their marks and moves, removed fields in place, the save bar, the notices, Discard draft and Name and description. A field's settings arrive in Task 3, Preview in Task 5 and Records in plan 3; until then their places say so.

**Files:**
- Create: `client/src/app/admin/templates/details-dialog.ts`, `client/src/app/admin/templates/discard-dialog.ts`, `client/src/app/admin/templates/draft-bar.ts`, `client/src/app/admin/templates/draft-leave-dialog.ts`, `client/src/app/admin/templates/draft-model.ts`, `client/src/app/admin/templates/draft-notices.ts`, `client/src/app/admin/templates/draft-store.ts`, `client/src/app/admin/templates/field-kinds.ts`, `client/src/app/admin/templates/field-row.ts`, `client/src/app/admin/templates/gone-row.ts`, `client/src/app/admin/templates/template-head.ts`, `client/src/app/admin/templates/template-page.css`, `client/src/app/admin/templates/template-page.html`, `client/src/app/admin/templates/template-page.ts`, `client/src/app/admin/templates/template-section.css`, `client/src/app/admin/templates/template-section.ts`
- Modify: `client/src/app/admin/admin.routes.ts`, `client/src/app/admin/templates/rev-pair.ts`
- Test: `client/src/app/admin/templates/draft-model.spec.ts`, `client/src/app/admin/templates/draft-store.spec.ts`, `client/src/app/admin/templates/template-page.spec.ts`, `client/src/app/admin/templates/testing.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/admin/templates/draft-model.spec.ts`:

~~~~ts
import {
  addField,
  addSection,
  allFields,
  aspects,
  changesSince,
  fieldMark,
  goneFields,
  keyFromLabel,
  moveField,
  moveFieldTo,
  moveSection,
  placeProblems,
  problemWhere,
  putBack,
  removeField,
  removeSection,
  renameSection,
  sectionMark,
  toDefinition,
  toModel,
  updateField,
} from './draft-model';
import { PUBLISHED, V3, V4_DRAFT, field } from './testing';

describe('the draft model', () => {
  const keys = (model: ReturnType<typeof toModel>) => model.sections.map((s) => `${s.key}: ${s.fields.map((f) => f.key).join(' ')}`);

  it('reads a definition by its orders and saves it with orders 10, 20, …', () => {
    const model = toModel({
      sections: [{ key: 'vendor', title: 'Vendor', order: 60 }, { key: 'overview', title: 'Overview', order: 10 }],
      fields: [field('b', 'B', { order: 20 }), field('a', 'A', { order: 15 }), field('d', 'D', { section: 'overview', help: 'Shown below.' })],
    });

    expect(keys(model)).toEqual(['overview: d', 'vendor: a b']);
    const saved = toDefinition(model);
    expect(saved.sections).toEqual([{ key: 'overview', title: 'Overview', order: 10 }, { key: 'vendor', title: 'Vendor', order: 20 }]);
    expect(saved.fields.map((f) => [f.key, f.section, f.order, f.help])).toEqual([['d', 'overview', 10, 'Shown below.'], ['a', 'vendor', 10, null], ['b', 'vendor', 20, null]]);
    expect(saved.sent).toEqual({ sections: ['overview', 'vendor'], fields: ['f:d', 'f:a', 'f:b'] });
  });

  it('keeps a field whose section is missing under a section of that key', () => {
    const model = toModel({ sections: [], fields: [field('a', 'A', { section: 'lost' })] });

    expect(model.sections).toEqual([{ key: 'lost', title: '', fields: [expect.objectContaining({ key: 'a' })] }]);
  });

  it('moves sections and fields, and a field to the end of another section', () => {
    const model = toModel(V3);

    expect(keys(moveSection(model, 'vendor', -1)).slice(2, 4)).toEqual(['vendor: vendorName escalationNotes', 'supportContacts: supportContacts']);
    expect(moveSection(model, 'overview', -1)).toBe(model);
    expect(keys(moveField(model, 'f:vendorName', 1))[3]).toBe('vendor: escalationNotes vendorName');
    expect(moveField(model, 'f:vendorName', -1)).toBe(model);
    expect(keys(moveFieldTo(model, 'f:vendorName', 'license')).slice(3)).toEqual(['vendor: escalationNotes', 'license: licenseCount licenseNotes vendorName']);
  });

  it('adds, renames and removes sections; core sections and sections with fields stay', () => {
    const model = toModel(V3);
    const { model: added, key } = addSection(model);

    expect(key).toBe('section');
    expect(added.sections.at(-1)).toEqual({ key: 'section', title: '', fields: [] });
    expect(addSection(added, 'Operations').key).toBe('operations');
    expect(renameSection(added, 'section', 'Operations').sections.at(-1)!.title).toBe('Operations');
    expect(removeSection(added, 'section').sections).toHaveLength(5);
    expect(removeSection(model, 'vendor')).toBe(model);
    expect(removeSection(toModel({ sections: [{ key: 'overview', title: 'Overview', order: 10 }], fields: [] }), 'overview').sections).toHaveLength(1);
  });

  it('adds, changes and removes fields; a new key avoids every published one', () => {
    const model = toModel(V3);
    const added = addField(model, 'vendor', { id: 'n1', key: 'escalationContacts', label: 'Escalation contacts', type: 'list', settings: { itemType: 'contact' }, help: '', required: false, pinned: false });

    expect(keys(added)[3]).toBe('vendor: vendorName escalationNotes escalationContacts');
    expect(updateField(added, 'n1', { required: true }).sections[3]!.fields[2]!.required).toBe(true);
    expect(keys(removeField(added, 'n1'))[3]).toBe('vendor: vendorName escalationNotes');
    expect(keyFromLabel(removeField(model, 'f:licenseNotes'), null, 'License notes', PUBLISHED)).toBe('licenseNotes2');
    expect(keyFromLabel(model, 'f:vendorName', 'Vendor name')).toBe('vendorName');
  });

  it('holds a removed field in place until it is put back', () => {
    const model = toModel(V4_DRAFT);

    const gone = goneFields(model, V3);
    expect(gone.map((f) => f.key)).toEqual(['licenseNotes']);
    const back = putBack(model, gone[0]!);
    expect(keys(back)[4]).toBe('license: licenseCount licenseNotes');
    expect(goneFields(back, V3)).toEqual([]);
  });

  it('says what changed since the version the draft started from', () => {
    const model = toModel(V4_DRAFT);
    const [escalation, contacts, count] = [allFields(model)[4]!, allFields(model)[5]!, allFields(model)[6]!];

    expect(aspects(escalation.field, 'vendor', V3)).toEqual(['renamed from “Escalation notes”', 'text settings']);
    expect(fieldMark(escalation.field, 'vendor', V3)).toBe('changed');
    expect(fieldMark(contacts.field, 'vendor', V3)).toBe('new');
    expect(fieldMark(contacts.field, 'vendor', null)).toBeNull();
    expect(fieldMark(allFields(model)[3]!.field, 'vendor', V3)).toBeNull();
    expect(aspects(count.field, 'vendor', V3)).toEqual(['moved from License and contract', 'number settings']);
    expect(sectionMark({ key: 'operations', title: 'Operations', fields: [] }, V3)).toBe('new');
    expect(sectionMark({ key: 'vendor', title: 'Supplier', fields: [] }, V3)).toBe('renamed');
    expect(changesSince(model, V3)).toEqual([
      { where: 'Vendor', what: 'Escalation path: renamed from “Escalation notes”, text settings' },
      { where: 'Vendor', what: 'Escalation contacts: added' },
      { where: 'License and contract', what: 'License count: number settings' },
      { where: 'License and contract', what: 'Notes: removed' },
    ]);
    expect(changesSince(model, null)).toEqual([]);
  });

  it('treats settings that say the same as the same', () => {
    const model = updateField(toModel(V3), 'f:licenseCount', { settings: { min: 0, max: null } });

    expect(aspects(allFields(model).find((f) => f.field.key === 'licenseCount')!.field, 'license', V3)).toEqual([]);
  });

  it('places the draft’s problems on the sections and fields they are about, and says where they are', () => {
    const model = toModel(V4_DRAFT);
    const sent = toDefinition(model).sent;

    const placed = placeProblems(
      [
        { path: 'sections[4].title', message: 'Enter a section title.' },
        { path: 'fields[6].settings.min', message: 'The minimum must not be greater than the maximum.' },
        { path: 'fields[5].settings.columns[2].label', message: 'Enter a column label.' },
        { path: 'definition', message: 'Add a template definition.' },
      ],
      sent,
    );

    expect(placed.map((p) => [p.section, p.field, p.at])).toEqual([['license', null, 'title'], [null, 'f:licenseCount', 'settings.min'], [null, 'f:escalationContacts', 'settings.columns[2].label'], [null, null, 'definition']]);
    expect(placed.map((p) => problemWhere(p, model))).toEqual([
      'License and contract › Title',
      'License and contract › License count › Smallest',
      'Vendor › Escalation contacts › Column 3',
      'definition',
    ]);
  });
});
~~~~

Create `client/src/app/admin/templates/draft-store.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { renameSection } from './draft-model';
import { DraftStore, SAVE_DELAY_MS } from './draft-store';
import { editorOf, V3 } from './testing';

describe('DraftStore', () => {
  let http: HttpTestingController;
  let store: DraftStore;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), DraftStore] });
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(DraftStore);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  const url = `/api/v1/templates/${editorOf().template.id}/draft`;

  async function load(editor = editorOf()): Promise<void> {
    const loading = store.load(editor.template.id);
    http.expectOne(url).flush(editor);
    await loading;
  }

  /** Lets the draft's save go, and answers it. */
  async function saved(answer: object): Promise<Record<string, unknown>> {
    await vi.advanceTimersByTimeAsync(SAVE_DELAY_MS);
    const request = http.expectOne({ method: 'PUT', url });
    const body = request.request.body as Record<string, unknown>;
    request.flush(answer);
    await vi.advanceTimersByTimeAsync(0);
    return body;
  }

  it('reads the draft, and saves each change a moment later with the stamp it read', async () => {
    await load();
    expect(store.state()).toBe('saved');
    expect(store.model().sections.map((s) => s.title)).toEqual(['Overview', 'Environments', 'Support contacts', 'Vendor', 'License and contract']);

    store.change(renameSection(store.model(), 'vendor', 'Supplier'));
    expect(store.state()).toBe('pending');
    expect(store.unsaved()).toBe(true);
    const body = await saved(editorOf({ stamp: 'stamp-2', problems: [{ path: 'fields[6].settings.min', message: 'The minimum must not be greater than the maximum.' }] }));

    expect(body).toMatchObject({ concurrencyStamp: 'stamp-1', baseVersion: 3 });
    expect((body['sections'] as { title: string }[])[3]!.title).toBe('Supplier');
    expect(store.state()).toBe('saved');
    expect(store.editor()!.draft!.concurrencyStamp).toBe('stamp-2');
    expect(store.problems()).toEqual([{ section: null, field: 'f:licenseCount', at: 'settings.min', message: 'The minimum must not be greater than the maximum.' }]);
    expect(store.model().sections[3]!.title).toBe('Supplier');
  });

  it('starts a draft from the version on show when there is none', async () => {
    await load(editorOf({ draft: null }));
    expect(store.state()).toBe('none');
    expect(store.editable()).toBe(false);
    store.change(renameSection(store.model(), 'vendor', 'Supplier'));
    expect(store.model().sections[3]!.title).toBe('Vendor');

    const starting = store.start();
    const request = http.expectOne({ method: 'PUT', url });
    expect(request.request.body).toMatchObject({ concurrencyStamp: null, baseVersion: 3 });
    expect((request.request.body as { fields: unknown[] }).fields).toHaveLength(V3.fields.length);
    request.flush(editorOf());
    await starting;

    expect(store.state()).toBe('saved');
    expect(store.editable()).toBe(true);
  });

  it('keeps the changes when someone else saved first, and reloads theirs', async () => {
    await load();
    store.change(renameSection(store.model(), 'vendor', 'Supplier'));
    await vi.advanceTimersByTimeAsync(SAVE_DELAY_MS);
    http
      .expectOne({ method: 'PUT', url })
      .flush({ title: 'Sam Whitaker changed this draft since you read it…', currentConcurrencyStamp: 'stamp-9' }, { status: 409, statusText: 'Conflict' });
    await vi.advanceTimersByTimeAsync(0);
    http.expectOne({ method: 'GET', url }).flush(editorOf({ stamp: 'stamp-9' }));
    await vi.advanceTimersByTimeAsync(0);

    expect(store.state()).toBe('conflict');
    expect(store.unsaved()).toBe(true);
    expect(store.theirs()!.draft!.concurrencyStamp).toBe('stamp-9');
    expect(store.model().sections[3]!.title).toBe('Supplier');
    store.change(renameSection(store.model(), 'vendor', 'Suppliers'));
    await vi.advanceTimersByTimeAsync(SAVE_DELAY_MS);

    await store.reload();
    expect(store.state()).toBe('saved');
    expect(store.model().sections[3]!.title).toBe('Vendor');
    expect(store.editor()!.draft!.concurrencyStamp).toBe('stamp-9');
  });

  it('says when the draft was published or discarded meanwhile, and when a save fails', async () => {
    await load();
    store.change(renameSection(store.model(), 'vendor', 'Supplier'));
    await vi.advanceTimersByTimeAsync(SAVE_DELAY_MS);
    http.expectOne({ method: 'PUT', url }).flush(null, { status: 0, statusText: 'Unknown Error' });
    await vi.advanceTimersByTimeAsync(0);
    expect(store.state()).toBe('failed');
    expect(store.failure()).toBe('VITALS couldn’t reach the server (network error). Check your connection, then try again.');

    store.retry();
    http.expectOne({ method: 'PUT', url }).flush({ title: 'This draft was published or discarded meanwhile.' }, { status: 409, statusText: 'Conflict' });
    await vi.advanceTimersByTimeAsync(0);
    expect(store.state()).toBe('gone');
    expect(store.failure()).toBe('This draft was published or discarded meanwhile.');
    expect(store.editable()).toBe(false);
  });

  it('says why a draft couldn’t start, leaving nothing unsaved', async () => {
    await load(editorOf({ draft: null }));

    const starting = store.start();
    http.expectOne({ method: 'PUT', url }).flush({ title: 'This template is archived. Restore it before changing it.' }, { status: 409, statusText: 'Conflict' });
    await starting;
    expect(store.state()).toBe('gone');

    await load(editorOf({ draft: null }));
    const again = store.start();
    http.expectOne({ method: 'PUT', url }).flush(null, { status: 0, statusText: 'Unknown Error' });
    await again;
    expect(store.state()).toBe('none');
    expect(store.unsaved()).toBe(false);
    expect(store.failure()).toBe('VITALS couldn’t reach the server (network error). Check your connection, then try again.');
  });

  it('takes a new name without touching the draft, and forgets a discarded one', async () => {
    await load();
    store.change(renameSection(store.model(), 'vendor', 'Supplier'));

    store.retitle({ ...editorOf().template, name: 'Vendor-run System', description: null, updatedAt: '2026-10-03T14:31:00Z', updatedBy: 'Marcus Lee' });
    expect(store.editor()!.template.name).toBe('Vendor-run System');
    expect(store.model().sections[3]!.title).toBe('Supplier');
    expect(store.state()).toBe('pending');

    store.forget();
    await vi.advanceTimersByTimeAsync(SAVE_DELAY_MS);
    expect(store.unsaved()).toBe(false);
  });

  it('saves at once when asked to flush, one save at a time', async () => {
    await load();
    store.change(renameSection(store.model(), 'vendor', 'Supplier'));
    const flushing = store.flush();
    const first = http.expectOne({ method: 'PUT', url });
    store.change(renameSection(store.model(), 'vendor', 'Suppliers'));
    first.flush(editorOf({ stamp: 'stamp-2' }));
    await vi.advanceTimersByTimeAsync(0);
    await flushing;
    expect(store.state()).toBe('pending');

    const body = await saved(editorOf({ stamp: 'stamp-3' }));
    expect(body['concurrencyStamp']).toBe('stamp-2');
    expect(store.state()).toBe('saved');
  });
});
~~~~

Create `client/src/app/admin/templates/template-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import type { MeResponse, TemplateEditor } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { provideFieldTypes } from '../../fields/field-types';
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { ToastService } from '../../shared/toast.service';
import { supportDialogs, words } from '../../testing';
import { MARCUS, NOW } from '../testing';
import { SAVE_DELAY_MS } from './draft-store';
import { TemplatePage } from './template-page';
import { editorOf } from './testing';

describe('TemplatePage', () => {
  const user = signal<MeResponse | null>(MARCUS);
  const show = vi.fn();
  let http: HttpTestingController;
  const id = editorOf().template.id;
  const url = `/api/v1/templates/${id}/draft`;

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideFieldTypes(),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user } },
        { provide: ToastService, useValue: { show } },
        { provide: LookupsService, useValue: { values: () => [], label: () => null } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(fixture: ComponentFixture<unknown>): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
    await fixture.whenStable();
  }

  async function render(editor: TemplateEditor = editorOf(), view?: string) {
    const fixture = TestBed.createComponent(TemplatePage);
    fixture.componentRef.setInput('id', id);
    if (view) {
      fixture.componentRef.setInput('view', view);
    }

    TestBed.tick();
    http.expectOne({ method: 'GET', url }).flush(editor);
    await settle(fixture);
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  /** Lets the draft save itself, and answers. */
  async function saves(fixture: ComponentFixture<unknown>, answer: TemplateEditor = editorOf({ stamp: 'stamp-2' })) {
    await new Promise((resolve) => setTimeout(resolve, SAVE_DELAY_MS + 50));
    const request = http.expectOne({ method: 'PUT', url });
    request.flush(answer);
    await settle(fixture);
    return request.request.body as { sections: { key: string; title: string }[]; fields: { key: string; section: string; order: number }[] };
  }

  const sections = (page: HTMLElement) => [...page.querySelectorAll('app-template-section')].map((s) => words(s.querySelector('.tsec__title')));
  const rows = (page: HTMLElement, key: string) => [...page.querySelectorAll(`#sec-${key} app-field-row`)].map((r) => words(r.querySelector('.frow__btn')));

  it('shows the draft’s head, its sections and fields with their marks, and a removed field held in place', async () => {
    const { page } = await render();

    expect(words(page.querySelector('app-template-head'))).toBe(
      'v 3 v 4 Published Draft Template for systems · VND Vended System Version 3 published Jun 12, 2026 by Sam Whitaker 7 systems use it, 2 on an older version Draft started Oct 1 by you Name and description View Fields Preview Records 7',
    );
    expect(sections(page)).toEqual(['01 Overview Core 1', '02 Environments Core 1', '03 Support contacts Core 1', '04 Vendor 3', '05 License and contract 1']);
    expect(rows(page, 'vendor')).toEqual([
      'Vendor name Text , key vendorName',
      'Escalation path Text , key escalationNotes was “Escalation notes” Changed',
      'Escalation contacts List of contacts , key escalationContacts New',
    ]);
    expect(words(page.querySelector('#sec-license app-gone-row'))).toBe('TXT Notes Removed in this draft Records keep their values, as fields of their own Put back Notes');
    expect(words(page.querySelector('app-draft-bar .draftst'))).toBe('v 4 Draft · saved today at 14:30 · started from v3');
    expect(words(page.querySelector('app-draft-bar .dirtychip'))).toBe('4 changes since v3');
    expect(page.querySelector('.tsec__end')).not.toBeNull();
  });

  it('moves a field and a section, says where it went, and saves the draft', async () => {
    const { fixture, page } = await render();

    page.querySelector<HTMLButtonElement>('[data-id="f:vendorName"] [data-mv="1"]')!.click();
    await settle(fixture);
    expect(rows(page, 'vendor')[0]).toContain('Escalation path');
    expect(words(page.querySelector('[aria-live]'))).toBe('Moved Vendor name to position 2 of 3 in Vendor.');
    expect(words(page.querySelector('app-draft-bar .saving'))).toBe('Saving the draft…');

    page.querySelector<HTMLButtonElement>('#sec-license [data-smv="-1"]')!.click();
    await settle(fixture);
    expect(sections(page)[3]).toBe('04 License and contract 1');
    expect(document.activeElement).toBe(page.querySelector('#sec-license [data-smv="-1"]'));

    const body = await saves(fixture);
    expect(body.sections.map((s) => s.key)).toEqual(['overview', 'environments', 'supportContacts', 'license', 'vendor']);
    expect(body.fields.filter((f) => f.section === 'vendor').map((f) => [f.key, f.order])).toEqual([['escalationNotes', 10], ['vendorName', 20], ['escalationContacts', 30]]);
  });

  it('adds, renames and removes a section, and puts a removed field back', async () => {
    const { fixture, page } = await render();

    [...page.querySelectorAll<HTMLButtonElement>('.addfield')].at(-1)!.click();
    await settle(fixture);
    const title = page.querySelector<HTMLInputElement>('#st-section')!;
    expect(document.activeElement).toBe(title);
    title.value = 'Operations';
    title.dispatchEvent(new Event('input'));
    title.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await settle(fixture);
    expect(sections(page).at(-1)).toBe('06 Operations New 0');

    page.querySelector<HTMLButtonElement>('#sec-vendor .tsec__end [aria-disabled]')!.click();
    expect(show).toHaveBeenCalledWith('Move or remove its 3 fields first: a section is removed only when it’s empty.');
    page.querySelector<HTMLButtonElement>('#sec-section .tsec__end button:last-child')!.click();
    await settle(fixture);
    expect(sections(page)).toHaveLength(5);
    expect(show).toHaveBeenCalledWith('Operations removed.');

    page.querySelector<HTMLButtonElement>('#sec-license app-gone-row button')!.click();
    await settle(fixture);
    expect(rows(page, 'license')).toEqual(['License count Number , key licenseCount Changed', 'Notes Text , key licenseNotes']);
    expect(show).toHaveBeenCalledWith('Notes is back, as it was in v3.');
    await saves(fixture);
  });

  it('shows the published version read-only until Edit template starts a draft', async () => {
    const { fixture, page } = await render(editorOf({ draft: null }));

    expect(words(page.querySelector('.tintro'))).toBe('Version 3, as records made with it show it.');
    expect(page.querySelector('.tsec__end')).toBeNull();
    expect(page.querySelector<HTMLButtonElement>('[data-mv="1"]')!.disabled).toBe(true);
    expect(words(page.querySelector('app-draft-bar'))).toBe('Version 3 is published. Changes go into a draft that only Administrators see. Edit template');

    page.querySelector<HTMLButtonElement>('app-draft-bar .btn--primary')!.click();
    const request = http.expectOne({ method: 'PUT', url });
    expect(request.request.body).toMatchObject({ concurrencyStamp: null, baseVersion: 3 });
    request.flush(editorOf());
    await settle(fixture);

    expect(show).toHaveBeenCalledWith('Draft started. It saves itself as you go; only Administrators see it.');
    expect(page.querySelector('.tsec__end')).not.toBeNull();
  });

  it('says someone else changed the draft, keeps the changes and reloads theirs', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('[data-id="f:vendorName"] [data-mv="1"]')!.click();
    await new Promise((resolve) => setTimeout(resolve, SAVE_DELAY_MS + 50));
    http.expectOne({ method: 'PUT', url }).flush({ title: 'Sam Whitaker changed this draft…', currentConcurrencyStamp: 'stamp-9' }, { status: 409, statusText: 'Conflict' });
    await settle(fixture);
    const theirs = editorOf({ stamp: 'stamp-9' });
    http.expectOne({ method: 'GET', url }).flush({ ...theirs, draft: { ...theirs.draft!, updatedBy: 'Sam Whitaker', updatedAt: new Date(2026, 9, 3, 14, 36).toISOString() } });
    await settle(fixture);

    expect(words(page.querySelector('#conflict-n h2'))).toBe('Sam Whitaker changed this draft at 14:36');
    expect(words(page.querySelector('app-draft-bar .savebar__status'))).toContain('Not saved Sam Whitaker changed the draft, today at 14:36');
    page.querySelector<HTMLButtonElement>('#conflict-n .btn')!.click();
    await settle(fixture);

    expect(page.querySelector('#conflict-n')).toBeNull();
    expect(rows(page, 'vendor')[0]).toContain('Vendor name');
    expect(document.activeElement?.id).toBe('t-title');
  });

  it('shows the problems instead of reviewing, and reviews a draft without any', async () => {
    const problems = [{ path: 'fields[6].settings.min', message: 'The minimum must not be greater than the maximum.' }];
    const { fixture, page } = await render(editorOf({ problems }));
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    expect(words(page.querySelector('[data-id="f:licenseCount"] .ferror'))).toBe('The minimum must not be greater than the maximum.');
    page.querySelector<HTMLButtonElement>('app-draft-bar .btn--primary')!.click();
    await settle(fixture);

    expect(navigate).not.toHaveBeenCalled();
    expect(words(page.querySelector('#problems-n'))).toBe(
      '1 To fix 1 problem to fix before you can publish The draft is saved as it is, problems and all, so you can come back to it. License and contract › License count › Smallest The minimum must not be greater than the maximum.',
    );
    expect(document.activeElement?.id).toBe('problems-n');

    fixture.destroy();
    const clean = await render();
    clean.page.querySelector<HTMLButtonElement>('app-draft-bar .btn--primary')!.click();
    await settle(clean.fixture);
    expect(navigate).toHaveBeenCalledWith(['/admin/templates', id, 'publish']);
  });

  it('discards the draft after saying what it throws away', async () => {
    const { fixture, page } = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    page.querySelector<HTMLButtonElement>('app-draft-bar .btn--danger')!.click();
    await settle(fixture);
    const dialog = page.querySelector('app-discard-dialog dialog')!;

    expect(words(dialog.querySelector('.modal__body'))).toBe(
      'This throws away its 4 changes. Version 3 stays as it is, and no record is affected. Vendor Escalation path: renamed from “Escalation notes”, text settings Vendor Escalation contacts: added License and contract License count: number settings License and contract Notes: removed Discarding is recorded in the audit log.',
    );
    expect(document.activeElement).toBe(dialog.querySelector('[data-keep]'));
    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    await settle(fixture);
    const request = http.expectOne((r) => r.method === 'DELETE' && r.url === url);
    expect(request.request.params.get('concurrencyStamp')).toBe('stamp-1');
    request.flush(null);
    await settle(fixture);

    expect(show).toHaveBeenCalledWith('Draft discarded. Vended System is at version 3, with no draft.');
    expect(navigate).toHaveBeenCalledWith(['/admin/templates']);
  });

  it('changes the name and description at once, keeping the draft’s changes', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('[data-id="f:vendorName"] [data-mv="1"]')!.click();
    await settle(fixture);
    page.querySelector<HTMLButtonElement>('app-template-head .btn--quiet')!.click();
    await settle(fixture);
    const dialog = page.querySelector('app-details-dialog dialog')!;
    const name = dialog.querySelector<HTMLInputElement>('#td-name')!;
    expect(name.value).toBe('Vended System');

    name.value = 'Bought System';
    name.dispatchEvent(new Event('input'));
    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    const request = http.expectOne({ method: 'PUT', url: `/api/v1/templates/${id}/details` });
    expect(request.request.body).toEqual({ name: 'Bought System', description: 'A system a vendor builds and supports: vendor, contract and license details.' });
    request.flush({ ...editorOf().template, name: 'Bought System', updatedAt: NOW.toISOString(), updatedBy: 'Marcus Lee' });
    await settle(fixture);

    expect(words(page.querySelector('h1'))).toBe('Bought System');
    expect(rows(page, 'vendor')[0]).toContain('Escalation path');
    await saves(fixture);
  });

  it('moves along the views with the arrow keys', async () => {
    const { fixture, page } = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fields = page.querySelector<HTMLButtonElement>('#tab-fields')!;
    expect(fields.getAttribute('aria-selected')).toBe('true');

    fields.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
    await settle(fixture);

    expect(navigate).toHaveBeenCalledWith([], { queryParams: { view: 'records' }, queryParamsHandling: 'merge', replaceUrl: true });
  });

  it('tries again after the template didn’t load', async () => {
    const fixture = TestBed.createComponent(TemplatePage);
    fixture.componentRef.setInput('id', id);
    TestBed.tick();
    http.expectOne({ method: 'GET', url }).flush({ title: 'Boom' }, { status: 500, statusText: 'Server Error' });
    await settle(fixture);
    const page = fixture.nativeElement as HTMLElement;
    expect(words(page.querySelector('h1'))).toBe('The template didn’t load');

    page.querySelector<HTMLButtonElement>('[role=alert] .btn')!.click();
    TestBed.tick();
    http.expectOne({ method: 'GET', url }).flush(editorOf());
    await settle(fixture);
    expect(words(page.querySelector('h1'))).toBe('Vended System');
  });

  it('says an archived template can’t be changed, and a missing one doesn’t exist', async () => {
    const { page } = await render(editorOf({ template: { isArchived: true, archivedAt: new Date(2026, 3, 2).toISOString(), archivedBy: 'Sam Whitaker' } }));

    expect(words(page.querySelector('app-draft-notices .notice__txt h2'))).toBe('Archived Apr 2, 2026 by Sam Whitaker');
    expect(page.querySelector('.tsec__end')).toBeNull();
    expect(page.querySelector('app-template-head .btn--quiet')).toBeNull();
    expect(words(page.querySelector('app-draft-bar'))).toBe('Archived: restore it on the Templates page to change it.');

    const fixture = TestBed.createComponent(TemplatePage);
    fixture.componentRef.setInput('id', id);
    TestBed.tick();
    http.expectOne({ method: 'GET', url }).flush({ title: 'This template does not exist.' }, { status: 404, statusText: 'Not Found' });
    await settle(fixture);
    expect(words(fixture.nativeElement.querySelector('h1'))).toBe('This template doesn’t exist');
  });
});
~~~~

In `client/src/app/admin/templates/testing.ts`, replace:

~~~~ts
import type { TemplateRecord, TemplateRecords, TemplateRegister, TemplateRegisterItem } from '../../api/types';
~~~~

with:

~~~~ts
import type { PublishedField, TemplateDefinition, TemplateDraft, TemplateEditor, TemplateRecord, TemplateRecords, TemplateRegister, TemplateRegisterItem } from '../../api/types';
~~~~

In `client/src/app/admin/templates/testing.ts`, replace:

~~~~ts
  return { items, total: items.length, page: 1, pageSize: 25, allRecords: items.length, onOlderVersions: items.filter((r) => r.templateVersion < 3).length, currentVersion: 3, ...overrides };
}
~~~~

with:

~~~~ts
  return { items, total: items.length, page: 1, pageSize: 25, allRecords: items.length, onOlderVersions: items.filter((r) => r.templateVersion < 3).length, currentVersion: 3, ...overrides };
}

type Section = TemplateDefinition['sections'][number];
type Field = TemplateDefinition['fields'][number];

/** A section of a definition. */
export function section(key: string, title: string, order: number): Section {
  return { key, title, order };
}

/** A field of a definition (text in Vendor unless said). */
export function field(key: string, label: string, overrides: Partial<Field> = {}): Field {
  return { key, section: 'vendor', label, type: 'text', settings: null, help: null, required: false, order: 10, pinned: false, ...overrides };
}

/** The core sections and fields, as the server fills them in. */
export const CORE: TemplateDefinition = {
  sections: [section('overview', 'Overview', 10), section('environments', 'Environments', 20), section('supportContacts', 'Support contacts', 30)],
  fields: [
    field('longDescription', 'Long description', { section: 'overview', type: 'richText' }),
    field('environments', 'Servers', { section: 'environments', type: 'list', settings: { itemType: 'server' } }),
    field('supportContacts', 'Support contacts', { section: 'supportContacts', type: 'list', settings: { itemType: 'contact' } }),
  ],
};

/** Vended System's version 3 (the editor sample's, shortened): Vendor and License and contract after the core sections. */
export const V3: TemplateDefinition = {
  sections: [...CORE.sections, section('vendor', 'Vendor', 40), section('license', 'License and contract', 50)],
  fields: [
    ...CORE.fields,
    field('vendorName', 'Vendor name'),
    field('escalationNotes', 'Escalation notes', { order: 20, settings: { multiline: true } }),
    field('licenseCount', 'License count', { section: 'license', type: 'number', settings: { min: 0 } }),
    field('licenseNotes', 'Notes', { section: 'license', order: 20 }),
  ],
};

/** The draft of version 4: Escalation notes renamed, License count's range set, Notes removed, Escalation contacts added. */
export const V4_DRAFT: TemplateDefinition = {
  sections: V3.sections,
  fields: [
    ...CORE.fields,
    field('vendorName', 'Vendor name'),
    field('escalationNotes', 'Escalation path', { order: 20, settings: { multiline: true, maxLength: 500 } }),
    field('escalationContacts', 'Escalation contacts', { order: 30, type: 'list', settings: { itemType: 'contact' } }),
    field('licenseCount', 'License count', { section: 'license', type: 'number', settings: { min: 0, max: 50000 } }),
  ],
};

/** The fields versions 1 to 3 fixed. */
export const PUBLISHED: PublishedField[] = [
  { key: 'environments', type: 'list', itemType: 'server', since: 1 },
  { key: 'escalationNotes', type: 'text', itemType: null, since: 1 },
  { key: 'licenseCount', type: 'number', itemType: null, since: 1 },
  { key: 'licenseNotes', type: 'text', itemType: null, since: 1 },
  { key: 'longDescription', type: 'richText', itemType: null, since: 1 },
  { key: 'supportContacts', type: 'list', itemType: 'contact', since: 1 },
  { key: 'vendorName', type: 'text', itemType: null, since: 1 },
];

/** Vended System's editor: version 3, with Marcus Lee's draft of version 4 (or, `draft: null`, none). */
export function editorOf(overrides: { draft?: TemplateDefinition | null; problems?: TemplateDraft['problems']; stamp?: string; template?: Partial<TemplateRegisterItem> } = {}): TemplateEditor {
  const draft = overrides.draft === undefined ? V4_DRAFT : overrides.draft;
  return {
    template: registerItem({
      draft: draft ? { baseVersion: 3, createdAt: at(10, 1, 9, 0), createdBy: 'Marcus Lee', updatedAt: at(10, 3, 14, 30), updatedBy: 'Marcus Lee' } : null,
      ...overrides.template,
    }),
    draft: draft
      ? { baseVersion: 3, concurrencyStamp: overrides.stamp ?? 'stamp-1', ...draft, problems: overrides.problems ?? [], createdAt: at(10, 1, 9, 0), createdBy: 'Marcus Lee', updatedAt: at(10, 3, 14, 30), updatedBy: 'Marcus Lee' }
      : null,
    baseVersion: 3,
    base: V3,
    publishedFields: PUBLISHED,
  };
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests |\[ERROR\] TS[0-9]+" | sed -E "s/ \[plugin.*//" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] TS2307: Cannot find module './draft-model' or its corresponding type declarations.
✘ [ERROR] TS2307: Cannot find module './draft-store' or its corresponding type declarations.
✘ [ERROR] TS2307: Cannot find module './template-page' or its corresponding type declarations.
✘ [ERROR] TS7006: Parameter 'f' implicitly has an 'any' type.
~~~~

- [ ] **Step 3: The draft, the page and its parts**

In `client/src/app/admin/admin.routes.ts`, replace:

~~~~ts
  { path: 'templates', loadComponent: () => import('./templates/templates-page').then((m) => m.TemplatesPage), canActivate: [adminGuard], title: 'Templates' },
~~~~

with:

~~~~ts
  { path: 'templates', loadComponent: () => import('./templates/templates-page').then((m) => m.TemplatesPage), canActivate: [adminGuard], title: 'Templates' },
  {
    path: 'templates/:id',
    loadComponent: () => import('./templates/template-page').then((m) => m.TemplatePage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Template',
  },
~~~~

Create `client/src/app/admin/templates/details-dialog.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, type ElementRef, afterNextRender, inject, input, output, signal, viewChild } from '@angular/core';
import type { TemplateRegisterItem, TemplateSummary } from '../../api/types';
import { Icon } from '../../shared/icon';
import { actionFailure, validationErrors } from '../../shared/problems';
import { TemplatesApi } from './templates-api';

/**
 * Name and description (the admin screens spec 4.6, choice 6): they save at once and aren't versioned, so records show
 * the new name straight away. The name stays unique among active templates.
 */
@Component({
  selector: 'app-details-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal" #dialog aria-labelledby="td-title" (cancel)="cancel($event)" (close)="closed.emit()">
      <form novalidate (submit)="save($event)">
        <div class="modal__head">
          <h2 id="td-title">Name and description</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p class="modal__lede">They save at once and aren’t versioned: records show the new name straight away.</p>
          @if (problem(); as problem) {
            <div class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></div>
          }
          <div class="field">
            <label class="flabel" for="td-name">Name <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
            <input class="input" id="td-name" autocomplete="off" maxlength="200" [value]="name()" (input)="name.set($any($event.target).value); errors.set({})" [attr.aria-invalid]="errors()['name'] ? 'true' : null" [attr.aria-describedby]="errors()['name'] ? 'td-name-err' : null" />
            @if (errors()['name']; as error) {
              <p class="ferror" id="td-name-err"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
            }
          </div>
          <div class="field">
            <label class="flabel" for="td-desc">Description <small>Optional</small></label>
            <textarea class="textarea" id="td-desc" rows="3" maxlength="2000" [value]="description()" (input)="description.set($any($event.target).value)" aria-describedby="td-desc-h" [attr.aria-invalid]="errors()['description'] ? 'true' : null"></textarea>
            <p class="help" id="td-desc-h">What people read when they choose a template for a new record.</p>
            @if (errors()['description']; as error) {
              <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
            }
          </div>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="busy() ? 'true' : null"><app-icon name="check" />{{ busy() ? 'Saving…' : 'Save' }}</button>
        </div>
      </form>
    </dialog>
  `,
})
export class DetailsDialog {
  private readonly api = inject(TemplatesApi);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  readonly template = input.required<TemplateRegisterItem>();
  readonly saved = output<TemplateSummary>();
  readonly closed = output();

  protected readonly name = signal('');
  protected readonly description = signal('');
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal<string | null>(null);
  protected readonly busy = signal(false);

  constructor() {
    afterNextRender(() => {
      this.name.set(this.template().name);
      this.description.set(this.template().description ?? '');
      this.dialog().nativeElement.showModal();
      this.dialog().nativeElement.querySelector<HTMLInputElement>('#td-name')?.focus();
    });
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }

    if (!this.name().trim()) {
      this.errors.set({ name: 'Enter a name.' });
      return;
    }

    this.busy.set(true);
    this.problem.set(null);
    try {
      const summary = await this.api.details(this.template().id, this.name().trim(), this.description().trim() || null);
      this.busy.set(false);
      this.saved.emit(summary);
      this.dialog().nativeElement.close();
    } catch (error) {
      this.busy.set(false);
      const errors = validationErrors(error);
      if (errors) {
        this.errors.set(Object.fromEntries(Object.entries(errors).map(([k, v]) => [k, v[0] ?? ''])));
      } else {
        this.problem.set(actionFailure(error, 'change templates'));
      }
    }
  }

  protected close(): void {
    if (!this.busy()) {
      this.dialog().nativeElement.close();
    }
  }

  protected cancel(event: Event): void {
    if (this.busy()) {
      event.preventDefault();
    }
  }
}
~~~~

Create `client/src/app/admin/templates/discard-dialog.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, type ElementRef, afterNextRender, computed, inject, output, signal, viewChild } from '@angular/core';
import { Icon } from '../../shared/icon';
import { actionFailure, conflictOf } from '../../shared/problems';
import { ToastService } from '../../shared/toast.service';
import { changesSince } from './draft-model';
import { DraftStore } from './draft-store';
import { TemplatesApi } from './templates-api';

/**
 * Discard the draft? (the editor sample's): what it throws away, change by change, that the published version stays as
 * it is and no record is affected, and that discarding goes in the audit log. A template never published goes with
 * its draft. Keep the draft is the default.
 */
@Component({
  selector: 'app-discard-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let e = store.editor()!;
    <dialog class="modal modal--sm" #dialog aria-labelledby="dd-title" aria-describedby="dd-lede" (cancel)="cancel($event)" (close)="closed.emit()">
      <form novalidate (submit)="go($event)">
        <div class="modal__head">
          <h2 id="dd-title">Discard the draft?</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (problem(); as problem) {
            <div class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></div>
          }
          @if (e.template.currentVersion === 0) {
            <p class="modal__lede" id="dd-lede">{{ e.template.name }} has never been published, so discarding its draft removes the template.</p>
          } @else {
            <p class="modal__lede" id="dd-lede">
              This throws away its {{ changes().length }} {{ changes().length === 1 ? 'change' : 'changes' }}. Version {{ e.template.currentVersion }} stays as it is, and no record is affected.
            </p>
            @if (changes().length > 0) {
              <ul class="changes">
                @for (change of changes(); track $index) {
                  <li><span><span class="chgpath">{{ change.where }}</span> {{ change.what }}</span></li>
                }
              </ul>
            }
          }
          <p class="help">Discarding is recorded in the audit log.</p>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" data-keep (click)="close()">Keep the draft</button>
          <button class="btn btn--danger" type="submit" [attr.aria-disabled]="busy() ? 'true' : null"><app-icon name="trash" />{{ busy() ? 'Discarding…' : 'Discard draft' }}</button>
        </div>
      </form>
    </dialog>
  `,
  styles: `.changes { border-top: 0; padding-top: 0; }`,
})
export class DiscardDialog {
  protected readonly store = inject(DraftStore);
  private readonly api = inject(TemplatesApi);
  private readonly toasts = inject(ToastService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** The draft went: the editor goes to the Templates page. */
  readonly discarded = output();
  readonly closed = output();

  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly changes = computed(() => changesSince(this.store.model(), this.store.editor()?.base ?? null));

  constructor() {
    afterNextRender(() => {
      this.dialog().nativeElement.showModal();
      this.dialog().nativeElement.querySelector<HTMLElement>('[data-keep]')?.focus();
    });
  }

  protected async go(event: Event): Promise<void> {
    event.preventDefault();
    const editor = this.store.editor();
    if (this.busy() || !editor?.draft) {
      return;
    }

    this.busy.set(true);
    this.problem.set(null);
    try {
      await this.store.flush();
      const stamp = this.store.editor()?.draft?.concurrencyStamp ?? editor.draft.concurrencyStamp;
      await this.api.discard(editor.template.id, stamp);
      this.toasts.show(
        editor.template.currentVersion === 0
          ? `Draft discarded. ${editor.template.name} is gone.`
          : `Draft discarded. ${editor.template.name} is at version ${editor.template.currentVersion}, with no draft.`,
      );
      this.busy.set(false);
      this.discarded.emit();
      this.dialog().nativeElement.close();
    } catch (error) {
      this.busy.set(false);
      this.problem.set(conflictOf(error)?.title ?? actionFailure(error, 'discard drafts'));
    }
  }

  protected close(): void {
    if (!this.busy()) {
      this.dialog().nativeElement.close();
    }
  }

  protected cancel(event: Event): void {
    if (this.busy()) {
      event.preventDefault();
    }
  }
}
~~~~

Create `client/src/app/admin/templates/draft-bar.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { type DraftChange, changesSince } from './draft-model';
import { DraftStore } from './draft-store';
import { RevPair } from './rev-pair';
import { draftWords } from './template-words';

/**
 * The editor's save bar, which holds the draft's state (the editor sample's): the draft's slot, whether it is saved
 * (it saves itself), saving, or not saved and why; how many changes it makes since the version it started from (a list
 * that opens), how many problems keep it from being published, Discard draft and Review and publish. With no draft it
 * offers Edit template, which starts one.
 */
@Component({
  selector: 'app-draft-bar',
  imports: [Icon, RevPair],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let e = store.editor()!;
    <div class="savebar draftbar" role="region" aria-label="Draft">
      <div class="savebar__status">
        <span class="sr-only" role="status">{{ spoken() }}</span>
        @if (e.template.isArchived) {
          <span class="draftst"><span class="draftst__t">Archived: restore it on the Templates page to change it.</span></span>
        } @else if (e.draft; as draft) {
          <span class="draftst">
            <app-rev-pair [current]="draft.baseVersion" [draft]="draft.baseVersion + 1" size="sm" [draftOnly]="true" />
            @switch (store.state()) {
              @case ('saving') {
                <span class="saving"><span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Saving the draft…</span>
              }
              @case ('pending') {
                <span class="saving"><span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Saving the draft…</span>
              }
              @case ('failed') {
                <span class="notsaved">Not saved</span><span class="draftst__t">{{ store.failure() }}</span>
                <button class="btn btn--sm" type="button" (click)="store.retry()"><app-icon name="retry" size="xs" />Try again</button>
              }
              @case ('conflict') {
                <span class="notsaved">Not saved</span><span class="draftst__t">{{ theirs() }}</span>
              }
              @case ('gone') {
                <span class="notsaved">Not saved</span><span class="draftst__t">{{ store.failure() }}</span>
              }
              @default {
                <span class="draftst__t"><b>Draft</b> · {{ saved() }} · {{ draft.baseVersion === 0 ? 'new template' : 'started from v' + draft.baseVersion }}</span>
              }
            }
          </span>
          @if (changes().length > 0) {
            <button class="dirtychip" type="button" aria-controls="draft-changes" [attr.aria-expanded]="open()" (click)="open.set(!open())">
              {{ changes().length }} {{ changes().length === 1 ? 'change' : 'changes' }} since v{{ draft.baseVersion }}<app-icon name="down" size="xs" />
            </button>
          }
          @if (problems() > 0) {
            <button class="linkbtn errcount" type="button" (click)="showProblems.emit()"><app-icon name="alert" size="xs" />{{ problems() }} {{ problems() === 1 ? 'problem' : 'problems' }} to fix</button>
          }
          @if (changes().length > 0) {
            <ul class="changes" id="draft-changes" aria-label="Changes in this draft" [hidden]="!open()">
              @for (change of changes(); track $index) {
                <li><span><span class="chgpath">{{ change.where }}</span> {{ change.what }}</span></li>
              }
            </ul>
          }
        } @else if (store.failure(); as failure) {
          <span class="draftst"><span class="notsaved">No draft started</span><span class="draftst__t">{{ failure }}</span></span>
        } @else {
          <span class="draftst"><span class="draftst__t">Version {{ e.template.currentVersion }} is published. Changes go into a draft that only Administrators see.</span></span>
        }
      </div>
      <div class="actions">
        @if (!e.template.isArchived) {
          @if (e.draft) {
            <button class="btn btn--danger" type="button" (click)="discard.emit()"><app-icon name="trash" />Discard draft</button>
            <button class="btn btn--primary" type="button" (click)="review.emit()"><app-icon name="check" />{{ e.draft.baseVersion === 0 ? 'Review and publish v1' : 'Review and publish' }}</button>
          } @else {
            <button class="btn btn--primary" type="button" [attr.aria-disabled]="starting() ? 'true' : null" (click)="edit.emit()"><app-icon name="edit" />{{ starting() ? 'Starting a draft…' : 'Edit template' }}</button>
          }
        }
      </div>
    </div>
  `,
  styles: `
    :host { display: block; position: sticky; bottom: var(--s-4); z-index: 2; }
    .draftst { display: inline-flex; align-items: center; gap: var(--s-2) var(--s-3); flex-wrap: wrap; }
    .draftst__t { color: var(--c-steel); }
    .draftst__t b { color: var(--c-ink); font-weight: 600; }
    .saving { display: inline-flex; align-items: center; gap: var(--s-2); color: var(--c-ink); font-weight: 600; }
    .notsaved { display: inline-flex; align-items: center; gap: var(--s-2); color: var(--c-red); font-weight: 600; }
    .notsaved::before { content: ''; width: var(--s-3); height: var(--s-3); flex: none; background: var(--c-red); border: var(--line) solid var(--c-red); }
    .savebar__status { flex: 1 1 360px; }
    @media (max-width: 520px) { .actions .btn { flex: 1 1 auto; } }
    @media (forced-colors: active) { .notsaved::before { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; } }
  `,
})
export class DraftBar {
  protected readonly store = inject(DraftStore);
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);

  /** A draft is being started (Edit template). */
  readonly starting = input(false);

  readonly discard = output();
  readonly review = output();
  readonly showProblems = output();
  readonly edit = output();

  protected readonly open = signal(false);
  protected readonly changes = computed<DraftChange[]>(() => changesSince(this.store.model(), this.store.editor()?.base ?? null));
  protected readonly problems = computed(() => this.store.problems().length);
  protected readonly saved = computed(() => {
    const draft = this.store.editor()?.draft;
    return draft ? draftWords(draft, this.auth.user()?.displayName, this.now()).when : '';
  });

  /** What the screen reader hears when a save doesn't go through (the bar's other changes aren't spoken). */
  protected readonly spoken = computed(() => {
    switch (this.store.state()) {
      case 'failed':
      case 'gone':
        return `The draft wasn’t saved. ${this.store.failure() ?? ''}`.trim();
      case 'conflict':
        return `The draft wasn’t saved. ${this.theirs()}`.trim();
      default:
        return '';
    }
  });

  /** "Sam Whitaker changed the draft at 14:36". */
  protected readonly theirs = computed(() => {
    const draft = this.store.theirs()?.draft;
    return draft ? `${draft.updatedBy} changed the draft, ${draftWords(draft, undefined, this.now()).when.replace('saved ', '')}` : (this.store.failure() ?? '');
  });
}
~~~~

Create `client/src/app/admin/templates/draft-leave-dialog.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, ElementRef, inject, viewChild } from '@angular/core';
import { Icon } from '../../shared/icon';
import { DraftStore } from './draft-store';

/**
 * Leaving the editor while the draft's latest changes aren't saved (a save failed, or someone else saved the draft
 * first): the draft keeps what it had, and leaving throws the rest away. Stay has the focus.
 */
@Component({
  selector: 'app-draft-leave-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="dl-title" aria-describedby="dl-text" (close)="closed()">
      <div class="modal__head">
        <h2 id="dl-title">Leave without saving?</h2>
        <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="answer(false)"><app-icon name="x" /></button>
      </div>
      <div class="modal__body">
        <p id="dl-text">Your latest changes to the draft weren’t saved{{ store.failure() ? ': ' + store.failure() : '.' }} The draft keeps what it had; leaving throws the rest away.</p>
      </div>
      <div class="modal__foot">
        <button class="btn btn--danger" type="button" (click)="answer(true)">Leave and discard</button>
        <button class="btn btn--primary" type="button" #stay (click)="answer(false)">Stay</button>
      </div>
    </dialog>
  `,
})
export class DraftLeaveDialog {
  protected readonly store = inject(DraftStore);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly stay = viewChild.required<ElementRef<HTMLButtonElement>>('stay');
  private resolve: ((leave: boolean) => void) | null = null;

  /** Opens the dialog; true when the person chose to leave. */
  ask(): Promise<boolean> {
    this.resolve?.(false);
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

  protected closed(): void {
    this.resolve?.(false);
    this.resolve = null;
  }
}
~~~~

Create `client/src/app/admin/templates/draft-model.ts`:

~~~~ts
import type { DraftProblem, PublishedField, SaveTemplateDraftRequest, Schemas, TemplateDefinition } from '../../api/types';
import { keyFor } from '../../records/edit/new-field';
import { kindOf } from './field-kinds';

type FieldDefinition = Schemas['FieldDefinitionResponse'];

/** Settings as the editor changes them. */
export type Settings = Readonly<Record<string, unknown>>;

/**
 * A field as the editor works on it: its definition, and an id of the editor's own that stays while its key follows its
 * label (a field not yet published) or changes.
 */
export interface DraftField {
  readonly id: string;
  readonly key: string;
  readonly label: string;
  readonly type: string;
  readonly settings: Settings | null;
  readonly help: string;
  readonly required: boolean;
  readonly pinned: boolean;
}

/** A section with its fields, in the order the edit page shows them. A section's key never changes, so it is its id. */
export interface DraftSection {
  readonly key: string;
  readonly title: string;
  readonly fields: readonly DraftField[];
}

/** The draft as the editor works on it: the sections, in order, each with its fields in order. */
export interface DraftModel {
  readonly sections: readonly DraftSection[];
}

/** The sections and fields every template has (Vitals.Core's CoreFields): they can't be removed, retyped or moved out. */
export const CORE_SECTIONS: readonly string[] = ['overview', 'environments', 'supportContacts'];
export const CORE_FIELDS: Readonly<Record<string, string>> = { longDescription: 'overview', environments: 'environments', supportContacts: 'supportContacts' };

export function isCoreSection(key: string): boolean {
  return CORE_SECTIONS.includes(key);
}

export function isCoreField(key: string): boolean {
  return Object.hasOwn(CORE_FIELDS, key);
}

/**
 * The model of a definition: sections by their order, each field under its section by its order. A field whose section
 * the definition doesn't have keeps it, under a section of that key (the draft's problems say so).
 */
export function toModel(definition: Pick<TemplateDefinition, 'sections' | 'fields'>): DraftModel {
  const sections = [...definition.sections].sort((a, b) => a.order - b.order).map((s) => ({ key: s.key, title: s.title, fields: [] as DraftField[] }));
  const taken = new Set<string>();
  for (const field of [...definition.fields].sort((a, b) => a.order - b.order)) {
    let section = sections.find((s) => s.key === field.section);
    if (!section) {
      section = { key: field.section, title: '', fields: [] };
      sections.push(section);
    }

    let id = `f:${field.key}`;
    for (let n = 2; taken.has(id); n++) {
      id = `f:${field.key}#${n}`;
    }

    taken.add(id);
    section.fields.push({ id, key: field.key, label: field.label, type: field.type, settings: field.settings ?? null, help: field.help ?? '', required: field.required, pinned: field.pinned });
  }

  return { sections };
}

/** Where each section and field of a saved definition was, so the draft's problems (by index) find their way back. */
export interface SentOrder {
  readonly sections: readonly string[];
  readonly fields: readonly string[];
}

/** The definition of a model, as a draft saves it (orders 10, 20, …), and where each section and field went. */
export function toDefinition(model: DraftModel): { readonly sections: SaveTemplateDraftRequest['sections']; readonly fields: SaveTemplateDraftRequest['fields']; readonly sent: SentOrder } {
  const sections = model.sections.map((s, i) => ({ key: s.key, title: s.title, order: (i + 1) * 10 }));
  const fields = model.sections.flatMap((s) =>
    s.fields.map((f, i) => ({ key: f.key, section: s.key, label: f.label, type: f.type, settings: f.settings ?? null, help: f.help.trim() || null, required: f.required, order: (i + 1) * 10, pinned: f.pinned })),
  );
  return { sections, fields, sent: { sections: model.sections.map((s) => s.key), fields: model.sections.flatMap((s) => s.fields.map((f) => f.id)) } };
}

/** Every field, with its section. */
export function allFields(model: DraftModel): { readonly field: DraftField; readonly section: DraftSection }[] {
  return model.sections.flatMap((section) => section.fields.map((field) => ({ field, section })));
}

export function findField(model: DraftModel, id: string | null): { readonly field: DraftField; readonly section: DraftSection } | null {
  return id === null ? null : (allFields(model).find((f) => f.field.id === id) ?? null);
}

function replaceSections(model: DraftModel, sections: readonly DraftSection[]): DraftModel {
  return { ...model, sections };
}

function mapSection(model: DraftModel, key: string, change: (section: DraftSection) => DraftSection): DraftModel {
  return replaceSections(model, model.sections.map((s) => (s.key === key ? change(s) : s)));
}

/** A section moved up (-1) or down (1). */
export function moveSection(model: DraftModel, key: string, by: -1 | 1): DraftModel {
  const sections = [...model.sections];
  const from = sections.findIndex((s) => s.key === key);
  const to = from + by;
  if (from < 0 || to < 0 || to >= sections.length) {
    return model;
  }

  sections.splice(to, 0, ...sections.splice(from, 1));
  return replaceSections(model, sections);
}

/** A field moved up (-1) or down (1) in its section, or to another place there (dragging). */
export function moveField(model: DraftModel, id: string, by: number): DraftModel {
  const found = findField(model, id);
  if (!found) {
    return model;
  }

  const fields = [...found.section.fields];
  const from = fields.findIndex((f) => f.id === id);
  const to = Math.max(0, Math.min(fields.length - 1, from + by));
  if (to === from) {
    return model;
  }

  fields.splice(to, 0, ...fields.splice(from, 1));
  return mapSection(model, found.section.key, (s) => ({ ...s, fields }));
}

/** A field moved to the end of another section. */
export function moveFieldTo(model: DraftModel, id: string, sectionKey: string): DraftModel {
  const found = findField(model, id);
  if (!found || found.section.key === sectionKey || !model.sections.some((s) => s.key === sectionKey)) {
    return model;
  }

  return replaceSections(
    model,
    model.sections.map((s) =>
      s.key === found.section.key ? { ...s, fields: s.fields.filter((f) => f.id !== id) } : s.key === sectionKey ? { ...s, fields: [...s.fields, found.field] } : s,
    ),
  );
}

/** A new section, last, untitled until it is given a title; its key is made once, from its title or "section", and never shown. */
export function addSection(model: DraftModel, title = ''): { readonly model: DraftModel; readonly key: string } {
  const key = keyFor(title, new Set(model.sections.map((s) => s.key)), 'section');
  return { model: replaceSections(model, [...model.sections, { key, title, fields: [] }]), key };
}

export function renameSection(model: DraftModel, key: string, title: string): DraftModel {
  return mapSection(model, key, (s) => ({ ...s, title }));
}

/** An empty section that isn't a core one goes. */
export function removeSection(model: DraftModel, key: string): DraftModel {
  const section = model.sections.find((s) => s.key === key);
  return section && section.fields.length === 0 && !isCoreSection(key) ? replaceSections(model, model.sections.filter((s) => s.key !== key)) : model;
}

let lastNew = 0;

/** A new field's id. */
export function newFieldId(): string {
  return `n${++lastNew}`;
}

/** A field added last in its section. */
export function addField(model: DraftModel, sectionKey: string, field: DraftField): DraftModel {
  return mapSection(model, sectionKey, (s) => ({ ...s, fields: [...s.fields, field] }));
}

export function updateField(model: DraftModel, id: string, change: Partial<Omit<DraftField, 'id'>>): DraftModel {
  return replaceSections(
    model,
    model.sections.map((s) => (s.fields.some((f) => f.id === id) ? { ...s, fields: s.fields.map((f) => (f.id === id ? { ...f, ...change } : f)) } : s)),
  );
}

export function removeField(model: DraftModel, id: string): DraftModel {
  return replaceSections(model, model.sections.map((s) => ({ ...s, fields: s.fields.filter((f) => f.id !== id) })));
}

/**
 * The keys a new field can't have: every other field's, and every key a published version has (a removed field's
 * included: its records still have values under it).
 */
export function keysBut(model: DraftModel, id: string | null, published: readonly PublishedField[] = []): Set<string> {
  return new Set([...allFields(model).filter((f) => f.field.id !== id).map((f) => f.field.key), ...published.map((p) => p.key)]);
}

/** The key a new field gets from its label: unique, "field" when the label has no letters. */
export function keyFromLabel(model: DraftModel, id: string | null, label: string, published: readonly PublishedField[] = []): string {
  return keyFor(label, keysBut(model, id, published));
}

/** A field published in some version: its key and type (and a list's item type) are fixed from then. */
export function publishedField(published: readonly PublishedField[], key: string): PublishedField | null {
  return published.find((p) => p.key === key) ?? null;
}

/** A base version's field, by key. */
export function baseField(base: TemplateDefinition | null, key: string): FieldDefinition | null {
  return base?.fields.find((f) => f.key === key) ?? null;
}

/**
 * The fields the draft removed: in the version it started from, not in the draft. Each stays in its section, hatched,
 * with Put back, until the draft is published or discarded.
 */
export function goneFields(model: DraftModel, base: TemplateDefinition | null): FieldDefinition[] {
  const keys = new Set(allFields(model).map((f) => f.field.key));
  return (base?.fields ?? []).filter((f) => !keys.has(f.key)).sort((a, b) => a.order - b.order);
}

/** A removed field put back as it was in the version the draft started from, last in its section (or the first one). */
export function putBack(model: DraftModel, field: FieldDefinition): DraftModel {
  const section = model.sections.find((s) => s.key === field.section) ?? model.sections[0];
  if (!section) {
    return model;
  }

  return addField(model, section.key, {
    id: `f:${field.key}`,
    key: field.key,
    label: field.label,
    type: field.type,
    settings: field.settings ?? null,
    help: field.help ?? '',
    required: field.required,
    pinned: field.pinned,
  });
}

/** Settings with what doesn't count left out: empty strings, nulls and false (so `{}` and `{"watch":false}` are the same). */
function canon(value: unknown): string {
  if (Array.isArray(value)) {
    return `[${value.map(canon).join(',')}]`;
  }

  if (value !== null && typeof value === 'object') {
    const record = value as Record<string, unknown>;
    return `{${Object.keys(record)
      .sort()
      .filter((k) => record[k] !== '' && record[k] !== null && record[k] !== undefined && record[k] !== false)
      .map((k) => `${k}:${canon(record[k])}`)
      .join(',')}}`;
  }

  return JSON.stringify(value);
}

/** Whether two settings say the same. */
export function sameSettings(a: Settings | null | undefined, b: Settings | null | undefined): boolean {
  return canon(a ?? {}) === canon(b ?? {});
}

/** What changed in a field since the version the draft started from: "renamed from …", "moved from …", "help text", … */
export function aspects(field: DraftField, sectionKey: string, base: TemplateDefinition | null): string[] {
  const was = baseField(base, field.key);
  if (!was) {
    return [];
  }

  const changed: string[] = [];
  if (was.label !== field.label) {
    changed.push(`renamed from “${was.label}”`);
  }

  if (was.section !== sectionKey) {
    changed.push(`moved from ${base?.sections.find((s) => s.key === was.section)?.title ?? was.section}`);
  }

  if ((was.help ?? '') !== field.help) {
    changed.push('help text');
  }

  if (was.required !== field.required) {
    changed.push(field.required ? 'now required' : 'no longer required');
  }

  if (was.pinned !== field.pinned) {
    changed.push(field.pinned ? 'now pinned' : 'no longer pinned');
  }

  if (was.type !== field.type || !sameSettings(was.settings, field.settings)) {
    changed.push(`${kindOf(field.type).name.toLowerCase()} settings`);
  }

  return changed;
}

/** A field's mark against the version the draft started from: new, changed, or neither. Nothing is new in a template not yet published. */
export function fieldMark(field: DraftField, sectionKey: string, base: TemplateDefinition | null): 'new' | 'changed' | null {
  if (!base) {
    return null;
  }

  return !baseField(base, field.key) ? 'new' : aspects(field, sectionKey, base).length > 0 ? 'changed' : null;
}

/** A section's mark: new, renamed, or neither. */
export function sectionMark(section: DraftSection, base: TemplateDefinition | null): 'new' | 'renamed' | null {
  if (!base) {
    return null;
  }

  const was = base.sections.find((s) => s.key === section.key);
  return !was ? 'new' : was.title !== section.title ? 'renamed' : null;
}

/** One change since the version the draft started from: where (a section's title) and what. */
export interface DraftChange {
  readonly where: string;
  readonly what: string;
}

/** Everything the draft changes since the version it started from, section by section. */
export function changesSince(model: DraftModel, base: TemplateDefinition | null): DraftChange[] {
  if (!base) {
    return [];
  }

  const changes: DraftChange[] = [];
  const gone = goneFields(model, base);
  for (const section of model.sections) {
    const where = section.title || 'Untitled section';
    const mark = sectionMark(section, base);
    if (mark === 'new') {
      changes.push({ where, what: 'Section added' });
    } else if (mark === 'renamed') {
      changes.push({ where, what: `Section renamed from “${base.sections.find((s) => s.key === section.key)!.title}”` });
    }

    for (const field of section.fields) {
      if (!baseField(base, field.key)) {
        changes.push({ where, what: `${field.label || 'A new field'}: added` });
      } else {
        const changed = aspects(field, section.key, base);
        if (changed.length > 0) {
          changes.push({ where, what: `${field.label}: ${changed.join(', ')}` });
        }
      }
    }

    for (const field of gone.filter((f) => f.section === section.key)) {
      changes.push({ where, what: `${field.label}: removed` });
    }
  }

  for (const field of gone.filter((f) => !model.sections.some((s) => s.key === f.section))) {
    changes.push({ where: base.sections.find((s) => s.key === field.section)?.title ?? field.section, what: `${field.label}: removed` });
  }

  for (const section of base.sections.filter((s) => !model.sections.some((m) => m.key === s.key))) {
    changes.push({ where: section.title, what: 'Section removed' });
  }

  return changes;
}

/** A problem of the draft, found again: on a section or a field (by the editor's ids), at the rest of its path. */
export interface PlacedProblem {
  readonly section: string | null;
  readonly field: string | null;
  /** The rest of the path: "title", "label", "settings.min", "settings.columns[2].label". */
  readonly at: string;
  readonly message: string;
}

/** The draft's problems (paths into the definition saved) placed on the sections and fields they are about. */
export function placeProblems(problems: readonly DraftProblem[], sent: SentOrder): PlacedProblem[] {
  return problems.map((problem) => {
    const match = /^(sections|fields)\[(\d+)\]\.?(.*)$/.exec(problem.path);
    if (!match) {
      return { section: null, field: null, at: problem.path, message: problem.message };
    }

    const index = Number(match[2]);
    return match[1] === 'sections'
      ? { section: sent.sections[index] ?? null, field: null, at: match[3]!, message: problem.message }
      : { section: null, field: sent.fields[index] ?? null, at: match[3]!, message: problem.message };
  });
}

/** What part of a field a problem's path is about, in the panel's words. */
export function partName(at: string): string {
  const column = /^settings\.columns\[(\d+)\]/.exec(at);
  if (column) {
    return `Column ${Number(column[1]) + 1}`;
  }

  const names: Readonly<Record<string, string>> = {
    label: 'Label',
    key: 'Key',
    type: 'Type',
    section: 'Section',
    'settings.maxLength': 'Longest',
    'settings.min': 'Smallest',
    'settings.max': 'Largest',
    'settings.itemType': 'Each item is',
    'settings.columns': 'Columns',
    'settings.source': 'The other system',
    'settings.watch': 'Watched',
    'settings.itemSettings.columns': 'Columns its servers show',
    'settings.itemSettings.maxLength': 'Longest',
  };
  const exact = names[at];
  if (exact) {
    return exact;
  }

  if (at.startsWith('settings.linkTypes') || at.startsWith('settings.itemSettings.linkTypes')) {
    return 'Link types';
  }

  return at.startsWith('settings') ? 'Settings' : at || 'Field';
}

/** Where a problem is, as the problems notice links to it: "License and contract › License count › Smallest". */
export function problemWhere(problem: PlacedProblem, model: DraftModel): string {
  if (problem.section !== null) {
    const index = model.sections.findIndex((s) => s.key === problem.section);
    const section = model.sections[index];
    return `${section?.title || `Section ${index + 1}`} › ${problem.at === 'title' ? 'Title' : partName(problem.at)}`;
  }

  const found = findField(model, problem.field);
  if (!found) {
    return problem.at || 'The draft';
  }

  return `${found.section.title || 'Untitled section'} › ${found.field.label || 'New field'} › ${partName(problem.at)}`;
}
~~~~

Create `client/src/app/admin/templates/draft-notices.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { timeOf } from '../admin-words';
import { type PlacedProblem, problemWhere } from './draft-model';
import { DraftStore } from './draft-store';
import { archivedWords } from './template-words';

/**
 * The notices above the editor (the editor sample's): someone else saved the draft since it was read (nothing was
 * saved, Reload the draft), the draft was published or discarded meanwhile, the template is archived, and, when asked
 * for, the problems to fix before publishing, each linking to its place.
 */
@Component({
  selector: 'app-draft-notices',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let e = store.editor()!;
    @switch (store.state()) {
      @case ('conflict') {
        <div class="notice notice--err" tabindex="-1" id="conflict-n">
          <div class="notice__k"><span class="notice__slot notice__slot--line" aria-hidden="true"><app-icon name="history" /></span><span class="notice__small">Not saved</span></div>
          <div class="notice__txt">
            <h2>{{ theirsHeading() }}</h2>
            <p>Your latest changes weren’t saved, so neither of you overwrote the other. Reload the draft to see what {{ theirsFirst() }} changed, then make yours again.</p>
          </div>
          <div class="notice__act"><button class="btn btn--sm" type="button" (click)="reload.emit()"><app-icon name="retry" size="xs" />Reload the draft</button></div>
        </div>
      }
      @case ('gone') {
        <div class="notice notice--err" tabindex="-1" id="conflict-n">
          <div class="notice__k"><span class="notice__slot notice__slot--line" aria-hidden="true"><app-icon name="history" /></span><span class="notice__small">Not saved</span></div>
          <div class="notice__txt">
            <h2>Your latest changes weren’t saved</h2>
            <p>{{ store.failure() }}</p>
          </div>
          <div class="notice__act"><button class="btn btn--sm" type="button" (click)="reload.emit()"><app-icon name="retry" size="xs" />Reload the template</button></div>
        </div>
      }
    }
    @if (e.template.isArchived) {
      <div class="notice notice--warn">
        <div class="notice__k"><span class="notice__slot" aria-hidden="true"><app-icon name="archive" /></span><span class="notice__small">Archived</span></div>
        <div class="notice__txt">
          <h2>{{ archived() }}</h2>
          <p>It isn’t offered for new records, and it can’t be changed until it’s restored. Records that use it keep working.</p>
        </div>
        <div class="notice__act"><a class="btn btn--sm" routerLink="/admin/templates"><app-icon name="retry" size="xs" />Restore it on Templates</a></div>
      </div>
    }
    @if (showProblems() && problems().length > 0) {
      <div class="notice notice--err" tabindex="-1" id="problems-n">
        <div class="notice__k"><span class="notice__big">{{ problems().length }}</span><span class="notice__small">To fix</span></div>
        <div class="notice__txt">
          <h2>{{ problems().length }} {{ problems().length === 1 ? 'problem' : 'problems' }} to fix before you can publish</h2>
          <p>The draft is saved as it is, problems and all, so you can come back to it.</p>
          <ul class="plist plist--err">
            @for (p of problems(); track $index) {
              <li><a href="#" (click)="$event.preventDefault(); go.emit(p)">{{ where(p) }}</a><span class="msg">{{ p.message }}</span></li>
            }
          </ul>
        </div>
      </div>
    }
  `,
  styles: `:host { display: flex; flex-direction: column; gap: var(--s-3); } :host:empty { display: none; } .notice__slot--line { border-color: currentColor; background: transparent; color: inherit; }`,
})
export class DraftNotices {
  protected readonly store = inject(DraftStore);
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);

  /** The problems notice shows (after "N problems to fix", or Review and publish with problems). */
  readonly showProblems = input(false);

  readonly reload = output();
  readonly go = output<PlacedProblem>();

  /** The problems still about something in the draft. */
  protected readonly problems = computed(() => this.store.problems().filter((p) => p.section === null || this.store.model().sections.some((s) => s.key === p.section)));
  protected readonly archived = computed(() => archivedWords(this.store.editor()!.template, this.auth.user()?.displayName, this.now()));

  protected readonly theirsHeading = computed(() => {
    const draft = this.store.theirs()?.draft;
    return draft ? `${draft.updatedBy} changed this draft at ${timeOf(new Date(draft.updatedAt))}` : 'Someone else changed this draft';
  });

  protected readonly theirsFirst = computed(() => this.store.theirs()?.draft?.updatedBy.split(' ')[0] ?? 'they');

  protected where(problem: PlacedProblem): string {
    return problemWhere(problem, this.store.model());
  }
}
~~~~

Create `client/src/app/admin/templates/draft-store.ts`:

~~~~ts
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import type { TemplateEditor, TemplateSummary } from '../../api/types';
import { conflictOf, loadFailure } from '../../shared/problems';
import { type DraftModel, type PlacedProblem, placeProblems, toDefinition, toModel } from './draft-model';
import { TemplatesApi } from './templates-api';

/** How long the draft waits after a change before it saves itself. */
export const SAVE_DELAY_MS = 800;

/**
 * Where the draft stands: `none` (no draft: the published version, read-only until "Edit template"), `saved`, `pending`
 * (changed, saving in a moment), `saving`, `failed` (the save didn't go through; it tries again at the next change or
 * with Try again), `conflict` (someone else saved the draft since it was read: nothing was saved), `gone` (it was
 * published or discarded meanwhile).
 */
export type DraftState = 'none' | 'saved' | 'pending' | 'saving' | 'failed' | 'conflict' | 'gone';

/**
 * A template's draft on its editor page (the admin screens spec 4.4): it reads the editor's state, holds the draft as it
 * is edited, and saves it a moment after each change, with the stamp it read, so two Administrators can't overwrite
 * each other's draft without knowing. Its problems come back with each save, placed on the sections and fields they are
 * about. A save refused because someone else saved first keeps the changes here and says so; reloading takes theirs.
 */
@Injectable()
export class DraftStore {
  private readonly api = inject(TemplatesApi);

  /** The editor's state as last read or saved. */
  readonly editor = signal<TemplateEditor | null>(null);
  /** The draft as edited now (the published version's when there is no draft). */
  readonly model = signal<DraftModel>({ sections: [] });
  readonly state = signal<DraftState>('none');
  readonly problems = signal<readonly PlacedProblem[]>([]);
  /** Why the last save failed (`failed`), or what the conflict said. */
  readonly failure = signal<string | null>(null);
  /** The draft as someone else left it, after a conflict: what Reload shows. */
  readonly theirs = signal<TemplateEditor | null>(null);

  readonly hasDraft = computed(() => this.editor()?.draft !== null && this.editor() !== null);
  /** Changes are allowed: a draft, not archived, nothing in the way. */
  readonly editable = computed(() => this.hasDraft() && !this.editor()!.template.isArchived && this.state() !== 'gone');

  private timer: ReturnType<typeof setTimeout> | null = null;
  private saving: Promise<void> | null = null;
  /** Changed since the save under way was sent. */
  private changedSince = false;
  private id = '';

  constructor() {
    inject(DestroyRef).onDestroy(() => this.cancelTimer());
  }

  /** Reads a template's editor state; the draft's definition (or the published version's) becomes the model. */
  async load(id: string): Promise<void> {
    this.id = id;
    this.cancelTimer();
    this.show(await this.api.editor(id));
  }

  /** The editor's state as it is now: the model, the stamp, the problems. */
  show(editor: TemplateEditor): void {
    this.editor.set(editor);
    this.theirs.set(null);
    this.failure.set(null);
    const definition = editor.draft ?? editor.base ?? { sections: [], fields: [] };
    this.model.set(toModel(definition));
    this.state.set(editor.draft ? 'saved' : 'none');
    this.problems.set(editor.draft ? placeProblems(editor.draft.problems, toDefinition(this.model()).sent) : []);
  }

  /** Starts a draft from the version on show ("Edit template"): saved at once. One that couldn't start leaves nothing unsaved. */
  async start(): Promise<void> {
    await this.save();
    if (!this.hasDraft() && this.state() === 'failed') {
      this.state.set('none');
    }
  }

  /** The template's new name and description (saved at once, apart from the draft): the draft and its changes stay. */
  retitle(summary: TemplateSummary): void {
    this.editor.update((editor) => (editor ? { ...editor, template: { ...editor.template, name: summary.name, description: summary.description } } : editor));
  }

  /** The draft is gone (discarded here): nothing is left to save. */
  forget(): void {
    this.cancelTimer();
    this.state.set('none');
  }

  /** A change to the draft: shown at once, saved a moment later. */
  change(next: DraftModel): void {
    if (!this.editable()) {
      return;
    }

    this.model.set(next);
    if (this.state() === 'conflict') {
      return;
    }

    this.state.set('pending');
    this.changedSince = true;
    this.cancelTimer();
    this.timer = setTimeout(() => void this.save(), SAVE_DELAY_MS);
  }

  /** Saves now, and resolves once nothing is waiting to be saved (before reviewing, or leaving). */
  async flush(): Promise<void> {
    if (this.state() === 'pending') {
      this.cancelTimer();
      await this.save();
    } else if (this.saving) {
      await this.saving;
    }
  }

  /** Whether there are changes not yet saved. */
  unsaved(): boolean {
    return ['pending', 'saving', 'failed', 'conflict'].includes(this.state());
  }

  /** Throws the changes away and takes the draft as it is now (after a conflict, or once it was published or discarded). */
  async reload(): Promise<void> {
    const theirs = this.theirs();
    if (theirs && this.state() === 'conflict') {
      this.show(theirs);
    } else {
      await this.load(this.id);
    }
  }

  private async save(): Promise<void> {
    if (this.saving) {
      // One save at a time: the next one goes when this one is answered.
      await this.saving;
      if (this.state() === 'pending') {
        await this.save();
      }

      return;
    }

    const editor = this.editor();
    if (!editor) {
      return;
    }

    const { sections, fields, sent } = toDefinition(this.model());
    this.state.set('saving');
    this.changedSince = false;
    this.saving = (async () => {
      try {
        const saved = await this.api.saveDraft(this.id || editor.template.id, {
          concurrencyStamp: editor.draft?.concurrencyStamp ?? null,
          baseVersion: editor.draft?.baseVersion ?? editor.baseVersion,
          sections,
          fields,
        });
        this.editor.set(saved);
        this.failure.set(null);
        this.problems.set(placeProblems(saved.draft?.problems ?? [], sent));
        this.state.set(this.changedSince ? 'pending' : 'saved');
      } catch (error) {
        await this.refused(error);
      } finally {
        this.saving = null;
      }
    })();
    await this.saving;
    if (this.state() === 'pending') {
      this.cancelTimer();
      this.timer = setTimeout(() => void this.save(), SAVE_DELAY_MS);
    }
  }

  private async refused(error: unknown): Promise<void> {
    const conflict = conflictOf(error);
    if (conflict) {
      this.failure.set(conflict.title);
      if (conflict.stamp) {
        this.state.set('conflict');
        try {
          this.theirs.set(await this.api.editor(this.id || this.editor()!.template.id));
        } catch {
          this.theirs.set(null);
        }
      } else {
        this.state.set('gone');
      }

      return;
    }

    this.failure.set(error instanceof HttpErrorResponse ? loadFailure(error) : 'The draft wasn’t saved.');
    this.state.set('failed');
  }

  /** Tries again after a failed save. */
  retry(): void {
    if (this.state() === 'failed') {
      void this.save();
    }
  }

  private cancelTimer(): void {
    if (this.timer !== null) {
      clearTimeout(this.timer);
      this.timer = null;
    }
  }
}
~~~~

Create `client/src/app/admin/templates/field-kinds.ts`:

~~~~ts
/**
 * The field types as the template editor names them (Vitals.Core's DisplayName and Description, and the "Add field"
 * tiles' codes), in the tiles' order; how a list of each reads; which can be a table's column; and a server's parts.
 */
export interface FieldKind {
  readonly key: string;
  readonly name: string;
  readonly code: string;
  readonly description: string;
  /** "contacts": a list of them. */
  readonly plural: string;
  /** It can be a table's column (one value each). */
  readonly scalar: boolean;
}

export const FIELD_KINDS: readonly FieldKind[] = [
  { key: 'text', name: 'Text', code: 'TXT', description: 'Plain text, on one line or several.', plural: 'text items', scalar: true },
  { key: 'richText', name: 'Rich text', code: 'RTF', description: 'Formatted notes and procedures with headings, lists, links, code and tables.', plural: 'rich text items', scalar: false },
  { key: 'number', name: 'Number', code: 'NUM', description: 'A whole or decimal number, with optional limits.', plural: 'numbers', scalar: true },
  { key: 'date', name: 'Date', code: 'DATE', description: 'A calendar date. Watched dates appear on the dashboard and in reminders.', plural: 'dates', scalar: true },
  { key: 'checkbox', name: 'Checkbox', code: 'Y/N', description: 'A yes-or-no value.', plural: 'checkboxes', scalar: true },
  { key: 'url', name: 'Link', code: 'URL', description: 'A web address with an optional label.', plural: 'links', scalar: true },
  { key: 'ipAddress', name: 'IP address', code: 'IP', description: 'An IPv4 or IPv6 address.', plural: 'IP addresses', scalar: true },
  { key: 'hostName', name: 'Host name', code: 'HOST', description: 'A server or DNS name, such as app01.corp.example.org.', plural: 'host names', scalar: true },
  { key: 'contact', name: 'Contact', code: 'CON', description: 'A person or team with role, phone, email, directory link and whether they are internal.', plural: 'contacts', scalar: false },
  { key: 'server', name: 'Server', code: 'SRV', description: 'A host with its DNS aliases, platform, IP addresses, role, environment, URL and notes.', plural: 'servers', scalar: false },
  { key: 'secret', name: 'Secret', code: 'SEC', description: 'A password, key or token: where it is used, where it lives and when it expires.', plural: 'secrets', scalar: false },
  { key: 'certificate', name: 'Certificate', code: 'CERT', description: 'A TLS or signing certificate: subject, issuer, thumbprint, where it is installed and when it expires.', plural: 'certificates', scalar: false },
  { key: 'attachment', name: 'Attachment', code: 'FILE', description: 'Files such as diagrams, PDFs and images. Images show inline.', plural: 'attachments', scalar: false },
  { key: 'list', name: 'List', code: 'LIST', description: 'A repeating list of one kind of value, such as servers or contacts.', plural: 'lists', scalar: false },
  { key: 'table', name: 'Table', code: 'TBL', description: 'Rows with typed columns, such as a table of ports.', plural: 'tables', scalar: false },
  { key: 'recordLink', name: 'Link to a system', code: 'LINK', description: 'A reference to another system or component in VITALS.', plural: 'links to systems', scalar: false },
  { key: 'externalReference', name: 'External reference', code: 'REF', description: 'An ID in another system, such as a ServiceNow configuration item.', plural: 'external references', scalar: true },
];

/** A type by its key; one this version doesn't know is named by its key. */
export function kindOf(type: string): FieldKind {
  return FIELD_KINDS.find((kind) => kind.key === type) ?? { key: type, name: type || 'No type', code: (type || '?').slice(0, 4).toUpperCase(), description: '', plural: `${type} items`, scalar: false };
}

/** What a list's items can be: anything but lists and tables. */
export const ITEM_KINDS: readonly FieldKind[] = FIELD_KINDS.filter((kind) => kind.key !== 'list' && kind.key !== 'table');

/** What a table's columns can be. */
export const COLUMN_KINDS: readonly FieldKind[] = FIELD_KINDS.filter((kind) => kind.scalar);

/** "List of contacts", "Text": a field's type as its row says it. */
export function typeWords(type: string, settings: Readonly<Record<string, unknown>> | null | undefined): string {
  const item = type === 'list' ? settings?.['itemType'] : undefined;
  return typeof item === 'string' && item ? `List of ${kindOf(item).plural}` : kindOf(type).name;
}

/** A server's parts (ServerFieldType.Columns), in the app's words, with what each is for. */
export const SERVER_COLUMNS: readonly { readonly key: string; readonly name: string; readonly hint: string }[] = [
  { key: 'host', name: 'Host name', hint: 'Always shown' },
  { key: 'aliases', name: 'DNS aliases', hint: 'Other names for it' },
  { key: 'platform', name: 'Platform', hint: 'Physical or virtual' },
  { key: 'ips', name: 'IP addresses', hint: 'One or more' },
  { key: 'role', name: 'Role', hint: 'What it does here' },
  { key: 'environment', name: 'Environment', hint: 'From the Environments list' },
  { key: 'url', name: 'URL', hint: 'Where people open it' },
  { key: 'notes', name: 'Notes', hint: 'Anything else' },
];

/** The columns a server shows when its field doesn't say (ServerFieldType.DefaultColumns). */
export const DEFAULT_SERVER_COLUMNS: readonly string[] = ['host', 'ips', 'role', 'environment', 'url', 'notes'];
~~~~

Create `client/src/app/admin/templates/field-row.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { PublishedField, TemplateDefinition } from '../../api/types';
import { Icon } from '../../shared/icon';
import { type DraftField, type PlacedProblem, baseField, fieldMark, isCoreField } from './draft-model';
import { kindOf, typeWords } from './field-kinds';

/**
 * A field's row in its section (the editor sample's): Move up and Move down (and its left edge to drag it by), its type's
 * code, its label, type and key, and its marks (core, new or changed, required, pinned, what it was called) and its
 * first problem. Choosing it opens its settings.
 */
@Component({
  selector: 'app-field-row',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let f = field();
    @if (editable()) {
      <span class="frow__grip" aria-hidden="true" title="Drag to move" (pointerdown)="grab.emit($event)"></span>
    }
    <span class="frow__mv">
      <button class="btn btn--sm btn--icon" type="button" data-mv="-1" [attr.aria-label]="'Move ' + name() + ' up'" [disabled]="first() || !editable()" (click)="move.emit(-1)"><app-icon name="up" size="xs" /></button>
      <button class="btn btn--sm btn--icon" type="button" data-mv="1" [attr.aria-label]="'Move ' + name() + ' down'" [disabled]="last() || !editable()" (click)="move.emit(1)"><app-icon name="dn" size="xs" /></button>
    </span>
    <span class="frow__code"><span class="type__code" aria-hidden="true" [title]="type()">{{ code() }}</span></span>
    <button class="frow__btn" type="button" [attr.aria-current]="selected() ? 'true' : null" aria-controls="fpanel" (click)="choose.emit()">
      <span class="frow__label" [class.is-empty]="!f.label.trim()">{{ f.label || 'No label yet' }}</span>
      <span class="frow__end"><app-icon name="chev" /></span>
      <span class="frow__sub">
        <span class="frow__type">{{ type() }}</span><span class="sr-only">, key </span><span class="frow__key">{{ f.key }}</span>
        @if (was(); as was) {
          <span class="frow__was">was “{{ was }}”</span>
        }
        @if (core()) {
          <span class="coretag"><app-icon name="lock" />Core</span>
        }
        @if (mark() === 'new') {
          <span class="addmark">New</span>
        } @else if (mark() === 'changed') {
          <span class="edited">Changed</span>
        }
        @if (f.required) {
          <span class="flag flag--req">Required</span>
        }
        @if (f.pinned) {
          <span class="flag">Pinned</span>
        }
        @if (problems()[0]; as problem) {
          <span class="ferror"><app-icon name="alert" size="xs" /><span>{{ problem.message }}{{ problems().length > 1 ? ' And ' + (problems().length - 1) + ' more.' : '' }}</span></span>
        }
      </span>
    </button>
  `,
  styles: `
    :host { position: relative; display: grid; grid-template-columns: var(--tp-order) var(--tp-code) minmax(0, 1fr); align-items: center; min-height: calc(var(--cls-md) + var(--s-5)); transition: background var(--dur) var(--ease); }
    :host(:hover) { background: var(--c-row-hover); }
    :host(.is-sel) { background: var(--c-link-soft); box-shadow: inset var(--s-1) 0 0 var(--c-link); }
    :host(.is-err) { box-shadow: inset var(--line-3) 0 0 var(--c-red); }
    :host(.is-sel.is-err) { box-shadow: inset var(--s-1) 0 0 var(--c-red); }
    :host(.is-moved) { background: var(--c-amber-soft); }
    :host(.is-drag) { background: var(--c-link-soft); }
    .frow__mv { display: flex; gap: var(--s-0); padding-left: var(--s-2); }
    .frow__mv .btn { border-color: var(--c-hairline-strong); }
    .frow__mv .btn:hover { border-color: var(--c-ink); }
    .frow__mv .btn[disabled] { opacity: 0.35; }
    .frow__code { display: grid; place-items: center; }
    .type__code { display: grid; place-items: center; width: calc(var(--cls-md) + var(--s-2)); height: var(--cls-md); background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1); font: 700 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); }
    .frow__btn { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-0) var(--s-3); align-items: center; width: 100%; min-height: calc(var(--cls-md) + var(--s-5)); padding: var(--s-2) var(--s-4) var(--s-2) var(--s-1); border: 0; background: transparent; color: var(--c-ink); text-align: left; }
    .frow__btn:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
    .frow__label { font-size: var(--fs-md); font-weight: 600; line-height: 1.3; overflow-wrap: anywhere; }
    .frow__label.is-empty { color: var(--c-red); font-style: italic; font-weight: 500; }
    .frow__sub { grid-column: 1; display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-1) var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    .frow__key { font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); }
    .frow__type { color: var(--c-ink); }
    .frow__end { grid-column: 2; grid-row: 1 / span 2; display: inline-flex; color: var(--c-steel); }
    :host(.is-sel) .frow__end { color: var(--c-link); }
    .coretag { display: inline-flex; align-items: center; gap: var(--s-1); padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-steel); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
    .coretag .ico, .flag .ico { width: var(--fs-2xs); height: var(--fs-2xs); }
    .flag { display: inline-flex; align-items: center; padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); color: var(--c-ink); font: 600 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .flag--req { border-color: var(--c-red); color: var(--c-red); background: var(--c-raised); }
    .ferror { font-size: var(--fs-xs); }
    .frow__grip { position: absolute; left: 0; top: 0; bottom: 0; width: var(--s-2); cursor: grab; touch-action: none; }
    .frow__grip::before { content: ''; position: absolute; left: var(--s-0); top: 50%; height: var(--s-4); margin-top: calc(-1 * var(--s-2)); border-left: var(--line-2) dotted var(--c-hairline-strong); }
    :host(:hover) .frow__grip::before { border-color: var(--c-steel); }
    @media (max-width: 760px) {
      :host { grid-template-columns: var(--tp-order) minmax(0, 1fr); }
      .frow__code { display: none; }
      .frow__btn { padding-left: var(--s-2); }
      .frow__grip { display: none; }
    }
    @media (forced-colors: active) {
      .type__code { border: var(--line) solid; }
      :host(.is-sel) { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
      :host(.is-err) { border-left: var(--line-3) solid CanvasText; }
    }
    @media (prefers-reduced-motion: reduce) { :host { transition: none; } }
  `,
  host: { class: 'frow', '[class.is-sel]': 'selected()', '[class.is-err]': 'problems().length > 0', '[attr.data-id]': 'field().id' },
})
export class FieldRow {
  readonly field = input.required<DraftField>();
  readonly sectionKey = input.required<string>();
  readonly base = input<TemplateDefinition | null>(null);
  readonly published = input<readonly PublishedField[]>([]);
  readonly first = input(false);
  readonly last = input(false);
  readonly selected = input(false);
  readonly editable = input(true);
  readonly problems = input<readonly PlacedProblem[]>([]);

  readonly choose = output();
  readonly move = output<-1 | 1>();
  readonly grab = output<PointerEvent>();

  protected readonly name = computed(() => this.field().label || 'the new field');
  protected readonly code = computed(() => kindOf(this.field().type).code);
  protected readonly type = computed(() => typeWords(this.field().type, this.field().settings));
  protected readonly core = computed(() => isCoreField(this.field().key));
  protected readonly mark = computed(() => fieldMark(this.field(), this.sectionKey(), this.base()));
  protected readonly was = computed(() => {
    const was = baseField(this.base(), this.field().key);
    return was && was.label !== this.field().label ? was.label : null;
  });
}
~~~~

Create `client/src/app/admin/templates/gone-row.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { Schemas } from '../../api/types';
import { Icon } from '../../shared/icon';
import { kindOf } from './field-kinds';

/**
 * A field the draft removed (the admin screens spec 4.6, choice 5): it stays in its place, hatched and struck through,
 * until the draft is published, with Put back.
 */
@Component({
  selector: 'app-gone-row',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="gonehatch" aria-hidden="true"></span>
    <span class="type__code" aria-hidden="true">{{ code() }}</span>
    <span class="gone__txt">
      <span class="gone__label">{{ field().label }}</span>
      <span class="gone__sub"><span class="draft">Removed in this draft</span><span>Records keep their values, as fields of their own</span></span>
    </span>
    @if (editable()) {
      <button class="btn btn--sm" type="button" (click)="putBack.emit()"><app-icon name="retry" size="xs" />Put back<span class="sr-only"> {{ field().label }}</span></button>
    }
  `,
  styles: `
    :host { position: relative; display: grid; grid-template-columns: var(--tp-order) var(--tp-code) minmax(0, 1fr) auto; align-items: center; min-height: calc(var(--cls-md) + var(--s-5)); background-color: var(--c-panel); }
    .type__code { grid-column: 2; justify-self: center; display: grid; place-items: center; width: calc(var(--cls-md) + var(--s-2)); height: var(--cls-md); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-steel); border: var(--line) dashed var(--c-steel); font: 700 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); }
    .gone__txt { padding: var(--s-2) var(--s-1); display: flex; flex-direction: column; gap: var(--s-0); }
    .gone__label { color: var(--c-steel); text-decoration: line-through; text-decoration-thickness: var(--line); font-weight: 600; }
    .gone__sub { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-1) var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    .btn { margin-right: var(--s-4); }
    .gonehatch { position: absolute; left: 0; top: 0; bottom: 0; width: var(--s-1); background-image: repeating-linear-gradient(-45deg, var(--c-steel) 0 var(--line-2), transparent var(--line-2) var(--hatch)); }
    .draft { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink); }
    .draft::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    @media (max-width: 760px) {
      :host { grid-template-columns: var(--tp-order) minmax(0, 1fr); }
      .type__code { display: none; }
      .gone__txt { grid-column: 2; }
      .btn { grid-column: 2; justify-self: start; margin: 0 0 var(--s-2); }
    }
    @media (forced-colors: active) {
      .gonehatch { forced-color-adjust: none; background: repeating-linear-gradient(-45deg, GrayText 0 var(--line-2), Canvas var(--line-2) var(--hatch)); }
      .draft::before { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; }
    }
  `,
})
export class GoneRow {
  readonly field = input.required<Schemas['FieldDefinitionResponse']>();
  readonly editable = input(true);
  readonly putBack = output();

  protected readonly code = computed(() => kindOf(this.field().type).code);
}
~~~~

In `client/src/app/admin/templates/rev-pair.ts`, replace:

~~~~ts
      @if (current() > 0) {
        <span class="rev__v" [class.is-filled]="filled()"><small>v</small>{{ current() }}</span>
      } @else {
        <span class="rev__v rev__v--none">–</span>
      }
      @if (draft(); as draft) {
        <app-icon name="arrow" />
~~~~

with:

~~~~ts
      @if (!draftOnly()) {
        @if (current() > 0) {
          <span class="rev__v" [class.is-filled]="filled()"><small>v</small>{{ current() }}</span>
        } @else {
          <span class="rev__v rev__v--none">–</span>
        }
      }
      @if (draft(); as draft) {
        @if (!draftOnly()) {
          <app-icon name="arrow" />
        }
~~~~

In `client/src/app/admin/templates/rev-pair.ts`, replace:

~~~~ts

  protected readonly said = computed(() => revisionWords(this.current(), this.draft()));
~~~~

with:

~~~~ts
  /** Only the draft's slot (the save bar's). */
  readonly draftOnly = input(false);

  protected readonly said = computed(() => (this.draftOnly() ? `Draft of version ${this.draft()}` : revisionWords(this.current(), this.draft())));
~~~~

Create `client/src/app/admin/templates/template-head.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, output } from '@angular/core';
import type { TemplateEditor } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { templateCode } from '../../shared/template-codes';
import { dayWords, timeOf } from '../admin-words';
import { RevPair } from './rev-pair';
import { byWho, publishedWords, records } from './template-words';

/** The editor's three views (the admin screens spec 4.6). */
export type TemplateView = 'fields' | 'preview' | 'records';

const VIEWS: readonly { readonly view: TemplateView; readonly name: string }[] = [
  { view: 'fields', name: 'Fields' },
  { view: 'preview', name: 'Preview' },
  { view: 'records', name: 'Records' },
];

/**
 * The template's head (the editor sample's plate): the revision pair with its captions, what it is for and its code,
 * its name, who published its version and when, how many records use it and how many are behind, who started its
 * draft; Name and description; and the view selector (Fields, Preview, Records), a tab list the arrow keys move along.
 */
@Component({
  selector: 'app-template-head',
  imports: [Icon, RevPair],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let t = editor().template;
    <app-rev-pair [current]="t.currentVersion" [draft]="draftVersion()" [captions]="true" [filled]="filled()" />
    <div class="thead__txt">
      <p class="eyebrow">Template for {{ t.appliesTo === 'system' ? 'systems' : 'components' }} · {{ code() }}</p>
      <h1 id="t-title" tabindex="-1" data-focus>{{ t.name }}</h1>
      <p class="thead__meta">
        @if (t.currentVersion > 0) {
          <span>Version {{ t.currentVersion }} {{ published() }}</span>
          <span>{{ uses() }}</span>
        } @else {
          <span>Not published yet: nobody can choose it until you publish version 1</span>
        }
        @if (started(); as started) {
          <span>Draft started {{ started.when }} by <b>{{ started.by }}</b></span>
        }
      </p>
    </div>
    <div class="thead__end">
      @if (!t.isArchived) {
        <button class="btn btn--quiet" type="button" (click)="rename.emit()"><app-icon name="edit" />Name and description</button>
      }
      <div class="vsel" role="tablist" aria-label="View">
        <span class="vsel__k" aria-hidden="true">View</span>
        @for (v of views; track v.view) {
          <button type="button" role="tab" [id]="'tab-' + v.view" aria-controls="view" [attr.aria-selected]="view() === v.view" [tabIndex]="view() === v.view ? 0 : -1" (click)="viewChange.emit(v.view)" (keydown)="key($event)">
            {{ v.name }}
            @if (v.view === 'records') {
              <span class="count">{{ total() }}</span>
            }
          </button>
        }
      </div>
    </div>
  `,
  styles: `
    :host { display: flex; align-items: center; gap: var(--s-3) var(--s-5); flex-wrap: wrap; padding: var(--s-3) var(--s-4); background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); }
    .thead__txt { min-width: 0; flex: 1 1 320px; display: flex; flex-direction: column; gap: var(--s-1); }
    h1 { font: 700 var(--fs-2xl)/1 var(--f-label); letter-spacing: 0.005em; }
    h1:focus { outline: none; }
    .thead__meta { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-3); align-items: center; font-size: var(--fs-sm); color: var(--c-steel); }
    .thead__meta b { color: var(--c-ink); font-weight: 600; }
    .thead__end { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; margin-left: auto; }
    .vsel { display: inline-flex; align-items: stretch; height: var(--control-h); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); overflow: hidden; }
    .vsel__k { display: flex; align-items: center; padding: 0 var(--s-2); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
    [role='tab'] { display: inline-flex; align-items: center; gap: var(--s-2); padding: 0 var(--s-3); border: 0; background: transparent; color: var(--c-steel); font-size: var(--fs-md); font-weight: 500; white-space: nowrap; }
    [role='tab'] + [role='tab'] { border-left: var(--line) solid var(--c-hairline); }
    [role='tab']::before { content: ''; width: var(--lamp); height: var(--lamp); flex: none; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    [role='tab']:hover { color: var(--c-ink); background: var(--c-row-hover); }
    [role='tab'][aria-selected='true'] { color: var(--c-ink); font-weight: 600; }
    [role='tab'][aria-selected='true']::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    [role='tab']:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
    @media (max-width: 760px) {
      :host { padding: var(--s-3); }
      .thead__end { width: 100%; margin-left: 0; }
      .vsel { width: 100%; }
      [role='tab'] { flex: 1 1 auto; justify-content: center; }
    }
    @media (max-width: 520px) { h1 { font-size: var(--fs-xl); } }
    @media (forced-colors: active) {
      .vsel__k { border: var(--line) solid; }
      [role='tab'][aria-selected='true'] { outline: var(--line-2) solid; outline-offset: calc(-1 * var(--line-2) - var(--s-0)); }
      [role='tab'][aria-selected='true']::before { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
    }
  `,
})
export class TemplateHead {
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly editor = input.required<TemplateEditor>();
  readonly view = input.required<TemplateView>();
  /** Plays the draft's slot filling in: the version was just published. */
  readonly filled = input(false);

  readonly viewChange = output<TemplateView>();
  readonly rename = output();

  protected readonly views = VIEWS;
  protected readonly code = computed(() => templateCode(this.editor().template.id, this.editor().template.name));
  protected readonly draftVersion = computed(() => (this.editor().draft ? this.editor().draft!.baseVersion + 1 : null));
  protected readonly total = computed(() => this.editor().template.records.reduce((sum, r) => sum + r.records, 0));

  /** "published Jun 12, 2026 by Sam Whitaker". */
  protected readonly published = computed(() => {
    const words = publishedWords(this.editor().template, this.auth.user()?.displayName, this.now());
    return words.charAt(0).toLowerCase() + words.slice(1);
  });

  /** "7 systems use it, 2 on an older version". */
  protected readonly uses = computed(() => {
    const t = this.editor().template;
    const total = this.total();
    const older = t.records.filter((r) => r.version < t.currentVersion).reduce((sum, r) => sum + r.records, 0);
    if (total === 0) {
      return `No ${t.appliesTo === 'system' ? 'system' : 'component'} uses it yet`;
    }

    return `${records(total, t.appliesTo)} use${total === 1 ? 's' : ''} it${older > 0 ? `, ${older} on an older version` : ''}`;
  });

  protected readonly started = computed(() => {
    const draft = this.editor().draft;
    if (!draft) {
      return null;
    }

    const at = new Date(draft.createdAt);
    const day = dayWords(at, this.now());
    return { when: day === 'today' ? `today at ${timeOf(at)}` : day, by: byWho(draft.createdBy, this.auth.user()?.displayName) };
  });

  /** Left and right move along the views, Home and End to the first and last (the ARIA tabs pattern). */
  protected key(event: KeyboardEvent): void {
    const index = VIEWS.findIndex((v) => v.view === this.view());
    const next = event.key === 'ArrowRight' ? (index + 1) % VIEWS.length : event.key === 'ArrowLeft' ? (index + VIEWS.length - 1) % VIEWS.length : event.key === 'Home' ? 0 : event.key === 'End' ? VIEWS.length - 1 : -1;
    if (next < 0) {
      return;
    }

    event.preventDefault();
    this.viewChange.emit(VIEWS[next]!.view);
    queueMicrotask(() => this.host.nativeElement.querySelector<HTMLElement>(`#tab-${VIEWS[next]!.view}`)?.focus());
  }
}
~~~~

Create `client/src/app/admin/templates/template-page.css`:

~~~~css
:host { display: block; --tp-panel-w: 440px; --tp-order: 68px; --tp-code: 64px; }
.tmpl { display: flex; flex-direction: column; gap: var(--s-5); }
.tedit { display: grid; grid-template-columns: minmax(0, 1fr) var(--tp-panel-w); gap: var(--s-5); align-items: start; }
.tstruct { display: flex; flex-direction: column; gap: var(--s-4); min-width: 0; }
.tedit__side { align-self: stretch; min-width: 0; }
.tedit__side:empty { display: none; }
.tintro { display: flex; gap: var(--s-2) var(--s-5); flex-wrap: wrap; align-items: baseline; justify-content: space-between; font-size: var(--fs-sm); color: var(--c-steel); }
.legend { display: inline-flex; gap: var(--s-3); flex-wrap: wrap; }
.legend > span { display: inline-flex; align-items: center; gap: var(--s-1); }
.coretag { display: inline-flex; align-items: center; gap: var(--s-1); padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-steel); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
.coretag .ico { width: var(--fs-2xs); height: var(--fs-2xs); }
.addfield { width: 100%; }
@media (max-width: 1280px) { :host { --tp-panel-w: 400px; } }
@media (max-width: 1100px) { .tedit { grid-template-columns: minmax(0, 1fr); } }
~~~~

Create `client/src/app/admin/templates/template-page.html`:

~~~~html
<section class="screen tmpl" aria-labelledby="t-title">
  <nav aria-label="Breadcrumb">
    <p class="eyebrow"><a routerLink="/admin">Administration</a> › <a routerLink="/admin/templates">Templates</a> <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p>
  </nav>

  @if (failure(); as failure) {
    <div class="reg">
      <div class="regmsg">
        <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
        <div class="regmsg__body" role="alert">
          <h1 class="page-title" id="t-title" tabindex="-1" data-focus>{{ missing() ? 'This template doesn’t exist' : 'The template didn’t load' }}</h1>
          <p>{{ missing() ? 'It may have been discarded before it was ever published.' : failure }}</p>
          <div class="actions">
            @if (missing()) {
              <a class="btn btn--primary" routerLink="/admin/templates"><app-icon name="template" />Go to Templates</a>
            } @else {
              <button class="btn" type="button" (click)="reload()"><app-icon name="retry" />Try again</button>
            }
          </div>
        </div>
      </div>
    </div>
  } @else if (loaded() && editor(); as e) {
    <app-template-head [editor]="e" [view]="current()" (viewChange)="setView($event)" (rename)="renaming.set(true)" />

    <app-draft-notices [showProblems]="showProblems()" (reload)="reload()" />

    <div id="view" role="tabpanel" [attr.aria-labelledby]="'tab-' + current()">
      @switch (current()) {
        @case ('fields') {
          <div class="tedit">
            <div class="tstruct">
              <div class="tintro">
                <p>{{ editable() ? 'Sections and fields in the order the edit page shows them. Choose a field to change it.' : 'Version ' + e.template.currentVersion + ', as records made with it show it.' }}</p>
                @if (e.base && editable()) {
                  <span class="legend" aria-hidden="true">
                    <span><span class="addmark">New</span>in this draft</span>
                    <span><span class="edited">Changed</span></span>
                    <span><span class="coretag"><app-icon name="lock" />Core</span>every template has it</span>
                  </span>
                }
              </div>
              @for (s of store.model().sections; track s.key; let i = $index, isFirst = $first, isLast = $last) {
                <app-template-section
                  [section]="s"
                  [number]="number(i)"
                  [first]="isFirst"
                  [last]="isLast"
                  [base]="e.base"
                  [published]="e.publishedFields"
                  [gone]="goneIn(s.key)"
                  [editable]="editable()"
                  [selected]="selected()"
                  [dragging]="dragging()"
                  [problems]="store.problems()"
                  (move)="moveSection(s.key, $event)"
                  (rename)="renameSection(s.key, $event)"
                  (remove)="removeSection(s.key)"
                  (choose)="choose($event)"
                  (moveField)="moveField($event.id, $event.by)"
                  (grab)="grab($event.id, $event.event)"
                  (putBack)="putBack($event)"
                />
              }
              @if (editable()) {
                <button class="addfield" type="button" (click)="addSection()"><app-icon name="plus" />Add section</button>
              }
            </div>
            <aside class="tedit__side" aria-label="Field settings"></aside>
          </div>
        }
        @case ('preview') {
          <p class="muted">The preview arrives with the editor’s next part.</p>
        }
        @case ('records') {
          <p class="muted">The records arrive with the editor’s next part.</p>
        }
      }
    </div>

    <p class="sr-only" aria-live="polite">{{ announcement() }}</p>

    <app-draft-bar [starting]="starting()" (discard)="discarding.set(true)" (review)="review()" (showProblems)="problems()" (edit)="edit()" />

    @if (renaming()) {
      <app-details-dialog [template]="e.template" (saved)="store.retitle($event)" (closed)="renaming.set(false)" />
    }
    @if (discarding()) {
      <app-discard-dialog (discarded)="discarded()" (closed)="discarding.set(false)" />
    }
    <app-draft-leave-dialog />
  } @else {
    <p class="muted" role="status">Loading the template…</p>
  }
</section>
~~~~

Create `client/src/app/admin/templates/template-page.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, input, signal, untracked, viewChild, viewChildren } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import type { Schemas } from '../../api/types';
import { Icon } from '../../shared/icon';
import { isNotFound, loadFailure } from '../../shared/problems';
import { ToastService } from '../../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../../shared/unsaved-changes';
import { DetailsDialog } from './details-dialog';
import { DiscardDialog } from './discard-dialog';
import { DraftBar } from './draft-bar';
import { DraftLeaveDialog } from './draft-leave-dialog';
import { addSection, goneFields, moveField, moveSection, putBack, removeSection, renameSection } from './draft-model';
import { DraftNotices } from './draft-notices';
import { DraftStore } from './draft-store';
import { TemplateHead, type TemplateView } from './template-head';
import { TemplateSection } from './template-section';

type FieldDefinition = Schemas['FieldDefinitionResponse'];

/**
 * A template's page (`/admin/templates/{id}`, the admin screens spec 4.3 to 4.6 and the approved sample
 * template-editor.html): its head, and three views. Fields is the editor: the draft's sections and fields in the order
 * the edit page shows them, each moved by buttons or dragging; sections added, renamed and removed when empty; a field
 * the draft removed held in place until publishing, with Put back. The draft saves itself a moment after each change
 * (DraftStore); someone else's save in between is said, and nothing is overwritten. With no draft the page shows the
 * published version and Edit template starts one. Discard draft and Review and publish are on the save bar.
 */
@Component({
  selector: 'app-template-page',
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, Icon, RouterLink, TemplateHead, TemplateSection],
  providers: [DraftStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './template-page.html',
  styleUrl: './template-page.css',
  host: { '(window:beforeunload)': 'beforeUnload($event)', '(document:pointermove)': 'dragOver($event)', '(document:pointerup)': 'dragEnd()', '(document:pointercancel)': 'dragEnd()', '(window:blur)': 'dragEnd()' },
})
export class TemplatePage implements UnsavedWork {
  protected readonly store = inject(DraftStore);
  private readonly router = inject(Router);
  private readonly title = inject(Title);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly leave = viewChild(DraftLeaveDialog);
  private readonly sectionViews = viewChildren(TemplateSection);

  /** The template's id, from the route. */
  readonly id = input.required<string>();
  /** The view, from the query (`?view=preview`); Fields when none. */
  readonly view = input<string | undefined>();

  protected readonly current = computed<TemplateView>(() => (this.view() === 'preview' || this.view() === 'records' ? this.view() : 'fields') as TemplateView);
  protected readonly loaded = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly missing = signal(false);

  protected readonly selected = signal<string | null>(null);
  protected readonly renaming = signal(false);
  protected readonly discarding = signal(false);
  protected readonly starting = signal(false);
  protected readonly showProblems = signal(false);
  protected readonly announcement = signal('');
  protected readonly dragging = signal<string | null>(null);

  protected readonly editor = computed(() => this.store.editor());
  protected readonly editable = computed(() => this.store.editable());
  protected readonly gone = computed(() => goneFields(this.store.model(), this.editor()?.base ?? null));

  constructor() {
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
    effect(() => {
      const id = this.id();
      untracked(() => void this.load(id));
    });
    effect(() => {
      const name = this.editor()?.template.name;
      this.title.setTitle(name ? `${name} · Templates · VITALS` : 'Template · VITALS');
    });
  }

  private async load(id: string): Promise<void> {
    this.loaded.set(false);
    this.failure.set(null);
    this.missing.set(false);
    try {
      await this.store.load(id);
      this.loaded.set(true);
    } catch (error) {
      this.missing.set(isNotFound(error));
      this.failure.set(loadFailure(error));
    }
  }

  hasUnsavedChanges(): boolean {
    return this.store.unsaved();
  }

  /** Leaving saves what is waiting first; only changes that couldn't be saved ask. */
  async confirmLeave(): Promise<boolean> {
    await this.store.flush();
    return !this.store.unsaved() || (await this.leave()?.ask()) === true;
  }

  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.store.unsaved()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  protected setView(view: TemplateView): void {
    void this.router.navigate([], { queryParams: { view: view === 'fields' ? null : view }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  protected number(index: number): string {
    return String(index + 1).padStart(2, '0');
  }

  protected goneIn(sectionKey: string): FieldDefinition[] {
    return this.gone().filter((f) => f.section === sectionKey);
  }

  protected moveSection(key: string, by: -1 | 1): void {
    const model = moveSection(this.store.model(), key, by);
    this.store.change(model);
    const index = model.sections.findIndex((s) => s.key === key);
    const title = model.sections[index]?.title || 'untitled';
    this.announce(`Moved section ${title} to position ${index + 1} of ${model.sections.length}.`);
    this.refocus(`#sec-${key} [data-smv="${by}"]:not([disabled]), #sec-${key} [data-smv="${-by}"]`);
  }

  protected moveField(id: string, by: -1 | 1): void {
    const model = moveField(this.store.model(), id, by);
    this.store.change(model);
    const section = model.sections.find((s) => s.fields.some((f) => f.id === id))!;
    const index = section.fields.findIndex((f) => f.id === id);
    this.announce(`Moved ${section.fields[index]!.label || 'the field'} to position ${index + 1} of ${section.fields.length} in ${section.title || 'the untitled section'}.`);
    this.refocus(`[data-id="${id}"] [data-mv="${by}"]:not([disabled]), [data-id="${id}"] [data-mv="${-by}"]`);
  }

  protected renameSection(key: string, title: string): void {
    this.store.change(renameSection(this.store.model(), key, title));
  }

  protected removeSection(key: string): void {
    const model = this.store.model();
    const index = model.sections.findIndex((s) => s.key === key);
    const title = model.sections[index]?.title || 'The untitled section';
    const next = removeSection(model, key);
    this.store.change(next);
    this.toasts.show(`${title} removed.`);
    const neighbour = next.sections[Math.min(index, next.sections.length - 1)];
    if (neighbour) {
      this.refocus(`#sec-${neighbour.key} [data-rename]`);
    }
  }

  protected addSection(): void {
    const { model, key } = addSection(this.store.model());
    this.store.change(model);
    this.announce(`Section ${model.sections.length} added. Give it a title.`);
    afterNextRender(() => this.sectionView(key)?.toggleRename(true), { injector: this.injector });
  }

  private sectionView(key: string): TemplateSection | undefined {
    return this.sectionViews().find((view) => view.section().key === key);
  }

  protected putBack(field: FieldDefinition): void {
    this.store.change(putBack(this.store.model(), field));
    this.toasts.show(`${field.label} is back, as it was in v${this.editor()?.baseVersion}.`);
    this.refocus(`[data-id="f:${field.key}"] .frow__btn`);
  }

  protected choose(id: string): void {
    this.selected.set(id);
  }

  protected async edit(): Promise<void> {
    if (this.starting()) {
      return;
    }

    this.starting.set(true);
    try {
      await this.store.start();
      if (this.store.hasDraft()) {
        this.toasts.show('Draft started. It saves itself as you go; only Administrators see it.');
      }
    } finally {
      this.starting.set(false);
    }
  }

  /** Try again after a failed load, Reload the template when the draft went, or Reload the draft after a conflict. */
  protected async reload(): Promise<void> {
    if (this.failure() || this.store.state() === 'gone') {
      await this.load(this.id());
    } else {
      await this.store.reload();
    }

    this.focus('#t-title');
  }

  /** Review and publish: the draft saves first; with problems, the problems show instead. */
  protected async review(): Promise<void> {
    await this.store.flush();
    if (this.store.state() === 'conflict' || this.store.state() === 'gone') {
      this.focus('#conflict-n');
      return;
    }

    if (this.store.problems().length > 0) {
      this.problems();
      return;
    }

    void this.router.navigate(['/admin/templates', this.id(), 'publish']);
  }

  /** Shows the problems notice and takes the focus there. */
  protected problems(): void {
    this.showProblems.set(true);
    this.focus('#problems-n');
  }

  protected discarded(): void {
    this.discarding.set(false);
    this.store.forget();
    void this.router.navigate(['/admin/templates']);
  }

  /** Dragging a field by its left edge, within its section. */
  protected grab(id: string, event: PointerEvent): void {
    if (!this.editable()) {
      return;
    }

    event.preventDefault();
    this.dragging.set(id);
  }

  protected dragOver(event: PointerEvent): void {
    const id = this.dragging();
    if (!id) {
      return;
    }

    const row = document.elementFromPoint(event.clientX, event.clientY)?.closest<HTMLElement>('.frow');
    const over = row?.dataset['id'];
    if (!over || over === id) {
      return;
    }

    const model = this.store.model();
    const section = model.sections.find((s) => s.fields.some((f) => f.id === id));
    const to = section?.fields.findIndex((f) => f.id === over) ?? -1;
    if (!section || to < 0) {
      return;
    }

    const from = section.fields.findIndex((f) => f.id === id);
    this.store.change(moveField(model, id, to - from));
  }

  protected dragEnd(): void {
    const id = this.dragging();
    if (!id) {
      return;
    }

    this.dragging.set(null);
    const section = this.store.model().sections.find((s) => s.fields.some((f) => f.id === id));
    const index = section?.fields.findIndex((f) => f.id === id) ?? -1;
    if (section && index >= 0) {
      this.announce(`Moved ${section.fields[index]!.label || 'the field'} to position ${index + 1} of ${section.fields.length}.`);
    }
  }

  private announce(text: string): void {
    this.announcement.set(text);
  }

  private refocus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }

  private focus(selector: string): void {
    afterNextRender(
      () => {
        const target = this.host.nativeElement.querySelector<HTMLElement>(selector);
        target?.scrollIntoView?.({ block: 'center' });
        target?.focus({ preventScroll: true });
      },
      { injector: this.injector },
    );
  }
}
~~~~

Create `client/src/app/admin/templates/template-section.css`:

~~~~css
:host { display: block; background: var(--c-raised); border: var(--line) solid var(--c-hairline); border-radius: var(--r-2); box-shadow: var(--sh-1); min-width: 0; scroll-margin-top: calc(var(--topbar-h) + var(--s-4)); }
:host(.is-err) { border-color: var(--c-red); box-shadow: inset var(--line-3) 0 0 var(--c-red); }
:host(.is-new) { border: var(--line) dashed var(--c-go); }
.tsec__head { display: flex; align-items: center; gap: var(--s-2) var(--s-3); flex-wrap: wrap; padding: var(--s-2) var(--s-3) var(--s-2) var(--s-2); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); border-radius: var(--r-2) var(--r-2) 0 0; }
.tsec__mv { display: inline-flex; gap: var(--s-0); }
.tsec__mv .btn { border-color: var(--c-hairline-strong); }
.tsec__mv .btn:hover { border-color: var(--c-ink); }
.tsec__mv .btn[disabled] { opacity: 0.35; }
.tsec__title { display: flex; align-items: center; gap: var(--s-2); min-width: 0; flex: 1 1 auto; flex-wrap: wrap; }
.tsec__title .rsec__title { font-size: var(--fs-lg); }
.tsec__title .rsec__title:focus { outline: none; }
.tsec__title .input { max-width: 400px; height: var(--control-h-sm); font: 700 var(--fs-md)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.tsec__end { display: inline-flex; gap: var(--s-1); align-items: center; margin-left: auto; }
.tsec__end .btn--quiet { color: var(--c-steel); }
.tsec__end .btn--quiet:hover { color: var(--c-ink); background: var(--c-row-hover); }
.tsec__end .btn[aria-disabled='true'] { opacity: 0.55; cursor: not-allowed; }
.tsec__err { padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); background: var(--c-red-soft); }
.tsec__empty { padding: var(--s-4); font-size: var(--fs-sm); color: var(--c-steel); }
.tsec__add { padding: var(--s-2) var(--s-3) var(--s-3); }
.tsec__add .addfield { padding: var(--s-2); font-size: var(--fs-sm); border-radius: var(--r-1); }
.coretag { display: inline-flex; align-items: center; gap: var(--s-1); padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-steel); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
.coretag .ico { width: var(--fs-2xs); height: var(--fs-2xs); }
.flist > li { border-bottom: var(--line) solid var(--c-hairline); }
.flist > li:last-child { border-bottom: 0; }
@media (max-width: 760px) {
  .tsec__head { padding: var(--s-2); }
  .tsec__end .btn--quiet .btxt { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
  .tsec__end .btn--quiet { width: var(--control-h-sm); padding: 0; }
  .tsec__title { flex-basis: 100%; order: -1; }
}
@media (forced-colors: active) {
  :host(.is-err) { border-left: var(--line-3) solid CanvasText; }
}
~~~~

Create `client/src/app/admin/templates/template-section.ts`:

~~~~ts
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, type TemplateRef, afterNextRender, computed, inject, input, output, signal } from '@angular/core';
import type { PublishedField, Schemas, TemplateDefinition } from '../../api/types';
import { Icon } from '../../shared/icon';
import { ToastService } from '../../shared/toast.service';
import { type DraftSection, type PlacedProblem, isCoreSection, sectionMark } from './draft-model';
import { FieldRow } from './field-row';
import { GoneRow } from './gone-row';

type FieldDefinition = Schemas['FieldDefinitionResponse'];

/**
 * A section of the draft (the editor sample's): Move up and Move down, its number and title (renamed in place), core
 * or new or renamed, how many fields; Remove, only when it is empty and not a core section; then its fields, the ones
 * the draft removed still in place, hatched, with Put back; and Add field.
 */
@Component({
  selector: 'app-template-section',
  imports: [FieldRow, GoneRow, Icon, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let s = section();
    <div class="tsec__head">
      <span class="tsec__mv">
        <button class="btn btn--sm btn--icon" type="button" data-smv="-1" [attr.aria-label]="'Move section ' + name() + ' up'" [disabled]="first() || !editable()" (click)="move.emit(-1)"><app-icon name="up" size="xs" /></button>
        <button class="btn btn--sm btn--icon" type="button" data-smv="1" [attr.aria-label]="'Move section ' + name() + ' down'" [disabled]="last() || !editable()" (click)="move.emit(1)"><app-icon name="dn" size="xs" /></button>
      </span>
      <div class="tsec__title">
        <span class="rsec__no" aria-hidden="true">{{ number() }}</span>
        @if (renaming()) {
          <label class="sr-only" [for]="'st-' + s.key">Section title</label>
          <input class="input" [id]="'st-' + s.key" autocomplete="off" maxlength="100" [value]="s.title" (input)="rename.emit($any($event.target).value)" (keydown.enter)="done($event)" (keydown.escape)="done($event)" [attr.aria-invalid]="titleProblem() ? 'true' : null" [attr.aria-describedby]="titleProblem() ? 'se-' + s.key : null" />
          <h2 class="sr-only" [id]="'sh-' + s.key">{{ name() }}</h2>
        } @else {
          <h2 class="rsec__title" [id]="'sh-' + s.key" tabindex="-1">{{ name() }}</h2>
        }
        @if (core()) {
          <span class="coretag" title="Every template has this section. It can be renamed and moved, not removed."><app-icon name="lock" />Core</span>
        }
        @if (mark() === 'new') {
          <span class="addmark">New</span>
        } @else if (mark() === 'renamed') {
          <span class="edited">Renamed</span>
        }
        <span class="count" title="Fields">{{ s.fields.length }}</span>
      </div>
      @if (editable()) {
        <span class="tsec__end">
          <button class="btn btn--sm btn--quiet" type="button" data-rename [attr.aria-expanded]="renaming()" (click)="toggleRename()">
            <app-icon [name]="renaming() ? 'check' : 'edit'" size="xs" /><span class="btxt">{{ renaming() ? 'Done' : 'Rename' }}</span><span class="sr-only"> section {{ name() }}</span>
          </button>
          @if (!core()) {
            <button class="btn btn--sm btn--quiet" type="button" [attr.aria-disabled]="s.fields.length > 0 || gone().length > 0 ? 'true' : null" (click)="tryRemove()">
              <app-icon name="trash" size="xs" /><span class="btxt">Remove</span><span class="sr-only"> section {{ name() }}</span>
            </button>
          }
        </span>
      }
    </div>
    @if (titleProblem(); as problem) {
      <div class="tsec__err"><p class="ferror" [id]="'se-' + s.key"><app-icon name="alert" size="xs" /><span>{{ problem }}</span></p></div>
    }
    @if (s.fields.length > 0 || gone().length > 0) {
      <ol class="flist" [attr.aria-label]="'Fields in ' + name()">
        @for (f of s.fields; track f.id; let i = $index, isFirst = $first, isLast = $last) {
          <li [class.has-panel]="f.id === selected()">
            <app-field-row
              [field]="f"
              [sectionKey]="s.key"
              [base]="base()"
              [published]="published()"
              [first]="isFirst"
              [last]="isLast"
              [selected]="f.id === selected()"
              [editable]="editable()"
              [problems]="problemsOf(f.id)"
              [class.is-drag]="f.id === dragging()"
              (choose)="choose.emit(f.id)"
              (move)="moveField.emit({ id: f.id, by: $event })"
              (grab)="grab.emit({ id: f.id, event: $event })"
            />
            @if (f.id === selected() && panel(); as panel) {
              <ng-container *ngTemplateOutlet="panel" />
            }
          </li>
        }
        @for (g of gone(); track g.key) {
          <li><app-gone-row [field]="g" [editable]="editable()" (putBack)="putBack.emit(g)" /></li>
        }
      </ol>
    } @else {
      <p class="tsec__empty">No fields yet. Add one, or remove this section.</p>
    }
    @if (editable()) {
      <div class="tsec__add"><button class="addfield" type="button" (click)="addField.emit()"><app-icon name="plus" />Add field to {{ name() }}</button></div>
    }
  `,
  styleUrl: './template-section.css',
  host: { class: 'tsec', '[class.is-err]': '!!titleProblem()', '[class.is-new]': "mark() === 'new'", '[id]': "'sec-' + section().key", '[attr.aria-labelledby]': "'sh-' + section().key", role: 'region' },
})
export class TemplateSection {
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly section = input.required<DraftSection>();
  /** "01", "02"… */
  readonly number = input.required<string>();
  readonly first = input(false);
  readonly last = input(false);
  readonly base = input<TemplateDefinition | null>(null);
  readonly published = input<readonly PublishedField[]>([]);
  readonly gone = input<readonly FieldDefinition[]>([]);
  readonly editable = input(true);
  /** The field whose settings are open. */
  readonly selected = input<string | null>(null);
  readonly dragging = input<string | null>(null);
  /** On a narrow screen the chosen field's settings open under its row: what to show there. */
  readonly panel = input<TemplateRef<unknown> | null>(null);
  readonly problems = input<readonly PlacedProblem[]>([]);

  readonly move = output<-1 | 1>();
  readonly rename = output<string>();
  readonly remove = output();
  readonly addField = output();
  readonly choose = output<string>();
  readonly moveField = output<{ readonly id: string; readonly by: -1 | 1 }>();
  readonly grab = output<{ readonly id: string; readonly event: PointerEvent }>();
  readonly putBack = output<FieldDefinition>();

  protected readonly renaming = signal(false);
  protected readonly name = computed(() => this.section().title || 'Untitled section');
  protected readonly core = computed(() => isCoreSection(this.section().key));
  protected readonly mark = computed(() => sectionMark(this.section(), this.base()));
  protected readonly titleProblem = computed(() => this.problems().find((p) => p.section === this.section().key)?.message ?? null);

  protected problemsOf(id: string): PlacedProblem[] {
    return this.problems().filter((p) => p.field === id);
  }

  /** Opens the title for renaming (its text chosen), or closes it. */
  toggleRename(open = !this.renaming()): void {
    this.renaming.set(open);
    afterNextRender(
      () => {
        const element = this.host.nativeElement;
        if (open) {
          const box = element.querySelector<HTMLInputElement>(`#st-${this.section().key}`);
          box?.focus();
          box?.select();
        } else {
          element.querySelector<HTMLElement>('[data-rename]')?.focus();
        }
      },
      { injector: this.injector },
    );
  }

  protected done(event: Event): void {
    event.preventDefault();
    this.toggleRename(false);
  }

  protected tryRemove(): void {
    const count = this.section().fields.length;
    if (count > 0) {
      this.toasts.show(`Move or remove its ${count === 1 ? 'field' : `${count} fields`} first: a section is removed only when it’s empty.`);
      return;
    }

    if (this.gone().length > 0) {
      this.toasts.show('Its removed fields stay in it, with Put back, until you publish. Remove the section after publishing, or put them back and move them.');
      return;
    }

    this.remove.emit();
  }
}
~~~~

- [ ] **Step 4: Run them and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  984 passed (984)
All files pass linting.
                    | Initial total          | 535.08 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open Vended System (`/admin/templates/5eed0000-0000-7000-8000-000000000001`) and Edit template; move a field and a section, rename a section, remove a published field, open the changes list and Discard draft, in light and dark, wide and at 390 px, beside `template-editor.html` (#editing, #discard, #conflict). They should match in layout, words and states, apart from the field settings (Task 3) and Preview (Task 5); the differences the plans choose are Decision 157's (plan 3).

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/admin.routes.ts client/src/app/admin/templates/details-dialog.ts client/src/app/admin/templates/discard-dialog.ts client/src/app/admin/templates/draft-bar.ts client/src/app/admin/templates/draft-leave-dialog.ts client/src/app/admin/templates/draft-model.ts client/src/app/admin/templates/draft-notices.ts client/src/app/admin/templates/draft-store.ts client/src/app/admin/templates/field-kinds.ts client/src/app/admin/templates/field-row.ts client/src/app/admin/templates/gone-row.ts client/src/app/admin/templates/rev-pair.ts client/src/app/admin/templates/template-head.ts client/src/app/admin/templates/template-page.css client/src/app/admin/templates/template-page.html client/src/app/admin/templates/template-page.ts client/src/app/admin/templates/template-section.css client/src/app/admin/templates/template-section.ts
git add client/src/app/admin/templates/draft-model.spec.ts client/src/app/admin/templates/draft-store.spec.ts client/src/app/admin/templates/template-page.spec.ts client/src/app/admin/templates/testing.ts
git commit -q -F - <<'EOF'
feat(client): the template editor: the draft saved as you go, sections and fields, Discard draft

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: A field's settings, and Add field

Decision 148. Choosing a field opens its settings panel: label, key, type, section, help, Required and Pinned, the core-field lock and the fixed key and type; Remove field. Add field and Choose another type use the type tiles.

**Files:**
- Create: `client/src/app/admin/templates/field-dialog.css`, `client/src/app/admin/templates/field-dialog.html`, `client/src/app/admin/templates/field-dialog.ts`, `client/src/app/admin/templates/field-panel.css`, `client/src/app/admin/templates/field-panel.html`, `client/src/app/admin/templates/field-panel.ts`, `client/src/app/admin/templates/no-field-panel.ts`
- Modify: `client/src/app/admin/templates/draft-model.ts`, `client/src/app/admin/templates/template-page.css`, `client/src/app/admin/templates/template-page.html`, `client/src/app/admin/templates/template-page.ts`
- Test: `client/src/app/admin/templates/template-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/admin/templates/template-page.spec.ts`, replace:

~~~~ts
  });
});
~~~~

with:

~~~~ts
  });

  describe('a field’s settings', () => {
    async function chosen(key: string, editor?: TemplateEditor) {
      const rendered = await render(editor);
      rendered.page.querySelector<HTMLButtonElement>(`[data-id="${key}"] .frow__btn`)!.click();
      await settle(rendered.fixture);
      return { ...rendered, panel: rendered.page.querySelector<HTMLElement>('app-field-panel')! };
    }

    function type(panel: HTMLElement, selector: string, value: string): void {
      const box = panel.querySelector<HTMLInputElement | HTMLTextAreaElement>(selector)!;
      box.value = value;
      box.dispatchEvent(new Event('input'));
    }

    it('opens a published field’s settings with its key and type fixed', async () => {
      const { page, panel } = await chosen('f:escalationNotes');

      expect(words(panel.querySelector('.plate__strip'))).toBe('Field settings Vendor · 2 of 3');
      expect(words(panel.querySelector('.fpanel__head'))).toBe('TXT Escalation path Text · in Vendor');
      expect(document.activeElement?.id).toBe('fp-title');
      expect(words(panel.querySelector('#p-label-was'))).toBe('Was “Escalation notes” in v3. Records show the new label once they take the update.');
      expect(words(panel.querySelector('.pair'))).toBe('Key escalationNotes Type TXT Text');
      expect(words(panel.querySelector('.keylock'))).toBe('Both fixed since version 1 published this field: records store their values under the key. To change the type, remove the field and add a new one.');
      expect(words(panel.querySelector('.fpanel__foot'))).toBe('Records keep its values as fields of their own. Remove field');
      expect(page.querySelector('[data-id="f:escalationNotes"]')!.classList.contains('is-sel')).toBe(true);
    });

    it('says why a core field stays, and keeps its section', async () => {
      const { panel } = await chosen('f:environments');

      expect(words(panel.querySelector('.coreline'))).toBe(
        'A core field. Every template has it, so search, the on-call summary and the dashboard can rely on it. You can relabel it and change its help and which columns its servers show; it can’t be removed, retyped or moved out of Environments.',
      );
      expect(panel.querySelector('#p-section')).toBeNull();
      expect(words(panel.querySelector('.fpanel__foot'))).toBe('Core fields can’t be removed.');
    });

    it('keeps a core field’s key when it is relabelled, even before anything is published', async () => {
      const { fixture, panel } = await chosen('f:longDescription', { ...editorOf(), publishedFields: [] });
      type(panel, '#p-label', 'Overview text');
      await settle(fixture);

      const body = await saves(fixture);
      expect(body.fields.find((f) => f.section === 'overview')).toMatchObject({ key: 'longDescription', label: 'Overview text' });
    });

    it('won’t review while a new field has a key another field has, or a published version had', async () => {
      const { fixture, page, panel } = await chosen('f:escalationContacts');
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
      type(panel, '#p-key', 'licenseNotes');
      await settle(fixture);
      await saves(fixture);

      page.querySelector<HTMLButtonElement>('app-draft-bar .btn--primary')!.click();
      await settle(fixture);
      expect(navigate).not.toHaveBeenCalled();
      expect(show).toHaveBeenCalledWith('Escalation contacts’s key is taken. Choose another before publishing.');
      expect(document.activeElement?.id).toBe('p-key');
    });

    it('lets a new field’s key follow its label until it is typed, and saves the change', async () => {
      const { fixture, page, panel } = await chosen('f:escalationContacts');
      expect(words(panel.querySelector('.affix__end'))).toBe('From the label');

      type(panel, '#p-label', 'Account team');
      await settle(fixture);
      expect(panel.querySelector<HTMLInputElement>('#p-key')!.value).toBe('accountTeam');
      expect(words(page.querySelector('[data-id="f:escalationContacts"] .frow__label'))).toBe('Account team');

      type(panel, '#p-key', 'vendorName');
      await settle(fixture);
      expect(words(panel.querySelector('.affix__end'))).toBe('Edited');
      expect(words(panel.querySelector('#p-key-err'))).toBe('Another field has this key, or a published version had it. Choose another.');
      panel.querySelector<HTMLButtonElement>('#p-key-h .linkbtn')!.click();
      await settle(fixture);
      expect(panel.querySelector<HTMLInputElement>('#p-key')!.value).toBe('accountTeam');

      type(panel, '#p-help', 'Who to call at the vendor.');
      panel.querySelector<HTMLInputElement>('#p-req')!.click();
      await settle(fixture);
      const body = await saves(fixture);
      expect(body.fields.find((f) => f.key === 'accountTeam')).toMatchObject({ label: 'Account team', help: 'Who to call at the vendor.', required: true });
    });

    it('moves a field to another section and shows the draft’s problems on its inputs', async () => {
      const problems = [{ path: 'fields[4].label', message: 'Enter a label.' }];
      const { fixture, page, panel } = await chosen('f:escalationNotes', editorOf({ problems }));
      expect(words(panel.querySelector('#p-label-err'))).toBe('Enter a label.');
      expect(panel.querySelector('#p-label')!.getAttribute('aria-invalid')).toBe('true');

      const select = panel.querySelector<HTMLSelectElement>('#p-section')!;
      select.value = 'license';
      select.dispatchEvent(new Event('change'));
      await settle(fixture);

      expect(rows(page, 'license').map((r) => r.split(' ,')[0])).toEqual(['License count Number', 'Escalation path Text']);
      expect(show).toHaveBeenCalledWith('Escalation path moved to the end of License and contract.');
      await saves(fixture);
    });

    it('removes a published field into a hatched row, and a new one altogether', async () => {
      const { fixture, page, panel } = await chosen('f:vendorName');
      panel.querySelector<HTMLButtonElement>('.fpanel__foot .btn--danger')!.click();
      await settle(fixture);

      expect(show).toHaveBeenCalledWith('Vendor name will be removed when you publish. Records keep their values.');
      expect(words(page.querySelector('#sec-vendor app-gone-row .gone__label'))).toBe('Vendor name');
      expect(page.querySelector('[data-id="f:escalationNotes"]')!.classList.contains('is-sel')).toBe(true);

      page.querySelector<HTMLButtonElement>('[data-id="f:escalationContacts"] .frow__btn')!.click();
      await settle(fixture);
      page.querySelector<HTMLButtonElement>('app-field-panel .fpanel__foot .btn--danger')!.click();
      await settle(fixture);
      expect(show).toHaveBeenCalledWith('Escalation contacts removed.');
      expect(page.querySelectorAll('#sec-vendor app-gone-row')).toHaveLength(1);
      await saves(fixture);
    });
  });

  describe('Add field', () => {
    it('adds a field of a chosen type to a section, its key from its label', async () => {
      const { fixture, page } = await render();
      page.querySelector<HTMLButtonElement>('#sec-vendor .addfield')!.click();
      await settle(fixture);
      const dialog = page.querySelector('app-field-dialog dialog')!;
      expect(words(dialog.querySelector('h2'))).toBe('Add field to Vendor');
      expect(words(dialog.querySelector('#af-lede'))).toBe('The field goes into the draft. Records get it when you publish version 4 and each record’s editor accepts the update.');
      expect([...dialog.querySelectorAll('.type__name')].map((t) => words(t))).toEqual([
        'Text', 'Rich text', 'Number', 'Date', 'Checkbox', 'Link', 'IP address', 'Host name', 'Contact', 'Server', 'Secret', 'Certificate', 'Attachment', 'List', 'Table', 'Link to a system', 'External reference',
      ]);

      [...dialog.querySelectorAll<HTMLButtonElement>('.type')].find((b) => words(b.querySelector('.type__name')) === 'List')!.click();
      await settle(fixture);
      dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
      await settle(fixture);
      expect(words(dialog.querySelector('#af-label-err'))).toBe('Enter a label.');

      const label = dialog.querySelector<HTMLInputElement>('#af-label')!;
      label.value = 'Account team';
      label.dispatchEvent(new Event('input'));
      await settle(fixture);
      expect(dialog.querySelector<HTMLInputElement>('#af-key')!.value).toBe('accountTeam');
      const key = dialog.querySelector<HTMLInputElement>('#af-key')!;
      key.value = 'licenseNotes';
      key.dispatchEvent(new Event('input'));
      await settle(fixture);
      expect(words(dialog.querySelector('#af-key-err'))).toBe('Another field has this key, or a published version had it. Choose another.');
      key.value = 'accountTeam';
      key.dispatchEvent(new Event('input'));
      dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
      await settle(fixture);
      expect(words(dialog.querySelector('#af-item-err'))).toBe('Choose the type of item this list holds.');
      const item = dialog.querySelector<HTMLSelectElement>('#af-item')!;
      item.value = 'contact';
      item.dispatchEvent(new Event('change'));
      dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
      await settle(fixture);

      expect(show).toHaveBeenCalledWith('Account team added to Vendor.');
      expect(rows(page, 'vendor').at(-1)).toBe('Account team List of contacts , key accountTeam New');
      expect(words(page.querySelector('app-field-panel h2'))).toBe('Account team');
      const body = await saves(fixture);
      expect(body.fields.find((f) => f.key === 'accountTeam')).toMatchObject({ section: 'vendor', type: 'list', settings: { itemType: 'contact' } });
    });

    it('adds a table with its columns, and changes a new field’s type', async () => {
      const { fixture, page } = await render();
      page.querySelector<HTMLButtonElement>('#sec-license .addfield')!.click();
      await settle(fixture);
      const dialog = page.querySelector('app-field-dialog dialog')!;
      [...dialog.querySelectorAll<HTMLButtonElement>('.type')].find((b) => words(b.querySelector('.type__name')) === 'Table')!.click();
      await settle(fixture);
      const label = dialog.querySelector<HTMLInputElement>('#af-label')!;
      label.value = 'License entitlements';
      label.dispatchEvent(new Event('input'));
      const column = dialog.querySelector<HTMLInputElement>('.cols input')!;
      column.value = 'Module';
      column.dispatchEvent(new Event('input'));
      dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
      await settle(fixture);
      const body = await saves(fixture);
      expect(body.fields.find((f) => f.key === 'licenseEntitlements')).toMatchObject({ type: 'table', settings: { columns: [{ key: 'module', label: 'Module', type: 'text' }] } });

      page.querySelector<HTMLButtonElement>('app-field-panel #p-type-l + .fixed + .help .linkbtn')!.click();
      await settle(fixture);
      const retype = page.querySelector('app-field-dialog dialog')!;
      expect(words(retype.querySelector('h2'))).toBe('Choose another type for License entitlements');
      [...retype.querySelectorAll<HTMLButtonElement>('.type')].find((b) => words(b.querySelector('.type__name')) === 'List')!.click();
      await settle(fixture);

      expect(show).toHaveBeenCalledWith('License entitlements is now a list.');
      expect(rows(page, 'license').at(-1)).toBe('License entitlements List of contacts , key licenseEntitlements New');
      await saves(fixture);
    });
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests |\[ERROR\] TS[0-9]+" | sed -E "s/ \[plugin.*//" | sort -u | head -4)
~~~~

Expected:

~~~~text
      Tests  9 failed | 984 passed (993)
~~~~

- [ ] **Step 3: The panel and the dialog**

In `client/src/app/admin/templates/draft-model.ts`, replace:

~~~~ts
  return published.find((p) => p.key === key) ?? null;
~~~~

with:

~~~~ts
  return published.find((p) => p.key === key) ?? null;
}

/**
 * The published field a draft's field is, if it is one: its key and type are then fixed. A field the draft added is
 * never one, whatever key it is given (its editor id isn't the key's).
 */
export function fixedField(field: DraftField, published: readonly PublishedField[]): PublishedField | null {
  return field.id === `f:${field.key}` ? publishedField(published, field.key) : null;
~~~~

Create `client/src/app/admin/templates/field-dialog.css`:

~~~~css
.keyfield .affix .input { font-family: var(--f-mono); font-size: var(--fs-mono); }
.keyfield .affix__end { gap: var(--s-1); font-size: var(--fs-xs); }
.keyfield .affix__end .ico { color: var(--c-go); }
.chosen-type p { color: var(--c-steel); }
@media (max-width: 760px) { .types { grid-template-columns: minmax(0, 1fr); } }
~~~~

Create `client/src/app/admin/templates/field-dialog.html`:

~~~~html
<dialog class="modal modal--lg" #dialog aria-labelledby="af-title" (close)="closed.emit()">
  <form novalidate (submit)="add($event)">
    <div class="modal__head">
      <h2 id="af-title">{{ title() }}</h2>
      <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
    </div>
    <div class="modal__body">
      @if (chosen(); as kind) {
        <div class="chosen-type">
          <span class="type__code" aria-hidden="true">{{ kind.code }}</span>
          <p><strong>{{ kind.name }}</strong> · {{ kind.description }}</p>
        </div>
        <div class="fgrid">
          <div class="field">
            <label class="flabel" for="af-label">Label <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
            <input class="input" id="af-label" autocomplete="off" maxlength="200" [value]="label()" (input)="label.set($any($event.target).value)" [attr.aria-invalid]="tried() && !label().trim() ? 'true' : null" [attr.aria-describedby]="tried() && !label().trim() ? 'af-label-err' : null" />
            @if (tried() && !label().trim()) {
              <p class="ferror" id="af-label-err"><app-icon name="alert" size="xs" /><span>Enter a label.</span></p>
            }
          </div>
          <div class="field keyfield">
            <label class="flabel" for="af-key">Key</label>
            <span class="affix">
              <input class="input" id="af-key" spellcheck="false" autocomplete="off" maxlength="64" [attr.aria-describedby]="keyTaken() ? 'af-key-err af-key-h' : 'af-key-h'" [attr.aria-invalid]="keyTaken() ? 'true' : null" [value]="shownKey()" (input)="typedKey($event)" />
              <span class="affix__end">
                @if (keyTyped()) {
                  Edited
                } @else {
                  <app-icon name="check" size="xs" />From the label
                }
              </span>
            </span>
            @if (keyTaken()) {
              <p class="ferror" id="af-key-err"><app-icon name="alert" size="xs" /><span>Another field has this key, or a published version had it. Choose another.</span></p>
            }
            <p class="help" id="af-key-h">Fixed once version {{ next() }} is published.</p>
          </div>
          <div class="field">
            <label class="flabel" for="af-section">Section</label>
            <span class="select select--block">
              <select id="af-section" (change)="into.set($any($event.target).value)">
                @for (s of model().sections; track s.key) {
                  <option [value]="s.key" [selected]="s.key === into()">{{ s.title || 'Untitled section' }}</option>
                }
              </select>
              <app-icon name="down" size="xs" />
            </span>
          </div>
          @if (kind.key === 'list') {
            <div class="field">
              <label class="flabel" for="af-item">Each item is <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
              <span class="select select--block">
                <select id="af-item" (change)="item.set($any($event.target).value)" [attr.aria-invalid]="tried() && !item() ? 'true' : null" [attr.aria-describedby]="tried() && !item() ? 'af-item-err' : null">
                  <option value="">Choose a type</option>
                  @for (k of itemKinds; track k.key) {
                    <option [value]="k.key" [selected]="k.key === item()">{{ k.name }}</option>
                  }
                </select>
                <app-icon name="down" size="xs" />
              </span>
              @if (tried() && !item()) {
                <p class="ferror" id="af-item-err"><app-icon name="alert" size="xs" /><span>Choose the type of item this list holds.</span></p>
              }
            </div>
          } @else {
            <div></div>
          }
          @if (kind.key === 'table') {
            <fieldset class="field span-2">
              <legend class="flabel">Columns</legend>
              <ol class="cols">
                @for (c of columns(); track $index; let i = $index) {
                  <li>
                    <input class="input" autocomplete="off" [attr.aria-label]="'Column ' + (i + 1) + ', label'" [value]="c.label" (input)="setColumn(i, { label: $any($event.target).value })" />
                    <span class="select select--block">
                      <select [attr.aria-label]="'Column ' + (i + 1) + ', type'" (change)="setColumn(i, { type: $any($event.target).value })">
                        @for (k of columnKinds; track k.key) {
                          <option [value]="k.key" [selected]="k.key === c.type">{{ k.name }}</option>
                        }
                      </select>
                      <app-icon name="down" size="xs" />
                    </span>
                    <button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="'Remove column ' + (i + 1)" (click)="removeColumn(i)"><app-icon name="x" /></button>
                  </li>
                }
              </ol>
              <div><button class="btn btn--sm" type="button" (click)="addColumn()"><app-icon name="plus" size="xs" />Add column</button></div>
            </fieldset>
          }
          <div class="field span-2">
            <label class="flabel" for="af-help">Help text <small>Optional</small></label>
            <input class="input" id="af-help" autocomplete="off" aria-describedby="af-help-h" [value]="help()" (input)="help.set($any($event.target).value)" />
            <p class="help" id="af-help-h">Shown under the field on the edit page. Required, pinned and the type’s other settings are in the field’s settings once it’s added.</p>
          </div>
        </div>
      } @else {
        <p class="help" id="af-lede">
          {{ retyping() ? 'It isn’t published yet, so its type can still change. Its label, key and help stay.' : 'The field goes into the draft. Records get it when you publish version ' + next() + ' and each record’s editor accepts the update.' }}
        </p>
        <div class="types">
          @for (k of kinds; track k.key) {
            <button class="type" type="button" (click)="choose(k.key)">
              <span class="type__code" aria-hidden="true">{{ k.code }}</span>
              <span><span class="type__name">{{ k.name }}</span><span class="type__desc">{{ k.description }}</span></span>
            </button>
          }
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
~~~~

Create `client/src/app/admin/templates/field-dialog.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, type ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { PublishedField } from '../../api/types';
import { keyFor } from '../../records/edit/new-field';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { type DraftField, type DraftModel, type Settings, keysBut, newFieldId } from './draft-model';
import { COLUMN_KINDS, FIELD_KINDS, ITEM_KINDS, kindOf } from './field-kinds';

/** What the dialog adds: the field, and the section it goes into. */
export interface AddedField {
  readonly field: DraftField;
  readonly section: string;
}

/**
 * Add field (the admin screens spec 4.3, with the type tiles of "Add field to this record"): first the type, then its
 * label, its key (from the label until typed), its section, what a list holds or a table's columns, and its help.
 * Required, pinned and the type's other settings are in the field's settings once it's added. "Choose another type"
 * opens the tiles for a field not yet published: choosing one changes its type at once.
 */
@Component({
  selector: 'app-field-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './field-dialog.html',
  styleUrl: './field-dialog.css',
})
export class FieldDialog {
  private readonly lookups = inject(LookupsService);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  readonly model = input.required<DraftModel>();
  /** The section whose "Add field" opened it. */
  readonly section = input.required<string>();
  readonly published = input<readonly PublishedField[]>([]);
  /** The version the draft becomes. */
  readonly next = input.required<number>();
  /** The field whose type changes ("Choose another type"), or null to add one. */
  readonly retyping = input<DraftField | null>(null);

  readonly added = output<AddedField>();
  readonly retyped = output<{ readonly type: string; readonly settings: Settings | null }>();
  readonly closed = output();

  protected readonly kinds = FIELD_KINDS;
  protected readonly itemKinds = ITEM_KINDS;
  protected readonly columnKinds = COLUMN_KINDS;

  protected readonly type = signal('');
  protected readonly label = signal('');
  protected readonly key = signal('');
  protected readonly keyTyped = signal(false);
  protected readonly into = signal('');
  protected readonly item = signal('');
  protected readonly help = signal('');
  protected readonly columns = signal<{ label: string; type: string }[]>([]);
  protected readonly tried = signal(false);

  protected readonly chosen = computed(() => (this.type() ? kindOf(this.type()) : null));
  protected readonly title = computed(() => {
    const retyping = this.retyping();
    if (retyping) {
      return `Choose another type for ${retyping.label || 'the new field'}`;
    }

    return `Add field to ${this.model().sections.find((s) => s.key === this.into())?.title || 'the untitled section'}`;
  });

  /** The key the label gives, unique among the draft's keys and every published one. */
  protected readonly labelKey = computed(() => (this.label().trim() ? keyFor(this.label(), keysBut(this.model(), null, this.published())) : ''));
  protected readonly shownKey = computed(() => (this.keyTyped() ? this.key() : this.labelKey()));
  /** A typed key another field has, or a published version had. */
  protected readonly keyTaken = computed(() => this.keyTyped() && !!this.key() && keysBut(this.model(), null, this.published()).has(this.key()));

  constructor() {
    afterNextRender(() => {
      this.into.set(this.section());
      this.dialog().nativeElement.showModal();
      this.focus('.type');
    });
  }

  protected choose(type: string): void {
    if (this.retyping()) {
      this.columns.set(type === 'table' ? [{ label: 'Name', type: 'text' }] : []);
      this.retyped.emit({ type, settings: this.settingsFor(type) });
      this.dialog().nativeElement.close();
      return;
    }

    this.type.set(type);
    this.columns.set(type === 'table' ? [{ label: '', type: 'text' }] : []);
    this.focus('#af-label');
  }

  protected back(): void {
    this.type.set('');
    this.tried.set(false);
    this.focus('.type');
  }

  protected typedKey(event: Event): void {
    this.key.set((event.target as HTMLInputElement).value.trim());
    this.keyTyped.set(true);
  }

  protected setColumn(index: number, change: Partial<{ label: string; type: string }>): void {
    this.columns.update((columns) => columns.map((c, i) => (i === index ? { ...c, ...change } : c)));
  }

  protected addColumn(): void {
    this.columns.update((columns) => [...columns, { label: '', type: 'text' }]);
    this.focus('.cols li:last-child input');
  }

  protected removeColumn(index: number): void {
    this.columns.update((columns) => columns.filter((_, i) => i !== index));
  }

  protected add(event: Event): void {
    event.preventDefault();
    const type = this.type();
    if (!type) {
      return;
    }

    this.tried.set(true);
    if (!this.label().trim()) {
      this.focus('#af-label');
      return;
    }

    if (this.keyTaken()) {
      this.focus('#af-key');
      return;
    }

    if (type === 'list' && !this.item()) {
      this.focus('#af-item');
      return;
    }

    this.added.emit({
      section: this.into(),
      field: {
        id: newFieldId(),
        key: this.shownKey() || this.labelKey(),
        label: this.label().trim(),
        type,
        settings: this.settingsFor(type),
        help: this.help().trim(),
        required: false,
        pinned: false,
      },
    });
    this.dialog().nativeElement.close();
  }

  /** A new field's settings: a list's item type, a table's columns (keys from their labels), the link types on offer. */
  private settingsFor(type: string): Settings | null {
    switch (type) {
      case 'list':
        return { itemType: this.item() || 'contact' };
      case 'table': {
        const taken = new Set<string>(['id']);
        const columns = this.columns()
          .filter((c) => c.label.trim())
          .map((c) => {
            const key = keyFor(c.label, taken, 'column');
            taken.add(key);
            return { key, label: c.label.trim(), type: c.type };
          });
        return { columns };
      }
      case 'recordLink': {
        const codes = this.lookups.values('LinkType').filter((t) => t.isActive).map((t) => t.code);
        return codes.length > 0 ? { linkTypes: codes } : null;
      }
      default:
        return null;
    }
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  private focus(selector: string): void {
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
~~~~

Create `client/src/app/admin/templates/field-panel.css`:

~~~~css
:host { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); max-height: calc(100vh - var(--topbar-h) - var(--s-7) - var(--control-h-lg) - var(--s-6)); display: flex; flex-direction: column; min-width: 0; overflow: hidden; background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); }
.fpanel__head { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-1) var(--s-3); align-items: center; padding: var(--s-3) var(--s-4); border-bottom: var(--line-2) solid var(--c-plate-edge); }
.fpanel__code { display: grid; place-items: center; width: var(--spine-w); height: var(--spine-w-sm); background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1); font: 700 var(--fs-lg)/1 var(--f-label); letter-spacing: var(--tracking-label); }
.fpanel__title { min-width: 0; }
.fpanel__title h2 { font: 700 var(--fs-xl)/1.1 var(--f-label); letter-spacing: 0.005em; overflow-wrap: anywhere; }
.fpanel__title h2:focus { outline: none; }
.fpanel__title p { font-size: var(--fs-xs); color: var(--c-steel); }
.fpanel__close { display: none; }
.fpanel__body { padding: var(--s-4); display: flex; flex-direction: column; gap: var(--s-5); overflow-y: auto; min-height: 0; }
.fpanel__grp { display: flex; flex-direction: column; gap: var(--s-4); }
.fpanel__k { display: flex; align-items: center; gap: var(--s-2); font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.fpanel__foot { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2) var(--s-3); flex-wrap: wrap; padding: var(--s-2) var(--s-4); border-top: var(--line) solid var(--c-hairline); background: var(--c-panel); font-size: var(--fs-xs); color: var(--c-steel); }
.field { gap: var(--s-1); }
.help { font-size: var(--fs-xs); }
.textarea { min-height: calc(var(--control-h) * 1.8); }
.pair { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-3); }
.checks { display: flex; flex-direction: column; gap: var(--s-2); }
.check small { font-size: var(--fs-xs); }
.fixed { display: flex; align-items: center; gap: var(--s-2); min-height: var(--control-h); padding: 0 var(--s-3); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font: 400 var(--fs-mono)/1 var(--f-mono); }
.fixed .ico { color: var(--c-steel); }
.fixed--type { gap: var(--s-2); font-family: var(--f-body); font-size: var(--fs-md); }
.fixed small { margin-left: auto; font: 400 var(--fs-xs)/1.2 var(--f-body); color: var(--c-steel); }
.tcode { display: inline-flex; align-items: center; padding: 0 var(--s-1); border-radius: var(--r-1); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-label); }
.keyfield .affix .input { font-family: var(--f-mono); font-size: var(--fs-mono); }
.keyfield .affix__end { gap: var(--s-1); font-size: var(--fs-xs); }
.keyfield .affix__end .ico { color: var(--c-go); }
.keylock { display: flex; align-items: flex-start; gap: var(--s-1); font-size: var(--fs-xs); color: var(--c-steel); }
.coreline { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-3); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
.coreline b { color: var(--c-ink); font-weight: 600; }
@media (max-width: 1100px) {
  :host { position: static; max-height: none; overflow: visible; border-radius: 0; box-shadow: none; border-width: var(--line-2) 0; }
  .fpanel__body { overflow: visible; }
  .fpanel__close { display: inline-flex; }
}
@media (max-width: 760px) { .fpanel__head, .fpanel__body { padding: var(--s-3); } }
@media (forced-colors: active) { .fpanel__code, .tcode { border: var(--line) solid; } }
~~~~

Create `client/src/app/admin/templates/field-panel.html`:

~~~~html
@let f = field();
<div class="plate__strip" aria-hidden="true"><span>Field settings</span><span>{{ position() }}</span></div>
<div class="fpanel__head">
  <span class="fpanel__code" aria-hidden="true">{{ kind().code }}</span>
  <div class="fpanel__title">
    <h2 id="fp-title" tabindex="-1">{{ f.label || 'No label yet' }}</h2>
    <p>{{ subtitle() }}</p>
  </div>
  <button class="btn btn--sm btn--icon btn--quiet fpanel__close" type="button" [attr.aria-label]="'Close the settings of ' + (f.label || 'the new field')" (click)="dismiss.emit()"><app-icon name="x" /></button>
</div>
<div class="fpanel__body">
  @if (core()) {
    <div class="coreline">
      <app-icon name="lock" />
      <span><b>A core field.</b> Every template has it, so search, the on-call summary and the dashboard can rely on it. You can relabel it and change its help{{ f.settings?.['itemType'] === 'server' ? ' and which columns its servers show' : '' }}; it can’t be removed, retyped or moved out of {{ section().title || 'its section' }}.</span>
    </div>
  }
  <div class="fpanel__grp" role="group" aria-labelledby="fpk-f">
    <h3 class="fpanel__k" id="fpk-f">Field</h3>
    <div class="field">
      <label class="flabel" for="p-label">Label <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
      <input class="input" id="p-label" autocomplete="off" maxlength="200" [value]="f.label" (input)="label($event)" [attr.aria-invalid]="problem('label') ? 'true' : null" [attr.aria-describedby]="(problem('label') ? 'p-label-err ' : '') + (was() ? 'p-label-was' : '') || null" />
      @if (problem('label'); as p) {
        <p class="ferror" id="p-label-err"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
      }
      @if (was(); as was) {
        <p class="help" id="p-label-was">Was “{{ was }}” in v{{ next() - 1 }}. Records show the new label once they take the update.</p>
      }
    </div>
    @if (fixed() || core()) {
      <div class="pair">
        <div class="field"><span class="flabel" id="p-key-l">Key</span><span class="fixed" role="group" aria-labelledby="p-key-l"><app-icon name="lock" size="xs" />{{ f.key }}</span></div>
        <div class="field"><span class="flabel" id="p-type-l">Type</span><span class="fixed fixed--type" role="group" aria-labelledby="p-type-l"><span class="tcode">{{ kind().code }}</span>{{ kind().name }}</span></div>
      </div>
      <p class="keylock">
        <app-icon name="lock" size="xs" />
        <span>{{ core() ? 'Core fields keep their key and type.' : 'Both fixed since version ' + fixed()!.since + ' published this field: records store their values under the key. To change the type, remove the field and add a new one.' }}</span>
      </p>
    } @else {
      <div class="field keyfield">
        <label class="flabel" for="p-key">Key</label>
        <span class="affix">
          <input class="input" id="p-key" spellcheck="false" autocomplete="off" maxlength="64" [value]="f.key" (input)="key($event)" [attr.aria-invalid]="keyProblem() ? 'true' : null" [attr.aria-describedby]="(keyProblem() ? 'p-key-err ' : '') + 'p-key-h'" />
          <span class="affix__end">
            @if (follows()) {
              <app-icon name="check" size="xs" />From the label
            } @else {
              Edited
            }
          </span>
        </span>
        @if (keyProblem(); as p) {
          <p class="ferror" id="p-key-err"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
        }
        <p class="help" id="p-key-h">
          @if (follows()) {
            Follows the label as you type.
          } @else {
            <button class="linkbtn" type="button" (click)="fromLabel()">Take it from the label again</button>.
          }
          It’s fixed once version {{ next() }} is published, because records store their values under it.
        </p>
      </div>
      <div class="field">
        <span class="flabel" id="p-type-l">Type</span>
        <span class="fixed fixed--type" role="group" aria-labelledby="p-type-l"><span class="tcode">{{ kind().code }}</span>{{ kind().name }}</span>
        <p class="help"><button class="linkbtn" type="button" (click)="retype.emit()">Choose another type</button>. Once published, the type is fixed.</p>
      </div>
    }
    <div class="field">
      @if (core()) {
        <span class="flabel" id="p-section-l">Section</span>
        <span class="fixed" role="group" aria-labelledby="p-section-l"><app-icon name="lock" size="xs" />{{ section().title }}<small>Core</small></span>
        <p class="help">Core fields stay in their section.</p>
      } @else {
        <label class="flabel" for="p-section">Section</label>
        <span class="select select--block">
          <select id="p-section" aria-describedby="p-section-h" (change)="moveToSection($event)" [attr.aria-invalid]="problem('section') ? 'true' : null">
            @for (s of sections(); track s.key) {
              <option [value]="s.key" [selected]="s.key === section().key">{{ s.title || 'Untitled section' }}</option>
            }
          </select>
          <app-icon name="down" size="xs" />
        </span>
        @if (problem('section'); as p) {
          <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
        }
        <p class="help" id="p-section-h">Moves it to the end of that section.</p>
      }
    </div>
    <div class="field">
      <label class="flabel" for="p-help">Help text <small>Optional</small></label>
      <textarea class="textarea" id="p-help" maxlength="500" aria-describedby="p-help-h" [value]="f.help" (input)="help($event)"></textarea>
      <p class="help" id="p-help-h">Shown under the field on the edit page.</p>
    </div>
    <div class="checks">
      <label class="check">
        <input type="checkbox" id="p-req" [checked]="f.required" (change)="check('required', $event)" />
        <span>Required<small>{{ f.type === 'list' || f.type === 'table' ? 'At least one row before the record can be saved.' : 'It must be filled in before the record can be saved.' }} Records already missing it are listed as incomplete.</small></span>
      </label>
      <label class="check">
        <input type="checkbox" id="p-pin" [checked]="f.pinned" (change)="check('pinned', $event)" />
        <span>Pinned<small>Shown in the header of the record’s page, under its name.</small></span>
      </label>
    </div>
  </div>
  <ng-content />
</div>
<div class="fpanel__foot">
  @if (core()) {
    <span><app-icon name="lock" size="xs" /> Core fields can’t be removed.</span>
  } @else {
    <span>{{ fixed() ? 'Records keep its values as fields of their own.' : 'Not published yet, so removing it changes nothing else.' }}</span>
    <button class="btn btn--sm btn--danger" type="button" (click)="remove.emit()"><app-icon name="trash" size="xs" />Remove field</button>
  }
</div>
~~~~

Create `client/src/app/admin/templates/field-panel.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { PublishedField, TemplateDefinition } from '../../api/types';
import { Icon } from '../../shared/icon';
import { type DraftField, type DraftSection, type PlacedProblem, baseField, fieldMark, fixedField, isCoreField } from './draft-model';
import { kindOf, typeWords } from './field-kinds';

/** A change the panel makes to its field. */
export type FieldChange = Partial<Omit<DraftField, 'id'>>;

/**
 * A field's settings (the editor sample's panel, the field's own plate): its label (saying what it was), its key (which
 * follows the label until a version with the field is published, then is fixed with its type), its type (another can
 * be chosen until then), its section, its help, Required and Pinned; for a core field, why it stays. Then its type's own
 * settings and how it will look on the edit page (projected), and Remove field. The draft's problems show on their
 * inputs.
 */
@Component({
  selector: 'app-field-panel',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './field-panel.html',
  styleUrl: './field-panel.css',
})
export class FieldPanel {
  readonly field = input.required<DraftField>();
  readonly section = input.required<DraftSection>();
  readonly sections = input.required<readonly DraftSection[]>();
  readonly base = input<TemplateDefinition | null>(null);
  readonly published = input<readonly PublishedField[]>([]);
  /** The version the draft becomes ("It's fixed once version 4 is published"). */
  readonly next = input.required<number>();
  readonly problems = input<readonly PlacedProblem[]>([]);
  /** The key the label gives (unique), and whether the key follows the label now. */
  readonly labelKey = input.required<string>();
  /** A key another field has, or a published version had. */
  readonly takenKey = input(false);

  readonly edit = output<FieldChange>();
  readonly moveTo = output<string>();
  readonly retype = output();
  readonly remove = output();
  readonly dismiss = output();

  protected readonly kind = computed(() => kindOf(this.field().type));
  protected readonly core = computed(() => isCoreField(this.field().key));
  protected readonly fixed = computed(() => fixedField(this.field(), this.published()));
  protected readonly isNew = computed(() => fieldMark(this.field(), this.section().key, this.base()) === 'new' || (!this.base() && !this.fixed()));
  protected readonly was = computed(() => {
    const was = baseField(this.base(), this.field().key);
    return was && was.label !== this.field().label ? was.label : null;
  });

  protected readonly position = computed(() => `${this.section().title || 'Untitled section'} · ${this.section().fields.findIndex((f) => f.id === this.field().id) + 1} of ${this.section().fields.length}`);
  protected readonly subtitle = computed(() => {
    const parts = [typeWords(this.field().type, this.field().settings), `in ${this.section().title || 'an untitled section'}`];
    if (this.core()) {
      parts.push('core field');
    } else if (this.isNew() && this.base()) {
      parts.push('new in this draft');
    }

    return parts.join(' · ');
  });

  /** The key follows the label while it is the key the label gives. */
  protected readonly follows = computed(() => this.field().key === this.labelKey());

  protected problem(at: string): string | null {
    return this.problems().find((p) => p.at === at)?.message ?? null;
  }

  protected readonly keyProblem = computed(() => (this.takenKey() ? 'Another field has this key, or a published version had it. Choose another.' : this.problem('key')));

  protected label(event: Event): void {
    this.edit.emit({ label: (event.target as HTMLInputElement).value });
  }

  protected key(event: Event): void {
    this.edit.emit({ key: (event.target as HTMLInputElement).value.trim() });
  }

  protected fromLabel(): void {
    this.edit.emit({ key: this.labelKey() });
  }

  protected help(event: Event): void {
    this.edit.emit({ help: (event.target as HTMLTextAreaElement).value });
  }

  protected check(name: 'required' | 'pinned', event: Event): void {
    this.edit.emit({ [name]: (event.target as HTMLInputElement).checked });
  }

  protected moveToSection(event: Event): void {
    this.moveTo.emit((event.target as HTMLSelectElement).value);
  }
}
~~~~

Create `client/src/app/admin/templates/no-field-panel.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../../shared/icon';

/** The settings panel before a field is chosen: what opens there, and for a new template what to do first. */
@Component({
  selector: 'app-no-field-panel',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="plate__strip" aria-hidden="true"><span>Field settings</span><span>Nothing chosen</span></div>
    <div class="head">
      <span class="code" aria-hidden="true">?</span>
      <div><h2 id="fp-title" tabindex="-1">Choose a field</h2><p>Its label, key, help and its type’s own settings open here.</p></div>
    </div>
    <div class="body">
      <p class="coreline">
        <app-icon name="info" />
        @if (unpublished()) {
          <span><b>{{ name() }} starts with the core fields.</b> Add the sections and fields it needs. Each “Add field” button adds to its own section.</span>
        } @else {
          <span><b>Nothing chosen.</b> Choose a field to see its settings.</span>
        }
      </p>
    </div>
  `,
  styles: `
    :host { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); display: flex; flex-direction: column; background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); overflow: hidden; }
    .head { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-3); align-items: center; padding: var(--s-3) var(--s-4); border-bottom: var(--line-2) solid var(--c-plate-edge); }
    .code { display: grid; place-items: center; width: var(--spine-w); height: var(--spine-w-sm); background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1); font: 700 var(--fs-lg)/1 var(--f-label); }
    h2 { font: 700 var(--fs-xl)/1.1 var(--f-label); }
    h2:focus { outline: none; }
    .head p { font-size: var(--fs-xs); color: var(--c-steel); }
    .body { padding: var(--s-4); }
    .coreline { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-3); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
    .coreline b { color: var(--c-ink); font-weight: 600; }
    @media (forced-colors: active) { .code { border: var(--line) solid; } }
  `,
})
export class NoFieldPanel {
  readonly name = input.required<string>();
  readonly unpublished = input(false);
}
~~~~

In `client/src/app/admin/templates/template-page.css`, replace:

~~~~css
.legend { display: inline-flex; gap: var(--s-3); flex-wrap: wrap; }
.legend > span { display: inline-flex; align-items: center; gap: var(--s-1); }
~~~~

with:

~~~~css
.tlegend { display: inline-flex; gap: var(--s-3); flex-wrap: wrap; }
.tlegend > span { display: inline-flex; align-items: center; gap: var(--s-1); }
~~~~

In `client/src/app/admin/templates/template-page.html`, replace:

~~~~html
                  <span class="legend" aria-hidden="true">
~~~~

with:

~~~~html
                  <span class="tlegend" aria-hidden="true">
~~~~

In `client/src/app/admin/templates/template-page.html`, replace:

~~~~html
                  (move)="moveSection(s.key, $event)"
~~~~

with:

~~~~html
                  [panel]="narrow() ? panel : null"
                  (move)="moveSection(s.key, $event)"
                  (addField)="adding.set({ section: s.key, retyping: null })"
~~~~

In `client/src/app/admin/templates/template-page.html`, replace:

~~~~html
            <aside class="tedit__side" aria-label="Field settings"></aside>
~~~~

with:

~~~~html
            <aside class="tedit__side" aria-label="Field settings">
              @if (!narrow()) {
                <ng-container *ngTemplateOutlet="panel" />
              }
            </aside>
~~~~

In `client/src/app/admin/templates/template-page.html`, replace:

~~~~html

    @if (renaming()) {
~~~~

with:

~~~~html

    <ng-template #panel>
      @if (chosen(); as c) {
        <app-field-panel
          id="fpanel"
          [field]="c.field"
          [section]="c.section"
          [sections]="store.model().sections"
          [base]="e.base"
          [published]="e.publishedFields"
          [next]="next()"
          [problems]="fieldProblems()"
          [labelKey]="labelKey()"
          [takenKey]="takenKey()"
          [class.is-locked]="!editable()"
          [attr.inert]="editable() ? null : ''"
          (edit)="changeField(c.field.id, $event)"
          (moveTo)="moveTo(c.field.id, $event)"
          (retype)="adding.set({ section: c.section.key, retyping: c.field })"
          (remove)="removeField(c.field.id)"
          (dismiss)="closePanel()"
        />
      } @else if (!narrow()) {
        <app-no-field-panel id="fpanel" [name]="e.template.name" [unpublished]="e.template.currentVersion === 0" />
      }
    </ng-template>

    @if (adding(); as a) {
      <app-field-dialog
        [model]="store.model()"
        [section]="a.section"
        [published]="e.publishedFields"
        [next]="next()"
        [retyping]="a.retyping"
        (added)="add($event)"
        (retyped)="retype(a.retyping!.id, $event.type, $event.settings)"
        (closed)="adding.set(null)"
      />
    }
    @if (renaming()) {
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, input, signal, untracked, viewChild, viewChildren } from '@angular/core';
~~~~

with:

~~~~ts
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, input, signal, untracked, viewChild, viewChildren } from '@angular/core';
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
import { addSection, goneFields, moveField, moveSection, putBack, removeSection, renameSection } from './draft-model';
import { DraftNotices } from './draft-notices';
import { DraftStore } from './draft-store';
~~~~

with:

~~~~ts
import { type DraftField, type Settings, addField, addSection, allFields, findField, fixedField, goneFields, isCoreField, keyFromLabel, keysBut, moveField, moveFieldTo, moveSection, putBack, removeField, removeSection, renameSection, updateField } from './draft-model';
import { DraftNotices } from './draft-notices';
import { DraftStore } from './draft-store';
import { type AddedField, FieldDialog } from './field-dialog';
import { type FieldChange, FieldPanel } from './field-panel';
import { NoFieldPanel } from './no-field-panel';
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, Icon, RouterLink, TemplateHead, TemplateSection],
~~~~

with:

~~~~ts
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, FieldDialog, FieldPanel, Icon, NgTemplateOutlet, NoFieldPanel, RouterLink, TemplateHead, TemplateSection],
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
  protected readonly editor = computed(() => this.store.editor());
~~~~

with:

~~~~ts
  /** Add field (into a section), or Choose another type (for a field). */
  protected readonly adding = signal<{ readonly section: string; readonly retyping: DraftField | null } | null>(null);
  /** On a narrow screen a field's settings open under its row. */
  protected readonly narrow = signal(false);

  protected readonly editor = computed(() => this.store.editor());
  protected readonly chosen = computed(() => findField(this.store.model(), this.selected()));
  /** The version the draft becomes. */
  protected readonly next = computed(() => (this.editor()?.draft?.baseVersion ?? this.editor()?.baseVersion ?? 0) + 1);
  /** The key the chosen field's label gives. */
  protected readonly labelKey = computed(() => {
    const chosen = this.chosen();
    return chosen ? keyFromLabel(this.store.model(), chosen.field.id, chosen.field.label, this.editor()?.publishedFields) : '';
  });

  protected readonly fieldProblems = computed(() => this.store.problems().filter((p) => p.field !== null && p.field === this.selected()));

  protected readonly takenKey = computed(() => {
    const chosen = this.chosen();
    const published = this.editor()?.publishedFields ?? [];
    return !!chosen && !fixedField(chosen.field, published) && keysBut(this.store.model(), chosen.field.id, published).has(chosen.field.key);
  });
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
    });
    effect(() => {
~~~~

with:

~~~~ts
    });
    if (typeof matchMedia === 'function') {
      const query = matchMedia('(max-width: 1100px)');
      this.narrow.set(query.matches);
      const changed = (event: MediaQueryListEvent) => this.narrow.set(event.matches);
      query.addEventListener('change', changed);
      inject(DestroyRef).onDestroy(() => query.removeEventListener('change', changed));
    }

    effect(() => {
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
  protected choose(id: string): void {
    this.selected.set(id);
~~~~

with:

~~~~ts
  /** Opens a field's settings, the focus on their title. */
  protected choose(id: string): void {
    this.selected.set(id);
    this.focus('#fp-title');
  }

  /** Closes the settings (on a narrow screen), the focus back on the field's row. */
  protected closePanel(): void {
    const id = this.selected();
    this.selected.set(null);
    this.refocus(`[data-id="${id}"] .frow__btn`);
  }

  /** A change from the field's settings; a key that follows the label follows it. */
  protected changeField(id: string, change: FieldChange): void {
    const model = this.store.model();
    const found = findField(model, id);
    if (!found) {
      return;
    }

    const published = this.editor()?.publishedFields ?? [];
    let next = change;
    // A core field's key never follows its label, even in a template not yet published.
    const follows = !fixedField(found.field, published) && !isCoreField(found.field.key) && found.field.key === keyFromLabel(model, id, found.field.label, published);
    if (change.label !== undefined && follows) {
      next = { ...change, key: keyFromLabel(model, id, change.label, published) };
    }

    this.store.change(updateField(model, id, next));
  }

  protected moveTo(id: string, section: string): void {
    const model = moveFieldTo(this.store.model(), id, section);
    this.store.change(model);
    const field = findField(model, id);
    this.toasts.show(`${field?.field.label || 'The field'} moved to the end of ${field?.section.title || 'the untitled section'}.`);
    this.refocus('#p-section');
  }

  protected add(added: AddedField): void {
    this.store.change(addField(this.store.model(), added.section, added.field));
    this.toasts.show(`${added.field.label} added to ${this.store.model().sections.find((s) => s.key === added.section)?.title || 'the untitled section'}.`);
    this.setView('fields');
    this.choose(added.field.id);
  }

  protected retype(id: string, type: string, settings: Settings | null): void {
    const model = updateField(this.store.model(), id, { type, settings });
    this.store.change(model);
    this.toasts.show(`${findField(model, id)?.field.label || 'The field'} is now ${type === 'list' ? 'a list' : type === 'table' ? 'a table' : 'of another type'}.`);
    this.focus('#fp-title');
  }

  /** Removes the chosen field: a published one stays in place, hatched, until the draft is published. */
  protected removeField(id: string): void {
    const model = this.store.model();
    const found = findField(model, id);
    if (!found) {
      return;
    }

    const published = !!fixedField(found.field, this.editor()?.publishedFields ?? []);
    const index = found.section.fields.findIndex((f) => f.id === id);
    const next = removeField(model, id);
    this.store.change(next);
    const name = found.field.label || 'The new field';
    this.toasts.show(published ? `${name} will be removed when you publish. Records keep their values.` : `${name} removed.`);
    const rest = next.sections.find((s) => s.key === found.section.key)!.fields;
    const neighbour = rest[Math.min(index, rest.length - 1)];
    this.selected.set(neighbour?.id ?? null);
    this.refocus(neighbour ? `[data-id="${neighbour.id}"] .frow__btn` : `#sec-${found.section.key} .addfield`);
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
      this.problems();
~~~~

with:

~~~~ts
      this.problems();
      return;
    }

    // A new field may not take a key another field has, or a published version had: it would take over that field's values.
    const published = this.editor()?.publishedFields ?? [];
    const model = this.store.model();
    const clash = allFields(model).find(({ field }) => !fixedField(field, published) && keysBut(model, field.id, published).has(field.key));
    if (clash) {
      this.selected.set(clash.field.id);
      this.toasts.show(`${clash.field.label || 'The new field'}’s key is taken. Choose another before publishing.`);
      this.focus('#p-key');
~~~~

- [ ] **Step 4: Run them and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  993 passed (993)
All files pass linting.
                    | Initial total          | 535.08 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. On Vended System's draft, choose a published field, a core field and a new one, and open Add field and a list's item type, in light and dark, wide and at 390 px, beside `template-editor.html` (#editing, #add, #add-list, #errors). They should match in layout, words and states; the differences the plans choose are Decision 157's (plan 3).

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/templates/draft-model.ts client/src/app/admin/templates/field-dialog.css client/src/app/admin/templates/field-dialog.html client/src/app/admin/templates/field-dialog.ts client/src/app/admin/templates/field-panel.css client/src/app/admin/templates/field-panel.html client/src/app/admin/templates/field-panel.ts client/src/app/admin/templates/no-field-panel.ts client/src/app/admin/templates/template-page.css client/src/app/admin/templates/template-page.html client/src/app/admin/templates/template-page.ts
git add client/src/app/admin/templates/template-page.spec.ts
git commit -q -F - <<'EOF'
feat(client): a field's settings in the template editor, and Add field with the type tiles

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: Each type's own settings

Decision 149. The panel gains the field's type's own settings, each a small component: text, number, date, external reference, a list's item type and its items' settings, a table's columns, a server's columns and the allowed link types.

**Files:**
- Create: `client/src/app/admin/templates/link-types.ts`, `client/src/app/admin/templates/number-settings.ts`, `client/src/app/admin/templates/server-columns.ts`, `client/src/app/admin/templates/settings-words.ts`, `client/src/app/admin/templates/table-columns.css`, `client/src/app/admin/templates/table-columns.ts`, `client/src/app/admin/templates/text-settings.ts`, `client/src/app/admin/templates/type-settings.html`, `client/src/app/admin/templates/type-settings.ts`
- Modify: `client/src/app/admin/templates/field-panel.html`, `client/src/app/admin/templates/template-page.html`, `client/src/app/admin/templates/template-page.ts`
- Test: `client/src/app/admin/templates/type-settings.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/admin/templates/type-settings.spec.ts`:

~~~~ts
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { LookupValue, TemplateDefinition } from '../../api/types';
import { LookupsService } from '../../shared/lookups.service';
import { ToastService } from '../../shared/toast.service';
import { words } from '../../testing';
import type { DraftField, PlacedProblem, Settings } from './draft-model';
import { TypeSettings } from './type-settings';
import { field } from './testing';

const LINK_TYPES: LookupValue[] = [
  { code: 'depends-on', label: 'Depends on', sortOrder: 10, isActive: true, reviewCycleDays: null, inverseLabel: 'Required by' },
  { code: 'integrates-with', label: 'Integrates with', sortOrder: 20, isActive: true, reviewCycleDays: null, inverseLabel: 'Integrated with' },
  { code: 'replaced-by', label: 'Replaced by', sortOrder: 30, isActive: true, reviewCycleDays: null, inverseLabel: 'Replaces' },
];

describe('TypeSettings', () => {
  const show = vi.fn();

  beforeEach(() => {
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: LookupsService, useValue: { values: () => LINK_TYPES } }, { provide: ToastService, useValue: { show } }],
    });
  });

  function draft(type: string, settings: Settings | null, key = 'f'): DraftField {
    return { id: `f:${key}`, key, label: 'Field', type, settings, help: '', required: false, pinned: false };
  }

  async function render(f: DraftField, options: { problems?: PlacedProblem[]; published?: boolean; before?: TemplateDefinition['fields'][number] | null } = {}) {
    const fixture = TestBed.createComponent(TypeSettings);
    fixture.componentRef.setInput('field', f);
    fixture.componentRef.setInput('problems', options.problems ?? []);
    fixture.componentRef.setInput('published', options.published ?? false);
    fixture.componentRef.setInput('before', options.before ?? null);
    const changes: (Settings | null)[] = [];
    fixture.componentInstance.changed.subscribe((s) => {
      changes.push(s);
      fixture.componentRef.setInput('field', { ...fixture.componentInstance.field(), settings: s });
    });
    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement, changes };
  }

  async function type(fixture: ComponentFixture<TypeSettings>, selector: string, value: string): Promise<void> {
    const box = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>(selector)!;
    box.value = value;
    box.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  it('sets a text’s longest and its lines', async () => {
    const { fixture, element, changes } = await render(draft('text', { multiline: true }));
    expect(words(element.querySelector('h3'))).toBe('TXT Text settings');

    await type(fixture, '#p-max', '500');
    element.querySelector<HTMLInputElement>('#p-multi')!.click();
    await fixture.whenStable();
    await type(fixture, '#p-max', '');

    expect(changes).toEqual([{ multiline: true, maxLength: 500 }, { maxLength: 500 }, null]);
  });

  it('sets a number’s range, and shows its problem', async () => {
    const { fixture, element, changes } = await render(draft('number', { min: 0 }), { problems: [{ section: null, field: 'f:f', at: 'settings.min', message: 'The minimum must not be greater than the maximum.' }] });

    await type(fixture, '#p-maxn', '50000');
    expect(changes).toEqual([{ min: 0, max: 50000 }]);
    expect(words(element.querySelector('#p-min-err'))).toBe('The minimum must not be greater than the maximum.');
    expect(element.querySelector('#p-min')!.getAttribute('aria-invalid')).toBe('true');
  });

  it('watches a date and names an external reference’s system', async () => {
    const date = await render(draft('date', null));
    date.element.querySelector<HTMLInputElement>('#p-watch')!.click();
    expect(date.changes).toEqual([{ watch: true }]);

    const reference = await render(draft('externalReference', null));
    await type(reference.fixture, '#p-source', 'ServiceNow CI');
    expect(reference.changes).toEqual([{ source: 'ServiceNow CI' }]);
  });

  it('edits a table’s columns: keys from labels, places, removing; a published column keeps its key and type', async () => {
    const before = field('licenseEntitlements', 'License entitlements', { type: 'table', settings: { columns: [{ key: 'module', label: 'Module', type: 'text' }] } });
    const { fixture, element, changes } = await render(draft('table', { columns: [{ key: 'module', label: 'Module', type: 'text' }] }, 'licenseEntitlements'), { published: true, before });

    element.querySelector<HTMLButtonElement>('#p-addcol')!.click();
    await fixture.whenStable();
    await type(fixture, '#p-col-1', 'Seats');
    const kind = element.querySelector<HTMLSelectElement>('#p-colt-1')!;
    kind.value = 'number';
    kind.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    await type(fixture, '#p-col-0', 'Module name');
    element.querySelector<HTMLButtonElement>('[aria-label="Move column 2 earlier"]')!.click();
    await fixture.whenStable();

    expect(changes.at(-1)).toEqual({ columns: [{ key: 'seats', label: 'Seats', type: 'number' }, { key: 'module', label: 'Module name', type: 'text' }] });
    expect([...element.querySelectorAll('.coled__key')].map((k) => words(k))).toEqual(['seats', 'module']);
    expect(element.querySelector<HTMLSelectElement>('#p-colt-0')!.value).toBe('number');
    expect(words(element.querySelector('.fixedtype'))).toBe('Text');
    expect(element.querySelector('[aria-label="Remove column 2"]')).toBeNull();
    element.querySelector<HTMLButtonElement>('[aria-label="Remove column 1"]')!.click();
    await fixture.whenStable();
    expect(changes.at(-1)).toEqual({ columns: [{ key: 'module', label: 'Module name', type: 'text' }] });
    expect(show).toHaveBeenCalledWith('Column Seats removed.');
  });

  it('chooses a list’s item type until it is published, and shows the item’s settings', async () => {
    const fresh = await render(draft('list', null));
    const item = fresh.element.querySelector<HTMLSelectElement>('#p-item')!;
    item.value = 'text';
    item.dispatchEvent(new Event('change'));
    await fresh.fixture.whenStable();
    await type(fresh.fixture, '#p-max', '80');
    expect(fresh.changes).toEqual([{ itemType: 'text' }, { itemType: 'text', itemSettings: { maxLength: 80 } }]);

    const contacts = await render(draft('list', { itemType: 'contact' }), { published: true });
    expect(contacts.element.querySelector('#p-item')).toBeNull();
    expect(words(contacts.element.querySelector('.fixed'))).toBe('CON Contact Fixed');
    expect(words([...contacts.element.querySelectorAll('.help')].at(-1))).toBe(
      'Each item is a contact: a person or team with role, phone, email, directory link and whether they are internal. Contact has no settings of its own.',
    );
  });

  it('chooses which parts of a server a list of servers shows, and how the table reads', async () => {
    const before = field('environments', 'Servers', { section: 'environments', type: 'list', settings: { itemType: 'server' } });
    const { fixture, element, changes } = await render(draft('list', { itemType: 'server' }, 'environments'), { published: true, before });

    expect(words(element.querySelector('.colpv'))).toBe('Host name IP addresses Role Environment URL Notes');
    element.querySelector<HTMLInputElement>('#p-sc-aliases')!.click();
    await fixture.whenStable();
    expect(changes.at(-1)).toEqual({ itemType: 'server', itemSettings: { columns: ['host', 'ips', 'role', 'environment', 'url', 'notes', 'aliases'] } });
    for (let i = 0; i < 5; i++) {
      element.querySelector<HTMLButtonElement>('[aria-label="Move DNS aliases earlier"]')!.click();
      await fixture.whenStable();
    }

    expect(changes.at(-1)).toEqual({ itemType: 'server', itemSettings: { columns: ['host', 'aliases', 'ips', 'role', 'environment', 'url', 'notes'] } });
    expect(element.querySelector<HTMLButtonElement>('[aria-label="Move DNS aliases earlier"]')!.disabled).toBe(true);
    expect(element.querySelector('.colpv .is-new')!.textContent).toBe('DNS aliases');
    expect(element.querySelector<HTMLInputElement>('#p-sc-host')!.disabled).toBe(true);
  });

  it('allows some link types, every one when the setting is left out', async () => {
    const { fixture, element, changes } = await render(draft('recordLink', null));
    expect([...element.querySelectorAll('.ltype')].map((l) => words(l))).toEqual([
      'Depends on The other record shows “Required by”.',
      'Integrates with The other record shows “Integrated with”.',
      'Replaced by The other record shows “Replaces”.',
    ]);
    expect([...element.querySelectorAll<HTMLInputElement>('.ltype input')].every((i) => i.checked)).toBe(true);

    element.querySelector<HTMLInputElement>('#p-lt-2')!.click();
    await fixture.whenStable();

    expect(changes).toEqual([{ linkTypes: ['depends-on', 'integrates-with'] }]);
    expect(words(element.querySelector('.help'))).toContain('a link type added there isn’t allowed here until you tick it.');
  });

  it('says when a type has no settings of its own', async () => {
    const { element } = await render(draft('richText', null));

    expect(words(element)).toBe('RTF Rich text settings Rich text has no settings of its own: formatted notes and procedures with headings, lists, links, code and tables.');
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests |\[ERROR\] TS[0-9]+" | sed -E "s/ \[plugin.*//" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] TS18046: 'fixture.componentInstance' is of type 'unknown'.
✘ [ERROR] TS2307: Cannot find module './type-settings' or its corresponding type declarations.
✘ [ERROR] TS7006: Parameter 's' implicitly has an 'any' type.
~~~~

- [ ] **Step 3: The settings**

In `client/src/app/admin/templates/field-panel.html`, replace:

~~~~html
        <span class="fixed" role="group" aria-labelledby="p-section-l"><app-icon name="lock" size="xs" />{{ section().title }}<small>Core</small></span>
~~~~

with:

~~~~html
        <span class="fixed fixed--type" role="group" aria-labelledby="p-section-l"><app-icon name="lock" size="xs" />{{ section().title }}<small>Core</small></span>
~~~~

Create `client/src/app/admin/templates/link-types.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import type { PlacedProblem, Settings } from './draft-model';
import { problemUnder } from './settings-words';

/**
 * The link types a "Link to a system" field allows (its `linkTypes` setting, the admin screens spec 4.6, choice 3): a
 * tick for each on the Link types list, saying how the other record reads it. Only the ones ticked are offered on the
 * edit page. A field without the setting allows every one, including those added later.
 */
@Component({
  selector: 'app-link-types',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="ltypes" [attr.aria-describedby]="problem() ? 'p-lt-err' : null">
      <legend class="flabel">Link types it allows</legend>
      @for (t of types(); track t.code; let i = $index) {
        <label class="ltype check">
          <input type="checkbox" [id]="'p-lt-' + i" [checked]="allows(t.code)" (change)="toggle(t.code)" />
          <span><span>{{ t.label }}</span><small>{{ t.inverse ? 'The other record shows “' + t.inverse + '”.' : 'Not on the Link types list.' }}</small></span>
        </label>
      }
    </fieldset>
    @if (problem(); as p) {
      <p class="ferror" id="p-lt-err"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
    }
    <p class="help">
      @if (everything()) {
        Every link type is allowed, including ones added to <a routerLink="/admin/lookups/link-types">Lookups › Link types</a> later. Untick the ones this field shouldn’t offer.
      } @else {
        Only these are offered on the edit page. The list comes from <a routerLink="/admin/lookups/link-types">Lookups › Link types</a>; a link type added there isn’t allowed here until you tick it.
      }
    </p>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-2); }
    .ltypes { display: flex; flex-direction: column; gap: var(--s-1); border: 0; padding: 0; margin: 0; min-width: 0; }
    .ltypes > legend { padding: 0; margin-bottom: var(--s-1); float: left; width: 100%; }
    .ltype { padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    .ltype:has(input:checked) { border-color: var(--c-link); background: var(--c-link-soft); }
    .check small, .help { font-size: var(--fs-xs); }
  `,
})
export class LinkTypes {
  private readonly lookups = inject(LookupsService);

  /** The link's settings (or a list of links' item settings). */
  readonly settings = input<Settings | null>(null);
  readonly problems = input<readonly PlacedProblem[]>([]);
  readonly changed = output<Settings | null>();

  /** The setting as it is: the codes allowed, or null for every one. */
  private readonly allowed = computed(() => {
    const value = this.settings()?.['linkTypes'];
    return Array.isArray(value) ? value.filter((c): c is string => typeof c === 'string') : null;
  });

  protected readonly everything = computed(() => this.allowed() === null);

  /** The active link types, and any the field allows that the list no longer offers (so they can be unticked). */
  protected readonly types = computed(() => {
    const listed = this.lookups.values('LinkType');
    const allowed = this.allowed() ?? [];
    return [
      ...listed.filter((t) => t.isActive || allowed.some((a) => a.toLowerCase() === t.code.toLowerCase())).map((t) => ({ code: t.code, label: t.label, inverse: t.inverseLabel })),
      ...allowed.filter((a) => !listed.some((t) => t.code.toLowerCase() === a.toLowerCase())).map((a) => ({ code: a, label: a, inverse: null })),
    ];
  });

  protected readonly problem = computed(() => problemUnder(this.problems(), 'settings.linkTypes', 'settings.itemSettings.linkTypes'));

  protected allows(code: string): boolean {
    const allowed = this.allowed();
    return allowed === null || allowed.some((a) => a.toLowerCase() === code.toLowerCase());
  }

  protected toggle(code: string): void {
    const codes = this.types().map((t) => t.code).filter((c) => (c.toLowerCase() === code.toLowerCase() ? !this.allows(c) : this.allows(c)));
    this.changed.emit({ ...(this.settings() ?? {}), linkTypes: codes });
  }
}
~~~~

Create `client/src/app/admin/templates/number-settings.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { PlacedProblem, Settings } from './draft-model';
import { numberOf, problemAt, withSetting } from './settings-words';

/** A number's settings (NumberSettings): its smallest and largest, either left empty for no limit. */
@Component({
  selector: 'app-number-settings',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pair">
      <div class="field">
        <label class="flabel" for="p-min">Smallest</label>
        <input class="input input--num" id="p-min" type="number" step="any" placeholder="No limit" [value]="settings()?.['min'] ?? ''" (input)="set('min', $event)" [attr.aria-invalid]="problem() ? 'true' : null" [attr.aria-describedby]="problem() ? 'p-min-err' : null" />
      </div>
      <div class="field">
        <label class="flabel" for="p-maxn">Largest</label>
        <input class="input input--num" id="p-maxn" type="number" step="any" placeholder="No limit" [value]="settings()?.['max'] ?? ''" (input)="set('max', $event)" [attr.aria-invalid]="problem() ? 'true' : null" [attr.aria-describedby]="problem() ? 'p-min-err' : null" />
      </div>
    </div>
    @if (problem(); as p) {
      <p class="ferror" id="p-min-err"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
    }
    <p class="help">Leave either one empty for no limit. A value already outside the range is kept, and its edit page asks for a new one.</p>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-2); }
    .pair { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-3); }
    .input--num { max-width: 136px; text-align: right; font-variant-numeric: tabular-nums; }
    .help { font-size: var(--fs-xs); }
  `,
})
export class NumberSettings {
  readonly settings = input<Settings | null>(null);
  readonly problems = input<readonly PlacedProblem[]>([]);
  readonly changed = output<Settings | null>();

  protected readonly problem = computed(() => problemAt(this.problems(), 'settings.min') ?? problemAt(this.problems(), 'settings.max'));

  protected set(name: 'min' | 'max', event: Event): void {
    this.changed.emit(withSetting(this.settings(), name, numberOf((event.target as HTMLInputElement).value)));
  }
}
~~~~

Create `client/src/app/admin/templates/server-columns.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { PlacedProblem, Settings } from './draft-model';
import { DEFAULT_SERVER_COLUMNS, SERVER_COLUMNS } from './field-kinds';
import { problemUnder } from './settings-words';

/**
 * Which parts of a server a list of servers shows, in order (a server's `columns` setting, the multi-server spec): a
 * tick for each, Move up and Move down for the ones shown; the host always shown, first. Then how the servers table
 * reads, the columns this draft adds marked.
 */
@Component({
  selector: 'app-server-columns',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="scolset">
      <legend class="flabel">Columns its servers show</legend>
      <ol class="scols">
        @for (c of order(); track c.key) {
          @let on = shown().includes(c.key);
          @let i = shown().indexOf(c.key);
          <li [class.is-off]="!on">
            <label class="check">
              <input type="checkbox" [id]="'p-sc-' + c.key" [checked]="on" [disabled]="c.key === 'host'" (change)="toggle(c.key)" />
              <span><span>{{ c.name }}</span><small>{{ c.hint }}</small></span>
            </label>
            @if (c.key === 'host') {
              <span class="lockcol"><app-icon name="lock" size="xs" />Always first</span>
            } @else if (on) {
              <span class="mv">
                <button class="btn btn--sm btn--icon" type="button" [attr.aria-label]="'Move ' + c.name + ' earlier'" [disabled]="i <= 1" (click)="move(c.key, -1)"><app-icon name="up" size="xs" /></button>
                <button class="btn btn--sm btn--icon" type="button" [attr.aria-label]="'Move ' + c.name + ' later'" [disabled]="i === shown().length - 1" (click)="move(c.key, 1)"><app-icon name="dn" size="xs" /></button>
              </span>
            }
          </li>
        }
      </ol>
    </fieldset>
    @if (problem(); as p) {
      <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
    }
    <div class="field">
      <span class="flabel" id="p-colpv-l">The servers table reads</span>
      <div class="colpv" role="list" aria-labelledby="p-colpv-l">
        @for (key of shown(); track key) {
          <span role="listitem" [class.is-new]="!was().includes(key)" [attr.title]="!was().includes(key) ? 'Added in this draft' : null">{{ name(key) }}</span>
        }
      </div>
      <p class="help">Values already stored for a hidden column stay on the record; they show again if you turn the column back on.</p>
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-3); }
    .scolset { border: 0; padding: 0; margin: 0; min-width: 0; }
    .scolset > legend { padding: 0; margin-bottom: var(--s-1); }
    .scols { display: flex; flex-direction: column; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    .scols li { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-2); align-items: center; padding: var(--s-1) var(--s-1) var(--s-1) var(--s-3); border-bottom: var(--line) solid var(--c-hairline); }
    .scols li:last-child { border-bottom: 0; }
    .scols li.is-off { background: var(--c-panel); }
    .scols li.is-off .check > span > span:first-child { color: var(--c-steel); }
    .scols .check { align-items: center; min-height: var(--control-h-sm); }
    .scols .check small { display: inline; margin-left: var(--s-1); font-size: var(--fs-xs); }
    .lockcol { display: inline-flex; align-items: center; gap: var(--s-1); padding-right: var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    .mv { display: inline-flex; gap: var(--s-0); }
    .mv .btn { border-color: var(--c-hairline-strong); }
    .mv .btn[disabled] { opacity: 0.35; }
    .colpv { display: flex; flex-wrap: wrap; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); overflow: hidden; }
    .colpv span { padding: var(--s-1) var(--s-2); border-right: var(--line) solid var(--c-hairline); font: 600 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    .colpv span.is-new { background: var(--c-amber-soft); color: var(--c-ink); }
    .colpv span:last-child { border-right: 0; }
    .help { font-size: var(--fs-xs); }
    @media (forced-colors: active) { .colpv span.is-new { outline: var(--line) solid; } }
  `,
})
export class ServerColumns {
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** The server items' settings (`itemSettings`), or a server field's own. */
  readonly settings = input<Settings | null>(null);
  /** The columns the version the draft started from shows (a column it didn't is marked); null for a new field. */
  readonly before = input<readonly string[] | null>(null);
  readonly problems = input<readonly PlacedProblem[]>([]);
  readonly changed = output<Settings | null>();

  protected readonly shown = computed(() => {
    const columns = this.settings()?.['columns'];
    return Array.isArray(columns) && columns.length > 0 ? columns.filter((c): c is string => typeof c === 'string') : [...DEFAULT_SERVER_COLUMNS];
  });

  protected readonly order = computed(() => [
    ...this.shown().map((key) => SERVER_COLUMNS.find((c) => c.key === key)).filter((c) => !!c),
    ...SERVER_COLUMNS.filter((c) => !this.shown().includes(c.key)),
  ]);

  protected readonly was = computed(() => this.before() ?? this.shown());
  protected readonly problem = computed(() => problemUnder(this.problems(), 'settings.itemSettings.columns', 'settings.columns'));

  protected name(key: string): string {
    return SERVER_COLUMNS.find((c) => c.key === key)?.name ?? key;
  }

  protected toggle(key: string): void {
    const shown = this.shown();
    this.emit(shown.includes(key) ? shown.filter((c) => c !== key) : [...shown, key]);
  }

  protected move(key: string, by: -1 | 1): void {
    const shown = [...this.shown()];
    const from = shown.indexOf(key);
    const to = from + by;
    if (to < 1 || to >= shown.length) {
      return;
    }

    shown.splice(to, 0, ...shown.splice(from, 1));
    this.emit(shown);
    const name = this.name(key);
    afterNextRender(
      () => {
        const buttons = [...this.host.nativeElement.querySelectorAll<HTMLButtonElement>(`[aria-label="Move ${name} ${by < 0 ? 'earlier' : 'later'}"], [aria-label="Move ${name} ${by < 0 ? 'later' : 'earlier'}"]`)];
        buttons.find((b) => !b.disabled)?.focus();
      },
      { injector: this.injector },
    );
  }

  private emit(columns: string[]): void {
    this.changed.emit({ ...(this.settings() ?? {}), columns });
  }
}
~~~~

Create `client/src/app/admin/templates/settings-words.ts`:

~~~~ts
import type { Settings } from './draft-model';
import type { PlacedProblem } from './draft-model';

/** A settings object with one setting changed; an empty value (null, '', undefined) takes the setting out. */
export function withSetting(settings: Settings | null, name: string, value: unknown): Settings | null {
  const next: Record<string, unknown> = { ...(settings ?? {}) };
  if (value === null || value === undefined || value === '' || value === false) {
    delete next[name];
  } else {
    next[name] = value;
  }

  return Object.keys(next).length > 0 ? next : null;
}

/** A number typed in a box: a number, or null for nothing (or something that isn't one, kept as typed by the box). */
export function numberOf(text: string): number | null {
  const trimmed = text.trim();
  if (!trimmed) {
    return null;
  }

  const value = Number(trimmed);
  return Number.isFinite(value) ? value : null;
}

/** The message of a problem at a path under the field ("settings.min"), or null. */
export function problemAt(problems: readonly PlacedProblem[], at: string): string | null {
  return problems.find((p) => p.at === at)?.message ?? null;
}

/** The first problem whose path starts with one of these, or null. */
export function problemUnder(problems: readonly PlacedProblem[], ...prefixes: string[]): string | null {
  return problems.find((p) => prefixes.some((prefix) => p.at === prefix || p.at.startsWith(`${prefix}.`) || p.at.startsWith(`${prefix}[`)))?.message ?? null;
}

/** "0 to 50,000", "0 or more", "Up to 50,000", or nothing: a number field's range. */
export function rangeWords(min: unknown, max: unknown): string {
  const lo = typeof min === 'number' ? min : null;
  const hi = typeof max === 'number' ? max : null;
  const n = (value: number) => value.toLocaleString('en-US');
  if (lo !== null && hi !== null) {
    return `${n(lo)} to ${n(hi)}`;
  }

  if (lo !== null) {
    return `${n(lo)} or more`;
  }

  return hi !== null ? `Up to ${n(hi)}` : '';
}
~~~~

Create `client/src/app/admin/templates/table-columns.css`:

~~~~css
.colset { display: flex; flex-direction: column; gap: var(--s-2); border: 0; padding: 0; margin: 0; min-width: 0; }
.colset > legend { padding: 0; margin-bottom: var(--s-1); float: left; width: 100%; }
.coled { display: flex; flex-direction: column; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
.coled__head, .coled li { display: grid; grid-template-columns: minmax(0, 1fr) 128px auto; gap: var(--s-2); align-items: start; padding: var(--s-2) var(--s-3); }
.coled__head { padding-top: var(--s-1); padding-bottom: var(--s-1); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); border-radius: var(--r-1) var(--r-1) 0 0; }
.coled li { border-bottom: var(--line) solid var(--c-hairline); }
.coled li:last-child { border-bottom: 0; }
.coled li.is-err { background: var(--c-red-soft); }
.coled .input, .coled select { height: var(--control-h-sm); font-size: var(--fs-sm); }
.coled .select { width: 100%; }
.coled__key { display: block; margin-top: var(--s-1); font: 400 var(--fs-mono-sm)/1.3 var(--f-mono); color: var(--c-steel); }
.coled__act { display: inline-flex; gap: var(--s-0); }
.coled__act .btn { border-color: var(--c-hairline-strong); }
.coled__act .btn[disabled] { opacity: 0.35; }
.coled .ferror { margin-top: var(--s-1); font-size: var(--fs-xs); grid-column: 1 / -1; }
.fixedtype { display: inline-flex; align-items: center; gap: var(--s-1); height: var(--control-h-sm); font-size: var(--fs-sm); color: var(--c-steel); }
.help { font-size: var(--fs-xs); }
@media (max-width: 760px) {
  .coled__head { display: none; }
  .coled li { grid-template-columns: minmax(0, 1fr) auto; }
  .coled li .select, .coled li .fixedtype { grid-column: 1; }
  .coled li .coled__act { grid-column: 2; grid-row: 1 / span 2; align-self: start; flex-direction: column; }
}
~~~~

Create `client/src/app/admin/templates/table-columns.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output } from '@angular/core';
import { keyFor } from '../../records/edit/new-field';
import { Icon } from '../../shared/icon';
import { ToastService } from '../../shared/toast.service';
import type { PlacedProblem, Settings } from './draft-model';
import { COLUMN_KINDS, kindOf } from './field-kinds';
import { problemAt } from './settings-words';

/** A table's column as its settings hold it. */
interface Column {
  readonly key: string;
  readonly label: string;
  readonly type: string;
  readonly settings?: unknown;
}

/**
 * A table's columns (TableSettings): each with its label, its key (from the label, until a version with the column is
 * published), its type (one value each), its place, and Remove; Add column. A published column keeps its key and type
 * and stays: records hold values in it.
 */
@Component({
  selector: 'app-table-columns',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="colset">
      <legend class="flabel">Columns <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
      @if (columns().length > 0) {
        <div class="coled">
          <div class="coled__head" aria-hidden="true"><span class="label">Label and key</span><span class="label">Type</span><span></span></div>
          <ol>
            @for (c of columns(); track $index; let i = $index, isFirst = $first, isLast = $last) {
              @let error = columnProblem(i);
              <li [class.is-err]="!!error">
                <div>
                  <label class="sr-only" [for]="'p-col-' + i">Column {{ i + 1 }}, label</label>
                  <input class="input" [id]="'p-col-' + i" autocomplete="off" maxlength="100" [value]="c.label" (input)="label(i, $event)" [attr.aria-invalid]="error ? 'true' : null" [attr.aria-describedby]="error ? 'p-col-' + i + '-err' : null" />
                  <span class="coled__key" aria-hidden="true">{{ c.key || '…' }}</span>
                </div>
                @if (published().includes(c.key)) {
                  <span class="fixedtype" [title]="'Fixed: a published column keeps its type'"><app-icon name="lock" size="xs" />{{ typeName(c.type) }}</span>
                } @else {
                  <span class="select">
                    <select [id]="'p-colt-' + i" [attr.aria-label]="'Column ' + (i + 1) + ', type'" (change)="type(i, $event)">
                      @for (k of kinds; track k.key) {
                        <option [value]="k.key" [selected]="k.key === c.type">{{ k.name }}</option>
                      }
                    </select>
                    <app-icon name="down" size="xs" />
                  </span>
                }
                <span class="coled__act">
                  <button class="btn btn--sm btn--icon" type="button" [attr.data-cmv]="'-1:' + i" [attr.aria-label]="'Move column ' + (i + 1) + ' earlier'" [disabled]="isFirst" (click)="move(i, -1)"><app-icon name="up" size="xs" /></button>
                  <button class="btn btn--sm btn--icon" type="button" [attr.data-cmv]="'1:' + i" [attr.aria-label]="'Move column ' + (i + 1) + ' later'" [disabled]="isLast" (click)="move(i, 1)"><app-icon name="dn" size="xs" /></button>
                  @if (!published().includes(c.key)) {
                    <button class="btn btn--sm btn--icon" type="button" [attr.aria-label]="'Remove column ' + (i + 1)" (click)="remove(i)"><app-icon name="x" size="xs" /></button>
                  }
                </span>
                @if (error) {
                  <p class="ferror" [id]="'p-col-' + i + '-err'"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
                }
              </li>
            }
          </ol>
        </div>
      }
      @if (problem(); as p) {
        <p class="ferror" id="p-addcol-err"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
      }
      <div><button class="btn btn--sm" type="button" id="p-addcol" (click)="add()"><app-icon name="plus" size="xs" />Add column</button></div>
      <p class="help">Each column’s key comes from its label. Columns hold one value each: text, numbers, dates, checkboxes, links, IP addresses, host names or external references.</p>
    </fieldset>
  `,
  styleUrl: './table-columns.css',
})
export class TableColumns {
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly settings = input<Settings | null>(null);
  /** The keys of the columns a published version has: they keep their key and type, and stay. */
  readonly published = input<readonly string[]>([]);
  readonly problems = input<readonly PlacedProblem[]>([]);
  readonly changed = output<Settings | null>();

  protected readonly kinds = COLUMN_KINDS;
  protected readonly columns = computed<Column[]>(() => {
    const columns = this.settings()?.['columns'];
    return Array.isArray(columns) ? columns.filter((c): c is Column => !!c && typeof c === 'object') : [];
  });

  protected readonly problem = computed(() => problemAt(this.problems(), 'settings.columns'));

  protected columnProblem(index: number): string | null {
    return this.problems().find((p) => p.at.startsWith(`settings.columns[${index}]`))?.message ?? null;
  }

  protected typeName(type: string): string {
    return kindOf(type).name;
  }

  protected label(index: number, event: Event): void {
    const label = (event.target as HTMLInputElement).value;
    this.update(this.columns().map((c, i) => (i !== index ? c : this.published().includes(c.key) ? { ...c, label } : { ...c, label, key: this.keyFor(label, index) })));
  }

  protected type(index: number, event: Event): void {
    const type = (event.target as HTMLSelectElement).value;
    this.update(this.columns().map((c, i) => (i === index ? { key: c.key, label: c.label, type } : c)));
  }

  protected move(index: number, by: -1 | 1): void {
    const columns = [...this.columns()];
    columns.splice(index + by, 0, ...columns.splice(index, 1));
    this.update(columns);
    const to = index + by;
    this.refocus(`[data-cmv="${by}:${to}"]:not([disabled]), [data-cmv="${-by}:${to}"]`);
  }

  protected remove(index: number): void {
    const gone = this.columns()[index]!;
    const columns = this.columns().filter((_, i) => i !== index);
    this.update(columns);
    this.toasts.show(`Column ${gone.label || index + 1} removed.`);
    this.refocus(columns.length > 0 ? `#p-col-${Math.min(index, columns.length - 1)}` : '#p-addcol');
  }

  protected add(): void {
    this.update([...this.columns(), { key: '', label: '', type: 'text' }]);
    this.refocus(`#p-col-${this.columns().length}`);
  }

  /** A column's key from its label, unique among the table's columns ("id" is the rows' own). */
  private keyFor(label: string, index: number): string {
    return label.trim() ? keyFor(label, new Set(['id', ...this.columns().filter((_, i) => i !== index).map((c) => c.key)]), 'column') : '';
  }

  private update(columns: Column[]): void {
    this.changed.emit({ ...(this.settings() ?? {}), columns });
  }

  private refocus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
~~~~

In `client/src/app/admin/templates/template-page.html`, replace:

~~~~html
          (dismiss)="closePanel()"
        />
~~~~

with:

~~~~html
          (dismiss)="closePanel()"
        >
          <app-type-settings [field]="c.field" [before]="before()" [published]="isFixed()" [problems]="fieldProblems()" (changed)="changeField(c.field.id, { settings: $event })" />
        </app-field-panel>
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
import { type DraftField, type Settings, addField, addSection, allFields, findField, fixedField, goneFields, isCoreField, keyFromLabel, keysBut, moveField, moveFieldTo, moveSection, putBack, removeField, removeSection, renameSection, updateField } from './draft-model';
~~~~

with:

~~~~ts
import { type DraftField, type Settings, addField, addSection, allFields, baseField, findField, fixedField, goneFields, isCoreField, keyFromLabel, keysBut, moveField, moveFieldTo, moveSection, putBack, removeField, removeSection, renameSection, updateField } from './draft-model';
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
import { NoFieldPanel } from './no-field-panel';
~~~~

with:

~~~~ts
import { NoFieldPanel } from './no-field-panel';
import { TypeSettings } from './type-settings';
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, FieldDialog, FieldPanel, Icon, NgTemplateOutlet, NoFieldPanel, RouterLink, TemplateHead, TemplateSection],
~~~~

with:

~~~~ts
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, FieldDialog, FieldPanel, Icon, NgTemplateOutlet, NoFieldPanel, RouterLink, TemplateHead, TemplateSection, TypeSettings],
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
  });

~~~~

with:

~~~~ts
  });

  /** The chosen field is a published one: its key, type and a list's item type are fixed. */
  protected readonly isFixed = computed(() => {
    const chosen = this.chosen();
    return !!chosen && !!fixedField(chosen.field, this.editor()?.publishedFields ?? []);
  });

  /** The chosen field as the version the draft started from has it, when it is a published field. */
  protected readonly before = computed(() => (this.isFixed() ? baseField(this.editor()?.base ?? null, this.chosen()!.field.key) : null));

~~~~

Create `client/src/app/admin/templates/text-settings.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { PlacedProblem, Settings } from './draft-model';
import { numberOf, problemAt, withSetting } from './settings-words';

/** A text's settings (TextSettings): the longest it may be (1 to 4,000; empty is 4,000) and whether it takes several lines. */
@Component({
  selector: 'app-text-settings',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="field">
      <label class="flabel" for="p-max">Longest <small>Optional</small></label>
      <span class="affix affix--num">
        <input class="input" id="p-max" type="number" min="1" max="4000" step="1" placeholder="4000" [value]="settings()?.['maxLength'] ?? ''" (input)="max($event)" [attr.aria-invalid]="problem() ? 'true' : null" [attr.aria-describedby]="(problem() ? 'p-max-err ' : '') + 'p-max-h'" />
        <span class="affix__end">characters</span>
      </span>
      @if (problem(); as p) {
        <p class="ferror" id="p-max-err"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
      }
      <p class="help" id="p-max-h">1 to 4,000. Empty means 4,000. Longer values already on records are kept, and their edit page asks for them to be shortened.</p>
    </div>
    <label class="check">
      <input type="checkbox" id="p-multi" [checked]="settings()?.['multiline'] === true" (change)="lines($event)" />
      <span>Several lines<small>A taller box on the edit page, for notes and steps.</small></span>
    </label>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-4); }
    .affix--num { max-width: 180px; }
    .affix--num .input { text-align: right; font-variant-numeric: tabular-nums; }
    .help, .check small { font-size: var(--fs-xs); }
  `,
})
export class TextSettings {
  readonly settings = input<Settings | null>(null);
  readonly problems = input<readonly PlacedProblem[]>([]);
  /** Where these settings are under the field ("settings", or "settings.itemSettings" for a list's items). */
  readonly at = input('settings');
  readonly changed = output<Settings | null>();

  protected readonly problem = computed(() => problemAt(this.problems(), `${this.at()}.maxLength`));

  protected max(event: Event): void {
    this.changed.emit(withSetting(this.settings(), 'maxLength', numberOf((event.target as HTMLInputElement).value)));
  }

  protected lines(event: Event): void {
    this.changed.emit(withSetting(this.settings(), 'multiline', (event.target as HTMLInputElement).checked));
  }
}
~~~~

Create `client/src/app/admin/templates/type-settings.html`:

~~~~html
@let f = field();
<h3 class="k" id="fpk-t">
  @if (f.type === 'list') {
    List settings
  } @else if (f.type === 'recordLink') {
    Link settings
  } @else {
    <span class="tcode">{{ kind().code }}</span>{{ kind().name }} settings
  }
</h3>
@switch (f.type) {
  @case ('text') {
    <app-text-settings [settings]="settings()" [problems]="problems()" (changed)="changed.emit($event)" />
  }
  @case ('number') {
    <app-number-settings [settings]="settings()" [problems]="problems()" (changed)="changed.emit($event)" />
  }
  @case ('date') {
    <label class="check">
      <input type="checkbox" id="p-watch" [checked]="settings()?.['watch'] === true" (change)="set('watch', checked($event))" />
      <span>Watched<small>Shown on the dashboard and in reminders as it gets close, like certificates and secrets.</small></span>
    </label>
  }
  @case ('externalReference') {
    <div class="field">
      <label class="flabel" for="p-source">The other system</label>
      <input class="input" id="p-source" autocomplete="off" maxlength="200" aria-describedby="p-source-h" [value]="settings()?.['source'] ?? ''" (input)="set('source', text($event))" />
      <p class="help" id="p-source-h">Filled in for each new value, such as “ServiceNow CI”.</p>
    </div>
  }
  @case ('table') {
    <app-table-columns [settings]="settings()" [published]="publishedColumns()" [problems]="problems()" (changed)="changed.emit($event)" />
  }
  @case ('recordLink') {
    <app-link-types [settings]="settings()" [problems]="problems()" (changed)="changed.emit($event)" />
  }
  @case ('server') {
    <app-server-columns [settings]="settings()" [before]="columnsBefore()" [problems]="problems()" (changed)="changed.emit($event)" />
  }
  @case ('list') {
    <div class="field">
      @if (itemFixed() && item()) {
        <span class="flabel" id="p-item-l">Each item is</span>
        <span class="fixed" role="group" aria-labelledby="p-item-l"><span class="tcode">{{ itemKind().code }}</span>{{ itemKind().name }}<small>Fixed</small></span>
        <p class="help">Like a field’s type, a published list keeps its kind of item.</p>
      } @else {
        <label class="flabel" for="p-item">Each item is <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
        <span class="select select--block">
          <select id="p-item" (change)="chooseItem($event)" [attr.aria-invalid]="problem('settings.itemType') ? 'true' : null" [attr.aria-describedby]="problem('settings.itemType') ? 'p-item-err' : null">
            <option value="">Choose a type</option>
            @for (k of itemKinds; track k.key) {
              <option [value]="k.key" [selected]="k.key === item()">{{ k.name }}</option>
            }
          </select>
          <app-icon name="down" size="xs" />
        </span>
        @if (problem('settings.itemType'); as p) {
          <p class="ferror" id="p-item-err"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
        }
        <p class="help">A list can’t hold lists or tables. Fixed once published.</p>
      }
    </div>
    @switch (item()) {
      @case ('server') {
        <app-server-columns [settings]="itemSettings()" [before]="columnsBefore()" [problems]="problems()" (changed)="items($event)" />
      }
      @case ('text') {
        <app-text-settings [settings]="itemSettings()" at="settings.itemSettings" [problems]="problems()" (changed)="items($event)" />
      }
      @case ('recordLink') {
        <app-link-types [settings]="itemSettings()" [problems]="problems()" (changed)="items($event)" />
      }
      @case ('date') {
        <label class="check">
          <input type="checkbox" id="p-watch" [checked]="itemSettings()?.['watch'] === true" (change)="setItem('watch', checked($event))" />
          <span>Watched<small>Each date is shown on the dashboard and in reminders as it gets close.</small></span>
        </label>
      }
      @case ('') {}
      @default {
        <p class="help">Each item is {{ itemKind().name === 'IP address' ? 'an' : 'a' }} {{ itemKind().name.toLowerCase() }}: {{ itemKind().description.charAt(0).toLowerCase() + itemKind().description.slice(1) }} {{ itemKind().name }} has no settings of its own.</p>
      }
    }
  }
  @default {
    <p class="help">{{ kind().name }} has no settings of its own: {{ kind().description.charAt(0).toLowerCase() + kind().description.slice(1) }}</p>
  }
}
~~~~

Create `client/src/app/admin/templates/type-settings.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { Schemas } from '../../api/types';
import { Icon } from '../../shared/icon';
import { type DraftField, type PlacedProblem, type Settings, isCoreField } from './draft-model';
import { ITEM_KINDS, kindOf } from './field-kinds';
import { LinkTypes } from './link-types';
import { NumberSettings } from './number-settings';
import { ServerColumns } from './server-columns';
import { problemAt, withSetting } from './settings-words';
import { TableColumns } from './table-columns';
import { TextSettings } from './text-settings';

/**
 * A field's type's own settings, as Vitals.Core defines them (the admin screens spec 4.3): a text's length and lines,
 * a number's range, whether a date is watched, an external reference's system, a list's item type (fixed once
 * published) and its items' settings, a table's columns, which parts of a server a list of servers shows, and which link
 * types a "Link to a system" allows. A type with none says so.
 */
@Component({
  selector: 'app-type-settings',
  imports: [Icon, LinkTypes, NumberSettings, ServerColumns, TableColumns, TextSettings],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './type-settings.html',
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-4); padding-top: var(--s-4); border-top: var(--line) solid var(--c-hairline); }
    .k { display: flex; align-items: center; gap: var(--s-2); font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .tcode { display: inline-flex; align-items: center; padding: 0 var(--s-1); border-radius: var(--r-1); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-label); }
    .fixed { display: flex; align-items: center; gap: var(--s-2); min-height: var(--control-h); padding: 0 var(--s-3); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-md); }
    .fixed small { margin-left: auto; font-size: var(--fs-xs); color: var(--c-steel); }
    .help, .check small { font-size: var(--fs-xs); }
    @media (forced-colors: active) { .tcode { border: var(--line) solid; } }
  `,
  host: { role: 'group', 'aria-labelledby': 'fpk-t' },
})
export class TypeSettings {
  readonly field = input.required<DraftField>();
  /** The field as the version the draft started from has it (a list's item type and a table's columns are fixed from it). */
  readonly before = input<Schemas['FieldDefinitionResponse'] | null>(null);
  /** It is published: a list's item type is fixed. */
  readonly published = input(false);
  readonly problems = input<readonly PlacedProblem[]>([]);
  readonly changed = output<Settings | null>();

  protected readonly itemKinds = ITEM_KINDS;
  protected readonly kind = computed(() => kindOf(this.field().type));
  protected readonly settings = computed(() => this.field().settings);
  protected readonly item = computed(() => {
    const item = this.settings()?.['itemType'];
    return typeof item === 'string' ? item : '';
  });

  protected readonly itemSettings = computed(() => {
    const value = this.settings()?.['itemSettings'];
    return value && typeof value === 'object' && !Array.isArray(value) ? (value as Settings) : null;
  });

  protected readonly itemFixed = computed(() => this.published() || isCoreField(this.field().key));
  protected readonly itemKind = computed(() => kindOf(this.item()));

  /** The server columns the earlier version shows (null for a field it didn't have). */
  protected readonly columnsBefore = computed(() => {
    const before = this.before();
    if (!before) {
      return null;
    }

    const holder = before.type === 'list' ? (before.settings?.['itemSettings'] as Settings | undefined) : before.settings;
    const columns = holder?.['columns'];
    return Array.isArray(columns) && columns.length > 0 ? (columns as string[]) : ['host', 'ips', 'role', 'environment', 'url', 'notes'];
  });

  /** The keys of the table's columns the earlier version has. */
  protected readonly publishedColumns = computed(() => {
    const columns = this.published() ? this.before()?.settings?.['columns'] : null;
    return Array.isArray(columns) ? columns.map((c) => (c && typeof c === 'object' ? String((c as Record<string, unknown>)['key']) : '')) : [];
  });

  protected problem(at: string): string | null {
    return problemAt(this.problems(), at);
  }

  protected chooseItem(event: Event): void {
    const itemType = (event.target as HTMLSelectElement).value;
    this.changed.emit(itemType ? { itemType } : null);
  }

  protected items(settings: Settings | null): void {
    this.changed.emit(settings ? { itemType: this.item(), itemSettings: settings } : { itemType: this.item() });
  }

  protected set(name: string, value: unknown): void {
    this.changed.emit(withSetting(this.settings(), name, value));
  }

  protected setItem(name: string, value: unknown): void {
    this.items(withSetting(this.itemSettings(), name, value));
  }

  protected text(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  protected checked(event: Event): boolean {
    return (event.target as HTMLInputElement).checked;
  }
}
~~~~

- [ ] **Step 4: Run them and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  1001 passed (1001)
All files pass linting.
                    | Initial total          | 535.08 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. On Vended System's draft, open the settings of a text, a number, a list of servers, a table and a link to a system, in light and dark, wide and at 390 px, beside `template-editor.html` (#f-number, #f-server, #f-table, #f-list, #f-link). They should match in layout, words and states; the differences the plans choose are Decision 157's (plan 3).

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/templates/field-panel.html client/src/app/admin/templates/link-types.ts client/src/app/admin/templates/number-settings.ts client/src/app/admin/templates/server-columns.ts client/src/app/admin/templates/settings-words.ts client/src/app/admin/templates/table-columns.css client/src/app/admin/templates/table-columns.ts client/src/app/admin/templates/template-page.html client/src/app/admin/templates/template-page.ts client/src/app/admin/templates/text-settings.ts client/src/app/admin/templates/type-settings.html client/src/app/admin/templates/type-settings.ts
git add client/src/app/admin/templates/type-settings.spec.ts
git commit -q -F - <<'EOF'
feat(client): each field type's own settings in the template editor

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 5: Preview, and the field on the edit page

Decision 150. The Preview view draws the edit page of a new record made with the draft, marked; a field's settings end with how it looks on the edit page. Both use the edit page's own editors, inert.

**Files:**
- Create: `client/src/app/admin/templates/field-preview.ts`, `client/src/app/admin/templates/preview-form.ts`, `client/src/app/admin/templates/template-preview.css`, `client/src/app/admin/templates/template-preview.ts`
- Modify: `client/src/app/admin/templates/template-page.html`, `client/src/app/admin/templates/template-page.ts`, `client/src/app/fields/editors/editor-base.ts`, `client/src/app/fields/field-type.ts`, `client/src/styles/edit.css`
- Test: `client/src/app/admin/templates/template-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/admin/templates/template-page.spec.ts`, replace:

~~~~ts
import { provideFieldTypes } from '../../fields/field-types';
~~~~

with:

~~~~ts
import { provideFieldTypes } from '../../fields/field-types';
import { FIXED_UPLOAD_LIMITS } from '../../records/testing';
~~~~

In `client/src/app/admin/templates/template-page.spec.ts`, replace:

~~~~ts
        { provide: LookupsService, useValue: { values: () => [], label: () => null } },
~~~~

with:

~~~~ts
        { provide: LookupsService, useValue: { values: () => [], label: () => null } },
        FIXED_UPLOAD_LIMITS,
~~~~

In `client/src/app/admin/templates/template-page.spec.ts`, replace:

~~~~ts
  });
});
~~~~

with:

~~~~ts
  });

  describe('Preview', () => {
    it('shows the edit page of a new record made with the draft, its new and changed fields marked', async () => {
      const { page } = await render(editorOf(), 'preview');
      const preview = page.querySelector<HTMLElement>('app-template-preview')!;

      expect(words(preview.querySelector('.pframe__strip'))).toBe('Preview · the edit page of a new Vended System New in v4 Changed Built from the draft');
      expect(words(preview.querySelector('.phead'))).toBe('? New Vended System Vended System v4 (draft) · nothing typed here is saved');
      expect(preview.querySelector('.pframe__body')!.hasAttribute('inert')).toBe(true);
      expect([...preview.querySelectorAll('app-edit-section')].map((s) => words(s.querySelector('.fset__head')))).toEqual([
        '01 Overview', '02 Environments', '03 Support contacts', '04 Vendor', '05 License and contract',
      ]);
      expect(words(preview.querySelector('#w-escalationNotes app-field-marks'))).toBe('Changed');
      expect(words(preview.querySelector('#w-escalationContacts app-field-marks'))).toBe('New in v4');
      expect(preview.querySelector('#w-vendorName app-field-marks .addmark, #w-vendorName app-field-marks .edited')).toBeNull();
      expect([...preview.querySelectorAll('.poutline li')].map((l) => words(l))).toEqual([
        '01 Overview 1', '02 Environments 1', '03 Support contacts 1', '04 Vendor 3 · 1 new', '05 License and contract 1',
      ]);
    });

    it('draws the chosen field as the edit page will, live as it changes, and outlines it in Preview', async () => {
      const { fixture, page } = await render();
      page.querySelector<HTMLButtonElement>('[data-id="f:licenseCount"] .frow__btn')!.click();
      await settle(fixture);
      const preview = page.querySelector<HTMLElement>('app-field-preview')!;
      expect(words(preview.querySelector('.k'))).toBe('On the edit page Live');
      expect(preview.querySelector('.win')!.getAttribute('aria-hidden')).toBe('true');
      expect(words(preview.querySelector('app-field-editor label'))).toBe('License count');
      expect(preview.querySelector('app-field-editor input')).not.toBeNull();

      const label = page.querySelector<HTMLInputElement>('app-field-panel #p-label')!;
      label.value = 'Seats';
      label.dispatchEvent(new Event('input'));
      await settle(fixture);
      expect(words(preview.querySelector('app-field-editor label'))).toBe('Seats');
      await saves(fixture);

      fixture.componentRef.setInput('view', 'preview');
      await settle(fixture);
      expect([...page.querySelectorAll('app-template-preview .is-previewed')].map((f) => f.id)).toEqual(['w-licenseCount']);
    });
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests |\[ERROR\] TS[0-9]+" | sed -E "s/ \[plugin.*//" | sort -u | head -4)
~~~~

Expected:

~~~~text
      Tests  2 failed | 1001 passed (1003)
~~~~

- [ ] **Step 3: The previews**

Create `client/src/app/admin/templates/field-preview.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { type FieldTree, form } from '@angular/forms/signals';
import { FieldEditor } from '../../fields/field-editor';
import { FIELD_TYPE_REGISTRY } from '../../fields/field-type';
import type { DraftField } from './draft-model';
import { editField, emptyDraft } from './preview-form';

/**
 * "On the edit page" (the editor sample's): the chosen field drawn by its editor as the edit page will show it, live as
 * its settings change. It is a picture: inert, and hidden from screen readers (the settings above say it all).
 */
@Component({
  selector: 'app-field-preview',
  imports: [FieldEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="k"><h3>On the edit page</h3><span class="live">Live</span></div>
    <div class="win" inert aria-hidden="true">
      @if (control(); as control) {
        <app-field-editor [field]="shown()" [control]="control" />
      }
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-2); padding-top: var(--s-4); border-top: var(--line) solid var(--c-hairline); }
    .k { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2); }
    h3 { font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .live { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .live::before { content: ''; width: var(--s-2); height: var(--s-2); border-radius: 50%; background: var(--c-go); }
    .win { padding: var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-bg); min-width: 0; overflow-x: auto; }
  `,
})
export class FieldPreview {
  private readonly types = inject(FIELD_TYPE_REGISTRY);

  readonly field = input.required<DraftField>();

  protected readonly shown = computed(() => editField(this.field()));

  /** One form, holding the field's empty value under its key: emptied again as the field changes. */
  private readonly model = signal<{ values: Record<string, unknown> }>({ values: {} });
  private readonly form = form(this.model);

  protected readonly control = computed(() => {
    const key = this.field().key || 'field';
    return Object.hasOwn(this.model().values, key) ? (this.form.values as unknown as Record<string, FieldTree<unknown>>)[key]! : null;
  });

  constructor() {
    effect(() => {
      const field = this.field();
      this.model.set({ values: { [field.key || 'field']: emptyDraft(field, this.types) } });
    });
  }
}
~~~~

Create `client/src/app/admin/templates/preview-form.ts`:

~~~~ts
import { Injectable, type Signal, signal } from '@angular/core';
import type { Attachment } from '../../api/types';
import { EditContext, PendingSecrets } from '../../fields/edit-context';
import { type EditField, type FieldTypes, entryOf } from '../../fields/field-type';
import { LEAD_FIELD } from '../../records/record-layout';
import type { EditItem, EditSection } from '../../records/edit/edit-model';
import { type DraftField, type DraftModel, type DraftSection } from './draft-model';

/**
 * What the editors in a preview share (the template editor's): no record, no files, nothing kept. The previews are
 * inert, so nothing is ever sent.
 */
@Injectable()
export class PreviewContext extends EditContext {
  readonly recordId: Signal<string> = signal('');
  readonly recordName: Signal<string> = signal('the new record');
  readonly attachments: Signal<readonly Attachment[]> = signal([]);
  readonly secrets = new PendingSecrets();

  retrySecrets(): void {
    // Nothing is sent from a preview.
  }
}

/** A draft's field as the edit page's editors take it. */
export function editField(field: DraftField, alone = false): EditField {
  return { key: field.key, label: field.label, type: field.type, settings: field.settings, help: field.help || null, required: field.required, alone };
}

/** A field's empty value, as its editor starts from it. */
export function emptyDraft(field: DraftField, types: FieldTypes): unknown {
  return entryOf(types, field.type).toDraft(null, editField(field), types);
}

/** The values of a new record: every field empty. */
export function emptyValues(model: DraftModel, types: FieldTypes): Record<string, unknown> {
  return Object.fromEntries(model.sections.flatMap((s) => s.fields.map((f) => [f.key, emptyDraft(f, types)])));
}

/** The edit page's sections of a new record made from the draft (records/edit/edit-model's `editSections`). */
export function previewSections(model: DraftModel, types: FieldTypes): EditSection[] {
  return model.sections.map((section: DraftSection, i) => {
    const alone = section.fields.length === 1 && entryOf(types, section.fields[0]!.type).layout(editField(section.fields[0]!), types) === 'block';
    return {
      key: section.key,
      title: section.title || 'Untitled section',
      order: (i + 1) * 10,
      local: false,
      items: section.fields.map(
        (field, j): EditItem => ({
          field: { ...editField(field, alone), order: (j + 1) * 10, pinned: field.pinned, source: 'template' },
          layout: field.key === LEAD_FIELD && field.type === 'richText' ? 'wide' : entryOf(types, field.type).layout(editField(field), types),
          local: false,
        }),
      ),
    };
  });
}
~~~~

In `client/src/app/admin/templates/template-page.html`, replace:

~~~~html
          <p class="muted">The preview arrives with the editor’s next part.</p>
~~~~

with:

~~~~html
          <app-template-preview [model]="store.model()" [base]="e.base" [name]="e.template.name" [next]="next()" [selected]="chosen()?.field.key ?? null" />
~~~~

In `client/src/app/admin/templates/template-page.html`, replace:

~~~~html
          <app-type-settings [field]="c.field" [before]="before()" [published]="isFixed()" [problems]="fieldProblems()" (changed)="changeField(c.field.id, { settings: $event })" />
~~~~

with:

~~~~html
          <app-type-settings [field]="c.field" [before]="before()" [published]="isFixed()" [problems]="fieldProblems()" (changed)="changeField(c.field.id, { settings: $event })" />
          <app-field-preview [field]="c.field" />
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
import { TypeSettings } from './type-settings';
~~~~

with:

~~~~ts
import { TypeSettings } from './type-settings';
import { FieldPreview } from './field-preview';
import { PreviewContext } from './preview-form';
import { TemplatePreview } from './template-preview';
import { EditContext } from '../../fields/edit-context';
import { provideFieldTypes } from '../../fields/field-types';
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, FieldDialog, FieldPanel, Icon, NgTemplateOutlet, NoFieldPanel, RouterLink, TemplateHead, TemplateSection, TypeSettings],
  providers: [DraftStore],
~~~~

with:

~~~~ts
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, FieldDialog, FieldPanel, FieldPreview, Icon, NgTemplateOutlet, NoFieldPanel, RouterLink, TemplateHead, TemplatePreview, TemplateSection, TypeSettings],
  providers: [DraftStore, provideFieldTypes(), { provide: EditContext, useClass: PreviewContext }],
~~~~

Create `client/src/app/admin/templates/template-preview.css`:

~~~~css
:host { display: block; border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); background: var(--c-bg); overflow: clip; }
.pframe__strip { display: flex; justify-content: space-between; align-items: center; gap: var(--s-2) var(--s-4); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
.pframe__strip h2 { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.plegend { display: inline-flex; align-items: center; gap: var(--s-3); font-size: var(--fs-xs); color: var(--c-steel); }
.live { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
.live::before { content: ''; width: var(--s-2); height: var(--s-2); border-radius: 50%; background: var(--c-go); }
.pframe__body { padding: var(--s-5); display: flex; flex-direction: column; gap: var(--s-5); }
.phead { display: flex; align-items: center; gap: var(--s-3); padding: var(--s-3) var(--s-4); background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); }
.phead .cls { display: grid; place-items: center; width: var(--cls-md); height: var(--cls-md); border: var(--line-2) dashed var(--c-steel); border-radius: var(--r-1); font: 700 var(--fs-lg)/1 var(--f-label); }
.phead h3 { font: 700 var(--fs-2xl)/1 var(--f-label); }
.phead p { font-size: var(--fs-sm); color: var(--c-steel); }
.pgrid { display: grid; grid-template-columns: minmax(0, 1fr) 220px; gap: var(--s-5); align-items: start; }
.pform { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
.poutline { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); display: flex; flex-direction: column; background: var(--c-raised); border: var(--line) solid var(--c-hairline); border-radius: var(--r-2); }
.poutline h3 { padding: var(--s-2) var(--s-3); border-bottom: var(--line) solid var(--c-hairline); font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.poutline li { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-2); align-items: baseline; padding: var(--s-2) var(--s-3); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
.poutline li:last-child { border-bottom: 0; }
.poutline .n { font-size: var(--fs-xs); color: var(--c-steel); }
@media (max-width: 1100px) { .pgrid { grid-template-columns: minmax(0, 1fr); } .poutline { display: none; } }
@media (max-width: 760px) { .pframe__body { padding: var(--s-3); } }
~~~~

Create `client/src/app/admin/templates/template-preview.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, ElementRef, afterRenderEffect, computed, effect, inject, input, signal } from '@angular/core';
import { type FieldTree, form } from '@angular/forms/signals';
import type { TemplateDefinition } from '../../api/types';
import { FIELD_TYPE_REGISTRY, type FieldMarks } from '../../fields/field-type';
import { EditSectionView } from '../../records/edit/edit-section';
import { type DraftModel, aspects, baseField } from './draft-model';
import { emptyValues, previewSections } from './preview-form';

const NO_STATUS = { errors: 0, todo: 0, edited: false, empty: false };

/**
 * Preview (the admin screens spec 4.3 and the editor sample's view): the edit page of a new record made with the draft,
 * drawn by the edit page's own sections and editors, with what the draft adds and changes marked, and its sections
 * with how many fields each has, and the field chosen in Fields outlined. It is a picture: inert, and nothing typed is
 * saved.
 */
@Component({
  selector: 'app-template-preview',
  imports: [EditSectionView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pframe__strip">
      <h2>Preview · the edit page of a new {{ name() }}</h2>
      <span class="plegend">
        @if (base()) {
          <span class="addmark">New in v{{ next() }}</span><span class="edited">Changed</span>
        }
        <span class="live">Built from the draft</span>
      </span>
    </div>
    <div class="pframe__body" inert>
      <div class="phead">
        <span class="cls" aria-hidden="true">?</span>
        <div>
          <h3>New {{ name() }}</h3>
          <p>{{ name() }} v{{ next() }} (draft) · nothing typed here is saved</p>
        </div>
      </div>
      <div class="pgrid">
        <div class="pform">
          @if (ready()) {
            @for (s of sections(); track s.key; let i = $index) {
              <app-edit-section [section]="s" [number]="number(i)" [values]="values()" [marks]="marks()" [status]="status" [templateName]="name()" />
            }
          }
        </div>
        <div class="poutline">
          <h3 id="pv-sections">Sections</h3>
          <ol aria-labelledby="pv-sections">
            @for (s of model().sections; track s.key; let i = $index) {
              <li><span class="rsec__no">{{ number(i) }}</span><span>{{ s.title || 'Untitled section' }}</span><span class="n">{{ counts()[i] }}</span></li>
            }
          </ol>
        </div>
      </div>
    </div>
  `,
  styleUrl: './template-preview.css',
})
export class TemplatePreview {
  private readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly model = input.required<DraftModel>();
  /** The key of the field chosen in Fields, outlined here. */
  readonly selected = input<string | null>(null);
  readonly base = input<TemplateDefinition | null>(null);
  readonly name = input.required<string>();
  readonly next = input.required<number>();

  protected readonly status = NO_STATUS;
  protected readonly sections = computed(() => previewSections(this.model(), this.types));
  /** One form for the new record: every field empty, emptied again as the draft changes. */
  private readonly record = signal<{ values: Record<string, unknown> }>({ values: {} });
  private readonly form = form(this.record);
  protected readonly values = computed(() => this.form.values as unknown as FieldTree<Record<string, unknown>>);
  /** Every section's fields have their empty values in the form (until then, nothing is drawn). */
  protected readonly ready = computed(() => this.model().sections.every((s) => s.fields.every((f) => Object.hasOwn(this.record().values, f.key))));

  constructor() {
    effect(() => this.record.set({ values: emptyValues(this.model(), this.types) }));
    afterRenderEffect(() => {
      const key = this.selected();
      this.ready();
      for (const field of this.host.nativeElement.querySelectorAll('.field')) {
        field.classList.toggle('is-previewed', !!key && field.id === `w-${key}`);
      }
    });
  }

  /** Each field's marks: required, and new in the draft or changed in it. */
  protected readonly marks = computed(() => {
    const base = this.base();
    const fields = new Map(this.model().sections.flatMap((s) => s.fields.map((f) => [f.key, { field: f, section: s.key }] as const)));
    return (key: string): FieldMarks => {
      const found = fields.get(key);
      const isNew = !!base && !baseField(base, key);
      const changed = !!base && !!found && !isNew && aspects(found.field, found.section, base).length > 0;
      return {
        required: !!found?.field.required,
        local: false,
        edited: false,
        todo: false,
        draft: isNew ? { kind: 'new', text: `New in v${this.next()}` } : changed ? { kind: 'changed', text: 'Changed' } : null,
      };
    };
  });

  /** "2", "6 · 1 new": each section's fields, and how many the draft adds. */
  protected readonly counts = computed(() =>
    this.model().sections.map((s) => {
      const added = this.base() ? s.fields.filter((f) => !baseField(this.base(), f.key)).length : 0;
      return `${s.fields.length}${added > 0 ? ` · ${added} new` : ''}`;
    }),
  );

  protected number(index: number): string {
    return String(index + 1).padStart(2, '0');
  }
}
~~~~

In `client/src/app/fields/editors/editor-base.ts`, replace:

~~~~ts
/** The marks next to a field's label: *, "This record only", "Edited", and "Empty" for a required field still empty. */
~~~~

with:

~~~~ts
/**
 * The marks next to a field's label: *, "This record only", "Edited", "Empty" for a required field still empty, and the
 * template editor's preview marks ("New in v4", "Changed").
 */
~~~~

In `client/src/app/fields/editors/editor-base.ts`, replace:

~~~~ts
        <span class="todo">Empty</span>
~~~~

with:

~~~~ts
        <span class="todo">Empty</span>
      }
      @if (marks.draft; as draft) {
        <span [class]="draft.kind === 'new' ? 'addmark' : 'edited'">{{ draft.text }}</span>
~~~~

In `client/src/app/fields/field-type.ts`, replace:

~~~~ts
 * loaded, and required but still empty (on a record that was just created).
~~~~

with:

~~~~ts
 * loaded, and required but still empty (on a record that was just created); and, in the template editor's preview,
 * whether the draft adds or changes it.
~~~~

In `client/src/app/fields/field-type.ts`, replace:

~~~~ts
  readonly todo: boolean;
~~~~

with:

~~~~ts
  readonly todo: boolean;
  /** The template editor's preview: the field is new in the draft ("New in v4") or changed in it. */
  readonly draft?: { readonly kind: 'new' | 'changed'; readonly text: string } | null;
~~~~

In `client/src/styles/edit.css`, replace:

~~~~css
.field.is-local { border-left: var(--line-2) dashed var(--c-link); padding-left: var(--s-3); }
~~~~

with:

~~~~css
.field.is-local { border-left: var(--line-2) dashed var(--c-link); padding-left: var(--s-3); }
.field.is-previewed { outline: var(--line-2) solid var(--c-amber-line); outline-offset: var(--s-2); border-radius: var(--r-1); }
~~~~

- [ ] **Step 4: Run them and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  1003 passed (1003)
All files pass linting.
                    | Initial total          | 535.20 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open Vended System's Preview, and a field's settings with "On the edit page", in light and dark, wide and at 390 px, beside `template-editor.html#preview`. They should match in layout, words and states; Preview draws the real edit page (Decision 157, plan 3).

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/templates/field-preview.ts client/src/app/admin/templates/preview-form.ts client/src/app/admin/templates/template-page.html client/src/app/admin/templates/template-page.ts client/src/app/admin/templates/template-preview.css client/src/app/admin/templates/template-preview.ts client/src/app/fields/editors/editor-base.ts client/src/app/fields/field-type.ts client/src/styles/edit.css
git add client/src/app/admin/templates/template-page.spec.ts
git commit -q -F - <<'EOF'
feat(client): Preview, the edit page of a new record made with the draft, and each field as the edit page shows it

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Next

Plan 3, `2026-10-09-admin-6b-3-records-and-publish.md`: the Records view, Review and publish, the end-to-end tests and the documents.
