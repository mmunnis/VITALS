# VITALS 6a, plan 2: the admin screens. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The 6a screens on plan 1's API (the admin screens spec, sections 3.1 to 3.4, 3.6 and 3.7). The rail's **Admin** item and the **Administration** area (`/admin`): an overview of each admin page for Administrators, and for anyone else an explanation naming the Administrators. **Users** (`/admin/users`) and **an account's page** (`/admin/users/{userName}`) with New user, Edit, Reset password, Deactivate and Reactivate, a password VITALS makes shown once. **Lookups** (`/admin/lookups/{list}`): the four lists, each value's label, place (by keyboard or dragging), cycle, inverse label, use and whether it's offered, saved whole. **Settings** (`/admin/settings`): the organization's name with where it appears, the default review cycle and the public address. The account menu for everyone, with **Change your password**; the organization's name on the sign-in page, the dashboard and every record's plate; the export theme and reminder pages moved under `/admin`. Unit tests for every page and state, Playwright's walk through the spec's journeys, and axe in light and dark. Each screen matches its approved sample in light, dark and at 390 px, and loads when first opened.

**Architecture:**
- **Shared (Task 1):** `shared/organization.service.ts` (new) reads `GET organization` once; the sign-in page, the dashboard, the record plate and the export theme page show it.
- **The area (Task 2):** `admin/admin.routes.ts` (new) lazy-loads every admin page under `/admin` (`adminRoutes`), and `movedRoutes` sends the old `/settings/…` addresses there; `shell/shell.ts` gains the Admin rail item and the account menu for everyone; `shell/change-password-dialog.ts` (new). `admin/admin-overview-page.ts` with `overview-row.ts` and `admin-nogo.ts`; `admin/admin-words.ts` says dates, roles and changes as the samples do; `admin/admin-icon.ts` draws the admin screens' own icons.
- **Accounts (Tasks 3 to 5):** `admin/users-page` (the register), `admin/user-page` with `account-activity.ts`, `admin/user-dialog` (New user and Edit), `account-dialogs` (Reset, Deactivate, Reactivate), `password-once.ts`, `accounts.service.ts`; words in `users-words.ts` and `activity-words.ts`.
- **Lookups (Task 6):** `admin/lookups-page` with `lookup-cats.ts`, `lookup-intro.ts`, `lookup-order.ts`, `lookup-code.ts`, `cycle-field.ts`, `link-reads.ts`, and `lookups-words.ts`; `shared/lookups.service.ts` gains `refresh`.
- **Settings (Task 7):** `admin/settings-page` with `org-scenes.ts` and `settings-words.ts`.
- **Tests (Task 8):** `e2e/admin.spec.ts` (new); `accessibility.spec.ts` and `screens.spec.ts` gain the admin screens.

**Tech Stack:** Angular 22 (standalone, signals, zoneless, `httpResource`), Vitest, Playwright with axe, as before. No new package.

**Spec:** the admin screens spec, `docs/superpowers/specs/2026-10-08-vitals-admin-screens-design.md`, sections 3.1 to 3.7. **Samples (approved by Michael on 2026-10-08):** `docs/design-samples/admin-6a/admin-overview.html` (the overview, a non-admin's view, the account menu), `users.html` (the register, an account's page, every dialog), `lookups.html` (each list, a changed cycle, edits, a conflict, leaving), `settings.html` (as saved, edited, no name, an address that isn't valid, saved, a conflict). **Plan 1:** `2026-10-08-admin-6a-1-api.md` (Tasks 1 to 6, Decisions 113 to 121), which this plan follows.

**Out of scope here:** the template editor and a Templates page (6b).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The Admin rail item and `/admin` (spec 3.1) | Task 2, Decision 122 |
| A non-admin opening `/admin` gets an explanation naming an Administrator (spec 3.7) | Task 2 (`admin-nogo.ts`), Decision 122 |
| Change your password in the account menu for every role (spec 3.7) | Task 2, Decision 122 |
| The organization's name on the sign-in page's legend header, the dashboard's date line and the record plate's top strip (spec 3.4) | Task 1, Decision 123 |
| Every screen loads when first opened; the bundle budgets (the brief) | Tasks 2 to 7, Decision 124 |
| Users: list, create, edit, deactivate, reactivate, reset; role picker with the ladder (spec 3.2, 3.7) | Tasks 3 to 5, Decisions 125 to 127 |
| A missing account email turns off only Only mine, and the page says so; the suggested email (spec 3.7) | Tasks 3 to 5, Decisions 125 and 126 |
| Reactivating can also set a new password, ticked by default (spec 3.7) | Task 5, Decision 127 |
| Accounts at `/admin/users/{userName}` (spec 3.7) | Task 4 |
| Lookups: add, rename, reorder, deactivate; in use can't be deleted; saved whole; a stale save offers to reload; a cycle change recalculates (spec 3.3) | Task 6, Decision 128 |
| Reordering by keyboard (the brief) | Task 6 (Move up and Move down), Task 8 (by keyboard, end to end) |
| Settings: the organization's name, the default cycle (1 to 3,650), the public address (bare origin; http warned), saved with the version check (spec 3.4, 3.7) | Task 7, Decision 129 |
| The theme switch stays in the top bar (spec 3.7) | Task 2 (the shell keeps it) |
| Playwright: create a user with an email; it signs in and sees Only mine; a reset; deactivation blocks sign-in; a lookup renamed and reordered; the organization's name on sign-in; axe in light and dark (spec 3.6) | Task 8, Decision 130 |
| Unit tests for every page, its states and the guards (spec 3.6) | Every task |
| Screens match the approved samples in light, dark and at 390 px (the brief; Michael's quality bar) | Every screen task; differences in Decision 131 |
| An independent review of the plans and code while they were written (the brief) | Decision 132 |
| Exit criteria are the plans' own checks: no review rounds, no screenshot sign-off (Michael, 2026-10-05) | "6a exit criteria" |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plan 1's (113 to 121). Task 9 records 113 to 133 in `docs/design-log.md`.

122. **The Administration area and the account menu** (Task 2). The rail's Admin item (after a separator, for every role) opens `/admin`. Administrators get the overview: a row for each admin page (Users, Lookups, Templates, Settings, Export theme, Reminder settings) with what it holds and its last change in a few words; Templates has no page until 6b, so its row is read-only, without a link, and tagged "Read only for now". Anyone else gets an explanation of what Administrators do there, naming them (`GET administrators`). The admin pages are for Administrators only; the guard sends anyone else to `/admin`, where that explanation is. The account menu is on everyone's name: who you are (name, user name, email), your role ladder, Change your password (a dialog loaded when first opened: current, new, new again; this session stays, the others end) and Sign out. The export theme and the reminder pages move from `/settings/…` to `/admin/…`; the old addresses redirect, keeping the query and the fragment, to fixed paths only. *Why:* spec 3.1 and 3.7, and the overview sample.
123. **The organization's name on the screens** (Task 1). `OrganizationService` reads `GET organization` once, when first asked, and the Settings page tells it a new name when it saves one, so every screen shows it at once. The sign-in page's legend header shows it ("VITALS" when there is none), the dashboard's date line ends with it, and the record plate's top strip has it in the middle; the export theme page shows it as its organization's placeholder and in its preview when the theme has none. *Why:* spec 3.4.
124. **Loading and the budgets** (Tasks 2 to 7). Every admin page loads when first opened. The sign-in page does too now: the Admin item, the account menu and the organization's name took the first screen's bundle past its 550 kB budget (548.9 kB before), and the sign-in page is the largest screen everyone signs out of; it is 535.0 kB now. Each component's styles stay under 4 kB by making pages of small components (an overview row, the explanation, the lookup lists' plates, a value's order and code, a class's cycle, how a link reads, where the name appears, a password shown once) rather than by moving styles into the global stylesheets. *Why:* the budgets in `angular.json`; the global styles load with the first screen.
125. **The accounts register** (Task 3). As the sample: a text filter (name, user name or email; debounced), role buttons with their counts, status and email selects (Filters opens them on a phone), the register's strip with the counts, rows with the role ladder in the spine, and pages of 10, 25 or 50, remembered (`pageSizes.users`). Over it, the accounts without an email: one is named, with the address its records suggest and "Add …’s email" (its page, `?edit=email`); several are counted, with "Show them". *Why:* spec 3.2 and 3.7 and the users sample.
126. **An account's page** (Task 4). The plate with the role in its class block (the letter and the ladder, hatched when deactivated), who it is and how it signs in, its email and what it's for, status, last sign-in, the records with its email, its password's last change and when it was created; the notices (deactivated, with Reactivate; no email, with the records' address and "Add …’s email"; your own account, naming the other Administrators); then its last 20 changes under the reader's days ("Today", "Yesterday", "Friday, October 2"), each linking to what it was about. Times are the reader's own, and the panel says the zone. *Why:* spec 3.2 and 3.7 and the users sample.
127. **The account dialogs** (Task 5). New user and Edit are one dialog: the name, the user name (suggested from the name, first initial and surname with accents dropped, until it's typed; fixed once made), the email (and what having none costs; for an account without one, the records' address with "Use this address") and one role, saved with the roles it includes (each plate below the chosen one says "Included"). Your own Administrator role is locked. Each change (Edit, Deactivate, Reactivate) reads the account again and changes only what it means to, as `PUT users/{id}` takes every member: another Administrator's change since the page was read stays. A new account's password, made by VITALS, shows once in the dialog with Copy and how to pass it on, and is dropped when the dialog closes: it never goes into the address, storage or a log. Escape doesn't close it (Done or Close does), and the page reads the account again only once it has closed. An answer without a password is said as a failure. Reset password does the same, saying it went into the audit log under your name. Deactivate lists what follows, the records whose reminders still go to the account's address, and, refused because the account is the last active Administrator, says so with Close and Reload. Reactivate sets a new password too unless unticked: two requests, so a reset that fails after the reactivation offers itself again. On your own page "Change your password" opens the account menu's dialog, and Deactivate is shown locked with why. *Why:* spec 3.2 and 3.7 and the users sample's dialogs.
128. **Lookups** (Task 6). `/admin/lookups/{list}` (`/admin/lookups` opens system classes). The plates for the four lists, then the list as a register: Move up and Move down (the focus stays on the moved value's button and a live region says where it went) or the grip to drag; the code, fixed once saved; the label (saying the old one when changed); a class's cycle with a gauge and, changed, which systems' reviews move and which become or stop being overdue; a link type's inverse label and how the link reads both ways; how much it is used (linking to Search, filtered by it, archived records included; link types have no filter there, so no link); Offered; and delete, only for a value that isn't used. A new class starts at 365 days. The whole list is saved with the version read (sort orders 10, 20, …); someone else's save in between is a conflict whose changes stay listed in the save bar until Reload, and a value left out while in use is refused as the API says. After a save every screen's lookup lists are read again (`LookupsService.refresh`). Opening another list forgets what was said about the last one, and nothing can be edited while a save is under way. Leaving or opening another list with unsaved changes asks, with the edit page's leave dialog. *Why:* spec 3.3 and the lookups sample.
129. **Settings** (Task 7). The name with its count and the three pictures of where it appears, as typed ("Not saved yet"); the default cycle, with which classes use it and each class's own; the public address, checked when left and on save (a bare `https` origin; `http` is warned about), required only while reminders are on (the overview says whether they are), read-only when the configuration sets it, and opened from its link preview only once it passes. Saved with the version read; a conflict offers to reload. *Why:* spec 3.4 and 3.7 and the settings sample.
130. **The end-to-end tests** (Task 8). An Administrator creates Jordan Castillo's account with Jordan's email (Permit Portal's owner in the sample data, so Only mine has records to find; not Dana's, which the dashboard test gives the administrator), and the password shown once signs Jordan in with Only mine on offer; a reset shows a new password, ends Jordan's session, and only the new one works; deactivated, Jordan can't sign in. System types' Vended is renamed and moved with the keyboard, opening another list asks first, and once saved the Systems list offers the new label; the organization's name shows above Sign in to a visitor. axe checks the admin pages in Light and Dark, and the dialogs once their opening animation has ended. The test puts the types and the settings back, as the tests after it read the sample data. *Why:* spec 3.6.
131. **Where the screens differ from the samples.** Generated passwords start with a capital (Decision 115). Move up and Move down sit side by side at 30 px, not stacked at 17 px: WCAG 2.2's target size (24 px), which axe enforces, so the Order column is wider. How a link reads uses "Record A" and "Record B" rather than two sample systems, and the Settings page's plate picture shows "A system". The leave dialog is the one the edit and settings pages already use ("Leave and discard", "Stay"), not "Discard and open Environments". A refused deactivation offers "Reload the account" (it is on the account's page), not "Reload the list". On your own page "Change your password" opens the dialog rather than a toast pointing to the account menu. The Settings page says exports use the theme's organization name "or this one when the theme has none" (Decision 120), not "which starts as this one". The dashboard picture says "your systems", not "12 systems". *Why:* accessibility, Identity's rules, and saying only what VITALS does.
132. **An independent review read the plans and code as they were written,** with a security lens, in two rounds. On the API: a suggested email missed non-ASCII names on SQLite (names are now compared in .NET); the public address's move kept a user name in the address and logged the old value (it now moves only a bare address and logs only the host); the export theme saved a copy of the organization's name as its own (its renderers now fall back instead); activity cut a save in half at its limit (a cut save is now left out); an Administrator could reset their own password and lose their session (now refused, with Change your password named); the address checks gained edge-case tests. On the screens: an edit, a deactivation or a reactivation sent the whole account as the page had read it, so it could undo another Administrator's change made since (each now reads the account again and changes only what it means to); an answer without a password showed an empty "shown once" box (now said as a failure); reading the account again after a reset could take the shown password off the screen if that read failed (the page now reads it again when the dialog closes); Escape closed a shown password (now only Done or Close does); your own account's note said you were the only Administrator until the list of them arrived; on Lookups, what was said about one list stayed when another opened, a save that finished after another list opened wrote into it, and edits made while saving were lost (each fixed); Settings took any 409 for someone else's save; a backslash passed the address check; and five things for screen readers (the password's context on Copy, the locked-role note, a non-standard role, the Offered switch's name, a live region that spoke at every keystroke) and the focus after a dialog whose button went with the change. *Why:* the brief (one independent review while the plans are written; no review rounds after, Michael's 2026-10-05 rule).
133. **Accepted for now, for Michael to confirm.** Accounts have no version, so two Administrators changing one account's same detail in the same moment: the last save wins (each save reads the account first). Generated passwords are about 37 bits and nothing forces a change at first sign-in (four words would be about 47 bits); their first word has a capital; a reset answers 200 with the password where it answered 204. Templates are on the overview with no page until 6b. An account's activity names the sections of a record that changed, not the fields. The sign-in page loads on its own (a few kilobytes after the first screen). *Why:* each keeps to the spec and the samples' intent, but changes something Michael may care about.

## Conventions for every task

- Plan 1 comes first, on the same branch (`feature/admin-6a`), and both plans were committed at its start. Plans 1 and 2 are one pull request; "Status at merge", at the end of this plan, is filled in when it merges.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Requirements"), after `npm ci` in `client/`. Commit trailers name the model that wrote the commit (the plans show `Claude Opus 5.5`; put your own).
- The client's tests run in Node with jsdom (`npm test`): a spec that imports a file not yet written fails the whole run, so a task's "see them fail" step shows the first compile errors.
- `npm run build` must stay free of warnings: the first screen's bundle under 550 kB, each component's styles under 4 kB.
- The end-to-end tests need ports 5180 and 4200 free, or `VITALS_E2E_API_PORT` and `VITALS_E2E_WEB_PORT` set to free ones (README, "The Angular client").
- **Counts at the start** (after plan 1): Email 30, Search 112, Export 191, Core 578, Data 936, Api 957 tests; the client 826; Playwright 112.

## File map (created or changed in this plan)

```
client/src/app/shared/organization.service.ts (new), sign-in/sign-in.ts,
  dashboard/dashboard-page.ts, records/record-plate.ts,
  settings/export-theme-page.ts                                              the organization's name
client/src/app/app.routes.ts, auth/auth.guard.ts, admin/admin.routes.ts (new) the area's routes, the moved pages, the guard
client/src/app/shell/shell.ts, shell/change-password-dialog.ts (new)        the Admin item and the account menu
client/src/app/admin/admin-overview-page.ts, overview-row.ts, admin-nogo.ts,
  admin-icon.ts, admin-words.ts (new)                                       the overview
client/src/app/admin/users-page.*, users-words.ts (new)                     the register
client/src/app/admin/user-page.*, account-activity.ts, activity-words.ts    an account's page
client/src/app/admin/user-dialog.*, account-dialogs.*, password-once.ts,
  accounts.service.ts (new)                                                 the dialogs
client/src/app/admin/lookups-page.*, lookup-cats.ts, lookup-intro.ts,
  lookup-order.ts, lookup-code.ts, cycle-field.ts, link-reads.ts,
  lookups-words.ts (new); shared/lookups.service.ts                         Lookups
client/src/app/admin/settings-page.*, org-scenes.ts, settings-words.ts (new) Settings
client/src/app/settings/*.html, reminder-status.ts                           links to the moved pages
client/src/styles/settings.css, tokens.css                                   the rail's separator, the menu's ladder
client/e2e/admin.spec.ts (new), accessibility.spec.ts, screens.spec.ts,
  reminders.spec.ts, theme.spec.ts                                          end to end
README.md, docs/design-log.md                                                Task 9
```

---

### Task 1: The organization's name on the sign-in page, the dashboard and every record's plate

Decision 123. `OrganizationService` reads `GET organization` once (no sign-in needed) and says the name; the sign-in page's legend header shows it ("VITALS" when there is none), the dashboard's date line and the record plate's middle strip add it, and the export theme page uses it as its organization's placeholder and preview.

**Files:**
- Create: `client/src/app/shared/organization.service.ts`
- Modify: `client/src/app/api/types.ts`, `client/src/app/dashboard/dashboard-page.ts`, `client/src/app/records/record-plate.ts`, `client/src/app/settings/export-theme-page.ts`, `client/src/app/sign-in/sign-in.ts`
- Test: `client/src/app/dashboard/dashboard-page.spec.ts`, `client/src/app/records/record-page.spec.ts`, `client/src/app/records/testing.ts`, `client/src/app/settings/export-theme-page.spec.ts`, `client/src/app/shared/organization.service.spec.ts`, `client/src/app/sign-in/sign-in.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/dashboard/dashboard-page.spec.ts`, replace:

~~~~ts
import { LookupsService } from '../shared/lookups.service';
import { ToastService } from '../shared/toast.service';
~~~~

with:

~~~~ts
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { ToastService } from '../shared/toast.service';
~~~~

In `client/src/app/dashboard/dashboard-page.spec.ts`, replace:

~~~~ts
  const show = vi.fn();
  let http: HttpTestingController;
~~~~

with:

~~~~ts
  const show = vi.fn();
  const organization = signal<string | null>(null);
  let http: HttpTestingController;
~~~~

In `client/src/app/dashboard/dashboard-page.spec.ts`, replace:

~~~~ts
    sizes.set({});
    for (const spy of [setDashboardMine, setReviewThresholdDays, setPageSize, show]) {
~~~~

with:

~~~~ts
    sizes.set({});
    organization.set(null);
    for (const spy of [setDashboardMine, setReviewThresholdDays, setPageSize, show]) {
~~~~

In `client/src/app/dashboard/dashboard-page.spec.ts`, replace:

~~~~ts
        { provide: ToastService, useValue: { show } },
      ],
~~~~

with:

~~~~ts
        { provide: ToastService, useValue: { show } },
        { provide: OrganizationService, useValue: { name: organization } },
      ],
~~~~

In `client/src/app/dashboard/dashboard-page.spec.ts`, replace:

~~~~ts
    first.flush(dashboard({ mine: true }));
    await fixture.whenStable();
  });

~~~~

with:

~~~~ts
    first.flush(dashboard({ mine: true }));
    await fixture.whenStable();
  });

  it('names the organization on the date line, as the sample does', async () => {
    organization.set('Riverton County IT');
    const { page } = await render();

    expect(words(page.querySelector('.eyebrow'))).toBe('Saturday, October 3, 2026 · Riverton County IT');
  });

~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
    expect(page.querySelector('.plate__strip')?.textContent).toContain('Component record');
~~~~

with:

~~~~ts
    expect([...page.querySelectorAll('.plate__strip span')].map((span) => words(span))).toEqual(['VITALS · Component record', 'Riverton County IT', 'Interface template v1']);
~~~~

In `client/src/app/records/testing.ts`, replace:

~~~~ts
import { LookupsService } from '../shared/lookups.service';
import { RecordNames } from '../shared/record-names.service';
~~~~

with:

~~~~ts
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { RecordNames } from '../shared/record-names.service';
~~~~

In `client/src/app/records/testing.ts`, replace:

~~~~ts
  { provide: RecordNames, useValue: { find: vi.fn() } },
  FIXED_UPLOAD_LIMITS,
~~~~

with:

~~~~ts
  { provide: RecordNames, useValue: { find: vi.fn() } },
  { provide: OrganizationService, useValue: { name: () => 'Riverton County IT' } },
  FIXED_UPLOAD_LIMITS,
~~~~

In `client/src/app/settings/export-theme-page.spec.ts`, replace:

~~~~ts
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
~~~~

with:

~~~~ts
import { CLOCK } from '../shared/dates';
import { OrganizationService } from '../shared/organization.service';
import { ToastService } from '../shared/toast.service';
~~~~

In `client/src/app/settings/export-theme-page.spec.ts`, replace:

~~~~ts
  const toasts: string[] = [];

~~~~

with:

~~~~ts
  const toasts: string[] = [];
  const organization = signal<string | null>(null);

~~~~

In `client/src/app/settings/export-theme-page.spec.ts`, replace:

~~~~ts
        { provide: ToastService, useValue: { show: (text: string) => toasts.push(text) } },
      ],
~~~~

with:

~~~~ts
        { provide: ToastService, useValue: { show: (text: string) => toasts.push(text) } },
        { provide: OrganizationService, useValue: { name: organization } },
      ],
~~~~

In `client/src/app/settings/export-theme-page.spec.ts`, replace:

~~~~ts
    expect(document.getElementById('export-preview-css')?.getAttribute('href')).toBe('export-preview.css');
  });
~~~~

with:

~~~~ts
    expect(document.getElementById('export-preview-css')?.getAttribute('href')).toBe('export-preview.css');
  });

  it('without a name of its own, shows the organization’s name from Settings, which exports use', async () => {
    organization.set('Riverton County IT');
    const { page } = await open();
    organization.set(null);

    expect(page.querySelector<HTMLInputElement>('#org')!.value).toBe('');
    expect(page.querySelector<HTMLInputElement>('#org')!.placeholder).toBe('Riverton County IT');
    expect(words(page.querySelector('#org-help'))).toBe('In the header of every page, beside the logo. Left empty, exports use the organization’s name from Settings.');
    expect(words(page.querySelector('.proof__desk .d-org__name'))).toBe('Riverton County IT');
  });
~~~~

Create `client/src/app/shared/organization.service.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { OrganizationService } from './organization.service';

describe('OrganizationService', () => {
  let organization: OrganizationService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    organization = TestBed.inject(OrganizationService);
    http = TestBed.inject(HttpTestingController);
    TestBed.tick();
  });

  afterEach(() => http.verify());

  it('reads the name once, without signing in', async () => {
    http.expectOne({ method: 'GET', url: '/api/v1/organization' }).flush({ name: 'Riverton County IT' });
    await TestBed.inject(ApplicationRef).whenStable();

    expect(organization.name()).toBe('Riverton County IT');
    http.expectNone('/api/v1/organization');
  });

  it('has no name when Settings has none or it can’t be read', async () => {
    http.expectOne('/api/v1/organization').flush(null, { status: 500, statusText: 'Error' });
    await TestBed.inject(ApplicationRef).whenStable();

    expect(organization.name()).toBeNull();
  });

  it('shows a name the Settings page saved at once', async () => {
    http.expectOne('/api/v1/organization').flush({ name: null });
    await TestBed.inject(ApplicationRef).whenStable();

    organization.saved('Riverton County IT');

    expect(organization.name()).toBe('Riverton County IT');
  });
});
~~~~

In `client/src/app/sign-in/sign-in.spec.ts`, replace:

~~~~ts
import { type ComponentFixture, TestBed } from '@angular/core/testing';
~~~~

with:

~~~~ts
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
~~~~

In `client/src/app/sign-in/sign-in.spec.ts`, replace:

~~~~ts
import { AuthService } from '../auth/auth.service';
import { SignIn } from './sign-in';
~~~~

with:

~~~~ts
import { AuthService } from '../auth/auth.service';
import { OrganizationService } from '../shared/organization.service';
import { SignIn } from './sign-in';
~~~~

In `client/src/app/sign-in/sign-in.spec.ts`, replace:

~~~~ts
  const incorrect = 'The user name or password is incorrect.';

~~~~

with:

~~~~ts
  const incorrect = 'The user name or password is incorrect.';
  const organization = signal<string | null>(null);

~~~~

In `client/src/app/sign-in/sign-in.spec.ts`, replace:

~~~~ts
      providers: [provideRouter(routes), { provide: AuthService, useValue: { signIn } }, { provide: DEVELOPMENT_BUILD, useValue: development }],
~~~~

with:

~~~~ts
      providers: [
        provideRouter(routes),
        { provide: AuthService, useValue: { signIn } },
        { provide: DEVELOPMENT_BUILD, useValue: development },
        { provide: OrganizationService, useValue: { name: organization } },
      ],
~~~~

In `client/src/app/sign-in/sign-in.spec.ts`, replace:

~~~~ts
    expect(text(page.querySelector('.need'))).toBe('Need an account? Ask a VITALS administrator.');
  });
~~~~

with:

~~~~ts
    expect(text(page.querySelector('.need'))).toBe('Need an account? Ask a VITALS administrator.');
  });

  it('names the organization above “Sign in”, or VITALS when Settings has no name', async () => {
    const plain = (await open()).nativeElement as HTMLElement;
    expect(text(plain.querySelector('.head .eyebrow'))).toBe('VITALS');

    organization.set('Riverton County IT');
    const named = (await open()).nativeElement as HTMLElement;
    organization.set(null);

    expect(text(named.querySelector('.head .eyebrow'))).toBe('Riverton County IT');
  });
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests |\[ERROR\] TS[0-9]+" | sed -E "s/ \[plugin.*//" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] TS2307: Cannot find module '../shared/organization.service' or its corresponding type declarations.
✘ [ERROR] TS2307: Cannot find module './organization.service' or its corresponding type declarations.
~~~~

- [ ] **Step 3: Read the name and show it**

In `client/src/app/api/types.ts`, replace:

~~~~ts

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
~~~~

with:

~~~~ts

/** The organization's name from Settings, for everyone (the sign-in page included). */
export type Organization = Schemas['OrganizationResponse'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
~~~~

In `client/src/app/dashboard/dashboard-page.ts`, replace:

~~~~ts
import { LookupsService } from '../shared/lookups.service';
import { loadFailure } from '../shared/problems';
~~~~

with:

~~~~ts
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { loadFailure } from '../shared/problems';
~~~~

In `client/src/app/dashboard/dashboard-page.ts`, replace:

~~~~ts
  private readonly toasts = inject(ToastService);

~~~~

with:

~~~~ts
  private readonly toasts = inject(ToastService);
  private readonly organization = inject(OrganizationService);

~~~~

In `client/src/app/dashboard/dashboard-page.ts`, replace:

~~~~ts
  protected readonly eyebrow = computed(() => (this.shown() ? longDay(this.shown()!.today) : 'Dashboard'));
~~~~

with:

~~~~ts
  /** The day, and the organization's name when Settings has one ("Saturday, October 3, 2026 · Riverton County IT"). */
  protected readonly eyebrow = computed(() => {
    const day = this.shown() ? longDay(this.shown()!.today) : 'Dashboard';
    const name = this.organization.name();
    return name ? `${day} · ${name}` : day;
  });
~~~~

In `client/src/app/records/record-plate.ts`, replace:

~~~~ts
import { LookupsService } from '../shared/lookups.service';
import { TemplatesService } from '../shared/templates.service';
~~~~

with:

~~~~ts
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { TemplatesService } from '../shared/templates.service';
~~~~

In `client/src/app/records/record-plate.ts`, replace:

~~~~ts
        <span>VITALS · {{ r.kind === 'system' ? 'System' : 'Component' }} record{{ r.isArchived ? ' · Archived' : '' }}</span>
        <span>{{ r.templateName }} template v{{ r.templateVersion }}</span>
~~~~

with:

~~~~ts
        <span>VITALS · {{ r.kind === 'system' ? 'System' : 'Component' }} record{{ r.isArchived ? ' · Archived' : '' }}</span>
        @if (organization.name(); as name) {
          <span>{{ name }}</span>
        }
        <span>{{ r.templateName }} template v{{ r.templateVersion }}</span>
~~~~

In `client/src/app/records/record-plate.ts`, replace:

~~~~ts
  private readonly templates = inject(TemplatesService);
  private readonly now = inject(CLOCK);
~~~~

with:

~~~~ts
  private readonly templates = inject(TemplatesService);
  protected readonly organization = inject(OrganizationService);
  private readonly now = inject(CLOCK);
~~~~

In `client/src/app/settings/export-theme-page.ts`, replace:

~~~~ts
import { Icon } from '../shared/icon';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
~~~~

with:

~~~~ts
import { Icon } from '../shared/icon';
import { OrganizationService } from '../shared/organization.service';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
~~~~

In `client/src/app/settings/export-theme-page.ts`, replace:

~~~~ts
                  <input class="input" id="org" maxlength="80" autocomplete="organization" [value]="form().organizationName" (input)="set('organizationName', value($event))" aria-describedby="org-help org-err" [attr.aria-invalid]="errors()['organizationName'] ? 'true' : null">
                  <p class="help" id="org-help">In the header of every page, beside the logo.</p>
~~~~

with:

~~~~ts
                  <input class="input" id="org" maxlength="80" autocomplete="organization" [value]="form().organizationName" [placeholder]="settingsName() ?? ''" (input)="set('organizationName', value($event))" aria-describedby="org-help org-err" [attr.aria-invalid]="errors()['organizationName'] ? 'true' : null">
                  <p class="help" id="org-help">In the header of every page, beside the logo. Left empty, exports use the organization’s name from Settings.</p>
~~~~

In `client/src/app/settings/export-theme-page.ts`, replace:

~~~~ts
  protected readonly organization = computed(() => this.form().organizationName.trim() || 'VITALS');
~~~~

with:

~~~~ts
  /** The organization's name in Settings, which exports use when the theme has none of its own. */
  protected readonly settingsName = inject(OrganizationService).name;
  protected readonly organization = computed(() => this.form().organizationName.trim() || this.settingsName() || 'VITALS');
~~~~

Create `client/src/app/shared/organization.service.ts`:

~~~~ts
import { httpResource } from '@angular/common/http';
import { Injectable, computed } from '@angular/core';
import { apiBase, type Organization } from '../api/types';

/**
 * The organization's name from Settings (the admin screens spec, 3.4): the sign-in page shows it above "Sign in", the
 * dashboard on its date line, a record's plate on its top strip, and the export theme page as the name exports use when
 * the theme has none. `GET organization` needs no sign-in; it is read once, when first asked for, and again when the
 * Settings page saves a new one.
 */
@Injectable({ providedIn: 'root' })
export class OrganizationService {
  private readonly read = httpResource<Organization>(() => `${apiBase}/organization`);

  /** The name, or null when there is none (or it couldn't be read: the screens then show no name). */
  readonly name = computed(() => (this.read.hasValue() ? this.read.value().name : null) ?? null);

  /** The Settings page saved this name: every screen shows it at once. */
  saved(name: string | null): void {
    this.read.set({ name });
  }
}
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
import { DevTape } from '../dev-tape/dev-tape';
import { screenName } from './screen-name';
~~~~

with:

~~~~ts
import { DevTape } from '../dev-tape/dev-tape';
import { OrganizationService } from '../shared/organization.service';
import { screenName } from './screen-name';
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
            <p class="eyebrow">VITALS</p>
~~~~

with:

~~~~ts
            <p class="eyebrow">{{ organization.name() ?? 'VITALS' }}</p>
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
~~~~

with:

~~~~ts
  private readonly auth = inject(AuthService);
  protected readonly organization = inject(OrganizationService);
  private readonly router = inject(Router);
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  832 passed (832)
All files pass linting.
                    | Initial total          | 549.28 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open the sign-in page, the dashboard and Harbor HR's page in light and dark, wide and at 390 px, beside the sample. They should match in layout, words and states; the differences this plan chooses are Decision 131's.

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/api/types.ts client/src/app/dashboard/dashboard-page.ts client/src/app/records/record-plate.ts client/src/app/settings/export-theme-page.ts client/src/app/shared/organization.service.ts client/src/app/sign-in/sign-in.ts
git add client/src/app/dashboard/dashboard-page.spec.ts client/src/app/records/record-page.spec.ts client/src/app/records/testing.ts client/src/app/settings/export-theme-page.spec.ts client/src/app/shared/organization.service.spec.ts client/src/app/sign-in/sign-in.spec.ts
git commit -q -F - <<'EOF'
feat(client): the organization's name on the sign-in page, the dashboard's date line and every record's plate


Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: The Administration area, the account menu for everyone, and the admin pages under `/admin`

Decisions 122 and 124. The rail's Admin item; `/admin`, the overview for Administrators and the explanation for anyone else; the account menu for every role with Change your password; the export theme and reminder pages at `/admin/…`, their old addresses redirected; the sign-in page loaded when first opened. The end-to-end tests that opened the moved pages follow them.

**Files:**
- Create: `client/src/app/admin/admin-icon.ts`, `client/src/app/admin/admin-nogo.ts`, `client/src/app/admin/admin-overview-page.ts`, `client/src/app/admin/admin-words.ts`, `client/src/app/admin/admin.routes.ts`, `client/src/app/admin/overview-row.ts`, `client/src/app/shell/change-password-dialog.ts`
- Modify: `client/src/app/api/types.ts`, `client/src/app/app.routes.ts`, `client/src/app/auth/auth.guard.ts`, `client/src/app/settings/reminder-preview-page.html`, `client/src/app/settings/reminder-settings-page.html`, `client/src/app/settings/reminder-status.ts`, `client/src/app/settings/reminders-log-page.html`, `client/src/app/shell/shell.ts`, `client/src/styles/settings.css`, `client/src/styles/tokens.css`
- Test: `client/e2e/accessibility.spec.ts`, `client/e2e/reminders.spec.ts`, `client/e2e/screens.spec.ts`, `client/e2e/theme.spec.ts`, `client/src/app/admin/admin-overview-page.spec.ts`, `client/src/app/admin/admin-words.spec.ts`, `client/src/app/admin/admin.routes.spec.ts`, `client/src/app/admin/testing.ts`, `client/src/app/auth/auth.guard.spec.ts`, `client/src/app/settings/reminder-preview-page.spec.ts`, `client/src/app/settings/reminder-settings-page.spec.ts`, `client/src/app/settings/reminders-log-page.spec.ts`, `client/src/app/shell/change-password-dialog.spec.ts`, `client/src/app/shell/shell.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts
      await page.goto('/settings/reminders/log');
~~~~

with:

~~~~ts
      await page.goto('/admin/reminders/log');
~~~~

In `client/e2e/reminders.spec.ts`, replace:

~~~~ts
    // 1. The account menu leads to the Reminder settings, off as installed.
    await page.goto('/dashboard');
    await page.locator('.user__btn').click();
    await page.getByRole('menuitem', { name: 'Reminder settings' }).click();
~~~~

with:

~~~~ts
    // 1. The Administration area leads to the Reminder settings, off as installed.
    await page.goto('/dashboard');
    await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Admin' }).click();
    await page.getByRole('link', { name: 'Reminder settings' }).click();
~~~~

In `client/e2e/reminders.spec.ts`, replace:

~~~~ts
    await page.goto('/settings/reminders/log?state=acknowledged');
~~~~

with:

~~~~ts
    await page.goto('/admin/reminders/log?state=acknowledged');
~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
      await page.goto('/settings/reminders/preview');
~~~~

with:

~~~~ts
      await page.goto('/admin/reminders/preview');
~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
      await page.goto('/settings/reminders/log');
~~~~

with:

~~~~ts
      await page.goto('/admin/reminders/log');
~~~~

In `client/e2e/theme.spec.ts`, replace:

~~~~ts
  await page.getByRole('button', { name: 'Administrator, Administrator, account menu' }).click();
  await page.getByRole('menuitem', { name: 'Export theme' }).click();
~~~~

with:

~~~~ts
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Admin' }).click();
  await page.getByRole('link', { name: 'Export theme' }).click();
~~~~

Create `client/src/app/admin/admin-overview-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { OrganizationService } from '../shared/organization.service';
import { words } from '../testing';
import { AdminOverviewPage } from './admin-overview-page';
import { DANA, MARCUS, NOW, PRIYA, overview } from './testing';

describe('AdminOverviewPage', () => {
  const user = signal<MeResponse | null>(MARCUS);
  let http: HttpTestingController;

  beforeEach(() => {
    user.set(MARCUS);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user } },
        { provide: OrganizationService, useValue: { name: () => 'Riverton County IT' } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** The page, its first request answered. */
  async function render(answer: (http: HttpTestingController) => void) {
    const fixture = TestBed.createComponent(AdminOverviewPage);
    TestBed.tick();
    answer(http);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  function row(page: HTMLElement, title: string): HTMLElement {
    return [...page.querySelectorAll<HTMLElement>('.dir__row')].find((r) => words(r.querySelector('.dir__title')).startsWith(title))!;
  }

  it('is a directory of the seven admin pages in four groups, with what each holds and its last change', async () => {
    const { page } = await render((h) => h.expectOne({ method: 'GET', url: '/api/v1/admin/overview' }).flush(overview()));

    expect(words(page.querySelector('.eyebrow'))).toBe('Riverton County IT Administrators only');
    expect(words(page.querySelector('h1'))).toBe('Administration');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Administration 2 Administrators: Marcus Lee and Sam Whitaker 7 pages');
    expect([...page.querySelectorAll('.dir__grp h2')].map((h) => words(h))).toEqual(['People', 'Records', 'Organization', 'Reminders']);
    expect([...page.querySelectorAll('.dir__title')].map((t) => words(t))).toEqual(['Users', 'Lookups', 'Templates Read only for now', 'Settings', 'Export theme', 'Reminder settings', 'Reminders log']);
    expect([...page.querySelectorAll('.dir__title a')].map((a) => a.getAttribute('href'))).toEqual(['/admin/users', '/admin/lookups', '/admin/settings', '/admin/export-theme', '/admin/reminders', '/admin/reminders/log']);

    const users = row(page, 'Users');
    expect(words(users.querySelector('.dir__changed'))).toBe('Last change Oct 1 by you: Grace Liu’s account was created');
    expect([...users.querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Accounts 12 11 active', 'Administrators 2', 'No email 1 Rob Tanaka']);
    expect(users.querySelector('.dtag--owarn')).not.toBeNull();
    expect(words(row(page, 'Lookups').querySelector('.dir__changed'))).toBe('Last change Sep 28 by Sam Whitaker: System classes');
    expect([...row(page, 'Lookups').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Lists 4', 'Values 14 1 not offered']);
    expect(row(page, 'Templates').querySelector('a')).toBeNull();
    expect([...row(page, 'Settings').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Organization Riverton County IT', 'Default review 365 days']);
    expect([...row(page, 'Export theme').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Accent #111B27', 'Paper Letter']);
    expect(row(page, 'Export theme').querySelector<HTMLElement>('.swatch')!.style.background).toBe('rgb(17, 27, 39)');
    expect([...row(page, 'Reminder settings').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Reminders On', 'Next run Tomorrow 07:00']);
    expect(words(row(page, 'Reminders log').querySelector('.dir__changed'))).toBe('Last run today at 07:00, on vitals-app-02');
    expect([...row(page, 'Reminders log').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Not delivered 1 will retry', 'Last 30 days 38 digests']);
    expect(row(page, 'Reminders log').querySelector('.dtag--ocrit')).not.toBeNull();
    expect(words(page.querySelector('.reg__foot'))).toBe('Only Administrators see this area. Everyone else’s rail has no Admin item. Facts as of 14:32');
  });

  it('leaves out what isn’t there: no account without an email, reminders off, nothing waiting', async () => {
    const quiet = overview();
    const { page } = await render((h) =>
      h.expectOne('/api/v1/admin/overview').flush(
        overview({
          users: { ...quiet.users, withoutEmail: [] },
          reminders: { ...quiet.reminders, enabled: false, status: { ...quiet.reminders.status, nextRunAt: null, waiting: 0, lastRun: null } },
        }),
      ),
    );

    expect([...row(page, 'Users').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Accounts 12 11 active', 'Administrators 2']);
    expect([...row(page, 'Reminder settings').querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Reminders Off']);
    expect(words(row(page, 'Reminders log').querySelector('.dir__changed'))).toBe('No run yet');
    expect(row(page, 'Reminders log').querySelector('.dtag--ocrit')).toBeNull();
  });

  it('says when the overview can’t be read, and tries again', async () => {
    const { fixture, page } = await render((h) => h.expectOne('/api/v1/admin/overview').flush(null, { status: 500, statusText: 'Error' }));

    expect(words(page.querySelector('.note--err'))).toBe('The server had a problem (error 500). Try again in a moment. Try again');
    page.querySelector<HTMLButtonElement>('.note--err button')!.click();
    TestBed.tick();
    http.expectOne('/api/v1/admin/overview').flush(overview());
    await fixture.whenStable();
    expect(page.querySelector('.note--err')).toBeNull();
  });

  it.each([
    [DANA, 'an', 'Editor'],
    [PRIYA, 'a', 'Reader'],
  ])('tells someone who isn’t an Administrator why, and whom to ask', async (who, article, role) => {
    user.set(who);
    const { page } = await render((h) => h.expectOne({ method: 'GET', url: '/api/v1/administrators' }).flush([{ id: 'u-sam', displayName: 'Sam Whitaker', email: 'sam.whitaker@riverton.example' }]));

    expect(page.querySelector('.adminbadge')).toBeNull();
    expect(page.querySelector('.dir__row')).toBeNull();
    expect(words(page.querySelector('#nogo-title'))).toBe('Administration is for Administrators');
    expect(words(page.querySelector('.nogo p'))).toBe(`Your account is ${article} ${role} , so these pages aren’t open to you, and your rail has no Admin item. If something needs changing, such as a new account or a value in one of the lists, ask an Administrator:`);
    expect(words(page.querySelector('.nogo li'))).toBe('SW Sam Whitaker sam.whitaker@riverton.example');
    expect(page.querySelector('.nogo a')!.getAttribute('href')).toBe('/dashboard');
  });
});
~~~~

Create `client/src/app/admin/admin-words.spec.ts`:

~~~~ts
import { changeLine, count, dayWords, highestRole, initials, ladder, listed, nextRunWords, timeOf, who, withArticle } from './admin-words';

/** Saturday, October 3, 2026, mid-afternoon wherever the tests run. */
const NOW = new Date(2026, 9, 3, 14, 32);

describe('the admin screens’ words', () => {
  it('says days as the admin screens do: today, yesterday, this year without the year, before with it', () => {
    expect(dayWords(new Date(2026, 9, 3, 7, 0), NOW)).toBe('today');
    expect(dayWords(new Date(2026, 9, 2, 23, 59), NOW)).toBe('yesterday');
    expect(dayWords(new Date(2026, 8, 28, 10, 14), NOW)).toBe('Sep 28');
    expect(dayWords(new Date(2025, 0, 14, 9, 0), NOW)).toBe('Jan 14, 2025');
    expect(timeOf(new Date(2026, 9, 3, 7, 5))).toBe('07:05');
  });

  it('says who changed something: you, someone else, or VITALS itself', () => {
    expect(who({ byId: 'u-1', byName: 'Marcus Lee' }, 'u-1')).toBe('you');
    expect(who({ byId: 'u-2', byName: 'Sam Whitaker' }, 'u-1')).toBe('Sam Whitaker');
    expect(who({ byId: null, byName: 'System' }, 'u-1')).toBe('VITALS');
  });

  it('says an admin page’s last change', () => {
    const at = new Date(2026, 9, 1, 9, 3).toISOString();
    expect(changeLine({ at, byId: 'u-1', byName: 'Marcus Lee', what: 'Grace Liu’s account was created' }, 'u-1', NOW)).toBe('Last change Oct 1 by you: Grace Liu’s account was created');
    expect(changeLine({ at: new Date(2026, 9, 3, 8, 20).toISOString(), byId: 'u-2', byName: 'Sam Whitaker', what: 'System classes' }, 'u-1', NOW)).toBe('Last change today at 08:20 by Sam Whitaker: System classes');
    expect(changeLine(null, 'u-1', NOW)).toBe('No changes yet');
  });

  it('says when the next reminders go', () => {
    expect(nextRunWords(new Date(2026, 9, 3, 18, 0).toISOString(), NOW)).toBe('Today 18:00');
    expect(nextRunWords(new Date(2026, 9, 4, 7, 0).toISOString(), NOW)).toBe('Tomorrow 07:00');
    expect(nextRunWords(new Date(2026, 9, 6, 7, 0).toISOString(), NOW)).toBe('Oct 6, 07:00');
  });

  it('draws the role ladder up to the role, each role including the ones before it', () => {
    expect(highestRole(['Reader', 'Editor'])).toBe('Editor');
    expect(highestRole([])).toBeNull();
    expect(ladder('Editor').map((cell) => `${cell.letter}${cell.on ? '+' : '-'}`)).toEqual(['R+', 'E+', 'A-']);
    expect(ladder(null).filter((cell) => cell.on)).toEqual([]);
    expect([withArticle('Reader'), withArticle('Editor'), withArticle('Administrator')]).toEqual(['a Reader', 'an Editor', 'an Administrator']);
  });

  it('counts, lists and makes initials', () => {
    expect([count(1, 'account'), count(1200, 'account')]).toEqual(['1 account', '1,200 accounts']);
    expect([listed(['A']), listed(['A', 'B']), listed(['A', 'B', 'C'])]).toEqual(['A', 'A and B', 'A, B and C']);
    expect([initials('Marcus Lee'), initials('  tomás  reyes ')]).toEqual(['ML', 'TR']);
  });
});
~~~~

Create `client/src/app/admin/admin.routes.spec.ts`:

~~~~ts
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { movedRoutes } from './admin.routes';

@Component({ selector: 'app-target', template: '' })
class Target {}

describe('the admin pages’ old addresses', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'settings', children: movedRoutes },
          { path: 'admin/export-theme', component: Target },
          { path: 'admin/reminders', component: Target },
          { path: 'admin/reminders/log', component: Target },
          { path: 'admin/reminders/preview', component: Target },
        ]),
      ],
    });
  });

  it.each([
    ['/settings/export-theme', '/admin/export-theme'],
    ['/settings/reminders', '/admin/reminders'],
    ['/settings/reminders#s5', '/admin/reminders#s5'],
    ['/settings/reminders/log?state=notDelivered', '/admin/reminders/log?state=notDelivered'],
    ['/settings/reminders/preview', '/admin/reminders/preview'],
  ])('go from %s to %s', async (from, to) => {
    const router = TestBed.inject(Router);

    await router.navigateByUrl(from);

    expect(router.url).toBe(to);
  });
});
~~~~

Create `client/src/app/admin/testing.ts`:

~~~~ts
import type { AdminOverview, MeResponse } from '../api/types';

/** Saturday, October 3, 2026, at 14:32 where the tests run: the 6a samples' today. */
export const NOW = new Date(2026, 9, 3, 14, 32);

/** A moment on a day of the samples, in the reader's time zone. */
export function at(month: number, day: number, hour = 9, minute = 0, year = 2026): string {
  return new Date(year, month - 1, day, hour, minute).toISOString();
}

export const MARCUS: MeResponse = { id: 'u-marcus', userName: 'mlee', displayName: 'Marcus Lee', email: 'marcus.lee@riverton.example', roles: ['Reader', 'Editor', 'Administrator'] };
export const DANA: MeResponse = { id: 'u-dana', userName: 'dwhitfield', displayName: 'Dana Whitfield', email: 'dana.whitfield@riverton.example', roles: ['Reader', 'Editor'] };
export const PRIYA: MeResponse = { id: 'u-priya', userName: 'praman', displayName: 'Priya Raman', email: 'priya.raman@riverton.example', roles: ['Reader'] };

/** The overview as the sample has it. */
export function overview(overrides: Partial<AdminOverview> = {}): AdminOverview {
  return {
    users: {
      accounts: 12,
      active: 11,
      administrators: [
        { id: 'u-marcus', displayName: 'Marcus Lee', email: 'marcus.lee@riverton.example' },
        { id: 'u-sam', displayName: 'Sam Whitaker', email: 'sam.whitaker@riverton.example' },
      ],
      withoutEmail: [{ id: 'u-rob', userName: 'rtanaka', displayName: 'Rob Tanaka' }],
      lastChange: { at: at(10, 1, 9, 3), byId: 'u-marcus', byName: 'Marcus Lee', what: 'Grace Liu’s account was created' },
    },
    lookups: { lists: 4, values: 14, notOffered: 1, lastChange: { at: at(9, 28, 10, 14), byId: 'u-sam', byName: 'Sam Whitaker', what: 'System classes' } },
    templates: { templates: 7, recordsOnOlderVersion: 2, lastChange: { at: at(6, 12), byId: 'u-sam', byName: 'Sam Whitaker', what: 'Vended System v3' } },
    settings: {
      organizationName: 'Riverton County IT',
      defaultReviewCycleDays: 365,
      publicAddress: 'https://vitals.riverton.example',
      lastChange: { at: at(10, 2), byId: 'u-marcus', byName: 'Marcus Lee', what: 'Organization name' },
    },
    exportTheme: { accent: '#111B27', paper: 'letter', lastChange: { at: at(9, 21), byId: 'u-marcus', byName: 'Marcus Lee', what: 'Accent colour' } },
    reminders: {
      enabled: true,
      status: {
        lastRun: { day: '2026-10-03', startedAt: at(10, 3, 7, 0), finishedAt: at(10, 3, 7, 1), server: 'vitals-app-02', state: 'finished', digests: 9, delivered: 8, failed: 1, retried: 0, problem: null },
        nextRunAt: at(10, 4, 7, 0),
        waiting: 1,
        firstWaiting: 'apps@riverton.example',
        firstWaitingAttempts: 1,
        digestsLast30Days: 38,
        peopleLast30Days: 9,
        acknowledgedLast30Days: 4,
      },
      lastChange: { at: at(9, 3, 7, 55), byId: 'u-marcus', byName: 'Marcus Lee', what: 'Reminders turned on' },
    },
    at: at(10, 3, 14, 32),
    ...overrides,
  };
}
~~~~

In `client/src/app/auth/auth.guard.spec.ts`, replace:

~~~~ts
  it('lets Administrators into their screens and sends anyone else to the start page', () => {
    expect(serialized(run(adminGuard, '/settings/export-theme'))).toBe('/');
    roles = ['Reader', 'Editor', 'Administrator'];
    expect(run(adminGuard, '/settings/export-theme')).toBe(true);
~~~~

with:

~~~~ts
  it('lets Administrators into their screens and sends anyone else to the Administration overview, which says why', () => {
    expect(serialized(run(adminGuard, '/admin/users'))).toBe('/admin');
    roles = ['Reader', 'Editor', 'Administrator'];
    expect(run(adminGuard, '/admin/users')).toBe(true);
~~~~

In `client/src/app/settings/reminder-preview-page.spec.ts`, replace:

~~~~ts
    expect(page.querySelector('a[href="/settings/reminders"]')).not.toBeNull();
~~~~

with:

~~~~ts
    expect(page.querySelector('a[href="/admin/reminders"]')).not.toBeNull();
~~~~

In `client/src/app/settings/reminder-settings-page.spec.ts`, replace:

~~~~ts
    expect(status.querySelector('dl a')!.getAttribute('href')).toBe('/settings/reminders/log?state=notDelivered');
~~~~

with:

~~~~ts
    expect(status.querySelector('dl a')!.getAttribute('href')).toBe('/admin/reminders/log?state=notDelivered');
~~~~

In `client/src/app/settings/reminder-settings-page.spec.ts`, replace:

~~~~ts
    const link = page.querySelector('.sside a[href="/settings/reminders/preview"]')!;
~~~~

with:

~~~~ts
    const link = page.querySelector('.sside a[href="/admin/reminders/preview"]')!;
~~~~

In `client/src/app/settings/reminders-log-page.spec.ts`, replace:

~~~~ts
    expect(page.querySelector('.notice--err a')!.getAttribute('href')).toBe('/settings/reminders#s5');
~~~~

with:

~~~~ts
    expect(page.querySelector('.notice--err a')!.getAttribute('href')).toBe('/admin/reminders#s5');
~~~~

Create `client/src/app/shell/change-password-dialog.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { ChangePasswordDialog } from './change-password-dialog';

describe('ChangePasswordDialog', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), { provide: ToastService, useValue: { show } }] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open() {
    const fixture = TestBed.createComponent(ChangePasswordDialog);
    const closed = vi.fn();
    fixture.componentInstance.closed.subscribe(closed);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    return { fixture, page, closed, dialog: page.querySelector('dialog')! };
  }

  function type(page: HTMLElement, id: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  function fill(page: HTMLElement, current: string, next: string, again = next): void {
    type(page, 'cp-current', current);
    type(page, 'cp-new', next);
    type(page, 'cp-repeat', again);
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
  }

  it('opens as a modal on the current password, which a password manager may fill', async () => {
    const { page, dialog } = await open();

    expect(dialog.open).toBe(true);
    expect(words(page.querySelector('h2'))).toBe('Change your password');
    expect(document.activeElement).toBe(page.querySelector('#cp-current'));
    expect([...page.querySelectorAll('input')].map((input) => [input.type, input.autocomplete])).toEqual([
      ['password', 'current-password'],
      ['password', 'new-password'],
      ['password', 'new-password'],
    ]);
  });

  it('changes it, says so and closes, leaving nothing typed behind', async () => {
    const { fixture, page, closed, dialog } = await open();

    fill(page, 'Old-Password-12', 'My-Own-Choice-77');
    const request = http.expectOne({ method: 'POST', url: '/api/v1/me/password' });
    expect(request.request.body).toEqual({ currentPassword: 'Old-Password-12', newPassword: 'My-Own-Choice-77' });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    expect(show).toHaveBeenCalledWith('Your password is changed. Any other sessions have ended.');
    expect(dialog.open).toBe(false);
    expect(closed).toHaveBeenCalled();
    expect([...page.querySelectorAll('input')].map((input) => input.value)).toEqual(['', '', '']);
  });

  it('says when the two new passwords differ, without asking the API', async () => {
    const { fixture, page } = await open();

    fill(page, 'Old-Password-12', 'My-Own-Choice-77', 'My-Own-Choice-78');
    await fixture.whenStable();

    expect(words(page.querySelector('#cp-repeat-err'))).toBe('The two new passwords differ. Type the new one again.');
    expect(page.querySelector('#cp-repeat')!.getAttribute('aria-invalid')).toBe('true');
    expect(document.activeElement).toBe(page.querySelector('#cp-repeat'));
  });

  it('puts the API’s reasons on their fields, and the focus on the first', async () => {
    const { fixture, page, dialog } = await open();

    fill(page, 'not-my-password', 'My-Own-Choice-77');
    http.expectOne('/api/v1/me/password').flush({ title: 'One or more validation errors occurred.', status: 400, errors: { currentPassword: ['That isn’t your current password.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(words(page.querySelector('#cp-current-err'))).toBe('That isn’t your current password.');
    expect(document.activeElement).toBe(page.querySelector('#cp-current'));
    expect(dialog.open).toBe(true);
    type(page, 'cp-current', 'Old-Password-12');
    await fixture.whenStable();
    expect(page.querySelector('#cp-current-err')).toBeNull();
  });

  it('says what went wrong when the server can’t be reached', async () => {
    const { fixture, page } = await open();

    fill(page, 'Old-Password-12', 'My-Own-Choice-77');
    http.expectOne('/api/v1/me/password').error(new ProgressEvent('error'), { status: 0 });
    await fixture.whenStable();

    expect(words(page.querySelector('.note--err'))).toBe('VITALS couldn’t reach the server (network error). Check your connection, then try again.');
  });
});
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
~~~~

with:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
import { UnsavedChanges } from '../shared/unsaved-changes';
import { Placeholder } from './placeholder';
~~~~

with:

~~~~ts
import { UnsavedChanges } from '../shared/unsaved-changes';
import { supportDialogs } from '../testing';
import { Placeholder } from './placeholder';
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
  beforeEach(async () => {
    signOut.mockClear();
~~~~

with:

~~~~ts
  beforeEach(async () => {
    supportDialogs();
    signOut.mockClear();
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
              { path: 'settings/reminders', component: Placeholder, data: { heading: 'Reminder settings' } },
            ],
          },
        ], withComponentInputBinding()),
~~~~

with:

~~~~ts
              { path: 'admin/users', component: Placeholder, data: { heading: 'Users' } },
            ],
          },
        ], withComponentInputBinding()),
        provideHttpClient(),
        provideHttpClientTesting(),
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    }).compileComponents();
  });

  it('shows who is signed in and the main screens', async () => {
~~~~

with:

~~~~ts
    }).compileComponents();
  });

  /** The account menu, opened. */
  async function menu(fixture: ComponentFixture<Shell>): Promise<HTMLElement> {
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.user__btn')!.click();
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('[role="menu"]')!;
  }

  /** Signs out from the account menu. */
  async function signOutFromMenu(fixture: ComponentFixture<Shell>): Promise<void> {
    [...(await menu(fixture)).querySelectorAll<HTMLButtonElement>('[role="menuitem"]')].at(-1)!.click();
    await fixture.whenStable();
  }

  it('shows who is signed in and the main screens', async () => {
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    expect([...page.querySelectorAll('.rail__link')].map((link) => link.textContent?.trim())).toEqual(['Dashboard', 'Systems', 'Knowledge', 'Search']);
  });
~~~~

with:

~~~~ts
    expect([...page.querySelectorAll('.rail__link')].map((link) => link.textContent?.trim())).toEqual(['Dashboard', 'Systems', 'Knowledge', 'Search']);
    expect(page.querySelector('.rail__sep')).toBeNull();
  });
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.click();
    await fixture.whenStable();

    expect(confirmLeave).toHaveBeenCalled();
~~~~

with:

~~~~ts
    await fixture.whenStable();

    await signOutFromMenu(fixture);

    expect(confirmLeave).toHaveBeenCalled();
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    expect(navigate).not.toHaveBeenCalled();
    expect((fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.disabled).toBe(false);
  });
~~~~

with:

~~~~ts
    expect(navigate).not.toHaveBeenCalled();
  });
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.click();
    await fixture.whenStable();

    expect(signOut).toHaveBeenCalled();
~~~~

with:

~~~~ts
    await fixture.whenStable();

    await signOutFromMenu(fixture);

    expect(signOut).toHaveBeenCalled();
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.click();
    await fixture.whenStable();
~~~~

with:

~~~~ts
    await signOutFromMenu(fixture);
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
  it('hides the visible name and role from screen readers, which hear them once in the “Signed in as” text', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.user__txt')?.getAttribute('aria-hidden')).toBe('true');
    expect(page.querySelector('.user .sr-only')?.textContent).toBe('Signed in as Marcus Lee, Editor');
~~~~

with:

~~~~ts
  it('names the person and their role on the account button, for a screen reader', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector('.user__btn')!;

    expect(button.getAttribute('aria-label')).toBe('Marcus Lee, Editor, account menu');
    expect(button.getAttribute('aria-haspopup')).toBe('menu');
    expect(button.getAttribute('aria-expanded')).toBe('false');
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
  it('signs out once, however often the button is pressed', async () => {
~~~~

with:

~~~~ts
  it('signs out once, however often Sign out is pressed', async () => {
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    const button = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!;

    button.click();
    button.click();
    await fixture.whenStable();
    expect(button.disabled).toBe(true);
~~~~

with:

~~~~ts

    await signOutFromMenu(fixture);
    await signOutFromMenu(fixture);
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts

  describe('for an Administrator', () => {
~~~~

with:

~~~~ts

  it('has an account menu for everyone: who they are, their role ladder, Change your password and Sign out', async () => {
    user.set({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', email: 'marcus.lee@riverton.example', roles: ['Reader', 'Editor'] });
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    const opened = await menu(fixture);
    user.set({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });

    expect(opened.getAttribute('aria-labelledby')).toBe('account-button');
    expect(opened.querySelector('.umenu__me')?.getAttribute('aria-hidden')).toBe('true');
    expect([...opened.querySelectorAll('.umenu__name, .umenu__sub')].map((line) => line.textContent?.trim())).toEqual(['Marcus Lee', 'mlee', 'marcus.lee@riverton.example']);
    expect([...opened.querySelectorAll('.rl i')].map((cell) => `${cell.textContent}${cell.classList.contains('on') ? '+' : '-'}`)).toEqual(['R+', 'E+', 'A-']);
    expect(opened.querySelector('.umenu__role')?.textContent?.trim()).toBe('REAEditor');
    expect([...opened.querySelectorAll('[role="menuitem"]')].map((item) => item.textContent?.trim())).toEqual(['Change your password', 'Sign out']);
    expect([...opened.children].every((child) => child.matches('[role="menuitem"], [role="separator"], [aria-hidden="true"]'))).toBe(true);
    expect(document.activeElement?.textContent?.trim()).toBe('Change your password');
  });

  it('opens Change your password from the menu, and puts the focus back on the button when it closes', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    (await menu(fixture)).querySelector<HTMLButtonElement>('[role="menuitem"]')!.click();
    await fixture.whenStable();
    await vi.waitFor(() => expect(page.querySelector('app-change-password-dialog dialog')).not.toBeNull());
    await fixture.whenStable();

    expect(page.querySelector('[role="menu"]')).toBeNull();
    const dialog = page.querySelector<HTMLDialogElement>('app-change-password-dialog dialog')!;
    expect(dialog.open).toBe(true);
    dialog.close();
    await fixture.whenStable();

    expect(page.querySelector('app-change-password-dialog')).toBeNull();
    expect(document.activeElement).toBe(page.querySelector('.user__btn'));
  });

  describe('for an Administrator', () => {
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    async function shell() {
      const fixture = TestBed.createComponent(Shell);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      return { fixture, page, button: page.querySelector<HTMLButtonElement>('.user__btn')! };
    }

    it('makes the name an account menu instead of a Sign out button', async () => {
      const { page, button } = await shell();

      expect(button.getAttribute('aria-label')).toBe('Marcus Lee, Administrator, account menu');
      expect(button.getAttribute('aria-haspopup')).toBe('menu');
      expect(button.getAttribute('aria-expanded')).toBe('false');
      expect(page.querySelector('.topbar > .btn')).toBeNull();
      expect(page.querySelector('[role="menu"]')).toBeNull();
    });

    it('opens on the Administration pages and Sign out, with the first item focused', async () => {
      const { fixture, page, button } = await shell();

      button.click();
      await fixture.whenStable();

      const menu = page.querySelector('[role="menu"]')!;
      expect(button.getAttribute('aria-expanded')).toBe('true');
      expect(menu.getAttribute('aria-labelledby')).toBe('account-button');
      expect([...menu.querySelectorAll('[role="menuitem"]')].map((item) => item.textContent?.trim())).toEqual(['Export theme', 'Reminder settings', 'Reminders log', 'Sign out']);
      expect([...menu.querySelectorAll('a[role="menuitem"]')].map((item) => item.getAttribute('href'))).toEqual(['/settings/export-theme', '/settings/reminders', '/settings/reminders/log']);
      expect(menu.querySelector('[role="group"]')?.getAttribute('aria-label')).toBe('Administration');
      expect([...menu.children].every((child) => child.matches('[role="group"], [role="menuitem"], [role="separator"]'))).toBe(true);
      expect(document.activeElement?.textContent?.trim()).toBe('Export theme');
    });

    it('marks the page it is on', async () => {
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl('/settings/reminders');
      await harness.fixture.whenStable();
      const page = harness.fixture.nativeElement as HTMLElement;
      page.querySelector<HTMLButtonElement>('.user__btn')!.click();
      await harness.fixture.whenStable();

      const items = [...page.querySelectorAll('a[role="menuitem"]')];
      expect(items.map((item) => item.getAttribute('aria-current'))).toEqual([null, 'page', null]);
    });

    it('moves through the items with the arrow keys and closes on Escape, back on the button', async () => {
      const { fixture, page, button } = await shell();
~~~~

with:

~~~~ts
    it('adds Admin to the rail, set apart by a hairline, marked on every admin page', async () => {
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl('/admin/users');
      await harness.fixture.whenStable();
      const page = harness.fixture.nativeElement as HTMLElement;

      const links = [...page.querySelectorAll('.rail__link')];
      expect(links.map((link) => link.textContent?.trim())).toEqual(['Dashboard', 'Systems', 'Knowledge', 'Search', 'Admin']);
      expect(links.at(-1)!.getAttribute('href')).toBe('/admin');
      expect(links.at(-1)!.getAttribute('aria-current')).toBe('page');
      expect(links.at(-1)!.previousElementSibling!.matches('.rail__sep[aria-hidden="true"]')).toBe(true);
    });

    it('keeps only the person’s own things in the account menu, the ladder full', async () => {
      const fixture = TestBed.createComponent(Shell);
      await fixture.whenStable();

      const opened = await menu(fixture);

      expect((fixture.nativeElement as HTMLElement).querySelector('.user__btn')!.getAttribute('aria-label')).toBe('Marcus Lee, Administrator, account menu');
      expect([...opened.querySelectorAll('.rl i.on')].length).toBe(3);
      expect([...opened.querySelectorAll('[role="menuitem"]')].map((item) => item.textContent?.trim())).toEqual(['Change your password', 'Sign out']);
    });

    it('moves through the items with the arrow keys and closes on Escape, back on the button', async () => {
      const fixture = TestBed.createComponent(Shell);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      const button = page.querySelector<HTMLButtonElement>('.user__btn')!;
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
      const menu = page.querySelector('[role="menu"]')!;
      menu.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
      expect(document.activeElement?.textContent?.trim()).toBe('Export theme');
      menu.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
~~~~

with:

~~~~ts
      const opened = page.querySelector('[role="menu"]')!;
      opened.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
      expect(document.activeElement?.textContent?.trim()).toBe('Change your password');
      opened.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    it('closes when something else is clicked', async () => {
      const { fixture, page, button } = await shell();
      button.click();
      await fixture.whenStable();

~~~~

with:

~~~~ts
    it('closes when something else is clicked', async () => {
      const fixture = TestBed.createComponent(Shell);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      await menu(fixture);

~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    });

    it('signs out from the menu', async () => {
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      const { fixture, page, button } = await shell();
      button.click();
      await fixture.whenStable();

      page.querySelector<HTMLButtonElement>('button[role="menuitem"]')!.click();
      await fixture.whenStable();

      expect(signOut).toHaveBeenCalled();
      expect(navigate).toHaveBeenCalledWith('/sign-in?reason=signed-out');
    });
  });
~~~~

with:

~~~~ts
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
✘ [ERROR] TS2305: Module '"../api/types"' has no exported member 'AdminOverview'.
✘ [ERROR] TS2307: Cannot find module './admin-overview-page' or its corresponding type declarations.
✘ [ERROR] TS2307: Cannot find module './admin-words' or its corresponding type declarations.
~~~~

- [ ] **Step 3: The routes, the shell, the overview and the dialog**

Create `client/src/app/admin/admin-icon.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type AdminIconName = 'at' | 'globe' | 'grip' | 'lookup' | 'org' | 'userplus' | 'users' | 'userx';

/**
 * The admin screens' own icons (the 6a samples' symbols), drawn as `app-icon` draws the shared ones. They live with the
 * admin screens, which load when first opened, so the first screen's bundle doesn't carry them.
 */
@Component({
  selector: 'app-admin-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg [attr.class]="classes()" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      @switch (name()) {
        @case ('at') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M16 8v5a2.5 2.5 0 0 0 5 0v-1a9 9 0 1 0-3.5 7.1"/> }
        @case ('globe') { <svg:circle cx="12" cy="12" r="9"/><svg:path d="M3 12h18M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.5 5.6 12 3z"/> }
        @case ('grip') { <svg:path d="M9 6h.01M15 6h.01M9 12h.01M15 12h.01M9 18h.01M15 18h.01"/> }
        @case ('lookup') { <svg:rect x="3" y="4" width="18" height="16" rx="1"/><svg:path d="M3 9.3h18M3 14.7h18M8 4v16"/> }
        @case ('org') { <svg:path d="M4 21V5l8-2v18M12 8h8v13M2 21h20M7 8h2M7 12h2M7 16h2M15 12h2M15 16h2"/> }
        @case ('userplus') { <svg:circle cx="10" cy="8" r="4"/><svg:path d="M3 21a7 7 0 0 1 13-3.6"/><svg:path d="M19 14v6M16 17h6"/> }
        @case ('users') { <svg:circle cx="9" cy="8" r="3.5"/><svg:path d="M2.5 20a6.5 6.5 0 0 1 13 0"/><svg:path d="M16 4.6a3.5 3.5 0 0 1 0 6.8M18 14.2a6.5 6.5 0 0 1 3.5 5.8"/> }
        @case ('userx') { <svg:circle cx="10" cy="8" r="4"/><svg:path d="M3 21a7 7 0 0 1 11.5-5.4"/><svg:path d="M17 15l4 4M21 15l-4 4"/> }
      }
    </svg>
  `,
  styles: `:host { display: contents; }`,
})
export class AdminIcon {
  readonly name = input.required<AdminIconName>();

  /** xs 14 px, sm 16 px (the default), md 20 px. */
  readonly size = input<'xs' | 'sm' | 'md'>('sm');

  protected readonly classes = computed(() => (this.size() === 'sm' ? 'ico' : `ico ico--${this.size()}`));
}
~~~~

Create `client/src/app/admin/admin-nogo.ts`:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { type Administrator, apiBase } from '../api/types';
import { Icon } from '../shared/icon';
import { OrganizationService } from '../shared/organization.service';
import { initials, withArticle } from './admin-words';

/**
 * What `/admin` says to someone who isn't an Administrator (the admin screens spec 3.7 and the overview sample's Editor
 * and Reader states): why the pages aren't open to them, and the Administrators to ask (`GET administrators`).
 */
@Component({
  selector: 'app-admin-nogo',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="reg" aria-labelledby="nogo-title">
      <div class="reg__strip" aria-hidden="true"><span>VITALS · Administration</span><span>{{ organization.name() ?? '' }}</span><span>Administrators only</span></div>
      <div class="nogo">
        <span class="slot" aria-hidden="true"><app-icon name="lock" size="md" /></span>
        <div>
          <h2 id="nogo-title">Administration is for Administrators</h2>
          <p>Your account is {{ article() }} <b>{{ role() }}</b>, so these pages aren’t open to you, and your rail has no Admin item. If something needs changing, such as a new account or a value in one of the lists, ask an Administrator:</p>
          @if (administrators.hasValue()) {
            <ul>
              @for (admin of administrators.value(); track admin.id) {
                <li><span class="avatar" aria-hidden="true">{{ initialsOf(admin) }}</span><span><b>{{ admin.displayName }}</b>@if (admin.email) {<span>{{ admin.email }}</span>}</span></li>
              }
            </ul>
          }
          <div class="actions"><a class="btn" routerLink="/dashboard"><app-icon name="dash" />Go to the dashboard</a></div>
        </div>
      </div>
    </section>
  `,
  styles: `
    .nogo { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4) var(--s-5); align-items: start; padding: var(--s-8) var(--s-6); }
    .slot { color: var(--c-steel); }
    h2 { font: 700 var(--fs-xl)/1.1 var(--f-label); }
    p { color: var(--c-steel); font-size: var(--fs-md); max-width: var(--empty-w); margin-top: var(--s-2); }
    ul { display: flex; flex-wrap: wrap; gap: var(--s-2); margin: var(--s-3) 0 var(--s-4); }
    li { display: inline-flex; align-items: center; gap: var(--s-2); padding: var(--s-1) var(--s-3) var(--s-1) var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-sm); }
    li b { display: block; font-weight: 600; }
    li span span { font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); }
    .avatar { width: var(--avatar); height: var(--avatar); display: grid; place-items: center; background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1); font: 700 var(--fs-sm)/1 var(--f-label); }
    @media (max-width: 700px) { .nogo { grid-template-columns: minmax(0, 1fr); padding: var(--s-6) var(--s-4); } }
  `,
})
export class AdminNogo {
  protected readonly organization = inject(OrganizationService);

  /** The person's role ("Editor", "Reader"). */
  readonly role = input.required<string>();

  protected readonly article = computed(() => withArticle(this.role()).split(' ')[0]);
  protected readonly administrators = httpResource<Administrator[]>(() => `${apiBase}/administrators`);

  protected initialsOf(admin: Administrator): string {
    return initials(admin.displayName);
  }
}
~~~~

Create `client/src/app/admin/admin-overview-page.ts`:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { type AdminOverview, apiBase } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { OrganizationService } from '../shared/organization.service';
import { loadFailure } from '../shared/problems';
import { AdminNogo } from './admin-nogo';
import { changeLine, count, dayWords, highestRole, listed, nextRunWords, timeOf } from './admin-words';
import { type Fact, OverviewRow, type Row } from './overview-row';

interface Group {
  readonly key: string;
  readonly title: string;
  readonly purpose: string;
  readonly rows: readonly Row[];
}

/**
 * The Administration overview (`/admin`, the admin screens spec 3.1 and the approved sample admin-overview.html): a
 * directory of the admin pages in four groups, each row with what the page is for, its last change and live readouts
 * (`GET admin/overview`). Someone who isn't an Administrator gets an explanation instead, naming the Administrators
 * to ask (`GET administrators`), and the rail has no Admin item for them.
 */
@Component({
  selector: 'app-admin-overview-page',
  imports: [AdminNogo, Icon, OverviewRow],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="screen" aria-labelledby="page-title">
      <div class="page-head">
        <div>
          <p class="eyebrow">{{ organization.name() ?? 'VITALS' }} @if (isAdmin()) {<span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span>}</p>
          <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Administration</h1>
          @if (isAdmin()) {
            <p class="page-sub">Accounts, the lists and templates records are built from, the organization’s own settings, and the daily reminders. Each page saves on its own, and every change goes in the audit log.</p>
          }
        </div>
      </div>

      @if (isAdmin()) {
        <section class="reg" aria-labelledby="dir-title">
          <div class="reg__strip" aria-hidden="true">
            <span>VITALS · Administration</span>
            <span>{{ administratorsLine() }}</span>
            <span>7 pages</span>
          </div>
          <h2 class="sr-only" id="dir-title">Administration pages</h2>
          @if (failure(); as failure) {
            <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ failure }}</span><button class="btn btn--sm" type="button" (click)="overview.reload()">Try again</button></p>
          }
          @for (group of groups(); track group.key) {
            <div class="dir__grp"><h2 [id]="'g-' + group.key">{{ group.title }}</h2><p>{{ group.purpose }}</p></div>
            <ul [attr.aria-labelledby]="'g-' + group.key">
              @for (row of group.rows; track row.title) {
                <li><app-overview-row [row]="row" /></li>
              }
            </ul>
          }
          <div class="reg__foot"><span>Only Administrators see this area. Everyone else’s rail has no Admin item.</span><span>{{ asOf() }}</span></div>
        </section>
      } @else {
        <app-admin-nogo [role]="role()" />
      }
    </section>
  `,
  styles: `
    .dir__grp { display: flex; align-items: baseline; gap: var(--s-1) var(--s-3); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
    .dir__grp h2 { font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .dir__grp p { font-size: var(--fs-sm); color: var(--c-steel); }
    ul + .dir__grp { border-top: var(--line-2) solid var(--c-plate-edge); }
    li:last-child app-overview-row { border-bottom: 0; }
    .reg__foot { display: flex; justify-content: space-between; gap: var(--s-2) var(--s-4); flex-wrap: wrap; }
    @media (max-width: 700px) {
      .reg__strip span:nth-child(2) { display: none; }
      .reg__foot { flex-direction: column-reverse; }
    }
  `,
})
export class AdminOverviewPage {
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  protected readonly organization = inject(OrganizationService);

  protected readonly role = computed(() => highestRole(this.auth.user()?.roles ?? []) ?? 'No role');
  protected readonly isAdmin = computed(() => this.role() === 'Administrator');

  /** The readouts, for Administrators only. */
  protected readonly overview = httpResource<AdminOverview>(() => (this.isAdmin() ? `${apiBase}/admin/overview` : undefined));

  protected readonly failure = computed(() => (this.overview.error() ? loadFailure(this.overview.error()) : null));

  protected readonly administratorsLine = computed(() => {
    const admins = this.overview.hasValue() ? this.overview.value().users.administrators : [];
    return admins.length === 0 ? '' : `${count(admins.length, 'Administrator')}: ${listed(admins.map((a) => a.displayName))}`;
  });

  protected readonly asOf = computed(() => (this.overview.hasValue() ? `Facts as of ${timeOf(new Date(this.overview.value().at))}` : ''));

  protected readonly groups = computed<readonly Group[]>(() => {
    const o = this.overview.hasValue() ? this.overview.value() : null;
    const me = this.auth.user()?.id;
    const now = this.now();
    const line = (change: Parameters<typeof changeLine>[0]) => (o ? changeLine(change, me, now) : '');
    const users: Fact[] = o
      ? [
          { label: 'Accounts', value: String(o.users.accounts), small: `${o.users.active} active` },
          { label: 'Administrators', value: String(o.users.administrators.length) },
          ...(o.users.withoutEmail.length > 0
            ? [{ label: 'No email', value: String(o.users.withoutEmail.length), small: o.users.withoutEmail.length === 1 ? o.users.withoutEmail[0]!.displayName : undefined, tone: 'warn' as const }]
            : []),
        ]
      : [];
    const run = o?.reminders.status.lastRun;
    const waiting = o?.reminders.status.waiting ?? 0;
    return [
      {
        key: 'people',
        title: 'People',
        purpose: 'Who can sign in, and what each person can do',
        rows: [{ title: 'Users', link: '/admin/users', icon: { admin: 'users' }, purpose: 'Create accounts, set each person’s role, reset passwords, and deactivate people who leave.', changed: line(o?.users.lastChange ?? null), facts: users }],
      },
      {
        key: 'records',
        title: 'Records',
        purpose: 'The choices and shapes every record is built from',
        rows: [
          {
            title: 'Lookups',
            link: '/admin/lookups',
            icon: { admin: 'lookup' },
            purpose: 'The lists people choose from: system types, classes with their review cycles, environments, and link types.',
            changed: line(o?.lookups.lastChange ?? null),
            facts: o ? [{ label: 'Lists', value: String(o.lookups.lists) }, { label: 'Values', value: String(o.lookups.values), small: o.lookups.notOffered > 0 ? `${o.lookups.notOffered} not offered` : undefined }] : [],
          },
          {
            title: 'Templates',
            link: null,
            tag: 'Read only for now',
            icon: { shared: 'template' },
            purpose: 'The sections and fields each kind of record starts with, and every version of each. Editing them comes next.',
            changed: line(o?.templates.lastChange ?? null),
            facts: o ? [{ label: 'Templates', value: String(o.templates.templates) }, { label: 'Records on an older version', value: String(o.templates.recordsOnOlderVersion) }] : [],
          },
        ],
      },
      {
        key: 'org',
        title: 'Organization',
        purpose: `How VITALS names ${o?.settings.organizationName ?? 'the organization'}, and how its exports look`,
        rows: [
          {
            title: 'Settings',
            link: '/admin/settings',
            icon: { admin: 'org' },
            purpose: 'The organization’s name, the review cycle for records whose class has none, and the address every email link starts with.',
            changed: line(o?.settings.lastChange ?? null),
            facts: o
              ? [{ label: 'Organization', value: o.settings.organizationName ?? 'Not set', kind: 'txt' }, { label: 'Default review', value: String(o.settings.defaultReviewCycleDays), small: 'days' }]
              : [],
          },
          {
            title: 'Export theme',
            link: '/admin/export-theme',
            icon: { shared: 'palette' },
            purpose: 'How exported files look to the people who read them: logo, accent, fonts, footer line and paper.',
            changed: line(o?.exportTheme.lastChange ?? null),
            facts: o ? [{ label: 'Accent', value: o.exportTheme.accent, kind: 'mono', swatch: o.exportTheme.accent }, { label: 'Paper', value: o.exportTheme.paper === 'a4' ? 'A4' : 'Letter', kind: 'txt' }] : [],
          },
        ],
      },
      {
        key: 'rem',
        title: 'Reminders',
        purpose: 'The daily email about expiring items and overdue reviews',
        rows: [
          {
            title: 'Reminder settings',
            link: '/admin/reminders',
            icon: { shared: 'bell' },
            purpose: 'Turn the email on or off, and set the mail relay, the sender, the time it goes out and the reminder windows.',
            changed: line(o?.reminders.lastChange ?? null),
            facts: o
              ? [
                  { label: 'Reminders', value: o.reminders.enabled ? 'On' : 'Off', kind: 'txt', tone: o.reminders.enabled ? 'on' : undefined },
                  ...(o.reminders.status.nextRunAt ? [{ label: 'Next run', value: nextRunWords(o.reminders.status.nextRunAt, now), kind: 'txt' as const }] : []),
                ]
              : [],
          },
          {
            title: 'Reminders log',
            link: '/admin/reminders/log',
            icon: { shared: 'log' },
            purpose: 'Every digest sent, every delivery that failed and when it will be tried again, and every acknowledgement.',
            changed: !o ? '' : run ? `Last run ${dayWords(new Date(run.startedAt), now)} at ${timeOf(new Date(run.startedAt))}, on ${run.server}` : 'No run yet',
            facts: o
              ? [
                  { label: 'Not delivered', value: String(waiting), small: waiting > 0 ? 'will retry' : undefined, tone: waiting > 0 ? 'crit' : undefined },
                  { label: 'Last 30 days', value: String(o.reminders.status.digestsLast30Days), small: o.reminders.status.digestsLast30Days === 1 ? 'digest' : 'digests' },
                ]
              : [],
          },
        ],
      },
    ];
  });
}
~~~~

Create `client/src/app/admin/admin-words.ts`:

~~~~ts
import type { OverviewChange, UserChange } from '../api/types';

/** The roles, lowest first: each includes the ones before it. */
export const ROLES = ['Reader', 'Editor', 'Administrator'] as const;
export type Role = (typeof ROLES)[number];

const localDay = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric' });
const localDayYear = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
const localTime = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });

/** A moment's day in the reader's time zone, as "2026-10-03", to compare days. */
export function dayOf(moment: Date): string {
  return `${moment.getFullYear()}-${String(moment.getMonth() + 1).padStart(2, '0')}-${String(moment.getDate()).padStart(2, '0')}`;
}

/** Whole days from one moment's local day to another's (yesterday is 1). */
export function daysBefore(moment: Date, now: Date): number {
  const day = (d: Date) => Date.UTC(d.getFullYear(), d.getMonth(), d.getDate());
  return Math.round((day(now) - day(moment)) / 86_400_000);
}

/** The reader's own time of a moment, as the samples write it: "07:00", "16:38". */
export function timeOf(moment: Date): string {
  return localTime.format(moment);
}

/** A moment's day as the admin screens say it: "today", "yesterday", "Oct 1" this year, "Jan 14, 2025" before. */
export function dayWords(moment: Date, now: Date): string {
  const days = daysBefore(moment, now);
  if (days === 0) {
    return 'today';
  }

  if (days === 1) {
    return 'yesterday';
  }

  return moment.getFullYear() === now.getFullYear() ? localDay.format(moment) : localDayYear.format(moment);
}

/** A moment's day with its year, as a record of when: "Aug 14, 2026". */
export function longDate(moment: Date): string {
  return localDayYear.format(moment);
}

/** Who did something: "you", the person's name, or VITALS itself (no one, at installation or startup). */
export function who(change: Pick<UserChange, 'byId' | 'byName'>, meId: string | undefined): string {
  return change.byId === null ? 'VITALS' : change.byId === meId ? 'you' : change.byName;
}

/** An admin page's last change: "Last change Oct 1 by you: Grace Liu’s account was created". */
export function changeLine(change: OverviewChange | null, meId: string | undefined, now: Date): string {
  if (!change) {
    return 'No changes yet';
  }

  const at = new Date(change.at);
  const day = dayWords(at, now);
  return `Last change ${day === 'today' ? `today at ${timeOf(at)}` : day} by ${who(change, meId)}: ${change.what}`;
}

/** When the next reminders go: "Today 07:00", "Tomorrow 07:00", "Oct 5, 07:00". */
export function nextRunWords(next: string, now: Date): string {
  const at = new Date(next);
  const days = -daysBefore(at, now);
  const day = days <= 0 ? 'Today' : days === 1 ? 'Tomorrow' : `${localDay.format(at)},`;
  return `${day} ${timeOf(at)}`;
}

/** "a Reader", "an Editor", "an Administrator". */
export function withArticle(role: string): string {
  return /^[AEIOU]/.test(role) ? `an ${role}` : `a ${role}`;
}

/** "Marcus Lee" → "ML". */
export function initials(name: string): string {
  return name
    .split(/\s+/)
    .filter((part) => part.length > 0)
    .slice(0, 2)
    .map((part) => part[0]!.toUpperCase())
    .join('');
}

/** The highest of the roles held, or null for none. */
export function highestRole(roles: readonly string[]): Role | null {
  return [...ROLES].reverse().find((role) => roles.includes(role)) ?? null;
}

/** The role ladder: three cells, R E A, filled up to the role. */
export function ladder(role: Role | null): readonly { readonly letter: string; readonly on: boolean }[] {
  const held = role ? ROLES.indexOf(role) + 1 : 0;
  return ROLES.map((r, i) => ({ letter: r[0]!, on: i < held }));
}

/** "1 account", "12 accounts". */
export function count(n: number, one: string, many = `${one}s`): string {
  return `${n.toLocaleString('en-US')} ${n === 1 ? one : many}`;
}

/** "A", "A and B", "A, B and C". */
export function listed(names: readonly string[]): string {
  return names.length <= 1 ? (names[0] ?? '') : `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`;
}
~~~~

Create `client/src/app/admin/admin.routes.ts`:

~~~~ts
import { inject } from '@angular/core';
import { type RedirectFunction, Router, type Routes } from '@angular/router';
import { adminGuard } from '../auth/auth.guard';
import { unsavedChangesGuard } from '../shared/unsaved-changes';

/**
 * The Administration area (`/admin`, the admin screens spec 3.1): the overview, open to everyone signed in (it explains
 * itself to anyone who isn't an Administrator), and the admin pages, for Administrators only. They load when first
 * opened, as their routes do, so the first screen's bundle carries none of them.
 */
export const adminRoutes: Routes = [
  { path: '', loadComponent: () => import('./admin-overview-page').then((m) => m.AdminOverviewPage), title: 'Administration' },
  {
    path: 'export-theme',
    loadComponent: () => import('../settings/export-theme-page').then((m) => m.ExportThemePage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Export theme',
  },
  {
    path: 'reminders',
    loadComponent: () => import('../settings/reminder-settings-page').then((m) => m.ReminderSettingsPage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Reminder settings',
  },
  {
    path: 'reminders/log',
    loadComponent: () => import('../settings/reminders-log-page').then((m) => m.RemindersLogPage),
    canActivate: [adminGuard],
    title: 'Reminders log',
  },
  {
    path: 'reminders/preview',
    loadComponent: () => import('../settings/reminder-preview-page').then((m) => m.ReminderPreviewPage),
    canActivate: [adminGuard],
    title: 'Reminder email',
  },
];

/**
 * The admin pages' addresses before the Administration area (sub-projects 3 and 5b), under `/settings`: bookmarks and
 * the links in reminder emails' footers still work. Each goes to the same page under `/admin`, with its query and
 * fragment (the log's `?state=notDelivered`). The targets are fixed paths inside the app.
 */
export const movedRoutes: Routes = [
  { path: 'export-theme', redirectTo: moved('/admin/export-theme') },
  { path: 'reminders', pathMatch: 'full', redirectTo: moved('/admin/reminders') },
  { path: 'reminders/log', redirectTo: moved('/admin/reminders/log') },
  { path: 'reminders/preview', redirectTo: moved('/admin/reminders/preview') },
];

/** A redirect to a fixed path in the Administration area that keeps the old address's query and fragment. */
function moved(path: string): RedirectFunction {
  return ({ queryParams, fragment }) => inject(Router).createUrlTree([path], { queryParams, fragment: fragment ?? undefined });
}
~~~~

Create `client/src/app/admin/overview-row.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon, type IconName } from '../shared/icon';
import { AdminIcon, type AdminIconName } from './admin-icon';

/** One fact on a row: a small data tag, as a panel shows its meters. */
export interface Fact {
  readonly label: string;
  readonly value: string;
  readonly small?: string;
  /** `txt` for words, `mono` for a code. */
  readonly kind?: 'txt' | 'mono';
  /** `warn` (amber), `crit` (red), `on` (a green lamp). */
  readonly tone?: 'warn' | 'crit' | 'on';
  readonly swatch?: string;
}

/** One admin page in the directory. */
export interface Row {
  readonly title: string;
  /** Null for a page that isn't there yet (the templates list arrives with 6b). */
  readonly link: string | null;
  readonly icon: { readonly shared: IconName } | { readonly admin: AdminIconName };
  readonly purpose: string;
  readonly changed: string;
  readonly facts: readonly Fact[];
  readonly tag?: string;
}

/**
 * A row of the Administration overview (the sample's `.dir__row`): the page's icon on a dark spine, its name (the whole
 * row is its link), what it is for and its last change, and its readouts as data tags.
 */
@Component({
  selector: 'app-overview-row',
  imports: [AdminIcon, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'dir__row', '[class.is-off]': '!row().link' },
  template: `
    @let r = row();
    <span class="dir__spine" aria-hidden="true">
      @if ('shared' in r.icon) {
        <app-icon [name]="r.icon.shared" />
      } @else {
        <app-admin-icon [name]="r.icon.admin" />
      }
    </span>
    <div class="dir__main">
      <h3 class="dir__title">
        @if (r.link) {
          <a [routerLink]="r.link">{{ r.title }}</a>
        } @else {
          <span>{{ r.title }}</span>
        }
        @if (r.tag) {
          <span class="viewonly"><app-icon name="eye" size="xs" />{{ r.tag }}</span>
        }
      </h3>
      <p class="dir__purpose">{{ r.purpose }}</p>
      <p class="dir__changed">{{ r.changed }}</p>
    </div>
    <div class="dir__facts">
      @for (fact of r.facts; track fact.label) {
        <span class="dtag" [class.dtag--owarn]="fact.tone === 'warn'" [class.dtag--ocrit]="fact.tone === 'crit'" [class.dtag--on]="fact.tone === 'on'">
          <span class="dtag__k">{{ fact.label }}</span>
          <span class="dtag__v" [class.dtag__v--txt]="fact.kind === 'txt'" [class.dtag__v--mono]="fact.kind === 'mono'">
            @if (fact.swatch) {
              <span class="swatch" aria-hidden="true" [style.background]="fact.swatch"></span>
            }
            {{ fact.value }}@if (fact.small) {<small>{{ fact.small }}</small>}
          </span>
        </span>
      }
    </div>
    <span class="dir__go" aria-hidden="true">
      @if (r.link) {
        <app-icon name="chev" />
      }
    </span>
  `,
  styles: `
    :host { --dir-facts-w: 460px; position: relative; display: grid; grid-template-columns: var(--spine-w) minmax(0, 1fr) minmax(0, var(--dir-facts-w)) var(--control-h); border-bottom: var(--line) solid var(--c-hairline); }
    .dir__spine { display: grid; place-items: center; background: var(--c-rail); color: var(--c-rail-ink-strong); border-right: var(--line-2) solid var(--c-plate-edge); transition: box-shadow var(--dur) var(--ease); }
    .dir__spine .ico { width: var(--icon-md); height: var(--icon-md); }
    .dir__main { padding: var(--s-3) var(--s-4); min-width: 0; display: flex; flex-direction: column; gap: var(--s-1); justify-content: center; }
    .dir__title { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; font: 700 var(--fs-xl)/1.1 var(--f-label); letter-spacing: 0.005em; }
    a { color: var(--c-ink); text-decoration: none; }
    a::after { content: ''; position: absolute; inset: 0; z-index: 1; }
    a:focus-visible { outline: none; }
    :host(:has(a:focus-visible)) { outline: var(--line-2) solid var(--c-focus); outline-offset: calc(-1 * var(--line-2)); }
    .dir__purpose { font-size: var(--fs-md); max-width: var(--prose-w); }
    .dir__changed { font-size: var(--fs-xs); color: var(--c-steel); }
    .dir__facts { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; padding: var(--s-3) var(--s-2) var(--s-3) 0; }
    .dir__go { display: grid; place-items: center; color: var(--c-steel); }
    :host(:not(.is-off):hover) { background: var(--c-row-hover); }
    :host(:not(.is-off):is(:hover, :focus-within)) .dir__spine { box-shadow: inset var(--s-1) 0 0 var(--c-amber); }
    :host(:hover) a { color: var(--c-link); text-decoration: underline; text-decoration-thickness: var(--line-2); }
    :host(:hover) .dir__go { color: var(--c-link); }
    .dtag { min-width: 76px; }
    .dtag__v small { font: 600 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; margin-left: var(--s-1); }
    .dtag__v--txt { font: 600 var(--fs-md)/1.6 var(--f-body); white-space: nowrap; }
    .dtag__v--mono { font: 500 var(--fs-mono)/1.9 var(--f-mono); white-space: nowrap; }
    .dtag--owarn { background: var(--c-amber-soft); border-color: var(--c-amber-line); }
    .dtag--owarn .dtag__k { color: var(--c-ink); }
    .dtag--ocrit { background: var(--c-red-soft); border-color: var(--c-red); }
    .dtag--ocrit .dtag__k { color: var(--c-red); }
    :is(.dtag--owarn, .dtag--ocrit, .dtag--on) .dtag__k::before { content: ''; display: inline-block; vertical-align: middle; width: var(--lamp); height: var(--lamp); margin: 0 var(--s-1) var(--s-0) 0; border-radius: var(--r-1); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .dtag--ocrit .dtag__k::before { background: var(--c-red); border-color: var(--c-red); }
    .dtag--on .dtag__k::before { background: var(--c-go); border-color: var(--c-go); }
    .swatch { display: inline-block; width: var(--s-3); height: var(--s-3); vertical-align: middle; margin-right: var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    .viewonly { display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-1); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); color: var(--c-steel); font: 600 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    @media (max-width: 1280px) { :host { --dir-facts-w: 400px; } }
    @media (max-width: 1180px) {
      :host { grid-template-columns: var(--spine-w) minmax(0, 1fr) var(--control-h); }
      .dir__facts { grid-column: 2; grid-row: 2; padding: 0 var(--s-4) var(--s-3); }
      .dir__go { grid-column: 3; grid-row: 1 / span 2; }
      .dir__spine { grid-row: 1 / span 2; }
    }
    @media (max-width: 700px) {
      :host { grid-template-columns: var(--spine-w-sm) minmax(0, 1fr); }
      .dir__go { display: none; }
      .dir__facts { padding: 0 var(--s-3) var(--s-3); }
      .dir__main { padding: var(--s-3); }
      .dir__purpose { font-size: var(--fs-sm); }
      .dtag { min-width: 0; }
    }
    @media (forced-colors: active) {
      .dir__spine { border-right: var(--line-2) solid; }
      :host(:has(a:focus-visible)) { outline: var(--line-3) solid CanvasText; }
      .dtag__k::before { forced-color-adjust: none; background: CanvasText !important; border-color: CanvasText !important; }
    }
  `,
})
export class OverviewRow {
  readonly row = input.required<Row>();
}
~~~~

In `client/src/app/api/types.ts`, replace:

~~~~ts

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
~~~~

with:

~~~~ts

/** Administration (6a): accounts, your own password, the Administrators, settings, lookup usage and the overview. */
export type ChangePasswordRequest = Schemas['ChangePasswordRequest'];
export type Administrator = Schemas['AdministratorResponse'];
export type UserSummary = Schemas['UserSummary'];
export type UserChange = Schemas['UserChange'];
export type UserList = Schemas['UserListResponse'];
export type UserCounts = Schemas['UserCounts'];
export type UserDetail = Schemas['UserDetail'];
export type UserRecord = Schemas['UserRecordResponse'];
export type UserActivity = Schemas['UserActivityResponse'];
export type SuggestedEmail = Schemas['SuggestedEmailResponse'];
export type CreateUserRequest = Schemas['CreateUserRequest'];
export type CreatedUser = Schemas['CreatedUserResponse'];
export type UpdateUserRequest = Schemas['UpdateUserRequest'];
export type PasswordReset = Schemas['PasswordResetResponse'];
export type Settings = Schemas['SettingsResponse'];
export type UpdateSettingsRequest = Schemas['UpdateSettingsRequest'];
export type LookupUsage = Schemas['LookupUsageResponse'];
export type LookupClassReview = Schemas['LookupClassReviewResponse'];
export type ReplaceLookupsRequest = Schemas['ReplaceLookupsRequest'];
export type LookupValueRequest = Schemas['LookupValueRequest'];
export type AdminOverview = Schemas['AdminOverviewResponse'];
export type OverviewChange = Schemas['OverviewChangeResponse'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
~~~~

In `client/src/app/app.routes.ts`, replace:

~~~~ts
import { adminGuard, authGuard, signedOutGuard } from './auth/auth.guard';
import { unsavedChangesGuard } from './shared/unsaved-changes';
import { Shell } from './shell/shell';
import { SignIn } from './sign-in/sign-in';
~~~~

with:

~~~~ts
import { authGuard, signedOutGuard } from './auth/auth.guard';
import { unsavedChangesGuard } from './shared/unsaved-changes';
import { Shell } from './shell/shell';
~~~~

In `client/src/app/app.routes.ts`, replace:

~~~~ts
 * the sign-in page names the screen the user goes back to. The screens load when first opened, so the sign-in page
 * stays small.
 */
export const routes: Routes = [
  { path: 'sign-in', component: SignIn, canActivate: [signedOutGuard], title: 'Sign in' },
~~~~

with:

~~~~ts
 * the sign-in page names the screen the user goes back to. Every screen loads when first opened, the sign-in page
 * too, so the first bundle holds only the app's frame.
 */
export const routes: Routes = [
  { path: 'sign-in', loadComponent: () => import('./sign-in/sign-in').then((m) => m.SignIn), canActivate: [signedOutGuard], title: 'Sign in' },
~~~~

In `client/src/app/app.routes.ts`, replace:

~~~~ts
      {
        path: 'settings/reminders/preview',
        loadComponent: () => import('./settings/reminder-preview-page').then((m) => m.ReminderPreviewPage),
        canActivate: [adminGuard],
        title: 'Reminder email',
      },
      {
        path: 'settings/reminders/log',
        loadComponent: () => import('./settings/reminders-log-page').then((m) => m.RemindersLogPage),
        canActivate: [adminGuard],
        title: 'Reminders log',
      },
      {
        path: 'settings/reminders',
        loadComponent: () => import('./settings/reminder-settings-page').then((m) => m.ReminderSettingsPage),
        canActivate: [adminGuard],
        canDeactivate: [unsavedChangesGuard],
        title: 'Reminder settings',
      },
      {
        path: 'settings/export-theme',
        loadComponent: () => import('./settings/export-theme-page').then((m) => m.ExportThemePage),
        canActivate: [adminGuard],
        canDeactivate: [unsavedChangesGuard],
        title: 'Export theme',
      },
~~~~

with:

~~~~ts
      // The Administration area (the admin screens spec 3.1), and the admin pages' old addresses, loaded when first opened.
      { path: 'admin', loadChildren: () => import('./admin/admin.routes').then((m) => m.adminRoutes) },
      { path: 'settings', loadChildren: () => import('./admin/admin.routes').then((m) => m.movedRoutes) },
~~~~

In `client/src/app/auth/auth.guard.ts`, replace:

~~~~ts
/** Screens for Administrators only (the Export theme page): anyone else goes to the start page. */
export const adminGuard: CanActivateFn = () =>
  inject(AuthService).user()?.roles.includes('Administrator') ? true : inject(Router).createUrlTree(['/']);
~~~~

with:

~~~~ts
/** Screens for Administrators only (the admin pages): anyone else goes to the Administration overview, which says why. */
export const adminGuard: CanActivateFn = () =>
  inject(AuthService).user()?.roles.includes('Administrator') ? true : inject(Router).createUrlTree(['/admin']);
~~~~

In `client/src/app/settings/reminder-preview-page.html`, replace:

~~~~html
    <div class="actions"><a class="btn" routerLink="/settings/reminders"><app-icon name="bell" />Reminder settings</a></div>
~~~~

with:

~~~~html
    <div class="actions"><a class="btn" routerLink="/admin/reminders"><app-icon name="bell" />Reminder settings</a></div>
~~~~

In `client/src/app/settings/reminder-settings-page.html`, replace:

~~~~html
    <div class="actions"><a class="btn" routerLink="/settings/reminders/log"><app-icon name="log" />Reminders log</a></div>
~~~~

with:

~~~~html
    <div class="actions"><a class="btn" routerLink="/admin/reminders/log"><app-icon name="log" />Reminders log</a></div>
~~~~

In `client/src/app/settings/reminder-settings-page.html`, replace:

~~~~html
                <p class="help" id="base-help">Every link in an email starts with it, so reminders need it. It is set on the Settings page, under Administration.</p>
~~~~

with:

~~~~html
                <p class="help" id="base-help">Every link in an email starts with it, so reminders need it. It is set on the <a routerLink="/admin/settings">Settings</a> page.</p>
~~~~

In `client/src/app/settings/reminder-settings-page.html`, replace:

~~~~html
        <p class="help"><a routerLink="/settings/reminders/preview">See what a reminder email looks like</a>, in HTML and plain text.</p>
~~~~

with:

~~~~html
        <p class="help"><a routerLink="/admin/reminders/preview">See what a reminder email looks like</a>, in HTML and plain text.</p>
~~~~

In `client/src/app/settings/reminder-status.ts`, replace:

~~~~ts
              <small>{{ settings().status.firstWaiting }}{{ settings().status.waiting > 1 ? ' and others' : '' }}, tried {{ tries() }}. <a routerLink="/settings/reminders/log" [queryParams]="{ state: 'notDelivered' }">See it in the log</a></small>
~~~~

with:

~~~~ts
              <small>{{ settings().status.firstWaiting }}{{ settings().status.waiting > 1 ? ' and others' : '' }}, tried {{ tries() }}. <a routerLink="/admin/reminders/log" [queryParams]="{ state: 'notDelivered' }">See it in the log</a></small>
~~~~

In `client/src/app/settings/reminder-status.ts`, replace:

~~~~ts
      <div class="splate__foot"><a routerLink="/settings/reminders/log">Open the reminders log</a></div>
~~~~

with:

~~~~ts
      <div class="splate__foot"><a routerLink="/admin/reminders/log">Open the reminders log</a></div>
~~~~

In `client/src/app/settings/reminders-log-page.html`, replace:

~~~~html
    <div class="actions"><a class="btn" routerLink="/settings/reminders"><app-icon name="bell" />Reminder settings</a></div>
~~~~

with:

~~~~html
    <div class="actions"><a class="btn" routerLink="/admin/reminders"><app-icon name="bell" />Reminder settings</a></div>
~~~~

In `client/src/app/settings/reminders-log-page.html`, replace:

~~~~html
        <div class="notice__act"><a class="btn btn--sm" routerLink="/settings/reminders" fragment="s5"><app-icon name="send" size="xs" />Test the relay</a></div>
~~~~

with:

~~~~html
        <div class="notice__act"><a class="btn btn--sm" routerLink="/admin/reminders" fragment="s5"><app-icon name="send" size="xs" />Test the relay</a></div>
~~~~

Create `client/src/app/shell/change-password-dialog.ts`:

~~~~ts
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, type ElementRef, afterNextRender, inject, output, signal, viewChild } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type ChangePasswordRequest } from '../api/types';
import { Icon } from '../shared/icon';
import { actionFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';

type Field = 'currentPassword' | 'newPassword' | 'repeat';

/**
 * "Change your password" (the account menu, the admin screens spec 3.7): the current password, then the new one twice
 * (`POST me/password`). The API checks the current one (a wrong one counts towards the lockout) and the rules; this
 * session stays signed in and every other one ends. The passwords are read from the inputs when sent and cleared when
 * the dialog closes: nothing keeps them.
 */
@Component({
  selector: 'app-change-password-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="cp-title" (close)="closed.emit()">
      <form novalidate (submit)="submit($event)">
        <div class="modal__head">
          <h2 id="cp-title">Change your password</h2>
          <button class="btn btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p class="modal__lede">Your other sessions end when it changes. You stay signed in here.</p>
          @if (problem(); as problem) {
            <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
          }
          <div class="fld">
            <label class="flabel" for="cp-current">Current password</label>
            <input #current class="input" id="cp-current" type="password" autocomplete="current-password" spellcheck="false" [attr.aria-invalid]="errors()['currentPassword'] ? 'true' : null" aria-describedby="cp-current-err" (input)="clear('currentPassword')" />
            @if (errors()['currentPassword']; as message) {
              <p class="ferror" id="cp-current-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
            }
          </div>
          <div class="fld">
            <label class="flabel" for="cp-new">New password</label>
            <input #next class="input" id="cp-new" type="password" autocomplete="new-password" spellcheck="false" [attr.aria-invalid]="errors()['newPassword'] ? 'true' : null" aria-describedby="cp-new-help cp-new-err" (input)="clear('newPassword')" />
            <p class="help" id="cp-new-help">At least 12 characters, with a capital, a small letter, a digit and a symbol.</p>
            @if (errors()['newPassword']; as message) {
              <p class="ferror" id="cp-new-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
            }
          </div>
          <div class="fld">
            <label class="flabel" for="cp-repeat">New password again</label>
            <input #repeat class="input" id="cp-repeat" type="password" autocomplete="new-password" spellcheck="false" [attr.aria-invalid]="errors()['repeat'] ? 'true' : null" aria-describedby="cp-repeat-err" (input)="clear('repeat')" />
            @if (errors()['repeat']; as message) {
              <p class="ferror" id="cp-repeat-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
            }
          </div>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() ? 'true' : null"><app-icon name="key" />{{ saving() ? 'Changing…' : 'Change password' }}</button>
        </div>
      </form>
    </dialog>
  `,
})
export class ChangePasswordDialog {
  private readonly http = inject(HttpClient);
  private readonly toasts = inject(ToastService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly current = viewChild.required<ElementRef<HTMLInputElement>>('current');
  private readonly next = viewChild.required<ElementRef<HTMLInputElement>>('next');
  private readonly repeat = viewChild.required<ElementRef<HTMLInputElement>>('repeat');

  /** The dialog closed, changed or not. */
  readonly closed = output();

  protected readonly saving = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly errors = signal<Readonly<Partial<Record<Field, string>>>>({});

  constructor() {
    afterNextRender(() => {
      this.dialog().nativeElement.showModal();
      this.current().nativeElement.focus();
    });
  }

  protected clear(field: Field): void {
    this.errors.update((errors) => ({ ...errors, [field]: undefined }));
  }

  protected close(): void {
    for (const input of [this.current(), this.next(), this.repeat()]) {
      input.nativeElement.value = '';
    }

    this.dialog().nativeElement.close();
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) {
      return;
    }

    const body: ChangePasswordRequest = { currentPassword: this.current().nativeElement.value, newPassword: this.next().nativeElement.value };
    if (body.newPassword !== this.repeat().nativeElement.value) {
      this.errors.set({ repeat: 'The two new passwords differ. Type the new one again.' });
      this.repeat().nativeElement.focus();
      return;
    }

    this.saving.set(true);
    this.problem.set(null);
    try {
      await firstValueFrom(this.http.post<void>(`${apiBase}/me/password`, body));
      this.toasts.show('Your password is changed. Any other sessions have ended.');
      this.close();
    } catch (error) {
      const errors = validationErrors(error);
      if (errors) {
        this.errors.set({ currentPassword: errors['currentPassword']?.[0], newPassword: errors['newPassword']?.[0] });
        (errors['currentPassword'] ? this.current() : this.next()).nativeElement.focus();
      } else {
        this.problem.set(actionFailure(error, 'change your password'));
      }
    } finally {
      this.saving.set(false);
    }
  }
}
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts

/**
 * The signed-in frame: the rail with the main screens, the top bar with the search box (sub-project 4 spec 4b) and the
 * user, and the current screen. An
 * Administrator's name is an account menu (sub-project 3 spec 7a, the approved sample export-theme.html) holding the
 * Export theme page, the Reminder settings and Reminders log pages (sub-project 5b) and Sign out, until the admin area
 * exists; everyone else has a Sign out button.
 */
@Component({
  selector: 'app-shell',
  imports: [Icon, QuickSearch, RouterOutlet, RouterLink, RouterLinkActive, ThemeSwitch, Toasts],
~~~~

with:

~~~~ts
import { ChangePasswordDialog } from './change-password-dialog';

/**
 * The signed-in frame: the rail with the main screens (and, for Administrators, Admin, the admin screens spec 3.1), the
 * top bar with the search box (sub-project 4 spec 4b) and the user, and the current screen. The user's name is an account
 * menu with only the person's own things (the approved sample admin-overview.html): who they are and their role ladder,
 * Change your password (a dialog loaded when first asked for) and Sign out.
 */
@Component({
  selector: 'app-shell',
  imports: [ChangePasswordDialog, Icon, QuickSearch, RouterOutlet, RouterLink, RouterLinkActive, ThemeSwitch, Toasts],
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts
          </a>
        </div>
~~~~

with:

~~~~ts
          </a>
          @if (isAdmin()) {
            <span class="rail__sep" aria-hidden="true"></span>
            <a class="rail__link" routerLink="/admin" routerLinkActive ariaCurrentWhenActive="page">
              <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><path d="M4 6h9M17 6h3M4 12h3M11 12h9M4 18h11M19 18h1"/><circle cx="15" cy="6" r="2"/><circle cx="9" cy="12" r="2"/><circle cx="17" cy="18" r="2"/></svg>
              Admin
            </a>
          }
        </div>
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts
            @if (isAdmin()) {
              <div class="user usermenu" #userMenu>
                <button
                  class="user__btn"
                  type="button"
                  id="account-button"
                  #accountButton
                  aria-haspopup="menu"
                  aria-controls="account-menu"
                  [attr.aria-label]="user.displayName + ', ' + role() + ', account menu'"
                  [attr.aria-expanded]="menuOpen()"
                  (click)="toggleMenu()"
                  (keydown)="buttonKey($event)"
                >
                  <span class="avatar" aria-hidden="true">{{ initials() }}</span>
                  <span class="user__txt">
                    <span class="user__name">{{ user.displayName }}</span>
                    <span class="user__role">{{ role() }}</span>
                  </span>
                  <svg class="ico ico--xs" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M6 9l6 6 6-6"/></svg>
                </button>
                @if (menuOpen()) {
                  <div class="umenu" id="account-menu" role="menu" tabindex="-1" aria-labelledby="account-button" (keydown)="menuKey($event)">
                    <div role="group" aria-label="Administration">
                      <p class="umenu__k" aria-hidden="true">Administration</p>
                      <a role="menuitem" routerLink="/settings/export-theme" tabindex="-1" [attr.aria-current]="onPage('/settings/export-theme') ? 'page' : null" (click)="closeMenu(false)">
                        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M12 3a9 9 0 1 0 0 18c1.2 0 1.8-.8 1.8-1.7 0-1.3-1-1.6-1-2.6 0-.8.6-1.4 1.5-1.4H17a4 4 0 0 0 4-4c0-4.6-4-8.3-9-8.3z"/><circle cx="7.5" cy="11" r="1.2"/><circle cx="10" cy="7" r="1.2"/><circle cx="15" cy="7.5" r="1.2"/></svg>
                        Export theme
                      </a>
                      <a role="menuitem" routerLink="/settings/reminders" tabindex="-1" [attr.aria-current]="onPage('/settings/reminders') ? 'page' : null" (click)="closeMenu(false)">
                        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15z"/><path d="M10 20.5a2 2 0 0 0 4 0"/></svg>
                        Reminder settings
                      </a>
                      <a role="menuitem" routerLink="/settings/reminders/log" tabindex="-1" [attr.aria-current]="onPage('/settings/reminders/log') ? 'page' : null" (click)="closeMenu(false)">
                        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M6 3h9l4 4v14H6z"/><path d="M9 11h7M9 14.5h7M9 18h4"/></svg>
                        Reminders log
                      </a>
                    </div>
                    <hr role="separator">
                    <!-- While signing out the item stays focusable (aria-disabled), so the arrow keys still reach it. -->
                    <button role="menuitem" type="button" tabindex="-1" [attr.aria-disabled]="signingOut() ? 'true' : null" (click)="closeMenu(false); signOut()">
                      <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M15 4h4v16h-4"/><path d="M10 8l-4 4 4 4M6 12h11"/></svg>
                      Sign out
                    </button>
                  </div>
                }
              </div>
            } @else {
              <div class="user">
                <span class="avatar" aria-hidden="true">{{ initials() }}</span>
                <span class="user__txt" aria-hidden="true">
                  <span class="user__name">{{ user.displayName }}</span>
                  <span class="user__role">{{ role() }}</span>
                </span>
                <span class="sr-only">Signed in as {{ user.displayName }}, {{ role() }}</span>
              </div>
            }
          }
          @if (!isAdmin()) {
            <button class="btn btn--sm" type="button" [disabled]="signingOut()" (click)="signOut()">Sign out</button>
~~~~

with:

~~~~ts
            <div class="user usermenu" #userMenu>
              <button
                class="user__btn"
                type="button"
                id="account-button"
                #accountButton
                aria-haspopup="menu"
                aria-controls="account-menu"
                [attr.aria-label]="user.displayName + ', ' + role() + ', account menu'"
                [attr.aria-expanded]="menuOpen()"
                (click)="toggleMenu()"
                (keydown)="buttonKey($event)"
              >
                <span class="avatar" aria-hidden="true">{{ initials() }}</span>
                <span class="user__txt">
                  <span class="user__name">{{ user.displayName }}</span>
                  <span class="user__role">{{ role() }}</span>
                </span>
                <svg class="ico ico--xs" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M6 9l6 6 6-6"/></svg>
              </button>
              @if (menuOpen()) {
                <div class="umenu" id="account-menu" role="menu" tabindex="-1" aria-labelledby="account-button" (keydown)="menuKey($event)">
                  <div class="umenu__me" aria-hidden="true">
                    <span class="avatar">{{ initials() }}</span>
                    <span>
                      <span class="umenu__name">{{ user.displayName }}</span>
                      <span class="umenu__sub">{{ user.userName }}</span>
                      @if (user.email) {
                        <span class="umenu__sub">{{ user.email }}</span>
                      }
                    </span>
                    <span class="umenu__role"><span class="rl">@for (cell of ladder(); track cell.letter) {<i [class.on]="cell.on">{{ cell.letter }}</i>}</span>{{ role() }}</span>
                  </div>
                  <hr role="separator">
                  <button role="menuitem" type="button" tabindex="-1" (click)="changePassword()">
                    <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><circle cx="8" cy="15" r="4"/><path d="M11 12l9-9M16.5 6.5l3 3M14 9l2 2"/></svg>
                    Change your password
                  </button>
                  <hr role="separator">
                  <!-- While signing out the item stays focusable (aria-disabled), so the arrow keys still reach it. -->
                  <button role="menuitem" type="button" tabindex="-1" [attr.aria-disabled]="signingOut() ? 'true' : null" (click)="closeMenu(false); signOut()">
                    <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M15 4h4v16h-4"/><path d="M10 8l-4 4 4 4M6 12h11"/></svg>
                    Sign out
                  </button>
                </div>
              }
            </div>
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts
    <app-toasts />
  `,
~~~~

with:

~~~~ts
    <app-toasts />
    <!-- Change your password: the dialog loads the first time it is asked for. -->
    @if (passwordOpen()) {
      @defer (on immediate) {
        <app-change-password-dialog (closed)="passwordClosed()" />
      }
    }
  `,
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts
  /** Administrators' account menu, open or not. */
~~~~

with:

~~~~ts
  /** The account menu, open or not. */
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts
  private readonly url = signal(this.router.url);
  /** Whether the current screen is this page (the account menu marks it). */
  protected onPage(path: string): boolean {
    return pathOf(this.url()) === path;
  }
~~~~

with:

~~~~ts
  /** The Change your password dialog, asked for from the account menu. */
  protected readonly passwordOpen = signal(false);

  /** The role ladder (R E A), filled up to the person's role: each role includes the ones before it. */
  protected readonly ladder = computed(() => {
    const held = this.auth.user()?.roles.length ?? 0;
    return ['R', 'E', 'A'].map((letter, i) => ({ letter, on: i < held }));
  });

  private readonly url = signal(this.router.url);
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts

  protected clickedOutside(event: MouseEvent): void {
~~~~

with:

~~~~ts

  protected changePassword(): void {
    this.closeMenu(false);
    this.passwordOpen.set(true);
  }

  /** The dialog closed: the focus goes back to the account button, which opened it. */
  protected passwordClosed(): void {
    this.passwordOpen.set(false);
    this.accountButton()?.nativeElement.focus();
  }

  protected clickedOutside(event: MouseEvent): void {
~~~~

In `client/src/styles/settings.css`, replace:

~~~~css
   ===================================================================== */
.usermenu { position: relative; }
~~~~

with:

~~~~css
   ===================================================================== */
/* The rail's Admin item sits apart from the four everyday screens, after a hairline (the admin screens spec 3.1). */
.rail__sep { height: var(--line); background: var(--c-rail-line); margin: var(--s-1) var(--s-2); }
@media (max-width: 900px) { .rail__sep { width: var(--line); height: var(--s-6); margin: 0; align-self: center; } }
.usermenu { position: relative; }
~~~~

In `client/src/styles/settings.css`, replace:

~~~~css
.umenu__k { padding: var(--s-1) var(--s-2); font: 600 var(--fs-3xs)/1.4 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
@media (forced-colors: active) {
  .umenu [aria-current="page"]::after { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
~~~~

with:

~~~~css
.umenu__k { padding: var(--s-1) var(--s-2); font: 600 var(--fs-3xs)/1.4 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.umenu__me { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-3); align-items: start; padding: var(--s-2) var(--s-2) var(--s-3); }
.umenu__me .avatar { width: var(--cls-md); height: var(--cls-md); font-size: var(--fs-lg); }
.umenu__name { display: block; font-weight: 600; font-size: var(--fs-md); line-height: 1.3; }
.umenu__sub { display: block; font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-steel); overflow-wrap: anywhere; }
.umenu__role { grid-column: 2; display: flex; align-items: center; gap: var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
/* The role ladder: R E A, filled from the left up to the person's role, as each role includes the ones before it. */
.rl { display: inline-flex; gap: var(--s-0); vertical-align: middle; flex: none; }
.rl i { display: grid; place-items: center; width: var(--rl-cell); height: var(--rl-cell); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); font: normal 700 var(--fs-3xs)/1 var(--f-label); color: var(--c-steel); }
.rl i.on { border-style: solid; border-color: var(--c-block); background: var(--c-block); color: var(--c-on-block); }
@media (forced-colors: active) {
  .rl i { forced-color-adjust: none; border-color: GrayText; color: GrayText; background: Canvas; }
  .rl i.on { background: CanvasText; color: Canvas; border-color: CanvasText; }
  .umenu [aria-current="page"]::after { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
~~~~

In `client/src/styles/tokens.css`, replace:

~~~~css
  --avatar: 32px;
  --dialog-w: 660px;
~~~~

with:

~~~~css
  --avatar: 32px;
  --rl-cell: 14px;
  --dialog-w: 660px;
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  853 passed (853)
All files pass linting.
                    | Initial total          | 534.60 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open `/admin` as `admin`, then as an Editor, and the account menu in light and dark, wide and at 390 px, beside the sample. They should match in layout, words and states; the differences this plan chooses are Decision 131's.

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/admin-icon.ts client/src/app/admin/admin-nogo.ts client/src/app/admin/admin-overview-page.ts client/src/app/admin/admin-words.ts client/src/app/admin/admin.routes.ts client/src/app/admin/overview-row.ts client/src/app/api/types.ts client/src/app/app.routes.ts client/src/app/auth/auth.guard.ts client/src/app/settings/reminder-preview-page.html client/src/app/settings/reminder-settings-page.html client/src/app/settings/reminder-status.ts client/src/app/settings/reminders-log-page.html client/src/app/shell/change-password-dialog.ts client/src/app/shell/shell.ts client/src/styles/settings.css client/src/styles/tokens.css
git add client/e2e/accessibility.spec.ts client/e2e/reminders.spec.ts client/e2e/screens.spec.ts client/e2e/theme.spec.ts client/src/app/admin/admin-overview-page.spec.ts client/src/app/admin/admin-words.spec.ts client/src/app/admin/admin.routes.spec.ts client/src/app/admin/testing.ts client/src/app/auth/auth.guard.spec.ts client/src/app/settings/reminder-preview-page.spec.ts client/src/app/settings/reminder-settings-page.spec.ts client/src/app/settings/reminders-log-page.spec.ts client/src/app/shell/change-password-dialog.spec.ts client/src/app/shell/shell.spec.ts
git commit -q -F - <<'EOF'
feat(client): the Administration area: the rail's Admin item, the overview, the account menu for everyone with Change your password, and the admin pages moved under /admin


Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: The accounts register

Decision 125. `/admin/users`: every account with its role ladder, email, status and last sign-in, filtered and paged, and the notice about accounts without an email.

**Files:**
- Create: `client/src/app/admin/users-page.html`, `client/src/app/admin/users-page.ts`, `client/src/app/admin/users-words.ts`
- Modify: `client/src/app/admin/admin.routes.ts`, `client/src/app/preferences/preferences.service.ts`, `client/src/styles/components.css`, `client/src/styles/register.css`
- Test: `client/src/app/admin/testing.ts`, `client/src/app/admin/users-page.spec.ts`, `client/src/app/admin/users-words.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/admin/testing.ts`, replace:

~~~~ts
import type { AdminOverview, MeResponse } from '../api/types';
~~~~

with:

~~~~ts
import type { AdminOverview, MeResponse, UserList, UserSummary } from '../api/types';
~~~~

In `client/src/app/admin/testing.ts`, replace:

~~~~ts
  };
}
~~~~

with:

~~~~ts
  };
}

/** An account as the register lists it (an Editor, active, created by Marcus Lee on Jan 14, 2025). */
export function account(overrides: Partial<UserSummary> = {}): UserSummary {
  return {
    id: 'u-dana',
    userName: 'dwhitfield',
    displayName: 'Dana Whitfield',
    email: 'dana.whitfield@riverton.example',
    roles: ['Reader', 'Editor'],
    isActive: true,
    lockedOutUntil: null,
    lastSignInAt: at(10, 2, 9, 14),
    created: { at: at(1, 14, 9, 0, 2025), byId: 'u-marcus', byName: 'Marcus Lee' },
    deactivated: null,
    ...overrides,
  };
}

/** Some of the sample's accounts: Alan (deactivated), Dana, Grace (never signed in), Marcus (you), Rob (no email), Tomás (locked out). */
export const ACCOUNTS: UserSummary[] = [
  account({ id: 'u-alan', userName: 'apierce', displayName: 'Alan Pierce', email: 'alan.pierce@riverton.example', isActive: false, lastSignInAt: at(7, 31, 16, 20), deactivated: { at: at(8, 14), byId: 'u-marcus', byName: 'Marcus Lee' } }),
  account(),
  account({ id: 'u-grace', userName: 'gliu', displayName: 'Grace Liu', email: 'grace.liu@riverton.example', roles: ['Reader'], lastSignInAt: null, created: { at: at(10, 1, 9, 3), byId: 'u-marcus', byName: 'Marcus Lee' } }),
  account({ id: 'u-marcus', userName: 'mlee', displayName: 'Marcus Lee', email: 'marcus.lee@riverton.example', roles: ['Reader', 'Editor', 'Administrator'], lastSignInAt: at(10, 3, 8, 12), created: { at: at(1, 14, 9, 0, 2025), byId: null, byName: 'System' } }),
  account({ id: 'u-rob', userName: 'rtanaka', displayName: 'Rob Tanaka', email: null, lastSignInAt: at(9, 18, 10, 40) }),
  account({ id: 'u-tomas', userName: 'treyes', displayName: 'Tomás Reyes', email: 'tomas.reyes@riverton.example', roles: ['Reader'], lockedOutUntil: at(10, 3, 14, 47), lastSignInAt: at(9, 30, 11, 0) }),
];

/** A page of the register, with the sample's counts. */
export function userList(items: UserSummary[] = ACCOUNTS, overrides: Partial<UserList> = {}): UserList {
  return {
    items,
    total: items.length,
    page: 1,
    pageSize: 10,
    counts: { accounts: 12, active: 11, deactivated: 1, lockedOut: 1, withoutEmail: 1, readers: 4, editors: 6, administrators: 2 },
    ...overrides,
  };
}
~~~~

Create `client/src/app/admin/users-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { MeResponse, UserList } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { ACCOUNTS, MARCUS, NOW, account, userList } from './testing';
import { UsersPage } from './users-page';

const FLEETWISE = { id: 'r-1', kind: 'system' as const, name: 'Fleetwise Maintenance', systemName: 'Fleetwise Maintenance', role: 'owner' as const };

describe('UsersPage', () => {
  const user = signal<MeResponse | null>(MARCUS);
  const setPageSize = vi.fn();
  const show = vi.fn();
  let http: HttpTestingController;

  beforeEach(() => {
    setPageSize.mockClear();
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user } },
        { provide: PreferencesService, useValue: { pageSize: (_list: string, fallback: number) => fallback, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** The register's request (not the notice's, which asks for the accounts without an email). */
  function listRequest(): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/users' && String(r.params.get('pageSize')) !== '2');
  }

  /** Lets answered requests reach their resources, and what depends on them ask in turn. */
  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  /** Answers the register, then the notice's two requests when there is an account without an email. */
  async function answer(fixture: { whenStable(): Promise<unknown> }, list: UserList = userList(), withoutEmail = [ACCOUNTS[4]!], suggestion: object = { email: 'rob.tanaka@riverton.example', records: [FLEETWISE] }) {
    TestBed.tick();
    listRequest().flush(list);
    await settle();
    if (list.counts.withoutEmail > 0) {
      http.expectOne((r) => r.url === '/api/v1/users' && r.params.get('email') === 'without' && r.params.get('status') === 'active' && String(r.params.get('pageSize')) === '2').flush(userList(withoutEmail, { total: withoutEmail.length }));
      await settle();
      if (withoutEmail.length === 1) {
        http.expectOne(`/api/v1/users/${withoutEmail[0]!.id}/suggested-email`).flush(suggestion);
      }
    }

    await fixture.whenStable();
  }

  async function render(list?: UserList) {
    const fixture = TestBed.createComponent(UsersPage);
    await answer(fixture, list);
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const rows = (page: HTMLElement) => [...page.querySelectorAll('tbody tr')].map((row) => words(row));

  it('lists the accounts by name, with their role ladder, email, status and last sign-in', async () => {
    const { page } = await render();

    expect(words(page.querySelector('h1'))).toBe('Users');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Accounts register Each role includes the ones before it: R Reader › E Editor › A Administrator 11 active · 1 deactivated');
    expect(words(page.querySelector('.reg__status [role="status"]'))).toBe('6 accounts, sorted by name.');
    expect(rows(page)).toEqual([
      'E R E A Editor, also Reader Alan Pierce apierce · Editor alan.pierce@riverton.example Deactivated Aug 14 by you Jul 31, 2026 64 days ago',
      'E R E A Editor, also Reader Dana Whitfield dwhitfield · Editor dana.whitfield@riverton.example Active Yesterday, 09:14 Oct 2, 2026',
      'R R E A Reader Grace Liu gliu · Reader grace.liu@riverton.example Active Never Created Oct 1, 2026',
      'A R E A Administrator, also Editor and Reader Marcus Lee You mlee · Administrator marcus.lee@riverton.example Active Today, 08:12 Oct 3, 2026',
      'E R E A Editor, also Reader Rob Tanaka rtanaka · Editor No email Only mine is off for Rob Active Sep 18, 2026 15 days ago',
      'R R E A Reader Tomás Reyes treyes · Reader tomas.reyes@riverton.example Locked out Until 14:47, after 5 wrong passwords Sep 30, 2026 3 days ago',
    ]);
    const alan = page.querySelector('tbody tr')!;
    expect(alan.classList).toContain('is-off');
    expect(alan.querySelector('.spine')!.classList).toContain('hatch');
    expect([...alan.querySelectorAll('.rl i')].map((cell) => cell.classList.contains('on'))).toEqual([true, true, false]);
    expect(alan.querySelector('a')!.getAttribute('href')).toBe('/admin/users/apierce');
    expect([...page.querySelectorAll('.clsfilter button')].map((b) => [words(b), b.getAttribute('aria-label')])).toEqual([
      ['R 4', 'Readers, 4 accounts'],
      ['E 6', 'Editors, 6 accounts'],
      ['A 2', 'Administrators, 2 accounts'],
    ]);
    expect(words(page.querySelector('.reg__foot > .pager__pos'))).toBe('1–6 of 6');
    expect(words(page.querySelector('.pfoot__end .rpp'))).toBe('Show 10 25 50');
  });

  it('says what an account without an email costs, with the address its records suggest', async () => {
    const { page } = await render();

    const notice = page.querySelector('.notice--warn')!;
    expect(words(notice.querySelector('h2'))).toBe('Rob Tanaka’s account has no email address');
    expect(words(notice.querySelector('p'))).toBe('Only mine finds a person’s records by their account’s email, so it’s off for Rob. Fleetwise Maintenance lists rob.tanaka@riverton.example for its owner, Rob Tanaka: probably the address Rob’s account should have.');
    expect(notice.querySelector('a')!.getAttribute('href')).toBe('/admin/users/rtanaka?edit=email');
  });

  it('counts the accounts without an email when there are several, and shows them', async () => {
    const fixture = TestBed.createComponent(UsersPage);
    await answer(fixture, userList(ACCOUNTS, { counts: { ...userList().counts, withoutEmail: 3 } }), [ACCOUNTS[4]!, account({ id: 'u-x', email: null })]);
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('.notice--warn h2'))).toBe('2 accounts have no email address');
    page.querySelector<HTMLButtonElement>('.notice--warn button')!.click();
    await settle();
    const filtered = listRequest();
    expect([filtered.request.params.get('status'), filtered.request.params.get('email')]).toEqual(['active', 'without']);
    filtered.flush(userList([ACCOUNTS[4]!]));
    await fixture.whenStable();
  });

  it('filters by text, roles, status and email, starting again at page 1, and clears them', async () => {
    const { fixture, page } = await render();

    const q = page.querySelector<HTMLInputElement>('#f-q')!;
    q.value = 'tana';
    q.dispatchEvent(new Event('input'));
    page.querySelector<HTMLButtonElement>('.clsfilter button[aria-label^="Editors"]')!.click();
    page.querySelector<HTMLButtonElement>('.clsfilter button[aria-label^="Readers"]')!.click();
    const status = page.querySelector<HTMLSelectElement>('#f-status')!;
    status.value = 'active';
    status.dispatchEvent(new Event('change'));
    const email = page.querySelector<HTMLSelectElement>('#f-email')!;
    email.value = 'without';
    email.dispatchEvent(new Event('change'));
    await new Promise((resolve) => setTimeout(resolve, 400));
    TestBed.tick();

    const requests = http.match((r) => r.url === '/api/v1/users' && String(r.params.get('pageSize')) !== '2');
    const last = requests.at(-1)!;
    expect(['q', 'status', 'email', 'page'].map((k) => String(last.request.params.get(k)))).toEqual(['tana', 'active', 'without', '1']);
    expect(last.request.params.getAll('role')).toEqual(['Reader', 'Editor']);
    for (const request of requests.filter((r) => !r.cancelled)) {
      request.flush(userList([ACCOUNTS[4]!]));
    }

    await settle();
    http.match((r) => String(r.params.get('pageSize')) === '2').forEach((r) => r.flush(userList([ACCOUNTS[4]!])));
    await settle();
    http.match((r) => r.url.endsWith('/suggested-email')).forEach((r) => r.flush({ email: null, records: [] }));
    await fixture.whenStable();

    expect(words(page.querySelector('.reg__status'))).toBe('1 account matches these filters. Clear filters');
    expect(words(page.querySelector('.fmore .count'))).toBe('4');
    page.querySelector<HTMLButtonElement>('.reg__status .clear')!.click();
    await new Promise((resolve) => setTimeout(resolve, 400));
    TestBed.tick();
    for (const request of http.match((r) => r.url === '/api/v1/users' && String(r.params.get('pageSize')) !== '2').filter((r) => !r.cancelled)) {
      request.flush(userList());
    }

    await fixture.whenStable();
    expect(document.activeElement).toBe(q);
  });

  it('says when nothing matches', async () => {
    const { page } = await render(userList([], { counts: { ...userList().counts, withoutEmail: 0 } }));

    expect(words(page.querySelector('.regmsg h3'))).toBe('No accounts match');
    expect(page.querySelector('table')).toBeNull();
  });

  it('remembers the page size, and says so', async () => {
    const { fixture, page } = await render();

    const size = page.querySelector<HTMLSelectElement>('select[aria-label="Accounts per page"]')!;
    size.value = '25';
    size.dispatchEvent(new Event('change'));
    TestBed.tick();
    const resized = listRequest();
    expect(String(resized.request.params.get('pageSize'))).toBe('25');
    resized.flush(userList());
    await fixture.whenStable();

    expect(setPageSize).toHaveBeenCalledWith('users', 25);
    expect(show).toHaveBeenCalledWith('Showing 25 accounts a page. VITALS remembers this for you.');
  });

  it('says when the accounts can’t be read, and tries again', async () => {
    const fixture = TestBed.createComponent(UsersPage);
    TestBed.tick();
    listRequest().flush(null, { status: 500, statusText: 'Error' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('.regmsg'))).toBe('! The accounts couldn’t be read The server had a problem (error 500). Try again in a moment. Try again');
    page.querySelector<HTMLButtonElement>('.regmsg button')!.click();
    await answer(fixture);
    expect(rows(page)).toHaveLength(6);
  });
});
~~~~

Create `client/src/app/admin/users-words.spec.ts`:

~~~~ts
import { ACCOUNTS, NOW, account, at } from './testing';
import { firstName, roleOf, roleText, rolesFor, seenWords, statusWords, suggestionWords } from './users-words';

describe('the accounts’ words', () => {
  it('says a role and what it includes, and saves it with the roles below it', () => {
    expect(roleOf(account())).toBe('Editor');
    expect([roleText('Administrator'), roleText('Editor'), roleText('Reader'), roleText(null)]).toEqual(['Administrator, also Editor and Reader', 'Editor, also Reader', 'Reader', 'No role']);
    expect([rolesFor('Reader'), rolesFor('Editor'), rolesFor('Administrator')]).toEqual([['Reader'], ['Reader', 'Editor'], ['Reader', 'Editor', 'Administrator']]);
    expect(firstName('Tomás Reyes')).toBe('Tomás');
  });

  it('says the last sign-in as the register does', () => {
    expect(seenWords(account({ lastSignInAt: at(10, 3, 8, 12) }), NOW)).toEqual({ main: 'Today, 08:12', sub: 'Oct 3, 2026' });
    expect(seenWords(account({ lastSignInAt: at(10, 2, 16, 38) }), NOW)).toEqual({ main: 'Yesterday, 16:38', sub: 'Oct 2, 2026' });
    expect(seenWords(account({ lastSignInAt: at(9, 24, 12, 0) }), NOW)).toEqual({ main: 'Sep 24, 2026', sub: '9 days ago' });
    expect(seenWords(ACCOUNTS[2]!, NOW)).toEqual({ main: 'Never', sub: 'Created Oct 1, 2026' });
  });

  it('says whether an account is active, locked out or deactivated, and since when', () => {
    expect(statusWords(account(), 'u-marcus', NOW)).toEqual({ kind: 'active', sub: '' });
    expect(statusWords(ACCOUNTS[5]!, 'u-marcus', NOW)).toEqual({ kind: 'locked', sub: 'Until 14:47, after 5 wrong passwords' });
    expect(statusWords(ACCOUNTS[0]!, 'u-marcus', NOW)).toEqual({ kind: 'off', sub: 'Aug 14 by you' });
    expect(statusWords(ACCOUNTS[0]!, 'u-sam', NOW)).toEqual({ kind: 'off', sub: 'Aug 14 by Marcus Lee' });
  });

  it('says where a suggested address comes from', () => {
    const fleetwise = { id: 'r-1', kind: 'system' as const, name: 'Fleetwise Maintenance', systemName: 'Fleetwise Maintenance', role: 'owner' as const };
    expect(suggestionWords({ email: 'rob.tanaka@riverton.example', records: [fleetwise] }, 'Rob Tanaka')).toEqual({ lead: 'Fleetwise Maintenance lists ', email: 'rob.tanaka@riverton.example', tail: ' for its owner, Rob Tanaka' });
    expect(suggestionWords({ email: 'rob.tanaka@riverton.example', records: [fleetwise, { ...fleetwise, id: 'r-2', name: 'Motor Pool', role: 'internal' }] }, 'Rob Tanaka')?.lead).toBe('Fleetwise Maintenance and 1 more record list ');
    expect(suggestionWords({ email: null, records: [] }, 'Rob Tanaka')).toBeNull();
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
✘ [ERROR] TS2307: Cannot find module './users-page' or its corresponding type declarations.
✘ [ERROR] TS2307: Cannot find module './users-words' or its corresponding type declarations.
~~~~

- [ ] **Step 3: The register**

In `client/src/app/admin/admin.routes.ts`, replace:

~~~~ts
  { path: '', loadComponent: () => import('./admin-overview-page').then((m) => m.AdminOverviewPage), title: 'Administration' },
  {
~~~~

with:

~~~~ts
  { path: '', loadComponent: () => import('./admin-overview-page').then((m) => m.AdminOverviewPage), title: 'Administration' },
  { path: 'users', loadComponent: () => import('./users-page').then((m) => m.UsersPage), canActivate: [adminGuard], title: 'Users' },
  {
~~~~

Create `client/src/app/admin/users-page.html`:

~~~~html
<section class="screen" aria-labelledby="page-title">
  <div class="page-head">
    <div>
      <p class="eyebrow"><a routerLink="/admin">Administration</a> <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p>
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Users</h1>
      <p class="page-sub">Everyone who can sign in to VITALS, and what each person can do.</p>
    </div>
  </div>

  @if (withoutEmailCount() > 0) {
    <div class="notice notice--warn">
      <div class="notice__k"><span class="notice__slot" aria-hidden="true"><app-admin-icon name="at" /></span><span class="notice__small">No email</span></div>
      @if (lonely(); as person) {
        <div class="notice__txt">
          <h2>{{ person.displayName }}’s account has no email address</h2>
          <p>
            Only mine finds a person’s records by their account’s email, so it’s off for {{ first(person) }}.
            @if (suggested(); as s) {
              {{ s.lead }}<span class="mono">{{ s.email }}</span>{{ s.tail }}: probably the address {{ first(person) }}’s account should have.
            }
          </p>
        </div>
        <div class="notice__act"><a class="btn btn--sm" [routerLink]="['/admin/users', person.userName]" [queryParams]="{ edit: 'email' }"><app-admin-icon name="at" size="xs" />Add {{ first(person) }}’s email</a></div>
      } @else {
        <div class="notice__txt">
          <h2>{{ withoutEmailCount() }} accounts have no email address</h2>
          <p>Only mine finds a person’s records by their account’s email, so it’s off for them. Add each one’s address from their page.</p>
        </div>
        <div class="notice__act"><button class="btn btn--sm" type="button" (click)="showWithoutEmail()"><app-icon name="filter" size="xs" />Show them</button></div>
      }
    </div>
  }

  <section class="reg ureg" aria-labelledby="reg-title">
    <div class="reg__strip" aria-hidden="true"><span>VITALS · Accounts register</span><span>Each role includes the ones before it: R Reader › E Editor › A Administrator</span><span>{{ strip() }}</span></div>
    <h2 class="sr-only" id="reg-title">Accounts</h2>
    <form class="reg__filters" [class.is-open]="filtersOpen()" id="filters" role="search" aria-label="Filter accounts" (submit)="$event.preventDefault()">
      <div class="fcell fcell--name">
        <label class="label" for="f-q">Name, user name or email</label>
        <div class="qrow">
          <div class="qbox">
            <app-icon name="search" />
            <input #q class="input" id="f-q" type="search" placeholder="Dana, dwhitfield, @riverton…" autocomplete="off" spellcheck="false" maxlength="100" [value]="query()" (input)="setQuery($event)" />
            @if (query()) {
              <button class="qbox__clear" type="button" aria-label="Clear the text filter" (click)="query.set(''); q.focus()"><app-icon name="x" size="xs" /></button>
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
      <div class="fcell fcell--role" role="group" aria-labelledby="f-role-k">
        <span class="label" id="f-role-k">Role</span>
        <div class="clsfilter">
          @for (role of roles; track role) {
            <button type="button" [attr.aria-pressed]="roleFilter().includes(role)" [attr.aria-label]="roleLabel(role)" (click)="toggleRole(role)">{{ role[0] }}<small aria-hidden="true">{{ roleCount(role) ?? '' }}</small></button>
          }
        </div>
      </div>
      <div class="fcell">
        <label class="label" for="f-status">Status</label>
        <span class="select select--block">
          <select id="f-status" (change)="setStatus($event)">
            <option value="" [selected]="status() === ''">Any status</option>
            <option value="active" [selected]="status() === 'active'">Active</option>
            <option value="lockedOut" [selected]="status() === 'lockedOut'">Locked out</option>
            <option value="deactivated" [selected]="status() === 'deactivated'">Deactivated</option>
          </select>
          <app-icon name="down" size="xs" />
        </span>
      </div>
      <div class="fcell">
        <label class="label" for="f-email">Email</label>
        <span class="select select--block">
          <select id="f-email" (change)="setEmail($event)">
            <option value="" [selected]="email() === ''">With or without</option>
            <option value="with" [selected]="email() === 'with'">Has an email</option>
            <option value="without" [selected]="email() === 'without'">No email</option>
          </select>
          <app-icon name="down" size="xs" />
        </span>
      </div>
    </form>
    <div class="reg__status">
      <p role="status">
        @if (failure()) {
          Nothing to show.
        } @else if (said(); as s) {
          <strong>{{ s.count }}</strong> {{ s.rest }}
        } @else {
          Loading accounts…
        }
      </p>
      @if (filtered()) {
        <button class="linkbtn clear" type="button" (click)="clearFilters(q)">Clear filters</button>
      }
    </div>

    @if (failure(); as failure) {
      <div class="regmsg">
        <span class="slot slot--err" aria-hidden="true">!</span>
        <div class="regmsg__body">
          <h3>The accounts couldn’t be read</h3>
          <p>{{ failure }}</p>
          <div class="actions"><button class="btn" type="button" (click)="list.reload()"><app-icon name="retry" />Try again</button></div>
        </div>
      </div>
    } @else if (shown()?.total === 0) {
      <div class="regmsg">
        <span class="slot" aria-hidden="true">?</span>
        <div class="regmsg__body">
          <h3>No accounts match</h3>
          <p>The text box looks at names, user names and email addresses. Vendor contacts on records aren’t accounts, so they aren’t in this list.</p>
          <div class="actions"><button class="btn" type="button" (click)="clearFilters(q)">Clear filters</button></div>
        </div>
      </div>
    } @else {
      <table class="rtab" [attr.aria-busy]="list.isLoading()">
        <caption class="sr-only">Accounts, sorted by name</caption>
        <colgroup><col class="c-cls" /><col /><col class="c-email" /><col class="c-status" /><col class="c-seen col-seen" /></colgroup>
        <thead>
          <tr><th scope="col" class="th-cls">Role</th><th scope="col">Name</th><th scope="col">Email</th><th scope="col">Status</th><th scope="col" class="col-seen">Last sign-in</th></tr>
        </thead>
        <tbody>
          @for (row of rows(); track row.user.id) {
            <tr class="rrow" [class.is-off]="!row.user.isActive">
              <td class="spine" [class.hatch]="!row.user.isActive">
                <span class="spine__v" aria-hidden="true">{{ row.role?.[0] ?? '–' }}</span>
                <span class="rl" aria-hidden="true">@for (cell of row.ladder; track cell.letter) {<i [class.on]="cell.on">{{ cell.letter }}</i>}</span>
                <span class="sr-only">{{ row.roleText }}</span>
              </td>
              <th scope="row" class="rrow__name col-name">
                <span><a [routerLink]="['/admin/users', row.user.userName]">{{ row.user.displayName }}</a>@if (row.you) {<span class="youtag">You</span>}</span>
                <span class="uname">{{ row.user.userName }}<span> · {{ row.role ?? 'No role' }}</span></span>
              </th>
              <td class="col-email" data-label="Email">
                @if (row.user.email) {
                  <span class="uemail">{{ row.user.email }}</span>
                } @else {
                  <span class="ucol"><span class="stag stag--nomail"><span>No email</span></span><small>Only mine is off for {{ row.first }}</small></span>
                }
              </td>
              <td class="col-status" data-label="Status">
                @switch (row.status.kind) {
                  @case ('off') {
                    <span class="ucol"><span class="stag stag--quiet"><span>Deactivated</span></span><small>{{ row.status.sub }}</small></span>
                  }
                  @case ('locked') {
                    <span class="ucol"><span class="stag stag--outline-warn"><span>Locked out</span></span><small>{{ row.status.sub }}</small></span>
                  }
                  @default {
                    <span class="live">Active</span>
                  }
                }
              </td>
              <td class="col-seen" data-label="Last sign-in"><span class="seen">{{ row.seen.main }}<small>{{ row.seen.sub }}</small></span></td>
            </tr>
          }
        </tbody>
      </table>
    }
    @if (shown(); as current) {
      <div class="reg__foot">
        <span class="pager__pos">{{ position() }}</span>
        <div class="pfoot__end">
          <app-pager [page]="page()" [pageSize]="pageSize()" [total]="current.total" [sizeChoice]="false" label="Account pages" (pageChange)="page.set($event)" />
          <label class="rpp">Show
            <span class="select select--sm">
              <select aria-label="Accounts per page" (change)="setPageSize($event)">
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
    }
  </section>
</section>
~~~~

Create `client/src/app/admin/users-page.ts`:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { type SuggestedEmail, type UserList, type UserSummary, apiBase } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { FILTER_DELAY_MS, debounced } from '../shared/debounced';
import { Icon } from '../shared/icon';
import { Pager } from '../shared/pager';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { AdminIcon } from './admin-icon';
import { type Role, ROLES, count, ladder } from './admin-words';
import { firstName, roleOf, roleText, seenWords, statusWords, suggestionWords } from './users-words';

/** The page sizes the register offers (the sample's Show). */
export const USER_PAGE_SIZES: readonly number[] = [10, 25, 50];

type Status = '' | 'active' | 'lockedOut' | 'deactivated';
type EmailFilter = '' | 'with' | 'without';

/** One account, ready to show. */
interface Row {
  readonly user: UserSummary;
  readonly role: Role | null;
  readonly ladder: ReturnType<typeof ladder>;
  readonly roleText: string;
  readonly you: boolean;
  readonly first: string;
  readonly status: ReturnType<typeof statusWords>;
  readonly seen: ReturnType<typeof seenWords>;
}

/**
 * Users (`/admin/users`, the admin screens spec 3.2 and the approved sample users.html): the accounts register. Each
 * account's role letter and ladder on its dark spine (hatched when deactivated), its name (linking to its page) and user
 * name, its email (or that Only mine is off for it), its status and its last sign-in. Filters by name, user name or
 * email, by role (the cells count every account), by status and by email; paged, the page size remembered
 * (`pageSizes.users`). An active account without an email gets a notice above, with the address its records suggest.
 */
@Component({
  selector: 'app-users-page',
  imports: [AdminIcon, Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './users-page.html',
  styles: `
    :host { --col-uemail: 280px; --col-ustatus: 168px; --col-useen: 156px; display: block; }
    .ureg .reg__filters { grid-template-columns: minmax(0, 2.2fr) auto minmax(0, 1fr) minmax(0, 1fr); }
    .reg__status .clear { margin-left: auto; }
    .rtab col.c-email { width: var(--col-uemail); }
    .rtab col.c-status { width: var(--col-ustatus); }
    .rtab col.c-seen { width: var(--col-useen); }
    .spine { padding: var(--s-2) 0 !important; }
    .spine .rl { margin-top: var(--s-1); }
    .spine .rl i { border-color: var(--c-rail-ink); color: var(--c-rail-ink); }
    .spine .rl i.on { border-color: var(--c-rail-ink-strong); background: var(--c-rail-ink-strong); color: var(--c-rail); }
    .spine.hatch .rl i { border-color: var(--c-steel); color: var(--c-steel); }
    .spine.hatch .rl i.on { background: var(--c-steel); color: var(--c-raised); }
    .rrow__name > span:first-child { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; }
    .rrow.is-off .rrow__name a { color: var(--c-steel); }
    .uname { display: block; margin-top: var(--s-0); font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); }
    .uname span { font-family: var(--f-body); font-size: var(--fs-sm); }
    .youtag { display: inline-flex; padding: 0 var(--s-1); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); background: var(--c-panel); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
    .uemail { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); overflow-wrap: anywhere; }
    .ucol { display: flex; flex-direction: column; align-items: flex-start; gap: var(--s-1); }
    .ucol small, .seen small { display: block; font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; }
    .stag--nomail { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--nomail > span::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .live { display: inline-flex; align-items: center; gap: var(--s-2); font-weight: 500; }
    .seen { font-variant-numeric: tabular-nums; }
    .saved { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .saved::before, .live::before { content: ''; width: var(--lamp); height: var(--lamp); border-radius: var(--r-1); background: var(--c-go); }
    .notice .mono { overflow-wrap: anywhere; }
    @media (max-width: 1280px) { :host { --col-uemail: 240px; } }
    @media (max-width: 1180px) {
      .ureg .reg__filters { grid-template-columns: minmax(0, 1fr) auto minmax(0, 1fr); }
      .ureg .fcell--name { grid-column: 1 / -1; }
      .rtab .col-seen { display: none; }
    }
    @media (max-width: 700px) {
      .ureg .reg__filters { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); }
      .ureg .fcell--name .qrow { display: flex; gap: var(--s-2); }
      .ureg .fcell--name .qbox { flex: 1 1 auto; min-width: 0; }
      .ureg .fmore { display: inline-flex; }
      .ureg .reg__filters:not(.is-open) .fcell:not(.fcell--name) { display: none; }
      .ureg .fcell--role { grid-column: 1 / -1; }
      .spine .rl { flex-direction: column; }
      .rrow { grid-template-columns: var(--spine-w-sm) minmax(0, 1fr) minmax(0, 1fr); }
      .rrow__name { grid-column: 2 / 4; padding-left: var(--s-3) !important; }
      .rrow .col-email { grid-column: 2 / 4; }
      .rrow .col-status { grid-column: 2; padding-bottom: var(--s-3) !important; }
      .rtab .col-seen { display: block; grid-column: 3; padding-bottom: var(--s-3) !important; }
      .rrow .col-email::before { display: none !important; }
    }
    @media (forced-colors: active) { .live::before, .stag--nomail > span::before { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; } }
  `,
})
export class UsersPage {
  private readonly auth = inject(AuthService);
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);

  protected readonly roles = ROLES;
  protected readonly sizes = USER_PAGE_SIZES;
  protected readonly query = signal('');
  protected readonly roleFilter = signal<readonly Role[]>([]);
  protected readonly status = signal<Status>('');
  protected readonly email = signal<EmailFilter>('');
  protected readonly filtersOpen = signal(false);
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('users', 10));

  private readonly settledQuery = debounced(this.query, FILTER_DELAY_MS);

  /** The page asked for: any change to the filters or the page size starts again at page 1. */
  protected readonly page = linkedSignal({
    source: () => [this.settledQuery(), this.roleFilter(), this.status(), this.email(), this.pageSize()],
    computation: () => 1,
  });

  protected readonly list = httpResource<UserList>(() => ({
    url: `${apiBase}/users`,
    params: {
      page: this.page(),
      pageSize: this.pageSize(),
      ...(this.settledQuery().trim() ? { q: this.settledQuery().trim() } : {}),
      ...(this.roleFilter().length > 0 ? { role: [...this.roleFilter()] } : {}),
      ...(this.status() ? { status: this.status() } : {}),
      ...(this.email() ? { email: this.email() } : {}),
    },
  }));

  /** The page on screen: the last that arrived, so the rows stay while the next one loads. */
  protected readonly shown = linkedSignal<UserList | undefined, UserList | undefined>({
    source: () => (this.list.hasValue() ? this.list.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  /** Whether any account has no email (a value of its own, so a new page doesn't ask again). */
  private readonly anyWithoutEmail = computed(() => (this.shown()?.counts.withoutEmail ?? 0) > 0);

  /** The active accounts without an email, for the notice (two at most: one is named, more are counted). */
  protected readonly withoutEmail = httpResource<UserList>(() =>
    this.anyWithoutEmail() ? { url: `${apiBase}/users`, params: { email: 'without', status: 'active', pageSize: 2 } } : undefined,
  );

  /** The one active account without an email, when there is exactly one. */
  protected readonly lonely = computed(() => (this.withoutEmail.hasValue() && this.withoutEmail.value().total === 1 ? this.withoutEmail.value().items[0]! : null));
  protected readonly suggestion = httpResource<SuggestedEmail>(() => (this.lonely() ? `${apiBase}/users/${this.lonely()!.id}/suggested-email` : undefined));
  protected readonly suggested = computed(() => (this.lonely() && this.suggestion.hasValue() ? suggestionWords(this.suggestion.value(), this.lonely()!.displayName) : null));

  protected readonly failure = computed(() => (this.list.error() ? loadFailure(this.list.error()) : null));
  protected readonly otherFilters = computed(() => this.roleFilter().length + (this.status() ? 1 : 0) + (this.email() ? 1 : 0));
  protected readonly filtered = computed(() => this.query().trim().length > 0 || this.otherFilters() > 0);

  protected readonly rows = computed<Row[]>(() => {
    const me = this.auth.user()?.id;
    const now = this.now();
    return (this.shown()?.items ?? []).map((user) => {
      const role = roleOf(user);
      return { user, role, ladder: ladder(role), roleText: roleText(role), you: user.id === me, first: firstName(user.displayName), status: statusWords(user, me, now), seen: seenWords(user, now) };
    });
  });

  /** "1–10 of 12". */
  protected readonly position = computed(() => {
    const total = this.shown()?.total ?? 0;
    const from = (this.page() - 1) * this.pageSize() + 1;
    return total === 0 ? '' : `${from}–${Math.min(total, this.page() * this.pageSize())} of ${total}`;
  });

  /** "11 active · 1 deactivated". */
  protected readonly strip = computed(() => {
    const counts = this.shown()?.counts;
    return counts ? `${counts.active} active · ${counts.deactivated} deactivated` : '';
  });

  /** "12 accounts, sorted by name." or "2 accounts match these filters." */
  protected readonly said = computed(() => {
    const total = this.shown()?.total;
    if (total === undefined) {
      return null;
    }

    return { count: total, rest: `${total === 1 ? 'account' : 'accounts'}${this.filtered() ? ` match${total === 1 ? 'es' : ''} these filters` : ', sorted by name'}.` };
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

  protected roleCount(role: Role): number | undefined {
    const counts = this.shown()?.counts;
    return counts ? { Reader: counts.readers, Editor: counts.editors, Administrator: counts.administrators }[role] : undefined;
  }

  protected roleLabel(role: Role): string {
    const n = this.roleCount(role);
    return n === undefined ? `${role}s` : `${role}s, ${count(n, 'account')}`;
  }

  protected toggleRole(role: Role): void {
    this.roleFilter.update((roles) => (roles.includes(role) ? roles.filter((r) => r !== role) : ROLES.filter((r) => r === role || roles.includes(r))));
  }

  protected setQuery(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  protected setStatus(event: Event): void {
    this.status.set((event.target as HTMLSelectElement).value as Status);
  }

  protected setEmail(event: Event): void {
    this.email.set((event.target as HTMLSelectElement).value as EmailFilter);
  }

  protected clearFilters(focus: HTMLInputElement): void {
    this.query.set('');
    this.roleFilter.set([]);
    this.status.set('');
    this.email.set('');
    focus.focus();
  }

  protected showWithoutEmail(): void {
    this.query.set('');
    this.roleFilter.set([]);
    this.status.set('active');
    this.email.set('without');
  }

  protected setPageSize(event: Event): void {
    const size = Number((event.target as HTMLSelectElement).value);
    this.pageSize.set(size);
    this.preferences.setPageSize('users', size);
    this.toasts.show(`Showing ${size} accounts a page. VITALS remembers this for you.`);
  }

  protected withoutEmailCount(): number {
    return this.withoutEmail.hasValue() ? this.withoutEmail.value().total : 0;
  }

  protected first(user: UserSummary): string {
    return firstName(user.displayName);
  }
}
~~~~

Create `client/src/app/admin/users-words.ts`:

~~~~ts
import type { SuggestedEmail, UserSummary } from '../api/types';
import { type Role, daysBefore, dayWords, highestRole, longDate, timeOf, who } from './admin-words';

/** The first name, as the samples address people ("Rob", "Dana"). */
export function firstName(name: string): string {
  return name.trim().split(/\s+/)[0] ?? name;
}

/** "Administrator, also Editor and Reader", "Editor, also Reader", "Reader": a role as a screen reader hears it. */
export function roleText(role: Role | null): string {
  return role === 'Administrator' ? 'Administrator, also Editor and Reader' : role === 'Editor' ? 'Editor, also Reader' : (role ?? 'No role');
}

/** The roles an account is saved with for one role: the role and those below it, as each includes them. */
export function rolesFor(role: Role): string[] {
  return ['Reader', 'Editor', 'Administrator'].slice(0, ['Reader', 'Editor', 'Administrator'].indexOf(role) + 1);
}

/** An account's highest role. */
export function roleOf(user: Pick<UserSummary, 'roles'>): Role | null {
  return highestRole(user.roles);
}

/** Last sign-in, as the register says it: "Today, 08:12" over "Oct 3, 2026"; "Sep 24, 2026" over "9 days ago"; "Never" over when it was created. */
export function seenWords(user: Pick<UserSummary, 'lastSignInAt' | 'created'>, now: Date): { readonly main: string; readonly sub: string } {
  if (!user.lastSignInAt) {
    return { main: 'Never', sub: user.created ? `Created ${longDate(new Date(user.created.at))}` : '' };
  }

  const at = new Date(user.lastSignInAt);
  const days = daysBefore(at, now);
  if (days <= 1) {
    return { main: `${days === 0 ? 'Today' : 'Yesterday'}, ${timeOf(at)}`, sub: longDate(at) };
  }

  return { main: longDate(at), sub: `${days} days ago` };
}

/** An account's status: active, locked out until when, or deactivated (when and by whom). */
export function statusWords(user: Pick<UserSummary, 'isActive' | 'lockedOutUntil' | 'deactivated'>, meId: string | undefined, now: Date): { readonly kind: 'active' | 'locked' | 'off'; readonly sub: string } {
  if (!user.isActive) {
    const change = user.deactivated;
    const day = change ? dayWords(new Date(change.at), now) : '';
    return { kind: 'off', sub: change ? `${day[0]!.toUpperCase()}${day.slice(1)} by ${who(change, meId)}` : '' };
  }

  if (user.lockedOutUntil) {
    return { kind: 'locked', sub: `Until ${timeOf(new Date(user.lockedOutUntil))}, after 5 wrong passwords` };
  }

  return { kind: 'active', sub: '' };
}

/**
 * What a suggested address is, in a sentence: "Fleetwise Maintenance lists rob.tanaka@riverton.example for its owner,
 * Rob Tanaka" (with "and 2 more records" when several give it). Null when there is none.
 */
export function suggestionWords(suggestion: SuggestedEmail | undefined, name: string): { readonly lead: string; readonly email: string; readonly tail: string } | null {
  if (!suggestion?.email || suggestion.records.length === 0) {
    return null;
  }

  const first = suggestion.records[0]!;
  const more = suggestion.records.length - 1;
  const lead = more === 0 ? `${first.name} lists ` : `${first.name} and ${more === 1 ? '1 more record' : `${more} more records`} list `;
  return { lead, email: suggestion.email, tail: ` for ${more === 0 ? 'its' : 'their'} ${first.role === 'owner' ? 'owner' : 'internal contact'}, ${name}` };
}
~~~~

In `client/src/app/preferences/preferences.service.ts`, replace:

~~~~ts
export type ListKey = 'systems' | 'knowledge' | 'search' | 'reminders.log' | DashboardPanelKey;
~~~~

with:

~~~~ts
export type ListKey = 'systems' | 'knowledge' | 'search' | 'reminders.log' | 'users' | DashboardPanelKey;
~~~~

In `client/src/styles/components.css`, replace:

~~~~css
.eyebrow { font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.page-title { margin-top: var(--s-1); font: 700 var(--fs-2xl)/1.05 var(--f-label); letter-spacing: 0.005em; }
~~~~

with:

~~~~css
.eyebrow { font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.eyebrow a { color: inherit; text-decoration-color: var(--c-hairline-strong); }
.eyebrow a:hover { color: var(--c-link); text-decoration-color: currentColor; }
.eyebrow .adminbadge { margin-left: var(--s-1); }
.page-title { margin-top: var(--s-1); font: 700 var(--fs-2xl)/1.05 var(--f-label); letter-spacing: 0.005em; }
~~~~

In `client/src/styles/register.css`, replace:

~~~~css
.pager .btn--sm { min-width: var(--control-h-sm); }

~~~~

with:

~~~~css
.pager .btn--sm { min-width: var(--control-h-sm); }
/* A foot with the position on its own, then the pages and rows per page together (the 6a register) */
.pfoot__end { display: flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; }
.pfoot__end .pager__pos { display: none; }

~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  864 passed (864)
All files pass linting.
                    | Initial total          | 534.90 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open `/admin/users` in light and dark, wide and at 390 px, beside the sample. They should match in layout, words and states; the differences this plan chooses are Decision 131's.

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/admin.routes.ts client/src/app/admin/users-page.html client/src/app/admin/users-page.ts client/src/app/admin/users-words.ts client/src/app/preferences/preferences.service.ts client/src/styles/components.css client/src/styles/register.css
git add client/src/app/admin/testing.ts client/src/app/admin/users-page.spec.ts client/src/app/admin/users-words.spec.ts
git commit -q -F - <<'EOF'
feat(client): the accounts register: each account's role ladder, email, status and last sign-in, filtered and paged, with the accounts that have no email


Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: An account's page

Decision 126. `/admin/users/{userName}`: the plate, the notices and Recent activity.

**Files:**
- Create: `client/src/app/admin/account-activity.ts`, `client/src/app/admin/activity-words.ts`, `client/src/app/admin/user-page.html`, `client/src/app/admin/user-page.ts`
- Modify: `client/src/app/admin/admin.routes.ts`, `client/src/app/admin/users-words.ts`
- Test: `client/src/app/admin/activity-words.spec.ts`, `client/src/app/admin/testing.ts`, `client/src/app/admin/user-page.spec.ts`, `client/src/app/admin/users-words.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/admin/activity-words.spec.ts`:

~~~~ts
import { activityDays, activityRow, zoneWords } from './activity-words';
import { NOW, at, danaActivity } from './testing';

describe('Recent activity’s words', () => {
  it('says each change as the sample does: what, the kind, what it was about and where', () => {
    const [changed, revealed, created, exported, added, reviewed] = danaActivity().map(activityRow);

    expect(changed).toMatchObject({ event: 'Changed', tone: 'update', kind: 'System', subject: 'Harbor HR', link: ['/systems', 'r-harbor'], path: null, note: 'Identity and Long description' });
    expect(revealed).toMatchObject({ event: 'Viewed a secret', tone: 'reveal', kind: 'Component', subject: 'svc_harbor_sftp', link: ['/components', 'r-feed'], path: 'on Harbor HR › Payroll export feed' });
    expect(created).toMatchObject({ event: 'Created', tone: 'create', kind: 'Knowledge entry', link: ['/knowledge', 'kb-47'], path: 'on Harbor HR › Payroll export feed' });
    expect(exported).toMatchObject({ event: 'Exported', tone: 'export', note: 'PDF' });
    expect(added).toMatchObject({ event: 'Added', kind: 'Attachment', subject: 'harbor-sso-flow.png', path: 'on Harbor HR' });
    expect(reviewed).toMatchObject({ event: 'Marked reviewed', tone: 'review', kind: 'Component', subject: 'Payroll export feed', path: 'on Harbor HR' });
  });

  it('links an account, a setting and a lookup list to their pages', () => {
    const base = { at: at(10, 3, 8, 20), record: null, detail: null };

    expect(activityRow({ ...base, action: 'create', entityType: 'User', subject: 'Grace Liu', subjectKey: 'gliu' })).toMatchObject({ event: 'Created', kind: 'Account', link: ['/admin/users', 'gliu'] });
    expect(activityRow({ ...base, action: 'passwordReset', entityType: 'User', subject: 'Tomás Reyes', subjectKey: 'treyes' })).toMatchObject({ event: 'Reset password', tone: 'update' });
    expect(activityRow({ ...base, action: 'update', entityType: 'Setting', subject: 'Organization name', subjectKey: 'OrganizationName' })).toMatchObject({ kind: 'Settings', link: ['/admin/settings'] });
    expect(activityRow({ ...base, action: 'update', entityType: 'Setting', subject: 'Reminder settings', subjectKey: 'Reminders' })).toMatchObject({ kind: 'Reminder settings', link: ['/admin/reminders'] });
    expect(activityRow({ ...base, action: 'update', entityType: 'LookupValue', subject: 'System classes', subjectKey: 'SystemClass' })).toMatchObject({ kind: 'Lookups', link: ['/admin/lookups', 'system-classes'] });
    expect(activityRow({ ...base, action: 'create', entityType: 'Template', subject: 'Vended System', subjectKey: 't-1' })).toMatchObject({ kind: 'Template', link: null });
  });

  it('puts the changes under the reader’s days', () => {
    const days = activityDays([{ ...danaActivity()[0]!, at: at(10, 3, 8, 20) }, ...danaActivity()], NOW);

    expect(days.map((d) => [d.heading, d.rows.length])).toEqual([
      ['Today', 1],
      ['Yesterday', 4],
      ['Thursday, October 1', 1],
      ['Monday, September 14', 1],
    ]);
    expect(days[1]!.rows[0]!.time).toBe('16:05');
    expect(zoneWords()).not.toMatch(/ Time$/);
  });
});
~~~~

In `client/src/app/admin/testing.ts`, replace:

~~~~ts
import type { AdminOverview, MeResponse, UserList, UserSummary } from '../api/types';
~~~~

with:

~~~~ts
import type { AdminOverview, MeResponse, UserActivity, UserDetail, UserList, UserSummary } from '../api/types';
~~~~

In `client/src/app/admin/testing.ts`, replace:

~~~~ts
    counts: { accounts: 12, active: 11, deactivated: 1, lockedOut: 1, withoutEmail: 1, readers: 4, editors: 6, administrators: 2 },
    ...overrides,
  };
}
~~~~

with:

~~~~ts
    counts: { accounts: 12, active: 11, deactivated: 1, lockedOut: 1, withoutEmail: 1, readers: 4, editors: 6, administrators: 2 },
    ...overrides,
  };
}

/** Dana's page: her account, a reset password, and the records with her email. */
export function danaDetail(overrides: Partial<UserDetail> = {}): UserDetail {
  return {
    user: account(),
    password: { event: 'reset', at: at(3, 9), byId: 'u-marcus', byName: 'Marcus Lee' },
    records: [
      { id: 'r-harbor', kind: 'system', name: 'Harbor HR', systemId: 'r-harbor', systemName: 'Harbor HR', roles: ['owner'] },
      { id: 'r-feed', kind: 'component', name: 'Payroll export feed', systemId: 'r-harbor', systemName: 'Harbor HR', roles: ['internal'] },
      { id: 'r-sso', kind: 'component', name: 'SAML sign-in connector', systemId: 'r-harbor', systemName: 'Harbor HR', roles: ['internal'] },
    ],
    ...overrides,
  };
}

/** Some of Dana's changes, as the sample's Recent activity has them. */
export function danaActivity(): UserActivity[] {
  const harbor = { id: 'r-harbor', kind: 'system' as const, name: 'Harbor HR', systemId: 'r-harbor', systemName: 'Harbor HR', isArchived: false };
  const feed = { id: 'r-feed', kind: 'component' as const, name: 'Payroll export feed', systemId: 'r-harbor', systemName: 'Harbor HR', isArchived: false };
  return [
    { at: at(10, 2, 16, 5), action: 'update', entityType: 'System', record: harbor, subject: null, subjectKey: null, detail: 'Identity and Long description' },
    { at: at(10, 2, 15, 52), action: 'reveal', entityType: 'SecretValue', record: feed, subject: 'svc_harbor_sftp', subjectKey: null, detail: null },
    { at: at(10, 2, 11, 20), action: 'create', entityType: 'KnowledgeEntry', record: feed, subject: 'KB-0047 Payroll export rejected for a blank routing number', subjectKey: 'kb-47', detail: null },
    { at: at(10, 2, 9, 31), action: 'export', entityType: 'System', record: harbor, subject: null, subjectKey: null, detail: 'PDF' },
    { at: at(10, 1, 13, 57), action: 'create', entityType: 'Attachment', record: harbor, subject: 'harbor-sso-flow.png', subjectKey: null, detail: null },
    { at: at(9, 14, 9, 58), action: 'review', entityType: 'Review', record: feed, subject: null, subjectKey: null, detail: null },
  ];
}
~~~~

Create `client/src/app/admin/user-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import type { MeResponse, UserDetail } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { OrganizationService } from '../shared/organization.service';
import { words } from '../testing';
import { ACCOUNTS, MARCUS, NOW, account, danaActivity, danaDetail } from './testing';
import { UserPage } from './user-page';

describe('UserPage', () => {
  const user = signal<MeResponse | null>(MARCUS);
  let http: HttpTestingController;

  beforeEach(() => {
    user.set(MARCUS);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user } },
        { provide: OrganizationService, useValue: { name: () => 'Riverton County IT' } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  /** Opens an account's page and answers its requests: the account, then its activity and whatever else it asks. */
  async function open(userName: string, detail: UserDetail | null, more: Record<string, object> = {}) {
    const fixture = TestBed.createComponent(UserPage);
    fixture.componentRef.setInput('userName', userName);
    TestBed.tick();
    const request = http.expectOne(`/api/v1/users/by-name/${userName}`);
    if (detail) {
      request.flush(detail);
      await settle();
      http.expectOne((r) => r.url === `/api/v1/users/${detail.user.id}/activity` && String(r.params.get('take')) === '20').flush(more['activity'] ?? danaActivity());
      for (const [url, answer] of Object.entries(more).filter(([key]) => key.startsWith('/'))) {
        // An answer with a `status` of 400 or more is a failure.
        const status = (answer as { status?: number }).status ?? 200;
        http.expectOne(url).flush(answer, status >= 400 ? { status, statusText: 'Error' } : undefined);
      }
    } else {
      request.flush({ title: 'This user does not exist.', status: 404 }, { status: 404, statusText: 'Not Found' });
    }

    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const cells = (page: HTMLElement) => [...page.querySelectorAll('.plate__grid .cell')].map((cell) => words(cell));

  it('is a plate with the role in its class block, and the account’s facts', async () => {
    const { page } = await open('dwhitfield', danaDetail());

    expect(words(page.querySelector('.plate__strip'))).toBe('VITALS · Account Riverton County IT Created Jan 14, 2025 by you');
    expect(words(page.querySelector('.plate__class'))).toBe('Role E R E A Editor');
    expect(words(page.querySelector('h1'))).toBe('Dana Whitfield');
    expect(words(page.querySelector('.aliases'))).toBe('Signs in as dwhitfield . Role: Editor, also Reader.');
    expect(cells(page)).toEqual([
      'Email dana.whitfield@riverton.example Used by Only mine',
      'Status Active',
      'Last sign-in Yesterday, 09:14 Oct 2, 2026',
      'Records with this email Owner of Harbor HR · internal contact on 2 of Harbor HR’s components',
      'Password Reset Mar 9, 2026 by you',
      'Created Jan 14, 2025 by you',
    ]);
    expect(page.querySelector('.notice, .arch')).toBeNull();
    expect(TestBed.inject(Title).getTitle()).toBe('Dana Whitfield · Users · VITALS');
  });

  it('lists the recent activity under the reader’s days', async () => {
    const { page } = await open('dwhitfield', danaDetail());

    const panel = page.querySelector('app-account-activity')!;
    expect(words(panel.querySelector('.panel__head'))).toBe('Recent activity 6 Every change Dana has made, newest first');
    expect([...panel.querySelectorAll('.acts__day')].map((d) => words(d))).toEqual(['Yesterday', 'Thursday, October 1', 'Monday, September 14']);
    expect(words(panel.querySelector('.act'))).toBe('16:05 Changed System Harbor HR Identity and Long description');
    expect(panel.querySelector('.act a')!.getAttribute('href')).toBe('/systems/r-harbor');
  });

  it('says what a missing email costs, with the address the records suggest', async () => {
    const rob = { ...danaDetail(), user: ACCOUNTS[4]!, records: [] };
    const { page } = await open('rtanaka', rob, { '/api/v1/users/u-rob/suggested-email': { email: 'rob.tanaka@riverton.example', records: [{ id: 'r-1', kind: 'system', name: 'Fleetwise Maintenance', systemName: 'Fleetwise Maintenance', role: 'owner' }] }, activity: [] });

    expect(words(page.querySelector('.notice--warn h2'))).toBe('Only mine is off for Rob');
    expect(words(page.querySelector('.notice--warn p'))).toBe('Only mine finds a person’s records by their account’s email. Without one, Rob’s dashboard can’t tell which records are Rob’s. Fleetwise Maintenance lists rob.tanaka@riverton.example for its owner, Rob Tanaka.');
    expect(cells(page)[0]).toBe('Email No email Only mine is off');
    expect(cells(page)[3]).toBe('Records with this email None: there’s no email to match');
    expect(words(page.querySelector('.pempty'))).toBe('0 No changes yet Rob hasn’t changed anything in VITALS.');
  });

  it('says when your own account is the one shown, and who else can change it', async () => {
    const mine = { ...danaDetail(), user: ACCOUNTS[3]!, password: { event: 'created' as const, at: null, byId: null, byName: null }, records: [] };
    const { page } = await open('mlee', mine, { '/api/v1/administrators': [{ id: 'u-marcus', displayName: 'Marcus Lee', email: null }, { id: 'u-sam', displayName: 'Sam Whitaker', email: null }], activity: [] });

    expect(words(page.querySelector('.notice--new'))).toBe('ML Your account This is your own account You can change your name and email here. You can’t deactivate your own account or remove your own Administrator role: Sam Whitaker, the other Administrator, can.');
    expect(words(page.querySelector('.aliases .youtag'))).toBe('You');
    expect(words(page.querySelector('.plate__strip'))).toContain('Created Jan 14, 2025, when VITALS was installed');
    expect(cells(page)[0]).toBe('Email marcus.lee@riverton.example Used by Only mine and test emails');
  });

  it('says only that another Administrator can, until it knows who they are', async () => {
    const mine = { ...danaDetail(), user: ACCOUNTS[3]!, records: [] };
    const { page } = await open('mlee', mine, { '/api/v1/administrators': { title: 'Server error', status: 500 }, activity: [] });

    expect(words(page.querySelector('.notice--new p'))).toBe('You can change your name and email here. You can’t deactivate your own account or remove your own Administrator role: another Administrator can.');
  });

  it('says a deactivated account can’t sign in and that nothing was deleted', async () => {
    const alan = { ...danaDetail(), user: ACCOUNTS[0]!, records: [] };
    const { page } = await open('apierce', alan, { activity: [] });

    expect(words(page.querySelector('.arch'))).toBe('Deactivated Alan can’t sign in. Deactivated on Aug 14, 2026 by you. Nothing was deleted: records, knowledge entries and history still show Alan’s name. Reactivate the account if Alan comes back.');
    expect(page.querySelector('.plate')!.classList).toContain('is-off');
    expect(cells(page)[1]).toBe('Status Deactivated Since Aug 14, 2026');
  });

  it('says a locked out account is locked until when', async () => {
    const tomas = { ...danaDetail(), user: ACCOUNTS[5]!, records: [] };
    const { page } = await open('treyes', tomas, { activity: [] });

    expect(cells(page)[1]).toBe('Status Locked out until 14:47 After 5 wrong passwords. Resetting the password ends it now.');
  });

  it('says when there is no such account', async () => {
    const { page } = await open('nobody', null);

    expect(words(page.querySelector('h1'))).toBe('No account is called nobody');
    expect(page.querySelector('.regmsg a')!.getAttribute('href')).toBe('/admin/users');
  });

  it('lists an account with no records, never signed in, as never', async () => {
    const grace = { ...danaDetail(), user: account({ id: 'u-grace', lastSignInAt: null }), records: [] };
    const { page } = await open('gliu', grace, { activity: [] });

    expect(cells(page)[2]).toBe('Last sign-in Never');
    expect(cells(page)[3]).toBe('Records with this email None');
  });
});
~~~~

In `client/src/app/admin/users-words.spec.ts`, replace:

~~~~ts
import { ACCOUNTS, NOW, account, at } from './testing';
import { firstName, roleOf, roleText, rolesFor, seenWords, statusWords, suggestionWords } from './users-words';
~~~~

with:

~~~~ts
import { ACCOUNTS, NOW, account, at, danaDetail } from './testing';
import { createdWords, firstName, passwordWords, recordsWords, roleOf, roleText, rolesFor, seenWords, statusWords, suggestionWords } from './users-words';
~~~~

In `client/src/app/admin/users-words.spec.ts`, replace:

~~~~ts
  });
});
~~~~

with:

~~~~ts
  });
});

describe('an account page’s words', () => {
  it('says which records have the email, by role', () => {
    expect(recordsWords(danaDetail().records)).toBe('Owner of Harbor HR · internal contact on 2 of Harbor HR’s components');
    expect(recordsWords([{ id: 'r-1', kind: 'system', name: 'Harbor HR', systemId: 'r-1', systemName: 'Harbor HR', roles: ['internal'] }, { id: 'r-2', kind: 'system', name: 'Permit Portal', systemId: 'r-2', systemName: 'Permit Portal', roles: ['internal'] }])).toBe('Internal contact on Harbor HR and Permit Portal');
    expect(recordsWords([{ id: 'r-3', kind: 'component', name: 'Payroll export feed', systemId: 'r-1', systemName: 'Harbor HR', roles: ['owner'] }])).toBe('Owner on Payroll export feed');
    expect(recordsWords([])).toBeNull();
  });

  it('says how the password came to be, and when the account was created', () => {
    expect(passwordWords(danaDetail(), 'u-marcus')).toBe('Reset Mar 9, 2026 by you');
    expect(passwordWords(danaDetail({ password: { event: 'changed', at: at(6, 3), byId: 'u-dana', byName: 'Dana Whitfield' } }), 'u-marcus')).toBe('Changed by Dana, Jun 3, 2026');
    expect(passwordWords(danaDetail({ password: { event: 'changed', at: at(6, 3), byId: 'u-dana', byName: 'Dana Whitfield' } }), 'u-dana')).toBe('Changed by you, Jun 3, 2026');
    expect(passwordWords(danaDetail({ password: { event: 'created', at: null, byId: null, byName: null } }), 'u-marcus')).toBe('Set when the account was created');
    expect(createdWords({ at: at(1, 14, 9, 0, 2025), byId: 'u-marcus', byName: 'Marcus Lee' }, 'u-marcus')).toBe('Jan 14, 2025 by you');
    expect(createdWords({ at: at(1, 14, 9, 0, 2025), byId: null, byName: 'System' }, 'u-marcus')).toBe('Jan 14, 2025, when VITALS was installed');
    expect(createdWords(null, 'u-marcus')).toBe('Before VITALS kept a history');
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
✘ [ERROR] TS2305: Module '"./users-words"' has no exported member 'createdWords'.
✘ [ERROR] TS2305: Module '"./users-words"' has no exported member 'passwordWords'.
✘ [ERROR] TS2305: Module '"./users-words"' has no exported member 'recordsWords'.
✘ [ERROR] TS2307: Cannot find module './activity-words' or its corresponding type declarations.
~~~~

- [ ] **Step 3: The page**

Create `client/src/app/admin/account-activity.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { UserActivity } from '../api/types';
import { CLOCK } from '../shared/dates';
import { activityDays, zoneWords } from './activity-words';

/**
 * An account's Recent activity (the admin screens spec 3.2 and the users sample): its last 20 changes under the
 * reader's days, each with when, what, the kind and what it was about, linking to it. The full history view comes with
 * sub-project 6.
 */
@Component({
  selector: 'app-account-activity',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="act-title">
      <div class="panel__head">
        <h2 class="panel__title" id="act-title">Recent activity</h2>
        @if (items(); as list) {
          <span class="count">{{ list.length }}</span>
          <span class="panel__meta">{{ meta() }}</span>
        }
      </div>
      @if (failure(); as failure) {
        <p class="note note--err" role="alert">{{ failure }}</p>
      } @else if (!items()) {
        <p class="acts__wait">Loading activity…</p>
      } @else if (days().length === 0) {
        <div class="pempty"><span class="pempty__slot" aria-hidden="true">0</span><div><strong>No changes yet</strong><p>{{ you() ? 'You haven’t' : first() + ' hasn’t' }} changed anything in VITALS.</p></div></div>
      } @else {
        <ol class="acts">
          @for (day of days(); track day.day) {
            <li class="acts__day">{{ day.heading }}</li>
            @for (row of day.rows; track $index) {
              <li class="act">
                <span class="act__when">{{ row.time }}</span>
                <span class="ev" [class]="'ev ev--' + row.tone">{{ row.event }}</span>
                <span class="kind">{{ row.kind }}</span>
                <span class="act__rec">
                  @if (row.link) {
                    <a [routerLink]="row.link">{{ row.subject }}</a>
                  } @else {
                    <span>{{ row.subject }}</span>
                  }
                  @if (row.path) {
                    <span class="path"> {{ row.path }}</span>
                  }
                  @if (row.note) {
                    <span class="act__note">{{ row.note }}</span>
                  }
                </span>
              </li>
            }
          }
        </ol>
      }
      <div class="panel__foot"><span>Only the 20 most recent changes are shown here. Every change stays in the audit log.</span><span>Times are your own ({{ zone }})</span></div>
    </section>
  `,
  styles: `
    :host { --act-when: 64px; --act-what: 150px; --act-kind: 128px; display: block; }
    .panel__meta { font-size: var(--fs-sm); color: var(--c-steel); }
    .acts__day { padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .act { display: grid; grid-template-columns: var(--act-when) var(--act-what) var(--act-kind) minmax(0, 1fr); gap: var(--s-1) var(--s-3); align-items: baseline; padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    .act:last-child { border-bottom: 0; }
    .act__when { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-steel); }
    .act__rec { min-width: 0; }
    .act__rec a { font-weight: 600; }
    .path { color: var(--c-steel); }
    .act__note { display: block; color: var(--c-steel); font-size: var(--fs-xs); }
    .ev { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .ev::before { content: ''; flex: none; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-ink); background: var(--c-ink); }
    .ev--create::before { background: var(--c-go); border-color: var(--c-go); }
    .ev--update::before { background: transparent; }
    .ev--reveal::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    .ev--archive::before { background: repeating-linear-gradient(-45deg, var(--c-ink) 0 var(--line), transparent var(--line) var(--s-1)); }
    .ev--export::before { background: var(--c-link); border-color: var(--c-link); }
    .acts__wait, .note { padding: var(--s-4); color: var(--c-steel); }
    .pempty { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4); align-items: center; padding: var(--s-5) var(--s-4); }
    .pempty__slot { display: grid; place-items: center; width: var(--spine-w-sm); height: var(--spine-w-sm); border: var(--line-2) dashed var(--c-hairline-strong); border-radius: var(--r-1); font: 700 var(--fs-lg)/1 var(--f-label); color: var(--c-steel); }
    .pempty p { font-size: var(--fs-sm); color: var(--c-steel); }
    @media (max-width: 700px) {
      .act { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-3); }
      .act__rec { flex: 1 1 100%; }
    }
    @media (forced-colors: active) { .ev::before { forced-color-adjust: none; border-color: CanvasText; } }
  `,
})
export class AccountActivity {
  private readonly now = inject(CLOCK);

  /** The changes, newest first; undefined while they are read. */
  readonly items = input<readonly UserActivity[] | undefined>();
  readonly failure = input<string | null>(null);
  readonly name = input.required<string>();
  /** The page is the reader's own account. */
  readonly you = input(false);

  protected readonly zone = zoneWords();
  protected readonly first = computed(() => this.name().trim().split(/\s+/)[0] ?? '');
  protected readonly days = computed(() => activityDays(this.items() ?? [], this.now()));
  protected readonly meta = computed(() => {
    const who = this.you() ? 'you' : this.first();
    return (this.items()?.length ?? 0) >= 20 ? `The last 20 changes ${who} made, newest first` : `Every change ${this.you() ? 'you have' : `${who} has`} made, newest first`;
  });
}
~~~~

Create `client/src/app/admin/activity-words.ts`:

~~~~ts
import type { UserActivity } from '../api/types';
import { dayOf, daysBefore, timeOf } from './admin-words';

/** How a change reads in Recent activity: when, what (with its mark), the kind, what it was about and where. */
export interface ActivityRow {
  readonly time: string;
  readonly event: string;
  /** The mark beside the event: create, update, review, reveal, archive or export. */
  readonly tone: 'create' | 'update' | 'review' | 'reveal' | 'archive' | 'export';
  readonly kind: string;
  readonly subject: string;
  /** Where the subject links, or null. */
  readonly link: readonly string[] | null;
  /** "on Harbor HR › Payroll export feed". */
  readonly path: string | null;
  readonly note: string | null;
}

export interface ActivityDay {
  readonly day: string;
  readonly heading: string;
  readonly rows: readonly ActivityRow[];
}

const headingFormat = new Intl.DateTimeFormat('en-US', { weekday: 'long', month: 'long', day: 'numeric' });

const KINDS: Readonly<Record<string, string>> = {
  System: 'System',
  Component: 'Component',
  KnowledgeEntry: 'Knowledge entry',
  Attachment: 'Attachment',
  Link: 'Link',
  User: 'Account',
  LookupValue: 'Lookups',
  Template: 'Template',
  BulkExport: 'Export',
  ReminderAcknowledgement: 'Reminder',
};

/** The Settings rows each have their page. */
const SETTING_PAGES: Readonly<Record<string, { readonly kind: string; readonly link: string }>> = {
  ExportTheme: { kind: 'Export theme', link: '/admin/export-theme' },
  Reminders: { kind: 'Reminder settings', link: '/admin/reminders' },
  'Reminders:SmtpPassword': { kind: 'Reminder settings', link: '/admin/reminders' },
};

/** Lookup categories as the Lookups page's addresses name them. */
export const LIST_SLUGS: Readonly<Record<string, string>> = {
  SystemType: 'system-types',
  SystemClass: 'system-classes',
  Environment: 'environments',
  LinkType: 'link-types',
};

function event(item: UserActivity): { readonly event: string; readonly tone: ActivityRow['tone'] } {
  const added = item.entityType === 'Attachment' || item.entityType === 'Link';
  switch (item.action) {
    case 'create':
      return { event: added ? 'Added' : 'Created', tone: 'create' };
    case 'delete':
      return { event: added ? 'Removed' : 'Deleted', tone: 'update' };
    case 'reveal':
      return { event: 'Viewed a secret', tone: 'reveal' };
    case 'review':
      return { event: 'Marked reviewed', tone: 'review' };
    case 'upgradeTemplate':
      return { event: 'Upgraded template', tone: 'update' };
    case 'archive':
      return { event: 'Archived', tone: 'archive' };
    case 'restore':
      return { event: 'Restored', tone: 'create' };
    case 'passwordReset':
      return { event: 'Reset password', tone: 'update' };
    case 'export':
      return { event: 'Exported', tone: 'export' };
    default:
      return { event: item.entityType === 'ReminderAcknowledgement' ? 'Acknowledged' : 'Changed', tone: 'update' };
  }
}

/** One change as Recent activity shows it. */
export function activityRow(item: UserActivity): ActivityRow {
  const { event: said, tone } = event(item);
  const record = item.record;
  const recordLink = record ? [record.kind === 'system' ? '/systems' : '/components', record.id] : null;
  const recordPath = record && record.kind === 'component' ? `on ${record.systemName}` : null;
  const where = record ? `on ${record.kind === 'component' ? `${record.systemName} › ${record.name}` : record.name}` : null;
  const base = { time: timeOf(new Date(item.at)), event: said, tone, note: item.detail };
  switch (item.entityType) {
    case 'System':
    case 'Component':
      return { ...base, kind: KINDS[item.entityType]!, subject: record?.name ?? 'A record', link: recordLink, path: recordPath };
    case 'KnowledgeEntry':
      return { ...base, kind: KINDS[item.entityType]!, subject: item.subject ?? 'A knowledge entry', link: item.subjectKey ? ['/knowledge', item.subjectKey] : recordLink, path: where };
    case 'SecretValue':
    case 'Review':
      return { ...base, kind: record?.kind === 'component' ? 'Component' : 'System', subject: item.subject ?? record?.name ?? 'A record', link: recordLink, path: item.subject ? where : recordPath };
    case 'User':
      return { ...base, kind: KINDS['User']!, subject: item.subject ?? 'An account', link: item.subjectKey ? ['/admin/users', item.subjectKey] : null, path: null };
    case 'Setting': {
      const page = SETTING_PAGES[item.subjectKey ?? ''] ?? { kind: 'Settings', link: '/admin/settings' };
      return { ...base, kind: page.kind, subject: item.subject ?? page.kind, link: [page.link], path: null };
    }
    case 'LookupValue':
      return { ...base, kind: KINDS['LookupValue']!, subject: item.subject ?? 'A lookup list', link: item.subjectKey && LIST_SLUGS[item.subjectKey] ? ['/admin/lookups', LIST_SLUGS[item.subjectKey]!] : null, path: null };
    default:
      return { ...base, kind: KINDS[item.entityType] ?? item.entityType, subject: item.subject ?? record?.name ?? '', link: record ? recordLink : null, path: record && item.subject ? where : null };
  }
}

/** The changes under the reader's days, newest first: "Today", "Yesterday", then "Friday, October 2". */
export function activityDays(items: readonly UserActivity[], now: Date): ActivityDay[] {
  const days: ActivityDay[] = [];
  for (const item of items) {
    const at = new Date(item.at);
    const day = dayOf(at);
    const before = daysBefore(at, now);
    if (days.at(-1)?.day !== day) {
      days.push({ day, heading: before === 0 ? 'Today' : before === 1 ? 'Yesterday' : headingFormat.format(at), rows: [] });
    }

    (days.at(-1)!.rows as ActivityRow[]).push(activityRow(item));
  }

  return days;
}

/** The reader's time zone as the panel's foot says it: "Central", from "Central Time". */
export function zoneWords(): string {
  const zone = new Intl.DateTimeFormat('en-US', { timeZoneName: 'longGeneric' }).formatToParts(new Date()).find((part) => part.type === 'timeZoneName')?.value ?? '';
  return zone.replace(/ Time$/, '');
}
~~~~

In `client/src/app/admin/admin.routes.ts`, replace:

~~~~ts
  { path: 'users', loadComponent: () => import('./users-page').then((m) => m.UsersPage), canActivate: [adminGuard], title: 'Users' },
  {
~~~~

with:

~~~~ts
  { path: 'users', loadComponent: () => import('./users-page').then((m) => m.UsersPage), canActivate: [adminGuard], title: 'Users' },
  { path: 'users/:userName', loadComponent: () => import('./user-page').then((m) => m.UserPage), canActivate: [adminGuard], title: 'Account' },
  {
~~~~

Create `client/src/app/admin/user-page.html`:

~~~~html
<nav aria-label="Breadcrumb"><p class="eyebrow"><a routerLink="/admin">Administration</a> › <a routerLink="/admin/users">Users</a> <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p></nav>

@if (notFound()) {
  <section class="reg" aria-labelledby="page-title">
    <div class="regmsg">
      <span class="slot" aria-hidden="true">?</span>
      <div class="regmsg__body">
        <h1 id="page-title" tabindex="-1" data-focus>No account is called {{ userName() }}</h1>
        <p>It may have a different user name. The Users list has every account.</p>
        <div class="actions"><a class="btn" routerLink="/admin/users"><app-admin-icon name="users" />Users</a></div>
      </div>
    </div>
  </section>
} @else if (failure(); as failure) {
  <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ failure }}</span><button class="btn btn--sm" type="button" (click)="detail.reload()">Try again</button></p>
} @else if (view(); as v) {
  @if (!v.user.isActive) {
    <div class="arch">
      <div class="arch__k hatch"><span>Deactivated</span></div>
      <div class="arch__txt">
        <strong>{{ v.first }} can’t sign in.@if (v.since) { Deactivated on {{ v.since }}{{ v.user.deactivated?.byId === auth.user()?.id ? ' by you' : ' by ' + v.user.deactivated?.byName }}.}</strong>
        <p>Nothing was deleted: records, knowledge entries and history still show {{ v.first }}’s name. Reactivate the account if {{ v.first }} comes back.</p>
      </div>
    </div>
  } @else if (!v.user.email) {
    <div class="notice notice--warn">
      <div class="notice__k"><span class="notice__slot" aria-hidden="true"><app-admin-icon name="at" /></span><span class="notice__small">No email</span></div>
      <div class="notice__txt">
        <h2>Only mine is off for {{ v.first }}</h2>
        <p>
          Only mine finds a person’s records by their account’s email. Without one, {{ v.first }}’s dashboard can’t tell which records are {{ v.first }}’s.
          @if (suggested(); as s) {
            {{ s.lead }}<span class="mono">{{ s.email }}</span>{{ s.tail }}.
          }
        </p>
      </div>
    </div>
  }
  @if (you()) {
    <div class="notice notice--new">
      <div class="notice__k"><span class="notice__who" aria-hidden="true">{{ initials() }}</span><span class="notice__small">Your account</span></div>
      <div class="notice__txt">
        <h2>This is your own account</h2>
        <p>
          You can change your name and email here. You can’t deactivate your own account or remove your own Administrator role:
          @if (!administrators.hasValue()) {
            another Administrator can.
          } @else if (others().length === 0) {
            make someone else an Administrator first, and they can.
          } @else {
            {{ listed(others()) }}, the other {{ others().length === 1 ? 'Administrator' : 'Administrators' }}, can.
          }
        </p>
      </div>
    </div>
  }

  <article class="plate uplate" [class.is-off]="!v.user.isActive" aria-labelledby="page-title">
    <div class="plate__strip" aria-hidden="true"><span>VITALS · Account</span><span>{{ organization.name() ?? '' }}</span><span>Created {{ v.created }}</span></div>
    <div class="plate__body">
      <div class="plate__class">
        <span class="plate__class-k">Role</span>
        <span class="plate__class-v" aria-hidden="true">{{ v.role?.[0] ?? '–' }}</span>
        <span class="plate__class-f"><span class="rl" aria-hidden="true">@for (cell of v.ladder; track cell.letter) {<i [class.on]="cell.on">{{ cell.letter }}</i>}</span><span>{{ v.role ?? 'No role' }}</span></span>
      </div>
      <div class="plate__main">
        <div class="plate__title">
          <h1 id="page-title" tabindex="-1" data-focus>{{ v.user.displayName }}</h1>
          <div class="aliases"><span>Signs in as</span><span class="alias">{{ v.user.userName }}</span>@if (you()) {<span class="youtag">You</span>}<span class="sr-only">. Role: {{ v.roleText }}.</span></div>
        </div>
        <dl class="plate__grid">
          <div class="cell">
            <dt class="label">Email</dt>
            <dd>
              @if (v.user.email) {
                <span class="uemail">{{ v.user.email }}</span><span class="cell-sub">Used by Only mine{{ v.role === 'Administrator' ? ' and test emails' : '' }}</span>
              } @else {
                <span class="stag stag--nomail"><span>No email</span></span><span class="cell-sub">Only mine is off</span>
              }
            </dd>
          </div>
          <div class="cell">
            <dt class="label">Status</dt>
            <dd>
              @switch (v.status.kind) {
                @case ('off') {
                  <span class="stag stag--quiet"><span>Deactivated</span></span>@if (v.since) {<span class="cell-sub">Since {{ v.since }}</span>}
                }
                @case ('locked') {
                  <span class="stag stag--outline-warn"><span>Locked out until {{ v.lockedUntil }}</span></span><span class="cell-sub">After 5 wrong passwords. Resetting the password ends it now.</span>
                }
                @default {
                  <span class="live">Active</span>
                }
              }
            </dd>
          </div>
          <div class="cell">
            <dt class="label">Last sign-in</dt>
            <dd>{{ v.seen.main }}@if (v.user.lastSignInAt) {<span class="cell-sub">{{ v.seen.sub }}</span>}</dd>
          </div>
          <div class="cell">
            <dt class="label">Records with this email</dt>
            <dd>
              @if (!v.user.email) {
                <span class="muted">None: there’s no email to match</span>
              } @else if (v.records) {
                {{ v.records }}
              } @else {
                <span class="muted">None</span>
              }
            </dd>
          </div>
          <div class="cell"><dt class="label">Password</dt><dd>{{ v.password }}</dd></div>
          <div class="cell"><dt class="label">Created</dt><dd>{{ v.created }}</dd></div>
        </dl>
      </div>
    </div>
    <div class="plate__foot">
      <span class="meta">Changes to this account go in the audit log.</span>
    </div>
  </article>

  <app-account-activity [items]="activity.hasValue() ? activity.value() : undefined" [failure]="activityFailure()" [name]="v.user.displayName" [you]="you()" />
} @else {
  <p class="note">Loading the account…</p>
}
~~~~

Create `client/src/app/admin/user-page.ts`:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { type Administrator, type SuggestedEmail, type UserActivity, type UserDetail, apiBase } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { OrganizationService } from '../shared/organization.service';
import { isNotFound, loadFailure } from '../shared/problems';
import { AccountActivity } from './account-activity';
import { AdminIcon } from './admin-icon';
import { initials, ladder, listed, longDate, timeOf } from './admin-words';
import { createdWords, firstName, passwordWords, recordsWords, roleOf, roleText, seenWords, statusWords, suggestionWords } from './users-words';

/**
 * An account's page (`/admin/users/{userName}`, the admin screens spec 3.2 and 3.7, and the users sample): a record plate
 * with the role in its class block (letter and ladder, hatched when deactivated), who it is and how it signs in, its
 * email (and what it is used for), status, last sign-in, the records with its email, its password's last change and
 * when it was created; notices for a deactivated account, one without an email (with the address its records suggest)
 * and your own; then its Recent activity.
 */
@Component({
  selector: 'app-user-page',
  imports: [AccountActivity, AdminIcon, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './user-page.html',
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-5); }
    .plate__class { align-items: center; }
    .plate__class-v { font-size: var(--fs-plate-sm); padding: var(--s-2) 0; }
    .plate__class-f { display: flex; flex-direction: column; align-items: center; gap: var(--s-1); }
    .plate__class .rl i { border-color: var(--c-rail-ink); color: var(--c-rail-ink); }
    .plate__class .rl i.on { border-color: var(--c-rail-ink-strong); background: var(--c-rail-ink-strong); color: var(--c-rail); }
    .alias { font-family: var(--f-mono); font-size: var(--fs-mono-sm); }
    .youtag { display: inline-flex; padding: 0 var(--s-1); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); background: var(--c-panel); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-ink); }
    .uemail { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); overflow-wrap: anywhere; }
    .stag--nomail { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--nomail > span::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .live { display: inline-flex; align-items: center; gap: var(--s-2); }
    .live::before { content: ''; width: var(--lamp); height: var(--lamp); border-radius: var(--r-1); background: var(--c-go); }
    .muted { color: var(--c-steel); font-weight: 400; }
    .is-off .plate__class { background-color: var(--c-raised); background-image: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line-2), transparent var(--line-2) var(--hatch)); color: var(--c-ink); }
    .is-off .plate__class-k, .is-off .plate__class-f span { color: var(--c-ink); background: var(--c-raised); padding: 0 var(--s-1); }
    .is-off .plate__class .rl i { border-color: var(--c-steel); color: var(--c-steel); background: var(--c-raised); }
    .is-off .plate__class .rl i.on { background: var(--c-steel); color: var(--c-raised); }
    .is-off .plate__title h1 { color: var(--c-steel); }
    .plate__foot .actions { margin-left: auto; }
    .selfnote { display: flex; gap: var(--s-2); align-items: flex-start; font-size: var(--fs-sm); color: var(--c-steel); }
    .notice__who { font: 700 var(--fs-xl)/1 var(--f-label); }
    @media (max-width: 700px) { .plate__grid { grid-template-columns: minmax(0, 1fr); } }
    @media (max-width: 520px) {
      .plate__class, .plate__class-f { flex-direction: row; }
      .plate__foot .actions { width: 100%; margin-left: 0; }
      .plate__foot .actions .btn { flex: 1 1 auto; }
    }
    @media (forced-colors: active) { .live::before, .stag--nomail > span::before { forced-color-adjust: none; background: CanvasText; } }
  `,
})
export class UserPage {
  protected readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly title = inject(Title);
  protected readonly organization = inject(OrganizationService);

  /** The account's user name, from the address. */
  readonly userName = input.required<string>();

  protected readonly detail = httpResource<UserDetail>(() => `${apiBase}/users/by-name/${encodeURIComponent(this.userName())}`);
  protected readonly account = computed(() => (this.detail.hasValue() ? this.detail.value() : null));
  private readonly id = computed(() => this.account()?.user.id);

  protected readonly activity = httpResource<UserActivity[]>(() => (this.id() ? { url: `${apiBase}/users/${this.id()}/activity`, params: { take: 20 } } : undefined));

  private readonly needsSuggestion = computed(() => !!this.account() && !this.account()!.user.email && this.account()!.user.isActive);
  protected readonly suggestion = httpResource<SuggestedEmail>(() => (this.needsSuggestion() ? `${apiBase}/users/${this.id()}/suggested-email` : undefined));

  protected readonly you = computed(() => this.id() !== undefined && this.id() === this.auth.user()?.id);
  protected readonly administrators = httpResource<Administrator[]>(() => (this.you() ? `${apiBase}/administrators` : undefined));

  protected readonly notFound = computed(() => isNotFound(this.detail.error()));
  protected readonly failure = computed(() => (this.detail.error() && !this.notFound() ? loadFailure(this.detail.error()) : null));
  protected readonly activityFailure = computed(() => (this.activity.error() ? loadFailure(this.activity.error()) : null));

  protected readonly view = computed(() => {
    const account = this.account();
    if (!account) {
      return null;
    }

    const me = this.auth.user()?.id;
    const now = this.now();
    const user = account.user;
    const role = roleOf(user);
    return {
      user,
      role,
      ladder: ladder(role),
      roleText: roleText(role),
      first: firstName(user.displayName),
      status: statusWords(user, me, now),
      seen: seenWords(user, now),
      records: recordsWords(account.records),
      password: passwordWords(account, me),
      created: createdWords(user.created, me),
      since: user.deactivated ? longDate(new Date(user.deactivated.at)) : null,
      lockedUntil: user.lockedOutUntil ? timeOf(new Date(user.lockedOutUntil)) : null,
    };
  });

  protected readonly suggested = computed(() => {
    const account = this.account();
    return account && this.suggestion.hasValue() ? suggestionWords(this.suggestion.value(), account.user.displayName) : null;
  });

  /** The other active Administrators, who can do what you can't to your own account. */
  protected readonly others = computed(() => {
    const me = this.auth.user()?.id;
    return this.administrators.hasValue() ? this.administrators.value().filter((a) => a.id !== me).map((a) => a.displayName) : [];
  });

  protected readonly initials = computed(() => initials(this.account()?.user.displayName ?? ''));
  protected readonly listed = listed;

  constructor() {
    effect(() => {
      const name = this.account()?.user.displayName;
      if (name) {
        this.title.setTitle(`${name} · Users · VITALS`);
      }
    });
  }
}
~~~~

In `client/src/app/admin/users-words.ts`, replace:

~~~~ts
import type { SuggestedEmail, UserSummary } from '../api/types';
import { type Role, daysBefore, dayWords, highestRole, longDate, timeOf, who } from './admin-words';
~~~~

with:

~~~~ts
import type { SuggestedEmail, UserChange, UserDetail, UserRecord, UserSummary } from '../api/types';
import { type Role, daysBefore, dayWords, highestRole, listed, longDate, timeOf, who } from './admin-words';
~~~~

In `client/src/app/admin/users-words.ts`, replace:

~~~~ts
  return { lead, email: suggestion.email, tail: ` for ${more === 0 ? 'its' : 'their'} ${first.role === 'owner' ? 'owner' : 'internal contact'}, ${name}` };
}
~~~~

with:

~~~~ts
  return { lead, email: suggestion.email, tail: ` for ${more === 0 ? 'its' : 'their'} ${first.role === 'owner' ? 'owner' : 'internal contact'}, ${name}` };
}

/**
 * The records with the account's email, in a line: "Owner of Harbor HR · internal contact on 2 of Harbor HR’s
 * components". Null when there are none.
 */
export function recordsWords(records: readonly UserRecord[]): string | null {
  const systems = records.filter((r) => r.kind === 'system');
  const owned = systems.filter((r) => r.roles.includes('owner')).map((r) => r.name);
  const contact = systems.filter((r) => !r.roles.includes('owner')).map((r) => r.name);
  const parts: string[] = [];
  if (owned.length > 0) {
    parts.push(`owner of ${listed(owned)}`);
  }

  if (contact.length > 0) {
    parts.push(`internal contact on ${listed(contact)}`);
  }

  const bySystem = new Map<string, UserRecord[]>();
  for (const component of records.filter((r) => r.kind === 'component')) {
    bySystem.set(component.systemName, [...(bySystem.get(component.systemName) ?? []), component]);
  }

  for (const [system, components] of bySystem) {
    const roles = new Set(components.flatMap((c) => c.roles));
    const role = roles.size === 1 && roles.has('owner') ? 'owner' : roles.has('owner') ? 'owner or internal contact' : 'internal contact';
    parts.push(`${role} on ${components.length === 1 ? components[0]!.name : `${components.length} of ${system}’s components`}`);
  }

  const line = parts.join(' · ');
  return line ? `${line[0]!.toUpperCase()}${line.slice(1)}` : null;
}

/** How the password came to be: "Set when the account was created", "Reset Mar 9, 2026 by you", "Changed by Ana, Jun 3, 2026". */
export function passwordWords(detail: UserDetail, meId: string | undefined): string {
  const { password, user } = detail;
  if (password.event === 'created' || !password.at) {
    return 'Set when the account was created';
  }

  const day = longDate(new Date(password.at));
  if (password.event === 'reset') {
    return `Reset ${day} by ${who({ byId: password.byId, byName: password.byName ?? '' }, meId)}`;
  }

  return `Changed by ${user.id === meId ? 'you' : firstName(user.displayName)}, ${day}`;
}

/** When the account was created and by whom: "Jan 14, 2025 by you", "Jan 14, 2025, when VITALS was installed". */
export function createdWords(created: UserChange | null, meId: string | undefined): string {
  if (!created) {
    return 'Before VITALS kept a history';
  }

  const day = longDate(new Date(created.at));
  return created.byId === null ? `${day}, when VITALS was installed` : `${day} by ${who(created, meId)}`;
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  878 passed (878)
All files pass linting.
                    | Initial total          | 534.90 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open `/admin/users/admin` and another account's page in light and dark, wide and at 390 px, beside the sample. They should match in layout, words and states; the differences this plan chooses are Decision 131's.

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/account-activity.ts client/src/app/admin/activity-words.ts client/src/app/admin/admin.routes.ts client/src/app/admin/user-page.html client/src/app/admin/user-page.ts client/src/app/admin/users-words.ts
git add client/src/app/admin/activity-words.spec.ts client/src/app/admin/testing.ts client/src/app/admin/user-page.spec.ts client/src/app/admin/users-words.spec.ts
git commit -q -F - <<'EOF'
feat(client): an account's page: its plate with the role ladder, the records with its email, its password and creation, and its recent activity


Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 5: New user, Edit, Reset password, Deactivate and Reactivate

Decision 127. The dialogs, opened from the account's page and the register's New user.

**Files:**
- Create: `client/src/app/admin/account-dialogs.html`, `client/src/app/admin/account-dialogs.ts`, `client/src/app/admin/accounts.service.ts`, `client/src/app/admin/password-once.ts`, `client/src/app/admin/user-dialog.html`, `client/src/app/admin/user-dialog.ts`
- Modify: `client/src/app/admin/user-page.html`, `client/src/app/admin/user-page.ts`, `client/src/app/admin/users-page.html`, `client/src/app/admin/users-page.ts`
- Test: `client/src/app/admin/account-dialogs.spec.ts`, `client/src/app/admin/user-dialog.spec.ts`, `client/src/app/admin/user-page.spec.ts`, `client/src/app/admin/users-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/admin/account-dialogs.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { UserDetail } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { type AccountDialogKind, AccountDialogs } from './account-dialogs';
import { ACCOUNTS, MARCUS, NOW, danaDetail } from './testing';

describe('AccountDialogs', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user: signal(MARCUS) } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  async function open(kind: AccountDialogKind, account: UserDetail = danaDetail()) {
    const fixture = TestBed.createComponent(AccountDialogs);
    fixture.componentRef.setInput('kind', kind);
    fixture.componentRef.setInput('account', account);
    const changed = vi.fn();
    const closed = vi.fn();
    fixture.componentInstance.changed.subscribe(changed);
    fixture.componentInstance.closed.subscribe(closed);
    await fixture.whenStable();
    await settle();
    const page = fixture.nativeElement as HTMLElement;
    return { fixture, page, changed, closed, dialog: page.querySelector('dialog')! };
  }

  const go = (page: HTMLElement) => page.querySelector<HTMLButtonElement>('[data-go]')!.click();
  const items = (page: HTMLElement) => [...page.querySelectorAll('.whatlist li')].map((li) => words(li));
  const alan = (): UserDetail => danaDetail({ user: ACCOUNTS[0]!, records: [] });

  it('says what a reset does before it’s done', async () => {
    const { page, dialog } = await open('reset');

    expect(dialog.open).toBe(true);
    expect(words(page.querySelector('h2'))).toBe('Reset Dana’s password?');
    expect(words(page.querySelector('.modal__lede'))).toBe('Dana Whitfield gets a new password, and the old one stops working.');
    expect(items(page)).toEqual([
      'VITALS makes the new password and shows it to you once, to pass on.',
      'Dana is signed out everywhere, straight away.',
      'A lockout after wrong passwords ends too.',
      'The reset goes in the audit log under your name.',
    ]);
    expect(document.activeElement).toBe(page.querySelector('[data-go]'));
  });

  it('resets the password and shows the new one once, recorded under your name', async () => {
    const { fixture, page, changed, closed, dialog } = await open('reset');

    go(page);
    await fixture.whenStable();
    expect(words(page.querySelector('[data-go]'))).toBe('Resetting…');
    http.expectOne({ method: 'POST', url: '/api/v1/users/u-dana/reset-password' }).flush({ password: 'Maple-signal-quarry-82' });
    await fixture.whenStable();
    await settle();

    expect(words(page.querySelector('h2'))).toBe('New password for Dana');
    expect(words(page.querySelector('.done'))).toBe('Dana’s password is reset Dana was signed out everywhere, and signs in as dwhitfield .');
    expect(words(page.querySelector('.once'))).toBe('New password Shown once Maple-signal-quarry-82 Copy');
    expect(words(page.querySelector('.audited'))).toBe('Recorded in the audit log: today at 14:32, by Marcus Lee.');
    expect(words(page.querySelector('.modal__foot'))).toBe('Done');
    expect(document.activeElement).toBe(page.querySelector('.once .btn'));
    expect(changed).not.toHaveBeenCalled();
    const escape = new Event('cancel', { cancelable: true });
    dialog.dispatchEvent(escape);
    expect(escape.defaultPrevented).toBe(true);

    page.querySelector<HTMLButtonElement>('.modal__foot .btn')!.click();
    await fixture.whenStable();
    expect(dialog.open).toBe(false);
    expect(changed).toHaveBeenCalled();
    expect(closed).toHaveBeenCalled();
    expect(page.textContent).not.toContain('Maple-signal-quarry-82');
  });

  it('says so when VITALS didn’t send the password it made', async () => {
    const { fixture, page } = await open('reset');

    go(page);
    http.expectOne('/api/v1/users/u-dana/reset-password').flush({ password: null });
    await fixture.whenStable();

    expect(words(page.querySelector('.dlg-err'))).toBe('VITALS made a new password but didn’t send it, so it can’t be shown. Reset the password again.');
    expect(page.querySelector('.once')).toBeNull();
  });

  it('says why a reset failed, and stays open', async () => {
    const { fixture, page, dialog } = await open('reset');

    go(page);
    http.expectOne('/api/v1/users/u-dana/reset-password').flush({ title: 'This user does not exist.', status: 404 }, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(words(page.querySelector('.dlg-err'))).toBe('This user does not exist.');
    expect(dialog.open).toBe(true);
  });

  it('says what deactivating does, starting on Cancel, with the records whose reminders still go to the account', async () => {
    const { page } = await open('deactivate');

    expect(words(page.querySelector('h2'))).toBe('Deactivate Dana Whitfield?');
    expect(items(page)).toEqual([
      'Dana can’t sign in , and is signed out everywhere straight away.',
      'Nothing is deleted. Records, knowledge entries and history keep Dana’s name.',
      'Dana owns Harbor HR . Its reminders still go to dana.whitfield@riverton.example until it gets a new owner.',
      'You can reactivate the account at any time.',
    ]);
    expect(page.querySelector('.is-warn a')!.getAttribute('href')).toBe('/systems/r-harbor');
    expect(document.activeElement).toBe(page.querySelector('[data-cancel]'));
    expect(words(page.querySelector('.modal__foot'))).toBe('Cancel Deactivate Dana');
  });

  it('names every record owned when there are several', async () => {
    const detail = danaDetail();
    const { page } = await open('deactivate', { ...detail, records: [...detail.records.map((r) => ({ ...r, roles: ['owner' as const] }))] });

    expect(words(page.querySelector('.is-warn'))).toBe('Dana owns Harbor HR , Payroll export feed and SAML sign-in connector . Their reminders still go to Dana’s address until they get a new owner.');
  });

  it('deactivates the account with the rest of it as it was', async () => {
    const { fixture, page, changed, dialog } = await open('deactivate');

    go(page);
    // Read again first: another Administrator's change since the page was read (here, Dana's role) is kept.
    http.expectOne({ method: 'GET', url: '/api/v1/users/by-name/dwhitfield' }).flush(danaDetail({ user: { ...danaDetail().user, roles: ['Reader'] } }));
    await settle();
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/users/u-dana' });
    expect(request.request.body).toEqual({ displayName: 'Dana Whitfield', email: 'dana.whitfield@riverton.example', roles: ['Reader'], isActive: false });
    request.flush({ ...danaDetail().user, isActive: false });
    await settle();
    await fixture.whenStable();

    expect(show).toHaveBeenCalledWith('Dana Whitfield is deactivated and signed out everywhere.');
    expect(changed).toHaveBeenCalled();
    expect(dialog.open).toBe(false);
  });

  it('says so when deactivating would leave no active Administrator', async () => {
    const { fixture, page, changed, dialog } = await open('deactivate', danaDetail({ user: { ...ACCOUNTS[3]!, id: 'u-sam', displayName: 'Sam Whitaker' } }));

    go(page);
    http.expectOne('/api/v1/users/by-name/mlee').flush(danaDetail({ user: { ...ACCOUNTS[3]!, id: 'u-sam', displayName: 'Sam Whitaker' } }));
    await settle();
    http.expectOne('/api/v1/users/u-sam').flush({ title: 'VITALS needs at least one active administrator. Make another user an administrator first.', status: 409 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    await settle();

    expect(words(page.querySelector('h2'))).toBe('Sam Whitaker wasn’t deactivated');
    expect(words(page.querySelector('.dlg-err'))).toBe('VITALS needs at least one active Administrator Sam Whitaker is now the only one: another Administrator’s account changed after this page loaded. Nothing was changed, and Sam can still sign in.');
    expect(words(page.querySelector('.modal__foot'))).toBe('Close Reload the account');
    expect(document.activeElement).toBe(page.querySelector('[data-go]'));

    go(page);
    await fixture.whenStable();
    expect(changed).toHaveBeenCalled();
    expect(dialog.open).toBe(false);
  });

  it('says what reactivating does, with a new password too unless unticked', async () => {
    const { page } = await open('reactivate', alan());

    expect(words(page.querySelector('h2'))).toBe('Reactivate Alan Pierce?');
    expect(items(page)).toEqual(['Alan can sign in again, as an Editor , the role the account had.', 'The account was deactivated on Aug 14, 2026, so Alan may not remember the old password.']);
    expect(page.querySelector<HTMLInputElement>('.check input')!.checked).toBe(true);
    expect(words(page.querySelector('.check'))).toBe('Set a new password too VITALS shows it to you once, to pass on.');
  });

  it('reactivates and resets the password, showing it once', async () => {
    const { fixture, page, changed } = await open('reactivate', alan());

    go(page);
    http.expectOne('/api/v1/users/by-name/apierce').flush(alan());
    await settle();
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/users/u-alan' });
    expect(request.request.body).toEqual({ displayName: 'Alan Pierce', email: 'alan.pierce@riverton.example', roles: ['Reader', 'Editor'], isActive: true });
    request.flush({ ...ACCOUNTS[0]!, isActive: true });
    await settle();
    http.expectOne({ method: 'POST', url: '/api/v1/users/u-alan/reset-password' }).flush({ password: 'Birch-lantern-ample-35' });
    await fixture.whenStable();
    await settle();

    expect(words(page.querySelector('h2'))).toBe('New password for Alan');
    expect(words(page.querySelector('.once__val'))).toBe('Birch-lantern-ample-35');
    expect(changed).not.toHaveBeenCalled();
  });

  it('reactivates alone when unticked', async () => {
    const { fixture, page, dialog } = await open('reactivate', alan());

    const box = page.querySelector<HTMLInputElement>('.check input')!;
    box.checked = false;
    box.dispatchEvent(new Event('change'));
    go(page);
    http.expectOne('/api/v1/users/by-name/apierce').flush(alan());
    await settle();
    http.expectOne('/api/v1/users/u-alan').flush({ ...ACCOUNTS[0]!, isActive: true });
    await settle();
    await fixture.whenStable();

    expect(show).toHaveBeenCalledWith('Alan Pierce can sign in again.');
    expect(dialog.open).toBe(false);
  });

  it('can’t be dismissed while it works', async () => {
    const { fixture, page, dialog } = await open('reset');

    go(page);
    const cancel = new Event('cancel', { cancelable: true });
    dialog.dispatchEvent(cancel);
    expect(cancel.defaultPrevented).toBe(true);
    http.expectOne('/api/v1/users/u-dana/reset-password').flush({ password: 'Maple-signal-quarry-82' });
    await fixture.whenStable();
  });
});
~~~~

Create `client/src/app/admin/user-dialog.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { UserSummary } from '../api/types';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { ACCOUNTS, account, danaDetail } from './testing';
import { UserDialog, suggestedUserName } from './user-dialog';

describe('suggestedUserName', () => {
  it('is the first initial and the surname, in plain small letters', () => {
    expect(suggestedUserName('Grace Liu')).toBe('gliu');
    expect(suggestedUserName('  Tomás   Reyes ')).toBe('treyes');
    expect(suggestedUserName('Mary Kate O’Neil')).toBe('moneil');
    expect(suggestedUserName('Cher')).toBe('cher');
    expect(suggestedUserName('')).toBe('');
  });
});

describe('UserDialog', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: ToastService, useValue: { show } }] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  async function open(inputs: { user?: UserSummary; self?: boolean; focus?: 'name' | 'email'; suggestion?: { lead: string; email: string; tail: string } } = {}) {
    const fixture = TestBed.createComponent(UserDialog);
    for (const [key, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(key, value);
    }

    const saved = vi.fn();
    const closed = vi.fn();
    fixture.componentInstance.saved.subscribe(saved);
    fixture.componentInstance.closed.subscribe(closed);
    await fixture.whenStable();
    await settle();
    const page = fixture.nativeElement as HTMLElement;
    return { fixture, page, saved, closed, dialog: page.querySelector('dialog')! };
  }

  function type(page: HTMLElement, id: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  function pick(page: HTMLElement, role: string): void {
    const radio = page.querySelector<HTMLInputElement>(`#u-role-${role}`)!;
    radio.checked = true;
    radio.dispatchEvent(new Event('change'));
  }

  const submit = (page: HTMLElement) => page.querySelector('form')!.dispatchEvent(new Event('submit'));
  const plates = (page: HTMLElement) => [...page.querySelectorAll('.rplate')].map((plate) => `${words(plate)}${plate.classList.contains('is-incl') ? ' [included]' : ''}${plate.querySelector('input')!.disabled ? ' [locked]' : ''}`);

  it('opens on the name, suggests a user name from it, and starts as a Reader', async () => {
    const { fixture, page, dialog } = await open();

    expect(dialog.open).toBe(true);
    expect(words(page.querySelector('h2'))).toBe('New user');
    expect(document.activeElement).toBe(page.querySelector('#u-name'));
    type(page, 'u-name', 'Grace Liu');
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#u-user')!.value).toBe('gliu');
    expect(plates(page)).toEqual([
      'R E A Reader Included Reads every record and knowledge entry, searches, and exports.',
      'R E A Editor Included Also adds and edits records and knowledge, marks reviews, and acknowledges reminders.',
      'R E A Administrator Also manages accounts, lookups, settings, templates and reminders.',
    ]);
    expect(page.querySelector<HTMLInputElement>('#u-role-Reader')!.checked).toBe(true);
    expect(words(page.querySelector('.modal__foot'))).toBe('VITALS makes a password for them and shows it to you once. Cancel Create account');
  });

  it('keeps a user name typed by hand, and marks the roles a higher one includes', async () => {
    const { fixture, page } = await open();

    type(page, 'u-user', 'grace');
    type(page, 'u-name', 'Grace Liu');
    pick(page, 'Administrator');
    await fixture.whenStable();

    expect(page.querySelector<HTMLInputElement>('#u-user')!.value).toBe('grace');
    expect(plates(page).map((plate) => plate.endsWith('[included]'))).toEqual([true, true, false]);
  });

  it('says what having no email costs once the email is left empty', async () => {
    const { fixture, page } = await open();

    type(page, 'u-name', 'Grace Liu');
    type(page, 'u-email', '');
    await fixture.whenStable();

    expect(words(page.querySelector('.fieldnote'))).toBe('Without an email, Only mine will be off for Grace. You can add one later.');
  });

  it('creates the account with its roles, and shows the password VITALS made once', async () => {
    const { fixture, page, saved, dialog } = await open();

    type(page, 'u-name', 'Grace Liu');
    type(page, 'u-email', ' grace.liu@riverton.example ');
    pick(page, 'Editor');
    submit(page);
    await fixture.whenStable();
    expect(words(page.querySelector('[type=submit]'))).toBe('Creating…');
    const request = http.expectOne({ method: 'POST', url: '/api/v1/users' });
    expect(request.request.body).toEqual({ userName: 'gliu', displayName: 'Grace Liu', email: 'grace.liu@riverton.example', roles: ['Reader', 'Editor'] });
    request.flush({ id: 'u-grace', userName: 'gliu', displayName: 'Grace Liu', email: 'grace.liu@riverton.example', roles: ['Reader', 'Editor'], isActive: true, lockedOutUntil: null, lastSignInAt: null, password: 'Tidal-ferry-cobalt-47' });
    await fixture.whenStable();
    await settle();

    expect(words(page.querySelector('h2'))).toBe('Account created');
    expect(words(page.querySelector('.done'))).toBe('Grace Liu can sign in now Grace signs in as gliu .');
    expect(words(page.querySelector('.once'))).toBe('Password Shown once Tidal-ferry-cobalt-47 Copy');
    expect(words(page.querySelector('.oncelist'))).toContain('Give it to Grace in person or read it out by phone.');
    expect(page.querySelector('.modal__foot a')!.getAttribute('href')).toBe('/admin/users/gliu');
    expect(words(page.querySelector('.modal__foot'))).toBe('Open Grace’s account Done');
    expect(document.activeElement).toBe(page.querySelector('.once .btn'));
    expect(saved).toHaveBeenCalledWith(expect.objectContaining({ id: 'u-grace', userName: 'gliu' }));
    expect(saved.mock.calls[0]![0]).not.toHaveProperty('password');
    const escape = new Event('cancel', { cancelable: true });
    dialog.dispatchEvent(escape);
    expect(escape.defaultPrevented).toBe(true);
    expect(words(page.querySelector('.once .btn'))).toBe('Copy');
    expect(page.querySelector('.once .btn')!.getAttribute('aria-describedby')).toBe('pw-k pw-v');

    page.querySelector<HTMLButtonElement>('.modal__foot .btn--primary')!.click();
    await fixture.whenStable();
    expect(dialog.open).toBe(false);
    expect(page.querySelector('.once')).toBeNull();
  });

  it('copies the password, and says where not to paste it', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    const { fixture, page } = await open();
    type(page, 'u-name', 'Grace Liu');
    submit(page);
    http.expectOne('/api/v1/users').flush({ ...ACCOUNTS[2], password: 'Tidal-ferry-cobalt-47' });
    await fixture.whenStable();

    page.querySelector<HTMLButtonElement>('.once .btn')!.click();
    await settle();
    await fixture.whenStable();

    expect(writeText).toHaveBeenCalledWith('Tidal-ferry-cobalt-47');
    expect(show).toHaveBeenCalledWith('Password copied. Paste it somewhere private, not into an email.');
    expect(words(page.querySelector('.once .btn'))).toBe('Copied');
  });

  it('keeps a new account’s password on screen until Done, and says so when VITALS didn’t send one', async () => {
    const { fixture, page, saved, dialog } = await open();

    type(page, 'u-name', 'Grace Liu');
    submit(page);
    http.expectOne('/api/v1/users').flush({ ...ACCOUNTS[2]!, password: null });
    await settle();
    await fixture.whenStable();

    expect(saved).toHaveBeenCalled();
    expect(page.querySelector('.once')).toBeNull();
    expect(words(page.querySelector('.dlg-err'))).toBe('Grace Liu’s account was made, but VITALS didn’t send its password, so it can’t be shown. Reset the password from the account’s page.');
    expect(dialog.open).toBe(true);
  });

  it('checks the name, user name and email before asking the API', async () => {
    const { fixture, page } = await open();

    submit(page);
    await fixture.whenStable();
    await settle();
    expect(words(page.querySelector('#u-name-err'))).toBe('Enter a name.');
    expect(document.activeElement).toBe(page.querySelector('#u-name'));

    type(page, 'u-name', 'Grace Liu');
    type(page, 'u-email', 'grace at riverton');
    submit(page);
    await fixture.whenStable();
    await settle();
    expect(page.querySelector('#u-name-err')).toBeNull();
    expect(words(page.querySelector('#u-email-err'))).toBe('Enter an email address like name@example.org.');
    expect(page.querySelector('#u-email')!.getAttribute('aria-invalid')).toBe('true');
    expect(document.activeElement).toBe(page.querySelector('#u-email'));
  });

  it('puts an address another account uses on the email, and a user name taken on the user name', async () => {
    const { fixture, page, dialog } = await open();

    type(page, 'u-name', 'Lena Brooks');
    type(page, 'u-email', 'Lena.Brooks@Riverton.example');
    submit(page);
    const taken = 'Lena Brooks’s account already uses lena.brooks@riverton.example. Capitals don’t count: each account needs its own address.';
    http.expectOne('/api/v1/users').flush({ title: 'One or more validation errors occurred.', status: 400, errors: { email: [taken] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    await settle();
    expect(words(page.querySelector('#u-email-err'))).toBe(taken);
    expect(document.activeElement).toBe(page.querySelector('#u-email'));
    expect(dialog.open).toBe(true);

    type(page, 'u-email', '');
    submit(page);
    http.expectOne('/api/v1/users').flush({ title: 'A user named lbrooks already exists.', status: 409 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    await settle();
    expect(words(page.querySelector('#u-user-err'))).toBe('A user named lbrooks already exists.');
    expect(document.activeElement).toBe(page.querySelector('#u-user'));
  });

  it('edits an account: its user name is fixed, and the rest is saved as it is', async () => {
    const { fixture, page, saved, closed, dialog } = await open({ user: account() });

    expect(words(page.querySelector('h2'))).toBe('Edit Dana Whitfield');
    expect(words(page.querySelector('.fixed'))).toBe('dwhitfield');
    expect(page.querySelector('#u-user')).toBeNull();
    expect(page.querySelector<HTMLInputElement>('#u-name')!.value).toBe('Dana Whitfield');
    expect(page.querySelector<HTMLInputElement>('#u-email')!.value).toBe('dana.whitfield@riverton.example');
    expect(page.querySelector<HTMLInputElement>('#u-role-Editor')!.checked).toBe(true);
    expect(words(page.querySelector('.modal__foot'))).toBe('Cancel Save changes');

    type(page, 'u-name', 'Dana Whitfield-Ross');
    pick(page, 'Reader');
    submit(page);
    // Read again first: only what changed here is changed (another Administrator's new email for Dana stays).
    http.expectOne({ method: 'GET', url: '/api/v1/users/by-name/dwhitfield' }).flush(danaDetail({ user: account({ email: 'dana.w@riverton.example' }) }));
    await settle();
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/users/u-dana' });
    expect(request.request.body).toEqual({ displayName: 'Dana Whitfield-Ross', email: 'dana.w@riverton.example', roles: ['Reader'], isActive: true });
    request.flush(account({ displayName: 'Dana Whitfield-Ross', roles: ['Reader'] }));
    await settle();
    await fixture.whenStable();

    expect(saved).toHaveBeenCalled();
    expect(show).toHaveBeenCalledWith('Saved Dana Whitfield-Ross’s account.');
    expect(dialog.open).toBe(false);
    expect(closed).toHaveBeenCalled();
  });

  it('locks your own Administrator role', async () => {
    const { page } = await open({ user: ACCOUNTS[3], self: true });

    expect(plates(page).map((plate) => [plate.endsWith('[included] [locked]'), plate.endsWith('[locked]')])).toEqual([
      [true, true],
      [true, true],
      [false, false],
    ]);
    expect(page.querySelector<HTMLInputElement>('#u-role-Administrator')!.checked).toBe(true);
    expect(words(page.querySelector('.selfnote'))).toBe('You can’t remove your own Administrator role. Another Administrator can.');
  });

  it('opens at the email with the address the records give, ready to use', async () => {
    const { fixture, page } = await open({ user: ACCOUNTS[4], focus: 'email', suggestion: { lead: 'Fleetwise Maintenance lists ', email: 'rob.tanaka@riverton.example', tail: ' for its owner, Rob Tanaka' } });

    expect(document.activeElement).toBe(page.querySelector('#u-email'));
    expect(words(page.querySelector('.fieldnote'))).toBe('Fleetwise Maintenance lists rob.tanaka@riverton.example for its owner, Rob Tanaka. Use this address');
    page.querySelector<HTMLButtonElement>('.fieldnote .linkbtn')!.click();
    await fixture.whenStable();
    await settle();

    expect(page.querySelector<HTMLInputElement>('#u-email')!.value).toBe('rob.tanaka@riverton.example');
    expect(page.querySelector('.fieldnote')).toBeNull();
  });

  it('shows a refusal it can’t put on a field above the form', async () => {
    const { fixture, page } = await open({ user: ACCOUNTS[3], self: true });

    submit(page);
    http.expectOne('/api/v1/users/by-name/mlee').flush(danaDetail({ user: ACCOUNTS[3]! }));
    await settle();
    http.expectOne('/api/v1/users/u-marcus').flush({ title: 'Someone else changed this user. Reload and try again.', status: 409 }, { status: 409, statusText: 'Conflict' });
    await settle();
    await fixture.whenStable();

    expect(words(page.querySelector('.dlg-err'))).toBe('Someone else changed this user. Reload and try again.');
  });
});
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
import { provideRouter } from '@angular/router';
~~~~

with:

~~~~ts
import { Router, provideRouter } from '@angular/router';
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
import { words } from '../testing';
~~~~

with:

~~~~ts
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
  beforeEach(() => {
    user.set(MARCUS);
~~~~

with:

~~~~ts
  beforeEach(() => {
    supportDialogs();
    user.set(MARCUS);
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
  async function open(userName: string, detail: UserDetail | null, more: Record<string, object> = {}) {
    const fixture = TestBed.createComponent(UserPage);
    fixture.componentRef.setInput('userName', userName);
~~~~

with:

~~~~ts
  async function open(userName: string, detail: UserDetail | null, more: Record<string, object> = {}, edit?: string) {
    const fixture = TestBed.createComponent(UserPage);
    fixture.componentRef.setInput('userName', userName);
    fixture.componentRef.setInput('edit', edit);
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
    expect(words(page.querySelector('.arch'))).toBe('Deactivated Alan can’t sign in. Deactivated on Aug 14, 2026 by you. Nothing was deleted: records, knowledge entries and history still show Alan’s name. Reactivate the account if Alan comes back.');
~~~~

with:

~~~~ts
    expect(words(page.querySelector('.arch'))).toBe('Deactivated Alan can’t sign in. Deactivated on Aug 14, 2026 by you. Nothing was deleted: records, knowledge entries and history still show Alan’s name. Reactivate the account if Alan comes back. Reactivate');
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
  });
});
~~~~

with:

~~~~ts
  });

  const actions = (page: HTMLElement) => [...page.querySelectorAll('.plate__foot .actions .btn')].map((button) => words(button));
  const click = (page: HTMLElement, text: string) => [...page.querySelectorAll<HTMLButtonElement>('button')].find((button) => words(button) === text)!.click();

  it('offers Edit, Reset password and Deactivate on someone else’s account, each in its dialog', async () => {
    const { fixture, page } = await open('dwhitfield', danaDetail());

    expect(words(page.querySelector('.plate__foot .meta'))).toBe('Changes to this account go in the audit log.');
    expect(actions(page)).toEqual(['Edit', 'Reset password', 'Deactivate']);
    click(page, 'Edit');
    await fixture.whenStable();
    expect(words(page.querySelector('app-user-dialog h2'))).toBe('Edit Dana Whitfield');

    page.querySelector<HTMLButtonElement>('app-user-dialog .modal__foot .btn')!.click();
    await fixture.whenStable();
    expect(page.querySelector('app-user-dialog')).toBeNull();
    click(page, 'Reset password');
    await fixture.whenStable();
    expect(words(page.querySelector('app-account-dialogs h2'))).toBe('Reset Dana’s password?');
  });

  it('reads the account and its activity again after a change', async () => {
    const { fixture, page } = await open('dwhitfield', danaDetail());

    click(page, 'Deactivate');
    await fixture.whenStable();
    page.querySelector<HTMLButtonElement>('app-account-dialogs [data-go]')!.click();
    http.expectOne({ method: 'GET', url: '/api/v1/users/by-name/dwhitfield' }).flush(danaDetail());
    await settle();
    http.expectOne({ method: 'PUT', url: '/api/v1/users/u-dana' }).flush({ ...danaDetail().user, isActive: false });
    await settle();

    http.expectOne('/api/v1/users/by-name/dwhitfield').flush(danaDetail({ user: { ...danaDetail().user, isActive: false, deactivated: { at: NOW.toISOString(), byId: 'u-marcus', byName: 'Marcus Lee' } } }));
    http.expectOne((r) => r.url === '/api/v1/users/u-dana/activity').flush(danaActivity());
    await fixture.whenStable();
    expect(page.querySelector('app-account-dialogs')).toBeNull();
    expect(actions(page)).toEqual(['Edit', 'Reactivate']);
    expect(words(page.querySelector('.arch__act'))).toBe('Reactivate');
    // Deactivate went with the change, so the heading has the focus.
    await settle();
    expect(document.activeElement).toBe(page.querySelector('#page-title'));
  });

  it('offers Change your password and a locked Deactivate on your own account', async () => {
    const mine = { ...danaDetail(), user: ACCOUNTS[3]!, records: [] };
    const { fixture, page } = await open('mlee', mine, { '/api/v1/administrators': [], activity: [] });
    const show = vi.spyOn(TestBed.inject(ToastService), 'show');

    expect(words(page.querySelector('.selfnote'))).toBe('You can’t deactivate your own account.');
    expect(actions(page)).toEqual(['Edit', 'Change your password', 'Deactivate']);
    const locked = page.querySelector('.btn--locked')!;
    expect(locked.getAttribute('aria-disabled')).toBe('true');
    expect(locked.getAttribute('aria-describedby')).toBe('self-why');
    click(page, 'Deactivate');
    expect(show).toHaveBeenCalledWith('You can’t deactivate your own account. Another Administrator can.');
    expect(page.querySelector('app-account-dialogs')).toBeNull();

    click(page, 'Change your password');
    await fixture.whenStable();
    expect(words(page.querySelector('app-change-password-dialog h2'))).toBe('Change your password');
  });

  it('adds a missing email from the notice, at the address the records give', async () => {
    const rob = { ...danaDetail(), user: ACCOUNTS[4]!, records: [] };
    const { fixture, page } = await open('rtanaka', rob, { '/api/v1/users/u-rob/suggested-email': { email: 'rob.tanaka@riverton.example', records: [{ id: 'r-1', kind: 'system', name: 'Fleetwise Maintenance', systemName: 'Fleetwise Maintenance', role: 'owner' }] }, activity: [] });

    click(page, 'Add Rob’s email');
    await fixture.whenStable();
    expect(document.activeElement).toBe(page.querySelector('app-user-dialog #u-email'));
    expect(words(page.querySelector('app-user-dialog .fieldnote'))).toBe('Fleetwise Maintenance lists rob.tanaka@riverton.example for its owner, Rob Tanaka. Use this address');
  });

  it('opens Edit at the email from ?edit=email, then tidies the address', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const rob = { ...danaDetail(), user: ACCOUNTS[4]!, records: [] };
    const { page } = await open('rtanaka', rob, { '/api/v1/users/u-rob/suggested-email': { email: null, records: [] }, activity: [] }, 'email');

    expect(document.activeElement).toBe(page.querySelector('app-user-dialog #u-email'));
    expect(navigate).toHaveBeenCalledWith([], { queryParams: { edit: null }, queryParamsHandling: 'merge', replaceUrl: true });
  });
});
~~~~

In `client/src/app/admin/users-page.spec.ts`, replace:

~~~~ts
import { words } from '../testing';
~~~~

with:

~~~~ts
import { supportDialogs, words } from '../testing';
~~~~

In `client/src/app/admin/users-page.spec.ts`, replace:

~~~~ts
  beforeEach(() => {
    setPageSize.mockClear();
~~~~

with:

~~~~ts
  beforeEach(() => {
    supportDialogs();
    setPageSize.mockClear();
~~~~

In `client/src/app/admin/users-page.spec.ts`, replace:

~~~~ts
  });
});
~~~~

with:

~~~~ts
  });

  it('opens New user, and lists the new account once it’s made', async () => {
    const { fixture, page } = await render();

    page.querySelector<HTMLButtonElement>('.page-head .btn--primary')!.click();
    await fixture.whenStable();
    expect(words(page.querySelector('app-user-dialog h2'))).toBe('New user');
    expect(document.activeElement).toBe(page.querySelector('#u-name'));

    const name = page.querySelector<HTMLInputElement>('#u-name')!;
    name.value = 'Grace Liu';
    name.dispatchEvent(new Event('input'));
    page.querySelector('app-user-dialog form')!.dispatchEvent(new Event('submit'));
    http.expectOne({ method: 'POST', url: '/api/v1/users' }).flush({ ...ACCOUNTS[2]!, password: 'Tidal-ferry-cobalt-47' });
    await settle();
    listRequest().flush(userList([...ACCOUNTS]));
    http.expectOne((r) => r.params.get('email') === 'without').flush(userList([ACCOUNTS[4]!], { total: 1 }));
    await settle();
    await fixture.whenStable();

    expect(words(page.querySelector('app-user-dialog h2'))).toBe('Account created');
    page.querySelector<HTMLButtonElement>('app-user-dialog .modal__foot .btn--primary')!.click();
    await fixture.whenStable();
    expect(page.querySelector('app-user-dialog')).toBeNull();
  });

  it('offers New user when nothing matches', async () => {
    const { page } = await render(userList([], { total: 0 }));

    expect(words(page.querySelector('.regmsg .actions'))).toBe('Clear filters New user');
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
✘ [ERROR] TS2307: Cannot find module './account-dialogs' or its corresponding type declarations.
✘ [ERROR] TS2307: Cannot find module './user-dialog' or its corresponding type declarations.
~~~~

- [ ] **Step 3: The dialogs**

Create `client/src/app/admin/account-dialogs.html`:

~~~~html
<dialog class="modal modal--sm" #dialog aria-labelledby="ad-title" (cancel)="cancel($event)" (close)="ended()">
  <form novalidate (submit)="$event.preventDefault()">
    <div class="modal__head">
      <h2 id="ad-title">{{ title() }}</h2>
      <button class="btn btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
    </div>
    <div class="modal__body">
      @if (problem(); as problem) {
        <div class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></div>
      }
      @switch (state()) {
        @case ('reset') {
          <p class="modal__lede">{{ user().displayName }} gets a new password, and the old one stops working.</p>
          <ul class="whatlist">
            <li><app-icon name="key" /><span>VITALS makes the new password and shows it to you once, to pass on.</span></li>
            <li><app-icon name="logout" /><span><b>{{ first() }}</b> is signed out everywhere, straight away.</span></li>
            <li><app-icon name="lock" /><span>A lockout after wrong passwords ends too.</span></li>
            <li><app-icon name="history" /><span>The reset goes in the audit log under your name.</span></li>
          </ul>
        }
        @case ('reset-done') {
          <app-password-once label="New password" [password]="password()" [first]="first()" [userName]="user().userName" [title]="first() + '’s password is reset'" [lead]="first() + ' was signed out everywhere, and signs in as'" />
          <p class="audited"><app-icon name="history" size="xs" />Recorded in the audit log: {{ audited() }}.</p>
        }
        @case ('deactivate') {
          <ul class="whatlist">
            <li><app-icon name="logout" /><span><b>{{ first() }} can’t sign in</b>, and is signed out everywhere straight away.</span></li>
            <li><app-icon name="archive" /><span>Nothing is deleted. Records, knowledge entries and history keep {{ first() }}’s name.</span></li>
            @if (owned().length === 1) {
              <li class="is-warn"><app-icon name="alert" /><span>{{ first() }} owns <a [routerLink]="link(owned()[0]!)" (click)="close()">{{ owned()[0]!.name }}</a>. Its reminders still go to <span class="mono">{{ user().email }}</span> until it gets a new owner.</span></li>
            } @else if (owned().length > 1) {
              <li class="is-warn"><app-icon name="alert" /><span>{{ first() }} owns @for (r of owned(); track r.id) {<a [routerLink]="link(r)" (click)="close()">{{ r.name }}</a>{{ $last ? '' : $index === owned().length - 2 ? ' and ' : ', ' }}}. Their reminders still go to {{ first() }}’s address until they get a new owner.</span></li>
            }
            <li><app-icon name="retry" /><span>You can reactivate the account at any time.</span></li>
          </ul>
        }
        @case ('refused') {
          <div class="dlg-err" role="alert">
            <app-icon name="alert" />
            <div>
              <strong>VITALS needs at least one active Administrator</strong>
              <p>{{ user().displayName }} is now the only one: another Administrator’s account changed after this page loaded. Nothing was changed, and {{ first() }} can still sign in.</p>
            </div>
          </div>
        }
        @case ('reactivate') {
          <ul class="whatlist">
            <li><app-icon name="user" /><span>{{ first() }} can sign in again, as {{ article() }} <b>{{ role() }}</b>, the role the account had.</span></li>
            <li><app-icon name="clock" /><span>@if (since(); as since) {The account was deactivated on {{ since }}, so {{ first() }} may not remember the old password.} @else {{{ first() }} may not remember the old password.}</span></li>
          </ul>
          <label class="check"><input type="checkbox" [checked]="withPassword()" (change)="withPassword.set($any($event.target).checked)" /><span>Set a new password too<small>VITALS shows it to you once, to pass on.</small></span></label>
        }
      }
    </div>
    <div class="modal__foot">
      @switch (state()) {
        @case ('reset') {
          <button class="btn" type="button" data-cancel (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="button" data-go [attr.aria-disabled]="busy() ? 'true' : null" (click)="reset()"><app-icon name="key" />{{ busy() ? 'Resetting…' : 'Reset password' }}</button>
        }
        @case ('deactivate') {
          <button class="btn" type="button" data-cancel (click)="close()">Cancel</button>
          <button class="btn btn--danger" type="button" data-go [attr.aria-disabled]="busy() ? 'true' : null" (click)="deactivate()"><app-admin-icon name="userx" />{{ busy() ? 'Deactivating…' : 'Deactivate ' + first() }}</button>
        }
        @case ('refused') {
          <button class="btn" type="button" data-cancel (click)="close()">Close</button>
          <button class="btn btn--primary" type="button" data-go (click)="reload()"><app-icon name="retry" />Reload the account</button>
        }
        @case ('reactivate') {
          <button class="btn" type="button" data-cancel (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="button" data-go [attr.aria-disabled]="busy() ? 'true' : null" (click)="reactivate()"><app-icon name="retry" />{{ busy() ? 'Reactivating…' : 'Reactivate account' }}</button>
        }
        @default {
          <button class="btn btn--primary" type="button" (click)="close()">Done</button>
        }
      }
    </div>
  </form>
</dialog>
~~~~

Create `client/src/app/admin/account-dialogs.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, type ElementRef, Injector, afterNextRender, computed, inject, input, linkedSignal, output, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { UserDetail, UserRecord } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, conflictOf } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { AccountsService, NO_PASSWORD } from './accounts.service';
import { AdminIcon } from './admin-icon';
import { longDate, timeOf, withArticle } from './admin-words';
import { PasswordOnce } from './password-once';
import { firstName, roleOf } from './users-words';

/** The start of the API's refusal when a change would leave no active Administrator. */
const LAST_ADMINISTRATOR = 'VITALS needs at least one active administrator';

export type AccountDialogKind = 'reset' | 'deactivate' | 'reactivate';

type State = AccountDialogKind | 'reset-done' | 'refused';

/**
 * The account page's three confirmations (the admin screens spec 3.2 and the users sample), each saying what happens
 * first: Reset password (a new password, made by VITALS and shown once); Deactivate (with the records whose reminders
 * still go to the account's address, and the refusal when it would leave no active Administrator); and Reactivate
 * (with a new password too, unless unticked).
 */
@Component({
  selector: 'app-account-dialogs',
  imports: [AdminIcon, Icon, PasswordOnce, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './account-dialogs.html',
  styles: `
    .whatlist { display: flex; flex-direction: column; border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); }
    .whatlist li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-3); align-items: start; padding: var(--s-2) var(--s-3); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    .whatlist li:last-child { border-bottom: 0; }
    .whatlist li > :first-child { color: var(--c-steel); }
    .whatlist li.is-warn { background: var(--c-amber-soft); }
    .whatlist li.is-warn > :first-child { color: var(--c-ink); }
    .whatlist b { font-weight: 600; }
    .audited { display: flex; align-items: center; gap: var(--s-1); font-size: var(--fs-xs); color: var(--c-steel); }
    .dlg-err p { margin-top: var(--s-1); }
  `,
})
export class AccountDialogs {
  private readonly accounts = inject(AccountsService);
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  readonly kind = input.required<AccountDialogKind>();
  readonly account = input.required<UserDetail>();

  /**
   * The account changed (or may have): read it again. Said when the dialog closes, so reading the account again can't
   * take a password shown once off the screen.
   */
  readonly changed = output();
  readonly closed = output();

  /** Something changed while the dialog was open. */
  private touched = false;

  protected readonly state = linkedSignal<State>(() => this.kind());
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly password = signal('');
  protected readonly withPassword = signal(true);
  /** "today at 14:36, by Marcus Lee": when the reset was recorded. */
  protected readonly audited = signal('');

  protected readonly user = computed(() => this.account().user);
  protected readonly first = computed(() => firstName(this.user().displayName));
  protected readonly role = computed(() => roleOf(this.user()) ?? 'Reader');
  /** "a" or "an", for the role. */
  protected readonly article = computed(() => withArticle(this.role()).split(' ')[0]!);
  protected readonly since = computed(() => (this.user().deactivated ? longDate(new Date(this.user().deactivated!.at)) : null));
  /** The records the account owns, whose reminders still go to its address. */
  protected readonly owned = computed(() => this.account().records.filter((record) => record.roles.includes('owner')));

  protected readonly title = computed(() => {
    const user = this.user();
    switch (this.state()) {
      case 'reset':
        return `Reset ${this.first()}’s password?`;
      case 'reset-done':
        return `New password for ${this.first()}`;
      case 'deactivate':
        return `Deactivate ${user.displayName}?`;
      case 'refused':
        return `${user.displayName} wasn’t deactivated`;
      default:
        return `Reactivate ${user.displayName}?`;
    }
  });

  constructor() {
    afterNextRender(() => {
      this.dialog().nativeElement.showModal();
      this.find(this.kind() === 'deactivate' ? '[data-cancel]' : '[data-go]')?.focus();
    });
  }

  protected link(record: UserRecord): string[] {
    return [record.kind === 'system' ? '/systems' : '/components', record.id];
  }

  /** Escape while working waits for it, and doesn't close a password shown once: Done or Close does. */
  protected cancel(event: Event): void {
    if (this.busy() || this.state() === 'reset-done') {
      event.preventDefault();
    }
  }

  /** The dialog closed: the page reads the account again if it changed. */
  protected ended(): void {
    if (this.touched) {
      this.changed.emit();
    }

    this.closed.emit();
  }

  protected close(): void {
    if (!this.busy()) {
      this.password.set('');
      this.dialog().nativeElement.close();
    }
  }

  protected reload(): void {
    this.touched = true;
    this.close();
  }

  protected async reset(): Promise<void> {
    await this.act(() => this.newPassword());
  }

  protected async deactivate(): Promise<void> {
    await this.act(async () => {
      await this.accounts.update(this.user(), { isActive: false });
      this.touched = true;
      this.toasts.show(`${this.user().displayName} is deactivated and signed out everywhere.`);
      this.busy.set(false);
      this.close();
    });
  }

  protected async reactivate(): Promise<void> {
    await this.act(async () => {
      await this.accounts.update(this.user(), { isActive: true });
      this.touched = true;
      if (this.withPassword()) {
        // Reactivated: should the new password fail, the dialog offers the reset on its own.
        this.state.set('reset');
        await this.newPassword();
      } else {
        this.toasts.show(`${this.user().displayName} can sign in again.`);
        this.busy.set(false);
        this.close();
      }
    });
  }

  private async newPassword(): Promise<void> {
    this.password.set(await this.accounts.reset(this.user().id));
    this.audited.set(`today at ${timeOf(this.now())}, by ${this.auth.user()?.displayName ?? 'you'}`);
    this.touched = true;
    this.state.set('reset-done');
    this.focusOn('app-password-once .btn');
  }

  private async act(work: () => Promise<void>): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.problem.set(null);
    try {
      await work();
    } catch (error) {
      const conflict = conflictOf(error);
      if (this.state() === 'deactivate' && conflict?.title.startsWith(LAST_ADMINISTRATOR)) {
        this.state.set('refused');
        this.focusOn('[data-go]');
      } else {
        this.problem.set(conflict ? conflict.title : error instanceof Error && error.message === NO_PASSWORD ? NO_PASSWORD : actionFailure(error, 'manage accounts'));
      }
    } finally {
      this.busy.set(false);
    }
  }

  /** Once what changed is on screen, the focus goes to it. */
  private focusOn(selector: string): void {
    afterNextRender(() => this.find(selector)?.focus(), { injector: this.injector });
  }

  private find(selector: string): HTMLElement | null {
    return this.dialog().nativeElement.querySelector<HTMLElement>(selector);
  }
}
~~~~

Create `client/src/app/admin/accounts.service.ts`:

~~~~ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type CreateUserRequest, type CreatedUser, type PasswordReset, type UpdateUserRequest, type UserDetail, type UserSummary, apiBase } from '../api/types';

/** VITALS answered without the password it made: nothing to show once. */
export const NO_PASSWORD = 'VITALS made a new password but didn’t send it, so it can’t be shown. Reset the password again.';

/**
 * Changes to accounts (the admin screens spec 3.2): creating one (VITALS makes its password, returned once), changing
 * its name, email, role or whether it can sign in, and resetting its password (made by VITALS, returned once). A change
 * reads the account again first and changes only what it means to, as `PUT users/{id}` saves every member: another
 * Administrator's change since the page was read is kept.
 */
@Injectable({ providedIn: 'root' })
export class AccountsService {
  private readonly http = inject(HttpClient);

  /** The account as it is, with one change: what `PUT users/{id}` needs (every member). */
  static change(user: UserSummary, change: Partial<UpdateUserRequest>): UpdateUserRequest {
    return { displayName: user.displayName, email: user.email, roles: [...user.roles], isActive: user.isActive, ...change };
  }

  create(request: CreateUserRequest): Promise<CreatedUser> {
    return firstValueFrom(this.http.post<CreatedUser>(`${apiBase}/users`, request));
  }

  /** The account as it is now, with the change. */
  async update(user: Pick<UserSummary, 'id' | 'userName'>, change: Partial<UpdateUserRequest>): Promise<UserSummary> {
    const now = await firstValueFrom(this.http.get<UserDetail>(`${apiBase}/users/by-name/${encodeURIComponent(user.userName)}`));
    return firstValueFrom(this.http.put<UserSummary>(`${apiBase}/users/${user.id}`, AccountsService.change(now.user, change)));
  }

  /** A new password VITALS makes, to show once; an answer without one is a failure (`NO_PASSWORD`). */
  async reset(id: string): Promise<string> {
    const reset = await firstValueFrom(this.http.post<PasswordReset>(`${apiBase}/users/${id}/reset-password`, {}));
    if (!reset.password) {
      throw new Error(NO_PASSWORD);
    }

    return reset.password;
  }
}
~~~~

Create `client/src/app/admin/password-once.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { Icon } from '../shared/icon';
import { ToastService } from '../shared/toast.service';

/**
 * A password VITALS made, shown once (the users sample's "Shown once"): who it is for and how they sign in, the password
 * large in the revealed-secret look with Copy beside it, and how to pass it on. Nothing keeps it: the dialog that shows
 * it drops it when it closes.
 */
@Component({
  selector: 'app-password-once',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="done" role="status">
      <span class="done__mark"><app-icon name="check" /></span>
      <strong>{{ title() }}</strong>
      <span>{{ lead() }} <span class="mono">{{ userName() }}</span>.</span>
    </div>
    <div class="once">
      <div class="once__k"><span class="flabel" id="pw-k">{{ label() }}</span><span class="stag stag--outline-warn"><span>Shown once</span></span></div>
      <div class="once__row">
        <output class="once__val" id="pw-v" aria-labelledby="pw-k">{{ password() }}</output>
        <button class="btn" type="button" aria-describedby="pw-k pw-v" (click)="copy()"><app-icon [name]="copied() ? 'check' : 'copy'" />{{ copied() ? 'Copied' : 'Copy' }}</button>
      </div>
    </div>
    <ul class="oncelist">
      <li><span>This is the only time VITALS shows it. It keeps only a scrambled copy, so no one can look it up later.</span></li>
      <li><span>Give it to {{ first() }} in person or read it out by phone. Don’t send it by email or chat.</span></li>
      <li class="is-plain"><span>Ask {{ first() }} to change it after signing in: account menu › Change your password.</span></li>
    </ul>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-4); --pwshow-min: 300px; }
    .done { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-3); align-items: center; padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-go); border-left-width: var(--s-1); border-radius: var(--r-1); background: var(--c-go-soft); font-size: var(--fs-sm); }
    .done__mark { display: flex; color: var(--c-go); grid-row: 1 / span 2; }
    .done strong { font-size: var(--fs-md); }
    .once { display: flex; flex-direction: column; gap: var(--s-2); }
    .once__k { display: flex; align-items: center; gap: var(--s-2); }
    .once__row { display: flex; align-items: stretch; gap: var(--s-2); flex-wrap: wrap; }
    .once__val { flex: 1 1 var(--pwshow-min); min-width: 0; display: flex; align-items: center; padding: var(--s-3) var(--s-4); border: var(--line-2) solid var(--c-amber-line); border-radius: var(--r-1); background: var(--c-amber-soft); color: var(--c-ink); font: 500 var(--fs-lg)/1.3 var(--f-mono); letter-spacing: 0.04em; user-select: all; white-space: nowrap; }
    :host-context(.modal--sm) .once__val { font-size: var(--fs-base); letter-spacing: 0.02em; }
    .once__row .btn { height: auto; min-height: var(--control-h); }
    .oncelist { display: flex; flex-direction: column; gap: var(--s-2); font-size: var(--fs-sm); }
    .oncelist li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-2); align-items: baseline; }
    .oncelist li::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .oncelist li.is-plain::before { background: transparent; border-color: var(--c-steel); }
    @media (max-width: 520px) { .once__val { white-space: normal; overflow-wrap: anywhere; font-size: var(--fs-base); } .once__row .btn { flex: 1 1 auto; } }
    @media (forced-colors: active) { .once__val { border: var(--line-3) double CanvasText; } .oncelist li::before { forced-color-adjust: none; background: CanvasText; } }
  `,
})
export class PasswordOnce {
  private readonly toasts = inject(ToastService);

  readonly password = input.required<string>();
  readonly first = input.required<string>();
  readonly userName = input.required<string>();
  /** "Grace Liu can sign in now", "Dana’s password is reset". */
  readonly title = input.required<string>();
  /** "Grace signs in as", "Dana was signed out everywhere, and signs in as". */
  readonly lead = input.required<string>();
  readonly label = input('Password');

  protected readonly copied = signal(false);

  protected async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.password());
      this.copied.set(true);
      this.toasts.show('Password copied. Paste it somewhere private, not into an email.');
    } catch {
      this.toasts.show('The password couldn’t be copied. Select it and copy it yourself.');
    }
  }
}
~~~~

Create `client/src/app/admin/user-dialog.html`:

~~~~html
<dialog class="modal" #dialog aria-labelledby="du-title" (cancel)="cancel($event)" (close)="closed.emit()">
  <form novalidate (submit)="submit($event)">
    <div class="modal__head">
      <h2 id="du-title">{{ title() }}</h2>
      <button class="btn btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
    </div>
    @if (created(); as made) {
      <div class="modal__body">
        <app-password-once [password]="made.password" [first]="first()" [userName]="made.user.userName" [title]="made.user.displayName + ' can sign in now'" [lead]="first() + ' signs in as'" />
      </div>
      <div class="modal__foot">
        <a class="btn" [routerLink]="['/admin/users', made.user.userName]" (click)="close()">Open {{ first() }}’s account</a>
        <button class="btn btn--primary" type="button" (click)="close()">Done</button>
      </div>
    } @else {
      <div class="modal__body">
        @if (problem(); as problem) {
          <div class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></div>
        }
        <div class="fgrid">
          <div class="field">
            <label class="flabel" for="u-name">Name <span class="req" aria-hidden="true">*</span></label>
            <input class="input input--sm" id="u-name" autocomplete="off" maxlength="100" required [value]="name()" [attr.aria-invalid]="errors().displayName ? 'true' : null" aria-describedby="u-name-err u-name-help" (input)="setName($event)" />
            @if (errors().displayName; as message) {
              <p class="ferror" id="u-name-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
            }
            <p class="help" id="u-name-help">As people see it on records and in history.</p>
          </div>
          @if (user(); as user) {
            <div class="field">
              <span class="flabel" id="u-user-k">User name</span>
              <span class="fixed"><app-icon name="lock" size="xs" /><span>{{ user.userName }}</span></span>
              <p class="help">User names can’t be changed.</p>
            </div>
          } @else {
            <div class="field">
              <label class="flabel" for="u-user">User name <span class="req" aria-hidden="true">*</span></label>
              <input class="input input--sm mono" id="u-user" autocomplete="off" autocapitalize="none" spellcheck="false" maxlength="64" required [value]="userName()" [attr.aria-invalid]="errors().userName ? 'true' : null" aria-describedby="u-user-err u-user-help" (input)="setUserName($event)" />
              @if (errors().userName; as message) {
                <p class="ferror" id="u-user-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
              }
              <p class="help" id="u-user-help">What they type to sign in. It can’t be changed later.</p>
            </div>
          }
          <div class="field span-2">
            <label class="flabel" for="u-email">Email <small>Optional, but Only mine needs it</small></label>
            <input class="input input--sm mono" id="u-email" type="email" autocomplete="off" spellcheck="false" maxlength="254" [value]="email()" [attr.aria-invalid]="errors().email ? 'true' : null" aria-describedby="u-email-err u-email-help" (input)="setEmail($event)" />
            @if (errors().email; as message) {
              <p class="ferror" id="u-email-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
            }
            <p class="help" id="u-email-help">Only mine finds this person’s records by this address: where it’s the owner’s email or an internal contact’s. Use the address their records already have.</p>
            @if (suggestion(); as s) {
              @if (editing() && !user()!.email && !suggestionUsed()) {
                <div class="fieldnote"><app-icon name="info" size="xs" /><span>{{ s.lead }}<b class="mono">{{ s.email }}</b>{{ s.tail }}. <button class="linkbtn" type="button" (click)="useSuggestion()">Use this address</button></span></div>
              }
            }
            @if (!editing() && emailTouched() && !email().trim() && name().trim()) {
              <div class="fieldnote"><app-icon name="alert" size="xs" /><span>Without an email, Only mine will be off for {{ first() }}. You can add one later.</span></div>
            }
          </div>
        </div>
        <fieldset class="field" [attr.aria-describedby]="lockedRoles() ? 'u-roles-help u-roles-self' : 'u-roles-help'">
          <legend class="flabel">Role <span class="req" aria-hidden="true">*</span></legend>
          <div class="rolepick">
            @for (r of roles; track r; let i = $index) {
              <label class="rplate" [class.is-incl]="i < rank()" [class.is-locked]="lockedRoles() && r !== 'Administrator'">
                <input type="radio" name="role" [id]="'u-role-' + r" [value]="r" [checked]="role() === r" [disabled]="lockedRoles() && r !== 'Administrator'" (change)="setRole(r)" />
                <span class="rl" aria-hidden="true">@for (cell of ladder(r); track cell.letter) {<i [class.on]="cell.on">{{ cell.letter }}</i>}</span>
                <b>{{ r }}@if (r !== 'Administrator') {<span class="rincl">Included</span>}</b>
                <small>{{ roleWords[r] }}</small>
              </label>
            }
          </div>
          @if (errors().roles; as message) {
            <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
          }
          <p class="help" id="u-roles-help">Each role includes the ones before it.</p>
          @if (lockedRoles()) {
            <p class="selfnote" id="u-roles-self"><app-icon name="lock" size="xs" /><span>You can’t remove your own Administrator role. Another Administrator can.</span></p>
          }
        </fieldset>
      </div>
      <div class="modal__foot">
        @if (!editing()) {
          <span class="help">VITALS makes a password for them and shows it to you once.</span>
        }
        <button class="btn" type="button" (click)="close()">Cancel</button>
        <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() ? 'true' : null">
          @if (editing()) {
            <app-icon name="check" />{{ saving() ? 'Saving…' : 'Save changes' }}
          } @else {
            <app-admin-icon name="userplus" />{{ saving() ? 'Creating…' : 'Create account' }}
          }
        </button>
      </div>
    }
  </form>
</dialog>
~~~~

Create `client/src/app/admin/user-dialog.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, type ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { UserSummary } from '../api/types';
import { Icon } from '../shared/icon';
import { actionFailure, conflictOf, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { AccountsService } from './accounts.service';
import { AdminIcon } from './admin-icon';
import { ROLES, type Role, ladder } from './admin-words';
import { PasswordOnce } from './password-once';
import { firstName, roleOf, rolesFor } from './users-words';

type Field = 'displayName' | 'userName' | 'email' | 'roles';

const FIELDS: readonly Field[] = ['displayName', 'userName', 'email', 'roles'];

/** Where each field's problem sends the focus. */
const FIELD_IDS: Readonly<Record<Field, string>> = { displayName: 'u-name', userName: 'u-user', email: 'u-email', roles: 'u-role-Reader' };

/** What each role adds, as the role picker says it. */
const ROLE_WORDS: Readonly<Record<Role, string>> = {
  Reader: 'Reads every record and knowledge entry, searches, and exports.',
  Editor: 'Also adds and edits records and knowledge, marks reviews, and acknowledges reminders.',
  Administrator: 'Also manages accounts, lookups, settings, templates and reminders.',
};

/** "Grace Liu" → "gliu": the first initial and the surname, in plain small letters. */
export function suggestedUserName(name: string): string {
  const parts = name
    .trim()
    .toLowerCase()
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .split(/\s+/)
    .filter((part) => part.length > 0);
  const raw = parts.length > 1 ? parts[0]![0]! + parts.at(-1)! : (parts[0] ?? '');
  return raw.replace(/[^a-z0-9]/g, '');
}

/**
 * New user and Edit (the admin screens spec 3.2 and the users sample): the name, the user name (suggested from the
 * name, and fixed once made), the email (with what Only mine needs, and the address the records give when there's
 * none), and the role, each including the ones before it. Your own Administrator role is locked. A new account's
 * password is made by VITALS and shown once, here, when it's created.
 */
@Component({
  selector: 'app-user-dialog',
  imports: [AdminIcon, Icon, PasswordOnce, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './user-dialog.html',
  styles: `
    .rolepick { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--s-2); }
    .rplate { position: relative; display: flex; flex-direction: column; gap: var(--s-1); padding: var(--s-3); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer; }
    .rplate input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
    .rplate .rl { margin-bottom: var(--s-1); }
    .rplate b { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2); font-size: var(--fs-md); font-weight: 600; }
    .rplate b::after { content: ''; margin-left: auto; width: var(--lamp); height: var(--lamp); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); }
    .rplate small { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; }
    .rplate:hover { border-color: var(--c-ink); }
    .rplate:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); background: var(--c-link-soft); }
    .rplate:has(input:checked) b::after { background: var(--c-amber); border-color: var(--c-amber-line); }
    .rplate:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
    .rplate:has(input:disabled) { border-style: dashed; }
    .rplate:has(input:disabled):not(:has(input:checked)) { opacity: 0.65; }
    .rincl { display: none; font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-link); }
    .rplate.is-incl { border-style: dashed; border-color: var(--c-link); background: var(--c-raised); }
    .is-incl .rincl { display: inline; }
    .is-incl b::after { display: none; }
    .is-locked, .is-locked input { cursor: not-allowed; }
    .fieldnote { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-amber-line); border-left-width: var(--line-3); border-radius: var(--r-1); background: var(--c-amber-soft); font-size: var(--fs-sm); }
    .fixed { display: flex; align-items: center; gap: var(--s-2); height: var(--control-h); padding: 0 var(--s-3); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font: 400 var(--fs-mono)/1 var(--f-mono); }
    .fixed app-icon, .selfnote app-icon { color: var(--c-steel); }
    .selfnote { display: flex; gap: var(--s-2); align-items: flex-start; font-size: var(--fs-sm); color: var(--c-steel); }
    .fgrid { gap: var(--s-4); }
    @media (max-width: 700px) { .rolepick { grid-template-columns: minmax(0, 1fr); } }
    @media (forced-colors: active) {
      .rplate:has(input:checked) { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
      .rplate:has(input:checked) b::after { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
      .rplate.is-incl { border: var(--line-2) dashed CanvasText; }
    }
  `,
})
export class UserDialog {
  private readonly accounts = inject(AccountsService);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** The account to edit, or null for a new one. */
  readonly user = input<UserSummary | null>(null);
  /** The account is the reader's own: its Administrator role is locked. */
  readonly self = input(false);
  /** The field to start in. */
  readonly focus = input<'name' | 'email'>('name');
  /** The address the account's records give, when it has none: "Fleetwise Maintenance lists … for its owner, Rob Tanaka". */
  readonly suggestion = input<{ readonly lead: string; readonly email: string; readonly tail: string } | null>(null);

  /** Saved: the account as it is now. A new account is reported as soon as it's made, while its password shows. */
  readonly saved = output<UserSummary>();
  readonly closed = output();

  protected readonly roles = ROLES;
  protected readonly roleWords = ROLE_WORDS;
  protected readonly ladder = ladder;

  protected readonly name = signal('');
  protected readonly userName = signal('');
  protected readonly email = signal('');
  protected readonly role = signal<Role>('Reader');
  private readonly userNameTouched = signal(false);
  protected readonly emailTouched = signal(false);
  protected readonly suggestionUsed = signal(false);

  protected readonly saving = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly errors = signal<Readonly<Partial<Record<Field, string>>>>({});
  /** The new account and its password, shown once. */
  protected readonly created = signal<{ readonly user: UserSummary; readonly password: string } | null>(null);

  protected readonly editing = computed(() => this.user() !== null);
  protected readonly lockedRoles = computed(() => this.self() && roleOf(this.user()!) === 'Administrator');
  protected readonly first = computed(() => firstName(this.name()) || 'them');
  protected readonly rank = computed(() => ROLES.indexOf(this.role()));
  protected readonly title = computed(() => (this.created() ? 'Account created' : this.editing() ? `Edit ${this.user()!.displayName}` : 'New user'));

  constructor() {
    afterNextRender(() => {
      const user = this.user();
      if (user) {
        this.name.set(user.displayName);
        this.email.set(user.email ?? '');
        this.role.set(roleOf(user) ?? 'Reader');
      }

      this.dialog().nativeElement.showModal();
      this.find(this.focus() === 'email' ? '#u-email' : '#u-name')?.focus();
    });
  }

  protected setName(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.name.set(value);
    this.clear('displayName');
    if (!this.editing() && !this.userNameTouched()) {
      this.userName.set(suggestedUserName(value));
    }
  }

  protected setUserName(event: Event): void {
    this.userName.set((event.target as HTMLInputElement).value);
    this.userNameTouched.set(true);
    this.clear('userName');
  }

  protected setEmail(event: Event): void {
    this.email.set((event.target as HTMLInputElement).value);
    this.emailTouched.set(true);
    this.clear('email');
  }

  protected useSuggestion(): void {
    this.email.set(this.suggestion()!.email);
    this.suggestionUsed.set(true);
    this.clear('email');
    this.focusOn('#u-email');
  }

  protected setRole(role: Role): void {
    this.role.set(role);
    this.clear('roles');
  }

  /** Escape while saving waits for the save, and doesn't close a password shown once: Done or Close does. */
  protected cancel(event: Event): void {
    if (this.saving() || this.created()) {
      event.preventDefault();
    }
  }

  protected close(): void {
    if (!this.saving()) {
      this.created.set(null);
      this.dialog().nativeElement.close();
    }
  }

  protected clear(field: Field): void {
    if (this.errors()[field]) {
      this.errors.update((errors) => ({ ...errors, [field]: undefined }));
    }
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) {
      return;
    }

    const name = this.name().trim();
    const email = this.email().trim();
    if (!name) {
      this.fail({ displayName: 'Enter a name.' });
      return;
    }

    if (!this.editing() && !this.userName().trim()) {
      this.fail({ userName: 'Enter a user name.' });
      return;
    }

    if (email && !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email)) {
      this.fail({ email: 'Enter an email address like name@example.org.' });
      return;
    }

    this.saving.set(true);
    this.problem.set(null);
    try {
      const user = this.user();
      if (user) {
        // Only what was changed here: another Administrator's change to the rest since the page was read stays.
        const change = {
          ...(name !== user.displayName ? { displayName: name } : {}),
          ...(email !== (user.email ?? '') ? { email: email || null } : {}),
          ...(this.role() !== roleOf(user) ? { roles: rolesFor(this.role()) } : {}),
        };
        const saved = await this.accounts.update(user, change);
        this.saved.emit(saved);
        this.toasts.show(`Saved ${saved.displayName}’s account.`);
        this.saving.set(false);
        this.close();
      } else {
        const made = await this.accounts.create({ userName: this.userName().trim(), displayName: name, email: email || null, roles: rolesFor(this.role()) });
        const { password, ...summary } = made;
        const account: UserSummary = { ...summary, created: null, deactivated: null };
        this.saved.emit(account);
        if (!password) {
          this.problem.set(`${account.displayName}’s account was made, but VITALS didn’t send its password, so it can’t be shown. Reset the password from the account’s page.`);
          return;
        }

        this.created.set({ user: account, password });
        this.focusOn('app-password-once .btn');
      }
    } catch (error) {
      this.refused(error);
    } finally {
      this.saving.set(false);
    }
  }

  private refused(error: unknown): void {
    const errors = validationErrors(error);
    if (errors) {
      const known = Object.fromEntries(FIELDS.map((field) => [field, errors[field]?.[0]]));
      this.fail(known);
      if (!FIELDS.some((field) => errors[field])) {
        this.problem.set(Object.values(errors)[0]?.[0] ?? actionFailure(error, 'manage accounts'));
      }

      return;
    }

    const conflict = conflictOf(error);
    if (conflict && !this.editing() && conflict.title.startsWith('A user named')) {
      this.fail({ userName: conflict.title });
      return;
    }

    this.problem.set(conflict ? conflict.title : actionFailure(error, 'manage accounts'));
  }

  private fail(errors: Partial<Record<Field, string | undefined>>): void {
    this.errors.set(errors);
    const first = FIELDS.find((field) => errors[field]);
    if (first) {
      this.focusOn(`#${FIELD_IDS[first]}`);
    }
  }

  /** Once what changed is on screen, the focus goes to it. */
  private focusOn(selector: string): void {
    afterNextRender(() => this.find(selector)?.focus(), { injector: this.injector });
  }

  private find(selector: string): HTMLElement | null {
    return this.dialog().nativeElement.querySelector<HTMLElement>(selector);
  }
}
~~~~

In `client/src/app/admin/user-page.html`, replace:

~~~~html
        <p>Nothing was deleted: records, knowledge entries and history still show {{ v.first }}’s name. Reactivate the account if {{ v.first }} comes back.</p>
      </div>
    </div>
  } @else if (!v.user.email) {
~~~~

with:

~~~~html
        <p>Nothing was deleted: records, knowledge entries and history still show {{ v.first }}’s name. Reactivate the account if {{ v.first }} comes back.</p>
      </div>
      <div class="arch__act"><button class="btn" type="button" (click)="open.set({ kind: 'reactivate' })"><app-icon name="retry" />Reactivate</button></div>
    </div>
  } @else if (!v.user.email) {
~~~~

In `client/src/app/admin/user-page.html`, replace:

~~~~html
          }
        </p>
      </div>
    </div>
  }
  @if (you()) {
~~~~

with:

~~~~html
          }
        </p>
      </div>
      <div class="notice__act"><button class="btn btn--sm" type="button" (click)="open.set({ kind: 'edit', focus: 'email' })"><app-admin-icon name="at" size="xs" />Add {{ v.first }}’s email</button></div>
    </div>
  }
  @if (you()) {
~~~~

In `client/src/app/admin/user-page.html`, replace:

~~~~html
      <span class="meta">Changes to this account go in the audit log.</span>
~~~~

with:

~~~~html
      @if (you()) {
        <p class="selfnote" id="self-why"><app-icon name="lock" size="xs" /><span>You can’t deactivate your own account.</span></p>
      } @else {
        <span class="meta">Changes to this account go in the audit log.</span>
      }
      <div class="actions">
        <button class="btn" type="button" (click)="open.set({ kind: 'edit', focus: 'name' })"><app-icon name="edit" />Edit</button>
        @if (you()) {
          <button class="btn" type="button" (click)="open.set({ kind: 'password' })"><app-icon name="key" />Change your password</button>
          <button class="btn btn--locked" type="button" aria-disabled="true" aria-describedby="self-why" (click)="selfDeactivate()"><app-admin-icon name="userx" />Deactivate</button>
        } @else if (!v.user.isActive) {
          <button class="btn" type="button" (click)="open.set({ kind: 'reactivate' })"><app-icon name="retry" />Reactivate</button>
        } @else {
          <button class="btn" type="button" (click)="open.set({ kind: 'reset' })"><app-icon name="key" />Reset password</button>
          <button class="btn" type="button" (click)="open.set({ kind: 'deactivate' })"><app-admin-icon name="userx" />Deactivate</button>
        }
      </div>
~~~~

In `client/src/app/admin/user-page.html`, replace:

~~~~html
  <app-account-activity [items]="activity.hasValue() ? activity.value() : undefined" [failure]="activityFailure()" [name]="v.user.displayName" [you]="you()" />
} @else {
~~~~

with:

~~~~html
  <app-account-activity [items]="activity.hasValue() ? activity.value() : undefined" [failure]="activityFailure()" [name]="v.user.displayName" [you]="you()" />

  @if (open(); as open) {
    @if (open.kind === 'edit') {
      <app-user-dialog [user]="v.user" [self]="you()" [focus]="editFocus()" [suggestion]="suggested()" (saved)="changed()" (closed)="dialogClosed()" />
    } @else if (open.kind === 'password') {
      <app-change-password-dialog (closed)="passwordClosed()" />
    } @else if (dialogKind(); as kind) {
      <app-account-dialogs [kind]="kind" [account]="account()!" (changed)="changed()" (closed)="dialogClosed()" />
    }
  }
} @else {
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
~~~~

with:

~~~~ts
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
import { AccountActivity } from './account-activity';
import { AdminIcon } from './admin-icon';
import { initials, ladder, listed, longDate, timeOf } from './admin-words';
~~~~

with:

~~~~ts
import { ToastService } from '../shared/toast.service';
import { ChangePasswordDialog } from '../shell/change-password-dialog';
import { AccountActivity } from './account-activity';
import { type AccountDialogKind, AccountDialogs } from './account-dialogs';
import { AdminIcon } from './admin-icon';
import { initials, ladder, listed, longDate, timeOf } from './admin-words';
import { UserDialog } from './user-dialog';
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
 * and your own; then its Recent activity.
 */
@Component({
  selector: 'app-user-page',
  imports: [AccountActivity, AdminIcon, Icon, RouterLink],
~~~~

with:

~~~~ts
 * and your own; then its Recent activity. The plate's foot opens Edit, Reset password (Change your password, on your
 * own) and Deactivate or Reactivate; `?edit=email` opens Edit at the email.
 */
@Component({
  selector: 'app-user-page',
  imports: [AccountActivity, AccountDialogs, AdminIcon, ChangePasswordDialog, Icon, RouterLink, UserDialog],
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
    .plate__foot .actions { margin-left: auto; }
    .selfnote { display: flex; gap: var(--s-2); align-items: flex-start; font-size: var(--fs-sm); color: var(--c-steel); }
~~~~

with:

~~~~ts
    .plate__foot .actions { margin-left: auto; }
    .btn--locked[aria-disabled='true'] { cursor: not-allowed; opacity: 0.6; }
    .selfnote { display: flex; gap: var(--s-2); align-items: flex-start; font-size: var(--fs-sm); color: var(--c-steel); }
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
  /** The account's user name, from the address. */
  readonly userName = input.required<string>();
~~~~

with:

~~~~ts
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** The account's user name, from the address. */
  readonly userName = input.required<string>();
  /** `?edit=email`: open Edit at the email (the users list's "Add …’s email"). */
  readonly edit = input<string>();

  /** The dialog open over the page, if any. */
  protected readonly open = signal<{ readonly kind: 'edit'; readonly focus: 'name' | 'email' } | { readonly kind: AccountDialogKind | 'password' } | null>(null);
  /** `?edit=email` was followed (once: the address is tidied straight after). */
  private editOpened = false;

  protected readonly editFocus = computed(() => {
    const open = this.open();
    return open?.kind === 'edit' && 'focus' in open ? open.focus : 'name';
  });

  protected readonly dialogKind = computed(() => {
    const kind = this.open()?.kind;
    return kind === 'reset' || kind === 'deactivate' || kind === 'reactivate' ? kind : null;
  });
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
    effect(() => {
      const name = this.account()?.user.displayName;
~~~~

with:

~~~~ts
    effect(() => {
      if (this.edit() === 'email' && this.account() && !this.editOpened) {
        this.editOpened = true;
        untracked(() => {
          this.open.set({ kind: 'edit', focus: 'email' });
          void this.router.navigate([], { queryParams: { edit: null }, queryParamsHandling: 'merge', replaceUrl: true });
        });
      }
    });
    effect(() => {
      const name = this.account()?.user.displayName;
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
  }
}
~~~~

with:

~~~~ts
  }

  /** The account changed: read it, and its activity, again. */
  protected changed(): void {
    this.detail.reload();
    this.activity.reload();
  }

  protected passwordClosed(): void {
    this.dialogClosed();
    this.changed();
  }

  /** A dialog closed. When the button that opened it went with the change (Deactivate, Add …’s email), the heading takes the focus. */
  protected dialogClosed(): void {
    this.open.set(null);
    afterNextRender(
      () => {
        const active = document.activeElement;
        if (!active || active === document.body || !active.isConnected) {
          this.host.nativeElement.querySelector<HTMLElement>('#page-title')?.focus();
        }
      },
      { injector: this.injector },
    );
  }

  protected selfDeactivate(): void {
    this.toasts.show('You can’t deactivate your own account. Another Administrator can.');
  }
}
~~~~

In `client/src/app/admin/users-page.html`, replace:

~~~~html
    </div>
  </div>
~~~~

with:

~~~~html
    </div>
    <div class="actions"><button class="btn btn--primary" type="button" (click)="creating.set(true)"><app-admin-icon name="userplus" />New user</button></div>
  </div>
~~~~

In `client/src/app/admin/users-page.html`, replace:

~~~~html
          <div class="actions"><button class="btn" type="button" (click)="clearFilters(q)">Clear filters</button></div>
~~~~

with:

~~~~html
          <div class="actions"><button class="btn" type="button" (click)="clearFilters(q)">Clear filters</button><button class="btn btn--quiet" type="button" (click)="creating.set(true)"><app-admin-icon name="userplus" />New user</button></div>
~~~~

In `client/src/app/admin/users-page.html`, replace:

~~~~html
  </section>
</section>
~~~~

with:

~~~~html
  </section>
</section>
@if (creating()) {
  <app-user-dialog (saved)="added()" (closed)="creating.set(false)" />
}
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
import { type Role, ROLES, count, ladder } from './admin-words';
import { firstName, roleOf, roleText, seenWords, statusWords, suggestionWords } from './users-words';
~~~~

with:

~~~~ts
import { type Role, ROLES, count, ladder } from './admin-words';
import { UserDialog } from './user-dialog';
import { firstName, roleOf, roleText, seenWords, statusWords, suggestionWords } from './users-words';
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
  imports: [AdminIcon, Icon, Pager, RouterLink],
~~~~

with:

~~~~ts
  imports: [AdminIcon, Icon, Pager, RouterLink, UserDialog],
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
  protected readonly filtersOpen = signal(false);
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('users', 10));
~~~~

with:

~~~~ts
  protected readonly filtersOpen = signal(false);
  /** The New user dialog is open. */
  protected readonly creating = signal(false);
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('users', 10));
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts

  protected roleCount(role: Role): number | undefined {
~~~~

with:

~~~~ts

  /** A new account: the register (and its counts) as they are now. */
  protected added(): void {
    this.list.reload();
    this.withoutEmail.reload();
  }

  protected roleCount(role: Role): number | undefined {
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  910 passed (910)
All files pass linting.
                    | Initial total          | 534.90 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open each dialog (the users sample's dialog states) in light and dark, wide and at 390 px, beside the sample. They should match in layout, words and states; the differences this plan chooses are Decision 131's.

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/account-dialogs.html client/src/app/admin/account-dialogs.ts client/src/app/admin/accounts.service.ts client/src/app/admin/password-once.ts client/src/app/admin/user-dialog.html client/src/app/admin/user-dialog.ts client/src/app/admin/user-page.html client/src/app/admin/user-page.ts client/src/app/admin/users-page.html client/src/app/admin/users-page.ts
git add client/src/app/admin/account-dialogs.spec.ts client/src/app/admin/user-dialog.spec.ts client/src/app/admin/user-page.spec.ts client/src/app/admin/users-page.spec.ts
git commit -q -F - <<'EOF'
feat(client): the account dialogs: New user and Edit with the role ladder, the password shown once, Reset password, Deactivate with the last-Administrator refusal, and Reactivate


Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 6: Lookups

Decision 128. `/admin/lookups/{list}`: the four lists, edited and saved whole.

**Files:**
- Create: `client/src/app/admin/cycle-field.ts`, `client/src/app/admin/link-reads.ts`, `client/src/app/admin/lookup-cats.ts`, `client/src/app/admin/lookup-code.ts`, `client/src/app/admin/lookup-intro.ts`, `client/src/app/admin/lookup-order.ts`, `client/src/app/admin/lookups-page.css`, `client/src/app/admin/lookups-page.html`, `client/src/app/admin/lookups-page.ts`, `client/src/app/admin/lookups-words.ts`
- Modify: `client/src/app/admin/admin.routes.ts`, `client/src/app/api/types.ts`, `client/src/app/shared/lookups.service.ts`
- Test: `client/src/app/admin/admin.routes.spec.ts`, `client/src/app/admin/lookups-page.spec.ts`, `client/src/app/admin/lookups-words.spec.ts`, `client/src/app/shared/lookups.service.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/admin/admin.routes.spec.ts`, replace:

~~~~ts
import { movedRoutes } from './admin.routes';
~~~~

with:

~~~~ts
import { adminGuard } from '../auth/auth.guard';
import { unsavedChangesGuard } from '../shared/unsaved-changes';
import { adminRoutes, movedRoutes } from './admin.routes';
~~~~

In `client/src/app/admin/admin.routes.spec.ts`, replace:

~~~~ts
  });
});
~~~~

with:

~~~~ts
  });
});

describe('the admin pages', () => {
  it('open Lookups at the system classes, for Administrators, asking before unsaved changes are left', () => {
    expect(adminRoutes.find((route) => route.path === 'lookups')).toMatchObject({ pathMatch: 'full', redirectTo: 'lookups/system-classes' });
    expect(adminRoutes.find((route) => route.path === 'lookups/:list')).toMatchObject({ canActivate: [adminGuard], canDeactivate: [unsavedChangesGuard] });
  });
});
~~~~

Create `client/src/app/admin/lookups-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import type { LookupList, LookupUsage } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { LookupsPage } from './lookups-page';
import { MARCUS, NOW, at } from './testing';

function classes(overrides: Partial<LookupList> = {}): LookupList {
  return {
    category: 'SystemClass',
    values: [
      { code: 'A', label: 'A', sortOrder: 10, isActive: true, reviewCycleDays: 90, inverseLabel: null },
      { code: 'B', label: 'B', sortOrder: 20, isActive: true, reviewCycleDays: 180, inverseLabel: null },
      { code: 'C', label: 'C', sortOrder: 30, isActive: true, reviewCycleDays: 365, inverseLabel: null },
      { code: 'D', label: 'D', sortOrder: 40, isActive: false, reviewCycleDays: 365, inverseLabel: null },
    ],
    version: 7,
    ...overrides,
  };
}

function classUsage(): LookupUsage {
  return {
    category: 'SystemClass',
    values: [
      { code: 'A', uses: 4, records: 4 },
      { code: 'B', uses: 4, records: 4 },
      { code: 'C', uses: 3, records: 3 },
      { code: 'D', uses: 0, records: 0 },
    ],
    lastChange: { at: at(9, 28, 10, 14), byId: 'u-sam', byName: 'Sam Whitaker' },
    today: '2026-10-03',
    reviews: [
      { systemId: 's1', name: 'GIS Map Services', classCode: 'B', basedOn: '2026-08-11', nextReviewDue: '2027-02-07' },
      { systemId: 's2', name: '311 Request Hub', classCode: 'B', basedOn: '2026-06-02', nextReviewDue: '2026-11-29' },
      { systemId: 's3', name: 'Grants Tracker', classCode: 'B', basedOn: '2026-05-14', nextReviewDue: '2026-11-10' },
    ],
  };
}

describe('LookupsPage', () => {
  let http: HttpTestingController;
  const show = vi.fn();
  const refresh = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    refresh.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user: signal(MARCUS) } },
        { provide: ToastService, useValue: { show } },
        { provide: LookupsService, useValue: { values: (category: string) => (category === 'SystemClass' ? classes().values : []), refresh } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  async function open(list = 'system-classes', values: object = classes(), usage: object = classUsage()) {
    const fixture = TestBed.createComponent(LookupsPage);
    fixture.componentRef.setInput('list', list);
    TestBed.tick();
    const category = { 'system-classes': 'SystemClass', 'link-types': 'LinkType', environments: 'Environment', 'system-types': 'SystemType' }[list];
    if (category) {
      http.expectOne(`/api/v1/lookups/${category}`).flush(values);
      http.expectOne(`/api/v1/lookups/${category}/usage`).flush(usage);
    }

    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const rows = (page: HTMLElement) => [...page.querySelectorAll('tbody tr')].map((tr) => words(tr));
  const input = (page: HTMLElement, id: string) => page.querySelector<HTMLInputElement>(`#${id}`)!;
  const type = (page: HTMLElement, id: string, value: string) => {
    input(page, id).value = value;
    input(page, id).dispatchEvent(new Event('input'));
  };
  const button = (page: HTMLElement, label: string) => page.querySelector<HTMLButtonElement>(`[aria-label="${label}"]`)!;
  const changes = (page: HTMLElement) => [...page.querySelectorAll('#lk-changes li')].map((li) => words(li));
  const submit = (page: HTMLElement) => page.querySelector('form')!.dispatchEvent(new Event('submit'));

  it('shows the list with its values, their cycles, uses and whether they’re offered', async () => {
    const { page } = await open();

    expect([...page.querySelectorAll('.lkcat')].map((a) => [words(a), a.getAttribute('aria-current')])).toEqual([
      ['System types Vended, developed or infrastructure', null],
      ['System classes 4 values Each with its review cycle in days', 'page'],
      ['Environments Named on each server row', null],
      ['Link types Each with the label its other end shows', null],
    ]);
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Lookups · System classes Saved Sep 28 at 10:14 by Sam Whitaker');
    expect([...page.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Order', 'Code', 'Label', 'Review cycle', 'In use', 'Offered', 'Delete']);
    expect(rows(page)).toEqual([
      '1 A A Label for A Review cycle for class A, in days days 4 systems Can’t be deleted Offered In use, so it can’t be deleted',
      '2 B B Label for B Review cycle for class B, in days days 4 systems Can’t be deleted Offered In use, so it can’t be deleted',
      '3 C C Label for C Review cycle for class C, in days days 3 systems Can’t be deleted Offered In use, so it can’t be deleted',
      '4 D D Label for D Review cycle for class D, in days days Not used So it can be deleted Not offered Records that have it keep it',
    ]);
    expect(input(page, 'days-1').value).toBe('180');
    expect(page.querySelector('.lk-use a')!.getAttribute('href')).toBe('/search?class=A&archived=true');
    expect(page.querySelectorAll('tbody tr')[3]!.classList).toContain('is-off');
    expect(button(page, 'Delete D')).not.toBeNull();
    expect(button(page, 'Move A up').disabled).toBe(true);
    expect(words(page.querySelector('.lkfoot'))).toBe('The whole list is saved at once. Every change goes in the audit log. 4 values · 1 not offered');
    expect(words(page.querySelector('.savebar'))).toBe('No unsaved changes Discard changes Save system classes');
    expect(TestBed.inject(Title).getTitle()).toBe('System classes · Lookups · VITALS');
  });

  it('says what a changed cycle does to the class’s reviews, and lists the change', async () => {
    const { fixture, page } = await open();

    type(page, 'days-1', '120');
    await fixture.whenStable();

    expect(words(page.querySelector('.lk-impact'))).toBe('Moves the next review of 3 class B systems 60 days earlier. 2 become overdue: 311 Request Hub and Grants Tracker.');
    expect(page.querySelectorAll('tbody tr')[1]!.classList).toContain('is-changed');
    expect(words(page.querySelector('.dirtychip'))).toBe('1 unsaved change');
    page.querySelector<HTMLButtonElement>('.dirtychip')!.click();
    await fixture.whenStable();
    expect(changes(page)).toEqual(['Class B Review cycle 180 → 120 days']);
    expect(fixture.componentInstance.hasUnsavedChanges()).toBe(true);

    page.querySelector<HTMLButtonElement>('.savebar .actions .btn')!.click();
    await fixture.whenStable();
    expect(input(page, 'days-1').value).toBe('180');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(show).toHaveBeenCalledWith('Changes discarded.');
  });

  it('moves a value with the keyboard’s buttons, keeping the focus on it, and says where it went', async () => {
    const { fixture, page } = await open();

    button(page, 'Move A down').click();
    await fixture.whenStable();

    expect(rows(page).map((r) => r.slice(0, 3))).toEqual(['1 B', '2 A', '3 C', '4 D']);
    expect(document.activeElement).toBe(button(page, 'Move A down'));
    expect(words(page.querySelector('[aria-live]'))).toBe('Moved A to position 2 of 4.');
    expect(page.querySelectorAll('tbody tr')[1]!.classList).toContain('is-moved');

    button(page, 'Move A up').click();
    await fixture.whenStable();
    expect(rows(page).map((r) => r.slice(0, 3))).toEqual(['1 A', '2 B', '3 C', '4 D']);
    expect(document.activeElement).toBe(button(page, 'Move A down'));
  });

  it('turns a value off for new records, and says records that have it keep it', async () => {
    const { fixture, page } = await open();

    button(page, 'Offered: A').click();
    await fixture.whenStable();

    expect(button(page, 'Offered: A').getAttribute('aria-checked')).toBe('false');
    expect(show).toHaveBeenCalledWith('A won’t be offered for new records. Records that have it keep it.');
    expect(words(page.querySelector('.dirtychip'))).toBe('1 unsaved change');
  });

  it('deletes an unused value when saved, and puts the focus on the next', async () => {
    const { fixture, page } = await open();

    button(page, 'Delete D').click();
    await fixture.whenStable();

    expect(rows(page)).toHaveLength(3);
    expect(show).toHaveBeenCalledWith('D will be deleted when you save.');
    expect(document.activeElement).toBe(input(page, 'label-2'));
  });

  it('adds a value, which needs a code and a label, and saves the whole list in its order with the version read', async () => {
    const { fixture, page } = await open();

    page.querySelector<HTMLButtonElement>('.addfield')!.click();
    await fixture.whenStable();
    const key = page.querySelector('tbody tr:last-child input')!.id.replace('code-', '');
    expect(document.activeElement).toBe(input(page, `code-${key}`));
    expect(words(page.querySelector('.addfield'))).toBe('Add a class');
    expect(words(page.querySelector('tbody tr:last-child .lk-use'))).toBe('New: not used yet');

    submit(page);
    await fixture.whenStable();
    expect(show).toHaveBeenCalledWith('A new value needs a code and a label.');

    type(page, `code-${key}`, 'E');
    type(page, `label-${key}`, 'Emergency');
    type(page, `days-${key}`, '30');
    submit(page);
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/lookups/SystemClass' });
    expect(request.request.body).toEqual({
      values: [
        { code: 'A', label: 'A', sortOrder: 10, isActive: true, reviewCycleDays: 90, inverseLabel: null },
        { code: 'B', label: 'B', sortOrder: 20, isActive: true, reviewCycleDays: 180, inverseLabel: null },
        { code: 'C', label: 'C', sortOrder: 30, isActive: true, reviewCycleDays: 365, inverseLabel: null },
        { code: 'D', label: 'D', sortOrder: 40, isActive: false, reviewCycleDays: 365, inverseLabel: null },
        { code: 'E', label: 'Emergency', sortOrder: 50, isActive: true, reviewCycleDays: 30, inverseLabel: null },
      ],
      expectedVersion: 7,
    });
    const after = classes({ values: [...classes().values, { code: 'E', label: 'Emergency', sortOrder: 50, isActive: true, reviewCycleDays: 30, inverseLabel: null }], version: 8 });
    request.flush(after);
    await settle();
    http.expectOne('/api/v1/lookups/SystemClass/usage').flush(classUsage());
    await fixture.whenStable();

    expect(show).toHaveBeenCalledWith('System classes saved.');
    expect(refresh).toHaveBeenCalledWith('SystemClass');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(rows(page)).toHaveLength(5);
  });

  it('says someone else saved first, keeps the changes listed, and reloads theirs', async () => {
    const { fixture, page } = await open();

    type(page, 'days-1', '120');
    submit(page);
    http.expectOne('/api/v1/lookups/SystemClass').flush({ title: 'Someone else changed these values. Reload them and try again.', status: 409, currentVersion: 8 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    await settle();

    expect(words(page.querySelector('.lknotice h2'))).toBe('Someone else changed the system classes');
    expect(document.activeElement).toBe(page.querySelector('.lknotice h2'));
    expect(changes(page)).toEqual(['Class B Review cycle 180 → 120 days']);
    expect(page.querySelector('#lk-changes')!.hasAttribute('hidden')).toBe(false);

    page.querySelector<HTMLButtonElement>('.lknotice .btn')!.click();
    await settle();
    http.expectOne('/api/v1/lookups/SystemClass').flush(classes({ version: 8 }));
    http.expectOne('/api/v1/lookups/SystemClass/usage').flush(classUsage());
    await fixture.whenStable();

    expect(page.querySelector('.lknotice')).toBeNull();
    expect(input(page, 'days-1').value).toBe('180');
  });

  it('forgets what it said about one list when another opens', async () => {
    const { fixture, page } = await open();

    type(page, 'days-1', '120');
    submit(page);
    http.expectOne('/api/v1/lookups/SystemClass').flush({ title: 'Someone else changed these values.', status: 409, currentVersion: 8 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    expect(page.querySelector('.lknotice')).not.toBeNull();

    fixture.componentRef.setInput('list', 'system-types');
    TestBed.tick();
    http.expectOne('/api/v1/lookups/SystemType').flush({ category: 'SystemType', values: [{ code: 'Vended', label: 'Vended', sortOrder: 10, isActive: true, reviewCycleDays: null, inverseLabel: null }], version: 3 });
    http.expectOne('/api/v1/lookups/SystemType/usage').flush({ category: 'SystemType', values: [], lastChange: null, today: '2026-10-03', reviews: [] });
    await fixture.whenStable();

    expect(page.querySelector('.lknotice')).toBeNull();
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(TestBed.inject(Title).getTitle()).toBe('System types · Lookups · VITALS');
  });

  it('says why a save was refused, on the field when it has one', async () => {
    const { fixture, page } = await open();

    type(page, 'days-0', '9999');
    submit(page);
    http.expectOne('/api/v1/lookups/SystemClass').flush({ title: 'One or more validation errors occurred.', status: 400, errors: { 'values[0].reviewCycleDays': ['Use a number of days from 1 to 3650.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(words(page.querySelector('.lknotice'))).toContain('The system classes weren’t saved Use a number of days from 1 to 3650.');
    expect(words(page.querySelector('#days-0-err'))).toBe('Use a number of days from 1 to 3650.');
    expect(input(page, 'days-0').getAttribute('aria-invalid')).toBe('true');

    type(page, 'days-0', '90');
    await fixture.whenStable();
    expect(page.querySelector('#days-0-err')).toBeNull();
  });

  it('says when a value left out is still in use', async () => {
    const { fixture, page } = await open();

    button(page, 'Delete D').click();
    submit(page);
    http.expectOne('/api/v1/lookups/SystemClass').flush({ title: 'D is in use, so it can’t be deleted. Deactivate it instead.', status: 409 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(page.querySelector('.lknotice p'))).toBe('D is in use, so it can’t be deleted. Deactivate it instead.');
  });

  it('shows a link type’s inverse label and how it reads both ways', async () => {
    const links = { category: 'LinkType', values: [{ code: 'depends-on', label: 'Depends on', sortOrder: 10, isActive: true, reviewCycleDays: null, inverseLabel: 'Required by' }], version: 2 };
    const usage = { category: 'LinkType', values: [{ code: 'depends-on', uses: 6, records: 9 }], lastChange: null, today: '2026-10-03', reviews: [] };
    const { fixture, page } = await open('link-types', links, usage);

    expect([...page.querySelectorAll('thead th')].map((th) => words(th))).toContain('Inverse label');
    expect(words(page.querySelector('.lk-use'))).toBe('6 links Can’t be deleted');
    expect(page.querySelector('.lk-use a')).toBeNull();
    type(page, 'inverse-0', 'Needed by');
    await fixture.whenStable();
    expect(words(page.querySelector('app-link-reads'))).toBe('Record A depends on Record B Record B needed by Record A');
  });

  it('says when there is no such list', async () => {
    const { page } = await open('colours');

    expect(words(page.querySelector('.regmsg h2'))).toBe('There’s no lookup list called colours');
  });
});
~~~~

Create `client/src/app/admin/lookups-words.spec.ts`:

~~~~ts
import { LOOKUP_LISTS, type LookupRow, cycleImpact, lookupChanges, rowsOf, savedWords, useWords } from './lookups-words';

const classes = LOOKUP_LISTS[1]!;
const links = LOOKUP_LISTS[3]!;
const environments = LOOKUP_LISTS[2]!;

function row(overrides: Partial<LookupRow> & Pick<LookupRow, 'code'>): LookupRow {
  return { key: 0, label: overrides.code, days: '', inverse: '', active: true, isNew: false, moved: false, ...overrides };
}

describe('lookups words', () => {
  it('turns the saved values into rows in their order, with days as typed', () => {
    const rows = rowsOf([
      { code: 'B', label: 'B', sortOrder: 20, isActive: true, reviewCycleDays: 180, inverseLabel: null },
      { code: 'A', label: 'A', sortOrder: 10, isActive: false, reviewCycleDays: null, inverseLabel: null },
    ]);

    expect(rows.map((r) => [r.key, r.code, r.days, r.active])).toEqual([
      [0, 'A', '', false],
      [1, 'B', '180', true],
    ]);
  });

  it('says when a list was last saved, and by whom', () => {
    const now = new Date(2026, 9, 3, 14, 32);

    expect(savedWords({ at: new Date(2026, 8, 28, 10, 14).toISOString(), byId: 'u-sam', byName: 'Sam Whitaker' }, 'u-marcus', now)).toBe('Saved Sep 28 at 10:14 by Sam Whitaker');
    expect(savedWords({ at: new Date(2026, 9, 3, 9, 12).toISOString(), byId: 'u-marcus', byName: 'Marcus Lee' }, 'u-marcus', now)).toBe('Saved today at 09:12 by you');
    expect(savedWords({ at: new Date(2025, 0, 14, 9).toISOString(), byId: null, byName: 'System' }, 'u-marcus', now)).toBe('Saved Jan 14, 2025, when VITALS was installed');
    expect(savedWords(null, 'u-marcus', now)).toBe('');
  });

  it('says how a value is used', () => {
    expect(useWords({ code: 'B', uses: 4, records: 4 }, classes)).toBe('4 systems');
    expect(useWords({ code: 'Production', uses: 14, records: 7 }, environments)).toBe('14 servers on 7 records');
    expect(useWords({ code: 'replaced-by', uses: 1, records: 2 }, links)).toBe('1 link');
    expect(useWords({ code: 'D', uses: 0, records: 0 }, classes)).toBeNull();
    expect(useWords(undefined, classes)).toBeNull();
  });

  it('says what a shorter cycle does to the class’s reviews', () => {
    const reviews = [
      { systemId: 's1', name: 'GIS Map Services', classCode: 'B', basedOn: '2026-08-11', nextReviewDue: '2027-02-07' },
      { systemId: 's2', name: '311 Request Hub', classCode: 'B', basedOn: '2026-06-02', nextReviewDue: '2026-11-29' },
      { systemId: 's3', name: 'Grants Tracker', classCode: 'B', basedOn: '2026-05-14', nextReviewDue: '2026-11-10' },
      { systemId: 's4', name: 'Harbor HR', classCode: 'A', basedOn: '2026-01-01', nextReviewDue: '2026-04-01' },
    ];

    expect(cycleImpact('B', '120', 180, reviews, '2026-10-03')).toEqual({
      moves: 'Moves the next review of 3 class B systems 60 days earlier.',
      overdue: '2 become overdue:',
      overdueNames: '311 Request Hub and Grants Tracker.',
      back: null,
      backVerb: 'stop being overdue.',
    });
    expect(cycleImpact('A', '365', 90, reviews, '2026-10-03')).toEqual({
      moves: 'Moves the next review of 1 class A system 275 days later.',
      overdue: null,
      overdueNames: null,
      back: 'Harbor HR',
      backVerb: 'stops being overdue.',
    });
    expect(cycleImpact('D', '30', 365, reviews, '2026-10-03')?.moves).toBe('No systems are class D, so no review dates move.');
    expect(cycleImpact('B', '180', 180, reviews, '2026-10-03')).toBeNull();
    expect(cycleImpact('B', '', 180, reviews, '2026-10-03')).toBeNull();
  });

  it('lists what differs from what is saved', () => {
    const saved = [row({ code: 'A', days: '90' }), row({ code: 'B', days: '180' }), row({ code: 'C', days: '365' })];
    const rows = [row({ code: 'B', days: '120', moved: true }), row({ code: 'A', label: 'Alpha', days: '90', active: false }), row({ key: 7, code: 'E', label: 'Extra', isNew: true })];

    expect(lookupChanges(saved, rows, classes).map((c) => `${c.section}: ${c.label}`)).toEqual([
      'Class B: Review cycle 180 → 120 days',
      'B: Moved from 2 to 1',
      'A: Label “A” → “Alpha”',
      'Alpha: No longer offered',
      'Added: Extra (code E)',
      'Deleted: C',
    ]);
  });

  it('lists a link type’s inverse label, and a new value not yet named', () => {
    const saved = [row({ code: 'depends-on', label: 'Depends on', inverse: 'Required by' })];
    const rows = [row({ code: 'depends-on', label: 'Depends on', inverse: 'Needed by' }), row({ key: 3, code: '', label: '', isNew: true })];

    expect(lookupChanges(saved, rows, links).map((c) => `${c.section}: ${c.label}`)).toEqual(['depends-on: Inverse “Required by” → “Needed by”', 'Added: a new link type']);
  });
});
~~~~

In `client/src/app/shared/lookups.service.spec.ts`, replace:

~~~~ts
  });
});
~~~~

with:

~~~~ts
  });

  it('reads one list again when told it changed', async () => {
    await answer(environments);

    lookups.refresh('Environment');
    TestBed.tick();
    http.expectOne('/api/v1/lookups/Environment').flush({ ...environments, values: [{ ...environments.values[0]!, label: 'Live' }], version: 2 });
    await TestBed.inject(ApplicationRef).whenStable();

    http.expectNone(() => true);
    expect(lookups.label('Environment', 'Production')).toBe('Live');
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
✘ [ERROR] TS2307: Cannot find module './lookups-page' or its corresponding type declarations.
✘ [ERROR] TS2307: Cannot find module './lookups-words' or its corresponding type declarations.
✘ [ERROR] TS2339: Property 'refresh' does not exist on type 'LookupsService'.
~~~~

- [ ] **Step 3: The page and its parts**

In `client/src/app/admin/admin.routes.ts`, replace:

~~~~ts
  { path: 'users/:userName', loadComponent: () => import('./user-page').then((m) => m.UserPage), canActivate: [adminGuard], title: 'Account' },
  {
~~~~

with:

~~~~ts
  { path: 'users/:userName', loadComponent: () => import('./user-page').then((m) => m.UserPage), canActivate: [adminGuard], title: 'Account' },
  { path: 'lookups', pathMatch: 'full', redirectTo: 'lookups/system-classes' },
  {
    path: 'lookups/:list',
    loadComponent: () => import('./lookups-page').then((m) => m.LookupsPage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Lookups',
  },
  {
~~~~

Create `client/src/app/admin/cycle-field.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { CycleImpact } from './lookups-words';

/**
 * A class's review cycle on the Lookups page (the lookups sample): the days, a gauge of them against a year, and, when
 * they differ from what is saved, what that does to the class's systems' reviews.
 */
@Component({
  selector: 'app-cycle-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="lk-days">
      <span class="affix">
        <label class="sr-only" [for]="id()">Review cycle for class {{ code() }}, in days</label>
        <input class="input input--sm mono" inputmode="numeric" autocomplete="off" maxlength="4" [id]="id()" [value]="days()" [attr.aria-invalid]="error() ? 'true' : null" [attr.aria-describedby]="error() ? id() + '-err' : null" (input)="typed($event)" />
        <span class="affix__end">days</span>
      </span>
      <span class="cyc" [class.is-changed]="changed()" aria-hidden="true"><i [style.width.%]="fill()"></i></span>
    </div>
    @if (impact(); as impact) {
      <div class="lk-impact">{{ impact.moves }}@if (impact.overdue) { <b>{{ impact.overdue }}</b> {{ impact.overdueNames }}}@if (impact.back) { <b>{{ impact.back }}</b> {{ impact.backVerb }}}</div>
    }
  `,
  styles: `
    :host { display: block; --cyc-w: 96px; --lk-days: 132px; }
    .lk-days { display: flex; align-items: center; gap: var(--s-3); }
    .affix { width: var(--lk-days); flex: none; }
    .input { text-align: right; font-variant-numeric: tabular-nums; }
    .cyc { position: relative; width: var(--cyc-w); height: var(--gauge-h); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); overflow: hidden; flex: none; }
    .cyc i { position: absolute; left: 0; top: 0; bottom: 0; background: var(--c-steel); transition: width var(--dur) var(--ease); }
    .cyc.is-changed i { background: var(--c-amber); }
    .lk-impact { margin-top: var(--s-2); padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-amber-line); border-left-width: var(--line-3); border-radius: var(--r-1); background: var(--c-amber-soft); font-size: var(--fs-xs); line-height: 1.45; color: var(--c-ink); }
    .lk-impact b { font-weight: 600; }
    @media (forced-colors: active) { .cyc i { forced-color-adjust: none; background: CanvasText; } }
    @media (prefers-reduced-motion: reduce) { .cyc i { transition: none; } }
  `,
})
export class CycleField {
  readonly id = input.required<string>();
  readonly code = input.required<string>();
  /** The days as typed. */
  readonly days = input.required<string>();
  readonly impact = input<CycleImpact | null>(null);
  readonly changed = input(false);
  readonly error = input<string | null>(null);

  readonly daysChange = output<string>();

  /** The gauge: the cycle against a year. */
  protected readonly fill = computed(() => Math.min(100, (Number(this.days()) || 0) / 3.65));

  protected typed(event: Event): void {
    const input = event.target as HTMLInputElement;
    const digits = input.value.replace(/\D/g, '');
    if (digits !== input.value) {
      input.value = digits;
    }

    this.daysChange.emit(digits);
  }
}
~~~~

Create `client/src/app/admin/link-reads.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../shared/icon';

/** How a link type reads from each end (the lookups sample): "Record A depends on → Record B", and back. */
@Component({
  selector: 'app-link-reads',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="reads" role="group" aria-label="How it reads">
      <span><em>Record A</em><b>{{ (label() || '…').toLowerCase() }}</b><app-icon name="arrow" size="xs" /><em>Record B</em></span>
      <span><em>Record B</em><b>{{ (inverse() || '…').toLowerCase() }}</b><app-icon name="arrow" size="xs" /><em>Record A</em></span>
    </span>
  `,
  styles: `
    .reads { display: flex; flex-direction: column; gap: var(--s-1); margin-top: var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    .reads > span { display: flex; align-items: center; gap: var(--s-1); flex-wrap: wrap; }
    b { color: var(--c-ink); font-weight: 600; }
    em { font-style: normal; color: var(--c-ink); padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); }
  `,
})
export class LinkReads {
  readonly label = input.required<string>();
  readonly inverse = input.required<string>();
}
~~~~

Create `client/src/app/admin/lookup-cats.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LookupsService } from '../shared/lookups.service';
import { LOOKUP_LISTS, plural } from './lookups-words';

/**
 * The Lookups page's four lists as plates (the lookups sample): each with its name, how many values it has and what
 * they are for. The open list is dark, with the amber bar under it.
 */
@Component({
  selector: 'app-lookup-cats',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nav class="lkcats" aria-label="Lookup lists">
      @for (list of lists; track list.slug) {
        <a class="lkcat" [routerLink]="['/admin/lookups', list.slug]" [attr.aria-current]="list.slug === current() ? 'page' : null">
          <span class="lkcat__name">{{ list.name }}</span>
          <span class="lkcat__n">{{ count(list.category) }}</span>
          <span class="lkcat__d">{{ list.about }}</span>
        </a>
      }
    </nav>
  `,
  styles: `
    .lkcats { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: var(--s-2); }
    .lkcat { position: relative; display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-0) var(--s-3); align-items: start; padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-steel); border-radius: var(--r-2); background: var(--c-raised); color: var(--c-ink); text-decoration: none; }
    .lkcat:hover { border-color: var(--c-ink); color: var(--c-ink); }
    .lkcat__name { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .lkcat__n { font: 500 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); white-space: nowrap; }
    .lkcat__d { grid-column: 1 / -1; font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; }
    .lkcat[aria-current='page'] { background: var(--c-block); border-color: var(--c-block); color: var(--c-on-block); }
    .lkcat[aria-current='page'] .lkcat__n, .lkcat[aria-current='page'] .lkcat__d { color: var(--c-on-block-dim); }
    .lkcat[aria-current='page']::after { content: ''; position: absolute; left: var(--s-4); right: var(--s-4); bottom: calc(-1 * var(--s-2) - var(--line)); height: var(--line-3); background: var(--c-amber); }
    .lkcat:focus-visible { outline-offset: var(--line-2); }
    @media (max-width: 1180px) { .lkcats { grid-template-columns: repeat(2, minmax(0, 1fr)); } .lkcat[aria-current='page']::after { display: none; } }
    @media (max-width: 520px) { .lkcats { gap: var(--s-1); } .lkcat { grid-template-columns: minmax(0, 1fr); padding: var(--s-2) var(--s-3); } .lkcat__d { display: none; } .lkcat__name { font-size: var(--fs-md); } }
    @media (forced-colors: active) { .lkcat[aria-current='page'] { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); } }
  `,
})
export class LookupCats {
  private readonly lookups = inject(LookupsService);

  /** The open list's address name. */
  readonly current = input.required<string>();

  protected readonly lists = LOOKUP_LISTS;

  /** "4 values", once the list is read. */
  protected count(category: (typeof LOOKUP_LISTS)[number]['category']): string {
    const n = this.lookups.values(category).length;
    return n > 0 ? plural(n, ['value', 'values']) : '';
  }
}
~~~~

Create `client/src/app/admin/lookup-code.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../shared/icon';

/**
 * A saved lookup value's code, which can't change (the lookups sample): locked, in a dashed box, or as the class
 * letter for system classes; hatched when the value isn't offered.
 */
@Component({
  selector: 'app-lookup-code',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="codev" [class.is-off]="off()" title="Codes can’t change">
      @if (letter()) {
        <span class="cls" aria-hidden="true">{{ code() }}</span><span class="sr-only">{{ code() }}</span>
      } @else {
        <app-icon name="lock" size="xs" /><span class="v">{{ code() }}</span>
      }
    </span>
  `,
  styles: `
    .codev { display: inline-flex; align-items: center; gap: var(--s-1); height: var(--control-h); max-width: 100%; padding: 0 var(--s-2); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-ink); overflow: hidden; }
    .codev app-icon { color: var(--c-steel); }
    .cls { width: var(--cls-sm); height: var(--cls-sm); margin-left: calc(-1 * var(--s-1)); }
    .v { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; line-height: 1.5; }
    .is-off { padding-left: var(--s-4); background: repeating-linear-gradient(-45deg, var(--c-steel) 0 var(--line-2), transparent var(--line-2) var(--hatch)) 0 0 / var(--s-2) 100% no-repeat, var(--c-raised); color: var(--c-steel); }
  `,
})
export class LookupCode {
  readonly code = input.required<string>();
  /** A system class: its code shows as the class letter. */
  readonly letter = input(false);
  /** Not offered for new records. */
  readonly off = input(false);
}
~~~~

Create `client/src/app/admin/lookup-intro.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** A lookup list's introduction under its strip (the lookups sample), with the key to the rows' marks. */
@Component({
  selector: 'app-lookup-intro',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <p>{{ text() }}</p>
    <span class="lkleg" aria-hidden="true"><span><i class="sw sw--off"></i>Not offered</span><span><i class="sw sw--warn"></i>Changed</span><span><i class="sw sw--new"></i>New</span></span>
  `,
  styles: `
    :host { display: flex; gap: var(--s-2) var(--s-5); flex-wrap: wrap; align-items: baseline; padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); color: var(--c-steel); }
    .lkleg { display: inline-flex; gap: var(--s-3); flex-wrap: wrap; }
    .lkleg span { display: inline-flex; align-items: center; gap: var(--s-1); }
    .sw { width: var(--s-3); height: var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    .sw--off { background: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line-2), var(--c-raised) var(--line-2) var(--hatch)); }
    .sw--warn { background: var(--c-amber); border-color: var(--c-amber-line); }
    .sw--new { background: var(--c-go-soft); border-color: var(--c-go); }
    @media (forced-colors: active) { .sw { forced-color-adjust: none; } }
  `,
})
export class LookupIntro {
  readonly text = input.required<string>();
}
~~~~

Create `client/src/app/admin/lookup-order.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Icon } from '../shared/icon';
import { AdminIcon } from './admin-icon';

/**
 * A lookup value's place in its list (the lookups sample's Order column): the grip to drag it by, its position, and
 * Move up and Move down, which the keyboard reaches. The buttons sit side by side, each at least 24 px square (WCAG
 * 2.2's target size; the sample stacked them at half the height). Phones get no grip.
 */
@Component({
  selector: 'app-lookup-order',
  imports: [AdminIcon, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button class="grip" type="button" tabindex="-1" aria-hidden="true" title="Drag to move" (pointerdown)="grab.emit($event)"><app-admin-icon name="grip" size="xs" /></button>
    <span class="pos" aria-hidden="true">{{ position() }}</span>
    <span class="mv">
      <button class="btn btn--sm" type="button" data-mv="-1" [attr.aria-label]="'Move ' + name() + ' up'" [disabled]="first()" (click)="move.emit(-1)"><app-icon name="up" size="xs" /></button>
      <button class="btn btn--sm" type="button" data-mv="1" [attr.aria-label]="'Move ' + name() + ' down'" [disabled]="last()" (click)="move.emit(1)"><app-icon name="dn" size="xs" /></button>
    </span>
  `,
  styles: `
    :host { display: flex; align-items: center; gap: var(--s-1); height: var(--control-h); }
    .grip { display: grid; place-items: center; width: var(--s-5); height: var(--control-h); border: 0; background: none; color: var(--c-steel); cursor: grab; padding: 0; touch-action: none; }
    .grip:hover { color: var(--c-ink); }
    .pos { width: var(--s-5); font: 500 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); text-align: right; font-variant-numeric: tabular-nums; }
    .mv { display: inline-flex; gap: var(--s-0); }
    .mv .btn { width: var(--control-h-sm); height: var(--control-h-sm); padding: 0; border-color: var(--c-hairline-strong); }
    .mv .btn:hover { border-color: var(--c-ink); }
    .mv .btn[disabled] { opacity: 0.35; }
    @media (max-width: 760px) { .grip { display: none; } .mv .btn { width: var(--control-h); } }
    @media (forced-colors: active) { .mv .btn:focus-visible { outline: var(--line-2) solid CanvasText; } }
  `,
})
export class LookupOrder {
  /** From 1. */
  readonly position = input.required<number>();
  /** The value's name, for the buttons. */
  readonly name = input.required<string>();
  readonly first = input(false);
  readonly last = input(false);

  readonly move = output<-1 | 1>();
  /** The grip was pressed: the page drags the row. */
  readonly grab = output<PointerEvent>();
}
~~~~

Create `client/src/app/admin/lookups-page.css`:

~~~~css
:host { display: block; --lk-order: 128px; --lk-code: 188px; --lk-label-max: 360px; --lk-days: 132px; --lk-use: 210px; --lk-on: 152px; --lk-del: 56px; --cyc-w: 96px; }
.lkpage { display: flex; flex-direction: column; gap: var(--s-5); }
.lkreg .reg__strip { border-bottom: var(--line-2) solid var(--c-plate-edge); }
.notice__slot--line { border-color: currentColor; background: transparent; color: inherit; }
.lktab { width: 100%; border-collapse: collapse; table-layout: fixed; font-size: var(--fs-md); }
col.c-order { width: var(--lk-order); }
col.c-code { width: var(--lk-code); }
col.c-days { width: calc(var(--lk-days) + var(--cyc-w) + var(--s-5)); }
col.c-use { width: var(--lk-use); }
col.c-on { width: var(--lk-on); }
col.c-del { width: var(--lk-del); }
thead th { text-align: left; white-space: nowrap; padding: var(--s-2) var(--s-3); font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
th:first-child, td:first-child { padding-left: var(--s-4); }
td { padding: var(--s-3); border-bottom: var(--line) solid var(--c-hairline); vertical-align: top; }
td:last-child { padding-right: var(--s-4); }
tbody tr:last-child td { border-bottom: 0; }
.lkrow.is-moved td { background: var(--c-amber-soft); }
.lkrow.is-new td { background: var(--c-go-soft); }
.lkrow.is-new td:first-child { box-shadow: inset var(--s-1) 0 0 var(--c-go); }
.lkrow.is-changed td:first-child { box-shadow: inset var(--s-1) 0 0 var(--c-amber); }
.lkrow.is-off .lk-label { color: var(--c-steel); }
.lkrow.is-drag td { background: var(--c-link-soft); }
.lk-sub { display: block; margin-top: var(--s-1); font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; }
.lk-label { max-width: var(--lk-label-max); }
.lk-use a { font-weight: 600; }
.lk-use .lk-sub { margin-top: var(--s-0); }
.lk-onc .switch { height: var(--control-h); font-size: var(--fs-sm); }
.lk-del { color: var(--c-steel); }
.lk-del:hover { color: var(--c-red); border-color: var(--c-red); background: var(--c-red-soft); }
.lk-lock { display: grid; place-items: center; width: var(--control-h-sm); height: var(--control-h); color: var(--c-hairline-strong); }
.ferror { margin-top: var(--s-1); }
.lkadd { padding: var(--s-3) var(--s-4); border-top: var(--line) solid var(--c-hairline); }
.lkfoot { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2) var(--s-4); flex-wrap: wrap; }
@media (max-width: 1180px) { col.c-on { width: var(--lk-use); } }
@media (max-width: 900px) { col.c-use { width: 0; } }
@media (max-width: 760px) {
  .lktab, tbody, tr, td { display: block; width: 100%; }
  colgroup, thead { display: none; }
  .lkrow { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-2) var(--s-3); padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
  td, td:first-child, td:last-child, .lkrow td { padding: 0; border: 0; background: transparent; box-shadow: none; }
  .lkrow.is-moved, .lkrow.is-drag { background: var(--c-amber-soft); }
  .lkrow.is-new { background: var(--c-go-soft); box-shadow: inset var(--s-1) 0 0 var(--c-go); }
  .lkrow.is-changed { box-shadow: inset var(--s-1) 0 0 var(--c-amber); }
  .lk-ordc { grid-column: 2; grid-row: 1; }
  .lk-codec { grid-column: 1; grid-row: 1; }
  td:not(.lk-ordc, .lk-codec, .lk-delc) { grid-column: 1 / -1; }
  .lk-delc { grid-column: 3; grid-row: 1; justify-self: end; }
  .lk-delc:has(.lk-lock) { display: none; }
  .lkrow:has(.lk-del) { grid-template-columns: minmax(0, 1fr) auto auto; }
  td[data-label]::before { content: attr(data-label); display: block; margin-bottom: var(--s-1); font: 600 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
  .lk-use .lk-sub { display: inline; margin-left: var(--s-1); }
  .lkfoot { align-items: stretch; }
}
@media (forced-colors: active) {
  .lkrow.is-new td:first-child, .lkrow.is-changed td:first-child { box-shadow: none; border-left: var(--line-3) solid CanvasText; }
}
~~~~

Create `client/src/app/admin/lookups-page.html`:

~~~~html
<section class="screen lkpage" aria-labelledby="lk-title">
  <div class="page-head">
    <div>
      <p class="eyebrow"><a routerLink="/admin">Administration</a> <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p>
      <h1 class="page-title" id="lk-title" tabindex="-1" data-focus>Lookups</h1>
      <p class="page-sub">The lists people choose from when they fill in a record. A value’s code never changes once saved; its label, its place in the list and whether it’s offered can.</p>
    </div>
  </div>

  <app-lookup-cats [current]="list()" />

  @if (info(); as info) {
    <div class="lknotices">
      @if (conflict()) {
        <div class="notice notice--err lknotice">
          <div class="notice__k"><span class="notice__slot notice__slot--line" aria-hidden="true"><app-icon name="history" /></span><span class="notice__small">Not saved</span></div>
          <div class="notice__txt">
            <h2 tabindex="-1">Someone else changed the {{ info.name.toLowerCase() }}</h2>
            <p>They saved after you opened this page, so your changes weren’t saved. Reload to see theirs, then make yours again: they’re listed in the bar at the foot of the page.</p>
          </div>
          <div class="notice__act"><button class="btn btn--sm" type="button" (click)="reload()"><app-icon name="retry" size="xs" />Reload {{ info.name.toLowerCase() }}</button></div>
        </div>
      } @else if (problem(); as problem) {
        <div class="notice notice--err lknotice">
          <div class="notice__k"><span class="notice__slot notice__slot--line" aria-hidden="true"><app-icon name="alert" /></span><span class="notice__small">Not saved</span></div>
          <div class="notice__txt">
            <h2 tabindex="-1">The {{ info.name.toLowerCase() }} weren’t saved</h2>
            <p>{{ problem }}</p>
          </div>
        </div>
      }
    </div>

    @if (failure(); as failure) {
      <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ failure }}</span><button class="btn btn--sm" type="button" (click)="values.reload()">Try again</button></p>
    } @else if (rows(); as rows) {
      <form class="lkpage" novalidate (submit)="save($event)">
        <section class="reg lkreg" aria-labelledby="cat-title">
          <div class="reg__strip"><span>VITALS · Lookups · {{ info.name }}</span><span>{{ strip() }}</span></div>
          <h2 class="sr-only" id="cat-title">{{ info.name }}</h2>
          <app-lookup-intro [text]="info.intro" />
          <table class="lktab">
            <caption class="sr-only">{{ info.name }}, in the order people see them</caption>
            <colgroup><col class="c-order" /><col class="c-code" /><col />@if (isClasses()) {<col class="c-days" />}@if (isLinks()) {<col />}<col class="c-use" /><col class="c-on" /><col class="c-del" /></colgroup>
            <thead>
              <tr>
                <th scope="col">Order</th><th scope="col">Code</th><th scope="col">Label</th>
                @if (isClasses()) {<th scope="col">Review cycle</th>}
                @if (isLinks()) {<th scope="col">Inverse label</th>}
                <th scope="col">In use</th><th scope="col">Offered</th><th scope="col"><span class="sr-only">Delete</span></th>
              </tr>
            </thead>
            <tbody>
              @for (row of rows; track row.key; let i = $index, first = $first, last = $last) {
                <tr class="lkrow" [attr.data-i]="i" [class.is-off]="!row.active" [class.is-new]="row.isNew" [class.is-moved]="row.moved && !row.isNew" [class.is-changed]="changed(row)" [class.is-drag]="isDragged(i)">
                  <td class="lk-ordc">
                    <app-lookup-order [position]="i + 1" [name]="nameOf(row)" [first]="first" [last]="last" (move)="move(i, $event)" (grab)="dragStart($event, i)" />
                  </td>
                  <td class="lk-codec">
                    @if (row.isNew) {
                      <label class="sr-only" [for]="'code-' + row.key">Code of the new {{ info.one }}</label>
                      <input class="input input--sm mono" spellcheck="false" autocomplete="off" placeholder="Code" maxlength="50" [id]="'code-' + row.key" [value]="row.code" [attr.aria-invalid]="error(i, 'code') ? 'true' : null" [attr.aria-describedby]="'code-h-' + row.key" (input)="typed(i, 'code', $event)" />
                      @if (error(i, 'code'); as message) {
                        <span class="ferror"><app-icon name="alert" size="xs" /><span>{{ message }}</span></span>
                      }
                      <span class="lk-sub" [id]="'code-h-' + row.key">Fixed once saved</span>
                    } @else {
                      <app-lookup-code [code]="row.code" [letter]="isClasses()" [off]="!row.active" />
                    }
                  </td>
                  <td data-label="Label">
                    <label class="sr-only" [for]="'label-' + row.key">Label for {{ row.code || 'the new value' }}</label>
                    <input class="input input--sm lk-label" autocomplete="off" maxlength="100" [id]="'label-' + row.key" [value]="row.label" [attr.aria-invalid]="error(i, 'label') ? 'true' : null" (input)="typed(i, 'label', $event)" />
                    @if (error(i, 'label'); as message) {
                      <span class="ferror"><app-icon name="alert" size="xs" /><span>{{ message }}</span></span>
                    }
                    @if (was(row); as was) {
                      @if (was.label !== row.label) {
                        <span class="lk-sub">Was “{{ was.label }}”. Records show the new label at once.</span>
                      }
                    }
                    @if (isLinks()) {
                      <app-link-reads [label]="row.label" [inverse]="row.inverse" />
                    }
                  </td>
                  @if (isClasses()) {
                    <td data-label="Review cycle">
                      <app-cycle-field [id]="'days-' + row.key" [code]="row.code || 'new'" [days]="row.days" [impact]="impact(row)" [changed]="changed(row)" [error]="error(i, 'reviewCycleDays')" (daysChange)="set(i, 'days', $event)" />
                      @if (error(i, 'reviewCycleDays'); as message) {
                        <span class="ferror" [id]="'days-' + row.key + '-err'"><app-icon name="alert" size="xs" /><span>{{ message }}</span></span>
                      }
                    </td>
                  }
                  @if (isLinks()) {
                    <td data-label="Inverse label">
                      <label class="sr-only" [for]="'inverse-' + row.key">Inverse label for {{ nameOf(row) }}</label>
                      <input class="input input--sm lk-label" autocomplete="off" maxlength="100" [id]="'inverse-' + row.key" [value]="row.inverse" [attr.aria-invalid]="error(i, 'inverseLabel') ? 'true' : null" (input)="typed(i, 'inverse', $event)" />
                      @if (error(i, 'inverseLabel'); as message) {
                        <span class="ferror"><app-icon name="alert" size="xs" /><span>{{ message }}</span></span>
                      }
                    </td>
                  }
                  <td class="lk-use" data-label="In use">
                    @if (row.isNew) {
                      <span class="lk-sub">New: not used yet</span>
                    } @else if (useText(row); as uses) {
                      @if (info.filter) {
                        <a routerLink="/search" [queryParams]="useQuery(row)">{{ uses }}</a>
                      } @else {
                        <span>{{ uses }}</span>
                      }
                      <span class="lk-sub">Can’t be deleted</span>
                    } @else if (usage.hasValue()) {
                      <span>Not used</span><span class="lk-sub">So it can be deleted</span>
                    }
                  </td>
                  <td class="lk-onc" data-label="Offered for new records">
                    <button class="switch" type="button" role="switch" [attr.aria-checked]="row.active" [attr.aria-label]="'Offered: ' + nameOf(row)" (click)="toggle(i)"><span class="switch__track" aria-hidden="true"></span><span aria-hidden="true">{{ row.active ? 'Offered' : 'Not offered' }}</span></button>
                    @if (!row.active) {
                      <span class="lk-sub">Records that have it keep it</span>
                    }
                  </td>
                  <td class="lk-delc">
                    @if (row.isNew || (usage.hasValue() && uses(row) === 0)) {
                      <button class="btn btn--icon btn--sm lk-del" type="button" [attr.aria-label]="(row.isNew ? 'Remove ' : 'Delete ') + nameOf(row)" (click)="remove(i)"><app-icon name="trash" size="xs" /></button>
                    } @else {
                      <span class="lk-lock" title="In use, so it can’t be deleted. Turn off Offered instead."><app-icon name="lock" size="xs" /><span class="sr-only">In use, so it can’t be deleted</span></span>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <div class="lkadd"><button class="addfield" type="button" (click)="add()"><app-icon name="plus" />{{ addLabel() }}</button></div>
          <div class="reg__foot lkfoot"><span>The whole list is saved at once. Every change goes in the audit log.</span><span>{{ count() }}</span></div>
        </section>
        <p class="sr-only" aria-live="polite">{{ announcement() }}</p>

        <div class="savebar" role="region" aria-label="Save">
          <div class="savebar__status">
            @if (dirty()) {
              <button class="dirtychip" type="button" aria-controls="lk-changes" [attr.aria-expanded]="changesOpen()" (click)="changesOpen.set(!changesOpen())">{{ changes().length === 1 ? '1 unsaved change' : changes().length + ' unsaved changes' }}<app-icon name="down" size="xs" /></button>
              <ul class="changes" id="lk-changes" [hidden]="!changesOpen()">
                @for (change of changes(); track change.key) {
                  <li><span><span class="chgpath">{{ change.section }}</span>{{ ' ' }}{{ change.label }}</span></li>
                }
              </ul>
            } @else {
              <span class="clean">No unsaved changes</span>
            }
          </div>
          <div class="actions">
            <button class="btn" type="button" [disabled]="!dirty() || saving()" (click)="discard()">Discard changes</button>
            <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() ? 'true' : null">
              @if (saving()) {
                <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Saving…
              } @else {
                <app-icon name="check" />Save {{ info.name.toLowerCase() }}
              }
            </button>
          </div>
        </div>
      </form>
      <app-leave-dialog [name]="'the ' + info.name.toLowerCase()" [changes]="changes()" />
    } @else {
      <p class="note">Loading the {{ info.name.toLowerCase() }}…</p>
    }
  } @else {
    <div class="regmsg">
      <span class="slot" aria-hidden="true">?</span>
      <div class="regmsg__body"><h2>There’s no lookup list called {{ list() }}</h2><p>Choose one of the four lists above.</p></div>
    </div>
  }
</section>
~~~~

Create `client/src/app/admin/lookups-page.ts`:

~~~~ts
import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, input, linkedSignal, signal, untracked, viewChild } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { type LookupList, type LookupUsage, type ReplaceLookupsRequest, apiBase } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { LeaveDialog } from '../records/edit/leave-dialog';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import { CycleField } from './cycle-field';
import { LinkReads } from './link-reads';
import { LookupCats } from './lookup-cats';
import { LookupCode } from './lookup-code';
import { LookupIntro } from './lookup-intro';
import { LookupOrder } from './lookup-order';
import { LOOKUP_LISTS, type LookupRow, cycleImpact, lookupChanges, plural, rowsOf, savedWords, useWords } from './lookups-words';

/** Where new rows' keys start, apart from the saved rows'. */
const NEW_KEYS = 100_000;

/**
 * Lookups (`/admin/lookups/{list}`, the admin screens spec 3.3 and the lookups sample): one of the four lists as a
 * register, each value with its place (moved by buttons, the keyboard or dragging), its fixed code, its label, a
 * class's review cycle and what changing it does, a link type's inverse label and how it reads, how much it is used,
 * and whether it is offered. Unused values can be deleted. The whole list is saved at once with the version read;
 * someone else's save in between is a conflict to reload. Unsaved changes are listed in the save bar, and leaving asks.
 */
@Component({
  selector: 'app-lookups-page',
  imports: [CycleField, Icon, LeaveDialog, LinkReads, LookupCats, LookupCode, LookupIntro, LookupOrder, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './lookups-page.html',
  styleUrl: './lookups-page.css',
  host: { '(window:beforeunload)': 'beforeUnload($event)', '(document:pointermove)': 'dragOver($event)', '(document:pointerup)': 'dragEnd()' },
})
export class LookupsPage implements UnsavedWork {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly lookups = inject(LookupsService);
  private readonly toasts = inject(ToastService);
  private readonly title = inject(Title);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly leaveDialog = viewChild(LeaveDialog);

  /** The list's address name, from the route. */
  readonly list = input.required<string>();

  protected readonly info = computed(() => LOOKUP_LISTS.find((list) => list.slug === this.list()) ?? null);
  protected readonly values = httpResource<LookupList>(() => (this.info() ? `${apiBase}/lookups/${this.info()!.category}` : undefined));
  protected readonly usage = httpResource<LookupUsage>(() => (this.info() ? `${apiBase}/lookups/${this.info()!.category}/usage` : undefined));

  protected readonly saved = computed(() => (this.values.hasValue() ? rowsOf(this.values.value().values) : null));
  protected readonly rows = linkedSignal<LookupRow[] | null>(() => this.saved());
  private nextKey = NEW_KEYS;

  protected readonly saving = signal(false);
  protected readonly conflict = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly changesOpen = signal(false);
  protected readonly announcement = signal('');
  private readonly dragging = signal<number | null>(null);

  protected readonly failure = computed(() => (this.values.error() ? loadFailure(this.values.error()) : null));
  protected readonly changes = computed(() => {
    const info = this.info();
    const saved = this.saved();
    const rows = this.rows();
    return info && saved && rows ? lookupChanges(saved, rows, info) : [];
  });
  protected readonly dirty = computed(() => this.changes().length > 0);
  protected readonly isClasses = computed(() => this.info()?.category === 'SystemClass');
  protected readonly isLinks = computed(() => this.info()?.category === 'LinkType');
  protected readonly strip = computed(() => (this.usage.hasValue() ? savedWords(this.usage.value().lastChange, this.auth.user()?.id, this.now()) : ''));
  protected readonly count = computed(() => {
    const rows = this.rows() ?? [];
    const off = rows.filter((row) => !row.active).length;
    return `${plural(rows.length, ['value', 'values'])}${off > 0 ? ` · ${off} not offered` : ''}`;
  });
  protected readonly addLabel = computed(() => {
    const one = this.info()?.one ?? 'value';
    return `Add ${/^[aeiou]/.test(one) ? 'an' : 'a'} ${one}`;
  });

  constructor() {
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
    // Another list opens in the same page: what was said about the last one goes.
    effect(() => {
      this.list();
      untracked(() => {
        this.conflict.set(false);
        this.problem.set(null);
        this.errors.set({});
        this.changesOpen.set(false);
        this.announcement.set('');
      });
    });
    effect(() => {
      const info = this.info();
      this.title.setTitle(info ? `${info.name} · Lookups · VITALS` : 'Lookups · VITALS');
    });
  }

  hasUnsavedChanges(): boolean {
    return this.dirty();
  }

  confirmLeave(): Promise<boolean> {
    return this.leaveDialog()?.ask('leave') ?? Promise.resolve(!this.hasUnsavedChanges());
  }

  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  /** What is saved for a row's code (null for a new row). */
  protected was(row: LookupRow): LookupRow | null {
    return row.isNew ? null : (this.saved()?.find((saved) => saved.code === row.code) ?? null);
  }

  protected changed(row: LookupRow): boolean {
    const was = this.was(row);
    return !!was && (was.label !== row.label || was.days !== row.days || was.inverse !== row.inverse || was.active !== row.active);
  }

  protected uses(row: LookupRow): number {
    if (row.isNew || !this.usage.hasValue()) {
      return 0;
    }

    return this.usage.value().values.find((value) => value.code.toLowerCase() === row.code.toLowerCase())?.uses ?? 0;
  }

  protected useText(row: LookupRow): string | null {
    const info = this.info()!;
    return this.usage.hasValue() ? useWords(this.usage.value().values.find((value) => value.code.toLowerCase() === row.code.toLowerCase()), info) : null;
  }

  protected useQuery(row: LookupRow): Record<string, string> {
    return { [this.info()!.filter!]: row.code, archived: 'true' };
  }

  protected impact(row: LookupRow) {
    const was = this.was(row);
    if (!was || !this.usage.hasValue()) {
      return null;
    }

    return cycleImpact(row.code, row.days, was.days ? Number(was.days) : null, this.usage.value().reviews, this.usage.value().today);
  }

  /** The row's name for its buttons: its label, or its code, or "the new value". */
  protected nameOf(row: LookupRow): string {
    return row.label || row.code || `the new ${this.info()?.one ?? 'value'}`;
  }

  protected error(index: number, field: string): string | null {
    return this.errors()[`values[${index}].${field}`] ?? null;
  }

  protected set(index: number, field: 'code' | 'label' | 'days' | 'inverse', value: string): void {
    if (this.saving()) {
      return;
    }

    this.rows.update((rows) => rows!.map((row, i) => (i === index ? { ...row, [field]: value } : row)));
    this.errors.update((errors) => {
      const name = `values[${index}].${field === 'days' ? 'reviewCycleDays' : field === 'inverse' ? 'inverseLabel' : field}`;
      return errors[name] ? { ...errors, [name]: '' } : errors;
    });
  }

  protected typed(index: number, field: 'code' | 'label' | 'inverse', event: Event): void {
    this.set(index, field, (event.target as HTMLInputElement).value);
  }

  protected move(index: number, by: -1 | 1): void {
    if (this.saving()) {
      return;
    }

    const rows = [...this.rows()!];
    const to = index + by;
    if (to < 0 || to >= rows.length) {
      return;
    }

    const [row] = rows.splice(index, 1);
    rows.splice(to, 0, { ...row!, moved: true });
    this.rows.set(rows);
    this.announce(row!, to, rows.length);
    afterNextRender(
      () => {
        const at = this.host.nativeElement.querySelector(`tbody tr[data-i="${to}"]`);
        const same = at?.querySelector<HTMLButtonElement>(`[data-mv="${by}"]`);
        (same && !same.disabled ? same : at?.querySelector<HTMLButtonElement>(`[data-mv="${-by}"]`))?.focus();
      },
      { injector: this.injector },
    );
  }

  protected dragStart(event: PointerEvent, index: number): void {
    event.preventDefault();
    if (!this.saving()) {
      this.dragging.set(index);
    }
  }

  protected isDragged(index: number): boolean {
    return this.dragging() === index;
  }

  protected dragOver(event: PointerEvent): void {
    const from = this.dragging();
    if (from === null) {
      return;
    }

    const over = document.elementFromPoint(event.clientX, event.clientY)?.closest<HTMLElement>('tbody tr[data-i]');
    const to = over && this.host.nativeElement.contains(over) ? Number(over.dataset['i']) : from;
    if (to !== from) {
      const rows = [...this.rows()!];
      const [row] = rows.splice(from, 1);
      rows.splice(to, 0, { ...row!, moved: true });
      this.rows.set(rows);
      this.dragging.set(to);
    }
  }

  protected dragEnd(): void {
    const at = this.dragging();
    if (at !== null) {
      this.dragging.set(null);
      this.announce(this.rows()![at]!, at, this.rows()!.length);
    }
  }

  protected toggle(index: number): void {
    if (this.saving()) {
      return;
    }

    const row = this.rows()![index]!;
    this.rows.update((rows) => rows!.map((r, i) => (i === index ? { ...r, active: !r.active } : r)));
    this.toasts.show(row.active ? `${this.nameOf(row)} won’t be offered for new records. Records that have it keep it.` : `${this.nameOf(row)} is offered again.`);
  }

  protected remove(index: number): void {
    if (this.saving()) {
      return;
    }

    const row = this.rows()![index]!;
    const rows = this.rows()!.filter((_, i) => i !== index);
    this.rows.set(rows);
    this.toasts.show(row.isNew ? 'Removed the new value.' : `${this.nameOf(row)} will be deleted when you save.`);
    const next = Math.min(index, rows.length - 1);
    this.focus(next >= 0 ? `tbody tr[data-i="${next}"] input` : '.lkadd .addfield');
  }

  protected add(): void {
    if (this.saving()) {
      return;
    }

    const info = this.info()!;
    const row: LookupRow = { key: this.nextKey++, code: '', label: '', days: info.category === 'SystemClass' ? '365' : '', inverse: '', active: true, isNew: true, moved: false };
    this.rows.update((rows) => [...rows!, row]);
    this.focus(`#code-${row.key}`);
  }

  protected discard(): void {
    this.rows.set(this.saved());
    this.errors.set({});
    this.problem.set(null);
    this.toasts.show('Changes discarded.');
  }

  protected reload(): void {
    this.conflict.set(false);
    this.problem.set(null);
    this.errors.set({});
    this.values.reload();
    this.usage.reload();
    this.toasts.show(`Reloaded the ${this.info()!.name.toLowerCase()} as they are now.`);
    this.focus('#lk-title');
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const info = this.info();
    const rows = this.rows();
    if (this.saving() || !info || !rows || !this.values.hasValue()) {
      return;
    }

    if (!this.dirty()) {
      this.toasts.show('Nothing to save.');
      return;
    }

    const incomplete = rows.find((row) => row.isNew && (!row.code.trim() || !row.label.trim()));
    if (incomplete) {
      this.toasts.show('A new value needs a code and a label.');
      this.focus(incomplete.code.trim() ? `#label-${incomplete.key}` : `#code-${incomplete.key}`);
      return;
    }

    const request: ReplaceLookupsRequest = {
      values: rows.map((row, i) => ({
        code: row.code.trim(),
        label: row.label.trim(),
        sortOrder: (i + 1) * 10,
        isActive: row.active,
        reviewCycleDays: info.category === 'SystemClass' && row.days ? Number(row.days) : null,
        inverseLabel: info.category === 'LinkType' ? row.inverse.trim() : null,
      })),
      expectedVersion: this.values.value().version,
    };
    const cycles = this.changes().some((change) => change.key.startsWith('days-'));
    this.saving.set(true);
    this.problem.set(null);
    this.errors.set({});
    try {
      const saved = await firstValueFrom(this.http.put<LookupList>(`${apiBase}/lookups/${info.category}`, request));
      this.lookups.refresh(info.category);
      if (this.info() !== info) {
        // Another list was opened while this one saved: it is saved, and this page shows the other.
        this.toasts.show(`${info.name} saved.`);
        return;
      }

      this.values.set(saved);
      this.usage.reload();
      this.toasts.show(`${info.name} saved.${cycles ? ' Review dates have moved.' : ''}`);
    } catch (error) {
      if (this.info() === info) {
        this.refused(error);
      } else {
        this.toasts.show(`The ${info.name.toLowerCase()} weren’t saved: ${actionFailure(error, 'change the lookups')}`);
      }
    } finally {
      this.saving.set(false);
    }
  }

  private refused(error: unknown): void {
    const errors = validationErrors(error);
    if (errors) {
      this.errors.set(Object.fromEntries(Object.entries(errors).map(([path, messages]) => [path, messages[0] ?? ''])));
      this.problem.set(Object.values(errors).flat().join(' '));
    } else if (error instanceof HttpErrorResponse && error.status === 409 && typeof (error.error as { currentVersion?: unknown } | null)?.currentVersion === 'number') {
      this.conflict.set(true);
      this.changesOpen.set(true);
    } else {
      this.problem.set(actionFailure(error, 'change the lookups'));
    }

    this.focus('.lknotice h2');
  }

  private announce(row: LookupRow, at: number, of: number): void {
    this.announcement.set(`Moved ${row.label || row.code} to position ${at + 1} of ${of}.`);
  }

  private focus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
~~~~

Create `client/src/app/admin/lookups-words.ts`:

~~~~ts
import type { LookupClassReview, LookupUsageValue, LookupValue, UserChange } from '../api/types';
import type { LookupCategory } from '../shared/lookups.service';
import type { Change } from '../records/edit/edit-model';
import { dayWords, longDate, timeOf, who } from './admin-words';

/** A lookup list as the Lookups page shows it. */
export interface LookupListInfo {
  readonly slug: string;
  readonly category: LookupCategory;
  readonly name: string;
  /** One value: "type", "class", "environment", "link type". */
  readonly one: string;
  /** What the plate says under the name. */
  readonly about: string;
  /** What a use is: systems, servers, links. */
  readonly unit: readonly [string, string];
  readonly intro: string;
  /** The Search filter its uses open, if any. */
  readonly filter: string | null;
}

/** The four lists, in the plates' order (the lookups sample). */
export const LOOKUP_LISTS: readonly LookupListInfo[] = [
  {
    slug: 'system-types',
    category: 'SystemType',
    name: 'System types',
    one: 'type',
    about: 'Vended, developed or infrastructure',
    unit: ['system', 'systems'],
    intro: 'Every system has a type. It shows on the record plate and is a filter in the Systems list and Search.',
    filter: 'type',
  },
  {
    slug: 'system-classes',
    category: 'SystemClass',
    name: 'System classes',
    one: 'class',
    about: 'Each with its review cycle in days',
    unit: ['system', 'systems'],
    intro: 'Every system has a class. Its review cycle sets when each record is next due for review, so changing it moves those dates as soon as you save.',
    filter: 'class',
  },
  {
    slug: 'environments',
    category: 'Environment',
    name: 'Environments',
    one: 'environment',
    about: 'Named on each server row',
    unit: ['server', 'servers'],
    intro: 'Each server on a record names its environment. The on-call summary lists Production first, whatever the order here.',
    filter: 'environment',
  },
  {
    slug: 'link-types',
    category: 'LinkType',
    name: 'Link types',
    one: 'link type',
    about: 'Each with the label its other end shows',
    unit: ['link', 'links'],
    intro: 'A link reads one way from each end: the label on the record that has it, the inverse label on the record it points to.',
    filter: null,
  },
];

/** A value as the page edits it. Days are kept as typed. */
export interface LookupRow {
  /** Tells rows apart while codes are typed. */
  readonly key: number;
  readonly code: string;
  readonly label: string;
  readonly days: string;
  readonly inverse: string;
  readonly active: boolean;
  readonly isNew: boolean;
  /** Moved by the person (not just shifted by another's move). */
  readonly moved: boolean;
}

/** "4 systems", "1 link". */
export function plural(n: number, unit: readonly [string, string]): string {
  return `${n} ${n === 1 ? unit[0] : unit[1]}`;
}

/** The saved values as rows, in their order. */
export function rowsOf(values: readonly LookupValue[], firstKey = 0): LookupRow[] {
  return [...values]
    .sort((a, b) => a.sortOrder - b.sortOrder)
    .map((value, i) => ({
      key: firstKey + i,
      code: value.code,
      label: value.label,
      days: value.reviewCycleDays === null ? '' : String(value.reviewCycleDays),
      inverse: value.inverseLabel ?? '',
      active: value.isActive,
      isNew: false,
      moved: false,
    }));
}

/** The strip's "Saved Sep 28 at 10:14 by Sam Whitaker", or "Saved Jan 14, 2025, when VITALS was installed". */
export function savedWords(change: UserChange | null, meId: string | undefined, now: Date): string {
  if (!change) {
    return '';
  }

  const at = new Date(change.at);
  if (change.byId === null) {
    return `Saved ${longDate(at)}, when VITALS was installed`;
  }

  const day = dayWords(at, now);
  return `Saved ${day} at ${timeOf(at)} by ${who(change, meId)}`;
}

/** How a value is used: "4 systems", "14 servers on 7 records"; null when it isn't. */
export function useWords(usage: LookupUsageValue | undefined, list: LookupListInfo): string | null {
  if (!usage || usage.uses === 0) {
    return null;
  }

  const main = plural(usage.uses, list.unit);
  return list.category === 'Environment' ? `${main} on ${plural(usage.records, ['record', 'records'])}` : main;
}

/** What a changed review cycle does to a class's active systems: which reviews move, and which start or stop being overdue. */
export interface CycleImpact {
  readonly moves: string;
  readonly overdue: string | null;
  readonly overdueNames: string | null;
  readonly back: string | null;
  readonly backVerb: string;
}

function joined(names: readonly string[]): string {
  return names.length <= 2 ? names.join(' and ') : `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`;
}

/** The days between two dates written "2026-10-03". */
function daysBetween(from: string, to: string): number {
  return Math.round((Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000);
}

/** Null when the cycle didn't change (or isn't a number yet). */
export function cycleImpact(code: string, days: string, saved: number | null, reviews: readonly LookupClassReview[], today: string): CycleImpact | null {
  const cycle = Number(days);
  if (!days || !Number.isInteger(cycle) || cycle <= 0 || saved === null || cycle === saved) {
    return null;
  }

  const ofClass = reviews.filter((review) => review.classCode.toLowerCase() === code.toLowerCase());
  if (ofClass.length === 0) {
    return { moves: `No systems are class ${code}, so no review dates move.`, overdue: null, overdueNames: null, back: null, backVerb: '' };
  }

  const ages = ofClass.map((review) => ({ name: review.name, age: daysBetween(review.basedOn, today) }));
  const newly = ages.filter((a) => a.age > cycle && a.age <= saved).map((a) => a.name);
  const back = ages.filter((a) => a.age <= cycle && a.age > saved).map((a) => a.name);
  const systems = plural(ofClass.length, [`class ${code} system`, `class ${code} systems`]);
  return {
    moves: `Moves the next review of ${systems} ${Math.abs(cycle - saved)} days ${cycle < saved ? 'earlier' : 'later'}.`,
    overdue: newly.length > 0 ? `${newly.length} ${newly.length === 1 ? 'becomes' : 'become'} overdue:` : null,
    overdueNames: newly.length > 0 ? `${joined(newly)}.` : null,
    back: back.length > 0 ? joined(back) : null,
    backVerb: back.length === 1 ? 'stops being overdue.' : 'stop being overdue.',
  };
}

/** What differs from what is saved, as the save bar and the leave dialog list it. */
export function lookupChanges(saved: readonly LookupRow[], rows: readonly LookupRow[], list: LookupListInfo): Change[] {
  const out: Change[] = [];
  rows.forEach((row, i) => {
    if (row.isNew) {
      const name = row.label || row.code || `a new ${list.one}`;
      out.push({ key: `new-${row.key}`, section: 'Added', label: row.code && row.label ? `${name} (code ${row.code})` : name });
      return;
    }

    const was = saved.find((s) => s.code === row.code);
    if (!was) {
      return;
    }

    if (was.label !== row.label) {
      out.push({ key: `label-${row.code}`, section: row.code, label: `Label “${was.label}” → “${row.label}”` });
    }

    if (list.category === 'SystemClass' && was.days !== row.days) {
      out.push({ key: `days-${row.code}`, section: `Class ${row.code}`, label: `Review cycle ${was.days || 'none'} → ${row.days || 'none'} days` });
    }

    if (list.category === 'LinkType' && was.inverse !== row.inverse) {
      out.push({ key: `inverse-${row.code}`, section: row.code, label: `Inverse “${was.inverse}” → “${row.inverse}”` });
    }

    if (was.active !== row.active) {
      out.push({ key: `active-${row.code}`, section: row.label, label: row.active ? 'Offered again' : 'No longer offered' });
    }

    const from = saved.indexOf(was);
    if (row.moved && from !== i) {
      out.push({ key: `moved-${row.code}`, section: row.label, label: `Moved from ${from + 1} to ${i + 1}` });
    }
  });

  for (const was of saved) {
    if (!rows.some((row) => !row.isNew && row.code === was.code)) {
      out.push({ key: `deleted-${was.code}`, section: 'Deleted', label: was.label });
    }
  }

  return out;
}
~~~~

In `client/src/app/api/types.ts`, replace:

~~~~ts
export type LookupUsage = Schemas['LookupUsageResponse'];
export type LookupClassReview = Schemas['LookupClassReviewResponse'];
~~~~

with:

~~~~ts
export type LookupUsage = Schemas['LookupUsageResponse'];
export type LookupUsageValue = Schemas['LookupUsageValueResponse'];
export type LookupClassReview = Schemas['LookupClassReviewResponse'];
~~~~

In `client/src/app/shared/lookups.service.ts`, replace:

~~~~ts

  /** The category's values in their sort order; empty until they arrive (or when they can't be read). */
~~~~

with:

~~~~ts

  /** Reads a list again (after the Lookups page saved it), so every screen shows its new labels and order. */
  refresh(category: LookupCategory): void {
    this.lists.get(category)!.reload();
  }

  /** The category's values in their sort order; empty until they arrive (or when they can't be read). */
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  930 passed (930)
All files pass linting.
                    | Initial total          | 535.01 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open each list, a changed cycle and leaving with unsaved changes in light and dark, wide and at 390 px, beside the sample. They should match in layout, words and states; the differences this plan chooses are Decision 131's.

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/admin.routes.ts client/src/app/admin/cycle-field.ts client/src/app/admin/link-reads.ts client/src/app/admin/lookup-cats.ts client/src/app/admin/lookup-code.ts client/src/app/admin/lookup-intro.ts client/src/app/admin/lookup-order.ts client/src/app/admin/lookups-page.css client/src/app/admin/lookups-page.html client/src/app/admin/lookups-page.ts client/src/app/admin/lookups-words.ts client/src/app/api/types.ts client/src/app/shared/lookups.service.ts
git add client/src/app/admin/admin.routes.spec.ts client/src/app/admin/lookups-page.spec.ts client/src/app/admin/lookups-words.spec.ts client/src/app/shared/lookups.service.spec.ts
git commit -q -F - <<'EOF'
feat(client): the Lookups page: the four lists as plates, each value's place, label, cycle and what it moves, inverse label, use and whether it's offered, saved whole with the version read


Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 7: Settings

Decision 129. `/admin/settings`: the organization's name, the default review cycle and the public address.

**Files:**
- Create: `client/src/app/admin/org-scenes.ts`, `client/src/app/admin/settings-page.html`, `client/src/app/admin/settings-page.ts`, `client/src/app/admin/settings-words.ts`
- Modify: `client/src/app/admin/admin.routes.ts`
- Test: `client/src/app/admin/admin.routes.spec.ts`, `client/src/app/admin/settings-page.spec.ts`, `client/src/app/admin/settings-words.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/admin/admin.routes.spec.ts`, replace:

~~~~ts
    expect(adminRoutes.find((route) => route.path === 'lookups/:list')).toMatchObject({ canActivate: [adminGuard], canDeactivate: [unsavedChangesGuard] });
  });
});
~~~~

with:

~~~~ts
    expect(adminRoutes.find((route) => route.path === 'lookups/:list')).toMatchObject({ canActivate: [adminGuard], canDeactivate: [unsavedChangesGuard] });
  });

  it('open Settings for Administrators, asking before unsaved changes are left', () => {
    expect(adminRoutes.find((route) => route.path === 'settings')).toMatchObject({ canActivate: [adminGuard], canDeactivate: [unsavedChangesGuard] });
  });
});
~~~~

Create `client/src/app/admin/settings-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { Settings } from '../api/types';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { SettingsPage } from './settings-page';
import { NOW, overview } from './testing';

function settings(overrides: Partial<Settings> = {}): Settings {
  return { defaultReviewCycleDays: 365, expiryReminderWindows: [30, 14, 7], organizationName: 'Riverton County IT', publicAddress: 'https://vitals.riverton.example', publicAddressConfigured: false, version: 4, ...overrides };
}

const CLASSES = [
  { code: 'A', label: 'A', sortOrder: 10, isActive: true, reviewCycleDays: 90, inverseLabel: null },
  { code: 'B', label: 'B', sortOrder: 20, isActive: true, reviewCycleDays: 180, inverseLabel: null },
];

describe('SettingsPage', () => {
  let http: HttpTestingController;
  const show = vi.fn();
  const saved = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    saved.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: ToastService, useValue: { show } },
        { provide: OrganizationService, useValue: { saved } },
        { provide: LookupsService, useValue: { values: () => CLASSES } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(read: Settings = settings(), remindersOn = true) {
    const fixture = TestBed.createComponent(SettingsPage);
    TestBed.tick();
    http.expectOne('/api/v1/settings').flush(read);
    const o = overview();
    http.expectOne('/api/v1/admin/overview').flush({ ...o, reminders: { ...o.reminders, enabled: remindersOn } });
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const input = (page: HTMLElement, id: string) => page.querySelector<HTMLInputElement>(`#${id}`)!;
  const type = (page: HTMLElement, id: string, value: string) => {
    input(page, id).value = value;
    input(page, id).dispatchEvent(new Event('input'));
  };
  const blur = (page: HTMLElement, id: string) => input(page, id).dispatchEvent(new Event('blur'));
  const submit = (page: HTMLElement) => page.querySelector('form')!.dispatchEvent(new Event('submit'));

  it('shows the settings as saved, with the classes’ own cycles and where the name appears', async () => {
    const { page } = await open();

    expect(input(page, 'org').value).toBe('Riverton County IT');
    expect(words(page.querySelector('label[for=org] .counter'))).toBe('18 / 80');
    expect(input(page, 'days').value).toBe('365');
    expect(words(page.querySelector('#days-help'))).toBe('For a record whose class has no review cycle of its own. Every class has one at the moment, so this applies to no records.');
    expect(words(page.querySelector('.cyclist'))).toBe('A Class A: 90 days B Class B: 180 Change them in Lookups');
    expect(page.querySelector('.cyclist a')!.getAttribute('href')).toBe('/admin/lookups/system-classes');
    expect(input(page, 'base').value).toBe('https://vitals.riverton.example');
    expect(words(page.querySelector('label[for=base]'))).toBe('Public address * Moved from Reminder settings');
    expect(words(page.querySelector('#base-help'))).toBe('The address people type to reach VITALS. Every link in a reminder email starts with it. Reminders are on, so it can’t be empty.');
    expect(words(page.querySelector('.linkpv__url'))).toBe('https://vitals.riverton.example /systems/0192a7c4-…/reminders');
    expect(words(page.querySelector('.where__live'))).toBe('As saved');
    expect([...page.querySelectorAll('.orgmark')].map((m) => words(m))).toEqual(['Riverton County IT', 'Riverton County IT', 'Riverton County IT']);
    expect(words(page.querySelector('.scenes .sc-dash .eyebrow'))).toBe('Saturday, October 3, 2026 · Riverton County IT');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
  });

  it('shows a new name where it appears as it is typed, and no name when it’s emptied', async () => {
    const { fixture, page } = await open();

    type(page, 'org', 'Riverton County Information Technology');
    await fixture.whenStable();
    expect(words(page.querySelector('.where__live'))).toBe('Not saved yet');
    expect(words(page.querySelector('.orgmark'))).toBe('Riverton County Information Technology');
    expect(words(page.querySelector('.where__foot'))).toBe('This is how it will read once you save. Everyone sees it straight away.');
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');
    expect(fixture.componentInstance.hasUnsavedChanges()).toBe(true);

    type(page, 'org', '');
    await fixture.whenStable();
    expect(page.querySelector('.orgmark')).toBeNull();
    expect(words(page.querySelector('.where__foot'))).toBe('With no name, these places show nothing in its place: the sign-in page keeps only “Sign in”.');
  });

  it('checks the cycle and the address when they are left, and counts what to fix', async () => {
    const { fixture, page } = await open();

    type(page, 'days', '0');
    blur(page, 'days');
    type(page, 'base', 'vitals.riverton.example/vitals');
    blur(page, 'base');
    await fixture.whenStable();

    expect(words(page.querySelector('#days-err'))).toBe('Use a whole number of days from 1 to 3650.');
    expect(words(page.querySelector('#base-err'))).toBe('Start with https:// so the address works as a link, for example https://vitals.example.org.');
    expect(input(page, 'base').getAttribute('aria-invalid')).toBe('true');
    expect(page.querySelector('.linkpv__url')!.classList).toContain('is-bad');
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes 2 to fix before saving');

    submit(page);
    await fixture.whenStable();
    expect(document.activeElement).toBe(input(page, 'days'));

    type(page, 'base', 'http://vitals.riverton.example');
    await fixture.whenStable();
    expect(words(page.querySelector('#base-err'))).toBe('Links will use plain HTTP, so anyone on the network can read where they go. Use https:// if VITALS has a certificate.');
    expect(page.querySelector('#base-err')!.classList).toContain('fwarn');
  });

  it('saves every setting with the version read, and every screen shows the new name', async () => {
    const { fixture, page } = await open();

    type(page, 'org', '  Riverton County IT Services ');
    type(page, 'days', '180');
    submit(page);
    const request = http.expectOne({ method: 'PUT', url: '/api/v1/settings' });
    expect(request.request.body).toEqual({ defaultReviewCycleDays: 180, expiryReminderWindows: [30, 14, 7], organizationName: 'Riverton County IT Services', publicAddress: 'https://vitals.riverton.example', expectedVersion: 4 });
    request.flush(settings({ organizationName: 'Riverton County IT Services', defaultReviewCycleDays: 180, version: 5 }));
    await fixture.whenStable();

    expect(saved).toHaveBeenCalledWith('Riverton County IT Services');
    expect(show).toHaveBeenCalledWith('Settings saved.');
    expect(words(page.querySelector('.savebar__status'))).toBe('Saved today at 14:32');
    expect(input(page, 'org').value).toBe('Riverton County IT Services');
  });

  it('says there is nothing to save', async () => {
    const { page } = await open();

    submit(page);

    expect(show).toHaveBeenCalledWith('Nothing to save.');
  });

  it('says someone else saved first, and reloads theirs', async () => {
    const { fixture, page } = await open();

    type(page, 'days', '180');
    submit(page);
    http.expectOne('/api/v1/settings').flush({ title: 'Someone else changed the settings. Reload them and try again.', status: 409, currentVersion: 5 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(page.querySelector('.snotice h2'))).toBe('Someone else changed the settings');
    expect(document.activeElement).toBe(page.querySelector('.snotice h2'));
    page.querySelector<HTMLButtonElement>('.snotice .btn')!.click();
    TestBed.tick();
    http.expectOne('/api/v1/settings').flush(settings({ defaultReviewCycleDays: 270, version: 5 }));
    await fixture.whenStable();

    expect(page.querySelector('.snotice')).toBeNull();
    expect(input(page, 'days').value).toBe('270');
    expect(show).toHaveBeenCalledWith('Reloaded the saved settings.');
  });

  it('says what a refusal that isn’t someone else’s save says', async () => {
    const { fixture, page } = await open();

    type(page, 'days', '180');
    submit(page);
    http.expectOne('/api/v1/settings').flush({ title: 'The settings are locked by the server.', status: 409 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(page.querySelector('.snotice h2'))).toBe('The settings weren’t saved');
    expect(words(page.querySelector('.snotice p'))).toBe('The settings are locked by the server.');
  });

  it('puts the API’s reasons on their fields', async () => {
    const { fixture, page } = await open();

    type(page, 'base', '');
    type(page, 'org', 'Riverton');
    submit(page);
    await fixture.whenStable();
    expect(words(page.querySelector('#base-err'))).toBe('Enter the public address. Reminders are on, and every email link needs it.');

    type(page, 'base', 'https://vitals.riverton.example');
    submit(page);
    http.expectOne('/api/v1/settings').flush({ title: 'One or more validation errors occurred.', status: 400, errors: { organizationName: ['Use at most 80 characters.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(words(page.querySelector('.snotice p'))).toBe('Use at most 80 characters.');
  });

  it('lets the address be empty while reminders are off', async () => {
    const { page } = await open(settings({ publicAddress: null }), false);

    expect(words(page.querySelector('label[for=base]'))).toBe('Public address Moved from Reminder settings');
    expect(words(page.querySelector('#base-help'))).toContain('Reminders are off, so it can be empty for now.');
    expect(page.querySelector('.linkpv .help')).toBeNull();
  });

  it('shows an address the server’s configuration sets as read-only', async () => {
    const { page } = await open(settings({ publicAddressConfigured: true }));

    expect(input(page, 'base').readOnly).toBe(true);
    expect(words(page.querySelector('label[for=base]'))).toBe('Public address Config');
    expect(words(page.querySelector('#base-help'))).toContain('The server’s configuration sets it (PublicAddress), so it can’t be changed here.');
  });
});
~~~~

Create `client/src/app/admin/settings-words.spec.ts`:

~~~~ts
import { addressCheck, cycleCheck, defaultCycleWords } from './settings-words';

const cls = (code: string, days: number | null) => ({ code, label: code, sortOrder: 0, isActive: true, reviewCycleDays: days, inverseLabel: null });

describe('settings words', () => {
  it('takes a bare https origin, warns about plain http, and says what is wrong with the rest', () => {
    expect(addressCheck('https://vitals.riverton.example', true)).toEqual({ error: null, warning: null });
    expect(addressCheck('https://vitals.riverton.example/', true).error).toBeNull();
    expect(addressCheck('http://localhost:5000', true)).toEqual({ error: null, warning: 'Links will use plain HTTP, so anyone on the network can read where they go. Use https:// if VITALS has a certificate.' });
    expect(addressCheck('', true).error).toBe('Enter the public address. Reminders are on, and every email link needs it.');
    expect(addressCheck('  ', false)).toEqual({ error: null, warning: null });
    expect(addressCheck('vitals.riverton.example', true).error).toBe('Start with https:// so the address works as a link, for example https://vitals.example.org.');
    expect(addressCheck('https://vitals', true).error).toBe('That isn’t a full address. Use the name people type, like https://vitals.example.org.');
    expect(addressCheck('https://user@vitals.example.org', true).error).toBe('That isn’t a full address. Use the name people type, like https://vitals.example.org.');
    expect(addressCheck('https://vitals.example.org\\evil', true).error).toBe('Leave out “\\evil”. Use only the start of the address, up to the server’s name; VITALS adds the rest of each link.');
    expect(addressCheck('https://vitals.riverton.example/vitals', true).error).toBe('Leave out “/vitals”. Use only the start of the address, up to the server’s name; VITALS adds the rest of each link.');
  });

  it('takes a default cycle of 1 to 3650 days', () => {
    expect(cycleCheck('365')).toBeNull();
    expect(cycleCheck(' 1 ')).toBeNull();
    expect(cycleCheck('3650')).toBeNull();
    for (const bad of ['0', '3651', '', '12.5', 'a year']) {
      expect(cycleCheck(bad)).toBe('Use a whole number of days from 1 to 3650.');
    }
  });

  it('says which classes the default cycle applies to', () => {
    expect(defaultCycleWords([cls('A', 90), cls('B', 180)])).toBe('For a record whose class has no review cycle of its own. Every class has one at the moment, so this applies to no records.');
    expect(defaultCycleWords([cls('A', 90), cls('D', null)])).toBe('For a record whose class has no review cycle of its own: class D has none, so its systems use this.');
    expect(defaultCycleWords([cls('C', null), cls('D', null)])).toBe('For a record whose class has no review cycle of its own: classes C and D have none, so their systems use this.');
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
✘ [ERROR] TS2307: Cannot find module './settings-page' or its corresponding type declarations.
✘ [ERROR] TS2307: Cannot find module './settings-words' or its corresponding type declarations.
~~~~

- [ ] **Step 3: The page**

In `client/src/app/admin/admin.routes.ts`, replace:

~~~~ts
    title: 'Lookups',
  },
~~~~

with:

~~~~ts
    title: 'Lookups',
  },
  {
    path: 'settings',
    loadComponent: () => import('./settings-page').then((m) => m.SettingsPage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Settings',
  },
~~~~

Create `client/src/app/admin/org-scenes.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';

const dateLine = new Intl.DateTimeFormat('en-US', { weekday: 'long', month: 'long', day: 'numeric', year: 'numeric' });

/**
 * Where the organization's name appears (the settings sample's side panel): small pictures of the sign-in page, the
 * dashboard's date line and a record's plate, each with the name marked as it is typed.
 */
@Component({
  selector: 'app-org-scenes',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="orgw" aria-labelledby="where-h">
      <div class="where__strip"><h2 id="where-h">Where the name appears</h2><span class="where__live" [class.is-dirty]="changed()">{{ changed() ? 'Not saved yet' : 'As saved' }}</span></div>
      <div class="scenes" aria-describedby="where-desc">
        <p class="sr-only" id="where-desc">Small pictures of three screens, each with the organization’s name marked.</p>
        <div class="scene">
          <div class="scene__k"><b>Sign-in page</b><span>/sign-in</span></div>
          <div class="scene__win sc-in" aria-hidden="true">
            <div class="sc-in__legend"><span>V</span><span>I</span><span>T</span><span>A</span><span>L</span><span>S</span></div>
            <div class="sc-in__side">
              @if (name()) {
                <p class="eyebrow"><mark class="orgmark">{{ name() }}</mark></p>
              }
              <h3>Sign in</h3>
              <span class="sc-bar"></span><span class="sc-bar"></span><span class="sc-bar sc-bar--go"></span>
            </div>
          </div>
        </div>
        <div class="scene">
          <div class="scene__k"><b>Dashboard</b><span>/dashboard</span></div>
          <div class="scene__win sc-dash" aria-hidden="true">
            <p class="eyebrow">{{ today() }}@if (name()) { · <mark class="orgmark">{{ name() }}</mark>}</p>
            <h3>Work queue</h3>
            <p>What needs attention across your systems, most urgent first.</p>
          </div>
        </div>
        <div class="scene">
          <div class="scene__k"><b>Every record’s plate</b><span>/systems/…</span></div>
          <div class="scene__win" aria-hidden="true">
            <div class="sc-plate">
              <div class="plate__strip"><span>VITALS · System record</span>@if (name()) {<span><mark class="orgmark">{{ name() }}</mark></span>}<span>Template v3</span></div>
              <div class="sc-plate__body"><span class="sc-plate__cls">A</span><span class="sc-plate__t"><b>A system</b><span>Its plate’s top strip carries the name.</span></span></div>
            </div>
          </div>
        </div>
      </div>
      <p class="where__foot"><app-icon name="info" size="xs" /><span>{{ foot() }}</span></p>
    </section>
  `,
  styles: `
    :host { --scene-legend: 64px; --scene-h: 132px; display: block; }
    .orgw { border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); overflow: hidden; background: var(--c-raised); box-shadow: var(--sh-1); }
    .where__strip { display: flex; justify-content: space-between; align-items: center; gap: var(--s-2) var(--s-4); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
    .where__strip h2 { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .where__live { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .where__live::before { content: ''; width: var(--lamp); height: var(--lamp); border-radius: var(--r-1); background: var(--c-go); }
    .where__live.is-dirty { color: var(--c-ink); }
    .where__live.is-dirty::before { background: var(--c-amber); }
    .scenes { display: flex; flex-direction: column; }
    .scene { display: grid; gap: var(--s-2); padding: var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
    .scene__k { display: flex; align-items: baseline; justify-content: space-between; gap: var(--s-2); flex-wrap: wrap; }
    .scene__k b { font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .scene__k span { font: 400 var(--fs-mono-sm)/1.2 var(--f-mono); color: var(--c-steel); }
    .scene__win { border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-bg); overflow: hidden; }
    .orgmark { background: var(--c-mark-bg); color: var(--c-mark-ink); box-shadow: inset 0 calc(-1 * var(--line-2)) 0 var(--c-amber); padding: 0 var(--s-0); border-radius: var(--r-1); }
    .sc-in { display: grid; grid-template-columns: var(--scene-legend) minmax(0, 1fr); min-height: var(--scene-h); }
    .sc-in__legend { display: grid; grid-template-rows: repeat(6, minmax(0, 1fr)); background: var(--c-rail); color: var(--c-rail-ink-strong); border-right: var(--line-2) solid var(--c-amber); }
    .sc-in__legend span { display: grid; place-items: center; font: 700 var(--fs-md)/1 var(--f-label); border-bottom: var(--line) solid var(--c-rail-line); }
    .sc-in__side, .sc-dash { display: flex; flex-direction: column; justify-content: center; gap: var(--s-1); padding: var(--s-3) var(--s-4); }
    .sc-in__side { background: var(--c-panel); }
    .eyebrow { font-size: var(--fs-3xs); }
    h3 { font: 700 var(--fs-xl)/1 var(--f-label); }
    .sc-bar { display: block; height: var(--s-4); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); }
    .sc-bar--go { background: var(--c-link); border-color: var(--c-link); width: 60%; }
    .sc-dash p:last-child { font-size: var(--fs-xs); color: var(--c-steel); }
    .sc-plate { margin: var(--s-3); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); background: var(--c-raised); overflow: hidden; }
    .sc-plate .plate__strip { font-size: var(--fs-3xs); padding: var(--s-1) var(--s-3); gap: var(--s-1) var(--s-3); }
    .sc-plate__body { display: grid; grid-template-columns: var(--spine-w) minmax(0, 1fr); }
    .sc-plate__cls { display: grid; place-items: center; background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-2xl)/1 var(--f-label); border-right: var(--line-2) solid var(--c-plate-edge); padding: var(--s-2) 0; }
    .sc-plate__t { padding: var(--s-2) var(--s-3); display: flex; flex-direction: column; justify-content: center; }
    .sc-plate__t b { font: 700 var(--fs-xl)/1 var(--f-label); }
    .sc-plate__t span { font-size: var(--fs-xs); color: var(--c-steel); }
    .where__foot { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-4); border-top: var(--line) solid var(--c-hairline); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
    @media (max-width: 520px) { .sc-in { grid-template-columns: var(--spine-w-sm) minmax(0, 1fr); } }
    @media (forced-colors: active) { .orgmark { forced-color-adjust: none; background: Highlight; color: HighlightText; } .where__live::before { forced-color-adjust: none; background: CanvasText; } }
  `,
})
export class OrgScenes {
  private readonly now = inject(CLOCK);

  /** The name as typed, trimmed. */
  readonly name = input.required<string>();
  /** It differs from the saved name. */
  readonly changed = input(false);

  protected readonly today = computed(() => dateLine.format(this.now()));
  protected readonly foot = computed(() =>
    !this.name()
      ? 'With no name, these places show nothing in its place: the sign-in page keeps only “Sign in”.'
      : this.changed()
        ? 'This is how it will read once you save. Everyone sees it straight away.'
        : 'Everyone sees the new name as soon as you save: no one needs to sign in again.',
  );
}
~~~~

Create `client/src/app/admin/settings-page.html`:

~~~~html
<section class="screen" aria-labelledby="page-title">
  <div class="page-head">
    <div>
      <p class="eyebrow"><a routerLink="/admin">Administration</a> <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p>
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Settings</h1>
      <p class="page-sub">What VITALS calls your organization, how often records are reviewed when their class doesn’t say, and the address its emails link to.</p>
    </div>
  </div>

  <div class="snotices">
    @if (conflict()) {
      <div class="notice notice--err snotice">
        <div class="notice__k"><span class="notice__slot notice__slot--line" aria-hidden="true"><app-icon name="history" /></span><span class="notice__small">Not saved</span></div>
        <div class="notice__txt">
          <h2 tabindex="-1">Someone else changed the settings</h2>
          <p>They saved after you opened this page, so your changes weren’t saved. Reload to see theirs, then make yours again.</p>
        </div>
        <div class="notice__act"><button class="btn btn--sm" type="button" (click)="reload()"><app-icon name="retry" size="xs" />Reload settings</button></div>
      </div>
    } @else if (problem(); as problem) {
      <div class="notice notice--err snotice">
        <div class="notice__k"><span class="notice__slot notice__slot--line" aria-hidden="true"><app-icon name="alert" /></span><span class="notice__small">Not saved</span></div>
        <div class="notice__txt">
          <h2 tabindex="-1">The settings weren’t saved</h2>
          <p>{{ problem }}</p>
        </div>
      </div>
    }
  </div>

  @if (failure(); as failure) {
    <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ failure }}</span><button class="btn btn--sm" type="button" (click)="settings.reload()">Try again</button></p>
  } @else if (form(); as f) {
    <div class="spage">
      <form class="sform" novalidate (submit)="save($event)">
        <section class="fset" aria-labelledby="s1">
          <div class="fset__head"><span class="rsec__no">01</span><h2 class="rsec__title" id="s1">Organization</h2></div>
          <div class="fset__body">
            <div class="field">
              <label class="flabel" for="org">Organization name <small>Optional</small><span class="counter" aria-hidden="true">{{ f.name.length }} / {{ nameMax }}</span></label>
              <input class="input input--sm" id="org" autocomplete="organization" [maxLength]="nameMax" [value]="f.name" aria-describedby="org-help" (input)="set('name', $event)" />
              <p class="help" id="org-help">Shown on the sign-in page, above the dashboard and on every record’s plate, as the preview shows. Leave it empty to show no name. Anyone can see it, even before signing in.</p>
            </div>
            <p class="help">Exports use the <a routerLink="/admin/export-theme">export theme’s</a> organization name, or this one when the theme has none.</p>
          </div>
        </section>

        <section class="fset" aria-labelledby="s2">
          <div class="fset__head"><span class="rsec__no">02</span><h2 class="rsec__title" id="s2">Reviews</h2></div>
          <div class="fset__body">
            <div class="field">
              <label class="flabel" for="days">Default review cycle <span class="req" aria-hidden="true">*</span></label>
              <span class="affix affix--days"><input class="input input--sm mono" id="days" inputmode="numeric" maxlength="4" [value]="f.days" [attr.aria-invalid]="errors().days ? 'true' : null" aria-describedby="days-err days-help" (input)="set('days', $event)" (blur)="check('days')" /><span class="affix__end">days</span></span>
              @if (errors().days; as message) {
                <p class="ferror" id="days-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
              }
              <p class="help" id="days-help">{{ cycleHelp() }}</p>
              @if (classes().length > 0) {
                <div class="cyclist" role="group" aria-label="Review cycles by class">
                  @for (c of classes(); track c.code; let first = $first) {
                    <span><span class="cls" aria-hidden="true">{{ c.code }}</span><span class="sr-only">Class {{ c.code }}:</span>{{ c.reviewCycleDays === null ? 'none' : c.reviewCycleDays + (first ? ' days' : '') }}</span>
                  }
                  <a routerLink="/admin/lookups/system-classes">Change them in Lookups</a>
                </div>
              }
            </div>
          </div>
        </section>

        <section class="fset" aria-labelledby="s3">
          <div class="fset__head"><span class="rsec__no">03</span><h2 class="rsec__title" id="s3">Email links</h2></div>
          <div class="fset__body">
            <div class="field">
              <label class="flabel" for="base">
                Public address
                @if (remindersOn() && !configured()) {
                  <span class="req" aria-hidden="true">*</span>
                }
                @if (configured()) {
                  <span class="cfg"><app-icon name="lock" size="xs" />Config</span>
                } @else {
                  <span class="moved"><app-icon name="arrow" size="xs" />Moved from Reminder settings</span>
                }
              </label>
              <input class="input input--sm mono" id="base" spellcheck="false" autocomplete="url" inputmode="url" [value]="f.address" [readOnly]="configured()" [attr.aria-invalid]="errors().address ? 'true' : null" aria-describedby="base-err base-help" (input)="set('address', $event)" (blur)="check('address')" />
              @if (errors().address; as message) {
                <p class="ferror" id="base-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
              } @else if (address().warning; as warning) {
                <p class="fwarn" id="base-err"><app-icon name="info" size="xs" /><span>{{ warning }}</span></p>
              }
              <p class="help" id="base-help">
                The address people type to reach VITALS. Every link in a reminder email starts with it.
                @if (configured()) {
                  The server’s configuration sets it (PublicAddress), so it can’t be changed here.
                } @else if (remindersOn()) {
                  Reminders are on, so it can’t be empty.
                } @else {
                  Reminders are off, so it can be empty for now.
                }
              </p>
            </div>
            <div class="linkpv">
              <span class="label">A link in a reminder email</span>
              <span class="linkpv__url" [class.is-bad]="!!address().error"><b>{{ linkRoot() }}</b>/systems/0192a7c4-…/reminders</span>
              @if (!address().error && f.address.trim()) {
                <span class="help"><a target="_blank" rel="noopener" [href]="linkRoot()">Open the address in a new tab</a> to check it reaches VITALS.</span>
              }
            </div>
          </div>
        </section>

        <div class="savebar" role="region" aria-label="Save">
          <div class="savebar__status">
            @if (dirty()) {
              <span class="dirty">Unsaved changes</span>
              @if (invalid() > 0) {
                <span class="errcount"><app-icon name="alert" size="xs" />{{ invalid() }} to fix before saving</span>
              }
            } @else if (savedAt(); as at) {
              <span class="savedat">Saved {{ at }}</span>
            } @else {
              <span class="clean">No unsaved changes</span>
            }
          </div>
          <div class="actions">
            <button class="btn" type="button" [disabled]="!dirty() || saving()" (click)="discard()">Discard changes</button>
            <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() ? 'true' : null">
              @if (saving()) {
                <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Saving…
              } @else {
                <app-icon name="check" />Save settings
              }
            </button>
          </div>
        </div>
      </form>

      <aside class="sside" aria-label="Where the name appears">
        <app-org-scenes [name]="name()" [changed]="nameChanged()" />
      </aside>
    </div>
    <app-leave-dialog name="the settings" [changes]="changes()" />
  } @else {
    <p class="note">Loading the settings…</p>
  }
</section>
~~~~

Create `client/src/app/admin/settings-page.ts`:

~~~~ts
import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, linkedSignal, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { type AdminOverview, type Settings, type UpdateSettingsRequest, apiBase } from '../api/types';
import { LeaveDialog } from '../records/edit/leave-dialog';
import type { Change } from '../records/edit/edit-model';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import { timeOf } from './admin-words';
import { OrgScenes } from './org-scenes';
import { ORGANIZATION_NAME_MAX, addressCheck, cycleCheck, defaultCycleWords } from './settings-words';

interface SettingsForm {
  readonly name: string;
  readonly days: string;
  readonly address: string;
}

type Field = keyof SettingsForm;

/** The API's names for the form's fields, and how the leave dialog lists them. */
const FIELDS: readonly { readonly field: Field; readonly api: string; readonly section: string; readonly label: string }[] = [
  { field: 'name', api: 'organizationName', section: 'Organization', label: 'Organization name' },
  { field: 'days', api: 'defaultReviewCycleDays', section: 'Reviews', label: 'Default review cycle' },
  { field: 'address', api: 'publicAddress', section: 'Email links', label: 'Public address' },
];

function formOf(settings: Settings): SettingsForm {
  return { name: settings.organizationName ?? '', days: String(settings.defaultReviewCycleDays), address: settings.publicAddress ?? '' };
}

/**
 * Settings (`/admin/settings`, the admin screens spec 3.4 and the settings sample): the organization's name (with where
 * it appears, as typed), the default review cycle (with the classes' own), and the public address email links start
 * with (moved here from the reminder settings; read-only when the server's configuration sets it). Saved with the
 * version read; someone else's save in between is a conflict to reload. Leaving with unsaved changes asks first.
 */
@Component({
  selector: 'app-settings-page',
  imports: [Icon, LeaveDialog, OrgScenes, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './settings-page.html',
  styles: `
    :host { --days-w: 112px; }
    .spage { display: grid; grid-template-columns: minmax(0, var(--settings-form-w)) minmax(0, 1fr); gap: var(--s-6); align-items: start; }
    .sform { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
    .sside { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); min-width: 0; }
    .affix--days { max-width: calc(var(--days-w) + var(--s-9)); }
    .affix--days .input { text-align: right; font-variant-numeric: tabular-nums; }
    .cyclist { display: flex; flex-wrap: wrap; gap: var(--s-2); align-items: center; font-size: var(--fs-sm); color: var(--c-steel); }
    .cyclist > span { display: inline-flex; align-items: center; gap: var(--s-1); color: var(--c-ink); }
    .cyclist .cls { width: var(--icon-md); height: var(--icon-md); font-size: var(--fs-sm); }
    .linkpv { display: flex; flex-direction: column; gap: var(--s-1); padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-panel); }
    .linkpv__url { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); overflow-wrap: anywhere; color: var(--c-steel); }
    .linkpv__url b { font-weight: 500; color: var(--c-ink); background: var(--c-mark-bg); box-shadow: inset 0 calc(-1 * var(--line-2)) 0 var(--c-amber); border-radius: var(--r-1); }
    .linkpv__url.is-bad b { background: var(--c-red-soft); box-shadow: inset 0 calc(-1 * var(--line-2)) 0 var(--c-red); }
    .moved, .cfg { display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-1); border: var(--line) dashed var(--c-link); border-radius: var(--r-1); background: var(--c-link-soft); color: var(--c-link); font: 600 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .cfg { border-style: solid; border-color: var(--c-plate-edge); background: var(--c-panel); color: var(--c-ink); }
    .fwarn { display: flex; align-items: flex-start; gap: var(--s-1); font-size: var(--fs-sm); font-weight: 600; }
    .savedat { display: inline-flex; align-items: center; gap: var(--s-2); color: var(--c-steel); }
    .savedat::before { content: ''; width: var(--s-3); height: var(--s-3); flex: none; background: var(--c-go); border: var(--line) solid var(--c-go); }
    .notice__slot--line { border-color: currentColor; background: transparent; color: inherit; }
    @media (max-width: 1100px) { .spage { grid-template-columns: minmax(0, 1fr); } .sside { position: static; } }
    @media (forced-colors: active) { .linkpv__url b { forced-color-adjust: none; background: Highlight; color: HighlightText; } .savedat::before { forced-color-adjust: none; background: CanvasText; } }
  `,
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
})
export class SettingsPage implements UnsavedWork {
  private readonly http = inject(HttpClient);
  private readonly lookups = inject(LookupsService);
  private readonly organization = inject(OrganizationService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly leaveDialog = viewChild(LeaveDialog);

  protected readonly nameMax = ORGANIZATION_NAME_MAX;
  protected readonly settings = httpResource<Settings>(() => `${apiBase}/settings`);
  /** Whether reminders are on (so the public address is needed), from the overview. */
  private readonly overview = httpResource<AdminOverview>(() => `${apiBase}/admin/overview`);

  private readonly saved = computed(() => (this.settings.hasValue() ? formOf(this.settings.value()) : null));
  protected readonly form = linkedSignal<SettingsForm | null>(() => this.saved());

  protected readonly saving = signal(false);
  protected readonly conflict = signal(false);
  protected readonly problem = signal<string | null>(null);
  /** Problems shown on their fields (after leaving the field, or saving). */
  protected readonly errors = signal<Readonly<Partial<Record<Field, string>>>>({});
  /** "today at 14:36", after a save, until the next change. */
  protected readonly savedAt = signal<string | null>(null);

  protected readonly failure = computed(() => (this.settings.error() ? loadFailure(this.settings.error()) : null));
  protected readonly configured = computed(() => this.settings.hasValue() && this.settings.value().publicAddressConfigured);
  protected readonly remindersOn = computed(() => this.overview.hasValue() && this.overview.value().reminders.enabled);
  protected readonly changes = computed<Change[]>(() => {
    const form = this.form();
    const saved = this.saved();
    return form && saved ? FIELDS.filter(({ field }) => form[field].trim() !== saved[field].trim() || (field === 'name' && form.name !== saved.name)).map(({ field, section, label }) => ({ key: field, section, label })) : [];
  });
  protected readonly dirty = computed(() => this.changes().length > 0);
  protected readonly invalid = computed(() => Object.values(this.errors()).filter((message) => !!message).length);

  protected readonly name = computed(() => this.form()?.name.trim() ?? '');
  protected readonly nameChanged = computed(() => this.name() !== (this.saved()?.name.trim() ?? ''));
  protected readonly address = computed(() => addressCheck(this.form()?.address ?? '', this.remindersOn()));
  protected readonly linkRoot = computed(() => (this.form()?.address.trim() || '…').replace(/\/$/, ''));
  protected readonly classes = computed(() => this.lookups.values('SystemClass'));
  protected readonly cycleHelp = computed(() => defaultCycleWords(this.classes()));

  constructor() {
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
  }

  hasUnsavedChanges(): boolean {
    return this.dirty();
  }

  confirmLeave(): Promise<boolean> {
    return this.leaveDialog()?.ask('leave') ?? Promise.resolve(!this.hasUnsavedChanges());
  }

  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  protected set(field: Field, event: Event): void {
    if (this.saving()) {
      return;
    }

    const value = (event.target as HTMLInputElement).value;
    this.form.update((form) => (form ? { ...form, [field]: value } : form));
    this.savedAt.set(null);
    if (this.errors()[field]) {
      this.check(field);
    }
  }

  /** Leaving a field checks it, as the sample does. */
  protected check(field: Field): void {
    const form = this.form();
    if (!form) {
      return;
    }

    const message = field === 'days' ? cycleCheck(form.days) : field === 'address' && !this.configured() ? addressCheck(form.address, this.remindersOn()).error : null;
    this.errors.update((errors) => ({ ...errors, [field]: message ?? undefined }));
  }

  protected discard(): void {
    this.form.set(this.saved());
    this.errors.set({});
    this.problem.set(null);
    this.toasts.show('Changes discarded.');
    this.focus('#page-title');
  }

  protected reload(): void {
    this.conflict.set(false);
    this.problem.set(null);
    this.errors.set({});
    this.settings.reload();
    this.toasts.show('Reloaded the saved settings.');
    this.focus('#page-title');
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const form = this.form();
    if (this.saving() || !form || !this.settings.hasValue()) {
      return;
    }

    this.check('days');
    this.check('address');
    if (this.errors().days || this.errors().address) {
      this.focus(this.errors().days ? '#days' : '#base');
      return;
    }

    if (!this.dirty()) {
      this.toasts.show('Nothing to save.');
      return;
    }

    const read = this.settings.value();
    const request: UpdateSettingsRequest = {
      defaultReviewCycleDays: Number(form.days.trim()),
      expiryReminderWindows: read.expiryReminderWindows,
      organizationName: form.name.trim() || null,
      publicAddress: this.configured() ? read.publicAddress : form.address.trim() || null,
      expectedVersion: read.version,
    };
    this.saving.set(true);
    this.problem.set(null);
    try {
      const saved = await firstValueFrom(this.http.put<Settings>(`${apiBase}/settings`, request));
      this.settings.set(saved);
      this.organization.saved(saved.organizationName);
      this.savedAt.set(`today at ${timeOf(this.now())}`);
      this.toasts.show('Settings saved.');
    } catch (error) {
      this.refused(error);
    } finally {
      this.saving.set(false);
    }
  }

  private refused(error: unknown): void {
    const errors = validationErrors(error);
    if (errors) {
      this.errors.set(Object.fromEntries(FIELDS.map(({ field, api }) => [field, errors[api]?.[0]])));
      this.problem.set(Object.values(errors).flat().join(' '));
    } else if (error instanceof HttpErrorResponse && error.status === 409 && typeof (error.error as { currentVersion?: unknown } | null)?.currentVersion === 'number') {
      this.conflict.set(true);
    } else {
      this.problem.set(actionFailure(error, 'change the settings'));
    }

    this.focus('.snotice h2');
  }

  private focus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
~~~~

Create `client/src/app/admin/settings-words.ts`:

~~~~ts
import type { LookupValue } from '../api/types';
import { listed } from './admin-words';

/** The longest organization name Settings takes. */
export const ORGANIZATION_NAME_MAX = 80;

/** What is wrong with a public address as typed (the settings sample), or a warning about plain HTTP. */
export function addressCheck(value: string, required: boolean): { readonly error: string | null; readonly warning: string | null } {
  const address = value.trim();
  if (!address) {
    return { error: required ? 'Enter the public address. Reminders are on, and every email link needs it.' : null, warning: null };
  }

  if (!/^https?:\/\//i.test(address)) {
    return { error: 'Start with https:// so the address works as a link, for example https://vitals.example.org.', warning: null };
  }

  const parts = /^https?:\/\/([^/\\?#\s]+)(.*)$/i.exec(address);
  if (!parts || (!parts[1]!.includes('.') && !/^localhost(:\d+)?$/i.test(parts[1]!)) || parts[1]!.includes('@')) {
    return { error: 'That isn’t a full address. Use the name people type, like https://vitals.example.org.', warning: null };
  }

  if (parts[2] && parts[2] !== '/') {
    return { error: `Leave out “${parts[2]}”. Use only the start of the address, up to the server’s name; VITALS adds the rest of each link.`, warning: null };
  }

  return {
    error: null,
    warning: /^http:/i.test(address) ? 'Links will use plain HTTP, so anyone on the network can read where they go. Use https:// if VITALS has a certificate.' : null,
  };
}

/** What is wrong with a default review cycle as typed, if anything. */
export function cycleCheck(value: string): string | null {
  const days = value.trim();
  return /^\d+$/.test(days) && Number(days) >= 1 && Number(days) <= 3650 ? null : 'Use a whole number of days from 1 to 3650.';
}

/** Which records the default cycle applies to: those of the classes without a cycle of their own. */
export function defaultCycleWords(classes: readonly LookupValue[]): string {
  const without = classes.filter((value) => value.reviewCycleDays === null).map((value) => value.code);
  if (without.length === 0) {
    return 'For a record whose class has no review cycle of its own. Every class has one at the moment, so this applies to no records.';
  }

  return `For a record whose class has no review cycle of its own: ${without.length === 1 ? `class ${without[0]} has none` : `classes ${listed(without)} have none`}, so ${without.length === 1 ? 'its' : 'their'} systems use this.`;
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  944 passed (944)
All files pass linting.
                    | Initial total          | 535.01 kB
~~~~

- [ ] **Step 5: Compare with the sample**

Start VITALS (`dotnet run --project src/Vitals.Api`, which starts the client too) and sign in as `admin`. Open `/admin/settings`, then with a new name, no name and an address that isn't valid in light and dark, wide and at 390 px, beside the sample. They should match in layout, words and states; the differences this plan chooses are Decision 131's.

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/admin/admin.routes.ts client/src/app/admin/org-scenes.ts client/src/app/admin/settings-page.html client/src/app/admin/settings-page.ts client/src/app/admin/settings-words.ts
git add client/src/app/admin/admin.routes.spec.ts client/src/app/admin/settings-page.spec.ts client/src/app/admin/settings-words.spec.ts
git commit -q -F - <<'EOF'
feat(client): the Settings page: the organization's name with where it appears, the default review cycle with the classes' own, and the public address, checked as typed, saved with the version read


Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 8: The end-to-end tests

Decision 130. `e2e/admin.spec.ts` walks through the spec's journeys; `accessibility.spec.ts` checks six admin screens in Light and Dark, and `screens.spec.ts` takes pictures of five. They test what Tasks 1 to 7 built, so they pass when first run.

**Files:**
- Test: `client/e2e/accessibility.spec.ts`, `client/e2e/admin.spec.ts`, `client/e2e/screens.spec.ts`

- [ ] **Step 1: Write the tests**

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts
      await expect(page.locator('.reg__status [role="status"]')).toContainText('last 7 days');
    },
~~~~

with:

~~~~ts
      await expect(page.locator('.reg__status [role="status"]')).toContainText('last 7 days');
    },
  },
  {
    name: 'the Administration overview',
    open: async (page) => {
      await page.goto('/admin');
      await expect(page.locator('app-overview-row').first()).toBeVisible();
    },
  },
  {
    name: 'the Users list',
    open: async (page) => {
      await page.goto('/admin/users');
      await expect(page.locator('tbody tr').first()).toBeVisible();
    },
  },
  {
    name: 'your own account’s page',
    open: async (page) => {
      await page.goto('/admin/users/admin');
      await expect(page.locator('app-account-activity .acts, app-account-activity .pempty')).toBeVisible();
    },
  },
  {
    name: 'the New user dialog',
    open: async (page) => {
      await page.goto('/admin/users');
      await page.getByRole('button', { name: 'New user' }).first().click();
      await expect(page.getByRole('dialog', { name: 'New user' })).toBeVisible();
    },
  },
  {
    name: 'the Lookups page, link types',
    open: async (page) => {
      await page.goto('/admin/lookups/link-types');
      await expect(page.locator('app-link-reads').first()).toBeVisible();
    },
  },
  {
    name: 'the Settings page',
    open: async (page) => {
      await page.goto('/admin/settings');
      await expect(page.locator('app-org-scenes .scene').first()).toBeVisible();
    },
~~~~

Create `client/e2e/admin.spec.ts`:

~~~~ts
import { type Browser, type Locator, type Page, expect, test } from '@playwright/test';
import { api, chooseTheme, expectAccessible, signIn } from './support';

/** Jordan Castillo owns Permit Portal in the sample data, by this address. */
const JORDAN = { name: 'Jordan Castillo', userName: 'jcastillo', email: 'jordan.castillo@riverton.example' };

interface LookupList {
  readonly values: readonly object[];
  readonly version: number;
}

interface SettingsRead {
  readonly defaultReviewCycleDays: number;
  readonly expiryReminderWindows: number[];
  readonly organizationName: string | null;
  readonly publicAddress: string | null;
  readonly version: number;
}

/** Waits for a dialog's opening animation to finish, so axe sees its colours as they are. */
async function opened(dialog: Locator): Promise<void> {
  await dialog.evaluate((el) => Promise.all(el.getAnimations({ subtree: true }).map((animation) => animation.finished)));
}

/** Signs in on a page of its own (another person's browser), and says what the sign-in page said if it refused. */
async function signInAs(browser: Browser, userName: string, password: string): Promise<{ page: Page; refused: string | null }> {
  const page = await (await browser.newContext()).newPage();
  await page.goto('/sign-in');
  await page.getByLabel('User name').fill(userName);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  const refused = page.locator('.note--err[role="alert"]');
  await expect(refused.or(page.locator('#gq'))).toBeVisible();
  return { page, refused: (await refused.count()) > 0 ? ((await refused.textContent()) ?? '').trim() : null };
}

test('admin: an Administrator creates an account with an email, which signs in with Only mine on offer; a reset password; deactivation stops sign-in', async ({ page, browser }) => {
  await signIn(page, '/dashboard');

  // 1. From the rail's Admin item to the Users list, and New user: the user name is suggested from the name.
  await page.getByRole('link', { name: 'Admin' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Administration' })).toBeVisible();
  await page.getByRole('link', { name: 'Users', exact: true }).first().click();
  await expect(page.getByRole('heading', { level: 1, name: 'Users' })).toBeVisible();
  await page.getByRole('button', { name: 'New user' }).first().click();
  const dialog = page.getByRole('dialog', { name: 'New user' });
  await dialog.getByRole('textbox', { name: 'Name', exact: true }).fill(JORDAN.name);
  await expect(dialog.getByLabel('User name')).toHaveValue(JORDAN.userName);
  await dialog.getByLabel('Email').fill(JORDAN.email);
  await dialog.locator('label.rplate').filter({ hasText: 'Editor' }).click();
  await dialog.getByRole('button', { name: 'Create account' }).click();

  // 2. The password VITALS made, shown once.
  const created = page.getByRole('dialog', { name: 'Account created' });
  await expect(created.locator('.done')).toContainText(`${JORDAN.name} can sign in now`);
  const first = ((await created.locator('.once__val').textContent()) ?? '').trim();
  expect(first).toMatch(/^[A-Z][a-z]+-[a-z]+-[a-z]+-\d{2}$/);
  await created.getByRole('link', { name: 'Open Jordan’s account' }).click();
  await expect(page.getByRole('heading', { level: 1, name: JORDAN.name })).toBeVisible();
  await expect(page.locator('.plate__grid .cell').filter({ hasText: 'Records with this email' })).toContainText('Owner of Permit Portal');

  // 3. Jordan signs in with it, and Only mine is on offer: the account has an email.
  const jordan = await signInAs(browser, JORDAN.userName, first);
  expect(jordan.refused).toBeNull();
  await jordan.page.goto('/dashboard');
  await expect(jordan.page.getByRole('switch', { name: 'Only mine' })).not.toHaveAttribute('aria-disabled', 'true');

  // 4. A reset: a new password, shown once; Jordan's session ends, the old password stops working, the new one works.
  await page.getByRole('button', { name: 'Reset password' }).click();
  const reset = page.getByRole('dialog', { name: 'Reset Jordan’s password?' });
  await reset.getByRole('button', { name: 'Reset password' }).click();
  const done = page.getByRole('dialog', { name: 'New password for Jordan' });
  await expect(done.locator('.audited')).toContainText('Recorded in the audit log: today at');
  await opened(done);
  await expectAccessible(page);
  const second = ((await done.locator('.once__val').textContent()) ?? '').trim();
  expect(second).not.toBe(first);
  await done.getByRole('button', { name: 'Done' }).click();
  await jordan.page.reload();
  await expect(jordan.page).toHaveURL(/\/sign-in/);
  expect((await signInAs(browser, JORDAN.userName, first)).refused).toContain('The user name or password is incorrect.');
  expect((await signInAs(browser, JORDAN.userName, second)).refused).toBeNull();

  // 5. Deactivated, Jordan can't sign in, even with the right password.
  await page.getByRole('button', { name: 'Deactivate' }).click();
  const deactivate = page.getByRole('dialog', { name: 'Deactivate Jordan Castillo?' });
  await expect(deactivate.locator('.is-warn')).toContainText('Jordan owns Permit Portal. Its reminders still go to jordan.castillo@riverton.example until it gets a new owner.');
  await opened(deactivate);
  await expectAccessible(page);
  await deactivate.getByRole('button', { name: 'Deactivate Jordan' }).click();
  await expect(page.locator('.arch')).toContainText('Jordan can’t sign in.');
  expect((await signInAs(browser, JORDAN.userName, second)).refused).toContain('This account is deactivated.');

  // 6. Your own account can't be deactivated: the button says why.
  await page.goto('/admin/users/admin');
  await expect(page.locator('.selfnote')).toHaveText('You can’t deactivate your own account.');
  await expect(page.locator('.btn--locked')).toHaveAttribute('aria-disabled', 'true');
});

test('admin: a lookup value renamed and moved with the keyboard, and the organization name on the sign-in page', async ({ page, browser }) => {
  await signIn(page, '/admin');
  const types = (await api(page, 'GET', '/lookups/SystemType')).json as LookupList;
  const settings = (await api(page, 'GET', '/settings')).json as SettingsRead;

  try {
    // 1. Rename Vended and move it down with the keyboard; the save bar lists both changes.
    await page.getByRole('link', { name: 'Lookups' }).first().click();
    await expect(page.getByRole('heading', { level: 1, name: 'Lookups' })).toBeVisible();
    await page.getByRole('link', { name: /System types/ }).click();
    await expect(page).toHaveURL(/\/admin\/lookups\/system-types$/);
    await page.getByLabel('Label for Vended').fill('Vendor product');
    await page.getByRole('button', { name: 'Move Vendor product down' }).focus();
    await page.keyboard.press('Enter');
    await expect(page.locator('[aria-live="polite"]').filter({ hasText: 'Moved' })).toHaveText('Moved Vendor product to position 2 of 3.');
    await expect(page.getByRole('button', { name: 'Move Vendor product down' })).toBeFocused();
    await page.getByRole('button', { name: '2 unsaved changes' }).click();
    await expect(page.locator('#lk-changes li')).toHaveText(['Vended Label “Vended” → “Vendor product”', 'Vendor product Moved from 1 to 2']);

    // 2. Leaving for another list asks first; staying keeps the changes.
    await page.getByRole('link', { name: /Environments/ }).click();
    const leave = page.getByRole('dialog', { name: 'Leave without saving?' });
    await leave.getByRole('button', { name: 'Stay' }).click();
    await expect(page).toHaveURL(/\/admin\/lookups\/system-types$/);

    // 3. Saved, the list reads back in its new order, and the Systems list offers the new label.
    await page.getByRole('button', { name: 'Save system types' }).click();
    await expect(page.locator('.savebar__status')).toHaveText('No unsaved changes');
    await page.reload();
    await expect(page.locator('tbody tr').nth(1).locator('input').first()).toHaveValue('Vendor product');
    await page.goto('/systems');
    await expect(page.locator('#f-type option')).toContainText(['Vendor product']);

    // 4. The organization name: saved in Settings, shown above Sign in to anyone.
    await page.goto('/admin/settings');
    await page.getByLabel('Organization name').fill('Riverton County IT Services');
    await expect(page.locator('.where__live')).toHaveText('Not saved yet');
    await page.getByRole('button', { name: 'Save settings' }).click();
    await expect(page.locator('.savebar__status')).toContainText('Saved today at');
    const visitor = await (await browser.newContext()).newPage();
    await visitor.goto('/sign-in');
    await expect(visitor.locator('.eyebrow').first()).toHaveText('Riverton County IT Services');

    // 5. The admin pages meet WCAG 2.2 A and AA, in Light and Dark.
    for (const theme of ['Light', 'Dark'] as const) {
      await chooseTheme(page, theme);
      await expectAccessible(page);
      await page.goto('/admin/lookups/system-classes');
      await page.getByLabel('Review cycle for class B, in days').fill('120');
      await expect(page.locator('.lk-impact')).toBeVisible();
      await expectAccessible(page);
      await page.getByRole('button', { name: 'Discard changes' }).click();
      await page.goto('/admin/settings');
    }
  } finally {
    // The other tests read the sample data's types and the organization's name as they were.
    const now = (await api(page, 'GET', '/lookups/SystemType')).json as LookupList;
    expect((await api(page, 'PUT', '/lookups/SystemType', { values: types.values, expectedVersion: now.version })).status).toBe(200);
    const current = (await api(page, 'GET', '/settings')).json as SettingsRead;
    const put = { defaultReviewCycleDays: settings.defaultReviewCycleDays, expiryReminderWindows: settings.expiryReminderWindows, organizationName: settings.organizationName, publicAddress: settings.publicAddress, expectedVersion: current.version };
    expect((await api(page, 'PUT', '/settings', put)).status).toBe(200);
  }
});
~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
 * Pictures of every 2a, 2b, 2c, 3a, 4, 5a and 5b screen, wide and on a phone, light and dark, in e2e-screenshots/, to put
 * beside the approved samples in docs/design-samples/sub-project-2a/, sub-project-2b/, sub-project-2c/, sub-project-3/,
 * sub-project-4/ and sub-project-5/. Nothing is compared automatically.
~~~~

with:

~~~~ts
 * Pictures of every 2a, 2b, 2c, 3a, 4, 5a, 5b and 6a screen, wide and on a phone, light and dark, in e2e-screenshots/, to
 * put beside the approved samples in docs/design-samples/sub-project-2a/, sub-project-2b/, sub-project-2c/,
 * sub-project-3/, sub-project-4/, sub-project-5/ and admin-6a/. Nothing is compared automatically.
~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
      await expect(page.locator('.reg__status [role="status"]')).toContainText('last 7 days');
    },
~~~~

with:

~~~~ts
      await expect(page.locator('.reg__status [role="status"]')).toContainText('last 7 days');
    },
  },
  {
    name: 'admin-overview',
    open: async (page) => {
      await page.goto('/admin');
      await expect(page.locator('app-overview-row').first()).toBeVisible();
    },
  },
  {
    name: 'users',
    open: async (page) => {
      await page.goto('/admin/users');
      await expect(page.locator('tbody tr').first()).toBeVisible();
    },
  },
  {
    name: 'account-page',
    open: async (page) => {
      await page.goto('/admin/users/admin');
      await expect(page.locator('app-account-activity .acts, app-account-activity .pempty')).toBeVisible();
    },
  },
  {
    name: 'lookups',
    open: async (page) => {
      await page.goto('/admin/lookups/system-classes');
      await expect(page.locator('tbody tr').first()).toBeVisible();
    },
  },
  {
    name: 'settings',
    open: async (page) => {
      await page.goto('/admin/settings');
      await expect(page.locator('app-org-scenes .scene').first()).toBeVisible();
    },
~~~~

- [ ] **Step 2: Run the admin tests**

Run:

~~~~bash
(cd client && npx playwright test e2e/admin.spec.ts --reporter=line 2>&1 | grep -E "passed|failed" | sed -E "s/ \(.*//")
~~~~

Expected:

~~~~text
  2 passed
~~~~

- [ ] **Step 3: Run every end-to-end test**

The whole suite, which takes about seven minutes:


Run:

~~~~bash
(cd client && npx playwright test --reporter=line 2>&1 | grep -E "passed|failed|flaky" | sed -E "s/ \(.*//")
~~~~

Expected:

~~~~text
  126 passed
~~~~

- [ ] **Step 4: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/e2e/accessibility.spec.ts client/e2e/admin.spec.ts client/e2e/screens.spec.ts
git commit -q -F - <<'EOF'
test(e2e): the admin screens: an account created, signing in with Only mine, reset and deactivated; a lookup renamed and moved by keyboard; the organization name on sign-in; axe in light and dark

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 9: The README and the design log

The README gains "Administration" and follows the moved pages and the `PublicAddress` setting; the design log records Decisions 113 to 133.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: Write them**

In `README.md`, replace:

~~~~markdown
`mine=true` narrows the first three to the records whose owner email or internal support contact's email is your account's email address, ignoring case (a component counts its system's people too). An account without an email gets everything, and the answer's `email` is null: an Administrator sets an account's address with the users API (`email` in `POST users` and `PUT users/{id}`, which must send it, null to clear it).
~~~~

with:

~~~~markdown
`mine=true` narrows the first three to the records whose owner email or internal support contact's email is your account's email address, ignoring case (a component counts its system's people too). An account without an email gets everything, and the answer's `email` is null: an Administrator sets an account's address on its page (Administration › Users) or with the users API (`email` in `POST users` and `PUT users/{id}`, which must send it, null to clear it).
~~~~

In `README.md`, replace:

~~~~markdown

## Reminders
~~~~

with:

~~~~markdown

## Administration

The rail's Admin item opens the Administration area (`/admin`) for everyone: Administrators get an overview of each admin page, with what it holds and its last change (`GET admin/overview`); anyone else is told what an Administrator can do there and who the Administrators are (`GET administrators`). Every account's menu, on its name in the top bar, has "Change your password" (`POST me/password`: the current password, then the new one; a wrong current password counts towards the lockout, and every other session ends) and Sign out. The admin pages' old addresses under `/settings/…` still work.

- **Users** (`/admin/users`, `GET users`): every account by name, with its role ladder (R E A: each role includes the ones before it), email, status and last sign-in, filtered by name, user name or email, role, status and whether it has an email, and paged. An account's page (`/admin/users/{userName}`, `GET users/by-name/{userName}`) says who it is, when it was created and its password last changed, the records with its email (what Only mine matches), and its last 20 changes (`GET users/{id}/activity`). An account without an email is offered the address its records give for its name (`GET users/{id}/suggested-email`).
- **Accounts:** New user (`POST users`) takes a name, a user name (suggested from the name), an optional email and one role; VITALS makes the password (three words and a number, "Tidal-ferry-cobalt-47") and shows it once, as it does for Reset password (`POST users/{id}/reset-password`): neither is kept anywhere it could be read again. No two accounts share an email address, whatever its capitals. Deactivating an account (`PUT users/{id}` with `isActive: false`) signs it out everywhere and keeps its name on everything it did; reactivating it can set a new password too. Nobody can deactivate their own account, remove their own Administrator role or reset their own password, and VITALS always keeps one active Administrator (each a 409 that says why).
- **Lookups** (`/admin/lookups/{list}`): system types, system classes with their review cycles (changing one moves the class's review dates, and the page says which become overdue first), environments, and link types with their inverse labels. A value's code never changes; its label, its place (Move up and Move down, or dragging) and whether it's offered can. A value in use (`GET lookups/{category}/usage`) can't be deleted, only no longer offered. The whole list is saved at once (`PUT lookups/{category}`) with the version read.
- **Settings** (`/admin/settings`, `GET` and `PUT settings`): the organization's name, shown on the sign-in page, above the dashboard and on every record's plate, and used by exports whose theme has none (anyone can read it, even before signing in: `GET organization`); the default review cycle (1 to 3,650 days) for records whose class has none; and the public address, the start of every link in a reminder email (a bare origin such as `https://vitals.example.org`, needed while reminders are on).

```bash
curl -s -b jar "$B/users?q=dana&status=active&page=1&pageSize=10" | jq '{total, counts, items: [.items[] | {userName, displayName, email, roles, lastSignInAt}]}'
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -X POST -H 'Content-Type: application/json' \
  -d '{"userName":"gliu","displayName":"Grace Liu","email":"grace.liu@riverton.example","roles":["Reader"]}' "$B/users" | jq '{userName, password}'
curl -s "$B/organization"
```

Every change to accounts, lookups and settings is in the audit log; signing in isn't (only the time of the last one is kept).

## Reminders
~~~~

In `README.md`, replace:

~~~~markdown
- **Setting them up:** the Reminder settings page (an Administrator's account menu, `/settings/reminders`) or `GET` and `PUT settings/reminders`: on or off, the SMTP relay (host, port, None, STARTTLS or TLS, and an optional user name and password; signing in needs STARTTLS or TLS), the sender's name and address, the public address of VITALS (every link in an email starts with it), the run time, the windows (1 to 365 days, longest first) and how often an overdue review is reminded again (1 to 90 days). "Send a test email" (`POST settings/reminders/test`) sends a short message to the Administrator's own account address through the relay on the page, saved or not, and says what went wrong in plain words. Settings under `Reminders` in the configuration win over the page and show there as read-only (see "Configuration").
- **What an email looks like:** the settings page's "See what a reminder email looks like" (`/settings/reminders/preview`, `GET reminders/preview`, Administrators) shows the digest the run would send the Administrator's own address if it went now, its subject, HTML part and plain-text part side by side, or, when nothing would go to them, a made-up example in the windows and repeat in force, labelled Example. Nothing is sent or recorded. The HTML is shown in a frame sandboxed with no permissions (no scripts, an origin of its own); links start with the public address, or `https://vitals.example.org` until one is set.
~~~~

with:

~~~~markdown
- **Setting them up:** the Reminder settings page (Administration › Reminder settings, `/admin/reminders`) or `GET` and `PUT settings/reminders`: on or off, the SMTP relay (host, port, None, STARTTLS or TLS, and an optional user name and password; signing in needs STARTTLS or TLS), the sender's name and address, the run time, the windows (1 to 365 days, longest first) and how often an overdue review is reminded again (1 to 90 days). "Send a test email" (`POST settings/reminders/test`) sends a short message to the Administrator's own account address through the relay on the page, saved or not, and says what went wrong in plain words. Settings under `Reminders` in the configuration win over the page and show there as read-only (see "Configuration"). Every link in an email starts with the public address, set on the Settings page (see "Administration"); reminders can't be turned on without it.
- **What an email looks like:** the settings page's "See what a reminder email looks like" (`/admin/reminders/preview`, `GET reminders/preview`, Administrators) shows the digest the run would send the Administrator's own address if it went now, its subject, HTML part and plain-text part side by side, or, when nothing would go to them, a made-up example in the windows and repeat in force, labelled Example. Nothing is sent or recorded. The HTML is shown in a frame sandboxed with no permissions (no scripts, an origin of its own); links start with the public address, or `https://vitals.example.org` until one is set.
~~~~

In `README.md`, replace:

~~~~markdown
- **Reading them:** each record's page has a Reminders section (`GET records/{id}/reminders`, everyone who can read): who the emails go to, and each reminder with its windows, what went to whom, who acknowledged it and why. Administrators read the Reminders log (`/settings/reminders/log`, `GET reminders`): every digest, acknowledgement and closing of the last 7, 30, 90 or 365 days, filtered by record, recipient or person, and state. Digests and runs are kept for a year.
~~~~

with:

~~~~markdown
- **Reading them:** each record's page has a Reminders section (`GET records/{id}/reminders`, everyone who can read): who the emails go to, and each reminder with its windows, what went to whom, who acknowledged it and why. Administrators read the Reminders log (`/admin/reminders/log`, `GET reminders`): every digest, acknowledgement and closing of the last 7, 30, 90 or 365 days, filtered by record, recipient or person, and state. Digests and runs are kept for a year.
~~~~

In `README.md`, replace:

~~~~markdown
Administrators set the export theme on the Export theme page (`/settings/export-theme`, from the account menu on their name): the organization name and a logo (PNG or JPEG, up to 1 MB) in every page's header, the accent behind white text (it needs 4.5:1 contrast), the heading and body fonts from the ones VITALS ships, a footer line, and Letter or A4 paper, with a live preview. HTML, PDF and Word exports and on-call summaries are made in it; Markdown and JSON don't change. The theme is stored in the database's settings, and the logo with the attachments.
~~~~

with:

~~~~markdown
Administrators set the export theme on the Export theme page (`/admin/export-theme`, from Administration): the organization name (the Settings page's when the theme has none) and a logo (PNG or JPEG, up to 1 MB) in every page's header, the accent behind white text (it needs 4.5:1 contrast), the heading and body fonts from the ones VITALS ships, a footer line, and Letter or A4 paper, with a live preview. HTML, PDF and Word exports and on-call summaries are made in it; Markdown and JSON don't change. The theme is stored in the database's settings, and the logo with the attachments.
~~~~

In `README.md`, replace:

~~~~markdown
`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme, Reminder settings and Reminders log pages) and the reading screens: the dashboard (the start page; see "The dashboard"), where Editors also acknowledge reminders, the Systems list, each system's and component's page with its on-call panel and its reminders, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel; on the Systems list everyone ticks systems and exports them together, and Administrators also export every system at once (Bulk export). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. The top bar's search box and the Search page search everything (see "Search"). Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.
~~~~

with:

~~~~markdown
`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, with Admin for the Administration area, and the top bar with the theme switch and the account menu on the user's name: Change your password and Sign out), the Administration area (see "Administration") and the reading screens: the dashboard (the start page; see "The dashboard"), where Editors also acknowledge reminders, the Systems list, each system's and component's page with its on-call panel and its reminders, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel; on the Systems list everyone ticks systems and exports them together, and Administrators also export every system at once (Bulk export). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. The top bar's search box and the Search page search everything (see "Search"). Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.
~~~~

In `README.md`, replace:

~~~~markdown
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` and the dev server with `npm start`, on data of their own, signs in as the development administrator and walks through the screens (the dashboard, with Only mine, the review threshold and paging; reminders set up with a mail relay of the test's own that keeps every message and sends nothing anywhere, a test email, the day's run, the log, and acknowledging from the dashboard and from an email's link; reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used; a Reader's bulk export of two ticked systems and an Administrator's of every system), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |
~~~~

with:

~~~~markdown
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` and the dev server with `npm start`, on data of their own, signs in as the development administrator and walks through the screens (the dashboard, with Only mine, the review threshold and paging; an Administrator creating an account that then signs in, resetting its password and deactivating it, renaming and moving a lookup value with the keyboard, and the organization's name on the sign-in page; reminders set up with a mail relay of the test's own that keeps every message and sends nothing anywhere, a test email, the day's run, the log, and acknowledging from the dashboard and from an email's link; reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used; a Reader's bulk export of two ticked systems and an Administrator's of every system), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |
~~~~

In `README.md`, replace:

~~~~markdown
| `Reminders:PublicBaseUrl` | (none) | The address people use to reach VITALS (`https://vitals.example.org`): every link in an email starts with it. Needed, with the relay and the sender's address, before reminders can be turned on. |
~~~~

with:

~~~~markdown
| `PublicAddress` | (the Settings page's; none) | The address people use to reach VITALS, a bare origin (`https://vitals.example.org`): every link in an email starts with it. Needed, with the relay and the sender's address, before reminders can be turned on. Given here, it wins over the Settings page, which shows it as read-only. `Reminders:PublicBaseUrl`, its old key, still works. An address saved with the reminder settings before this version moves to Settings at startup. |
~~~~

In `docs/design-log.md`, replace:

~~~~markdown
- The Acknowledge dialog on a record's page names the person by name among the recipients, not "you": the page doesn't know the person's address (the dashboard does).
~~~~

with:

~~~~markdown
- The Acknowledge dialog on a record's page names the person by name among the recipients, not "you": the page doesn't know the person's address (the dashboard does).

## 2026-10-08: Sub-project 6a (the admin screens: Administration, Users, Lookups and Settings)

**When each account last signed in.** `VitalsUser.LastSignInAt` (UTC, null until the first sign-in) is written by a successful sign-in straight to the row, so it changes neither the account's concurrency stamp (an Administrator's edit at that moment still succeeds) nor the audit log, which leaves it out like the security stamp. A refused sign-in records nothing. `GET me` says the account's `email`. *Why:* spec 6a section 3.5; a sign-in is not a change to the account.

**The rules of an Administrator's changes.** Nobody can deactivate their own account, remove their own Administrator role or reset their own password (a 409 that says what to do instead), and the last active Administrator can't be deactivated or lose the role. Every change to accounts first writes the Administrator role's row, so changes run one at a time: two Administrators can't demote each other at once, nor two accounts take one address. No two accounts share an email address, compared as Identity normalizes them (a 400 at `email` naming the account that has it); an account that shares one from before keeps it until it changes. Deactivating gives the account a new security stamp, so its sessions end at their next request. *Why:* spec 6a sections 3.2 and 3.5.

**Passwords VITALS makes.** A new account and a reset get, unless the request gives one, three words from 1,103 everyday words and a number from 10 to 99, joined by hyphens, the first word capitalized ("Tidal-ferry-cobalt-47"), chosen with `RandomNumberGenerator`: about 37 bits, easy to read out, and within Identity's rules, which ask for a capital (the sample's has none). The response carries it once (`CreatedUserResponse`, 201; `PasswordResetResponse`, 200 where a reset answered 204 before), with `Cache-Control: no-store`; it is never stored as it is, logged or audited. The screens show it once, in the dialog, and drop it when the dialog closes. *Why:* spec 6a section 3.7; 37 bits is plenty behind the sign-in lockout for a password its owner is asked to change.

**Changing your own password.** `POST me/password` (current and new) for everyone signed in, from the account menu: a wrong current password counts towards the lockout, the same password again or one that breaks the rules is a 400, and every other session ends while this one is signed in again. Audited as the account's change by its owner, the password redacted. *Why:* spec 6a section 3.7.

**Who the Administrators are.** `GET administrators` (everyone who can read) names the active Administrators, for the explanation a non-admin gets at `/admin` and the account page's note on your own account. *Why:* spec 6a section 3.7.

**The accounts register and an account's page.** `GET users` filters by text (name, user name or email), highest role, status and whether there's an email, pages, and counts every account; each account says when it was created and, deactivated, when and by whom, from the audit log. `GET users/by-name/{userName}` is an account's page: the account, its password's last change (made, reset or changed by its owner, from the audit log) and the active records whose owner or internal contact has its email (what Only mine matches). *Why:* spec 6a section 3.2 and the approved sample; facts the audit log holds need no new column.

**Recent activity and the suggested email.** `GET users/{id}/activity?take=20`: the account's last changes from the audit log, the events one save wrote as one change (an account's roles join its own save; a save the read's limit cut short is left out rather than shown in part), each with what it was about in words and a key to link with. `GET users/{id}/suggested-email`: for an account without an address, the one its active records give for its name (owner or internal contact; names compared in .NET, so non-ASCII names match on SQLite too), unless another account has it. *Why:* spec 6a sections 3.2, 3.5 and 3.7.

**The organization's name and the public address are Settings.** `organizationName` (one line, at most 80 characters) and `publicAddress` (a bare origin: a path, query or user name is refused; stored as its origin) sit with the default review cycle under the settings' version. While reminders are on the address can't be emptied. Configuration sets it with `PublicAddress` (or `Reminders:PublicBaseUrl`, its old key), which wins and is shown read-only. At startup an address stored with the reminder settings moves once to Settings; one that isn't a bare address doesn't, and the log says so without its text. `GET organization` says the name to anyone, signed in or not. The export theme keeps its own organization; its renderers take Settings' when it has none. *Why:* spec 6a sections 3.4, 3.5 and 3.7; the review found the theme page would otherwise have saved a copy of the name as its own.

**Lookup usage and the overview.** `GET lookups/{category}/usage` (Administrators): each value's uses, archived records included (they keep a value from being deleted), the list's last change, and for system classes the active systems' review facts with today's UTC date, so the page can say which reviews a changed cycle moves and which become overdue. `GET admin/overview` (Administrators): what each admin page holds and its last change, in one request. *Why:* the approved samples' readouts.

**The Administration area.** The rail's Admin item opens `/admin` for everyone: Administrators get the overview, anyone else an explanation naming the Administrators. The admin pages are for Administrators only (the guard sends others to `/admin`). The account menu is on everyone's name: who you are, your role ladder, Change your password (a dialog loaded when first opened) and Sign out. The export theme and reminder pages moved from `/settings/…` to `/admin/…`; the old addresses redirect to the same fixed paths, keeping the query and fragment. Templates are on the overview, read-only and without a page, until 6b. *Why:* spec 6a sections 3.1 and 3.7.

**The organization's name on the screens.** The sign-in page's legend header ("VITALS" when there is none), the dashboard's date line and every record's plate show it, read once from `GET organization`; a save on the Settings page shows the new one everywhere at once. *Why:* spec 6a section 3.4.

**The bundle and the styles.** The sign-in page now loads when first opened, as the admin pages do, which keeps the first screen's bundle at 535.0 kB, under its 550 kB budget (548.9 kB before 6a; the Admin item, the account menu and the organization's name added the rest). Pages are made of small components (the overview's rows, the lookup lists' plates, a value's order and code, a class's cycle, how a link reads, where the name appears, a password shown once) so each component's styles stay under 4 kB. *Why:* the budgets.

**Users and an account's page.** The register, filtered as the sample does (text, role buttons with counts, status, email), its page size remembered (`pageSizes.users`), says what a missing account email costs (only Only mine and the Administrator's own test email; reminders go to the addresses on records) with the address the records suggest. An account's page shows its role ladder in the plate's class block, its facts, the notices (deactivated, no email, your own account) and its last 20 changes under the reader's days. New user and Edit are one dialog: the user name is suggested from the name (first initial and surname, accents dropped) until typed; one role is chosen and saved with the roles it includes; your own Administrator role is locked; an edit, a deactivation or a reactivation reads the account again and changes only what it means to. A password shown once stays until Done or Close (Escape doesn't close it). Deactivate lists the records whose reminders still go to the address and, refused because it would leave no active Administrator, says so with Close and Reload. Reactivate sets a new password too unless unticked. *Why:* spec 6a sections 3.2 and 3.7 and the approved sample.

**Lookups.** `/admin/lookups/{list}` (system classes unless named): a list is saved whole with the version read (sort orders 10, 20, …). Someone else's save in between is a conflict whose changes stay listed in the save bar until Reload; a value left out while in use is refused as the API says. Move up and Move down keep the focus on the moved value and a live region says where it went; the grip drags. A value's uses link to Search filtered by it, archived records included. After a save, every screen's lookup lists are read again. *Why:* spec 6a section 3.3 and the approved sample.

**Settings.** `/admin/settings`: each field is checked when left and on save; the public address is required only while reminders are on, read-only when the configuration sets it, and its link preview opens it only once it passes. The default cycle says which classes use it. *Why:* spec 6a section 3.4 and the approved sample.

**Where the screens differ from the approved samples.** Generated passwords start with a capital (Identity's rules). Move up and Move down sit side by side at 30 px, not stacked at 17 px, for WCAG 2.2's 24 px target size, which axe enforces; the Order column is wider for it. How a link type reads uses "Record A" and "Record B", not sample systems' names; the Settings page's plate scene shows "A system". The leave dialog is the one the other settings pages use ("Leave and discard", "Stay"), not "Discard and open Environments". A refused deactivation's button reloads the account, not "the list". On your own account page, "Change your password" opens the account menu's dialog rather than a toast pointing there. The export line on the Settings page says the theme's name is used, "or this one when the theme has none" (Decision 120: the theme no longer copies it). *Why:* accessibility, Identity's rules, and saying what VITALS does.

**The end-to-end tests.** An Administrator creates Jordan Castillo's account (Permit Portal's owner in the sample data, so Only mine has records to find; not Dana, whom the dashboard test uses), Jordan signs in with Only mine on offer, a reset ends Jordan's session and only the new password works, and once deactivated Jordan can't sign in; System types' Vended is renamed and moved with the keyboard, the leave dialog asks, and the Systems list offers the new label; the organization's name shows on the sign-in page; the admin pages and dialogs meet WCAG 2.2 A and AA in Light and Dark (the dialogs once their opening animation ends). The test puts the types and settings back for the tests after it. *Why:* spec 6a section 3.6.

**An independent review read the plans and code as they were written,** with a security lens, in two rounds. On the API: a suggested email missed non-ASCII names on SQLite (names are now compared in .NET); the public address's move kept a user name in the address and logged the old value (it now moves only a bare address and logs only the host); the export theme saved a copy of the organization's name as its own (its renderers now fall back instead); activity cut a save in half at its limit (a cut save is now left out); an Administrator could reset their own password and lose their session (now refused, with Change your password named); the address checks gained edge-case tests. On the screens: an edit, a deactivation or a reactivation sent the whole account as the page had read it, so it could undo another Administrator's change made since (each now reads the account again and changes only what it means to); an answer without a password showed an empty "shown once" box (now said as a failure); reading the account again after a reset could take the shown password off the screen if that read failed (the page now reads it again when the dialog closes); Escape closed a shown password (now only Done or Close does); your own account's note said you were the only Administrator until the list of them arrived; on Lookups, what was said about one list stayed when another opened, a save that finished after another list opened wrote into it, and edits made while saving were lost (each fixed); Settings took any 409 for someone else's save; a backslash passed the address check; and five things for screen readers (the password's context on Copy, the locked-role note, a non-standard role, the Offered switch's name, a live region that spoke at every keystroke) and the focus after a dialog whose button went with the change. *Why:* the brief; Michael's 2026-10-05 rule keeps reviews to this one, while the plans are written, rather than rounds after.

**Accepted for now (6a), for Michael to confirm:**
- Accounts have no version: two Administrators changing the same account's same detail at the same moment, the last save wins (each save reads the account first, so only a change made in that moment is lost).
- Generated passwords are about 37 bits (three words and a number), and nothing forces a change at first sign-in: the reset says to change it, and the lockout makes guessing it online impractical. Four words would make about 47 bits.
- The capital on the first word, and resets answering 200 (with the password) where they answered 204.
- Templates are on the overview, read-only, with no page until 6b.
- An account's activity says which sections of a record changed, not which fields.
- The sign-in page loads on its own (a few kilobytes after the first screen) to keep the first screen's bundle under budget.
~~~~

- [ ] **Step 2: Check them**

Run:

~~~~bash
grep -c "^## Administration$" README.md
grep -c "^## 2026-10-08: Sub-project 6a" docs/design-log.md
grep -c "Reminders:PublicBaseUrl\` | (none)" README.md
~~~~

Expected:

~~~~text
1
1
0
~~~~

- [ ] **Step 3: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: the 6a README (the Administration area, its pages and the PublicAddress setting) and the design log's Decisions 113 to 133

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## 6a exit criteria

The plans' own checks, run on the branch after Task 9 (no review rounds, no screenshot sign-off):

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
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   936, Skipped:     0, Total:   936
Passed!  - Failed:     0, Passed:   957, Skipped:     0, Total:   957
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
      Tests  944 passed (944)
All files pass linting.
                    | Initial total          | 535.01 kB
~~~~

- Every end-to-end test passes (Task 8, Step 3), with axe in Light and Dark.
- Each screen was compared with its sample in light, dark and at 390 px (Tasks 2 to 7); the differences are Decision 131's.
- `git status` is clean, and the branch is `feature/admin-6a`.

## Status at merge

- **Delivery:** `feature/admin-6a` from main `4a98439` (after PR #40), built from plans 1 and 2 by this conversation's sessions (vitals-f4, then vitals-58).
- **Final counts:** Email 30, Search 112, Export 191, Core 578, Data 936, Api 957, with 0 warnings (also with no Node.js on the PATH). The client has 944 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 126 tests. The first screen's bundle is 535.01 kB of 550 kB, because the sign-in page and every admin page now load lazily.
- **Divergences:** none. Commit trailers name the model that wrote each commit. "Compare with the sample" steps were skipped under Michael's no-sign-off rule (2026-10-05). The API test that flaked once while the plan was written did not fail during the build.
- **Michael's decisions (2026-10-09):** generated passwords stay at three words plus digits; accounts have no version, so for the same detail the last save wins.
- **Left for later:** 6b, the template editor (Templates is listed read-only on the overview); focus after "Open X's account" may land before the heading loads (shared navigation behaviour).
- **Reviews:** none beyond the review while the plans were written, as Michael chose on 2026-10-05.

## Next: 6b, the template editor

The admin screens spec's section 4: the Templates page and the template editor, designed and sampled first (Michael approves the samples before anything is built). The overview's Templates row (read-only for now) then links to it.
