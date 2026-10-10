# VITALS 7, plan 3: the Audit log, the admin additions, the end-to-end tests and the documents. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The rest of sub-project 7, on plans 1 and 2. **The Audit log** (`/admin/audit`, Administrators, the approved sample `audit-log.html`): every save in VITALS the way History shows a record's, newest first by day with Show more (choice 11); the text, Area, Action, Person (every account, VITALS (automatic) and No account (unknown names), choice 12) and dates in the address; sign-in activity with its method, address, browser and reason; names, never "you" (choice 14); Download CSV, which prepares the file, saves it whole, says so, can be stopped, and throws away one that broke off (choice 10). **The admin additions** (`admin-additions.html`): an Audit group on the Administration overview with the Audit log row and its figures (choice 8); section 04 of Settings, "Keep sign-in activity for", with the estimate and the warning before a shorter period, and what a longer one doesn't bring back (choices 8 and 9), and a side panel of what the log keeps; "See all in the audit log" on an account's Recent activity, which stays changes only (choice 13); "Sign-in activity" on the Sign-in page. **Playwright:** an Editor changes a record and a Reader sees the words marked in its History; an Administrator filters the Audit log to sign-in activity and downloads the CSV; axe in light and dark. The README and the design log (Decisions 176 to 187).

**Architecture:**
- **The Audit log (Task 1):** `admin/audit-log-page.{ts,html}` on plan 2's parts (`save-days`, `save-entry`, `save-detail`), `admin/audit-log-words.ts` (the filters and their words), `admin/csv-status.ts` (the download's states); `audit.service.ts` fetches the CSV and the retention; the route and the ledger and CSV icons.
- **The admin additions (Task 2):** `admin/audit-row.ts` (the overview's row), `admin/keep-activity.ts` (the setting, its estimate and warning), `admin/audit-keeps.ts` (the side panel); `admin-overview-page.ts`, `settings-page.*`, `settings-words.ts`, `account-activity.ts`, `user-page.html`, `sign-in-page.html`.
- **Tests and documents (Tasks 3 and 4):** `e2e/history.spec.ts` (new), `e2e/accessibility.spec.ts`; `README.md`, `docs/design-log.md`.

**Tech Stack:** Angular 22, Vitest, Playwright with axe, as before. No new package.

**Spec:** `docs/superpowers/specs/2026-10-10-vitals-audit-history-design.md`, sections 3.2, 3.4 and 5, and choices 8 to 14. **Samples (approved by Michael on 2026-10-10):** `docs/design-samples/audit-history/audit-log.html` and `admin-additions.html`. **Plans 1 and 2:** `2026-10-10-audit-history-1-api.md` and `2026-10-10-audit-history-2-history-view.md` (Decisions 176 to 184).

**Out of scope here:** undo or restore from history, logging session timeouts, finer roles, the Windows and SQL Server first run (spec 6).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The Audit log at `/admin/audit` for Administrators: every save, like History; each entry's detail and a link to what changed where it still exists (spec 3.2) | Task 1, Decision 185 |
| Filters: area, action, person, dates, text; in the address (spec 3.2) | Task 1, Decision 185 |
| Sign-in events show the method, the address and browser, and a refusal's reason (spec 3.2) | Task 1 |
| Download CSV with the current filters (spec 3.2) | Task 1 |
| A download that breaks off is thrown away (choice 10) | Task 1, Decision 185 |
| Show more, not numbered pages (choice 11) | Task 1 |
| The Person filter includes VITALS (automatic) and No account (unknown names) (choice 12) | Task 1 |
| Names, never "you" (choice 14) | Tasks 1 and 2 |
| An Audit log card on the Administration overview, with its figures (spec 3.2, choice 8) | Task 2, Decision 185 |
| "Keep sign-in activity for" on the Settings page, 30 to 3,650 days, 365 (spec 3.4), with the estimate (choice 8) | Task 2, Decision 185 |
| The warning before a shorter period; a longer one restores nothing (choice 9) | Task 2 |
| "See all" on an account's recent activity, filtered to the person; recent activity stays changes only (spec 3.2, choice 13) | Task 2 |
| "Sign-in activity" on the Sign-in page, filtered to Sign-in (spec 3.2) | Task 2 |
| Client unit tests for the Audit log page and the setting (spec 5) | Tasks 1 and 2 |
| Playwright: an Editor changes a record, a Reader sees the words marked; an Administrator filters to sign-ins and downloads the CSV; axe in light and dark (spec 5) | Task 3 |
| Direction A, as the samples; the differences said | Tasks 1 and 2, Decision 186 |
| Done when the plans' own checks pass: no review rounds, no screenshot sign-off (Michael, 2026-10-05) | "7 exit criteria" |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plans 1 and 2 (176 to 184). Task 4 records 176 to 187 in `docs/design-log.md`.

185. **The Audit log page and the admin additions** (Tasks 1 and 2). `/admin/audit` (Administrators, loaded when first opened) keeps `q` (once typing pauses), `area`, `action` (one of the sample's fifteen, each a group of the API's actions), `person` (a user name, `sys` or `none`), `from` and `to` in the address; `via=account` (from See all) adds a way back to the account. Download CSV fetches the whole file and saves it once it has arrived, says how big it was, offers Cancel while it prepares, and on a failure says nothing was saved, with Try again. The overview gains an Audit group with the Audit log row (the newest change; changes in 7 days, sign-ins today, failures in 7 days, days kept); Settings gains section 04, "Keep sign-in activity for" with its range, the estimate of a shorter period (asked of `GET audit/retention` once typing pauses) and its warning, or the note that a longer one brings nothing back, two bars, and "What the audit log keeps" beside it; Recent activity's "See all in the audit log" opens `/admin/audit?person=…&via=account`; the Sign-in page's "Sign-in activity" opens `/admin/audit?area=signIn`. *Why:* spec 3.2 and 3.4, choices 8 to 14, and the samples.
186. **Where the screens differ from the approved samples** (plan 2 and Tasks 1 and 2). The History count shows on the History view, not the Record view (the record page doesn't ask for the history); "Components" says how many are archived only when some are; the clean-up's author is "VITALS · daily clean-up", other automatic saves just VITALS; a template publish shows the version change, not the fields it changed; the CSV's broken-off message doesn't count rows; the Settings side panel keeps "Where the name appears" above "What the audit log keeps"; a lookup value's code shows when the change recorded it; the newest save is the one open by default. *Why:* saying only what VITALS knows.
187. **Accepted for now, for Michael to confirm.** A refused sign-in that named an account is recorded as that account's (so the person filter finds it); the link history still says Microsoft sign-in refused it. A lockout is one Lockout event; the bare change of "Locked out until" that came with it is no longer recorded. "Sign-ins today" is the server's day; the CSV's row estimate is the number of events. The text filter matches names as they are now (a record renamed since is found by its new name). Break-glass sign-ins leave an account's Recent activity (they are in the Audit log, under Sign-in). *Why:* each keeps to the spec and the samples' intent, but changes something Michael may care about.

## Conventions for every task

- Plans 1 and 2 come first, on the same branch (`feature/audit-history`). Plans 1 to 3 are one pull request; "Status at merge", at the end of this plan, is filled in when it merges.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH`, after `npm ci` in `client/`. Commit trailers name the model that wrote the commit (the plans show `Claude Opus 5.5`; put your own).
- The client's tests run in Node with jsdom (`npm test`): a spec that names something not yet written fails the whole run, so a task's "see them fail" step shows the first compile errors; a task whose specs only use what exists shows its failing tests instead.
- `npm run build` must stay free of warnings: the first screen's bundle under 550 kB, each component's styles under 4 kB.
- The end-to-end tests need ports 5180 and 4200 free, or `VITALS_E2E_API_PORT` and `VITALS_E2E_WEB_PORT` set to free ones (README, "The Angular client").
- **Counts at the start** (after plans 1 and 2): Email 30, Search 112, Export 191, Core 595, Data 997, Api 1077 tests; the client 1107; Playwright 137.

## File map (created or changed in this plan)

```
client/src/app/api/types.ts, audit/audit.service.ts                                 the CSV and the retention (Task 1)
client/src/app/admin/audit-log-page.ts, audit-log-page.html, audit-log-words.ts,
  csv-status.ts (new), admin.routes.ts, admin-icon.ts                               the Audit log (Task 1)
client/src/app/admin/audit-row.ts, keep-activity.ts, audit-keeps.ts (new)           the overview's row, the setting (Task 2)
client/src/app/admin/admin-overview-page.ts, settings-page.ts, settings-page.html,
  settings-words.ts, account-activity.ts, user-page.html, sign-in-page.html         (Task 2)
client/src/app/admin/testing.ts, *.spec.ts                                          the tests (Tasks 1 and 2)
client/e2e/history.spec.ts (new), accessibility.spec.ts                             (Task 3)
README.md, docs/design-log.md                                                       (Task 4)
```

---

### Task 1: The Audit log

Decision 185. The page, its filters and their words, the CSV's states, the route and the icons.

**Files:**
- Create: `client/src/app/admin/audit-log-page.ts`, `audit-log-page.html`, `audit-log-words.ts`, `csv-status.ts` (all in `client/src/app/admin/`)
- Modify: `client/src/app/admin/admin.routes.ts`, `client/src/app/admin/admin-icon.ts`, `client/src/app/api/types.ts`, `client/src/app/audit/audit.service.ts`
- Test: `client/src/app/admin/audit-log-page.spec.ts`, `audit-log-words.spec.ts` (new)

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/admin/audit-log-page.spec.ts`:

~~~~ts
import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { AuditRetention, AuditSaves } from '../api/types';
import { ACCOUNTS as AUDIT_ACCOUNTS, DANA, NOW, RECORDS, at, event, harborChange, save } from '../audit/testing';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { AuditLogPage } from './audit-log-page';
import { ACCOUNTS, userList } from './testing';

/** The Audit log's first page, as the sample tells it: a sign-in, then Harbor HR's six-field change. */
function saves(overrides: Partial<AuditSaves> = {}): AuditSaves {
  return {
    saves: [
      harborChange(),
      save(at(10, 10, 8, 12, 47), [event({ entityType: 'User', entityId: DANA, recordId: null, area: 'signIn', action: 'signIn', what: 'Dana Whitfield', changes: { with: 'microsoft', email: 'dana.whitfield@riverton.example', ip: '10.20.31.144' } })], DANA),
    ],
    matching: 48206,
    events: 159_080,
    total: 48206,
    firstAt: new Date(2025, 0, 14, 9, 0).toISOString(),
    next: at(10, 10, 8, 12, 47),
    records: RECORDS,
    accounts: AUDIT_ACCOUNTS,
    ...overrides,
  };
}

const RETENTION: AuditRetention = { days: 365, keptDays: 365, before: '2025-10-10T14:32:00Z', removes: 0, firstAt: new Date(2025, 0, 14, 9, 0).toISOString(), runsAt: '02:00:00' };

describe('the Audit log page', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'admin/audit', component: AuditLogPage }]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: LookupsService, useValue: { label: (_: string, code: string) => code } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function step(ms = 0): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, ms));
    TestBed.tick();
  }

  function request(check: (r: TestRequest['request']) => boolean = () => true): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/audit/saves' && check(r));
  }

  async function open(query = '', answer: AuditSaves = saves()) {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(`/admin/audit${query}`);
    await step();
    request().flush(answer);
    http.expectOne((r) => r.url === '/api/v1/users').flush(userList(ACCOUNTS));
    http.expectOne('/api/v1/audit/retention').flush(RETENTION);
    await step();
    return { harness, page: harness.fixture.nativeElement as HTMLElement };
  }

  const entries = (page: HTMLElement) => [...page.querySelectorAll('app-save-entry .hent__sum')].map((e) => words(e));

  it('lists every save by day, newest first and the newest open, with how long sign-in activity is kept', async () => {
    const { page } = await open();

    expect(words(page.querySelector('.page-sub'))).toBe('Every change anyone made in VITALS, and every sign-in. Changes are kept for good; sign-in activity for 365 days, as Settings says.');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Audit log Changes kept forever · sign-in activity 365 days 48,206 saves since Jan 14, 2025');
    expect(words(page.querySelector('.tlog__pos'))).toBe('Showing 2 of 48,206 saves');
    expect(entries(page)).toEqual(['Changed Long description, Servers and 4 more', 'Signed in with Microsoft']);
    expect(words(page.querySelector('app-save-entry .hdet__head'))).toBe('Saved at 14:05:12 · 6 fields in one save · Labels from Vended System v3 See it in Harbor HR’s history');
    expect([...page.querySelectorAll<HTMLOptionElement>('#al-person option')].slice(0, 3).map((o) => o.textContent?.trim())).toEqual(['Anyone', 'VITALS (automatic)', 'No account (unknown names)']);
    expect([...page.querySelectorAll<HTMLOptionElement>('#al-act option')].map((o) => o.value)).toContain('wrongpw');
    expect(words(page.querySelector('.reg__foot'))).toBe('The log goes back to Jan 14, 2025. Show more');
  });

  it('opens a sign-in to its method, address and browser', async () => {
    const { page } = await open();

    page.querySelectorAll<HTMLButtonElement>('app-save-entry .hent__sum')[1]!.click();
    await step();

    const facts = [...page.querySelectorAll('app-save-entry')[1]!.querySelectorAll('.facts > div')].map((f) => words(f));
    expect(facts).toEqual(['Method Microsoft', 'Account Dana Whitfield dwhitfield · Editor', 'Microsoft account dana.whitfield@riverton.example', 'IP address 10.20.31.144']);
  });

  it('keeps its filters in the address and asks the API for what they say', async () => {
    const { page } = await open('?area=signIn&action=wrongpw&person=none&from=2026-09-11&to=2026-10-10');

    expect(words(page.querySelector('.tlog__chips'))).toBe('Area: Sign-in Action: Wrong password Person: No account (unknown names) Dates: Sep 11 to Oct 10 Clear all');
    expect(words(page.querySelector('.tlog__pos'))).toBe('Showing 2 of 48,206 matching saves · about 159,080 CSV rows');
    expect(words(page.querySelector('.reg__foot'))).toBe('The CSV downloads exactly these saves. Show more');

    const select = page.querySelector<HTMLSelectElement>('#al-person')!;
    select.value = 'dwhitfield';
    select.dispatchEvent(new Event('change'));
    await step();
    const asked = request();
    expect([asked.request.params.get('area'), asked.request.params.getAll('action'), asked.request.params.get('userName'), asked.request.params.get('who'), asked.request.params.get('from')]).toEqual([
      'signIn',
      ['wrongPassword'],
      'dwhitfield',
      null,
      new Date(2026, 8, 11).toISOString(),
    ]);
    asked.flush(saves());
    await step();

    page.querySelector<HTMLButtonElement>('.tlog__chips .linkbtn')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/admin/audit');
    request().flush(saves());
  });

  it('filters by text once typing pauses', async () => {
    const { page } = await open();

    const q = page.querySelector<HTMLInputElement>('#al-q')!;
    q.value = 'harbor';
    q.dispatchEvent(new Event('input'));
    await step(300);
    await step();

    expect(TestBed.inject(Router).url).toBe('/admin/audit?q=harbor');
    expect(request().request.params.get('q')).toBe('harbor');
  });

  it('says when nothing matches', async () => {
    const { page } = await open('?q=payroll&area=users', saves({ saves: [], matching: 0, events: 0, next: null }));

    expect(words(page.querySelector('.regmsg'))).toBe(
      'Nothing matches these filters No saves match text “payroll”, area Users and roles. The text search looks at names of records, templates, accounts, lookups and settings, and at user names and emails in sign-in events. Clear all filters',
    );
  });

  it('shows more, older saves at the end', async () => {
    const { page } = await open();

    page.querySelector<HTMLButtonElement>('.reg__foot .btn')!.click();
    await step();
    request((r) => r.params.get('before') === at(10, 10, 8, 12, 47)).flush(
      saves({ saves: [save(at(10, 9, 17, 31, 12), [event({ entityType: 'AuditLog', entityId: 'csv', recordId: null, area: 'exports', action: 'export', what: 'The audit log' })])], next: null }),
    );
    await step();

    expect(entries(page).at(-1)).toBe('Downloaded the audit log as CSV');
    expect(page.querySelector('.reg__foot .btn')).toBeNull();
  });

  it('opened from an account’s See all, leads back to it', async () => {
    const { page } = await open('?person=dwhitfield&via=account');

    expect(words(page.querySelector('.backline'))).toBe('Dana Whitfield’s account Opened from “See all” on Dana Whitfield’s recent activity');
    expect(page.querySelector('.backline a')?.getAttribute('href')).toBe('/admin/users/dwhitfield');
  });

  it('downloads the CSV whole, and says so', async () => {
    const created = vi.fn(() => 'blob:csv');
    const revoked = vi.fn();
    Object.assign(URL, { createObjectURL: created, revokeObjectURL: revoked });
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    const { page } = await open('?area=signIn');

    page.querySelector<HTMLButtonElement>('#csv')!.click();
    await step();
    expect(words(page.querySelector('.dl'))).toBe(
      'Preparing the CSV: area Sign-in 48,206 saves, about 159,080 rows: one per changed field, with when, who, area, action, what, field, old and new. Secrets stay redacted. It downloads by itself when it’s ready; you can keep using the log. Cancel',
    );
    const csv = http.expectOne((r) => r.url === '/api/v1/audit/export.csv' && r.params.get('area') === 'signIn');
    csv.flush(new Blob(['When,Who\r\na,b\r\nc,d\r\n']), { headers: new HttpHeaders({ 'Content-Disposition': 'attachment; filename="vitals-audit-2026-10-10.csv"' }) });
    await step(10);
    await step();

    expect(click).toHaveBeenCalled();
    expect(words(page.querySelector('.dl'))).toBe('Downloaded vitals-audit-2026-10-10.csv 2 rows from 48,206 saves (area Sign-in). The download is in this log too, under Exports, with these filters. Dismiss');
    expect(show).toHaveBeenCalledWith('Downloaded vitals-audit-2026-10-10.csv.');
    click.mockRestore();
  });

  it('throws away a download that broke off, and stops one when asked', async () => {
    const { page } = await open();

    page.querySelector<HTMLButtonElement>('#csv')!.click();
    await step();
    http.expectOne((r) => r.url === '/api/v1/audit/export.csv').error(new ProgressEvent('error'));
    await step();
    expect(words(page.querySelector('.dl strong'))).toBe('The CSV didn’t download');

    page.querySelectorAll<HTMLButtonElement>('.dl .btn')[0]!.click();
    await step();
    const again = http.expectOne((r) => r.url === '/api/v1/audit/export.csv');
    page.querySelector<HTMLButtonElement>('.dl .btn')!.click();
    await step();
    expect(again.cancelled).toBe(true);
    expect(page.querySelector('.dl')).toBeNull();
    expect(show).toHaveBeenCalledWith('Stopped. Nothing was downloaded.');
  });
});
~~~~

Create `client/src/app/admin/audit-log-words.spec.ts`:

~~~~ts
import { NO_FILTERS, auditRequest, filterWords } from './audit-log-words';

describe('audit-log-words', () => {
  it('asks the API for the filters: an action as its actions, a person by user name or who, days in the reader’s time zone', () => {
    expect(auditRequest({ q: ' harbor ', area: 'records', action: 'archived', person: 'dwhitfield', from: '2026-09-11', to: '2026-10-10' })).toEqual({
      q: 'harbor',
      area: 'records',
      action: ['archive', 'restore'],
      userName: 'dwhitfield',
      who: null,
      from: new Date(2026, 8, 11).toISOString(),
      to: new Date(2026, 9, 11).toISOString(),
    });
    expect(auditRequest({ ...NO_FILTERS, person: 'sys' })).toMatchObject({ userName: null, who: 'automatic', action: [] });
    expect(auditRequest({ ...NO_FILTERS, person: 'none' })).toMatchObject({ userName: null, who: 'noAccount' });
    expect(auditRequest(NO_FILTERS)).toEqual({ q: null, area: null, action: [], userName: null, who: null, from: null, to: null });
  });

  it('says the filters in words', () => {
    const person = (p: string) => (p === 'dwhitfield' ? 'Dana Whitfield' : p);

    expect(filterWords({ q: 'payroll', area: 'users', action: '', person: '', from: '', to: '' }, person, '2026-10-10')).toBe('text “payroll”, area Users and roles');
    expect(filterWords({ ...NO_FILTERS, action: 'signin', person: 'dwhitfield', from: '2026-09-11' }, person, '2026-10-10', ' · ')).toBe('action Signed in · person Dana Whitfield · Sep 11 to today');
    expect(filterWords({ ...NO_FILTERS, to: '2025-12-31' }, person, '2026-10-10')).toBe('the start to Dec 31, 2025');
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include 'src/app/admin/audit-log-*.spec.ts' 2>&1 | grep -oE "TS[0-9]+: [^[]+" | sort -u | head -3)
~~~~

Expected:

~~~~text
TS2305: Module '"../api/types"' has no exported member 'AuditRetention'.
TS2307: Cannot find module './audit-log-page' or its corresponding type declarations.
TS2307: Cannot find module './audit-log-words' or its corresponding type declarations.
~~~~

- [ ] **Step 3: The page, its words and the CSV**

In `client/src/app/admin/admin-icon.ts`, replace:

~~~~ts

export type AdminIconName = 'at' | 'door' | 'globe' | 'grip' | 'lookup' | 'org' | 'userplus' | 'users' | 'userx';

~~~~

with:

~~~~ts

export type AdminIconName = 'at' | 'csv' | 'door' | 'globe' | 'grip' | 'ledger' | 'lookup' | 'org' | 'userplus' | 'users' | 'userx';

~~~~

In `client/src/app/admin/admin-icon.ts`, replace:

~~~~ts
        @case ('at') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M16 8v5a2.5 2.5 0 0 0 5 0v-1a9 9 0 1 0-3.5 7.1"/> }
        @case ('door') { <svg:path d="M14 4h5v16h-5"/><svg:path d="M3 12h11M10 8l4 4-4 4"/> }
        @case ('globe') { <svg:circle cx="12" cy="12" r="9"/><svg:path d="M3 12h18M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.5 5.6 12 3z"/> }
        @case ('grip') { <svg:path d="M9 6h.01M15 6h.01M9 12h.01M15 12h.01M9 18h.01M15 18h.01"/> }
        @case ('lookup') { <svg:rect x="3" y="4" width="18" height="16" rx="1"/><svg:path d="M3 9.3h18M3 14.7h18M8 4v16"/> }
~~~~

with:

~~~~ts
        @case ('at') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M16 8v5a2.5 2.5 0 0 0 5 0v-1a9 9 0 1 0-3.5 7.1"/> }
        @case ('csv') { <svg:path d="M6 3h8l5 5v13H6z"/><svg:path d="M14 3v5h5"/><svg:path d="M8.5 12h7M8.5 15.5h7M12 12v7"/> }
        @case ('door') { <svg:path d="M14 4h5v16h-5"/><svg:path d="M3 12h11M10 8l4 4-4 4"/> }
        @case ('globe') { <svg:circle cx="12" cy="12" r="9"/><svg:path d="M3 12h18M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.5 5.6 12 3z"/> }
        @case ('grip') { <svg:path d="M9 6h.01M15 6h.01M9 12h.01M15 12h.01M9 18h.01M15 18h.01"/> }
        @case ('ledger') { <svg:path d="M5 3h11l3 3v15H5z"/><svg:path d="M8.5 8h7M8.5 12h7M8.5 16h4"/><svg:path d="M15 3v3h4"/> }
        @case ('lookup') { <svg:rect x="3" y="4" width="18" height="16" rx="1"/><svg:path d="M3 9.3h18M3 14.7h18M8 4v16"/> }
~~~~

In `client/src/app/admin/admin.routes.ts`, replace:

~~~~ts
    title: 'Template',
  },
  {
~~~~

with:

~~~~ts
    title: 'Template',
  },
  { path: 'audit', loadComponent: () => import('./audit-log-page').then((m) => m.AuditLogPage), canActivate: [adminGuard], title: 'Audit log' },
  {
~~~~

Create `client/src/app/admin/audit-log-page.html`:

~~~~html
<section class="screen" aria-labelledby="page-title">
  <div class="page-head">
    <div>
      <p class="eyebrow"><a routerLink="/admin">Administration</a> <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p>
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Audit log</h1>
      <p class="page-sub">
        Every change anyone made in VITALS, and every sign-in. Changes are kept for good; sign-in activity for {{ keptDays() === null ? 'as long as' : keptDays()!.toLocaleString('en-US') + ' days, as' }} <a routerLink="/admin/settings">Settings</a> says.
      </p>
      @if (fromAccount()) {
        <p class="backline">
          <a [routerLink]="['/admin/users', filters().person]"><app-icon name="arrow" size="xs" />{{ personName(filters().person) }}’s account</a>
          <span class="muted">Opened from “See all” on {{ personName(filters().person) }}’s recent activity</span>
        </p>
      }
    </div>
    <div class="actions">
      <button class="btn" type="button" id="csv" aria-describedby="csv-help" [attr.aria-disabled]="csvState()?.kind === 'preparing' ? 'true' : null" (click)="csv()">
        @if (csvState()?.kind === 'preparing') {
          <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>Preparing…</span>
        } @else {
          <app-admin-icon name="csv" /><span>Download CSV</span>
        }
      </button>
    </div>
  </div>
  <p class="sr-only" id="csv-help">Downloads every event the filters below show, one row per changed field.</p>

  <div class="dlslot" role="status" aria-live="polite">
    @if (csvState(); as state) {
      <app-csv-status [state]="state" [what]="csvWhat()" [saves]="first()?.matching ?? 0" [rows]="first()?.events ?? 0" (stopped)="cancelCsv()" (retry)="csv()" (dismiss)="dismissCsv()" />
    }
  </div>

  <section class="reg alreg tlog" aria-labelledby="al-title">
    <div class="reg__strip" aria-hidden="true">
      <span>VITALS · Audit log</span>
      <span>Changes kept forever{{ keptDays() === null ? '' : ' · sign-in activity ' + keptDays()!.toLocaleString('en-US') + ' days' }}</span>
      <span>{{ strip() }}</span>
    </div>
    <h2 class="sr-only" id="al-title">Audit log events</h2>
    <form class="reg__filters" [class.is-open]="filtersOpen()" id="alf" role="search" aria-label="Filter the audit log" (submit)="$event.preventDefault()">
      <div class="fcell fcell--q">
        <label class="label" for="al-q">Name, user name or email</label>
        <div class="qrow">
          <div class="qbox">
            <app-icon name="search" />
            <input #q class="input" type="search" id="al-q" placeholder="Harbor HR, gliu, an email…" autocomplete="off" spellcheck="false" maxlength="200" [value]="text()" (input)="text.set($any($event.target).value)" />
            @if (text()) {
              <button class="qbox__clear" type="button" aria-label="Clear the search" (click)="unchip('q'); q.focus()"><app-icon name="x" size="xs" /></button>
            }
          </div>
          <button class="btn fmore fmore--al" type="button" aria-controls="alf" [attr.aria-expanded]="filtersOpen()" (click)="filtersOpen.set(!filtersOpen())">
            <app-icon name="filter" size="xs" />Filters
            @if (filterCount() > 0) {
              <span class="count">{{ filterCount() }}</span>
            }
          </button>
        </div>
      </div>
      <div class="fcell">
        <label class="label" for="al-area">Area</label>
        <span class="select select--block">
          <select id="al-area" (change)="set('area', $event)">
            <option value="" [selected]="!filters().area">Every area</option>
            @for (a of areas; track a.area) {
              <option [value]="a.area" [selected]="filters().area === a.area">{{ a.name }}</option>
            }
          </select>
          <app-icon name="down" size="xs" />
        </span>
      </div>
      <div class="fcell">
        <label class="label" for="al-act">Action</label>
        <span class="select select--block">
          <select id="al-act" (change)="set('action', $event)">
            <option value="" [selected]="!filters().action">Any action</option>
            @for (a of actions; track a.key) {
              <option [value]="a.key" [selected]="filters().action === a.key">{{ a.name }}</option>
            }
          </select>
          <app-icon name="down" size="xs" />
        </span>
      </div>
      <div class="fcell">
        <label class="label" for="al-person">Person</label>
        <span class="select select--block">
          <select id="al-person" (change)="set('person', $event)">
            <option value="" [selected]="!filters().person">Anyone</option>
            <option [value]="automatic" [selected]="filters().person === automatic">VITALS (automatic)</option>
            <option [value]="noAccount" [selected]="filters().person === noAccount">No account (unknown names)</option>
            @for (p of people(); track p.userName) {
              <option [value]="p.userName" [selected]="filters().person === p.userName">{{ p.name }}</option>
            }
          </select>
          <app-icon name="down" size="xs" />
        </span>
      </div>
      <div class="fcell">
        <label class="label" for="al-from">From</label>
        <input class="input" type="date" id="al-from" [max]="today()" [value]="filters().from" (change)="set('from', $event)" />
      </div>
      <div class="fcell">
        <label class="label" for="al-to">To</label>
        <input class="input" type="date" id="al-to" [max]="today()" [value]="filters().to" (change)="set('to', $event)" />
      </div>
    </form>

    <div class="reg__status">
      <span class="tlog__pos" role="status" tabindex="-1">
        @if (first(); as p) {
          @if (filtered()) {
            @if (p.matching > saves().length) {
              Showing <strong>{{ saves().length }}</strong> of {{ p.matching.toLocaleString('en-US') }} matching saves
            } @else {
              <strong>{{ p.matching }}</strong> {{ p.matching === 1 ? 'save matches' : 'saves match' }}
            }
            · about {{ p.events.toLocaleString('en-US') }} CSV {{ p.events === 1 ? 'row' : 'rows' }}
          } @else {
            Showing <strong>{{ saves().length }}</strong> of {{ p.total.toLocaleString('en-US') }} {{ p.total === 1 ? 'save' : 'saves' }}
          }
        } @else if (!failure()) {
          Loading the audit log…
        }
      </span>
      @if (filtered()) {
        <span class="tlog__chips">
          @for (chip of chips(); track chip.key) {
            <button class="fchip" type="button" [attr.aria-label]="'Remove the filter ' + chip.label + ': ' + chip.value" (click)="unchip(chip.key)">
              <span>{{ chip.label + ': ' }}<b>{{ chip.value }}</b></span><app-icon name="x" size="xs" />
            </button>
          }
          <button class="linkbtn" type="button" (click)="clear()">Clear all</button>
        </span>
      }
      <span class="rpp">Times are your own ({{ zone }})</span>
    </div>

    @if (failure(); as failure) {
      <div class="regmsg" role="alert">
        <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
        <div class="regmsg__body">
          <h3>The audit log didn’t load</h3>
          <p>{{ failure }}</p>
          <div class="actions"><button class="btn" type="button" (click)="page.reload()"><app-icon name="retry" />Try again</button></div>
        </div>
      </div>
    } @else if (first(); as p) {
      @if (saves().length === 0) {
        <div class="regmsg">
          <span class="slot" aria-hidden="true"><app-icon name="search" /></span>
          <div class="regmsg__body">
            <h3>Nothing matches these filters</h3>
            <p>No saves match {{ words() }}. The text search looks at names of records, templates, accounts, lookups and settings, and at user names and emails in sign-in events.</p>
            <div class="actions"><button class="btn btn--primary" type="button" (click)="clear()">Clear all filters</button></div>
          </div>
        </div>
      } @else {
        <app-save-days [views]="views()" [ctx]="ctx()" [open]="open()" prefix="a" (toggled)="toggle($event)" />
      }
      <div class="reg__foot">
        <span>{{ filtered() ? 'The CSV downloads exactly these saves.' : p.firstAt ? 'The log goes back to ' + formatDay(p.firstAt) + '.' : 'The log is empty.' }}</span>
        @if (next()) {
          <button class="btn" type="button" [disabled]="loadingMore()" (click)="more()"><app-icon name="down" />Show more</button>
        }
      </div>
    }
  </section>
</section>
~~~~

Create `client/src/app/admin/audit-log-page.ts`:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, linkedSignal, resource, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import type { Subscription } from 'rxjs';
import { type AuditSave, type AuditSaves, type UserList, apiBase } from '../api/types';
import { AuditService } from '../audit/audit.service';
import { SaveDays } from '../audit/save-days';
import { contextOf, formatDayOf, localDay, viewOf } from '../audit/save-view';
import { zoneName } from '../history/record-history';
import { CLOCK } from '../shared/dates';
import { debounced } from '../shared/debounced';
import { Icon } from '../shared/icon';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { AdminIcon } from './admin-icon';
import { ACTIONS, AREAS, AUTOMATIC, type AuditLogFilters, NO_ACCOUNT, NO_FILTERS, actionName, areaName, auditRequest, filterWords, shortDay } from './audit-log-words';
import { CsvStatus, type CsvState } from './csv-status';

/** How many saves a page brings. */
const PAGE = 15;

/**
 * The Audit log (`/admin/audit`, the audit history spec 3.2 and the audit-log sample; choices 10 to 14): every save in
 * VITALS, newest first, with filters for the area, the action, the person, the dates and a name, user name or email,
 * all kept in the address; each save opens to its detail; Show more pages back; Download CSV downloads what the filters
 * show, whole or not at all.
 */
@Component({
  selector: 'app-audit-log-page',
  imports: [AdminIcon, CsvStatus, Icon, RouterLink, SaveDays],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './audit-log-page.html',
  styles: `
    .alreg .reg__filters { grid-template-columns: minmax(var(--q-min), 1.7fr) repeat(3, minmax(0, 1fr)) repeat(2, minmax(0, 0.85fr)); }
    .alreg .fcell .input[type="date"] { padding: 0 var(--s-2); font-size: var(--fs-sm); }
    .fmore--al { display: none; }
    .backline { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; font-size: var(--fs-sm); margin-top: var(--s-2); }
    .backline a { display: inline-flex; align-items: center; gap: var(--s-1); font-weight: 600; }
    .backline app-icon { display: inline-flex; transform: rotate(180deg); }
    .tlog .reg__status { gap: var(--s-2) var(--s-3); }
    .tlog__chips { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-2); align-items: center; }
    .tlog__chips .fchip b { font-weight: 600; }
    .tlog__pos { font-variant-numeric: tabular-nums; }
    .tlog .regmsg { padding: var(--s-7) var(--s-6); }
    .dlslot:not(:empty) { margin-bottom: var(--s-4); }
    @media (max-width: 1280px) { .alreg .reg__filters { grid-template-columns: repeat(3, minmax(0, 1fr)); } .alreg .fcell--q { grid-column: 1 / -1; } }
    @media (max-width: 760px) {
      .alreg .reg__filters { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); }
      .alreg .fcell--q, .alreg .fcell:nth-child(4) { grid-column: 1 / -1; }
      .alreg .fcell--q .qrow { display: flex; gap: var(--s-2); }
      .alreg .fcell--q .qbox { flex: 1 1 auto; min-width: 0; }
      .fmore--al { display: inline-flex; }
      .alreg .reg__filters:not(.is-open) .fcell:not(.fcell--q) { display: none; }
      .tlog .regmsg { padding: var(--s-6) var(--s-4); }
    }
    @media (max-width: 520px) { .tlog .reg__foot { flex-direction: column; align-items: stretch; } }
  `,
})
export class AuditLogPage {
  private readonly audit = inject(AuditService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly now = inject(CLOCK);

  protected readonly areas = AREAS;
  protected readonly actions = ACTIONS;
  protected readonly automatic = AUTOMATIC;
  protected readonly noAccount = NO_ACCOUNT;
  protected readonly zone = zoneName(this.now());
  protected readonly today = computed(() => localDay(this.now()));

  private readonly query = toSignal(this.route.queryParamMap, { requireSync: true });

  /** The filters, from the address. */
  protected readonly filters = computed<AuditLogFilters>(() => {
    const q = this.query();
    const day = (value: string | null) => (value && /^\d{4}-\d{2}-\d{2}$/.test(value) ? value : '');
    const area = q.get('area') ?? '';
    return {
      q: q.get('q') ?? '',
      area: AREAS.some((a) => a.area === area) ? (area as AuditLogFilters['area']) : '',
      action: ACTIONS.some((a) => a.key === q.get('action')) ? q.get('action')! : '',
      person: q.get('person') ?? '',
      from: day(q.get('from')),
      to: day(q.get('to')),
    };
  });

  /** Opened from an account's "See all": a way back to it. */
  protected readonly fromAccount = computed(() => this.query().get('via') === 'account' && !!this.filters().person);

  /** The text as typed; it goes in the address once typing pauses. */
  protected readonly text = linkedSignal(() => this.filters().q);
  private readonly settledText = debounced(this.text, 250);

  protected readonly filtered = computed(() => Object.values(this.filters()).some((v) => !!v));
  protected readonly filterCount = computed(() => {
    const f = this.filters();
    return [f.area, f.action, f.person, f.from || f.to].filter(Boolean).length;
  });

  protected readonly filtersOpen = signal(false);

  protected readonly page = resource({
    params: () => ({ filters: this.filters() }),
    loader: ({ params }) => this.audit.saves({ ...auditRequest(params.filters), take: PAGE }),
  });

  protected readonly first = computed<AuditSaves | null>(() => (this.page.hasValue() ? (this.page.value() ?? null) : null));
  protected readonly failure = computed(() => (this.page.error() ? loadFailure(this.page.error()) : null));
  private readonly older = linkedSignal<AuditSaves | null, readonly AuditSaves[]>({ source: () => this.first(), computation: () => [] });
  protected readonly loadingMore = signal(false);

  protected readonly saves = computed<readonly AuditSave[]>(() => [...(this.first()?.saves ?? []), ...this.older().flatMap((p) => p.saves)]);
  protected readonly next = computed(() => (this.older().at(-1) ?? this.first())?.next ?? null);
  protected readonly ctx = computed(() => {
    const pages = [this.first(), ...this.older()].filter((p): p is AuditSaves => p !== null);
    return contextOf({ records: pages.flatMap((p) => p.records), accounts: pages.flatMap((p) => p.accounts) }, null);
  });

  protected readonly views = computed(() => this.saves().map((save) => viewOf(save, this.ctx())));

  /** The saves opened; the newest is open when a page arrives. */
  protected readonly open = linkedSignal<readonly AuditSave[], ReadonlySet<string>>({
    source: () => this.first()?.saves ?? [],
    computation: (saves) => new Set(saves.slice(0, 1).map((save) => viewOf(save, this.ctx()).key)),
  });

  /** Everyone who can be chosen as the Person: every account, by name. */
  private readonly accounts = httpResource<UserList>(() => ({ url: `${apiBase}/users`, params: { pageSize: 100 } }));
  protected readonly people = computed(() =>
    (this.accounts.hasValue() ? this.accounts.value().items : []).map((u) => ({ userName: u.userName, name: u.displayName })).sort((a, b) => a.name.localeCompare(b.name)),
  );

  /** How long sign-in activity is kept, for the page's words. */
  private readonly retention = resource({ loader: () => this.audit.retention() });
  protected readonly keptDays = computed(() => (this.retention.hasValue() ? this.retention.value().keptDays : null));

  protected readonly csvState = signal<CsvState | null>(null);
  private download: Subscription | null = null;

  constructor() {
    // Typing in the text box filters once it pauses.
    effect(() => {
      const text = this.settledText();
      untracked(() => {
        if (text !== this.filters().q) {
          this.apply({ ...this.filters(), q: text }, true);
        }
      });
    });
  }

  protected readonly strip = computed(() => {
    const p = this.first();
    return p ? `${p.total.toLocaleString('en-US')} ${p.total === 1 ? 'save' : 'saves'}${p.firstAt ? ` since ${this.formatDay(p.firstAt)}` : ''}` : '';
  });

  protected readonly chips = computed(() => {
    const f = this.filters();
    const chips: { key: keyof AuditLogFilters | 'dates'; label: string; value: string }[] = [];
    if (f.q) {
      chips.push({ key: 'q', label: 'Text', value: `“${f.q}”` });
    }

    if (f.area) {
      chips.push({ key: 'area', label: 'Area', value: areaName(f.area) });
    }

    if (f.action) {
      chips.push({ key: 'action', label: 'Action', value: actionName(f.action) });
    }

    if (f.person) {
      chips.push({ key: 'person', label: 'Person', value: this.personName(f.person) });
    }

    if (f.from || f.to) {
      chips.push({ key: 'dates', label: 'Dates', value: `${f.from ? shortDay(f.from, this.today()) : 'Start'} to ${f.to ? shortDay(f.to, this.today()) : 'today'}` });
    }

    return chips;
  });

  /** The filters in words, for the empty state and the CSV. */
  protected readonly words = computed(() => filterWords(this.filters(), (p) => this.personName(p), this.today()));
  protected readonly csvWhat = computed(() => (this.filtered() ? filterWords(this.filters(), (p) => this.personName(p), this.today(), ' · ') : 'everything'));

  protected formatDay(moment: string): string {
    return formatDayOf(localDay(moment));
  }

  protected personName(person: string): string {
    if (person === AUTOMATIC) {
      return 'VITALS (automatic)';
    }

    if (person === NO_ACCOUNT) {
      return 'No account (unknown names)';
    }

    return this.people().find((p) => p.userName === person)?.name ?? [...this.ctx().accounts.values()].find((a) => a.userName === person)?.displayName ?? person;
  }

  /** New filters go in the address; the page reads them from there. */
  protected apply(filters: AuditLogFilters, replace = false): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      replaceUrl: replace,
      queryParams: {
        q: filters.q.trim() || null,
        area: filters.area || null,
        action: filters.action || null,
        person: filters.person || null,
        from: filters.from || null,
        to: filters.to || null,
        via: this.fromAccount() && filters.person === this.filters().person ? 'account' : null,
      },
    });
  }

  protected set(key: keyof AuditLogFilters, event: Event): void {
    this.apply({ ...this.filters(), [key]: (event.target as HTMLInputElement | HTMLSelectElement).value });
  }

  protected clear(): void {
    this.text.set('');
    this.apply(NO_FILTERS);
  }

  protected unchip(key: keyof AuditLogFilters | 'dates'): void {
    if (key === 'q') {
      this.text.set('');
    }

    this.apply(key === 'dates' ? { ...this.filters(), from: '', to: '' } : { ...this.filters(), [key]: '' });
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('.tlog__pos')?.focus(), { injector: this.injector });
  }

  protected toggle(key: string): void {
    const open = new Set(this.open());
    if (!open.delete(key)) {
      open.add(key);
    }

    this.open.set(open);
  }

  protected async more(): Promise<void> {
    const before = this.next();
    if (!before || this.loadingMore()) {
      return;
    }

    this.loadingMore.set(true);
    try {
      const page = await this.audit.saves({ ...auditRequest(this.filters()), take: PAGE, before });
      const first = page.saves[0];
      this.older.update((pages) => [...pages, page]);
      if (first) {
        const key = viewOf(first, this.ctx()).key.replace(/[^A-Za-z0-9]+/g, '-');
        afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(`#a-${key}-s`)?.focus(), { injector: this.injector });
      }
    } finally {
      this.loadingMore.set(false);
    }
  }

  /** Download CSV: the whole file, then saved under its name; a download that breaks off is thrown away. */
  protected csv(): void {
    if (this.csvState()?.kind === 'preparing') {
      return;
    }

    this.csvState.set({ kind: 'preparing' });
    this.download = this.audit.csv(auditRequest(this.filters())).subscribe({
      next: async (response) => {
        const fileName = /filename="?([^";]+)"?/.exec(response.headers.get('Content-Disposition') ?? '')?.[1] ?? `vitals-audit-${this.today()}.csv`;
        const blob = response.body ?? new Blob([]);
        const rows = Math.max(0, (await blob.text()).split('\r\n').filter((line) => line.length > 0).length - 1);
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = fileName;
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        this.csvState.set({ kind: 'done', fileName, rows });
        this.toasts.show(`Downloaded ${fileName}.`);
      },
      error: () => this.csvState.set({ kind: 'failed' }),
    });
  }

  protected cancelCsv(): void {
    this.download?.unsubscribe();
    this.download = null;
    this.csvState.set(null);
    this.toasts.show('Stopped. Nothing was downloaded.');
    this.host.nativeElement.querySelector<HTMLElement>('#csv')?.focus();
  }

  protected dismissCsv(): void {
    this.csvState.set(null);
    this.host.nativeElement.querySelector<HTMLElement>('#csv')?.focus();
  }
}
~~~~

Create `client/src/app/admin/audit-log-words.ts`:

~~~~ts
import type { AuditAction, AuditArea } from '../api/types';
import { formatDayOf } from '../audit/save-view';

/** The Audit log's filters, as its address says them (the audit-log sample). */
export interface AuditLogFilters {
  readonly q: string;
  readonly area: AuditArea | '';
  /** An action of the Action filter: a group of the API's actions. */
  readonly action: string;
  /** A user name, `sys` for VITALS on its own, or `none` for no account. */
  readonly person: string;
  readonly from: string;
  readonly to: string;
}

export const NO_FILTERS: AuditLogFilters = { q: '', area: '', action: '', person: '', from: '', to: '' };

/** The Area filter, as the sample lists it. */
export const AREAS: readonly { readonly area: AuditArea; readonly name: string }[] = [
  { area: 'records', name: 'Records' },
  { area: 'templates', name: 'Templates' },
  { area: 'users', name: 'Users and roles' },
  { area: 'lookups', name: 'Lookups' },
  { area: 'settings', name: 'Settings' },
  { area: 'signIn', name: 'Sign-in' },
  { area: 'exports', name: 'Exports' },
];

/** The Action filter: each choice, and the API's actions it covers. */
export const ACTIONS: readonly { readonly key: string; readonly name: string; readonly actions: readonly AuditAction[] }[] = [
  { key: 'created', name: 'Created or added', actions: ['create'] },
  { key: 'changed', name: 'Changed', actions: ['update', 'upgradeTemplate', 'link', 'unlink'] },
  { key: 'deleted', name: 'Deleted or removed', actions: ['delete'] },
  { key: 'archived', name: 'Archived or restored', actions: ['archive', 'restore'] },
  { key: 'reviewed', name: 'Marked reviewed', actions: ['review'] },
  { key: 'viewed', name: 'Viewed a secret', actions: ['reveal'] },
  { key: 'published', name: 'Published', actions: ['publish'] },
  { key: 'reset', name: 'Reset a password', actions: ['passwordReset'] },
  { key: 'exported', name: 'Exported or downloaded', actions: ['export'] },
  { key: 'signin', name: 'Signed in', actions: ['signIn'] },
  { key: 'signout', name: 'Signed out', actions: ['signOut'] },
  { key: 'wrongpw', name: 'Wrong password', actions: ['wrongPassword'] },
  { key: 'lockout', name: 'Locked out', actions: ['lockout'] },
  { key: 'refused', name: 'Sign-in refused', actions: ['signInRefused'] },
  { key: 'prune', name: 'Removed old sign-in activity', actions: ['prune'] },
];

/** The Person filter's two that aren't accounts. */
export const AUTOMATIC = 'sys';
export const NO_ACCOUNT = 'none';

export function areaName(area: string): string {
  return AREAS.find((a) => a.area === area)?.name ?? area;
}

export function actionName(key: string): string {
  return ACTIONS.find((a) => a.key === key)?.name ?? key;
}

/** The filters as the API takes them: days in the reader's time zone, a person by user name or who. */
export function auditRequest(filters: AuditLogFilters): Record<string, string | readonly string[] | null> {
  const start = (day: string) => (day ? new Date(`${day}T00:00:00`).toISOString() : null);
  const next = (day: string) => {
    if (!day) {
      return null;
    }

    const [y, m, d] = day.split('-').map(Number);
    return new Date(y!, m! - 1, d! + 1).toISOString();
  };
  return {
    q: filters.q.trim() || null,
    area: filters.area || null,
    action: ACTIONS.find((a) => a.key === filters.action)?.actions ?? [],
    userName: filters.person && filters.person !== AUTOMATIC && filters.person !== NO_ACCOUNT ? filters.person : null,
    who: filters.person === AUTOMATIC ? 'automatic' : filters.person === NO_ACCOUNT ? 'noAccount' : null,
    from: start(filters.from),
    to: next(filters.to),
  };
}

/** "Sep 11", or "Sep 11, 2025" in another year. */
export function shortDay(day: string, today: string): string {
  return formatDayOf(day).replace(`, ${today.slice(0, 4)}`, '');
}

/** The filters in words: "text “payroll”, area Users and roles, Sep 11 to today". */
export function filterWords(filters: AuditLogFilters, person: (key: string) => string, today: string, separator = ', '): string {
  const words: string[] = [];
  if (filters.q.trim()) {
    words.push(`text “${filters.q.trim()}”`);
  }

  if (filters.area) {
    words.push(`area ${areaName(filters.area)}`);
  }

  if (filters.action) {
    words.push(`action ${actionName(filters.action)}`);
  }

  if (filters.person) {
    words.push(`person ${person(filters.person)}`);
  }

  if (filters.from || filters.to) {
    words.push(`${filters.from ? shortDay(filters.from, today) : 'the start'} to ${filters.to ? shortDay(filters.to, today) : 'today'}`);
  }

  return words.join(separator);
}
~~~~

Create `client/src/app/admin/csv-status.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Icon } from '../shared/icon';

/** Where a CSV download is: being prepared, downloaded (as a file of some rows), or broken off. */
export type CsvState = { readonly kind: 'preparing' } | { readonly kind: 'done'; readonly fileName: string; readonly rows: number } | { readonly kind: 'failed' };

/**
 * What the Audit log's Download CSV is doing (the audit-log sample's `.dl`, choice 10): preparing (with Cancel),
 * downloaded, or didn't download, thrown away rather than saved half-finished (with Try again).
 */
@Component({
  selector: 'app-csv-status',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let s = state();
    @switch (s.kind) {
      @case ('preparing') {
        <div class="dl is-busy">
          <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>
          <strong>Preparing the CSV: {{ what() }}</strong>
          <p>{{ saves().toLocaleString('en-US') }} {{ saves() === 1 ? 'save' : 'saves' }}, about {{ rows().toLocaleString('en-US') }} rows: one per changed field, with when, who, area, action, what, field, old and new. Secrets stay redacted. It downloads by itself when it’s ready; you can keep using the log.</p>
          <span class="actions"><button class="btn btn--sm" type="button" (click)="stopped.emit()">Cancel</button></span>
        </div>
      }
      @case ('done') {
        @if (s.kind === 'done') {
          <div class="dl is-ok">
            <app-icon name="check" size="md" />
            <strong>Downloaded <span class="mono">{{ s.fileName }}</span></strong>
            <p>{{ s.rows.toLocaleString('en-US') }} {{ s.rows === 1 ? 'row' : 'rows' }} from {{ saves().toLocaleString('en-US') }} {{ saves() === 1 ? 'save' : 'saves' }} ({{ what() }}). The download is in this log too, under Exports, with these filters.</p>
            <span class="actions"><button class="btn btn--sm btn--quiet" type="button" (click)="dismiss.emit()">Dismiss</button></span>
          </div>
        }
      }
      @case ('failed') {
        <div class="dl is-warn">
          <app-icon name="alert" size="md" />
          <strong>The CSV didn’t download</strong>
          <p>The connection to VITALS dropped before the file was complete, so it was thrown away rather than saved half-finished. Nothing was logged as an Export.</p>
          <span class="actions"><button class="btn btn--sm" type="button" (click)="retry.emit()"><app-icon name="retry" size="xs" />Try again</button><button class="btn btn--sm btn--quiet" type="button" (click)="dismiss.emit()">Dismiss</button></span>
        </div>
      }
    }
  `,
  styles: `
    .dl { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-1) var(--s-4); align-items: center; padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-left-width: var(--s-1); border-radius: var(--r-1); background: var(--c-raised); font-size: var(--fs-sm); }
    .dl > app-icon, .dl > .spin { grid-row: 1 / span 2; }
    .dl strong { font-size: var(--fs-md); }
    .dl p { color: var(--c-steel); }
    .dl .actions { grid-row: 1 / span 2; grid-column: 3; }
    .dl.is-busy { border-left-color: var(--c-link); }
    .dl.is-busy > .spin { color: var(--c-link); }
    .dl.is-ok { border-color: var(--c-go); background: var(--c-go-soft); }
    .dl.is-ok > app-icon { color: var(--c-go); }
    .dl.is-warn { border-color: var(--c-amber-line); background: var(--c-amber-soft); }
    .mono { font: 500 var(--fs-mono-sm)/1.3 var(--f-mono); }
    @media (max-width: 760px) { .dl { grid-template-columns: auto minmax(0, 1fr); } .dl .actions { grid-row: auto; grid-column: 1 / -1; } }
    @media (forced-colors: active) { .dl { border: var(--line-2) solid CanvasText; } }
  `,
})
export class CsvStatus {
  readonly state = input.required<CsvState>();
  /** "everything", or the filters in words. */
  readonly what = input.required<string>();
  readonly saves = input.required<number>();
  readonly rows = input.required<number>();

  readonly stopped = output();
  readonly retry = output();
  readonly dismiss = output();
}
~~~~

In `client/src/app/api/types.ts`, replace:

~~~~ts
export type RecordHistory = Schemas['RecordHistoryResponse'];

~~~~

with:

~~~~ts
export type RecordHistory = Schemas['RecordHistoryResponse'];
export type AuditRetention = Schemas['AuditRetentionResponse'];

~~~~

In `client/src/app/audit/audit.service.ts`, replace:

~~~~ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type AuditSaves, apiBase, type RecordHistory } from '../api/types';

~~~~

with:

~~~~ts
import { HttpClient, type HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable, firstValueFrom } from 'rxjs';
import { type AuditRetention, type AuditSaves, apiBase, type RecordHistory } from '../api/types';

~~~~

In `client/src/app/audit/audit.service.ts`, replace:

~~~~ts
  }
}
~~~~

with:

~~~~ts
  }

  /** The Audit log's events as CSV (`GET audit/export.csv`), whole: unsubscribing stops the download. */
  csv(query: AuditParams): Observable<HttpResponse<Blob>> {
    return this.http.get(`${apiBase}/audit/export.csv`, { params: params(query), observe: 'response', responseType: 'blob' });
  }

  /** How long sign-in activity is kept, and what keeping it for `days` would remove (`GET audit/retention`). */
  retention(days?: number): Promise<AuditRetention> {
    return firstValueFrom(this.http.get<AuditRetention>(`${apiBase}/audit/retention`, { params: params({ days }) }));
  }
}
~~~~

- [ ] **Step 4: Run the tests, lint and build**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  1118 passed (1118)
All files pass linting.
                    | Initial total          | 536.95 kB
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/admin/admin-icon.ts client/src/app/admin/admin.routes.ts client/src/app/admin/audit-log-page.html client/src/app/admin/audit-log-page.spec.ts client/src/app/admin/audit-log-page.ts
git add client/src/app/admin/audit-log-words.spec.ts client/src/app/admin/audit-log-words.ts client/src/app/admin/csv-status.ts client/src/app/api/types.ts client/src/app/audit/audit.service.ts
git commit -q -F - <<'EOF'
feat(client): the Audit log

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: The Audit log on the overview, Keep sign-in activity for, See all and Sign-in activity

Decision 185. The overview's Audit group and row; Settings' section 04 and its side panel; an account's See all; the Sign-in page's link.

**Files:**
- Create: `client/src/app/admin/audit-row.ts`, `keep-activity.ts`, `audit-keeps.ts` (all in `client/src/app/admin/`)
- Modify: `client/src/app/admin/admin-overview-page.ts`, `settings-page.ts`, `settings-page.html`, `settings-words.ts`, `account-activity.ts`, `user-page.html`, `sign-in-page.html` (all in `client/src/app/admin/`)
- Test: `client/src/app/admin/admin-overview-page.spec.ts`, `settings-page.spec.ts`, `user-page.spec.ts`, `sign-in-page.spec.ts`, `testing.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/admin/admin-overview-page.spec.ts`, replace:

~~~~ts

  it('is a directory of the eight admin pages in four groups, with what each holds and its last change', async () => {
    const { page } = await render((h) => h.expectOne({ method: 'GET', url: '/api/v1/admin/overview' }).flush(overview()));
~~~~

with:

~~~~ts

  it('is a directory of the nine admin pages in five groups, with what each holds and its last change', async () => {
    const { page } = await render((h) => h.expectOne({ method: 'GET', url: '/api/v1/admin/overview' }).flush(overview()));
~~~~

In `client/src/app/admin/admin-overview-page.spec.ts`, replace:

~~~~ts
    expect(words(page.querySelector('h1'))).toBe('Administration');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Administration 2 Administrators: Marcus Lee and Sam Whitaker 8 pages');
    expect([...page.querySelectorAll('.dir__grp h2')].map((h) => words(h))).toEqual(['People', 'Records', 'Organization', 'Reminders']);
    expect([...page.querySelectorAll('.dir__title')].map((t) => words(t))).toEqual(['Users', 'Sign-in', 'Lookups', 'Templates', 'Settings', 'Export theme', 'Reminder settings', 'Reminders log']);
    expect([...page.querySelectorAll('.dir__title a')].map((a) => a.getAttribute('href'))).toEqual(['/admin/users', '/admin/sign-in', '/admin/lookups', '/admin/templates', '/admin/settings', '/admin/export-theme', '/admin/reminders', '/admin/reminders/log']);

~~~~

with:

~~~~ts
    expect(words(page.querySelector('h1'))).toBe('Administration');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Administration 2 Administrators: Marcus Lee and Sam Whitaker 9 pages');
    expect([...page.querySelectorAll('.dir__grp h2')].map((h) => words(h))).toEqual(['People', 'Records', 'Organization', 'Reminders', 'Audit']);
    expect([...page.querySelectorAll('.dir__title')].map((t) => words(t))).toEqual(['Users', 'Sign-in', 'Lookups', 'Templates', 'Settings', 'Export theme', 'Reminder settings', 'Reminders log', 'Audit log']);
    expect([...page.querySelectorAll('.dir__title a')].map((a) => a.getAttribute('href'))).toEqual(['/admin/users', '/admin/sign-in', '/admin/lookups', '/admin/templates', '/admin/settings', '/admin/export-theme', '/admin/reminders', '/admin/reminders/log', '/admin/audit']);

~~~~

In `client/src/app/admin/admin-overview-page.spec.ts`, replace:

~~~~ts
    expect(row(page, 'Reminders log').querySelector('.dtag--ocrit')).not.toBeNull();
    expect(words(page.querySelector('.reg__foot'))).toBe('Only Administrators see this area. Everyone else’s rail has no Admin item. Facts as of 14:32');
~~~~

with:

~~~~ts
    expect(row(page, 'Reminders log').querySelector('.dtag--ocrit')).not.toBeNull();
    expect(words(row(page, 'Audit log').querySelector('.dir__changed'))).toBe('Newest today at 14:26: Sam Whitaker changed Grace Liu’s role to Editor');
    expect([...row(page, 'Audit log').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Changes · 7 days 146', 'Sign-ins today 9', 'Failed · 7 days 4 1 lockout', 'Sign-ins kept 365 days']);
    expect(row(page, 'Audit log').querySelector('.dtag--owarn')).not.toBeNull();
    expect(words(page.querySelector('.reg__foot'))).toBe('Only Administrators see this area. Everyone else’s rail has no Admin item. Facts as of 14:32');
~~~~

In `client/src/app/admin/settings-page.spec.ts`, replace:

~~~~ts
import { provideRouter } from '@angular/router';
import type { Settings } from '../api/types';
import { CLOCK } from '../shared/dates';
~~~~

with:

~~~~ts
import { provideRouter } from '@angular/router';
import type { AuditRetention, Settings } from '../api/types';
import { CLOCK } from '../shared/dates';
~~~~

In `client/src/app/admin/settings-page.spec.ts`, replace:

~~~~ts

  async function open(read: Settings = settings(), remindersOn = true) {
~~~~

with:

~~~~ts

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  /** What `GET audit/retention` says: kept 365 days, the log back to Jan 14, 2025. */
  function retention(overrides: Partial<AuditRetention> = {}): AuditRetention {
    return { days: 365, keptDays: 365, before: '2025-10-03T14:32:00Z', removes: 0, firstAt: new Date(2025, 0, 14, 9, 0).toISOString(), runsAt: '02:00:00', ...overrides };
  }

  async function open(read: Settings = settings(), remindersOn = true) {
~~~~

In `client/src/app/admin/settings-page.spec.ts`, replace:

~~~~ts
    http.expectOne('/api/v1/admin/overview').flush({ ...o, reminders: { ...o.reminders, enabled: remindersOn } });
    await fixture.whenStable();
~~~~

with:

~~~~ts
    http.expectOne('/api/v1/admin/overview').flush({ ...o, reminders: { ...o.reminders, enabled: remindersOn } });
    await settle();
    http.expectOne('/api/v1/audit/retention').flush(retention());
    await fixture.whenStable();
~~~~

In `client/src/app/admin/settings-page.spec.ts`, replace:

~~~~ts
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/settings' });
    expect(request.request.body).toEqual({ defaultReviewCycleDays: 180, expiryReminderWindows: [30, 14, 7], organizationName: 'Riverton County IT Services', publicAddress: 'https://vitals.riverton.example', expectedVersion: 4 });
    request.flush(settings({ organizationName: 'Riverton County IT Services', defaultReviewCycleDays: 180, version: 5 }));
~~~~

with:

~~~~ts
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/settings' });
    expect(request.request.body).toEqual({ defaultReviewCycleDays: 180, expiryReminderWindows: [30, 14, 7], organizationName: 'Riverton County IT Services', publicAddress: 'https://vitals.riverton.example', signInRetentionDays: 365, expectedVersion: 4 });
    request.flush(settings({ organizationName: 'Riverton County IT Services', defaultReviewCycleDays: 180, version: 5 }));
~~~~

In `client/src/app/admin/settings-page.spec.ts`, replace:

~~~~ts

  it('lets the address be empty while reminders are off', async () => {
~~~~

with:

~~~~ts

  it('warns before a shorter period for sign-in activity, with what tonight’s clean-up removes, and saves it', async () => {
    const { page } = await open();

    type(page, 'keep', '90');
    await new Promise((resolve) => setTimeout(resolve, 350));
    TestBed.tick();
    http.expectOne((r) => r.url === '/api/v1/audit/retention' && r.params.get('days') === '90').flush(retention({ days: 90, removes: 1234 }));
    await settle();

    expect(words(page.querySelector('app-keep-activity .fieldnote'))).toBe(
      'When you save, tonight’s clean-up removes the sign-in activity from before Jul 5, 2026 : about 1,234 events. It can’t be brought back. Changes aren’t affected.',
    );
    expect([...page.querySelectorAll('.keep__v')].map((v) => words(v))).toEqual(['Kept forever Back to Jan 14, 2025', '90 days Back to Jul 5, 2026, once saved']);
    expect(words(page.querySelectorAll('app-audit-keeps .scene b')[1])).toBe('Sign-in activity: 90 days');
    submit(page);
    await settle();
    const request = http.expectOne((r) => r.method === 'PUT' && r.url === '/api/v1/settings');
    expect(request.request.body.signInRetentionDays).toBe(90);
    request.flush(settings({ signInRetentionDays: 90, version: 5 }));
    await settle();
    expect(show).toHaveBeenCalledWith('Settings saved. Sign-in activity is now kept for 90 days.');
  });

  it('says a longer period brings nothing back, and checks the period when it is left', async () => {
    const { page } = await open();

    type(page, 'keep', '730');
    await settle();
    expect(words(page.querySelector('app-keep-activity .fieldnote'))).toBe('Nothing already removed comes back: activity from before Oct 3, 2025 is gone. From now on, the clean-up keeps 730 days.');
    type(page, 'keep', '20');
    blur(page, 'keep');
    await settle();
    expect(words(page.querySelector('#keep-err'))).toBe('Use a whole number of days from 30 to 3,650.');
    type(page, 'keep', '');
    blur(page, 'keep');
    await settle();
    expect(words(page.querySelector('#keep-err'))).toBe('Enter how many days to keep sign-in activity, from 30 to 3,650.');
    expect(page.querySelector('app-keep-activity .fieldnote')).toBeNull();
  });

  it('lets the address be empty while reminders are off', async () => {
~~~~

In `client/src/app/admin/sign-in-page.spec.ts`, replace:

~~~~ts
    expect(words(page.querySelector('h1'))).toBe('Sign-in');
    expect(mode(page, 'hybrid').checked).toBe(true);
~~~~

with:

~~~~ts
    expect(words(page.querySelector('h1'))).toBe('Sign-in');
    expect([...page.querySelectorAll('.page-head .actions a')].map((a) => [words(a), a.getAttribute('href')])).toEqual([
      ['Sign-in activity', '/admin/audit?area=signIn'],
      ['Users', '/admin/users'],
    ]);
    expect(mode(page, 'hybrid').checked).toBe(true);
~~~~

In `client/src/app/admin/testing.ts`, replace:

~~~~ts
    },
    audit: { changesLast7Days: 146, signInsToday: 9, failedLast7Days: 4, lockoutsLast7Days: 1, keptDays: 365, newest: null, records: [], accounts: [] },
    at: at(10, 3, 14, 32),
~~~~

with:

~~~~ts
    },
    audit: {
      changesLast7Days: 146,
      signInsToday: 9,
      failedLast7Days: 4,
      lockoutsLast7Days: 1,
      keptDays: 365,
      newest: {
        at: at(10, 3, 14, 26),
        userId: 'u-sam',
        userName: 'Sam Whitaker',
        events: [
          { id: 'e1', entityType: 'User', entityId: 'u-grace', recordId: null, action: 'update', area: 'users', what: 'Grace Liu', changes: {}, fields: [], template: null, kind: null },
          { id: 'e2', entityType: 'UserRole', entityId: 'u-grace/r-editor', recordId: null, action: 'create', area: 'users', what: 'Grace Liu', changes: { role: { new: 'Editor' } }, fields: [], template: null, kind: null },
        ],
      },
      records: [],
      accounts: [
        { id: 'u-sam', displayName: 'Sam Whitaker', userName: 'swhitaker', email: 'sam.whitaker@riverton.example', role: 'Administrator', isActive: true },
        { id: 'u-grace', displayName: 'Grace Liu', userName: 'gliu', email: 'grace.liu@riverton.example', role: 'Editor', isActive: true },
      ],
    },
    at: at(10, 3, 14, 32),
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
    expect(panel.querySelector('.act a')!.getAttribute('href')).toBe('/systems/r-harbor');
  });
~~~~

with:

~~~~ts
    expect(panel.querySelector('.act a')!.getAttribute('href')).toBe('/systems/r-harbor');
    expect(words(panel.querySelector('.panel__foot'))).toMatch(/^The 20 most recent changes, in your own time \(.+\)\. Sign-ins and everything older are in the audit log\. See all in the audit log$/);
    expect(panel.querySelector('.seeall')!.getAttribute('href')).toBe('/admin/audit?person=dwhitfield&via=account');
  });
~~~~

- [ ] **Step 2: Run them and see them fail**

The specs use only what exists, so they build, and the new tests fail:

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/admin/admin-overview-page.spec.ts --include src/app/admin/settings-page.spec.ts --include src/app/admin/user-page.spec.ts --include src/app/admin/sign-in-page.spec.ts 2>&1 | grep -E "^ +Tests ")
~~~~

Expected:

~~~~text
      Tests  15 failed | 29 passed (44)
~~~~

- [ ] **Step 3: The row, the setting, See all and the link**

In `client/src/app/admin/account-activity.ts`, replace:

~~~~ts
import { CLOCK } from '../shared/dates';
import { activityDays, zoneWords } from './activity-words';
~~~~

with:

~~~~ts
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { activityDays, zoneWords } from './activity-words';
~~~~

In `client/src/app/admin/account-activity.ts`, replace:

~~~~ts
 * An account's Recent activity (the admin screens spec 3.2 and the users sample): its last 20 changes under the
 * reader's days, each with when, what, the kind and what it was about, linking to it. The full history view comes with
 * sub-project 6.
 */
@Component({
  selector: 'app-account-activity',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

with:

~~~~ts
 * An account's Recent activity (the admin screens spec 3.2 and the users sample): its last 20 changes under the
 * reader's days, each with when, what, the kind and what it was about, linking to it. Changes only (sub-project 7,
 * choice 13): "See all in the audit log" opens the Audit log filtered to the person, sign-ins included.
 */
@Component({
  selector: 'app-account-activity',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

In `client/src/app/admin/account-activity.ts`, replace:

~~~~ts
      }
      <div class="panel__foot"><span>Only the 20 most recent changes are shown here. Every change stays in the audit log.</span><span>Times are your own ({{ zone }})</span></div>
    </section>
~~~~

with:

~~~~ts
      }
      <div class="panel__foot">
        <span>The 20 most recent changes, in your own time ({{ zone }}). Sign-ins and everything older are in the audit log.</span>
        @if (userName(); as userName) {
          <a class="seeall" routerLink="/admin/audit" [queryParams]="{ person: userName, via: 'account' }">See all in the audit log<app-icon name="arrow" size="xs" /></a>
        }
      </div>
    </section>
~~~~

In `client/src/app/admin/account-activity.ts`, replace:

~~~~ts
    .acts__wait, .note { padding: var(--s-4); color: var(--c-steel); }
    .pempty { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4); align-items: center; padding: var(--s-5) var(--s-4); }
~~~~

with:

~~~~ts
    .acts__wait, .note { padding: var(--s-4); color: var(--c-steel); }
    .seeall { display: inline-flex; align-items: center; gap: var(--s-1); font-weight: 600; }
    .pempty { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4); align-items: center; padding: var(--s-5) var(--s-4); }
~~~~

In `client/src/app/admin/account-activity.ts`, replace:

~~~~ts

  protected readonly zone = zoneWords();
~~~~

with:

~~~~ts

  /** The account's user name, for "See all in the audit log". */
  readonly userName = input<string | null>(null);

  protected readonly zone = zoneWords();
~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
import { MODE_NAMES, momentWords } from './sign-in-words';

~~~~

with:

~~~~ts
import { MODE_NAMES, momentWords } from './sign-in-words';
import { auditRow } from './audit-row';

~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
 * The Administration overview (`/admin`, the admin screens spec 3.1 and the approved sample admin-overview.html): a
 * directory of the admin pages in four groups, each row with what the page is for, its last change and live readouts
 * (`GET admin/overview`). Someone who isn't an Administrator gets an explanation instead, naming the Administrators
~~~~

with:

~~~~ts
 * The Administration overview (`/admin`, the admin screens spec 3.1 and the approved sample admin-overview.html): a
 * directory of the admin pages in five groups, each row with what the page is for, its last change and live readouts
 * (`GET admin/overview`). Someone who isn't an Administrator gets an explanation instead, naming the Administrators
~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
          @if (isAdmin()) {
            <p class="page-sub">Accounts and how people sign in, the lists and templates records are built from, the organization’s own settings, and the daily reminders. Each page saves on its own, and every change goes in the audit log.</p>
          }
~~~~

with:

~~~~ts
          @if (isAdmin()) {
            <p class="page-sub">Accounts and how people sign in, the lists and templates records are built from, the organization’s own settings, the daily reminders, and the audit log. Each page saves on its own, and every change goes in the audit log.</p>
          }
~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
            <span>{{ administratorsLine() }}</span>
            <span>8 pages</span>
          </div>
~~~~

with:

~~~~ts
            <span>{{ administratorsLine() }}</span>
            <span>9 pages</span>
          </div>
~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
            icon: { admin: 'org' },
            purpose: 'The organization’s name, the review cycle for records whose class has none, and the address every email link starts with.',
            changed: line(o?.settings.lastChange ?? null),
~~~~

with:

~~~~ts
            icon: { admin: 'org' },
            purpose: 'The organization’s name, the review cycle for records whose class has none, the address every email link starts with, and how long sign-in activity is kept.',
            changed: line(o?.settings.lastChange ?? null),
~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
      },
    ];
~~~~

with:

~~~~ts
      },
      {
        key: 'audit',
        title: 'Audit',
        purpose: 'Who changed what and when, and every sign-in',
        rows: [auditRow(o?.audit ?? null, now)],
      },
    ];
~~~~

Create `client/src/app/admin/audit-keeps.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../shared/icon';

/** What the audit log keeps, beside Settings (the admin-additions sample): changes for good, sign-in activity for the period. */
@Component({
  selector: 'app-audit-keeps',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="keeps" aria-labelledby="keeps-h">
      <div class="keeps__strip"><h2 id="keeps-h">What the audit log keeps</h2><span class="keeps__live" [class.is-dirty]="changed()">{{ changed() ? 'Not saved yet' : 'As saved' }}</span></div>
      <div class="scene">
        <b>Changes: kept forever</b>
        <ul><li>Records and everything under them: knowledge, attachments, links, reviews, secrets set, cleared and viewed, exports</li><li>Templates, lookups, settings, accounts and roles</li><li>Audit log downloads, and each night’s clean-up</li></ul>
      </div>
      <div class="scene">
        <b>Sign-in activity: {{ days().toLocaleString('en-US') }} days</b>
        <ul><li>Sign-ins with Microsoft or a password, and sign-outs</li><li>Wrong passwords, lockouts and refused Microsoft sign-ins, with the IP address and browser</li></ul>
      </div>
      <p class="keeps__foot"><app-icon name="info" size="xs" /><span>Sessions that end by timing out aren’t logged.</span></p>
    </section>
  `,
  styles: `
    .keeps { border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); overflow: hidden; background: var(--c-raised); box-shadow: var(--sh-1); }
    .keeps__strip { display: flex; justify-content: space-between; align-items: center; gap: var(--s-2) var(--s-4); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
    .keeps__strip h2 { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .keeps__live { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .keeps__live::before { content: ''; width: var(--lamp); height: var(--lamp); border-radius: var(--r-1); background: var(--c-go); }
    .keeps__live.is-dirty { color: var(--c-ink); }
    .keeps__live.is-dirty::before { background: var(--c-amber); }
    .scene { display: grid; gap: var(--s-2); padding: var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
    .scene b { font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    ul { display: flex; flex-direction: column; gap: var(--s-2); font-size: var(--fs-sm); }
    li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-2); align-items: baseline; }
    li::before { content: ''; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-steel); }
    .keeps__foot { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-4); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
    @media (forced-colors: active) { .keeps__live::before { forced-color-adjust: none; background: CanvasText; } }
  `,
})
export class AuditKeeps {
  /** The period shown: as typed when it is one, else as saved. */
  readonly days = input.required<number>();
  readonly changed = input(false);
}
~~~~

Create `client/src/app/admin/audit-row.ts`:

~~~~ts
import type { AdminOverview } from '../api/types';
import { contextOf, viewOf } from '../audit/save-view';
import { dayWords, timeOf } from './admin-words';
import type { Row } from './overview-row';

/**
 * The Administration overview's Audit log row (the admin-additions sample; choice 8): its newest change in a sentence
 * ("Newest today at 14:26: Sam Whitaker changed Grace Liu’s role to Editor"), the changes of the last 7 days, today's
 * sign-ins, the failures of the last 7 days with the lockouts among them, and how long sign-in activity is kept.
 */
export function auditRow(audit: AdminOverview['audit'] | null, now: Date): Row {
  const newest = audit?.newest ? viewOf(audit.newest, contextOf(audit, null)) : null;
  const sentence = newest ? newest.summary.map((p) => p.text).join('') : '';
  const lockouts = audit?.lockoutsLast7Days ?? 0;
  return {
    title: 'Audit log',
    link: '/admin/audit',
    icon: { admin: 'ledger' },
    purpose: 'Every change to records, templates, accounts, lookups and settings, with what each field was before, and every sign-in. Filter it, open any save, and download what you see as CSV.',
    changed: !audit
      ? ''
      : newest
        ? `Newest ${dayWords(new Date(newest.at), now)} at ${timeOf(new Date(newest.at))}: ${newest.who.name} ${sentence.charAt(0).toLowerCase()}${sentence.slice(1)}`
        : 'Nothing in the log yet',
    facts: audit
      ? [
          { label: 'Changes · 7 days', value: audit.changesLast7Days.toLocaleString('en-US') },
          { label: 'Sign-ins today', value: audit.signInsToday.toLocaleString('en-US') },
          {
            label: 'Failed · 7 days',
            value: audit.failedLast7Days.toLocaleString('en-US'),
            small: lockouts > 0 ? `${lockouts} ${lockouts === 1 ? 'lockout' : 'lockouts'}` : undefined,
            tone: audit.failedLast7Days > 0 ? 'warn' : undefined,
          },
          { label: 'Sign-ins kept', value: audit.keptDays.toLocaleString('en-US'), small: 'days' },
        ]
      : [],
  };
}
~~~~

Create `client/src/app/admin/keep-activity.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input, resource } from '@angular/core';
import { AuditService } from '../audit/audit.service';
import { CLOCK } from '../shared/dates';
import { debounced } from '../shared/debounced';
import { Icon } from '../shared/icon';

const day = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
const month = new Intl.DateTimeFormat('en-US', { month: 'short', year: 'numeric' });

/**
 * What "Keep sign-in activity for" keeps (the admin-additions sample; choices 8 and 9): before a shorter period is
 * saved, a warning that tonight's clean-up removes the activity before a day (about how many events, from
 * `GET audit/retention`) and that it can't be brought back; for a longer one, that nothing already removed comes back.
 * Then two bars against the same time: changes, kept forever, and sign-in activity, kept for the period.
 */
@Component({
  selector: 'app-keep-activity',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div aria-live="polite">
      @if (days(); as d) {
        @if (d < saved()) {
          <p class="fieldnote"><app-icon name="alert" size="xs" /><span>When you save, tonight’s clean-up removes the sign-in activity from before <b>{{ back(d) }}</b>{{ removes() === null ? '' : ': about ' + removes()!.toLocaleString('en-US') + ' ' + (removes() === 1 ? 'event' : 'events') }}. It can’t be brought back. Changes aren’t affected.</span></p>
        } @else if (d > saved()) {
          <p class="fieldnote fieldnote--plain"><app-icon name="info" size="xs" /><span>Nothing already removed comes back: activity from before {{ back(saved()) }} is gone. From now on, the clean-up keeps {{ d.toLocaleString('en-US') }} days.</span></p>
        }
      }
    </div>
    <div class="keep" role="img" [attr.aria-label]="description()">
      <div class="keep__row" aria-hidden="true">
        <span class="keep__k">Changes</span><span class="keep__bar"><i [style.--keep]="1"></i></span>
        <span class="keep__v"><b>Kept forever</b>@if (first()) {<small>Back to {{ first() }}</small>}</span>
      </div>
      <div class="keep__row" aria-hidden="true">
        <span class="keep__k">Sign-in activity</span><span class="keep__bar" [class.is-new]="changed()"><i [style.--keep]="share()"></i></span>
        <span class="keep__v"><b>{{ shown().toLocaleString('en-US') }} days</b><small>{{ shown() >= span() ? 'Everything so far: the log is ' + span() + (span() === 1 ? ' day old' : ' days old') : 'Back to ' + back(shown()) + (changed() ? ', once saved' : '') }}</small></span>
      </div>
      <div class="keep__axis" aria-hidden="true"><span></span><span><span>{{ start() }}</span><span>Today</span></span><span></span></div>
      <p class="keep__key" aria-hidden="true"><span><i></i>Kept</span><span><i class="gone"></i>Removed, or not yet recorded</span></p>
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-3); }
    .fieldnote { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-amber-line); border-left-width: var(--line-3); border-radius: var(--r-1); background: var(--c-amber-soft); font-size: var(--fs-sm); }
    .fieldnote--plain { border-color: var(--c-hairline-strong); background: var(--c-panel); }
    .fieldnote b { font-weight: 600; }
    .keep { display: flex; flex-direction: column; gap: var(--s-2); padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-panel); }
    .keep__row, .keep__axis { display: grid; grid-template-columns: var(--keep-k) minmax(0, 1fr) var(--keep-v); gap: var(--s-3); align-items: center; font-size: var(--fs-sm); }
    .keep__k { font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .keep__bar { position: relative; height: var(--keep-h); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); overflow: hidden; background-color: var(--c-raised); background-image: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line), transparent var(--line) var(--hatch)); }
    .keep__bar i { position: absolute; right: 0; top: 0; bottom: 0; width: calc(var(--keep, 1) * 100%); background: var(--c-block); transition: width var(--dur) var(--ease); }
    .keep__bar.is-new i { background: var(--c-amber); }
    .keep__v { line-height: 1.3; }
    .keep__v b { font-weight: 600; }
    .keep__v small { display: block; font-size: var(--fs-xs); color: var(--c-steel); }
    .keep__axis { font: 400 var(--fs-mono-sm)/1.2 var(--f-mono); color: var(--c-steel); }
    .keep__axis span:nth-child(2) { display: flex; justify-content: space-between; }
    .keep__key { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-3); font-size: var(--fs-xs); color: var(--c-steel); }
    .keep__key span { display: inline-flex; align-items: center; gap: var(--s-1); }
    .keep__key i { width: var(--s-3); height: var(--s-2); border: var(--line) solid var(--c-steel); background: var(--c-block); }
    .keep__key i.gone { background-color: var(--c-raised); background-image: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line), transparent var(--line) var(--s-1)); }
    @media (max-width: 760px) { .keep__row, .keep__axis { grid-template-columns: minmax(0, 1fr); gap: var(--s-1); } .keep__axis span:first-child, .keep__axis span:last-child { display: none; } }
    @media (prefers-reduced-motion: reduce) { .keep__bar i { transition: none; } }
    @media (forced-colors: active) { .keep__bar i, .keep__key i { forced-color-adjust: none; background: CanvasText; } }
  `,
})
export class KeepActivity {
  private readonly audit = inject(AuditService);
  private readonly now = inject(CLOCK);

  /** The period as typed, when it is one Settings takes; null otherwise. */
  readonly days = input<number | null>(null);
  /** The period saved now. */
  readonly saved = input(365);

  protected readonly shown = computed(() => this.days() ?? this.saved());
  protected readonly changed = computed(() => this.days() !== null && this.days() !== this.saved());

  /** What a shorter period would remove: asked once typing pauses. */
  private readonly asked = debounced(computed(() => (this.days() !== null && this.days()! < this.saved() ? this.days() : null)), 300);
  private readonly retention = resource({ params: () => ({ days: this.asked() ?? undefined }), loader: ({ params }) => this.audit.retention(params.days) });

  protected readonly removes = computed(() => (this.retention.hasValue() && this.retention.value().days === this.days() ? this.retention.value().removes : null));
  private readonly firstAt = computed(() => (this.retention.hasValue() && this.retention.value().firstAt ? new Date(this.retention.value().firstAt!) : null));
  protected readonly first = computed(() => (this.firstAt() ? day.format(this.firstAt()!) : null));
  protected readonly start = computed(() => month.format(this.firstAt() ?? this.now()));

  /** How many days the log goes back. */
  protected readonly span = computed(() => Math.max(1, Math.round((this.now().getTime() - (this.firstAt() ?? this.now()).getTime()) / 86_400_000)));
  protected readonly share = computed(() => Math.min(this.shown() / this.span(), 1));

  protected readonly description = computed(
    () =>
      `Changes are kept forever${this.first() ? `, back to ${this.first()}` : ''}. Sign-in activity is kept for ${this.shown().toLocaleString('en-US')} days${this.shown() >= this.span() ? ', which is everything so far.' : `, back to ${this.back(this.shown())}.`}`,
  );

  /** The day some days ago: "Oct 10, 2025". */
  protected back(days: number): string {
    const now = this.now();
    return day.format(new Date(now.getFullYear(), now.getMonth(), now.getDate() - days));
  }
}
~~~~

In `client/src/app/admin/settings-page.html`, replace:

~~~~html
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Settings</h1>
      <p class="page-sub">What VITALS calls your organization, how often records are reviewed when their class doesn’t say, and the address its emails link to.</p>
    </div>
~~~~

with:

~~~~html
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Settings</h1>
      <p class="page-sub">What VITALS calls your organization, how often records are reviewed when their class doesn’t say, the address its emails link to, and how long sign-in activity is kept.</p>
    </div>
~~~~

In `client/src/app/admin/settings-page.html`, replace:

~~~~html

        <div class="savebar" role="region" aria-label="Save">
~~~~

with:

~~~~html

        <section class="fset" aria-labelledby="s4">
          <div class="fset__head">
            <span class="rsec__no">04</span><h2 class="rsec__title" id="s4">Audit log</h2>
            <span class="fset__desc">Changes to records, templates, accounts, lookups and settings are kept forever. Sign-in activity is removed once it’s older than this.</span>
          </div>
          <div class="fset__body">
            <div class="field">
              <label class="flabel" for="keep">Keep sign-in activity for <span class="req" aria-hidden="true">*</span></label>
              <span class="affix affix--days"><input class="input input--sm mono" id="keep" inputmode="numeric" maxlength="5" [value]="f.keep" [attr.aria-invalid]="errors().keep ? 'true' : null" aria-describedby="keep-err keep-help" (input)="set('keep', $event)" (blur)="check('keep')" /><span class="affix__end">days</span></span>
              @if (errors().keep; as message) {
                <p class="ferror" id="keep-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
              }
              <p class="help" id="keep-help">From 30 to 3,650 days (ten years); 365 unless you change it. It covers sign-ins, sign-outs, wrong passwords, lockouts and refused Microsoft sign-ins. Each night at 02:00 one server removes what’s older and logs how many it removed. Changing this goes in the audit log too.</p>
            </div>
            @if (keptDays(); as kept) {
              <app-keep-activity [days]="keepDays()" [saved]="kept" />
            }
            <p class="help">See it all in the <a routerLink="/admin/audit" [queryParams]="{ area: 'signIn' }">Audit log</a>, filtered to Sign-in.</p>
          </div>
        </section>

        <div class="savebar" role="region" aria-label="Save">
~~~~

In `client/src/app/admin/settings-page.html`, replace:

~~~~html

      <aside class="sside" aria-label="Where the name appears">
        <app-org-scenes [name]="name()" [changed]="nameChanged()" />
      </aside>
~~~~

with:

~~~~html

      <aside class="sside" aria-label="Where the name appears, and what the audit log keeps">
        <app-org-scenes [name]="name()" [changed]="nameChanged()" />
        <app-audit-keeps [days]="keepDays() ?? keptDays() ?? 365" [changed]="keepDays() !== null && keepDays() !== keptDays()" />
      </aside>
~~~~

In `client/src/app/admin/settings-page.ts`, replace:

~~~~ts
import { timeOf } from './admin-words';
import { OrgScenes } from './org-scenes';
import { ORGANIZATION_NAME_MAX, addressCheck, cycleCheck, defaultCycleWords } from './settings-words';

~~~~

with:

~~~~ts
import { timeOf } from './admin-words';
import { AuditKeeps } from './audit-keeps';
import { KeepActivity } from './keep-activity';
import { OrgScenes } from './org-scenes';
import { ORGANIZATION_NAME_MAX, addressCheck, cycleCheck, defaultCycleWords, keepCheck } from './settings-words';

~~~~

In `client/src/app/admin/settings-page.ts`, replace:

~~~~ts
  readonly address: string;
}
~~~~

with:

~~~~ts
  readonly address: string;
  readonly keep: string;
}
~~~~

In `client/src/app/admin/settings-page.ts`, replace:

~~~~ts
  { field: 'address', api: 'publicAddress', section: 'Email links', label: 'Public address' },
];

function formOf(settings: Settings): SettingsForm {
  return { name: settings.organizationName ?? '', days: String(settings.defaultReviewCycleDays), address: settings.publicAddress ?? '' };
}
~~~~

with:

~~~~ts
  { field: 'address', api: 'publicAddress', section: 'Email links', label: 'Public address' },
  { field: 'keep', api: 'signInRetentionDays', section: 'Audit log', label: 'Keep sign-in activity for' },
];

function formOf(settings: Settings): SettingsForm {
  return { name: settings.organizationName ?? '', days: String(settings.defaultReviewCycleDays), address: settings.publicAddress ?? '', keep: String(settings.signInRetentionDays) };
}
~~~~

In `client/src/app/admin/settings-page.ts`, replace:

~~~~ts
 * it appears, as typed), the default review cycle (with the classes' own), and the public address email links start
 * with (moved here from the reminder settings; read-only when the server's configuration sets it). Saved with the
 * version read; someone else's save in between is a conflict to reload. Leaving with unsaved changes asks first.
~~~~

with:

~~~~ts
 * it appears, as typed), the default review cycle (with the classes' own), and the public address email links start
 * with (moved here from the reminder settings; read-only when the server's configuration sets it), and how long sign-in
 * activity is kept (sub-project 7: with what a shorter period removes, and what a longer one doesn't bring back). Saved with the
 * version read; someone else's save in between is a conflict to reload. Leaving with unsaved changes asks first.
~~~~

In `client/src/app/admin/settings-page.ts`, replace:

~~~~ts
  selector: 'app-settings-page',
  imports: [Icon, LeaveDialog, OrgScenes, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

with:

~~~~ts
  selector: 'app-settings-page',
  imports: [AuditKeeps, Icon, KeepActivity, LeaveDialog, OrgScenes, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

In `client/src/app/admin/settings-page.ts`, replace:

~~~~ts
    .sform { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
    .sside { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); min-width: 0; }
    .affix--days { max-width: calc(var(--days-w) + var(--s-9)); }
~~~~

with:

~~~~ts
    .sform { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
    .sside { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); min-width: 0; display: flex; flex-direction: column; gap: var(--s-4); }
    .affix--days { max-width: calc(var(--days-w) + var(--s-9)); }
~~~~

In `client/src/app/admin/settings-page.ts`, replace:

~~~~ts
  protected readonly classes = computed(() => this.lookups.values('SystemClass'));
  protected readonly cycleHelp = computed(() => defaultCycleWords(this.classes()));
~~~~

with:

~~~~ts
  protected readonly classes = computed(() => this.lookups.values('SystemClass'));

  /** "Keep sign-in activity for" as typed, when it is a period it takes; and as saved. */
  protected readonly keepDays = computed(() => {
    const keep = this.form()?.keep ?? '';
    return keepCheck(keep) ? null : Number(keep.trim().replace(/,/g, ''));
  });
  protected readonly keptDays = computed(() => (this.settings.hasValue() ? this.settings.value().signInRetentionDays : null));
  protected readonly cycleHelp = computed(() => defaultCycleWords(this.classes()));
~~~~

In `client/src/app/admin/settings-page.ts`, replace:

~~~~ts

    const message = field === 'days' ? cycleCheck(form.days) : field === 'address' && !this.configured() ? addressCheck(form.address, this.remindersOn()).error : null;
    this.errors.update((errors) => ({ ...errors, [field]: message ?? undefined }));
~~~~

with:

~~~~ts

    const message =
      field === 'days' ? cycleCheck(form.days)
      : field === 'keep' ? keepCheck(form.keep)
      : field === 'address' && !this.configured() ? addressCheck(form.address, this.remindersOn()).error
      : null;
    this.errors.update((errors) => ({ ...errors, [field]: message ?? undefined }));
~~~~

In `client/src/app/admin/settings-page.ts`, replace:

~~~~ts
    this.check('address');
    if (this.errors().days || this.errors().address) {
      this.focus(this.errors().days ? '#days' : '#base');
      return;
~~~~

with:

~~~~ts
    this.check('address');
    this.check('keep');
    if (this.errors().days || this.errors().address || this.errors().keep) {
      this.focus(this.errors().days ? '#days' : this.errors().address ? '#base' : '#keep');
      return;
~~~~

In `client/src/app/admin/settings-page.ts`, replace:

~~~~ts
      publicAddress: this.configured() ? read.publicAddress : form.address.trim() || null,
      expectedVersion: read.version,
~~~~

with:

~~~~ts
      publicAddress: this.configured() ? read.publicAddress : form.address.trim() || null,
      signInRetentionDays: Number(form.keep.trim().replace(/,/g, '')),
      expectedVersion: read.version,
~~~~

In `client/src/app/admin/settings-page.ts`, replace:

~~~~ts
      this.savedAt.set(`today at ${timeOf(this.now())}`);
      this.toasts.show('Settings saved.');
    } catch (error) {
~~~~

with:

~~~~ts
      this.savedAt.set(`today at ${timeOf(this.now())}`);
      this.toasts.show(saved.signInRetentionDays !== read.signInRetentionDays ? `Settings saved. Sign-in activity is now kept for ${saved.signInRetentionDays.toLocaleString('en-US')} days.` : 'Settings saved.');
    } catch (error) {
~~~~

In `client/src/app/admin/settings-words.ts`, replace:

~~~~ts

/** Which records the default cycle applies to: those of the classes without a cycle of their own. */
~~~~

with:

~~~~ts

/** The fewest and most days sign-in activity can be kept (the audit history spec, 3.4). */
export const KEEP_MIN = 30;
export const KEEP_MAX = 3650;

/** What is wrong with "Keep sign-in activity for" as typed, if anything. */
export function keepCheck(value: string): string | null {
  const days = value.trim().replace(/,/g, '');
  if (!days) {
    return 'Enter how many days to keep sign-in activity, from 30 to 3,650.';
  }

  return /^\d+$/.test(days) && Number(days) >= KEEP_MIN && Number(days) <= KEEP_MAX ? null : 'Use a whole number of days from 30 to 3,650.';
}

/** Which records the default cycle applies to: those of the classes without a cycle of their own. */
~~~~

In `client/src/app/admin/sign-in-page.html`, replace:

~~~~html
    </div>
    <div class="actions"><a class="btn" routerLink="/admin/users"><app-admin-icon name="users" />Users</a></div>
  </div>
~~~~

with:

~~~~html
    </div>
    <div class="actions">
      <a class="btn" routerLink="/admin/audit" [queryParams]="{ area: 'signIn' }"><app-admin-icon name="ledger" />Sign-in activity</a>
      <a class="btn" routerLink="/admin/users"><app-admin-icon name="users" />Users</a>
    </div>
  </div>
~~~~

In `client/src/app/admin/user-page.html`, replace:

~~~~html

  <app-account-activity [items]="activity.hasValue() ? activity.value() : undefined" [failure]="activityFailure()" [name]="v.user.displayName" [you]="you()" />

~~~~

with:

~~~~html

  <app-account-activity [items]="activity.hasValue() ? activity.value() : undefined" [failure]="activityFailure()" [name]="v.user.displayName" [you]="you()" [userName]="v.user.userName" />

~~~~

- [ ] **Step 4: Run the tests, lint and build**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  1120 passed (1120)
All files pass linting.
                    | Initial total          | 536.95 kB
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/admin/account-activity.ts client/src/app/admin/admin-overview-page.spec.ts client/src/app/admin/admin-overview-page.ts client/src/app/admin/audit-keeps.ts client/src/app/admin/audit-row.ts
git add client/src/app/admin/keep-activity.ts client/src/app/admin/settings-page.html client/src/app/admin/settings-page.spec.ts client/src/app/admin/settings-page.ts client/src/app/admin/settings-words.ts
git add client/src/app/admin/sign-in-page.html client/src/app/admin/sign-in-page.spec.ts client/src/app/admin/testing.ts client/src/app/admin/user-page.html client/src/app/admin/user-page.spec.ts
git commit -q -F - <<'EOF'
feat(client): the Audit log on the overview, Keep sign-in activity for in Settings, See all and Sign-in activity

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: The end-to-end tests

The spec's two journeys in `e2e/history.spec.ts`, with axe in light and dark on the History view and the Audit log; the keyboard's path through a record page now passes Record and History.

**Files:**
- Create: `client/e2e/history.spec.ts`
- Modify: `client/e2e/accessibility.spec.ts`

- [ ] **Step 1: Write them**

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts
  const names: string[] = [];
  for (let i = 0; i < 4; i++) {
    await page.keyboard.press('Tab');
~~~~

with:

~~~~ts
  const names: string[] = [];
  for (let i = 0; i < 6; i++) {
    await page.keyboard.press('Tab');
~~~~

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts

  // Harbor HR's certificate has a reminder open, and the plate's tag leads to it first.
  expect(names[0]).toMatch(/^Reminder open, cert · \d+ d$/);
  expect(names[1]).toBe('Overview');
  expect(names[2]).toBe('Environments 5');
});
~~~~

with:

~~~~ts

  // Harbor HR's certificate has a reminder open, and the plate's tag leads to it first; then the record's two views.
  expect(names[0]).toMatch(/^Reminder open, cert · \d+ d$/);
  expect(names[1]).toBe('Record');
  expect(names[2]).toMatch(/^History( [\d,]+)?$/);
  expect(names[3]).toBe('Overview');
  expect(names[4]).toBe('Environments 5');
});
~~~~

Create `client/e2e/history.spec.ts`:

~~~~ts
import { readFileSync } from 'node:fs';
import { type Browser, type Page, expect, test } from '@playwright/test';
import { api, chooseTheme, expectAccessible, openEdit, signIn } from './support';

/** Signs in on a browser of its own. */
async function signInAs(browser: Browser, userName: string, password: string): Promise<Page> {
  const page = await (await browser.newContext()).newPage();
  await page.goto('/sign-in');
  await page.getByLabel('User name').fill(userName);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.locator('#gq')).toBeVisible();
  return page;
}

/** A new account with one role, made by the signed-in Administrator: its password, which VITALS made. */
async function account(page: Page, userName: string, displayName: string, role: string): Promise<string> {
  const created = await api(page, 'POST', '/users', { userName, displayName, email: null, roles: [role] });
  expect(created.status).toBe(201);
  return (created.json as { password: string }).password;
}

/** Saves a new short description on a system's edit page. */
async function describe(page: Page, name: string, text: string): Promise<void> {
  await openEdit(page, name);
  await page.getByRole('textbox', { name: 'Short description' }).fill(text);
  await page.getByRole('button', { name: 'Save changes' }).click();
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible();
}

test('history: an Editor changes a record, and a Reader sees the change with the words marked', async ({ page, browser }) => {
  await signIn(page);
  const editorPassword = await account(page, 'hist-editor', 'Hana Editor', 'Editor');
  const readerPassword = await account(page, 'hist-reader', 'Ravi Reader', 'Reader');

  // 1. The Editor describes Riverton ERP twice: the second save changes a word.
  const editor = await signInAs(browser, 'hist-editor', editorPassword);
  await describe(editor, 'Riverton ERP', 'Finance and purchasing for every county department.');
  await describe(editor, 'Riverton ERP', 'Finance and procurement for every county department.');

  // 2. The Reader opens its History: the newest save is the Editor's, open, with the words marked.
  const reader = await signInAs(browser, 'hist-reader', readerPassword);
  await reader.goto('/systems');
  await reader.getByRole('link', { name: 'Riverton ERP', exact: true }).click();
  await reader.getByRole('navigation', { name: 'Views of Riverton ERP' }).getByRole('link', { name: /History/ }).click();
  await expect(reader).toHaveURL(/\/systems\/[^/]+\/history$/);
  await expect(reader).toHaveTitle('History · Riverton ERP · VITALS');
  const newest = reader.locator('app-save-entry').first();
  await expect(newest.locator('.hent__sum')).toHaveText('Changed Description');
  await expect(newest.locator('.hent__who')).toContainText('Hana Editor');
  await expect(newest.locator('.hent__sum')).toHaveAttribute('aria-expanded', 'true');
  await expect(newest.locator('td[data-label="Before"] del')).toHaveText('purchasing');
  await expect(newest.locator('td[data-label="After"] ins')).toHaveText('procurement');
  await expect(reader.locator('.krow').first()).toContainText('This system');

  // 3. Filtered to the Editor, kept in the address.
  await reader.getByLabel('Who').selectOption('hist-editor');
  await expect(reader).toHaveURL(/person=hist-editor/);
  await expect(reader.locator('.tlog__pos')).toHaveText('2 saves match');
  await expect(reader.locator('.tlog__chips')).toContainText('Who: Hana Editor');

  // 4. Accessible in light and dark.
  for (const theme of ['Light', 'Dark'] as const) {
    await chooseTheme(reader, theme);
    await expectAccessible(reader);
  }

  await chooseTheme(reader, 'System');
});

test('history: an Administrator filters the Audit log to sign-in activity and downloads it as CSV', async ({ page }) => {
  await signIn(page);

  // 1. From the overview's Audit log row to the log, then the Sign-in area: the address keeps it.
  await page.goto('/admin');
  await page.getByRole('link', { name: 'Audit log', exact: true }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Audit log' })).toBeVisible();
  await page.locator('#al-area').selectOption('signIn');
  await expect(page).toHaveURL(/\/admin\/audit\?area=signIn$/);
  const newest = page.locator('app-save-entry').first();
  await expect(newest.locator('.hent__sum')).toHaveText(/^\s*Signed (in with a password|out)\s*$/);
  await expect(newest.locator('.facts')).toContainText('IP address');

  // 2. Download CSV: the whole file, saved under its day's name, then logged as an Export.
  const downloading = page.waitForEvent('download');
  await page.getByRole('button', { name: 'Download CSV' }).click();
  const download = await downloading;
  expect(download.suggestedFilename()).toMatch(/^vitals-audit-\d{4}-\d{2}-\d{2}\.csv$/);
  const csv = readFileSync((await download.path())!, 'utf8').replace(/^﻿/, '').split('\r\n');
  expect(csv[0]).toBe('When,Who,Area,Action,What,Field,Old,New');
  expect(csv.slice(1).filter(Boolean).every((row) => row.split(',')[2] === 'Sign-in')).toBe(true);
  await expect(page.locator('.dl')).toContainText(`Downloaded ${download.suggestedFilename()}`);
  await page.locator('#al-area').selectOption('exports');
  await expect(page.locator('app-save-entry').first().locator('.hent__sum')).toHaveText('Downloaded the audit log as CSV');

  // 3. Accessible in light and dark, with a sign-in open.
  await page.locator('#al-area').selectOption('signIn');
  for (const theme of ['Light', 'Dark'] as const) {
    await chooseTheme(page, theme);
    await expectAccessible(page);
  }

  await chooseTheme(page, 'System');
});
~~~~

- [ ] **Step 2: Run the new journeys, and the keyboard's path**

Run:

~~~~bash
(cd client && npx playwright test e2e/history.spec.ts e2e/accessibility.spec.ts --grep "history:|record page’s outline" --reporter=line 2>&1 | grep -E "^ +[0-9]+ (passed|failed|flaky)" | sed -E "s/ \(.*//")
~~~~

Expected:

~~~~text
  3 passed
~~~~

- [ ] **Step 3: Run every end-to-end test**

The whole suite, which takes about fifteen minutes:

Run:

~~~~bash
(cd client && npx playwright test --reporter=line 2>&1 | grep -E "^ +[0-9]+ (passed|failed|flaky)" | sed -E "s/ \(.*//")
~~~~

Expected:

~~~~text
  139 passed
~~~~

- [ ] **Step 4: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/e2e/accessibility.spec.ts client/e2e/history.spec.ts
git commit -q -F - <<'EOF'
test(e2e): the History view and the Audit log, with axe in light and dark

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: The README and the design log

The README gains "The audit history", the Audit log and the setting in Administration, what the audit log keeps now, and the clean-up on two or more servers; the design log records Decisions 176 to 187.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: Write them**

In `README.md`, replace:

~~~~markdown

Every change to records, templates, knowledge entries, reviews, links, attachments (uploads and deletes, never the stored file name), secret values (never the values), lookups, settings, users and their roles (never passwords) is recorded in the audit log, in the same transaction as the change. `GET records/{id}/audit` is a record's history, for every reader. `GET audit` is the whole log, for administrators, filtered by `entityType`, `entityId`, `recordId`, `userId`, `action`, `from` and `to`; `GET /api/v1/audit?action=passwordReset` finds every password reset (who reset it is `userId`, whose password is `entityId`). Events are kept for good: there is no retention period yet.

~~~~

with:

~~~~markdown

Every change to records, templates, knowledge entries, reviews, links, attachments (uploads and deletes, never the stored file name), secret values (never the values), lookups, settings, users and their roles (never passwords) is recorded in the audit log, in the same transaction as the change. `GET records/{id}/audit` is a record's own events, for every reader. `GET audit` is the whole log, for administrators, filtered by `entityType`, `entityId`, `recordId`, `userId`, `action`, `from` and `to`, and by the Audit log's `area`, `who` and `q`; `GET /api/v1/audit?action=passwordReset` finds every password reset (who reset it is `userId`, whose password is `entityId`). Changes are kept for good; sign-in activity only for "Keep sign-in activity for" (see "The audit history").

## The audit history

Every system and component has a **History** view beside its page (`/systems/{id}/history`, `/components/{id}/history`, `GET records/{id}/history`), for everyone who can read it: the record's own changes and those of everything under it (its components, archived ones too; knowledge entries; attachments; links from it and to it, removed ones too; reviews; secret values set, cleared and viewed, never the values; exports). The events of one save are one entry, newest first and grouped by day, a page at a time (`take`, and `before` set to the page's `next` for Show more). Filter by kind (`kind=record,components,…`, each with how many saves it has), by person (`userName`, or `who=automatic` for VITALS) and by dates; the address keeps the filters, so a filtered history can be shared. An opened save shows each changed field by its label in the template version in force when it was saved: short values before and after, long and rich text with the words added and removed marked (worked out in the browser), lists and tables as the rows added, changed and removed, and secrets only as set, replaced or cleared. Every old and new value can be copied; there is no undo.

The **Audit log** (`/admin/audit`, `GET audit/saves`, Administrators) is every save in VITALS the same way, with filters for the area (`records`, `templates`, `users`, `lookups`, `settings`, `signIn`, `exports`), the action (one or more), the person (`userName`; `who=automatic` or `who=noAccount`), the dates and a text that matches the name of what changed and the names and emails in sign-in activity. **Download CSV** (`GET audit/export.csv`, the same filters) streams every matching event, one row per changed field, with when (UTC), who, area, action, what, field, old and new; secrets stay redacted, and a cell a spreadsheet could take for a formula starts with an apostrophe. A complete download is itself logged as an Export; one that breaks off is thrown away and isn't.

**Sign-in activity** is logged too: each sign-in (with Microsoft or a password), each Sign out, each wrong password, each lockout and each refused sign-in, with the browser's address (after the forwarded headers) and its user agent. A user name nobody has is kept only as its first two characters and its length, as people sometimes type a password there. Logging never stops a sign-in: a failure is a warning in the server's log. Sign-in activity is removed once it is older than **Keep sign-in activity for** on the Settings page (30 to 3,650 days, 365 unless changed; `GET audit/retention?days=` says what a shorter period would remove): one server does it each night after 02:00 (its own time zone), under a lease, and logs how many it removed. Changes are never removed.

```bash
curl -s -b jar "$B/records/$ID/history?kind=record,links&take=5" | jq '{total, kinds, saves: [.saves[] | {at, userName, events: [.events[] | {action, what}]}]}'
curl -s -b jar "$B/audit/saves?area=signIn&from=2026-10-01T00:00:00Z" | jq '.saves[0]'
curl -s -b jar -o audit.csv "$B/audit/export.csv?area=signIn"
```

~~~~

In `README.md`, replace:

~~~~markdown
- **Review and publish** (`/admin/templates/{id}/publish`, `GET templates/{id}/draft/review`) says what the draft adds, removes and changes compared with the version it started from, and what each change does to the records that use the template: none loses a value (a removed field's values stay on each record as a field of its own), a record with a field of its own under an added field's key takes it over, and values that break a new rule are kept and asked for on the edit page. Publish (`POST templates/{id}/draft/publish`) makes it the next version: new records start from it, and every existing record keeps its version and offers the update until its editor accepts. If someone published another version since the draft was started, Publish is refused (409) and the page shows what they changed; "Bring version N into my draft" (`POST templates/{id}/draft/bring-in`) merges their changes in, the draft's own winning where both changed the same thing, and the draft then publishes as the version after theirs.
- **Settings** (`/admin/settings`, `GET` and `PUT settings`): the organization's name, shown on the sign-in page, above the dashboard and on every record's plate, and used by exports whose theme has none (anyone can read it, even before signing in: `GET organization`); the default review cycle (1 to 3,650 days) for records whose class has none; and the public address, the start of every link in a reminder email (a bare origin such as `https://vitals.example.org`, needed while reminders are on).

~~~~

with:

~~~~markdown
- **Review and publish** (`/admin/templates/{id}/publish`, `GET templates/{id}/draft/review`) says what the draft adds, removes and changes compared with the version it started from, and what each change does to the records that use the template: none loses a value (a removed field's values stay on each record as a field of its own), a record with a field of its own under an added field's key takes it over, and values that break a new rule are kept and asked for on the edit page. Publish (`POST templates/{id}/draft/publish`) makes it the next version: new records start from it, and every existing record keeps its version and offers the update until its editor accepts. If someone published another version since the draft was started, Publish is refused (409) and the page shows what they changed; "Bring version N into my draft" (`POST templates/{id}/draft/bring-in`) merges their changes in, the draft's own winning where both changed the same thing, and the draft then publishes as the version after theirs.
- **Settings** (`/admin/settings`, `GET` and `PUT settings`): the organization's name, shown on the sign-in page, above the dashboard and on every record's plate, and used by exports whose theme has none (anyone can read it, even before signing in: `GET organization`); the default review cycle (1 to 3,650 days) for records whose class has none; the public address, the start of every link in a reminder email (a bare origin such as `https://vitals.example.org`, needed while reminders are on); and how long sign-in activity is kept (`signInRetentionDays`, 30 to 3,650 days; a save that leaves it out keeps it), with what a shorter period would remove.
- **Audit log** (`/admin/audit`): every save in VITALS, filtered, with Download CSV; the overview's row says the newest change, the changes of the last 7 days, today's sign-ins, the failures of the last 7 days and how long sign-in activity is kept. An account's Recent activity (changes only) has "See all in the audit log", and the Sign-in page "Sign-in activity". See "The audit history".

~~~~

In `README.md`, replace:

~~~~markdown

Every change to accounts, lookups, templates and settings is in the audit log: for templates, creating one, publishing a version, its name and description, archiving, restoring and discarding a draft (saving a draft isn't, until it is published or discarded); for sign-in, the settings (the client secret only as changed), linking an account to Microsoft, unlinking it, and every refused Microsoft sign-in. Signing in isn't (only the time of the last one, and how, is kept), except with a password while sign-in is SSO only.

~~~~

with:

~~~~markdown

Every change to accounts, lookups, templates and settings is in the audit log: for templates, creating one, publishing a version, its name and description, archiving, restoring and discarding a draft (saving a draft isn't, until it is published or discarded); for sign-in, the settings (the client secret only as changed), linking an account to Microsoft, unlinking it, and all sign-in activity (see "The audit history").

~~~~

In `README.md`, replace:

~~~~markdown
- **Reminders:** every server runs the reminder job, and one sends each day's digests: keep every server in the same time zone, as the run time is the server's. Upgrade every server together: a server on an older version neither sends reminders nor closes them when a date is renewed or a record reviewed, so until it is stopped a renewal saved there leaves its reminder open until the next run. After the upgrade reminders are off until an Administrator turns them on.
- **Microsoft sign-in:** works on any server: a sign-in can start on one and come back to another (the redirect URI is the public address's, and every server reads every sign-in cookie). Each server asks Microsoft itself, so each needs to reach `login.microsoftonline.com` on port 443; Test the connection says whether the server it ran on can. A change on the Sign-in page reaches every server at its next Microsoft sign-in.
~~~~

with:

~~~~markdown
- **Reminders:** every server runs the reminder job, and one sends each day's digests: keep every server in the same time zone, as the run time is the server's. Upgrade every server together: a server on an older version neither sends reminders nor closes them when a date is renewed or a record reviewed, so until it is stopped a renewal saved there leaves its reminder open until the next run. After the upgrade reminders are off until an Administrator turns them on.
- **The audit log's clean-up:** every server checks each night whether old sign-in activity is due to be removed, and one does it (a lease in the database); keep every server in the same time zone, as the time is the server's.
- **Microsoft sign-in:** works on any server: a sign-in can start on one and come back to another (the redirect URI is the public address's, and every server reads every sign-in cookie). Each server asks Microsoft itself, so each needs to reach `login.microsoftonline.com` on port 443; Test the connection says whether the server it ran on can. A change on the Sign-in page reaches every server at its next Microsoft sign-in.
~~~~

In `docs/design-log.md`, replace:

~~~~markdown
- Unlinking the last linked Administrator while sign-in is SSO only isn't stopped: the Administrators keep their password.

~~~~

with:

~~~~markdown
- Unlinking the last linked Administrator while sign-in is SSO only isn't stopped: the Administrators keep their password.

## 2026-10-10: Sub-project 7 (audit history)

**Sign-in activity in the audit log.** Every sign-in (with Microsoft or a password; a break-glass one still says `mode: sso`), Sign out, wrong password (with how many in a row), lockout (the attempt that locked the account, and attempts while it is locked) and refused sign-in is an event, with the browser's address after the forwarded headers and its user agent cut to 512 characters. Activity is recorded as the account it named (`User`, the account's id, by the account), so the person filter finds it; a user name nobody has is `SignIn` by "No account", kept only as its first two characters and its length. Refused Microsoft sign-ins that named an account are now that account's, with the address and browser too; the link history still says Microsoft sign-in refused them. A password refused because the account is deactivated, or because passwords are off in SSO only, is `SignInRefused` with `with: password`. The events are written from a context of their own after the sign-in's own work: a failure is a warning in the server's log and the sign-in goes on. The lockout's own change of `lockoutEnd`, which Identity saves as nobody, is no longer recorded beside it; an Administrator's change of it (a reset) still is. An account's Recent activity stays changes only. *Why:* the audit history spec, 3.3 and 4, and choices 6, 7 and 13.

**A save.** The events one SaveChanges writes share their time and author, so a save is the events with the same moment and author (no new column); an account's roles, which Identity saves just after the account, join its save when they follow within 10 seconds. Both logs page by save, newest first, 15 at a time (at most 100), with `next`, the oldest event shown, as the next page's `before`; a moment two saves share stays on one page. *Why:* one entry per save (spec 3.1), and Show more (choice 11).

**The Audit log's filters.** Area (records, templates, users, lookups, settings, signIn, exports: sign-in activity and the clean-up are Sign-in; record exports, bulk exports and CSV downloads are Exports), action (one or more), person (an account by id or user name; `who=automatic` for VITALS, `who=noAccount` for names nobody has), dates, and a text that matches the current names of records, templates, accounts (name, user name or email), lookup values (code or label) and settings (key or name), and the email or typed name recorded in sign-in activity. `GET audit` keeps its flat form and takes the area, who and text too; the grouped form is `GET audit/saves`, so each answers one shape. *Why:* the audit history spec, 3.2 and 3.5, and choice 12.

**Names and labels.** Each event says what it was about by name as it is now (a record, a knowledge entry's number and title, a file, a link's two ends and its type, a secret, a template, an account, a lookup value, a setting), or as the event recorded it when it is gone. A record's fields are labelled from the template version in force when the event was saved, worked out from the record's creation and its upgrades; a template upgrade says both versions and whether each field is in each; a record's own fields are labelled from its document; anything else falls back to the key. The page names the records and accounts it mentions, link fields' targets included. *Why:* spec 3.1 and 3.5.

**A record's history.** A system covers its components (and theirs, archived ones too); a component covers its own. Links pointing at the record are found from the link events that name it, so removed ones stay. Each event has a kind (the record, its components, knowledge, attachments, links, reviews, secrets, exports), and each kind says how many saves of the whole history it has; the history says who made saves, and filters by kind, person and dates. Everyone who can read the record can read it. *Why:* spec 3.1 and choices 2 and 4.

**The CSV.** When (UTC), who (VITALS or No account when no account acted), area, action, what, field, old and new: one row per changed field (a record's fields by section and label, rich text as plain text, a redacted value as "(not recorded)"), one row per action with what it recorded. A cell that starts with `=`, `+`, `-`, `@`, a tab or a carriage return starts with an apostrophe. It streams in batches of 500, with no row limit, and is logged (`AuditLog`, `Export`, with the rows and the filters) only after its last row is written. The page fetches it whole and saves it, so a download that breaks off is thrown away. *Why:* spec 3.2 and 4, and choice 10.

**Keeping sign-in activity.** `SignInRetentionDays` in the settings (30 to 3,650, 365 unless changed, stored once changed, left as it is by a save that leaves it out). Each server checks every 10 minutes; after 02:00 in its time zone, the server that takes the lease (a counter, as moving attachments does) removes the sign-in activity older than the period and, in the same transaction, writes one `Prune` event by VITALS (how many, the cut-off, the period, the server) and the day it ran. The clean-up's own event is kept for good. `GET audit/retention?days=` says what a period would remove now, for Settings' warning; the overview's Audit log row counts the changes of the last 7 days (saves), today's sign-ins (the server's day), the failures of the last 7 days (wrong passwords, refusals and lockouts) and the lockouts. Three indexes ((Action, At), (UserId, At), (EntityType, At)) in one migration, `AuditHistory`, for both providers. *Why:* spec 3.4 and choices 8 and 9.

**Words marked.** A small Myers diff in the client, no package: words keep their inner hyphens, dots, colons and slashes, spaces between two changes join them, and an addition or removal is slid to where it reads whole. Rich text is marked inside its own structure after it is prepared for the page (tags only the old text had are dropped). Short text is marked too, when the two values share a word and aren't codes. The History view and its parts load when History is first opened (`@defer`); the first screen grew only by the new size tokens. *Why:* spec 3.1 and 3.5, and choice 3.

**The History view.** A second view under the record's plate (Record | History) at `/systems/{id}/history` and `/components/{id}/history`, the plate and toolbar kept; the count shows on the History view. The filters live in the address (`kind`, `person` as a user name or `vitals`, `from` and `to` as the reader's days). The newest save opens when the history arrives; Show more adds older ones and moves the focus to the first; a new record's one save says nothing else has happened yet. Lists and tables show the rows added, changed and removed (matched by their ids), one changed property of one item as a short row, and the rows that didn't change by name. Copy buttons are named by the field and the side, never by the value. *Why:* spec 3.1 and choices 1, 2 and 4.

**The Audit log page and the admin additions.** The page's filters live in the address (the text once typing pauses); Download CSV prepares, downloads or says it didn't, with Cancel; "See all" from an account opens it filtered to the person, with a way back; the Person filter lists every account and VITALS and No account. The overview gains an Audit group with the Audit log row; Settings gains section 04, Audit log, with the period, the warning before a shorter one (and what a longer one doesn't bring back), the two bars and a side panel of what the log keeps; the Sign-in page links its activity. *Why:* spec 3.2 and 3.4, and choices 8 to 14.

**Where the screens differ from the approved samples.** The History count shows on the History view, not the Record view; "Components" says how many are archived only when some are; the clean-up's author is "VITALS · daily clean-up", other automatic saves just VITALS; a template publish shows the version change, not the fields it changed; the CSV's broken-off message doesn't count rows; the Settings side panel keeps "Where the name appears" above "What the audit log keeps"; a lookup value's code shows when the change recorded it; the newest save is the one open by default. *Why:* saying only what VITALS knows.

**Accepted for now, for Michael to confirm:**
- A refused sign-in that named an account is recorded as that account's (the person filter finds it); the link history still says Microsoft sign-in refused it.
- A lockout is one Lockout event; the bare change of "Locked out until" that came with it is no longer recorded.
- "Sign-ins today" is the server's day; the CSV's row estimate is the number of events.
- The text filter matches names as they are now: a record renamed since is found by its new name.
- Break-glass sign-ins leave an account's Recent activity (they are in the Audit log, under Sign-in).

~~~~

- [ ] **Step 2: Commit**

Run:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: the audit history README and the design log's Decisions 176 to 187

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## 7 exit criteria

The plans' own checks, run on the branch after Task 4 (no review rounds, no screenshot sign-off):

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
Passed!  - Failed:     0, Passed:   997, Skipped:     0, Total:   997
Passed!  - Failed:     0, Passed:  1077, Skipped:     0, Total:  1077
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
      Tests  1120 passed (1120)
All files pass linting.
                    | Initial total          | 536.95 kB
~~~~

- Every end-to-end test passes (Task 3, Step 3), with axe in Light and Dark on a record's History with a save open and on the Audit log filtered to Sign-in.
- Sign-in activity never stops a sign-in (plan 1, Task 1's tests); secrets appear in no response and no CSV (plan 1, Tasks 2 to 4's tests).
- `git status` is clean, and the branch is `feature/audit-history`.

## Status at merge

- **Delivery:** plans 1 to 3 applied to `feature/audit-history` as written, by the replay script, with 0 mismatches. The same text had passed two clean replays first. There were no fix commits.
- **Final counts:** `dotnet build` 0 warnings; Email 30, Search 112, Export 191, Core 595, Data 997, Api 1077; client 1120, lint clean; first screen 536.95 kB (the History view loads separately); Playwright 139 of 139.
- **Divergences:** only those the design log's Decision 186 lists.
- **Michael's decisions:** the samples and their fourteen choices (2026-10-10). The design log's "Accepted for now" list (Decision 187) is for him to confirm at the pull request.
- **Left for later:** finer roles, and the Windows and SQL Server first run (spec 7, section 6).
- **Reviews:** none, as Michael chose on 2026-10-05.

## Next

As the spec's section 6 leaves them: finer roles, and the Windows and SQL Server first run. Undo or restore from history and logging session timeouts stay out. As before, screens are designed and sampled first, and Michael approves the samples before anything is built.
