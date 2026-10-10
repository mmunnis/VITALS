# VITALS 6, plan 3: the Admin Sign-in page, Users and Microsoft, the end-to-end tests and the documents. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The rest of sub-project 6, on plans 1 and 2. **The Sign-in page for Administrators** (`/admin/sign-in`, the approved sample `admin-sign-in.html`): the mode as three plates, each with a picture of the sign-in page it makes, and under them what saving a new mode does or why SSO only can't be saved yet (the lock-out guard, with "Sign out and sign in with Microsoft"); Microsoft Entra ID (tenant ID, a name for the tenant, client ID, a client secret never shown again with Replace, the redirect URI to copy); the allowed groups; Test the connection; the save bar; and beside them the status plate (the mode, the tenant, one cell per active account, the Administrators linked, the last Microsoft sign-in, the refusals of the last 7 days). Settings the configuration sets are read-only and say so. **The Administration overview** lists Sign-in under People (choice 9). **Users** (`users-linking.html`): a Microsoft column and filter and how each person last signed in; an account's page drops "Records with this email" and "Password" (choice 10) and gains a Microsoft sign-in panel (the two jacks and the cord, when it was linked, the last Microsoft sign-in, how the person signs in now, the link history, a notice when a different Microsoft account tried) with Unlink and its confirmation. **Playwright** signs in with Microsoft against a fake Microsoft on this computer (the run never contacts Microsoft), sees a refusal and another organization's, links the admin and turns on SSO only, and signs in with break-glass, with axe in light and dark. The README and the design log (Decisions 159 to 175).

**Architecture:**
- **The Admin Sign-in page (Task 1):** `admin/sign-in-page.{ts,html}` with `sign-in-modes.ts` (the plates), `sign-in-effect.ts` (when you save; the lock-out), `allowed-groups.ts`, `sign-in-test.ts`, `sign-in-status.ts` (the plate) and `microsoft-tag.ts`; `sign-in-words.ts` (the words); `sign-in-settings.service.ts`; the route, the door icon and the overview's row.
- **Users (Task 2):** `users-words.ts` (the link's words), `microsoft-panel.ts`, `microsoft-patch.ts` (the jacks and the cord), `unlink-dialog.ts`; `users-page.*`, `user-page.*`, `accounts.service.ts`, `activity-words.ts`.
- **Tests and documents (Tasks 3 and 4):** `e2e/fake-entra.mjs` (new), `e2e/start-vitals.mjs`, `e2e/sso.spec.ts` (new), `e2e/admin.spec.ts`; `README.md`, `docs/design-log.md`.

**Tech Stack:** Angular 22, Vitest, Playwright with axe, as before. No new package (the fake Microsoft uses Node's own `crypto` and `http`).

**Spec:** `docs/superpowers/specs/2026-10-09-vitals-sso-design.md`, sections 3.2, 3.3, 3.5 and 5. **Samples (approved by Michael on 2026-10-09):** `docs/design-samples/sso/admin-sign-in.html` and `users-linking.html`. **Plans 1 and 2:** `2026-10-09-sso-1-api.md` and `2026-10-09-sso-2-sign-in-page.md` (Decisions 159 to 171).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The Admin Sign-in page: mode, tenant ID, client ID, secret (encrypted, never returned, "changed"), redirect URI read-only from the public address, allowed groups (object IDs with optional names) (spec 3.2) | Task 1, Decision 172 |
| Test the connection; the lock-out refusal; set by configuration, read-only (spec 3.2) | Task 1 |
| The tenant ID beside a name the Administrator may type (choice 4) | Task 1 |
| The status plate's counts (choice 5) | Task 1 |
| Client secret expiry: the help suggests the VITALS record for Microsoft Entra ID (choice 8) | Task 1 |
| Sign-in under People on the overview (choice 9) | Task 1 |
| Users: "Linked to Microsoft" (with the email) or "Not linked"; Unlink, audited; the filter (spec 3.3) | Task 2, Decision 173 |
| Each account's link history; how each person last signed in (choice 5) | Task 2 |
| Unlinking doesn't sign the person out (choice 6) | Task 2 |
| The account page's plate drops "Records with this email" and "Password" (choice 10) | Task 2, Decision 173 |
| Client unit tests for the Sign-in admin page and the Users additions (spec 5) | Tasks 1 and 2 |
| Playwright: Microsoft sign-in against the fake provider, a refusal, break-glass in SSO only, axe in light and dark (spec 5) | Task 3 |
| Direction A, as the samples; the differences said | Tasks 1 and 2, Decision 174 |
| Done when the plans' own checks pass: no review rounds, no screenshot sign-off (Michael, 2026-10-05) | "6 exit criteria" |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plans 1 and 2 (159 to 171). Task 4 records 159 to 175 in `docs/design-log.md`.

172. **The Admin Sign-in page** (Task 1). One page (`/admin/sign-in`, Administrators, loaded when first opened, protected against leaving with unsaved changes) made of small components so each one's styles stay under 4 kB. The plates are radio buttons; Hybrid and SSO only wait for Microsoft Entra ID (the IDs and a secret: saved, pasted or configured). "When you save" is worked out from the accounts in the status (who keeps a password, who is linked, who links by email, who can't: no email); the lock-out notice shows when SSO only is chosen while no active Administrator is linked, names them, and offers "Sign out and sign in with Microsoft" (sign out, then straight to Microsoft, back to the page) while sign-in is Hybrid; saving is then refused on the page too. IDs and groups are checked when left, as the API checks them; the API's own refusals go to their fields and rows. The test uses the page's IDs and names the tenant with the page's name. A Tenant name field is added (choice 4). The page saves with the version read; a 409 offers the saved settings. The overview's Sign-in row says the mode, the accounts linked of the active ones, and the last Microsoft sign-in. *Why:* spec 3.2, choices 4, 5, 8 and 9, and the sample.
173. **Users and Microsoft** (Task 2). The Microsoft column, its filter (`?microsoft=notLinked` from the status plate's "See who isn’t linked"), the "Sign-in settings" button and the strip's "Sign-in: Hybrid, Microsoft or a password" and "7 of 11 active accounts linked to Microsoft" show while sign-in isn't Local, or once an account is linked: a Local install without Microsoft looks as it did. Each account's cell: Linked since a day; Can't link (no email to match); or Not linked (deactivated, unlinked when and by whom, or links at first sign-in). Last sign-in says how ("With Microsoft", "With a password") once known. The account page's Microsoft panel shows under the same rule, or when the account has a link or a history; its plate keeps Email, Status and Last sign-in ("Created" is on the plate's strip). Unlink asks first, then reads the account again and puts the focus on the panel. Recent activity says "Linked to Microsoft", "Unlinked from Microsoft" and "Signed in with a password", and links the Sign-in settings. *Why:* spec 3.3, choices 5, 6 and 10, and the sample.
174. **Where the screens differ from the approved samples** (Tasks 1 and 2, and plan 2). The sample's Riverton words come from the tenant name and the organization's name; "Ask a VITALS administrator to add your work email"; the status plate's Microsoft cell is the tenant name over "Tenant 4d1c7a2e…"; the Admin Sign-in page has a Tenant name field and no "See the sign-in page" link (an Administrator is signed in); "Use a different Microsoft account" isn't offered after another organization's refusal (the spec's list, choice 2); the test result for an unknown tenant, which the sample didn't draw, says "Microsoft doesn’t know this tenant ID". *Why:* saying only what VITALS knows, and the spec.
175. **Accepted for now, for Michael to confirm.** "Use a different Microsoft account" follows the spec's list, not the sample (another organization keeps "Sign in with Microsoft"). Test the connection asks for an app token with a placeholder secret, so each test is one failed app sign-in in Entra's sign-in logs. Two accounts that share an email (from before addresses were unique) can't link: refused as no account, and logged. A configured Hybrid or SSO only without Microsoft Entra ID keeps its mode, and "Sign in with Microsoft" says Microsoft isn't answering. Unlinking the last linked Administrator in SSO only isn't stopped (the Administrators keep their password). *Why:* each keeps to the spec and the samples' intent, but changes something Michael may care about.

## Conventions for every task

- Plans 1 and 2 come first, on the same branch (`feature/sso`). Plans 1 to 3 are one pull request; "Status at merge", at the end of this plan, is filled in when it merges.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH`, after `npm ci` in `client/`. Commit trailers name the model that wrote the commit (the plans show `Claude Opus 5.5`; put your own).
- The client's tests run in Node with jsdom (`npm test`): a spec that names something not yet written fails the whole run, so a task's "see them fail" step shows the first compile errors.
- `npm run build` must stay free of warnings: the first screen's bundle under 550 kB, each component's styles under 4 kB.
- The end-to-end tests need ports 5180 and 4200 free, or `VITALS_E2E_API_PORT` and `VITALS_E2E_WEB_PORT` set to free ones (README, "The Angular client"). The fake Microsoft takes a free port of its own.
- **Counts at the start** (after plans 1 and 2): Email 30, Search 112, Export 191, Core 595, Data 989, Api 1026 tests; the client 1048; Playwright 136.

## File map (created or changed in this plan)

```
client/src/app/api/types.ts                                                         the types (Task 1)
client/src/app/admin/sign-in-page.ts, sign-in-page.html, sign-in-modes.ts, sign-in-effect.ts,
  allowed-groups.ts, sign-in-test.ts, sign-in-status.ts, microsoft-tag.ts,
  sign-in-words.ts, sign-in-settings.service.ts (new)                               the Admin Sign-in page (Task 1)
client/src/app/admin/admin.routes.ts, admin-icon.ts, admin-overview-page.ts         the route, the door, the overview's row (Task 1)
client/src/app/admin/microsoft-panel.ts, microsoft-patch.ts, unlink-dialog.ts (new) an account's Microsoft sign-in (Task 2)
client/src/app/admin/users-page.ts, users-page.html, user-page.ts, user-page.html,
  users-words.ts, accounts.service.ts, activity-words.ts                            (Task 2)
client/src/app/admin/testing.ts, *.spec.ts                                          the tests (Tasks 1 and 2)
client/e2e/fake-entra.mjs, sso.spec.ts (new), start-vitals.mjs, admin.spec.ts       (Task 3)
README.md, docs/design-log.md                                                       (Task 4)
```

---

### Task 1: The Admin Sign-in page, and Sign-in on the overview

Decision 172. `/admin/sign-in` and its parts; the overview's Sign-in row under People, after Users.

**Files:**
- Create: `client/src/app/admin/sign-in-settings.service.ts`, `sign-in-words.ts`, `microsoft-tag.ts`, `sign-in-modes.ts`, `sign-in-effect.ts`, `allowed-groups.ts`, `sign-in-test.ts`, `sign-in-status.ts`, `sign-in-page.html`, `sign-in-page.ts` (all in `client/src/app/admin/`)
- Modify: `client/src/app/api/types.ts`, `client/src/app/admin/admin.routes.ts`, `client/src/app/admin/admin-icon.ts`, `client/src/app/admin/admin-overview-page.ts`
- Test: `client/src/app/admin/testing.ts`, `client/src/app/admin/sign-in-words.spec.ts` (new), `client/src/app/admin/sign-in-page.spec.ts` (new), `client/src/app/admin/admin-overview-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/admin/testing.ts`, replace:

~~~~ts
import type { AdminOverview, MeResponse, UserActivity, UserDetail, UserList, UserSummary } from '../api/types';

/** Saturday, October 3, 2026, at 14:32 where the tests run: the 6a samples' today. */
~~~~

with:

~~~~ts
import type { AdminOverview, MeResponse, SignInAccount, SignInSettings, UserActivity, UserDetail, UserList, UserSummary } from '../api/types';

/** Saturday, October 3, 2026, at 14:32 where the tests run: the 6a samples' today. */
~~~~

In `client/src/app/admin/testing.ts`, replace:

~~~~ts
    },
    signIn: { mode: 'local', active: 11, linked: 0, lastMicrosoftSignIn: null, lastChange: null },
    lookups: { lists: 4, values: 14, notOffered: 1, lastChange: { at: at(9, 28, 10, 14), byId: 'u-sam', byName: 'Sam Whitaker', what: 'System classes' } },
~~~~

with:

~~~~ts
    },
    signIn: {
      mode: 'hybrid',
      active: 11,
      linked: 7,
      lastMicrosoftSignIn: { at: at(10, 3, 8, 12), userId: 'u-marcus', displayName: 'Marcus Lee' },
      lastChange: { at: at(9, 14, 9, 0), byId: 'u-marcus', byName: 'Marcus Lee', what: 'Sign-in mode set to Hybrid' },
    },
    lookups: { lists: 4, values: 14, notOffered: 1, lastChange: { at: at(9, 28, 10, 14), byId: 'u-sam', byName: 'Sam Whitaker', what: 'System classes' } },
~~~~

In `client/src/app/admin/testing.ts`, replace:

~~~~ts
}

/** Some of Dana's changes, as the sample's Recent activity has them. */
~~~~

with:

~~~~ts
}

/** The active accounts of the SSO samples: 7 of 11 linked to Microsoft, Rob Tanaka with no email. */
export const SIGN_IN_ACCOUNTS: SignInAccount[] = (
  [
    ['u-ana', 'aokafor', 'Ana Okafor', 'Editor', true],
    ['u-dana', 'dwhitfield', 'Dana Whitfield', 'Editor', true],
    ['u-grace', 'gliu', 'Grace Liu', 'Reader', false],
    ['u-jordan', 'jcastillo', 'Jordan Castillo', 'Reader', false],
    ['u-lena', 'lbrooks', 'Lena Brooks', 'Editor', true],
    ['u-marcus', 'mlee', 'Marcus Lee', 'Administrator', true],
    ['u-nadia', 'nkerr', 'Nadia Kerr', 'Editor', true],
    ['u-priya', 'praman', 'Priya Raman', 'Reader', true],
    ['u-rob', 'rtanaka', 'Rob Tanaka', 'Editor', false],
    ['u-sam', 'swhitaker', 'Sam Whitaker', 'Administrator', true],
    ['u-tomas', 'treyes', 'Tomás Reyes', 'Reader', false],
  ] as const
).map(([id, userName, displayName, role, linked]) => ({ id, userName, displayName, role, linked, hasEmail: id !== 'u-rob' }));

/** The Sign-in page as the SSO sample has it: Hybrid, Riverton County's tenant and app, a secret, two groups. */
export function signInSettings(overrides: Partial<SignInSettings> = {}): SignInSettings {
  return {
    mode: 'hybrid',
    tenantId: '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94',
    tenantName: 'Riverton County',
    clientId: '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b',
    clientSecret: { set: true, changedAt: at(9, 30, 10, 0), changedById: 'u-marcus', changedByName: 'Marcus Lee' },
    allowedGroups: [
      { id: '3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0', name: 'IT staff (all)' },
      { id: 'e8b1d4a7-2c90-4f3e-b6a8-15d73e9c0f42', name: 'IT contractors' },
    ],
    redirectUri: 'https://vitals.riverton.example/signin-oidc',
    authority: 'login.microsoftonline.com',
    microsoftReady: true,
    configured: [],
    configurationProblems: [],
    version: 4,
    status: {
      accounts: SIGN_IN_ACCOUNTS,
      lastMicrosoftSignIn: { at: at(10, 3, 8, 12), userId: 'u-marcus', displayName: 'Marcus Lee' },
      refusedLast7Days: 2,
      refusals: [
        { reason: 'noAccount', count: 1 },
        { reason: 'notInGroup', count: 1 },
      ],
      lastPasswordSignIn: null,
    },
    ...overrides,
  };
}

/** Some of Dana's changes, as the sample's Recent activity has them. */
~~~~

Create `client/src/app/admin/sign-in-words.spec.ts`:

~~~~ts
import type { SignInTest } from '../api/types';
import { groupProblem, idProblem, modeEffect, momentWords, refusalWords, testWords } from './sign-in-words';
import { NOW, SIGN_IN_ACCOUNTS, at, signInSettings } from './testing';

function said(items: ReturnType<typeof modeEffect>): string[] {
  return items.map((i) => `${i.lead ?? ''}${i.text}${i.link ? ` [${i.link.label} → ${i.link.userName}]` : ''}`);
}

describe('the Sign-in page’s words', () => {
  it('says what SSO only does to everyone, and who can’t sign in at all', () => {
    expect(said(modeEffect('hybrid', 'sso', SIGN_IN_ACCOUNTS))).toEqual([
      'Passwords stop working for everyone except Administrators. Marcus Lee and Sam Whitaker keep theirs, behind a small “Sign in with a VITALS password” link, and every use is audited.',
      '7 of 11 active accounts are linked. The others link at their first Microsoft sign-in, matched by email: Grace Liu, Jordan Castillo and Tomás Reyes.',
      'Rob Tanaka has no email, so their Microsoft account can’t be matched to their VITALS account. They can’t sign in at all until their account has one. [Open Rob’s account → rtanaka]',
      'Nobody is signed out. People already signed in keep their session until it ends.',
    ]);
    expect(modeEffect('hybrid', 'sso', SIGN_IN_ACCOUNTS)[2]!.warn).toBe(true);
  });

  it('says what Hybrid and Local do', () => {
    expect(said(modeEffect('local', 'hybrid', SIGN_IN_ACCOUNTS))).toEqual([
      'A “Sign in with Microsoft” button appears above the password form. Passwords keep working.',
      'Each person’s first Microsoft sign-in links their account, matched by email. Accounts without an email (Rob Tanaka) can’t link until they have one.',
      'Nobody is signed out.',
    ]);
    expect(said(modeEffect('sso', 'hybrid', SIGN_IN_ACCOUNTS))).toContain('Everyone can use a VITALS password again, if they have one.');
    expect(said(modeEffect('hybrid', 'local', SIGN_IN_ACCOUNTS))).toEqual([
      'The Microsoft button goes away. Everyone signs in with a VITALS password, so people who only ever use Microsoft will need a password reset from you.',
      'Links to Microsoft are kept, so turning Microsoft sign-in back on needs no relinking.',
      'Nobody is signed out.',
    ]);
  });

  it('checks IDs and groups as the API does', () => {
    expect(idProblem('Riverton County', 'tenantId')).toBe('Use the ID as Entra shows it: 36 letters, numbers and dashes, like 4d1c7a2e-9b3f-…');
    expect(idProblem('5b7e2c91', 'clientId')).toBe('Use the ID as Entra shows it: 36 letters, numbers and dashes, like 5b7e2c91-0d4a-…');
    expect(idProblem(' 4D1C7A2E-9B3F-4E8A-A6D2-71F0C5B38E94 ', 'tenantId')).toBeNull();
    expect(idProblem('', 'tenantId')).toBeNull();
    expect(groupProblem('', [])).toBe('Enter the group’s Object ID, or remove the row.');
    expect(groupProblem('IT Operations on-call', [])).toBe('That looks like a name. Use the group’s Object ID from Entra: 36 letters, numbers and dashes.');
    expect(groupProblem('3f2a9c1e-7b44-4d0e-9a51', [])).toBe('An Object ID has 36 characters, like 3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0.');
    expect(groupProblem('3F2A9C1E-7B44-4D0E-9A51-8C6E2F17B3D0', ['3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0'])).toBe('This group is already in the list.');
    expect(groupProblem('3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0', [])).toBeNull();
  });

  it('counts refusals by reason, and says sign-in moments by day', () => {
    expect(refusalWords(signInSettings().status)).toEqual({ main: '2', small: 'No VITALS account: 1 · Not in an allowed group: 1. Each is logged with the Microsoft account it named.' });
    expect(refusalWords({ ...signInSettings().status, refusedLast7Days: 0, refusals: [] })).toEqual({ main: 'None', small: '' });
    expect(momentWords(at(10, 3, 8, 12), NOW)).toBe('Today, 08:12');
    expect(momentWords(at(10, 2, 16, 20), NOW)).toBe('Yesterday, 16:20');
    expect(momentWords(at(9, 29, 10, 4), NOW)).toBe('Sep 29, 10:04');
  });

  it('says how the connection test went', () => {
    const test: SignInTest = { outcome: 'connected', server: 'vitals-app-01', at: at(10, 3, 14, 32), authority: 'login.microsoftonline.com', tenantId: '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94', tenantName: 'Riverton County', address: 'https://login.microsoftonline.com/x', said: null };

    const ok = testWords(test, NOW);
    const notFound = testWords({ ...test, outcome: 'clientNotFound', said: 'AADSTS700016: Application with identifier …' }, NOW);
    const down = testWords({ ...test, outcome: 'unreachable', tenantName: null, said: 'GET https://login.microsoftonline.com/x · timed out' }, NOW);
    const noTenant = testWords({ ...test, outcome: 'tenantNotFound', said: 'AADSTS90002: Tenant not found.' }, NOW);

    expect([ok.ok, ok.title, ok.lead]).toEqual([true, 'Microsoft Entra ID answered for Riverton County', 'Checked at 14:32 from vitals-app-01. Each server signs people in on its own, so each needs to reach Microsoft.']);
    expect(ok.checks.map((c) => `${c.state}: ${c.label} · ${c.text}`)).toEqual([
      'ok: Tenant · Riverton County’s sign-in details loaded from login.microsoftonline.com.',
      'ok: Client ID · Microsoft knows this application.',
      'skip: Client secret · Checked the first time someone signs in with Microsoft. To check it now, sign in with Microsoft in a private window.',
    ]);
    expect([notFound.ok, notFound.title, notFound.said]).toEqual([false, 'Microsoft doesn’t know this client ID in Riverton County', 'AADSTS700016: Application with identifier …']);
    expect(notFound.checks.map((c) => `${c.state}: ${c.label} · ${c.text}`)).toEqual(['ok: Tenant · Riverton County', 'fail: Client ID · not found']);
    expect([down.title, down.lead]).toEqual([
      'Couldn’t reach Microsoft from vitals-app-01',
      'Nothing answered from login.microsoftonline.com within 30 seconds. Check that this server can reach it on port 443, through the firewall or the proxy. Every server running VITALS needs to.',
    ]);
    expect(noTenant.title).toBe('Microsoft doesn’t know this tenant ID');
  });
});
~~~~

Create `client/src/app/admin/sign-in-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { SignInSettings } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { SignInPage } from './sign-in-page';
import { MARCUS, NOW, SIGN_IN_ACCOUNTS, signInSettings } from './testing';

const URL = '/api/v1/settings/sign-in';
const TEST = '/api/v1/settings/sign-in/test';

describe('the Sign-in page', () => {
  let http: HttpTestingController;
  const signOut = vi.fn();
  const startMicrosoft = vi.fn();

  beforeEach(() => {
    supportDialogs();
    signOut.mockReset().mockResolvedValue(undefined);
    startMicrosoft.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user: signal(MARCUS), signOut, startMicrosoft } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(settings: SignInSettings = signInSettings()) {
    const fixture = TestBed.createComponent(SignInPage);
    http.expectOne(URL).flush(settings);
    await fixture.whenStable();
    const toast = vi.spyOn(TestBed.inject(ToastService), 'show');
    return { fixture, page: fixture.nativeElement as HTMLElement, toast };
  }

  function type(page: HTMLElement, selector: string, value: string, change = false): void {
    const input = page.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    if (change) {
      input.dispatchEvent(new Event('change'));
    }
  }

  function button(page: HTMLElement, name: string): HTMLButtonElement {
    return [...page.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === name)!;
  }

  function mode(page: HTMLElement, value: string): HTMLInputElement {
    return page.querySelector<HTMLInputElement>(`input[name="mode"][value="${value}"]`)!;
  }

  it('shows the mode in use, the Entra app with its secret only as set, the groups and how sign-in stands', async () => {
    const { page } = await open();

    expect(words(page.querySelector('h1'))).toBe('Sign-in');
    expect(mode(page, 'hybrid').checked).toBe(true);
    expect([...page.querySelectorAll('.mplate b')].map(words)).toEqual(['Local', 'Hybrid In use', 'SSO only']);
    expect(page.querySelector('.mplate__need')).toBeNull();
    expect(page.querySelector<HTMLInputElement>('#tenant')!.value).toBe('4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94');
    expect(page.querySelector<HTMLInputElement>('#tenant-name')!.value).toBe('Riverton County');
    expect(page.querySelector<HTMLInputElement>('#client')!.value).toBe('5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b');
    expect(page.querySelector('#secret-new')).toBeNull();
    expect(words(page.querySelector('.pwset'))).toBe('Secret set Added Sep 30, 2026 by you Replace');
    expect(page.querySelector<HTMLInputElement>('#redirect')!.value).toBe('https://vitals.riverton.example/signin-oidc');
    expect([...page.querySelectorAll<HTMLInputElement>('app-allowed-groups input')].map((i) => i.value)).toEqual(['3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0', 'IT staff (all)', 'e8b1d4a7-2c90-4f3e-b6a8-15d73e9c0f42', 'IT contractors']);
    expect(page.querySelector('app-sign-in-effect .whatnext')).toBeNull();
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');

    const status = page.querySelector('app-sign-in-status')!;
    expect(words(status.querySelector('.splate__head'))).toBe('Hybrid Sign-in mode Microsoft and passwords Anyone with a VITALS account can use either.');
    expect([...status.querySelectorAll('dl > div')].map(words)).toEqual([
      'Microsoft Riverton County Tenant 4d1c7a2e…',
      'Linked 7 of 11 active accounts E E R R E A E R E A R Linked Not yet Can’t link: no email Not linked yet: Grace Liu, Jordan Castillo, Rob Tanaka and Tomás Reyes. See who isn’t linked',
      'Admin\u00adistrators 2 of 2 linked Marcus Lee and Sam Whitaker',
      'Last Microsoft sign-in Today, 08:12 Marcus Lee',
      'Refused, 7 days 2 No VITALS account: 1 · Not in an allowed group: 1. Each is logged with the Microsoft account it named.',
    ]);
    expect(status.querySelectorAll('.lcells i.on')).toHaveLength(7);
    expect(status.querySelectorAll('.lcells i.no')).toHaveLength(1);
    expect(status.querySelector('dl a')!.getAttribute('href')).toBe('/admin/users?microsoft=notLinked');
  });

  it('says what saving SSO only does, and saves it with the version read and the secret kept', async () => {
    const { page, fixture, toast } = await open();

    mode(page, 'sso').click();
    await fixture.whenStable();

    expect(words(page.querySelector('.whatnext__k'))).toBe('When you save Hybrid to SSO only');
    expect([...page.querySelectorAll('.whatlist li')].map((li) => li.textContent!.replace(/\s+/g, ' ').trim())).toEqual([
      'Passwords stop working for everyone except Administrators. Marcus Lee and Sam Whitaker keep theirs, behind a small “Sign in with a VITALS password” link, and every use is audited.',
      '7 of 11 active accounts are linked. The others link at their first Microsoft sign-in, matched by email: Grace Liu, Jordan Castillo and Tomás Reyes.',
      'Rob Tanaka has no email, so their Microsoft account can’t be matched to their VITALS account. They can’t sign in at all until their account has one. Open Rob’s account',
      'Nobody is signed out. People already signed in keep their session until it ends.',
    ]);
    expect(page.querySelector('.whatlist a')!.getAttribute('href')).toBe('/admin/users/rtanaka');
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes Sign-in mode');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    const put = http.expectOne({ method: 'PUT', url: URL });
    expect(put.request.body).toEqual({
      mode: 'sso',
      tenantId: '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94',
      tenantName: 'Riverton County',
      clientId: '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b',
      clientSecret: null,
      allowedGroups: [
        { id: '3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0', name: 'IT staff (all)' },
        { id: 'e8b1d4a7-2c90-4f3e-b6a8-15d73e9c0f42', name: 'IT contractors' },
      ],
      expectedVersion: 4,
    });
    put.flush(signInSettings({ mode: 'sso', version: 5 }));
    await fixture.whenStable();

    expect(toast).toHaveBeenCalledWith('Saved. Sign-in is now SSO only, on every server, from the next sign-in.');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect([...page.querySelectorAll('.mplate b')].map(words)).toEqual(['Local', 'Hybrid', 'SSO only In use']);
  });

  it('refuses SSO only until an Administrator has signed in with Microsoft, and offers to do it', async () => {
    const unlinked = SIGN_IN_ACCOUNTS.map((a) => ({ ...a, linked: a.role === 'Administrator' ? false : a.linked }));
    const { page, fixture, toast } = await open(signInSettings({ status: { ...signInSettings().status, accounts: unlinked } }));

    mode(page, 'sso').click();
    await fixture.whenStable();

    const lock = page.querySelector('app-sign-in-effect .notice')!;
    expect(words(lock.querySelector('h2'))).toBe('SSO only can’t be turned on yet');
    expect(words(lock.querySelector('.notice__txt p'))).toBe(
      'Before passwords stop for everyone else, an Administrator has to show that Microsoft sign-in works by signing in with it. Neither Administrator has yet. Sign out, sign in with Microsoft, then come back and choose SSO only.',
    );
    expect([...lock.querySelectorAll('.whochip')].map(words)).toEqual(['ML Marcus Lee (you) Not linked', 'SW Sam Whitaker Not linked']);
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes Sign-in mode SSO only can’t be saved yet');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    expect(toast).toHaveBeenCalledWith('Not saved. SSO only needs an Administrator who has signed in with Microsoft.');
    http.expectNone({ method: 'PUT', url: URL });

    button(page, 'Sign out and sign in with Microsoft').click();
    await vi.waitFor(() => expect(startMicrosoft).toHaveBeenCalledWith('/admin/sign-in'));
    expect(signOut).toHaveBeenCalled();
  });

  it('replaces the secret only when a new one is pasted', async () => {
    const { page, fixture } = await open();

    button(page, 'Replace').click();
    await fixture.whenStable();
    expect(document.activeElement).toBe(page.querySelector('#secret-new'));
    expect(words(page.querySelector('#secret-hint'))).toBe('Entra shows a new secret’s Value once, beside its Secret ID. Paste the Value.');
    type(page, '#secret-new', 'abc8Q~new-secret');
    await fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes Client secret');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    const put = http.expectOne({ method: 'PUT', url: URL });
    expect(put.request.body.clientSecret).toBe('abc8Q~new-secret');
    put.flush(signInSettings({ version: 5 }));
    await fixture.whenStable();

    expect(page.querySelector('#secret-new')).toBeNull();
  });

  it('checks each group as it is left, and adds and removes groups', async () => {
    const { page, fixture, toast } = await open();

    button(page, 'Add a group').click();
    await fixture.whenStable();
    const added = page.querySelectorAll<HTMLInputElement>('app-allowed-groups input[data-g]')[2]!;
    expect(document.activeElement).toBe(added);
    type(page, 'app-allowed-groups input[data-g="2"]', 'IT Operations on-call', true);
    await fixture.whenStable();

    expect(words(page.querySelector('#g-err-2'))).toBe('That looks like a name. Use the group’s Object ID from Entra: 36 letters, numbers and dashes.');
    expect(page.querySelector('app-allowed-groups input[data-g="2"]')!.getAttribute('aria-invalid')).toBe('true');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    http.expectNone({ method: 'PUT', url: URL });

    page.querySelector<HTMLButtonElement>('app-allowed-groups button[aria-label="Remove IT staff (all)"]')!.click();
    await fixture.whenStable();
    expect(toast).toHaveBeenCalledWith('Removed IT staff (all). It leaves the list when you save.');
    expect(page.querySelectorAll('app-allowed-groups tbody tr')).toHaveLength(2);
  });

  it('tests the connection with the IDs on the page, saved or not', async () => {
    const { page, fixture } = await open();
    type(page, '#client', '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041c');
    await fixture.whenStable();

    button(page, 'Test the connection').click();
    const test = http.expectOne({ method: 'POST', url: TEST });
    expect(test.request.body).toEqual({ tenantId: '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94', clientId: '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041c' });
    test.flush({
      outcome: 'clientNotFound',
      server: 'vitals-app-01',
      at: NOW.toISOString(),
      authority: 'login.microsoftonline.com',
      tenantId: '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94',
      tenantName: 'Riverton County',
      address: 'https://login.microsoftonline.com/4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94/v2.0/.well-known/openid-configuration',
      said: 'AADSTS700016: Application with identifier was not found.',
    });
    await fixture.whenStable();

    expect(words(page.querySelector('.testres'))).toBe(
      'Microsoft doesn’t know this client ID in Riverton County The tenant is right: its sign-in details loaded. Check the client ID against “Application (client) ID” on the app registration’s Overview page, and that the app is in this tenant. Tenant · Riverton County Client ID · not found AADSTS700016: Application with identifier was not found.',
    );

    type(page, '#tenant', '');
    await fixture.whenStable();
    button(page, 'Test the connection').click();
    await fixture.whenStable();
    expect(words(page.querySelector('.testres'))).toBe('Fill in the tenant ID and client ID first The test asks Microsoft about both.');
  });

  it('puts the API’s refusals on their fields, and offers the saved settings after a conflict', async () => {
    const { page, fixture } = await open();
    type(page, '#tenant-name', 'Riverton');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    http.expectOne({ method: 'PUT', url: URL }).flush(
      { title: 'One or more validation errors occurred.', status: 400, errors: { clientSecret: ['The tenant or client ID changed, so paste the client secret again.'], 'allowedGroups[1].id': ['This group is already in the list.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();

    expect(words(page.querySelector('#secret-err'))).toBe('The tenant or client ID changed, so paste the client secret again.');
    expect(words(page.querySelector('#g-err-1'))).toBe('This group is already in the list.');
    expect(document.activeElement).toBe(page.querySelector('#sn-unsaved'));

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    http.expectOne({ method: 'PUT', url: URL }).flush({ title: 'Someone else changed the sign-in settings. Reload them and try again.', status: 409, currentVersion: 5 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    button(page, 'Load the saved settings').click();
    http.expectOne(URL).flush(signInSettings({ version: 5 }));
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#tenant-name')!.value).toBe('Riverton County');
  });

  it('waits for Microsoft Entra ID before Hybrid or SSO only can be chosen', async () => {
    const { page } = await open(
      signInSettings({ mode: 'local', tenantId: null, tenantName: null, clientId: null, clientSecret: { set: false, changedAt: null, changedById: null, changedByName: null }, allowedGroups: [], microsoftReady: false }),
    );

    expect(mode(page, 'hybrid').disabled).toBe(true);
    expect(mode(page, 'sso').disabled).toBe(true);
    expect([...page.querySelectorAll('.mplate__need')].map(words)).toEqual(['Fill in Microsoft Entra ID (02) first.', 'Fill in Microsoft Entra ID (02) first.']);
    expect(page.querySelector('#secret-new')).not.toBeNull();
    expect(words(page.querySelector('app-allowed-groups .gempty'))).toBe('No groups. Anyone with an active VITALS account can sign in with Microsoft. Add a group');
    const status = page.querySelector('app-sign-in-status')!;
    expect(words(status.querySelector('.splate__txt'))).toBe('Passwords only Microsoft sign-in isn’t set up. Fill in Microsoft Entra ID, test it, then choose Hybrid.');
    expect([...status.querySelectorAll('dl > div')].map(words)).toEqual(['Microsoft Not set up', 'Accounts 11 active They link to Microsoft one by one, at each person’s first Microsoft sign-in.']);
  });

  it('shows what the configuration sets as read-only, and saves nothing when it sets everything', async () => {
    const { page } = await open(signInSettings({ configured: ['mode', 'tenantId', 'tenantName', 'clientId', 'clientSecret', 'allowedGroups'] }));

    expect(words(page.querySelector('#sn-config'))).toBe('Sign-in comes from the server’s configuration');
    expect(mode(page, 'local').disabled).toBe(true);
    expect(page.querySelector<HTMLInputElement>('#tenant')!.readOnly).toBe(true);
    expect([...page.querySelectorAll('.cfgkey')].map(words)).toEqual(['Auth:Mode', 'Auth:Entra:TenantId', 'Auth:Entra:ClientId', 'Auth:Entra:ClientSecret', 'Auth:Entra:AllowedGroups']);
    expect(words(page.querySelector('.pwset'))).toBe('Secret set In the server’s configuration');
    expect(page.querySelector('.savebar')).toBeNull();
    expect(page.querySelector('app-allowed-groups button')).toBeNull();
    expect(button(page, 'Test the connection')).toBeDefined();
  });
});
~~~~

In `client/src/app/admin/admin-overview-page.spec.ts`, replace:

~~~~ts
  }

  it('is a directory of the seven admin pages in four groups, with what each holds and its last change', async () => {
    const { page } = await render((h) => h.expectOne({ method: 'GET', url: '/api/v1/admin/overview' }).flush(overview()));

    expect(words(page.querySelector('.eyebrow'))).toBe('Riverton County IT Administrators only');
    expect(words(page.querySelector('h1'))).toBe('Administration');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Administration 2 Administrators: Marcus Lee and Sam Whitaker 7 pages');
    expect([...page.querySelectorAll('.dir__grp h2')].map((h) => words(h))).toEqual(['People', 'Records', 'Organization', 'Reminders']);
    expect([...page.querySelectorAll('.dir__title')].map((t) => words(t))).toEqual(['Users', 'Lookups', 'Templates', 'Settings', 'Export theme', 'Reminder settings', 'Reminders log']);
    expect([...page.querySelectorAll('.dir__title a')].map((a) => a.getAttribute('href'))).toEqual(['/admin/users', '/admin/lookups', '/admin/templates', '/admin/settings', '/admin/export-theme', '/admin/reminders', '/admin/reminders/log']);

    const users = row(page, 'Users');
~~~~

with:

~~~~ts
  }

  it('is a directory of the eight admin pages in four groups, with what each holds and its last change', async () => {
    const { page } = await render((h) => h.expectOne({ method: 'GET', url: '/api/v1/admin/overview' }).flush(overview()));

    expect(words(page.querySelector('.eyebrow'))).toBe('Riverton County IT Administrators only');
    expect(words(page.querySelector('h1'))).toBe('Administration');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Administration 2 Administrators: Marcus Lee and Sam Whitaker 8 pages');
    expect([...page.querySelectorAll('.dir__grp h2')].map((h) => words(h))).toEqual(['People', 'Records', 'Organization', 'Reminders']);
    expect([...page.querySelectorAll('.dir__title')].map((t) => words(t))).toEqual(['Users', 'Sign-in', 'Lookups', 'Templates', 'Settings', 'Export theme', 'Reminder settings', 'Reminders log']);
    expect([...page.querySelectorAll('.dir__title a')].map((a) => a.getAttribute('href'))).toEqual(['/admin/users', '/admin/sign-in', '/admin/lookups', '/admin/templates', '/admin/settings', '/admin/export-theme', '/admin/reminders', '/admin/reminders/log']);

    const users = row(page, 'Users');
~~~~

In `client/src/app/admin/admin-overview-page.spec.ts`, replace:

~~~~ts
    expect(users.querySelector('.dtag--owarn')).not.toBeNull();
    expect(words(row(page, 'Lookups').querySelector('.dir__changed'))).toBe('Last change Sep 28 by Sam Whitaker: System classes');
~~~~

with:

~~~~ts
    expect(users.querySelector('.dtag--owarn')).not.toBeNull();
    const signIn = row(page, 'Sign-in');
    expect(words(signIn.querySelector('.dir__changed'))).toBe('Last change Sep 14 by you: Sign-in mode set to Hybrid');
    expect([...signIn.querySelectorAll('.dtag')].map((t) => words(t))).toEqual(['Mode Hybrid', 'Linked to Microsoft 7 of 11', 'Last Microsoft sign-in Today 08:12']);
    expect(signIn.querySelector('.dtag--on')).not.toBeNull();
    expect(words(row(page, 'Lookups').querySelector('.dir__changed'))).toBe('Last change Sep 28 by Sam Whitaker: System classes');
~~~~


- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include 'src/app/admin/sign-in-*.spec.ts' 2>&1 | grep -oE "TS[0-9]+: [^[]+" | sort -u | head -3)
~~~~

Expected:

~~~~text
TS2305: Module '"../api/types"' has no exported member 'SignInAccount'. 
TS2305: Module '"../api/types"' has no exported member 'SignInSettings'. 
TS2305: Module '"../api/types"' has no exported member 'SignInTest'.
~~~~

- [ ] **Step 3: The page and its parts**

In `client/src/app/api/types.ts`, replace:

~~~~ts
export type OverviewChange = Schemas['OverviewChangeResponse'];

/** Templates (6b): the register, the records made with a template, drafts, the publish review. */
~~~~

with:

~~~~ts
export type OverviewChange = Schemas['OverviewChangeResponse'];

/** Sign-in (sub-project 6): the Sign-in page's settings, the connection test, how sign-in stands, and the Microsoft link. */
export type SignInSettings = Schemas['SignInSettingsResponse'];
export type SignInSettingsRequest = Schemas['SignInSettingsRequest'];
export type SignInTestRequest = Schemas['SignInTestRequest'];
export type SignInTest = Schemas['SignInTestResponse'];
export type SignInStatus = Schemas['SignInStatusResponse'];
export type SignInAccount = Schemas['SignInAccountResponse'];
export type AllowedGroup = Schemas['AllowedGroupResponse'];
export type MicrosoftRefusal = Schemas['MicrosoftRefusal'];
export type MicrosoftLink = Schemas['UserMicrosoftLink'];
export type MicrosoftLinkEvent = Schemas['MicrosoftLinkEventResponse'];

/** Templates (6b): the register, the records made with a template, drafts, the publish review. */
~~~~

Create `client/src/app/admin/sign-in-settings.service.ts`:

~~~~ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type SignInSettings, type SignInSettingsRequest, type SignInTest, type SignInTestRequest, apiBase } from '../api/types';

/**
 * The Sign-in page's API (sub-project 6, for Administrators): the settings with how sign-in stands (`GET settings/sign-in`),
 * saving them with the version read (`PUT`), and testing the connection to Microsoft (`POST settings/sign-in/test`).
 */
@Injectable({ providedIn: 'root' })
export class SignInSettingsService {
  private readonly http = inject(HttpClient);

  get(): Promise<SignInSettings> {
    return firstValueFrom(this.http.get<SignInSettings>(`${apiBase}/settings/sign-in`));
  }

  save(request: SignInSettingsRequest): Promise<SignInSettings> {
    return firstValueFrom(this.http.put<SignInSettings>(`${apiBase}/settings/sign-in`, request));
  }

  test(request: SignInTestRequest): Promise<SignInTest> {
    return firstValueFrom(this.http.post<SignInTest>(`${apiBase}/settings/sign-in/test`, request));
  }
}
~~~~

Create `client/src/app/admin/sign-in-words.ts`:

~~~~ts
import type { AuthMode, MicrosoftRefusal, SignInAccount, SignInSettings, SignInTest } from '../api/types';
import type { IconName } from '../shared/icon';
import { count, dayWords, listed, timeOf } from './admin-words';
import { firstName } from './users-words';

/** The modes as the Sign-in page and the overview name them. */
export const MODE_NAMES: Readonly<Record<AuthMode, string>> = { local: 'Local', hybrid: 'Hybrid', sso: 'SSO only' };

/** An Entra ID as Entra shows it: 36 letters, numbers and dashes. */
const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function isEntraId(value: string): boolean {
  return GUID.test(value.trim());
}

/** What the page says about a tenant or client ID that isn't one (the API says the same). */
export function idProblem(value: string, field: 'tenantId' | 'clientId'): string | null {
  const text = value.trim();
  return text && !isEntraId(text) ? `Use the ID as Entra shows it: 36 letters, numbers and dashes, like ${field === 'clientId' ? '5b7e2c91-0d4a-…' : '4d1c7a2e-9b3f-…'}` : null;
}

/** What is wrong with an allowed group's object ID, as the API says it: missing, a name, not an ID, or listed twice. */
export function groupProblem(id: string, others: readonly string[]): string | null {
  const text = id.trim();
  if (!text) {
    return 'Enter the group’s Object ID, or remove the row.';
  }

  if (!isEntraId(text)) {
    return text.includes(' ') || !text.includes('-') ? 'That looks like a name. Use the group’s Object ID from Entra: 36 letters, numbers and dashes.' : 'An Object ID has 36 characters, like 3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0.';
  }

  return others.some((other) => other.trim().toLowerCase() === text.toLowerCase()) ? 'This group is already in the list.' : null;
}

/** Why Microsoft sign-ins were refused, in a few words. */
export const REFUSAL_NAMES: Readonly<Record<MicrosoftRefusal, string>> = {
  noAccount: 'No VITALS account',
  deactivated: 'Deactivated',
  linkedElsewhere: 'Linked to another Microsoft account',
  notInGroup: 'Not in an allowed group',
  tooManyGroups: 'Too many groups',
  otherTenant: 'Another organization',
};

/** One line of "When you save": its icon, an optional bold lead, the rest, and a link to an account. */
export interface EffectItem {
  readonly icon: IconName | 'microsoft';
  readonly lead?: string;
  readonly text: string;
  readonly warn?: boolean;
  readonly link?: { readonly label: string; readonly userName: string };
}

/** The active Administrators, from the status. */
export function administrators(accounts: readonly SignInAccount[]): SignInAccount[] {
  return accounts.filter((a) => a.role === 'Administrator');
}

/**
 * What saving a new mode does (the admin sample's "When you save"), from the accounts as they stand: who keeps a password,
 * who is linked and who links at their first Microsoft sign-in, who can't (no email), and that nobody is signed out.
 */
export function modeEffect(saved: AuthMode, chosen: AuthMode, accounts: readonly SignInAccount[]): readonly EffectItem[] {
  const linked = accounts.filter((a) => a.linked);
  const notYet = accounts.filter((a) => !a.linked && a.hasEmail).map((a) => a.displayName);
  const noEmail = accounts.filter((a) => !a.linked && !a.hasEmail);
  const admins = administrators(accounts).map((a) => a.displayName);
  if (chosen === 'sso') {
    const items: EffectItem[] = [
      {
        icon: 'key',
        lead: 'Passwords stop working for everyone except Administrators.',
        text: admins.length === 0 ? '' : ` ${listed(admins)} ${admins.length === 1 ? 'keeps theirs' : 'keep theirs'}, behind a small “Sign in with a VITALS password” link, and every use is audited.`,
      },
      {
        icon: 'link',
        text: `${linked.length} of ${count(accounts.length, 'active account')} ${linked.length === 1 ? 'is' : 'are'} linked.${notYet.length > 0 ? ` The others link at their first Microsoft sign-in, matched by email: ${listed(notYet)}.` : ''}`,
      },
    ];
    if (noEmail.length === 1) {
      const person = noEmail[0]!;
      items.push({
        icon: 'alert',
        warn: true,
        lead: `${person.displayName} has no email`,
        text: `, so their Microsoft account can’t be matched to their VITALS account. They can’t sign in at all until their account has one.`,
        link: { label: `Open ${firstName(person.displayName)}’s account`, userName: person.userName },
      });
    } else if (noEmail.length > 1) {
      items.push({ icon: 'alert', warn: true, lead: `${count(noEmail.length, 'account')} have no email`, text: `, so they can’t be matched to Microsoft accounts. They can’t sign in at all until each has one: ${listed(noEmail.map((a) => a.displayName))}.` });
    }

    items.push({ icon: 'clock', text: 'Nobody is signed out. People already signed in keep their session until it ends.' });
    return items;
  }

  if (chosen === 'hybrid') {
    return [
      { icon: 'microsoft', text: 'A “Sign in with Microsoft” button appears above the password form. Passwords keep working.' },
      {
        icon: 'link',
        text: `Each person’s first Microsoft sign-in links their account, matched by email.${noEmail.length > 0 ? ` Accounts without an email (${listed(noEmail.map((a) => a.displayName))}) can’t link until they have one.` : ''}`,
      },
      ...(saved === 'sso' ? [{ icon: 'key' as const, text: 'Everyone can use a VITALS password again, if they have one.' }] : []),
      { icon: 'clock', text: 'Nobody is signed out.' },
    ];
  }

  return [
    { icon: 'key', lead: 'The Microsoft button goes away.', text: ' Everyone signs in with a VITALS password, so people who only ever use Microsoft will need a password reset from you.' },
    { icon: 'link', text: 'Links to Microsoft are kept, so turning Microsoft sign-in back on needs no relinking.' },
    { icon: 'clock', text: 'Nobody is signed out.' },
  ];
}

/** The status plate's "Refused, 7 days": "2" over "No VITALS account: 1 · Not in an allowed group: 1. Each is …". */
export function refusalWords(status: SignInSettings['status']): { readonly main: string; readonly small: string } {
  if (status.refusedLast7Days === 0) {
    return { main: 'None', small: '' };
  }

  const reasons = status.refusals.map((r) => `${REFUSAL_NAMES[r.reason]}: ${r.count}`).join(' · ');
  return { main: String(status.refusedLast7Days), small: `${reasons}. Each is logged with the Microsoft account it named.` };
}

/** A sign-in moment on the plate: "Today, 08:12", "Yesterday, 16:20", "Sep 29, 10:04". */
export function momentWords(at: string, now: Date): string {
  const moment = new Date(at);
  const day = dayWords(moment, now);
  return `${day[0]!.toUpperCase()}${day.slice(1)}, ${timeOf(moment)}`;
}

/** The connection test's result, in the sample's words: a headline, a sentence, and the checks it made. */
export interface TestWords {
  readonly ok: boolean;
  readonly title: string;
  readonly lead: string;
  readonly checks: readonly { readonly label: string; readonly text: string; readonly state: 'ok' | 'fail' | 'skip' }[];
  readonly said: string | null;
}

export function testWords(test: SignInTest, now: Date): TestWords {
  const tenant = test.tenantName ?? test.tenantId;
  switch (test.outcome) {
    case 'connected':
      return {
        ok: true,
        title: `Microsoft Entra ID answered for ${tenant}`,
        lead: `Checked at ${timeOf(now)} from ${test.server}. Each server signs people in on its own, so each needs to reach Microsoft.`,
        checks: [
          { label: 'Tenant', text: `${test.tenantName ? `${test.tenantName}’s` : 'The tenant’s'} sign-in details loaded from ${test.authority}.`, state: 'ok' },
          { label: 'Client ID', text: 'Microsoft knows this application.', state: 'ok' },
          { label: 'Client secret', text: 'Checked the first time someone signs in with Microsoft. To check it now, sign in with Microsoft in a private window.', state: 'skip' },
        ],
        said: null,
      };
    case 'clientNotFound':
      return {
        ok: false,
        title: `Microsoft doesn’t know this client ID in ${tenant}`,
        lead: 'The tenant is right: its sign-in details loaded. Check the client ID against “Application (client) ID” on the app registration’s Overview page, and that the app is in this tenant.',
        checks: [
          { label: 'Tenant', text: tenant, state: 'ok' },
          { label: 'Client ID', text: 'not found', state: 'fail' },
        ],
        said: test.said,
      };
    case 'tenantNotFound':
      return {
        ok: false,
        title: 'Microsoft doesn’t know this tenant ID',
        lead: 'Check the tenant ID against “Directory (tenant) ID” on the app registration’s Overview page.',
        checks: [],
        said: test.said,
      };
    default:
      return {
        ok: false,
        title: `Couldn’t reach Microsoft from ${test.server}`,
        lead: `Nothing answered from ${test.authority} within 30 seconds. Check that this server can reach it on port 443, through the firewall or the proxy. Every server running VITALS needs to.`,
        checks: [],
        said: test.said,
      };
  }
}
~~~~

Create `client/src/app/admin/microsoft-tag.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { MicrosoftMark } from '../shared/microsoft-mark';

/**
 * The Microsoft tag (the SSO samples): a dark key with Microsoft's mark and a word. `on` is linked; `off` is the same
 * shape as an empty dashed slot (not linked yet); `no` is amber (can't link: no email to match).
 */
@Component({
  selector: 'app-ms-tag',
  imports: [MicrosoftMark],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="mstag" [class.mstag--off]="kind() === 'off'" [class.mstag--no]="kind() === 'no'"><span class="mstag__k"><app-microsoft-mark size="xs" /></span><span class="mstag__v">{{ label() }}</span></span>`,
  styles: `
    :host { display: inline-flex; vertical-align: middle; }
    .mstag { display: inline-flex; align-items: stretch; white-space: nowrap; border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); overflow: hidden; background: var(--c-raised); }
    .mstag__k { display: grid; place-items: center; padding: 0 var(--s-1); background: var(--c-block); color: var(--c-on-block); }
    .mstag__v { padding: var(--s-0) var(--s-2); font: 700 var(--fs-2xs)/1.6 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink); }
    .mstag--off { border-style: dashed; border-color: var(--c-steel); background: transparent; }
    .mstag--off .mstag__k { background: transparent; color: var(--c-steel); border-right: var(--line) dashed var(--c-steel); }
    .mstag--off .mstag__v { color: var(--c-steel); }
    .mstag--no { border-style: dashed; border-color: var(--c-amber-line); background: var(--c-amber-soft); }
    .mstag--no .mstag__k { background: transparent; color: var(--c-ink); border-right: var(--line) dashed var(--c-amber-line); }
    @media (forced-colors: active) { .mstag__k { border-right: var(--line) solid; } }
  `,
})
export class MicrosoftTag {
  readonly kind = input<'on' | 'off' | 'no'>('on');
  readonly label = input.required<string>();
}
~~~~

Create `client/src/app/admin/sign-in-modes.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import type { AuthMode } from '../api/types';
import { MicrosoftMark } from '../shared/microsoft-mark';
import { MODE_NAMES } from './sign-in-words';

const MODES: readonly { readonly mode: AuthMode; readonly help: string }[] = [
  { mode: 'local', help: 'VITALS user names and passwords only, as today. Nothing depends on Microsoft.' },
  { mode: 'hybrid', help: 'Sign in with Microsoft, or with a VITALS password. Use it to try Microsoft sign-in while passwords still work.' },
  { mode: 'sso', help: 'Everyone signs in with Microsoft. Administrators keep a VITALS password, behind a small link, for when Microsoft isn’t working.' },
];

/**
 * The three modes as plates (the admin sample's 01), each with a small picture of the sign-in page as that mode draws it:
 * the Legend plate reduced to its bars. The mode in use says so; Hybrid and SSO only wait for Microsoft Entra ID (02).
 * Radio buttons: the arrow keys move between them.
 */
@Component({
  selector: 'app-sign-in-modes',
  imports: [MicrosoftMark],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="mpick">
      @for (option of modes; track option.mode) {
        <label class="mplate">
          <input type="radio" name="mode" [value]="option.mode" [checked]="mode() === option.mode" [disabled]="locked() || (option.mode !== 'local' && !ready())" (change)="modeChange.emit(option.mode)" />
          <span class="mscene" aria-hidden="true">
            <span class="mscene__legend">@for (letter of letters; track $index) {<span>{{ letter }}</span>}</span>
            <span class="mscene__side">
              <span class="mscene__t">Sign in</span>
              @switch (option.mode) {
                @case ('local') { <span class="mb"></span><span class="mb"></span><span class="mb mb--go"></span> }
                @case ('hybrid') { <span class="mb mb--ms"><app-microsoft-mark size="xs" /></span><span class="mb mb--or"></span><span class="mb"></span><span class="mb"></span><span class="mb mb--go"></span> }
                @case ('sso') { <span class="mb mb--msgo"><app-microsoft-mark size="xs" /></span><span class="mb mb--link"></span> }
              }
            </span>
          </span>
          <span class="mplate__txt">
            <b>{{ names[option.mode] }}@if (saved() === option.mode) {<span class="mplate__now">In use</span>}</b>
            <small>{{ option.help }}</small>
            @if (!locked() && option.mode !== 'local' && !ready()) {
              <span class="mplate__need">Fill in Microsoft Entra ID (02) first.</span>
            }
          </span>
        </label>
      }
    </div>
  `,
  styles: `
    :host { --mscene-h: 104px; --mscene-legend: 20px; --mscene-bar: 8px; display: block; }
    .mpick { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--s-2); }
    .mplate { position: relative; display: flex; flex-direction: column; gap: var(--s-2); padding: var(--s-2) var(--s-2) var(--s-3); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer; min-width: 0; }
    .mplate input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
    .mplate__txt { display: flex; flex-direction: column; gap: var(--s-0); padding: 0 var(--s-1); }
    .mplate b { display: flex; align-items: center; gap: var(--s-2); font-size: var(--fs-md); font-weight: 600; }
    .mplate b::after { content: ''; margin-left: auto; width: var(--lamp); height: var(--lamp); flex: none; border: var(--line) solid var(--c-steel); border-radius: var(--r-1); }
    .mplate small { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.4; }
    .mplate:hover { border-color: var(--c-ink); }
    .mplate:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); background: var(--c-link-soft); }
    .mplate:has(input:checked) b::after { background: var(--c-amber); border-color: var(--c-amber-line); }
    .mplate:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
    .mplate:has(input:disabled) { cursor: default; border-style: dashed; }
    .mplate:has(input:disabled):not(:has(input:checked)) .mscene { opacity: 0.55; }
    .mplate__now { display: inline-flex; padding: 0 var(--s-1); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); background: var(--c-panel); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-ink); }
    .mplate__need { font-size: var(--fs-xs); color: var(--c-ink); font-weight: 600; }
    .mscene { display: grid; grid-template-columns: var(--mscene-legend) minmax(0, 1fr); height: var(--mscene-h); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); overflow: hidden; background: var(--c-panel); }
    .mscene__legend { display: grid; grid-template-rows: repeat(6, minmax(0, 1fr)); background: var(--c-rail); color: var(--c-rail-ink-strong); border-right: var(--line-2) solid var(--c-amber); }
    .mscene__legend span { display: grid; place-items: center; font: 700 var(--fs-3xs)/1 var(--f-label); border-bottom: var(--line) solid var(--c-rail-line); }
    .mscene__legend span:last-child { border-bottom: 0; }
    .mscene__side { display: flex; flex-direction: column; justify-content: center; gap: var(--s-1); padding: var(--s-2) var(--s-3); min-width: 0; }
    .mscene__t { font: 700 var(--fs-md)/1 var(--f-label); color: var(--c-ink); margin-bottom: var(--s-0); }
    .mb { display: flex; align-items: center; justify-content: center; height: var(--mscene-bar); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); }
    .mb--go { background: var(--c-link); border-color: var(--c-link); }
    .mb--ms { height: calc(var(--mscene-bar) + var(--s-1)); color: var(--c-ink); }
    .mb--msgo { height: calc(var(--mscene-bar) * 2); background: var(--c-link); border-color: var(--c-link); color: var(--c-on-link); }
    .mb--or { height: var(--line); border: 0; background: var(--c-hairline-strong); margin: var(--s-0) var(--s-3); }
    .mb--link { align-self: center; width: 46%; height: var(--line); border: 0; background: var(--c-steel); margin-top: var(--s-1); }
    @media (max-width: 900px) {
      .mpick { grid-template-columns: minmax(0, 1fr); }
      .mplate { display: grid; grid-template-columns: minmax(0, 11rem) minmax(0, 1fr); align-items: center; gap: var(--s-3); }
    }
    @media (max-width: 520px) { .mplate { grid-template-columns: minmax(0, 7.5rem) minmax(0, 1fr); align-items: start; padding: var(--s-2); } }
    @media (forced-colors: active) {
      .mplate:has(input:checked) { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
      .mscene__legend, .mb--go, .mb--msgo { forced-color-adjust: none; }
    }
  `,
})
export class SignInModes {
  /** The mode chosen on the page. */
  readonly mode = input.required<AuthMode>();
  /** The mode in use (saved). */
  readonly saved = input.required<AuthMode>();
  /** Set by configuration: read-only. */
  readonly locked = input(false);
  /** Microsoft Entra ID has what Microsoft sign-in needs. */
  readonly ready = input(false);

  readonly modeChange = output<AuthMode>();

  protected readonly modes = MODES;
  protected readonly names = MODE_NAMES;
  protected readonly letters = ['V', 'I', 'T', 'A', 'L', 'S'];
}
~~~~

Create `client/src/app/admin/sign-in-effect.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { AuthMode, SignInAccount } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Icon } from '../shared/icon';
import { MicrosoftMark } from '../shared/microsoft-mark';
import { initials } from './admin-words';
import { MicrosoftTag } from './microsoft-tag';
import { MODE_NAMES, administrators, modeEffect } from './sign-in-words';

/**
 * Under the mode plates, once another mode is chosen (the admin sample): what saving it does, or, for SSO only while no
 * Administrator has signed in with Microsoft, why it can't be saved yet (the lock-out guard), with each Administrator
 * and "Sign out and sign in with Microsoft" (offered while Microsoft sign-in is on).
 */
@Component({
  selector: 'app-sign-in-effect',
  imports: [Icon, MicrosoftMark, MicrosoftTag, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (lockedOut()) {
      <section class="notice notice--err notice--stack" aria-labelledby="lock-t">
        <div class="notice__k"><span class="notice__big">0</span><span class="notice__small">Administrators<br />linked</span></div>
        <div class="notice__txt">
          <h2 id="lock-t" tabindex="-1">SSO only can’t be turned on yet</h2>
          <p>
            Before passwords stop for everyone else, an Administrator has to show that Microsoft sign-in works by signing in with it.
            {{ admins().length === 2 ? 'Neither Administrator has yet.' : 'No Administrator has yet.' }}
            @if (saved() === 'hybrid') {
              Sign out, sign in with Microsoft, then come back and choose SSO only.
            } @else {
              Save Hybrid first: Microsoft sign-in has to be on to sign in with it. Then sign out, sign in with Microsoft, and come back.
            }
          </p>
          <div class="whochips">
            @for (admin of admins(); track admin.id) {
              <span class="whochip">
                <span class="avatar" aria-hidden="true">{{ initials(admin.displayName) }}</span>
                <span><b>{{ admin.displayName }}{{ admin.id === me() ? ' (you)' : '' }}</b><app-ms-tag kind="off" label="Not linked" /></span>
              </span>
            }
          </div>
        </div>
        @if (saved() === 'hybrid') {
          <div class="notice__act"><button class="btn btn--sm" type="button" (click)="signInWithMicrosoft.emit()"><app-microsoft-mark size="xs" />Sign out and sign in with Microsoft</button></div>
        }
      </section>
    } @else if (saved() !== mode()) {
      <div class="whatnext">
        <p class="whatnext__k"><span class="label">When you save</span><span class="help">{{ names[saved()] }} to {{ names[mode()] }}</span></p>
        <ul class="whatlist">
          @for (item of items(); track $index) {
            <li [class.is-warn]="item.warn">
              @if (item.icon === 'microsoft') { <app-microsoft-mark /> } @else { <app-icon [name]="item.icon" /> }
              <span>@if (item.lead) {<b>{{ item.lead }}</b>}{{ item.text }}@if (item.link; as link) {{{ ' ' }}<a class="lnk" [routerLink]="['/admin/users', link.userName]">{{ link.label }}</a>}</span>
            </li>
          }
        </ul>
      </div>
    }
  `,
  styles: `
    :host { display: block; }
    :host:empty { display: none; }
    .whatnext { display: flex; flex-direction: column; gap: var(--s-2); }
    .whatnext__k { display: flex; align-items: center; gap: var(--s-2); }
    .whatlist { display: flex; flex-direction: column; border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); }
    .whatlist li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-3); align-items: start; padding: var(--s-2) var(--s-3); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    .whatlist li:last-child { border-bottom: 0; }
    .whatlist li > :first-child { color: var(--c-steel); }
    .whatlist li.is-warn { background: var(--c-amber-soft); }
    .whatlist li.is-warn > :first-child { color: var(--c-ink); }
    .whatlist b { font-weight: 600; }
    .lnk { white-space: nowrap; }
    .notice--stack { grid-template-columns: auto minmax(0, 1fr); }
    .notice--stack .notice__act { grid-column: 1 / -1; justify-content: flex-start; border-top: var(--line) solid var(--c-hairline); }
    .notice--stack .notice__k { min-width: var(--spine-w); padding: var(--s-3); }
    .whochips { display: flex; flex-wrap: wrap; gap: var(--s-2); margin-top: var(--s-2); }
    .whochip { display: inline-flex; align-items: center; gap: var(--s-2); padding: var(--s-1) var(--s-2) var(--s-1) var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-ink); }
    .whochip .avatar { width: var(--avatar); height: var(--avatar); font-size: var(--fs-sm); }
    .whochip b { display: block; font-weight: 600; line-height: 1.3; }
    @media (max-width: 520px) { .notice--stack { grid-template-columns: minmax(0, 1fr); } .notice--stack .notice__act { grid-column: 1; } }
  `,
})
export class SignInEffect {
  private readonly auth = inject(AuthService);

  readonly mode = input.required<AuthMode>();
  readonly saved = input.required<AuthMode>();
  readonly accounts = input.required<readonly SignInAccount[]>();

  /** "Sign out and sign in with Microsoft". */
  readonly signInWithMicrosoft = output();

  protected readonly names = MODE_NAMES;
  protected readonly initials = initials;
  protected readonly me = computed(() => this.auth.user()?.id);
  protected readonly admins = computed(() => administrators(this.accounts()));

  /** SSO only, chosen, while no active Administrator is linked: the API would refuse it. */
  readonly lockedOut = computed(() => this.mode() === 'sso' && this.saved() !== 'sso' && !this.admins().some((a) => a.linked));

  protected readonly items = computed(() => modeEffect(this.saved(), this.mode(), this.accounts()));
}
~~~~

Create `client/src/app/admin/allowed-groups.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, inject, input, output } from '@angular/core';
import { Icon } from '../shared/icon';

/** An allowed group as the page edits it: its object ID, a name of the Administrator's own, its problem, and whether it was just added. */
export interface GroupRow {
  readonly id: string;
  readonly name: string;
  readonly problem: string | null;
  readonly isNew: boolean;
}

/**
 * The allowed groups (the admin sample's 03): a row per group with its Object ID and an optional name, Remove, and Add a
 * group, or, with none, that anyone with an active VITALS account can sign in with Microsoft. Each ID is checked when it
 * is left (the page says what is wrong under it); read-only when the configuration sets them.
 */
@Component({
  selector: 'app-allowed-groups',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (groups().length === 0) {
      <div class="gempty">
        <span><strong>No groups.</strong> Anyone with an active VITALS account can sign in with Microsoft.</span>
        @if (!locked()) {
          <button class="btn btn--sm" type="button" (click)="add()"><app-icon name="plus" size="xs" />Add a group</button>
        }
      </div>
    } @else {
      <table class="gtab">
        <thead>
          <tr>
            <th scope="col" class="col-gid">Object ID</th>
            <th scope="col">Name <span class="muted">(for you; optional)</span></th>
            @if (!locked()) {
              <th scope="col"><span class="sr-only">Remove</span></th>
            }
          </tr>
        </thead>
        <tbody>
          @for (group of groups(); track $index; let i = $index) {
            <tr [class.is-new]="group.isNew">
              <td class="gt-id" data-label="Object ID">
                <input class="input mono" spellcheck="false" autocomplete="off" maxlength="36" [attr.data-g]="i" [value]="group.id" [readOnly]="locked()" [attr.aria-label]="'Group ' + (i + 1) + ' object ID'" [attr.aria-invalid]="group.problem ? 'true' : null" [attr.aria-describedby]="group.problem ? 'g-err-' + i : null" (input)="edit(i, 'id', $event)" (change)="checked.emit(i)" />
                @if (group.problem) {
                  <p class="ferror" [id]="'g-err-' + i"><app-icon name="alert" size="xs" /><span>{{ group.problem }}</span></p>
                }
              </td>
              <td class="gt-name" data-label="Name">
                <input class="input" autocomplete="off" maxlength="80" placeholder="No name" [value]="group.name" [readOnly]="locked()" [attr.aria-label]="'Group ' + (i + 1) + ' name'" (input)="edit(i, 'name', $event)" />
              </td>
              @if (!locked()) {
                <td class="gt-x"><button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="'Remove ' + (group.name || group.id || 'this group')" (click)="remove(i)"><app-icon name="trash" /></button></td>
              }
            </tr>
          }
        </tbody>
      </table>
      @if (!locked()) {
        <div class="actions"><button class="btn btn--sm" type="button" (click)="add()"><app-icon name="plus" size="xs" />Add a group</button></div>
      }
    }
  `,
  styles: `
    :host { --gid-w: 340px; display: flex; flex-direction: column; gap: var(--s-2); }
    .gtab { width: 100%; border-collapse: collapse; }
    .gtab th { text-align: left; padding: 0 var(--s-2) var(--s-2) 0; font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); white-space: nowrap; }
    .gtab th .muted { text-transform: none; letter-spacing: 0; font-family: var(--f-body); font-weight: 400; }
    .gtab td { padding: 0 var(--s-2) var(--s-2) 0; vertical-align: top; }
    .gtab td:last-child, .gtab th:last-child { padding-right: 0; }
    .gtab .gt-x { width: var(--control-h); }
    .gtab .col-gid { width: var(--gid-w); }
    .gtab .input { height: var(--control-h); }
    .gtab .ferror { margin-top: var(--s-1); font-size: var(--fs-xs); }
    .gtab tr.is-new td:first-child .input { border-color: var(--c-go); }
    .gempty { display: flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-3) var(--s-4); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); color: var(--c-steel); font-size: var(--fs-sm); }
    .gempty strong { color: var(--c-ink); font-weight: 600; }
    @media (max-width: 760px) {
      .gtab, .gtab tbody, .gtab tr, .gtab td { display: block; width: 100% !important; }
      .gtab thead { display: none; }
      .gtab tr { display: grid !important; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-1) var(--s-2); padding: var(--s-2) 0; border-bottom: var(--line) solid var(--c-hairline); }
      .gtab td { padding: 0; }
      .gtab td.gt-name { grid-column: 1; grid-row: 2; }
      .gtab td.gt-x { grid-column: 2; grid-row: 1 / span 2; align-self: center; width: auto !important; }
      .gtab td[data-label]::before { content: attr(data-label); display: block; margin-bottom: var(--s-0); font: 600 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    }
  `,
})
export class AllowedGroups {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly groups = input.required<readonly GroupRow[]>();
  readonly locked = input(false);

  readonly groupsChange = output<readonly GroupRow[]>();
  /** A group's ID was left: the page checks it. */
  readonly checked = output<number>();
  /** A group was removed: the page says so. */
  readonly removed = output<GroupRow>();

  protected edit(index: number, part: 'id' | 'name', event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.groupsChange.emit(this.groups().map((g, i) => (i === index ? { ...g, [part]: value, problem: part === 'id' ? null : g.problem } : g)));
  }

  protected add(): void {
    this.groupsChange.emit([...this.groups(), { id: '', name: '', problem: null, isNew: true }]);
    afterNextRender(() => [...this.host.nativeElement.querySelectorAll<HTMLInputElement>('input[data-g]')].at(-1)?.focus(), { injector: this.injector });
  }

  protected remove(index: number): void {
    const removed = this.groups()[index]!;
    this.groupsChange.emit(this.groups().filter((_, i) => i !== index));
    this.removed.emit(removed);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLButtonElement>('.gt-x button, .actions button, .gempty button')?.focus(), { injector: this.injector });
  }
}
~~~~

Create `client/src/app/admin/sign-in-test.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import type { SignInTest } from '../api/types';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, validationErrors } from '../shared/problems';
import { AdminIcon } from './admin-icon';
import { SignInSettingsService } from './sign-in-settings.service';
import { testWords } from './sign-in-words';

/**
 * "Test the connection" (the admin sample's 04): asks Microsoft, from this server, for the tenant's sign-in details and
 * whether it knows the client ID, using what is on the page, saved or not. Nobody is signed in. The result says what
 * answered, from which server, and what Microsoft or the network said.
 */
@Component({
  selector: 'app-sign-in-test',
  imports: [AdminIcon, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="field">
      <div class="actions">
        <button class="btn" type="button" aria-describedby="test-help" [attr.aria-disabled]="testing() ? 'true' : null" (click)="run()">
          @if (testing()) {
            <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Testing…
          } @else {
            <app-admin-icon name="globe" />Test the connection
          }
        </button>
      </div>
      <p class="help" id="test-help">Asks Microsoft for the tenant’s sign-in details and checks it knows the client ID. It uses what’s on this page, saved or not, and doesn’t sign anyone in.</p>
    </div>
    <div role="status" aria-live="polite">
      @if (missing()) {
        <div class="testres is-fail">
          <app-icon name="alert" />
          <strong>Fill in the tenant ID and client ID first</strong>
          <p>The test asks Microsoft about both.</p>
        </div>
      } @else if (words(); as w) {
        <div class="testres" [class.is-ok]="w.ok" [class.is-fail]="!w.ok">
          <app-icon [name]="w.ok ? 'check' : 'alert'" />
          <strong>{{ w.title }}</strong>
          <p>{{ w.lead }}</p>
          @if (w.checks.length > 0) {
            <ul class="checks">
              @for (check of w.checks; track check.label) {
                <li [class.is-fail]="check.state === 'fail'" [class.is-skip]="check.state === 'skip'"><span><b>{{ check.label }}</b> · {{ check.text }}</span></li>
              }
            </ul>
          }
          @if (w.said) {
            <p class="said">{{ w.said }}</p>
          }
        </div>
      }
      @if (problem(); as problem) {
        <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ problem }}</span></p>
      }
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-3); }
    .testres { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-3); padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-left-width: var(--s-1); border-radius: var(--r-1); font-size: var(--fs-sm); }
    .testres > :not(app-icon) { grid-column: 2; }
    .testres strong { font-size: var(--fs-md); }
    .testres.is-ok { border-color: var(--c-go); background: var(--c-go-soft); }
    .testres.is-ok app-icon { color: var(--c-go); }
    .testres.is-fail { border-color: var(--c-red); background: var(--c-red-soft); }
    .testres.is-fail app-icon { color: var(--c-red); }
    .checks { display: flex; flex-direction: column; gap: var(--s-1); margin-top: var(--s-2); }
    .checks li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-2); align-items: baseline; }
    .checks li::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-go); border: var(--line) solid var(--c-go); }
    .checks li.is-fail::before { background: var(--c-red); border-color: var(--c-red); }
    .checks li.is-skip::before { background: transparent; border: var(--line) dashed var(--c-steel); }
    .checks b { font-weight: 600; }
    .said { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-ink); background: var(--c-raised); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); padding: var(--s-1) var(--s-2); overflow-wrap: anywhere; }
    @media (forced-colors: active) { .checks li::before { forced-color-adjust: none; border-color: CanvasText; background: CanvasText; } .checks li.is-skip::before { background: Canvas; } }
  `,
})
export class SignInTestButton {
  private readonly settings = inject(SignInSettingsService);
  private readonly now = inject(CLOCK);

  /** The tenant and client IDs on the page. */
  readonly tenantId = input.required<string>();
  readonly clientId = input.required<string>();
  /** The tenant's name on the page, saved or not: the result names the tenant by it. */
  readonly tenantName = input('');

  protected readonly testing = signal(false);
  protected readonly missing = signal(false);
  private readonly result = signal<{ readonly test: SignInTest; readonly at: Date } | null>(null);
  protected readonly problem = signal<string | null>(null);

  protected readonly words = computed(() => {
    const result = this.result();
    return result ? testWords({ ...result.test, tenantName: this.tenantName().trim() || result.test.tenantName }, result.at) : null;
  });

  protected async run(): Promise<void> {
    if (this.testing()) {
      return;
    }

    this.result.set(null);
    this.problem.set(null);
    this.missing.set(!this.tenantId().trim() || !this.clientId().trim());
    if (this.missing()) {
      return;
    }

    this.testing.set(true);
    try {
      const test = await this.settings.test({ tenantId: this.tenantId().trim(), clientId: this.clientId().trim() });
      this.result.set({ test, at: this.now() });
    } catch (error) {
      const errors = validationErrors(error);
      this.problem.set(errors ? Object.values(errors).flat().join(' ') : actionFailure(error, 'test the connection'));
    } finally {
      this.testing.set(false);
    }
  }
}
~~~~

Create `client/src/app/admin/sign-in-status.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { SignInSettings } from '../api/types';
import { CLOCK } from '../shared/dates';
import { listed } from './admin-words';
import { administrators, momentWords, refusalWords } from './sign-in-words';

/**
 * How sign-in stands (the admin sample's status plate), from what is saved: the mode, the tenant, one cell per active
 * account (solid when linked to Microsoft, a dashed slot when not yet, amber when it can't link: no email), the
 * Administrators linked, the last Microsoft sign-in, the refusals of the last 7 days, and in SSO only the last
 * password sign-in.
 */
@Component({
  selector: 'app-sign-in-status',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="splate" aria-labelledby="ss-title">
      <div class="splate__head">
        <div class="splate__k" [class.is-on]="mode() !== 'local'" aria-hidden="true">
          <span class="splate__big">{{ mode() === 'sso' ? 'SSO' : mode() === 'hybrid' ? 'Hybrid' : 'Local' }}</span><span class="splate__small">{{ mode() === 'sso' ? 'Only' : 'Sign-in mode' }}</span>
        </div>
        <div class="splate__txt">
          @switch (mode()) {
            @case ('hybrid') { <h2 id="ss-title">Microsoft and passwords</h2><p>Anyone with a VITALS account can use either.</p> }
            @case ('sso') { <h2 id="ss-title">Microsoft only</h2><p>Administrators can still use a password, from a small link.</p> }
            @default { <h2 id="ss-title">Passwords only</h2><p>{{ notSetUp() ? 'Microsoft sign-in isn’t set up. Fill in Microsoft Entra ID, test it, then choose Hybrid.' : 'Microsoft sign-in is off.' }}</p> }
          }
        </div>
      </div>
      <dl>
        <div>
          <dt class="label">Microsoft</dt>
          <dd>
            @if (notSetUp()) {
              Not set up
            } @else {
              {{ settings().tenantName ?? 'Microsoft Entra ID' }}@if (settings().tenantId; as tenant) {<small class="mono">Tenant {{ tenant.slice(0, 8) }}…</small>}
            }
          </dd>
        </div>
        @if (notSetUp()) {
          <div>
            <dt class="label">Accounts</dt>
            <dd>{{ accounts().length }} active<small>They link to Microsoft one by one, at each person’s first Microsoft sign-in.</small></dd>
          </div>
        } @else {
          <div>
            <dt class="label">Linked</dt>
            <dd>
              {{ linked().length }} of {{ accounts().length }} active accounts
              <span class="lcells" aria-hidden="true">@for (account of accounts(); track account.id) {<i [class.on]="account.linked" [class.no]="!account.linked && !account.hasEmail">{{ account.role?.[0] ?? '–' }}</i>}</span>
              <span class="lcells__key" aria-hidden="true"><span>Linked</span><span class="k-off">Not yet</span><span class="k-no">Can’t link: no email</span></span>
              @if (notLinked().length > 0) {
                <span class="sr-only">Not linked yet: {{ listed(notLinked()) }}.</span>
                <small><a routerLink="/admin/users" [queryParams]="{ microsoft: 'notLinked' }">See who isn’t linked</a></small>
              }
            </dd>
          </div>
          <div>
            <dt class="label">Admin&shy;istrators</dt>
            <dd>{{ linkedAdmins().length }} of {{ admins().length }} linked<small>{{ adminsLine() }}</small></dd>
          </div>
          <div>
            <dt class="label">Last Microsoft sign-in</dt>
            <dd>
              @if (settings().status.lastMicrosoftSignIn; as last) {
                {{ moment(last.at) }}<small>{{ last.displayName }}</small>
              } @else {
                Never
              }
            </dd>
          </div>
          <div>
            <dt class="label">Refused, 7 days</dt>
            <dd>{{ refused().main }}@if (refused().small) {<small>{{ refused().small }}</small>}</dd>
          </div>
          @if (mode() === 'sso') {
            <div>
              <dt class="label">Password sign-in</dt>
              <dd>Administrators only<small>Last used: {{ lastPassword() }}</small></dd>
            </div>
          }
        }
      </dl>
      <div class="splate__foot"><span>Changes here go in the audit log. The secret is recorded only as changed.</span></div>
    </section>
  `,
  styles: `
    :host { --rl-cell-lg: 22px; display: block; }
    .splate { background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); overflow: hidden; }
    .splate__head { display: grid; grid-template-columns: auto minmax(0, 1fr); border-bottom: var(--line-2) solid var(--c-plate-edge); }
    .splate__k { display: flex; flex-direction: column; align-items: center; justify-content: center; gap: var(--s-1); min-width: var(--plate-block); padding: var(--s-3) var(--s-4); background: var(--c-block); color: var(--c-on-block); border-right: var(--line-2) solid var(--c-plate-edge); }
    .splate__big { font: 700 var(--fs-2xl)/0.85 var(--f-label); }
    .splate__small { font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-on-block-dim); }
    .splate__k.is-on { background: var(--c-go); color: var(--c-on-go); }
    .splate__k.is-on .splate__small { color: var(--c-on-go); }
    .splate__txt { padding: var(--s-3) var(--s-4); display: flex; flex-direction: column; justify-content: center; gap: var(--s-1); font-size: var(--fs-sm); color: var(--c-steel); }
    .splate__txt h2 { font: 600 var(--fs-base)/1.35 var(--f-body); color: var(--c-ink); }
    dl { display: grid; margin: 0; }
    dl > div { display: grid; grid-template-columns: var(--splate-k) minmax(0, 1fr); gap: var(--s-3); padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    dl > div:last-child { border-bottom: 0; }
    dd { margin: 0; min-width: 0; }
    dd small { display: block; color: var(--c-steel); font-size: var(--fs-xs); }
    .lcells { display: flex; flex-wrap: wrap; gap: var(--s-0); margin-top: var(--s-1); }
    .lcells i { display: grid; place-items: center; width: var(--rl-cell-lg); height: var(--rl-cell-lg); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); font: 700 var(--fs-3xs)/1 var(--f-label); font-style: normal; color: var(--c-steel); }
    .lcells i.on { border-style: solid; border-color: var(--c-block); background: var(--c-block); color: var(--c-on-block); }
    .lcells i.no { border-color: var(--c-amber-line); background: var(--c-amber-soft); color: var(--c-ink); }
    .lcells__key { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-3); margin-top: var(--s-1); font-size: var(--fs-xs); color: var(--c-steel); }
    .lcells__key span { display: inline-flex; align-items: center; gap: var(--s-1); }
    .lcells__key span::before { content: ''; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-block); background: var(--c-block); }
    .lcells__key .k-off::before { background: transparent; border: var(--line) dashed var(--c-steel); }
    .lcells__key .k-no::before { background: var(--c-amber-soft); border: var(--line) dashed var(--c-amber-line); }
    .splate__foot { padding: var(--s-2) var(--s-4); border-top: var(--line-2) solid var(--c-plate-edge); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
    @media (forced-colors: active) {
      .lcells i, .lcells__key span::before { forced-color-adjust: none; border-color: GrayText; color: GrayText; background: Canvas; }
      .lcells i.on, .lcells__key span:not(.k-off):not(.k-no)::before { background: CanvasText; color: Canvas; border-color: CanvasText; }
    }
  `,
})
export class SignInStatusPlate {
  private readonly now = inject(CLOCK);

  /** The settings as saved, with how sign-in stands. */
  readonly settings = input.required<SignInSettings>();

  protected readonly listed = listed;
  protected readonly mode = computed(() => this.settings().mode);
  protected readonly notSetUp = computed(() => !this.settings().tenantId && !this.settings().clientId && !this.settings().clientSecret.set);
  protected readonly accounts = computed(() => this.settings().status.accounts);
  protected readonly linked = computed(() => this.accounts().filter((a) => a.linked));
  protected readonly notLinked = computed(() => this.accounts().filter((a) => !a.linked).map((a) => a.displayName));
  protected readonly admins = computed(() => administrators(this.accounts()));
  protected readonly linkedAdmins = computed(() => this.admins().filter((a) => a.linked));
  protected readonly refused = computed(() => refusalWords(this.settings().status));

  protected readonly adminsLine = computed(() => {
    const linked = this.linkedAdmins().map((a) => a.displayName);
    return linked.length === 0 ? 'SSO only needs at least one' : `${listed(linked)}${linked.length === 1 && this.admins().length > 1 ? ' only' : ''}`;
  });

  protected readonly lastPassword = computed(() => {
    const last = this.settings().status.lastPasswordSignIn;
    return last ? `${this.moment(last.at)}, by ${last.displayName}` : 'never';
  });

  protected moment(at: string): string {
    return momentWords(at, this.now());
  }
}
~~~~

Create `client/src/app/admin/sign-in-page.html`:

~~~~html
<section class="screen" aria-labelledby="page-title">
  <div class="page-head">
    <div>
      <p class="eyebrow"><a routerLink="/admin">Administration</a> <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p>
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Sign-in</h1>
      <p class="page-sub">How people sign in to VITALS: with a VITALS password, with their {{ saved()?.tenantName ?? 'work' }} Microsoft account, or both. Microsoft only proves who someone is. What they can do still comes from their VITALS account.</p>
    </div>
    <div class="actions"><a class="btn" routerLink="/admin/users"><app-admin-icon name="users" />Users</a></div>
  </div>

  <div class="notices">
    @if (loadError(); as error) {
      <section class="notice notice--sm notice--err" aria-labelledby="sn-read">
        <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Not read</span></div>
        <div class="notice__txt">
          <h2 id="sn-read" tabindex="-1">The sign-in settings couldn’t be read.</h2>
          <p>{{ error }}</p>
        </div>
        <div class="notice__act"><button class="btn btn--sm" type="button" (click)="load()"><app-icon name="retry" size="xs" />Try again</button></div>
      </section>
    }
    @if (saveError(); as error) {
      <section class="notice notice--sm notice--err" aria-labelledby="sn-unsaved">
        <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Not saved</span></div>
        <div class="notice__txt">
          <h2 id="sn-unsaved" tabindex="-1">The sign-in settings weren’t saved.</h2>
          <p>{{ error }}</p>
        </div>
        @if (stale()) {
          <div class="notice__act"><button class="btn btn--sm" type="button" (click)="load()"><app-icon name="retry" size="xs" />Load the saved settings</button></div>
        }
      </section>
    }
    @if (configuredCount() > 0) {
      <section class="notice notice--new" aria-labelledby="sn-config">
        <div class="notice__k"><span class="notice__slot" aria-hidden="true"><app-icon name="lock" size="md" /></span><span class="notice__small">Config</span></div>
        <div class="notice__txt">
          @if (allConfigured()) {
            <h2 id="sn-config">Sign-in comes from the server’s configuration</h2>
            <p>Values under <code>Auth</code> in appsettings.json or environment variables win over this page, so everything here is read-only. Change them where the server is configured, then restart VITALS. You can still test the connection.</p>
          } @else {
            <h2 id="sn-config">Some sign-in settings come from the server’s configuration</h2>
            <p>Values under <code>Auth</code> in appsettings.json or environment variables win over this page, so the {{ configuredCount() === 1 ? 'one' : configuredCount() }} marked below {{ configuredCount() === 1 ? 'is' : 'are' }} read-only here. Change them where the server is configured, then restart VITALS. The rest you can still change and save.</p>
          }
          @for (problem of saved()?.configurationProblems ?? []; track problem) {
            <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ problem }}</span></p>
          }
        </div>
      </section>
    } @else if (saved()?.configurationProblems?.length) {
      <section class="notice notice--warn" aria-labelledby="sn-problems">
        <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Check</span></div>
        <div class="notice__txt">
          <h2 id="sn-problems">Something in the sign-in settings needs a look</h2>
          @for (problem of saved()?.configurationProblems ?? []; track problem) {
            <p>{{ problem }}</p>
          }
        </div>
      </section>
    }
  </div>

  @if (form(); as f) {
    <div class="spage">
      <form class="sform" novalidate (submit)="save($event)">
        <section class="fset" aria-labelledby="s1">
          <div class="fset__head"><span class="rsec__no">01</span><h2 class="rsec__title" id="s1">Sign-in mode</h2></div>
          <div class="fset__body">
            <fieldset class="field" [class.is-cfg]="locked('mode')" aria-describedby="mode-help">
              <legend class="flabel">How people sign in@if (locked('mode')) { <span class="cfg"><app-icon name="lock" size="xs" />Config<span class="sr-only">, set in the server’s configuration</span></span> }</legend>
              <app-sign-in-modes [mode]="f.mode" [saved]="saved()!.mode" [locked]="locked('mode')" [ready]="ready()" (modeChange)="set('mode', $event)" />
              @if (locked('mode')) {
                <span class="cfgkey">Auth:Mode</span>
              }
              <p class="help" id="mode-help">Each picture is the sign-in page in that mode. A change takes effect when you save: no restart, and nobody is signed out.</p>
              @if (errors()['mode']; as message) {
                <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
              }
            </fieldset>
            @if (!locked('mode')) {
              <app-sign-in-effect [mode]="f.mode" [saved]="saved()!.mode" [accounts]="saved()!.status.accounts" (signInWithMicrosoft)="signInWithMicrosoft()" />
            }
          </div>
        </section>

        <section class="fset" aria-labelledby="s2">
          <div class="fset__head">
            <span class="rsec__no">02</span><h2 class="rsec__title" id="s2">Microsoft Entra ID</h2>
            <span class="fset__desc">The app registration VITALS signs in through. Copy these from its Overview page in the Microsoft Entra admin center.</span>
          </div>
          <div class="fset__body">
            <div class="fgrid">
              <div class="field span-2" [class.is-cfg]="locked('tenantId')">
                <label class="flabel" for="tenant">Tenant ID <span class="req" aria-hidden="true">*</span>@if (locked('tenantId')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</label>
                <input class="input mono input--guid" id="tenant" spellcheck="false" autocomplete="off" maxlength="36" [value]="f.tenantId" [readOnly]="locked('tenantId')" (input)="set('tenantId', value($event))" (change)="checkId('tenantId')" [attr.aria-invalid]="errors()['tenantId'] ? 'true' : null" aria-describedby="tenant-err tenant-help" />
                @if (locked('tenantId')) {
                  <span class="cfgkey">Auth:Entra:TenantId</span>
                }
                @if (errors()['tenantId']; as message) {
                  <p class="ferror" id="tenant-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
                <p class="help" id="tenant-help">“Directory (tenant) ID”. Only accounts from this tenant can sign in.</p>
              </div>
              <div class="field span-2" [class.is-cfg]="locked('tenantName')">
                <label class="flabel" for="tenant-name">Tenant name <small>Optional</small>@if (locked('tenantName')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</label>
                <input class="input input--guid" id="tenant-name" autocomplete="off" maxlength="100" [value]="f.tenantName" [readOnly]="locked('tenantName')" (input)="set('tenantName', value($event))" [attr.aria-invalid]="errors()['tenantName'] ? 'true' : null" aria-describedby="tname-err tname-help" />
                @if (errors()['tenantName']; as message) {
                  <p class="ferror" id="tname-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
                <p class="help" id="tname-help">Microsoft doesn’t send its name, so VITALS shows the tenant ID beside the name you give it here, as on the sign-in page.</p>
              </div>
              <div class="field span-2" [class.is-cfg]="locked('clientId')">
                <label class="flabel" for="client">Client ID <span class="req" aria-hidden="true">*</span>@if (locked('clientId')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</label>
                <input class="input mono input--guid" id="client" spellcheck="false" autocomplete="off" maxlength="36" [value]="f.clientId" [readOnly]="locked('clientId')" (input)="set('clientId', value($event))" (change)="checkId('clientId')" [attr.aria-invalid]="errors()['clientId'] ? 'true' : null" aria-describedby="client-err client-help" />
                @if (locked('clientId')) {
                  <span class="cfgkey">Auth:Entra:ClientId</span>
                }
                @if (errors()['clientId']; as message) {
                  <p class="ferror" id="client-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
                <p class="help" id="client-help">“Application (client) ID” of the VITALS app registration.</p>
              </div>
              <div class="field span-2" [class.is-cfg]="locked('clientSecret')">
                <span class="flabel" id="secret-k">Client secret <span class="req" aria-hidden="true">*</span>@if (locked('clientSecret')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</span>
                <div class="pwset" role="group" aria-labelledby="secret-k">
                  @if (locked('clientSecret') || (f.secret.kind === 'keep' && saved()?.clientSecret?.set)) {
                    <span class="pw__state"><app-icon name="lock" size="xs" />Secret set</span>
                    <span class="pw__when">{{ secretWhen() }}</span>
                    @if (!locked('clientSecret')) {
                      <button class="btn btn--sm" type="button" (click)="replaceSecret()">Replace</button>
                    }
                  } @else {
                    <input class="input" id="secret-new" type="password" autocomplete="new-password" placeholder="Paste the secret’s value" aria-labelledby="secret-k" aria-describedby="secret-hint secret-err secret-help" [value]="f.secret.kind === 'replace' ? f.secret.value : ''" (input)="set('secret', { kind: 'replace', value: value($event) })" [attr.aria-invalid]="errors()['clientSecret'] ? 'true' : null" />
                    @if (saved()?.clientSecret?.set) {
                      <button class="btn btn--sm btn--quiet" type="button" (click)="keepSecret()">Keep the current secret</button>
                    }
                    <p class="help" id="secret-hint">Entra shows a new secret’s <b>Value</b> once, beside its Secret ID. Paste the Value.</p>
                  }
                </div>
                @if (locked('clientSecret')) {
                  <span class="cfgkey">Auth:Entra:ClientSecret</span>
                }
                @if (errors()['clientSecret']; as message) {
                  <p class="ferror" id="secret-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
                <p class="help" id="secret-help">Stored encrypted. VITALS never shows it again, and the audit log records only that it changed. Microsoft secrets expire, at most two years after they’re made: put the date on the VITALS record for Microsoft Entra ID as a secret, so a reminder warns you first.</p>
              </div>
              <div class="field span-2">
                <span class="flabel" id="redirect-k">Redirect URI <span class="viewonly"><app-icon name="lock" size="xs" />Set by VITALS</span></span>
                @if (saved()?.redirectUri; as uri) {
                  <span class="copyval"><input class="input mono" id="redirect" [value]="uri" readonly aria-labelledby="redirect-k" aria-describedby="redirect-help" /><button class="btn" type="button" (click)="copyRedirect(uri)"><app-icon name="copy" />Copy</button></span>
                  <p class="help" id="redirect-help">Add this to the app registration under Authentication, as a <b>Web</b> redirect URI. It’s built from the public address in <a routerLink="/admin/settings">Settings</a>, so every server uses the same one.</p>
                } @else {
                  <p class="help" id="redirect-help">Set the public address in <a routerLink="/admin/settings">Settings</a> first: the redirect URI is built from it, so every server uses the same one.</p>
                }
              </div>
            </div>
          </div>
        </section>

        <section class="fset" aria-labelledby="s3">
          <div class="fset__head">
            <span class="rsec__no">03</span><h2 class="rsec__title" id="s3">Allowed groups</h2>
            <span class="fset__desc">Optional. Only members of these Entra groups can sign in with Microsoft. Groups can only narrow who gets in: roles still come from each VITALS account.</span>
          </div>
          <div class="fset__body">
            <fieldset class="field" [class.is-cfg]="locked('allowedGroups')" aria-labelledby="s3" aria-describedby="groups-help">
              @if (locked('allowedGroups')) {
                <span class="cfgkey">Auth:Entra:AllowedGroups</span>
              }
              <app-allowed-groups [groups]="f.groups" [locked]="locked('allowedGroups')" (groupsChange)="set('groups', $event)" (checked)="checkGroup($event)" (removed)="groupRemoved($event)" />
              <p class="help" id="groups-help">Use each group’s <b>Object ID</b> from Entra; the name is only for you. For VITALS to see groups, the app registration needs a groups claim (Token configuration › Add groups claim). If someone is in too many groups, Microsoft sends none and VITALS refuses them: choose “Groups assigned to the application” to avoid that.</p>
            </fieldset>
          </div>
        </section>

        <section class="fset" aria-labelledby="s4">
          <div class="fset__head"><span class="rsec__no">04</span><h2 class="rsec__title" id="s4">Test</h2></div>
          <div class="fset__body">
            <app-sign-in-test [tenantId]="f.tenantId" [clientId]="f.clientId" [tenantName]="f.tenantName" />
          </div>
        </section>

        @if (!allConfigured()) {
          <div class="savebar">
            <div class="savebar__status" role="status">
              @if (dirty()) {
                <span class="dirty">Unsaved changes</span><span class="muted">{{ changedNames() }}</span>
                @if (lockedOut()) {
                  <a class="errcount" href="#lock-t" (click)="jumpToLock($event)"><app-icon name="alert" size="xs" />SSO only can’t be saved yet</a>
                }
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
                  <app-icon name="check" />Save sign-in settings
                }
              </button>
            </div>
          </div>
        }
      </form>

      <aside class="sside" aria-label="Sign-in status">
        <app-sign-in-status [settings]="saved()!" />
      </aside>
    </div>
  }
  <app-leave-dialog name="the sign-in settings" [changes]="changes()" />
</section>
~~~~

Create `client/src/app/admin/sign-in-page.ts`:

~~~~ts
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { AuthMode, SignInSettings, SignInSettingsRequest } from '../api/types';
import { AuthService } from '../auth/auth.service';
import type { Change } from '../records/edit/edit-model';
import { LeaveDialog } from '../records/edit/leave-dialog';
import { Icon } from '../shared/icon';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import { AdminIcon } from './admin-icon';
import { longDate, who } from './admin-words';
import { AllowedGroups, type GroupRow } from './allowed-groups';
import { SignInEffect } from './sign-in-effect';
import { SignInModes } from './sign-in-modes';
import { SignInSettingsService } from './sign-in-settings.service';
import { SignInStatusPlate } from './sign-in-status';
import { SignInTestButton } from './sign-in-test';
import { MODE_NAMES, groupProblem, idProblem, isEntraId } from './sign-in-words';

/** The client secret in the form: the saved one kept, or a new one pasted. */
type SecretChoice = { readonly kind: 'keep' } | { readonly kind: 'replace'; readonly value: string };

/** What the form holds; compared with the saved settings to know what changed. */
interface SignInForm {
  readonly mode: AuthMode;
  readonly tenantId: string;
  readonly tenantName: string;
  readonly clientId: string;
  readonly secret: SecretChoice;
  readonly groups: readonly GroupRow[];
}

/** Each setting: the API's name for it (errors and Configured), and how the save bar and the leave dialog name it. */
const PARTS: readonly (Change & { readonly part: keyof SignInForm; readonly name: string })[] = [
  { part: 'mode', name: 'mode', key: 'mode', section: 'Sign-in mode', label: 'Sign-in mode' },
  { part: 'tenantId', name: 'tenantId', key: 'tenantId', section: 'Microsoft Entra ID', label: 'Tenant ID' },
  { part: 'tenantName', name: 'tenantName', key: 'tenantName', section: 'Microsoft Entra ID', label: 'Tenant name' },
  { part: 'clientId', name: 'clientId', key: 'clientId', section: 'Microsoft Entra ID', label: 'Client ID' },
  { part: 'secret', name: 'clientSecret', key: 'secret', section: 'Microsoft Entra ID', label: 'Client secret' },
  { part: 'groups', name: 'allowedGroups', key: 'groups', section: 'Allowed groups', label: 'Allowed groups' },
];

function formOf(settings: SignInSettings): SignInForm {
  return {
    mode: settings.mode,
    tenantId: settings.tenantId ?? '',
    tenantName: settings.tenantName ?? '',
    clientId: settings.clientId ?? '',
    secret: { kind: 'keep' },
    groups: settings.allowedGroups.map((g) => ({ id: g.id, name: g.name ?? '', problem: null, isNew: false })),
  };
}

function same(a: SignInForm, b: SignInForm, part: keyof SignInForm): boolean {
  switch (part) {
    case 'secret':
      return !(a.secret.kind === 'replace' && a.secret.value.trim()) && !(b.secret.kind === 'replace' && b.secret.value.trim());
    case 'groups':
      return JSON.stringify(a.groups.map((g) => [g.id.trim().toLowerCase(), g.name.trim()])) === JSON.stringify(b.groups.map((g) => [g.id.trim().toLowerCase(), g.name.trim()]));
    case 'mode':
      return a.mode === b.mode;
    default:
      return a[part].trim().toLowerCase() === b[part].trim().toLowerCase();
  }
}

/**
 * The Sign-in page (`/admin/sign-in`, the SSO spec 3.2 and the approved sample admin-sign-in.html), for Administrators:
 * the mode as three plates (with what saving a new one does, or why SSO only can't be saved yet), Microsoft Entra ID
 * (tenant, a name for it, client ID, a secret never shown again, the redirect URI to copy), the allowed groups, and Test
 * the connection, beside how sign-in stands. Settings the server's configuration sets are read-only and say so. Saving
 * sends everything with the version read; unsaved changes are protected as the other settings pages' are.
 */
@Component({
  selector: 'app-sign-in-page',
  imports: [AdminIcon, AllowedGroups, Icon, LeaveDialog, RouterLink, SignInEffect, SignInModes, SignInStatusPlate, SignInTestButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
  templateUrl: './sign-in-page.html',
  styles: `
    :host { --guid-w: 380px; display: block; }
    .spage { display: grid; grid-template-columns: minmax(0, var(--settings-form-w)) minmax(0, 1fr); gap: var(--s-6); align-items: start; }
    .sform { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
    .sside { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); min-width: 0; }
    .cfg, .viewonly { display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-1); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); color: var(--c-steel); font: 600 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .cfg { border-style: solid; border-color: var(--c-plate-edge); background: var(--c-panel); color: var(--c-ink); }
    .cfgkey { font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); overflow-wrap: anywhere; }
    .is-cfg .input { background: var(--c-panel); border-style: dashed; }
    .input--guid { max-width: var(--guid-w); }
    .pwset { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; min-height: var(--control-h); }
    .pwset .input { flex: 1 1 14rem; }
    .pwset .help { width: 100%; }
    .pw__state { display: inline-flex; align-items: center; gap: var(--s-2); height: var(--control-h); padding: 0 var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); }
    .pw__when { font-size: var(--fs-sm); color: var(--c-steel); }
    .copyval { display: flex; min-width: 0; }
    .copyval .input { border-top-right-radius: 0; border-bottom-right-radius: 0; background: var(--c-panel); color: var(--c-ink); }
    .copyval .btn { border-radius: 0 var(--r-1) var(--r-1) 0; border-left: 0; height: auto; flex: none; }
    @media (max-width: 1100px) { .spage { grid-template-columns: minmax(0, 1fr); } .sside { position: static; order: -1; } }
    @media (max-width: 520px) {
      .copyval { flex-direction: column; }
      .copyval .input { border-radius: var(--r-1) var(--r-1) 0 0; }
      .copyval .btn { border-left: var(--line) solid var(--c-steel); border-top: 0; border-radius: 0 0 var(--r-1) var(--r-1); height: var(--control-h); }
    }
  `,
})
export class SignInPage implements UnsavedWork {
  private readonly settings = inject(SignInSettingsService);
  private readonly auth = inject(AuthService);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly leaveDialog = viewChild(LeaveDialog);
  private readonly effect = viewChild(SignInEffect);

  protected readonly saved = signal<SignInSettings | null>(null);
  private readonly savedForm = computed(() => (this.saved() ? formOf(this.saved()!) : null));
  protected readonly form = signal<SignInForm | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly saveError = signal<string | null>(null);
  protected readonly stale = signal(false);
  protected readonly saving = signal(false);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});

  /** The settings the server's configuration sets, by their API name. */
  protected readonly configured = computed(() => new Set(this.saved()?.configured ?? []));
  protected readonly configuredCount = computed(() => this.configured().size);
  protected readonly allConfigured = computed(() => PARTS.every((p) => this.configured().has(p.name)));

  protected readonly changes = computed<readonly Change[]>(() => {
    const form = this.form();
    const savedForm = this.savedForm();
    return form && savedForm ? PARTS.filter(({ part }) => !same(form, savedForm, part)) : [];
  });
  protected readonly dirty = computed(() => this.changes().length > 0);
  protected readonly changedNames = computed(() => this.changes().map((c) => c.label).join(', '));

  /** Microsoft Entra ID has what Microsoft sign-in needs: the IDs, and a secret (saved, pasted or configured). */
  protected readonly ready = computed(() => {
    const form = this.form();
    const saved = this.saved();
    if (!form || !saved) {
      return false;
    }

    const secret = this.locked('clientSecret') || (form.secret.kind === 'keep' ? saved.clientSecret.set : form.secret.value.trim().length > 0);
    return (this.locked('tenantId') || isEntraId(form.tenantId)) && (this.locked('clientId') || isEntraId(form.clientId)) && secret;
  });

  /** SSO only is chosen, and no active Administrator has signed in with Microsoft: the API would refuse it. */
  protected readonly lockedOut = computed(() => this.effect()?.lockedOut() ?? false);

  /** "Added Sep 30, 2026 by you", or where it comes from. */
  protected readonly secretWhen = computed(() => {
    const secret = this.saved()?.clientSecret;
    if (this.locked('clientSecret')) {
      return 'In the server’s configuration';
    }

    return secret?.changedAt ? `Added ${longDate(new Date(secret.changedAt))} by ${who({ byId: secret.changedById ?? null, byName: secret.changedByName ?? '' }, this.auth.user()?.id)}` : '';
  });

  constructor() {
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
    void this.load();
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

  async load(): Promise<void> {
    this.loadError.set(null);
    this.saveError.set(null);
    this.stale.set(false);
    try {
      this.adopt(await this.settings.get());
    } catch (error) {
      this.loadError.set(loadFailure(error));
      this.focusNotice();
    }
  }

  protected locked(name: string): boolean {
    return this.configured().has(name);
  }

  protected value(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  protected set<K extends keyof SignInForm>(key: K, value: SignInForm[K]): void {
    this.form.update((form) => (form ? { ...form, [key]: value } : form));
    const name = PARTS.find((p) => p.part === key)?.name ?? key;
    this.errors.update((errors) => ({ ...errors, [name]: '' }));
  }

  /** A tenant or client ID that isn't one is said when it is left. */
  protected checkId(field: 'tenantId' | 'clientId'): void {
    const problem = idProblem(this.form()?.[field] ?? '', field);
    this.errors.update((errors) => ({ ...errors, [field]: problem ?? '' }));
  }

  protected checkGroup(index: number): void {
    this.form.update((form) => {
      if (!form) {
        return form;
      }

      const others = form.groups.filter((_, i) => i !== index).map((g) => g.id);
      return { ...form, groups: form.groups.map((g, i) => (i === index ? { ...g, problem: groupProblem(g.id, others) } : g)) };
    });
  }

  protected groupRemoved(group: GroupRow): void {
    this.toasts.show(`Removed ${group.name || 'the group'}. It leaves the list when you save.`);
  }

  protected replaceSecret(): void {
    this.set('secret', { kind: 'replace', value: '' });
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLInputElement>('#secret-new')?.focus(), { injector: this.injector });
  }

  protected keepSecret(): void {
    this.set('secret', { kind: 'keep' });
  }

  protected async copyRedirect(uri: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(uri);
      this.toasts.show('Copied the redirect URI.');
    } catch {
      this.toasts.show('Couldn’t copy. Select the text and copy it instead.');
    }
  }

  /** The lock-out's way out: sign out, then straight to Microsoft, back to this page. */
  protected async signInWithMicrosoft(): Promise<void> {
    await this.auth.signOut();
    this.auth.startMicrosoft('/admin/sign-in');
  }

  protected jumpToLock(event: Event): void {
    event.preventDefault();
    this.host.nativeElement.querySelector<HTMLElement>('#lock-t')?.focus();
  }

  protected discard(): void {
    const saved = this.saved();
    if (saved) {
      this.adopt(saved);
      this.toasts.show('Changes discarded.');
      this.host.nativeElement.querySelector<HTMLElement>('#page-title')?.focus();
    }
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const form = this.form();
    const saved = this.saved();
    if (this.saving() || !form || !saved) {
      return;
    }

    if (this.lockedOut()) {
      this.toasts.show('Not saved. SSO only needs an Administrator who has signed in with Microsoft.');
      this.host.nativeElement.querySelector<HTMLElement>('#lock-t')?.focus();
      return;
    }

    const checked = form.groups.map((g, i) => ({ ...g, problem: groupProblem(g.id, form.groups.filter((_, j) => j !== i).map((o) => o.id)) }));
    if (!this.locked('allowedGroups') && checked.some((g) => g.problem)) {
      this.form.set({ ...form, groups: checked });
      afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('app-allowed-groups [aria-invalid="true"]')?.focus(), { injector: this.injector });
      return;
    }

    this.saving.set(true);
    this.saveError.set(null);
    try {
      const modeChanged = form.mode !== saved.mode;
      this.adopt(await this.settings.save(this.request(form, saved.version)));
      this.toasts.show(modeChanged ? `Saved. Sign-in is now ${MODE_NAMES[form.mode]}, on every server, from the next sign-in.` : 'Saved sign-in settings.');
    } catch (error) {
      this.refused(error);
    } finally {
      this.saving.set(false);
    }
  }

  private request(form: SignInForm, version: number): SignInSettingsRequest {
    return {
      mode: form.mode,
      tenantId: form.tenantId.trim() || null,
      tenantName: form.tenantName.trim() || null,
      clientId: form.clientId.trim() || null,
      clientSecret: form.secret.kind === 'replace' && form.secret.value.trim() ? form.secret.value : null,
      allowedGroups: form.groups.map((g) => ({ id: g.id.trim(), name: g.name.trim() || null })),
      expectedVersion: version,
    };
  }

  /** The API refused the save: its reasons go to their fields (a group's to its row), and to the notice. */
  private refused(error: unknown): void {
    const errors = validationErrors(error);
    if (errors) {
      const fields: Record<string, string> = {};
      for (const [key, messages] of Object.entries(errors)) {
        const group = /^allowedGroups\[(\d+)\]\.id$/.exec(key);
        if (group) {
          const index = Number(group[1]);
          this.form.update((form) => (form ? { ...form, groups: form.groups.map((g, i) => (i === index ? { ...g, problem: messages[0] ?? null } : g)) } : form));
        } else {
          fields[key.replace(/\[\d+\].*$/, '')] = messages[0] ?? '';
        }
      }

      this.errors.set(fields);
      this.saveError.set(Object.values(errors).flat().join(' '));
    } else {
      this.stale.set(error instanceof HttpErrorResponse && error.status === 409);
      this.saveError.set(actionFailure(error, 'change the sign-in settings'));
    }

    this.focusNotice();
  }

  private adopt(settings: SignInSettings): void {
    this.saved.set(settings);
    this.form.set(formOf(settings));
    this.errors.set({});
  }

  private focusNotice(): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('.notices h2')?.focus(), { injector: this.injector });
  }
}
~~~~

In `client/src/app/admin/admin.routes.ts`, replace:

~~~~ts
  { path: 'users/:userName', loadComponent: () => import('./user-page').then((m) => m.UserPage), canActivate: [adminGuard], title: 'Account' },
  { path: 'lookups', pathMatch: 'full', redirectTo: 'lookups/system-classes' },
~~~~

with:

~~~~ts
  { path: 'users/:userName', loadComponent: () => import('./user-page').then((m) => m.UserPage), canActivate: [adminGuard], title: 'Account' },
  {
    path: 'sign-in',
    loadComponent: () => import('./sign-in-page').then((m) => m.SignInPage),
    canActivate: [adminGuard],
    canDeactivate: [unsavedChangesGuard],
    title: 'Sign-in',
  },
  { path: 'lookups', pathMatch: 'full', redirectTo: 'lookups/system-classes' },
~~~~

In `client/src/app/admin/admin-icon.ts`, replace:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type AdminIconName = 'at' | 'globe' | 'grip' | 'lookup' | 'org' | 'userplus' | 'users' | 'userx';

/**
~~~~

with:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type AdminIconName = 'at' | 'door' | 'globe' | 'grip' | 'lookup' | 'org' | 'userplus' | 'users' | 'userx';

/**
~~~~

In `client/src/app/admin/admin-icon.ts`, replace:

~~~~ts
        @case ('at') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M16 8v5a2.5 2.5 0 0 0 5 0v-1a9 9 0 1 0-3.5 7.1"/> }
        @case ('globe') { <svg:circle cx="12" cy="12" r="9"/><svg:path d="M3 12h18M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.5 5.6 12 3z"/> }
~~~~

with:

~~~~ts
        @case ('at') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M16 8v5a2.5 2.5 0 0 0 5 0v-1a9 9 0 1 0-3.5 7.1"/> }
        @case ('door') { <svg:path d="M14 4h5v16h-5"/><svg:path d="M3 12h11M10 8l4 4-4 4"/> }
        @case ('globe') { <svg:circle cx="12" cy="12" r="9"/><svg:path d="M3 12h18M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.5 5.6 12 3z"/> }
~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
import { type Fact, OverviewRow, type Row } from './overview-row';

interface Group {
~~~~

with:

~~~~ts
import { type Fact, OverviewRow, type Row } from './overview-row';
import { MODE_NAMES, momentWords } from './sign-in-words';

interface Group {
~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
          @if (isAdmin()) {
            <p class="page-sub">Accounts, the lists and templates records are built from, the organization’s own settings, and the daily reminders. Each page saves on its own, and every change goes in the audit log.</p>
          }
~~~~

with:

~~~~ts
          @if (isAdmin()) {
            <p class="page-sub">Accounts and how people sign in, the lists and templates records are built from, the organization’s own settings, and the daily reminders. Each page saves on its own, and every change goes in the audit log.</p>
          }
~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
            <span>{{ administratorsLine() }}</span>
            <span>7 pages</span>
          </div>
~~~~

with:

~~~~ts
            <span>{{ administratorsLine() }}</span>
            <span>8 pages</span>
          </div>
~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
      : [];
    const run = o?.reminders.status.lastRun;
~~~~

with:

~~~~ts
      : [];
    const signIn: Fact[] = o
      ? [
          { label: 'Mode', value: MODE_NAMES[o.signIn.mode], kind: 'txt', tone: o.signIn.mode === 'local' ? undefined : 'on' },
          { label: 'Linked to Microsoft', value: String(o.signIn.linked), small: `of ${o.signIn.active}` },
          ...(o.signIn.lastMicrosoftSignIn ? [{ label: 'Last Microsoft sign-in', value: momentWords(o.signIn.lastMicrosoftSignIn.at, now).replace(',', ''), kind: 'txt' as const }] : []),
        ]
      : [];
    const run = o?.reminders.status.lastRun;
~~~~

In `client/src/app/admin/admin-overview-page.ts`, replace:

~~~~ts
        title: 'People',
        purpose: 'Who can sign in, and what each person can do',
        rows: [{ title: 'Users', link: '/admin/users', icon: { admin: 'users' }, purpose: 'Create accounts, set each person’s role, reset passwords, and deactivate people who leave.', changed: line(o?.users.lastChange ?? null), facts: users }],
      },
~~~~

with:

~~~~ts
        title: 'People',
        purpose: 'Who can sign in, how they sign in, and what each person can do',
        rows: [
          {
            title: 'Users',
            link: '/admin/users',
            icon: { admin: 'users' },
            purpose: 'Create accounts, set each person’s role, reset passwords, see who is linked to Microsoft, and deactivate people who leave.',
            changed: line(o?.users.lastChange ?? null),
            facts: users,
          },
          {
            title: 'Sign-in',
            link: '/admin/sign-in',
            icon: { admin: 'door' },
            purpose: 'Whether people sign in with a VITALS password, their Microsoft account, or both; the Entra app VITALS uses; and which groups may sign in.',
            changed: line(o?.signIn.lastChange ?? null),
            facts: signIn,
          },
        ],
      },
~~~~


- [ ] **Step 4: Run the client's tests, lint and build**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  1062 passed (1062)
All files pass linting.
                    | Initial total          | 536.41 kB
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/api/types.ts client/src/app/admin
git commit -q -F - <<'EOF'
feat(client): the Admin Sign-in page: the mode plates, Microsoft Entra ID, allowed groups, the test, the status plate; Sign-in on the overview

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: Users and Microsoft

Decision 173. The Users list's Microsoft column and filter, an account's Microsoft sign-in panel with its link history, Unlink, and Recent activity's words.

**Files:**
- Create: `client/src/app/admin/unlink-dialog.ts`, `client/src/app/admin/microsoft-patch.ts`, `client/src/app/admin/microsoft-panel.ts`
- Modify: `client/src/app/admin/users-words.ts`, `activity-words.ts`, `accounts.service.ts`, `user-page.ts`, `user-page.html`, `users-page.ts`, `users-page.html` (all in `client/src/app/admin/`)
- Test: `client/src/app/admin/testing.ts`, `users-words.spec.ts`, `activity-words.spec.ts`, `users-page.spec.ts`, `user-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

The accounts in the tests no longer say how they last signed in unless a test says so, and the account page's plate has three cells.

In `client/src/app/admin/testing.ts`, replace:

~~~~ts
    microsoft: null,
    lastSignInWith: 'password',
    unlinked: null,
~~~~

with:

~~~~ts
    microsoft: null,
    lastSignInWith: null,
    unlinked: null,
~~~~

In `client/src/app/admin/users-words.spec.ts`, replace:

~~~~ts
import { ACCOUNTS, NOW, account, at, danaDetail } from './testing';
import { createdWords, firstName, passwordWords, recordsWords, roleOf, roleText, rolesFor, seenWords, statusWords, suggestionWords } from './users-words';

describe('the accounts’ words', () => {
~~~~

with:

~~~~ts
import { ACCOUNTS, NOW, account, at, danaDetail } from './testing';
import { createdWords, firstName, linkEventWords, microsoftLead, microsoftWords, passwordWords, recordsWords, roleOf, roleText, rolesFor, seenWords, signsInWith, statusWords, suggestionWords } from './users-words';

describe('the accounts’ words', () => {
~~~~

In `client/src/app/admin/users-words.spec.ts`, replace:

~~~~ts
    expect(createdWords(null, 'u-marcus')).toBe('Before VITALS kept a history');
  });
});
~~~~

with:

~~~~ts
    expect(createdWords(null, 'u-marcus')).toBe('Before VITALS kept a history');
  });
});

describe('the Microsoft link’s words', () => {
  const link = { email: 'dana.whitfield@riverton.example', objectId: '8c1f0e5a-3d27-4b91-a6e4-0f2c7d9b51e8', linkedAt: at(9, 14, 9, 2) };
  const microsoft = (mode: 'local' | 'hybrid' | 'sso' = 'hybrid') => ({ mode, tenantName: 'Riverton County', lastSignInAt: null, history: [] });

  it('says how someone last signed in, once VITALS knows', () => {
    expect(seenWords(account({ lastSignInAt: at(10, 2, 16, 38), lastSignInWith: 'microsoft' }), NOW)).toEqual({ main: 'Yesterday, 16:38', sub: 'With Microsoft' });
    expect(seenWords(account({ lastSignInAt: at(9, 24, 12, 0), lastSignInWith: 'password' }), NOW)).toEqual({ main: 'Sep 24, 2026', sub: 'With a password' });
  });

  it('says each account’s link in the Users list', () => {
    expect(microsoftWords(account({ microsoft: link }), 'u-marcus', NOW)).toEqual({ kind: 'on', label: 'Linked', sub: 'Since Sep 14' });
    expect(microsoftWords(ACCOUNTS[4]!, 'u-marcus', NOW)).toEqual({ kind: 'no', label: 'Can’t link', sub: 'No email to match' });
    expect(microsoftWords(ACCOUNTS[0]!, 'u-marcus', NOW)).toEqual({ kind: 'off', label: 'Not linked', sub: 'Deactivated' });
    expect(microsoftWords(account({ unlinked: { at: at(10, 3, 14, 36), byId: 'u-marcus', byName: 'Marcus Lee' } }), 'u-marcus', NOW)).toEqual({ kind: 'off', label: 'Not linked', sub: 'Unlinked today by you' });
    expect(microsoftWords(account(), 'u-marcus', NOW)).toEqual({ kind: 'off', label: 'Not linked', sub: 'Links at first sign-in' });
  });

  it('says how each person signs in, by mode', () => {
    const linked = danaDetail({ user: account({ microsoft: link }), microsoft: microsoft('sso') });
    const admin = danaDetail({ user: ACCOUNTS[3]!, microsoft: microsoft('sso') });
    const rob = danaDetail({ user: ACCOUNTS[4]!, microsoft: microsoft('sso') });

    expect(signsInWith(danaDetail({ microsoft: microsoft('local') }))).toBe('A password only');
    expect(signsInWith(danaDetail({ microsoft: microsoft('hybrid') }))).toBe('Microsoft or a password');
    expect(signsInWith(danaDetail({ user: ACCOUNTS[4]!, microsoft: microsoft('hybrid') }))).toBe('A password only');
    expect(signsInWith(linked)).toBe('Microsoft');
    expect(signsInWith(admin)).toBe('Microsoft, or a password from the small link');
    expect(signsInWith(rob)).toBe('Nothing, until the account has an email');
  });

  it('says what the account page’s lead says, and each entry of the link history', () => {
    const dana = danaDetail({ user: account({ microsoft: link }), microsoft: microsoft() });
    const unlinked = danaDetail({ user: account({ unlinked: { at: at(10, 3, 14, 36), byId: 'u-marcus', byName: 'Marcus Lee' } }), microsoft: microsoft() });
    const lead = (detail: ReturnType<typeof danaDetail>) => {
      const words = microsoftLead(detail, 'u-marcus', NOW);
      return `${words.main}${words.email ?? ''}${words.tail} / ${words.small}`;
    };

    expect(lead(dana)).toBe('Linked to Microsoft as dana.whitfield@riverton.example on Sep 14, 2026. / Later sign-ins match on the link, not the email, so a changed email doesn’t break it.');
    expect(lead(unlinked)).toBe('Not linked. Unlinked today at 14:36 by you. / Dana links again at the next Microsoft sign-in, to the Microsoft account whose email is dana.whitfield@riverton.example.');
    expect(lead(danaDetail({ user: ACCOUNTS[4]!, microsoft: microsoft('sso') }))).toBe('Not linked, and can’t be yet. / Sign-in is SSO only, so Rob can’t sign in with Microsoft until the account has an email.');

    const base = { at: at(9, 14, 9, 2), byId: 'u-dana', byName: 'Dana Whitfield', email: link.email, objectId: link.objectId, reason: null, linkedObjectId: null };
    expect(linkEventWords({ ...base, kind: 'linked' }, dana.user, 'u-marcus')).toEqual({ kind: 'link', label: 'Linked', what: 'At Dana’s first Microsoft sign-in, matched by email', about: 'dana.whitfield@riverton.example · object ID 8c1f0e5a…' });
    expect(linkEventWords({ ...base, kind: 'linked' }, dana.user, 'u-dana').what).toBe('At your first Microsoft sign-in, matched by email');
    expect(linkEventWords({ ...base, kind: 'unlinked', byId: 'u-marcus', byName: 'Marcus Lee' }, dana.user, 'u-marcus').what).toBe('By you. Dana links again at the next Microsoft sign-in.');
    expect(linkEventWords({ ...base, kind: 'refused', byId: null, byName: 'Microsoft sign-in', reason: 'deactivated' }, dana.user, 'u-marcus').what).toBe('Microsoft signed in as Dana, and VITALS refused: the account is deactivated.');
    expect(linkEventWords({ ...base, kind: 'refused', byId: null, byName: 'Microsoft sign-in', reason: 'notInGroup' }, dana.user, 'u-marcus').what).toBe('Dana’s Microsoft account isn’t in an allowed group.');
    expect(linkEventWords({ ...base, kind: 'refused', byId: null, byName: 'Microsoft sign-in', reason: 'tooManyGroups' }, dana.user, 'u-marcus').what).toBe('Dana’s Microsoft account is in too many groups for VITALS to check.');
  });
});
~~~~

In `client/src/app/admin/activity-words.spec.ts`, replace:

~~~~ts
  });

  it('puts the changes under the reader’s days', () => {
~~~~

with:

~~~~ts
  });

  it('says linking, unlinking and break-glass sign-ins, and links the Sign-in settings', () => {
    const base = { at: at(10, 3, 8, 20), record: null };

    expect(activityRow({ ...base, action: 'link', entityType: 'User', subject: 'Dana Whitfield', subjectKey: 'dwhitfield', detail: 'dana.whitfield@riverton.example' })).toMatchObject({ event: 'Linked to Microsoft', tone: 'create', kind: 'Account', link: ['/admin/users', 'dwhitfield'], note: 'dana.whitfield@riverton.example' });
    expect(activityRow({ ...base, action: 'unlink', entityType: 'User', subject: 'Dana Whitfield', subjectKey: 'dwhitfield', detail: 'dana.whitfield@riverton.example' })).toMatchObject({ event: 'Unlinked from Microsoft', tone: 'update' });
    expect(activityRow({ ...base, action: 'signIn', entityType: 'User', subject: 'Marcus Lee', subjectKey: 'mlee', detail: null })).toMatchObject({ event: 'Signed in with a password', tone: 'reveal' });
    expect(activityRow({ ...base, action: 'update', entityType: 'Setting', subject: 'Sign-in settings', subjectKey: 'SignIn', detail: null })).toMatchObject({ kind: 'Sign-in settings', link: ['/admin/sign-in'] });
  });

  it('puts the changes under the reader’s days', () => {
~~~~

In `client/src/app/admin/users-page.spec.ts`, replace:

~~~~ts
import { supportDialogs, words } from '../testing';
import { ACCOUNTS, MARCUS, NOW, account, userList } from './testing';
import { UsersPage } from './users-page';
~~~~

with:

~~~~ts
import { supportDialogs, words } from '../testing';
import { ACCOUNTS, MARCUS, NOW, account, at, userList } from './testing';
import { UsersPage } from './users-page';
~~~~

In `client/src/app/admin/users-page.spec.ts`, replace:

~~~~ts
  });
});
~~~~

with:

~~~~ts
  });

  describe('with Microsoft sign-in', () => {
    const LINKED: UserList['items'] = [
      ACCOUNTS[0]!,
      account({ microsoft: { email: 'dana.whitfield@riverton.example', objectId: '8c1f0e5a-3d27-4b91-a6e4-0f2c7d9b51e8', linkedAt: at(9, 14, 9, 2) }, lastSignInWith: 'microsoft' }),
      { ...ACCOUNTS[2]!, unlinked: { at: at(10, 3, 14, 36), byId: 'u-marcus', byName: 'Marcus Lee' } },
      { ...ACCOUNTS[3]!, lastSignInWith: 'password' },
      ACCOUNTS[4]!,
    ];

    function hybrid(items = LINKED): UserList {
      return userList(items, { signInMode: 'hybrid', counts: { ...userList().counts, linked: 7 } });
    }

    it('says who is linked to Microsoft, how each last signed in, and how people sign in now', async () => {
      const { page } = await render(hybrid());

      expect(words(page.querySelector('.page-sub'))).toBe('Everyone who can sign in to VITALS, what each person can do, and whose account is linked to Microsoft.');
      expect(page.querySelector('.page-head .actions a')!.getAttribute('href')).toBe('/admin/sign-in');
      expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Accounts register Sign-in: Hybrid, Microsoft or a password 7 of 11 active accounts linked to Microsoft');
      expect([...page.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Role', 'Name', 'Email', 'Microsoft', 'Status', 'Last sign-in']);
      expect([...page.querySelectorAll('tbody .col-ms')].map((td) => words(td))).toEqual([
        'Not linked Deactivated',
        'Linked Since Sep 14',
        'Not linked Unlinked today by you',
        'Not linked Links at first sign-in',
        'Can’t link No email to match',
      ]);
      expect(words(page.querySelectorAll('tbody tr')[1]!.querySelector('.col-seen'))).toBe('Yesterday, 09:14 With Microsoft');
      expect(words(page.querySelectorAll('tbody tr')[3]!.querySelector('.col-seen'))).toBe('Today, 08:12 With a password');
      expect(words(page.querySelectorAll('tbody tr')[4]!.querySelector('.col-email'))).toBe('No email Only mine and Microsoft sign-in are off for Rob');
    });

    it('filters by the Microsoft link, and starts filtered when the address asks', async () => {
      const { fixture, page } = await render(hybrid());

      const select = page.querySelector<HTMLSelectElement>('#f-ms')!;
      select.value = 'notLinked';
      select.dispatchEvent(new Event('change'));
      TestBed.tick();
      const filtered = listRequest();
      expect(filtered.request.params.get('microsoft')).toBe('notLinked');
      filtered.flush(hybrid([ACCOUNTS[2]!]));
      await settle();
      await fixture.whenStable();

      expect(words(page.querySelector('.reg__status [role="status"]'))).toBe('1 account matches these filters. Each links at its first Microsoft sign-in, if its email matches.');
      expect(words(page.querySelector('.fmore .count'))).toBe('1');

      const asked = TestBed.createComponent(UsersPage);
      asked.componentRef.setInput('microsoft', 'notLinked');
      TestBed.tick();
      const fromAddress = listRequest();
      expect(fromAddress.request.params.get('microsoft')).toBe('notLinked');
      fromAddress.flush(hybrid([ACCOUNTS[2]!]));
    });

    it('leaves the Microsoft column out while sign-in is local and nobody is linked', async () => {
      const { page } = await render();

      expect(page.querySelector('#f-ms')).toBeNull();
      expect([...page.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Role', 'Name', 'Email', 'Status', 'Last sign-in']);
    });
  });
});
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
import { supportDialogs, words } from '../testing';
import { ACCOUNTS, MARCUS, NOW, account, danaActivity, danaDetail } from './testing';
import { UserPage } from './user-page';
~~~~

with:

~~~~ts
import { supportDialogs, words } from '../testing';
import { ACCOUNTS, MARCUS, NOW, account, at, danaActivity, danaDetail } from './testing';
import { UserPage } from './user-page';
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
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
~~~~

with:

~~~~ts
    expect(words(page.querySelector('.aliases'))).toBe('Signs in as dwhitfield . Role: Editor, also Reader.');
    expect(cells(page)).toEqual(['Email dana.whitfield@riverton.example Used by Only mine', 'Status Active', 'Last sign-in Yesterday, 09:14 Oct 2, 2026']);
    expect(page.querySelector('.notice, .arch')).toBeNull();
    expect(page.querySelector('app-microsoft-panel')).toBeNull();
    expect(TestBed.inject(Title).getTitle()).toBe('Dana Whitfield · Users · VITALS');
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
    expect(cells(page)[0]).toBe('Email No email Only mine is off');
    expect(cells(page)[3]).toBe('Records with this email None: there’s no email to match');
    expect(words(page.querySelector('.pempty'))).toBe('0 No changes yet Rob hasn’t changed anything in VITALS.');
~~~~

with:

~~~~ts
    expect(cells(page)[0]).toBe('Email No email Only mine is off');
    expect(words(page.querySelector('.pempty'))).toBe('0 No changes yet Rob hasn’t changed anything in VITALS.');
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
    expect(cells(page)[2]).toBe('Last sign-in Never');
    expect(cells(page)[3]).toBe('Records with this email None');
  });
~~~~

with:

~~~~ts
    expect(cells(page)[2]).toBe('Last sign-in Never');
  });
~~~~

In `client/src/app/admin/user-page.spec.ts`, replace:

~~~~ts
  });
});
~~~~

with:

~~~~ts
  });

  describe('Microsoft sign-in', () => {
    const plateCells = (page: HTMLElement) => [...page.querySelectorAll('.uplate .plate__grid .cell')].map((cell) => words(cell));
    const linked = { email: 'dana.whitfield@riverton.example', objectId: '8c1f0e5a-3d27-4b91-a6e4-0f2c7d9b51e8', linkedAt: at(9, 14, 9, 2) };

    function dana(overrides: Partial<UserDetail['microsoft']> = {}, user: Partial<UserDetail['user']> = {}): UserDetail {
      return danaDetail({
        user: account({ microsoft: linked, lastSignInAt: at(10, 2, 9, 14), lastSignInWith: 'microsoft', ...user }),
        microsoft: {
          mode: 'hybrid',
          tenantName: 'Riverton County',
          lastSignInAt: at(10, 2, 9, 14),
          history: [{ at: at(9, 14, 9, 2), kind: 'linked', byId: 'u-dana', byName: 'Dana Whitfield', email: linked.email, objectId: linked.objectId, reason: null, linkedObjectId: null }],
          ...overrides,
        },
      });
    }

    it('shows the link as two jacks and a cord, when it was made, and the link history', async () => {
      const { page } = await open('dwhitfield', dana());

      expect(words(page.querySelector('.aliases'))).toBe('Signs in as dwhitfield or with Microsoft . Role: Editor, also Reader.');
      expect(plateCells(page)).toEqual(['Email dana.whitfield@riverton.example Used by Only mine, and to link Microsoft', 'Status Active', 'Last sign-in Yesterday, 09:14 With Microsoft']);
      const panel = page.querySelector('app-microsoft-panel')!;
      expect(words(panel.querySelector('.panel__head'))).toBe('Microsoft sign-in Linked');
      expect(words(panel.querySelector('.mslink__lead'))).toBe('Linked to Microsoft as dana.whitfield@riverton.example on Sep 14, 2026. Later sign-ins match on the link, not the email, so a changed email doesn’t break it.');
      expect([...panel.querySelectorAll('.jack')].map((j) => words(j))).toEqual([
        'VITALS account Editor dwhitfield dana.whitfield@riverton.example',
        'Microsoft Riverton County dana.whitfield@riverton.example Object ID 8c1f0e5a-3d27-4b91-a6e4-0f2c7d9b51e8',
      ]);
      expect(words(panel.querySelector('.cord'))).toBe('Linked');
      expect([...panel.querySelectorAll('.mslink__facts .cell')].map((c) => words(c))).toEqual([
        'Linked Sep 14, 2026, 09:02 At the first Microsoft sign-in',
        'Last Microsoft sign-in Yesterday, 09:14',
        'Signs in with Microsoft or a password Sign-in is Hybrid · Sign-in settings',
      ]);
      expect([...panel.querySelectorAll('.lhist li')].map((li) => words(li))).toEqual(['Sep 14, 09:02 Linked At Dana’s first Microsoft sign-in, matched by email dana.whitfield@riverton.example · object ID 8c1f0e5a…']);
      expect(words(panel.querySelector('.panel__foot'))).toBe('Linking and unlinking go in the audit log. Unlinking doesn’t sign Dana out. Unlink');
    });

    it('says why an account without an email can’t link, and one with an email links at its first Microsoft sign-in', async () => {
      const rob = { ...dana({ history: [], lastSignInAt: null }), user: { ...ACCOUNTS[4]!, lastSignInWith: 'password' as const } };
      const { page: robs } = await open('rtanaka', rob, { '/api/v1/users/u-rob/suggested-email': { email: null, records: [] }, activity: [] });

      const panel = robs.querySelector('app-microsoft-panel')!;
      expect(words(panel.querySelector('.panel__head'))).toBe('Microsoft sign-in Can’t link');
      expect(words(panel.querySelector('.mslink__lead'))).toBe('Not linked, and can’t be yet. Rob signs in with a password while sign-in is Hybrid. In SSO only, Rob couldn’t sign in at all.');
      expect(words(panel.querySelectorAll('.jack')[1])).toBe('Microsoft Can’t link A Microsoft sign-in is matched to an account by email, and Rob’s account has none. Add Rob’s email');
      expect(words(panel.querySelector('.lhist'))).toBe('— Nothing yet With no email, there’s nothing for Microsoft to match.');
      expect(plateCells(robs)[0]).toBe('Email No email Only mine and Microsoft sign-in are off');
    });

    it('says when an account isn’t linked yet', async () => {
      const grace = { ...dana({ history: [], lastSignInAt: null }), user: account({ id: 'u-grace', userName: 'gliu', displayName: 'Grace Liu', email: 'grace.liu@riverton.example', lastSignInAt: null }) };
      const { page } = await open('gliu', grace, { activity: [] });

      const panel = page.querySelector('app-microsoft-panel')!;
      expect(words(panel.querySelector('.mslink__lead'))).toBe('Not linked yet. It links at Grace’s first Microsoft sign-in. Grace hasn’t signed in yet.');
      expect(words(panel.querySelectorAll('.jack')[1])).toBe('Microsoft Not linked yet Links at Grace’s first Microsoft sign-in whose email is grace.liu@riverton.example .');
      expect(panel.querySelector('.panel__foot button')).toBeNull();
    });

    it('warns when a different Microsoft account tried, and unlinks after saying what that does', async () => {
      const refused = { at: at(10, 3, 8, 55), kind: 'refused' as const, byId: null, byName: 'Microsoft sign-in', email: 'dana.whitfield@riverton.example', objectId: '2b9d6a1f-0000-4000-8000-000000000000', reason: 'linkedElsewhere' as const, linkedObjectId: linked.objectId };
      const detail = dana({ history: [refused, ...dana().microsoft.history] });
      const { fixture, page } = await open('dwhitfield', detail);
      const toast = vi.spyOn(TestBed.inject(ToastService), 'show');

      const notice = page.querySelector('app-microsoft-panel .notice')!;
      expect(words(notice.querySelector('h2'))).toBe('A different Microsoft account tried to sign in as Dana today');
      expect(words(notice.querySelector('p'))).toBe(
        'At 08:55, Microsoft signed someone in as dana.whitfield@riverton.example with a new object ID, and VITALS refused, because this account is linked to another one. If Dana’s Microsoft account was replaced, unlink the old one: the new one links at Dana’s next sign-in. If not, ask whoever runs Entra about the new account.',
      );
      expect(words(page.querySelectorAll('.lhist li')[0])).toBe('Today, 08:55 Refused A different Microsoft account tried to sign in as Dana. This account is linked to object ID 8c1f0e5a… dana.whitfield@riverton.example · object ID 2b9d6a1f…');

      [...notice.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Unlink Dana')!.click();
      await fixture.whenStable();
      const dialog = page.querySelector('app-unlink-dialog dialog')!;
      expect(words(dialog.querySelector('h2'))).toBe('Unlink Dana from Microsoft?');
      expect(words(dialog.querySelector('.modal__lede'))).toBe('Dana Whitfield’s VITALS account stops being tied to the Microsoft account dana.whitfield@riverton.example .');
      expect([...dialog.querySelectorAll('.whatlist li')].map((li) => words(li))).toEqual([
        'Dana links again at the next Microsoft sign-in , to whichever Microsoft account has the email dana.whitfield@riverton.example. Use this when that account was replaced, or linked by mistake.',
        'Dana stays signed in. To shut Dana out, deactivate the account instead.',
        'Sign-in is Hybrid, so Dana can still use a VITALS password meanwhile.',
        'The unlink goes in the audit log under your name.',
      ]);

      [...dialog.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === 'Unlink Dana')!.click();
      http.expectOne({ method: 'DELETE', url: '/api/v1/users/u-dana/microsoft-link' }).flush(account({ microsoft: null }));
      await settle();
      http.expectOne('/api/v1/users/by-name/dwhitfield').flush(dana({}, { microsoft: null }));
      http.expectOne((r) => r.url === '/api/v1/users/u-dana/activity').flush(danaActivity());
      await fixture.whenStable();

      expect(toast).toHaveBeenCalledWith('Dana Whitfield is unlinked from Microsoft. The next Microsoft sign-in links again.');
      expect(page.querySelector('app-unlink-dialog')).toBeNull();
      expect(words(page.querySelector('app-microsoft-panel .panel__head'))).toBe('Microsoft sign-in Not linked');
    });
  });
});
~~~~


- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include 'src/app/admin/user*.spec.ts' 2>&1 | grep -oE "TS[0-9]+: [^[]+" | sort -u | head -3)
~~~~

Expected:

~~~~text
TS2305: Module '"./users-words"' has no exported member 'linkEventWords'. 
TS2305: Module '"./users-words"' has no exported member 'microsoftLead'. 
TS2305: Module '"./users-words"' has no exported member 'microsoftWords'.
~~~~

- [ ] **Step 3: The column, the panel and Unlink**

In `client/src/app/admin/users-words.ts`, replace:

~~~~ts
import type { SuggestedEmail, UserChange, UserDetail, UserRecord, UserSummary } from '../api/types';
import { type Role, daysBefore, dayWords, highestRole, listed, longDate, timeOf, who } from './admin-words';
~~~~

with:

~~~~ts
import type { AuthMode, MicrosoftLinkEvent, SuggestedEmail, UserChange, UserDetail, UserRecord, UserSummary } from '../api/types';
import { type Role, daysBefore, dayWords, highestRole, listed, longDate, timeOf, who } from './admin-words';
~~~~

In `client/src/app/admin/users-words.ts`, replace:

~~~~ts
}

/** Last sign-in, as the register says it: "Today, 08:12" over "Oct 3, 2026"; "Sep 24, 2026" over "9 days ago"; "Never" over when it was created. */
export function seenWords(user: Pick<UserSummary, 'lastSignInAt' | 'created'>, now: Date): { readonly main: string; readonly sub: string } {
  if (!user.lastSignInAt) {
~~~~

with:

~~~~ts
}

/**
 * Last sign-in, as the register says it: "Today, 08:12" over "Oct 3, 2026"; "Sep 24, 2026" over "9 days ago"; "Never"
 * over when it was created. Once VITALS knows how the person signed in, that is the second line ("With Microsoft").
 */
export function seenWords(user: Pick<UserSummary, 'lastSignInAt' | 'created' | 'lastSignInWith'>, now: Date): { readonly main: string; readonly sub: string } {
  if (!user.lastSignInAt) {
~~~~

In `client/src/app/admin/users-words.ts`, replace:

~~~~ts
  const days = daysBefore(at, now);
  if (days <= 1) {
    return { main: `${days === 0 ? 'Today' : 'Yesterday'}, ${timeOf(at)}`, sub: longDate(at) };
  }

  return { main: longDate(at), sub: `${days} days ago` };
}
~~~~

with:

~~~~ts
  const days = daysBefore(at, now);
  const how = user.lastSignInWith === 'microsoft' ? 'With Microsoft' : user.lastSignInWith === 'password' ? 'With a password' : null;
  if (days <= 1) {
    return { main: `${days === 0 ? 'Today' : 'Yesterday'}, ${timeOf(at)}`, sub: how ?? longDate(at) };
  }

  return { main: longDate(at), sub: how ?? `${days} days ago` };
}

/** The modes, as the account pages name them. */
const MODES: Readonly<Record<AuthMode, string>> = { local: 'Local', hybrid: 'Hybrid', sso: 'SSO only' };

/**
 * The Users list's Microsoft column (the SSO samples): linked since a day; can't link (no email to match); or not linked,
 * because the account is deactivated, was unlinked (when and by whom), or links at its first Microsoft sign-in.
 */
export function microsoftWords(user: Pick<UserSummary, 'microsoft' | 'email' | 'isActive' | 'unlinked'>, meId: string | undefined, now: Date): { readonly kind: 'on' | 'off' | 'no'; readonly label: string; readonly sub: string } {
  if (user.microsoft) {
    return { kind: 'on', label: 'Linked', sub: user.microsoft.linkedAt ? `Since ${dayWords(new Date(user.microsoft.linkedAt), now)}` : '' };
  }

  if (!user.email) {
    return { kind: 'no', label: 'Can’t link', sub: 'No email to match' };
  }

  if (!user.isActive) {
    return { kind: 'off', label: 'Not linked', sub: 'Deactivated' };
  }

  if (user.unlinked) {
    return { kind: 'off', label: 'Not linked', sub: `Unlinked ${dayWords(new Date(user.unlinked.at), now)} by ${who(user.unlinked, meId)}` };
  }

  return { kind: 'off', label: 'Not linked', sub: 'Links at first sign-in' };
}

/** The account page's Microsoft panel, in words: its lead, and how the person signs in now. */
export function microsoftLead(detail: UserDetail, meId: string | undefined, now: Date): { readonly main: string; readonly email: string | null; readonly tail: string; readonly small: string } {
  const user = detail.user;
  const first = firstName(user.displayName);
  const mode = detail.microsoft.mode;
  if (user.microsoft) {
    return {
      main: 'Linked to Microsoft as ',
      email: user.microsoft.email,
      tail: user.microsoft.linkedAt ? ` on ${longDate(new Date(user.microsoft.linkedAt))}.` : '.',
      small: 'Later sign-ins match on the link, not the email, so a changed email doesn’t break it.',
    };
  }

  if (!user.email) {
    return {
      main: 'Not linked, and can’t be yet.',
      email: null,
      tail: '',
      small: mode === 'sso' ? `Sign-in is SSO only, so ${first} can’t sign in with Microsoft until the account has an email.` : `${first} signs in with a password while sign-in is ${MODES[mode]}. In SSO only, ${first} couldn’t sign in at all.`,
    };
  }

  if (user.unlinked) {
    const at = new Date(user.unlinked.at);
    return {
      main: `Not linked. Unlinked ${dayWords(at, now)} at ${timeOf(at)} by ${who(user.unlinked, meId)}.`,
      email: null,
      tail: '',
      small: `${first} links again at the next Microsoft sign-in, to the Microsoft account whose email is ${user.email}.`,
    };
  }

  return {
    main: `Not linked yet. It links at ${first}’s first Microsoft sign-in.`,
    email: null,
    tail: '',
    small: user.lastSignInAt ? `${first} has only signed in with a password so far.` : `${first} hasn’t signed in yet.`,
  };
}

/** How the person can sign in now: "Microsoft or a password", "A password only", "Microsoft", … */
export function signsInWith(detail: UserDetail): string {
  const user = detail.user;
  const admin = roleOf(user) === 'Administrator';
  switch (detail.microsoft.mode) {
    case 'local':
      return 'A password only';
    case 'hybrid':
      return user.email || user.microsoft ? 'Microsoft or a password' : 'A password only';
    default:
      if (!user.email && !user.microsoft) {
        return admin ? 'A password, from the small link' : 'Nothing, until the account has an email';
      }

      return admin ? 'Microsoft, or a password from the small link' : 'Microsoft';
  }
}

/** One entry of the link history: what happened, in a sentence, and the Microsoft account it was about. */
export function linkEventWords(event: MicrosoftLinkEvent, user: UserSummary, meId: string | undefined): { readonly kind: 'link' | 'unlink' | 'fail'; readonly label: string; readonly what: string; readonly about: string } {
  const first = user.id === meId ? 'you' : firstName(user.displayName);
  const whose = user.id === meId ? 'your' : `${first}’s`;
  const object = event.objectId ? `object ID ${event.objectId.slice(0, 8)}…` : null;
  const about = [event.email, object].filter(Boolean).join(' · ');
  switch (event.kind) {
    case 'linked':
      return { kind: 'link', label: 'Linked', what: `At ${whose} first Microsoft sign-in, matched by email`, about };
    case 'unlinked':
      return { kind: 'unlink', label: 'Unlinked', what: `By ${who(event, meId)}. ${user.id === meId ? 'You link' : `${first} links`} again at the next Microsoft sign-in.`, about };
    default:
      switch (event.reason) {
        case 'linkedElsewhere':
          return { kind: 'fail', label: 'Refused', what: `A different Microsoft account tried to sign in as ${first}. This account is linked to object ID ${event.linkedObjectId?.slice(0, 8) ?? ''}…`, about };
        case 'deactivated':
          return { kind: 'fail', label: 'Refused', what: `Microsoft signed in as ${first}, and VITALS refused: the account is deactivated.`, about };
        case 'tooManyGroups':
          return { kind: 'fail', label: 'Refused', what: `${whose[0]!.toUpperCase()}${whose.slice(1)} Microsoft account is in too many groups for VITALS to check.`, about };
        default:
          return { kind: 'fail', label: 'Refused', what: `${whose[0]!.toUpperCase()}${whose.slice(1)} Microsoft account isn’t in an allowed group.`, about };
      }
  }
}
~~~~

In `client/src/app/admin/activity-words.ts`, replace:

~~~~ts
  'Reminders:SmtpPassword': { kind: 'Reminder settings', link: '/admin/reminders' },
};
~~~~

with:

~~~~ts
  'Reminders:SmtpPassword': { kind: 'Reminder settings', link: '/admin/reminders' },
  SignIn: { kind: 'Sign-in settings', link: '/admin/sign-in' },
  'SignIn:ClientSecret': { kind: 'Sign-in settings', link: '/admin/sign-in' },
};
~~~~

In `client/src/app/admin/activity-words.ts`, replace:

~~~~ts
      return { event: 'Published', tone: 'create' };
    default:
~~~~

with:

~~~~ts
      return { event: 'Published', tone: 'create' };
    case 'link':
      return { event: 'Linked to Microsoft', tone: 'create' };
    case 'unlink':
      return { event: 'Unlinked from Microsoft', tone: 'update' };
    case 'signIn':
      return { event: 'Signed in with a password', tone: 'reveal' };
    default:
~~~~

In `client/src/app/admin/accounts.service.ts`, replace:

~~~~ts
  }

  /** A new password VITALS makes, to show once; an answer without one is a failure (`NO_PASSWORD`). */
~~~~

with:

~~~~ts
  }

  /** Unlinks the account from its Microsoft identity (sub-project 6): it links again at its next Microsoft sign-in. */
  unlink(id: string): Promise<UserSummary> {
    return firstValueFrom(this.http.delete<UserSummary>(`${apiBase}/users/${id}/microsoft-link`));
  }

  /** A new password VITALS makes, to show once; an answer without one is a failure (`NO_PASSWORD`). */
~~~~

Create `client/src/app/admin/unlink-dialog.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, type ElementRef, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { UserDetail } from '../api/types';
import { Icon } from '../shared/icon';
import { actionFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { AccountsService } from './accounts.service';
import { firstName, roleOf } from './users-words';

/**
 * "Unlink Dana from Microsoft?" (the users sample's Unlink): what unlinking does (Dana links again at the next Microsoft
 * sign-in, to whichever Microsoft account has her email), what it doesn't (Dana stays signed in), how Dana signs in
 * meanwhile, and that it is audited. Unlink sends `DELETE users/{id}/microsoft-link`.
 */
@Component({
  selector: 'app-unlink-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="ul-title" (cancel)="cancel($event)" (close)="closed.emit()">
      <form novalidate (submit)="$event.preventDefault()">
        <div class="modal__head">
          <h2 id="ul-title">Unlink {{ first() }} from Microsoft?</h2>
          <button class="btn btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (problem(); as problem) {
            <div class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></div>
          }
          <p class="modal__lede">{{ user().displayName }}’s VITALS account stops being tied to the Microsoft account <span class="mono">{{ user().microsoft?.email }}</span>.</p>
          <ul class="whatlist">
            <li><app-icon name="link" /><span><b>{{ first() }} links again at the next Microsoft sign-in</b>, to whichever Microsoft account has the email {{ user().email }}. Use this when that account was replaced, or linked by mistake.</span></li>
            <li><app-icon name="clock" /><span>{{ first() }} stays signed in. To shut {{ first() }} out, deactivate the account instead.</span></li>
            <li><app-icon name="key" /><span>{{ meanwhile() }}</span></li>
            <li><app-icon name="history" /><span>The unlink goes in the audit log under your name.</span></li>
          </ul>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" data-cancel (click)="close()">Cancel</button>
          <button class="btn btn--danger" type="button" data-go [attr.aria-disabled]="busy() ? 'true' : null" (click)="unlink()">
            @if (busy()) {
              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Unlinking…
            } @else {
              <app-icon name="unlink" />Unlink {{ first() }}
            }
          </button>
        </div>
      </form>
    </dialog>
  `,
  styles: `
    .whatlist { display: flex; flex-direction: column; border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); }
    .whatlist li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-3); align-items: start; padding: var(--s-2) var(--s-3); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    .whatlist li:last-child { border-bottom: 0; }
    .whatlist li > :first-child { color: var(--c-steel); }
    .whatlist b { font-weight: 600; }
  `,
})
export class UnlinkDialog {
  private readonly accounts = inject(AccountsService);
  private readonly toasts = inject(ToastService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  readonly account = input.required<UserDetail>();

  /** The account was unlinked. */
  readonly unlinked = output();
  readonly closed = output();

  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly user = computed(() => this.account().user);
  protected readonly first = computed(() => firstName(this.user().displayName));

  /** How the person signs in until the next Microsoft sign-in links again. */
  protected readonly meanwhile = computed(() => {
    const first = this.first();
    switch (this.account().microsoft.mode) {
      case 'sso':
        return roleOf(this.user()) === 'Administrator'
          ? `Sign-in is SSO only, so ${first} can still use a VITALS password, from the small link.`
          : `Sign-in is SSO only, so ${first}’s next Microsoft sign-in links the account again straight away.`;
      case 'hybrid':
        return `Sign-in is Hybrid, so ${first} can still use a VITALS password meanwhile.`;
      default:
        return `Sign-in is Local, so ${first} uses a VITALS password until Microsoft sign-in is turned on.`;
    }
  });

  constructor() {
    afterNextRender(() => {
      this.dialog().nativeElement.showModal();
      this.dialog().nativeElement.querySelector<HTMLButtonElement>('[data-go]')?.focus();
    });
  }

  protected cancel(event: Event): void {
    if (this.busy()) {
      event.preventDefault();
    }
  }

  protected close(): void {
    if (!this.busy()) {
      this.dialog().nativeElement.close();
    }
  }

  protected async unlink(): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.problem.set(null);
    try {
      await this.accounts.unlink(this.user().id);
      this.toasts.show(`${this.user().displayName} is unlinked from Microsoft. The next Microsoft sign-in links again.`);
      this.unlinked.emit();
      this.busy.set(false);
      this.close();
    } catch (error) {
      this.problem.set(actionFailure(error, 'manage accounts'));
      this.busy.set(false);
    }
  }
}
~~~~

Create `client/src/app/admin/microsoft-patch.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { UserDetail } from '../api/types';
import { Icon } from '../shared/icon';
import { MicrosoftMark } from '../shared/microsoft-mark';
import { AdminIcon } from './admin-icon';
import { firstName, roleOf } from './users-words';

/**
 * The link on an account's page (the SSO samples): two jacks and the cord between them. The VITALS account on the left,
 * the Microsoft identity on the right; unlinked, the cord hangs loose and the right jack is an empty slot (amber, with
 * "Add …’s email", when there is no email to match).
 */
@Component({
  selector: 'app-microsoft-patch',
  imports: [AdminIcon, Icon, MicrosoftMark],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="patch">
      <div class="jack">
        <div class="jack__k"><span>VITALS account</span><span>{{ role() ?? 'No role' }}</span></div>
        <div class="jack__v">{{ user().userName }}</div>
        <div class="jack__sub">{{ user().email ?? 'No email' }}</div>
      </div>
      <div class="cord" [class.cord--open]="!user().microsoft" [class.cord--warn]="!user().microsoft && !user().email" aria-hidden="true">
        <span class="cord__plug"><app-icon name="link" /></span><span class="cord__lbl">{{ user().microsoft ? 'Linked' : user().email ? 'Not linked' : 'Can’t link' }}</span>
      </div>
      @if (user().microsoft; as link) {
        <div class="jack">
          <div class="jack__k"><app-microsoft-mark size="xs" /><span>Microsoft</span><span>{{ detail().microsoft.tenantName ?? '' }}</span></div>
          <div class="jack__v">{{ link.email }}</div>
          <div class="jack__sub">Object ID <span class="mono">{{ link.objectId }}</span></div>
        </div>
      } @else if (!user().email) {
        <div class="jack jack--empty jack--warn">
          <div class="jack__k"><app-microsoft-mark size="xs" /><span>Microsoft</span></div>
          <div class="jack__v jack__v--big">Can’t link</div>
          <div class="jack__sub">A Microsoft sign-in is matched to an account by email, and {{ first() }}’s account has none.</div>
          <div class="actions"><button class="btn btn--sm" type="button" (click)="addEmail.emit()"><app-admin-icon name="at" size="xs" />Add {{ first() }}’s email</button></div>
        </div>
      } @else {
        <div class="jack jack--empty">
          <div class="jack__k"><app-microsoft-mark size="xs" /><span>Microsoft</span></div>
          <div class="jack__v jack__v--big">Not linked yet</div>
          <div class="jack__sub">Links at {{ first() }}’s first Microsoft sign-in whose email is <span class="mono">{{ user().email }}</span>.</div>
        </div>
      }
    </div>
  `,
  styles: `
    :host { --cord-w: 132px; display: block; }
    .patch { display: grid; grid-template-columns: minmax(0, 1fr) var(--cord-w) minmax(0, 1fr); align-items: stretch; padding: var(--s-4) var(--s-5) var(--s-5); }
    .jack { display: flex; flex-direction: column; min-width: 0; border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); background: var(--c-raised); overflow: hidden; }
    .jack__k { display: flex; align-items: center; gap: var(--s-2); padding: var(--s-1) var(--s-3); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
    .jack__k span + span { margin-left: auto; color: var(--c-on-block-dim); }
    .jack__v { padding: var(--s-3) var(--s-3) var(--s-1); font: 500 var(--fs-mono)/1.45 var(--f-mono); color: var(--c-ink); overflow-wrap: anywhere; }
    .jack__v--big { font: 700 var(--fs-xl)/1.1 var(--f-label); }
    .jack__sub { padding: 0 var(--s-3) var(--s-3); font-size: var(--fs-xs); color: var(--c-steel); overflow-wrap: anywhere; }
    .jack--empty { border-style: dashed; border-color: var(--c-steel); background: transparent; }
    .jack--empty .jack__k { background: transparent; color: var(--c-steel); border-bottom: var(--line) dashed var(--c-steel); }
    .jack--empty .jack__v { color: var(--c-steel); }
    .jack--warn { border-color: var(--c-amber-line); background: var(--c-amber-soft); }
    .jack--warn .jack__k, .jack--warn .jack__v { color: var(--c-ink); }
    .jack .actions { padding: 0 var(--s-3) var(--s-3); }
    .cord { position: relative; display: grid; place-items: center; min-height: var(--spine-w); }
    .cord::before { content: ''; position: absolute; left: 0; right: 0; top: 50%; border-top: var(--line-3) solid var(--c-plate-edge); }
    .cord__plug { position: relative; z-index: 1; display: grid; place-items: center; width: var(--cls-md); height: var(--cls-md); background: var(--c-block); color: var(--c-on-block); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-1); }
    .cord__lbl { position: absolute; left: 0; right: 0; top: calc(50% + var(--cls-md) / 2 + var(--s-1)); text-align: center; font: 700 var(--fs-3xs)/1.3 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .cord--open::before { right: 50%; }
    .cord--open .cord__plug { background: var(--c-raised); color: var(--c-steel); border-style: dashed; border-color: var(--c-steel); }
    .cord--warn .cord__plug { background: var(--c-amber-soft); color: var(--c-ink); border-color: var(--c-amber-line); }
    @media (max-width: 760px) {
      .patch { grid-template-columns: minmax(0, 1fr); padding: var(--s-4); }
      .cord { min-height: calc(var(--spine-w) + var(--s-4)); justify-items: start; padding-left: var(--s-6); }
      .cord::before { left: calc(var(--s-6) + var(--cls-md) / 2); right: auto; top: 0; bottom: 0; border-top: 0; border-left: var(--line-3) solid var(--c-plate-edge); }
      .cord--open::before { bottom: 50%; }
      .cord__lbl { top: 50%; transform: translateY(-50%); left: calc(var(--s-6) + var(--cls-md) + var(--s-2)); text-align: left; }
    }
    @media (forced-colors: active) { .jack__k { border-right: var(--line) solid; } .cord::before { border-color: CanvasText; } }
  `,
})
export class MicrosoftPatch {
  readonly detail = input.required<UserDetail>();

  /** "Add …’s email". */
  readonly addEmail = output();

  protected readonly user = computed(() => this.detail().user);
  protected readonly first = computed(() => firstName(this.user().displayName));
  protected readonly role = computed(() => roleOf(this.user()));
}
~~~~

Create `client/src/app/admin/microsoft-panel.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { UserDetail } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { dayWords, longDate, timeOf } from './admin-words';
import { MicrosoftPatch } from './microsoft-patch';
import { MicrosoftTag } from './microsoft-tag';
import { MODE_NAMES, momentWords } from './sign-in-words';
import { firstName, linkEventWords, microsoftLead, signsInWith } from './users-words';

/**
 * An account's Microsoft sign-in (the SSO samples, users-linking.html): whether it is linked and to which Microsoft
 * account, drawn as two jacks and the cord between them (the VITALS account, the Microsoft identity, plugged together or
 * not); when it was linked, its last Microsoft sign-in and how the person signs in now; its link history (linking,
 * unlinking, refused Microsoft sign-ins that named it); a notice when a different Microsoft account tried it; and Unlink.
 */
@Component({
  selector: 'app-microsoft-panel',
  imports: [Icon, MicrosoftPatch, MicrosoftTag, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel mspanel" aria-labelledby="ms-t">
      <div class="panel__head">
        <h2 class="panel__title" id="ms-t" tabindex="-1">Microsoft sign-in</h2>
        <app-ms-tag [kind]="tag().kind" [label]="tag().label" />
      </div>
      @if (tried(); as event) {
        <div class="notice notice--warn notice--stack">
          <div class="notice__k"><span class="notice__slot" aria-hidden="true"><app-icon name="alert" /></span><span class="notice__small">Refused</span></div>
          <div class="notice__txt">
            <h2>A different Microsoft account tried to sign in as {{ first() }} {{ day(event.at) }}</h2>
            <p>
              At {{ time(event.at) }}, Microsoft signed someone in as <span class="mono">{{ event.email }}</span> with a new object ID, and VITALS refused, because this account is linked to another one.
              If {{ first() }}’s Microsoft account was replaced, unlink the old one: the new one links at {{ first() }}’s next sign-in. If not, ask whoever runs Entra about the new account.
            </p>
          </div>
          <div class="notice__act"><button class="btn btn--sm" type="button" (click)="unlink.emit()"><app-icon name="unlink" size="xs" />Unlink {{ first() }}</button></div>
        </div>
      }
      <p class="mslink__lead">{{ lead().main }}@if (lead().email; as email) {<span class="mono">{{ email }}</span>}{{ lead().tail }}<small>{{ lead().small }}</small></p>
      <app-microsoft-patch [detail]="detail()" (addEmail)="addEmail.emit()" />
      <dl class="plate__grid mslink__facts">
        <div class="cell"><dt class="label">Linked</dt><dd>@if (user().microsoft?.linkedAt; as at) {{{ linkedOn(at) }}<span class="cell-sub">At the first Microsoft sign-in</span>} @else {Not yet}</dd></div>
        <div class="cell"><dt class="label">Last Microsoft sign-in</dt><dd>{{ detail().microsoft.lastSignInAt ? moment(detail().microsoft.lastSignInAt!) : 'Never' }}</dd></div>
        <div class="cell"><dt class="label">Signs in with</dt><dd>{{ signsIn() }}<span class="cell-sub">Sign-in is {{ modeName() }} · <a routerLink="/admin/sign-in">Sign-in settings</a></span></dd></div>
      </dl>
      <div class="lhist__head"><h3 id="lh-t">Link history</h3><span>Linking, unlinking and refused Microsoft sign-ins for this account. All are in the audit log too.</span></div>
      <ul class="lhist" aria-labelledby="lh-t">
        @for (entry of history(); track $index) {
          <li><span class="lhist__when">{{ entry.when }}</span><span [class]="'ev ev--' + entry.kind">{{ entry.label }}</span><span class="lhist__what">{{ entry.what }}@if (entry.about) {<small class="mono">{{ entry.about }}</small>}</span></li>
        } @empty {
          <li><span class="lhist__when">—</span><span class="ev ev--next">Nothing yet</span><span class="lhist__what">{{ user().email ? first() + ' hasn’t signed in with Microsoft.' : 'With no email, there’s nothing for Microsoft to match.' }}</span></li>
        }
      </ul>
      <div class="panel__foot">
        <span>Linking and unlinking go in the audit log. Unlinking doesn’t sign {{ first() }} out.</span>
        @if (user().microsoft) {
          <button class="btn" type="button" (click)="unlink.emit()"><app-icon name="unlink" />Unlink</button>
        }
      </div>
    </section>
  `,
  styles: `
    :host { --lhist-when: 132px; --lhist-ev: 96px; display: block; }
    .mspanel .notice { margin: var(--s-4) var(--s-5) 0; }
    .notice--stack { grid-template-columns: auto minmax(0, 1fr); }
    .notice--stack .notice__act { grid-column: 1 / -1; justify-content: flex-start; border-top: var(--line) solid var(--c-hairline); }
    .mslink__lead { padding: var(--s-4) var(--s-5) 0; font-size: var(--fs-base); font-weight: 600; }
    .mslink__lead .mono { font-weight: 500; }
    .mslink__lead small { display: block; margin-top: var(--s-0); font-size: var(--fs-sm); color: var(--c-steel); font-weight: 400; }
    .mslink__facts { grid-template-columns: repeat(3, minmax(0, 1fr)); border-top: var(--line) solid var(--c-hairline); }
    .lhist__head { display: flex; align-items: baseline; gap: var(--s-2) var(--s-3); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-top: var(--line) solid var(--c-hairline); border-bottom: var(--line) solid var(--c-hairline); }
    .lhist__head h3 { font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .lhist__head span { font-size: var(--fs-xs); color: var(--c-steel); }
    .lhist li { display: grid; grid-template-columns: var(--lhist-when) var(--lhist-ev) minmax(0, 1fr); gap: var(--s-1) var(--s-3); align-items: baseline; padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    .lhist li:last-child { border-bottom: 0; }
    .lhist__when { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-steel); }
    .lhist__what small { display: block; color: var(--c-steel); font-size: var(--fs-xs); overflow-wrap: anywhere; }
    .ev { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .ev::before { content: ''; flex: none; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-ink); background: var(--c-ink); }
    .ev--link::before { background: var(--c-go); border-color: var(--c-go); }
    .ev--unlink::before, .ev--next::before { background: transparent; border-style: dashed; }
    .ev--fail::before { background: var(--c-red); border-color: var(--c-red); }
    @media (max-width: 760px) { .mslink__facts { grid-template-columns: minmax(0, 1fr); } }
    @media (max-width: 700px) { .lhist li { display: flex; flex-wrap: wrap; } .lhist__what { flex: 1 1 100%; } .mspanel .notice { margin: var(--s-3) var(--s-4) 0; } }
    @media (forced-colors: active) { .ev::before { forced-color-adjust: none; border-color: CanvasText; } }
  `,
})
export class MicrosoftPanel {
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);

  readonly detail = input.required<UserDetail>();

  /** Unlink, from the foot or the notice: the page asks first. */
  readonly unlink = output();
  /** "Add Rob’s email": the page opens Edit at the email. */
  readonly addEmail = output();

  protected readonly user = computed(() => this.detail().user);
  protected readonly first = computed(() => firstName(this.user().displayName));
  protected readonly modeName = computed(() => MODE_NAMES[this.detail().microsoft.mode]);
  protected readonly lead = computed(() => microsoftLead(this.detail(), this.auth.user()?.id, this.now()));
  protected readonly signsIn = computed(() => signsInWith(this.detail()));

  protected readonly tag = computed(() =>
    this.user().microsoft ? { kind: 'on' as const, label: 'Linked' } : this.user().email ? { kind: 'off' as const, label: 'Not linked' } : { kind: 'no' as const, label: 'Can’t link' },
  );

  protected readonly history = computed(() =>
    this.detail().microsoft.history.map((event) => ({ when: momentWords(event.at, this.now()), ...linkEventWords(event, this.user(), this.auth.user()?.id) })),
  );

  /** The newest entry, when it is a different Microsoft account refused while this one is linked. */
  protected readonly tried = computed(() => {
    const newest = this.detail().microsoft.history[0];
    return this.user().microsoft && newest?.kind === 'refused' && newest.reason === 'linkedElsewhere' ? newest : null;
  });

  protected day(at: string): string {
    return dayWords(new Date(at), this.now());
  }

  protected time(at: string): string {
    return timeOf(new Date(at));
  }

  protected linkedOn(at: string): string {
    return `${longDate(new Date(at))}, ${timeOf(new Date(at))}`;
  }

  protected moment(at: string): string {
    return momentWords(at, this.now());
  }
}
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
import { initials, ladder, listed, longDate, timeOf } from './admin-words';
import { UserDialog } from './user-dialog';
import { createdWords, firstName, passwordWords, recordsWords, roleOf, roleText, seenWords, statusWords, suggestionWords } from './users-words';

/**
~~~~

with:

~~~~ts
import { initials, ladder, listed, longDate, timeOf } from './admin-words';
import { MicrosoftPanel } from './microsoft-panel';
import { MicrosoftTag } from './microsoft-tag';
import { UnlinkDialog } from './unlink-dialog';
import { UserDialog } from './user-dialog';
import { createdWords, firstName, roleOf, roleText, seenWords, statusWords, suggestionWords } from './users-words';

/**
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
  selector: 'app-user-page',
  imports: [AccountActivity, AccountDialogs, AdminIcon, ChangePasswordDialog, Icon, RouterLink, UserDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

with:

~~~~ts
  selector: 'app-user-page',
  imports: [AccountActivity, AccountDialogs, AdminIcon, ChangePasswordDialog, Icon, MicrosoftPanel, MicrosoftTag, RouterLink, UnlinkDialog, UserDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
  /** The dialog open over the page, if any. */
  protected readonly open = signal<{ readonly kind: 'edit'; readonly focus: 'name' | 'email' } | { readonly kind: AccountDialogKind | 'password' } | null>(null);
  /** `?edit=email` was followed (once: the address is tidied straight after). */
~~~~

with:

~~~~ts
  /** The dialog open over the page, if any. */
  protected readonly open = signal<{ readonly kind: 'edit'; readonly focus: 'name' | 'email' } | { readonly kind: AccountDialogKind | 'password' | 'unlink' } | null>(null);
  /** `?edit=email` was followed (once: the address is tidied straight after). */
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
      seen: seenWords(user, now),
      records: recordsWords(account.records),
      password: passwordWords(account, me),
      created: createdWords(user.created, me),
~~~~

with:

~~~~ts
      seen: seenWords(user, now),
      created: createdWords(user.created, me),
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
  protected readonly initials = computed(() => initials(this.account()?.user.displayName ?? ''));
  protected readonly listed = listed;
~~~~

with:

~~~~ts
  protected readonly initials = computed(() => initials(this.account()?.user.displayName ?? ''));

  /** The Microsoft sign-in panel: while Microsoft sign-in is on, or when the account has a link or a history with Microsoft. */
  protected readonly showMicrosoft = computed(() => {
    const account = this.account();
    return !!account && (account.microsoft.mode !== 'local' || !!account.user.microsoft || account.microsoft.history.length > 0);
  });
  protected readonly listed = listed;
~~~~

In `client/src/app/admin/user-page.ts`, replace:

~~~~ts
  }

  protected passwordClosed(): void {
~~~~

with:

~~~~ts
  }

  /** Unlinked: the account reads again, and the focus goes to the panel's heading once the dialog is gone. */
  protected unlinked(): void {
    this.changed();
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#ms-t')?.focus(), { injector: this.injector });
  }

  protected passwordClosed(): void {
~~~~

In `client/src/app/admin/user-page.html`, replace:

~~~~html
          <h1 id="page-title" tabindex="-1" data-focus>{{ v.user.displayName }}</h1>
          <div class="aliases"><span>Signs in as</span><span class="alias">{{ v.user.userName }}</span>@if (you()) {<span class="youtag">You</span>}<span class="sr-only">. Role: {{ v.roleText }}.</span></div>
        </div>
~~~~

with:

~~~~html
          <h1 id="page-title" tabindex="-1" data-focus>{{ v.user.displayName }}</h1>
          <div class="aliases"><span>Signs in as</span><span class="alias">{{ v.user.userName }}</span>@if (v.user.microsoft) {<span>or with</span><app-ms-tag label="Microsoft" />}@if (you()) {<span class="youtag">You</span>}<span class="sr-only">. Role: {{ v.roleText }}.</span></div>
        </div>
~~~~

In `client/src/app/admin/user-page.html`, replace:

~~~~html
              @if (v.user.email) {
                <span class="uemail">{{ v.user.email }}</span><span class="cell-sub">Used by Only mine{{ v.role === 'Administrator' ? ' and test emails' : '' }}</span>
              } @else {
                <span class="stag stag--nomail"><span>No email</span></span><span class="cell-sub">Only mine is off</span>
              }
~~~~

with:

~~~~html
              @if (v.user.email) {
                <span class="uemail">{{ v.user.email }}</span><span class="cell-sub">Used by Only mine{{ v.role === 'Administrator' ? ' and test emails' : '' }}{{ showMicrosoft() ? ', and to link Microsoft' : '' }}</span>
              } @else {
                <span class="stag stag--nomail"><span>No email</span></span><span class="cell-sub">{{ showMicrosoft() ? 'Only mine and Microsoft sign-in are off' : 'Only mine is off' }}</span>
              }
~~~~

In `client/src/app/admin/user-page.html`, replace:

~~~~html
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
~~~~

with:

~~~~html
          </div>
        </dl>
~~~~

In `client/src/app/admin/user-page.html`, replace:

~~~~html
  </article>

  <app-account-activity [items]="activity.hasValue() ? activity.value() : undefined" [failure]="activityFailure()" [name]="v.user.displayName" [you]="you()" />
~~~~

with:

~~~~html
  </article>

  @if (showMicrosoft()) {
    <app-microsoft-panel [detail]="account()!" (unlink)="open.set({ kind: 'unlink' })" (addEmail)="open.set({ kind: 'edit', focus: 'email' })" />
  }

  <app-account-activity [items]="activity.hasValue() ? activity.value() : undefined" [failure]="activityFailure()" [name]="v.user.displayName" [you]="you()" />
~~~~

In `client/src/app/admin/user-page.html`, replace:

~~~~html
      <app-change-password-dialog (closed)="passwordClosed()" />
    } @else if (dialogKind(); as kind) {
~~~~

with:

~~~~html
      <app-change-password-dialog (closed)="passwordClosed()" />
    } @else if (open.kind === 'unlink') {
      <app-unlink-dialog [account]="account()!" (unlinked)="unlinked()" (closed)="dialogClosed()" />
    } @else if (dialogKind(); as kind) {
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
~~~~

with:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, linkedSignal, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
import { type Role, ROLES, count, ladder } from './admin-words';
import { UserDialog } from './user-dialog';
import { firstName, roleOf, roleText, seenWords, statusWords, suggestionWords } from './users-words';

/** The page sizes the register offers (the sample's Show). */
~~~~

with:

~~~~ts
import { type Role, ROLES, count, ladder } from './admin-words';
import { MicrosoftTag } from './microsoft-tag';
import { MODE_NAMES } from './sign-in-words';
import { UserDialog } from './user-dialog';
import { firstName, microsoftWords, roleOf, roleText, seenWords, statusWords, suggestionWords } from './users-words';

/** The page sizes the register offers (the sample's Show). */
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
type EmailFilter = '' | 'with' | 'without';

/** One account, ready to show. */
~~~~

with:

~~~~ts
type EmailFilter = '' | 'with' | 'without';
type MicrosoftFilter = '' | 'linked' | 'notLinked';

/** One account, ready to show. */
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
  readonly seen: ReturnType<typeof seenWords>;
}
~~~~

with:

~~~~ts
  readonly seen: ReturnType<typeof seenWords>;
  readonly microsoft: ReturnType<typeof microsoftWords>;
}
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
  selector: 'app-users-page',
  imports: [AdminIcon, Icon, Pager, RouterLink, UserDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './users-page.html',
  styles: `
    :host { --col-uemail: 280px; --col-ustatus: 168px; --col-useen: 156px; display: block; }
    .ureg .reg__filters { grid-template-columns: minmax(0, 2.2fr) auto minmax(0, 1fr) minmax(0, 1fr); }
    .reg__status .clear { margin-left: auto; }
~~~~

with:

~~~~ts
  selector: 'app-users-page',
  imports: [AdminIcon, Icon, MicrosoftTag, Pager, RouterLink, UserDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './users-page.html',
  styles: `
    :host { --col-uemail: 280px; --col-ustatus: 168px; --col-useen: 156px; --col-ums: 184px; display: block; }
    .ureg .reg__filters { grid-template-columns: minmax(0, 2.2fr) auto minmax(0, 1fr) minmax(0, 1fr); }
    .ureg.ureg--ms .reg__filters { grid-template-columns: minmax(0, 2fr) auto minmax(0, 1fr) minmax(0, 1fr) minmax(0, 1fr); }
    .rtab col.c-ms { width: var(--col-ums); }
    .reg__status .clear { margin-left: auto; }
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
    .notice .mono { overflow-wrap: anywhere; }
    @media (max-width: 1280px) { :host { --col-uemail: 240px; } }
    @media (max-width: 1180px) {
      .ureg .reg__filters { grid-template-columns: minmax(0, 1fr) auto minmax(0, 1fr); }
      .ureg .fcell--name { grid-column: 1 / -1; }
~~~~

with:

~~~~ts
    .notice .mono { overflow-wrap: anywhere; }
    @media (max-width: 1280px) { :host { --col-uemail: 240px; --col-ums: 168px; } }
    @media (max-width: 1180px) {
      .ureg .reg__filters { grid-template-columns: minmax(0, 1fr) auto minmax(0, 1fr); }
      .ureg.ureg--ms .reg__filters { grid-template-columns: repeat(4, minmax(0, 1fr)); }
      .ureg .fcell--name { grid-column: 1 / -1; }
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
      .rrow .col-email::before { display: none !important; }
    }
~~~~

with:

~~~~ts
      .rrow .col-email::before { display: none !important; }
      .rrow .col-ms { grid-column: 2 / 4; }
      .rrow .col-ms::before { display: none !important; }
    }
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
  private readonly now = inject(CLOCK);

  protected readonly roles = ROLES;
~~~~

with:

~~~~ts
  private readonly now = inject(CLOCK);

  /** `?microsoft=linked` or `notLinked`: the list starts filtered so (the Sign-in page's "See who isn’t linked"). */
  readonly microsoft = input<string | undefined>();

  protected readonly roles = ROLES;
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
  protected readonly email = signal<EmailFilter>('');
  protected readonly filtersOpen = signal(false);
~~~~

with:

~~~~ts
  protected readonly email = signal<EmailFilter>('');
  protected readonly linkFilter = linkedSignal<MicrosoftFilter>(() => (this.microsoft() === 'linked' || this.microsoft() === 'notLinked' ? (this.microsoft() as MicrosoftFilter) : ''));
  protected readonly filtersOpen = signal(false);
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
  protected readonly page = linkedSignal({
    source: () => [this.settledQuery(), this.roleFilter(), this.status(), this.email(), this.pageSize()],
    computation: () => 1,
~~~~

with:

~~~~ts
  protected readonly page = linkedSignal({
    source: () => [this.settledQuery(), this.roleFilter(), this.status(), this.email(), this.linkFilter(), this.pageSize()],
    computation: () => 1,
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
      ...(this.email() ? { email: this.email() } : {}),
    },
~~~~

with:

~~~~ts
      ...(this.email() ? { email: this.email() } : {}),
      ...(this.linkFilter() ? { microsoft: this.linkFilter() } : {}),
    },
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
  protected readonly failure = computed(() => (this.list.error() ? loadFailure(this.list.error()) : null));
  protected readonly otherFilters = computed(() => this.roleFilter().length + (this.status() ? 1 : 0) + (this.email() ? 1 : 0));
  protected readonly filtered = computed(() => this.query().trim().length > 0 || this.otherFilters() > 0);
~~~~

with:

~~~~ts
  protected readonly failure = computed(() => (this.list.error() ? loadFailure(this.list.error()) : null));
  protected readonly otherFilters = computed(() => this.roleFilter().length + (this.status() ? 1 : 0) + (this.email() ? 1 : 0) + (this.linkFilter() ? 1 : 0));

  /** The Microsoft column and filter: while Microsoft sign-in is on, or once any account is linked. */
  protected readonly showMicrosoft = computed(() => {
    const list = this.shown();
    return !!list && (list.signInMode !== 'local' || list.counts.linked > 0 || this.linkFilter() !== '');
  });

  /** "Sign-in: Hybrid, Microsoft or a password". */
  protected readonly signInLine = computed(() => {
    const mode = this.shown()?.signInMode ?? 'local';
    return `Sign-in: ${MODE_NAMES[mode]}, ${mode === 'hybrid' ? 'Microsoft or a password' : mode === 'sso' ? 'Microsoft' : 'passwords'}`;
  });
  protected readonly filtered = computed(() => this.query().trim().length > 0 || this.otherFilters() > 0);
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
      const role = roleOf(user);
      return { user, role, ladder: ladder(role), roleText: roleText(role), you: user.id === me, first: firstName(user.displayName), status: statusWords(user, me, now), seen: seenWords(user, now) };
    });
~~~~

with:

~~~~ts
      const role = roleOf(user);
      return {
        user,
        role,
        ladder: ladder(role),
        roleText: roleText(role),
        you: user.id === me,
        first: firstName(user.displayName),
        status: statusWords(user, me, now),
        seen: seenWords(user, now),
        microsoft: microsoftWords(user, me, now),
      };
    });
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
  });

  /** "11 active · 1 deactivated". */
  protected readonly strip = computed(() => {
    const counts = this.shown()?.counts;
    return counts ? `${counts.active} active · ${counts.deactivated} deactivated` : '';
  });
~~~~

with:

~~~~ts
  });

  /** "11 active · 1 deactivated", or with Microsoft sign-in "7 of 11 active accounts linked to Microsoft". */
  protected readonly strip = computed(() => {
    const counts = this.shown()?.counts;
    if (!counts) {
      return '';
    }

    return this.showMicrosoft() ? `${counts.linked} of ${counts.active} active accounts linked to Microsoft` : `${counts.active} active · ${counts.deactivated} deactivated`;
  });
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
    }

    return { count: total, rest: `${total === 1 ? 'account' : 'accounts'}${this.filtered() ? ` match${total === 1 ? 'es' : ''} these filters` : ', sorted by name'}.` };
  });
~~~~

with:

~~~~ts
    }

    const linking = this.linkFilter() === 'notLinked' ? ' Each links at its first Microsoft sign-in, if its email matches.' : '';
    return { count: total, rest: `${total === 1 ? 'account' : 'accounts'}${this.filtered() ? ` match${total === 1 ? 'es' : ''} these filters` : ', sorted by name'}.${linking}` };
  });
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
  }

  protected clearFilters(focus: HTMLInputElement): void {
~~~~

with:

~~~~ts
  }

  protected setMicrosoft(event: Event): void {
    this.linkFilter.set((event.target as HTMLSelectElement).value as MicrosoftFilter);
  }

  protected clearFilters(focus: HTMLInputElement): void {
~~~~

In `client/src/app/admin/users-page.ts`, replace:

~~~~ts
    this.email.set('');
    focus.focus();
~~~~

with:

~~~~ts
    this.email.set('');
    this.linkFilter.set('');
    focus.focus();
~~~~

In `client/src/app/admin/users-page.html`, replace:

~~~~html
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Users</h1>
      <p class="page-sub">Everyone who can sign in to VITALS, and what each person can do.</p>
    </div>
    <div class="actions"><button class="btn btn--primary" type="button" (click)="creating.set(true)"><app-admin-icon name="userplus" />New user</button></div>
  </div>
~~~~

with:

~~~~html
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Users</h1>
      <p class="page-sub">Everyone who can sign in to VITALS, what each person can do{{ showMicrosoft() ? ', and whose account is linked to Microsoft' : '' }}.</p>
    </div>
    <div class="actions">
      @if (showMicrosoft()) {
        <a class="btn" routerLink="/admin/sign-in"><app-admin-icon name="door" />Sign-in settings</a>
      }
      <button class="btn btn--primary" type="button" (click)="creating.set(true)"><app-admin-icon name="userplus" />New user</button>
    </div>
  </div>
~~~~

In `client/src/app/admin/users-page.html`, replace:

~~~~html
  }

  <section class="reg ureg" aria-labelledby="reg-title">
    <div class="reg__strip" aria-hidden="true"><span>VITALS · Accounts register</span><span>Each role includes the ones before it: R Reader › E Editor › A Administrator</span><span>{{ strip() }}</span></div>
    <h2 class="sr-only" id="reg-title">Accounts</h2>
~~~~

with:

~~~~html
  }

  <section class="reg ureg" [class.ureg--ms]="showMicrosoft()" aria-labelledby="reg-title">
    <div class="reg__strip" aria-hidden="true"><span>VITALS · Accounts register</span><span>{{ showMicrosoft() ? signInLine() : 'Each role includes the ones before it: R Reader › E Editor › A Administrator' }}</span><span>{{ strip() }}</span></div>
    <h2 class="sr-only" id="reg-title">Accounts</h2>
~~~~

In `client/src/app/admin/users-page.html`, replace:

~~~~html
      </div>
    </form>
~~~~

with:

~~~~html
      </div>
      @if (showMicrosoft()) {
        <div class="fcell">
          <label class="label" for="f-ms">Microsoft</label>
          <span class="select select--block">
            <select id="f-ms" (change)="setMicrosoft($event)">
              <option value="" [selected]="linkFilter() === ''">Linked or not</option>
              <option value="linked" [selected]="linkFilter() === 'linked'">Linked</option>
              <option value="notLinked" [selected]="linkFilter() === 'notLinked'">Not linked</option>
            </select>
            <app-icon name="down" size="xs" />
          </span>
        </div>
      }
    </form>
~~~~

In `client/src/app/admin/users-page.html`, replace:

~~~~html
        <caption class="sr-only">Accounts, sorted by name</caption>
        <colgroup><col class="c-cls" /><col /><col class="c-email" /><col class="c-status" /><col class="c-seen col-seen" /></colgroup>
        <thead>
          <tr><th scope="col" class="th-cls">Role</th><th scope="col">Name</th><th scope="col">Email</th><th scope="col">Status</th><th scope="col" class="col-seen">Last sign-in</th></tr>
        </thead>
~~~~

with:

~~~~html
        <caption class="sr-only">Accounts, sorted by name</caption>
        <colgroup><col class="c-cls" /><col /><col class="c-email" />@if (showMicrosoft()) {<col class="c-ms" />}<col class="c-status" /><col class="c-seen col-seen" /></colgroup>
        <thead>
          <tr><th scope="col" class="th-cls">Role</th><th scope="col">Name</th><th scope="col">Email</th>@if (showMicrosoft()) {<th scope="col">Microsoft</th>}<th scope="col">Status</th><th scope="col" class="col-seen">Last sign-in</th></tr>
        </thead>
~~~~

In `client/src/app/admin/users-page.html`, replace:

~~~~html
                } @else {
                  <span class="ucol"><span class="stag stag--nomail"><span>No email</span></span><small>Only mine is off for {{ row.first }}</small></span>
                }
              </td>
              <td class="col-status" data-label="Status">
~~~~

with:

~~~~html
                } @else {
                  <span class="ucol"><span class="stag stag--nomail"><span>No email</span></span><small>{{ showMicrosoft() ? 'Only mine and Microsoft sign-in are off for ' : 'Only mine is off for ' }}{{ row.first }}</small></span>
                }
              </td>
              @if (showMicrosoft()) {
                <td class="col-ms" data-label="Microsoft"><span class="ucol"><app-ms-tag [kind]="row.microsoft.kind" [label]="row.microsoft.label" /><small>{{ row.microsoft.sub }}</small></span></td>
              }
              <td class="col-status" data-label="Status">
~~~~


- [ ] **Step 4: Run the client's tests, lint and build**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  1074 passed (1074)
All files pass linting.
                    | Initial total          | 536.41 kB
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/admin
git commit -q -F - <<'EOF'
feat(client): the Microsoft link on Users: the column and filter, an account's Microsoft sign-in panel with its link history, and Unlink

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: The end-to-end tests, against a fake Microsoft

Decision 170. `e2e/fake-entra.mjs` is Microsoft Entra ID on this computer: the tenant's metadata, keys made for the run, a token endpoint that checks PKCE's verifier, the client, its secret and the redirect URI, the connection test's question, and a sign-in page listing who can sign in (Dana Whitfield, Marcus Lee, Jamie Ortiz, and someone at Contoso, another tenant) with Cancel. `start-vitals.mjs` starts it on a free port and points the API at it (`Auth__Entra__Instance`), and keeps the developer's own `Auth__*` settings out of the run. `e2e/sso.spec.ts` walks through the spec's journeys and leaves sign-in as it found it (Local, the admin without an email); `admin.spec.ts` reads the account's email where it read "Records with this email".

**Files:**
- Create: `client/e2e/fake-entra.mjs`, `client/e2e/sso.spec.ts`
- Modify: `client/e2e/start-vitals.mjs`, `client/e2e/admin.spec.ts`

- [ ] **Step 1: Write them**

Create `client/e2e/fake-entra.mjs`:

~~~~js
// Microsoft Entra ID for the end-to-end tests (the SSO spec, 5): a small OpenID Connect provider on this computer, so a
// run never contacts Microsoft. It answers what VITALS asks Entra (the tenant's metadata, its signing keys, the token
// endpoint, and the connection test's question) and plays Microsoft's sign-in page: a list of people to sign in as, and
// Cancel. Tokens are signed with a key made for the run; the code flow's PKCE check is real.
import { createHash, generateKeyPairSync, randomBytes, sign } from 'node:crypto';
import { createServer } from 'node:http';

/** The tenant and app the tests set up on the Sign-in page. */
export const TENANT_ID = '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94';
export const OTHER_TENANT_ID = '9e8d7c6b-5a49-4382-a1b0-c9d8e7f6a5b4';
export const CLIENT_ID = '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b';
export const CLIENT_SECRET = 'fake-entra-client-secret';

/** Who can sign in at the fake Microsoft: each person's object ID, email, and tenant. */
export const PEOPLE = [
  { key: 'dana', name: 'Dana Whitfield', email: 'dana.whitfield@riverton.example', oid: '8c1f0e5a-3d27-4b91-a6e4-0f2c7d9b51e8', tid: TENANT_ID },
  { key: 'admin', name: 'Marcus Lee', email: 'marcus.lee@riverton.example', oid: '0d5b7f13-c4e8-4a92-8f61-3b2e9a7c05d4', tid: TENANT_ID },
  { key: 'jamie', name: 'Jamie Ortiz', email: 'jamie.ortiz@riverton.example', oid: '2e7c19b4-5d80-4f3a-b2e6-c4a1f09d8e37', tid: TENANT_ID },
  { key: 'contoso', name: 'Someone at Contoso', email: 'someone@contoso.example', oid: '9b04e6d2-7a1c-4e35-8d9f-51c3a0b7e8f2', tid: OTHER_TENANT_ID },
];

const base64url = (value) => Buffer.from(value).toString('base64url');

function json(response, status, body) {
  response.writeHead(status, { 'Content-Type': 'application/json' });
  response.end(JSON.stringify(body));
}

function escapeHtml(text) {
  return String(text).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
}

/** Starts the fake on a free port (or `port`), on every local address. Returns its port and how to stop it. */
export async function startFakeEntra(port = 0) {
  const { privateKey, publicKey } = generateKeyPairSync('rsa', { modulusLength: 2048 });
  const jwk = publicKey.export({ format: 'jwk' });
  const codes = new Map();
  let origin = '';

  function token(person, request) {
    const now = Math.floor(Date.now() / 1000);
    const header = { alg: 'RS256', typ: 'JWT', kid: 'fake-entra-key' };
    const payload = {
      iss: `${origin}/${person.tid}/v2.0`,
      aud: request.clientId,
      iat: now,
      nbf: now,
      exp: now + 3600,
      sub: `sub-${person.oid}`,
      oid: person.oid,
      tid: person.tid,
      name: person.name,
      email: person.email,
      preferred_username: person.email,
      nonce: request.nonce,
      ver: '2.0',
    };
    const signed = `${base64url(JSON.stringify(header))}.${base64url(JSON.stringify(payload))}`;
    return `${signed}.${sign('RSA-SHA256', Buffer.from(signed), privateKey).toString('base64url')}`;
  }

  const server = createServer((request, response) => {
    const url = new URL(request.url, origin);
    const [tenant, ...rest] = url.pathname.split('/').filter(Boolean);
    const path = rest.join('/');
    if (tenant !== TENANT_ID && tenant !== OTHER_TENANT_ID) {
      json(response, 400, { error: 'invalid_tenant', error_description: `AADSTS90002: Tenant '${tenant}' not found.`, error_codes: [90002] });
      return;
    }

    if (path === 'v2.0/.well-known/openid-configuration') {
      json(response, 200, {
        issuer: `${origin}/${tenant}/v2.0`,
        authorization_endpoint: `${origin}/${tenant}/oauth2/v2.0/authorize`,
        token_endpoint: `${origin}/${tenant}/oauth2/v2.0/token`,
        jwks_uri: `${origin}/${tenant}/discovery/v2.0/keys`,
        response_types_supported: ['code', 'id_token', 'code id_token'],
        response_modes_supported: ['query', 'fragment', 'form_post'],
        subject_types_supported: ['pairwise'],
        id_token_signing_alg_values_supported: ['RS256'],
        scopes_supported: ['openid', 'profile', 'email'],
        code_challenge_methods_supported: ['S256'],
      });
      return;
    }

    if (path === 'discovery/v2.0/keys') {
      json(response, 200, { keys: [{ kty: 'RSA', use: 'sig', kid: 'fake-entra-key', n: jwk.n, e: jwk.e }] });
      return;
    }

    if (path === 'oauth2/v2.0/authorize') {
      // Microsoft's sign-in page: each person signs in with a link back to VITALS carrying a code; Cancel says access_denied.
      const query = url.searchParams;
      const back = (params) => `${query.get('redirect_uri')}?${new URLSearchParams({ ...params, state: query.get('state') ?? '' })}`;
      const links = PEOPLE.map((person) => {
        const code = randomBytes(18).toString('base64url');
        codes.set(code, { person, clientId: query.get('client_id'), redirectUri: query.get('redirect_uri'), nonce: query.get('nonce'), challenge: query.get('code_challenge') });
        return `<li><a href="${escapeHtml(back({ code }))}">Sign in as ${escapeHtml(person.name)}</a></li>`;
      });
      response.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' });
      response.end(
        `<!doctype html><html lang="en"><head><meta charset="utf-8"><title>Fake Microsoft sign-in</title></head><body><main><h1>Fake Microsoft sign-in</h1><p>Prompt: ${escapeHtml(query.get('prompt') ?? 'none')}</p><ul>${links.join('')}</ul><p><a href="${escapeHtml(back({ error: 'access_denied', error_description: 'AADSTS65004: User declined.' }))}">Cancel</a></p></main></body></html>`,
      );
      return;
    }

    if (path === 'oauth2/v2.0/token' && request.method === 'POST') {
      let body = '';
      request.on('data', (chunk) => (body += chunk));
      request.on('end', () => {
        const form = new URLSearchParams(body);
        if (form.get('grant_type') === 'client_credentials') {
          const known = form.get('client_id') === CLIENT_ID;
          json(response, known ? 401 : 400, known ? { error: 'invalid_client', error_description: 'AADSTS7000215: Invalid client secret provided.', error_codes: [7000215] } : { error: 'unauthorized_client', error_description: `AADSTS700016: Application with identifier '${form.get('client_id')}' was not found in the directory.`, error_codes: [700016] });
          return;
        }

        const pending = codes.get(form.get('code') ?? '');
        codes.delete(form.get('code') ?? '');
        const verifier = createHash('sha256').update(form.get('code_verifier') ?? '').digest('base64url');
        if (!pending || verifier !== pending.challenge || form.get('client_secret') !== CLIENT_SECRET || form.get('client_id') !== pending.clientId || form.get('redirect_uri') !== pending.redirectUri) {
          json(response, 400, { error: 'invalid_grant', error_description: 'AADSTS70008: The provided authorization code or secret is invalid.' });
          return;
        }

        json(response, 200, { token_type: 'Bearer', scope: 'openid profile email', expires_in: 3600, access_token: 'fake-access-token', id_token: token(pending.person, pending) });
      });
      return;
    }

    response.writeHead(404);
    response.end();
  });

  await new Promise((resolve) => server.listen(port, resolve));
  const listening = server.address().port;
  origin = `http://localhost:${listening}`;
  return {
    port: listening,
    origin,
    close: () =>
      new Promise((resolve) => {
        server.closeAllConnections();
        server.close(() => resolve());
      }),
  };
}
~~~~

In `client/e2e/start-vitals.mjs`, replace:

~~~~js
import { fileURLToPath } from 'node:url';

const repo = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
~~~~

with:

~~~~js
import { fileURLToPath } from 'node:url';
import { startFakeEntra } from './fake-entra.mjs';

const repo = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
~~~~

In `client/e2e/start-vitals.mjs`, replace:

~~~~js
const dotnet = realpathSync(execFileSync(process.platform === 'win32' ? 'where' : 'which', ['dotnet'], { encoding: 'utf8' }).split(/\r?\n/)[0]);

// The developer's own reminder settings (a real relay, reminders on) and public address never reach the run:
// configuration wins over the settings pages, so they would send the sample data's digests through that relay, with
// links to another server. The tests set reminders and the address up themselves.
const inherited = Object.fromEntries(Object.entries(process.env).filter(([name]) => !/^(ASPNETCORE_|DOTNET_)?(Reminders(__|:)|PublicAddress$)/i.test(name)));

const env = {
~~~~

with:

~~~~js
const dotnet = realpathSync(execFileSync(process.platform === 'win32' ? 'where' : 'which', ['dotnet'], { encoding: 'utf8' }).split(/\r?\n/)[0]);

// The developer's own reminder settings (a real relay, reminders on), sign-in settings (a real Entra tenant) and public
// address never reach the run: configuration wins over the settings pages, so they would send the sample data's digests
// through that relay, or sign in at Microsoft, with links to another server. The tests set these up themselves.
const inherited = Object.fromEntries(Object.entries(process.env).filter(([name]) => !/^(ASPNETCORE_|DOTNET_)?(Reminders(__|:)|Auth(__|:)|PublicAddress$)/i.test(name)));

// Microsoft Entra ID, played by a fake on this computer (e2e/fake-entra.mjs): the run never contacts Microsoft.
const entra = await startFakeEntra();

const env = {
~~~~

In `client/e2e/start-vitals.mjs`, replace:

~~~~js
  Secrets__Keys__e2e: randomBytes(32).toString('base64'),
};
~~~~

with:

~~~~js
  Secrets__Keys__e2e: randomBytes(32).toString('base64'),
  Auth__Entra__Instance: `${entra.origin}/`,
};
~~~~

In `client/e2e/start-vitals.mjs`, replace:

~~~~js
  rmSync(run, { recursive: true, force: true });
  process.exit(code);
~~~~

with:

~~~~js
  rmSync(run, { recursive: true, force: true });
  await entra.close();
  process.exit(code);
~~~~

Create `client/e2e/sso.spec.ts`:

~~~~ts
import { type Browser, type Page, expect, test } from '@playwright/test';
import { ADMIN, api, chooseTheme, expectAccessible, setEmail, signIn } from './support';

/** The tenant and app the fake Microsoft (e2e/fake-entra.mjs) knows, and the secret it expects. */
const TENANT = '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94';
const CLIENT = '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b';
const SECRET = 'fake-entra-client-secret';

/** An account made for this test, with the email the fake Microsoft gives Dana. */
const DANA = { userName: 'dwhitfield', displayName: 'Dana Whitfield', email: 'dana.whitfield@riverton.example' };

/** Another person's browser. */
async function another(browser: Browser): Promise<Page> {
  return (await browser.newContext()).newPage();
}

/** Signs in at the fake Microsoft as one of its people, from the sign-in page's Microsoft button. */
async function microsoft(page: Page, who: string, button = 'Sign in with Microsoft'): Promise<void> {
  await page.getByRole('button', { name: button }).click();
  await expect(page.getByRole('heading', { name: 'Fake Microsoft sign-in' })).toBeVisible();
  await page.getByRole('link', { name: `Sign in as ${who}` }).click();
}

/** Shows a signed-out page in a colour scheme, once its colours have finished changing (axe reads them). */
async function scheme(page: Page, colorScheme: 'light' | 'dark'): Promise<void> {
  await page.emulateMedia({ colorScheme });
  // A transition that another one replaces is cancelled, and its promise rejects: that one has finished too.
  await page.evaluate(() => Promise.all(document.getAnimations().map((animation) => animation.finished.catch(() => undefined))));
}

/** Chooses a mode's plate on the Sign-in page. */
async function chooseMode(page: Page, mode: 'Local' | 'Hybrid' | 'SSO only'): Promise<void> {
  await page.locator('label.mplate').filter({ has: page.locator('b', { hasText: new RegExp(`^${mode}`) }) }).click();
}

test('sign-in: an Administrator sets up Microsoft sign-in; people sign in with Microsoft or are told why not; break-glass in SSO only (axe in light and dark)', async ({ page, browser }) => {
  // The sign-in helper waits to leave any address with "/sign-in" in it, the Admin Sign-in page's too.
  await signIn(page, '/admin');
  await page.getByRole('link', { name: 'Sign-in', exact: true }).click();

  try {
    // 1. The Entra app, tested from the server, then Hybrid.
    await expect(page.getByRole('heading', { level: 1, name: 'Sign-in' })).toBeVisible();
    await expect(page.locator('input[name="mode"][value="hybrid"]')).toBeDisabled();
    await page.getByLabel('Tenant ID').fill(TENANT);
    await page.getByLabel(/^Tenant name/).fill('Riverton County');
    await page.getByLabel('Client ID').fill(CLIENT);
    await page.locator('#secret-new').fill(SECRET);
    await page.getByRole('button', { name: 'Test the connection' }).click();
    await expect(page.locator('.testres')).toContainText('Microsoft Entra ID answered for Riverton County');
    await chooseMode(page, 'Hybrid');
    await expect(page.locator('.whatnext')).toContainText('Local to Hybrid');
    await page.getByRole('button', { name: 'Save sign-in settings' }).click();
    await expect(page.locator('.toast').filter({ hasText: 'Saved. Sign-in is now Hybrid' })).toBeVisible();
    await expect(page.locator('.mplate').filter({ hasText: 'In use' })).toContainText('Hybrid');
    for (const theme of ['Light', 'Dark'] as const) {
      await chooseTheme(page, theme);
      await expectAccessible(page);
    }

    // 2. Dana has an account: her first Microsoft sign-in links it, by email, and takes her where she was going.
    const created = await api(page, 'POST', '/users', { userName: DANA.userName, displayName: DANA.displayName, email: DANA.email, roles: ['Reader', 'Editor'] });
    expect(created.status).toBe(201);
    const danaPassword = (created.json as { password: string }).password;
    const dana = await another(browser);
    await dana.goto('/systems');
    await expect(dana).toHaveURL(/\/sign-in\?returnUrl=%2Fsystems$/);
    await expect(dana.locator('.head .sub')).toHaveText('Use your Riverton County Microsoft account, or a VITALS user name and password.');
    await microsoft(dana, 'Dana Whitfield');
    await expect(dana.getByRole('heading', { level: 1, name: 'Systems' })).toBeVisible();

    // 3. Jamie has no account: the sign-in page says so, with the Microsoft account it saw, and offers another one.
    const jamie = await another(browser);
    await jamie.goto('/sign-in');
    await microsoft(jamie, 'Jamie Ortiz');
    await expect(jamie).toHaveURL(/\/sign-in\?microsoft=no-account$/);
    await expect(jamie.locator('.msg')).toContainText('There’s no VITALS account for this Microsoft account.');
    await expect(jamie.locator('.msid')).toContainText('jamie.ortiz@riverton.example');
    await expect(jamie.getByRole('button', { name: 'Use a different Microsoft account' })).toBeVisible();
    for (const colors of ['light', 'dark'] as const) {
      await scheme(jamie, colors);
      await expectAccessible(jamie);
    }

    // 4. Someone from another organization is refused without their account being shown.
    const contoso = await another(browser);
    await contoso.goto('/sign-in');
    await microsoft(contoso, 'Someone at Contoso');
    await expect(contoso.locator('.msg')).toContainText('That Microsoft account is from another organization.');
    await expect(contoso.locator('.msid')).toHaveCount(0);

    // 5. The Users list and Dana's page show the link.
    await page.goto('/admin/users?microsoft=linked');
    await expect(page.locator('tbody tr')).toHaveCount(1);
    await expect(page.locator('tbody tr .col-ms')).toContainText('Linked');
    await page.getByRole('link', { name: DANA.displayName }).click();
    await expect(page.locator('app-microsoft-panel .mslink__lead')).toContainText(`Linked to Microsoft as ${DANA.email}`);
    await expect(page.locator('app-microsoft-panel .lhist li').first()).toContainText('At Dana’s first Microsoft sign-in, matched by email');
    await expectAccessible(page);

    // 6. SSO only waits for an Administrator who has signed in with Microsoft: the admin signs out and back in with it.
    await setEmail(page, 'marcus.lee@riverton.example');
    await page.goto('/admin/sign-in');
    await chooseMode(page, 'SSO only');
    await expect(page.locator('app-sign-in-effect h2')).toHaveText('SSO only can’t be turned on yet');
    await expectAccessible(page);
    await page.getByRole('button', { name: 'Sign out and sign in with Microsoft' }).click();
    await page.getByRole('link', { name: 'Sign in as Marcus Lee' }).click();
    await expect(page.getByRole('heading', { level: 1, name: 'Sign-in' })).toBeVisible();
    await chooseMode(page, 'SSO only');
    await expect(page.locator('.whatnext')).toContainText('Passwords stop working for everyone except Administrators.');
    await page.getByRole('button', { name: 'Save sign-in settings' }).click();
    await expect(page.locator('.toast').filter({ hasText: 'Saved. Sign-in is now SSO only' })).toBeVisible();

    // 7. SSO only: Dana's password is refused with the one answer; the admin's works behind the link, for when Microsoft isn't.
    const glass = await another(browser);
    await glass.goto('/sign-in');
    await expect(glass.getByRole('button', { name: 'Sign in with Microsoft' })).toBeVisible();
    await glass.getByRole('button', { name: 'Sign in with a VITALS password' }).click();
    await expect(glass.getByLabel('User name')).toBeFocused();
    await glass.getByLabel('User name').fill(DANA.userName);
    await glass.getByLabel('Password', { exact: true }).fill(danaPassword);
    await glass.getByRole('button', { name: 'Sign in with password' }).click();
    await expect(glass.locator('.bg .msg')).toContainText('VITALS couldn’t sign you in with a password.');
    for (const colors of ['light', 'dark'] as const) {
      await scheme(glass, colors);
      await expectAccessible(glass);
    }

    await glass.getByLabel('User name').fill(ADMIN.userName);
    await glass.getByLabel('Password', { exact: true }).fill(ADMIN.password);
    await glass.getByRole('button', { name: 'Sign in with password' }).click();
    await expect(glass).not.toHaveURL(/\/sign-in/);
  } finally {
    // The other tests sign in with a password, on a sign-in page in Local, as the admin without an email.
    const current = (await api(page, 'GET', '/settings/sign-in')).json as { version: number };
    const local = { mode: 'local', tenantId: TENANT, tenantName: 'Riverton County', clientId: CLIENT, clientSecret: null, allowedGroups: [], expectedVersion: current.version };
    expect((await api(page, 'PUT', '/settings/sign-in', local)).status).toBe(200);
    await setEmail(page, null);
  }
});
~~~~

In `client/e2e/admin.spec.ts`, replace:

~~~~ts
  await expect(page.getByRole('heading', { level: 1, name: JORDAN.name })).toBeVisible();
  await expect(page.locator('.plate__grid .cell').filter({ hasText: 'Records with this email' })).toContainText('Owner of Permit Portal');

  // 3. Jordan signs in with it, and Only mine is on offer: the account has an email.
~~~~

with:

~~~~ts
  await expect(page.getByRole('heading', { level: 1, name: JORDAN.name })).toBeVisible();
  await expect(page.locator('.uplate .plate__grid .cell').filter({ hasText: 'Email' })).toContainText(JORDAN.email);

  // 3. Jordan signs in with it, and Only mine is on offer: the account has an email.
~~~~


- [ ] **Step 2: Run the new journey, and the admin one it changes**

Run:

~~~~bash
(cd client && npx playwright test e2e/sso.spec.ts e2e/admin.spec.ts --reporter=line 2>&1 | grep -E "^ +[0-9]+ (passed|failed|flaky)" | sed -E "s/ \(.*//")
~~~~

Expected:

~~~~text
  3 passed
~~~~

- [ ] **Step 3: Run every end-to-end test**

The whole suite, which takes about ten minutes:

Run:

~~~~bash
(cd client && npx playwright test --reporter=line 2>&1 | grep -E "^ +[0-9]+ (passed|failed|flaky)" | sed -E "s/ \(.*//")
~~~~

Expected:

~~~~text
  137 passed
~~~~

- [ ] **Step 4: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/e2e/fake-entra.mjs client/e2e/sso.spec.ts client/e2e/start-vitals.mjs client/e2e/admin.spec.ts
git commit -q -F - <<'EOF'
test(e2e): Microsoft sign-in against a fake Microsoft: set up, linked, refused, break-glass in SSO only, axe in light and dark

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

The README gains "Signing in with Microsoft", Sign-in and the Microsoft link in Administration, the `Auth` settings and what the audit log keeps; the design log records Decisions 159 to 175.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: Write them**

In `README.md`, replace:

~~~~markdown
To sign in through the API reference (Scalar) instead, call `GET /api/v1/auth/antiforgery` first, then copy the value of the `XSRF-TOKEN` cookie (the browser's developer tools show it) into an `X-XSRF-TOKEN` header for `POST /api/v1/auth/login`; the browser keeps the sign-in cookie.

## Create a system from a script
~~~~

with:

~~~~markdown
To sign in through the API reference (Scalar) instead, call `GET /api/v1/auth/antiforgery` first, then copy the value of the `XSRF-TOKEN` cookie (the browser's developer tools show it) into an `X-XSRF-TOKEN` header for `POST /api/v1/auth/login`; the browser keeps the sign-in cookie.

While sign-in is SSO only, a password signs in only an active Administrator (and every such sign-in is audited); every other password sign-in is refused with the same 403.

## Signing in with Microsoft

VITALS signs people in with Microsoft Entra ID over OpenID Connect (the authorization code flow with PKCE, `openid profile email`). Microsoft only proves who someone is: each person needs a VITALS account first, with the email their Microsoft account has, and their role is the account's.

1. In the Microsoft Entra admin center, register an app (single tenant). Under Authentication add a **Web** redirect URI: the public address followed by `/signin-oidc` (the Sign-in page shows it, with Copy). Under Certificates & secrets add a client secret, and note when it expires: put that date on the VITALS record for Microsoft Entra ID as a secret, so a reminder warns first. To limit sign-in to some groups, add a groups claim (Token configuration › Add groups claim), ideally "Groups assigned to the application".
2. In VITALS, open Admin › Sign-in (`/admin/sign-in`), fill in the Directory (tenant) ID, a name for the tenant, the Application (client) ID and the secret's value, and **Test the connection** (`POST settings/sign-in/test`): it asks Microsoft, from this server, for the tenant's details and whether it knows the app, signing nobody in. Choose **Hybrid** and save (`PUT settings/sign-in`). Every server uses the new settings from its next sign-in, without a restart.
3. Each person's first "Sign in with Microsoft" links their account, matched by email (the `email` claim, else `preferred_username`), to their Entra object ID; later sign-ins match the link, so a changed email doesn't break it. A sign-in is refused, nothing created, when no account has the email, the account is deactivated or linked to another Microsoft account, the person isn't in an allowed group (or is in too many for Microsoft to send them), or the account is from another tenant; the sign-in page says why.
4. **SSO only** can be chosen once an active Administrator has signed in with Microsoft. Administrators then keep a password, behind a small "Sign in with a VITALS password" link, for when Microsoft isn't working.

Configuration can set all of this instead (`Auth:Mode`, `Auth:Entra:*`, see "Configuration"); the page then shows those settings as read-only. Signing out of VITALS doesn't sign anyone out of Microsoft.

## Create a system from a script
~~~~

In `README.md`, replace:

~~~~markdown
The rail's Admin item opens the Administration area (`/admin`) for everyone: Administrators get an overview of each admin page, with what it holds and its last change (`GET admin/overview`); anyone else is told what an Administrator can do there and who the Administrators are (`GET administrators`). Every account's menu, on its name in the top bar, has "Change your password" (`POST me/password`: the current password, then the new one; a wrong current password counts towards the lockout, and every other session ends) and Sign out. The admin pages' old addresses under `/settings/…` still work.

- **Users** (`/admin/users`, `GET users`): every account by name, with its role ladder (R E A: each role includes the ones before it), email, status and last sign-in, filtered by name, user name or email, role, status and whether it has an email, and paged. An account's page (`/admin/users/{userName}`, `GET users/by-name/{userName}`) says who it is, when it was created and its password last changed, the records with its email (what Only mine matches), and its last 20 changes (`GET users/{id}/activity`). An account without an email is offered the address its records give for its name (`GET users/{id}/suggested-email`).
- **Accounts:** New user (`POST users`) takes a name, a user name (suggested from the name), an optional email and one role; VITALS makes the password (three words and a number, "Tidal-ferry-cobalt-47") and shows it once, as it does for Reset password (`POST users/{id}/reset-password`): neither is kept anywhere it could be read again. No two accounts share an email address, whatever its capitals. Deactivating an account (`PUT users/{id}` with `isActive: false`) signs it out everywhere and keeps its name on everything it did; reactivating it can set a new password too. Nobody can deactivate their own account, remove their own Administrator role or reset their own password, and VITALS always keeps one active Administrator (each a 409 that says why).
~~~~

with:

~~~~markdown
The rail's Admin item opens the Administration area (`/admin`) for everyone: Administrators get an overview of each admin page, with what it holds and its last change (`GET admin/overview`); anyone else is told what an Administrator can do there and who the Administrators are (`GET administrators`). Every account's menu, on its name in the top bar, has "Change your password" (`POST me/password`: the current password, then the new one; a wrong current password counts towards the lockout, and every other session ends) and Sign out. The admin pages' old addresses under `/settings/…` still work.

- **Users** (`/admin/users`, `GET users`): every account by name, with its role ladder (R E A: each role includes the ones before it), email, status and last sign-in (and how: with Microsoft or a password), filtered by name, user name or email, role, status and whether it has an email, and paged. While Microsoft sign-in is on (or any account is linked), a Microsoft column says whether each account is linked, and a filter finds them (`microsoft=linked` or `notLinked`). An account's page (`/admin/users/{userName}`, `GET users/by-name/{userName}`) says who it is, its email, status and last sign-in, its Microsoft sign-in (the Microsoft account it is linked to and when, its last Microsoft sign-in, and its link history: linking, unlinking and refused Microsoft sign-ins that named it), and its last 20 changes (`GET users/{id}/activity`). Unlink (`DELETE users/{id}/microsoft-link`) lets the account link again at its next Microsoft sign-in, without signing anyone out. An account without an email is offered the address its records give for its name (`GET users/{id}/suggested-email`).
- **Sign-in** (`/admin/sign-in`, `GET` and `PUT settings/sign-in`): the mode (Local, Hybrid or SSO only, each drawn as the sign-in page it makes, with what saving it does), the Microsoft Entra ID tenant and app (the client secret is stored encrypted with `Secrets:Keys`, never shown again, and audited only as changed), the redirect URI to register, the allowed groups, and Test the connection, beside how sign-in stands: the accounts linked, the Administrators linked, the last Microsoft sign-in and the Microsoft sign-ins refused in the last 7 days. See "Signing in with Microsoft".
- **Accounts:** New user (`POST users`) takes a name, a user name (suggested from the name), an optional email and one role; VITALS makes the password (three words and a number, "Tidal-ferry-cobalt-47") and shows it once, as it does for Reset password (`POST users/{id}/reset-password`): neither is kept anywhere it could be read again. No two accounts share an email address, whatever its capitals. Deactivating an account (`PUT users/{id}` with `isActive: false`) signs it out everywhere and keeps its name on everything it did; reactivating it can set a new password too. Nobody can deactivate their own account, remove their own Administrator role or reset their own password, and VITALS always keeps one active Administrator (each a 409 that says why).
~~~~

In `README.md`, replace:

~~~~markdown
```

Every change to accounts, lookups, templates and settings is in the audit log: for templates, creating one, publishing a version, its name and description, archiving, restoring and discarding a draft (saving a draft isn't, until it is published or discarded). Signing in isn't (only the time of the last one is kept).

## Reminders
~~~~

with:

~~~~markdown
```

Every change to accounts, lookups, templates and settings is in the audit log: for templates, creating one, publishing a version, its name and description, archiving, restoring and discarding a draft (saving a draft isn't, until it is published or discarded); for sign-in, the settings (the client secret only as changed), linking an account to Microsoft, unlinking it, and every refused Microsoft sign-in. Signing in isn't (only the time of the last one, and how, is kept), except with a password while sign-in is SSO only.

## Reminders
~~~~

In `README.md`, replace:

~~~~markdown
| `ConnectionStrings:Vitals` | Development: `Data Source=App_Data/vitals.dev.db` | Required outside Development. A relative SQLite path is relative to the API project folder. |
| `Auth:Mode` | `Local` | `Sso` and `Hybrid` arrive with single sign-on; until then they stop startup. |
| `Seed:AdminPassword` | Development: `Vitals-Admin-1` | Creates the account `admin` (an Administrator) when no users exist. Without it no account is created. A password Identity rejects stops startup. |
~~~~

with:

~~~~markdown
| `ConnectionStrings:Vitals` | Development: `Data Source=App_Data/vitals.dev.db` | Required outside Development. A relative SQLite path is relative to the API project folder. |
| `Auth:Mode` | (the Sign-in page's; `Local`) | `Local` (passwords), `Hybrid` (Microsoft or a password) or `Sso` (Microsoft; active Administrators keep a password, behind a small link, for when Microsoft isn't working). Given here, it wins over the Sign-in page, which shows it as read-only; any other value stops startup. |
| `Auth:Entra:TenantId`, `Auth:Entra:ClientId`, `Auth:Entra:TenantName` | (the page's; none) | The Microsoft Entra ID tenant and app registration VITALS signs in through (their IDs as Entra shows them), and a name for the tenant (Microsoft's metadata has none). |
| `Auth:Entra:ClientSecret` | (none) | The app's client secret. Set it as an environment variable or in a secret store, with the tenant and client IDs configured too (otherwise it is ignored, and the page says so); set on the page it is stored encrypted with `Secrets:Keys`. |
| `Auth:Entra:AllowedGroups` | (the page's; none) | Entra group object IDs (a list, `Auth__Entra__AllowedGroups__0=…`, or comma-separated): only their members can sign in with Microsoft. None lets anyone with an active account. |
| `Auth:Entra:Instance` | `https://login.microsoftonline.com/` | Where Entra answers, for a national cloud. Configuration only; an `http` address is accepted only on this computer (the end-to-end tests' stand-in). |
| `Seed:AdminPassword` | Development: `Vitals-Admin-1` | Creates the account `admin` (an Administrator) when no users exist. Without it no account is created. A password Identity rejects stops startup. |
~~~~

In `README.md`, replace:

~~~~markdown
- **Reminders:** every server runs the reminder job, and one sends each day's digests: keep every server in the same time zone, as the run time is the server's. Upgrade every server together: a server on an older version neither sends reminders nor closes them when a date is renewed or a record reviewed, so until it is stopped a renewal saved there leaves its reminder open until the next run. After the upgrade reminders are off until an Administrator turns them on.
- **Backups:** the database now holds the attachments, the data-protection keys and bulk exports waiting to be downloaded, besides everything else; back it up as before, and the secret key with it.
~~~~

with:

~~~~markdown
- **Reminders:** every server runs the reminder job, and one sends each day's digests: keep every server in the same time zone, as the run time is the server's. Upgrade every server together: a server on an older version neither sends reminders nor closes them when a date is renewed or a record reviewed, so until it is stopped a renewal saved there leaves its reminder open until the next run. After the upgrade reminders are off until an Administrator turns them on.
- **Microsoft sign-in:** works on any server: a sign-in can start on one and come back to another (the redirect URI is the public address's, and every server reads every sign-in cookie). Each server asks Microsoft itself, so each needs to reach `login.microsoftonline.com` on port 443; Test the connection says whether the server it ran on can. A change on the Sign-in page reaches every server at its next Microsoft sign-in.
- **Backups:** the database now holds the attachments, the data-protection keys and bulk exports waiting to be downloaded, besides everything else; back it up as before, and the secret key with it.
~~~~

In `docs/design-log.md`, replace:

~~~~markdown
- A key's help says it is fixed "once version 4 is published", as the sample does, though a version someone else publishes meanwhile makes the draft version 5.
~~~~

with:

~~~~markdown
- A key's help says it is fixed "once version 4 is published", as the sample does, though a version someone else publishes meanwhile makes the draft version 5.

## 2026-10-09: Sub-project 6 (single sign-on with Microsoft Entra ID)

**The sign-in settings.** Stored in AppSettings: `SignIn` holds the mode, the tenant ID, a name for the tenant, the client ID and the allowed groups as JSON, and `SignIn:ClientSecret` holds the client secret, encrypted with the secret values' key and bound to the row (as the mail relay's password), never returned and audited only as changed. A save names the version it read (`Versions.SignIn`). Configuration (`Auth:Mode`, `Auth:Entra:TenantId`, `TenantName`, `ClientId`, `ClientSecret`, `AllowedGroups`) wins over the page, which shows it as read-only; a configured value that breaks the rules is ignored and said so; a configured secret is used only with the tenant and client ID configured too, and a saved secret only goes to the app it was saved for (a changed tenant or client ID needs it again). `Auth:Entra:Instance`, configuration only, is where Entra answers (https, or http on this computer for the end-to-end tests). An `Auth:Mode` that isn't a mode still stops startup; `appsettings.json` no longer sets it, so the page can. IDs are GUIDs, kept in lower case. *Why:* the SSO spec, 3.2.

**The mode is policy; Microsoft is ready or not.** Hybrid and SSO only can be saved only with the tenant, the client ID and a secret. A configured mode is used as it is: when Microsoft can't start (no settings, or a secret this server can't read), "Sign in with Microsoft" says Microsoft isn't answering, and in SSO only the Administrators still have their password. *Why:* passwords never open up for everyone because a key is missing.

**The lock-out guard.** Saving SSO only, from another mode, needs an active Administrator with a Microsoft link (400 at `mode`). The page says why before saving, names each Administrator, and offers "Sign out and sign in with Microsoft" while sign-in is Hybrid. *Why:* the SSO spec, 3.2.

**The OpenID Connect handler, rebuilt from the settings.** ASP.NET Core's own handler (not Microsoft.Identity.Web), with the tenant-specific v2.0 authority, the code flow with PKCE, `openid profile email`, the response in the query (so its correlation and nonce cookies can be SameSite=Lax and work over plain HTTP in development), and the fixed `/signin-oidc`. The handler validates the issuer (the configured tenant only), the audience, the signature and the lifetime. Its options are built from the settings in force; before a Microsoft sign-in starts and when Microsoft sends the browser back, each server reads the settings' version (one row) and, when it moved, reads them again and drops the cached options, so a change on any server takes effect everywhere at the next sign-in, without a restart. After Microsoft didn't answer, the metadata is asked for again at the next sign-in. The handler's own external cookie is never written: the end of the round trip signs the person into the usual VITALS session. *Why:* the SSO spec, 3.1, 3.2 and 4.

**Matching, linking and refusing.** A token from another tenant is refused. Then the link (`AspNetUserLogins`, provider `Microsoft`, key `{tenant ID}/{object ID}`, the email Microsoft gave as its display name) finds the account; allowed groups, when set, must include one of the `groups` claims, and Entra's overage indicator is refused as "too many groups"; without a link, the account is the one active-or-not account whose email is the `email` claim (else `preferred_username`, else `upn`), ignoring case. A deactivated account, an account linked to another Microsoft identity, or no account (or two with that email, which is logged) is refused; nothing is created. A first sign-in links the account (audited as `Link` by the person, with the email and object ID). Roles come from the account. *Why:* the SSO spec, 3.1.

**What the sign-in page is told.** The browser comes back to `/sign-in?microsoft=` with `no-account`, `deactivated`, `elsewhere`, `no-group`, `overage`, `tenant`, `cancelled` or `unavailable` (and the return URL); the Microsoft account a refusal named travels in a data-protected cookie that lasts 10 minutes (`GET auth/sign-in-options` reads it), so the email never goes in an address. Another tenant's account is never read, recorded or shown. Cancelling at Microsoft changes nothing; Microsoft not answering (at the start, or while the code is redeemed) says so; any other failure of the round trip (a stale callback) reads as a sign-in that didn't finish. Every refusal is logged and audited (`SignInRefused`: as a `User` event when it named an account, which its link history shows, otherwise as `SignIn`). *Why:* the SSO spec, 3.1 and choices 2, 3 and 7.

**The return URL.** The client's rules, on the server too (`ReturnUrls`): only a path inside VITALS; anything else is the start page. *Why:* the SSO spec, 3.1.

**Passwords by mode.** Local and Hybrid: as before. SSO only: a password signs in only an active Administrator who has one, every such sign-in is audited (`SignIn`, by the Administrator) and logged, and every refusal (an unknown name, a wrong password, a lockout, anyone else's right password) is the same 403, "VITALS couldn’t sign you in with a password.", the account's role read whatever the password. Lockouts count as before. Each sign-in records how it was made (`LastSignInWith`; and `LastMicrosoftSignInAt`), straight to the row like `LastSignInAt` (one migration, `MicrosoftSignIn`, for both providers). *Why:* the SSO spec, 3.1 and 4, and choices 1 and 5.

**Unlinking.** `DELETE users/{id}/microsoft-link` removes the link straight from the table (Identity's own call would give the account a new security stamp, signing the person out), audited as `Unlink` by the Administrator with the Microsoft account it was. The account links again at its next Microsoft sign-in. 409 when it isn't linked. *Why:* the SSO spec, 3.3 and choice 6.

**The counts.** `GET settings/sign-in` carries how sign-in stands: every active account with its highest role, whether it is linked and whether it has an email; the last Microsoft sign-in; the refusals of the last 7 days, by reason, from the audit log; and the last password sign-in in SSO only. An account's page has its link history (the last 20 `Link`, `Unlink` and `SignInRefused` events for it), its last Microsoft sign-in, the mode and the tenant's name; the Users list has each account's link and how it last signed in, a `microsoft` filter and the count of linked active accounts; the overview has a Sign-in row. *Why:* choice 5.

**Test the connection.** `POST settings/sign-in/test` fetches the tenant's OpenID metadata, then asks its token endpoint for an app token with a placeholder secret: Entra answers AADSTS700016 when it doesn't know the client ID and otherwise refuses the placeholder, which shows the app exists. The real secret isn't sent or checked (it is checked at the first Microsoft sign-in, as the sample says). The answer says which server asked. Microsoft's metadata has no tenant name, so the page names the tenant with the name the Administrator gives it. *Why:* the SSO spec, 3.2 and choice 4.

**The sign-in page.** It asks `GET auth/sign-in-options` (passwords only when the API can't be reached) and shows the mode: Local as before; Hybrid with "Sign in with Microsoft" and the password form as peers; SSO only with Microsoft as the main action and the password form in the break-glass panel. "Sign in with Microsoft" sends the browser to `GET auth/microsoft` (then Microsoft); after a refusal tied to the Microsoft account it becomes "Use a different Microsoft account" (`prompt=select_account`). Every outcome has its message, with the Microsoft account it saw. *Why:* the SSO spec, 3.1, and the sign-in sample.

**The Sign-in page for Administrators and the Users additions.** As the samples, built of small components so each one's styles stay under 4 kB; the pages load when first opened. The Microsoft column, filter and account panel show while sign-in isn't Local, or once anything is linked or has a history: on a Local install without Microsoft, Users looks as it did. The account plate keeps Email, Status and Last sign-in (choice 10 drops "Records with this email" and "Password"; "Created" is on the plate's strip). *Why:* the SSO spec, 3.2 and 3.3, choices 9 and 10, and the samples.

**Tests never contact Microsoft.** The API's tests use `FakeEntra`, an OpenID Connect provider inside the test process (metadata, signing keys, a token endpoint that checks PKCE and the secret, and its sign-in page played by the test); the end-to-end tests use `e2e/fake-entra.mjs`, started by `start-vitals.mjs` on a free port, and the developer's own `Auth__*` settings never reach the run. *Why:* the SSO spec, 5.

**Where the screens differ from the approved samples.** The sign-in page's words say "your Riverton County Microsoft account" from the tenant name the Administrator gives (or "your work Microsoft account"), and "Ask a VITALS administrator to add your work email" where the sample named Riverton; "another organization" names the organization from Settings. The status plate's Microsoft cell shows the tenant name and "Tenant 4d1c7a2e…"; "See who isn’t linked" opens Users filtered to accounts not linked. The test result names the tenant with the page's name. The Admin Sign-in page has a Tenant name field (choice 4). The sample's "See the sign-in page" link is left out (an Administrator is signed in). The account plate has three cells, as the sample. *Why:* saying only what VITALS knows.

**Accepted for now (6), for Michael to confirm:**
- "Use a different Microsoft account" follows the spec's list (choice 2: no account, deactivated, linked elsewhere, not in an allowed group, too many groups); the sample offered it for another organization too, which keeps "Sign in with Microsoft".
- Test the connection asks for an app token with a placeholder secret, so each test shows as one failed app sign-in in Entra's sign-in logs.
- Two accounts that share an email (from before addresses were unique) can't link: the sign-in is refused as "no account", and the log says why.
- A configured `Auth:Mode` of Hybrid or SSO without Microsoft Entra ID keeps its mode; "Sign in with Microsoft" then says Microsoft isn't answering.
- Unlinking the last linked Administrator while sign-in is SSO only isn't stopped: the Administrators keep their password.
~~~~


- [ ] **Step 2: Check them**

Run:

~~~~bash
grep -c "^## Signing in with Microsoft" README.md
grep -c "^## 2026-10-09: Sub-project 6 (single sign-on" docs/design-log.md
~~~~

Expected:

~~~~text
1
1
~~~~

- [ ] **Step 3: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: the SSO README (Signing in with Microsoft, Sign-in, the Auth settings) and the design log's Decisions 159 to 175

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## 6 exit criteria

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
Passed!  - Failed:     0, Passed:   989, Skipped:     0, Total:   989
Passed!  - Failed:     0, Passed:  1026, Skipped:     0, Total:  1026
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
      Tests  1074 passed (1074)
All files pass linting.
                    | Initial total          | 536.41 kB
~~~~

- Every end-to-end test passes (Task 3, Step 3), with axe in Light and Dark on the Admin Sign-in page, an account's page, the sign-in page with a refusal and the break-glass panel.
- The tests never contact Microsoft: the API's use `FakeEntra`, the browser's `e2e/fake-entra.mjs`.
- `git status` is clean, and the branch is `feature/sso`.

## Status at merge

- **Delivery:** plans 1 to 3 applied to `feature/sso` as written, by the replay script, with 0 mismatches (the same text passed two clean replays first), then one fix commit.
- **Final counts:** `dotnet build` 0 warnings; Email 30, Search 112, Export 191, Core 595, Data 989, Api 1026; client 1074, lint clean; first screen 536.40 kB; Playwright 137 of 137.
- **Divergences:** "Use a different Microsoft account" follows the approved sample, not the spec's earlier wording of choice 2. It now follows no account, deactivated, linked elsewhere and another organization, while the two group refusals keep "Sign in with Microsoft" (`accountRefusals`, with its tests, the spec's 3.5 and the design log's accepted list changed to match).
- **Michael's decisions:** the samples and their ten choices (2026-10-09); the design log's "Accepted for now (6)" list is for him to confirm at the pull request.
- **Left for later:** the audit history screen, finer roles, the Windows and SQL Server first run (spec 6).
- **Reviews:**

## Next

The audit history screen (the whole audit log through `GET audit` and its filters, with the sign-in events this sub-project adds), finer roles, and the Windows/SQL Server first run, as the spec's section 6 leaves them. As before, screens are designed and sampled first, and Michael approves the samples before anything is built.
