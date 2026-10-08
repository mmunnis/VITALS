# VITALS sub-project 5a, plan 2: the dashboard's screens. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** Sub-project 5a's screens (spec 5 section 3 "5a"; the approved sample `docs/design-samples/sub-project-5/dashboard.html`), on plan 1's `GET dashboard`. The dashboard becomes the start page (`/` goes to `/dashboard`; the rail's Dashboard item stops being a placeholder): "Work queue" with the day and what needs attention; the "Only mine" switch, remembered (`dashboard.mine`), saying whose records it means, and turned off with a note for an account without an email; New system for Editors; and the four panels, each with its count, its rows as the sample draws them, its empty state, and its foot (which rows, the pages, rows per page, saved as `pageSizes["dashboard.…"]`): Expiring soon (days tags, kind, what and where, date, contact, the severity key), Needs review (the threshold select, "Saved for you", each record's age drawn against its cycle), Incomplete (every gap with the way to fill it, for Editors) and Recently updated by you. Readers read. Acknowledge comes with 5b. End-to-end tests run the dashboard on the sample data, with Only mine, the threshold and paging, the keyboard and axe in light and dark, on any free pair of ports.

**Architecture:**
- **Preferences and words (Task 7):** `PreferencesService` gains the dashboard's preferences and `ready`; `dashboard/dashboard-view.ts` turns the API's rows into what the panels show (pure functions); `dashboard/testing.ts` holds the sample's rows for the tests.
- **The page (Task 8):** `dashboard/dashboard-page.ts` and `.html` (one `httpResource` for `GET dashboard`, asked once the preferences are read; the last answer kept while the next loads), a component a panel (`expiring-panel.ts`, `review-panel.ts`, `incomplete-panel.ts`, `recent-panel.ts`), their foot (`panel-foot.ts`) and empty state (`panel-empty.ts`); the route; four size tokens. The page loads when first opened, so the initial bundle stays inside its 550 kB budget, and each panel's styles stay inside the 4 kB component budget.
- **End to end (Task 9):** `e2e/dashboard.spec.ts`; the accessibility, reading and screenshot tests start from the dashboard.
- **Docs (Task 10):** the README's "The dashboard" and the design log's 5a section, for both plans.

**Tech Stack:** Angular 22 (signals, `httpResource`, `linkedSignal`), Vitest, Playwright with axe, as before. No new package.

**Spec:** spec 5 (`docs/superpowers/specs/2026-10-08-vitals-dashboard-reminders-design.md`) section 3 "5a" and section 6 ("Playwright"). **Samples (approved by Michael on 2026-10-08):** `docs/design-samples/sub-project-5/dashboard.html` (states Everything, Mine, Account with no email, Nothing to do, Reader; "See it at 390 px") and Direction A's Dashboard in `docs/design-samples/direction-a-nameplate.html`. **Plan 1:** `2026-10-08-sub-project-5a-1-dashboard-api.md` (Decisions 82 to 90).

**Out of scope here (5b):** the Acknowledge buttons, acknowledged rows and the Acknowledge dialog (Decision 92); the reminders history, the Reminders log and settings pages, and the account menu's Reminders entries.

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The start page (`/`, `/dashboard`); the rail's Dashboard item stops being a placeholder (spec 5 section 3) | Task 8, Decision 91 |
| The four panels as the approved sample draws them, light, dark and at 390 px, less the sample's chrome and 5b's parts (the brief) | Tasks 7 and 8, Decisions 91 to 93 (compared with the sample while the plan was written) |
| The Mine switch, remembered as `dashboard.mine`; an account with no email gets it disabled, with a note saying why (spec 5 section 3) | Tasks 7 and 8, Decision 91 |
| The review threshold, a preference (`dashboard.reviewThresholdDays`, default off) (spec 5 section 3) | Tasks 7 and 8 |
| Each panel pages, with its size saved (`pageSizes.dashboard.*`), and links to the record (spec 5 section 3) | Tasks 7 and 8, Decision 91 |
| Empty states; the Reader view (the sample's states) | Task 8 |
| Acknowledge (from 5b): leave out or disable, decide and record (the brief) | Left out until 5b (Decision 92) |
| The initial bundle had about 3 kB left under its 550 kB budget: the dashboard must load lazily (the 4b plan's "Next"; the brief) | Task 8 (546.77 kB; the dashboard is a chunk of its own) |
| Tests at all levels; Playwright: the dashboard as the start page, the Mine switch and the threshold, paging, axe in light and dark, the keyboard, on ports of the run's choosing (spec 5 section 6; the brief) | Tasks 7 to 9, Decision 94 |
| Exit criteria are the plans' own checks: no review rounds, no screenshot sign-off (Michael, 2026-10-05) | "Sub-project 5a exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plan 1's (82 to 90). Task 10 records 82 to 95 in `docs/design-log.md`.

91. **The page** (Tasks 7 and 8). `/` redirects to `/dashboard`, a lazily loaded screen titled "Dashboard". One `httpResource` asks `GET dashboard` with Only mine, the threshold and each panel's page and size, and only once the person's preferences are read (`PreferencesService.ready`), so a remembered Only mine applies to the first answer instead of a second request; the last answer stays on screen while the next loads (each panel's section is `aria-busy` meanwhile), and a failure is a notice with Try again. Only mine is a `role="switch"` button with what it means under it ("Records where dana.whitfield@riverton.example is the owner or an internal contact"); when the answer says the account has no email it is `aria-disabled`, dashed, with the sample's note, and a press says "Only mine needs an email address on your account." Changing Only mine or the threshold goes back to the first page of the panels it narrows; changing a panel's rows per page (5, 10, 25, 50; a size remembered from elsewhere over 100 is cut to the API's 100) goes to its first page, is saved and says "Rows per page saved for you."; the threshold says "Saved" for a moment. A panel's foot says "1–5 of 8 items" (or "3 items"), pages with Previous, Next and the page numbers (long runs shortened), and keeps the focus on what was pressed until the page asked for has arrived, then on Next or Previous while it can still be used, else on the page shown; a page past a panel's end (its rows went while the person paged) goes to the last page there is. If the first answer fails, the panels make way for the notice. Recently updated says how long ago in UTC days ("3 days ago", "today"), as the rest of the dashboard counts days. Preferences: `dashboard.mine`, `dashboard.reviewThresholdDays` and `pageSizes["dashboard.expiring"]` (`review`, `incomplete`, `recent`): flat keys, so the server's check of `pageSizes` (a number for each key) holds. Editors get New system (the Systems list's dialog) and each gap's way to fill it: a required field and the owner email open the record's edit page, knowledge entries its page at its knowledge panel; Readers get neither. *Why:* spec 5 section 3; the approved sample; the 4b note on the bundle.
92. **Acknowledge waits for 5b** (Task 8). The sample's Acknowledge buttons, acknowledged rows and the Acknowledge dialog aren't drawn: a button that does nothing is worse than none (the 2a rule). The expiring and review tables have no empty action column; 5b adds it, and each expiring row already carries its record, field key and item id. *Why:* acknowledging is 5b's (spec 5 section 3 "5b").
93. **Where the page differs from the sample** (Task 8). The day line is the day alone ("Saturday, October 3, 2026"): the organization's name is held only by the export theme. An expiring item links to its system and names its component, as the sample does. A watched date is "Watched date", named by its field's label (VITALS has no other name for it). Neither an owner nor an internal contact: "No contact". A record never reviewed: "Never · added Jan 14, 2026". Needs review's column is "Record", and a component's line says "Component of Harbor HR · 10 days overdue", as components are reviewed too. A system without an owner email "so its owner gets no reminders" (the sample's "so no one gets its reminders" won't be so once 5b also writes to internal contacts). Incomplete's component rows carry the component plate and "in Harbor HR". *Why:* what VITALS knows, said accurately; the sample's data had none of these cases.
94. **End to end** (Task 9). The dashboard test changes the shared sample database only for the time it runs: it gives the development administrator Dana Whitfield's email through the users API (the sample data has no account with an email) and makes six systems for paging; whether it passes or fails, it then leaves the page and, through the API, archives those systems, clears the email and removes the dashboard's preferences (the theme back to System), so the tests after it in file order see the sample data as it was. Only mine needs the preference saved before a reload (a change less than 0.4 s before a reload is lost, as since 2a-1), so the test waits for it. *Why:* the tests share one database and run in file order.
95. **An independent review read the plans and code as they were written,** with a lens on the plans' quality, the date and threshold rules, the Only mine matching and performance. It found the date rules and their SQL sound on both providers (probed at midnight), and the Only mine matching sound (both sides trimmed and lower case; external contacts never match; owners do). In a second round it read both plans, replaying every step against the task commits (they reproduce them exactly, every replace block matching once, every `git add` complete), the screens and the end-to-end test. Found and fixed: the one-off pass stopped at one unreadable record, at every start, holding the startup lock, and could race a save that replaced the same rows (now record by record, a system read again once); its startup test passed without the pass running (now a database from before the dashboard, started again); the audit index didn't cover the filter on actions; a page's layouts read every version of a template; Only mine was matched in memory against a list (now a set, and in SQL for Needs review); the page's count of systems left out those supported only through a component; a page size remembered over 100 would have made the dashboard fail; an archived component made its system count as the person's; a page past a panel's end (its rows gone meanwhile) left the panel empty with no way back; after a first answer that failed the panels said "Loading…" for good; Recently updated counted local days where the rest counts UTC days; the end-to-end test put the shared data back only when it passed; missing tests of exports and reveals, of a template upgrade's missing fields and of the focus after a page change. Accepted (recorded in the design log): servers on the older version must be stopped before upgrading; an account's email is set through the API only; an item expired long ago stays first; the threshold says "Saved" as it is chosen, the preference saved a moment later as every preference is. *Why:* the brief.

## Conventions for every task

- Continue on `feature/5a-dashboard`, after plan 1's tasks. Once the exit criteria pass, fill in "Status at merge" below and commit it (`docs: 5a status at merge`); then the pull request.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH`, after `npm ci` in `client/`. Commit trailers name the model that wrote the commit.
- The client's unit tests answer each request themselves (`HttpTestingController`).
- **Ports:** Playwright starts the API on `VITALS_E2E_API_PORT` and the dev server on `VITALS_E2E_WEB_PORT` (5180 and 4200 unless set); choose any free pair, and stop any `dotnet run` of your own on them.
- **Counts at the start** (where plan 1 ended): Search 112, Export 191, Core 578, Data 797, Api 888 tests; the client 738; Playwright 103.

## File map (created or changed in this plan)

```
client/src/app/preferences/preferences.service.ts                      the dashboard's preferences; ready
client/src/app/api/types.ts, shared/icon.ts                            the dashboard's types; a calendar
client/src/app/dashboard/ (new)                                        dashboard-view.ts (the words), the page, a component a panel,
                                                                         the panels' foot and empty state, testing.ts
client/src/app/app.routes.ts                                           / and /dashboard
client/src/styles/tokens.css                                           four sizes from the 5 samples
client/e2e/dashboard.spec.ts (new), accessibility.spec.ts, reading.spec.ts, screens.spec.ts
README.md, docs/design-log.md
client/src/**/*.spec.ts                                                the tests of each task
```

---

### Task 7: The dashboard's preferences, and how its rows read

Decision 91. `PreferencesService` gains `dashboardMine` (`dashboard.mine`), `reviewThresholdDays` (`dashboard.reviewThresholdDays`, 0 unless a whole number from 1 to 3,650) and their setters, page sizes with a fallback of the caller's (the panels default to 5; `pageSizes["dashboard.expiring"]` and the other three), and `ready`, true once the person's preferences are read (or reading them failed), so the dashboard asks once, with them. `dashboard/dashboard-view.ts` says what the API gives as the sample does: each row's days tag and words, a review's gauge, each gap with its way to fill it, a recent change's age, the panels' feet and the page's lines. The API's dashboard types get their names in `api/types.ts`, and the icons a calendar (`cal`), for watched dates.

**Files:**
- Create: `client/src/app/dashboard/dashboard-view.ts`
- Modify: `client/src/app/api/types.ts`, `client/src/app/preferences/preferences.service.ts`, `client/src/app/shared/icon.ts`
- Test: `client/src/app/dashboard/dashboard-view.spec.ts`, `client/src/app/dashboard/testing.ts`, `client/src/app/preferences/preferences.service.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/preferences/preferences.service.spec.ts`, replace:

~~~~ts
    expect(root.hasAttribute('data-theme')).toBe(false);
    expect(preferences.pageSize('systems')).toBe(25);
    expect(preferences.pageSize('knowledge')).toBe(25);
  });

  it('applies a change at once and saves it a moment later, together with the other changes and keys it doesn’t know', async () => {
~~~~

with:

~~~~ts
    expect(root.hasAttribute('data-theme')).toBe(false);
    expect(preferences.pageSize('systems')).toBe(25);
    expect(preferences.pageSize('knowledge')).toBe(25);
  });

  it('remembers the dashboard’s Only mine, review threshold and each panel’s page size', async () => {
    await signIn(marcus, { 'dashboard.mine': true, 'dashboard.reviewThresholdDays': 180, pageSizes: { 'dashboard.review': 10 } });

    expect([preferences.dashboardMine(), preferences.reviewThresholdDays()]).toEqual([true, 180]);
    expect([preferences.pageSize('dashboard.review', 5), preferences.pageSize('dashboard.expiring', 5)]).toEqual([10, 5]);

    preferences.setDashboardMine(false);
    preferences.setReviewThresholdDays(0);
    preferences.setPageSize('dashboard.expiring', 25);
    vi.advanceTimersByTime(SAVE_DELAY_MS);
    const save = http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' });
    expect(save.request.body).toEqual({ 'dashboard.mine': false, 'dashboard.reviewThresholdDays': 0, pageSizes: { 'dashboard.review': 10, 'dashboard.expiring': 25 } });
    save.flush(save.request.body);
  });

  it('turns a review threshold it can’t use off, and Only mine that isn’t true', async () => {
    await signIn(marcus, { 'dashboard.mine': 'yes', 'dashboard.reviewThresholdDays': 3651 });
    expect([preferences.dashboardMine(), preferences.reviewThresholdDays()]).toEqual([false, 0]);
  });

  it('is ready once the preferences are read, or reading them failed, and not after signing out', async () => {
    expect(preferences.ready()).toBe(false);
    await signIn(marcus, {});
    expect(preferences.ready()).toBe(true);

    user.set(null);
    TestBed.tick();
    expect(preferences.ready()).toBe(false);

    user.set(dana);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' }).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();
    expect(preferences.ready()).toBe(true);
  });

  it('applies a change at once and saves it a moment later, together with the other changes and keys it doesn’t know', async () => {
~~~~

Create `client/src/app/dashboard/testing.ts`:

~~~~ts
import type { DashboardExpiringItem, DashboardIncompleteItem, DashboardRecentItem, DashboardRecordSummary, DashboardResponse, DashboardReviewItem } from '../api/types';

/** The dashboard as the sample shows it on Saturday, October 3, 2026: the sample data's systems, and some of the brief's. */
export const TODAY = '2026-10-03';
export const NOW = new Date('2026-10-03T14:30:00Z');

export const HARBOR = 'b1000000-0000-7000-8000-000000000001';
export const FEED = 'b1000000-0000-7000-8000-000000000002';
export const PERMIT = 'b1000000-0000-7000-8000-000000000003';
export const KEYSTONE = 'b1000000-0000-7000-8000-000000000004';
export const CONSOLE = 'b1000000-0000-7000-8000-000000000005';
export const ERP = 'b1000000-0000-7000-8000-000000000006';

export function system(id: string, name: string, classCode: string | null = 'A'): DashboardRecordSummary {
  return { id, kind: 'system', name, systemId: id, systemName: name, classCode };
}

export function component(id: string, name: string, of: DashboardRecordSummary): DashboardRecordSummary {
  return { id, kind: 'component', name, systemId: of.id, systemName: of.name, classCode: of.classCode };
}

export const harbor = system(HARBOR, 'Harbor HR');
export const feed = component(FEED, 'Payroll export feed', harbor);
export const permit = system(PERMIT, 'Permit Portal');
export const keystone = system(KEYSTONE, 'Keystone Access');
export const managementConsole = component(CONSOLE, 'Management console', keystone);
export const erp = system(ERP, 'Riverton ERP', 'C');

export function expiring(item: Partial<DashboardExpiringItem> & Pick<DashboardExpiringItem, 'record' | 'name' | 'daysLeft'>): DashboardExpiringItem {
  const date = new Date(Date.UTC(2026, 9, 3 + item.daysLeft)).toISOString().slice(0, 10);
  const severity = item.daysLeft <= 7 ? 'critical' : item.daysLeft <= 30 ? 'warning' : 'upcoming';
  return { fieldKey: 'certificates', itemId: null, kind: 'certificate', expiresOn: date, severity, owner: null, contact: null, ...item };
}

export function reviewItem(item: Partial<DashboardReviewItem> & Pick<DashboardReviewItem, 'record' | 'ageDays' | 'cycleDays'>): DashboardReviewItem {
  const from = new Date(Date.UTC(2026, 9, 3 - item.ageDays)).toISOString().slice(0, 10);
  const due = new Date(Date.UTC(2026, 9, 3 - item.ageDays + item.cycleDays)).toISOString().slice(0, 10);
  const overdue = item.ageDays > item.cycleDays;
  return {
    owner: null,
    lastReviewedAt: `${from}T15:00:00Z`,
    countedFrom: from,
    nextReviewDue: due,
    overdueDays: overdue ? item.ageDays - item.cycleDays : null,
    dueInDays: overdue ? null : item.cycleDays - item.ageDays,
    ...item,
  };
}

export const expiringItems: DashboardExpiringItem[] = [
  expiring({ record: managementConsole, kind: 'certificate', name: 'keystone-mgmt.corp.riverton.example', daysLeft: 6, owner: 'Ana Okafor' }),
  expiring({ record: harbor, name: 'harbor.riverton.example (TLS)', daysLeft: 12, owner: 'Dana Whitfield', contact: 'HRIS Team' }),
  expiring({ record: feed, kind: 'secret', fieldKey: 'secrets', name: 'svc_harbor_sftp', daysLeft: 28, owner: 'Dana Whitfield', contact: 'HRIS Team' }),
];

export const reviewItems: DashboardReviewItem[] = [
  reviewItem({ record: permit, ageDays: 212, cycleDays: 90, owner: 'Jordan Castillo' }),
  reviewItem({ record: erp, ageDays: 262, cycleDays: 365, lastReviewedAt: null }),
];

export const incompleteItems: DashboardIncompleteItem[] = [
  {
    record: erp,
    gaps: [
      { kind: 'required', fieldKey: 'supportContacts', label: 'Support contacts' },
      { kind: 'ownerEmail', fieldKey: null, label: null },
      { kind: 'knowledge', fieldKey: null, label: null },
    ],
  },
  { record: keystone, gaps: [{ kind: 'knowledge', fieldKey: null, label: null }] },
];

export const recentItems: DashboardRecentItem[] = [
  { record: harbor, at: '2026-09-30T15:00:00Z', change: 'Changed Certificates and secrets' },
  { record: feed, at: '2026-09-28T15:00:00Z', change: 'Changed Transfer settings' },
];

/** The dashboard as GET dashboard answers it, every panel on its first page of 5. */
export function dashboard(overrides: Partial<DashboardResponse> = {}): DashboardResponse {
  return {
    today: TODAY,
    mine: false,
    email: 'marcus.lee@riverton.example',
    systems: 7,
    expiring: { items: expiringItems, total: expiringItems.length, page: 1, pageSize: 5 },
    review: { items: reviewItems, total: reviewItems.length, page: 1, pageSize: 5 },
    incomplete: { items: incompleteItems, total: incompleteItems.length, page: 1, pageSize: 5 },
    recent: { items: recentItems, total: recentItems.length, page: 1, pageSize: 5 },
    ...overrides,
  };
}

/** A dashboard with nothing in any panel. */
export function emptyDashboard(overrides: Partial<DashboardResponse> = {}): DashboardResponse {
  const none = { items: [], total: 0, page: 1, pageSize: 5 };
  return dashboard({ expiring: none, review: none, incomplete: none, recent: none, ...overrides });
}
~~~~

Create `client/src/app/dashboard/dashboard-view.spec.ts`:

~~~~ts
import type { LookupValue } from '../api/types';
import {
  CHANGES,
  ITEMS,
  RECORDS,
  cycleText,
  expiringView,
  gapView,
  gaps,
  longDay,
  pageItems,
  pageSub,
  position,
  recentView,
  recordLink,
  reviewView,
} from './dashboard-view';
import { NOW, erp, expiring, feed, harbor, keystone, permit, reviewItem } from './testing';

const lookup = (code: string, reviewCycleDays: number | null, isActive = true): LookupValue => ({ code, label: code, sortOrder: 10, isActive, reviewCycleDays, inverseLabel: null });

describe('dashboard view', () => {
  it('says the day and what the panels cover', () => {
    expect(longDay('2026-10-03')).toBe('Saturday, October 3, 2026');
    expect(pageSub(12, false, false)).toBe('What needs attention across 12 systems, most urgent first.');
    expect(pageSub(1, false, false)).toBe('What needs attention across 1 system, most urgent first.');
    expect(pageSub(2, true, false)).toBe('What needs attention on the 2 systems you own or support, most urgent first.');
    expect(pageSub(12, false, true)).toBe('Nothing needs attention right now.');
  });

  it('says the review cycles as the sample does, grouping classes with the same cycle', () => {
    expect(cycleText([lookup('A', 90), lookup('B', 180), lookup('C', 365), lookup('D', 365), lookup('X', null), lookup('Z', 30, false)])).toBe(
      'Review cycle by class: A 90 days · B 180 · C and D 365',
    );
    expect(cycleText([])).toBe('');
  });

  it('counts a panel’s rows, with the range once there are pages', () => {
    expect(position(8, 1, 5, ITEMS)).toBe('1–5 of 8 items');
    expect(position(8, 2, 5, ITEMS)).toBe('6–8 of 8 items');
    expect(position(3, 1, 5, RECORDS)).toBe('3 records');
    expect(position(1, 1, 5, CHANGES)).toBe('1 change');
    expect(position(1234, 3, 50, ITEMS)).toBe('101–150 of 1,234 items');
  });

  it('shortens long runs of pages to the first, the last and those around this one', () => {
    expect(pageItems(1, 3)).toEqual([1, 2, 3]);
    expect(pageItems(5, 12)).toEqual([1, null, 4, 5, 6, null, 12]);
    expect(pageItems(1, 12)).toEqual([1, 2, null, 12]);
  });

  it('links a record to its own page', () => {
    expect(recordLink(harbor)).toEqual(['/systems', harbor.id]);
    expect(recordLink(feed)).toEqual(['/components', feed.id]);
  });

  it('tags an expiring item by how soon it comes, and says a past one’s age', () => {
    const certificate = expiringView(expiring({ record: harbor, name: 'harbor', daysLeft: 12 }));
    const secret = expiringView(expiring({ record: feed, kind: 'secret', name: 'svc_harbor_sftp', daysLeft: 0 }));
    const past = expiringView(expiring({ record: harbor, kind: 'secret', name: 'svc_gis_publish', daysLeft: -3 }));
    const date = expiringView(expiring({ record: harbor, kind: 'date', name: 'Renewal date', daysLeft: 59 }));

    expect(certificate).toEqual({
      tag: { key: 'Warning', days: 12, tone: 'warn', spoken: '12 days left' },
      kind: 'Certificate',
      icon: 'cert',
      plain: false,
      dateLabel: 'Expires',
      date: 'Oct 15, 2026',
      ago: null,
    });
    expect([secret.tag, secret.icon]).toEqual([{ key: 'Critical', days: 0, tone: 'crit', spoken: 'expires today' }, 'key']);
    expect([past.tag, past.dateLabel, past.ago]).toEqual([{ key: 'Expired', days: 3, tone: 'crit', spoken: 'expired 3 days ago' }, 'Expired', '3 days ago']);
    expect([date.tag.key, date.tag.tone, date.kind, date.icon, date.plain, date.dateLabel]).toEqual(['Upcoming', '', 'Watched date', 'cal', true, 'Date']);
  });

  it('tags a review by how overdue it is, or its age, and draws the age against the cycle', () => {
    const overdue = reviewView(reviewItem({ record: permit, ageDays: 212, cycleDays: 90 }));
    const young = reviewView(reviewItem({ record: harbor, ageDays: 41, cycleDays: 90 }));
    const never = reviewView(reviewItem({ record: erp, ageDays: 262, cycleDays: 365, lastReviewedAt: null }));
    const dueToday = reviewView(reviewItem({ record: harbor, ageDays: 90, cycleDays: 90 }));
    const part = reviewView(reviewItem({ record: feed, ageDays: 100, cycleDays: 90 }));

    expect(overdue).toEqual({
      tag: { key: 'Overdue', days: 122, tone: 'crit', spoken: '122 days overdue' },
      sub: '122 days overdue',
      reviewed: 'Mar 5, 2026',
      never: false,
      fill: 100,
      cycle: (90 / 212) * 100,
      over: true,
    });
    expect([young.tag, young.sub, young.fill, young.cycle, young.over]).toEqual([
      { key: 'Age', days: 41, tone: '', spoken: 'not reviewed in 41 days' },
      'Due Nov 21, 2026 · in 49 days',
      (41 / 90) * 100,
      100,
      false,
    ]);
    expect([never.reviewed, never.never, never.sub]).toEqual(['Never · added Jan 14, 2026', true, 'Due Jan 14, 2027 · in 103 days']);
    expect(dueToday.sub).toBe('Due today');
    expect(part.sub).toBe('Component of Harbor HR · 10 days overdue');
  });

  it('says what each gap is and how an editor fills it', () => {
    expect(gapView({ kind: 'required', fieldKey: 'supportContacts', label: 'Support contacts' }, erp)).toEqual({
      tag: 'Required',
      tone: 'stag--outline-crit',
      lead: '“Support contacts”',
      strong: false,
      rest: 'is empty.',
      action: 'Add support contacts',
      link: ['/systems', erp.id, 'edit'],
      fragment: null,
    });
    expect(gapView({ kind: 'required', fieldKey: 'serviceNowCi', label: 'ServiceNow CI' }, erp).action).toBe('Add ServiceNow CI');
    expect(gapView({ kind: 'required', fieldKey: 'schedule', label: 'Schedule' }, feed).link).toEqual(['/components', feed.id, 'edit']);
    expect(gapView({ kind: 'ownerEmail', fieldKey: null, label: null }, erp)).toMatchObject({ tag: 'Owner email', lead: 'No owner email,', strong: true, rest: 'so its owner gets no reminders.', action: 'Add an owner' });
    expect(gapView({ kind: 'knowledge', fieldKey: null, label: null }, keystone)).toMatchObject({
      tag: 'Knowledge',
      tone: 'stag--quiet',
      lead: 'No knowledge entries.',
      action: 'Add the first entry',
      link: ['/systems', keystone.id],
      fragment: 'sec-panel-knowledge',
    });
    expect([gaps(1), gaps(3)]).toEqual(['1 gap', '3 gaps']);
  });

  it('says when a recent change was, and a component’s under its system', () => {
    expect(recentView({ record: harbor, at: '2026-09-30T15:00:00Z', change: 'Changed Environments' }, NOW)).toEqual({
      what: 'Changed Environments',
      when: '3 days ago',
      title: 'Sep 30, 2026',
    });
    expect(recentView({ record: feed, at: NOW.toISOString(), change: 'Created' }, NOW)).toMatchObject({ what: 'Harbor HR › Created', when: 'today' });
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -oE "^✘ \[ERROR\] [^[]+" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] Could not resolve "./dashboard-view"
✘ [ERROR] TS2305: Module '"../api/types"' has no exported member 'DashboardExpiringItem'. 
✘ [ERROR] TS2305: Module '"../api/types"' has no exported member 'DashboardIncompleteItem'. 
✘ [ERROR] TS2305: Module '"../api/types"' has no exported member 'DashboardRecentItem'. 
~~~~

- [ ] **Step 3: The preferences, the types, the icon and the view**

In `client/src/app/api/types.ts`, replace:

~~~~ts
export type QuickSearchResponse = Schemas['QuickSearchResponse'];
export type QuickHost = Schemas['QuickHostResponse'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
export const apiBase = '/api/v1';
~~~~

with:

~~~~ts
export type QuickSearchResponse = Schemas['QuickSearchResponse'];
export type QuickHost = Schemas['QuickHostResponse'];

/** The dashboard (`GET dashboard`): four panels, each a page of rows with how many there are in all. */
export type DashboardResponse = Schemas['DashboardResponse'];
export type DashboardRecordSummary = Schemas['DashboardRecordSummary'];
export type DashboardExpiringItem = Schemas['DashboardExpiringItem'];
export type DashboardReviewItem = Schemas['DashboardReviewItem'];
export type DashboardIncompleteItem = Schemas['DashboardIncompleteItem'];
export type DashboardGap = Schemas['DashboardGap'];
export type DashboardRecentItem = Schemas['DashboardRecentItem'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
export const apiBase = '/api/v1';
~~~~

In `client/src/app/preferences/preferences.service.ts`, replace:

~~~~ts

export type Theme = 'system' | 'light' | 'dark';

/** The lists whose page size is remembered, by their key in `pageSizes`. */
export type ListKey = 'systems' | 'knowledge' | 'search';

/** A user's preferences as the API stores them: `theme`, `pageSizes` and any key a later client adds. */
export type Preferences = Record<string, unknown>;
~~~~

with:

~~~~ts

export type Theme = 'system' | 'light' | 'dark';

/** The dashboard's panels, by their key in `pageSizes` (sub-project 5 spec 3 "5a": `pageSizes.dashboard.*`). */
export type DashboardPanelKey = 'dashboard.expiring' | 'dashboard.review' | 'dashboard.incomplete' | 'dashboard.recent';

/** The lists whose page size is remembered, by their key in `pageSizes`. */
export type ListKey = 'systems' | 'knowledge' | 'search' | DashboardPanelKey;

/** A user's preferences as the API stores them: `theme`, `pageSizes` and any key a later client adds. */
export type Preferences = Record<string, unknown>;
~~~~

In `client/src/app/preferences/preferences.service.ts`, replace:

~~~~ts
export const SAVE_DELAY_MS = 400;

export const DEFAULT_PAGE_SIZE = 25;

/**
 * The signed-in user's preferences (spec 4.5, sub-project 2 spec 4). They are read from `me/preferences` as soon as the
~~~~

with:

~~~~ts
export const SAVE_DELAY_MS = 400;

export const DEFAULT_PAGE_SIZE = 25;

/** The longest review threshold the dashboard takes, in days (ten years). */
export const MAX_REVIEW_THRESHOLD_DAYS = 3650;

/**
 * The signed-in user's preferences (spec 4.5, sub-project 2 spec 4). They are read from `me/preferences` as soon as the
~~~~

In `client/src/app/preferences/preferences.service.ts`, replace:

~~~~ts
    const pageSizes = { ...asObject(server['pageSizes']), ...asObject(local['pageSizes']) };
    return { ...server, ...local, ...(Object.keys(pageSizes).length > 0 ? { pageSizes } : {}) };
  });

  private loadedFor: string | null = null;
  private loaded = false;
~~~~

with:

~~~~ts
    const pageSizes = { ...asObject(server['pageSizes']), ...asObject(local['pageSizes']) };
    return { ...server, ...local, ...(Object.keys(pageSizes).length > 0 ? { pageSizes } : {}) };
  });

  /**
   * Whether this user's preferences have been read (or reading them failed, so the defaults apply): screens that start
   * from a preference, such as the dashboard's Only mine, wait for it rather than ask twice.
   */
  readonly ready = signal(false);

  private loadedFor: string | null = null;
  private loaded = false;
~~~~

In `client/src/app/preferences/preferences.service.ts`, replace:

~~~~ts
    });
  }

  /** The remembered page size of a list, or the default when there is none (or it isn't a usable number). */
  pageSize(list: ListKey): number {
    const size = asObject(this.stored()['pageSizes'])[list];
    return typeof size === 'number' && Number.isInteger(size) && size >= 1 && size <= 200 ? size : DEFAULT_PAGE_SIZE;
  }

  setTheme(theme: Theme): void {
~~~~

with:

~~~~ts
    });
  }

  /** The dashboard's "Only mine" (`dashboard.mine`): off unless it was turned on. */
  readonly dashboardMine = computed(() => this.stored()['dashboard.mine'] === true);

  /**
   * The dashboard's review threshold (`dashboard.reviewThresholdDays`): records not reviewed in this many days also need
   * review. 0, off, unless it is a whole number of days from 1 to 3,650.
   */
  readonly reviewThresholdDays = computed(() => {
    const days = this.stored()['dashboard.reviewThresholdDays'];
    return typeof days === 'number' && Number.isInteger(days) && days >= 1 && days <= MAX_REVIEW_THRESHOLD_DAYS ? days : 0;
  });

  /** The remembered page size of a list, or `fallback` when there is none (or it isn't a usable number). */
  pageSize(list: ListKey, fallback = DEFAULT_PAGE_SIZE): number {
    const size = asObject(this.stored()['pageSizes'])[list];
    return typeof size === 'number' && Number.isInteger(size) && size >= 1 && size <= 200 ? size : fallback;
  }

  setTheme(theme: Theme): void {
~~~~

In `client/src/app/preferences/preferences.service.ts`, replace:

~~~~ts

  setPageSize(list: ListKey, size: number): void {
    this.change({ pageSizes: { ...asObject(this.local()['pageSizes']), [list]: size } });
  }

  /** Reads the signed-in user's preferences. Never fails: without them the defaults apply. */
~~~~

with:

~~~~ts

  setPageSize(list: ListKey, size: number): void {
    this.change({ pageSizes: { ...asObject(this.local()['pageSizes']), [list]: size } });
  }

  setDashboardMine(on: boolean): void {
    this.change({ 'dashboard.mine': on });
  }

  /** 0 turns the threshold off. */
  setReviewThresholdDays(days: number): void {
    this.change({ 'dashboard.reviewThresholdDays': days });
  }

  /** Reads the signed-in user's preferences. Never fails: without them the defaults apply. */
~~~~

In `client/src/app/preferences/preferences.service.ts`, replace:

~~~~ts
      }
    } catch {
      // The defaults apply; the next save reads them again first.
    }
  }

~~~~

with:

~~~~ts
      }
    } catch {
      // The defaults apply; the next save reads them again first.
    } finally {
      if (this.loadedFor === user.id) {
        this.ready.set(true);
      }
    }
  }

~~~~

In `client/src/app/preferences/preferences.service.ts`, replace:

~~~~ts
    this.timer = undefined;
    this.loadedFor = null;
    this.loaded = false;
    this.server.set({});
    this.local.set({});
  }
~~~~

with:

~~~~ts
    this.timer = undefined;
    this.loadedFor = null;
    this.loaded = false;
    this.ready.set(false);
    this.server.set({});
    this.local.set({});
  }
~~~~

In `client/src/app/shared/icon.ts`, replace:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type IconName =
  | 'alert' | 'archive' | 'arrow' | 'bold' | 'book' | 'cert' | 'check' | 'chev' | 'chevl' | 'clock' | 'code' | 'copy' | 'dash'
  | 'db' | 'dn' | 'down' | 'download' | 'edit' | 'export' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'image'
  | 'info' | 'italic' | 'key' | 'layers' | 'link' | 'list' | 'lock' | 'logout' | 'monitor' | 'moon' | 'olist' | 'palette' | 'paper' | 'plus'
  | 'retry' | 'search' | 'server' | 'sun' | 'systems' | 'template' | 'trash' | 'unlink' | 'up' | 'upload' | 'user' | 'x' | 'zip';
~~~~

with:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type IconName =
  | 'alert' | 'archive' | 'arrow' | 'bold' | 'book' | 'cal' | 'cert' | 'check' | 'chev' | 'chevl' | 'clock' | 'code' | 'copy' | 'dash'
  | 'db' | 'dn' | 'down' | 'download' | 'edit' | 'export' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'image'
  | 'info' | 'italic' | 'key' | 'layers' | 'link' | 'list' | 'lock' | 'logout' | 'monitor' | 'moon' | 'olist' | 'palette' | 'paper' | 'plus'
  | 'retry' | 'search' | 'server' | 'sun' | 'systems' | 'template' | 'trash' | 'unlink' | 'up' | 'upload' | 'user' | 'x' | 'zip';
~~~~

In `client/src/app/shared/icon.ts`, replace:

~~~~ts
        @case ('arrow') { <svg:path d="M4 12h15M13 6l6 6-6 6"/> }
        @case ('bold') { <svg:path d="M7 4h6a4 4 0 0 1 0 8H7zM7 12h7a4 4 0 0 1 0 8H7z"/> }
        @case ('book') { <svg:path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><svg:path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/><svg:path d="M9 7h6"/> }
        @case ('cert') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M7 8h10M7 11.5h5"/><svg:circle cx="16" cy="14" r="2.5"/><svg:path d="M14.5 16l-.5 4.5 2-1 2 1-.5-4.5"/> }
        @case ('check') { <svg:path d="M5 12.5l4.5 4.5L19 7.5"/> }
        @case ('chev') { <svg:path d="M9 6l6 6-6 6"/> }
~~~~

with:

~~~~ts
        @case ('arrow') { <svg:path d="M4 12h15M13 6l6 6-6 6"/> }
        @case ('bold') { <svg:path d="M7 4h6a4 4 0 0 1 0 8H7zM7 12h7a4 4 0 0 1 0 8H7z"/> }
        @case ('book') { <svg:path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><svg:path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/><svg:path d="M9 7h6"/> }
        @case ('cal') { <svg:rect x="3.5" y="5" width="17" height="15" rx="1"/><svg:path d="M3.5 10h17M8 3v4M16 3v4"/> }
        @case ('cert') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M7 8h10M7 11.5h5"/><svg:circle cx="16" cy="14" r="2.5"/><svg:path d="M14.5 16l-.5 4.5 2-1 2 1-.5-4.5"/> }
        @case ('check') { <svg:path d="M5 12.5l4.5 4.5L19 7.5"/> }
        @case ('chev') { <svg:path d="M9 6l6 6-6 6"/> }
~~~~

Create `client/src/app/dashboard/dashboard-view.ts`:

~~~~ts
import type { DashboardExpiringItem, DashboardGap, DashboardRecentItem, DashboardRecordSummary, DashboardReviewItem, LookupValue } from '../api/types';
import { ago, daysAgo, daysFrom, formatDay, formatMoment } from '../shared/dates';
import type { IconName } from '../shared/icon';

/**
 * How the dashboard (sub-project 5 spec 3 "5a"; the approved sample dashboard.html) says what the API gives it: each
 * row's tag, words and links, the panels' feet and empty states. Pure functions, so the panels only lay them out.
 */

/** Rows per page each panel offers; 5 unless the person chose another (saved as `pageSizes.dashboard.*`). */
export const PANEL_SIZES: readonly number[] = [5, 10, 25, 50];
export const DEFAULT_PANEL_SIZE = 5;

/** The largest page GET dashboard serves; a larger size remembered (preferences allow 200) is cut to it. */
export const MAX_PANEL_SIZE = 100;

/** "Also show records not reviewed in": off, or one of these numbers of days or more. */
export const THRESHOLDS: readonly number[] = [0, 30, 60, 90, 180, 365];

/** What a panel's rows are called in its foot and pager. */
export interface Noun {
  readonly one: string;
  readonly many: string;
}

export const ITEMS: Noun = { one: 'item', many: 'items' };
export const RECORDS: Noun = { one: 'record', many: 'records' };
export const CHANGES: Noun = { one: 'change', many: 'changes' };

/** A dark days tag: its word above the number of days ("CRITICAL 6d"), and what a screen reader hears after the row's start. */
export interface DaysTag {
  readonly key: string;
  readonly days: number;
  readonly tone: 'crit' | 'warn' | '';
  readonly spoken: string;
}

/** A record's page: `/systems/{id}` or `/components/{id}`. */
export function recordLink(record: { readonly id: string; readonly kind: DashboardRecordSummary['kind'] }): string[] {
  return [record.kind === 'system' ? '/systems' : '/components', record.id];
}

/** A record's edit page. */
export function editLink(record: DashboardRecordSummary): string[] {
  return [...recordLink(record), 'edit'];
}

/** A record's system's page. */
export function systemLink(record: DashboardRecordSummary): string[] {
  return ['/systems', record.systemId];
}

/** "1 day", "6 days". */
export function days(n: number): string {
  return n === 1 ? '1 day' : `${n} days`;
}

/** The page head's date line: "Saturday, October 3, 2026", for the API's UTC day. */
export function longDay(day: string): string {
  return new Intl.DateTimeFormat('en-US', { weekday: 'long', month: 'long', day: 'numeric', year: 'numeric', timeZone: 'UTC' }).format(new Date(`${day}T00:00:00Z`));
}

/** The line under the title: what the panels cover. */
export function pageSub(systems: number, mine: boolean, nothing: boolean): string {
  if (nothing) {
    return 'Nothing needs attention right now.';
  }

  const count = systems === 1 ? '1 system' : `${systems.toLocaleString('en-US')} systems`;
  return mine ? `What needs attention on the ${count} you own or support, most urgent first.` : `What needs attention across ${count}, most urgent first.`;
}

/** "Review cycle by class: A 90 days · B 180 · C and D 365", from the classes' cycles (none without any). */
export function cycleText(classes: readonly LookupValue[]): string {
  const groups = new Map<number, string[]>();
  for (const c of classes) {
    if (c.isActive && c.reviewCycleDays !== null) {
      groups.set(c.reviewCycleDays, [...(groups.get(c.reviewCycleDays) ?? []), c.code]);
    }
  }

  const parts = [...groups].map(([n, codes], i) => `${codes.length > 1 ? `${codes.slice(0, -1).join(', ')} and ${codes.at(-1)}` : codes[0]} ${i === 0 ? days(n) : n}`);
  return parts.length > 0 ? `Review cycle by class: ${parts.join(' · ')}` : '';
}

/** A foot's position: "1–5 of 8 items" when there are pages, otherwise "3 items", "1 item". */
export function position(total: number, page: number, pageSize: number, noun: Noun): string {
  if (total <= pageSize) {
    return `${total.toLocaleString('en-US')} ${total === 1 ? noun.one : noun.many}`;
  }

  const from = (page - 1) * pageSize + 1;
  const to = Math.min(total, page * pageSize);
  return `${from.toLocaleString('en-US')}–${to.toLocaleString('en-US')} of ${total.toLocaleString('en-US')} ${noun.many}`;
}

/** The page buttons to show: every page up to 7, otherwise the first, the last and those around this one, null for a gap. */
export function pageItems(page: number, pages: number): (number | null)[] {
  if (pages <= 7) {
    return Array.from({ length: pages }, (_, i) => i + 1);
  }

  const shown = [...new Set([1, pages, page - 1, page, page + 1])].filter((n) => n >= 1 && n <= pages).sort((a, b) => a - b);
  return shown.flatMap((n, i) => (i > 0 && n - shown[i - 1]! > 1 ? [null, n] : [n]));
}

/** An expiring row as the panel shows it. */
export interface ExpiringView {
  readonly tag: DaysTag;
  readonly kind: string;
  readonly icon: IconName;
  /** A watched date's name is its field's label, so it isn't set in the monospaced face. */
  readonly plain: boolean;
  readonly dateLabel: string;
  readonly date: string;
  /** "3 days ago" under the date of something already past. */
  readonly ago: string | null;
}

export function expiringView(item: DashboardExpiringItem): ExpiringView {
  const past = item.daysLeft < 0;
  const key = past ? 'Expired' : { critical: 'Critical', warning: 'Warning', upcoming: 'Upcoming' }[item.severity];
  const spoken = past ? `expired ${daysAgo(-item.daysLeft)}` : item.daysLeft === 0 ? 'expires today' : `${days(item.daysLeft)} left`;
  return {
    tag: { key, days: Math.abs(item.daysLeft), tone: item.severity === 'critical' ? 'crit' : item.severity === 'warning' ? 'warn' : '', spoken },
    kind: { certificate: 'Certificate', secret: 'Secret', date: 'Watched date' }[item.kind],
    icon: ({ certificate: 'cert', secret: 'key', date: 'cal' } as const)[item.kind],
    plain: item.kind === 'date',
    dateLabel: past ? 'Expired' : item.kind === 'date' ? 'Date' : 'Expires',
    date: formatDay(item.expiresOn),
    ago: past ? daysAgo(-item.daysLeft) : null,
  };
}

/** A review row as the panel shows it, with its age drawn against its cycle. */
export interface ReviewView {
  readonly tag: DaysTag;
  readonly sub: string;
  readonly reviewed: string;
  readonly never: boolean;
  /** The gauge: how full (percent of the longer of age and cycle), where the cycle's tick is, and whether it's past. */
  readonly fill: number;
  readonly cycle: number;
  readonly over: boolean;
}

export function reviewView(item: DashboardReviewItem): ReviewView {
  const overdue = item.overdueDays !== null;
  const tag: DaysTag = overdue
    ? { key: 'Overdue', days: item.overdueDays!, tone: 'crit', spoken: `${days(item.overdueDays!)} overdue` }
    : { key: 'Age', days: item.ageDays, tone: '', spoken: `not reviewed in ${days(item.ageDays)}` };
  const due = overdue
    ? `${days(item.overdueDays!)} overdue`
    : item.dueInDays === 0
      ? 'Due today'
      : `Due ${formatDay(item.nextReviewDue)} · ${item.dueInDays === 1 ? 'tomorrow' : `in ${days(item.dueInDays!)}`}`;
  const longer = Math.max(item.ageDays, item.cycleDays, 1);
  return {
    tag,
    sub: item.record.kind === 'component' ? `Component of ${item.record.systemName} · ${due}` : due,
    reviewed: item.lastReviewedAt ? formatDay(item.countedFrom) : `Never · added ${formatDay(item.countedFrom)}`,
    never: item.lastReviewedAt === null,
    fill: (item.ageDays / longer) * 100,
    cycle: (item.cycleDays / longer) * 100,
    over: item.ageDays > item.cycleDays,
  };
}

/** One gap of an Incomplete row: its tag, what it says, and the editor's way to fix it. */
export interface GapView {
  readonly tag: string;
  readonly tone: 'stag--outline-crit' | 'stag--outline-warn' | 'stag--quiet';
  /** What is missing: the field's name in quotes for a required field, "No owner email," (bold, before why it matters). */
  readonly lead: string;
  readonly strong: boolean;
  readonly rest: string;
  readonly action: string;
  readonly link: string[];
  readonly fragment: string | null;
}

export function gapView(gap: DashboardGap, record: DashboardRecordSummary): GapView {
  switch (gap.kind) {
    case 'required':
      return {
        tag: 'Required',
        tone: 'stag--outline-crit',
        lead: `“${gap.label ?? gap.fieldKey}”`,
        strong: false,
        rest: 'is empty.',
        action: `Add ${lowerFirst(gap.label ?? gap.fieldKey ?? 'it')}`,
        link: editLink(record),
        fragment: null,
      };
    case 'ownerEmail':
      return { tag: 'Owner email', tone: 'stag--outline-warn', lead: 'No owner email,', strong: true, rest: 'so its owner gets no reminders.', action: 'Add an owner', link: editLink(record), fragment: null };
    default:
      return {
        tag: 'Knowledge',
        tone: 'stag--quiet',
        lead: 'No knowledge entries.',
        strong: false,
        rest: '',
        action: 'Add the first entry',
        link: recordLink(record),
        fragment: 'sec-panel-knowledge',
      };
  }
}

/** "1 gap", "3 gaps". */
export function gaps(n: number): string {
  return n === 1 ? '1 gap' : `${n} gaps`;
}

/**
 * A recent change as the panel shows it: what changed (under its system, for a component) and how long ago, in UTC days
 * as the rest of the dashboard counts them (the day line is the API's UTC day).
 */
export function recentView(item: DashboardRecentItem, now: Date): { readonly what: string; readonly when: string; readonly title: string } {
  return {
    what: item.record.kind === 'component' ? `${item.record.systemName} › ${item.change}` : item.change,
    when: ago(Math.max(0, -daysFrom(now, item.at))),
    title: formatMoment(item.at),
  };
}

/** "Support contacts" → "support contacts"; a label with other capitals ("ServiceNow CI") is kept as it is. */
function lowerFirst(label: string): string {
  return /^.[^A-Z]*$/.test(label) ? label.charAt(0).toLowerCase() + label.slice(1) : label;
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
~~~~

Expected:

~~~~text
      Tests  750 passed (750)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/api/types.ts client/src/app/dashboard/dashboard-view.ts client/src/app/preferences/preferences.service.ts client/src/app/shared/icon.ts
git add client/src/app/dashboard/dashboard-view.spec.ts client/src/app/dashboard/testing.ts client/src/app/preferences/preferences.service.spec.ts
git commit -q -F - <<'EOF'
feat(client): the dashboard's preferences (Only mine, the review threshold, each panel's page size) and how its rows read

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 8: The dashboard, the start page

Decisions 91 to 93. `/` goes to `/dashboard`, which loads `DashboardPage` when first opened (the rail's Dashboard item was already a link). The page is the approved sample: the day, "Work queue" and what needs attention; Only mine as a switch plate (turned off with a note for an account without an email, and remembered); New system for Editors; and four panels, each a component of its own (`ExpiringPanel`, `ReviewPanel`, `IncompletePanel`, `RecentPanel`, so each stays inside the 4 kB component style budget) with its empty state (`PanelEmpty`) and its foot (`PanelFoot`: which rows, the pages, rows per page). One `httpResource` asks `GET dashboard` once the preferences are ready, and the page keeps the last answer on screen while the next loads; a failure says so with Try again. Acknowledge comes with 5b. The sample's size tokens join `tokens.css`. The end-to-end tests that expected the Systems list after signing in change in Task 9.

**Files:**
- Create: `client/src/app/dashboard/dashboard-page.html`, `client/src/app/dashboard/dashboard-page.ts`, `client/src/app/dashboard/expiring-panel.ts`, `client/src/app/dashboard/incomplete-panel.ts`, `client/src/app/dashboard/panel-empty.ts`, `client/src/app/dashboard/panel-foot.ts`, `client/src/app/dashboard/recent-panel.ts`, `client/src/app/dashboard/review-panel.ts`
- Modify: `client/src/app/app.routes.ts`, `client/src/styles/tokens.css`
- Test: `client/src/app/dashboard/dashboard-page.spec.ts`, `client/src/app/dashboard/panel-foot.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/dashboard/panel-foot.spec.ts`:

~~~~ts
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { words } from '../testing';
import { ITEMS } from './dashboard-view';
import { PanelFoot } from './panel-foot';

@Component({
  imports: [PanelFoot],
  template: `<app-panel-foot [total]="total()" [page]="page()" [pageSize]="size()" [noun]="noun" (pageChange)="page.set($event)" (pageSizeChange)="size.set($event)" />`,
})
class Host {
  readonly total = signal(8);
  readonly page = signal(1);
  readonly size = signal(5);
  readonly noun = ITEMS;
}

describe('PanelFoot', () => {
  async function render(total = 8) {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.total.set(total);
    await fixture.whenStable();
    return { fixture, foot: fixture.nativeElement as HTMLElement };
  }

  it('says which rows are shown, and pages when there is more than one', async () => {
    const { foot } = await render();

    expect(words(foot.querySelector('.pfoot__pos'))).toBe('1–5 of 8 items');
    expect(foot.querySelector('.pager')?.getAttribute('aria-label')).toBe('Pages of items');
    expect([...foot.querySelectorAll('.pager button')].map((b) => b.getAttribute('aria-label'))).toEqual(['Previous page', 'Page 1', 'Page 2', 'Next page']);
    expect(foot.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe('1');
    expect(foot.querySelector('select')?.getAttribute('aria-label')).toBe('Items per page');
    expect([...foot.querySelectorAll('option')].map((o) => o.textContent?.trim())).toEqual(['5', '10', '25', '50']);
  });

  it('has no pages for one page of rows', async () => {
    const { foot } = await render(3);

    expect(words(foot.querySelector('.pfoot__pos'))).toBe('3 items');
    expect(foot.querySelector('.pager')).toBeNull();
  });

  it('moves to a page, keeping the focus on Next while it can still be used, and changes the page size', async () => {
    const { fixture, foot } = await render(12);

    foot.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.click();
    await fixture.whenStable();
    expect(fixture.componentInstance.page()).toBe(2);
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Next page');

    foot.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.click();
    await fixture.whenStable();
    expect(fixture.componentInstance.page()).toBe(3);
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Page 3');

    const select = foot.querySelector('select')!;
    select.value = '25';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(fixture.componentInstance.size()).toBe(25);
  });
});
~~~~

Create `client/src/app/dashboard/dashboard-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { DashboardResponse, LookupValue, MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { DashboardPage } from './dashboard-page';
import { ERP, KEYSTONE, NOW, dashboard, emptyDashboard } from './testing';

const editor: MeResponse = { id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] };
const reader: MeResponse = { id: 'u-2', userName: 'pr', displayName: 'Priya Raman', roles: ['Reader'] };
const lookup = (code: string, reviewCycleDays: number): LookupValue => ({ code, label: code, sortOrder: 10, isActive: true, reviewCycleDays, inverseLabel: null });
const classes = [lookup('A', 90), lookup('B', 180), lookup('C', 365), lookup('D', 365)];

describe('DashboardPage', () => {
  const user = signal<MeResponse | null>(editor);
  const ready = signal(true);
  const mine = signal(false);
  const threshold = signal(0);
  const sizes = signal<Record<string, number>>({});
  const setDashboardMine = vi.fn();
  const setReviewThresholdDays = vi.fn();
  const setPageSize = vi.fn();
  const show = vi.fn();
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
    user.set(editor);
    ready.set(true);
    mine.set(false);
    threshold.set(0);
    sizes.set({});
    for (const spy of [setDashboardMine, setReviewThresholdDays, setPageSize, show]) {
      spy.mockClear();
    }

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user } },
        {
          provide: PreferencesService,
          useValue: {
            ready,
            dashboardMine: mine,
            reviewThresholdDays: threshold,
            pageSize: (key: string, fallback: number) => sizes()[key] ?? fallback,
            setDashboardMine,
            setReviewThresholdDays,
            setPageSize,
          },
        },
        { provide: LookupsService, useValue: { values: (category: string) => (category === 'SystemClass' ? classes : []) } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function request(): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/dashboard');
  }

  /** What a request asked for, as "name=value" pairs. */
  function asked(r: TestRequest): Record<string, string> {
    return Object.fromEntries(r.request.params.keys().map((key) => [key, r.request.params.get(key)!]));
  }

  async function render(answer: DashboardResponse = dashboard()) {
    const fixture = TestBed.createComponent(DashboardPage);
    TestBed.tick();
    request().flush(answer);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const panel = (page: HTMLElement, title: string) => [...page.querySelectorAll<HTMLElement>('section.panel')].find((p) => words(p.querySelector('.panel__title')) === title)!;
  const rows = (section: HTMLElement) => [...section.querySelectorAll('tbody tr, .ilist > li, .recent > li')].map((row) => words(row));

  it('waits for the person’s preferences, then asks for the dashboard with them', async () => {
    ready.set(false);
    mine.set(true);
    threshold.set(180);
    sizes.set({ 'dashboard.expiring': 10, 'dashboard.recent': 500 });
    const fixture = TestBed.createComponent(DashboardPage);
    TestBed.tick();
    http.expectNone((r) => r.url === '/api/v1/dashboard');

    ready.set(true);
    TestBed.tick();
    const first = request();
    expect(asked(first)).toEqual({
      mine: 'true',
      reviewThresholdDays: '180',
      expiringPage: '1',
      expiringPageSize: '10',
      reviewPage: '1',
      reviewPageSize: '5',
      incompletePage: '1',
      incompletePageSize: '5',
      recentPage: '1',
      recentPageSize: '100',
    });
    first.flush(dashboard({ mine: true }));
    await fixture.whenStable();
  });

  it('is the sample’s work queue: the day, what needs attention, and the four panels', async () => {
    const { page } = await render();

    expect(words(page.querySelector('.eyebrow'))).toBe('Saturday, October 3, 2026');
    expect(words(page.querySelector('h1'))).toBe('Work queue');
    expect(words(page.querySelector('.page-sub'))).toBe('What needs attention across 7 systems, most urgent first.');
    expect([...page.querySelectorAll('.panel__title')].map((t) => words(t))).toEqual(['Expiring soon', 'Needs review', 'Incomplete', 'Recently updated by you']);

    const expiring = panel(page, 'Expiring soon');
    expect(words(expiring.querySelector('.count'))).toBe('3');
    expect(rows(expiring)).toEqual([
      'Critical 6 d , 6 days left Certificate keystone-mgmt.corp.riverton.example Keystone Access › Management console Oct 9, 2026 Ana Okafor',
      'Warning 12 d , 12 days left Certificate harbor.riverton.example (TLS) Harbor HR Oct 15, 2026 Dana Whitfield HRIS Team',
      'Warning 28 d , 28 days left Secret svc_harbor_sftp Harbor HR › Payroll export feed Oct 31, 2026 Dana Whitfield HRIS Team',
    ]);
    expect(expiring.querySelector('.q-where a')?.getAttribute('href')).toBe(`/systems/${KEYSTONE}`);
    expect(words(expiring.querySelector('.pfoot'))).toContain('3 items');

    const review = panel(page, 'Needs review');
    expect(words(review.querySelector('.panel__meta'))).toBe('Review cycle by class: A 90 days · B 180 · C and D 365');
    expect(rows(review)).toEqual([
      'Overdue 122 d , 122 days overdue A Permit Portal 122 days overdue Jordan Castillo Mar 5, 2026 212 days · cycle 90',
      'Age 262 d , not reviewed in 262 days C Riverton ERP Due Jan 14, 2027 · in 103 days No owner Never · added Jan 14, 2026 262 days · cycle 365',
    ]);
    expect(review.querySelector('.gauge__over')).not.toBeNull();

    const incomplete = panel(page, 'Incomplete');
    expect(rows(incomplete)[0]).toBe(
      'C Riverton ERP 3 gaps Required “Support contacts” is empty. Add support contacts Owner email No owner email, so its owner gets no reminders. Add an owner Knowledge No knowledge entries. Add the first entry',
    );
    expect([...incomplete.querySelectorAll('.gap a')].map((a) => a.getAttribute('href'))).toEqual([
      `/systems/${ERP}/edit`,
      `/systems/${ERP}/edit`,
      `/systems/${ERP}#sec-panel-knowledge`,
      `/systems/${KEYSTONE}#sec-panel-knowledge`,
    ]);

    const recent = panel(page, 'Recently updated by you');
    expect(rows(recent)).toEqual(['A Harbor HR Changed Certificates and secrets 3 days ago', 'Payroll export feed Harbor HR › Changed Transfer settings 5 days ago']);
  });

  it('turns Only mine on, remembers it and asks again, saying whose records those are', async () => {
    const { fixture, page } = await render();
    const sw = page.querySelector<HTMLButtonElement>('#mine-sw')!;
    expect([sw.getAttribute('role'), sw.getAttribute('aria-checked')]).toEqual(['switch', 'false']);

    sw.click();
    TestBed.tick();
    const again = request();
    expect(asked(again)['mine']).toBe('true');
    expect(setDashboardMine).toHaveBeenCalledWith(true);
    again.flush(dashboard({ mine: true, systems: 2 }));
    await fixture.whenStable();

    expect(sw.getAttribute('aria-checked')).toBe('true');
    expect(words(page.querySelector('#mine-who'))).toBe('Records where marcus.lee@riverton.example is the owner or an internal contact');
    expect(words(page.querySelector('.page-sub'))).toBe('What needs attention on the 2 systems you own or support, most urgent first.');
    expect(words(page.querySelector('.panel__meta'))).toBe('Yours: certificates, secrets and watched dates, next 90 days');
  });

  it('turns Only mine off, with a note, for an account without an email', async () => {
    mine.set(true);
    const { page } = await render(dashboard({ email: null, mine: false }));
    const sw = page.querySelector<HTMLButtonElement>('#mine-sw')!;

    expect([sw.getAttribute('aria-checked'), sw.getAttribute('aria-disabled')]).toEqual(['false', 'true']);
    expect(page.querySelector('.mine')?.classList.contains('is-off')).toBe(true);
    expect(words(page.querySelector('#mine-who'))).toBe('Your account has no email address, so VITALS can’t tell which records are yours. An Administrator can add one.');

    sw.click();
    TestBed.tick();
    expect(show).toHaveBeenCalledWith('Only mine needs an email address on your account.');
    expect(setDashboardMine).not.toHaveBeenCalled();
  });

  it('adds records not reviewed in a number of days, remembered, from Needs review’s first page', async () => {
    const { fixture, page } = await render();
    const select = page.querySelector<HTMLSelectElement>('#thr')!;
    expect([...select.options].map((o) => o.text)).toEqual(['Off', '30+ days', '60+ days', '90+ days', '180+ days', '365+ days']);

    select.value = '180';
    select.dispatchEvent(new Event('change'));
    TestBed.tick();
    const again = request();
    expect([asked(again)['reviewThresholdDays'], asked(again)['reviewPage']]).toEqual(['180', '1']);
    expect(setReviewThresholdDays).toHaveBeenCalledWith(180);
    again.flush(dashboard());
    await fixture.whenStable();
    expect(words(page.querySelector('#thr-saved'))).toBe('Saved');
  });

  it('pages each panel on its own, and remembers its page size', async () => {
    const { fixture, page } = await render(dashboard({ expiring: { ...dashboard().expiring, total: 12 } }));

    panel(page, 'Expiring soon').querySelector<HTMLButtonElement>('[aria-label="Page 2"]')!.click();
    TestBed.tick();
    const next = request();
    expect([asked(next)['expiringPage'], asked(next)['reviewPage']]).toEqual(['2', '1']);
    next.flush(dashboard({ expiring: { ...dashboard().expiring, total: 12, page: 2 } }));
    await fixture.whenStable();

    const size = panel(page, 'Incomplete').querySelector<HTMLSelectElement>('select')!;
    size.value = '25';
    size.dispatchEvent(new Event('change'));
    TestBed.tick();
    const bigger = request();
    expect([asked(bigger)['incompletePageSize'], asked(bigger)['expiringPage']]).toEqual(['25', '2']);
    expect(setPageSize).toHaveBeenCalledWith('dashboard.incomplete', 25);
    expect(show).toHaveBeenCalledWith('Rows per page saved for you.');
    bigger.flush(dashboard());
    await fixture.whenStable();
  });

  it('goes to a panel’s last page when its rows went while the person paged', async () => {
    const { fixture, page } = await render(dashboard({ recent: { ...dashboard().recent, total: 12 } }));

    panel(page, 'Recently updated by you').querySelector<HTMLButtonElement>('[aria-label="Page 3"]')!.click();
    TestBed.tick();
    request().flush(dashboard({ recent: { items: [], total: 6, page: 3, pageSize: 5 } }));
    // The answer lands and the page moves back; the next request starts before the page is stable.
    for (let i = 0; i < 10; i++) {
      await Promise.resolve();
    }

    TestBed.tick();
    const back = request();
    expect(asked(back)['recentPage']).toBe('2');
    back.flush(dashboard({ recent: { ...dashboard().recent, total: 6, page: 2 } }));
    await fixture.whenStable();

    expect(words(panel(page, 'Recently updated by you').querySelector('.pfoot__pos'))).toBe('6–6 of 6 changes');
    expect(panel(page, 'Recently updated by you').querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.disabled).toBe(true);
  });

  it('says why a panel is empty', async () => {
    threshold.set(180);
    const { page } = await render(emptyDashboard());

    expect(words(page.querySelector('.page-sub'))).toBe('Nothing needs attention right now.');
    expect([...page.querySelectorAll('.pempty')].map((e) => words(e))).toEqual([
      '90 Nothing expires in the next 90 days. Certificates, secrets and watched dates such as contract renewals appear here 90 days ahead, and stay until they’re renewed.',
      'Every record is inside its review cycle. Records not reviewed in 180+ days would also appear here, as you asked.',
      'Nothing is missing. Every record has its required fields, an owner email and, for systems, at least one knowledge entry.',
      'You haven’t changed anything yet. Records you create or edit appear here, newest first.',
    ]);
    expect(page.querySelector('.pfoot')).toBeNull();
  });

  it('gives a Reader no New system and no ways to fill a gap', async () => {
    user.set(reader);
    const { page } = await render();

    expect([...page.querySelectorAll('button')].some((b) => words(b) === 'New system')).toBe(false);
    expect(page.querySelectorAll('.gap a')).toHaveLength(0);
  });

  it('says when the dashboard didn’t load, and tries again', async () => {
    const fixture = TestBed.createComponent(DashboardPage);
    TestBed.tick();
    request().flush({ title: 'Boom' }, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('[role="alert"]'))).toBe('Not loaded The dashboard didn’t load The server had a problem (error 500). Try again in a moment. Try again');
    expect(page.querySelector('section.panel')).toBeNull();
    page.querySelector<HTMLButtonElement>('[role="alert"] button')!.click();
    TestBed.tick();
    request().flush(dashboard());
    await fixture.whenStable();
    expect(page.querySelector('[role="alert"]')).toBeNull();
    expect(page.querySelectorAll('section.panel tbody tr').length).toBeGreaterThan(0);
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -oE "^✘ \[ERROR\] [^[]+" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] Could not resolve "./dashboard-page"
✘ [ERROR] Could not resolve "./panel-foot"
✘ [ERROR] NG1010: 'imports' must be an array of components, directives, pipes, or NgModules.
✘ [ERROR] TS2307: Cannot find module './dashboard-page' or its corresponding type declarations. 
~~~~

- [ ] **Step 3: The page, its panels and the route**

In `client/src/styles/tokens.css`, replace:

~~~~css
  --qr-w: 640px;
  --legend-k: 232px;
}
~~~~

with:

~~~~css
  --qr-w: 640px;
  --legend-k: 232px;
}

/* Sub-project 5 sizes, from the 5 samples (docs/design-samples/sub-project-5/, approved 2026-10-08): the dashboard's
   Only mine plate, the review gauge and the Incomplete panel's tag column. */
:root {
  --mine-w: 400px;
  --gauge-w: 120px;
  --gauge-h: 8px;
  --gap-k: 96px;
}
~~~~

Create `client/src/app/dashboard/panel-foot.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, output } from '@angular/core';
import { Icon } from '../shared/icon';
import { type Noun, PANEL_SIZES, pageItems, position } from './dashboard-view';

/**
 * A dashboard panel's foot (the sample's `.pfoot`): how many rows and which, the pages when there is more than one, and
 * rows per page ("Show"). Once the page asked for is shown (its rows come from the API), the focus stays on Previous or
 * Next while it can still be used, else goes to the page now shown.
 */
@Component({
  selector: 'app-panel-foot',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pfoot">
      <span class="pfoot__pos" aria-live="polite">{{ where() }}</span>
      <span class="pfoot__end">
        @if (pages() > 1) {
          <span class="pager" role="group" [attr.aria-label]="'Pages of ' + noun().many">
            <button class="btn btn--sm" type="button" aria-label="Previous page" [disabled]="page() === 1" (click)="go(page() - 1, 'Previous page')">
              <app-icon name="chevl" size="xs" />
            </button>
            @for (item of items(); track $index) {
              @if (item === null) {
                <span class="pager__gap" aria-hidden="true">…</span>
              } @else {
                <button class="btn btn--sm" type="button" [attr.aria-label]="'Page ' + item" [attr.aria-current]="item === page() ? 'page' : null" (click)="go(item)">{{ item }}</button>
              }
            }
            <button class="btn btn--sm" type="button" aria-label="Next page" [disabled]="page() >= pages()" (click)="go(page() + 1, 'Next page')">
              <app-icon name="chev" size="xs" />
            </button>
          </span>
        }
        <label class="rpp">Show
          <span class="select select--sm">
            <select [attr.aria-label]="perPage()" (change)="changeSize($event)">
              @for (size of sizes(); track size) {
                <option [value]="size" [selected]="size === pageSize()">{{ size }}</option>
              }
            </select>
            <app-icon name="down" size="xs" />
          </span>
        </label>
      </span>
    </div>
  `,
  styles: `
    .pfoot {
      display: flex; align-items: center; justify-content: space-between; gap: var(--s-2) var(--s-3); flex-wrap: wrap;
      padding: var(--s-2) var(--s-4); border-top: var(--line) solid var(--c-hairline);
      background: var(--c-panel); color: var(--c-steel); font-size: var(--fs-sm); border-radius: 0 0 var(--r-2) var(--r-2);
    }
    .pfoot__pos { font-variant-numeric: tabular-nums; }
    .pfoot__end { display: inline-flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; }
    .pager { display: inline-flex; align-items: center; gap: var(--s-1); }
    .pager .btn--sm { min-width: var(--control-h-sm); padding: 0 var(--s-1); }
    .pager__gap { padding: 0 var(--s-1); }
    @media (max-width: 520px) { .pfoot { flex-direction: column; align-items: flex-start; } }
  `,
})
export class PanelFoot {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly total = input.required<number>();
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly noun = input.required<Noun>();

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize())));
  protected readonly items = computed(() => pageItems(this.page(), this.pages()));
  protected readonly where = computed(() => position(this.total(), this.page(), this.pageSize(), this.noun()));
  protected readonly sizes = computed(() => [...new Set([...PANEL_SIZES, this.pageSize()])].sort((a, b) => a - b));
  protected readonly perPage = computed(() => `${this.noun().many.charAt(0).toUpperCase()}${this.noun().many.slice(1)} per page`);

  /** The page asked for, and the button that asked, until that page is shown. */
  private asked: { readonly page: number; readonly pressed?: 'Previous page' | 'Next page' } | null = null;

  constructor() {
    effect(() => {
      const page = this.page();
      const asked = this.asked;
      if (asked?.page !== page) {
        return;
      }

      this.asked = null;
      afterNextRender(
        () => {
          const host = this.host.nativeElement;
          const button = asked.pressed ? host.querySelector<HTMLButtonElement>(`[aria-label="${asked.pressed}"]`) : null;
          (button && !button.disabled ? button : host.querySelector<HTMLElement>('[aria-current="page"]'))?.focus();
        },
        { injector: this.injector },
      );
    });
  }

  protected go(page: number, pressed?: 'Previous page' | 'Next page'): void {
    this.asked = { page, pressed };
    this.pageChange.emit(page);
  }

  protected changeSize(event: Event): void {
    this.pageSizeChange.emit(Number((event.target as HTMLSelectElement).value));
  }
}
~~~~

Create `client/src/app/dashboard/panel-empty.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon, type IconName } from '../shared/icon';

/** An empty panel (the sample's `.pempty`): what it watched, as an empty slot (a number or an icon), and why it's empty. */
@Component({
  selector: 'app-panel-empty',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pempty">
      <span class="pempty__slot" aria-hidden="true">
        @if (icon(); as name) {
          <app-icon [name]="name" size="md" />
        } @else {
          {{ slot() }}
        }
      </span>
      <div>
        <strong>{{ title() }}</strong>
        <p>{{ text() }}</p>
      </div>
    </div>
  `,
  styles: `
    .pempty { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4); align-items: center; padding: var(--s-5) var(--s-4); }
    .pempty__slot {
      display: grid; place-items: center; width: var(--spine-w-sm); height: var(--spine-w-sm);
      border: var(--line-2) dashed var(--c-hairline-strong); border-radius: var(--r-1);
      font: 700 var(--fs-lg)/1 var(--f-label); color: var(--c-steel); font-variant-numeric: tabular-nums;
    }
    strong { display: block; font-size: var(--fs-md); }
    p { font-size: var(--fs-sm); color: var(--c-steel); }
  `,
})
export class PanelEmpty {
  readonly title = input.required<string>();
  readonly text = input.required<string>();
  readonly slot = input('');
  readonly icon = input<IconName | null>(null);
}
~~~~

Create `client/src/app/dashboard/expiring-panel.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardExpiringItem } from '../api/types';
import { Icon } from '../shared/icon';
import { ITEMS, expiringView, systemLink } from './dashboard-view';
import { PanelEmpty } from './panel-empty';
import { PanelFoot } from './panel-foot';

/** A page of the Expiring soon panel, as GET dashboard sends it. */
export interface PanelPage<T> {
  readonly items: readonly T[];
  readonly total: number;
  readonly page: number;
  readonly pageSize: number;
}

/**
 * Expiring soon (sub-project 5 spec 3 "5a"; the sample's first panel): certificates, secrets and watched dates that
 * expire within 90 days or have expired, soonest first, each with its days tag, what and where it is (its system, and
 * its component), its date and who to contact. Acknowledge comes with reminders (5b), in a column of its own.
 */
@Component({
  selector: 'app-expiring-panel',
  imports: [Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-expiring" [attr.aria-busy]="busy()">
      <div class="panel__head">
        <h2 class="panel__title" id="q-expiring">Expiring soon</h2>
        @if (panel(); as p) {
          <span class="count">{{ p.total }}</span>
        }
        <span class="panel__meta">{{ mine() ? 'Yours: certificates, secrets and watched dates, next 90 days' : 'Certificates, secrets and watched dates, next 90 days' }}</span>
        <div class="panel__end sevkey" role="group" aria-label="Severity key">
          <span><i class="sw sw--crit"></i>Critical ≤ 7 days or expired</span>
          <span><i class="sw sw--warn"></i>Warning ≤ 30</span>
          <span><i class="sw"></i>Upcoming ≤ 90</span>
        </div>
      </div>
      @if (panel(); as p) {
        @if (p.total === 0) {
          <app-panel-empty
            slot="90"
            [title]="mine() ? 'Nothing of yours expires in the next 90 days.' : 'Nothing expires in the next 90 days.'"
            text="Certificates, secrets and watched dates such as contract renewals appear here 90 days ahead, and stay until they’re renewed."
          />
        } @else {
          <table class="tbl tbl--stack">
            <thead>
              <tr><th scope="col" class="col-days">Days left</th><th scope="col">What and where</th><th scope="col">Date</th><th scope="col">Contact</th></tr>
            </thead>
            <tbody>
              @for (row of rows(); track $index) {
                <tr>
                  <td class="col-days">
                    <span class="dtag" [class.dtag--crit]="row.view.tag.tone === 'crit'" [class.dtag--warn]="row.view.tag.tone === 'warn'">
                      <span class="dtag__k">{{ row.view.tag.key }}</span><span class="dtag__v">{{ row.view.tag.days }}<small>d</small></span>
                    </span>
                    <span class="sr-only">, {{ row.view.tag.spoken }}</span>
                  </td>
                  <td data-label="What">
                    <div>
                      <span class="kind q-kind"><app-icon [name]="row.view.icon" size="xs" />{{ row.view.kind }}</span>
                      <span class="q-name" [class.q-name--plain]="row.view.plain">{{ row.item.name }}</span>
                      <span class="q-where">
                        <a [routerLink]="systemLink(row.item.record)">{{ row.item.record.systemName }}</a>
                        @if (row.item.record.kind === 'component') {
                          › {{ row.item.record.name }}
                        }
                      </span>
                    </div>
                  </td>
                  <td [attr.data-label]="row.view.dateLabel">
                    <div>
                      <span class="date">{{ row.view.date }}</span>
                      @if (row.view.ago) {
                        <span class="cell-sub">{{ row.view.ago }}</span>
                      }
                    </div>
                  </td>
                  <td data-label="Contact">
                    <div>
                      @if (row.item.owner || row.item.contact) {
                        {{ row.item.owner ?? row.item.contact }}
                        @if (row.item.owner && row.item.contact) {
                          <span class="cell-sub">{{ row.item.contact }}</span>
                        }
                      } @else {
                        <span class="noowner">No contact</span>
                      }
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <app-panel-foot [total]="p.total" [page]="p.page" [pageSize]="p.pageSize" [noun]="noun" (pageChange)="pageChange.emit($event)" (pageSizeChange)="pageSizeChange.emit($event)" />
        }
      } @else {
        <p class="loading">Loading…</p>
      }
    </section>
  `,
  styles: `
    .panel__meta { color: var(--c-steel); font-size: var(--fs-sm); }
    .panel__end { margin-left: auto; display: flex; gap: var(--s-3); align-items: center; flex-wrap: wrap; }
    .sevkey { font-size: var(--fs-xs); color: var(--c-steel); }
    .sevkey span { display: inline-flex; align-items: center; gap: var(--s-1); }
    .sw { width: var(--s-3); height: var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); }
    .sw--crit { background: var(--c-red); border-color: var(--c-red); }
    .sw--warn { background: var(--c-amber); border-color: var(--c-amber-line); }
    .col-days { width: calc(var(--dtag-w) + var(--s-6)); }
    .q-kind { display: flex; margin-bottom: var(--s-0); }
    .q-name { display: block; font-family: var(--f-mono); font-size: var(--fs-mono); font-weight: 500; overflow-wrap: anywhere; }
    .q-name--plain { font-family: var(--f-body); font-size: var(--fs-md); font-weight: 600; }
    .q-where { display: block; font-size: var(--fs-sm); color: var(--c-steel); margin-top: var(--s-0); }
    .q-where a { color: var(--c-steel); }
    .q-where a:hover { color: var(--c-link); }
    .noowner { color: var(--c-steel); font-style: italic; }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
    @media (max-width: 700px) { .col-days { width: 100%; } }
    @media (forced-colors: active) { .sw, .sw--crit, .sw--warn { forced-color-adjust: none; } }
  `,
})
export class ExpiringPanel {
  /** The panel's page, or undefined until the first answer. */
  readonly panel = input.required<PanelPage<DashboardExpiringItem> | undefined>();
  readonly mine = input(false);

  /** A newer page is on its way. */
  readonly busy = input(false);

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly noun = ITEMS;
  protected readonly systemLink = systemLink;
  protected readonly rows = computed(() => (this.panel()?.items ?? []).map((item) => ({ item, view: expiringView(item) })));
}
~~~~

Create `client/src/app/dashboard/review-panel.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardReviewItem } from '../api/types';
import { Icon } from '../shared/icon';
import { RECORDS, THRESHOLDS, recordLink, reviewView } from './dashboard-view';
import type { PanelPage } from './expiring-panel';
import { PanelEmpty } from './panel-empty';
import { PanelFoot } from './panel-foot';

/**
 * Needs review (sub-project 5 spec 3 "5a"; the sample's second panel): records past their review date, most overdue
 * first, then, with the person's threshold ("Also show records not reviewed in 180+ days", saved for them), records not
 * reviewed in that many days, oldest first. Each row shows its age drawn against its class's cycle.
 */
@Component({
  selector: 'app-review-panel',
  imports: [Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-review" [attr.aria-busy]="busy()">
      <div class="panel__head">
        <h2 class="panel__title" id="q-review">Needs review</h2>
        @if (panel(); as p) {
          <span class="count">{{ p.total }}</span>
        }
        @if (cycles()) {
          <span class="panel__meta">{{ cycles() }}</span>
        }
        <div class="panel__end thr">
          <label for="thr">Also show records not reviewed in</label>
          <span class="select select--sm">
            <select id="thr" aria-describedby="thr-saved" (change)="choose($event)">
              @for (days of choices(); track days) {
                <option [value]="days" [selected]="days === threshold()">{{ days === 0 ? 'Off' : days + '+ days' }}</option>
              }
            </select>
            <app-icon name="down" size="xs" />
          </span>
          <span class="saved" id="thr-saved" role="status" [class.is-fresh]="fresh()">{{ fresh() ? 'Saved' : 'Saved for you' }}</span>
        </div>
      </div>
      @if (panel(); as p) {
        @if (p.total === 0) {
          <app-panel-empty
            icon="check"
            [title]="mine() ? 'Your records are all inside their review cycle.' : 'Every record is inside its review cycle.'"
            [text]="threshold() > 0 ? 'Records not reviewed in ' + threshold() + '+ days would also appear here, as you asked.' : 'Records appear here once they pass their review date.'"
          />
        } @else {
          <table class="tbl tbl--stack">
            <thead>
              <tr><th scope="col" class="col-days">Status</th><th scope="col">Record</th><th scope="col">Owner</th><th scope="col">Last reviewed</th></tr>
            </thead>
            <tbody>
              @for (row of rows(); track row.item.record.id) {
                <tr>
                  <td class="col-days">
                    <span class="dtag" [class.dtag--crit]="row.view.tag.tone === 'crit'">
                      <span class="dtag__k">{{ row.view.tag.key }}</span><span class="dtag__v">{{ row.view.tag.days }}<small>d</small></span>
                    </span>
                    <span class="sr-only">, {{ row.view.tag.spoken }}</span>
                  </td>
                  <td data-label="Record">
                    <span class="sys">
                      @if (row.item.record.classCode) {
                        <span class="cls" [attr.aria-label]="'Class ' + row.item.record.classCode">{{ row.item.record.classCode }}</span>
                      }
                      <span><a [routerLink]="recordLink(row.item.record)">{{ row.item.record.name }}</a><span class="cell-sub">{{ row.view.sub }}</span></span>
                    </span>
                  </td>
                  <td data-label="Owner">
                    @if (row.item.owner) {
                      {{ row.item.owner }}
                    } @else {
                      <span class="noowner">No owner</span>
                    }
                  </td>
                  <td data-label="Reviewed">
                    <div>
                      <span class="date" [class.date--never]="row.view.never">{{ row.view.reviewed }}</span>
                      <span class="gauge">
                        <span class="gauge__bar" aria-hidden="true">
                          <span class="gauge__fill" [style.--fill.%]="row.view.fill"></span>
                          @if (row.view.over) {
                            <span class="gauge__over" [style.--cyc.%]="row.view.cycle" [style.--fill.%]="100"></span>
                          }
                          <span class="gauge__tick" [style.--cyc.%]="row.view.cycle"></span>
                        </span>
                        <span class="gauge__txt"><b>{{ row.item.ageDays }}</b> days · cycle {{ row.item.cycleDays }}</span>
                      </span>
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <app-panel-foot [total]="p.total" [page]="p.page" [pageSize]="p.pageSize" [noun]="noun" (pageChange)="pageChange.emit($event)" (pageSizeChange)="pageSizeChange.emit($event)" />
        }
      } @else {
        <p class="loading">Loading…</p>
      }
    </section>
  `,
  styles: `
    .panel__meta { color: var(--c-steel); font-size: var(--fs-sm); }
    .panel__end { margin-left: auto; }
    .thr { display: inline-flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; font-size: var(--fs-sm); color: var(--c-steel); }
    .thr label { color: var(--c-ink); font-weight: 500; }
    .saved { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .saved::before { content: ''; width: var(--lamp); height: var(--lamp); border-radius: var(--r-1); background: var(--c-go); }
    .saved.is-fresh { color: var(--c-ink); }
    .col-days { width: calc(var(--dtag-w) + var(--s-6)); }
    .sys { display: flex; align-items: center; gap: var(--s-3); }
    .sys a { font-weight: 600; color: var(--c-ink); text-decoration: none; }
    .sys a:hover { color: var(--c-link); text-decoration: underline; }
    .noowner, .date--never { color: var(--c-steel); font-style: italic; }
    .date { display: block; margin-bottom: var(--s-1); }
    .gauge { display: flex; flex-direction: column; gap: var(--s-1); min-width: var(--gauge-w); }
    .gauge__bar { position: relative; width: var(--gauge-w); max-width: 100%; height: var(--gauge-h); background: var(--c-panel); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); overflow: hidden; }
    .gauge__fill { position: absolute; left: 0; top: 0; bottom: 0; width: var(--fill, 0%); background: var(--c-steel); }
    .gauge__over { position: absolute; top: 0; bottom: 0; left: var(--cyc, 100%); right: calc(100% - var(--fill, 0%)); background: var(--c-red); }
    .gauge__tick { position: absolute; top: calc(-1 * var(--line)); bottom: calc(-1 * var(--line)); left: var(--cyc, 100%); width: var(--line-2); margin-left: calc(-1 * var(--line)); background: var(--c-ink); }
    .gauge__txt { font: 400 var(--fs-mono-sm)/1.2 var(--f-mono); color: var(--c-steel); white-space: nowrap; }
    .gauge__txt b { color: var(--c-ink); font-weight: 500; }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
    @media (max-width: 700px) { .col-days { width: 100%; } }
    @media (forced-colors: active) {
      .gauge__fill { forced-color-adjust: none; background: GrayText; }
      .gauge__over, .gauge__tick { forced-color-adjust: none; background: CanvasText; }
    }
  `,
})
export class ReviewPanel {
  readonly panel = input.required<PanelPage<DashboardReviewItem> | undefined>();
  readonly mine = input(false);
  readonly busy = input(false);

  /** The person's review threshold in days (0: off). */
  readonly threshold = input(0);

  /** "Review cycle by class: A 90 days · B 180 · C and D 365". */
  readonly cycles = input('');

  readonly thresholdChange = output<number>();
  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  /** "Saved" for a moment after a change, then "Saved for you" again. */
  protected readonly fresh = signal(false);
  private freshTimer: ReturnType<typeof setTimeout> | undefined;

  protected readonly noun = RECORDS;
  protected readonly recordLink = recordLink;
  protected readonly rows = computed(() => (this.panel()?.items ?? []).map((item) => ({ item, view: reviewView(item) })));
  protected readonly choices = computed(() => [...new Set([...THRESHOLDS, this.threshold()])].sort((a, b) => a - b));

  protected choose(event: Event): void {
    this.thresholdChange.emit(Number((event.target as HTMLSelectElement).value));
    this.fresh.set(true);
    clearTimeout(this.freshTimer);
    this.freshTimer = setTimeout(() => this.fresh.set(false), 2400);
  }
}
~~~~

Create `client/src/app/dashboard/incomplete-panel.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardIncompleteItem } from '../api/types';
import { Icon } from '../shared/icon';
import { RECORDS, gapView, gaps, recordLink } from './dashboard-view';
import type { PanelPage } from './expiring-panel';
import { PanelEmpty } from './panel-empty';
import { PanelFoot } from './panel-foot';

/**
 * Incomplete (sub-project 5 spec 3 "5a"; the sample's third panel): records with something missing, most gaps first,
 * a line for each gap: a required field left empty (which one), a system without an owner email, a system with no
 * knowledge entries. Editors get the way to fill each.
 */
@Component({
  selector: 'app-incomplete-panel',
  imports: [Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-incomplete" [attr.aria-busy]="busy()">
      <div class="panel__head">
        <h2 class="panel__title" id="q-incomplete">Incomplete</h2>
        @if (panel(); as p) {
          <span class="count">{{ p.total }}</span>
        }
        <span class="panel__meta">Most gaps first</span>
      </div>
      @if (panel(); as p) {
        @if (p.total === 0) {
          <app-panel-empty
            icon="check"
            title="Nothing is missing."
            [text]="'Every ' + (mine() ? 'one of your records' : 'record') + ' has its required fields, an owner email and, for systems, at least one knowledge entry.'"
          />
        } @else {
          <ul class="ilist">
            @for (row of rows(); track row.item.record.id) {
              <li>
                <p class="ilist__sys">
                  @if (row.item.record.kind === 'system') {
                    <span class="cls" [attr.aria-label]="'Class ' + row.item.record.classCode">{{ row.item.record.classCode }}</span>
                  } @else {
                    <span class="comp" aria-label="Component"><app-icon name="layers" size="xs" /></span>
                  }
                  <a [routerLink]="recordLink(row.item.record)">{{ row.item.record.name }}</a>
                  @if (row.item.record.kind === 'component') {
                    <span class="ilist__of">in {{ row.item.record.systemName }}</span>
                  }
                  <span class="ilist__n">{{ row.count }}</span>
                </p>
                <ul class="gaps">
                  @for (gap of row.gaps; track $index) {
                    <li class="gap">
                      <span class="stag" [class]="gap.tone"><span>{{ gap.tag }}</span></span>
                      <span class="gap__txt">
                        @if (gap.strong) {
                          <b>{{ gap.lead }}</b>{{ ' ' }}<span class="gap__why">{{ gap.rest }}</span>
                        } @else {
                          {{ gap.lead }}{{ gap.rest ? ' ' + gap.rest : '' }}
                        }
                        @if (canEdit()) {
                          {{ ' ' }}<a [routerLink]="gap.link" [fragment]="gap.fragment ?? undefined">{{ gap.action }}</a>
                        }
                      </span>
                    </li>
                  }
                </ul>
              </li>
            }
          </ul>
          <app-panel-foot [total]="p.total" [page]="p.page" [pageSize]="p.pageSize" [noun]="noun" (pageChange)="pageChange.emit($event)" (pageSizeChange)="pageSizeChange.emit($event)" />
        }
      } @else {
        <p class="loading">Loading…</p>
      }
    </section>
  `,
  styles: `
    .panel__meta { color: var(--c-steel); font-size: var(--fs-sm); }
    .ilist > li { display: grid; grid-template-columns: minmax(0, 1fr); gap: var(--s-2); padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
    .ilist > li:last-child { border-bottom: 0; }
    .ilist__sys { display: flex; align-items: center; gap: var(--s-2); font-weight: 600; flex-wrap: wrap; }
    .ilist__sys .cls { width: var(--icon-md); height: var(--icon-md); font-size: var(--fs-sm); }
    .ilist__sys a { color: var(--c-ink); text-decoration: none; }
    .ilist__sys a:hover { color: var(--c-link); text-decoration: underline; }
    .ilist__of { font-weight: 400; font-size: var(--fs-sm); color: var(--c-steel); }
    .ilist__n { margin-left: auto; font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); }
    .comp { display: inline-grid; place-items: center; width: var(--icon-md); height: var(--icon-md); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); color: var(--c-ink); }
    .gaps { display: flex; flex-direction: column; gap: var(--s-1); }
    .gap { display: grid; grid-template-columns: var(--gap-k) minmax(0, 1fr); gap: var(--s-2); align-items: baseline; font-size: var(--fs-sm); }
    .gap .stag { justify-self: start; }
    .gap__txt { color: var(--c-ink); }
    .gap__txt b { font-weight: 600; }
    .gap__txt a { white-space: nowrap; }
    .gap__why { color: var(--c-steel); }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
    @media (max-width: 520px) { .gap { grid-template-columns: minmax(0, 1fr); gap: var(--s-0); } }
  `,
})
export class IncompletePanel {
  readonly panel = input.required<PanelPage<DashboardIncompleteItem> | undefined>();
  readonly mine = input(false);
  readonly busy = input(false);
  readonly canEdit = input(false);

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly noun = RECORDS;
  protected readonly recordLink = recordLink;
  protected readonly rows = computed(() =>
    (this.panel()?.items ?? []).map((item) => ({ item, count: gaps(item.gaps.length), gaps: item.gaps.map((gap) => gapView(gap, item.record)) })),
  );
}
~~~~

Create `client/src/app/dashboard/recent-panel.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardRecentItem } from '../api/types';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { CHANGES, recentView, recordLink } from './dashboard-view';
import type { PanelPage } from './expiring-panel';
import { PanelEmpty } from './panel-empty';
import { PanelFoot } from './panel-foot';

/**
 * Recently updated by you (sub-project 5 spec 3 "5a"; the sample's last panel): the records the person changed, latest
 * first, with what the change was and how long ago. Only mine leaves it as it is: it is the person's already.
 */
@Component({
  selector: 'app-recent-panel',
  imports: [Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-recent" [attr.aria-busy]="busy()">
      <div class="panel__head">
        <h2 class="panel__title" id="q-recent">Recently updated by you</h2>
      </div>
      @if (panel(); as p) {
        @if (p.total === 0) {
          <app-panel-empty icon="history" title="You haven’t changed anything yet." text="Records you create or edit appear here, newest first." />
        } @else {
          <ul class="recent">
            @for (row of rows(); track row.item.record.id) {
              <li>
                @if (row.item.record.kind === 'system') {
                  <span class="cls" [attr.aria-label]="'Class ' + row.item.record.classCode">{{ row.item.record.classCode }}</span>
                } @else {
                  <span class="comp" aria-label="Component"><app-icon name="layers" size="xs" /></span>
                }
                <span>
                  <a [routerLink]="recordLink(row.item.record)">{{ row.item.record.name }}</a>
                  <span class="cell-sub">{{ row.view.what }}</span>
                </span>
                <span class="when" [title]="row.view.title">{{ row.view.when }}</span>
              </li>
            }
          </ul>
          <app-panel-foot [total]="p.total" [page]="p.page" [pageSize]="p.pageSize" [noun]="noun" (pageChange)="pageChange.emit($event)" (pageSizeChange)="pageSizeChange.emit($event)" />
        }
      } @else {
        <p class="loading">Loading…</p>
      }
    </section>
  `,
  styles: `
    .recent > li { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-3); align-items: center; padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
    .recent > li:last-child { border-bottom: 0; }
    .recent a { font-weight: 600; color: var(--c-ink); text-decoration: none; }
    .recent a:hover { color: var(--c-link); text-decoration: underline; }
    .cell-sub { font-size: var(--fs-xs); }
    .when { font-size: var(--fs-sm); color: var(--c-steel); white-space: nowrap; }
    .comp { display: inline-grid; place-items: center; width: var(--icon-md); height: var(--icon-md); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); color: var(--c-ink); }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
  `,
})
export class RecentPanel {
  private readonly now = inject(CLOCK);

  readonly panel = input.required<PanelPage<DashboardRecentItem> | undefined>();
  readonly busy = input(false);

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly noun = CHANGES;
  protected readonly recordLink = recordLink;
  protected readonly rows = computed(() => (this.panel()?.items ?? []).map((item) => ({ item, view: recentView(item, this.now()) })));
}
~~~~

Create `client/src/app/dashboard/dashboard-page.ts`:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, untracked } from '@angular/core';
import { apiBase, type DashboardResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { type DashboardPanelKey, PreferencesService } from '../preferences/preferences.service';
import { CreateDialog } from '../records/create-dialog';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { DEFAULT_PANEL_SIZE, MAX_PANEL_SIZE, cycleText, longDay, pageSub } from './dashboard-view';
import { ExpiringPanel } from './expiring-panel';
import { IncompletePanel } from './incomplete-panel';
import { RecentPanel } from './recent-panel';
import { ReviewPanel } from './review-panel';

/** The dashboard's panels, by their key in the preferences' page sizes. */
type Panel = 'expiring' | 'review' | 'incomplete' | 'recent';

/**
 * The dashboard (sub-project 5 spec 3 "5a"; the approved sample dashboard.html), the start page: the work queue a
 * person sees when they sign in. Four panels read with one request (`GET dashboard`), each paged on its own with its
 * page size remembered (`pageSizes.dashboard.*`); "Only mine" (remembered as `dashboard.mine`) narrows the first three
 * to the records the person owns or supports, by their account's email, and is turned off, with a note saying why, for
 * an account without one; the review threshold (`dashboard.reviewThresholdDays`) adds records not reviewed in that
 * many days. Each panel keeps showing its last page while the next one loads. Editors get New system and the ways to
 * fill gaps; Readers read.
 */
@Component({
  selector: 'app-dashboard-page',
  imports: [CreateDialog, ExpiringPanel, Icon, IncompletePanel, RecentPanel, ReviewPanel],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dashboard-page.html',
  styles: `
    .headbar { display: flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; }
    .mine {
      display: grid; grid-template-columns: auto minmax(0, 1fr); gap: 0 var(--s-3); align-items: center;
      padding: var(--s-1) var(--s-3) var(--s-1) var(--s-2); max-width: var(--mine-w);
      border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised);
    }
    .mine .switch { height: var(--control-h-sm); font-weight: 600; }
    .mine__who { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; overflow-wrap: break-word; }
    .mine__who b { color: var(--c-ink); font-weight: 600; }
    .mine.is-on { border-color: var(--c-block); box-shadow: inset 0 0 0 var(--line) var(--c-block); }
    .mine.is-off { border-style: dashed; background: var(--c-panel); }
    .mine.is-off .mine__who { color: var(--c-ink); }
    .switch[aria-disabled='true'] { cursor: not-allowed; color: var(--c-steel); }
    .switch[aria-disabled='true'] .switch__track { border-style: dashed; background: var(--c-panel); }
    .switch[aria-disabled='true'] .switch__track::after { background: var(--c-hairline-strong); }
    .switch:focus-visible { outline-offset: var(--line-2); border-radius: var(--r-1); }
    .dash { display: grid; grid-template-columns: minmax(0, 1fr) var(--dash-side); gap: var(--s-6); align-items: start; }
    .dash__col { display: flex; flex-direction: column; gap: var(--s-6); min-width: 0; }
    @media (max-width: 1280px) { .dash { --dash-side: 340px; } }
    @media (max-width: 1100px) {
      .dash { grid-template-columns: minmax(0, 1fr); }
      .dash__col--side { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-6); align-items: start; }
    }
    @media (max-width: 700px) {
      .dash__col--side { grid-template-columns: minmax(0, 1fr); }
      .mine { max-width: none; width: 100%; }
      .headbar { width: 100%; }
      .headbar .btn { flex: 1 1 auto; }
    }
    @media (forced-colors: active) {
      .mine.is-on { border: var(--line-2) solid CanvasText; }
      .switch:focus-visible { outline: var(--line-2) solid CanvasText; }
    }
  `,
})
export class DashboardPage {
  private readonly auth = inject(AuthService);
  private readonly preferences = inject(PreferencesService);
  private readonly lookups = inject(LookupsService);
  private readonly toasts = inject(ToastService);

  /** Editors and Administrators create systems and fill gaps (the API decides each request). */
  protected readonly canEdit = computed(() => {
    const roles = this.auth.user()?.roles ?? [];
    return roles.includes('Editor') || roles.includes('Administrator');
  });

  protected readonly mine = linkedSignal(() => this.preferences.dashboardMine());
  protected readonly threshold = linkedSignal(() => this.preferences.reviewThresholdDays());
  protected readonly sizes = {
    expiring: this.size('dashboard.expiring'),
    review: this.size('dashboard.review'),
    incomplete: this.size('dashboard.incomplete'),
    recent: this.size('dashboard.recent'),
  };

  /** Each panel's page; what narrows a panel, or its page size, takes it back to its first page. */
  protected readonly pages = {
    expiring: linkedSignal({ source: () => [this.mine(), this.sizes.expiring()], computation: () => 1 }),
    review: linkedSignal({ source: () => [this.mine(), this.threshold(), this.sizes.review()], computation: () => 1 }),
    incomplete: linkedSignal({ source: () => [this.mine(), this.sizes.incomplete()], computation: () => 1 }),
    recent: linkedSignal({ source: () => [this.sizes.recent()], computation: () => 1 }),
  };

  /** Asked once the person's preferences are read, so Only mine and the threshold apply from the first answer. */
  protected readonly dashboard = httpResource<DashboardResponse>(() =>
    this.preferences.ready()
      ? {
          url: `${apiBase}/dashboard`,
          params: {
            mine: this.mine(),
            reviewThresholdDays: this.threshold(),
            expiringPage: this.pages.expiring(),
            expiringPageSize: this.sizes.expiring(),
            reviewPage: this.pages.review(),
            reviewPageSize: this.sizes.review(),
            incompletePage: this.pages.incomplete(),
            incompletePageSize: this.sizes.incomplete(),
            recentPage: this.pages.recent(),
            recentPageSize: this.sizes.recent(),
          },
        }
      : undefined,
  );

  /** The dashboard on screen: the last answer, kept while the next one loads. */
  protected readonly shown = linkedSignal<DashboardResponse | undefined, DashboardResponse | undefined>({
    source: () => (this.dashboard.hasValue() ? this.dashboard.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  protected readonly failure = computed(() => (this.dashboard.error() ? loadFailure(this.dashboard.error()) : null));
  protected readonly busy = computed(() => this.dashboard.isLoading());

  /** The account's email, once the dashboard has said it; Only mine can't work without one. */
  protected readonly email = computed(() => this.shown()?.email ?? null);
  protected readonly noEmail = computed(() => this.shown() !== undefined && this.email() === null);
  protected readonly mineOn = computed(() => this.mine() && !this.noEmail());

  protected readonly eyebrow = computed(() => (this.shown() ? longDay(this.shown()!.today) : 'Dashboard'));
  protected readonly sub = computed(() => {
    const d = this.shown();
    return d ? pageSub(d.systems, d.mine, d.expiring.total + d.review.total + d.incomplete.total === 0) : 'What needs attention, most urgent first.';
  });

  protected readonly cycles = computed(() => cycleText(this.lookups.values('SystemClass')));

  constructor() {
    // A page past a panel's end (its rows went while the person paged) goes to the last page there is.
    effect(() => {
      const answer = this.shown();
      if (!answer) {
        return;
      }

      for (const panel of ['expiring', 'review', 'incomplete', 'recent'] as const) {
        const { total, page, pageSize } = answer[panel];
        const last = Math.max(1, Math.ceil(total / pageSize));
        if (page > last && untracked(this.pages[panel]) === page) {
          this.pages[panel].set(last);
        }
      }
    });
  }

  protected toggleMine(): void {
    if (this.noEmail()) {
      this.toasts.show('Only mine needs an email address on your account.');
      return;
    }

    this.mine.set(!this.mine());
    this.preferences.setDashboardMine(this.mine());
  }

  protected setThreshold(days: number): void {
    this.threshold.set(days);
    this.preferences.setReviewThresholdDays(days);
  }

  protected setPage(panel: Panel, page: number): void {
    this.pages[panel].set(page);
  }

  protected setSize(panel: Panel, size: number): void {
    this.sizes[panel].set(size);
    this.preferences.setPageSize(`dashboard.${panel}`, size);
    this.toasts.show('Rows per page saved for you.');
  }

  private size(key: DashboardPanelKey) {
    return linkedSignal(() => Math.min(MAX_PANEL_SIZE, this.preferences.pageSize(key, DEFAULT_PANEL_SIZE)));
  }
}
~~~~

Create `client/src/app/dashboard/dashboard-page.html`:

~~~~html
<section class="screen" aria-labelledby="dash-title">
  <div class="page-head">
    <div>
      <p class="eyebrow">{{ eyebrow() }}</p>
      <h1 class="page-title" id="dash-title" tabindex="-1" data-focus>Work queue</h1>
      <p class="page-sub">{{ sub() }}</p>
    </div>
    <div class="headbar">
      <div class="mine" [class.is-on]="mineOn()" [class.is-off]="noEmail()">
        <button class="switch" type="button" role="switch" id="mine-sw" [attr.aria-checked]="mineOn()" [attr.aria-disabled]="noEmail() ? 'true' : null" aria-describedby="mine-who" (click)="toggleMine()">
          <span class="switch__track" aria-hidden="true"></span>Only mine
        </button>
        <span class="mine__who" id="mine-who">
          @if (noEmail()) {
            Your account has no email address, so VITALS can’t tell which records are yours. An Administrator can add one.
          } @else if (mineOn() && email()) {
            Records where <b>{{ email() }}</b> is the owner or an internal contact
          } @else {
            Records where you are the owner or an internal contact
          }
        </span>
      </div>
      @if (canEdit()) {
        <button class="btn btn--primary" type="button" (click)="create.open()"><app-icon name="plus" />New system</button>
      }
    </div>
  </div>
  <app-create-dialog #create kind="system" />

  @if (failure(); as failure) {
    <section class="notice notice--err" role="alert" aria-labelledby="dash-failed">
      <div class="notice__k"><app-icon name="alert" size="md" /><span class="notice__small">Not loaded</span></div>
      <div class="notice__txt">
        <h2 id="dash-failed">The dashboard didn’t load</h2>
        <p>{{ failure }}</p>
      </div>
      <div class="notice__act"><button class="btn" type="button" (click)="dashboard.reload()"><app-icon name="retry" />Try again</button></div>
    </section>
  }

  @if (shown() || !failure()) {
  <div class="dash">
    <div class="dash__col">
      <app-expiring-panel
        [panel]="shown()?.expiring"
        [mine]="shown()?.mine ?? false"
        [busy]="busy()"
        (pageChange)="setPage('expiring', $event)"
        (pageSizeChange)="setSize('expiring', $event)"
      />
      <app-review-panel
        [panel]="shown()?.review"
        [mine]="shown()?.mine ?? false"
        [busy]="busy()"
        [threshold]="threshold()"
        [cycles]="cycles()"
        (thresholdChange)="setThreshold($event)"
        (pageChange)="setPage('review', $event)"
        (pageSizeChange)="setSize('review', $event)"
      />
    </div>
    <div class="dash__col dash__col--side">
      <app-incomplete-panel
        [panel]="shown()?.incomplete"
        [mine]="shown()?.mine ?? false"
        [busy]="busy()"
        [canEdit]="canEdit()"
        (pageChange)="setPage('incomplete', $event)"
        (pageSizeChange)="setSize('incomplete', $event)"
      />
      <app-recent-panel
        [panel]="shown()?.recent"
        [busy]="busy()"
        (pageChange)="setPage('recent', $event)"
        (pageSizeChange)="setSize('recent', $event)"
      />
    </div>
  </div>
  }
</section>
~~~~

In `client/src/app/app.routes.ts`, replace:

~~~~ts
import type { Routes } from '@angular/router';
import { adminGuard, authGuard, signedOutGuard } from './auth/auth.guard';
import { Placeholder } from './shell/placeholder';
import { unsavedChangesGuard } from './shared/unsaved-changes';
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';
~~~~

with:

~~~~ts
import type { Routes } from '@angular/router';
import { adminGuard, authGuard, signedOutGuard } from './auth/auth.guard';
import { unsavedChangesGuard } from './shared/unsaved-changes';
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';
~~~~

In `client/src/app/app.routes.ts`, replace:

~~~~ts
    component: Shell,
    canActivate: [authGuard],
    children: [
      // The Systems list is the start page until the dashboard exists (sub-project 5).
      { path: '', pathMatch: 'full', redirectTo: 'systems' },
      { path: 'dashboard', component: Placeholder, data: { heading: 'Dashboard' }, title: 'Dashboard' },
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system', canDeactivate: [unsavedChangesGuard] },
~~~~

with:

~~~~ts
    component: Shell,
    canActivate: [authGuard],
    children: [
      // The dashboard is the start page (sub-project 5 spec 3 "5a").
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', loadComponent: () => import('./dashboard/dashboard-page').then((m) => m.DashboardPage), title: 'Dashboard' },
      { path: 'systems', loadComponent: () => import('./systems/systems-list').then((m) => m.SystemsList), title: 'Systems' },
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system', canDeactivate: [unsavedChangesGuard] },
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
~~~~

Expected:

~~~~text
      Tests  763 passed (763)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/app.routes.ts client/src/app/dashboard/dashboard-page.html client/src/app/dashboard/dashboard-page.ts client/src/app/dashboard/expiring-panel.ts client/src/app/dashboard/incomplete-panel.ts client/src/app/dashboard/panel-empty.ts client/src/app/dashboard/panel-foot.ts client/src/app/dashboard/recent-panel.ts client/src/app/dashboard/review-panel.ts client/src/styles/tokens.css
git add client/src/app/dashboard/dashboard-page.spec.ts client/src/app/dashboard/panel-foot.spec.ts
git commit -q -F - <<'EOF'
feat(client): the dashboard is the start page: Only mine, the four panels each paged with its size remembered, the review threshold, empty states

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 9: The dashboard end to end

Decision 94. `e2e/dashboard.spec.ts` signs in to the dashboard and checks the panels on the sample data, Only mine turned off (with its note) for the development administrator, who has no email, then Dana Whitfield's address set through the users API: Only mine narrows Expiring soon to Harbor HR and is remembered across a reload, the threshold adds Harbor HR (reviewed 41 days ago), axe finds nothing in Dark and Light, Space turns Only mine off, and six new systems page Recently updated (the focus on the page asked for, the rows per page changed); it puts the sample data and the account back as they were. Accessibility checks the dashboard of an account without an email in light and dark; screenshots include the dashboard; the reading flow goes from the dashboard to the Systems list, and the Systems list's keyboard tests sign in to it.

**Files:**
- Test: `client/e2e/accessibility.spec.ts`, `client/e2e/dashboard.spec.ts`, `client/e2e/reading.spec.ts`, `client/e2e/screens.spec.ts`

- [ ] **Step 1: The tests**

Create `client/e2e/dashboard.spec.ts`:

~~~~ts
import { type Page, expect, test } from '@playwright/test';
import { chooseTheme, expectAccessible, signIn, words } from './support';

/** Dana Whitfield owns Harbor HR in the sample data, and is one of its internal support contacts. */
const DANA = 'dana.whitfield@riverton.example';

/** The seeded Vended System template (spec 1, 11: seeded templates have fixed ids). */
const VENDED_SYSTEM = '5eed0000-0000-7000-8000-000000000001';

/** Calls the API as the signed-in person (the browser's cookies), with the antiforgery header; works from any page. */
async function api(page: Page, method: string, path: string, body?: unknown): Promise<{ status: number; json: unknown }> {
  const xsrf = (await page.context().cookies()).find((c) => c.name === 'XSRF-TOKEN')?.value ?? '';
  const response = await page.request.fetch(`/api/v1${path}`, {
    method,
    headers: { 'X-XSRF-TOKEN': decodeURIComponent(xsrf) },
    data: body,
  });
  return { status: response.status(), json: response.headers()['content-type']?.includes('json') ? await response.json() : null };
}

/** Sets the signed-in Administrator's own email address through the users API (null clears it). */
async function setEmail(page: Page, email: string | null): Promise<void> {
  const me = (await api(page, 'GET', '/me')).json as { id: string };
  const put = await api(page, 'PUT', `/users/${me.id}`, { displayName: 'Administrator', email, roles: ['Administrator'], isActive: true });
  expect(put.status).toBe(200);
}

/** Waits for the dashboard's next answer. */
function answer(page: Page) {
  return page.waitForResponse((r) => r.url().includes('/api/v1/dashboard') && r.request().method() === 'GET');
}

/**
 * Puts the shared sample data and the account back as they were, whatever happened: the systems made here archived, no
 * email, and none of the dashboard's preferences (the theme back to System). The page is left first, so nothing it still
 * meant to save can land afterwards.
 */
async function putBack(page: Page, made: readonly string[]): Promise<void> {
  await page.goto('about:blank');
  for (const id of made) {
    await api(page, 'DELETE', `/systems/${id}`);
  }

  await setEmail(page, null);
  const preferences = (await api(page, 'GET', '/me/preferences')).json as Record<string, unknown>;
  const sizes = Object.entries((preferences['pageSizes'] ?? {}) as Record<string, number>).filter(([key]) => !key.startsWith('dashboard.'));
  const kept = Object.fromEntries(Object.entries(preferences).filter(([key]) => !key.startsWith('dashboard.')));
  expect((await api(page, 'PUT', '/me/preferences', { ...kept, theme: 'system', pageSizes: Object.fromEntries(sizes) })).status).toBe(200);
}

test('dashboard: the start page, its panels on the sample data, Only mine by the account’s email, the threshold and paging', async ({ page }) => {
  // 1. Signing in opens the dashboard; the rail's Dashboard is the current page.
  await signIn(page);
  const made: string[] = [];
  try {
    await shownOnTheSampleData(page, made);
  } finally {
    await putBack(page, made);
  }
});

async function shownOnTheSampleData(page: Page, made: string[]): Promise<void> {
  await expect(page).toHaveURL(/\/dashboard$/);
  await expect(page.getByRole('heading', { level: 1, name: 'Work queue' })).toBeVisible();
  await expect(page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Dashboard' })).toHaveAttribute('aria-current', 'page');

  // 2. The panels, on the sample data.
  const expiring = page.getByRole('region', { name: 'Expiring soon' });
  const review = page.getByRole('region', { name: 'Needs review' });
  const incomplete = page.getByRole('region', { name: 'Incomplete' });
  const recent = page.getByRole('region', { name: 'Recently updated by you' });
  await expect(expiring.locator('tbody tr').first()).toContainText(words('Critical 6 d'));
  await expect(expiring.locator('tbody tr').first()).toContainText('keystone-mgmt.corp.riverton.example');
  const sftp = expiring.locator('tbody tr').filter({ hasText: 'svc_harbor_sftp' });
  await expect(sftp).toContainText(words('Harbor HR › Payroll export feed'));
  await expect(sftp).toContainText(words('Dana Whitfield HRIS Team'));
  await expect(review.locator('tbody tr').first()).toContainText(words('Overdue 122 d , 122 days overdue A Permit Portal'));
  await expect(incomplete.locator('.ilist > li').filter({ hasText: 'Riverton ERP' })).toContainText('“Support contacts” is empty.');
  await expect(recent.locator('.pempty')).toContainText('You haven’t changed anything yet.');

  // 3. An account without an email can't use Only mine, and is told why.
  const mine = page.getByRole('switch', { name: 'Only mine' });
  await expect(mine).toHaveAttribute('aria-disabled', 'true');
  await expect(page.locator('#mine-who')).toHaveText('Your account has no email address, so VITALS can’t tell which records are yours. An Administrator can add one.');

  // 4. With Dana's email, Only mine narrows the panels to Harbor HR, and is remembered.
  await setEmail(page, DANA);
  await page.reload();
  await expect(mine).not.toHaveAttribute('aria-disabled', 'true');
  const saved = page.waitForResponse((r) => r.url().endsWith('/api/v1/me/preferences') && r.request().method() === 'PUT');
  await mine.click();
  await saved;
  await expect(mine).toHaveAttribute('aria-checked', 'true');
  await expect(page.locator('#mine-who')).toHaveText(`Records where ${DANA} is the owner or an internal contact`);
  await expect(page.locator('.page-sub')).toHaveText('What needs attention on the 1 system you own or support, most urgent first.');
  await expect(expiring.locator('tbody tr')).toHaveCount(2);
  await expect(expiring.locator('tbody tr').nth(0)).toContainText('harbor.riverton.example');
  await expect(expiring.locator('tbody tr').nth(1)).toContainText('svc_harbor_sftp');
  await expect(review.locator('.pempty')).toContainText('Your records are all inside their review cycle.');
  await page.reload();
  await expect(mine).toHaveAttribute('aria-checked', 'true');

  // 5. The threshold: Harbor HR was reviewed 41 days ago.
  await review.getByLabel('Also show records not reviewed in').selectOption('30');
  await expect(review.locator('tbody tr')).toHaveCount(1);
  await expect(review.locator('tbody tr')).toContainText(words('Age 41 d , not reviewed in 41 days A Harbor HR'));
  await expect(review.locator('#thr-saved')).toHaveText('Saved');

  // 6. The panels meet WCAG 2.2 A and AA with Only mine on, in Light and Dark.
  for (const theme of ['Dark', 'Light'] as const) {
    await chooseTheme(page, theme);
    await expectAccessible(page);
  }

  // 7. The keyboard: Space turns Only mine off again.
  await mine.focus();
  const off = answer(page);
  const remembered = page.waitForResponse((r) => r.url().endsWith('/api/v1/me/preferences') && r.request().method() === 'PUT');
  await page.keyboard.press('Space');
  await off;
  await remembered;
  await expect(mine).toHaveAttribute('aria-checked', 'false');
  await expect(expiring.locator('tbody tr')).toHaveCount(4);

  // 8. Paging: six new systems fill Recently updated (and Incomplete) past one page.
  for (let i = 1; i <= 6; i++) {
    const created = await api(page, 'POST', '/systems', { name: `Zz Paging ${i}`, typeCode: 'Vended', classCode: 'B', templateId: VENDED_SYSTEM });
    expect(created.status).toBe(201);
    made.push((created.json as { id: string }).id);
  }

  await page.reload();
  await expect(recent.locator('.pfoot__pos')).toHaveText('1–5 of 6 changes');
  await expect(recent.locator('.recent > li').first()).toContainText(words('Zz Paging 6 Created today'));
  await expect(incomplete.locator('.pfoot__pos')).toContainText('1–5 of');
  const next = answer(page);
  await recent.getByRole('button', { name: 'Page 2' }).click();
  await next;
  await expect(recent.locator('.pfoot__pos')).toHaveText('6–6 of 6 changes');
  await expect(recent.locator('.recent > li')).toHaveCount(1);
  await expect(recent.getByRole('button', { name: 'Page 2' })).toBeFocused();
  await recent.getByLabel('Changes per page').selectOption('10');
  await expect(recent.locator('.pfoot__pos')).toHaveText('6 changes');
  await expect(recent.locator('.recent > li')).toHaveCount(6);
}
~~~~

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts

/** Each 2a screen, and the states that add something to look at. */
const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'the Systems list',
    open: async (page) => {
~~~~

with:

~~~~ts

/** Each 2a screen, and the states that add something to look at. */
const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'the dashboard, for an account without an email',
    open: async (page) => {
      await page.goto('/dashboard');
      await expect(page.locator('.pempty, section.panel tbody tr').first()).toBeVisible();
    },
  },
  {
    name: 'the Systems list',
    open: async (page) => {
~~~~

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts
}

test('the keyboard moves through the Systems list’s filters in order, then the page’s tick, then into the rows', async ({ page }) => {
  await signIn(page);
  await page.getByLabel('Name or alias').focus();

  const order: string[] = [];
~~~~

with:

~~~~ts
}

test('the keyboard moves through the Systems list’s filters in order, then the page’s tick, then into the rows', async ({ page }) => {
  await signIn(page, '/systems');
  await page.getByLabel('Name or alias').focus();

  const order: string[] = [];
~~~~

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts

test('focus stays visible in forced-colors mode', async ({ page }) => {
  await page.emulateMedia({ forcedColors: 'active' });
  await signIn(page);
  await page.getByLabel('Name or alias').focus();
  await page.keyboard.press('Tab');

~~~~

with:

~~~~ts

test('focus stays visible in forced-colors mode', async ({ page }) => {
  await page.emulateMedia({ forcedColors: 'active' });
  await signIn(page, '/systems');
  await page.getByLabel('Name or alias').focus();
  await page.keyboard.press('Tab');

~~~~

In `client/e2e/reading.spec.ts`, replace:

~~~~ts
test('reading: find Harbor HR by an alias, read it, reveal a secret, mark it reviewed, and keep the theme', async ({ page }) => {
  await page.clock.install();

  // 1. Sign in; the Systems list is the start page.
  await signIn(page);
  await expect(page).toHaveURL(/\/systems$/);
  await expect(page.getByRole('heading', { level: 1, name: 'Systems' })).toBeVisible();

  // 2. Filter Systems by an alias and open Harbor HR.
~~~~

with:

~~~~ts
test('reading: find Harbor HR by an alias, read it, reveal a secret, mark it reviewed, and keep the theme', async ({ page }) => {
  await page.clock.install();

  // 1. Sign in; the dashboard is the start page, and the rail goes to the Systems list.
  await signIn(page);
  await expect(page).toHaveURL(/\/dashboard$/);
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Systems' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Systems' })).toBeVisible();

  // 2. Filter Systems by an alias and open Harbor HR.
~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
import { addDevelopedVersion2, chooseTheme, openCluster, openEdit, openHarbor, openPayrollFeed, quickSearch, signIn } from './support';

/**
 * Pictures of every 2a, 2b, 2c, 3a and 4 screen, wide and on a phone, light and dark, in e2e-screenshots/, to put beside
 * the approved samples in docs/design-samples/sub-project-2a/, sub-project-2b/, sub-project-2c/, sub-project-3/ and
 * sub-project-4/. Nothing is compared automatically.
 */
const folder = 'e2e-screenshots';

const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'systems-list',
    open: async (page) => {
~~~~

with:

~~~~ts
import { addDevelopedVersion2, chooseTheme, openCluster, openEdit, openHarbor, openPayrollFeed, quickSearch, signIn } from './support';

/**
 * Pictures of every 2a, 2b, 2c, 3a, 4 and 5a screen, wide and on a phone, light and dark, in e2e-screenshots/, to put
 * beside the approved samples in docs/design-samples/sub-project-2a/, sub-project-2b/, sub-project-2c/, sub-project-3/,
 * sub-project-4/ and sub-project-5/. Nothing is compared automatically.
 */
const folder = 'e2e-screenshots';

const screens: { name: string; open: (page: Page) => Promise<void> }[] = [
  {
    name: 'dashboard',
    open: async (page) => {
      await page.goto('/dashboard');
      await expect(page.locator('section.panel tbody tr').first()).toBeVisible();
    },
  },
  {
    name: 'systems-list',
    open: async (page) => {
~~~~

- [ ] **Step 2: Run them**

Run:

~~~~bash
(cd client && npx eslint e2e && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
  106 passed
~~~~

- [ ] **Step 3: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/e2e/accessibility.spec.ts client/e2e/dashboard.spec.ts client/e2e/reading.spec.ts client/e2e/screens.spec.ts
git commit -q -F - <<'EOF'
test(e2e): the dashboard as the start page on the sample data: its panels, Only mine by the account's email, the threshold, paging, the keyboard, axe in light and dark

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 10: The README and the design log

Records Decisions 82 to 95, `GET dashboard`, an account's email, the projections and the upgrade (stop the servers on the older version first).

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: The README and the design log**

In `README.md`, replace:

~~~~markdown

Each server keeps its own index (`Search:IndexPath`) and brings it up to date from the database every second, so several servers behind a load balancer converge within seconds; a search answers from the server's own index, and says `rebuilding: true` while that index is being rebuilt (its results may then be incomplete). An administrator's `POST search/rebuild` makes every server rebuild its index from the database. An index written by an older VITALS (4a's, before hosts' first labels, dates and sizes were kept) is rebuilt once when the server starts.

## Exports

Everyone who can read a system or component can export it, as one stand-alone HTML file, as a PDF, as a Word document (`.docx`), as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top (and a PDF on every page). A secret's value is never exported: a secret says only whether a value is stored in VITALS.
~~~~

with:

~~~~markdown

Each server keeps its own index (`Search:IndexPath`) and brings it up to date from the database every second, so several servers behind a load balancer converge within seconds; a search answers from the server's own index, and says `rebuilding: true` while that index is being rebuilt (its results may then be incomplete). An administrator's `POST search/rebuild` makes every server rebuild its index from the database. An index written by an older VITALS (4a's, before hosts' first labels, dates and sizes were kept) is rebuilt once when the server starts.

## The dashboard

`GET dashboard` is the work queue people see when they sign in, for anyone who can read, in four panels each paged on its own (`expiringPage`, `expiringPageSize`, `reviewPage`, …, `recentPageSize`; pages of 1 to 100 rows, 5 unless set), with archived records left out and days counted from today's UTC date:

- **Expiring soon:** certificates, secrets and watched dates (such as contract renewals) that expire within 90 days or have expired, soonest first, each with its days left, how soon (critical within 7 days or past, warning within 30, upcoming within 90), its system and component, its owner and its first internal support contact.
- **Needs review:** records past their review date, most overdue first, then, with `reviewThresholdDays` (1 to 3,650; 0 or none is off), records not reviewed (or, never reviewed, added) that many days ago or more, oldest first, each with its age against its class's cycle.
- **Incomplete:** records with required fields left empty (which ones), systems without an owner email, and systems with no knowledge entries on themselves or their components, most gaps first.
- **Recently updated by you:** the records you changed, latest first, with what changed ("Changed Identity and Environments", "Added KB-0031"); exports and reveals aren't changes.

`mine=true` narrows the first three to the records whose owner email or internal support contact's email is your account's email address, ignoring case (a component counts its system's people too). An account without an email gets everything, and the answer's `email` is null: an Administrator sets an account's address with the users API (`email` in `POST users` and `PUT users/{id}`, which must send it, null to clear it).

```bash
curl -s -b jar "$B/dashboard?mine=true&reviewThresholdDays=180&expiringPageSize=10" | jq '{email, mine, systems, expiring: [.expiring.items[] | {name, daysLeft, severity, record: .record.name}]}'
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -X PUT -H 'Content-Type: application/json' \
  -d '{"displayName":"Dana Whitfield","email":"dana.whitfield@riverton.example","roles":["Editor"],"isActive":true}' "$B/users/<id>"
```

In the app the dashboard is the start page (`/`, `/dashboard`, the rail's Dashboard). "Only mine", the review threshold ("Also show records not reviewed in 180+ days") and each panel's rows per page are saved as your preferences. Owners and contacts are matched through `RecordContacts`, and required fields left empty are read from `MissingFields`: both are rebuilt with every save, and filled in once for records saved before them when a server first starts on this version.

## Exports

Everyone who can read a system or component can export it, as one stand-alone HTML file, as a PDF, as a Word document (`.docx`), as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top (and a PDF on every page). A secret's value is never exported: a secret says only whether a value is stored in VITALS.
~~~~

In `README.md`, replace:

~~~~markdown

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme page) and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel; on the Systems list everyone ticks systems and exports them together, and Administrators also export every system at once (Bulk export). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. The top bar's search box and the Search page search everything (see "Search"). The Dashboard is a placeholder until sub-project 5. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:

~~~~

with:

~~~~markdown

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme page) and the reading screens: the dashboard (the start page; see "The dashboard"), the Systems list, each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel; on the Systems list everyone ticks systems and exports them together, and Administrators also export every system at once (Bulk export). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. The top bar's search box and the Search page search everything (see "Search"). Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:

~~~~

In `README.md`, replace:

~~~~markdown
| `npm run generate:api` | Regenerates `src/app/api/schema.d.ts` from the OpenAPI document. |
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` and the dev server with `npm start`, on data of their own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used; a Reader's bulk export of two ticked systems and an Administrator's of every system), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests start the API on port 5180 and the dev server on 4200, so those need to be free: stop your own `dotnet run` first, or give the run other ports (`VITALS_E2E_API_PORT=5380 VITALS_E2E_WEB_PORT=4400 npm run e2e`). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database (attachments included), bulk exports folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).

~~~~

with:

~~~~markdown
| `npm run generate:api` | Regenerates `src/app/api/schema.d.ts` from the OpenAPI document. |
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` and the dev server with `npm start`, on data of their own, signs in as the development administrator and walks through the screens (the dashboard, with Only mine, the review threshold and paging; reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used; a Reader's bulk export of two ticked systems and an Administrator's of every system), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests start the API on port 5180 and the dev server on 4200, so those need to be free: stop your own `dotnet run` first, or give the run other ports (`VITALS_E2E_API_PORT=5380 VITALS_E2E_WEB_PORT=4400 npm run e2e`). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database (attachments included), bulk exports folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).

~~~~

In `README.md`, replace:

~~~~markdown
- **What stays on each server:** the search index (`Search:IndexPath`, on the server's own disk; each server builds it from the database and follows the database's changes every second) and the folder where bulk exports are made (`Storage:BulkExportsPath`).
- **Rate limits count per server:** with two servers a person can make up to twice `Api:Limits:UnsafeRequestsPerWindow` changes and `Api:Limits:SearchRequestsPerWindow` searches in a window. To keep the limits, divide them by the number of servers (`Api__Limits__UnsafeRequestsPerWindow=60` and `Api__Limits__SearchRequestsPerWindow=150` for two).
- **Moving existing attachments:** attachments used to be files in `Storage:AttachmentsPath`. After the upgrade, the first server that has that folder (with files in it) copies each one into the database in the background, checks its size and SHA-256 against what was recorded when it was uploaded, and logs when it has finished. Until then a file not moved yet is read from the folder. A file that is missing or has changed is logged, left where it is and shows as "File unavailable" until an editor uploads it again. VITALS never deletes the folder or its files: once the log says the move has finished and the attachments have been checked, keep a copy and remove the folder. Upgrade one server first (the one with the folder), let the move finish, then add the others; a server without the folder leaves the move to one that has it.
- **Backups:** the database now holds the attachments, the data-protection keys and bulk exports waiting to be downloaded, besides everything else; back it up as before, and the secret key with it.

## Test
~~~~

with:

~~~~markdown
- **What stays on each server:** the search index (`Search:IndexPath`, on the server's own disk; each server builds it from the database and follows the database's changes every second) and the folder where bulk exports are made (`Storage:BulkExportsPath`).
- **Rate limits count per server:** with two servers a person can make up to twice `Api:Limits:UnsafeRequestsPerWindow` changes and `Api:Limits:SearchRequestsPerWindow` searches in a window. To keep the limits, divide them by the number of servers (`Api__Limits__UnsafeRequestsPerWindow=60` and `Api__Limits__SearchRequestsPerWindow=150` for two).
- **Moving existing attachments:** attachments used to be files in `Storage:AttachmentsPath`. After the upgrade, the first server that has that folder (with files in it) copies each one into the database in the background, checks its size and SHA-256 against what was recorded when it was uploaded, and logs when it has finished. Until then a file not moved yet is read from the folder. A file that is missing or has changed is logged, left where it is and shows as "File unavailable" until an editor uploads it again. VITALS never deletes the folder or its files: once the log says the move has finished and the attachments have been checked, keep a copy and remove the folder. Upgrade one server first (the one with the folder), let the move finish, then add the others; a server without the folder leaves the move to one that has it.
- **Upgrading to the dashboard's version:** stop every server on the older version before starting the new one. The first server to start fills in the dashboard's contacts and missing fields for every record (once, under the startup lock); a server still on the older version would save records without them, and those records would show wrongly under Only mine and Incomplete until they are saved again.
- **Backups:** the database now holds the attachments, the data-protection keys and bulk exports waiting to be downloaded, besides everything else; back it up as before, and the secret key with it.

## Test
~~~~

In `README.md`, replace:

~~~~markdown
| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation, and the export document every format renders. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments, the audit log and search's change feed and documents). |
| `src/Vitals.Search` | Search: attachments' text (PDF with PdfPig, Word, Excel and PowerPoint with the Open XML SDK) and the Lucene.NET index, its query, ranking and snippets. Lucene.NET is under the Apache License 2.0; its licence file also carries the notices of code it includes, among them one helper class (`LimitedConcurrencyLevelTaskScheduler`) under the Microsoft Limited Public License, which limits that code to Microsoft run-time technology such as .NET, which VITALS runs on (accepted on 2026-10-07). |
| `src/Vitals.Export` | The export renderers (HTML, PDF with PDFsharp and MigraDoc, Word with the Open XML SDK, Markdown, JSON) and the on-call summary's, the JSON export's schema, and the fonts HTML and PDF exports embed (SIL Open Font License, licences beside them). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
~~~~

with:

~~~~markdown
| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation, and the export document every format renders. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments, the audit log, search's change feed and documents, and the dashboard). |
| `src/Vitals.Search` | Search: attachments' text (PDF with PdfPig, Word, Excel and PowerPoint with the Open XML SDK) and the Lucene.NET index, its query, ranking and snippets. Lucene.NET is under the Apache License 2.0; its licence file also carries the notices of code it includes, among them one helper class (`LimitedConcurrencyLevelTaskScheduler`) under the Microsoft Limited Public License, which limits that code to Microsoft run-time technology such as .NET, which VITALS runs on (accepted on 2026-10-07). |
| `src/Vitals.Export` | The export renderers (HTML, PDF with PDFsharp and MigraDoc, Word with the Open XML SDK, Markdown, JSON) and the on-call summary's, the JSON export's schema, and the fonts HTML and PDF exports embed (SIL Open Font License, licences beside them). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
~~~~

In `docs/design-log.md`, replace:

~~~~markdown

**`Proxy:TrustPrivateNetworks` believes forwarded headers from any private or loopback address.** That means 10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16, 127.0.0.0/8, fc00::/7 and ::1, alongside listing proxies by address or network, which is still the stricter option. It is off by default. *Why:* Michael pointed out that installers usually don't know or control their load balancers' addresses. VITALS uses the headers only to recognise HTTPS (without them a TLS-terminating load balancer causes a redirect loop) and to count signed-out requests per client for the rate limit. Someone on the internal network who can reach a server directly could fake either, but neither grants access, and account lockout still protects passwords.

~~~~

with:

~~~~markdown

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
~~~~

- [ ] **Step 2: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: README and design log for 5a: the dashboard, GET dashboard, accounts' email, the projections and the upgrade

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Sub-project 5a exit criteria

Run, with the ports you chose free:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   797, Skipped:     0, Total:   797
Passed!  - Failed:     0, Passed:   888, Skipped:     0, Total:   888
      Tests  763 passed (763)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  106 passed
~~~~

- `dotnet build` reports 0 warnings; the five .NET test projects pass with the counts above; the client's unit tests, lint, `check:api` and the build checks pass (no budget warning: the initial bundle stays under 550 kB); Playwright passes every test.
- Signing in opens the dashboard; its four panels show the sample data as the sample does; Only mine narrows them to the account's records by its email (and is disabled, saying why, without one); the review threshold adds records not reviewed in that many days; each panel pages and remembers its rows per page; axe finds nothing in light or dark.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plans' code was reviewed while it was written (Decision 95).
- [ ] `docs/design-log.md` has the 5a section (Task 10) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** `feature/5a-dashboard` from main `89fb438` (after PR #37), built by session vitals-3d from these plans. Plans 1 and 2 are one pull request.
- **Final counts:** Search 112, Export 191, Core 578, Data 797, Api 888, with 0 warnings. `dotnet build` and `dotnet test` pass with no Node.js on the PATH. The client has 763 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 106 tests. The initial bundle is 546.77 kB of the 550 kB budget, and the dashboard is its own chunk.
- **Divergences:** none. Commit trailers name the model that wrote each commit, and the migration timestamps differ from the replay, as expected.
- **Michael's decisions applied:** the spec's §2 decisions and the approved samples (2026-10-08). The items under "For Michael" below were built as the plans decided and are raised in the pull request.
- **Reviews:** none beyond the review while the plans were written, as Michael chose on 2026-10-05.

## Next: sub-project 5b (reminders)

5b is reminders (spec 5 section 3 "5b"): the daily job, leased across servers; the pure planner; the digest email (MailKit, pinned); acknowledging; a record's reminders history; the Reminders log and settings pages.

- **For 5b:**
  - `RecordContacts` holds each record's owner and support contacts, internal or external, with emails in lower case: the recipients are its owner and internal rows with an email (a component's: its system's too), never `External` ones.
  - Each expiring row carries its record, `fieldKey` and `itemId`; `ExpiryWatches` rows are rebuilt on every save (new ids), so a reminder item is best keyed by record, field key, item id and expiry date, and an expiry date that changes closes it (spec 5: "renewing it closes it").
  - Acknowledge goes into the expiring and review tables as a last column (`.col-act`), as the sample has it, with the acknowledged row under its item; the panels are components of their own (`expiring-panel.ts`, `review-panel.ts`) with room in their style budgets for it, and the sample's ladder and ack styles can join them or a reminders component.
  - `DashboardService.SeverityOf` and its 7 / 30 / 90 edges match the default reminder windows; if the windows become settings the dashboard's bands could follow them.
  - Upgrading to 5a needs the older servers stopped first (the README says so): the first server on 5a fills in the dashboard's rows once, and a server still on the older version would save records without them. 5b's migration will need the same, once its job runs.
- **For Michael:**
  - **Accounts' email:** Only mine needs each person's account to have an email address. There is no users page yet, so an Administrator sets it through the API (`PUT /api/v1/users/{id}` with `email`; the README shows how). The development administrator has none, so its dashboard starts with Only mine turned off and the note. A users page, or `Seed:AdminEmail`, could come later, and single sign-on will supply it.
  - **"No owner email, so its owner gets no reminders."** replaces the sample's "so no one gets its reminders", which won't be true once 5b writes to internal contacts too. Keep it?
  - **Components in Needs review:** components have their own review dates (on their system's class's cycle), so an overdue component shows as its own row ("Component of Harbor HR · 10 days overdue"). The sample shows only systems. Keep them, or show systems only?
  - **Expired items stay at the top** of Expiring soon until they are renewed, however long ago they expired. Should items expired for more than, say, a year drop off?
  - **Only mine and "Recently updated by you":** spec 5 says Only mine narrows every panel; it narrows the first three and leaves "Recently updated by you" as it is, since that panel is the person's own changes already. Narrow it too?
  - **Components in Incomplete:** a component's required fields left empty make it a row of its own ("in Harbor HR"); owner email and knowledge entries are asked of systems only. Keep it?
  - **The day line** leaves out the organization's name ("· Riverton County IT" in the sample): only the export theme holds it. Use the export theme's organization here too?
