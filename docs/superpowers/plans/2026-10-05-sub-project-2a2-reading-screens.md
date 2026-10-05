# VITALS sub-project 2a-2: reading, the screens and the end-to-end tests. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The second half of sub-project 2a (reading), on top of plan 2a-1 (`docs/superpowers/plans/2026-10-05-sub-project-2a1-reading-api-and-fields.md`):
- **Systems list** (`/systems`, the start page): filter by part of the name or an alias (saying which alias matched), type, class, owner and archived; class, review state and expiring counts coloured by the soonest date; paging with a remembered page size.
- **System and component pages** (`/systems/:id`, `/components/:id`): the data plate, the section outline with `#section` anchors, every section and field shown by type (empty ones set aside), components, links both ways, attachments and knowledge entries; a component's "Part of", its class "Set by" its system, and its system's owner and contacts when it has none, "from <system>".
- **On-call panel:** production URL, who to call, top problems, watch.
- **Revealing a secret value** (Editors, Administrators): shown with Copy and a 30-second countdown, then hidden; cleared on navigation and sign-out.
- **Mark reviewed** with an optional note.
- **Knowledge list** (`/knowledge`) filtered by number or title, and `/knowledge/:id` opening the entry on its record's page.
- **Playwright end-to-end tests** with axe in light and dark, on data of their own, and screenshots of every screen for the design review.

**Architecture:**
- **Screens** are lazy-loaded route components. Each reads with `httpResource` and owns its state as signals; writes go through thin services (`ReviewsService`, `SecretsService`). One `RecordPage` shows a system or a component (route data `kind`) and provides `RecordContext` (record id, attachments) to the field displays. `readingLayout` turns the record's layout and values into the sections to show.
- **Tests.** Vitest specs drive each screen with `HttpTestingController` (and `RouterTestingHarness` for the record page). Playwright drives Chromium through `dotnet run`: `e2e/start-vitals.mjs` starts it on a temporary database, attachments folder, secret key and home folder, and removes them afterwards.

**Tech Stack:** as plan 2a-1, plus `@playwright/test` 1.63.0 (Chromium 153, revision 1243) and `@axe-core/playwright` 4.13.0 (axe-core 4.13), both dev dependencies pinned exactly.

**Spec:** `docs/superpowers/specs/2026-10-05-vitals-record-editor-viewer-design.md` ("spec 2") §3 "2a", §4, §6, §7, §9. **Approved samples:** `docs/design-samples/sub-project-2a/{systems-list,component-page,knowledge-list}.html` and the record page and shell of `docs/design-samples/direction-a-nameplate.html`. **Decisions of plan 2a-1** apply here too.

**Out of scope:** editing and creating (2b: New system, Edit, Add component, Restore), knowledge-entry dialogs, uploads and links (2c), the dashboard (5), search (4), exports (3), history (6).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The rail: Systems and Knowledge work; Dashboard and Search stay placeholders; the start page is the Systems list (spec 2 §3) | Task 1 (routes), Task 6 |
| Systems list as the approved sample: filters (name or alias, type, class, owner, archived); rows (class with review cycle, name with description or "Also known as <alias>", type, owner, last review with "Overdue"/"Due in" tags, expiring count coloured by its soonest date); paging with `pageSizes.systems` (spec 2 §3) | Task 1, Decision 2 |
| System page: data plate (class, name, type, owner, last and next review, pinned fields), outline with `#section` anchors, every section and field by type, empty fields and sections hidden, components, links both ways with inverse labels, attachments (images inline, others downloads), knowledge entries including the components' (spec 2 §3) | Task 2, Decision 3 |
| Component page: "Part of <system>", class "Set by <system>", its own components (two levels at most), owner and "Who to call" from its system when it has none, marked "from <system>" (spec 2 §2, §3) | Task 2 (plate, links), Task 3 (on-call), Decision 4 |
| On-call panel: production URL (first Production server with a URL, with a copy button, left out when none); who to call in order with role and phone; three newest problems; watch: certificates and secrets expired or within 30 days from `expiring`; no export, no special vendor-status rule (spec 2 §3) | Task 3, Decision 5 |
| Reveal (Editors and Administrators): value with copy and a countdown, hidden after 30 s; audited by the API; Readers see "Value stored"; cleared after 30 s, on navigation and sign-out; never logged, stored or in a URL; copy with `navigator.clipboard` (spec 2 §3, §6, §7) | Task 4, Decision 6 |
| Mark reviewed (Editors): button with an optional note; records a review and refreshes the header's dates (spec 2 §3) | Task 5, Decision 7 |
| Knowledge list: every entry newest first with number, title, record (system › component) and date; filter by number or title saying how it read the input; paged with `pageSizes.knowledge`; `/knowledge/:id` opens the entry on its record's page, scrolled to it and expanded (spec 2 §3) | Task 6, Decision 8 |
| Errors on screen: 404 "This record doesn't exist or was deleted" with a link to Systems; network and 5xx say what failed with "Try again" while the page around keeps working; 403 hides actions by role and says the role can't when the API still refuses (spec 2 §6) | Tasks 1, 2, 4, 5, 6 |
| Every route has a title and moves focus to its heading (spec 2 §4) | All screens (`h1[data-focus]`, route titles); Task 2 keeps focus where it is when only the `#fragment` changes |
| Client unit tests: every screen's loading, error and empty states; the reveal lifecycle (spec 2 §7) | Tasks 1–6 |
| Playwright 2a flow: sign in; filter Systems by the alias and open Harbor HR; its six knowledge entries and `svc_harbor_sftp` in its expiring list; open the Payroll export feed; reveal and see it hide; mark Harbor HR reviewed; Dark, sign out and in, Dark still set (spec 2 §7) | Task 7, Decision 9 |
| Playwright against `dotnet run` with its own temporary database, secret key, attachments folder and home folder, using the sample data; nothing touches the developer's data, user-secrets or `~/.aspnet` (spec 2 §7; 5b "End-to-end tests") | Task 7 (`e2e/start-vitals.mjs`), Decision 9 |
| Playwright pinned exactly, `npm run e2e`, browsers installed by a documented command; `dotnet build`/`dotnet test` free of Node (the request for this plan; 5b Decision 9) | Task 7 (`npm run e2e:install`), Task 9 (README) |
| axe on each new screen in light and dark; keyboard order through the list and the record page; visible focus in forced-colors mode (spec 2 §7) | Task 8, Decision 10 |
| Screenshots of the built screens beside the approved samples, shown to the product owner before the pull request (spec 2 §7) | Task 8 (`e2e-screenshots/`), exit criteria |
| Design log and "Status at merge" updated (spec 2 §7) | Task 9; "Status at merge" below |
| The organization name is left out until a setting holds it (spec 2 §2) | All screens (Decision 12) |
| Archived records read normally and carry a banner; no review action (spec 2 §3, the 2b part already visible in 2a) | Task 2 (banner, plate), Task 3 (nothing watched), Task 5 (Mark reviewed hidden); Restore is 2b |
| An independent code review and security review, fixes applied (spec 2 §7 "Done") | Exit criteria |

## Decisions this plan makes (not settled by the spec or the design log)

Task 9 records them, and plan 2a-1's, in `docs/design-log.md`.

1. **Screens are lazy-loaded** (`loadComponent`), so the sign-in page's bundle stays small (the initial bundle is about 430 kB, under the 500 kB budget warning) and 2b's editors don't grow it.
2. **The Systems list.** Typing in a text filter waits 250 ms (`debounced`, `FILTER_DELAY_MS`) before asking the API. The page asked for is a `linkedSignal` that goes back to 1 whenever what is asked changes (a typed filter once it settles, a switch, the page size), so no request goes out with an old filter on a new page; the pager marks and focuses the page asked for, not the one last shown. The class cells pick one class at a time (`GET systems` filters by one) and show each class's active systems; those counts and the strip's "5 active · 1 archived" (with the sample data) come from small `pageSize=1` requests. The page shown stays on screen while the next one loads (`linkedSignal`). `?q=` in the address starts the name filter (the Systems list's "Look for 'payroll' in Knowledge" uses it on the Knowledge list); the address doesn't follow the typing, because a navigation would move focus to the heading. The whole row opens the system: its name's link is stretched over the row with CSS, so there is no click handler and one tab stop per row. An archived row says "Archived" (the list has no archive date).
3. **The record page's layout** (`readingLayout`). Sections follow the layout's order; a section with nothing to show is left out. Pinned fields appear only in the plate. The core field `longDescription` is the section's lead prose without a label, as in the samples. Fields that sit in the grid share one `.fields` grid until a block (servers, contacts, certificates, secrets, their lists, tables) comes between; a block is named by its field's label when its section shows more than that one field and the label differs. Empty fields are offered behind "N empty fields hidden · Show". Record-only fields and sections carry "This record only". After the template's sections come Components, Links, Attachments and "Common problems and solutions", numbered on. The outline links are real anchors (`/systems/…#sec-vendor`); the page reacts to the fragment by scrolling to the section and focusing its heading, or for `#kb-0031` by opening, flashing and focusing that entry, also when the section arrives after the record (links, attachments, entries) and when the same anchor is chosen again (the router skips that navigation; the page listens for `NavigationSkipped`). The template's sections are `sec-<key>`; the page's own are `sec-panel-components`, `-links`, `-attachments` and `-knowledge`, which no section key can produce (keys match `^[a-z][A-Za-z0-9]{0,63}$`, spec 1 §4.4, so they have no hyphen). The shell no longer moves focus to the `h1` when only the fragment changes, and when the loading heading had focus, the heading that replaces it takes it. The outline marks the section in view with an `IntersectionObserver` where the browser has one.
4. **One page shows both kinds** (route data `kind`). The plate's cells: pinned fields lead the first row with type and template, then the owner (as in the system sample); without pinned fields the owner leads (as in the component sample); then last and next review; when that leaves the last row short, "Expiring ≤ 30 days" fills it (on an archived record: "None", archived records are left out of reminders, as the approved component sample shows), and the last cell stretches over any gap. A component reads its system (`GET systems/{systemId}`) for its class, its owner and contacts when it has none, and its siblings for the "Part of" link's note.
5. **The on-call panel** uses only the record's own data: its `environments` for the production URL (environment code `Production`, ignoring case, and an `http(s)` URL), its `supportContacts` or its system's, the first three of the knowledge entries the page already read, and `expiring` items of kind certificate or secret with 30 days or fewer (expired included, coloured by severity, naming the component when the item is on one). An archived record watches nothing and says so, as its plate and banner do; the Systems list's Archived view still counts its items, as spec 2 §5.2 asks.
6. **The reveal.** `SecretValue` holds the value in a signal; a one-second `setInterval` shows the seconds left until a deadline 30 seconds after the reveal, so a sleeping laptop or throttled timers can't stretch it. The value is dropped at zero, on "Hide now", on any `NavigationStart`, when `AuthService.user()` becomes null, when the browser hides the page (`visibilitychange`) or leaves it (`pagehide`), when a different secret takes the component's place, and when the component is destroyed; every one of these moves an epoch on, so a reveal still on its way is dropped when it arrives. Focus moves to "Copy value" when it appears and back to "Reveal value" when it hides, only if focus was inside the control. A polite live region says "Value shown. It hides in 30 seconds." and "Value hidden."; the toast for Copy never contains the value. Tests drive the countdown with Vitest's fake timers and Playwright's `page.clock`.
7. **Mark reviewed** is a native `<dialog>` opened with `showModal()` (focus is kept inside, Escape and Cancel close it). It says when the next review will be due (today plus the class's cycle), takes an optional note (up to 4,000 characters, the API's limit), and on success updates the page's record (`httpResource.update`) with the response's dates, disables the button ("Reviewed today"), toasts the new due date and focuses the record's name. A refusal stays in the dialog as an alert.
8. **Knowledge rows link straight to the record's page** with the entry's anchor (`/components/…#kb-0031`), and like the Systems list's rows the whole row is the link (so text in a row can't be selected by dragging; accepted). `/knowledge/:id` (for tickets and messages) reads the entry and replaces itself in the history with that address.
9. **End-to-end tests run `dotnet run`**, as spec 2 says, through `e2e/start-vitals.mjs`, which Playwright starts as its web server and stops with SIGTERM: a new temporary folder holds the SQLite database, the attachments, a new 32-byte secret key and the home folder (data-protection keys, user-secrets); `DOTNET_ROOT` and `NUGET_PACKAGES` keep pointing at the developer's .NET and package cache; the .NET first-run welcome and HTTPS certificate are off; MSBuild's and the compiler's build servers are off, so nothing outlives the run and writes into its folder later. The environment, URL, database provider, sample data and admin password are set by the script whatever the developer's shell holds. The Development environment adds the sample data and the `admin` account. Ports 5180 and 4200 must be free on IPv4 and IPv6; the script says so when they aren't. On stop, it waits for both ports to close before removing the folder. Verified on macOS; on Windows the process group and signals differ, so the folder may stay behind (the first Windows run is still open from the Foundation). The tests run one at a time on the shared sample database. Playwright 1.63.0 and its Chromium are installed with `npm run e2e:install`.
10. **axe** (`@axe-core/playwright`) checks each 2a screen and state (the list, no matches, a system's page, a component's page with a value revealed, the Mark reviewed dialog, the Knowledge list filtered) in Light and Dark against the WCAG 2.0, 2.1 and 2.2 A and AA rules, colour contrast included. Two keyboard tests check the order through the Systems list's filters into the rows and from a record's name into its outline; one checks that focus stays visible in forced-colors mode.
11. **Screenshots** of the four screens at 1440×900 and 390×844, in Light and Dark, are written to `client/e2e-screenshots/` (ignored by git) on every `npm run e2e`, to put beside the samples before the pull request. Nothing is compared automatically.
12. **What 2a doesn't show.** Actions of later phases are left out rather than shown dead: New system, Edit, Add knowledge entry, Restore (2b, 2c), Export (3) and View history (6). The samples' organization name ("Riverton County IT") is left out; the eyebrow says "VITALS" and the plate's strip has two parts. The Knowledge list's empty state, which in the sample says to choose "Add knowledge entry", says instead that adding entries comes in a later version (2c changes it back).

## Conventions for every task

As in plan 2a-1, on the same branch `feature/2a-reading` after plan 2a-1's last task. **Counts at the start of this plan:** Core 429, Data 582, Api 662; the client 230 tests. Playwright's tests run with `npm run e2e` (Task 7 on), which needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.

## File map (created or changed in this plan)

```
client/src/app/app.routes.ts                                  the screens, lazy-loaded
client/src/app/shell/shell.ts                                 focus stays put when only the #fragment changes
client/src/app/systems/systems-list.{ts,html}                 the Systems list
client/src/app/records/  record-page.{ts,html}, record-layout, record-section, record-plate, record-panels,
                         knowledge-entries, on-call, review-dialog, reviews.service, testing
client/src/app/fields/secret-value.ts, secrets.service.ts     the reveal
client/src/app/knowledge/  knowledge-list.{ts,html}, knowledge-entry-link, knowledge-number
client/src/app/shared/  debounced, highlight, templates.service
client/src/app/testing.ts                                     words(), supportDialogs() for specs
client/src/styles/register.css                                whole-row links
client/package.json, package-lock.json, .gitignore            Playwright, axe, npm run e2e
client/playwright.config.ts, client/e2e/  start-vitals.mjs, support.ts, reading.spec.ts, accessibility.spec.ts, screens.spec.ts
README.md, docs/design-log.md
```

---

### Task 1: The Systems list

The approved `systems-list.html`, built on the API's `q`, `aliases`, `expiringSoon` and `soonestExpiry` (Decision 2). It becomes the start page and is lazy-loaded (Decision 1). `debounced` and `highlight` are small shared helpers; `testing.ts` gives specs `words()`, an element's text as a reader hears it.

**Files:**
- Create: `client/src/app/shared/debounced.ts`, `client/src/app/shared/highlight.ts`, `client/src/app/systems/systems-list.html`, `client/src/app/systems/systems-list.ts`
- Modify: `client/src/app/app.routes.ts`, `client/src/styles/register.css`
- Test: `client/src/app/shared/highlight.spec.ts`, `client/src/app/systems/systems-list.spec.ts`, `client/src/app/testing.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/shared/highlight.spec.ts`:

```ts
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { debounced } from './debounced';
import { highlight } from './highlight';

describe('highlight', () => {
  it('marks the first match, ignoring case and surrounding spaces', () => {
    expect(highlight('the HR system', ' hr ')).toEqual([
      { text: 'the ', mark: false },
      { text: 'HR', mark: true },
      { text: ' system', mark: false },
    ]);
    expect(highlight('HRIS', 'hris')).toEqual([{ text: 'HRIS', mark: true }]);
  });

  it('marks nothing without a match or a query', () => {
    expect(highlight('Harbor HR', 'payroll')).toEqual([{ text: 'Harbor HR', mark: false }]);
    expect(highlight('Harbor HR', '  ')).toEqual([{ text: 'Harbor HR', mark: false }]);
  });
});

describe('debounced', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('passes a value on once it has been still for the delay', () => {
    const source = signal('h');
    const settled = TestBed.runInInjectionContext(() => debounced(source, 250));

    source.set('hr');
    TestBed.tick();
    vi.advanceTimersByTime(200);
    source.set('hri');
    TestBed.tick();
    vi.advanceTimersByTime(200);
    expect(settled()).toBe('h');

    vi.advanceTimersByTime(50);
    expect(settled()).toBe('hri');
  });
});
```

Create `client/src/app/systems/systems-list.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import type { LookupValue, SystemListItem } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { words } from '../testing';
import { ToastService } from '../shared/toast.service';
import { FILTER_DELAY_MS } from '../shared/debounced';
import { SystemsList } from './systems-list';

const lookup = (code: string, label: string, sortOrder: number, reviewCycleDays: number | null = null): LookupValue =>
  ({ code, label, sortOrder, isActive: true, reviewCycleDays, inverseLabel: null });
const values: Record<string, LookupValue[]> = {
  SystemClass: [lookup('A', 'A', 10, 90), lookup('B', 'B', 20, 180), lookup('C', 'C', 30, 365), lookup('D', 'D', 40, 365)],
  SystemType: [lookup('Vended', 'Vended', 10), lookup('Developed', 'Developed', 20)],
};
const fakeLookups = {
  values: (category: string) => values[category] ?? [],
  find: (category: string, code: string | null) => (values[category] ?? []).find((v) => v.code === code),
  label: (category: string, code: string) => (values[category] ?? []).find((v) => v.code === code)?.label ?? code,
};

function system(name: string, overrides: Partial<SystemListItem> = {}): SystemListItem {
  return {
    id: `id-${name}`,
    name,
    shortDescription: `${name} does things.`,
    aliases: [],
    typeCode: 'Vended',
    classCode: 'A',
    ownerName: 'Dana Whitfield',
    ownerEmail: 'dana.whitfield@riverton.example',
    templateId: 't-1',
    templateName: 'Vended System',
    nextReviewDue: '2026-12-01',
    lastReviewedAt: '2026-08-23T15:00:00Z',
    isArchived: false,
    updatedAt: '2026-10-01T00:00:00Z',
    expiringSoon: 0,
    soonestExpiry: null,
    ...overrides,
  };
}

const harbor = system('Harbor HR', { aliases: ['HRIS', 'Harbor', 'the HR system'], expiringSoon: 2, soonestExpiry: '2026-10-15' });
const keystone = system('Keystone Access', { lastReviewedAt: null, nextReviewDue: '2026-10-10', expiringSoon: 1, soonestExpiry: '2026-10-09' });
const permits = system('Permit Portal', { typeCode: 'Developed', ownerName: null, lastReviewedAt: '2026-03-05T15:00:00Z', nextReviewDue: '2026-06-03' });

describe('SystemsList', () => {
  let http: HttpTestingController;
  const setPageSize = vi.fn();
  const show = vi.fn();

  function configure(q: string | null = null): void {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(q ? { q } : {}) } } },
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: LookupsService, useValue: fakeLookups },
        { provide: PreferencesService, useValue: { pageSize: () => 25, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  }

  beforeEach(() => {
    setPageSize.mockClear();
    show.mockClear();
  });

  afterEach(() => http.verify());

  /** The list request (the counts ask for one row each). */
  function listRequest(): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/systems' && r.params.get('pageSize') !== '1');
  }

  /** Answers the strip's and the class cells' counts. */
  function answerCounts(): void {
    for (const request of http.match((r) => r.url === '/api/v1/systems' && r.params.get('pageSize') === '1')) {
      const total = request.request.params.get('archived') ? 1 : ({ A: 3, B: 0, C: 2, D: 0 } as Record<string, number>)[request.request.params.get('class') ?? ''] ?? 5;
      request.flush({ items: [], total, page: 1, pageSize: 1 });
    }
  }

  /** Renders the list; its requests are then waiting (whenStable would wait for them too). */
  function render(q: string | null = null) {
    configure(q);
    const fixture = TestBed.createComponent(SystemsList);
    TestBed.tick();
    answerCounts();
    return fixture;
  }

  async function answer(fixture: ReturnType<typeof render>, items: SystemListItem[], total = items.length): Promise<HTMLElement> {
    listRequest().flush({ items, total, page: 1, pageSize: 25 });
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  /** Types into the name filter and lets it settle. */
  async function type(fixture: ReturnType<typeof render>, text: string): Promise<void> {
    const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#f-q')!;
    input.value = text;
    input.dispatchEvent(new Event('input'));
    await settle();
  }

  /** Lets a typed filter settle, then runs the effects that ask the API again. */
  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, FILTER_DELAY_MS + 30));
    TestBed.tick();
  }

  it('shows loading rows while the first page loads', () => {
    const fixture = render();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelectorAll('tr.skelrow')).toHaveLength(6);
    expect(page.querySelector('[role="status"]')?.textContent?.trim()).toBe('Loading systems…');
    listRequest().flush({ items: [], total: 0, page: 1, pageSize: 25 });
  });

  it('shows each system with its class, review state and expiring count', async () => {
    const fixture = render();
    const page = await answer(fixture, [harbor, keystone, permits]);
    const rows = page.querySelectorAll('tr.rrow');

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('Systems');
    expect(page.querySelector('[role="status"]')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('3 systems, sorted by name.');
    expect([...page.querySelectorAll('.reg__strip span')].map((s) => s.textContent?.trim())).toEqual([
      'VITALS · Systems register',
      'Review cycle by class: A 90 d · B 180 d · C and D 365 d',
      '5 active · 1 archived',
    ]);
    expect([...rows[0]!.querySelectorAll('.spine span')].map((s) => s.textContent?.trim())).toEqual(['A', '90 d', 'Class A']);
    expect(rows[0]!.querySelector('a')?.getAttribute('href')).toBe('/systems/id-Harbor%20HR');
    expect(rows[0]!.querySelector('.rrow__desc')?.textContent?.trim()).toBe('Harbor HR does things.');
    expect(rows[0]!.querySelector('.col-rev .date')?.textContent).toBe('Aug 23, 2026');
    expect(rows[0]!.querySelector('.col-rev .cell-sub')?.textContent).toBe('41 days ago');
    expect(rows[0]!.querySelector('.dtag')?.className).toBe('dtag dtag--warn');
    expect(rows[0]!.querySelector('.col-exp .sr-only')?.textContent).toBe('2 certificates or secrets expire within 30 days');
    expect(rows[1]!.querySelector('.col-rev .none')?.textContent).toBe('Never reviewed');
    expect(rows[1]!.querySelector('.col-rev .stag')?.textContent?.trim()).toBe('Due in 7 d');
    expect(rows[1]!.querySelector('.dtag')?.className).toBe('dtag dtag--crit');
    expect(rows[2]!.querySelector('.col-owner')?.textContent?.trim()).toBe('No owner set');
    expect(words(rows[2]!.querySelector('.col-rev .stag--crit'))).toBe('Overdue 122 d');
    expect(rows[2]!.querySelector('.col-type')?.textContent?.trim()).toBe('Developed');
    expect(words(rows[2]!.querySelector('.col-exp'))).toBe('— None');
    expect([...page.querySelectorAll('.clsfilter button')].map((b) => b.getAttribute('aria-label'))).toEqual(['Class A, 3 systems', 'Class B, no systems', 'Class C, 2 systems', 'Class D, no systems']);
  });

  it('filters by part of a name or an alias, and says which alias matched', async () => {
    const fixture = render();
    await answer(fixture, [harbor, keystone, permits]);
    const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#f-q')!;

    input.value = '  hris ';
    input.dispatchEvent(new Event('input'));
    await settle();
    const request = listRequest();
    expect(request.request.params.get('q')).toBe('hris');
    expect(request.request.params.get('page')).toBe('1');
    request.flush({ items: [harbor], total: 1, page: 1, pageSize: 25 });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.rrow__desc .aka')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('Also known as HRIS');
    expect(page.querySelector('.rrow__desc mark')?.textContent).toBe('HRIS');
    expect(page.querySelector('[role="status"]')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('1 of 5 systems match “hris”.');
  });

  it('starts with the name filter from the address', async () => {
    const fixture = render('payroll');

    expect(listRequest().request.params.get('q')).toBe('payroll');
    expect((fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#f-q')?.value).toBe('payroll');
  });

  it('filters by type, class, owner and archived, starting again at page 1', async () => {
    const fixture = render();
    await answer(fixture, [harbor]);
    const page = fixture.nativeElement as HTMLElement;

    const select = page.querySelector<HTMLSelectElement>('#f-type')!;
    select.value = 'Developed';
    select.dispatchEvent(new Event('change'));
    page.querySelector<HTMLButtonElement>('.clsfilter button')!.click();
    page.querySelector<HTMLButtonElement>('[role="switch"]')!.click();
    const owner = page.querySelector<HTMLInputElement>('#f-owner')!;
    owner.value = 'whitfield';
    owner.dispatchEvent(new Event('input'));
    await settle();

    // The switches asked at once and the owner a moment later; only the last request is still wanted.
    const requests = http.match((r) => r.url === '/api/v1/systems' && r.params.get('pageSize') !== '1');
    expect(requests.slice(0, -1).every((r) => r.cancelled)).toBe(true);
    const params = requests.at(-1)!.request.params;
    expect([params.get('type'), params.get('class'), params.get('owner'), params.get('archived'), params.get('page')]).toEqual(['Developed', 'A', 'whitfield', 'true', '1']);
    expect(page.querySelector('.clsfilter button')?.getAttribute('aria-pressed')).toBe('true');
    expect(page.querySelector('[role="switch"]')?.getAttribute('aria-checked')).toBe('true');
  });

  it('asks for the page chosen, and starts again at page 1 once a typed filter settles', async () => {
    const fixture = render();
    await answer(fixture, [harbor], 40);
    const page = fixture.nativeElement as HTMLElement;

    page.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.click();
    TestBed.tick();
    const second = listRequest();
    expect(second.request.params.get('page')).toBe('2');
    second.flush({ items: [keystone], total: 40, page: 2, pageSize: 25 });
    await fixture.whenStable();
    expect(page.querySelector('.pager [aria-current="page"]')?.textContent?.trim()).toBe('2');

    await type(fixture, 'hr');
    const filtered = listRequest();
    expect([filtered.request.params.get('q'), filtered.request.params.get('page')]).toEqual(['hr', '1']);
    filtered.flush({ items: [harbor], total: 1, page: 1, pageSize: 25 });
  });

  it('says when nothing matches, and offers to clear the filters or look in Knowledge', async () => {
    const fixture = render('payroll');
    const page = await answer(fixture, []);

    expect(page.querySelector('.regmsg h3')?.textContent).toBe('No systems match “payroll”');
    expect(page.querySelector('.regmsg a')?.getAttribute('href')).toBe('/knowledge?q=payroll');
    page.querySelector<HTMLButtonElement>('.regmsg .btn')!.click();
    await settle();

    expect(listRequest().request.params.has('q')).toBe(false);
  });

  it('says what failed and tries again', async () => {
    const fixture = render();
    listRequest().error(new ProgressEvent('error'), { status: 0, statusText: 'Unknown Error' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.regmsg [role="alert"] h3')?.textContent).toBe('The systems list didn’t load');
    expect(page.querySelector('.regmsg p')?.textContent).toContain('couldn’t reach the server');
    page.querySelector<HTMLButtonElement>('.regmsg .btn')!.click();
    TestBed.tick();

    await answer(fixture, [harbor]);
    expect(page.querySelectorAll('tr.rrow')).toHaveLength(1);
  });

  it('remembers the rows per page', async () => {
    const fixture = render();
    await answer(fixture, [harbor], 40);
    const select = (fixture.nativeElement as HTMLElement).querySelector<HTMLSelectElement>('.rpp select')!;

    select.value = '50';
    select.dispatchEvent(new Event('change'));
    TestBed.tick();

    expect(listRequest().request.params.get('pageSize')).toBe('50');
    expect(setPageSize).toHaveBeenCalledWith('systems', 50);
    expect(show).toHaveBeenCalledWith('Showing up to 50 rows. Saved as your preference.');
  });
});
```

Create `client/src/app/testing.ts`:

```ts
/**
 * The words of an element as a reader sees them: its text nodes, trimmed and joined with single spaces. Adjacent
 * elements with no space between them in the markup still read as separate words ("Overdue 122 d").
 */
export function words(element: Element | null | undefined): string {
  if (!element) {
    return '';
  }

  const walker = element.ownerDocument.createTreeWalker(element, NodeFilter.SHOW_TEXT);
  const parts: string[] = [];
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const text = node.textContent?.replace(/\s+/g, ' ').trim();
    if (text) {
      parts.push(text);
    }
  }

  return parts.join(' ');
}
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/systems --include src/app/shared/highlight.spec.ts 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./debounced"
```

- [ ] **Step 3: Implement**

Create `client/src/app/shared/debounced.ts`:

```ts
import { type Signal, effect, signal, untracked } from '@angular/core';

/** A list's text filter waits this long after the last key before it asks the API. */
export const FILTER_DELAY_MS = 250;

/** The source's value once it has been still for `ms` milliseconds: typing in a filter asks the API once, not per key. */
export function debounced<T>(source: Signal<T>, ms: number): Signal<T> {
  const settled = signal(untracked(source));
  effect((onCleanup) => {
    const value = source();
    const timer = setTimeout(() => settled.set(value), ms);
    onCleanup(() => clearTimeout(timer));
  });
  return settled.asReadonly();
}
```

Create `client/src/app/shared/highlight.ts`:

```ts
/** A run of text, marked when it is what the filter matched. */
export interface Segment {
  readonly text: string;
  readonly mark: boolean;
}

/** Splits text around the first place it contains the query, ignoring case, so the match can be shown in <mark>. */
export function highlight(text: string, query: string): Segment[] {
  const q = query.trim();
  const at = q ? text.toLowerCase().indexOf(q.toLowerCase()) : -1;
  if (at < 0) {
    return [{ text, mark: false }];
  }

  return [
    { text: text.slice(0, at), mark: false },
    { text: text.slice(at, at + q.length), mark: true },
    { text: text.slice(at + q.length), mark: false },
  ].filter((segment) => segment.text.length > 0);
}
```

Create `client/src/app/systems/systems-list.ts`:

```ts
import { HttpClient, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { forkJoin, map } from 'rxjs';
import { apiBase, type SystemListItem, type SystemListPage } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK, daysFrom, daysAgo, formatDay, severityOf } from '../shared/dates';
import { FILTER_DELAY_MS, debounced } from '../shared/debounced';
import { type Segment, highlight } from '../shared/highlight';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { Pager } from '../shared/pager';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';

/** How the last-review cell reads for one system. */
interface ReviewCell {
  readonly date: string;
  readonly tag: { readonly kind: 'overdue' | 'due'; readonly days: number } | null;
  readonly sub: string | null;
}

/** One row of the register, ready to show. */
interface Row {
  readonly system: SystemListItem;
  readonly cycle: string;
  readonly name: Segment[];
  readonly alias: Segment[] | null;
  readonly type: string;
  readonly review: ReviewCell;
  readonly expiring: { readonly count: number; readonly critical: boolean } | null;
}

/**
 * The Systems list (/systems), the start page until the dashboard exists: the approved sample systems-list.html. A
 * register plate with filter cells (part of the name or an alias, type, class, owner, archived), one row per system with
 * its class letter on a dark spine, its review state and how many certificates and secrets expire within 30 days, and
 * a pager whose page size is remembered in the user's preferences.
 */
@Component({
  selector: 'app-systems-list',
  imports: [Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './systems-list.html',
})
export class SystemsList {
  private readonly http = inject(HttpClient);
  private readonly lookups = inject(LookupsService);
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);

  protected readonly query = signal(inject(ActivatedRoute).snapshot.queryParamMap.get('q') ?? '');
  protected readonly type = signal('');
  protected readonly systemClass = signal<string | null>(null);
  protected readonly owner = signal('');
  protected readonly archived = signal(false);
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('systems'));
  protected readonly filtersOpen = signal(false);

  private readonly settledQuery = debounced(this.query, FILTER_DELAY_MS);
  private readonly settledOwner = debounced(this.owner, FILTER_DELAY_MS);

  /** The page asked for. Any change to what is asked (a filter as it settles, the page size) starts again at page 1. */
  protected readonly page = linkedSignal({
    source: () => [this.settledQuery(), this.settledOwner(), this.type(), this.systemClass(), this.archived(), this.pageSize()],
    computation: () => 1,
  });

  protected readonly list = httpResource<SystemListPage>(() => ({
    url: `${apiBase}/systems`,
    params: {
      page: this.page(),
      pageSize: this.pageSize(),
      archived: this.archived(),
      ...(this.settledQuery().trim() ? { q: this.settledQuery().trim() } : {}),
      ...(this.type() ? { type: this.type() } : {}),
      ...(this.systemClass() ? { class: this.systemClass()! } : {}),
      ...(this.settledOwner().trim() ? { owner: this.settledOwner().trim() } : {}),
    },
  }));

  /** The page on screen: the last one that arrived, so the rows stay while the next page loads. */
  protected readonly shown = linkedSignal<SystemListPage | undefined, SystemListPage | undefined>({
    source: () => (this.list.hasValue() ? this.list.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  protected readonly classes = computed(() => this.lookups.values('SystemClass'));
  protected readonly types = computed(() => this.lookups.values('SystemType'));

  /** How many systems are active and archived, and how many active ones each class has, for the strip and the class cells. */
  protected readonly counts = rxResource({
    params: () => (this.classes().length > 0 ? this.classes().map((c) => c.code) : undefined),
    stream: ({ params }) =>
      forkJoin({
        active: this.total({}),
        archived: this.total({ archived: true }),
        classes: forkJoin(params.map((code) => this.total({ class: code }))),
      }).pipe(map((counts) => ({ ...counts, classes: Object.fromEntries(params.map((code, i) => [code, counts.classes[i]!])) }))),
  });

  /** "A 90 d · B 180 d · C and D 365 d". */
  protected readonly cycles = computed(() => {
    const groups = new Map<number, string[]>();
    for (const c of this.classes()) {
      if (c.reviewCycleDays !== null) {
        groups.set(c.reviewCycleDays, [...(groups.get(c.reviewCycleDays) ?? []), c.code]);
      }
    }

    return [...groups].map(([days, codes]) => `${codes.length > 1 ? `${codes.slice(0, -1).join(', ')} and ${codes.at(-1)}` : codes[0]} ${days} d`).join(' · ');
  });

  /** Filters in use besides the name, for the phone's Filters button. */
  protected readonly otherFilters = computed(() => (this.type() ? 1 : 0) + (this.systemClass() ? 1 : 0) + (this.owner().trim() ? 1 : 0) + (this.archived() ? 1 : 0));
  protected readonly filtered = computed(() => this.query().trim().length > 0 || this.otherFilters() > 0);

  protected readonly rows = computed<Row[]>(() => (this.shown()?.items ?? []).map((system) => this.row(system)));

  protected readonly failure = computed(() => (this.list.error() ? loadFailure(this.list.error()) : null));

  protected setQuery(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  protected setOwner(event: Event): void {
    this.owner.set((event.target as HTMLInputElement).value);
  }

  protected setType(event: Event): void {
    this.type.set((event.target as HTMLSelectElement).value);
  }

  protected toggleClass(code: string): void {
    this.systemClass.update((current) => (current === code ? null : code));
  }

  protected toggleArchived(): void {
    this.archived.update((on) => !on);
  }

  protected clearFilters(focus?: HTMLInputElement): void {
    this.query.set('');
    this.type.set('');
    this.systemClass.set(null);
    this.owner.set('');
    this.archived.set(false);
    focus?.focus();
  }

  protected setPageSize(size: number): void {
    this.pageSize.set(size);
    this.preferences.setPageSize('systems', size);
    this.toasts.show(`Showing up to ${size} rows. Saved as your preference.`);
  }

  protected classLabel(code: string, count: number | undefined): string {
    return count === undefined ? `Class ${code}` : `Class ${code}, ${count === 0 ? 'no systems' : count === 1 ? '1 system' : `${count} systems`}`;
  }

  private total(params: Record<string, string | boolean>) {
    return this.http.get<SystemListPage>(`${apiBase}/systems`, { params: { ...params, pageSize: 1 } }).pipe(map((page) => page.total));
  }

  private row(system: SystemListItem): Row {
    const q = this.settledQuery().trim();
    const nameMatches = !q || system.name.toLowerCase().includes(q.toLowerCase());
    const alias = nameMatches ? undefined : system.aliases.find((a) => a.toLowerCase().includes(q.toLowerCase()));
    const cycleDays = this.lookups.find('SystemClass', system.classCode)?.reviewCycleDays;
    const soonest = system.soonestExpiry;
    return {
      system,
      cycle: system.isArchived ? 'Archived' : cycleDays ? `${cycleDays} d` : '',
      name: highlight(system.name, alias ? '' : q),
      alias: alias ? highlight(alias, q) : null,
      type: system.typeCode ? this.lookups.label('SystemType', system.typeCode) : '',
      review: this.review(system),
      expiring: system.expiringSoon > 0 && soonest ? { count: system.expiringSoon, critical: severityOf(daysFrom(this.now(), soonest)) === 'crit' } : null,
    };
  }

  private review(system: SystemListItem): ReviewCell {
    const date = system.lastReviewedAt ? formatDay(system.lastReviewedAt.slice(0, 10)) : '';
    if (system.isArchived) {
      return { date, tag: null, sub: 'Archived' };
    }

    const due = daysFrom(this.now(), system.nextReviewDue);
    if (due < 0) {
      return { date, tag: { kind: 'overdue', days: -due }, sub: null };
    }

    if (due <= 14) {
      return { date, tag: { kind: 'due', days: due }, sub: null };
    }

    return { date, tag: null, sub: system.lastReviewedAt ? daysAgo(-daysFrom(this.now(), system.lastReviewedAt)) : null };
  }
}
```

Create `client/src/app/systems/systems-list.html`:

```html
<section class="screen" aria-labelledby="page-title">
  <div class="page-head">
    <div>
      <p class="eyebrow">VITALS</p>
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Systems</h1>
      <p class="page-sub">Every system the department runs. Type a name, or what people call it.</p>
    </div>
  </div>

  <section class="reg sreg" aria-labelledby="reg-title">
    <div class="reg__strip" aria-hidden="true">
      <span>{{ archived() ? 'VITALS · Archived systems' : 'VITALS · Systems register' }}</span>
      <span>{{ cycles() ? 'Review cycle by class: ' + cycles() : '' }}</span>
      <span>
        @if (counts.hasValue()) {
          {{ counts.value().active }} active · {{ counts.value().archived }} archived
        }
      </span>
    </div>
    <h2 class="sr-only" id="reg-title">Systems</h2>

    <form class="reg__filters" [class.is-open]="filtersOpen()" id="filters" role="search" aria-label="Filter systems" (submit)="$event.preventDefault()">
      <div class="fcell fcell--name">
        <label class="label" for="f-q">Name or alias</label>
        <div class="qrow">
          <div class="qbox">
            <app-icon name="search" />
            <input #q class="input input--sm" id="f-q" type="search" placeholder="Harbor HR, HRIS, badges…" autocomplete="off" spellcheck="false" maxlength="100" [value]="query()" (input)="setQuery($event)" />
            @if (query()) {
              <button class="qbox__clear" type="button" aria-label="Clear the name filter" (click)="query.set(''); q.focus()">
                <app-icon name="x" size="xs" />
              </button>
            }
          </div>
          <button class="btn fmore" type="button" aria-controls="filters" [attr.aria-expanded]="filtersOpen()" (click)="filtersOpen.set(!filtersOpen())">
            <app-icon name="filter" />Filters
            @if (otherFilters() > 0) {
              <span class="count">{{ otherFilters() }}</span>
            }
          </button>
        </div>
      </div>
      <div class="fcell">
        <label class="label" for="f-type">Type</label>
        <span class="select select--block">
          <select id="f-type" (change)="setType($event)">
            <option value="" [selected]="type() === ''">All types</option>
            @for (t of types(); track t.code) {
              <option [value]="t.code" [selected]="type() === t.code">{{ t.label }}</option>
            }
          </select>
          <app-icon name="down" size="xs" />
        </span>
      </div>
      <div class="fcell fcell--class" role="group" aria-labelledby="f-cls-k">
        <span class="label" id="f-cls-k">Class</span>
        <div class="clsfilter">
          @for (c of classes(); track c.code) {
            @let count = counts.hasValue() ? counts.value().classes[c.code] : undefined;
            <button type="button" [attr.aria-pressed]="systemClass() === c.code" [attr.aria-label]="classLabel(c.code, count)" (click)="toggleClass(c.code)">
              {{ c.code }}<small aria-hidden="true">{{ count ?? '' }}</small>
            </button>
          }
        </div>
      </div>
      <div class="fcell">
        <label class="label" for="f-owner">Owner</label>
        <input class="input input--sm" id="f-owner" type="search" placeholder="Name or email" autocomplete="off" spellcheck="false" maxlength="100" [value]="owner()" (input)="setOwner($event)" />
      </div>
      <div class="fcell fcell--arch">
        <span class="label" id="f-arch-k">Archived</span>
        <button class="switch" type="button" role="switch" [attr.aria-checked]="archived()" aria-labelledby="f-arch-k f-arch-v" (click)="toggleArchived()">
          <span class="switch__track" aria-hidden="true"></span><span id="f-arch-v">Show archived</span>
        </button>
      </div>
    </form>

    <div class="reg__status">
      <p role="status">
        @if (failure()) {
          Nothing to show.
        } @else if (!shown()) {
          Loading systems…
        } @else if (archived()) {
          <span class="archnote">
            <span class="hatch" aria-hidden="true"></span>
            <span><strong>{{ shown()!.total }}</strong> archived {{ shown()!.total === 1 ? 'system' : 'systems' }}. Archived records are read-only.</span>
          </span>
        } @else if (filtered()) {
          <strong>{{ shown()!.total }}</strong> of {{ counts.hasValue() ? counts.value().active : '…' }} systems match{{ query().trim() ? ' “' + query().trim() + '”' : '' }}.
        } @else {
          <strong>{{ shown()!.total }}</strong> systems, sorted by name.
        }
      </p>
      @if (filtered()) {
        <button class="linkbtn clear" type="button" (click)="clearFilters(q)">Clear filters</button>
      }
    </div>

    @if (failure(); as failure) {
      <div class="regmsg">
        <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
        <div class="regmsg__body" role="alert">
          <h3>The systems list didn’t load</h3>
          <p>{{ failure }} Your filters are kept.</p>
          <div class="actions"><button class="btn" type="button" (click)="list.reload()"><app-icon name="retry" />Try again</button></div>
        </div>
      </div>
    } @else if (shown()?.total === 0) {
      <div class="regmsg">
        <span class="slot" aria-hidden="true">?</span>
        <div class="regmsg__body">
          <h3>{{ query().trim() ? 'No ' + (archived() ? 'archived ' : '') + 'systems match “' + query().trim() + '”' : 'No systems match these filters' }}</h3>
          <p>The name filter looks at system names and aliases. Components, servers and problems are not in this list.</p>
          <div class="actions">
            <button class="btn" type="button" (click)="clearFilters(q)">Clear filters</button>
            @if (query().trim()) {
              <a class="btn btn--quiet" routerLink="/knowledge" [queryParams]="{ q: query().trim() }"><app-icon name="book" />Look for “{{ query().trim() }}” in Knowledge</a>
            }
          </div>
        </div>
      </div>
    } @else {
      <table class="rtab" [attr.aria-busy]="list.isLoading()">
        <caption class="sr-only">Systems, sorted by name</caption>
        <colgroup><col class="c-cls" /><col /><col class="c-type col-type" /><col class="c-owner" /><col class="c-rev" /><col class="c-exp" /></colgroup>
        <thead>
          <tr>
            <th scope="col" class="th-cls">Class</th>
            <th scope="col">System</th>
            <th scope="col" class="col-type">Type</th>
            <th scope="col">Owner</th>
            <th scope="col">Last review</th>
            <th scope="col" class="t-right">Expiring ≤ 30 days</th>
          </tr>
        </thead>
        <tbody>
          @if (!shown()) {
            @for (width of ['46%', '62%', '38%', '55%', '70%', '44%']; track $index) {
              <tr class="skelrow" aria-hidden="true">
                <td class="spine"><span class="skel"></span></td>
                <td><span class="skel" [style.width]="width"></span><span class="skel skel--sm" style="width: 80%"></span></td>
                <td class="col-type"><span class="skel" style="width: 70%"></span></td>
                <td><span class="skel" style="width: 75%"></span></td>
                <td><span class="skel" style="width: 60%"></span><span class="skel skel--sm" style="width: 40%"></span></td>
                <td><span class="skel" style="width: 50%; margin-left: auto"></span></td>
              </tr>
            }
          }
          @for (row of rows(); track row.system.id) {
            <tr class="rrow">
              <td class="spine" [class.hatch]="row.system.isArchived">
                <span class="spine__v" aria-hidden="true">{{ row.system.classCode }}</span>
                <span class="spine__k" aria-hidden="true">{{ row.cycle }}</span>
                <span class="sr-only">Class {{ row.system.classCode }}{{ row.system.isArchived ? ', archived' : '' }}</span>
              </td>
              <th scope="row" class="rrow__name">
                <a [routerLink]="['/systems', row.system.id]">@for (s of row.name; track $index) {@if (s.mark) {<mark>{{ s.text }}</mark>} @else {{{ s.text }}}}</a>
                <span class="rrow__desc">
                  @if (row.alias; as alias) {
                    <span class="aka">Also known as @for (s of alias; track $index) {@if (s.mark) {<mark>{{ s.text }}</mark>} @else {{{ s.text }}}}</span> ·
                  }
                  {{ row.system.shortDescription }}
                </span>
              </th>
              <td class="col-type" data-label="Type"><span class="rrow__type">{{ row.type }}</span></td>
              <td class="col-owner" data-label="Owner">
                @if (row.system.ownerName) {
                  <span class="rrow__owner">{{ row.system.ownerName }}</span>
                } @else {
                  <span class="noowner">No owner set</span>
                }
              </td>
              <td class="col-rev" data-label="Last review">
                @if (row.review.date) {
                  <span class="date">{{ row.review.date }}</span>
                } @else {
                  <span class="none">Never reviewed</span>
                }
                @if (row.review.tag; as tag) {
                  @if (tag.kind === 'overdue') {
                    <span class="stag stag--crit"><span>Overdue</span><span>{{ tag.days }} d</span></span><span class="sr-only">, {{ tag.days }} days overdue</span>
                  } @else {
                    <span class="stag stag--outline-warn"><span>Due in {{ tag.days }} d</span></span>
                  }
                } @else if (row.review.sub) {
                  <span class="cell-sub">{{ row.review.sub }}</span>
                }
              </td>
              <td class="col-exp t-right" data-label="Expiring ≤ 30 d">
                @if (row.expiring; as expiring) {
                  <span class="dtag" [class.dtag--crit]="expiring.critical" [class.dtag--warn]="!expiring.critical" aria-hidden="true">
                    <span class="dtag__k">Expiring</span><span class="dtag__v">{{ expiring.count }}</span>
                  </span>
                  <span class="sr-only">{{ expiring.count === 1 ? '1 certificate or secret expires' : expiring.count + ' certificates or secrets expire' }} within 30 days</span>
                } @else {
                  <span class="none" aria-hidden="true">—</span><span class="sr-only">None</span>
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
      @if (shown(); as current) {
        <app-pager [page]="page()" [pageSize]="pageSize()" [total]="current.total" (pageChange)="page.set($event)" (pageSizeChange)="setPageSize($event)" />
      }
    }
  </section>
</section>
```

In `client/src/styles/register.css`, replace:

```css
  .pager button[aria-current="page"] { outline: var(--line-2) solid; outline-offset: calc(-1 * var(--line-2) - var(--s-0)); }
}
```

with:

```css
  .pager button[aria-current="page"] { outline: var(--line-2) solid; outline-offset: calc(-1 * var(--line-2) - var(--s-0)); }
}

/* Added for the built list: the whole row opens the system (its name's link covers the row), and the Filters
   button's count sits tight */
.rrow { position: relative; }
.rrow__name a::after { content: ""; position: absolute; inset: 0; }
.rrow__name a:focus-visible { outline: none; }
.rrow__name a:focus-visible::after { outline: var(--line-2) solid var(--c-focus); outline-offset: calc(-1 * var(--line-2)); }
```

In `client/src/app/app.routes.ts`, replace:

```ts
/**
 * Each screen's title is its name. The browser's title adds "· VITALS" (VitalsTitleStrategy), and after a session ends
 * the sign-in page names the screen the user goes back to.
 */
export const routes: Routes = [
```

with:

```ts
/**
 * Each screen's title is its name. The browser's title adds "· VITALS" (VitalsTitleStrategy), and after a session ends
 * the sign-in page names the screen the user goes back to. The screens load when first opened, so the sign-in page
 * stays small.
 */
export const routes: Routes = [
```

In `client/src/app/app.routes.ts`, replace:

```ts
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', component: Placeholder, data: { heading: 'Dashboard' }, title: 'Dashboard' },
      { path: 'systems', component: Placeholder, data: { heading: 'Systems' }, title: 'Systems' },
      { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' }, title: 'Knowledge' },
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search' },
```

with:

```ts
    canActivate: [authGuard],
    children: [
      // The Systems list is the start page until the dashboard exists (sub-project 5).
      { path: '', pathMatch: 'full', redirectTo: 'systems' },
      { path: 'dashboard', component: Placeholder, data: { heading: 'Dashboard' }, title: 'Dashboard' },
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' }, title: 'Knowledge' },
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search' },
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "systems-list|index.html|WARNING" | sed -E "s/chunk-[A-Za-z0-9]+\.js/chunk.js/; s/ +\|/ |/g")
```

Expected:

```text
      Tests  242 passed (242)
All files pass linting.
chunk.js | systems-list |  20.71 kB |                 6.38 kB
index.html has no inline scripts or event handlers.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/app.routes.ts \
  client/src/app/shared/debounced.ts \
  client/src/app/shared/highlight.spec.ts \
  client/src/app/shared/highlight.ts \
  client/src/app/systems/systems-list.html \
  client/src/app/systems/systems-list.spec.ts \
  client/src/app/systems/systems-list.ts \
  client/src/app/testing.ts \
  client/src/styles/register.css
git commit -m "feat(client): the Systems list, the start page

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: The system and component pages

`RecordPage` shows a system or a component (Decisions 3 and 4): the toolbar's breadcrumb, the archived banner, the data plate (`RecordPlate`), the outline, each section (`RecordSection`, laid out by `readingLayout`), and the components, links, attachments and knowledge entries (`record-panels.ts`, `KnowledgeEntries`). It provides `RecordContext` to the field displays. Each panel that fails to load says so in place with "Try again"; a missing record has its own screen. The shell stops moving focus when only the `#fragment` changes. `records/testing.ts` holds the record fixtures, told as `docs/design-samples/content-brief.md` tells them, and the providers the page's specs share. The task is long; `record-layout.spec.ts` can be run on its own as soon as `record-layout.ts` exists (`--include src/app/records/record-layout.spec.ts`), before the page itself.

**Files:**
- Create: `client/src/app/records/knowledge-entries.ts`, `client/src/app/records/record-layout.ts`, `client/src/app/records/record-page.html`, `client/src/app/records/record-page.ts`, `client/src/app/records/record-panels.ts`, `client/src/app/records/record-plate.ts`, `client/src/app/records/record-section.ts`, `client/src/app/shared/templates.service.ts`
- Modify: `client/src/app/app.routes.ts`, `client/src/app/shell/shell.ts`
- Test: `client/src/app/records/record-layout.spec.ts`, `client/src/app/records/record-page.spec.ts`, `client/src/app/records/testing.ts`, `client/src/app/shell/shell.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/records/record-layout.spec.ts`:

```ts
import { readingLayout } from './record-layout';
import { field, harbor, section } from './testing';

describe('readingLayout', () => {
  it('shows every section with something in it, in order, leaving out pinned fields and setting empty ones aside', () => {
    const sections = readingLayout(harbor());

    expect(sections.map((s) => s.key)).toEqual(['overview', 'environments', 'supportContacts', 'vendor', 'certificatesAndSecrets', 'operations']);
    const overview = sections[0]!;
    expect(overview.groups.map((g) => g.kind)).toEqual(['lead']);
    const vendor = sections.find((s) => s.key === 'vendor')!;
    expect(vendor.groups).toHaveLength(1);
    expect(vendor.groups[0]!.kind === 'grid' && vendor.groups[0]!.fields.map((f) => f.field.key)).toEqual(['vendorName']);
    expect(vendor.empty.map((f) => f.field.key)).toEqual(['contractNumber', 'renewalDate']);
  });

  it('gives servers, contacts and plates a block of their own, named when the section holds more than one', () => {
    const sections = readingLayout(harbor());

    const environments = sections.find((s) => s.key === 'environments')!;
    expect(environments.groups).toEqual([expect.objectContaining({ kind: 'block', heading: null })]);
    expect(environments.count).toBe(2);
    const secrets = sections.find((s) => s.key === 'certificatesAndSecrets')!;
    expect(secrets.groups.map((g) => g.kind === 'block' && g.heading)).toEqual([null]);
    expect(secrets.empty.map((f) => f.field.key)).toEqual(['secrets']);
  });

  it('marks fields and sections added to this record only', () => {
    const operations = readingLayout(harbor()).find((s) => s.key === 'operations')!;

    expect(operations.local).toBe(true);
    expect(operations.groups[0]!.kind === 'grid' && operations.groups[0]!.fields[0]!.local).toBe(true);
  });

  it('keeps grid fields together until a block comes between them', () => {
    const [shown] = readingLayout({
      layout: [
        section('job', 'Job', [
          field('schedule', 'job', 'Schedule', 'text'),
          field('host', 'job', 'Host', 'hostName'),
          field('servers', 'job', 'Servers', 'list', { settings: { itemType: 'server' } }),
          field('notes', 'job', 'Notes', 'text', { settings: { multiline: true } }),
        ]),
      ],
      values: { schedule: 'Nightly', host: 'hrapp-p02', servers: [{ host: 'a' }], notes: 'Runs late on Sundays.' },
    });

    expect(shown!.groups.map((g) => g.kind)).toEqual(['grid', 'block', 'grid']);
    expect(shown!.groups[1]!.kind === 'block' && shown!.groups[1]!.heading).toBe('Servers');
    expect(shown!.groups[2]!.kind === 'grid' && shown!.groups[2]!.fields[0]!.layout).toBe('wide');
  });

  it('shows a value of an unknown type rather than hiding the section', () => {
    const [shown] = readingLayout({ layout: [section('extra', 'Extra', [field('beam', 'extra', 'Beam', 'hologram')])], values: { beam: { colour: 'blue' } } });

    expect(shown!.groups[0]!.kind === 'grid' && shown!.groups[0]!.fields[0]!.layout).toBe('wide');
  });
});
```

Create `client/src/app/records/record-page.spec.ts`:

```ts
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { RouterTestingHarness } from '@angular/router/testing';
import type { Attachment, KnowledgeEntry, RecordLink, RecordResponse } from '../api/types';
import { words } from '../testing';
import { FEED_ID, HARBOR_ENTRIES, HARBOR_ID, HARBOR_LINKS, feed, harbor, recordPageProviders } from './testing';

const diagram: Attachment = {
  id: '0199b1a0-0000-7000-8000-00000000d1a6', recordId: HARBOR_ID, fileName: 'harbor-architecture.png', contentType: 'image/png',
  sizeBytes: 188_416, sha256: 'ab', inline: true, uploadedAt: '2026-09-30T15:00:00Z', uploadedBy: 'Marcus Lee',
};

describe('RecordPage: a system', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: recordPageProviders });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  /** Opens a system's page and answers its four requests. */
  async function open(url: string, system: RecordResponse = harbor(), entries: KnowledgeEntry[] = HARBOR_ENTRIES, links: RecordLink[] = HARBOR_LINKS, files: Attachment[] = [diagram]): Promise<HTMLElement> {
    void harness.navigateByUrl(url);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(system), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/knowledge-entries?includeComponents=true`).flush(entries);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/links`).flush(links);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush(files);
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }

  it('shows the data plate: name, aliases, class, pinned fields and review state', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('Harbor HR');
    expect(TestBed.inject(Title).getTitle()).toBe('Harbor HR · VITALS');
    expect(words(page.querySelector('.aliases'))).toBe('Also known as HRIS Harbor');
    expect(page.querySelector('.plate__class')?.getAttribute('aria-label')).toBe('Class A, reviewed every 90 days');
    expect([...page.querySelectorAll('.plate__grid dt')].map((dt) => dt.textContent)).toEqual(['ServiceNow CI', 'Type', 'Template', 'Owner', 'Last reviewed', 'Next review due']);
    expect(words(page.querySelector('.plate__grid .cell'))).toBe('ServiceNow CI CI0004127 Harbor HR Production');
    expect(words(page.querySelectorAll('.plate__grid .cell')[4]!)).toBe('Last reviewed Aug 23, 2026 41 days ago by Dana Whitfield');
    expect(words(page.querySelectorAll('.plate__grid .cell')[5]!)).toBe('Next review due Nov 21, 2026 In 49 days · class A, every 90 days');
    expect(words(page.querySelector('.plate__foot'))).toBe('Last changed 3 days ago by Marcus Lee In cycle 49 days to review');
  });

  it('shows every section with something in it, numbered, with empty fields offered and record-only fields marked', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);

    expect([...page.querySelectorAll('.rsec__title')].map((h) => h.textContent?.trim())).toEqual([
      'Overview', 'Environments', 'Support contacts', 'Vendor', 'Certificates and secrets', 'Operations', 'Components', 'Links', 'Attachments', 'Common problems and solutions',
    ]);
    expect([...page.querySelectorAll('.rsec__no')].map((n) => n.textContent)).toEqual(['01', '02', '03', '04', '05', '06', '07', '08', '09', '10']);
    expect(page.querySelector('#sec-overview .prose .rte')?.innerHTML).toBe('<p>Northwind hosts the application.</p>');
    expect(page.querySelector('#sec-overview')?.textContent).not.toContain('CI0004127');
    expect(page.querySelector('#sec-operations .field--local .local')?.textContent).toBe('This record only');
    expect(page.querySelector('#sec-environments .rsec__end')?.textContent?.trim()).toBe('2 servers in 2 environments');
    expect(words(page.querySelector('#sec-certificatesAndSecrets .rsec__end'))).toBe('1 expires within 30 days');
    expect(page.querySelector('#sec-certificatesAndSecrets .rsec__end .stag')?.className).toBe('stag stag--warn');

    const toggle = page.querySelector<HTMLButtonElement>('#sec-vendor .empty-line button')!;
    expect(words(page.querySelector('#sec-vendor .empty-line'))).toBe('2 empty fields hidden · Show');
    expect(page.querySelector<HTMLElement>('#empty-vendor')!.hidden).toBe(true);
    toggle.click();
    await harness.fixture.whenStable();
    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(page.querySelector<HTMLElement>('#empty-vendor')!.hidden).toBe(false);
    expect([...page.querySelectorAll('#empty-vendor dt')].map((dt) => dt.textContent)).toEqual(['Contract number', 'Renewal date']);
  });

  it('outlines the sections, with counts, as links to their anchors', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);
    const links = [...page.querySelectorAll<HTMLAnchorElement>('.secnav a')];

    expect(links.map((a) => words(a))).toEqual(['Overview', 'Environments 2', 'Support contacts 2', 'Vendor', 'Certificates and secrets 1', 'Operations', 'Components 1', 'Links 2', 'Attachments 1', 'Problems 4']);
    expect(links[3]!.getAttribute('href')).toBe(`/systems/${HARBOR_ID}#sec-vendor`);
  });

  it('lists components, links, attachments and knowledge entries, newest first', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);

    expect(words(page.querySelector('#sec-panel-components tbody tr'))).toBe('Payroll export feed Sends the payroll file to the bank. Interface Developed 1');
    expect(page.querySelector('#sec-panel-components a')?.getAttribute('href')).toBe(`/components/${FEED_ID}`);
    expect([...page.querySelectorAll('#sec-panel-links .rel > li')].map((li) => words(li))).toEqual([
      'Depends on Riverton ERP The roster sync reads the ERP.',
      'Replaces PeopleTrack Archived',
    ]);
    expect(page.querySelector('#sec-panel-attachments img')?.getAttribute('src')).toBe(`/api/v1/attachments/${diagram.id}`);
    expect([...page.querySelectorAll('.kb')].map((kb) => kb.id)).toEqual(['kb-0031', 'kb-0027', 'kb-0024', 'kb-0019']);
    expect(words(page.querySelector('#kb-0031 .kb__meta'))).toBe('Payroll export feed Sep 12, 2026 · Dana Whitfield sftp firewall');
    expect(page.querySelector('#kb-0031 .kb__comp')?.getAttribute('href')).toBe(`/components/${FEED_ID}`);
    expect(page.querySelector('#kb-0027 .kb__comp')).toBeNull();
  });

  it('opens and closes an entry from its title', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);
    const toggle = page.querySelector<HTMLButtonElement>('#kb-0027 .kb__toggle')!;

    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    toggle.click();
    await harness.fixture.whenStable();

    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(page.querySelector<HTMLElement>('#kb-0027-body')!.hidden).toBe(true);
  });

  it('opens the entry an address names, and moves focus to it', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);
    page.querySelector<HTMLButtonElement>('#kb-0024 .kb__toggle')!.click();
    await harness.fixture.whenStable();

    await harness.navigateByUrl(`/systems/${HARBOR_ID}#kb-0024`);
    await harness.fixture.whenStable();

    expect(page.querySelector('#kb-0024 .kb__toggle')?.getAttribute('aria-expanded')).toBe('true');
    expect(page.querySelector('#kb-0024')?.classList.contains('flash')).toBe(true);
    expect(document.activeElement).toBe(page.querySelector('#kb-0024 .kb__toggle'));
  });

  it('goes to a section that arrives after the record', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}#sec-panel-knowledge`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor()), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/links`).flush([]);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([]);
    TestBed.tick();
    expect(harness.routeNativeElement?.querySelector('#sec-panel-knowledge')).toBeNull();
    http.expectOne(`/api/v1/records/${HARBOR_ID}/knowledge-entries?includeComponents=true`).flush(HARBOR_ENTRIES);
    await harness.fixture.whenStable();

    expect(document.activeElement?.id).toBe('h-panel-knowledge');
  });

  it('goes back to a section chosen again from the outline', async () => {
    const page = await open(`/systems/${HARBOR_ID}#sec-vendor`);
    expect(document.activeElement?.id).toBe('h-vendor');
    page.querySelector<HTMLElement>('#rec-title')!.focus();

    await harness.navigateByUrl(`/systems/${HARBOR_ID}#sec-vendor`);
    await harness.fixture.whenStable();

    expect(document.activeElement?.id).toBe('h-vendor');
  });

  it('gives the record’s name the focus the loading heading had', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}`);
    const loading = await vi.waitFor(
      () => {
        const heading = harness.routeNativeElement?.querySelector<HTMLElement>('#loading-title');
        if (!heading) {
          throw new Error('Not on the page yet');
        }

        return heading;
      },
      { interval: 1 },
    );
    loading.focus();

    http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor());
    http.match((r) => r.url.startsWith(`/api/v1/records/${HARBOR_ID}/`)).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();

    expect(document.activeElement?.id).toBe('rec-title');
  });

  it('marks an archived record and its plate', async () => {
    const page = await open(`/systems/${HARBOR_ID}`, harbor({ isArchived: true }));

    expect(page.querySelector('.arch strong')?.textContent).toBe('This system is archived');
    expect(page.querySelector('.plate__strip')?.textContent).toContain('System record · Archived');
    expect(words(page.querySelector('.plate__foot .stag'))).toBe('Archived');
  });

  it('says when the record doesn’t exist, with a way back to Systems', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush({ title: 'This system does not exist.' }, { status: 404, statusText: 'Not Found' }), { interval: 1 });
    http.match(() => true).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('This record doesn’t exist or was deleted');
    expect(page.querySelector('a.btn')?.getAttribute('href')).toBe('/systems');
  });

  it('says what failed when the record didn’t load, and tries again', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(null, { status: 503, statusText: 'Unavailable' }), { interval: 1 });
    http.match(() => true).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(page.querySelector('[role="alert"] p')?.textContent).toBe('The server had a problem (error 503). Try again in a moment.');
    page.querySelector<HTMLButtonElement>('[role="alert"] .btn')!.click();
    TestBed.tick();
    http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor());
    await harness.fixture.whenStable();

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('Harbor HR');
  });
});

describe('RecordPage: a component', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: recordPageProviders });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  /** Opens the Payroll export feed's page and answers its requests, its system's included. */
  async function open(component: RecordResponse = feed()): Promise<HTMLElement> {
    void harness.navigateByUrl(`/components/${FEED_ID}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/components/${FEED_ID}`).flush(component), { interval: 1 });
    http.expectOne(`/api/v1/records/${FEED_ID}/knowledge-entries?includeComponents=true`).flush([HARBOR_ENTRIES[0]]);
    http.expectOne(`/api/v1/records/${FEED_ID}/links`).flush([]);
    http.expectOne(`/api/v1/records/${FEED_ID}/attachments`).flush([]);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor({ components: [...harbor().components, { ...harbor().components[0]!, id: 'sync', name: 'Nightly roster sync' }] })), { interval: 1 });
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }

  it('says which system it is part of, and takes that system’s class', async () => {
    const page = await open();

    expect(TestBed.inject(Title).getTitle()).toBe('Payroll export feed · Harbor HR · VITALS');
    expect(words(page.querySelector('.crumbs'))).toBe('Systems Harbor HR Payroll export feed');
    expect(page.querySelector('.parent')?.getAttribute('href')).toBe(`/systems/${HARBOR_ID}`);
    expect(words(page.querySelector('.parent'))).toBe('Part of A Harbor HR');
    expect(page.querySelector('.plate__strip')?.textContent).toContain('Component record');
    expect(words(page.querySelector('.plate__class'))).toBe('Class A Set by Harbor HR');
    expect(page.querySelector('.plate__class')?.getAttribute('aria-label')).toBe('Class A, set by Harbor HR, reviewed every 90 days');
  });

  it('shows its system’s owner when it has none of its own, and what of it expires soon', async () => {
    const page = await open();
    const cells = [...page.querySelectorAll('.plate__grid .cell')].map((cell) => words(cell));

    expect(cells).toEqual([
      'Owner Dana Whitfield Owner of Harbor HR',
      'Type Developed',
      'Template Interface (v1) A feed or file transfer between two systems.',
      'Last reviewed Not yet Added Sep 2, 2026 by Marcus Lee',
      'Next review due Dec 1, 2026 In 59 days · class A, every 90 days',
      'Expiring ≤ 30 days 1 secret svc_harbor_sftp · Oct 31',
    ]);
    expect(words(page.querySelector('.plate__foot .stag'))).toBe('In cycle first review in 59 d');
  });

  it('shows its own owner when it has one', async () => {
    const page = await open(feed({ ownerName: 'Priya Raman', ownerEmail: 'priya.raman@riverton.example' }));

    expect(words(page.querySelector('.plate__grid .cell'))).toBe('Owner Priya Raman priya.raman@riverton.example');
  });

  it('starts its links with the system it is part of and that system’s other components', async () => {
    const page = await open();

    expect(words(page.querySelector('#sec-panel-links .rel > li'))).toBe('Part of A Harbor HR The system this component belongs to. Its other components: Nightly roster sync.');
  });
});
```

Create `client/src/app/records/testing.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import type { KnowledgeEntry, LayoutField, LayoutSection, RecordLink, RecordResponse } from '../api/types';
import { provideFieldTypes } from '../fields/field-types';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { RecordNames } from '../shared/record-names.service';
import { TemplatesService } from '../shared/templates.service';
import { RecordPage } from './record-page';

/** Record-page test data, shaped as the API sends it and told as the content brief tells it (today is 2026-10-03). */

export const HARBOR_ID = '0199b1a0-0000-7000-8000-0000000000aa';
export const FEED_ID = '0199b1a0-0000-7000-8000-0000000000bb';
export const SFTP_SECRET_ID = '5eed0000-0000-7000-8000-0000000000a1';

export function field(key: string, section: string, label: string, type: string, extra: Partial<LayoutField> = {}): LayoutField {
  return { key, section, label, type, settings: null, help: null, required: false, order: 10, pinned: false, source: 'template', ...extra };
}

export function section(key: string, title: string, fields: LayoutField[], extra: Partial<LayoutSection> = {}): LayoutSection {
  return { key, title, order: 10, source: 'template', fields, ...extra };
}

export function record(overrides: Partial<RecordResponse> = {}): RecordResponse {
  return {
    id: HARBOR_ID,
    kind: 'system',
    systemId: null,
    systemName: null,
    parentComponentId: null,
    sortOrder: 0,
    name: 'Harbor HR',
    shortDescription: 'Cloud HR and payroll platform used by all 1,900 county employees.',
    aliases: ['HRIS', 'Harbor'],
    typeCode: 'Vended',
    classCode: 'A',
    ownerName: 'Dana Whitfield',
    ownerEmail: 'dana.whitfield@riverton.example',
    templateId: 't-vended',
    templateName: 'Vended System',
    templateVersion: 1,
    templateCurrentVersion: 1,
    layout: [],
    values: {},
    extraSections: [],
    extraFields: [],
    pinnedFields: [],
    missingRequired: [],
    lastReviewedAt: '2026-08-23T15:00:00Z',
    lastReviewedBy: 'Dana Whitfield',
    nextReviewDue: '2026-11-21',
    isArchived: false,
    createdAt: '2026-09-02T15:00:00Z',
    createdBy: 'Marcus Lee',
    updatedAt: '2026-09-30T15:00:00Z',
    updatedBy: 'Marcus Lee',
    components: [],
    knowledgeEntryCount: 0,
    knowledgeEntryCountWithComponents: 0,
    expiring: [],
    concurrencyStamp: 'stamp',
    ...overrides,
  };
}

/** Harbor HR, much as the sample data has it. */
export function harbor(overrides: Partial<RecordResponse> = {}): RecordResponse {
  return record({
    layout: [
      section('overview', 'Overview', [
        field('serviceNowCi', 'overview', 'ServiceNow CI', 'externalReference', { pinned: true, order: 5 }),
        field('longDescription', 'overview', 'Long description', 'richText'),
      ]),
      section('environments', 'Environments', [field('environments', 'environments', 'Servers', 'list', { settings: { itemType: 'server' } })]),
      section('supportContacts', 'Support contacts', [field('supportContacts', 'supportContacts', 'Support contacts', 'list', { settings: { itemType: 'contact' } })]),
      section('vendor', 'Vendor', [
        field('vendorName', 'vendor', 'Vendor name', 'text'),
        field('contractNumber', 'vendor', 'Contract number', 'text'),
        field('renewalDate', 'vendor', 'Renewal date', 'date', { settings: { watch: true } }),
      ]),
      section('license', 'License and contract', [field('licenseCount', 'license', 'License count', 'number')]),
      section('certificatesAndSecrets', 'Certificates and secrets', [
        field('certificates', 'certificatesAndSecrets', 'Certificates', 'list', { settings: { itemType: 'certificate' } }),
        field('secrets', 'certificatesAndSecrets', 'Secrets', 'list', { settings: { itemType: 'secret' } }),
      ]),
      section('operations', 'Operations', [field('maintenanceWindow', 'operations', 'Maintenance window', 'text', { source: 'record' })], { source: 'record' }),
    ],
    values: {
      serviceNowCi: { id: 'x1', source: 'ServiceNow CI', externalId: 'CI0004127', name: 'Harbor HR Production' },
      longDescription: '<p>Northwind hosts the application.</p>',
      environments: [
        { id: 's1', host: 'hrapp-p01.corp.riverton.example', ips: ['10.20.4.11'], role: 'App', environment: 'Production', url: 'https://harbor.riverton.example' },
        { id: 's2', host: 'hrapp-i01.corp.riverton.example', ips: ['10.30.4.11'], role: 'All roles', environment: 'Integration', url: 'https://harbor-int.riverton.example' },
      ],
      supportContacts: [
        { id: 'c1', name: 'HRIS Team', role: 'Primary support (team)', phone: 'x4400', email: 'hris@riverton.example', isInternal: true },
        { id: 'c2', name: 'Dana Whitfield', role: 'System owner', phone: 'x4412', isInternal: true },
      ],
      vendorName: 'Northwind Cloud Systems',
      contractNumber: '  ',
      certificates: [{ id: 'k1', subject: 'harbor.riverton.example', expiresOn: '2026-10-15' }],
      secrets: [],
      maintenanceWindow: 'Sundays 02:00–04:00 Central',
    },
    pinnedFields: ['serviceNowCi'],
    components: [
      { id: FEED_ID, parentComponentId: null, name: 'Payroll export feed', shortDescription: 'Sends the payroll file to the bank.', typeCode: 'Developed', templateId: 't-interface', sortOrder: 0, nextReviewDue: '2027-01-01', isArchived: false, children: [] },
    ],
    expiring: [
      { recordId: HARBOR_ID, recordName: 'Harbor HR', fieldKey: 'certificates', itemId: 'k1', kind: 'certificate', name: 'harbor.riverton.example', expiresOn: '2026-10-15' },
      { recordId: FEED_ID, recordName: 'Payroll export feed', fieldKey: 'secrets', itemId: SFTP_SECRET_ID, kind: 'secret', name: 'svc_harbor_sftp', expiresOn: '2026-10-31' },
      { recordId: HARBOR_ID, recordName: 'Harbor HR', fieldKey: 'renewalDate', itemId: null, kind: 'date', name: 'Renewal date', expiresOn: '2026-10-20' },
      { recordId: HARBOR_ID, recordName: 'Harbor HR', fieldKey: 'secrets', itemId: 'a2', kind: 'secret', name: 'Northwind API client secret', expiresOn: '2027-02-14' },
    ],
    ...overrides,
  });
}

/** The Payroll export feed: no owner or contacts of its own, and the stored sample secret. */
export function feed(overrides: Partial<RecordResponse> = {}): RecordResponse {
  return record({
    id: FEED_ID,
    kind: 'component',
    systemId: HARBOR_ID,
    systemName: 'Harbor HR',
    name: 'Payroll export feed',
    shortDescription: 'Sends the payroll file from Harbor HR to the bank every night.',
    aliases: [],
    typeCode: 'Developed',
    classCode: null,
    ownerName: null,
    ownerEmail: null,
    templateId: 't-interface',
    templateName: 'Interface',
    lastReviewedAt: null,
    lastReviewedBy: null,
    nextReviewDue: '2026-12-01',
    layout: [
      section('overview', 'Overview', [field('longDescription', 'overview', 'Long description', 'richText')]),
      section('supportContacts', 'Support contacts', [field('supportContacts', 'supportContacts', 'Support contacts', 'list', { settings: { itemType: 'contact' } })]),
      section('interface', 'Interface', [field('protocol', 'interface', 'Protocol', 'text'), field('endpointHost', 'interface', 'Endpoint host', 'hostName')]),
      section('certificatesAndSecrets', 'Certificates and secrets', [field('secrets', 'certificatesAndSecrets', 'Secrets', 'list', { settings: { itemType: 'secret' } })]),
    ],
    values: {
      longDescription: '<p>Exports the closed payroll and sends it to the bank over SFTP.</p>',
      protocol: 'SFTP',
      endpointHost: 'sftp.northwind.example',
      secrets: [{ id: SFTP_SECRET_ID, name: 'svc_harbor_sftp', usedBy: 'Payroll export feed', location: 'kv/apps/harbor/sftp', expiresOn: '2026-10-31', hasStoredValue: true }],
    },
    expiring: [{ recordId: FEED_ID, recordName: 'Payroll export feed', fieldKey: 'secrets', itemId: SFTP_SECRET_ID, kind: 'secret', name: 'svc_harbor_sftp', expiresOn: '2026-10-31' }],
    ...overrides,
  });
}

export function entry(number: number, title: string, recordId = HARBOR_ID, recordName = 'Harbor HR', overrides: Partial<KnowledgeEntry> = {}): KnowledgeEntry {
  return {
    id: `kb-id-${number}`,
    number,
    displayNumber: `KB-${String(number).padStart(4, '0')}`,
    recordId,
    recordName,
    recordKind: recordId === HARBOR_ID ? 'system' : 'component',
    title,
    symptoms: null,
    cause: '<p>Clock drift.</p>',
    solution: '<p>Run <code>w32tm /resync</code>.</p>',
    tags: [],
    createdAt: '2026-08-02T15:00:00Z',
    createdBy: 'Dana Whitfield',
    updatedAt: '2026-08-02T15:00:00Z',
    updatedBy: 'Dana Whitfield',
    concurrencyStamp: 'kb-stamp',
    ...overrides,
  };
}

export const HARBOR_ENTRIES: KnowledgeEntry[] = [
  entry(31, 'Payroll export fails with SFTP timeout', FEED_ID, 'Payroll export feed', { createdAt: '2026-09-12T15:00:00Z', tags: ['sftp', 'firewall'], symptoms: '<p>The bank reports a missing file.</p>' }),
  entry(27, 'Users stuck in a “Session expired” loop after sign-in'),
  entry(24, 'Timecards missing for new hires', undefined, undefined, { createdAt: '2026-06-20T15:00:00Z' }),
  entry(19, 'Benefits page loads blank in Edge', undefined, undefined, { createdAt: '2026-04-08T15:00:00Z' }),
];

export const HARBOR_LINKS: RecordLink[] = [
  { id: 'l1', direction: 'outgoing', otherRecordId: 'erp', otherRecordName: 'Riverton ERP', otherRecordKind: 'system', otherRecordIsArchived: false, linkTypeCode: 'depends-on', label: 'Depends on', note: 'The roster sync reads the ERP.' },
  { id: 'l2', direction: 'incoming', otherRecordId: 'pt', otherRecordName: 'PeopleTrack', otherRecordKind: 'system', otherRecordIsArchived: true, linkTypeCode: 'replaced-by', label: 'Replaces', note: null },
];

/** What the record page needs in a test: HTTP to answer, the two routes, a fixed today and fixed lookups and templates. */
export const recordPageProviders = [
  provideHttpClient(),
  provideHttpClientTesting(),
  provideFieldTypes(),
  provideRouter(
    [
      { path: 'systems/:id', component: RecordPage, data: { kind: 'system' } },
      { path: 'components/:id', component: RecordPage, data: { kind: 'component' } },
    ],
    withComponentInputBinding(),
  ),
  { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
  {
    provide: LookupsService,
    useValue: {
      label: (_category: string, code: string) => code,
      find: (category: string, code: string) => (category === 'SystemClass' && code === 'A' ? { code: 'A', reviewCycleDays: 90 } : undefined),
      values: () => [],
    },
  },
  { provide: TemplatesService, useValue: { find: (id: string) => ({ 't-interface': { name: 'Interface', description: 'A feed or file transfer between two systems.' } })[id] } },
  { provide: RecordNames, useValue: { find: vi.fn() } },
];
```

In `client/src/app/shell/shell.spec.ts`, replace:

```ts
  });

  it('signs out once, however often the button is pressed', async () => {
    let finish!: () => void;
```

with:

```ts
  });

  it('leaves focus where it is when only the fragment changes', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/systems');
    await harness.navigateByUrl('/knowledge');
    await harness.fixture.whenStable();
    const skip = (harness.fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('.skip-link')!;
    skip.focus();

    await harness.navigateByUrl('/knowledge#kb-0031');
    await harness.fixture.whenStable();

    expect(document.activeElement).toBe(skip);
  });

  it('signs out once, however often the button is pressed', async () => {
    let finish!: () => void;
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records --include src/app/shell 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./record-layout"
```

- [ ] **Step 3: Implement**

Create `client/src/app/shared/templates.service.ts`:

```ts
import { httpResource } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { apiBase, type TemplateSummary } from '../api/types';

/** The templates' names and descriptions (a component's kind is its template's name), read once per session. */
@Injectable({ providedIn: 'root' })
export class TemplatesService {
  private readonly list = httpResource<TemplateSummary[]>(() => ({ url: `${apiBase}/templates`, params: { includeArchived: true } }));

  /** The template with this id, once the list has arrived. */
  find(id: string | null | undefined): TemplateSummary | undefined {
    return id && this.list.hasValue() ? this.list.value()?.find((t) => t.id === id) : undefined;
  }
}
```

Create `client/src/app/records/record-layout.ts`:

```ts
import type { LayoutField, LayoutSection, RecordResponse } from '../api/types';
import type { FieldLayout } from '../fields/field-type';
import { fieldType, isEmptyValue } from '../fields/field-types';
import { asArray, settingsOf } from '../fields/values';

/** The core field shown as a section's lead prose, without a label (the sample's Overview). */
export const LEAD_FIELD = 'longDescription';

/** A field on the reading page, with where it sits. */
export interface ShownField {
  readonly field: LayoutField;
  readonly value: unknown;
  readonly layout: FieldLayout;
  readonly local: boolean;
}

/** A run of fields shown the same way: lead prose, a grid of labelled values, or one block (a table, plates). */
export type FieldGroup =
  | { readonly kind: 'lead'; readonly field: ShownField }
  | { readonly kind: 'grid'; readonly fields: readonly ShownField[] }
  | { readonly kind: 'block'; readonly field: ShownField; readonly heading: string | null };

/** A section of the reading page. */
export interface ShownSection {
  readonly key: string;
  readonly title: string;
  readonly local: boolean;
  readonly groups: readonly FieldGroup[];
  readonly empty: readonly ShownField[];
  /** The outline's count: how many servers, contacts, certificates and so on the section's lists hold. */
  readonly count: number;
}

/**
 * Lays a record out for reading (sub-project 2 spec 3): the template's sections and fields and the record's own, in
 * the layout's order, each field shown by its type. Pinned fields are left out (the header shows them); empty fields
 * are set aside (the section offers to show them), and a section with nothing to show is left out, so readers never
 * scroll past blanks. Consecutive grid fields share a grid; a lead prose or a block stands alone.
 */
export function readingLayout(record: Pick<RecordResponse, 'layout' | 'values'>): ShownSection[] {
  return record.layout
    .map((section) => shownSection(section, record.values))
    .filter((section) => section.groups.length > 0);
}

function shownSection(section: LayoutSection, values: Readonly<Record<string, unknown>>): ShownSection {
  const shown: ShownField[] = [];
  const empty: ShownField[] = [];
  for (const field of section.fields) {
    if (field.pinned) {
      continue;
    }

    const value = values[field.key];
    const item: ShownField = { field, value, layout: fieldType(field.type).layout(field), local: field.source === 'record' };
    (isEmptyValue(field, value) ? empty : shown).push(item);
  }

  const blocks = shown.filter((f) => f.layout === 'block').length;
  const groups: FieldGroup[] = [];
  for (const item of shown) {
    const last = groups.at(-1);
    if (item.field.key === LEAD_FIELD && item.field.type === 'richText') {
      groups.push({ kind: 'lead', field: item });
    } else if (item.layout === 'block') {
      // A block names itself when the section holds more than it, or when the section's title says something else.
      const heading = shown.length > 1 && (blocks > 1 || item.field.label !== section.title) ? item.field.label : null;
      groups.push({ kind: 'block', field: item, heading });
    } else if (last?.kind === 'grid') {
      groups[groups.length - 1] = { kind: 'grid', fields: [...last.fields, item] };
    } else {
      groups.push({ kind: 'grid', fields: [item] });
    }
  }

  return {
    key: section.key,
    title: section.title,
    local: section.source === 'record',
    groups,
    empty,
    count: shown
      .filter((f) => f.field.type === 'list' || f.field.type === 'table')
      .reduce((total, f) => total + asArray(f.value).length, 0),
  };
}

/** Whether a list field's items are of this type ("server", "contact"). */
export function listOf(field: Pick<LayoutField, 'type' | 'settings'>, itemType: string): boolean {
  return field.type === 'list' && settingsOf(field)['itemType'] === itemType;
}
```

Create `client/src/app/records/record-section.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FieldValue } from '../fields/field-value';
import { asArray, member } from '../fields/values';
import { CLOCK, daysFrom, severityOf } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { type ShownSection, listOf } from './record-layout';
import { WATCH_DAYS } from './record-plate';

/**
 * One section of the record page: its number and title, its fields in their groups, record-only fields marked "This
 * record only", and a line that offers the empty fields ("2 empty fields hidden · Show").
 */
@Component({
  selector: 'app-record-section',
  imports: [FieldValue, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let s = section();
    <section class="rsec" [id]="'sec-' + s.key" [attr.aria-labelledby]="'h-' + s.key">
      <div class="rsec__head">
        <span class="rsec__no">{{ number() }}</span>
        <h2 class="rsec__title" [id]="'h-' + s.key" tabindex="-1">{{ s.title }}</h2>
        @if (s.local) {
          <span class="local" title="This section was added to this record only."><app-icon name="link" size="xs" />This record only</span>
        }
        @if (servers(); as servers) {
          <span class="rsec__end">{{ servers }}</span>
        } @else if (expiring(); as expiring) {
          <span class="rsec__end">
            <span class="stag" [class.stag--crit]="expiring.critical" [class.stag--warn]="!expiring.critical"><span>{{ expiring.text }}</span></span>
          </span>
        }
      </div>
      <div class="rsec__body rsec__body--flush">
        @for (group of s.groups; track $index) {
          @switch (group.kind) {
            @case ('lead') {
              <div class="rsec__group"><div class="prose"><app-field-value [field]="group.field.field" [value]="group.field.value" /></div></div>
            }
            @case ('grid') {
              <div class="rsec__group">
                <dl class="fields">
                  @for (item of group.fields; track item.field.key) {
                    <div [class.span-2]="item.layout !== 'inline'" [class.field--local]="item.local">
                      <dt>
                        <span class="label">{{ item.field.label }}</span>
                        @if (item.local) {
                          <span class="local" title="This field was added to this record only. It is not part of the template.">This record only</span>
                        }
                      </dt>
                      <dd><app-field-value [field]="item.field" [value]="item.value" /></dd>
                    </div>
                  }
                </dl>
              </div>
            }
            @case ('block') {
              <div class="rsec__block">
                @if (group.heading || group.field.local) {
                  <h3 class="rsec__block-head label">
                    {{ group.heading ?? group.field.field.label }}
                    @if (group.field.local) {
                      <span class="local">This record only</span>
                    }
                  </h3>
                }
                <app-field-value [field]="group.field.field" [value]="group.field.value" />
              </div>
            }
          }
        }
        @if (s.empty.length > 0) {
          <div class="rsec__group">
            <dl class="fields" [id]="'empty-' + s.key" [hidden]="!showEmpty()">
              @for (item of s.empty; track item.field.key) {
                <div><dt class="label">{{ item.field.label }}</dt><dd class="muted">Empty</dd></div>
              }
            </dl>
            <p class="empty-line">
              <span>{{ emptyText() }}</span> ·
              <button class="linkbtn" type="button" [attr.aria-expanded]="showEmpty()" [attr.aria-controls]="'empty-' + s.key" (click)="showEmpty.set(!showEmpty())">
                {{ showEmpty() ? 'Hide' : 'Show' }}
              </button>
            </p>
          </div>
        }
      </div>
    </section>
  `,
})
export class RecordSection {
  private readonly lookups = inject(LookupsService);
  private readonly now = inject(CLOCK);

  readonly section = input.required<ShownSection>();

  /** "01", "02"… */
  readonly number = input.required<string>();

  protected readonly showEmpty = signal(false);

  /** For a section of servers: "5 servers in 3 environments", "1 server in Production". */
  protected readonly servers = computed(() => {
    const servers = this.shownValues('server');
    if (servers.length === 0) {
      return null;
    }

    const environments = [...new Set(servers.map((s) => member(s, 'environment')).filter((e): e is string => e !== null))];
    const count = servers.length === 1 ? '1 server' : `${servers.length} servers`;
    return environments.length === 1
      ? `${count} in ${this.lookups.label('Environment', environments[0])}`
      : environments.length > 1
        ? `${count} in ${environments.length} environments`
        : count;
  });

  /** For a section of certificates and secrets: how many have expired or expire within 30 days, coloured by the soonest. */
  protected readonly expiring = computed(() => {
    const days = [...this.shownValues('certificate'), ...this.shownValues('secret')]
      .map((item) => member(item, 'expiresOn'))
      .filter((date): date is string => date !== null && /^\d{4}-\d{2}-\d{2}$/.test(date))
      .map((date) => daysFrom(this.now(), date))
      .filter((d) => d <= WATCH_DAYS);
    if (days.length === 0) {
      return null;
    }

    return {
      text: `${days.length} ${days.length === 1 ? 'expires' : 'expire'} within ${WATCH_DAYS} days`,
      critical: severityOf(Math.min(...days)) === 'crit',
    };
  });

  /** The items of the section's lists of one type. */
  private shownValues(itemType: string): unknown[] {
    return this.section()
      .groups.flatMap((g) => (g.kind === 'block' ? [g.field] : []))
      .filter((f) => listOf(f.field, itemType))
      .flatMap((f) => [...asArray(f.value)]);
  }

  protected readonly emptyText = computed(() => {
    const count = this.section().empty.length;
    return `${count === 1 ? '1 empty field' : `${count} empty fields`} ${this.showEmpty() ? 'shown' : 'hidden'}`;
  });
}
```

Create `client/src/app/records/record-plate.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { LayoutField, RecordResponse } from '../api/types';
import { FieldValue } from '../fields/field-value';
import { CLOCK, ago, daysAgo, daysFrom, formatDay, formatShortDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { TemplatesService } from '../shared/templates.service';

/** Certificates and secrets that have expired or expire within this many days are "expiring" on the record page. */
export const WATCH_DAYS = 30;

type Cell =
  | { readonly kind: 'pinned'; readonly field: LayoutField; readonly value: unknown }
  | { readonly kind: 'text'; readonly label: string; readonly value: string; readonly sub: string | null; readonly mono?: boolean };

/** How the review stands, for the plate's foot. */
export interface ReviewStatus {
  readonly tone: 'crit' | 'warn' | 'go' | 'quiet';
  readonly label: string;
  readonly detail: string | null;
}

/**
 * The record's data plate (the sample's header): the class letter on its dark block, the name with its aliases and
 * description, a grid of facts (pinned fields such as the ServiceNow CI, owner, type, template, last and next review,
 * and what expires soon), and a foot with the last change and the review's state. A component shows the system it is
 * part of, its class "set by" that system, and that system's owner when it has none of its own.
 */
@Component({
  selector: 'app-record-plate',
  imports: [FieldValue, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let r = record();
    <header class="plate">
      <div class="plate__strip" aria-hidden="true">
        <span>VITALS · {{ r.kind === 'system' ? 'System' : 'Component' }} record{{ r.isArchived ? ' · Archived' : '' }}</span>
        <span>{{ r.templateName }} template v{{ r.templateVersion }}</span>
      </div>
      <div class="plate__body">
        <div class="plate__class" [class.plate__class--inherited]="r.kind === 'component'" role="img" [attr.aria-label]="classLabel()">
          <span class="plate__class-k">Class</span>
          <span class="plate__class-v">{{ classCode() ?? '–' }}</span>
          <span class="plate__class-f">{{ classFoot() }}</span>
        </div>
        <div class="plate__main">
          <div class="plate__title">
            @if (r.kind === 'component' && r.systemId) {
              <a class="parent" [routerLink]="['/systems', r.systemId]">
                <span class="parent__k">Part of</span>
                <span class="parent__v">
                  @if (classCode()) {
                    <span class="cls" aria-hidden="true">{{ classCode() }}</span>
                  }
                  {{ r.systemName }}
                </span>
              </a>
            }
            <h1 id="rec-title" tabindex="-1" data-focus>{{ r.name }}</h1>
            @if (r.aliases.length > 0) {
              <p class="aliases">
                <span>Also known as</span>
                @for (alias of r.aliases; track alias) {
                  <span class="alias">{{ alias }}</span>
                }
              </p>
            }
            @if (r.shortDescription) {
              <p class="plate__desc">{{ r.shortDescription }}</p>
            }
          </div>
          <dl class="plate__grid">
            @for (cell of cells(); track $index; let last = $last) {
              <div class="cell" [style.grid-column]="last ? lastSpan() : null">
                @switch (cell.kind) {
                  @case ('pinned') {
                    <dt class="label">{{ cell.field.label }}</dt>
                    <dd><app-field-value [field]="cell.field" [value]="cell.value" /></dd>
                  }
                  @case ('text') {
                    <dt class="label">{{ cell.label }}</dt>
                    <dd>
                      <span [class.mono]="cell.mono">{{ cell.value }}</span>
                      @if (cell.sub) {
                        <span class="cell-sub">{{ cell.sub }}</span>
                      }
                    </dd>
                  }
                }
              </div>
            }
          </dl>
        </div>
      </div>
      <div class="plate__foot">
        <span class="meta"><app-icon name="history" size="xs" />Last changed {{ changed() }} by {{ r.updatedBy }}</span>
        <span class="meta">
          @let status = review();
          <span class="stag" [class.stag--crit]="status.tone === 'crit'" [class.stag--outline-warn]="status.tone === 'warn'" [class.stag--go]="status.tone === 'go'" [class.stag--quiet]="status.tone === 'quiet'">
            <span>{{ status.label }}</span>
            @if (status.detail) {
              <span>{{ status.detail }}</span>
            }
          </span>
        </span>
      </div>
    </header>
  `,
})
export class RecordPlate {
  private readonly lookups = inject(LookupsService);
  private readonly templates = inject(TemplatesService);
  private readonly now = inject(CLOCK);

  readonly record = input.required<RecordResponse>();

  /** For a component: its system, whose class and (when the component has none) owner apply. */
  readonly system = input<RecordResponse | undefined>();

  /** A system's own class; a component takes its system's. */
  protected readonly classCode = computed(() => (this.record().kind === 'system' ? this.record().classCode : this.system()?.classCode) ?? null);

  private readonly cycle = computed(() => this.lookups.find('SystemClass', this.classCode())?.reviewCycleDays ?? null);

  protected readonly classFoot = computed(() =>
    this.record().kind === 'component' ? `Set by ${this.record().systemName}` : this.cycle() ? `${this.cycle()}-day review` : '',
  );

  protected readonly classLabel = computed(() => {
    const parts = [this.classCode() ? `Class ${this.classCode()}` : 'No class'];
    if (this.record().kind === 'component') {
      parts.push(`set by ${this.record().systemName}`);
    }

    if (this.cycle()) {
      parts.push(`reviewed every ${this.cycle()} days`);
    }

    return parts.join(', ');
  });

  protected readonly changed = computed(() => ago(-daysFrom(this.now(), this.record().updatedAt)));

  protected readonly cells = computed<Cell[]>(() => {
    const r = this.record();
    const fields = r.layout.flatMap((section) => section.fields);
    const pinned: Cell[] = r.pinnedFields
      .map((key) => fields.find((f) => f.key === key))
      .filter((field): field is LayoutField => field !== undefined)
      .map((field) => ({ kind: 'pinned', field, value: r.values[field.key] }));
    const template = this.templates.find(r.templateId);
    const type: Cell = { kind: 'text', label: 'Type', value: r.typeCode ? this.lookups.label('SystemType', r.typeCode) : 'Not set', sub: null };
    const templateCell: Cell = { kind: 'text', label: 'Template', value: `${r.templateName} (v${r.templateVersion})`, sub: template?.description ?? null };
    // As in the samples: pinned fields lead the first row with type and template; without them the owner does.
    const first = pinned.length > 0 ? [...pinned, type, templateCell, this.ownerCell()] : [this.ownerCell(), type, templateCell];
    const cells: Cell[] = [...first, this.lastReviewCell(), this.nextReviewCell()];
    return cells.length % 3 === 0 ? cells : [...cells, this.expiringCell()];
  });

  /** The last cell stretches to the end of its row, so the plate's grid has no hole. */
  protected readonly lastSpan = computed(() => {
    const spare = (3 - (this.cells().length % 3)) % 3;
    return spare === 0 ? null : `span ${spare + 1}`;
  });

  protected readonly review = computed<ReviewStatus>(() => {
    const r = this.record();
    if (r.isArchived) {
      return { tone: 'quiet', label: 'Archived', detail: null };
    }

    const due = daysFrom(this.now(), r.nextReviewDue);
    if (due < 0) {
      return { tone: 'crit', label: 'Overdue', detail: `${-due} d` };
    }

    if (due <= 14) {
      return { tone: 'warn', label: `Due in ${due} d`, detail: null };
    }

    return { tone: 'go', label: 'In cycle', detail: r.lastReviewedAt ? `${due} days to review` : `first review in ${due} d` };
  });

  private ownerCell(): Cell {
    const r = this.record();
    if (r.ownerName || r.ownerEmail) {
      return { kind: 'text', label: 'Owner', value: r.ownerName ?? r.ownerEmail!, sub: r.ownerName ? r.ownerEmail : null };
    }

    const system = this.system();
    if (r.kind === 'component' && (system?.ownerName || system?.ownerEmail)) {
      return { kind: 'text', label: 'Owner', value: system.ownerName ?? system.ownerEmail!, sub: `Owner of ${system.name}` };
    }

    return { kind: 'text', label: 'Owner', value: 'No owner set', sub: null };
  }

  private lastReviewCell(): Cell {
    const r = this.record();
    if (!r.lastReviewedAt) {
      return { kind: 'text', label: 'Last reviewed', value: 'Not yet', sub: `Added ${formatDay(r.createdAt.slice(0, 10))} by ${r.createdBy}` };
    }

    const days = -daysFrom(this.now(), r.lastReviewedAt);
    return { kind: 'text', label: 'Last reviewed', value: formatDay(r.lastReviewedAt.slice(0, 10)), sub: `${daysAgo(days)}${r.lastReviewedBy ? ` by ${r.lastReviewedBy}` : ''}` };
  }

  private nextReviewCell(): Cell {
    const r = this.record();
    if (r.isArchived) {
      return { kind: 'text', label: 'Next review due', value: 'None', sub: 'Archived records are not reviewed' };
    }

    const due = daysFrom(this.now(), r.nextReviewDue);
    const cycle = this.cycle() ? ` · class ${this.classCode()}, every ${this.cycle()} days` : '';
    const when = due < 0 ? `Overdue by ${-due} ${-due === 1 ? 'day' : 'days'}` : due === 0 ? 'Today' : `In ${due} ${due === 1 ? 'day' : 'days'}`;
    return { kind: 'text', label: 'Next review due', value: formatDay(r.nextReviewDue), sub: `${when}${cycle}` };
  }

  private expiringCell(): Cell {
    const soon = this.record().expiring.filter((e) => e.kind !== 'date' && daysFrom(this.now(), e.expiresOn) <= WATCH_DAYS);
    if (this.record().isArchived || soon.length === 0) {
      return { kind: 'text', label: `Expiring ≤ ${WATCH_DAYS} days`, value: 'None', sub: this.record().isArchived ? 'Archived records are left out' : null };
    }

    const certificates = soon.filter((e) => e.kind === 'certificate').length;
    const secrets = soon.length - certificates;
    const value = [certificates ? `${certificates} ${certificates === 1 ? 'certificate' : 'certificates'}` : '', secrets ? `${secrets} ${secrets === 1 ? 'secret' : 'secrets'}` : '']
      .filter(Boolean)
      .join(' and ');
    return { kind: 'text', label: `Expiring ≤ ${WATCH_DAYS} days`, value, sub: `${soon[0]!.name} · ${formatShortDay(soon[0]!.expiresOn)}` };
  }
}
```

Create `client/src/app/records/knowledge-entries.ts`:

```ts
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { KnowledgeEntry } from '../api/types';
import { prepareRichText } from '../fields/rich-text';
import { formatMoment } from '../shared/dates';
import { Icon } from '../shared/icon';

/** The anchor of an entry on its record's page: "kb-0031". */
export function entryAnchor(entry: Pick<KnowledgeEntry, 'displayNumber'>): string {
  return entry.displayNumber.toLowerCase();
}

/**
 * A record's common problems and solutions, newest first, including its components' (each names the component it is
 * on). Each entry's title opens and closes it; all start open. Symptoms, cause and solution are rich text.
 */
@Component({
  selector: 'app-knowledge-entries',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @for (entry of shown(); track entry.id) {
      <article class="kb" [id]="entry.anchor">
        <span class="kbplate" aria-hidden="true"><span class="kbplate__k">KB</span><span class="kbplate__v">{{ entry.number }}</span></span>
        <div>
          <h3 class="kb__title">
            <button class="kb__toggle" type="button" [attr.aria-expanded]="!closed().has(entry.id)" [attr.aria-controls]="entry.anchor + '-body'" (click)="toggle(entry.id)">
              <app-icon name="chev" size="xs" /><span><span class="sr-only">{{ entry.displayNumber }} </span>{{ entry.title }}</span>
            </button>
          </h3>
          <p class="kb__meta">
            @if (entry.onComponent) {
              <a class="kb__comp" [routerLink]="['/components', entry.recordId]"><app-icon name="layers" size="xs" />{{ entry.recordName }}</a>
            }
            <span>{{ entry.date }} · {{ entry.createdBy }}</span>
            @if (entry.tags.length > 0) {
              <span class="kb__tags">
                @for (tag of entry.tags; track tag) {
                  <span class="tagchip">{{ tag }}</span>
                }
              </span>
            }
          </p>
          <dl class="kb__body" [id]="entry.anchor + '-body'" [hidden]="closed().has(entry.id)">
            @if (entry.symptoms) {
              <dt class="label">Symptoms</dt><dd class="rte" [innerHTML]="entry.symptoms"></dd>
            }
            @if (entry.cause) {
              <dt class="label">Cause</dt><dd class="rte" [innerHTML]="entry.cause"></dd>
            }
            <dt class="label">Solution</dt><dd class="rte" [innerHTML]="entry.solution"></dd>
          </dl>
        </div>
      </article>
    }
  `,
})
export class KnowledgeEntries {
  private readonly document = inject(DOCUMENT);

  readonly entries = input.required<readonly KnowledgeEntry[]>();

  /** The record whose page this is: entries on other records (its components) name them. */
  readonly recordId = input.required<string>();

  protected readonly closed = signal<ReadonlySet<string>>(new Set());

  protected readonly shown = computed(() =>
    this.entries().map((entry) => ({
      ...entry,
      anchor: entryAnchor(entry),
      number: entry.displayNumber.replace(/^KB-/, ''),
      date: formatMoment(entry.createdAt),
      onComponent: entry.recordId !== this.recordId(),
      symptoms: entry.symptoms ? prepareRichText(entry.symptoms, this.document) : null,
      cause: entry.cause ? prepareRichText(entry.cause, this.document) : null,
      solution: prepareRichText(entry.solution, this.document),
    })),
  );

  /** Opens an entry (the page does this for one opened from the Knowledge list). */
  open(id: string): void {
    this.closed.update((closed) => new Set([...closed].filter((c) => c !== id)));
  }

  protected toggle(id: string): void {
    this.closed.update((closed) => (closed.has(id) ? new Set([...closed].filter((c) => c !== id)) : new Set([...closed, id])));
  }
}
```

Create `client/src/app/records/record-panels.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { Attachment, ComponentNode, KnowledgeEntry, RecordLink, RecordResponse } from '../api/types';
import { AttachmentFile } from '../fields/types/attachment';
import { LookupsService } from '../shared/lookups.service';
import { TemplatesService } from '../shared/templates.service';

/** A system's components (two levels) or a component's sub-components, each linked, with its kind, type and entries. */
@Component({
  selector: 'app-components-table',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="tbl-wrap">
      <table class="tbl tbl--stack">
        <thead><tr><th scope="col">Component</th><th scope="col">Kind</th><th scope="col">Type</th><th scope="col" class="t-right">Knowledge entries</th></tr></thead>
        <tbody>
          @for (row of rows(); track row.id) {
            <tr>
              <td data-label="Component">
                @if (row.depth > 0) {
                  <span class="muted" aria-hidden="true">↳ </span>
                }
                <a [routerLink]="['/components', row.id]"><strong>{{ row.name }}</strong></a>
                @if (row.shortDescription) {
                  <span class="cell-sub">{{ row.shortDescription }}</span>
                }
              </td>
              <td data-label="Kind">{{ row.kind }}</td>
              <td data-label="Type">{{ row.type }}</td>
              <td data-label="Entries" class="t-right"><span class="mono">{{ row.entries }}</span></td>
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class ComponentsTable {
  private readonly lookups = inject(LookupsService);
  private readonly templates = inject(TemplatesService);

  readonly components = input.required<readonly ComponentNode[]>();
  readonly entries = input.required<readonly KnowledgeEntry[]>();

  protected readonly rows = computed(() =>
    this.components().flatMap((node) => [this.row(node, 0), ...node.children.map((child) => this.row(child, 1))]),
  );

  private row(node: ComponentNode, depth: number) {
    return {
      id: node.id,
      name: node.name,
      shortDescription: node.shortDescription,
      depth,
      kind: this.templates.find(node.templateId)?.name ?? '',
      type: node.typeCode ? this.lookups.label('SystemType', node.typeCode) : '',
      entries: this.entries().filter((e) => e.recordId === node.id).length,
    };
  }
}

/**
 * The record's links in both directions, each with its label as this record sees it ("Depends on", "Required by"),
 * the other record (marked when archived) and the link's note. A component's page starts with the system it is part of.
 */
@Component({
  selector: 'app-links-list',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ul class="rel">
      @if (partOf(); as system) {
        <li>
          <span class="label">Part of</span>
          <span>
            @if (system.classCode) {
              <span class="cls" aria-hidden="true">{{ system.classCode }}</span>
            }
            <a [routerLink]="['/systems', system.id]">{{ system.name }}</a>
            <span class="rel__note">The system this component belongs to.{{ siblings() ? ' Its other components: ' + siblings() + '.' : '' }}</span>
          </span>
        </li>
      }
      @for (link of links(); track link.id) {
        <li>
          <span class="label">{{ link.label }}</span>
          <span>
            <a [routerLink]="['/', link.otherRecordKind === 'system' ? 'systems' : 'components', link.otherRecordId]">{{ link.otherRecordName }}</a>
            @if (link.otherRecordIsArchived) {
              {{ ' ' }}<span class="stag stag--quiet"><span>Archived</span></span>
            }
            @if (link.note) {
              <span class="rel__note">{{ link.note }}</span>
            }
          </span>
        </li>
      }
    </ul>
  `,
})
export class LinksList {
  readonly links = input.required<readonly RecordLink[]>();

  /** On a component's page: its system. */
  readonly partOf = input<RecordResponse | undefined>();

  /** On a component's page: this component's id, left out of its system's other components. */
  readonly recordId = input<string>();

  protected readonly siblings = computed(() =>
    (this.partOf()?.components ?? [])
      .filter((c) => c.id !== this.recordId())
      .map((c) => c.name)
      .join(', '),
  );
}

/** The record's attachments: images in place, other files as download links. */
@Component({
  selector: 'app-attachments-list',
  imports: [AttachmentFile],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="files">
      @for (file of attachments(); track file.id) {
        <app-attachment-file [attachment]="file" />
      }
    </div>
  `,
})
export class AttachmentsList {
  readonly attachments = input.required<readonly Attachment[]>();
}
```

Create `client/src/app/records/record-page.ts`:

```ts
import { DOCUMENT } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, afterRenderEffect, computed, effect, forwardRef, inject, input, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, NavigationSkipped, Router, RouterLink } from '@angular/router';
import { filter } from 'rxjs';
import { apiBase, type Attachment, type KnowledgeEntry, type RecordLink, type RecordResponse } from '../api/types';
import { RecordContext } from '../fields/record-context';
import { Icon } from '../shared/icon';
import { isNotFound, loadFailure } from '../shared/problems';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
import { AttachmentsList, ComponentsTable, LinksList } from './record-panels';
import { RecordPlate } from './record-plate';
import { readingLayout } from './record-layout';
import { RecordSection } from './record-section';

export type RecordKind = 'system' | 'component';

/** An entry in the section outline. */
interface OutlineItem {
  readonly id: string;
  readonly label: string;
  readonly count: number;
}

/**
 * A system's page (/systems/:id) or a component's (/components/:id): the sample's record page and the approved
 * component sample. The data plate, the section outline with #section anchors, every section and field of the template
 * and the record shown by type (empty ones set aside), then components, links, attachments and knowledge entries. An
 * address ending in #kb-0031 opens that entry and scrolls to it. The field displays share the record's id and
 * attachments through RecordContext. The template's sections are `sec-<key>`; the page's own are `sec-panel-…`, which
 * no section key can produce (keys have no hyphen).
 */
@Component({
  selector: 'app-record-page',
  imports: [AttachmentsList, ComponentsTable, Icon, KnowledgeEntries, LinksList, RecordPlate, RecordSection, RouterLink],
  providers: [{ provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './record-page.html',
})
export class RecordPage implements RecordContext {
  private readonly document = inject(DOCUMENT);
  private readonly title = inject(Title);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly fragment = toSignal(inject(ActivatedRoute).fragment);
  private readonly knowledge = viewChild(KnowledgeEntries);

  /** From the route: the record's id, and whether it is a system or a component. */
  readonly id = input.required<string>();
  readonly kind = input.required<RecordKind>();

  protected readonly record = httpResource<RecordResponse>(() => `${apiBase}/${this.kind() === 'system' ? 'systems' : 'components'}/${encodeURIComponent(this.id())}`);

  /** A component's system: its class, and its owner and contacts when the component has none. */
  protected readonly system = httpResource<RecordResponse>(() => {
    const record = this.record.hasValue() ? this.record.value() : undefined;
    return record?.kind === 'component' && record.systemId ? `${apiBase}/systems/${record.systemId}` : undefined;
  });

  protected readonly entries = httpResource<KnowledgeEntry[]>(() => ({
    url: `${apiBase}/records/${encodeURIComponent(this.id())}/knowledge-entries`,
    params: { includeComponents: true },
  }));

  protected readonly links = httpResource<RecordLink[]>(() => `${apiBase}/records/${encodeURIComponent(this.id())}/links`);
  protected readonly files = httpResource<Attachment[]>(() => `${apiBase}/records/${encodeURIComponent(this.id())}/attachments`);

  readonly recordId = computed(() => this.id());
  readonly attachments = computed(() => (this.files.hasValue() ? this.files.value() : []));

  protected readonly loaded = computed(() => (this.record.hasValue() ? this.record.value() : undefined));
  protected readonly parentSystem = computed(() => (this.system.hasValue() ? this.system.value() : undefined));
  protected readonly notFound = computed(() => isNotFound(this.record.error()));
  protected readonly failure = computed(() => (this.record.error() && !this.notFound() ? loadFailure(this.record.error()) : null));

  protected readonly sections = computed(() => {
    const record = this.loaded();
    return record ? readingLayout(record) : [];
  });

  protected readonly entryList = computed(() => (this.entries.hasValue() ? this.entries.value() : []));
  protected readonly linkList = computed(() => (this.links.hasValue() ? this.links.value() : []));
  protected readonly hasLinks = computed(() => this.linkList().length > 0 || this.loaded()?.kind === 'component');

  protected readonly outline = computed<OutlineItem[]>(() => {
    const record = this.loaded();
    if (!record) {
      return [];
    }

    const items: OutlineItem[] = this.sections().map((s) => ({ id: `sec-${s.key}`, label: s.title, count: s.count }));
    if (record.components.length > 0) {
      items.push({ id: 'sec-panel-components', label: 'Components', count: record.components.reduce((n, c) => n + 1 + c.children.length, 0) });
    }

    if (this.hasLinks()) {
      items.push({ id: 'sec-panel-links', label: 'Links', count: this.linkList().length + (record.kind === 'component' ? 1 : 0) });
    }

    if (this.attachments().length > 0) {
      items.push({ id: 'sec-panel-attachments', label: 'Attachments', count: this.attachments().length });
    }

    if (this.entryList().length > 0) {
      items.push({ id: 'sec-panel-knowledge', label: 'Problems', count: this.entryList().length });
    }

    return items;
  });

  /** The outline entry of the section in view. */
  protected readonly current = signal<string | null>(null);

  /** Set when the loading heading had focus (the shell puts it there): the screen's heading gets it once it arrives. */
  protected loadingFocused = false;

  private handled: string | null = null;

  constructor() {
    effect(() => {
      const record = this.loaded();
      if (record) {
        this.title.setTitle(`${record.name}${record.kind === 'component' ? ` · ${record.systemName}` : ''} · VITALS`);
      }
    });

    // When the record (or its absence) arrives, the heading that replaces the loading one takes its focus.
    afterRenderEffect(() => {
      const settled = this.loaded() !== undefined || this.notFound() || this.failure() !== null;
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

    // An address with #sec-… or #kb-… goes to that section or entry once it is on the page. The outline is read so a
    // section that arrives later (links, attachments, knowledge entries) is still reached.
    afterRenderEffect(() => {
      const fragment = this.fragment();
      this.outline();
      const ready = this.loaded() !== undefined && (!fragment?.startsWith('kb-') || this.entries.hasValue());
      if (fragment && ready) {
        untracked(() => this.goTo(fragment));
      }
    });

    // Choosing the same #section again is a navigation the router skips: go there anyway.
    const router = inject(Router);
    router.events
      .pipe(
        filter((event): event is NavigationSkipped => event instanceof NavigationSkipped),
        takeUntilDestroyed(),
      )
      .subscribe((event) => {
        const fragment = router.parseUrl(event.url).fragment;
        if (fragment) {
          this.handled = null;
          this.goTo(fragment);
        }
      });

    // The outline marks the section in view (where the browser can tell).
    afterRenderEffect((onCleanup) => {
      this.outline();
      if (typeof IntersectionObserver === 'undefined') {
        return;
      }

      const observer = new IntersectionObserver(
        (seen) => seen.filter((s) => s.isIntersecting).forEach((s) => this.current.set(s.target.id)),
        { rootMargin: '-160px 0px -65% 0px' },
      );
      this.host.nativeElement.querySelectorAll('.record__main .rsec').forEach((section) => observer.observe(section));
      onCleanup(() => observer.disconnect());
    });
  }

  /** The number of the next section after the template's: "07". */
  protected number(offset: number): string {
    return String(this.sections().length + offset).padStart(2, '0');
  }

  protected pad(index: number): string {
    return String(index + 1).padStart(2, '0');
  }

  private goTo(fragment: string): void {
    const key = `${this.id()}#${fragment}`;
    if (this.handled === key) {
      return;
    }

    const target = this.document.getElementById(fragment);
    if (!target) {
      return;
    }

    this.handled = key;
    if (fragment.startsWith('kb-')) {
      const entry = this.entryList().find((e) => entryAnchor(e) === fragment);
      if (entry) {
        this.knowledge()?.open(entry.id);
      }

      target.scrollIntoView?.({ block: 'start' });
      target.classList.remove('flash');
      void target.offsetWidth;
      target.classList.add('flash');
      target.querySelector<HTMLElement>('.kb__toggle')?.focus({ preventScroll: true });
    } else {
      target.scrollIntoView?.({ block: 'start' });
      target.querySelector<HTMLElement>('.rsec__title')?.focus({ preventScroll: true });
    }
  }
}
```

Create `client/src/app/records/record-page.html`:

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
} @else if (failure(); as failure) {
  <section class="screen" aria-labelledby="failed-title">
    <div class="reg">
      <div class="regmsg">
        <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
        <div class="regmsg__body" role="alert">
          <h1 class="page-title" id="failed-title" tabindex="-1" data-focus>This {{ kind() }} didn’t load</h1>
          <p>{{ failure }}</p>
          <div class="actions"><button class="btn" type="button" (click)="record.reload()"><app-icon name="retry" />Try again</button></div>
        </div>
      </div>
    </div>
  </section>
} @else if (loaded(); as r) {
  <section class="screen" aria-labelledby="rec-title">
    <div class="toolbar">
      <nav class="crumbs" aria-label="Breadcrumb">
        <a routerLink="/systems">Systems</a>
        @if (r.kind === 'component' && r.systemId) {
          <app-icon name="chev" size="xs" /><a [routerLink]="['/systems', r.systemId]">{{ r.systemName }}</a>
        }
        <app-icon name="chev" size="xs" /><span aria-current="page">{{ r.name }}</span>
      </nav>
      <div class="actions"></div>
    </div>

    @if (r.isArchived) {
      <div class="arch" role="region" aria-labelledby="arch-title">
        <div class="arch__k hatch" aria-hidden="true"><span>Archived</span></div>
        <div class="arch__txt">
          <strong id="arch-title">This {{ r.kind }} is archived</strong>
          <p>It reads as before, but nothing on it can change until it is restored. Its certificates and secrets no longer count toward expiry reminders.</p>
        </div>
      </div>
    }

    <app-record-plate [record]="r" [system]="parentSystem()" />

    <div class="record">
      <div class="record__main">
        <nav class="secnav" [attr.aria-label]="'Sections in this ' + r.kind">
          @for (item of outline(); track item.id) {
            <a [routerLink]="[]" [fragment]="item.id" [attr.aria-current]="current() === item.id ? 'true' : null">
              {{ item.label }}
              @if (item.count > 0) {
                <span class="count">{{ item.count }}</span>
              }
            </a>
          }
        </nav>

        @for (section of sections(); track section.key; let i = $index) {
          <app-record-section [section]="section" [number]="pad(i)" />
        }

        @if (r.components.length > 0) {
          <section class="rsec" id="sec-panel-components" aria-labelledby="h-panel-components">
            <div class="rsec__head">
              <span class="rsec__no">{{ number(1) }}</span>
              <h2 class="rsec__title" id="h-panel-components" tabindex="-1">{{ r.kind === 'system' ? 'Components' : 'Its components' }}</h2>
              <span class="rsec__end">Each component has its own record</span>
            </div>
            <div class="rsec__body rsec__body--flush">
              <app-components-table [components]="r.components" [entries]="entryList()" />
            </div>
          </section>
        }

        @if (hasLinks()) {
          <section class="rsec" id="sec-panel-links" aria-labelledby="h-panel-links">
            <div class="rsec__head">
              <span class="rsec__no">{{ number(r.components.length > 0 ? 2 : 1) }}</span>
              <h2 class="rsec__title" id="h-panel-links" tabindex="-1">Links</h2>
            </div>
            <div class="rsec__body rsec__body--flush">
              @if (links.error()) {
                <p class="rsec__group">The links didn’t load. <button class="linkbtn" type="button" (click)="links.reload()">Try again</button></p>
              }
              <app-links-list [links]="linkList()" [partOf]="r.kind === 'component' ? parentSystem() : undefined" [recordId]="r.id" />
            </div>
          </section>
        }

        @if (attachments().length > 0) {
          <section class="rsec" id="sec-panel-attachments" aria-labelledby="h-panel-attachments">
            <div class="rsec__head">
              <span class="rsec__no">{{ number(1 + (r.components.length > 0 ? 1 : 0) + (hasLinks() ? 1 : 0)) }}</span>
              <h2 class="rsec__title" id="h-panel-attachments" tabindex="-1">Attachments</h2>
            </div>
            <div class="rsec__body">
              <app-attachments-list [attachments]="attachments()" />
            </div>
          </section>
        }

        @if (entryList().length > 0 || entries.error()) {
          <section class="rsec" id="sec-panel-knowledge" aria-labelledby="h-panel-knowledge">
            <div class="rsec__head">
              <span class="rsec__no">{{ number(1 + (r.components.length > 0 ? 1 : 0) + (hasLinks() ? 1 : 0) + (attachments().length > 0 ? 1 : 0)) }}</span>
              <h2 class="rsec__title" id="h-panel-knowledge" tabindex="-1">Common problems and solutions</h2>
              <span class="rsec__end">Newest first</span>
            </div>
            <div class="rsec__body rsec__body--flush">
              @if (entries.error()) {
                <p class="rsec__group">The knowledge entries didn’t load. <button class="linkbtn" type="button" (click)="entries.reload()">Try again</button></p>
              } @else {
                <app-knowledge-entries [entries]="entryList()" [recordId]="r.id" />
              }
            </div>
          </section>
        }
      </div>
    </div>
  </section>
} @else {
  <section class="screen" aria-labelledby="loading-title">
    <h1 class="sr-only" id="loading-title" tabindex="-1" data-focus (focus)="loadingFocused = true">Loading the {{ kind() }}</h1>
    <p class="muted" role="status">Loading…</p>
  </section>
}
```

In `client/src/app/shell/shell.ts`, replace:

```ts
  constructor() {
    // A screen change is silent for a screen reader user unless focus moves: put it on the new screen's heading
    // (h1[data-focus], as the design sample does). Not on the page's first navigation, which the browser announces itself.
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd && event.id > 1),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe(() =>
        afterNextRender(
          () => this.host.nativeElement.querySelector<HTMLElement>('h1[data-focus]')?.focus({ preventScroll: true }),
          { injector: this.injector },
        ),
      );
  }

```

with:

```ts
  constructor() {
    // A screen change is silent for a screen reader user unless focus moves: put it on the new screen's heading
    // (h1[data-focus], as the design sample does). Not on the page's first navigation, which the browser announces
    // itself, and not when only the #fragment changes (a record page's outline): that is the same screen.
    let screen = pathOf(this.router.url);
    this.router.events
      .pipe(
        filter((event): event is NavigationEnd => event instanceof NavigationEnd),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((event) => {
        const path = pathOf(event.urlAfterRedirects);
        const sameScreen = path === screen;
        screen = path;
        if (event.id > 1 && !sameScreen) {
          afterNextRender(
            () => this.host.nativeElement.querySelector<HTMLElement>('h1[data-focus]')?.focus({ preventScroll: true }),
            { injector: this.injector },
          );
        }
      });
  }

```

In `client/src/app/shell/shell.ts`, replace:

```ts
  }
}
```

with:

```ts
  }
}

/** A URL without its query and fragment: "/systems/42?x=1#sec-vendor" → "/systems/42". */
function pathOf(url: string): string {
  return url.split(/[?#]/)[0] ?? '';
}
```

In `client/src/app/app.routes.ts`, replace:

```ts
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';

/**
```

with:

```ts
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';

/** A system's page and a component's page are one screen, told which kind they show. */
const recordPage = () => import('./records/record-page').then((m) => m.RecordPage);

/**
```

In `client/src/app/app.routes.ts`, replace:

```ts
      { path: 'dashboard', component: Placeholder, data: { heading: 'Dashboard' }, title: 'Dashboard' },
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' }, title: 'Knowledge' },
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search' },
```

with:

```ts
      { path: 'dashboard', component: Placeholder, data: { heading: 'Dashboard' }, title: 'Dashboard' },
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component' },
      { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' }, title: 'Knowledge' },
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search' },
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
```

Expected:

```text
      Tests  264 passed (264)
All files pass linting.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/app.routes.ts \
  client/src/app/records/knowledge-entries.ts \
  client/src/app/records/record-layout.spec.ts \
  client/src/app/records/record-layout.ts \
  client/src/app/records/record-page.html \
  client/src/app/records/record-page.spec.ts \
  client/src/app/records/record-page.ts \
  client/src/app/records/record-panels.ts \
  client/src/app/records/record-plate.ts \
  client/src/app/records/record-section.ts \
  client/src/app/records/testing.ts \
  client/src/app/shared/templates.service.ts \
  client/src/app/shell/shell.spec.ts \
  client/src/app/shell/shell.ts
git commit -m "feat(client): the system and component pages

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: The on-call panel

The sample's on-call plate beside the record (Decision 5): production URL with a copy button (left out when there is none), who to call (a component without contacts shows its system's, "from Harbor HR"), the three newest problems linked to their entries, and what to watch. Its host takes no box, so the plate is the record grid's second column and stays sticky.

**Files:**
- Create: `client/src/app/records/on-call.ts`
- Modify: `client/src/app/records/record-page.html`, `client/src/app/records/record-page.ts`
- Test: `client/src/app/records/on-call.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/records/on-call.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { KnowledgeEntry, RecordResponse } from '../api/types';
import { CLOCK } from '../shared/dates';
import { words } from '../testing';
import { OnCall } from './on-call';
import { HARBOR_ENTRIES, feed, harbor } from './testing';

describe('OnCall', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') }] }));

  async function render(record: RecordResponse, entries: KnowledgeEntry[] = HARBOR_ENTRIES, system?: RecordResponse): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(OnCall);
    fixture.componentRef.setInput('record', record);
    fixture.componentRef.setInput('entries', entries);
    fixture.componentRef.setInput('system', system);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function section(page: HTMLElement, label: string): Element | undefined {
    return [...page.querySelectorAll('.oncall__sec')].find((s) => s.querySelector('.label')?.textContent?.startsWith(label));
  }

  it('names the record and its class, and links the first production URL with a copy button', async () => {
    const page = await render(harbor());

    expect(page.querySelector('aside')?.getAttribute('aria-labelledby')).toBe('oncall-title');
    expect(words(page.querySelector('.oncall__head'))).toBe('On call Harbor HR · Class A');
    const url = section(page, 'Production URL')!;
    expect(url.querySelector('a')?.getAttribute('href')).toBe('https://harbor.riverton.example/');
    expect(url.querySelector('a')?.getAttribute('rel')).toBe('noopener noreferrer');
    expect(url.querySelector('button')?.getAttribute('aria-label')).toBe('Copy production URL');
  });

  it('leaves the production URL out when no production server has one', async () => {
    const page = await render(harbor({ values: { ...harbor().values, environments: [{ host: 'hrapp-i01', environment: 'Integration', url: 'https://harbor-int.riverton.example' }] } }));

    expect(section(page, 'Production URL')).toBeUndefined();
  });

  it('lists who to call, in order, with phone links', async () => {
    const page = await render(harbor());
    const who = section(page, 'Who to call')!;

    expect(who.querySelector('.label')?.textContent).toBe('Who to call');
    expect([...who.querySelectorAll('li')].map((li) => words(li))).toEqual(['1 HRIS Team Primary support (team) x4400', '2 Dana Whitfield System owner x4412']);
    expect(who.querySelector('a.who__tel')?.getAttribute('href')).toBe('tel:x4400');
  });

  it('shows a component’s system’s contacts when it has none, and says whose they are', async () => {
    const page = await render(feed(), [HARBOR_ENTRIES[0]!], harbor());
    const who = section(page, 'Who to call')!;

    expect(who.querySelector('.label')?.textContent).toBe('Who to call · from Harbor HR');
    expect(who.querySelectorAll('li')).toHaveLength(2);
    expect(words(page.querySelector('.oncall__head'))).toBe('On call Payroll export feed · Class A');
  });

  it('says when nobody is recorded to call', async () => {
    const page = await render(harbor({ values: {} }));

    expect(words(section(page, 'Who to call'))).toBe('Who to call No support contacts recorded yet.');
  });

  it('lists the three newest problems, each linked to its entry on the page', async () => {
    const page = await render(harbor());
    const links = [...section(page, 'Top problems')!.querySelectorAll('a')];

    expect(links.map((a) => words(a))).toEqual([
      'KB-0031 Payroll export fails with SFTP timeout',
      'KB-0027 Users stuck in a “Session expired” loop after sign-in',
      'KB-0024 Timecards missing for new hires',
    ]);
    expect(links[0]!.getAttribute('href')).toBe('/#kb-0031');
  });

  it('watches the certificates and secrets that expire within 30 days, its components’ included', async () => {
    const page = await render(harbor());
    const notes = [...section(page, 'Watch')!.querySelectorAll('.oncall__note')];

    expect(notes.map((n) => words(n))).toEqual([
      'Cert 12 d harbor.riverton.example expires Oct 15.',
      'Secret 28 d svc_harbor_sftp expires Oct 31 (Payroll export feed).',
    ]);
    expect(notes[0]!.querySelector('.stag')?.className).toBe('stag stag--warn');
  });

  it('watches nothing on an archived record, and says why', async () => {
    const page = await render(harbor({ isArchived: true }));

    expect(words(section(page, 'Watch'))).toBe('Watch Archived records are left out of expiry reminders.');
  });

  it('marks an expired item critical, and says when nothing expires soon', async () => {
    const expired = await render(harbor({ expiring: [{ recordId: harbor().id, recordName: 'Harbor HR', fieldKey: 'certificates', itemId: 'k1', kind: 'certificate', name: 'old.riverton.example', expiresOn: '2026-09-30' }] }));
    expect(words(section(expired, 'Watch')!.querySelector('.oncall__note'))).toBe('Cert expired old.riverton.example expired Sep 30.');
    expect(section(expired, 'Watch')!.querySelector('.stag')?.className).toBe('stag stag--crit');

    const calm = await render(harbor({ expiring: [] }), []);
    expect(words(section(calm, 'Watch'))).toBe('Watch Nothing expires within 30 days.');
    expect(section(calm, 'Top problem')).toBeUndefined();
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/on-call.spec.ts 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./on-call"
```

- [ ] **Step 3: Implement**

Create `client/src/app/records/on-call.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { KnowledgeEntry, RecordResponse } from '../api/types';
import { safeLink } from '../fields/links';
import { telHref } from '../fields/types/contact';
import { asArray, member } from '../fields/values';
import { CopyButton } from '../shared/copy-button';
import { CLOCK, daysFrom, formatShortDay, severityOf } from '../shared/dates';
import { entryAnchor } from './knowledge-entries';
import { WATCH_DAYS } from './record-plate';

/** How many of the newest knowledge entries the panel lists. */
export const TOP_PROBLEMS = 3;

/**
 * The on-call plate beside the record (sub-project 2 spec 3): the production URL, who to call (a component without
 * contacts of its own shows its system's, saying so), the newest problems, and the certificates and secrets that have
 * expired or expire within 30 days (none on an archived record, which reminders leave out).
 */
@Component({
  selector: 'app-on-call',
  imports: [CopyButton, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <aside class="oncall" aria-labelledby="oncall-title">
      <div class="oncall__head">
        <h2 id="oncall-title">On call</h2>
        <span>{{ heading() }}</span>
      </div>
      <div class="oncall__body">
        @if (production(); as url) {
          <div class="oncall__sec">
            <span class="label">Production URL</span>
            <span class="oncall__url">
              <a [href]="url.href" target="_blank" rel="noopener noreferrer">{{ url.text }}<span class="sr-only"> (opens in a new tab)</span></a>
              <app-copy-button [value]="url.text" label="production URL" />
            </span>
          </div>
        }
        <div class="oncall__sec">
          <span class="label">Who to call{{ contacts().from ? ' · from ' + contacts().from : '' }}</span>
          @if (contacts().people.length > 0) {
            <ol class="who">
              @for (person of contacts().people; track $index) {
                <li>
                  <span class="who__name"><span class="who__order">{{ $index + 1 }}</span>{{ person.name }}</span>
                  <span class="who__role">{{ person.role }}</span>
                  @if (person.tel) {
                    <a class="who__tel" [href]="person.tel">{{ person.phone }}</a>
                  } @else if (person.phone) {
                    <span class="who__tel">{{ person.phone }}</span>
                  }
                </li>
              }
            </ol>
          } @else {
            <p class="oncall__note muted">No support contacts recorded yet.</p>
          }
        </div>
        @if (problems().length > 0) {
          <div class="oncall__sec">
            <span class="label">{{ problems().length === 1 ? 'Top problem' : 'Top problems' }}</span>
            <ul class="topkb">
              @for (entry of problems(); track entry.id) {
                <li>
                  <span class="kbtag" aria-hidden="true"><span>KB</span><span>{{ entry.displayNumber.replace('KB-', '') }}</span></span>
                  <a [routerLink]="[]" [fragment]="anchor(entry)"><span class="sr-only">{{ entry.displayNumber }} </span>{{ entry.title }}</a>
                </li>
              }
            </ul>
          </div>
        }
        <div class="oncall__sec">
          <span class="label">Watch</span>
          @if (record().isArchived) {
            <p class="oncall__note muted">Archived records are left out of expiry reminders.</p>
          }
          @for (item of watch(); track $index) {
            <p class="oncall__note">
              <span class="stag" [class.stag--crit]="item.critical" [class.stag--warn]="!item.critical"><span>{{ item.kind }}</span><span>{{ item.days }}</span></span>{{ ' ' }}<span class="mono">{{ item.name }}</span> {{ item.when }}{{ item.on ? ' (' + item.on + ')' : '' }}.
            </p>
          } @empty {
            @if (!record().isArchived) {
              <p class="oncall__note muted">Nothing expires within {{ watchDays }} days.</p>
            }
          }
        </div>
      </div>
    </aside>
  `,
  styles: `:host { display: contents; }`,
})
export class OnCall {
  private readonly now = inject(CLOCK);

  readonly record = input.required<RecordResponse>();

  /** For a component: its system, whose contacts apply when the component has none. */
  readonly system = input<RecordResponse | undefined>();

  /** The record's knowledge entries (its components' included), newest first. */
  readonly entries = input.required<readonly KnowledgeEntry[]>();

  protected readonly watchDays = WATCH_DAYS;

  protected readonly heading = computed(() => {
    const r = this.record();
    const classCode = r.kind === 'system' ? r.classCode : this.system()?.classCode;
    return classCode ? `${r.name} · Class ${classCode}` : r.name;
  });

  /** The first server in Production with a web address. */
  protected readonly production = computed(() => {
    for (const server of asArray(this.record().values['environments'])) {
      const link = safeLink(member(server, 'url'));
      if (member(server, 'environment')?.toLowerCase() === 'production' && link?.external) {
        return { href: link.href, text: member(server, 'url')! };
      }
    }

    return null;
  });

  protected readonly contacts = computed(() => {
    const own = people(this.record().values['supportContacts']);
    const system = this.system();
    if (own.length > 0 || this.record().kind === 'system' || !system) {
      return { people: own, from: null };
    }

    return { people: people(system.values['supportContacts']), from: system.name };
  });

  protected readonly problems = computed(() => this.entries().slice(0, TOP_PROBLEMS));

  /** Nothing on an archived record is watched any more (as its plate and banner say). */
  protected readonly watch = computed(() =>
    this.record()
      .expiring.filter((item) => item.kind !== 'date' && !this.record().isArchived)
      .map((item) => ({ item, days: daysFrom(this.now(), item.expiresOn) }))
      .filter(({ days }) => days <= WATCH_DAYS)
      .map(({ item, days }) => ({
        kind: item.kind === 'certificate' ? 'Cert' : 'Secret',
        days: days < 0 ? 'expired' : `${days} d`,
        critical: severityOf(days) === 'crit',
        name: item.name,
        when: `${days < 0 ? 'expired' : 'expires'} ${formatShortDay(item.expiresOn)}`,
        on: item.recordId === this.record().id ? null : item.recordName,
      })),
  );

  protected anchor(entry: KnowledgeEntry): string {
    return entryAnchor(entry);
  }
}

function people(value: unknown) {
  return asArray(value)
    .filter((contact) => member(contact, 'name') !== null)
    .map((contact) => ({ name: member(contact, 'name')!, role: member(contact, 'role'), phone: member(contact, 'phone'), tel: telHref(member(contact, 'phone')) }));
}
```

In `client/src/app/records/record-page.html`, replace:

```html
        }
      </div>
    </div>
  </section>
```

with:

```html
        }
      </div>

      <app-on-call [record]="r" [system]="parentSystem()" [entries]="entryList()" />
    </div>
  </section>
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { isNotFound, loadFailure } from '../shared/problems';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
import { AttachmentsList, ComponentsTable, LinksList } from './record-panels';
import { RecordPlate } from './record-plate';
```

with:

```ts
import { isNotFound, loadFailure } from '../shared/problems';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
import { OnCall } from './on-call';
import { AttachmentsList, ComponentsTable, LinksList } from './record-panels';
import { RecordPlate } from './record-plate';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
@Component({
  selector: 'app-record-page',
  imports: [AttachmentsList, ComponentsTable, Icon, KnowledgeEntries, LinksList, RecordPlate, RecordSection, RouterLink],
  providers: [{ provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
```

with:

```ts
@Component({
  selector: 'app-record-page',
  imports: [AttachmentsList, ComponentsTable, Icon, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, RouterLink],
  providers: [{ provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
```

Expected:

```text
      Tests  273 passed (273)
All files pass linting.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/records/on-call.spec.ts \
  client/src/app/records/on-call.ts \
  client/src/app/records/record-page.html \
  client/src/app/records/record-page.ts
git commit -m "feat(client): the on-call panel

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: Revealing a secret value

Editors and Administrators get "Reveal value" on a stored secret (Decision 6): `SecretsService.reveal` posts to the API, which audits the reveal; the value shows with Copy value, Hide now and 30 ticks counting down to a deadline 30 seconds after the reveal (so sleep or throttled timers can't stretch it), then hides. Any hide (navigation, sign-out, the page hidden or left, a different secret in the same place, the component going away) also drops a reveal still on its way. Readers keep "Value stored". The API decides every request: a refused reveal says why.

**Files:**
- Create: `client/src/app/fields/secrets.service.ts`
- Modify: `client/src/app/fields/secret-value.ts`
- Test: `client/src/app/fields/secret-value.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/fields/secret-value.spec.ts`:

```ts
import { HttpErrorResponse } from '@angular/common/http';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { Router, provideRouter } from '@angular/router';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { RecordContext } from './record-context';
import { REVEAL_SECONDS, SecretValue } from './secret-value';
import { SecretsService } from './secrets.service';

const editor: MeResponse = { id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] };
const reader: MeResponse = { id: 'u-2', userName: 'pr', displayName: 'Priya Raman', roles: ['Reader'] };

describe('SecretValue', () => {
  const user = signal<MeResponse | null>(editor);
  const reveal = vi.fn();
  const show = vi.fn();
  const writeText = vi.fn();

  beforeEach(() => {
    vi.useFakeTimers();
    user.set(editor);
    reveal.mockReset().mockResolvedValue('not-a-real-password (VITALS sample data)');
    show.mockClear();
    writeText.mockReset().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', children: [] }]),
        { provide: AuthService, useValue: { user } },
        { provide: SecretsService, useValue: { reveal } },
        { provide: ToastService, useValue: { show } },
        { provide: RecordContext, useValue: { recordId: signal('feed-1'), attachments: signal([]) } },
      ],
    });
  });

  afterEach(() => vi.useRealTimers());

  function render(hasStoredValue = true): ComponentFixture<SecretValue> {
    const fixture = TestBed.createComponent(SecretValue);
    fixture.componentRef.setInput('fieldKey', 'secrets');
    fixture.componentRef.setInput('valueId', 'a1');
    fixture.componentRef.setInput('name', 'svc_harbor_sftp');
    fixture.componentRef.setInput('hasStoredValue', hasStoredValue);
    fixture.detectChanges();
    return fixture;
  }

  const page = (fixture: ComponentFixture<SecretValue>) => fixture.nativeElement as HTMLElement;

  /** Presses Reveal and lets the API's answer arrive. */
  async function revealIn(fixture: ComponentFixture<SecretValue>): Promise<void> {
    page(fixture).querySelector<HTMLButtonElement>('.reveal')!.click();
    await vi.advanceTimersByTimeAsync(0);
    fixture.detectChanges();
  }

  it('tells readers a value is stored, without a way to reveal it', () => {
    user.set(reader);
    const fixture = render();

    expect(words(page(fixture))).toBe('Value stored Editors and administrators can reveal it.');
    expect(page(fixture).querySelector('button')).toBeNull();
  });

  it('says when no value is stored', () => {
    expect(words(page(render(false)))).toBe('No value stored in VITALS.');
  });

  it('reveals the value for an editor, with copy, hide and a 30-second countdown', async () => {
    const fixture = render();
    expect(page(fixture).querySelector('.secret__val')?.textContent).toBe('••••••••••••••••');
    expect(words(page(fixture).querySelector('.reveal'))).toBe('Reveal value of svc_harbor_sftp');

    await revealIn(fixture);

    expect(reveal).toHaveBeenCalledWith('feed-1', 'secrets', 'a1');
    expect(page(fixture).querySelector('.secret__val')?.textContent).toBe('not-a-real-password (VITALS sample data)');
    expect(page(fixture).querySelector('.secret')?.classList.contains('is-open')).toBe(true);
    expect(page(fixture).querySelector('.timer__txt')?.textContent).toBe(`Hides in ${REVEAL_SECONDS} s`);
    expect(page(fixture).querySelectorAll('.ticks i:not(.off)')).toHaveLength(REVEAL_SECONDS);
    expect(page(fixture).querySelector('.logged span')?.textContent).toMatch(/^This reveal was logged for Marcus Lee at \d{1,2}:\d{2} [AP]M\.$/);
    expect(page(fixture).querySelector('[aria-live]')?.textContent).toBe('Value shown. It hides in 30 seconds.');
    expect(page(fixture).querySelector('.reveal')).toBeNull();
  });

  it('hides the value after 30 seconds, and says so', async () => {
    const fixture = render();
    await revealIn(fixture);

    vi.advanceTimersByTime((REVEAL_SECONDS - 1) * 1000);
    fixture.detectChanges();
    expect(page(fixture).querySelector('.timer__txt')?.textContent).toBe('Hides in 1 s');
    expect(page(fixture).querySelectorAll('.ticks i:not(.off)')).toHaveLength(1);

    vi.advanceTimersByTime(1000);
    fixture.detectChanges();
    expect(page(fixture).querySelector('.secret__val')?.textContent).toBe('••••••••••••••••');
    expect(page(fixture).textContent).not.toContain('not-a-real-password');
    expect(page(fixture).querySelector('[aria-live]')?.textContent).toBe('Value hidden.');
    expect(page(fixture).querySelector('.timer')).toBeNull();
  });

  it('hides the value at once on Hide now', async () => {
    const fixture = render();
    await revealIn(fixture);

    page(fixture).querySelector<HTMLButtonElement>('.hide')!.click();
    fixture.detectChanges();

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
  });

  it('copies the value and says so, without putting it in the toast', async () => {
    const fixture = render();
    await revealIn(fixture);

    page(fixture).querySelector<HTMLButtonElement>('.copy-value')!.click();
    await vi.advanceTimersByTimeAsync(0);

    expect(writeText).toHaveBeenCalledWith('not-a-real-password (VITALS sample data)');
    expect(show).toHaveBeenCalledWith('Value copied. Paste it where you need it.');
  });

  it('forgets the value when the page navigates', async () => {
    const fixture = render();
    await revealIn(fixture);

    void TestBed.inject(Router).navigateByUrl('/components/other');
    await vi.advanceTimersByTimeAsync(0);
    fixture.detectChanges();

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
  });

  it('forgets the value when the user signs out', async () => {
    const fixture = render();
    await revealIn(fixture);

    user.set(null);
    TestBed.tick();
    fixture.detectChanges();

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
  });

  it('forgets the value when the browser leaves the page, and when the component goes away', async () => {
    const fixture = render();
    await revealIn(fixture);

    window.dispatchEvent(new Event('pagehide'));
    fixture.detectChanges();
    expect(page(fixture).textContent).not.toContain('not-a-real-password');

    await revealIn(fixture);
    const hide = vi.spyOn(fixture.componentInstance, 'hide');
    fixture.destroy();
    expect(hide).toHaveBeenCalledWith(false);
  });

  it('drops a value that arrives after the page moved on', async () => {
    let answer!: (value: string) => void;
    reveal.mockReturnValue(new Promise<string>((resolve) => (answer = resolve)));
    const fixture = render();
    page(fixture).querySelector<HTMLButtonElement>('.reveal')!.click();

    void TestBed.inject(Router).navigateByUrl('/components/other');
    await vi.advanceTimersByTimeAsync(0);
    answer('not-a-real-password (VITALS sample data)');
    await vi.advanceTimersByTimeAsync(0);
    fixture.detectChanges();

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
    expect(page(fixture).querySelector('.timer')).toBeNull();
  });

  it('hides the value when the browser hides the page', async () => {
    const fixture = render();
    await revealIn(fixture);

    Object.defineProperty(document, 'hidden', { value: true, configurable: true });
    document.dispatchEvent(new Event('visibilitychange'));
    fixture.detectChanges();
    Object.defineProperty(document, 'hidden', { value: false, configurable: true });

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
  });

  it('starts hidden again when a different secret takes this place', async () => {
    const fixture = render();
    await revealIn(fixture);

    fixture.componentRef.setInput('valueId', 'a2');
    TestBed.tick();
    fixture.detectChanges();

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
  });

  it('counts down by the clock, so a pause in the timers doesn’t stretch it', async () => {
    const fixture = render();
    await revealIn(fixture);

    vi.setSystemTime(Date.now() + 25_000);
    vi.advanceTimersByTime(1000);
    fixture.detectChanges();

    expect(page(fixture).querySelector('.timer__txt')?.textContent).toBe('Hides in 4 s');
  });

  it('says why a reveal was refused, and shows nothing', async () => {
    reveal.mockRejectedValue(new HttpErrorResponse({ status: 403 }));
    const fixture = render();

    await revealIn(fixture);

    expect(page(fixture).querySelector('[role="alert"]')?.textContent).toBe('Your role can’t reveal secret values. Ask a VITALS administrator if you need to.');
    expect(page(fixture).querySelector('.secret__val')?.textContent).toBe('••••••••••••••••');
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/fields/secret-value.spec.ts 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./secrets.service"
```

- [ ] **Step 3: Implement**

Replace the whole of `client/src/app/fields/secret-value.ts` with:

```ts
import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationStart, Router } from '@angular/router';
import { filter } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { formatTime } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { RecordContext } from './record-context';
import { SecretsService } from './secrets.service';

/** How long a revealed value stays on screen. */
export const REVEAL_SECONDS = 30;

const MASK = '••••••••••••••••';

/**
 * A secret's value (sub-project 2 spec 3 and 6). VITALS never sends a stored value with the record; the page only
 * knows whether one is stored. Readers see "Value stored". Editors and Administrators can reveal it: the API records
 * the reveal, and the value shows with a copy button and a 30-second countdown, then hides. It lives only in this
 * component's signal: it is cleared when the countdown ends, on "Hide now", when the page navigates, when the user
 * signs out, when the browser hides or leaves the page, when the secret shown here changes and when this component goes
 * away, and it is never logged, stored or put in an address. A reveal answered after any of these is dropped. The
 * countdown runs on the clock, not on the timer's ticks, so a sleeping laptop doesn't stretch it.
 */
@Component({
  selector: 'app-secret-value',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (!hasStoredValue()) {
      <span class="muted">No value stored in VITALS.</span>
    } @else if (canReveal()) {
      <div class="secret" [class.is-open]="value() !== null">
        <span class="secret__val">{{ value() ?? mask }}</span>
        @if (value() === null) {
          <button class="btn btn--sm reveal" type="button" [attr.aria-disabled]="revealing()" (click)="reveal()">
            <app-icon name="eye" size="xs" />{{ revealing() ? 'Revealing…' : 'Reveal value' }}<span class="sr-only"> of {{ name() }}</span>
          </button>
        } @else {
          <button class="btn btn--sm copy-value" type="button" (click)="copy()"><app-icon name="copy" size="xs" />Copy value</button>
          <button class="btn btn--sm btn--quiet hide" type="button" (click)="hide(true)"><app-icon name="eyeoff" size="xs" />Hide now</button>
        }
      </div>
      @if (value() !== null) {
        <div class="timer">
          <span class="ticks" aria-hidden="true">
            @for (tick of ticks; track tick) {
              <i [class.off]="tick >= secondsLeft()"></i>
            }
          </span>
          <span class="timer__txt">Hides in {{ secondsLeft() }} s</span>
        </div>
      }
      @if (problem(); as problem) {
        <p class="logged secret__err" role="alert"><app-icon name="alert" size="xs" />{{ problem }}</p>
      }
      <p class="logged"><app-icon name="lock" size="xs" /><span>{{ note() }}</span></p>
      <p class="sr-only" aria-live="polite">{{ announcement() }}</p>
    } @else {
      <span class="stag stag--quiet"><span><app-icon name="lock" size="xs" />Value stored</span></span>
      <p class="logged">Editors and administrators can reveal it.</p>
    }
  `,
  styles: `.secret__err { color: var(--c-red); }`,
})
export class SecretValue {
  private readonly auth = inject(AuthService);
  private readonly secrets = inject(SecretsService);
  private readonly context = inject(RecordContext, { optional: true });
  private readonly toasts = inject(ToastService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  /** The secret field's key and the secret's own id: the address of its stored value. */
  readonly fieldKey = input.required<string>();
  readonly valueId = input.required<string>();
  readonly name = input.required<string>();
  readonly hasStoredValue = input(false);

  protected readonly mask = MASK;
  protected readonly ticks = Array.from({ length: REVEAL_SECONDS }, (_, i) => i);

  protected readonly value = signal<string | null>(null);
  protected readonly secondsLeft = signal(0);
  protected readonly revealing = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly announcement = signal('');
  private readonly revealedAt = signal<Date | null>(null);
  private timer: ReturnType<typeof setInterval> | undefined;
  private expiresAt = 0;

  /** Moves on at every hide, so a reveal still on its way when the value had to go is dropped when it arrives. */
  private epoch = 0;

  /** Editors and Administrators may reveal, on a record page (the API decides each request). */
  protected readonly canReveal = computed(() => {
    const roles = this.auth.user()?.roles ?? [];
    return this.context !== null && (roles.includes('Editor') || roles.includes('Administrator'));
  });

  protected readonly note = computed(() => {
    const at = this.revealedAt();
    return this.value() !== null && at
      ? `This reveal was logged for ${this.auth.user()?.displayName ?? 'you'} at ${formatTime(at)}.`
      : 'Stored encrypted. Every reveal is logged with your name.';
  });

  constructor() {
    const destroyRef = inject(DestroyRef);
    destroyRef.onDestroy(() => this.hide(false));

    inject(Router)
      .events.pipe(
        filter((event) => event instanceof NavigationStart),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe(() => this.hide(false));

    // Signing out (or the session ending) clears it at once.
    effect(() => {
      if (this.auth.user() === null) {
        untracked(() => this.hide(false));
      }
    });

    // Another secret in this place (the list changed) starts hidden.
    effect(() => {
      this.fieldKey();
      this.valueId();
      untracked(() => this.hide(false));
    });

    const document = inject(DOCUMENT);
    const window = document.defaultView;
    const leave = () => this.hide(false);
    const hidden = () => {
      if (document.hidden) {
        this.hide(false);
      }
    };
    window?.addEventListener('pagehide', leave);
    document.addEventListener('visibilitychange', hidden);
    destroyRef.onDestroy(() => {
      window?.removeEventListener('pagehide', leave);
      document.removeEventListener('visibilitychange', hidden);
    });
  }

  protected async reveal(): Promise<void> {
    const recordId = this.context?.recordId();
    if (this.revealing() || !recordId) {
      return;
    }

    this.revealing.set(true);
    this.problem.set(null);
    const epoch = this.epoch;
    try {
      const value = await this.secrets.reveal(recordId, this.fieldKey(), this.valueId());
      if (epoch === this.epoch) {
        this.show(value);
      }
    } catch (error) {
      this.problem.set(error instanceof HttpErrorResponse && error.status === 404 ? 'This secret is no longer in the saved record. Reload the page.' : actionFailure(error, 'reveal secret values'));
    } finally {
      this.revealing.set(false);
    }
  }

  /**
   * Hides the value and forgets it. `announce` says so to screen readers and, when focus was on the value's buttons,
   * puts it back on Reveal.
   */
  hide(announce: boolean): void {
    this.epoch++;
    clearInterval(this.timer);
    this.timer = undefined;
    if (this.value() === null) {
      return;
    }

    this.value.set(null);
    this.revealedAt.set(null);
    this.secondsLeft.set(0);
    if (announce) {
      this.announcement.set('Value hidden.');
      if (this.host.nativeElement.contains(this.host.nativeElement.ownerDocument.activeElement)) {
        this.focus('.reveal');
      }
    }
  }

  protected async copy(): Promise<void> {
    const value = this.value();
    if (value === null) {
      return;
    }

    try {
      await navigator.clipboard.writeText(value);
      this.toasts.show('Value copied. Paste it where you need it.');
    } catch {
      this.toasts.show('Couldn’t copy. Select the value and copy it instead.');
    }
  }

  private show(value: string): void {
    this.value.set(value);
    this.revealedAt.set(new Date());
    this.secondsLeft.set(REVEAL_SECONDS);
    this.expiresAt = Date.now() + REVEAL_SECONDS * 1000;
    this.announcement.set(`Value shown. It hides in ${REVEAL_SECONDS} seconds.`);
    clearInterval(this.timer);
    this.timer = setInterval(() => {
      const left = Math.max(0, Math.ceil((this.expiresAt - Date.now()) / 1000));
      this.secondsLeft.set(left);
      if (left <= 0) {
        this.hide(true);
      }
    }, 1000);
    this.focus('.copy-value');
  }

  private focus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
```

Create `client/src/app/fields/secrets.service.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type RevealedSecret } from '../api/types';

/** Reading a stored secret value. Every reveal is audited by the API; the answer is never cached. */
@Injectable({ providedIn: 'root' })
export class SecretsService {
  private readonly http = inject(HttpClient);

  /** POST records/{id}/secrets/{fieldKey}/{valueId}/reveal: the value, for Editors and Administrators. */
  async reveal(recordId: string, fieldKey: string, valueId: string): Promise<string> {
    const path = [recordId, 'secrets', fieldKey, valueId].map(encodeURIComponent).join('/');
    const revealed = await firstValueFrom(this.http.post<RevealedSecret>(`${apiBase}/records/${path}/reveal`, null));
    return revealed.value;
  }
}
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
```

Expected:

```text
      Tests  287 passed (287)
All files pass linting.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/fields/secret-value.spec.ts \
  client/src/app/fields/secret-value.ts \
  client/src/app/fields/secrets.service.ts
git commit -m "feat(client): revealing a secret value, hidden again after 30 seconds

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: Mark reviewed

"Mark reviewed" in the record page's toolbar for Editors and Administrators on a record that isn't archived, opening the sample's dialog (Decision 7). `ReviewsService` posts the review; the page shows the new dates at once. jsdom has no modal dialogs, so `supportDialogs()` in `testing.ts` gives the specs `showModal` and `close`.

**Files:**
- Create: `client/src/app/records/review-dialog.ts`, `client/src/app/records/reviews.service.ts`
- Modify: `client/src/app/records/record-page.html`, `client/src/app/records/record-page.ts`
- Test: `client/src/app/records/record-page.spec.ts`, `client/src/app/testing.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { RouterTestingHarness } from '@angular/router/testing';
import type { Attachment, KnowledgeEntry, RecordLink, RecordResponse } from '../api/types';
import { words } from '../testing';
import { FEED_ID, HARBOR_ENTRIES, HARBOR_ID, HARBOR_LINKS, feed, harbor, recordPageProviders } from './testing';

const diagram: Attachment = {
```

with:

```ts
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { RouterTestingHarness } from '@angular/router/testing';
import { signal } from '@angular/core';
import type { Attachment, KnowledgeEntry, MeResponse, RecordLink, RecordResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { FEED_ID, HARBOR_ENTRIES, HARBOR_ID, HARBOR_LINKS, feed, harbor, recordPageProviders } from './testing';

const diagram: Attachment = {
```

In `client/src/app/records/record-page.spec.ts`, replace:

```ts
    expect(words(page.querySelector('#sec-panel-links .rel > li'))).toBe('Part of A Harbor HR The system this component belongs to. Its other components: Nightly roster sync.');
  });
});
```

with:

```ts
    expect(words(page.querySelector('#sec-panel-links .rel > li'))).toBe('Part of A Harbor HR The system this component belongs to. Its other components: Nightly roster sync.');
  });
});

describe('RecordPage: Mark reviewed', () => {
  const user = signal<MeResponse | null>({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
  const show = vi.fn();
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    supportDialogs();
    show.mockClear();
    user.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
    TestBed.configureTestingModule({ providers: [...recordPageProviders, { provide: AuthService, useValue: { user } }, { provide: ToastService, useValue: { show } }] });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  async function open(system: RecordResponse = harbor()): Promise<HTMLElement> {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(system), { interval: 1 });
    http.match((r) => r.url.startsWith(`/api/v1/records/${HARBOR_ID}/`)).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }

  const markButton = (page: HTMLElement) => [...page.querySelectorAll<HTMLButtonElement>('.toolbar .btn')].find((b) => b.textContent?.toLowerCase().includes('review'));

  it('is offered to Editors on a record that isn’t archived', async () => {
    expect(markButton(await open())?.textContent?.trim()).toBe('Mark reviewed');
  });

  it('is not offered to Readers', async () => {
    user.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', roles: ['Reader'] });
    expect(markButton(await open())).toBeUndefined();
  });

  it('is not offered on an archived record', async () => {
    expect(markButton(await open(harbor({ isArchived: true })))).toBeUndefined();
  });

  it('asks for an optional note and says when the next review will be due', async () => {
    const page = await open();

    markButton(page)!.click();
    await harness.fixture.whenStable();

    const dialog = page.querySelector('dialog')!;
    expect(dialog.hasAttribute('open')).toBe(true);
    expect(words(dialog.querySelector('.rv-facts'))).toBe('Reviewed Today, Oct 3, 2026 Next review due Jan 1, 2027');
    expect(document.activeElement).toBe(dialog.querySelector('textarea'));
  });

  it('records the review with its note, then shows the new dates in the header', async () => {
    const page = await open();
    markButton(page)!.click();
    await harness.fixture.whenStable();
    page.querySelector('textarea')!.value = '  Confirmed the schedule with Payroll. ';

    page.querySelector<HTMLButtonElement>('dialog [type="submit"]')!.click();
    const request = http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/reviews` });
    expect(request.request.body).toEqual({ note: 'Confirmed the schedule with Payroll.' });
    request.flush({
      review: { id: 'rv-1', recordId: HARBOR_ID, reviewedAt: '2026-10-03T12:00:00Z', reviewedBy: 'Marcus Lee', note: 'Confirmed the schedule with Payroll.' },
      lastReviewedAt: '2026-10-03T12:00:00Z',
      nextReviewDue: '2027-01-01',
    });
    await harness.fixture.whenStable();

    expect(page.querySelector('dialog')!.hasAttribute('open')).toBe(false);
    const cells = [...page.querySelectorAll('.plate__grid .cell')].map((cell) => words(cell));
    expect(cells).toContain('Last reviewed Oct 3, 2026 today by Marcus Lee');
    expect(cells).toContain('Next review due Jan 1, 2027 In 90 days · class A, every 90 days');
    expect(markButton(page)?.disabled).toBe(true);
    expect(markButton(page)?.textContent?.trim()).toBe('Reviewed today');
    expect(show).toHaveBeenCalledWith('Marked reviewed. Next review due Jan 1, 2027.');
    expect(document.activeElement?.id).toBe('rec-title');
  });

  it('says why a review was refused and keeps the dialog open', async () => {
    const page = await open();
    markButton(page)!.click();
    await harness.fixture.whenStable();

    page.querySelector<HTMLButtonElement>('dialog [type="submit"]')!.click();
    http.expectOne({ method: 'POST' }).flush({ title: 'This record is archived. Restore it before reviewing it.' }, { status: 409, statusText: 'Conflict' });
    await harness.fixture.whenStable();

    expect(page.querySelector('dialog [role="alert"]')?.textContent?.trim()).toBe('This record is archived. Restore it before reviewing it.');
    expect(page.querySelector('dialog')!.hasAttribute('open')).toBe(true);
  });
});
```

In `client/src/app/testing.ts`, replace:

```ts
  return parts.join(' ');
}
```

with:

```ts
  return parts.join(' ');
}

/** jsdom has no modal dialogs: these open and close one by its `open` attribute, as a browser does. */
export function supportDialogs(): void {
  const proto = HTMLDialogElement.prototype as Partial<Pick<HTMLDialogElement, 'showModal' | 'close'>> & HTMLElement;
  if (typeof proto.showModal !== 'function') {
    proto.showModal = function (this: HTMLDialogElement) {
      this.setAttribute('open', '');
    };
  }

  if (typeof proto.close !== 'function') {
    proto.close = function (this: HTMLDialogElement) {
      if (this.hasAttribute('open')) {
        this.removeAttribute('open');
        this.dispatchEvent(new Event('close'));
      }
    };
  }
}
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/record-page.spec.ts 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
⎯⎯⎯⎯⎯⎯⎯ Failed Tests 4 ⎯⎯⎯⎯⎯⎯⎯
```

Of the six new tests, the two that say the button is not offered already pass; the four that use it fail until Step 3.

- [ ] **Step 3: Implement**

In `client/src/app/records/record-page.html`, replace:

```html
        <app-icon name="chev" size="xs" /><span aria-current="page">{{ r.name }}</span>
      </nav>
      <div class="actions"></div>
    </div>

    @if (r.isArchived) {
```

with:

```html
        <app-icon name="chev" size="xs" /><span aria-current="page">{{ r.name }}</span>
      </nav>
      <div class="actions">
        @if (canEdit() && !r.isArchived) {
          <button class="btn" type="button" [disabled]="reviewedToday()" (click)="reviewDialog.open()">
            <app-icon name="check" /><span>{{ reviewedToday() ? 'Reviewed today' : 'Mark reviewed' }}</span>
          </button>
        }
      </div>
    </div>
    <app-review-dialog #reviewDialog [recordId]="r.id" [name]="r.name" [cycleDays]="cycleDays()" (reviewed)="reviewed($event)" />

    @if (r.isArchived) {
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { DOCUMENT } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, afterRenderEffect, computed, effect, forwardRef, inject, input, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, NavigationSkipped, Router, RouterLink } from '@angular/router';
import { filter } from 'rxjs';
import { apiBase, type Attachment, type KnowledgeEntry, type RecordLink, type RecordResponse } from '../api/types';
import { RecordContext } from '../fields/record-context';
import { Icon } from '../shared/icon';
import { isNotFound, loadFailure } from '../shared/problems';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
import { OnCall } from './on-call';
```

with:

```ts
import { DOCUMENT } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, afterRenderEffect, computed, effect, forwardRef, inject, input, linkedSignal, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, NavigationSkipped, Router, RouterLink } from '@angular/router';
import { filter } from 'rxjs';
import { type AddedReview, apiBase, type Attachment, type KnowledgeEntry, type RecordLink, type RecordResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { RecordContext } from '../fields/record-context';
import { formatDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { isNotFound, loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
import { OnCall } from './on-call';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
import { readingLayout } from './record-layout';
import { RecordSection } from './record-section';

export type RecordKind = 'system' | 'component';
```

with:

```ts
import { readingLayout } from './record-layout';
import { RecordSection } from './record-section';
import { ReviewDialog } from './review-dialog';

export type RecordKind = 'system' | 'component';
```

In `client/src/app/records/record-page.ts`, replace:

```ts
@Component({
  selector: 'app-record-page',
  imports: [AttachmentsList, ComponentsTable, Icon, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, RouterLink],
  providers: [{ provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
```

with:

```ts
@Component({
  selector: 'app-record-page',
  imports: [AttachmentsList, ComponentsTable, Icon, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, ReviewDialog, RouterLink],
  providers: [{ provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
```

In `client/src/app/records/record-page.ts`, replace:

```ts
  private readonly fragment = toSignal(inject(ActivatedRoute).fragment);
  private readonly knowledge = viewChild(KnowledgeEntries);

  /** From the route: the record's id, and whether it is a system or a component. */
```

with:

```ts
  private readonly fragment = toSignal(inject(ActivatedRoute).fragment);
  private readonly knowledge = viewChild(KnowledgeEntries);
  private readonly auth = inject(AuthService);
  private readonly lookups = inject(LookupsService);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);

  /** From the route: the record's id, and whether it is a system or a component. */
```

In `client/src/app/records/record-page.ts`, replace:

```ts
    return items;
  });

  /** The outline entry of the section in view. */
```

with:

```ts
    return items;
  });

  /** Editors and Administrators may mark a record reviewed (the API decides each request). */
  protected readonly canEdit = computed(() => {
    const roles = this.auth.user()?.roles ?? [];
    return roles.includes('Editor') || roles.includes('Administrator');
  });

  /** The review cycle that applies: the class's (a component's system's class). */
  protected readonly cycleDays = computed(() => {
    const record = this.loaded();
    const classCode = record?.kind === 'system' ? record.classCode : this.parentSystem()?.classCode;
    return this.lookups.find('SystemClass', classCode)?.reviewCycleDays ?? null;
  });

  /** Set once this page's record has been marked reviewed; another record starts afresh. */
  protected readonly reviewedToday = linkedSignal({ source: () => this.id(), computation: () => false });

  /** The outline entry of the section in view. */
```

In `client/src/app/records/record-page.ts`, replace:

```ts
  }

  /** The number of the next section after the template's: "07". */
  protected number(offset: number): string {
```

with:

```ts
  }

  /** A review was recorded: the plate shows the new dates at once, and focus returns to the record's name. */
  protected reviewed(added: AddedReview): void {
    this.record.update((record) =>
      record ? { ...record, lastReviewedAt: added.lastReviewedAt, lastReviewedBy: added.review.reviewedBy, nextReviewDue: added.nextReviewDue } : record,
    );
    this.reviewedToday.set(true);
    this.toasts.show(`Marked reviewed. Next review due ${formatDay(added.nextReviewDue)}.`);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#rec-title')?.focus(), { injector: this.injector });
  }

  /** The number of the next section after the template's: "07". */
  protected number(offset: number): string {
```

Create `client/src/app/records/review-dialog.ts`:

```ts
import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { AddedReview } from '../api/types';
import { CLOCK, formatDay, isoDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure } from '../shared/problems';
import { MAX_NOTE_LENGTH, ReviewsService } from './reviews.service';

/**
 * "Mark reviewed" (the 2a component sample's dialog): the person confirms the record is still accurate, with an
 * optional note. It says when the next review will be due, records the review, and hands the new dates to the page.
 * Escape, Close and Cancel close it without recording anything.
 */
@Component({
  selector: 'app-review-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="rv-title" (close)="closed()">
      <form (submit)="submit($event)">
        <div class="modal__head">
          <h2 id="rv-title">Mark reviewed</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p>You confirm that <strong>{{ name() }}</strong> is still accurate.</p>
          <dl class="rv-facts">
            <div><dt class="label">Reviewed</dt><dd>Today, {{ today() }}</dd></div>
            <div><dt class="label">Next review due</dt><dd>{{ nextDue() }}</dd></div>
          </dl>
          @if (problem(); as problem) {
            <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
          }
          <div class="fld">
            <label class="flabel" for="rv-note">Note<small>Optional</small></label>
            <textarea class="textarea" id="rv-note" #noteInput [maxLength]="maxNote" placeholder="What did you check? For example: confirmed the schedule with Payroll." aria-describedby="rv-help"></textarea>
            <p class="help" id="rv-help">Saved with the review in this record’s history.</p>
          </div>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving()"><app-icon name="check" />{{ saving() ? 'Saving…' : 'Mark reviewed' }}</button>
        </div>
      </form>
    </dialog>
  `,
})
export class ReviewDialog {
  private readonly reviews = inject(ReviewsService);
  private readonly now = inject(CLOCK);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly noteInput = viewChild.required<ElementRef<HTMLTextAreaElement>>('noteInput');

  readonly recordId = input.required<string>();
  readonly name = input.required<string>();

  /** The record's review cycle in days (its class's, or for a component its system's), when known. */
  readonly cycleDays = input<number | null>(null);

  /** The review was recorded: the record's new review dates. */
  readonly reviewed = output<AddedReview>();

  protected readonly maxNote = MAX_NOTE_LENGTH;
  protected readonly saving = signal(false);
  protected readonly problem = signal<string | null>(null);

  protected readonly today = computed(() => formatDay(isoDay(this.now())));

  protected readonly nextDue = computed(() => {
    const days = this.cycleDays();
    if (!days) {
      return 'Set by the record’s review cycle';
    }

    const due = new Date(this.now());
    due.setUTCDate(due.getUTCDate() + days);
    return formatDay(isoDay(due));
  });

  open(): void {
    this.problem.set(null);
    this.noteInput().nativeElement.value = '';
    this.dialog().nativeElement.showModal();
    this.noteInput().nativeElement.focus();
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.problem.set(null);
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) {
      return;
    }

    this.saving.set(true);
    this.problem.set(null);
    try {
      const added = await this.reviews.markReviewed(this.recordId(), this.noteInput().nativeElement.value);
      this.close();
      this.reviewed.emit(added);
    } catch (error) {
      this.problem.set(actionFailure(error, 'mark records reviewed'));
    } finally {
      this.saving.set(false);
    }
  }
}
```

Create `client/src/app/records/reviews.service.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type AddedReview, apiBase } from '../api/types';

/** The longest review note the API accepts. */
export const MAX_NOTE_LENGTH = 4000;

/** Reviews of records. A review never changes the record's stamp, so it never conflicts with someone's open edit. */
@Injectable({ providedIn: 'root' })
export class ReviewsService {
  private readonly http = inject(HttpClient);

  /** POST records/{id}/reviews ("Mark reviewed"), with an optional note: the review and the record's new review dates. */
  markReviewed(recordId: string, note: string): Promise<AddedReview> {
    const trimmed = note.trim();
    return firstValueFrom(this.http.post<AddedReview>(`${apiBase}/records/${encodeURIComponent(recordId)}/reviews`, { note: trimmed.length > 0 ? trimmed : null }));
  }
}
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
```

Expected:

```text
      Tests  293 passed (293)
All files pass linting.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/records/record-page.html \
  client/src/app/records/record-page.spec.ts \
  client/src/app/records/record-page.ts \
  client/src/app/records/review-dialog.ts \
  client/src/app/records/reviews.service.ts \
  client/src/app/testing.ts
git commit -m "feat(client): Mark reviewed, with an optional note

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: The Knowledge list and `/knowledge/:id`

The approved `knowledge-list.html` on `GET knowledge-entries`: an index of KB tags, newest first, with the reading line that says how the filter was read (`knowledgeNumber` reads numbers as the API does), "no entries yet", "no matches" and failure states, and a remembered page size. Rows link to the entry on its record's page; `/knowledge/:id` does the same for an entry's shared address (Decision 8).

**Files:**
- Create: `client/src/app/knowledge/knowledge-entry-link.ts`, `client/src/app/knowledge/knowledge-list.html`, `client/src/app/knowledge/knowledge-list.ts`, `client/src/app/knowledge/knowledge-number.ts`
- Modify: `client/src/app/app.routes.ts`, `client/src/styles/register.css`
- Test: `client/src/app/knowledge/knowledge-entry-link.spec.ts`, `client/src/app/knowledge/knowledge-list.spec.ts`, `client/src/app/knowledge/knowledge-number.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/knowledge/knowledge-entry-link.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { entry } from '../records/testing';
import { KnowledgeEntryLink } from './knowledge-entry-link';

@Component({ template: '<h1>Record</h1>' })
class RecordStub {}

describe('KnowledgeEntryLink', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(
          [
            { path: 'knowledge/:id', component: KnowledgeEntryLink },
            { path: 'systems/:id', component: RecordStub },
            { path: 'components/:id', component: RecordStub },
          ],
          withComponentInputBinding(),
        ),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  it('opens the entry on its record’s page, in place of its own address', async () => {
    void harness.navigateByUrl('/knowledge/kb-id-31');
    await vi.waitFor(() => http.expectOne('/api/v1/knowledge-entries/kb-id-31').flush(entry(31, 'Payroll export fails', 'feed', 'Payroll export feed')), { interval: 1 });
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/components/feed#kb-0031');
  });

  it('opens an entry on a system on the system’s page', async () => {
    void harness.navigateByUrl('/knowledge/kb-id-19');
    await vi.waitFor(() => http.expectOne('/api/v1/knowledge-entries/kb-id-19').flush(entry(19, 'Benefits page loads blank')), { interval: 1 });
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toMatch(/^\/systems\/[^#]+#kb-0019$/);
  });

  it('says when the entry doesn’t exist', async () => {
    void harness.navigateByUrl('/knowledge/kb-gone');
    await vi.waitFor(() => http.expectOne('/api/v1/knowledge-entries/kb-gone').flush({ title: 'This knowledge entry does not exist.' }, { status: 404, statusText: 'Not Found' }), { interval: 1 });
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('This knowledge entry doesn’t exist or was deleted');
    expect(page.querySelector('a.btn')?.getAttribute('href')).toBe('/knowledge');
  });
});
```

Create `client/src/app/knowledge/knowledge-list.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import type { KnowledgeListItem } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { FILTER_DELAY_MS } from '../shared/debounced';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { KnowledgeList } from './knowledge-list';

function item(number: number, title: string, overrides: Partial<KnowledgeListItem> = {}): KnowledgeListItem {
  return {
    id: `kb-${number}`,
    number,
    displayNumber: `KB-${String(number).padStart(4, '0')}`,
    title,
    tags: [],
    recordId: 'harbor',
    recordName: 'Harbor HR',
    recordKind: 'system',
    systemName: null,
    createdAt: '2026-04-08T15:00:00Z',
    ...overrides,
  };
}

const kb31 = item(31, 'Payroll export fails with SFTP timeout', { recordId: 'feed', recordName: 'Payroll export feed', recordKind: 'component', systemName: 'Harbor HR', tags: ['sftp', 'firewall'], createdAt: '2026-09-12T15:00:00Z' });
const kb35 = item(35, 'Permit fee receipts after KB 31 are not emailed', { recordId: 'permits', recordName: 'Permit Portal', createdAt: '2026-09-18T15:00:00Z' });
const kb19 = item(19, 'Benefits page loads blank in Edge');

describe('KnowledgeList', () => {
  let http: HttpTestingController;
  const setPageSize = vi.fn();
  const show = vi.fn();

  function render(q: string | null = null) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(q ? { q } : {}) } } },
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: PreferencesService, useValue: { pageSize: () => 25, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(KnowledgeList);
    TestBed.tick();
    return fixture;
  }

  afterEach(() => http.verify());

  function listRequest(): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/knowledge-entries' && r.params.get('pageSize') !== '1');
  }

  async function answer(fixture: ReturnType<typeof render>, items: KnowledgeListItem[], all = 14): Promise<HTMLElement> {
    http.expectOne((r) => r.url === '/api/v1/knowledge-entries' && r.params.get('pageSize') === '1').flush({ items: [], total: all, page: 1, pageSize: 1 });
    listRequest().flush({ items, total: items.length, page: 1, pageSize: 25 });
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  async function type(fixture: ReturnType<typeof render>, text: string): Promise<void> {
    const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#f-q')!;
    input.value = text;
    input.dispatchEvent(new Event('input'));
    await new Promise((resolve) => setTimeout(resolve, FILTER_DELAY_MS + 30));
    TestBed.tick();
  }

  it('lists every entry newest first, with its number, tags, record and date', async () => {
    const fixture = render();
    const page = await answer(fixture, [kb35, kb31, kb19]);
    const rows = page.querySelectorAll('tr.krow');

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('Knowledge');
    expect([...page.querySelectorAll('.reg__strip span')].map((s) => s.textContent?.trim())).toEqual(['VITALS · Knowledge index', 'Every entry on every record', '14 entries · newest first']);
    expect(words(page.querySelector('[role="status"]'))).toBe('3 entries across all systems, newest first.');
    expect(words(rows[1]!.querySelector('.kbtag'))).toBe('KB 0031');
    expect(words(rows[1]!.querySelector('a'))).toBe('KB-0031 Payroll export fails with SFTP timeout');
    expect(rows[1]!.querySelector('a')?.getAttribute('href')).toBe('/components/feed#kb-0031');
    expect(words(rows[1]!.querySelector('.krow__tags'))).toBe('sftp firewall');
    expect(words(rows[1]!.querySelector('.where'))).toBe('Harbor HR › , component Payroll export feed');
    expect(words(rows[1]!.querySelector('.col-date'))).toBe('Sep 12, 2026 3 weeks ago');
    expect(rows[2]!.querySelector('a')?.getAttribute('href')).toBe('/systems/harbor#kb-0019');
    expect(words(rows[2]!.querySelector('.where'))).toBe('Harbor HR');
  });

  it('reads a number, says how it read it, and marks what matched', async () => {
    const fixture = render();
    await answer(fixture, [kb35, kb31, kb19]);

    await type(fixture, '31');
    const request = listRequest();
    expect(request.request.params.get('q')).toBe('31');
    request.flush({ items: [kb35, kb31], total: 2, page: 1, pageSize: 25 });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const rows = page.querySelectorAll('tr.krow');

    expect(words(page.querySelector('#reading'))).toBe('Looking for KB 0031 and titles that contain “31”.');
    expect(words(page.querySelector('[role="status"]'))).toBe('2 of 14 entries match.');
    expect(rows[0]!.querySelector('.krow__title mark')?.textContent).toBe('31');
    expect(rows[1]!.querySelector('.kbtag mark')?.textContent).toBe('0031');
    expect(rows[1]!.querySelector('.krow__title mark')).toBeNull();
  });

  it('reads words as part of a title', async () => {
    const fixture = render('payroll');
    await answer(fixture, [kb31]);

    expect(words((fixture.nativeElement as HTMLElement).querySelector('#reading'))).toBe('Looking for titles that contain “payroll”.');
    expect((fixture.nativeElement as HTMLElement).querySelector('.krow__title mark')?.textContent).toBe('Payroll');
  });

  it('says when nothing matches, and clears the filter', async () => {
    const fixture = render('vpn');
    const page = await answer(fixture, []);

    expect(page.querySelector('.regmsg h3')?.textContent).toBe('No entries match “vpn”');
    page.querySelector<HTMLButtonElement>('.regmsg .btn')!.click();
    await new Promise((resolve) => setTimeout(resolve, FILTER_DELAY_MS + 30));
    TestBed.tick();

    expect(listRequest().request.params.has('q')).toBe(false);
  });

  it('explains how entries are added when there are none yet', async () => {
    const fixture = render();
    const page = await answer(fixture, [], 0);

    expect(page.querySelector('.regmsg h3')?.textContent).toBe('No knowledge entries yet');
    expect(page.querySelector<HTMLElement>('form')!.hidden).toBe(true);
    expect(page.querySelector('.regmsg a')?.getAttribute('href')).toBe('/systems');
  });

  it('says what failed and tries again', async () => {
    const fixture = render();
    http.expectOne((r) => r.params.get('pageSize') === '1').flush({ items: [], total: 14, page: 1, pageSize: 1 });
    listRequest().flush(null, { status: 500, statusText: 'Error' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('[role="alert"] p')?.textContent).toBe('The server had a problem (error 500). Try again in a moment. Your filter is kept.');
    page.querySelector<HTMLButtonElement>('[role="alert"] .btn')!.click();
    TestBed.tick();

    await answer(fixture, [kb19]);
    expect(page.querySelectorAll('tr.krow')).toHaveLength(1);
  });

  it('remembers the rows per page', async () => {
    const fixture = render();
    await answer(fixture, [kb19]);
    const select = (fixture.nativeElement as HTMLElement).querySelector<HTMLSelectElement>('.rpp select')!;

    select.value = '10';
    select.dispatchEvent(new Event('change'));
    TestBed.tick();

    expect(listRequest().request.params.get('pageSize')).toBe('10');
    expect(setPageSize).toHaveBeenCalledWith('knowledge', 10);
  });
});
```

Create `client/src/app/knowledge/knowledge-number.spec.ts`:

```ts
import { knowledgeNumber, padNumber } from './knowledge-number';

describe('knowledgeNumber', () => {
  it.each(['KB-0031', 'kb-31', 'KB 31', 'kb31', '0031', '31', '  31  '])('reads %j as entry 31, as the API does', (query) => {
    expect(knowledgeNumber(query)).toBe(31);
  });

  it.each(['payroll', 'KB-', '31a', 'KB-31-2', ''])('reads %j as no number', (query) => {
    expect(knowledgeNumber(query)).toBeNull();
  });

  it('writes numbers as four digits', () => {
    expect([8, 31, 12345].map(padNumber)).toEqual(['0008', '0031', '12345']);
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/knowledge 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./knowledge-entry-link"
```

- [ ] **Step 3: Implement**

Create `client/src/app/knowledge/knowledge-number.ts`:

```ts
/**
 * The entry number a filter names, as the API reads it: "KB-0031", "kb-31", "KB 31", "0031" and "31" all name 31.
 * Anything else names no number (and only titles are searched).
 */
export function knowledgeNumber(query: string): number | null {
  const match = /^(?:kb\s*-?\s*)?0*(\d{1,15})$/i.exec(query.trim());
  return match ? Number(match[1]) : null;
}

/** "0031". */
export function padNumber(number: number): string {
  return String(number).padStart(4, '0');
}
```

Create `client/src/app/knowledge/knowledge-list.ts`:

```ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { apiBase, type KnowledgeListItem, type KnowledgeListPage } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { entryAnchor } from '../records/knowledge-entries';
import { CLOCK, ago, daysFrom, formatMoment } from '../shared/dates';
import { FILTER_DELAY_MS, debounced } from '../shared/debounced';
import { type Segment, highlight } from '../shared/highlight';
import { Icon } from '../shared/icon';
import { Pager } from '../shared/pager';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { knowledgeNumber, padNumber } from './knowledge-number';

interface Row {
  readonly entry: KnowledgeListItem;
  readonly number: string;
  readonly numberMatched: boolean;
  readonly title: Segment[];
  readonly link: readonly string[];
  readonly fragment: string;
  readonly date: string;
  readonly ago: string;
}

/**
 * The Knowledge list (/knowledge): the approved sample knowledge-list.html. Every knowledge entry on an active record,
 * newest first, as an index of KB tags, filtered by number or by part of the title, with a line that says how the
 * filter was read ("Looking for KB-0031 and titles that contain “31”"). An entry opens on its record's page.
 */
@Component({
  selector: 'app-knowledge-list',
  imports: [Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './knowledge-list.html',
})
export class KnowledgeList {
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);

  protected readonly query = signal(inject(ActivatedRoute).snapshot.queryParamMap.get('q') ?? '');
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('knowledge'));

  private readonly settledQuery = debounced(this.query, FILTER_DELAY_MS);

  /** The page asked for; back to page 1 when the filter settles on something new or the page size changes. */
  protected readonly page = linkedSignal({ source: () => [this.settledQuery(), this.pageSize()], computation: () => 1 });

  protected readonly list = httpResource<KnowledgeListPage>(() => ({
    url: `${apiBase}/knowledge-entries`,
    params: { page: this.page(), pageSize: this.pageSize(), ...(this.settledQuery().trim() ? { q: this.settledQuery().trim() } : {}) },
  }));

  /** How many entries there are in all, for the strip and "3 of 14 entries match". */
  protected readonly all = httpResource<KnowledgeListPage>(() => ({ url: `${apiBase}/knowledge-entries`, params: { pageSize: 1 } }));
  protected readonly allCount = computed(() => (this.all.hasValue() ? this.all.value().total : null));

  protected readonly shown = linkedSignal<KnowledgeListPage | undefined, KnowledgeListPage | undefined>({
    source: () => (this.list.hasValue() ? this.list.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  protected readonly number = computed(() => knowledgeNumber(this.query()));
  protected readonly padded = computed(() => (this.number() === null ? '' : padNumber(this.number()!)));
  protected readonly failure = computed(() => (this.list.error() ? loadFailure(this.list.error()) : null));

  /** No entries at all yet (not merely none that match). */
  protected readonly empty = computed(() => this.allCount() === 0);

  protected readonly rows = computed<Row[]>(() => {
    const q = this.settledQuery().trim();
    const number = knowledgeNumber(q);
    return (this.shown()?.items ?? []).map((entry) => ({
      entry,
      number: padNumber(entry.number),
      numberMatched: entry.number === number,
      title: highlight(entry.title, entry.number === number ? '' : q),
      link: [entry.recordKind === 'system' ? '/systems' : '/components', entry.recordId],
      fragment: entryAnchor(entry),
      date: formatMoment(entry.createdAt),
      ago: ago(-daysFrom(this.now(), entry.createdAt)),
    }));
  });

  protected setQuery(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  protected clear(focus: HTMLInputElement): void {
    this.query.set('');
    focus.focus();
  }

  protected setPageSize(size: number): void {
    this.pageSize.set(size);
    this.preferences.setPageSize('knowledge', size);
    this.toasts.show(`Showing up to ${size} rows. Saved as your preference.`);
  }
}
```

Create `client/src/app/knowledge/knowledge-list.html`:

```html
<section class="screen" aria-labelledby="page-title">
  <div class="page-head">
    <div>
      <p class="eyebrow">VITALS</p>
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Knowledge</h1>
      <p class="page-sub">Every problem and fix recorded in VITALS, newest first. Entries are added on the page of the system or component they belong to.</p>
    </div>
  </div>

  <section class="reg kreg" aria-labelledby="reg-title">
    <div class="reg__strip" aria-hidden="true">
      <span>VITALS · Knowledge index</span>
      <span>Every entry on every record</span>
      <span>
        @if (allCount() !== null) {
          {{ allCount() === 1 ? '1 entry' : allCount() + ' entries' }} · newest first
        }
      </span>
    </div>
    <h2 class="sr-only" id="reg-title">Knowledge entries</h2>

    <form class="reg__filters" role="search" aria-label="Filter knowledge entries" [hidden]="empty()" (submit)="$event.preventDefault()">
      <div class="fcell">
        <label class="label" for="f-q">Number or title</label>
        <div class="qbox">
          <app-icon name="search" />
          <input #q class="input input--sm" id="f-q" type="search" placeholder="KB-0031, 31 or words from the title" autocomplete="off" spellcheck="false" maxlength="100" aria-describedby="reading" [value]="query()" (input)="setQuery($event)" />
          @if (query()) {
            <button class="qbox__clear" type="button" aria-label="Clear the filter" (click)="clear(q)"><app-icon name="x" size="xs" /></button>
          }
        </div>
        <p class="reading" id="reading">
          @if (!query().trim()) {
            Numbers match exactly. Titles match any part.
          } @else if (number() !== null) {
            Looking for <span class="kbtag"><span>KB</span><span>{{ padded() }}</span></span> and titles that contain “{{ query().trim() }}”.
          } @else {
            Looking for titles that contain “{{ query().trim() }}”.
          }
        </p>
      </div>
    </form>

    <div class="reg__status" [hidden]="empty()">
      <p role="status">
        @if (failure()) {
          Nothing to show.
        } @else if (!shown()) {
          Loading entries…
        } @else if (query().trim()) {
          <strong>{{ shown()!.total }}</strong> of {{ allCount() ?? '…' }} entries match.
        } @else {
          <strong>{{ shown()!.total }}</strong> {{ shown()!.total === 1 ? 'entry' : 'entries' }} across all systems, newest first.
        }
      </p>
      @if (query().trim()) {
        <button class="linkbtn" type="button" (click)="clear(q)">Clear filter</button>
      }
    </div>

    @if (failure(); as failure) {
      <div class="regmsg">
        <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
        <div class="regmsg__body" role="alert">
          <h3>The knowledge list didn’t load</h3>
          <p>{{ failure }} Your filter is kept.</p>
          <div class="actions"><button class="btn" type="button" (click)="list.reload(); all.reload()"><app-icon name="retry" />Try again</button></div>
        </div>
      </div>
    } @else if (empty()) {
      <div class="regmsg">
        <span class="kbslot" aria-hidden="true"><span>KB</span><span>0001</span></span>
        <div class="regmsg__body">
          <h3>No knowledge entries yet</h3>
          <p>When someone fixes a problem, they record it on the system or component where it happened: the symptoms, the cause and the fix. Every entry then shows up here, newest first, and the first one is KB-0001.</p>
          <ol class="steps">
            <li>Open a system from Systems.</li>
            <li>Record the problem on its page. (Adding entries in VITALS comes in a later version.)</li>
          </ol>
          <div class="actions"><a class="btn btn--primary" routerLink="/systems"><app-icon name="systems" />Go to Systems</a></div>
        </div>
      </div>
    } @else if (shown()?.total === 0) {
      <div class="regmsg">
        <span class="kbslot" aria-hidden="true"><span>KB</span><span>????</span></span>
        <div class="regmsg__body">
          <h3>No entries match “{{ query().trim() }}”</h3>
          <p>Numbers match exactly: try <strong>KB-0031</strong> or <strong>31</strong>. Titles match any part, so a shorter word finds more.</p>
          <div class="actions"><button class="btn" type="button" (click)="clear(q)">Clear filter</button></div>
        </div>
      </div>
    } @else if (shown(); as current) {
      <table class="ktab" [attr.aria-busy]="list.isLoading()">
        <caption class="sr-only">Knowledge entries, newest first</caption>
        <colgroup><col class="c-kb" /><col /><col class="c-where" /><col class="c-date" /></colgroup>
        <thead><tr><th scope="col">Number</th><th scope="col">Problem</th><th scope="col">Where</th><th scope="col">Added</th></tr></thead>
        <tbody>
          @for (row of rows(); track row.entry.id) {
            <tr class="krow">
              <td class="krow__no">
                <span class="kbtag kbtag--lg" aria-hidden="true"><span>KB</span><span>@if (row.numberMatched) {<mark>{{ row.number }}</mark>} @else {{{ row.number }}}</span></span>
              </td>
              <th scope="row" class="krow__title">
                <a [routerLink]="row.link" [fragment]="row.fragment"><span class="sr-only">{{ row.entry.displayNumber }} </span>@for (s of row.title; track $index) {@if (s.mark) {<mark>{{ s.text }}</mark>} @else {{{ s.text }}}}</a>
                @if (row.entry.tags.length > 0) {
                  <span class="krow__tags">
                    @for (tag of row.entry.tags; track tag) {
                      <span class="tagchip">{{ tag }}</span>
                    }
                  </span>
                }
              </th>
              <td class="col-where">
                <span class="where">
                  @if (row.entry.recordKind === 'component') {
                    <app-icon name="layers" size="xs" />
                    <span><span class="where__sys">{{ row.entry.systemName }}</span><span class="where__sep" aria-hidden="true">›</span><span class="sr-only">, component </span>{{ row.entry.recordName }}</span>
                  } @else {
                    <app-icon name="systems" size="xs" />
                    <span><span class="where__sys">{{ row.entry.recordName }}</span></span>
                  }
                </span>
              </td>
              <td class="col-date"><span class="date">{{ row.date }}</span><span class="cell-sub">{{ row.ago }}</span></td>
            </tr>
          }
        </tbody>
      </table>
      <app-pager [page]="page()" [pageSize]="pageSize()" [total]="current.total" (pageChange)="page.set($event)" (pageSizeChange)="setPageSize($event)" />
    } @else {
      <table class="ktab" aria-busy="true">
        <caption class="sr-only">Knowledge entries, loading</caption>
        <tbody>
          @for (width of ['62%', '48%', '70%', '55%']; track $index) {
            <tr aria-hidden="true">
              <td class="krow__no"><span class="skel" style="width: 70%"></span></td>
              <td><span class="skel" [style.width]="width"></span><span class="skel skel--sm" style="width: 30%"></span></td>
              <td><span class="skel" style="width: 60%"></span></td>
              <td><span class="skel" style="width: 50%"></span></td>
            </tr>
          }
        </tbody>
      </table>
    }
  </section>
</section>
```

Create `client/src/app/knowledge/knowledge-entry-link.ts`:

```ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { apiBase, type KnowledgeEntry } from '../api/types';
import { entryAnchor } from '../records/knowledge-entries';
import { Icon } from '../shared/icon';
import { isNotFound, loadFailure } from '../shared/problems';

/**
 * /knowledge/:id, the address of a knowledge entry (the one to put in a ticket): it opens the entry on its record's
 * page, scrolled to it and expanded, in place of this address in the history.
 */
@Component({
  selector: 'app-knowledge-entry-link',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="screen" aria-labelledby="entry-title">
      @if (notFound()) {
        <div class="reg">
          <div class="regmsg">
            <span class="kbslot" aria-hidden="true"><span>KB</span><span>????</span></span>
            <div class="regmsg__body">
              <h1 class="page-title" id="entry-title" tabindex="-1" data-focus>This knowledge entry doesn’t exist or was deleted</h1>
              <p>Find it by number or title in the Knowledge list.</p>
              <div class="actions"><a class="btn btn--primary" routerLink="/knowledge"><app-icon name="book" />Go to Knowledge</a></div>
            </div>
          </div>
        </div>
      } @else if (failure(); as failure) {
        <div class="reg">
          <div class="regmsg">
            <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
            <div class="regmsg__body" role="alert">
              <h1 class="page-title" id="entry-title" tabindex="-1" data-focus>The knowledge entry didn’t load</h1>
              <p>{{ failure }}</p>
              <div class="actions"><button class="btn" type="button" (click)="entry.reload()"><app-icon name="retry" />Try again</button></div>
            </div>
          </div>
        </div>
      } @else {
        <h1 class="sr-only" id="entry-title" tabindex="-1" data-focus>Opening the knowledge entry</h1>
        <p class="muted" role="status">Opening the knowledge entry…</p>
      }
    </section>
  `,
})
export class KnowledgeEntryLink {
  private readonly router = inject(Router);

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly entry = httpResource<KnowledgeEntry>(() => `${apiBase}/knowledge-entries/${encodeURIComponent(this.id())}`);
  protected readonly notFound = computed(() => isNotFound(this.entry.error()));
  protected readonly failure = computed(() => (this.entry.error() && !this.notFound() ? loadFailure(this.entry.error()) : null));

  constructor() {
    effect(() => {
      if (this.entry.hasValue()) {
        const entry = this.entry.value();
        void this.router.navigate([entry.recordKind === 'system' ? '/systems' : '/components', entry.recordId], {
          fragment: entryAnchor(entry),
          replaceUrl: true,
        });
      }
    });
  }
}
```

In `client/src/styles/register.css`, replace:

```css
.rrow__name a:focus-visible { outline: none; }
.rrow__name a:focus-visible::after { outline: var(--line-2) solid var(--c-focus); outline-offset: calc(-1 * var(--line-2)); }
```

with:

```css
.rrow__name a:focus-visible { outline: none; }
.rrow__name a:focus-visible::after { outline: var(--line-2) solid var(--c-focus); outline-offset: calc(-1 * var(--line-2)); }
.krow { position: relative; }
.krow__title a::after { content: ""; position: absolute; inset: 0; }
.krow__title a:focus-visible { outline: none; }
.krow__title a:focus-visible::after { outline: var(--line-2) solid var(--c-focus); outline-offset: calc(-1 * var(--line-2)); }
```

In `client/src/app/app.routes.ts`, replace:

```ts
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component' },
      { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' }, title: 'Knowledge' },
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search' },
    ],
```

with:

```ts
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component' },
      { path: 'knowledge', loadComponent: () => import('./knowledge/knowledge-list').then((m) => m.KnowledgeList), title: 'Knowledge' },
      {
        path: 'knowledge/:id',
        loadComponent: () => import('./knowledge/knowledge-entry-link').then((m) => m.KnowledgeEntryLink),
        title: 'Knowledge entry',
      },
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search' },
    ],
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run check:api 2>&1 | tail -1)
```

Expected:

```text
      Tests  316 passed (316)
All files pass linting.
src/app/api/schema.d.ts matches the API.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/app.routes.ts \
  client/src/app/knowledge/knowledge-entry-link.spec.ts \
  client/src/app/knowledge/knowledge-entry-link.ts \
  client/src/app/knowledge/knowledge-list.html \
  client/src/app/knowledge/knowledge-list.spec.ts \
  client/src/app/knowledge/knowledge-list.ts \
  client/src/app/knowledge/knowledge-number.spec.ts \
  client/src/app/knowledge/knowledge-number.ts \
  client/src/styles/register.css
git commit -m "feat(client): the Knowledge list, and /knowledge/:id opening an entry on its record's page

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: Playwright end-to-end tests: the 2a flow

Playwright 1.63.0 and axe, pinned, with `npm run e2e` and `npm run e2e:install`. `e2e/start-vitals.mjs` runs `dotnet run` on a temporary database, attachments folder, secret key and home folder, which it removes afterwards (Decision 9); `reading.spec.ts` walks spec 2 §7's 2a flow. Results and traces go to `client/e2e-results/` (ignored by git).

**Files:**
- Create: `client/e2e/reading.spec.ts`, `client/e2e/start-vitals.mjs`, `client/e2e/support.ts`, `client/playwright.config.ts`
- Modify: `client/.gitignore`, `client/package-lock.json`, `client/package.json`

- [ ] **Step 1: Add Playwright and axe, pinned**

```bash
(cd client && { npm install --save-dev --save-exact --no-audit --no-fund @playwright/test@1.63.0 @axe-core/playwright@4.13.0 > /dev/null 2>&1 || echo "npm install failed: run it again without the redirect to see why"; } && git diff --stat package.json | tail -1)
```

This needs the npm registry. It changes `package.json` (two dev dependencies) and `package-lock.json`.

Expected:

```text
 1 file changed, 2 insertions(+)
```

In `client/package.json`, replace:

```json
    "check:api": "node scripts/api-types.mjs --check"
  },
```

with:

```json
    "check:api": "node scripts/api-types.mjs --check",
    "e2e": "playwright test",
    "e2e:install": "playwright install chromium"
  },
```

In `client/.gitignore`, replace:

```gitignore
/coverage
__screenshots__/

# System files
```

with:

```gitignore
/coverage
__screenshots__/
/e2e-results
/e2e-screenshots
/playwright-report

# System files
```

- [ ] **Step 2: The web server on data of its own**

Playwright starts this script and stops it with SIGTERM (Decision 9).

Create `client/e2e/start-vitals.mjs`:

```js
// Starts VITALS for the end-to-end tests the way a developer does, with `dotnet run` (the API and, through SpaProxy,
// the Angular dev server on http://localhost:4200), but on data of its own: a new temporary folder holds the SQLite
// database, the attachments, a secret key made for this run and the home folder (data-protection keys, user-secrets),
// so nothing touches the developer's database, user-secrets or ~/.aspnet. The development environment adds the sample
// data and the admin account. Playwright starts this script and stops it after the run; the folder is removed then.
import { spawn, execFileSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { mkdirSync, mkdtempSync, realpathSync, rmSync } from 'node:fs';
import { createServer } from 'node:net';
import { homedir, tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');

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

for (const port of [5180, 4200]) {
  if (await inUse(port)) {
    console.error(`Port ${port} is in use. Stop the other VITALS (or whatever uses it) and run the tests again.`);
    process.exit(1);
  }
}

const run = mkdtempSync(join(tmpdir(), 'vitals-e2e-'));
const home = join(run, 'home');
mkdirSync(home);
mkdirSync(join(run, 'attachments'));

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
  // What the tests rely on, whatever the developer's shell says.
  ASPNETCORE_ENVIRONMENT: 'Development',
  ASPNETCORE_URLS: 'http://localhost:5180',
  Database__Provider: 'Sqlite',
  Seed__SampleData: 'true',
  Seed__AdminPassword: 'Vitals-Admin-1',
  ConnectionStrings__Vitals: `Data Source=${join(run, 'vitals.db')}`,
  Storage__AttachmentsPath: join(run, 'attachments'),
  Secrets__ActiveKeyId: 'e2e',
  Secrets__Keys__e2e: randomBytes(32).toString('base64'),
};

// dotnet run stays in this script's process group, so Playwright's stop signal (playwright.config.ts,
// gracefulShutdown) reaches it, the API and the Angular dev server that SpaProxy starts.
const app = spawn('dotnet', ['run', '--project', join(repo, 'src', 'Vitals.Api'), '--launch-profile', 'http'], { cwd: repo, env, stdio: 'inherit' });

let stopping = false;
async function stop(code) {
  if (stopping) {
    return;
  }

  stopping = true;
  if (app.exitCode === null && app.signalCode === null) {
    const exited = new Promise((done) => app.once('exit', done));
    app.kill('SIGTERM');
    await Promise.race([exited, new Promise((done) => setTimeout(done, 10_000))]);
    app.kill('SIGKILL');
  }

  // The API and the dev server stop a moment after dotnet run; their folder goes once both ports are free (or after
  // 20 seconds), so nothing writes into it after it is removed.
  for (let i = 0; i < 40 && ((await inUse(5180)) || (await inUse(4200))); i++) {
    await new Promise((done) => setTimeout(done, 500));
  }

  rmSync(run, { recursive: true, force: true });
  process.exit(code);
}

process.on('SIGINT', () => stop(0));
process.on('SIGTERM', () => stop(0));
app.on('exit', (code) => stop(code ?? 1));
```

Create `client/playwright.config.ts`:

```ts
import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end tests (sub-project 2 spec 7): `npm run e2e`. Playwright starts VITALS with `dotnet run` on data of its own
 * (e2e/start-vitals.mjs), drives Chromium through http://localhost:4200 and stops VITALS afterwards. The tests share one
 * sample database, so they run one at a time. Install the browser once with `npm run e2e:install`.
 */
export default defineConfig({
  testDir: './e2e',
  outputDir: './e2e-results',
  fullyParallel: false,
  workers: 1,
  retries: 0,
  timeout: 90_000,
  expect: { timeout: 15_000 },
  reporter: [['list']],
  use: {
    baseURL: 'http://localhost:4200',
    trace: 'retain-on-failure',
    viewport: { width: 1440, height: 900 },
    colorScheme: 'light',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } } }],
  webServer: {
    command: 'node e2e/start-vitals.mjs',
    // The Angular dev server listens once its first build is done, on 127.0.0.1 or ::1 depending on the machine.
    port: 4200,
    reuseExistingServer: false,
    // SIGTERM lets the script stop dotnet run, the API and the dev server, and remove its temporary folder.
    gracefulShutdown: { signal: 'SIGTERM', timeout: 20_000 },
    timeout: 600_000,
    stdout: 'ignore',
    stderr: 'pipe',
  },
});
```

- [ ] **Step 3: The 2a flow**

`support.ts` holds what the tests share: signing in as the development administrator, choosing a theme (and waiting until it is saved), opening Harbor HR and the Payroll export feed, and the axe check Task 8 uses. The first test is spec 2 §7's flow; the second opens a knowledge entry by its number. They test screens already built, so they pass at once.

Create `client/e2e/support.ts`:

```ts
import AxeBuilder from '@axe-core/playwright';
import { type Page, expect } from '@playwright/test';

/** The development administrator the sample data comes with (start-vitals.mjs sets this password). */
export const ADMIN = { userName: 'admin', password: 'Vitals-Admin-1' };

/** The sample secret value (src/Vitals.Data/Seeding/SampleData.cs). */
export const SAMPLE_SECRET = 'not-a-real-password (VITALS sample data)';

export async function signIn(page: Page, returnTo = '/'): Promise<void> {
  await page.goto(`/sign-in?returnUrl=${encodeURIComponent(returnTo)}`);
  await page.getByLabel('User name').fill(ADMIN.userName);
  await page.getByLabel('Password', { exact: true }).fill(ADMIN.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).not.toHaveURL(/\/sign-in/);
}

/** Chooses a theme with the top bar's switch, and waits until the page has it and the preference is saved. */
export async function chooseTheme(page: Page, theme: 'System' | 'Light' | 'Dark'): Promise<void> {
  const group = page.getByRole('group', { name: 'Theme' });
  const pressed = (await group.getByRole('button', { name: theme }).getAttribute('aria-pressed')) === 'true';
  const saved = pressed ? Promise.resolve() : page.waitForResponse((r) => r.url().endsWith('/api/v1/me/preferences') && r.request().method() === 'PUT');
  await group.getByRole('button', { name: theme }).click();
  await saved;
  await expect(group.getByRole('button', { name: theme })).toHaveAttribute('aria-pressed', 'true');
  if (theme === 'System') {
    await expect(page.locator('html')).not.toHaveAttribute('data-theme');
  } else {
    await expect(page.locator('html')).toHaveAttribute('data-theme', theme.toLowerCase());
  }
}

/** Opens Harbor HR from the Systems list, as a person would. */
export async function openHarbor(page: Page): Promise<void> {
  await page.goto('/systems');
  await page.getByRole('link', { name: 'Harbor HR', exact: true }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Harbor HR' })).toBeVisible();
}

/** Opens the Payroll export feed from Harbor HR's components. */
export async function openPayrollFeed(page: Page): Promise<void> {
  await openHarbor(page);
  await page.locator('#sec-panel-components').getByRole('link', { name: 'Payroll export feed' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Payroll export feed' })).toBeVisible();
}

/**
 * Checks the page with axe against WCAG 2.2 A and AA (sub-project 2 spec 7), colour contrast included, once the screen
 * has settled. Reports every violation with the elements it found.
 */
export async function expectAccessible(page: Page): Promise<void> {
  await page.waitForLoadState('networkidle');
  const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']).analyze();
  expect(results.passes.length, 'axe checked nothing').toBeGreaterThan(0);
  const found = results.violations.map((v) => `${v.id} (${v.impact}): ${v.help}\n${v.nodes.map((n) => `  ${n.target.join(' ')}: ${n.failureSummary}`).join('\n')}`);
  expect(found, found.join('\n\n')).toEqual([]);
}
```

Create `client/e2e/reading.spec.ts`:

```ts
import { expect, test } from '@playwright/test';
import { SAMPLE_SECRET, chooseTheme, signIn } from './support';

/** The 2a flow of sub-project 2 spec 7, on the sample data. */
test('reading: find Harbor HR by an alias, read it, reveal a secret, mark it reviewed, and keep the theme', async ({ page }) => {
  await page.clock.install();

  // 1. Sign in; the Systems list is the start page.
  await signIn(page);
  await expect(page).toHaveURL(/\/systems$/);
  await expect(page.getByRole('heading', { level: 1, name: 'Systems' })).toBeVisible();

  // 2. Filter Systems by an alias and open Harbor HR.
  await page.getByLabel('Name or alias').fill('HRIS');
  const row = page.locator('tr.rrow');
  await expect(row).toHaveCount(1);
  await expect(row.locator('.aka')).toHaveText('Also known as HRIS');
  await row.getByRole('link', { name: 'Harbor HR' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Harbor HR' })).toBeVisible();

  // 3. Its six knowledge entries, and svc_harbor_sftp among what expires soon.
  await expect(page.locator('#sec-panel-knowledge article.kb')).toHaveCount(6);
  const watch = page.locator('.oncall__sec').filter({ hasText: 'Watch' });
  await expect(watch).toContainText('svc_harbor_sftp');
  await expect(watch).toContainText('(Payroll export feed)');

  // 4. Open the Payroll export feed, where the sample secret value is stored.
  await page.locator('#sec-panel-components').getByRole('link', { name: 'Payroll export feed' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Payroll export feed' })).toBeVisible();
  await expect(page.locator('.parent')).toContainText('Harbor HR');
  await expect(page.locator('.oncall__sec').filter({ hasText: 'Who to call' }).locator('.label')).toHaveText('Who to call · from Harbor HR');

  // 5. Reveal it, and see it hide again after 30 seconds.
  await page.getByRole('button', { name: 'Reveal value of svc_harbor_sftp' }).click();
  await expect(page.locator('.secret__val')).toHaveText(SAMPLE_SECRET);
  await expect(page.locator('.timer__txt')).toHaveText('Hides in 30 s');
  await page.clock.runFor(31_000);
  await expect(page.locator('.secret__val')).not.toHaveText(SAMPLE_SECRET);
  await expect(page.getByText(SAMPLE_SECRET)).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Reveal value of svc_harbor_sftp' })).toBeVisible();

  // 6. Mark Harbor HR reviewed.
  await page.locator('.crumbs').getByRole('link', { name: 'Harbor HR' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Harbor HR' })).toBeVisible();
  await page.getByRole('button', { name: 'Mark reviewed' }).click();
  const dialog = page.getByRole('dialog', { name: 'Mark reviewed' });
  await dialog.getByLabel('Note').fill('Checked during the end-to-end run.');
  await dialog.getByRole('button', { name: 'Mark reviewed' }).click();
  await expect(dialog).toBeHidden();
  await expect(page.locator('.plate__grid .cell').filter({ hasText: 'Last reviewed' })).toContainText('today by Administrator');
  await expect(page.getByRole('button', { name: 'Reviewed today' })).toBeDisabled();

  // 7. Switch to Dark, sign out and in, and find Dark still set.
  await chooseTheme(page, 'Dark');
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page).toHaveURL(/\/sign-in/);
  await expect(page.locator('html')).not.toHaveAttribute('data-theme');
  await signIn(page);
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
  await expect(page.getByRole('group', { name: 'Theme' }).getByRole('button', { name: 'Dark' })).toHaveAttribute('aria-pressed', 'true');
});

test('knowledge: find an entry by its number and open it on its record’s page', async ({ page }) => {
  await signIn(page, '/knowledge');
  await expect(page.getByRole('heading', { level: 1, name: 'Knowledge' })).toBeVisible();

  await page.getByLabel('Number or title').fill('31');
  await expect(page.locator('#reading')).toHaveText(/Looking for\s+KB\s*0031\s+and titles that contain “31”\./);
  await page.getByRole('link', { name: 'KB-0031 Payroll export fails with SFTP timeout' }).click();

  await expect(page).toHaveURL(/\/components\/[^#]+#kb-0031$/);
  await expect(page.locator('#kb-0031 .kb__toggle')).toBeFocused();
  await expect(page.locator('#kb-0031 .kb__toggle')).toHaveAttribute('aria-expanded', 'true');
});
```

- [ ] **Step 4: Install the browser and run them**

The first run builds the API and the client and starts them, which takes a minute or two. `npm run e2e:install` downloads Chromium (about 150 MB, so it needs network) once per machine, into `PLAYWRIGHT_BROWSERS_PATH` when it is set; if it fails, run it again without the redirect to see why. The run uses a temporary home folder, so it doesn't see your `~/.npmrc` or NuGet configuration: the packages must already be installed and restored (`(cd client && npm ci)` and `dotnet build Vitals.slnx`, both done by now).

```bash
(cd client && npm run e2e:install > /dev/null && npm run e2e 2>&1 | grep -E "^ +(✓|✘) |^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s\)//")
```

Expected:

```text
  ✓  1 [chromium] › e2e/reading.spec.ts:5:5 › reading: find Harbor HR by an alias, read it, reveal a secret, mark it reviewed, and keep the theme
  ✓  2 [chromium] › e2e/reading.spec.ts:63:5 › knowledge: find an entry by its number and open it on its record’s page
  2 passed
```

When the run ends, the script waits for the API and the dev server to stop and removes its temporary folder. On macOS the shutdown may print a `libc++abi … mutex lock failed` line from a process stopping under the group's SIGTERM; it is harmless (the filter above leaves it out). The unit tests are unchanged:

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
```

Expected:

```text
      Tests  316 passed (316)
All files pass linting.
```

- [ ] **Step 5: Commit**

```bash
git add client/.gitignore \
  client/e2e/reading.spec.ts \
  client/e2e/start-vitals.mjs \
  client/e2e/support.ts \
  client/package-lock.json \
  client/package.json \
  client/playwright.config.ts
git commit -m "test(client): Playwright end-to-end tests on data of their own: the 2a reading flow

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 8: Accessibility checks, keyboard order and screenshots

axe on every 2a screen and state, in Light and Dark; the keyboard order; visible focus in forced-colors mode; and pictures of every screen for the design review (spec 2 §7). This ends the "end-to-end tests" checkpoint of spec 2 §9.

**Files:**
- Create: `client/e2e/accessibility.spec.ts`, `client/e2e/screens.spec.ts`

- [ ] **Step 1: Axe, keyboard and forced colours**

Each screen and state in Light and Dark (Decision 10), the keyboard order through the Systems list and into a record's outline, and focus in forced-colors mode.

Create `client/e2e/accessibility.spec.ts`:

```ts
import { type Page, expect, test } from '@playwright/test';
import { chooseTheme, expectAccessible, openHarbor, openPayrollFeed, signIn } from './support';

/** Each 2a screen, and the states that add something to look at. */
const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'the Systems list',
    open: async (page) => {
      await page.goto('/systems');
      await expect(page.locator('tr.rrow').first()).toBeVisible();
    },
  },
  {
    name: 'the Systems list with no matches',
    open: async (page) => {
      await page.goto('/systems?q=payroll');
      await expect(page.getByRole('heading', { name: 'No systems match “payroll”' })).toBeVisible();
    },
  },
  { name: 'a system’s page', open: openHarbor },
  {
    name: 'a component’s page with a value revealed',
    open: async (page) => {
      await openPayrollFeed(page);
      await page.getByRole('button', { name: 'Reveal value of svc_harbor_sftp' }).click();
      await expect(page.locator('.timer')).toBeVisible();
    },
  },
  {
    name: 'the Mark reviewed dialog',
    open: async (page) => {
      await openHarbor(page);
      await page.getByRole('button', { name: 'Mark reviewed' }).click();
      await expect(page.getByRole('dialog', { name: 'Mark reviewed' })).toBeVisible();
    },
  },
  {
    name: 'the Knowledge list, filtered by a number',
    open: async (page) => {
      await page.goto('/knowledge?q=31');
      await expect(page.locator('tr.krow').first()).toBeVisible();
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

test('the keyboard moves through the Systems list’s filters in order, then into the rows', async ({ page }) => {
  await signIn(page);
  await page.getByLabel('Name or alias').focus();

  const order: string[] = [];
  for (let i = 0; i < 9; i++) {
    await page.keyboard.press('Tab');
    order.push(await page.evaluate(() => {
      const el = document.activeElement as HTMLElement;
      return el.getAttribute('aria-label') || el.id || (el.textContent ?? '').replace(/\s+/g, ' ').trim();
    }));
  }

  expect(order).toEqual([
    'f-type',
    'Class A, 3 systems',
    'Class B, no systems',
    'Class C, 2 systems',
    'Class D, no systems',
    'f-owner',
    'Show archived',
    'Active Directory',
    'Harbor HR',
  ]);
});

test('the keyboard reaches a record page’s outline, then its sections’ controls', async ({ page }) => {
  await signIn(page);
  await openHarbor(page);
  await page.locator('#rec-title').focus();
  const names: string[] = [];
  for (let i = 0; i < 4; i++) {
    await page.keyboard.press('Tab');
    names.push((await page.evaluate(() => document.activeElement?.textContent ?? '')).replace(/\s+/g, ' ').trim());
  }

  expect(names[0]).toBe('Overview');
  expect(names[1]).toBe('Environments 5');
});

test('focus stays visible in forced-colors mode', async ({ page }) => {
  await page.emulateMedia({ forcedColors: 'active' });
  await signIn(page);
  await page.getByLabel('Name or alias').focus();
  await page.keyboard.press('Tab');

  const outline = await page.evaluate(() => getComputedStyle(document.activeElement as Element).outlineStyle);
  expect(outline).not.toBe('none');
});
```

- [ ] **Step 2: Screenshots for the design review**

The four screens, wide and on a phone, Light and Dark, into `client/e2e-screenshots/` (Decision 11).

Create `client/e2e/screens.spec.ts`:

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

const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'systems-list',
    open: async (page) => {
      await page.goto('/systems');
      await expect(page.locator('tr.rrow').first()).toBeVisible();
    },
  },
  { name: 'system-page', open: openHarbor },
  { name: 'component-page', open: openPayrollFeed },
  {
    name: 'knowledge-list',
    open: async (page) => {
      await page.goto('/knowledge');
      await expect(page.locator('tr.krow').first()).toBeVisible();
    },
  },
];

const sizes = [
  { width: 1440, height: 900 },
  { width: 390, height: 844 },
];

test.beforeAll(() => mkdirSync(folder, { recursive: true }));

for (const size of sizes) {
  for (const theme of ['Light', 'Dark'] as const) {
    test(`screenshots at ${size.width}×${size.height}, ${theme}`, async ({ page }) => {
      await page.setViewportSize(size);
      await signIn(page);
      await chooseTheme(page, theme);
      for (const screen of screens) {
        await screen.open(page);
        await page.waitForLoadState('networkidle');
        await page.screenshot({ path: `${folder}/${screen.name}-${size.width}-${theme.toLowerCase()}.png`, fullPage: true });
      }
    });
  }
}
```

- [ ] **Step 3: Run them**

```bash
(cd client && npm run e2e 2>&1 | grep -E "^ +(✓|✘) |^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s\)//")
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
  ✓  16 [chromium] › e2e/reading.spec.ts:5:5 › reading: find Harbor HR by an alias, read it, reveal a secret, mark it reviewed, and keep the theme
  ✓  17 [chromium] › e2e/reading.spec.ts:63:5 › knowledge: find an entry by its number and open it on its record’s page
  ✓  18 [chromium] › e2e/screens.spec.ts:40:9 › screenshots at 1440×900, Light
  ✓  19 [chromium] › e2e/screens.spec.ts:40:9 › screenshots at 1440×900, Dark
  ✓  20 [chromium] › e2e/screens.spec.ts:40:9 › screenshots at 390×844, Light
  ✓  21 [chromium] › e2e/screens.spec.ts:40:9 › screenshots at 390×844, Dark
  21 passed
16
```

The tests share one sample database and run in file order (accessibility, reading, screens): the reading flow marks Harbor HR reviewed and leaves the administrator's theme at Dark, so every other test chooses its theme itself. Put the 16 pictures beside the samples (exit criteria) before the pull request.

- [ ] **Step 4: Commit**

```bash
git add client/e2e/accessibility.spec.ts \
  client/e2e/screens.spec.ts
git commit -m "test(client): axe checks of every 2a screen in light and dark, keyboard order, and screenshots for the design review

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 9: README and design log

The README says what the client now has and how to run the end-to-end tests; the design log records 2a's decisions (spec 2 §7, "the design log ... updated").

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: README**

The client section names the reading screens and the two end-to-end commands; the Test section runs them.

In `README.md`, replace:

```markdown
## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). So far it has the sign-in page and the signed-in frame (the rail with Dashboard, Systems, Knowledge and Search, and the top bar with the user and "Sign out"); the screens themselves come with the record editor and viewer. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:
```

with:

```markdown
## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out") and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editing comes next (sub-project 2b); Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:
```

In `README.md`, replace:

```markdown
| `npm run generate:api` | Regenerates `src/app/api/schema.d.ts` from the OpenAPI document. |
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |

The client's types for the API are generated from the OpenAPI document that every `dotnet build` writes to `artifacts/openapi/Vitals.Api.json`, and the generated file is committed. After changing an endpoint or a contract, run `dotnet build Vitals.slnx`, then `npm run generate:api` in `client/`, and commit the result. `npm run check:api` (after a build) fails when someone forgot; a CI pipeline should run it.
```

with:

```markdown
| `npm run generate:api` | Regenerates `src/app/api/schema.d.ts` from the OpenAPI document. |
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens, with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests need ports 5180 and 4200 free (stop your own `dotnet run` first). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database, attachments folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).

The client's types for the API are generated from the OpenAPI document that every `dotnet build` writes to `artifacts/openapi/Vitals.Api.json`, and the generated file is committed. After changing an endpoint or a contract, run `dotnet build Vitals.slnx`, then `npm run generate:api` in `client/`, and commit the result. `npm run check:api` (after a build) fails when someone forgot; a CI pipeline should run it.
```

In `README.md`, replace:

````markdown
dotnet test Vitals.slnx
cd client && npm ci && npm run lint && npm test && npm run check:api
```

The .NET tests need no Node.js and never start the Angular dev server. The client's commands need `npm ci` once.

## Database migrations
````

with:

````markdown
dotnet test Vitals.slnx
cd client && npm ci && npm run lint && npm test && npm run check:api
npm run e2e:install && npm run e2e
```

The .NET tests need no Node.js and never start the Angular dev server. The client's commands need `npm ci` once; the end-to-end tests need .NET and Node.js, and a browser installed once with `npm run e2e:install`.

## Database migrations
````

- [ ] **Step 2: Design log**

The decisions of both 2a plans, short, newest last, in the log's own style.

In `docs/design-log.md`, replace:

```markdown
- The page shows the server's address and the client version, both already visible to anyone who loads the page.

```

with:

```markdown
- The page shows the server's address and the client version, both already visible to anyone who loads the page.


## 2026-10-05: Sub-project 2a (reading)

**The client's field-type registry is a map from type key to display, "empty" rule and layout, provided through an injection token.** `FIELD_TYPES` in `client/src/app/fields/field-types.ts` mirrors the server's registry; `FieldValue` shows any value by asking it, and lists and tables reuse it for their items and cells. A key the build doesn't know shows its stored JSON read-only. *Why:* adding a type stays one server class and one entry here, and the token keeps lists and tables (which the registry lists) from importing it in a circle.

**The reading page shows only what has a value.** Sections follow the layout's order; pinned fields sit in the header only; the core long description leads its section without a label; servers, contacts, certificates, secrets and tables stand on their own, other fields share a two-column grid; empty fields are offered behind "N empty fields hidden · Show", and a section with nothing in it is left out. Record-only fields and sections are marked "This record only". *Why:* readers never scroll past blanks (spec 2, section 3), and the approved samples lay records out this way.

**A revealed secret value lives only in its component's signal, for 30 seconds by the clock.** The value is dropped at zero, on "Hide now", when navigation starts, at sign-out, when the browser hides or leaves the page, when another secret takes its place and when the component goes away; a reveal answered after any of these is dropped too. It is never logged, stored or put in an address, and copying it toasts without it. *Why:* spec 2, section 6; and a value left on a shared screen is a leak.

**Preferences are saved 0.4 seconds after the last change, as one PUT of the whole object.** They are read at startup (before the first screen) and after every sign-in, forgotten at sign-out (the sign-in page follows the system theme), and a waiting change is saved before signing out. Changes are laid over what was read, and nothing is saved before the preferences have been read. *Why:* a few clicks make one request, the last write wins as the server's service expects, a save can never replace keys it hasn't seen, and a shared machine never shows the last person's theme. *Accepted:* a change followed within 0.4 seconds by a full page reload is lost.

**A stale antiforgery token is refreshed and the request sent once more.** Only unsafe requests to the app's own `/api/`, only for a 400 whose title is exactly `AntiforgeryMiddleware.Title` (pinned by a test on each side), and only once; the retry carries the new token itself, because Angular's XSRF interceptor has already run. *Why:* closes the gap left open in Phase 5b without retrying anything else.

**Only `http`, `https` and `mailto` addresses become links, and rich text goes through Angular's sanitizer again.** An address with a user name or password stays text (it can disguise the real host); web links open in a new tab with `rel="noopener noreferrer"`; a `mailto:` link is made only for plainly one address, with nothing that could add recipients, headers or a body; `attachment:{id}` images and links in rich text point at `/api/v1/attachments/{id}` (links in a new tab, so a file never replaces the app) and images from anywhere else are dropped. Nothing bypasses the sanitizer. *Why:* spec 2, section 6; record content is typed by many people and pasted from many places.

**An archived record watches nothing.** Its plate says "None" for what expires soon and its on-call panel says archived records are left out of expiry reminders, as the approved component sample shows; the Systems list's Archived view still counts each archived system's items, as spec 2 section 5 asks. *Why:* the record page speaks for reminders, and the list for what an archived system holds.

**Control borders are `--c-steel` everywhere.** Buttons, inputs, selects and the switch use it, as the sign-in page did. *Why:* WCAG 1.4.11 asks for 3:1 on control boundaries; `--c-hairline-strong` reaches 2.15:1 (light) and 1.81:1 (dark). The tokens are unchanged.

**The Systems list's class filter takes one class at a time.** The class cells show how many active systems each class has, and the strip shows how many are active and archived; both come from small count requests (`pageSize=1`). *Why:* `GET systems` filters by one class, and a filter by several classes isn't needed yet.

**A name filter longer than 100 characters is a 400 at `q`** (systems and knowledge), rather than being cut short. *Why:* a silently shortened filter would show results for something the person didn't type.

**The knowledge list filters in memory and carries each entry's tags.** As `GET systems` does, its columns are read and then filtered, sorted and paged in C#, and entries on archived records are left out. *Why:* text compares the same way on SQLite and SQL Server, and the approved sample shows the tags.

**Actions that belong to later phases are not shown yet.** New system, Edit, Add knowledge entry, Restore, Export and View history come with 2b, 2c, 3 and 6. The organization name in the samples is left out until a setting holds it. *Why:* a button that does nothing is worse than no button.

**End-to-end tests run `dotnet run` on data of their own.** `client/e2e/start-vitals.mjs` gives each run a temporary folder with its own SQLite database, attachments, secret key and home folder, sets the settings the tests rely on whatever the shell says, keeps .NET's build servers from outliving the run, and removes the folder once the API and the dev server have stopped; Playwright 1.63.0 is pinned, and its browser is installed with `npm run e2e:install`. axe checks every 2a screen in light and dark against WCAG 2.2 A and AA. `dotnet build` and `dotnet test` still need no Node.js. *Why:* spec 2, section 7; nothing may touch a developer's data, user-secrets or `~/.aspnet`.

**Accepted for now (2a):**
- The Systems list can't show when a record was archived (the list has no such column); archived rows say "Archived".
- A full page reload within 0.4 seconds of a preference change loses the change, and a save that fails stays on the page until the next change (the toast says it was saved as the preference before the save is sent).
- A copied secret value stays on the clipboard; a browser can't clear it reliably.
- Rows of the Systems and Knowledge lists are whole-row links, so text in a row can't be selected by dragging.
- A knowledge entry's added date is shown in local time; review and change dates are UTC days, as the API counts them.
- The end-to-end tests need ports 5180 and 4200 free, and their script is verified on macOS only (Windows process groups and signals differ).
```

- [ ] **Step 3: Check**

```bash
git diff --stat | tail -1
```

Expected:

```text
 2 files changed, 43 insertions(+), 2 deletions(-)
```

- [ ] **Step 4: Commit**

```bash
git add README.md \
  docs/design-log.md
git commit -m "docs: README covers the reading screens and the end-to-end tests; 2a decisions in the design log

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---
## Sub-project 2a exit criteria

Run, with ports 5180 and 4200 free:

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|WARNING")
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s\)//")
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   429, Skipped:     0, Total:   429
Passed!  - Failed:     0, Passed:   582, Skipped:     0, Total:   582
Passed!  - Failed:     0, Passed:   662, Skipped:     0, Total:   662
      Tests  316 passed (316)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
  21 passed
```

- `dotnet build` reports 0 warnings; Core 429, Data 582, Api 662 tests pass; the client's 316 unit tests pass, lint is clean, the types match the API, `index.html` has no inline script; Playwright passes 21 tests (the 2a flow, the knowledge flow, 12 axe checks, 3 keyboard and focus checks, 4 screenshot runs).
- `dotnet build` and `dotnet test` still work without Node.js (Phase 5b, Task 10's check still holds: nothing here changed the API project's targets).
- [ ] **Michael has seen the screens** (light and dark, wide and narrow) and accepts them, as for the sign-in page (design log, "UI styling is approved before it is built").
- [ ] **Screens beside the samples:** the 16 pictures in `client/e2e-screenshots/` (the Systems list, Harbor HR, the Payroll export feed, the Knowledge list; 1440 and 390 wide; Light and Dark) are put beside the approved samples (`docs/design-samples/sub-project-2a/`, and `direction-a-nameplate.html#record` for a system's page) and shown to Michael before the pull request (spec 2 §7). Known differences: the samples' later-phase buttons (New system, Edit, Add knowledge entry, Export, View history) and organization name are left out (Decision 12), and the data is the seeded sample data rather than the samples' invented rows.
- [ ] **Independent review:** a code review and a security review of the whole branch as built (spec 2 §7), with their fixes applied. (The plans' code was reviewed while they were written, with the reveal lifecycle, rich text, links, the retry and the new endpoints in focus; its findings are folded in. The executed branch still gets its own review.)
- [ ] `docs/design-log.md` has the 2a section (Task 9) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** executed by a second session (vitals-e8) on `feature/2a2-screens`; the PR was opened from session vitals-d6.
- **Final counts:** Core 429, Data 588, Api 666, with 0 warnings. The client has 349 unit tests, lint is clean, `check:api` is up to date and the `index.html` check passes. Playwright passes 21 tests: the 2a flow, the knowledge flow, 12 axe checks, 3 keyboard and focus checks, and 4 screenshot runs. Playwright 1.63.0 and @axe-core/playwright 4.13.0 are pinned.
- **Divergences from the plan:** adaptations to the 2a-1 review fixes:
  - `readingLayout(record, types)` takes the field-type registry.
  - The Systems and Knowledge lists clamp their page when the total shrinks.
  - The record page shows a "Try again" note when lookups fail (`LookupsService.failed()` / `reload()`).
  - The knowledge-number pattern uses `[0-9]`.
- **Screenshots and reviews:** on 2026-10-05 Michael chose to drop both the screenshot sign-off and the independent review rounds from here on. The two exit-criteria items above for them were not done. The plan's own code was reviewed while it was written, with the reveal lifecycle, rich text, links, the retry and the new endpoints in focus. The built screens and side-by-side comparisons are in `client/e2e-screenshots/` (not committed) after `npm run e2e`.
- **Still open:**
  - The first run on Windows, with SQL Server and SpaProxy.
  - The e2e suite has been checked on macOS only, and needs ports 5180 and 4200 free.
  - The 401-on-first-navigation gap from 5b is untested.
  - Deployment items carried from the Foundation.

## Next: 2b (editing)

The 2b plan builds creating and editing on what 2a left:
- **Forms:** choose Angular's signal forms or reactive forms (`@angular/forms` isn't a dependency yet) and record why (spec 2 §3 "Forms").
- **Editors in the registry:** each `FIELD_TYPES` entry gains an editor component next to its display (`fields/types/*`); `readingLayout`'s grouping can lay out the edit page's sections too, with empty fields shown rather than set aside.
- **Tiptap:** check its packages' licences, the Content-Security-Policy (no inline script, nothing from another origin) and Angular 22 zoneless before adopting it (spec 2 §9). Rich text it produces must stay within spec 1's sanitized subset; `prepareRichText` and the second sanitizer layer stay as they are for reading.
- **Actions left out in 2a** come back with their features: New system and Add component (the create dialog), Edit (`/systems/:id/edit`, `/components/:id/edit`), Restore and Archive, "Review template update". The record page's toolbar (`.toolbar .actions`) is where they go; hide them by role as Mark reviewed does.
- **Writes:** `ReviewsService` and `SecretsService` show the pattern (thin services, `firstValueFrom`, errors through `actionFailure`). The antiforgery retry already covers 2b's `PUT`s and `POST`s. A 409 with `currentConcurrencyStamp` follows spec 2 §3 "Conflicts".
- **Secret values on save:** the record first, then each new value with `PUT records/{id}/secrets/{fieldKey}/{valueId}`; `SecretValue` is the place to show a value that failed to store.
- **Unsaved changes:** a route guard, `beforeunload`, and sign-out (the shell's `signOut` already waits for preferences; it will also ask the edit page).
- **New object values** (servers, contacts, certificates, secrets, list items, table rows) get their ids from the client (`crypto.randomUUID()`); that is how a new secret's `valueId` is known for the follow-up `PUT`.
- **The rest of 2b in spec 2 §3:** "Add field to this record" (type, label, section, help text); validation errors placed on their fields by path and counted per section in the outline, while empty required fields never block a save; the conflict flow (re-fetch to learn who saved, "Review their changes" beside yours, or "Keep editing"); the template upgrade review (compare `GET templates/{id}/versions/{v}`, accept with `upgrade-template`, list moved values, open the edit page on returned errors); the archive confirmation that names the batch.
- **Patterns 2a set:** dialogs are native `<dialog>` with `showModal()` (`ReviewDialog`), tested with `supportDialogs()`; after a write the page updates its `httpResource` with `update` rather than reloading; displays get record-wide data from `RecordContext`; screens are lazy routes.
- **2c reminders:** `GET systems?q=` finds only systems, so the link picker needs a record lookup by name or must be limited to systems (spec 2 §3); the Knowledge list's empty state goes back to "Choose 'Add knowledge entry'".
- **Playwright:** add the 2b flow (create a system, edit it, see a validation error and a conflict, save) to `e2e/`; axe the edit page in light and dark; add its screenshots to `e2e/screens.spec.ts`.
- **Carried from the Foundation:** before the first server install, persist the data-protection keys, handle forwarded headers from known proxies only, use SQL Server 2016 or later, and keep the secret key and attachments folder outside the application folder (3a–5b); re-encrypting secret values with a new key, audit retention, a link in the To record's history, checking `attachment:` images in rich text on the server, a disk quota and orphaned files (Phase 4); the build-time OpenAPI run writes a data-protection key to `~/.aspnet` (5b).
- **Carried open items:** a preference change followed within 0.4 s by a full page reload is lost; the end-to-end tests need ports 5180 and 4200; the Systems list asks for its class counts with one small request per class and the Knowledge list reads its total separately (a counts endpoint can replace them when the catalogue grows); the first run on Windows (SQL Server, `dotnet run`, SpaProxy) is still open from the Foundation; Scalar's fonts from fonts.scalar.com and an API-only launch profile (5b) are still open.
