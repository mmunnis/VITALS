# VITALS 6b, plan 3: the Records view, Review and publish, the end-to-end tests and the documents. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The rest of 6b, on plans 1 and 2 (the admin screens spec, section 4.4, and the samples' choices 2 and 6). A template's **Records** view: the records made with it, oldest version first, those on older versions until All, each linking to its "Review template update". **Review and publish** (`/admin/templates/{id}/publish`): the template change notice of the draft, with what each added, removed and changed field does to the records; Publish; and, when someone else published meanwhile, what their version changed and "Bring version N into my draft". After a publish, the template's page on its Records view with the new version filling in. Playwright walks through the spec's journeys (create a template with a section and fields, a table and a link with allowed link types among them, publish it, create a record, edit and publish version 2, and the record behind with its review; someone else publishing first and the merge), with axe in Light and Dark and the keyboard. The README and the design log.

**Architecture:**
- **Records (Task 1):** `admin/templates/template-records.*`; `preferences.service.ts` gains the `templates.records` page size.
- **The review's words (Task 2):** `field-changes.ts` (what changed on a field, in the notice's words) and `review-model.ts` (the notice's rows, effects and head cells, and the newer version's notes).
- **Review and publish (Task 3):** `publish-page.*`, `change-table.ts`, `published-notice.ts`; `admin.routes.ts` gains `templates/:id/publish`; the template's page shows the published notice it is handed (`Handover`).
- **Tests and documents (Tasks 4 and 5):** `e2e/templates.spec.ts` (new), `accessibility.spec.ts` and `screens.spec.ts`; `README.md` and `docs/design-log.md`.

**Tech Stack:** Angular 22, Vitest, Playwright with axe, as before. No new package.

**Spec:** the admin screens spec, `docs/superpowers/specs/2026-10-08-vitals-admin-screens-design.md`, sections 4.4, 4.6 and 4.7. **Samples (approved by Michael on 2026-10-09):** `docs/design-samples/admin-6b/publish.html` (the review, someone else published first, brought in, published, an Interface's components behind) and `template-editor.html#records`. **Plans 1 and 2:** `2026-10-09-admin-6b-1-api.md` and `2026-10-09-admin-6b-2-list-and-editor.md` (Decisions 134 to 150).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| Records on older versions listed after a publish (record, system, version) with links; no bulk upgrade (spec 4.1 and 4.4, choice 6) | Task 1, Decision 151 |
| Records view by version, oldest first, filtered to older versions; linked from the register's counts (choice 6) | Task 1 (the register's links are plan 2's), Decision 151 |
| Review first: fields added, removed, renamed and changed, with what each does to records (spec 4.4) | Tasks 2 and 3, Decision 152 |
| Publish makes the next version; new records use it; existing records offer the update (spec 4.4) | Task 3, Decisions 152 and 154 |
| Someone else published first: Publish refuses and offers "Bring version N into my draft"; the draft's changes win; it publishes as the next version (spec 4.4, choice 2) | Task 3, Decision 153 |
| Playwright: create a template, add a section and fields of several types, publish, create a record, edit and publish version 2, the record offers the update; axe in light and dark (spec 4.7) | Task 4, Decision 155 |
| Playwright extras from the brief: a table and a link with allowed types; the record listed behind and its review; the someone-else-published merge; the keyboard | Task 4, Decision 155 |
| Lazy-loaded screens; the budgets (the brief) | Tasks 1 and 3, Decision 156 |
| Screens match the approved samples in light, dark and at 390 px (the brief) | Tasks 1 and 3; differences in Decision 157 |
| An independent review of the plans and code while they were written (the brief) | Decision 158 |
| The README and the design log | Task 5 |
| Exit criteria are the plans' own checks: no review rounds, no screenshot sign-off (Michael, 2026-10-05) | "6b exit criteria" |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plan 2's (144 to 150). Task 5 records 134 to 158 in `docs/design-log.md`.

151. **The Records view** (Task 1). `?view=records` on a template's page: the register's strip (the template, "Each record moves to v3 when its editor accepts the update", how many), how many are on older versions, and On older versions or All (oldest version first, then by name). Each row has the class (a system) or the template's code (a component), the name with its class and owner or the template's name, the system a component is part of, its version tag ("v2 · 1 behind", in amber, or "current"), its last change and who made it, and Review update (to its "Review template update") or Open. Pages of 10, 25 or 50, remembered (`pageSizes.templates.records`). A template not yet published says nobody can choose it yet; with nothing behind, that every record is on the current version. *Why:* spec 4.4, choice 6 and the samples' Records view.
152. **Review and publish** (Tasks 2 and 3). `/admin/templates/{id}/publish` is the record's template change notice turned to the template: the version pair (from, to, the draft dashed), what the new version changes and that records stay until each one's editor accepts; the head's cells (fields added, with how many in a new section; removed, with how many records keep a value; changed, renamed, moved, with new settings; records offered it, by version); "No system loses a value"; a table each for fields added (where, and what it is: a list of contacts, a table's columns, the allowed link types, pinned, required), removed and changed (each change before, struck, and after: label, section, help, required, pinned, type, and each type's settings in words, new columns marked), each with what it does to the records, from the review (starts empty, takes over a record's own field with its value, moves to those records only, values stay, a value to fix afterwards); then what publishing does. A draft with problems isn't published: the page lists them and links back. Publish sends the stamp the review read. *Why:* spec 4.4 and the publish sample.
153. **Someone else published first** (Task 3). When the review has a newer version, or Publish is refused for one, the page says who published which version when ("after you started this draft"; and, after a refused Publish, that nothing was published), shows "What Sam's version 4 changed" with what bringing it in does to the draft (not in your draft, both kept, yours kept, removed in version 4, kept in your draft), and holds Publish back until "Bring version 4 into my draft". Once brought in, the page reads the review again: a notice says the draft now includes their version and publishes as the next, with a toast. A Publish refused because the draft was saved meanwhile reads the review again and says so. *Why:* choice 2 and the publish sample.
154. **After publishing** (Task 3). The template's page opens on Records, handed the versions in memory (`Handover`, never the address), with a notice: the new version filling in, "Version 4 of Vended System is published", how many records are behind and that nothing on them has changed yet, and Start a new draft. The head's revision pair fills in too. *Why:* the publish sample's last state.
155. **The end-to-end tests** (Task 4). An Administrator creates Cloud Service (a draft), adds Operations, a text field, a table with a number column and a "Link to a system" that allows only Depends on, moves along the views with the arrow keys, sees Preview, reviews and publishes version 1; a system made with it offers only Depends on; version 2 renames a field and adds one, and the review counts them and the system on version 1; the system is listed behind on Records and its "Review template update" shows the change. Then Courier Service (made and published through the API) gets a draft renaming a field while Sam Whitaker, another Administrator, publishes version 2 through the API (a field added, the help of the renamed one changed): the review says so, shows Sam's changes and holds Publish back; Bring version 2 in keeps the rename and takes Sam's help, and the draft publishes as version 3 with the keyboard. axe checks the review, the conflict and the published page in Light and Dark; `accessibility.spec.ts` checks the list, a field's settings, Preview and Records, and `screens.spec.ts` takes their pictures. *Why:* spec 4.7 and the brief.
156. **The bundle** (Tasks 1 and 3). The template pages load when first opened, each made of small components so each component's styles stay under 4 kB; the first screen's bundle stays at 535.2 kB of 550 kB. *Why:* the budgets.
157. **Where the screens differ from the samples.** Publish and Review and publish show a tick, not a stamp (the app has no stamp icon). Preview draws the real edit page, so a list of servers and the Long description look as they do there, not as the sample drew them. The review's words are general where the sample's were written for its data ("An empty list, until each system's editor adds contacts"; "Every value fits the new settings" where the sample named the largest value; "Nothing to keep"). The brought-in notice says "Where you both changed the same thing, yours stays" rather than listing each field. The template's head doesn't bold its numbers. *Why:* saying only what VITALS knows, and the components the app already has.
158. **An independent review read the screens' code as it was written** (its first round read plan 1's, Decision 142). It found that relabelling a core field in a template not yet published rewrote its key; that Try again after a failed load did nothing; that a draft that couldn't start said nothing and then asked before leaving; that a save refused because the template was archived said the draft was published or discarded; that renaming the template read the draft again over unsaved changes; that an archived template's draft still offered Review and publish; that a section holding only removed fields could be removed, taking their Put back with it; that a new field could take a removed field's key, and its values, with only a warning; that a cancelled drag kept dragging; that a save waiting behind another was sent again after a conflict; that the save bar's whole status was a live region; and that discarding asked before leaving. Each is fixed in plan 2's task it belongs to. Accepted for now, for Michael to confirm: a key's help says it is fixed "once version 4 is published", as the sample does, though a version someone else publishes meanwhile makes the draft version 5. *Why:* the brief (one review while the plans are written; no rounds after, Michael's 2026-10-05 rule).

## Conventions for every task

- Plans 1 and 2 come first, on the same branch (`feature/admin-6b`). Plans 1 to 3 are one pull request; "Status at merge", at the end of this plan, is filled in when it merges.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH`, after `npm ci` in `client/`. Commit trailers name the model that wrote the commit (the plans show `Claude Opus 5.5`; put your own).
- The client's tests run in Node with jsdom (`npm test`): a spec that imports a file not yet written fails the whole run, so a task's "see them fail" step shows the first compile errors.
- `npm run build` must stay free of warnings: the first screen's bundle under 550 kB, each component's styles under 4 kB.
- The end-to-end tests need ports 5180 and 4200 free, or `VITALS_E2E_API_PORT` and `VITALS_E2E_WEB_PORT` set to free ones (README, "The Angular client").
- **Counts at the start** (after plan 2): Email 30, Search 112, Export 191, Core 595, Data 973, Api 984 tests; the client 1003; Playwright 126.

## File map (created or changed in this plan)

```
client/src/app/admin/templates/template-records.* (new),
  preferences/preferences.service.ts                                         Records (Task 1)
client/src/app/admin/templates/field-changes.ts, review-model.ts (new),
  testing.ts                                                                 the review's words (Task 2)
client/src/app/admin/templates/publish-page.*, change-table.ts,
  published-notice.ts (new), template-page.*, admin/admin.routes.ts          Review and publish (Task 3)
client/e2e/templates.spec.ts (new), accessibility.spec.ts, screens.spec.ts  end to end (Task 4)
README.md, docs/design-log.md                                                Task 5
```

---

### Task 1: A template's Records view

Decision 151. `TemplateRecords` lists the records made with a template by version from `GET templates/{id}/records`, filtered to older versions until All, paged and remembered; the template's page shows it on `?view=records`.

**Files:**
- Create: `client/src/app/admin/templates/template-records.css`, `client/src/app/admin/templates/template-records.html`, `client/src/app/admin/templates/template-records.ts`
- Modify: `client/src/app/admin/templates/template-page.html`, `client/src/app/admin/templates/template-page.ts`, `client/src/app/preferences/preferences.service.ts`
- Test: `client/src/app/admin/templates/template-page.spec.ts`, `client/src/app/admin/templates/template-records.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/admin/templates/template-page.spec.ts`, replace:

~~~~ts
import { provideFieldTypes } from '../../fields/field-types';
~~~~

with:

~~~~ts
import { provideFieldTypes } from '../../fields/field-types';
import { PreferencesService } from '../../preferences/preferences.service';
~~~~

In `client/src/app/admin/templates/template-page.spec.ts`, replace:

~~~~ts
import { editorOf } from './testing';
~~~~

with:

~~~~ts
import { editorOf, templateRecord, templateRecords } from './testing';
~~~~

In `client/src/app/admin/templates/template-page.spec.ts`, replace:

~~~~ts
        FIXED_UPLOAD_LIMITS,
~~~~

with:

~~~~ts
        FIXED_UPLOAD_LIMITS,
        { provide: PreferencesService, useValue: { pageSize: (_list: string, fallback: number) => fallback, setPageSize: vi.fn() } },
~~~~

In `client/src/app/admin/templates/template-page.spec.ts`, replace:

~~~~ts

  describe('Preview', () => {
~~~~

with:

~~~~ts

  it('lists the records made with the template on Records', async () => {
    const fixture = TestBed.createComponent(TemplatePage);
    fixture.componentRef.setInput('id', id);
    fixture.componentRef.setInput('view', 'records');
    TestBed.tick();
    http.expectOne({ method: 'GET', url }).flush(editorOf());
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
    http.expectOne(`/api/v1/templates/${id}/records?page=1&pageSize=25&olderThan=3`).flush(templateRecords([templateRecord()], { allRecords: 7, onOlderVersions: 2 }));
    await settle(fixture);
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('#view')!.getAttribute('aria-labelledby')).toBe('tab-records');
    expect(words(page.querySelector('app-template-records [role=status]'))).toBe('2 on older versions · oldest first');
    expect(words(page.querySelector('app-template-records tbody tr .rrow__name'))).toBe('Courtroom Recording');
  });

  describe('Preview', () => {
~~~~

Create `client/src/app/admin/templates/template-records.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { TemplateRecords as RecordsPage, TemplateRegisterItem } from '../../api/types';
import { PreferencesService } from '../../preferences/preferences.service';
import { SEEDED_TEMPLATES } from '../../shared/template-codes';
import { ToastService } from '../../shared/toast.service';
import { words } from '../../testing';
import { at } from '../testing';
import { TemplateRecords } from './template-records';
import { registerItem, templateRecord, templateRecords } from './testing';

describe('TemplateRecords', () => {
  const show = vi.fn();
  const setPageSize = vi.fn();
  let http: HttpTestingController;
  const url = `/api/v1/templates/${SEEDED_TEMPLATES.vendedSystem}/records`;

  const OLDER = [templateRecord(), templateRecord({ id: 'r-fleetwise', name: 'Fleetwise Maintenance', classCode: 'C', ownerName: 'Rob Tanaka', updatedAt: at(9, 18, 9, 0, 2025), updatedBy: 'Rob Tanaka' })];
  const CURRENT = templateRecord({ id: 'r-harbor', name: 'Harbor HR', ownerName: 'Dana Whitfield', templateVersion: 3, updatedAt: at(9, 30), updatedBy: 'Marcus Lee' });

  beforeEach(() => {
    show.mockClear();
    setPageSize.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: PreferencesService, useValue: { pageSize: (_list: string, fallback: number) => fallback, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function render(template: TemplateRegisterItem = registerItem(), page?: RecordsPage, query = `${url}?page=1&pageSize=25&olderThan=3`) {
    const fixture = TestBed.createComponent(TemplateRecords);
    fixture.componentRef.setInput('template', template);
    TestBed.tick();
    if (page) {
      http.expectOne(query).flush(page);
      await fixture.whenStable();
    }

    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  async function answer(fixture: ComponentFixture<TemplateRecords>, query: string, page: RecordsPage): Promise<void> {
    TestBed.tick();
    http.expectOne(query).flush(page);
    await fixture.whenStable();
  }

  const rowsOf = (element: HTMLElement) => [...element.querySelectorAll('tbody tr')].map((r) => words(r));

  it('lists the records on older versions, oldest first, each linking to its update', async () => {
    const { element } = await render(registerItem(), templateRecords(OLDER, { allRecords: 7, onOlderVersions: 2 }));

    expect(words(element.querySelector('.reg__strip'))).toBe('VITALS · Vended System · Records by version Each record moves to v3 when its editor accepts the update 7 systems');
    expect(words(element.querySelector('[role=status]'))).toBe('2 on older versions · oldest first');
    expect(words(element.querySelector('.vfilter'))).toBe('On older versions 2 All 7');
    expect(rowsOf(element)).toEqual([
      'A Courtroom Recording Class A · Ana Okafor v2 1 behind Jul 10, 2026 by Ana Okafor Review update on Courtroom Recording',
      'C Fleetwise Maintenance Class C · Rob Tanaka v2 1 behind Sep 18, 2025 by Rob Tanaka Review update on Fleetwise Maintenance',
    ]);
    expect(element.querySelector('.t-act a')!.getAttribute('href')).toBe('/systems/r-courtroom/template-update');
    expect(words(element.querySelector('.reg__foot'))).toBe('There’s no bulk upgrade. Each record shows “Review template update” until its editor accepts it. Show 10 25 50 Saved');
    expect(element.querySelector('app-pager')).toBeNull();
  });

  it('lists every record with All, a current one opening the record itself', async () => {
    const { fixture, element } = await render(registerItem(), templateRecords(OLDER, { allRecords: 3, onOlderVersions: 2 }));

    element.querySelectorAll<HTMLButtonElement>('.vfilter button')[1]!.click();
    await answer(fixture, `${url}?page=1&pageSize=25`, templateRecords([...OLDER, CURRENT], { onOlderVersions: 2 }));

    expect(element.querySelectorAll('.vfilter button')[1]!.getAttribute('aria-pressed')).toBe('true');
    expect(words(element.querySelector('[role=status]'))).toBe('3 systems · oldest version first');
    expect(rowsOf(element)[2]).toBe('A Harbor HR Class A · Dana Whitfield v3 current Sep 30, 2026 by Marcus Lee Open Harbor HR');
    expect(element.querySelectorAll('.t-act a')[2]!.getAttribute('href')).toBe('/systems/r-harbor');
  });

  it('shows the system each component is part of', async () => {
    const template = registerItem({ id: SEEDED_TEMPLATES.interface, name: 'Interface', appliesTo: 'component', currentVersion: 2 });
    const component = templateRecord({ id: 'c-payroll', kind: 'component', name: 'Payroll export feed', classCode: null, ownerName: null, system: { id: 'r-harbor', name: 'Harbor HR', classCode: 'A' }, templateVersion: 1 });
    const { element } = await render(template, templateRecords([component], { currentVersion: 2, onOlderVersions: 1 }), `/api/v1/templates/${SEEDED_TEMPLATES.interface}/records?page=1&pageSize=25&olderThan=2`);

    expect([...element.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Kind', 'Component', 'Part of', 'On version', 'Last changed', 'Open']);
    expect(rowsOf(element)).toEqual(['IFC Payroll export feed Interface A Harbor HR v1 1 behind Jul 10, 2026 by Ana Okafor Review update on Payroll export feed']);
    expect(element.querySelector('.syslink a')!.getAttribute('href')).toBe('/systems/r-harbor');
    expect(element.querySelector('.t-act a')!.getAttribute('href')).toBe('/components/c-payroll/template-update');
  });

  it('says when every record is on the current version, or none uses the template yet', async () => {
    const current = await render(registerItem(), templateRecords([], { allRecords: 5, onOlderVersions: 0 }));
    expect(words(current.element.querySelector('.regmsg__body'))).toBe('Every system is on version 3 Nothing is waiting for an update.');

    const unused = await render(registerItem({ records: [] }), templateRecords([], { allRecords: 0, onOlderVersions: 0 }));
    expect(words(unused.element.querySelector('.regmsg__body'))).toBe('No system uses Vended System yet New systems made with it are listed here, with the version each is on.');
  });

  it('says nobody can choose a template not yet published, without asking for its records', async () => {
    const { fixture, element } = await render(registerItem({ currentVersion: 0, publishedAt: null, publishedBy: null, records: [] }));
    await fixture.whenStable();

    expect(words(element.querySelector('.regmsg__body'))).toBe('No records yet Nobody can choose Vended System until you publish version 1.');
    expect(element.querySelector('.vfilter')).toBeNull();
  });

  it('pages through many records and remembers how many a page shows', async () => {
    const { fixture, element } = await render(registerItem(), templateRecords(OLDER, { total: 40, allRecords: 40, onOlderVersions: 40 }));
    expect(words(element.querySelector('.pager__pos'))).toBe('1–25 of 40');

    element.querySelector<HTMLButtonElement>('[aria-label="Page 2"]')!.click();
    await answer(fixture, `${url}?page=2&pageSize=25&olderThan=3`, templateRecords(OLDER, { total: 40, page: 2, allRecords: 40, onOlderVersions: 40 }));
    expect(words(element.querySelector('.pager__pos'))).toBe('26–40 of 40');

    const size = element.querySelector<HTMLSelectElement>('[aria-label="Records per page"]')!;
    size.value = '50';
    size.dispatchEvent(new Event('change'));
    await answer(fixture, `${url}?page=1&pageSize=50&olderThan=3`, templateRecords(OLDER, { total: 40, pageSize: 50, allRecords: 40, onOlderVersions: 40 }));

    expect(setPageSize).toHaveBeenCalledWith('templates.records', 50);
    expect(show).toHaveBeenCalledWith('Showing 50 records a page. VITALS remembers this for you.');
    expect(element.querySelector('app-pager')).toBeNull();
  });

  it('says when the records didn’t load, and tries again', async () => {
    const { fixture, element } = await render();
    http.expectOne(`${url}?page=1&pageSize=25&olderThan=3`).flush({ title: 'Boom' }, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    expect(words(element.querySelector('[role=alert] h3'))).toBe('The records didn’t load');

    element.querySelector<HTMLButtonElement>('[role=alert] .btn')!.click();
    await answer(fixture, `${url}?page=1&pageSize=25&olderThan=3`, templateRecords(OLDER));
    expect(rowsOf(element)).toHaveLength(2);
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
✘ [ERROR] TS2307: Cannot find module './template-records' or its corresponding type declarations.
~~~~

- [ ] **Step 3: The Records view**

In `client/src/app/admin/templates/template-page.html`, replace:

~~~~html
          <p class="muted">The records arrive with the editor’s next part.</p>
~~~~

with:

~~~~html
          <app-template-records [template]="e.template" />
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
import { TemplatePreview } from './template-preview';
~~~~

with:

~~~~ts
import { TemplatePreview } from './template-preview';
import { TemplateRecords } from './template-records';
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, FieldDialog, FieldPanel, FieldPreview, Icon, NgTemplateOutlet, NoFieldPanel, RouterLink, TemplateHead, TemplatePreview, TemplateSection, TypeSettings],
~~~~

with:

~~~~ts
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, FieldDialog, FieldPanel, FieldPreview, Icon, NgTemplateOutlet, NoFieldPanel, RouterLink, TemplateHead, TemplatePreview, TemplateRecords, TemplateSection, TypeSettings],
~~~~

Create `client/src/app/admin/templates/template-records.css`:

~~~~css
:host { display: block; --col-over: 176px; --col-owhen: 160px; --col-oopen: 132px; --col-osys: 220px; }
.otab col.c-over { width: var(--col-over); }
.otab col.c-owhen { width: var(--col-owhen); }
.otab col.c-oopen { width: var(--col-oopen); }
.otab col.c-osys { width: var(--col-osys); }
.otab .spine__v { font-size: var(--fs-2xl); }
.otab .spine__code { display: block; font: 700 var(--fs-md)/1 var(--f-label); letter-spacing: var(--tracking-label); }
.otab .rrow__name a { font-size: var(--fs-lg); }
.otab .t-act { text-align: right; }
.otab .t-act a, .syslink a { position: relative; z-index: 1; }
.otab .t-act a { font-weight: 600; white-space: nowrap; }
.uname { display: block; margin-top: var(--s-0); font-size: var(--fs-sm); color: var(--c-steel); }
.seen { font-variant-numeric: tabular-nums; }
.seen small { display: block; font-size: var(--fs-xs); color: var(--c-steel); }
.vtag > span:first-child { min-width: var(--s-6); justify-content: center; text-transform: none; }
.vtag--old { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
.vtag--old > span + span { border-left-color: var(--c-amber-line); }
.vfilter { display: flex; gap: var(--s-1); flex-wrap: wrap; margin-left: auto; }
.vfilter button { display: inline-flex; align-items: center; gap: var(--s-2); height: var(--control-h-sm); padding: 0 var(--s-2); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-ink); font-size: var(--fs-sm); font-weight: 600; }
.vfilter button small { font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); }
.vfilter button:hover { border-color: var(--c-ink); }
.vfilter button[aria-pressed='true'] { background: var(--c-block); border-color: var(--c-block); color: var(--c-on-block); }
.vfilter button[aria-pressed='true'] small { color: var(--c-on-block-dim); }
.syslink { display: inline-flex; align-items: center; gap: var(--s-2); }
.syslink .cls { width: var(--icon-md); height: var(--icon-md); font-size: var(--fs-sm); }
.syslink a { font-weight: 600; }
.saved { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.saved::before { content: ''; width: var(--lamp); height: var(--lamp); border-radius: var(--r-1); background: var(--c-go); }
.recs__loading { padding: var(--s-5); }
@media (max-width: 760px) {
  .otab .rrow { grid-template-columns: var(--spine-w-sm) minmax(0, 1fr) auto; }
  .otab .rrow > .spine { grid-row: 1 / span 3; }
  .otab .rrow .col-name { grid-column: 2 / 4; padding-top: var(--s-3) !important; }
  .otab .rrow .col-osys { grid-column: 2 / 4; }
  .otab .rrow .col-over { grid-column: 2; padding-bottom: var(--s-3) !important; }
  .otab .rrow .col-owhen { display: none !important; }
  .otab .rrow .t-act { grid-column: 3; align-self: end; padding-bottom: var(--s-3) !important; }
  .otab .rrow td[data-label]::before { content: attr(data-label); display: block; margin-bottom: var(--s-0); font: 600 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
  .vfilter { margin-left: 0; }
}
~~~~

Create `client/src/app/admin/templates/template-records.html`:

~~~~html
@let t = template();
<section class="reg" aria-labelledby="recs-t">
  <div class="reg__strip" aria-hidden="true">
    <span>VITALS · {{ t.name }} · Records by version</span>
    @if (t.currentVersion > 0) {
      <span>Each record moves to v{{ t.currentVersion }} when its editor accepts the update</span>
    }
    <span>{{ shown()?.allRecords ?? 0 }} {{ unit()[1] }}</span>
  </div>
  <h2 class="sr-only" id="recs-t">{{ components() ? 'Components' : 'Systems' }} made with {{ t.name }}</h2>

  @if (t.currentVersion === 0) {
    <div class="regmsg">
      <span class="slot" aria-hidden="true">0</span>
      <div class="regmsg__body">
        <h3>No records yet</h3>
        <p>Nobody can choose {{ t.name }} until you publish version 1.</p>
      </div>
    </div>
  } @else if (failure(); as failure) {
    <div class="regmsg">
      <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
      <div class="regmsg__body" role="alert">
        <h3>The records didn’t load</h3>
        <p>{{ failure }}</p>
        <div class="actions"><button class="btn" type="button" (click)="list.reload()"><app-icon name="retry" />Try again</button></div>
      </div>
    </div>
  } @else if (shown(); as p) {
    <div class="reg__status">
      @if (status(); as s) {
        <p role="status"><strong>{{ s.count }}</strong> · {{ s.rest }}</p>
      }
      <div class="vfilter" role="group" aria-label="Which records">
        <button type="button" [attr.aria-pressed]="filter() === 'older'" (click)="show('older')">On older versions <small>{{ p.onOlderVersions }}</small></button>
        <button type="button" [attr.aria-pressed]="filter() === 'all'" (click)="show('all')">All <small>{{ p.allRecords }}</small></button>
      </div>
    </div>

    @if (rows().length === 0) {
      <div class="regmsg">
        @if (p.allRecords === 0) {
          <span class="slot" aria-hidden="true">0</span>
          <div class="regmsg__body">
            <h3>No {{ unit()[0] }} uses {{ t.name }} yet</h3>
            <p>New {{ unit()[1] }} made with it are listed here, with the version each is on.</p>
          </div>
        } @else {
          <span class="slot" aria-hidden="true"><app-icon name="check" size="md" /></span>
          <div class="regmsg__body">
            <h3>Every {{ unit()[0] }} is on version {{ p.currentVersion }}</h3>
            <p>Nothing is waiting for an update.</p>
          </div>
        }
      </div>
    } @else {
      <table class="rtab otab">
        <caption class="sr-only">{{ components() ? 'Components' : 'Systems' }} made with {{ t.name }}</caption>
        <colgroup>
          <col class="c-cls" /><col />
          @if (components()) {
            <col class="c-osys" />
          }
          <col class="c-over" /><col class="c-owhen" /><col class="c-oopen" />
        </colgroup>
        <thead>
          <tr>
            <th scope="col" class="th-cls">{{ components() ? 'Kind' : 'Class' }}</th>
            <th scope="col">{{ components() ? 'Component' : 'System' }}</th>
            @if (components()) {
              <th scope="col">Part of</th>
            }
            <th scope="col">On version</th>
            <th scope="col">Last changed</th>
            <th scope="col"><span class="sr-only">Open</span></th>
          </tr>
        </thead>
        <tbody>
          @for (row of rows(); track row.record.id) {
            <tr class="rrow">
              <td class="spine" aria-hidden="true">
                @if (components()) {
                  <span class="spine__code">{{ code() }}</span>
                } @else {
                  <span class="spine__v">{{ row.record.classCode ?? '–' }}</span>
                }
              </td>
              <th scope="row" class="col-name">
                <span class="rrow__name"><a [routerLink]="row.link">{{ row.record.name }}</a></span>
                <span class="uname uname__role">{{ row.sub }}</span>
              </th>
              @if (components()) {
                <td class="col-osys" data-label="Part of">
                  @if (row.record.system; as system) {
                    <span class="syslink"><span class="cls" aria-hidden="true">{{ system.classCode ?? '–' }}</span><a [routerLink]="['/systems', system.id]">{{ system.name }}</a></span>
                  }
                </td>
              }
              <td class="col-over" data-label="On version">
                <span class="stag vtag" [class.vtag--old]="row.behind > 0"><span>v{{ row.record.templateVersion }}</span><span>{{ row.behind > 0 ? row.behind + ' behind' : 'current' }}</span></span>
              </td>
              <td class="col-owhen seen" data-label="Last changed">{{ row.when }}<small>by {{ row.record.updatedBy }}</small></td>
              <td class="t-act">
                @if (row.behind > 0) {
                  <a [routerLink]="row.link">Review update<span class="sr-only"> on {{ row.record.name }}</span></a>
                } @else {
                  <a [routerLink]="row.link">Open<span class="sr-only"> {{ row.record.name }}</span></a>
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
    }

    <div class="reg__foot">
      <span>There’s no bulk upgrade. Each record shows “Review template update” until its editor accepts it.</span>
      <div class="pfoot__end">
        @if (p.total > pageSize()) {
          <span class="pager__pos">{{ position() }}</span>
          <app-pager [page]="page()" [pageSize]="pageSize()" [total]="p.total" [sizeChoice]="false" label="Record pages" (pageChange)="page.set($event)" />
        }
        <label class="rpp">Show
          <span class="select select--sm">
            <select aria-label="Records per page" (change)="setPageSize($event)">
              @for (size of sizes; track size) {
                <option [value]="size" [selected]="size === pageSize()">{{ size }}</option>
              }
            </select>
            <app-icon name="down" size="xs" />
          </span>
        </label>
        <span class="saved" title="Remembered for you">Saved</span>
      </div>
    </div>
  } @else {
    <p class="muted recs__loading" role="status">Loading the records…</p>
  }
</section>
~~~~

Create `client/src/app/admin/templates/template-records.ts`:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, linkedSignal, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { type TemplateRecord, type TemplateRecords as RecordsPage, type TemplateRegisterItem, apiBase } from '../../api/types';
import { PreferencesService } from '../../preferences/preferences.service';
import { Icon } from '../../shared/icon';
import { Pager } from '../../shared/pager';
import { loadFailure } from '../../shared/problems';
import { templateCode } from '../../shared/template-codes';
import { ToastService } from '../../shared/toast.service';
import { longDate } from '../admin-words';
import { unitOf } from './template-words';

/** Records per page on a template's Records view. */
export const RECORD_PAGE_SIZES: readonly number[] = [10, 25, 50];

/** Which records the view lists. */
export type RecordsFilter = 'older' | 'all';

interface Row {
  readonly record: TemplateRecord;
  readonly link: readonly string[];
  readonly behind: number;
  readonly sub: string;
  readonly when: string;
}

/**
 * A template's Records view (the admin screens spec 4.4 and 4.6, choice 6; the editor sample's "Records by version"):
 * the records made with it, oldest version first, filtered to those on older versions until All is chosen. Each links
 * to its "Review template update" page when it is behind, or to itself when it is current. There's no bulk upgrade.
 * Records per page are remembered (`pageSizes.templates.records`).
 */
@Component({
  selector: 'app-template-records',
  imports: [Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './template-records.html',
  styleUrl: './template-records.css',
})
export class TemplateRecords {
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);

  readonly template = input.required<TemplateRegisterItem>();

  protected readonly sizes = RECORD_PAGE_SIZES;
  protected readonly filter = signal<RecordsFilter>('older');
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('templates.records', 25));
  protected readonly page = linkedSignal({ source: () => [this.filter(), this.pageSize(), this.template().currentVersion], computation: () => 1 });

  protected readonly unit = computed(() => unitOf(this.template().appliesTo));
  protected readonly components = computed(() => this.template().appliesTo === 'component');
  protected readonly code = computed(() => templateCode(this.template().id, this.template().name));

  protected readonly list = httpResource<RecordsPage>(() =>
    this.template().currentVersion > 0
      ? {
          url: `${apiBase}/templates/${this.template().id}/records`,
          params: { page: this.page(), pageSize: this.pageSize(), ...(this.filter() === 'older' ? { olderThan: this.template().currentVersion } : {}) },
        }
      : undefined,
  );

  /** The page on screen: the last that arrived, so the rows stay while the next one loads. */
  protected readonly shown = linkedSignal<RecordsPage | undefined, RecordsPage | undefined>({
    source: () => (this.list.hasValue() ? this.list.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  protected readonly failure = computed(() => (this.list.error() ? loadFailure(this.list.error()) : null));

  protected readonly rows = computed<Row[]>(() => {
    const page = this.shown();
    if (!page) {
      return [];
    }

    return page.items.map((record) => {
      const base = record.kind === 'system' ? '/systems' : '/components';
      const behind = page.currentVersion - record.templateVersion;
      return {
        record,
        behind,
        link: behind > 0 ? [base, record.id, 'template-update'] : [base, record.id],
        sub: record.kind === 'system' ? [`Class ${record.classCode ?? '–'}`, record.ownerName].filter(Boolean).join(' · ') : this.template().name,
        when: longDate(new Date(record.updatedAt)),
      };
    });
  });

  /** "2 on older versions · oldest first", "7 systems · oldest version first". */
  protected readonly status = computed(() => {
    const page = this.shown();
    if (!page) {
      return null;
    }

    return this.filter() === 'older'
      ? { count: `${page.onOlderVersions} on older ${page.onOlderVersions === 1 ? 'version' : 'versions'}`, rest: 'oldest first' }
      : { count: `${page.allRecords} ${page.allRecords === 1 ? this.unit()[0] : this.unit()[1]}`, rest: 'oldest version first' };
  });

  /** "1–25 of 40". */
  protected readonly position = computed(() => {
    const total = this.shown()?.total ?? 0;
    const from = (this.page() - 1) * this.pageSize() + 1;
    return total === 0 ? '' : `${from}–${Math.min(total, this.page() * this.pageSize())} of ${total}`;
  });

  constructor() {
    // The pager doesn't keep the page in range when the total shrinks.
    effect(() => {
      const total = this.shown()?.total;
      if (total !== undefined) {
        const last = Math.max(1, Math.ceil(total / this.pageSize()));
        if (untracked(this.page) > last) {
          this.page.set(last);
        }
      }
    });
  }

  protected show(filter: RecordsFilter): void {
    this.filter.set(filter);
  }

  protected setPageSize(event: Event): void {
    const size = Number((event.target as HTMLSelectElement).value);
    this.pageSize.set(size);
    this.preferences.setPageSize('templates.records', size);
    this.toasts.show(`Showing ${size} records a page. VITALS remembers this for you.`);
  }
}
~~~~

In `client/src/app/preferences/preferences.service.ts`, replace:

~~~~ts
export type ListKey = 'systems' | 'knowledge' | 'search' | 'reminders.log' | 'users' | DashboardPanelKey;
~~~~

with:

~~~~ts
export type ListKey = 'systems' | 'knowledge' | 'search' | 'reminders.log' | 'users' | 'templates.records' | DashboardPanelKey;
~~~~

- [ ] **Step 4: Run them and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  1011 passed (1011)
All files pass linting.
                    | Initial total          | 535.20 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open a template's Records view with On older versions and All, a system template's and a component template's, in light and dark, wide and at 390 px, beside `template-editor.html#records` and `publish.html#older-interface`. They should match in layout, words and states; the differences the plans choose are Decision 157's.

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/templates/template-page.html client/src/app/admin/templates/template-page.ts client/src/app/admin/templates/template-records.css client/src/app/admin/templates/template-records.html client/src/app/admin/templates/template-records.ts client/src/app/preferences/preferences.service.ts
git add client/src/app/admin/templates/template-page.spec.ts client/src/app/admin/templates/template-records.spec.ts
git commit -q -F - <<'EOF'
feat(client): a template's Records view: the records by version, those behind first

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: The review's words

Decision 152. `field-changes.ts` says what changed on a field in the notice's words; `review-model.ts` turns the API's review into the notice's head cells and rows, each with what it does to the records, and a newer version's notes into what bringing it in does to the draft.

**Files:**
- Create: `client/src/app/admin/templates/field-changes.ts`, `client/src/app/admin/templates/review-model.ts`
- Test: `client/src/app/admin/templates/review-model.spec.ts`, `client/src/app/admin/templates/testing.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/admin/templates/review-model.spec.ts`:

~~~~ts
import { TestBed } from '@angular/core/testing';
import { FIELD_TYPE_REGISTRY } from '../../fields/field-type';
import { provideFieldTypes } from '../../fields/field-types';
import type { AttributeChange } from './field-changes';
import { type ReviewContext, type ReviewRow, mergeRows, reviewChanges } from './review-model';
import { REVIEW_BASE, SAMS_V4, field, reviewOf } from './testing';

const LABELS: Readonly<Record<string, string>> = { 'depends-on': 'Depends on', 'integrates-with': 'Integrates with' };

describe('reviewChanges', () => {
  let context: ReviewContext;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideFieldTypes()] });
    context = { linkLabel: (code) => LABELS[code] ?? code, types: TestBed.inject(FIELD_TYPE_REGISTRY) };
  });

  const said = (row: ReviewRow) => ({
    row: `${row.mark} ${row.code} ${row.label} · ${row.meta.join(' · ')}${row.keyStays ? ` · key ${row.key} stays` : ''}`,
    attributes: row.attributes.map((a: AttributeChange) => `${a.name}: ${a.before} → ${a.after.map((p) => (p.fresh ? `[${p.text}]` : p.text)).join('')}`),
    effects: row.effects.map((e) => `${e.kind} ${e.label}${e.text ? `: ${e.text}` : ''}${e.value ? ` ${e.value}` : ''}`),
  });

  it('heads the notice with what the draft adds, removes and changes, and who is offered it', () => {
    const changes = reviewChanges(reviewOf(), context);

    expect(changes.cells.map((c) => `${c.label} ${c.count} ${c.note}`)).toEqual([
      'Fields added 4 2 in a new section, Operations',
      'Fields removed 1 2 systems have a value; they keep it',
      'Fields changed 4 1 renamed, 1 moved, 3 with new settings',
      'Systems offered it 7 5 on v3, 2 on v2',
    ]);
    expect(changes.newSection).toBe('Operations, after License and contract');
  });

  it('says what each added field starts as, and what it takes over', () => {
    expect(reviewChanges(reviewOf(), context).added.map(said)).toEqual([
      { row: 'add LIST Escalation contacts · Vendor · list of contacts', attributes: [], effects: ['fill Starts empty: An empty list, until each system’s editor adds contacts.'] },
      { row: 'add TBL License entitlements · License and contract · Module, Seats, Renews', attributes: [], effects: ['fill Starts empty: A table with no rows.'] },
      {
        row: 'add TXT Maintenance window · Operations · pinned · up to 120 characters',
        attributes: [],
        effects: [
          'keep Takes over Harbor HR’s own field: Harbor HR already has a field of its own with this key. When Harbor HR takes the update, it becomes this field and keeps its value: Sundays 02:00–04:00 Central (vendor-managed)',
          'fill Starts empty on the other 6',
        ],
      },
      { row: 'add LINK Sign-in provider · Operations · Depends on or Integrates with', attributes: [], effects: ['fill Starts empty: It doesn’t read the systems’ existing links; editors choose the system.'] },
    ]);
  });

  it('says which records keep a removed field’s value', () => {
    expect(reviewChanges(reviewOf(), context).removed.map(said)).toEqual([
      {
        row: 'del TXT Notes · License and contract',
        attributes: [],
        effects: ['move Moves to those records only: Harbor HR and Keystone Access have a value. Each keeps it, in License and contract, as a field of its own.', 'fill Nothing to keep on the other 5'],
      },
    ]);
  });

  it('says what changed on each field, and that values stay or are fixed afterwards', () => {
    expect(reviewChanges(reviewOf(), context).changed.map(said)).toEqual([
      { row: 'chg LIST Servers · Environments · core field', attributes: ['Columns: Host name, IP addresses, role, environment, URL, notes → Host name, [DNS aliases], IP addresses, role, environment, URL, notes'], effects: ['fill New column starts empty: Each server gets an empty DNS aliases cell. Nothing moves.'] },
      {
        row: 'chg TXT Escalation path · Vendor · key escalationNotes stays',
        attributes: ['Label: Escalation notes → Escalation path', 'Help: None → The order to escalate in, and who decides.', 'Longest: 4,000 → 500 characters'],
        effects: ['keep Values stay, under the new label', 'fix 1 value to fix afterwards: Courtroom Recording’s breaks a new rule: Use at most 500 characters. It’s kept as it is, and after the update its edit page asks for it to be fixed.'],
      },
      { row: 'chg NUM License count · License and contract', attributes: ['Range: 0 or more → 0 to 50,000'], effects: ['keep Values stay: Every value fits the new settings.'] },
      { row: 'chg DATE Renewal date · Watched', attributes: ['Section: Vendor → License and contract'], effects: ['keep Values stay: They show under License and contract instead, and reminders carry on.'] },
    ]);
  });

  it('reviews a new template’s first version as fields that start empty', () => {
    const draft = { sections: REVIEW_BASE.sections, fields: [field('vendorName', 'Vendor name', { help: 'Who sells it.', required: true })] };
    const changes = reviewChanges(reviewOf({ fromVersion: 0, toVersion: 1, base: null, draft, fields: [], template: { ...reviewOf().template, currentVersion: 0, records: [] } }), context);

    expect(changes.cells.map((c) => `${c.label} ${c.count} ${c.note}`)).toEqual(['Fields added 1 In 5 sections', 'Fields removed 0 None', 'Fields changed 0 None', 'Systems offered it 0 None yet']);
    expect(changes.added.map(said)).toEqual([{ row: 'add TXT Vendor name · Vendor · required', attributes: [], effects: ['fill Starts empty: Who sells it.'] }]);
    expect(changes.newSection).toBeNull();
  });
});

describe('mergeRows', () => {
  let context: ReviewContext;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideFieldTypes()] });
    context = { linkLabel: (code) => code, types: TestBed.inject(FIELD_TYPE_REGISTRY) };
  });

  it('says what the newer version changed, and what bringing it in does to the draft', () => {
    const rows = mergeRows(reviewOf({ newer: SAMS_V4 }), SAMS_V4, context);

    expect(rows.map((r) => [r.mark, r.label, r.meta.join(' · '), r.attributes.map((a) => `${a.name}: ${a.before} → ${a.after.map((p) => p.text).join('')}`), r.effects.map((e) => `${e.kind} ${e.label}: ${e.text}`)])).toEqual([
      ['chg', 'License count', 'License and contract', ['Help: None → Named users. Count shared kiosk accounts once.'], ['keep Both kept: You changed its range and Sam its help text. Your draft takes Sam’s help text and keeps your range.']],
      ['add', 'Data classification', 'Overview', [], ['fix Not in your draft: Publishing your draft as it is would remove it again. Bringing version 4 in adds it to your draft.']],
    ]);
  });

  it('says when the draft keeps its own change, or would undo theirs', () => {
    const newer = {
      ...SAMS_V4,
      notes: [
        { key: 'licenseCount', isSection: false, change: 'changed' as const, theirParts: ['settings.max'], kept: ['settings.max'], keptAll: false },
        { key: 'vendorName', isSection: false, change: 'changed' as const, theirParts: ['label', 'order'], kept: [], keptAll: false },
        { key: 'licenseNotes', isSection: false, change: 'removed' as const, theirParts: [], kept: [], keptAll: true },
      ],
    };

    expect(mergeRows(reviewOf({ newer }), newer, context).map((r) => r.effects.map((e) => `${e.label}: ${e.text}`))).toEqual([
      ['Yours kept: You changed its range too. Your draft keeps yours.'],
      ['Not in your draft: Publishing your draft as it is would undo it. Bringing version 4 in takes Sam’s label.'],
      ['Kept in your draft: You changed it, so your draft keeps it. Remove it yourself if it should go.'],
    ]);
  });
});
~~~~

In `client/src/app/admin/templates/testing.ts`, replace:

~~~~ts
import type { PublishedField, TemplateDefinition, TemplateDraft, TemplateEditor, TemplateRecord, TemplateRecords, TemplateRegister, TemplateRegisterItem } from '../../api/types';
~~~~

with:

~~~~ts
import type { NewerVersion, PublishedField, TemplateDefinition, TemplateDraft, TemplateEditor, TemplateRecord, TemplateRecords, TemplateRegister, TemplateRegisterItem, TemplateReview } from '../../api/types';
~~~~

In `client/src/app/admin/templates/testing.ts`, replace:

~~~~ts
    publishedFields: PUBLISHED,
  };
}
~~~~

with:

~~~~ts
    publishedFields: PUBLISHED,
  };
}

/** Version 3 as the publish sample reviews it: Renewal date in Vendor, and Notes in License and contract. */
export const REVIEW_BASE: TemplateDefinition = {
  sections: V3.sections,
  fields: [
    ...CORE.fields,
    field('vendorName', 'Vendor name'),
    field('escalationNotes', 'Escalation notes', { order: 20 }),
    field('renewalDate', 'Renewal date', { order: 30, type: 'date', settings: { watch: true } }),
    field('licenseCount', 'License count', { section: 'license', type: 'number', settings: { min: 0 } }),
    field('licenseNotes', 'Notes', { section: 'license', order: 20 }),
  ],
};

/** The publish sample's draft of version 4: four fields added (two in a new section, Operations), Notes removed, four changed. */
export const REVIEW_DRAFT: TemplateDefinition = {
  sections: [...V3.sections, section('operations', 'Operations', 60)],
  fields: [
    CORE.fields[0]!,
    field('environments', 'Servers', { section: 'environments', type: 'list', settings: { itemType: 'server', itemSettings: { columns: ['host', 'aliases', 'ips', 'role', 'environment', 'url', 'notes'] } } }),
    CORE.fields[2]!,
    field('vendorName', 'Vendor name'),
    field('escalationNotes', 'Escalation path', { order: 20, help: 'The order to escalate in, and who decides.', settings: { maxLength: 500 } }),
    field('escalationContacts', 'Escalation contacts', { order: 30, type: 'list', settings: { itemType: 'contact' } }),
    field('licenseCount', 'License count', { section: 'license', type: 'number', settings: { min: 0, max: 50000 } }),
    field('renewalDate', 'Renewal date', { section: 'license', order: 20, type: 'date', settings: { watch: true } }),
    field('licenseEntitlements', 'License entitlements', {
      section: 'license',
      order: 30,
      type: 'table',
      settings: { columns: [{ key: 'module', label: 'Module', type: 'text' }, { key: 'seats', label: 'Seats', type: 'number' }, { key: 'renews', label: 'Renews', type: 'date' }] },
    }),
    field('maintenanceWindow', 'Maintenance window', { section: 'operations', pinned: true, settings: { maxLength: 120 } }),
    field('signInProvider', 'Sign-in provider', { section: 'operations', order: 20, type: 'recordLink', settings: { linkTypes: ['depends-on', 'integrates-with'] } }),
  ],
};

/** Sam Whitaker's version 4, published since the draft was started from version 3: Data classification added, License count's help. */
export const SAMS_V4: NewerVersion = {
  version: 4,
  publishedAt: at(10, 3, 14, 20),
  publishedBy: 'Sam Whitaker',
  definition: {
    sections: REVIEW_BASE.sections,
    fields: [
      ...REVIEW_BASE.fields.map((f) => (f.key === 'licenseCount' ? { ...f, help: 'Named users. Count shared kiosk accounts once.' } : f)),
      field('dataClassification', 'Data classification', { section: 'overview', order: 20 }),
    ],
  },
  notes: [
    { key: 'licenseCount', isSection: false, change: 'changed', theirParts: ['help'], kept: [], keptAll: false },
    { key: 'dataClassification', isSection: false, change: 'added', theirParts: [], kept: [], keptAll: false },
  ],
};

/** The publish review of Marcus Lee's draft of Vended System version 4, with what it does to the 7 systems. */
export function reviewOf(overrides: Partial<TemplateReview> = {}): TemplateReview {
  const record = (id: string, name: string) => ({ id, kind: 'system' as const, name, systemName: null });
  return {
    template: registerItem({ draft: { baseVersion: 3, createdAt: at(10, 1, 9, 0), createdBy: 'Marcus Lee', updatedAt: at(10, 3, 14, 30), updatedBy: 'Marcus Lee' } }),
    fromVersion: 3,
    toVersion: 4,
    base: REVIEW_BASE,
    draft: REVIEW_DRAFT,
    concurrencyStamp: 'stamp-1',
    problems: [],
    fields: [
      { key: 'escalationNotes', withValue: [], withValueCount: 0, ownFields: [], ownFieldCount: 0, problems: [{ record: record('r-courtroom', 'Courtroom Recording'), message: 'Use at most 500 characters.' }], problemCount: 1 },
      { key: 'maintenanceWindow', withValue: [], withValueCount: 0, ownFields: [{ record: record('r-harbor', 'Harbor HR'), sameShape: true, value: 'Sundays 02:00–04:00 Central (vendor-managed)' }], ownFieldCount: 1, problems: [], problemCount: 0 },
      { key: 'licenseNotes', withValue: [record('r-harbor', 'Harbor HR'), record('r-keystone', 'Keystone Access')], withValueCount: 2, ownFields: [], ownFieldCount: 0, problems: [], problemCount: 0 },
    ],
    newer: null,
    ...overrides,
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
✘ [ERROR] TS2307: Cannot find module './field-changes' or its corresponding type declarations.
✘ [ERROR] TS2307: Cannot find module './review-model' or its corresponding type declarations.
✘ [ERROR] TS7006: Parameter 'a' implicitly has an 'any' type.
✘ [ERROR] TS7006: Parameter 'c' implicitly has an 'any' type.
~~~~

- [ ] **Step 3: The words**

Create `client/src/app/admin/templates/field-changes.ts`:

~~~~ts
import type { TemplateDefinition } from '../../api/types';
import { DEFAULT_SERVER_COLUMNS, SERVER_COLUMNS, kindOf } from './field-kinds';
import { rangeWords } from './settings-words';

type FieldDefinition = TemplateDefinition['fields'][number];
type Settings = Readonly<Record<string, unknown>> | null | undefined;

/** One piece of an attribute's new value; `fresh` marks what the change adds ("DNS aliases" in the columns). */
export interface ValuePart {
  readonly text: string;
  readonly fresh: boolean;
}

/** An attribute a change makes to a field: "Label: Escalation notes → Escalation path". */
export interface AttributeChange {
  readonly name: string;
  readonly before: string;
  readonly after: readonly ValuePart[];
}

/** The longest text a field holds when it doesn't say (TextFieldType.DefaultMaxLength). */
const TEXT_LONGEST = 4000;

/** A link type's label by its code, from the Link types list. */
export type LinkLabel = (code: string) => string;

const n = (value: number) => value.toLocaleString('en-US');
const plain = (text: string): ValuePart[] => [{ text, fresh: false }];
const asNumber = (value: unknown) => (typeof value === 'number' ? value : null);
const asList = (value: unknown): unknown[] => (Array.isArray(value) ? value : []);

function sameJson(a: unknown, b: unknown): boolean {
  return JSON.stringify(a ?? null) === JSON.stringify(b ?? null);
}

/** "Host name, DNS aliases, IP addresses, role": a list of names in a sentence, each after the first lower-cased unless it starts with an acronym. */
function sentenceOf(names: readonly string[]): string {
  return names.map((name, i) => (i === 0 || /^.[A-Z]/.test(name) ? name : name.charAt(0).toLowerCase() + name.slice(1))).join(', ');
}

/** A list of names, before and after, with the ones the change adds marked. */
function namesChange(name: string, before: readonly string[], after: readonly string[], empty: string): AttributeChange {
  const sentence = sentenceOf(after);
  const words = sentence ? sentence.split(', ') : [];
  return {
    name,
    before: sentenceOf(before) || empty,
    after: words.length === 0 ? plain(empty) : words.flatMap((word, i) => [...(i > 0 ? [{ text: ', ', fresh: false }] : []), { text: word, fresh: !before.includes(after[i]!) }]),
  };
}

function serverColumns(settings: Settings): string[] {
  const keys = asList(settings?.['columns']).filter((c): c is string => typeof c === 'string');
  return (keys.length > 0 ? keys : DEFAULT_SERVER_COLUMNS).map((key) => SERVER_COLUMNS.find((c) => c.key === key)?.name ?? key);
}

function columnLabels(settings: Settings): string[] {
  return asList(settings?.['columns']).map((c) => {
    const column = (c ?? {}) as Record<string, unknown>;
    return typeof column['label'] === 'string' && column['label'] ? column['label'] : String(column['key'] ?? '');
  });
}

function linkTypes(settings: Settings, label: LinkLabel): string[] | null {
  const codes = settings?.['linkTypes'];
  return Array.isArray(codes) ? codes.filter((c): c is string => typeof c === 'string').map(label) : null;
}

/** "Depends on or Integrates with", "any link type". */
export function linkTypeWords(settings: Settings, label: LinkLabel): string {
  const labels = linkTypes(settings, label);
  if (!labels) {
    return 'any link type';
  }

  return labels.length <= 1 ? (labels[0] ?? 'no link type') : `${labels.slice(0, -1).join(', ')} or ${labels.at(-1)}`;
}

/**
 * What a type's settings change between two definitions of a field, in the review's words ("Longest: 4,000 → 500
 * characters", "Range: 0 or more → 0 to 50,000", "Columns: … → Host name, DNS aliases, …"). A list compares its items'
 * settings; a setting the review has no words for is "Settings: changed".
 */
export function settingChanges(type: string, before: Settings, after: Settings, label: LinkLabel): AttributeChange[] {
  if (sameJson(before, after)) {
    return [];
  }

  const changes: AttributeChange[] = [];
  const said = new Set<string>();
  const changed = (name: string) => !sameJson(before?.[name], after?.[name]);
  const say = (...names: string[]) => names.forEach((name) => said.add(name));

  switch (type) {
    case 'text':
      if (changed('maxLength')) {
        changes.push({ name: 'Longest', before: n(asNumber(before?.['maxLength']) ?? TEXT_LONGEST), after: plain(`${n(asNumber(after?.['maxLength']) ?? TEXT_LONGEST)} characters`) });
      }

      if (changed('multiline')) {
        changes.push({ name: 'Lines', before: before?.['multiline'] ? 'Several' : 'One', after: plain(after?.['multiline'] ? 'Several' : 'One') });
      }

      say('maxLength', 'multiline');
      break;
    case 'number':
      if (changed('min') || changed('max')) {
        changes.push({ name: 'Range', before: rangeWords(before?.['min'], before?.['max']) || 'Any number', after: plain(rangeWords(after?.['min'], after?.['max']) || 'Any number') });
      }

      say('min', 'max');
      break;
    case 'date':
      if (changed('watch')) {
        changes.push({ name: 'Watched', before: before?.['watch'] ? 'Yes' : 'No', after: plain(after?.['watch'] ? 'Yes' : 'No') });
      }

      say('watch');
      break;
    case 'externalReference':
      if (changed('source')) {
        changes.push({ name: 'The other system', before: String(before?.['source'] ?? 'None'), after: plain(String(after?.['source'] ?? 'None')) });
      }

      say('source');
      break;
    case 'server':
      if (changed('columns')) {
        changes.push(namesChange('Columns', serverColumns(before), serverColumns(after), 'None'));
      }

      say('columns');
      break;
    case 'table':
      if (changed('columns')) {
        changes.push(namesChange('Columns', columnLabels(before), columnLabels(after), 'None'));
      }

      say('columns');
      break;
    case 'recordLink':
      if (changed('linkTypes')) {
        const was = linkTypes(before, label);
        const now = linkTypes(after, label);
        changes.push(was && now ? namesChange('Link types', was, now, 'None') : { name: 'Link types', before: was ? sentenceOf(was) : 'All', after: plain(now ? sentenceOf(now) : 'All') });
      }

      say('linkTypes');
      break;
    case 'list': {
      const item = String(after?.['itemType'] ?? before?.['itemType'] ?? '');
      if (changed('itemType')) {
        changes.push({ name: 'Each item is', before: kindOf(String(before?.['itemType'] ?? '')).name, after: plain(kindOf(item).name) });
      }

      changes.push(...settingChanges(item, before?.['itemSettings'] as Settings, after?.['itemSettings'] as Settings, label));
      say('itemType', 'itemSettings');
      break;
    }
  }

  const names = new Set([...Object.keys(before ?? {}), ...Object.keys(after ?? {})]);
  if ([...names].some((name) => !said.has(name) && changed(name))) {
    changes.push({ name: 'Settings', before: 'As they were', after: plain('Changed') });
  }

  return changes;
}

/** "list of contacts", "Module, Seats, Renews", "up to 120 characters", "Depends on or Integrates with", "watched": what a field's type and settings make of it. */
export function shapeWords(field: FieldDefinition, label: LinkLabel): string[] {
  const settings = field.settings;
  switch (field.type) {
    case 'text': {
      const words: string[] = [];
      if (settings?.['multiline']) {
        words.push('several lines');
      }

      const longest = asNumber(settings?.['maxLength']);
      if (longest !== null) {
        words.push(`up to ${n(longest)} characters`);
      }

      return words;
    }
    case 'number':
      return [rangeWords(settings?.['min'], settings?.['max'])].filter(Boolean);
    case 'date':
      return settings?.['watch'] ? ['watched'] : [];
    case 'externalReference':
      return typeof settings?.['source'] === 'string' ? [settings['source']] : [];
    case 'list':
      return [`list of ${kindOf(String(settings?.['itemType'] ?? '')).plural}`];
    case 'table':
      return [columnLabels(settings).join(', ')].filter(Boolean);
    case 'recordLink':
      return [linkTypeWords(settings, label)];
    default:
      return [];
  }
}

/**
 * Every attribute that differs between two definitions of a field, in the order the review lists them: label, section,
 * help, required, pinned, type, then the type's settings.
 */
export function fieldChanges(before: FieldDefinition, after: FieldDefinition, sections: { readonly before: TemplateDefinition | null; readonly after: TemplateDefinition }, label: LinkLabel): AttributeChange[] {
  const changes: AttributeChange[] = [];
  const titleIn = (definition: TemplateDefinition | null, key: string) => definition?.sections.find((s) => s.key === key)?.title ?? key;
  if (before.label !== after.label) {
    changes.push({ name: 'Label', before: before.label, after: plain(after.label) });
  }

  if (before.section !== after.section) {
    changes.push({ name: 'Section', before: titleIn(sections.before, before.section), after: plain(titleIn(sections.after, after.section)) });
  }

  if ((before.help ?? '') !== (after.help ?? '')) {
    changes.push({ name: 'Help', before: before.help || 'None', after: plain(after.help || 'None') });
  }

  if (before.required !== after.required) {
    changes.push({ name: 'Required', before: before.required ? 'Yes' : 'No', after: plain(after.required ? 'Yes' : 'No') });
  }

  if (before.pinned !== after.pinned) {
    changes.push({ name: 'Pinned', before: before.pinned ? 'Yes' : 'No', after: plain(after.pinned ? 'Yes' : 'No') });
  }

  if (before.type !== after.type) {
    changes.push({ name: 'Type', before: kindOf(before.type).name, after: plain(kindOf(after.type).name) });
    return changes;
  }

  changes.push(...settingChanges(after.type, before.settings, after.settings, label));
  return changes;
}

/** The columns a change adds to a table or to a list of servers ("Seats", "DNS aliases"), which start empty. */
export function newColumns(before: FieldDefinition, after: FieldDefinition): string[] {
  if (after.type === 'table' && before.type === 'table') {
    const had = new Set(asList(before.settings?.['columns']).map((c) => (c as Record<string, unknown>)['key']));
    return asList(after.settings?.['columns']).filter((c) => !had.has((c as Record<string, unknown>)['key'])).map((c) => String((c as Record<string, unknown>)['label'] ?? (c as Record<string, unknown>)['key']));
  }

  if (after.type === 'list' && after.settings?.['itemType'] === 'server') {
    const had = serverColumns(before.settings?.['itemSettings'] as Settings);
    return serverColumns(after.settings?.['itemSettings'] as Settings).filter((name) => !had.includes(name));
  }

  return [];
}
~~~~

Create `client/src/app/admin/templates/review-model.ts`:

~~~~ts
import type { FieldImpact, NewerVersion, TemplateDefinition, TemplateReview } from '../../api/types';
import type { FieldTypes } from '../../fields/field-type';
import { summaryLines } from '../../records/edit/summaries';
import { count, listed } from '../admin-words';
import { firstName } from '../users-words';
import { isCoreField } from './draft-model';
import { type AttributeChange, type LinkLabel, fieldChanges, newColumns, shapeWords } from './field-changes';
import { kindOf } from './field-kinds';
import { unitOf } from './template-words';

type FieldDefinition = TemplateDefinition['fields'][number];

/** What a change does to the records, as the change notice labels it: starts empty, stays, moves to the record only, to fix afterwards. */
export interface ReviewEffect {
  readonly kind: 'fill' | 'keep' | 'move' | 'fix';
  readonly label: string;
  readonly text: string;
  /** A value the effect shows, in one line. */
  readonly value: string | null;
}

/** One row of the review's tables: a field added, removed or changed, and what that does. */
export interface ReviewRow {
  /** Added, removed or changed: the row's mark (+, −, Δ). */
  readonly mark: 'add' | 'del' | 'chg';
  readonly key: string;
  readonly label: string;
  /** The type's code ("TXT"). */
  readonly code: string;
  /** "Vendor · list of contacts", "Environments · core field". */
  readonly meta: readonly string[];
  /** The field was renamed: its line says its key stays. */
  readonly keyStays: boolean;
  readonly attributes: readonly AttributeChange[];
  readonly effects: readonly ReviewEffect[];
}

/** One cell of the notice's head: "Fields added 4 · 2 in a new section, Operations". */
export interface ReviewCell {
  readonly label: string;
  readonly count: number;
  readonly note: string;
}

/** Everything the draft changes, compared with the version it starts from. */
export interface ReviewChanges {
  readonly added: readonly ReviewRow[];
  readonly removed: readonly ReviewRow[];
  readonly changed: readonly ReviewRow[];
  /** The new section the added fields go into, and where: "Operations, after License and contract". */
  readonly newSection: string | null;
  readonly cells: readonly ReviewCell[];
}

/** What the review needs besides the review: link types' labels and the field types (to show a value). */
export interface ReviewContext {
  readonly linkLabel: LinkLabel;
  readonly types: FieldTypes;
}

const meta = (...texts: (string | null | undefined | false)[]): string[] => texts.filter((t): t is string => !!t);
const possessive = (name: string) => `${name}’s`;

/** "Harbor HR and Keystone Access", "A, B and 3 others": the records a list names, and how many it doesn't. */
function namesOf(records: readonly { readonly name: string }[], total: number): string {
  const names = records.map((r) => r.name);
  const others = total - names.length;
  return others > 0 ? listed([...names, count(others, 'other')]) : listed(names);
}

function titleIn(definition: TemplateDefinition | null, key: string): string {
  return definition?.sections.find((s) => s.key === key)?.title ?? key;
}

function fieldsOf(definition: TemplateDefinition | null): Map<string, FieldDefinition> {
  return new Map((definition?.fields ?? []).map((f) => [f.key, f]));
}

/** The records whose values break a field's new rules: kept, and their edit pages ask for them to be fixed. */
function fixEffect(impact: FieldImpact | undefined): ReviewEffect[] {
  if (!impact || impact.problemCount === 0) {
    return [];
  }

  const label = `${count(impact.problemCount, 'value')} to fix afterwards`;
  if (impact.problemCount === 1) {
    const only = impact.problems[0]!;
    return [{ kind: 'fix', label, text: `${possessive(only.record.name)} breaks a new rule: ${only.message} It’s kept as it is, and after the update its edit page asks for it to be fixed.`, value: null }];
  }

  return [{ kind: 'fix', label, text: `${namesOf(impact.problems.map((p) => p.record), impact.problemCount)}: each value is kept as it is, and after the update its edit page asks for it to be fixed.`, value: null }];
}

/** What a new field starts as on a record that has nothing for it. */
function emptyWords(field: FieldDefinition, unit: readonly [string, string]): string {
  const required = field.required ? ` Until then, each ${unit[0]} counts as incomplete.` : '';
  switch (field.type) {
    case 'table':
      return `A table with no rows.${required}`;
    case 'list':
      return `An empty list, until each ${unit[0]}’s editor adds ${kindOf(String(field.settings?.['itemType'] ?? '')).plural}.${required}`;
    case 'recordLink':
      return `It doesn’t read the ${unit[1]}’ existing links; editors choose the ${unit[0]}.${required}`;
    default:
      return `Each ${unit[0]}’s editor fills it in when they next edit it.${required}`;
  }
}

function addedRow(field: FieldDefinition, review: TemplateReview, impact: FieldImpact | undefined, total: number, context: ReviewContext): ReviewRow {
  const unit = unitOf(review.template.appliesTo);
  const effects: ReviewEffect[] = [];
  const own = impact?.ownFields ?? [];
  const taking = own.filter((o) => o.sameShape);
  const apart = own.filter((o) => !o.sameShape);
  if (taking.length === 1) {
    const name = taking[0]!.record.name;
    const value = summaryLines(field, taking[0]!.value, context.types).join(' · ') || null;
    effects.push({ kind: 'keep', label: `Takes over ${possessive(name)} own field`, text: `${name} already has a field of its own with this key. When ${name} takes the update, it becomes this field and keeps its value${value ? ':' : '.'}`, value });
  } else if (taking.length > 1) {
    effects.push({ kind: 'keep', label: `Takes over ${taking.length} ${unit[1]}’ own fields`, text: `${namesOf(taking.map((o) => o.record), taking.length)} already have fields of their own with this key. When each takes the update, its field becomes this one and keeps its value.`, value: null });
  }

  for (const o of apart) {
    effects.push({ kind: 'move', label: `Stays apart on ${o.record.name}`, text: `${o.record.name} has a field of its own with this key, of another type. When ${o.record.name} takes the update, its value moves to a field added to ${o.record.name} only, and this one starts empty.`, value: null });
  }

  effects.push(...fixEffect(impact));
  const rest = total - (impact?.ownFieldCount ?? 0);
  if (review.fromVersion === 0) {
    effects.push({ kind: 'fill', label: 'Starts empty', text: field.help || emptyWords(field, unit), value: null });
  } else if (own.length > 0) {
    if (rest > 0) {
      effects.push({ kind: 'fill', label: `Starts empty on the other ${rest}`, text: '', value: null });
    }
  } else {
    effects.push({ kind: 'fill', label: 'Starts empty', text: emptyWords(field, unit), value: null });
  }

  return {
    mark: 'add',
    key: field.key,
    label: field.label,
    code: kindOf(field.type).code,
    meta: meta(titleIn(review.draft, field.section), field.pinned && 'pinned', field.required && 'required', ...shapeWords(field, context.linkLabel)),
    attributes: [],
    keyStays: false,
    effects,
  };
}

function removedRow(field: FieldDefinition, review: TemplateReview, impact: FieldImpact | undefined, total: number): ReviewRow {
  const unit = unitOf(review.template.appliesTo);
  const section = titleIn(review.base, field.section);
  const kept = impact?.withValueCount ?? 0;
  const effects: ReviewEffect[] = [];
  if (kept > 0) {
    const names = namesOf(impact!.withValue, kept);
    effects.push({
      kind: 'move',
      label: 'Moves to those records only',
      text: kept === 1 ? `${names} has a value. It keeps it, in ${section}, as a field of its own.` : `${names} have a value. Each keeps it, in ${section}, as a field of its own.`,
      value: null,
    });
    if (total > kept) {
      effects.push({ kind: 'fill', label: `Nothing to keep on the other ${total - kept}`, text: '', value: null });
    }
  } else {
    effects.push({ kind: 'fill', label: 'Nothing to keep', text: `No ${unit[0]} has a value in it, so the field simply goes.`, value: null });
  }

  return { mark: 'del', key: field.key, label: field.label, code: kindOf(field.type).code, meta: meta(section), attributes: [], keyStays: false, effects };
}

function changedRow(before: FieldDefinition, after: FieldDefinition, attributes: AttributeChange[], review: TemplateReview, impact: FieldImpact | undefined): ReviewRow {
  const unit = unitOf(review.template.appliesTo);
  const names = new Set(attributes.map((a) => a.name));
  const renamed = names.has('Label');
  const moved = names.has('Section');
  const fresh = newColumns(before, after);
  const settings = attributes.some((a) => !['Label', 'Section', 'Help', 'Required', 'Pinned'].includes(a.name));
  const effects: ReviewEffect[] = [];
  const fixes = fixEffect(impact);
  const onlyColumns = fresh.length > 0 && attributes.length === 1;
  if (!onlyColumns) {
    let text = '';
    if (moved) {
      text = `They show under ${titleIn(review.draft, after.section)} instead${after.type === 'date' && after.settings?.['watch'] ? ', and reminders carry on' : ''}.`;
    } else if (after.required && !before.required) {
      text = `Any ${unit[0]} without a value counts as incomplete until one is filled in.`;
    } else if (settings && fixes.length === 0 && fresh.length === 0) {
      text = 'Every value fits the new settings.';
    }

    effects.push({ kind: 'keep', label: renamed ? 'Values stay, under the new label' : 'Values stay', text, value: null });
  }

  effects.push(...fixes);
  if (fresh.length > 0) {
    const what = after.type === 'table' ? 'row' : 'server';
    effects.push({
      kind: 'fill',
      label: fresh.length === 1 ? 'New column starts empty' : 'New columns start empty',
      text: `Each ${what} gets ${fresh.length === 1 ? `an empty ${fresh[0]} cell` : `empty ${listed(fresh)} cells`}. Nothing moves.`,
      value: null,
    });
  }

  const watched = after.type === 'date' && !!after.settings?.['watch'] && !names.has('Watched');
  return {
    mark: 'chg',
    key: after.key,
    label: after.label,
    code: kindOf(after.type).code,
    meta: meta(!moved && titleIn(review.draft, after.section), isCoreField(after.key) && 'core field', watched && 'Watched'),
    keyStays: renamed,
    attributes,
    effects,
  };
}

/** "5 on v3, 2 on v2", "None yet". */
function byVersion(review: TemplateReview): string {
  return review.template.records.length === 0 ? 'None yet' : review.template.records.map((r) => `${r.records} on v${r.version}`).join(', ');
}

/**
 * The publish review (the admin screens spec 4.4, "review first"; the approved sample publish.html): every field the
 * draft adds, removes and changes compared with the version it starts from, what each does to the records that use the
 * template (from the API's impacts: values kept as fields of their own, fields of their own taken over, values to fix
 * afterwards), and the notice's head cells.
 */
export function reviewChanges(review: TemplateReview, context: ReviewContext): ReviewChanges {
  const unit = unitOf(review.template.appliesTo);
  const before = fieldsOf(review.base);
  const after = fieldsOf(review.draft);
  const impacts = new Map(review.fields.map((f) => [f.key, f]));
  const total = review.template.records.reduce((sum, r) => sum + r.records, 0);
  const newSections = new Set(review.draft.sections.filter((s) => !review.base?.sections.some((b) => b.key === s.key)).map((s) => s.key));

  const added = review.draft.fields.filter((f) => !before.has(f.key));
  const removed = (review.base?.fields ?? []).filter((f) => !after.has(f.key));
  const changed = review.draft.fields
    .filter((f) => before.has(f.key))
    .map((f) => ({ before: before.get(f.key)!, after: f, attributes: fieldChanges(before.get(f.key)!, f, { before: review.base, after: review.draft }, context.linkLabel) }))
    .filter((c) => c.attributes.length > 0);

  const inNew = review.fromVersion === 0 ? [] : added.filter((f) => newSections.has(f.section));
  const newKeys = [...new Set(inNew.map((f) => f.section))];
  let newSection: string | null = null;
  if (newKeys.length === 1) {
    const ordered = [...review.draft.sections].sort((a, b) => a.order - b.order);
    const previous = ordered[ordered.findIndex((s) => s.key === newKeys[0]) - 1];
    newSection = `${titleIn(review.draft, newKeys[0]!)}${previous ? `, after ${previous.title}` : ', first'}`;
  } else if (newKeys.length > 1) {
    newSection = listed(newKeys.map((k) => titleIn(review.draft, k)));
  }

  const values = removed.reduce((sum, f) => sum + (impacts.get(f.key)?.withValueCount ?? 0), 0);
  const renamed = changed.filter((c) => c.attributes.some((a) => a.name === 'Label')).length;
  const moved = changed.filter((c) => c.attributes.some((a) => a.name === 'Section')).length;
  const settings = changed.filter((c) => c.attributes.some((a) => !['Label', 'Section', 'Help', 'Required', 'Pinned'].includes(a.name))).length;
  const changedNote = [renamed && `${renamed} renamed`, moved && `${moved} moved`, settings && `${settings} with new settings`].filter(Boolean).join(', ');

  const cells: ReviewCell[] = [
    {
      label: 'Fields added',
      count: added.length,
      note:
        added.length === 0
          ? 'None'
          : review.fromVersion === 0
            ? `In ${count(review.draft.sections.length, 'section')}`
            : newKeys.length === 1
              ? `${inNew.length} in a new section, ${titleIn(review.draft, newKeys[0]!)}`
              : newKeys.length > 1
                ? `${inNew.length} in ${newKeys.length} new sections`
                : 'All in sections it already has',
    },
    {
      label: 'Fields removed',
      count: removed.length,
      note:
        removed.length === 0
          ? 'None'
          : values === 0
            ? `No ${unit[0]} has a value in ${removed.length === 1 ? 'it' : 'them'}`
            : removed.length === 1
              ? `${count(values, unit[0], unit[1])} ${values === 1 ? 'has a value; it keeps it' : 'have a value; they keep it'}`
              : `${count(values, 'value')} on ${unit[1]}; ${values === 1 ? 'it stays' : 'they stay'}`,
    },
    { label: 'Fields changed', count: changed.length, note: changed.length === 0 ? 'None' : changedNote || 'Help and flags only' },
    { label: `${unit[1].charAt(0).toUpperCase()}${unit[1].slice(1)} offered it`, count: total, note: byVersion(review) },
  ];

  return {
    added: added.map((f) => addedRow(f, review, impacts.get(f.key), total, context)),
    removed: removed.map((f) => removedRow(f, review, impacts.get(f.key), total)),
    changed: changed.map((c) => changedRow(c.before, c.after, c.attributes, review, impacts.get(c.after.key))),
    newSection,
    cells,
  };
}

const MARKS = { added: 'add', removed: 'del', changed: 'chg' } as const;

/** A merge note's part in words: "label", "help text", "range". */
function partWords(part: string): string {
  const setting = part.startsWith('settings.') ? part.slice('settings.'.length).split('.')[0]! : null;
  const names: Readonly<Record<string, string>> = {
    label: 'label',
    help: 'help text',
    section: 'section',
    required: 'required setting',
    pinned: 'pinned setting',
    type: 'type',
    order: 'place',
    title: 'title',
    min: 'range',
    max: 'range',
    maxLength: 'longest',
    multiline: 'lines',
    columns: 'columns',
    itemSettings: 'item settings',
    itemType: 'item type',
    linkTypes: 'link types',
    watch: 'watch setting',
    source: 'other system',
  };
  return names[setting ?? part] ?? 'settings';
}

/** An attribute change's name as a part in words ("Range" → "range"). */
function attributeWords(name: string): string {
  const names: Readonly<Record<string, string>> = { Help: 'help text', Required: 'required setting', Pinned: 'pinned setting', Watched: 'watch setting', 'The other system': 'other system', 'Each item is': 'item type' };
  return names[name] ?? name.toLowerCase();
}

/** "label and help text": parts in words, once each. */
function partsWords(words: readonly string[]): string {
  return listed([...new Set(words)]);
}

/**
 * "What Sam's version 4 changed" (the publish sample's conflict state): each field and section the version published
 * since the draft was started changed, with what changed, and what bringing it into the draft does to the draft (the
 * draft's changes win where both changed the same part). `who` is the publisher as the page names them ("Sam", "you").
 */
export function mergeRows(review: TemplateReview, newer: NewerVersion, context: ReviewContext, who = firstName(newer.publishedBy)): ReviewRow[] {
  const base = fieldsOf(review.base);
  const theirs = fieldsOf(newer.definition);
  const mine = fieldsOf(review.draft);
  return newer.notes
    .filter((note) => !(note.change === 'changed' && note.theirParts.every((p) => p === 'order')))
    .map((note): ReviewRow => {
      if (note.isSection) {
        const was = review.base?.sections.find((s) => s.key === note.key);
        const now = newer.definition.sections.find((s) => s.key === note.key);
        const draft = review.draft.sections.find((s) => s.key === note.key);
        return {
          mark: MARKS[note.change],
          key: `section:${note.key}`,
          label: now?.title ?? was?.title ?? note.key,
          code: 'SEC',
          meta: meta('Section'),
          attributes: was && now && was.title !== now.title ? [{ name: 'Title', before: was.title, after: [{ text: now.title, fresh: false }] }] : [],
          keyStays: false,
          effects: [mergeEffect(note, who, newer.version, was && draft && was.title !== draft.title ? ['title'] : [])],
        };
      }

      const old = base.get(note.key);
      const field = theirs.get(note.key) ?? old!;
      const draft = mine.get(note.key);
      const own = old && draft ? fieldChanges(old, draft, { before: review.base, after: review.draft }, context.linkLabel).map((a) => attributeWords(a.name)) : [];
      return {
        mark: MARKS[note.change],
        key: note.key,
        label: field.label,
        code: kindOf(field.type).code,
        meta: meta(titleIn(theirs.has(note.key) ? newer.definition : review.base, field.section)),
        keyStays: false,
        attributes: note.change === 'changed' && old && theirs.has(note.key) ? fieldChanges(old, theirs.get(note.key)!, { before: review.base, after: newer.definition }, context.linkLabel) : [],
        effects: [mergeEffect(note, who, newer.version, own)],
      };
    });
}

/** What bringing a newer version's change into the draft does, given what the draft itself changed (`mine`, in words). */
function mergeEffect(note: NewerVersion['notes'][number], who: string, version: number, mine: readonly string[]): ReviewEffect {
  const what = note.isSection ? 'section' : 'field';
  switch (note.change) {
    case 'added':
      return note.keptAll
        ? { kind: 'keep', label: 'Yours kept', text: `Your draft has a ${what} with this key too, and keeps yours.`, value: null }
        : { kind: 'fix', label: 'Not in your draft', text: `Publishing your draft as it is would remove it again. Bringing version ${version} in adds it to your draft.`, value: null };
    case 'removed':
      return note.keptAll
        ? { kind: 'keep', label: 'Kept in your draft', text: 'You changed it, so your draft keeps it. Remove it yourself if it should go.', value: null }
        : { kind: 'move', label: `Removed in version ${version}`, text: `Publishing your draft as it is would bring it back. Bringing version ${version} in removes it from your draft too${what === 'field' ? '; records keep their values' : ''}.`, value: null };
    default: {
      if (note.keptAll) {
        return { kind: 'keep', label: 'Stays removed', text: `You removed it from your draft, so ${possessive(who)} change doesn’t come in.`, value: null };
      }

      const theirs = note.theirParts.filter((p) => p !== 'order').map(partWords);
      const taken = note.theirParts.filter((p) => p !== 'order' && !note.kept.includes(p)).map(partWords);
      if (mine.length === 0) {
        return { kind: 'fix', label: 'Not in your draft', text: `Publishing your draft as it is would undo it. Bringing version ${version} in takes ${possessive(who)} ${partsWords(theirs)}.`, value: null };
      }

      if (taken.length === 0) {
        return { kind: 'keep', label: 'Yours kept', text: `You changed its ${partsWords(note.kept.map(partWords))} too. Your draft keeps yours.`, value: null };
      }

      return {
        kind: 'keep',
        label: 'Both kept',
        text: `You changed its ${partsWords(mine)} and ${who} its ${partsWords(theirs)}. Your draft takes ${possessive(who)} ${partsWords(taken)} and keeps your ${partsWords(mine)}.`,
        value: null,
      };
    }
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
      Tests  1018 passed (1018)
All files pass linting.
                    | Initial total          | 535.20 kB
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/templates/field-changes.ts client/src/app/admin/templates/review-model.ts
git add client/src/app/admin/templates/review-model.spec.ts client/src/app/admin/templates/testing.ts
git commit -q -F - <<'EOF'
feat(client): the publish review's words: what each change does to the records, and what a newer version changed

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: Review and publish

Decisions 152 to 154. The review page shows the template change notice, holds Publish back for problems or a newer version, brings a newer version in, publishes, and hands the template's page the versions for its notice.

**Files:**
- Create: `client/src/app/admin/templates/change-table.ts`, `client/src/app/admin/templates/publish-page.css`, `client/src/app/admin/templates/publish-page.html`, `client/src/app/admin/templates/publish-page.ts`, `client/src/app/admin/templates/published-notice.ts`
- Modify: `client/src/app/admin/admin.routes.ts`, `client/src/app/admin/templates/template-page.html`, `client/src/app/admin/templates/template-page.ts`
- Test: `client/src/app/admin/admin.routes.spec.ts`, `client/src/app/admin/templates/publish-page.spec.ts`, `client/src/app/admin/templates/template-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/admin/admin.routes.spec.ts`, replace:

~~~~ts
    expect(adminRoutes.find((route) => route.path === 'settings')).toMatchObject({ canActivate: [adminGuard], canDeactivate: [unsavedChangesGuard] });
  });
});
~~~~

with:

~~~~ts
    expect(adminRoutes.find((route) => route.path === 'settings')).toMatchObject({ canActivate: [adminGuard], canDeactivate: [unsavedChangesGuard] });
  });

  it('open Templates, a template and its review for Administrators, the template asking before unsaved changes are left', () => {
    expect(adminRoutes.find((route) => route.path === 'templates')).toMatchObject({ canActivate: [adminGuard] });
    expect(adminRoutes.find((route) => route.path === 'templates/:id')).toMatchObject({ canActivate: [adminGuard], canDeactivate: [unsavedChangesGuard] });
    expect(adminRoutes.find((route) => route.path === 'templates/:id/publish')).toMatchObject({ canActivate: [adminGuard], title: 'Review and publish' });
  });
});
~~~~

Create `client/src/app/admin/templates/publish-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import type { MeResponse, TemplateReview } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Handover } from '../../shared/handover';
import { LookupsService } from '../../shared/lookups.service';
import { ToastService } from '../../shared/toast.service';
import { words } from '../../testing';
import { MARCUS, NOW } from '../testing';
import { PublishPage } from './publish-page';
import { REVIEW_BASE, REVIEW_DRAFT, SAMS_V4, registerItem, reviewOf } from './testing';

describe('PublishPage', () => {
  const show = vi.fn();
  let http: HttpTestingController;
  const id = reviewOf().template.id;
  const url = `/api/v1/templates/${id}/draft`;
  const LABELS: Readonly<Record<string, string>> = { 'depends-on': 'Depends on', 'integrates-with': 'Integrates with' };

  beforeEach(() => {
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user: signal<MeResponse | null>(MARCUS) } },
        { provide: ToastService, useValue: { show } },
        { provide: LookupsService, useValue: { values: () => [], label: (_category: string, code: string) => LABELS[code] ?? code } },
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

  async function render(review: TemplateReview = reviewOf()) {
    const fixture = TestBed.createComponent(PublishPage);
    fixture.componentRef.setInput('id', id);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: `${url}/review` }).flush(review);
    await settle(fixture);
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const tables = (page: HTMLElement) => [...page.querySelectorAll('app-change-table')].map((t) => words(t.querySelector('.rsec__head')));

  it('shows the change notice: what the draft adds, removes and changes, and what each does to the systems', async () => {
    const { page } = await render();

    expect(words(page.querySelector('nav'))).toBe('Administration › Templates › Vended System Administrators only');
    expect(words(page.querySelector('.plate__strip'))).toBe('VITALS · Template change notice Vended System · draft by Marcus Lee, started Oct 1 from v3');
    expect(words(page.querySelector('.ecn__title'))).toBe(
      'Vended System · template for systems Review and publish What version 4 changes, compared with version 3. Publishing makes it the version new Vended Systems start from. The 7 systems already made with it stay as they are until each one’s editor accepts the update.',
    );
    expect([...page.querySelectorAll('.ecn__grid .cell')].map((c) => words(c))).toEqual([
      'Fields added 4 2 in a new section, Operations',
      'Fields removed 1 2 systems have a value; they keep it',
      'Fields changed 4 1 renamed, 1 moved, 3 with new settings',
      'Systems offered it 7 5 on v3, 2 on v2',
    ]);
    expect(words(page.querySelector('.lossless strong'))).toBe('No system loses a value.');
    expect(tables(page)).toEqual(['Fields added 4 New section Operations, after License and contract', 'Fields removed 1', 'Fields changed 4']);
    expect([...page.querySelectorAll('#h-added')].length).toBe(1);
    const added = page.querySelectorAll('app-change-table')[0]!;
    expect([...added.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Change', 'Field in version 4', 'What the 7 systems get']);
    expect(words(added.querySelectorAll('tbody tr')[2])).toBe(
      '+ Added Maintenance window TXT Operations · pinned · up to 120 characters Takes over Harbor HR’s own field Harbor HR already has a field of its own with this key. When Harbor HR takes the update, it becomes this field and keeps its value: Sundays 02:00–04:00 Central (vendor-managed) Starts empty on the other 6',
    );
    const changed = page.querySelectorAll('app-change-table')[2]!;
    expect(words(changed.querySelectorAll('tbody tr')[0])).toBe(
      'Δ Changed Servers LIST Environments · core field Columns Host name, IP addresses, role, environment, URL, notes Host name , DNS aliases , IP addresses , role , environment , URL , notes New column starts empty Each server gets an empty DNS aliases cell. Nothing moves.',
    );
    expect(words(changed.querySelector('.diff'))).toBe('DNS aliases');
    expect(words(changed.querySelectorAll('tbody tr')[1]!.querySelector('.chg__meta'))).toBe('TXT Vendor · key escalationNotes stays');
    expect([...page.querySelectorAll('.pubwhat > div')].map((d) => words(d))).toEqual([
      'New systems “New system” offers version 4 of Vended System from the moment you publish.',
      'The 7 existing systems Stay on their version. Each shows Review template update , and moves when its editor accepts. There’s no bulk upgrade.',
      'The draft Becomes version 4 and closes. Publishing goes in the audit log, under your name.',
    ]);
    expect(words(page.querySelector('.savebar'))).toBe('v 4 Checked against the current version when you press Publish, in case someone else published first. Back to the draft Publish version 4');
  });

  it('publishes the next version, then opens the template on its records', async () => {
    const { fixture, page } = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    page.querySelector<HTMLButtonElement>('#pub-go')!.click();
    TestBed.tick();
    const request = http.expectOne({ method: 'POST', url: `${url}/publish` });
    expect(request.request.body).toEqual({ concurrencyStamp: 'stamp-1' });
    request.flush({});
    await settle(fixture);

    expect(navigate).toHaveBeenCalledWith(['/admin/templates', id], { queryParams: { view: 'records' } });
    expect(TestBed.inject(Handover).take(id, 'published')).toEqual({ from: 3, to: 4 });
  });

  it('says someone else published meanwhile, shows what they changed, and brings it into the draft', async () => {
    const { fixture, page } = await render(reviewOf({ newer: SAMS_V4 }));

    expect(words(page.querySelector('#conflict-n'))).toBe(
      '3 4 Not published Sam Whitaker published version 4 at 14:20, after you started this draft Your draft started from version 3, so publishing it as it is would undo what Sam changed. Bring Sam’s changes into your draft, check the review again, and publish it as version 5. Bring version 4 into my draft See what Sam changed',
    );
    expect(tables(page)[0]).toBe('What Sam’s version 4 changed 2 Published today at 14:20');
    expect(words(page.querySelector('app-change-table tbody tr'))).toBe(
      'Δ Changed License count NUM License and contract Help None Named users. Count shared kiosk accounts once. Both kept You changed its range and Sam its help text. Your draft takes Sam’s help text and keeps your range.',
    );
    expect(words(page.querySelector('.savebar__status'))).toBe('v 4 Not published Bring version 4 into the draft first.');

    page.querySelector<HTMLButtonElement>('#pub-go')!.click();
    await settle(fixture);
    http.expectNone(`${url}/publish`);

    page.querySelector<HTMLButtonElement>('#conflict-n .btn--primary')!.click();
    TestBed.tick();
    const bring = http.expectOne({ method: 'POST', url: `${url}/bring-in` });
    expect(bring.request.body).toEqual({ concurrencyStamp: 'stamp-1', version: 4 });
    bring.flush({});
    await new Promise((resolve) => setTimeout(resolve, 0));
    http.expectOne({ method: 'GET', url: `${url}/review` }).flush(reviewOf({ fromVersion: 4, toVersion: 5, base: SAMS_V4.definition, concurrencyStamp: 'stamp-2', template: registerItem({ currentVersion: 4 }) }));
    await settle(fixture);

    expect(page.querySelector('#conflict-n')).toBeNull();
    expect(words(page.querySelector('#rebased-n'))).toBe(
      'Your draft now includes Sam’s version 4 Where you both changed the same thing, yours stays. Below is what your draft changes compared with version 4. It publishes as version 5.',
    );
    expect(show).toHaveBeenCalledWith('Version 4 brought into your draft. It publishes as version 5.');
    expect(words(page.querySelector('#pub-go'))).toBe('Publish version 5');
  });

  it('says nothing was published when someone else published while the review was open', async () => {
    const { fixture, page } = await render();

    page.querySelector<HTMLButtonElement>('#pub-go')!.click();
    TestBed.tick();
    http.expectOne({ method: 'POST', url: `${url}/publish` }).flush({ title: 'Sam Whitaker published version 4 since this draft was started.', currentVersion: 4 }, { status: 409, statusText: 'Conflict' });
    await new Promise((resolve) => setTimeout(resolve, 0));
    http.expectOne({ method: 'GET', url: `${url}/review` }).flush(reviewOf({ newer: SAMS_V4 }));
    await settle(fixture);

    expect(words(page.querySelector('#conflict-n p'))).toContain('Nothing was published, and your draft is kept as it was.');
  });

  it('reads the draft again when someone saved it after the review was opened', async () => {
    const { fixture, page } = await render();

    page.querySelector<HTMLButtonElement>('#pub-go')!.click();
    TestBed.tick();
    http.expectOne({ method: 'POST', url: `${url}/publish` }).flush({ title: 'Someone else saved this draft.', currentConcurrencyStamp: 'stamp-2' }, { status: 409, statusText: 'Conflict' });
    await new Promise((resolve) => setTimeout(resolve, 0));
    http.expectOne({ method: 'GET', url: `${url}/review` }).flush(reviewOf({ concurrencyStamp: 'stamp-2' }));
    await settle(fixture);

    expect(words(page.querySelector('#stale-n h2'))).toBe('The draft changed after you opened this review');
  });

  it('holds publishing back while the draft has problems', async () => {
    const { fixture, page } = await render(reviewOf({ problems: [{ path: 'fields[5].label', message: 'Enter a label.' }] }));

    expect(words(page.querySelector('#problems-n'))).toBe('1 To fix 1 problem to fix before you can publish Enter a label. Back to the draft');
    expect(words(page.querySelector('.savebar__status'))).toBe('v 4 Not published Fix the draft’s problems first.');
    page.querySelector<HTMLButtonElement>('#pub-go')!.click();
    await settle(fixture);
    http.expectNone(`${url}/publish`);
  });

  it('reviews a new template’s first version', async () => {
    const draft = { sections: REVIEW_BASE.sections, fields: REVIEW_DRAFT.fields.filter((f) => f.key === 'vendorName' || f.key === 'longDescription') };
    const { page } = await render(reviewOf({ fromVersion: 0, toVersion: 1, base: null, draft, fields: [], template: registerItem({ name: 'Cloud Service', currentVersion: 0, publishedAt: null, publishedBy: null, records: [], draft: { baseVersion: 0, createdAt: NOW.toISOString(), createdBy: 'Marcus Lee', updatedAt: NOW.toISOString(), updatedBy: 'Marcus Lee' } }) }));

    expect(words(page.querySelector('.plate__strip'))).toBe('VITALS · Template change notice Cloud Service · draft by Marcus Lee, started today');
    expect(words(page.querySelector('.plate__desc'))).toBe('Version 1 of Cloud Service, a new template. Publishing makes it one people can choose for new systems; until then, nobody can.');
    expect(page.querySelector('.lossless')).toBeNull();
    expect(tables(page)).toEqual(['Fields in version 1 2']);
    expect(words(page.querySelectorAll('.pubwhat > div')[1])).toBe('Existing systems None yet.');
  });

  it('says when there is no draft to publish', async () => {
    const fixture = TestBed.createComponent(PublishPage);
    fixture.componentRef.setInput('id', id);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: `${url}/review` }).flush({ title: 'This template has no draft.' }, { status: 404, statusText: 'Not Found' });
    await settle(fixture);

    expect(words(fixture.nativeElement.querySelector('h1'))).toBe('There’s no draft to publish');
    expect(fixture.nativeElement.querySelector('.regmsg .btn')!.getAttribute('href')).toBe(`/admin/templates/${id}`);
  });
});
~~~~

In `client/src/app/admin/templates/template-page.spec.ts`, replace:

~~~~ts
import { CLOCK } from '../../shared/dates';
~~~~

with:

~~~~ts
import { CLOCK } from '../../shared/dates';
import { Handover } from '../../shared/handover';
~~~~

In `client/src/app/admin/templates/template-page.spec.ts`, replace:

~~~~ts

  it('lists the records made with the template on Records', async () => {
~~~~

with:

~~~~ts

  it('says a version was just published, and starts a new draft from the notice', async () => {
    TestBed.inject(Handover).give(id, 'published', { from: 3, to: 4 });
    const { fixture, page } = await render(editorOf({ draft: null, template: { currentVersion: 4, records: [{ version: 3, records: 5 }, { version: 2, records: 2 }] } }));

    expect(words(page.querySelector('#published-n'))).toBe(
      '3 4 Published Version 4 of Vended System is published New Vended Systems start from it. The 7 systems below are on older versions; each shows “Review template update” until its editor accepts it. Nothing on them has changed yet. Start a new draft',
    );
    expect(document.activeElement).toBe(page.querySelector('#published-n'));
    expect(page.querySelector('app-template-head .rev__v.is-filled')).not.toBeNull();

    page.querySelector<HTMLButtonElement>('#published-n .btn')!.click();
    TestBed.tick();
    http.expectOne({ method: 'PUT', url }).flush(editorOf());
    await settle(fixture);
    expect(page.querySelector('#published-n')).toBeNull();
    expect(show).toHaveBeenCalledWith('Draft started. It saves itself as you go; only Administrators see it.');
  });

  it('lists the records made with the template on Records', async () => {
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests |\[ERROR\] TS[0-9]+" | sed -E "s/ \[plugin.*//" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] TS2307: Cannot find module './publish-page' or its corresponding type declarations.
~~~~

- [ ] **Step 3: The page, its tables and the notice**

In `client/src/app/admin/admin.routes.ts`, replace:

~~~~ts
  { path: 'templates', loadComponent: () => import('./templates/templates-page').then((m) => m.TemplatesPage), canActivate: [adminGuard], title: 'Templates' },
~~~~

with:

~~~~ts
  { path: 'templates', loadComponent: () => import('./templates/templates-page').then((m) => m.TemplatesPage), canActivate: [adminGuard], title: 'Templates' },
  {
    path: 'templates/:id/publish',
    loadComponent: () => import('./templates/publish-page').then((m) => m.PublishPage),
    canActivate: [adminGuard],
    title: 'Review and publish',
  },
~~~~

Create `client/src/app/admin/templates/change-table.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { ReviewRow } from './review-model';

const MARKS = { add: { symbol: '+', said: 'Added' }, del: { symbol: '−', said: 'Removed' }, chg: { symbol: 'Δ', said: 'Changed' } } as const;

/**
 * One table of the publish review (the template change notice's shape, from the record's "Review template update"):
 * each field's mark, name, type and place, what changed on it (before, struck, and after), and what that does.
 */
@Component({
  selector: 'app-change-table',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="rsec" [attr.aria-labelledby]="'h-' + name()">
      <div class="rsec__head">
        <h2 class="rsec__title" [id]="'h-' + name()" tabindex="-1">{{ title() }}</h2>
        <span class="count">{{ rows().length }}</span>
        @if (end(); as end) {
          <span class="rsec__end"><ng-content select="[end]" />{{ end }}</span>
        }
      </div>
      <div class="rsec__body rsec__body--flush">
        <table class="chg">
          <colgroup><col class="c-mark" /><col class="c-field" /><col /></colgroup>
          <thead>
            <tr><th scope="col"><span class="sr-only">Change</span></th><th scope="col">{{ fieldHead() }}</th><th scope="col">{{ effectHead() }}</th></tr>
          </thead>
          <tbody>
            @for (row of rows(); track row.key) {
              <tr>
                <td [class]="'mk mk--' + row.mark"><span class="mkblk" aria-hidden="true">{{ marks[row.mark].symbol }}</span><span class="sr-only">{{ marks[row.mark].said }}</span></td>
                <th scope="row">
                  <span class="chg__name">{{ row.label }}</span>
                  <span class="chg__meta">
                    <span class="tcode">{{ row.code }}</span>{{ row.meta.join(' · ') }}
                    @if (row.keyStays) {
                      {{ row.meta.length > 0 ? '·' : '' }} key <span class="mono">{{ row.key }}</span> stays
                    }
                  </span>
                  @if (row.attributes.length > 0) {
                    <dl class="attrs">
                      @for (a of row.attributes; track a.name) {
                        <dt class="label">{{ a.name }}</dt>
                        <dd>
                          <del>{{ a.before }}</del><app-icon name="arrow" size="xs" /><ins>@for (part of a.after; track $index) {@if (part.fresh) {<span class="diff">{{ part.text }}</span>} @else {{{ part.text }}}}</ins>
                        </dd>
                      }
                    </dl>
                  }
                </th>
                <td class="chg__eff">
                  @for (e of row.effects; track $index) {
                    <div class="effect">
                      <span [class]="'effect__k effect__k--' + e.kind">
                        @switch (e.kind) {
                          @case ('keep') {
                            <app-icon name="check" size="xs" />
                          }
                          @case ('move') {
                            <app-icon name="arrow" size="xs" />
                          }
                          @case ('fix') {
                            <app-icon name="alert" size="xs" />
                          }
                        }
                        {{ e.label }}
                      </span>
                      @if (e.text || e.value) {
                        <span>
                          {{ e.text }}
                          @if (e.value) {
                            <span class="val">{{ e.value }}</span>
                          }
                        </span>
                      }
                    </div>
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
  styles: `
    :host { display: block; }
    .chg col.c-field { width: calc(var(--col-chg-field) + var(--s-9) + var(--s-6)); }
    .chg .chg__eff .effect + .effect { margin-top: var(--s-2); }
    .rsec__title:focus { outline: none; }
  `,
})
export class ChangeTable {
  /** The table's name, for its heading's id ("added"). */
  readonly name = input.required<string>();
  readonly title = input.required<string>();
  readonly fieldHead = input.required<string>();
  readonly effectHead = input.required<string>();
  readonly rows = input.required<readonly ReviewRow[]>();
  /** What the head says at its end ("Operations, after License and contract"). */
  readonly end = input<string | null>(null);

  protected readonly marks = MARKS;
}
~~~~

Create `client/src/app/admin/templates/publish-page.css`:

~~~~css
:host { display: block; }
.ecn__v--draft { display: inline-grid; place-items: center; min-width: calc(var(--fs-plate) * 0.7); padding: var(--s-2) var(--s-1) 0; border: var(--line-2) dashed var(--c-amber); border-radius: var(--r-1); }
.ecn__rev-k b { color: var(--c-on-block); }
.pubwhat { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--line); background: var(--c-hairline); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); margin: 0; overflow: hidden; }
.pubwhat > div { background: var(--c-raised); padding: var(--s-3) var(--s-4); }
.pubwhat dt { display: flex; align-items: center; gap: var(--s-1); margin-bottom: var(--s-1); }
.pubwhat dd { margin: 0; font-size: var(--fs-sm); }
.pubwhat dd b { font-weight: 600; }
.notice__rev .new { display: inline-grid; place-items: center; min-width: var(--s-7); padding: var(--s-1) var(--s-1) 0; border: var(--line-2) dashed currentColor; border-radius: var(--r-1); }
.notice--err .notice__rev .new { text-decoration: line-through; text-decoration-thickness: var(--line-2); }
.notice:focus, .callout:focus { outline-offset: var(--s-1); }
.savebar { position: sticky; bottom: var(--s-4); z-index: 2; }
.savebar__status { flex: 1 1 360px; }
.draftst { display: inline-flex; align-items: center; gap: var(--s-2) var(--s-3); flex-wrap: wrap; }
.draftst__t { color: var(--c-steel); }
.saving { display: inline-flex; align-items: center; gap: var(--s-2); color: var(--c-ink); font-weight: 600; }
.notsaved { display: inline-flex; align-items: center; gap: var(--s-2); color: var(--c-red); font-weight: 600; }
.notsaved::before { content: ''; width: var(--s-3); height: var(--s-3); flex: none; background: var(--c-red); border: var(--line) solid var(--c-red); }
@media (max-width: 1100px) { .pubwhat { grid-template-columns: minmax(0, 1fr); } }
@media (max-width: 520px) { .actions .btn { flex: 1 1 auto; } }
@media (forced-colors: active) { .notsaved::before { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; } }
~~~~

Create `client/src/app/admin/templates/publish-page.html`:

~~~~html
<section class="screen" aria-labelledby="pr-title">
  <nav aria-label="Breadcrumb">
    <p class="eyebrow">
      <a routerLink="/admin">Administration</a> › <a routerLink="/admin/templates">Templates</a>
      @if (review(); as r) {
        › <a [routerLink]="['/admin/templates', id()]">{{ r.template.name }}</a>
      }
      <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span>
    </p>
  </nav>

  @if (failure(); as failure) {
    <div class="reg">
      <div class="regmsg">
        <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
        <div class="regmsg__body" role="alert">
          <h1 class="page-title" id="pr-title" tabindex="-1" data-focus>{{ missing() ? 'There’s no draft to publish' : 'The review didn’t load' }}</h1>
          <p>{{ missing() ? 'It was published or discarded meanwhile, or the template doesn’t exist.' : failure }}</p>
          <div class="actions">
            @if (missing()) {
              <a class="btn btn--primary" [routerLink]="['/admin/templates', id()]"><app-icon name="template" />Go to the template</a>
            } @else {
              <button class="btn" type="button" (click)="reload()"><app-icon name="retry" />Try again</button>
            }
          </div>
        </div>
      </div>
    </div>
  } @else if (review(); as r) {
    @let c = changes()!;
    @let to = r.toVersion;

    @if (newer(); as n) {
      <div class="notice notice--err" tabindex="-1" id="conflict-n">
        <div class="notice__k">
          <span class="notice__rev" aria-hidden="true"><span class="old">{{ r.fromVersion }}</span><app-icon name="arrow" /><span class="notice__big new">{{ n.version }}</span></span>
          <span class="notice__small">Not published</span>
        </div>
        <div class="notice__txt">
          <h2>{{ newerHeading() }}</h2>
          <p>
            Your draft started from version {{ r.fromVersion }}, so publishing it as it is would undo what {{ publisher() }} changed.
            @if (refused()) {
              Nothing was published, and your draft is kept as it was.
            }
            Bring {{ publisher() === 'you' ? 'those' : publisher() + '’s' }} changes into your draft, check the review again, and publish it as version {{ n.version + 1 }}.
          </p>
        </div>
        <div class="notice__act">
          <button class="btn btn--sm btn--primary" type="button" [attr.aria-disabled]="bringing() || null" (click)="bringIn()">
            <app-icon name="retry" size="xs" />{{ bringing() ? 'Bringing it in…' : 'Bring version ' + n.version + ' into my draft' }}
          </button>
          <a class="btn btn--sm" href="#h-newer" (click)="seeTheirs($event)">See what {{ publisher() }} changed</a>
        </div>
      </div>
    }
    @if (rebased(); as b) {
      <div class="callout callout--go" tabindex="-1" id="rebased-n">
        <app-icon name="check" size="md" />
        <div>
          <strong>Your draft now includes {{ b.who === 'you' ? 'your' : b.who + '’s' }} version {{ b.version }}</strong>Where you both changed the same thing, yours stays. Below is what your
          draft changes compared with version {{ b.version }}. It publishes as version {{ to }}.
        </div>
      </div>
    }
    @if (stale()) {
      <div class="notice notice--warn" tabindex="-1" id="stale-n">
        <div class="notice__k"><span class="notice__slot" aria-hidden="true"><app-icon name="history" /></span><span class="notice__small">Not published</span></div>
        <div class="notice__txt">
          <h2>The draft changed after you opened this review</h2>
          <p>Someone saved it meanwhile, so nothing was published. The review below shows the draft as it is now: check it, then publish.</p>
        </div>
      </div>
    }
    @if (r.problems.length > 0) {
      <div class="notice notice--err" tabindex="-1" id="problems-n">
        <div class="notice__k"><span class="notice__big">{{ r.problems.length }}</span><span class="notice__small">To fix</span></div>
        <div class="notice__txt">
          <h2>{{ r.problems.length }} {{ r.problems.length === 1 ? 'problem' : 'problems' }} to fix before you can publish</h2>
          <ul class="plist plist--err">
            @for (p of r.problems; track $index) {
              <li><span class="msg">{{ p.message }}</span></li>
            }
          </ul>
        </div>
        <div class="notice__act"><a class="btn btn--sm" [routerLink]="['/admin/templates', id()]"><app-icon name="chevl" size="xs" />Back to the draft</a></div>
      </div>
    }

    <header class="ecn">
      <div class="plate__strip" aria-hidden="true"><span>VITALS · Template change notice</span><span>{{ strip() }}</span></div>
      <div class="ecn__body">
        <div class="ecn__rev" role="img" [attr.aria-label]="r.fromVersion > 0 ? 'From version ' + r.fromVersion + ' to version ' + to : 'Version 1, the first'">
          <span class="ecn__rev-k">Version</span>
          <span class="ecn__vers"><span class="ecn__v ecn__v--old">{{ r.fromVersion > 0 ? r.fromVersion : '–' }}</span><app-icon name="arrow" /><span class="ecn__v ecn__v--draft">{{ to }}</span></span>
          <span class="ecn__rev-k">Draft · <b>not published</b></span>
        </div>
        <div class="ecn__main">
          <div class="ecn__title">
            <p class="eyebrow">{{ r.template.name }} · template for {{ unit()[1] }}</p>
            <h1 id="pr-title" tabindex="-1" data-focus>Review and publish</h1>
            <p class="plate__desc">
              @if (r.fromVersion > 0) {
                What version {{ to }} changes, compared with version {{ r.fromVersion }}. Publishing makes it the version new {{ r.template.name }}s start from.
                @if (total() > 0) {
                  The {{ total() === 1 ? unit()[0] : total() + ' ' + unit()[1] }} already made with it stay{{ total() === 1 ? 's' : '' }} as {{ total() === 1 ? 'it is until its' : 'they are until each one’s' }} editor accepts the update.
                } @else {
                  No {{ unit()[0] }} uses it yet.
                }
              } @else {
                Version 1 of {{ r.template.name }}, a new template. Publishing makes it one people can choose for new {{ unit()[1] }}; until then, nobody can.
              }
            </p>
          </div>
          <dl class="ecn__grid">
            @for (cell of c.cells; track cell.label) {
              <div class="cell"><dt class="label">{{ cell.label }}</dt><dd>{{ cell.count }}<small>{{ cell.note }}</small></dd></div>
            }
          </dl>
        </div>
      </div>
    </header>

    @if (r.fromVersion > 0) {
      <div class="lossless">
        <app-icon name="check" size="md" />
        <div>
          <strong>No {{ unit()[0] }} loses a value.</strong>A removed field’s values stay on each {{ unit()[0] }} as a field of its own, marked “This record only”, as with every
          template update. Values that break a new rule are kept, and the edit page asks for them to be fixed.
        </div>
      </div>
    }

    @if (newer(); as n) {
      <app-change-table name="newer" [title]="'What ' + (publisher() === 'you' ? 'your' : publisher() + '’s') + ' version ' + n.version + ' changed'" [fieldHead]="'Field in version ' + n.version" effectHead="Your draft" [rows]="newerRows()" [end]="newerWhen()" />
    }
    @if (c.added.length > 0) {
      <app-change-table
        name="added"
        [title]="r.fromVersion > 0 ? 'Fields added' : 'Fields in version 1'"
        [fieldHead]="'Field in version ' + to"
        [effectHead]="r.fromVersion > 0 ? 'What the ' + (total() === 1 ? unit()[0] : total() + ' ' + unit()[1]) + ' get' + (total() === 1 ? 's' : '') : 'On a new ' + unit()[0]"
        [rows]="c.added"
        [end]="c.newSection"
      >
        <span end class="addmark">New section</span>
      </app-change-table>
    }
    @if (c.removed.length > 0) {
      <app-change-table name="removed" title="Fields removed" [fieldHead]="'Field in version ' + r.fromVersion" [effectHead]="'What the ' + (total() === 1 ? unit()[0] : total() + ' ' + unit()[1]) + ' get' + (total() === 1 ? 's' : '')" [rows]="c.removed" />
    }
    @if (c.changed.length > 0) {
      <app-change-table name="changed" title="Fields changed" fieldHead="Field and what changed" [effectHead]="'What the ' + (total() === 1 ? unit()[0] : total() + ' ' + unit()[1]) + ' get' + (total() === 1 ? 's' : '')" [rows]="c.changed" />
    }
    @if (r.fromVersion > 0 && c.added.length + c.removed.length + c.changed.length === 0) {
      <div class="callout"><app-icon name="info" size="md" /><div><strong>No field changes</strong>The draft changes only the sections or the order of fields. Records keep every value where it is.</div></div>
    }

    <dl class="pubwhat" aria-label="What publishing does">
      <div>
        <dt class="label"><app-icon name="plus" size="xs" />New {{ unit()[1] }}</dt>
        <dd>“New {{ unit()[0] }}” offers <b>version {{ to }}</b> of {{ r.template.name }} from the moment you publish.</dd>
      </div>
      <div>
        <dt class="label"><app-icon name="systems" size="xs" />{{ total() > 0 ? 'The ' + (total() === 1 ? unit()[0] : total() + ' existing ' + unit()[1]) : 'Existing ' + unit()[1] }}</dt>
        <dd>
          @if (total() > 0) {
            Stay on their version. Each shows <b>Review template update</b>, and moves when its editor accepts. There’s no bulk upgrade.
          } @else {
            None yet.
          }
        </dd>
      </div>
      <div>
        <dt class="label"><app-icon name="history" size="xs" />The draft</dt>
        <dd>Becomes version {{ to }} and closes. Publishing goes in the audit log, under your name.</dd>
      </div>
    </dl>

    <div class="savebar" role="region" aria-label="Publish">
      <div class="savebar__status" role="status">
        <span class="draftst">
          <app-rev-pair [current]="r.fromVersion" [draft]="to" size="sm" [draftOnly]="true" />
          @if (publishing()) {
            <span class="saving"><span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Publishing version {{ to }}…</span>
          } @else if (newer(); as n) {
            <span class="notsaved">Not published</span><span class="draftst__t">Bring version {{ n.version }} into the draft first.</span>
          } @else if (r.problems.length > 0) {
            <span class="notsaved">Not published</span><span class="draftst__t">Fix the draft’s problems first.</span>
          } @else if (actionFailure(); as failure) {
            <span class="notsaved">Not published</span><span class="draftst__t">{{ failure }}</span>
          } @else {
            <span class="draftst__t">Checked against the current version when you press Publish, in case someone else published first.</span>
          }
        </span>
      </div>
      <div class="actions">
        <a class="btn" [routerLink]="['/admin/templates', id()]"><app-icon name="chevl" />Back to the draft</a>
        <button class="btn btn--primary" type="button" id="pub-go" [attr.aria-disabled]="blocked() || publishing() || null" (click)="publish()"><app-icon name="check" />Publish version {{ to }}</button>
      </div>
    </div>
  } @else {
    <h1 class="sr-only" id="pr-title" tabindex="-1" data-focus>Review and publish</h1>
    <p class="muted" role="status">Loading the review…</p>
  }
</section>
~~~~

Create `client/src/app/admin/templates/publish-page.ts`:

~~~~ts
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import type { TemplateReview } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { FIELD_TYPE_REGISTRY } from '../../fields/field-type';
import { provideFieldTypes } from '../../fields/field-types';
import { CLOCK } from '../../shared/dates';
import { Handover } from '../../shared/handover';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { conflictOf, isNotFound, loadFailure } from '../../shared/problems';
import { ToastService } from '../../shared/toast.service';
import { dayWords, timeOf } from '../admin-words';
import { firstName } from '../users-words';
import { ChangeTable } from './change-table';
import { RevPair } from './rev-pair';
import { mergeRows, reviewChanges } from './review-model';
import { byWho, unitOf } from './template-words';
import { TemplatesApi } from './templates-api';

/** What the template's page is told after a publish (`Handover`, `published`): from which version to which. */
export interface PublishedVersion {
  readonly from: number;
  readonly to: number;
}

/**
 * Review and publish (`/admin/templates/{id}/publish`; the admin screens spec 4.4 and the approved sample publish.html):
 * the template change notice of the draft against the version it starts from: what it adds, removes and changes, and
 * what each does to the records that use the template (none loses a value). Publish makes the next version; the
 * template's page then opens on its Records view. When someone else published since the draft was started, the notice
 * says so, shows what their version changed, and offers to bring it into the draft (theirs merged in, the draft's own
 * changes winning); the draft then reviews and publishes as the version after theirs.
 */
@Component({
  selector: 'app-publish-page',
  imports: [ChangeTable, Icon, RevPair, RouterLink],
  providers: [provideFieldTypes()],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './publish-page.html',
  styleUrl: './publish-page.css',
})
export class PublishPage {
  private readonly api = inject(TemplatesApi);
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  private readonly handover = inject(Handover);
  private readonly lookups = inject(LookupsService);
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** The template's id, from the route. */
  readonly id = input.required<string>();

  protected readonly review = signal<TemplateReview | null>(null);
  protected readonly failure = signal<string | null>(null);
  protected readonly missing = signal(false);
  protected readonly publishing = signal(false);
  protected readonly bringing = signal(false);
  /** Publish was refused because of the newer version (the notice says nothing was published). */
  protected readonly refused = signal(false);
  /** Someone saved the draft after this review was read: it was read again. */
  protected readonly stale = signal(false);
  /** The version just brought into the draft, and who published it. */
  protected readonly rebased = signal<{ readonly version: number; readonly who: string } | null>(null);
  /** Why the last action failed, said by the save bar. */
  protected readonly actionFailure = signal<string | null>(null);

  protected readonly unit = computed(() => unitOf(this.review()?.template.appliesTo ?? 'system'));
  protected readonly total = computed(() => this.review()?.template.records.reduce((sum, r) => sum + r.records, 0) ?? 0);
  protected readonly changes = computed(() => {
    const review = this.review();
    return review ? reviewChanges(review, { linkLabel: (code) => this.lookups.label('LinkType', code), types: this.types }) : null;
  });

  protected readonly newer = computed(() => this.review()?.newer ?? null);
  protected readonly newerRows = computed(() => {
    const review = this.review();
    return review?.newer ? mergeRows(review, review.newer, { linkLabel: (code) => this.lookups.label('LinkType', code), types: this.types }, this.publisher()) : [];
  });

  /** "Sam", or "you" when the newer version is yours. */
  protected readonly publisher = computed(() => {
    const newer = this.newer();
    if (!newer) {
      return '';
    }

    return newer.publishedBy === this.auth.user()?.displayName ? 'you' : firstName(newer.publishedBy);
  });

  /** "Sam Whitaker published version 4 at 14:20", "… on Oct 2". */
  protected readonly newerHeading = computed(() => {
    const newer = this.newer();
    if (!newer) {
      return '';
    }

    const at = new Date(newer.publishedAt);
    const day = dayWords(at, this.now());
    const by = byWho(newer.publishedBy, this.auth.user()?.displayName);
    return `${by.charAt(0).toUpperCase()}${by.slice(1)} published version ${newer.version} ${day === 'today' ? `at ${timeOf(at)}` : `on ${day}`}, after you started this draft`;
  });

  protected readonly newerWhen = computed(() => {
    const newer = this.newer();
    if (!newer) {
      return '';
    }

    const at = new Date(newer.publishedAt);
    const day = dayWords(at, this.now());
    return `Published ${day === 'today' ? `today at ${timeOf(at)}` : day}`;
  });

  /** "Vended System · draft by Marcus Lee, started Oct 1 from v3". */
  protected readonly strip = computed(() => {
    const review = this.review();
    const draft = review?.template.draft;
    if (!review || !draft) {
      return '';
    }

    const day = dayWords(new Date(draft.createdAt), this.now());
    return `${review.template.name} · draft by ${draft.createdBy}, started ${day}${review.fromVersion > 0 ? ` from v${review.fromVersion}` : ''}`;
  });

  /** Publishing is held back: someone else published since, or the draft has problems. */
  protected readonly blocked = computed(() => !!this.newer() || (this.review()?.problems.length ?? 0) > 0);

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => void this.load(id));
    });
    const title = inject(Title);
    effect(() => {
      const name = this.review()?.template.name;
      title.setTitle(name ? `Review and publish · ${name} · VITALS` : 'Review and publish · VITALS');
    });
  }

  private async load(id: string): Promise<void> {
    try {
      this.review.set(await this.api.review(id));
      this.failure.set(null);
    } catch (error) {
      this.missing.set(isNotFound(error));
      this.failure.set(loadFailure(error));
    }
  }

  protected async reload(): Promise<void> {
    this.failure.set(null);
    await this.load(this.id());
  }

  protected async publish(): Promise<void> {
    const review = this.review();
    if (!review || this.publishing()) {
      return;
    }

    if (this.blocked()) {
      this.focus(this.newer() ? '#conflict-n' : '#problems-n');
      return;
    }

    this.publishing.set(true);
    this.actionFailure.set(null);
    try {
      await this.api.publish(this.id(), review.concurrencyStamp);
      this.handover.give(this.id(), 'published', { from: review.fromVersion, to: review.toVersion } satisfies PublishedVersion);
      void this.router.navigate(['/admin/templates', this.id()], { queryParams: { view: 'records' } });
    } catch (error) {
      await this.publishRefused(error);
    } finally {
      this.publishing.set(false);
    }
  }

  private async publishRefused(error: unknown): Promise<void> {
    const conflict = conflictOf(error);
    const invalid = error instanceof HttpErrorResponse && error.status === 400;
    if (!conflict && !invalid) {
      this.actionFailure.set(loadFailure(error));
      return;
    }

    await this.load(this.id());
    if (conflict?.stamp) {
      this.stale.set(true);
      this.focus('#stale-n');
    } else if (this.newer()) {
      this.refused.set(true);
      this.focus('#conflict-n');
    } else if (invalid) {
      this.focus('#problems-n');
    } else {
      this.actionFailure.set(conflict!.title);
    }
  }

  /** Brings the version published meanwhile into the draft, then reviews the draft again. */
  protected async bringIn(): Promise<void> {
    const review = this.review();
    const newer = this.newer();
    if (!review || !newer || this.bringing()) {
      return;
    }

    this.bringing.set(true);
    this.actionFailure.set(null);
    try {
      await this.api.bringIn(this.id(), review.concurrencyStamp, newer.version);
      const who = this.publisher();
      await this.load(this.id());
      this.refused.set(false);
      this.stale.set(false);
      this.rebased.set({ version: newer.version, who });
      this.toasts.show(`Version ${newer.version} brought into your draft. It publishes as version ${newer.version + 1}.`);
      this.focus('#rebased-n');
    } catch (error) {
      if (conflictOf(error)) {
        await this.load(this.id());
        this.focus(this.newer() ? '#conflict-n' : '#pr-title');
      } else {
        this.actionFailure.set(loadFailure(error));
      }
    } finally {
      this.bringing.set(false);
    }
  }

  protected seeTheirs(event: Event): void {
    event.preventDefault();
    this.focus('#h-newer');
  }

  private focus(selector: string): void {
    afterNextRender(
      () => {
        const target = this.host.nativeElement.querySelector<HTMLElement>(selector);
        target?.scrollIntoView?.({ block: 'start' });
        target?.focus({ preventScroll: true });
      },
      { injector: this.injector },
    );
  }
}
~~~~

Create `client/src/app/admin/templates/published-notice.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { TemplateRegisterItem } from '../../api/types';
import { Icon } from '../../shared/icon';
import type { PublishedVersion } from './publish-page';
import { unitOf } from './template-words';

/**
 * The notice a template's page shows after a publish (the publish sample's last state): the draft's slot filled in, the
 * version published, and what that means for the records on older versions listed below. With no draft left, it offers
 * to start a new one.
 */
@Component({
  selector: 'app-published-notice',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="notice notice--go" tabindex="-1" id="published-n">
      <div class="notice__k">
        <span class="notice__rev" aria-hidden="true"><span class="old">{{ published().from || '–' }}</span><app-icon name="arrow" /><span class="notice__big new is-filled">{{ published().to }}</span></span>
        <span class="notice__small">Published</span>
      </div>
      <div class="notice__txt">
        <h2>Version {{ published().to }} of {{ template().name }} is published</h2>
        <p>{{ said() }}</p>
      </div>
      @if (canStart()) {
        <div class="notice__act"><button class="btn btn--sm" type="button" (click)="start.emit()"><app-icon name="edit" size="xs" />Start a new draft</button></div>
      }
    </div>
  `,
  styles: `
    :host { display: block; }
    .notice__rev .new { display: inline-grid; place-items: center; min-width: var(--s-7); padding: var(--s-1) var(--s-1) 0; border: var(--line-2) solid currentColor; border-radius: var(--r-1); background: var(--c-on-go); color: var(--c-go); }
    .notice__rev .new.is-filled { animation: fillgo 900ms var(--ease) both; }
    @keyframes fillgo {
      0%, 55% { background: transparent; color: var(--c-on-go); border-style: dashed; }
      100% { background: var(--c-on-go); color: var(--c-go); border-style: solid; }
    }
    @media (prefers-reduced-motion: reduce) { .notice__rev .new.is-filled { animation: none; } }
  `,
})
export class PublishedNotice {
  readonly published = input.required<PublishedVersion>();
  readonly template = input.required<TemplateRegisterItem>();
  /** The template has no draft now, so a new one can be started. */
  readonly canStart = input(true);

  readonly start = output();

  /** "New Vended Systems start from it. The 7 systems below are on older versions; …". */
  protected readonly said = computed(() => {
    const t = this.template();
    const [one, many] = unitOf(t.appliesTo);
    if (this.published().from === 0) {
      return `People can choose it for new ${many} from now on.`;
    }

    const older = t.records.filter((r) => r.version < t.currentVersion).reduce((sum, r) => sum + r.records, 0);
    if (older === 0) {
      return `New ${t.name}s start from it. No ${one} is on an older version.`;
    }

    return `New ${t.name}s start from it. The ${older === 1 ? one : `${older} ${many}`} below ${older === 1 ? 'is on an older version; it shows' : 'are on older versions; each shows'} “Review template update” until its editor accepts it. Nothing on them has changed yet.`;
  });
}
~~~~

In `client/src/app/admin/templates/template-page.html`, replace:

~~~~html
    <app-template-head [editor]="e" [view]="current()" (viewChange)="setView($event)" (rename)="renaming.set(true)" />
~~~~

with:

~~~~html
    @if (published(); as p) {
      <app-published-notice [published]="p" [template]="e.template" [canStart]="!e.draft && !e.template.isArchived" (start)="startAfterPublish()" />
    }
    <app-template-head [editor]="e" [view]="current()" [filled]="!!published()" (viewChange)="setView($event)" (rename)="renaming.set(true)" />
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
import { TemplateRecords } from './template-records';
~~~~

with:

~~~~ts
import { TemplateRecords } from './template-records';
import type { PublishedVersion } from './publish-page';
import { PublishedNotice } from './published-notice';
import { Handover } from '../../shared/handover';
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, FieldDialog, FieldPanel, FieldPreview, Icon, NgTemplateOutlet, NoFieldPanel, RouterLink, TemplateHead, TemplatePreview, TemplateRecords, TemplateSection, TypeSettings],
~~~~

with:

~~~~ts
  imports: [DetailsDialog, DiscardDialog, DraftBar, DraftLeaveDialog, DraftNotices, FieldDialog, FieldPanel, FieldPreview, Icon, NgTemplateOutlet, NoFieldPanel, PublishedNotice, RouterLink, TemplateHead, TemplatePreview, TemplateRecords, TemplateSection, TypeSettings],
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
  private readonly sectionViews = viewChildren(TemplateSection);
~~~~

with:

~~~~ts
  private readonly sectionViews = viewChildren(TemplateSection);
  private readonly handover = inject(Handover);
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
  protected readonly announcement = signal('');
~~~~

with:

~~~~ts
  protected readonly announcement = signal('');
  /** The version just published on the review page (the notice above the head). */
  protected readonly published = signal<PublishedVersion | null>(null);
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts
    try {
      await this.store.load(id);
      this.loaded.set(true);
~~~~

with:

~~~~ts
    const published = this.handover.take<PublishedVersion>(id, 'published');
    if (published) {
      this.published.set(published);
    }

    try {
      await this.store.load(id);
      this.loaded.set(true);
      if (published) {
        this.focus('#published-n');
      }
~~~~

In `client/src/app/admin/templates/template-page.ts`, replace:

~~~~ts

  /** Try again after a failed load, Reload the template when the draft went, or Reload the draft after a conflict. */
~~~~

with:

~~~~ts

  /** "Start a new draft" on the published notice: the notice goes, and a draft starts. */
  protected async startAfterPublish(): Promise<void> {
    this.published.set(null);
    await this.edit();
  }

  /** Try again after a failed load, Reload the template when the draft went, or Reload the draft after a conflict. */
~~~~

- [ ] **Step 4: Run them and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  1028 passed (1028)
All files pass linting.
                    | Initial total          | 535.20 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open Review and publish on Vended System's draft, publish it, and on a new draft let another version be published meanwhile (`PUT templates/{id}`) and bring it in, in light and dark, wide and at 390 px, beside `publish.html` (#review, #conflict, #rebased, #published). They should match in layout, words and states; the differences the plans choose are Decision 157's.

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/admin.routes.ts client/src/app/admin/templates/change-table.ts client/src/app/admin/templates/publish-page.css client/src/app/admin/templates/publish-page.html client/src/app/admin/templates/publish-page.ts client/src/app/admin/templates/published-notice.ts client/src/app/admin/templates/template-page.html client/src/app/admin/templates/template-page.ts
git add client/src/app/admin/admin.routes.spec.ts client/src/app/admin/templates/publish-page.spec.ts client/src/app/admin/templates/template-page.spec.ts
git commit -q -F - <<'EOF'
feat(client): Review and publish, with someone else's version brought into the draft, and the published notice

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: The end-to-end tests

Decision 155. `e2e/templates.spec.ts` walks through the spec's journeys; `accessibility.spec.ts` checks four template screens in Light and Dark, and `screens.spec.ts` takes their pictures. They test what plans 1 to 3 built, so they pass when first run.

**Files:**
- Test: `client/e2e/accessibility.spec.ts`, `client/e2e/screens.spec.ts`, `client/e2e/templates.spec.ts`

- [ ] **Step 1: Write the tests**

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts
      await expect(page.getByRole('dialog', { name: 'New user' })).toBeVisible();
~~~~

with:

~~~~ts
      await expect(page.getByRole('dialog', { name: 'New user' })).toBeVisible();
    },
  },
  {
    name: 'the Templates list',
    open: async (page) => {
      await page.goto('/admin/templates');
      await expect(page.locator('tbody tr.rrow').first()).toBeVisible();
    },
  },
  {
    name: 'a template’s fields, one field’s settings open',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001');
      await page.locator('[data-id="f:licenseCount"] .frow__btn').click();
      await expect(page.locator('#fp-title')).toHaveText('License count');
    },
  },
  {
    name: 'a template’s preview',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001?view=preview');
      await expect(page.locator('app-template-preview app-edit-section').first()).toBeVisible();
    },
  },
  {
    name: 'a template’s records',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001?view=records');
      await expect(page.locator('app-template-records [role="status"]')).toBeVisible();
~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
  {
    name: 'search-empty',
~~~~

with:

~~~~ts
  {
    name: 'templates-list',
    open: async (page) => {
      await page.goto('/admin/templates');
      await expect(page.locator('tbody tr.rrow').first()).toBeVisible();
    },
  },
  {
    name: 'template-editor',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001');
      await page.locator('[data-id="f:licenseCount"] .frow__btn').click();
      await expect(page.locator('#fp-title')).toHaveText('License count');
    },
  },
  {
    name: 'template-preview',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001?view=preview');
      await expect(page.locator('app-template-preview app-edit-section').first()).toBeVisible();
    },
  },
  {
    name: 'template-records',
    open: async (page) => {
      await page.goto('/admin/templates/5eed0000-0000-7000-8000-000000000001?view=records');
      await expect(page.locator('app-template-records [role="status"]')).toBeVisible();
    },
  },
  {
    name: 'search-empty',
~~~~

Create `client/e2e/templates.spec.ts`:

~~~~ts
import { type Browser, type Page, expect, test } from '@playwright/test';
import { api, chooseTheme, expectAccessible, signIn, words } from './support';

/** Sam Whitaker, another Administrator, who publishes a version while a draft is open. */
const SAM = { userName: 'swhitaker', displayName: 'Sam Whitaker', password: 'Sam-Whitaker-Admin-1' };

interface Definition {
  readonly sections: readonly { key: string; title: string; order: number }[];
  readonly fields: readonly { key: string; section: string; label: string; type: string; settings: object | null; help: string | null; required: boolean; order: number; pinned: boolean }[];
}

interface Editor {
  readonly template: { readonly id: string; readonly currentVersion: number };
  readonly draft: { readonly concurrencyStamp: string } | null;
  readonly base: Definition | null;
}

/** Waits until the draft has saved itself (the save bar says when). */
async function saved(page: Page): Promise<void> {
  await expect(page.locator('app-draft-bar .draftst__t')).toContainText(/saved/);
}

/** Adds a field of a type to a section with the Add field dialog, and waits for its settings. */
async function addField(page: Page, section: string, type: string, label: string): Promise<void> {
  await page.getByRole('button', { name: `Add field to ${section}` }).click();
  const dialog = page.getByRole('dialog', { name: `Add field to ${section}` });
  await dialog.locator('.type').filter({ has: page.locator('.type__name', { hasText: new RegExp(`^${type}$`) }) }).click();
  await dialog.getByLabel(/^Label/).fill(label);
}

/** Waits for a toast to finish appearing, so axe sees its colours as they are. */
async function toast(page: Page, text: string): Promise<void> {
  const shown = page.locator('.toast').filter({ hasText: text });
  await expect(shown).toBeVisible();
  await shown.evaluate((el) => Promise.all(el.getAnimations({ subtree: true }).map((animation) => animation.finished)));
}

/** Signs Sam in on a browser of his own. */
async function samSignsIn(browser: Browser): Promise<Page> {
  const page = await (await browser.newContext()).newPage();
  await page.goto('/sign-in');
  await page.getByLabel('User name').fill(SAM.userName);
  await page.getByLabel('Password', { exact: true }).fill(SAM.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).not.toHaveURL(/\/sign-in/);
  return page;
}

test('templates: an Administrator creates a template, adds a section and fields, publishes it, a system is made with it, and version 2 offers that system the update', async ({ page }) => {
  await signIn(page, '/admin/templates');

  // 1. New template: a draft, with the core fields, that nobody can choose yet.
  await expect(page.getByRole('heading', { level: 1, name: 'Templates' })).toBeVisible();
  await page.getByRole('button', { name: 'New template' }).first().click();
  const create = page.getByRole('dialog', { name: 'New template' });
  await create.getByLabel(/^Name/).fill('Cloud Service');
  await create.getByRole('button', { name: 'Create draft' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Cloud Service' })).toBeVisible();
  await expect(page.locator('app-template-head')).toContainText('Not published yet: nobody can choose it until you publish version 1');

  // 2. A section of its own, then a text field, a table and a link that allows two link types.
  await page.getByRole('button', { name: 'Add section' }).click();
  await page.locator('app-template-section').last().locator('input').fill('Operations');
  await page.keyboard.press('Enter');
  await addField(page, 'Operations', 'Text', 'Maintenance window');
  await expect(page.getByRole('dialog', { name: 'Add field to Operations' }).getByLabel('Key')).toHaveValue('maintenanceWindow');
  await page.getByRole('dialog', { name: 'Add field to Operations' }).getByRole('button', { name: 'Add field' }).click();
  await expect(page.locator('#fp-title')).toHaveText('Maintenance window');

  await addField(page, 'Operations', 'Table', 'License entitlements');
  const table = page.getByRole('dialog', { name: 'Add field to Operations' });
  await table.getByLabel('Column 1, label').fill('Module');
  await table.getByRole('button', { name: 'Add column' }).click();
  await table.getByLabel('Column 2, label').fill('Seats');
  await table.getByLabel('Column 2, type').selectOption('number');
  await table.getByRole('button', { name: 'Add field' }).click();
  await expect(page.locator('#fp-title')).toHaveText('License entitlements');

  await addField(page, 'Operations', 'Link to a system', 'Sign-in provider');
  await page.getByRole('dialog', { name: 'Add field to Operations' }).getByRole('button', { name: 'Add field' }).click();
  const panel = page.locator('app-field-panel');
  await panel.getByRole('checkbox', { name: /^Replaced by/ }).uncheck();
  await panel.getByRole('checkbox', { name: /^Integrates with/ }).uncheck();
  await expect(panel.getByRole('checkbox', { name: /^Depends on/ })).toBeChecked();
  await saved(page);
  await expect(page.locator('#sec-operations, app-template-section').last()).toContainText(words('Sign-in provider Link to a system'));

  // 3. The keyboard moves along the views; Preview draws the edit page from the draft.
  await page.locator('#tab-fields').focus();
  await page.keyboard.press('ArrowRight');
  await expect(page.locator('#tab-preview')).toHaveAttribute('aria-selected', 'true');
  await expect(page.locator('app-template-preview .pframe__strip h2')).toHaveText('Preview · the edit page of a new Cloud Service');
  await expect(page.locator('app-template-preview')).toContainText('Maintenance window');
  await page.keyboard.press('ArrowLeft');
  await expect(page.locator('#tab-fields')).toHaveAttribute('aria-selected', 'true');

  // 4. Review and publish version 1.
  await page.getByRole('button', { name: 'Review and publish v1' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Review and publish' })).toBeVisible();
  await expect(page.locator('app-change-table').first()).toContainText('Fields in version 1');
  await expect(page.locator('app-change-table').first()).toContainText(words('Sign-in provider LINK Operations · Depends on'));
  await page.getByRole('button', { name: 'Publish version 1' }).click();
  await expect(page.locator('#published-n')).toContainText('Version 1 of Cloud Service is published');
  await expect(page.locator('#tab-records')).toHaveAttribute('aria-selected', 'true');
  const id = /\/admin\/templates\/([^/?]+)/.exec(page.url())![1]!;

  // 5. A system made with it: the link offers only the link type the field allows.
  await page.goto('/systems');
  await page.getByRole('button', { name: 'New system' }).click();
  const dialog = page.getByRole('dialog', { name: 'New system' });
  await dialog.locator('.tplcard').filter({ hasText: 'Cloud Service' }).click();
  await dialog.getByRole('textbox', { name: /^Name/ }).fill('Billing Gateway');
  await dialog.getByLabel('Class B, reviewed every 180 days').check();
  await dialog.getByRole('radio', { name: 'Vended', exact: true }).check();
  await dialog.getByRole('button', { name: 'Create system' }).click();
  await expect(page).toHaveURL(/\/systems\/[^/]+\/edit$/);
  await expect(page.getByLabel('Link type for Sign-in provider').locator('option')).toHaveText(['No link type', 'Depends on']);
  await page.getByRole('textbox', { name: 'Maintenance window' }).fill('Sundays 02:00–04:00');
  await page.getByRole('button', { name: 'Save changes' }).click();
  await expect(page).toHaveURL(/\/systems\/[^/]+$/);
  const system = /\/systems\/([^/?]+)/.exec(page.url())![1]!;

  // 6. Version 2: a label changed and a field added; the review says what Billing Gateway gets.
  await page.goto(`/admin/templates/${id}`);
  await page.getByRole('button', { name: 'Edit template' }).click();
  await saved(page);
  await page.locator('[data-id="f:maintenanceWindow"] .frow__btn').click();
  await panel.getByLabel(/^Label/).fill('Maintenance hours');
  await addField(page, 'Operations', 'Text', 'Data classification');
  await page.getByRole('dialog', { name: 'Add field to Operations' }).getByRole('button', { name: 'Add field' }).click();
  await saved(page);
  await page.getByRole('button', { name: 'Review and publish', exact: true }).click();
  await expect(page.locator('.ecn__grid')).toContainText(words('Fields added 1'));
  await expect(page.locator('.ecn__grid')).toContainText(words('Fields changed 1 1 renamed'));
  await expect(page.locator('.ecn__grid')).toContainText(words('Systems offered it 1 1 on v1'));
  await expect(page.locator('app-change-table').filter({ hasText: 'Fields changed' })).toContainText(words('Values stay, under the new label'));
  await page.getByRole('button', { name: 'Publish version 2' }).click();

  // 7. Billing Gateway is behind, and its update is a link away.
  await expect(page.locator('#published-n')).toContainText('Version 2 of Cloud Service is published');
  const row = page.locator('app-template-records tbody tr').filter({ hasText: 'Billing Gateway' });
  await expect(row).toContainText(words('v1 1 behind'));
  await row.getByRole('link', { name: 'Review update on Billing Gateway' }).click();
  await expect(page).toHaveURL(new RegExp(`/systems/${system}/template-update$`));
  await expect(page.getByRole('heading', { level: 1, name: 'Review template update' })).toBeVisible();
  await expect(page.locator('app-template-update-page')).toContainText(words('Data classification TEXT Operations Starts empty'));
  await expect(page.locator('app-template-update-page')).toContainText(words('Label Maintenance window Maintenance hours'));
});

test('templates: someone else publishes while a draft is open; their version is brought into the draft, which publishes after it (axe in light and dark)', async ({ page, browser }) => {
  await signIn(page, '/admin/templates');

  // 1. A published template, Courier Service, and Sam's account.
  const made = await api(page, 'POST', '/templates/drafts', { name: 'Courier Service', appliesTo: 'system' });
  expect(made.status).toBe(201);
  const first = made.json as Editor;
  const id = first.template.id;
  const draft = (await api(page, 'GET', `/templates/${id}/draft`)).json as Editor & { draft: Definition & { concurrencyStamp: string } };
  const fields = [...draft.draft.fields, { key: 'trackingUrl', section: 'certificatesAndSecrets', label: 'Tracking site', type: 'url', settings: null, help: null, required: false, order: 30, pinned: false }];
  const put = await api(page, 'PUT', `/templates/${id}/draft`, { concurrencyStamp: draft.draft.concurrencyStamp, sections: draft.draft.sections, fields });
  expect(put.status).toBe(200);
  const stamp = ((put.json as Editor).draft as { concurrencyStamp: string }).concurrencyStamp;
  expect((await api(page, 'POST', `/templates/${id}/draft/publish`, { concurrencyStamp: stamp })).status).toBe(200);
  expect((await api(page, 'POST', '/users', { userName: SAM.userName, displayName: SAM.displayName, password: SAM.password, roles: ['Administrator'] })).status).toBe(201);

  // 2. Our draft of version 2: Tracking site renamed.
  await page.goto(`/admin/templates/${id}`);
  await page.getByRole('button', { name: 'Edit template' }).click();
  await saved(page);
  await page.locator('[data-id="f:trackingUrl"] .frow__btn').click();
  await page.locator('app-field-panel').getByLabel(/^Label/).fill('Tracking page');
  await saved(page);

  // 3. Meanwhile Sam publishes version 2 through the API: a field added, and Tracking site's help.
  const sam = await samSignsIn(browser);
  const current = (await api(sam, 'GET', `/templates/${id}`)).json as Definition & { currentVersion: number };
  const theirs = current.fields.map((f) => (f.key === 'trackingUrl' ? { ...f, help: 'Where customers follow a delivery.' } : f));
  const published = await api(sam, 'PUT', `/templates/${id}`, {
    expectedVersion: current.currentVersion,
    sections: current.sections,
    fields: [...theirs, { key: 'carrier', section: 'overview', label: 'Carrier', type: 'text', settings: null, help: null, required: false, order: 30, pinned: false }],
  });
  expect(published.status).toBe(200);
  await sam.context().close();

  // 4. The review says so, shows what Sam changed, and holds Publish back.
  await page.getByRole('button', { name: 'Review and publish', exact: true }).click();
  const conflict = page.locator('#conflict-n');
  await expect(conflict).toContainText(/Sam Whitaker published version 2 at \d\d:\d\d, after you started this draft/);
  const samTable = page.locator('app-change-table').filter({ hasText: 'What Sam’s version 2 changed' });
  await expect(samTable).toContainText(words('Carrier TXT Overview Not in your draft'));
  await expect(samTable).toContainText(words('Both kept You changed its label and Sam its help text.'));
  await expect(page.locator('.savebar__status')).toContainText('Bring version 2 into the draft first.');
  await expectAccessible(page);
  await chooseTheme(page, 'Dark');
  await expectAccessible(page);
  await chooseTheme(page, 'Light');

  // 5. Bring version 2 in: the draft keeps its own change, takes Sam's, and publishes as version 3.
  await conflict.getByRole('button', { name: 'Bring version 2 into my draft' }).click();
  await expect(page.locator('#rebased-n')).toContainText('Your draft now includes Sam’s version 2');
  await expect(page.locator('#rebased-n')).toBeFocused();
  await toast(page, 'Version 2 brought into your draft. It publishes as version 3.');
  await expect(page.locator('#conflict-n')).toHaveCount(0);
  await expect(page.locator('app-change-table').filter({ hasText: 'Fields changed' })).toContainText(words('Label Tracking site Tracking page'));
  await expectAccessible(page);

  // 6. Publish with the keyboard.
  await page.getByRole('button', { name: 'Publish version 3' }).focus();
  await page.keyboard.press('Enter');
  await expect(page.locator('#published-n')).toContainText('Version 3 of Courier Service is published');
  await expect(page.locator('#published-n')).toBeFocused();
  const editor = (await api(page, 'GET', `/templates/${id}/draft`)).json as Editor & { base: Definition };
  expect(editor.template.currentVersion).toBe(3);
  expect(editor.base.fields.find((f) => f.key === 'trackingUrl')).toMatchObject({ label: 'Tracking page', help: 'Where customers follow a delivery.' });
  expect(editor.base.fields.some((f) => f.key === 'carrier')).toBe(true);
  await expectAccessible(page);
  await chooseTheme(page, 'Dark');
  await expectAccessible(page);
  await chooseTheme(page, 'System');
});
~~~~

- [ ] **Step 2: Run them**

The two journeys and the four screens in Light and Dark:

Run:

~~~~bash
(cd client && npx playwright test e2e/templates.spec.ts e2e/accessibility.spec.ts --grep "templates:|emplate" --reporter=line 2>&1 | grep -E "passed|failed|flaky" | sed -E "s/ \(.*//")
~~~~

Expected:

~~~~text
  10 passed
~~~~

- [ ] **Step 3: Run every end-to-end test**

The whole suite, which takes about seven minutes:

Run:

~~~~bash
(cd client && npx playwright test --reporter=line 2>&1 | grep -E "passed|failed|flaky" | sed -E "s/ \(.*//")
~~~~

Expected:

~~~~text
  136 passed
~~~~

- [ ] **Step 4: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/e2e/accessibility.spec.ts client/e2e/screens.spec.ts client/e2e/templates.spec.ts
git commit -q -F - <<'EOF'
test(e2e): the template editor: a template made, published, used, changed and published again, someone else publishing first; axe in light and dark

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 5: The README and the design log

The README's Administration section gains Templates, a template's page and Review and publish; the design log records Decisions 134 to 158.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: Write them**

In `README.md`, replace:

~~~~markdown
- **Lookups** (`/admin/lookups/{list}`): system types, system classes with their review cycles (changing one moves the class's review dates, and the page says which become overdue first), environments, and link types with their inverse labels. A value's code never changes; its label, its place (Move up and Move down, or dragging) and whether it's offered can. A value in use (`GET lookups/{category}/usage`) can't be deleted, only no longer offered. The whole list is saved at once (`PUT lookups/{category}`) with the version read.
~~~~

with:

~~~~markdown
- **Lookups** (`/admin/lookups/{list}`): system types, system classes with their review cycles (changing one moves the class's review dates, and the page says which become overdue first), environments, and link types with their inverse labels. A value's code never changes; its label, its place (Move up and Move down, or dragging) and whether it's offered can. A value in use (`GET lookups/{category}/usage`) can't be deleted, only no longer offered. The whole list is saved at once (`PUT lookups/{category}`) with the version read.
- **Templates** (`/admin/templates`, `GET templates/register`): every template, systems' first, with its code, its current version and who published it, its draft if it has one, and how many records use each version (each count opens the template's Records view); archived ones behind a switch. New template (`POST templates/drafts`) asks for a name, unique among active templates, and whether it is for systems or components, and opens a draft that starts with the core fields and a Certificates and secrets section: nobody can choose it until version 1 is published. A template's name and description save at once and aren't versioned (`PUT templates/{id}/details`). Archive (`DELETE templates/{id}`) stops offering it for new records, while the records made with it keep working; Restore (`POST templates/{id}/restore`) offers it again.
- **A template** (`/admin/templates/{id}`) has three views. **Fields** edits its draft (`GET`, `PUT` and `DELETE templates/{id}/draft`, for Administrators only; at most one per template): sections added, renamed, moved and removed when empty; fields added with the type tiles, moved within and between sections, and given a label, a key (from the label until a version with the field is published, then fixed, with its type and a list's item type), help, Required, Pinned and their type's own settings, such as which link types a "Link to a system" allows (`linkTypes`: the edit page offers only those). The core fields can be relabelled, not removed, retyped or moved out of their section. A field the draft removes stays in place, hatched, with Put back, until publishing. The draft saves itself a moment after each change with the `concurrencyStamp` it read, so two Administrators can't overwrite each other's draft (a 409); a draft saves even with problems, which show on their fields, and only publishing is refused. **Preview** draws the edit page of a new record made with the draft. **Records** lists the records made with the template, oldest version first, those on older versions unless All is chosen (`GET templates/{id}/records?olderThan=`), each linking to its "Review template update".
- **Review and publish** (`/admin/templates/{id}/publish`, `GET templates/{id}/draft/review`) says what the draft adds, removes and changes compared with the version it started from, and what each change does to the records that use the template: none loses a value (a removed field's values stay on each record as a field of its own), a record with a field of its own under an added field's key takes it over, and values that break a new rule are kept and asked for on the edit page. Publish (`POST templates/{id}/draft/publish`) makes it the next version: new records start from it, and every existing record keeps its version and offers the update until its editor accepts. If someone published another version since the draft was started, Publish is refused (409) and the page shows what they changed; "Bring version N into my draft" (`POST templates/{id}/draft/bring-in`) merges their changes in, the draft's own winning where both changed the same thing, and the draft then publishes as the version after theirs.
~~~~

In `README.md`, replace:

~~~~markdown
Every change to accounts, lookups and settings is in the audit log; signing in isn't (only the time of the last one is kept).
~~~~

with:

~~~~markdown
Every change to accounts, lookups, templates and settings is in the audit log: for templates, creating one, publishing a version, its name and description, archiving, restoring and discarding a draft (saving a draft isn't, until it is published or discarded). Signing in isn't (only the time of the last one is kept).
~~~~

In `docs/design-log.md`, replace:

~~~~markdown
- The sign-in page loads on its own (a few kilobytes after the first screen) to keep the first screen's bundle under budget.
~~~~

with:

~~~~markdown
- The sign-in page loads on its own (a few kilobytes after the first screen) to keep the first screen's bundle under budget.

## 2026-10-09: Sub-project 6b (the template editor)

**Drafts.** A template has at most one draft (`TemplateDrafts`: the template's id as its key, the version it starts from, the full definition, a concurrency stamp, and who created and last saved it, when). It is saved whole (`PUT templates/{id}/draft`) with the stamp it read: someone else's save in between is a 409 carrying `currentConcurrencyStamp`, and nothing is saved. The first save says which version it starts from (`baseVersion`). A draft saves even when it breaks the template rules: its problems come back with each save, by path, and only publishing is refused. Saving a draft isn't audited (it saves a moment after every change); discarding one is, and so is publishing it. Only Administrators see drafts. *Why:* spec 6b sections 4.1 and 4.4, and the samples' choice 1.

**New templates start as drafts.** `POST templates/drafts` makes a template with no version yet (`currentVersion` 0) and a draft that starts with the core fields and a Certificates and secrets section. Until version 1 is published nobody can choose it: `GET templates` leaves it out, search and the overview don't count it, its old endpoints (`GET templates/{id}`, `PUT templates/{id}`, archive) say it isn't published yet, and creating a record with it is refused. Discarding its draft deletes it. Its code is the first three letters of its name, as the create dialog's codes are. *Why:* the samples' choice 1 (accepted by Michael on 2026-10-09).

**Publishing.** `POST templates/{id}/draft/publish` (with the stamp) makes the draft the next version through the template versions' own checks: the rules every version keeps (the core fields; keys, types and a list's item type fixed once published) and the draft's problems, which refuse it (400). When someone published another version since the draft was started, it is a 409 with `currentVersion` that names who and asks for their version to be brought in first. Records are untouched: new ones start from the new version, and each existing one offers "Review template update" until its editor accepts. *Why:* spec 6b section 4.4.

**Bringing a newer version into the draft.** `POST templates/{id}/draft/bring-in` merges the version published since the draft was started into it, three ways (the version it started from, theirs, the draft), part by part: a field's label, section, help, flags and each setting by name. What only they changed comes in, what only the draft changed stays, and where both changed the same part the draft's wins. A field they added comes in; one they removed goes unless the draft changed it, and one the draft removed stays removed. A section a field still needs is kept. Two fields with one key refuse the merge until the draft's keys are fixed, so nothing is lost. The draft then starts from their version and publishes as the next. *Why:* the samples' choice 2.

**The review.** `GET templates/{id}/draft/review` gives both definitions (with the core fields filled in), the draft's problems and, field by field, what publishing does to the active records: for a removed field, the records with a value (they keep it as a field of their own); for an added field, the records that already have a field of their own with its key (taken over when its shape matches); and the values that break a field's new rules (kept; the edit page asks for them). Values are checked against the settings only. Each list names 50 records at most and counts all of them. With a newer version it also says what that version changed and what bringing it in would do. *Why:* spec 6b section 4.4 ("review first") and the publish sample.

**Allowed link types.** A "Link to a system" field has a `linkTypes` setting: the link types it allows (left out, it allows all of them, those added later too). A value whose link type the field doesn't allow is refused, and the edit page offers only the allowed ones (and the value's own, so an older value still shows). Publishing names a code that isn't on the Link types list. *Why:* the samples' choice 3.

**The register, the records and the details.** `GET templates/register`: every template with its current version, who published it and when, whether it is archived, how many active records use each version, and its draft's summary. `GET templates/{id}/records?olderThan=&page=&pageSize=`: the active records made with it, oldest version first, then by name, with each system's class and owner or each component's system. A template's name and description save at once and aren't versioned (`PUT templates/{id}/details`; the name stays unique among active templates); `POST templates/{id}/restore` offers an archived template again unless an active one has taken its name. A template can be archived while records use it: they keep working. *Why:* spec 6b sections 4.2, 4.4 and 4.5, and the samples' choice 6.

**The Templates list.** `/admin/templates`: systems' templates, then components', each opening from anywhere on its row, its code on the spine (dashed while nothing is published, hatched when archived), its version as a revision pair (a solid block, and its draft as the same block dashed and empty), who published it and saved its draft, and how many records use each version, older ones in amber, each opening the Records view. Archived templates are behind a switch. New template asks for a name and a kind and opens the draft; Archive lists the records that keep working; Restore says what comes back. *Why:* spec 6b section 4.2 and the approved sample.

**The editor.** `/admin/templates/{id}` with three views (Fields, Preview, Records; the arrow keys move along them). Fields: the sections with Move up and Move down, renamed in place, removable when empty and not core; the fields with Move up and Move down or their left edge to drag, their marks (core, new, changed, required, pinned, what they were called) and first problem; a field the draft removed held in place, hatched, with Put back. Choosing a field opens its settings beside the list (under its row on a narrow screen): label, key (following the label until typed or published), type (Choose another type until published), section, help, Required and Pinned, then its type's own settings and "On the edit page", the field drawn by its editor as it changes. Add field uses the edit page's type tiles, then the label, key, section, a list's item type or a table's columns, and help. The draft saves itself 800 ms after each change; the save bar says when, counts the changes since the version it started from and the problems, and has Discard draft and Review and publish (which saves first, and shows the problems instead when there are any). Someone else's save in between is said, keeping the changes until Reload. With no draft the published version shows read-only and Edit template starts one. *Why:* spec 6b sections 4.3 and 4.4 and the approved sample.

**Preview.** The edit page of a new record made with the draft, drawn by the edit page's own sections and editors, inert, with what the draft adds and changes marked and the sections counted ("6 · 1 new"); the field chosen in Fields is outlined. *Why:* spec 6b section 4.3 ("live preview") and the sample.

**Records and Review and publish.** The Records view lists the records by version, oldest first, on older versions until All, each linking to its "Review template update" (or the record when current), with pages of 10, 25 or 50, remembered (`pageSizes.templates.records`). Review and publish is the template change notice of the record pages, for the template: the version pair, the counts (fields added, removed, changed; records offered it, by version), "No system loses a value", a table each for fields added, removed and changed, with what each does to the records, then what publishing does. When someone else published meanwhile it says who and when, shows what their version changed and what bringing it in does to the draft, and holds Publish back until "Bring version N into my draft". After a publish the template's page opens on Records, its new version's slot filling in, with Start a new draft. *Why:* spec 6b section 4.4 and the publish sample.

**The bundle.** The template pages load when first opened; the editor and the review are each made of small components so each component's styles stay under 4 kB, and the first screen's bundle stays at 535.2 kB of 550 kB. *Why:* the budgets.

**Where the screens differ from the approved samples.** The Review and publish button shows a tick, not a stamp (the app has no stamp icon). Preview draws the real edit page, so a list of servers and the Long description look as they do there (an empty Environments with Add server, the rich text toolbar with Insert image), not as the sample drew them. The review's words are general where the sample's were written for its data: an added list "starts empty, until each system's editor adds contacts", a changed field whose values all fit says "Every value fits the new settings" (the sample named the largest value), a removed field without values says "Nothing to keep". The rebased notice says "Where you both changed the same thing, yours stays" rather than listing each field. The head says "Version 3 published today at 12:29 by you" without bold numbers. *Why:* saying only what VITALS knows, and the components the app already has.

**An independent review read the plans and code as they were written.** On the API: a draft's first save didn't say which version it started from (now `baseVersion`, required then); a draft could hold null sections, fields or texts (refused, or read as empty); a template not yet published leaked into search's labels and the overview's counts, and the old version endpoint could publish one (both closed); a merge could carry a setting both had cleared as null, or lose a field to a key the draft reused (null settings are dropped; a key clash refuses the merge); the records' paging could overflow; a database error was caught too broadly. On the screens: relabelling a core field in a template not yet published rewrote its key (a core field's key never follows its label now); Try again after a failed load did nothing (it loads the page again, as Reload the template does when the draft went); a draft that couldn't start said nothing and then asked before leaving (it says why, leaving nothing unsaved); a save refused because the template was archived said the draft was published or discarded (the notice now says what the server said); renaming the template read the draft again over unsaved changes (only the name changes now); an archived template's draft still offered Review and publish; a section holding only removed fields could be removed, taking their Put back with it (refused until publishing); a new field could take a removed field's key, and its values, with only a warning (Review and publish now refuses it, and Add field checks a typed key); a cancelled drag kept dragging; a save waiting behind another was sent again after a conflict; the save bar's whole status was a live region (now only a save that didn't go through is spoken); and discarding asked before leaving. *Why:* the brief; Michael's 2026-10-05 rule keeps reviews to this one.

**Accepted for now (6b), for Michael to confirm:**
- A setting that is a list (a table's columns, the servers' columns, the link types) merges as one part: when both changed it, the draft's whole list wins.
- Deleting a link type on the Lookups page isn't stopped by templates that allow it; publishing such a template names the code until it is unticked.
- Saving a draft isn't audited; publishing and discarding it are.
- Two Administrators share a template's one draft: the second sees the first's changes after Reload.
- A key's help says it is fixed "once version 4 is published", as the sample does, though a version someone else publishes meanwhile makes the draft version 5.
~~~~

- [ ] **Step 2: Check them**

Run:

~~~~bash
grep -c "^- \*\*Templates\*\* (\`/admin/templates\`" README.md
grep -c "^## 2026-10-09: Sub-project 6b" docs/design-log.md
~~~~

Expected:

~~~~text
1
1
~~~~

- [ ] **Step 3: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: the 6b README (Templates, the template editor, Review and publish) and the design log's Decisions 134 to 158

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## 6b exit criteria

The plans' own checks, run on the branch after Task 5 (no review rounds, no screenshot sign-off):

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    30, Skipped:     0, Total:    30
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   595, Skipped:     0, Total:   595
Passed!  - Failed:     0, Passed:   973, Skipped:     0, Total:   973
Passed!  - Failed:     0, Passed:   984, Skipped:     0, Total:   984
~~~~

Run:

~~~~bash
(cd client && npm run generate:api > /dev/null 2>&1; npm run check:api 2>&1 | tail -1)
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
src/app/api/schema.d.ts matches the API.
      Tests  1028 passed (1028)
All files pass linting.
                    | Initial total          | 535.20 kB
~~~~

- Every end-to-end test passes (Task 4, Step 3), with axe in Light and Dark.
- Each screen was compared with its sample in light, dark and at 390 px (plan 2's Tasks 1 to 5, this plan's Tasks 1 and 3); the differences are Decision 157's.
- `git status` is clean, and the branch is `feature/admin-6b`.

## Status at merge

- **Delivery:** `feature/admin-6b` from main `13d85b8` (after PR #42), built by session vitals-f8 from plans 6b-1, 6b-2 and 6b-3. The three plans are one pull request.
- **Final counts:** Email 30, Search 112, Export 191, Core 595, Data 973, Api 984, with 0 warnings. The client has 1,028 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 136 tests. The initial bundle is 535.20 kB of the 550 kB budget, and the template pages load on demand.
- **Divergences:** none in the code. In 6b-2 Task 4 one block's old text ended in a blank line, so it was applied by hand to its one match. The "compare with the sample in a browser" steps were skipped under Michael's no-sign-off rule (2026-10-05); the planner compared every screen while writing the plans. Commit trailers name the model that wrote each commit.
- **Michael's decisions:** spec §4.1 (2026-10-09) and the six choices he accepted with the samples (spec §4.6). Decisions 143 and 158 list what is accepted for now: list settings merge whole, deleting a link type isn't blocked by templates, saving a draft isn't audited, and Administrators share one draft per template. They are raised in the pull request.
- **Left for later:** see "Next: sub-project 6"; Michael is asked to confirm its scope (single sign-on with Entra ID, and the audit history screen).
- **Reviews:** none beyond the review while the plans were written, as Michael chose on 2026-10-05.

## Next: sub-project 6

Single sign-on (`Auth:Mode` `Sso` and `Hybrid`, external sign-ins mapped to the roles through a configured group-to-role table, and linking an external login audited) and the history view (the whole audit log through `GET audit` and its filters, where an account's page and a record's history now show only their last changes); search's note on per-record permissions comes with it. As before, its screens are designed and sampled first, and Michael approves the samples before anything is built.
