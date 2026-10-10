# VITALS 6, plan 2: the sign-in page in its three modes. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The sign-in page (the Legend plate) as the approved sample `docs/design-samples/sso/sign-in.html` draws it, on plan 1's API. It asks what the server offers (`GET auth/sign-in-options`). **Local:** as today. **Hybrid:** "Sign in with Microsoft" and the password form as peers, with a divider. **SSO only:** Microsoft as the main action; a small "Sign in with a VITALS password" link opens an amber-edged panel for Administrators (break-glass) holding the password form, which says it is for when Microsoft isn't working and that every use is audited; a refused password there is one message (choice 1). "Sign in with Microsoft" sends the browser to `GET auth/microsoft` with the return URL ("Going to Microsoft…"). Coming back, each outcome has its message: cancelled at Microsoft, Microsoft not answering (choice 7), and each refusal with the Microsoft account it saw (none for another organization, choice 3), after which the button becomes "Use a different Microsoft account" for the refusals tied to the account (choice 2). The session-ended and signed-out messages say what Microsoft does. The Angular dev server sends `/signin-oidc` to the API.

**Architecture:**
- **Task 1:** `auth/auth.service.ts` gains `signInOptions()` and `startMicrosoft(returnUrl, differentAccount)`; `auth/sign-in-reason.ts` names the Microsoft outcomes; `api/types.ts` the new types; `proxy.conf.mjs` sends `/signin-oidc` to the API.
- **Task 2:** `shared/microsoft-mark.ts` (Microsoft's mark, one colour), `sign-in/microsoft-note.ts` (each outcome's message), `sign-in/break-glass.ts` (the link and the panel), and `sign-in/sign-in.ts` (the modes). The page stays loaded on its own; each component's styles stay under 4 kB.

**Tech Stack:** Angular 22, Vitest, as before. No new package.

**Spec:** `docs/superpowers/specs/2026-10-09-vitals-sso-design.md`, sections 3.1 and 3.5. **Sample (approved by Michael on 2026-10-09):** `docs/design-samples/sso/sign-in.html`. **Plan 1:** `2026-10-09-sso-1-api.md` (Decisions 159 to 170).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| Local: password only; Hybrid: "Sign in with Microsoft" and the password form; SSO only: Microsoft, and the small "Sign in with a VITALS password" link for local Administrators (spec 3.1) | Task 2, Decision 171 |
| A clear message on the sign-in page for each refusal (spec 3.1) | Task 2 |
| One refusal for passwords in SSO only (choice 1) | Task 2 |
| "Use a different Microsoft account" after a refusal tied to the account: no account, deactivated, linked elsewhere, not in an allowed group, too many groups (choice 2) | Task 2 |
| Another organization's account not shown (choice 3) | Task 2 |
| Cancelled at Microsoft, and Microsoft not answering (choice 7) | Task 2 |
| The safe return URL across the round trip (spec 3.1) | Tasks 1 and 2 |
| Client unit tests for the sign-in page states (spec 5) | Tasks 1 and 2 |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plan 1's (159 to 170). Plan 3's last task records them in `docs/design-log.md`.

171. **The sign-in page** (Tasks 1 and 2). It asks `GET auth/sign-in-options` once (`PendingTasks`, so tests wait for it) and draws the actions once it knows the mode; when the API can't be reached it is Local. "Sign in with Microsoft" is a button that sends the whole browser to `GET /api/v1/auth/microsoft?returnUrl=` (and `&prompt=select_account` for "Use a different Microsoft account"), showing "Going to Microsoft…" until the browser leaves (reset if the browser comes back from its history). The outcome comes from the `microsoft` query parameter (any other value is ignored, and so is any outcome while sign-in is Local) and the Microsoft account from the options; both give way to the next attempt. In SSO only the one password form sits in the break-glass panel (an `ng-template` the panel shows), with its messages beside it and its fields described by the panel's note; the submit button says "Sign in with password" and isn't the primary one. The sample's Riverton words come from the tenant name the Administrator gives ("Use your Riverton County Microsoft account…"; "your work Microsoft account" without one), the organization's name from Settings ("VITALS accepts only Riverton County IT’s Microsoft accounts"), and "Ask a VITALS administrator to add your work email". *Why:* spec 3.1, choices 1 to 3 and 7, and the sample.

## Conventions for every task

- Plan 1 comes first, on the same branch (`feature/sso`). Plans 1 to 3 are one pull request.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH`, after `npm ci` in `client/`. Commit trailers name the model that wrote the commit (the plans show `Claude Opus 5.5`; put your own).
- The client's tests run in Node with jsdom (`npm test`): a spec that names something not yet written fails the whole run, so a task's "see them fail" step shows the first compile errors.
- `npm run build` must stay free of warnings: the first screen's bundle under 550 kB, each component's styles under 4 kB.
- **Counts at the start** (after plan 1): the client 1028.

## File map (created or changed in this plan)

```
client/src/app/api/types.ts, auth/auth.service.ts, auth/sign-in-reason.ts, proxy.conf.mjs   (Task 1)
client/src/app/shared/microsoft-mark.ts (new)                                              Microsoft's mark (Task 2)
client/src/app/sign-in/microsoft-note.ts, break-glass.ts (new), sign-in.ts                 the page (Task 2)
client/src/app/auth/auth.service.spec.ts, sign-in/sign-in.spec.ts                          the tests
```

---

### Task 1: What the sign-in page offers, and starting a Microsoft sign-in

`AuthService.signInOptions()` asks the API what the sign-in page offers (passwords only when it can't say); `startMicrosoft()` sends the browser to the API's Microsoft sign-in. The dev server's proxy sends Microsoft's callback to the API.

**Files:**
- Modify: `client/src/app/api/types.ts`, `client/src/app/auth/sign-in-reason.ts`, `client/src/app/auth/auth.service.ts`, `client/proxy.conf.mjs`
- Test: `client/src/app/auth/auth.service.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/auth/auth.service.spec.ts`, replace:

~~~~ts
import { HttpErrorResponse } from '@angular/common/http';
~~~~

with:

~~~~ts
import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
~~~~

In `client/src/app/auth/auth.service.spec.ts`, replace:

~~~~ts
    http.expectNone(() => true);
  });
});

describe('problemTitle', () => {
~~~~

with:

~~~~ts
    http.expectNone(() => true);
  });

  it('asks how people sign in, and offers passwords when the API can’t say', async () => {
    const options = { mode: 'hybrid', microsoft: true, tenantName: 'Riverton County', microsoftAccount: null };

    const asked = auth.signInOptions();
    await answer('GET', '/api/v1/auth/sign-in-options', options);
    const unanswered = auth.signInOptions();
    await failToConnect('GET', '/api/v1/auth/sign-in-options');

    expect(await asked).toEqual(options);
    expect(await unanswered).toEqual({ mode: 'local', microsoft: false, tenantName: null, microsoftAccount: null });
  });
});

describe('AuthService.startMicrosoft', () => {
  it('sends the browser to the API’s Microsoft sign-in, saying where to come back', () => {
    const assign = vi.fn();
    TestBed.configureTestingModule({ providers: [provideRouter([]), apiHttpProviders, provideHttpClientTesting(), { provide: DOCUMENT, useValue: { location: { assign } } }] });
    const auth = TestBed.inject(AuthService);

    auth.startMicrosoft('/systems?page=2');
    auth.startMicrosoft('/', true);

    expect(assign.mock.calls).toEqual([['/api/v1/auth/microsoft?returnUrl=%2Fsystems%3Fpage%3D2'], ['/api/v1/auth/microsoft?returnUrl=%2F&prompt=select_account']]);
  });
});

describe('problemTitle', () => {
~~~~


- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/auth/auth.service.spec.ts 2>&1 | grep -oE "TS[0-9]+: [^[]+" | sort -u | head -3)
~~~~

Expected:

~~~~text
TS2339: Property 'signInOptions' does not exist on type 'AuthService'. 
TS2339: Property 'startMicrosoft' does not exist on type 'AuthService'.
~~~~

- [ ] **Step 3: The options and the redirect**

In `client/src/app/api/types.ts`, replace:

~~~~ts
export type LoginRequest = Schemas['LoginRequest'];
export type ProblemDetails = Schemas['ProblemDetails'];
~~~~

with:

~~~~ts
export type LoginRequest = Schemas['LoginRequest'];

/** How people sign in (sub-project 6): Local, Hybrid or SSO only, and what the sign-in page offers. */
export type AuthMode = Schemas['AuthMode'];
export type SignInOptions = Schemas['SignInOptionsResponse'];
export type ProblemDetails = Schemas['ProblemDetails'];
~~~~

In `client/src/app/auth/sign-in-reason.ts`, replace:

~~~~ts
export type SignInReason = (typeof signInReasons)[keyof typeof signInReasons];
~~~~

with:

~~~~ts
export type SignInReason = (typeof signInReasons)[keyof typeof signInReasons];

/**
 * How a Microsoft sign-in ended, as the API says it in the sign-in page's `microsoft` query parameter when it sends the
 * browser back there: cancelled at Microsoft, Microsoft not answering, or refused (no account, deactivated, linked to
 * another Microsoft account, not in an allowed group, too many groups, another organization). Any other value is ignored.
 */
export const microsoftOutcomes = ['cancelled', 'unavailable', 'no-account', 'deactivated', 'elsewhere', 'no-group', 'overage', 'tenant'] as const;

export type MicrosoftOutcome = (typeof microsoftOutcomes)[number];

/** The refusals tied to the Microsoft account: the button then offers a different one (the SSO spec, 3.5 choice 2). */
export const accountRefusals: readonly MicrosoftOutcome[] = ['no-account', 'deactivated', 'elsewhere', 'no-group', 'overage'];
~~~~

In `client/src/app/auth/auth.service.ts`, replace:

~~~~ts
import { HttpClient, HttpContext, HttpContextToken, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type LoginRequest, type MeResponse, type ProblemDetails } from '../api/types';

/** Marks the session's own requests, whose 401 means "signed out" rather than "send the user to sign in". */
~~~~

with:

~~~~ts
import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpContext, HttpContextToken, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type LoginRequest, type MeResponse, type ProblemDetails, type SignInOptions } from '../api/types';

/** What the sign-in page offers when the API can't say: passwords, as before single sign-on. */
const LOCAL_ONLY: SignInOptions = { mode: 'local', microsoft: false, tenantName: null, microsoftAccount: null };

/** Marks the session's own requests, whose 401 means "signed out" rather than "send the user to sign in". */
~~~~

In `client/src/app/auth/auth.service.ts`, replace:

~~~~ts
  private readonly http = inject(HttpClient);
  private readonly current = signal<MeResponse | null>(null);
~~~~

with:

~~~~ts
  private readonly http = inject(HttpClient);
  private readonly document = inject(DOCUMENT);
  private readonly current = signal<MeResponse | null>(null);
~~~~

In `client/src/app/auth/auth.service.ts`, replace:

~~~~ts
    return user;
  }
~~~~

with:

~~~~ts
    return user;
  }

  /**
   * How people sign in, for the sign-in page (sub-project 6): the mode, whether Microsoft sign-in can start, the tenant's
   * name, and the Microsoft account the last refused Microsoft sign-in in this browser named. Passwords only when the
   * API can't be reached.
   */
  async signInOptions(): Promise<SignInOptions> {
    try {
      return await firstValueFrom(this.http.get<SignInOptions>(`${apiBase}/auth/sign-in-options`, this.session()));
    } catch {
      return LOCAL_ONLY;
    }
  }

  /**
   * Sends the browser to Microsoft to sign in (the API redirects it there), coming back to `returnUrl`, or to the sign-in
   * page saying why not. `differentAccount` asks Microsoft to offer another account than the one it remembers.
   */
  startMicrosoft(returnUrl: string, differentAccount = false): void {
    const query = new URLSearchParams({ returnUrl });
    if (differentAccount) {
      query.set('prompt', 'select_account');
    }

    this.document.location.assign(`${apiBase}/auth/microsoft?${query.toString()}`);
  }
~~~~

In `client/proxy.conf.mjs`, replace:

~~~~js
    .find((url) => url.startsWith('http://')) ?? 'http://localhost:5180';

export default {
~~~~

with:

~~~~js
    .find((url) => url.startsWith('http://')) ?? 'http://localhost:5180';

// Microsoft sends the browser back to /signin-oidc (sub-project 6), which the API answers too.
export default {
~~~~

In `client/proxy.conf.mjs`, replace:

~~~~js
  },
};
~~~~

with:

~~~~js
  },
  '/signin-oidc': {
    target,
    secure: false,
  },
};
~~~~


- [ ] **Step 4: Run the client's tests and lint**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
~~~~

Expected:

~~~~text
      Tests  1030 passed (1030)
All files pass linting.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/api/types.ts client/src/app/auth/sign-in-reason.ts client/src/app/auth/auth.service.ts client/src/app/auth/auth.service.spec.ts client/proxy.conf.mjs
git commit -q -F - <<'EOF'
feat(client): what the sign-in page offers, and starting a Microsoft sign-in

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: The sign-in page in Hybrid and SSO only

Decision 171. The page draws the mode the server says: the Microsoft button, the divider, the break-glass link and panel, and each Microsoft outcome's message (`MicrosoftNote`). Local is as before.

**Files:**
- Create: `client/src/app/shared/microsoft-mark.ts`, `client/src/app/sign-in/microsoft-note.ts`, `client/src/app/sign-in/break-glass.ts`
- Modify: `client/src/app/sign-in/sign-in.ts`
- Test: `client/src/app/sign-in/sign-in.spec.ts`

- [ ] **Step 1: Write the failing tests**

The existing tests get `signInOptions` (Local) and `startMicrosoft` in their stand-in for `AuthService`; the new ones are in "single sign-on".

In `client/src/app/sign-in/sign-in.spec.ts`, replace:

~~~~ts
  const signIn = vi.fn();
  const incorrect = 'The user name or password is incorrect.';
~~~~

with:

~~~~ts
  const signIn = vi.fn();
  const signInOptions = vi.fn();
  const startMicrosoft = vi.fn();
  const incorrect = 'The user name or password is incorrect.';
~~~~

In `client/src/app/sign-in/sign-in.spec.ts`, replace:

~~~~ts
    signIn.mockReset();
    await TestBed.configureTestingModule({
      imports: [SignIn],
      providers: [
        provideRouter(routes),
        { provide: AuthService, useValue: { signIn } },
        { provide: DEVELOPMENT_BUILD, useValue: development },
~~~~

with:

~~~~ts
    signIn.mockReset();
    signInOptions.mockReset().mockResolvedValue({ mode: 'local', microsoft: false, tenantName: null, microsoftAccount: null });
    startMicrosoft.mockReset();
    await TestBed.configureTestingModule({
      imports: [SignIn],
      providers: [
        provideRouter(routes),
        { provide: AuthService, useValue: { signIn, signInOptions, startMicrosoft } },
        { provide: DEVELOPMENT_BUILD, useValue: development },
~~~~

In `client/src/app/sign-in/sign-in.spec.ts`, replace:

~~~~ts
  beforeEach(() => configure());

  async function open(inputs: { returnUrl?: unknown; reason?: unknown } = {}): Promise<ComponentFixture<SignIn>> {
    const fixture = TestBed.createComponent(SignIn);
~~~~

with:

~~~~ts
  beforeEach(() => configure());

  async function open(inputs: { returnUrl?: unknown; reason?: unknown; microsoft?: unknown } = {}): Promise<ComponentFixture<SignIn>> {
    const fixture = TestBed.createComponent(SignIn);
~~~~

In `client/src/app/sign-in/sign-in.spec.ts`, replace:

~~~~ts
  }

  /** The text as read: the second line of a message (.note__sub) is a block of its own. */
  function text(element: Element | null | undefined): string {
~~~~

with:

~~~~ts
  }

  /** The text as read: the second line of a message (.note__sub) and the Microsoft account's tag (.msid) are blocks of their own. */
  function text(element: Element | null | undefined): string {
~~~~

In `client/src/app/sign-in/sign-in.spec.ts`, replace:

~~~~ts
    const copy = element.cloneNode(true) as Element;
    copy.querySelectorAll('.note__sub').forEach((line) => line.before(' '));
    return (copy.textContent ?? '').replace(/\s+/g, ' ').trim();
~~~~

with:

~~~~ts
    const copy = element.cloneNode(true) as Element;
    copy.querySelectorAll('.note__sub, .msid, .msid__v').forEach((line) => line.before(' '));
    return (copy.textContent ?? '').replace(/\s+/g, ' ').trim();
~~~~

In `client/src/app/sign-in/sign-in.spec.ts`, replace:

~~~~ts
  });
});
~~~~

with:

~~~~ts
  });

  describe('single sign-on', () => {
    const refused = 'VITALS couldn’t sign you in with a password.';

    function offers(mode: 'local' | 'hybrid' | 'sso', microsoftAccount: string | null = null, tenantName: string | null = 'Riverton County'): void {
      signInOptions.mockResolvedValue({ mode, microsoft: mode !== 'local', tenantName, microsoftAccount });
    }

    function microsoftButton(page: HTMLElement): HTMLButtonElement | null {
      return [...page.querySelectorAll<HTMLButtonElement>('button')].find((b) => /Microsoft/.test(b.textContent ?? '') && !b.classList.contains('linkbtn')) ?? null;
    }

    it('offers Microsoft and the password form as peers in Hybrid', async () => {
      offers('hybrid');
      const page = (await open()).nativeElement as HTMLElement;

      expect(text(page.querySelector('.head .sub'))).toBe('Use your Riverton County Microsoft account, or a VITALS user name and password.');
      expect(text(microsoftButton(page))).toBe('Sign in with Microsoft');
      expect(microsoftButton(page)!.classList.contains('btn--primary')).toBe(false);
      expect(text(page.querySelector('.or'))).toBe('or use a VITALS password');
      expect(text(page.querySelector('button[type=submit]'))).toBe('Sign in');
      expect(page.querySelector('app-break-glass')).toBeNull();
      expect(text(page.querySelector('.need'))).toBe('Need an account? Ask a VITALS administrator.');
    });

    it('makes Microsoft the way in for SSO only, with the password behind a small link', async () => {
      offers('sso', null, null);
      const fixture = await open();
      const page = fixture.nativeElement as HTMLElement;

      expect(text(page.querySelector('.head .sub'))).toBe('Use your work Microsoft account: the one you use for email and Teams.');
      expect(microsoftButton(page)!.classList.contains('btn--primary')).toBe(true);
      expect(page.querySelector('.or')).toBeNull();
      expect(page.querySelector('form')).toBeNull();
      expect(text(page.querySelector('.bglink__btn'))).toBe('Sign in with a VITALS password');
      expect(page.querySelector('.bglink__btn')!.getAttribute('aria-expanded')).toBe('false');
      expect(text(page.querySelector('.need'))).toBe('Need an account? Ask a VITALS administrator to add your work email.');

      page.querySelector<HTMLButtonElement>('.bglink__btn')!.click();
      await fixture.whenStable();

      expect(text(page.querySelector('.bg__t'))).toBe('VITALS password');
      expect(text(page.querySelector('.bg__who'))).toBe('Administrators only');
      expect(text(page.querySelector('.bg__note'))).toBe('For when Microsoft sign-in isn’t working. Only VITALS administrators can sign in this way, and every sign-in is recorded in the audit log.');
      expect(text(page.querySelector('button[type=submit]'))).toBe('Sign in with password');
      expect(page.querySelector('button[type=submit]')!.classList.contains('btn--primary')).toBe(false);
      expect(page.querySelector('#userName')!.getAttribute('aria-describedby')).toBe('bg-note');
      expect(document.activeElement).toBe(page.querySelector('#userName'));

      page.querySelector<HTMLButtonElement>('.bg__back')!.click();
      await fixture.whenStable();

      expect(page.querySelector('.bg')).toBeNull();
      expect(document.activeElement).toBe(page.querySelector('.bglink__btn'));
    });

    it('sends the browser to Microsoft, coming back where the user was going', async () => {
      offers('hybrid');
      const fixture = await open({ returnUrl: '/systems?page=2' });
      const page = fixture.nativeElement as HTMLElement;

      microsoftButton(page)!.click();
      await fixture.whenStable();

      expect(startMicrosoft).toHaveBeenCalledWith('/systems?page=2', false);
      expect(text(microsoftButton(page))).toBe('Going to Microsoft…');
      expect(microsoftButton(page)!.disabled).toBe(true);
      expect(page.querySelector<HTMLInputElement>('#userName')!.disabled).toBe(true);
      expect(text(page.querySelector('[role=status]'))).toBe('Taking you to Microsoft to sign in…');
    });

    it('never sends the browser anywhere but inside VITALS', async () => {
      offers('sso');
      const fixture = await open({ returnUrl: '//evil.example/' });

      microsoftButton(fixture.nativeElement as HTMLElement)!.click();
      await fixture.whenStable();

      expect(startMicrosoft).toHaveBeenCalledWith('/', false);
    });

    it.each([
      ['no-account', 'There’s no VITALS account for this Microsoft account. Microsoft jamie.ortiz@riverton.example VITALS lets in only people an administrator has added. Ask a VITALS administrator to create an account for jamie.ortiz@riverton.example, then sign in again.'],
      ['deactivated', 'The VITALS account for this Microsoft account is deactivated. Microsoft jamie.ortiz@riverton.example If you still need VITALS, ask a VITALS administrator to reactivate it.'],
      ['elsewhere', 'Your VITALS account is linked to a different Microsoft account. Microsoft jamie.ortiz@riverton.example If your Microsoft account was replaced, ask a VITALS administrator to unlink the old one. Your next sign-in then links this one.'],
      ['no-group', 'Your Microsoft account isn’t in a group that can use VITALS. Microsoft jamie.ortiz@riverton.example VITALS is open to members of chosen Riverton County groups. Ask a VITALS administrator to have you added, then sign in again.'],
      ['overage', 'VITALS couldn’t check your groups. Microsoft jamie.ortiz@riverton.example Your Microsoft account is in more groups than Microsoft sends at sign-in. Ask a VITALS administrator: in Microsoft Entra ID, the app can send only the groups assigned to it.'],
    ])('says why Microsoft sign-in was refused (%s), and offers a different Microsoft account', async (microsoft, said) => {
      offers('sso', 'jamie.ortiz@riverton.example');
      const fixture = await open({ microsoft, returnUrl: '/systems' });
      const page = fixture.nativeElement as HTMLElement;

      expect(message(page)).toBe(said);
      expect(page.querySelector('.msg .note--err')).not.toBeNull();
      expect(text(microsoftButton(page))).toBe('Use a different Microsoft account');

      microsoftButton(page)!.click();
      await fixture.whenStable();
      expect(startMicrosoft).toHaveBeenCalledWith('/systems', true);
      expect(message(page)).toBe('');
    });

    it('never names another organization’s account, and asks for a work one', async () => {
      organization.set('Riverton County IT');
      offers('hybrid', 'someone@contoso.example');
      const page = (await open({ microsoft: 'tenant' })).nativeElement as HTMLElement;
      organization.set(null);

      expect(message(page)).toBe(
        'That Microsoft account is from another organization. VITALS accepts only Riverton County IT’s Microsoft accounts. Use your work account, the one you use for email and Teams. If you signed in with a personal account, choose your work one this time.',
      );
      expect(page.querySelector('.msid')).toBeNull();
      expect(text(microsoftButton(page))).toBe('Sign in with Microsoft');
    });

    it('says a cancelled sign-in changed nothing, and what to do when Microsoft isn’t answering', async () => {
      offers('hybrid');
      const cancelled = (await open({ microsoft: 'cancelled' })).nativeElement as HTMLElement;
      const hybrid = (await open({ microsoft: 'unavailable' })).nativeElement as HTMLElement;
      offers('sso');
      const sso = (await open({ microsoft: 'unavailable' })).nativeElement as HTMLElement;

      expect(message(cancelled)).toBe('Microsoft sign-in didn’t finish. Nothing changed in VITALS. Sign in with Microsoft to try again.');
      expect(cancelled.querySelector('.msg .note--info')).not.toBeNull();
      expect(message(hybrid)).toBe('Microsoft sign-in isn’t answering. VITALS couldn’t reach Microsoft to start your sign-in. Try again in a few minutes. Meanwhile, you can sign in with a VITALS password below.');
      expect(message(sso)).toBe('Microsoft sign-in isn’t answering. VITALS couldn’t reach Microsoft to start your sign-in. Try again in a few minutes. If it’s urgent, a VITALS administrator can still sign in with a VITALS password.');
    });

    it('asks for an account for the person when the API no longer has the Microsoft account', async () => {
      offers('hybrid');
      const page = (await open({ microsoft: 'no-account' })).nativeElement as HTMLElement;

      expect(message(page)).toBe('There’s no VITALS account for this Microsoft account. VITALS lets in only people an administrator has added. Ask a VITALS administrator to create an account for you, then sign in again.');
    });

    it.each(['other', 'NO-ACCOUNT', ''])('ignores the unknown outcome %j', async (microsoft) => {
      offers('hybrid');
      const page = (await open({ microsoft })).nativeElement as HTMLElement;

      expect(message(page)).toBe('');
    });

    it('ignores a Microsoft outcome while sign-in is local', async () => {
      const page = (await open({ microsoft: 'no-account' })).nativeElement as HTMLElement;

      expect(message(page)).toBe('');
      expect(microsoftButton(page)).toBeNull();
    });

    it('refuses a password in SSO only with one answer, in the panel', async () => {
      offers('sso');
      signIn.mockRejectedValue(new Error(refused));
      const fixture = await open();
      const page = fixture.nativeElement as HTMLElement;
      page.querySelector<HTMLButtonElement>('.bglink__btn')!.click();
      await fixture.whenStable();

      await attempt(fixture, 'dwhitfield', 'Correct-Horse-9');

      expect(message(page)).toBe('');
      expect(text(page.querySelector('.bg .msg'))).toBe(`${refused} Check the user name and password. While Microsoft sign-in is required, only VITALS administrators can use a password. Everyone else: Sign in with Microsoft.`);
      expect(page.querySelector<HTMLInputElement>('#password')!.value).toBe('');
      expect(page.querySelector('#password')!.getAttribute('aria-invalid')).toBe('true');
      expect(page.querySelector('#password')!.getAttribute('aria-describedby')).toBe('bg-note signin-message');
    });

    it('says Microsoft may take the user straight back after a session ends or they sign out', async () => {
      offers('hybrid');
      const expired = (await open({ reason: 'expired', returnUrl: '/systems' })).nativeElement as HTMLElement;
      const signedOut = (await open({ reason: 'signed-out' })).nativeElement as HTMLElement;

      expect(message(expired)).toBe('Your session ended. Sign in to go back to Systems. VITALS signs you out after 8 hours without activity. If you’re still signed in to Microsoft, Sign in with Microsoft takes you straight back.');
      expect(message(signedOut)).toBe('You’re signed out of VITALS. You may still be signed in to Microsoft, so Sign in with Microsoft might not ask for your password. On a shared computer, close the browser to end that too.');
    });
  });
});
~~~~


- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/sign-in/sign-in.spec.ts 2>&1 | grep -E "^ +Tests ")
~~~~

Expected:

~~~~text
      Tests  18 failed | 59 passed (77)
~~~~

- [ ] **Step 3: The mark, the notes, break-glass and the page**

Create `client/src/app/shared/microsoft-mark.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * Microsoft's mark, in one colour (the text's), as the sign-in samples draw it: four squares. Decoration only, hidden from
 * screen readers; the control or label around it says "Microsoft".
 */
@Component({
  selector: 'app-microsoft-mark',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg class="ms" [class.ms--xs]="size() === 'xs'" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <rect x="2" y="2" width="9.5" height="9.5" /><rect x="12.5" y="2" width="9.5" height="9.5" /><rect x="2" y="12.5" width="9.5" height="9.5" /><rect x="12.5" y="12.5" width="9.5" height="9.5" />
    </svg>
  `,
  styles: `
    :host { display: contents; }
    .ms { flex: none; width: var(--icon-sm); height: var(--icon-sm); fill: currentColor; }
    .ms--xs { width: var(--icon-xs); height: var(--icon-xs); }
  `,
})
export class MicrosoftMark {
  readonly size = input<'sm' | 'xs'>('sm');
}
~~~~

Create `client/src/app/sign-in/microsoft-note.ts`:

~~~~ts
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { AuthMode } from '../api/types';
import type { MicrosoftOutcome } from '../auth/sign-in-reason';
import { MicrosoftMark } from '../shared/microsoft-mark';

/**
 * Why a Microsoft sign-in brought the person back to the sign-in page (the SSO samples' refusals, sign-in.html): what
 * happened, the Microsoft account it was (except another organization's, which VITALS doesn't read), and what to do. A
 * refusal never says anything about anyone else's account. Cancelling is information; everything else is an error.
 */
@Component({
  selector: 'app-microsoft-note',
  imports: [MicrosoftMark, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="note" [class.note--info]="outcome() === 'cancelled'" [class.note--err]="outcome() !== 'cancelled'">
      @if (outcome() === 'cancelled') {
        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9" /><path d="M12 11v6M12 7.5v.2" /></svg>
      } @else {
        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3.5L2.5 20h19z" /><path d="M12 10v4.5M12 17.3v.2" /></svg>
      }
      <p id="microsoft-message">
        @switch (outcome()) {
          @case ('cancelled') {
            <strong>Microsoft sign-in didn’t finish.</strong> Nothing changed in VITALS.<span class="note__sub">Sign in with Microsoft to try again.</span>
          }
          @case ('unavailable') {
            <strong>Microsoft sign-in isn’t answering.</strong> VITALS couldn’t reach Microsoft to start your sign-in. Try again in a few minutes.<span class="note__sub">{{ mode() === 'sso' ? 'If it’s urgent, a VITALS administrator can still sign in with a VITALS password.' : 'Meanwhile, you can sign in with a VITALS password below.' }}</span>
          }
          @case ('no-account') {
            <strong>There’s no VITALS account for this Microsoft account.</strong>
            <ng-container *ngTemplateOutlet="who" />
            <span class="note__sub">VITALS lets in only people an administrator has added. Ask a VITALS administrator to create an account for @if (account(); as email) {<b>{{ email }}</b>} @else {you}, then sign in again.</span>
          }
          @case ('deactivated') {
            <strong>The VITALS account for this Microsoft account is deactivated.</strong>
            <ng-container *ngTemplateOutlet="who" />
            <span class="note__sub">If you still need VITALS, ask a VITALS administrator to reactivate it.</span>
          }
          @case ('elsewhere') {
            <strong>Your VITALS account is linked to a different Microsoft account.</strong>
            <ng-container *ngTemplateOutlet="who" />
            <span class="note__sub">If your Microsoft account was replaced, ask a VITALS administrator to unlink the old one. Your next sign-in then links this one.</span>
          }
          @case ('no-group') {
            <strong>Your Microsoft account isn’t in a group that can use VITALS.</strong>
            <ng-container *ngTemplateOutlet="who" />
            <span class="note__sub">VITALS is open to members of chosen {{ tenantName() ?? 'Microsoft' }} groups. Ask a VITALS administrator to have you added, then sign in again.</span>
          }
          @case ('overage') {
            <strong>VITALS couldn’t check your groups.</strong>
            <ng-container *ngTemplateOutlet="who" />
            <span class="note__sub">Your Microsoft account is in more groups than Microsoft sends at sign-in. Ask a VITALS administrator: in Microsoft Entra ID, the app can send only the groups assigned to it.</span>
          }
          @case ('tenant') {
            <strong>That Microsoft account is from another organization.</strong> VITALS accepts only {{ whose() }} Microsoft accounts.<span class="note__sub">Use your work account, the one you use for email and Teams. If you signed in with a personal account, choose your work one this time.</span>
          }
        }
      </p>
    </div>
    <ng-template #who>
      @if (account(); as email) {
        <span class="msid"><span class="msid__k"><app-microsoft-mark size="xs" />Microsoft</span><span class="msid__v">{{ email }}</span></span>
      }
    </ng-template>
  `,
  styles: `
    :host { display: block; }
    .msid {
      display: flex; align-items: stretch; width: fit-content; max-width: 100%; margin: var(--s-2) 0 var(--s-1);
      border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); overflow: hidden;
    }
    .msid__k {
      display: flex; align-items: center; gap: var(--s-1); flex: none; padding: 0 var(--s-2);
      background: var(--c-block); color: var(--c-on-block);
      font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
    }
    .msid__v { min-width: 0; padding: var(--s-1) var(--s-2); font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-ink); overflow-wrap: anywhere; }
    @media (forced-colors: active) { .msid__k { border-right: var(--line) solid; } }
  `,
})
export class MicrosoftNote {
  readonly outcome = input.required<MicrosoftOutcome>();
  /** The Microsoft account the refusal named, when the API still has it for this browser. */
  readonly account = input<string | null>(null);
  readonly mode = input.required<AuthMode>();
  /** The tenant's name, as the Administrator gave it ("Riverton County"). */
  readonly tenantName = input<string | null>(null);
  /** The organization's name from Settings ("Riverton County IT"). */
  readonly organization = input<string | null>(null);

  protected readonly whose = computed(() => (this.organization() ? `${this.organization()}’s` : 'your organization’s'));
}
~~~~

Create `client/src/app/sign-in/break-glass.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, inject, model, output } from '@angular/core';

/**
 * Break-glass, while sign-in is SSO only (the SSO samples, sign-in.html): a small "Sign in with a VITALS password" link
 * that opens an amber-edged panel around the password form, which says it is for VITALS administrators when Microsoft
 * isn't working, and that every use is recorded in the audit log. "Use Microsoft sign-in instead" closes it again and
 * puts the focus back on the link. The panel's content (the messages and the form) is the sign-in page's.
 */
@Component({
  selector: 'app-break-glass',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (open()) {
      <section class="bg" aria-labelledby="bg-t">
        <div class="bg__head">
          <div class="bg__k">
            <h2 class="bg__t" id="bg-t">
              <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><circle cx="8" cy="15" r="4" /><path d="M11 12l9-9M16.5 6.5l3 3M14 9l2 2" /></svg>VITALS password
            </h2>
            <span class="bg__who">Administrators only</span>
          </div>
          <p class="bg__note" id="bg-note">For when Microsoft sign-in isn’t working. Only VITALS administrators can sign in this way, and every sign-in is recorded in the audit log.</p>
        </div>
        <ng-content />
        <button class="linkbtn bg__back" type="button" (click)="close()">Use Microsoft sign-in instead</button>
      </section>
    } @else {
      <p class="bglink">
        <button class="bglink__btn" type="button" aria-expanded="false" (click)="show()">
          <svg class="ico ico--xs" viewBox="0 0 24 24" aria-hidden="true"><circle cx="8" cy="15" r="4" /><path d="M11 12l9-9M16.5 6.5l3 3M14 9l2 2" /></svg>Sign in with a VITALS password
        </button>
      </p>
    }
  `,
  styles: `
    :host { display: block; }
    .bglink { display: flex; justify-content: center; }
    .bglink__btn {
      display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-1);
      border: 0; border-radius: var(--r-1); background: none; color: var(--c-steel);
      font-size: var(--fs-sm); font-weight: 500;
      text-decoration: underline; text-underline-offset: 2px; text-decoration-thickness: 1px; text-decoration-color: var(--c-hairline-strong);
    }
    .bglink__btn:hover { color: var(--c-link); text-decoration-color: currentColor; }
    .bg {
      display: flex; flex-direction: column; gap: var(--s-4);
      padding: var(--s-4) var(--s-4) var(--s-4) var(--s-5);
      background: var(--c-raised); border: var(--line) solid var(--c-hairline-strong);
      border-left: var(--s-1) solid var(--c-amber); border-radius: var(--r-1);
    }
    .bg__head { display: flex; flex-direction: column; gap: var(--s-2); }
    .bg__k { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2); flex-wrap: wrap; }
    .bg__t { display: inline-flex; align-items: center; gap: var(--s-2); font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .bg__who {
      display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-2);
      border: var(--line) solid var(--c-amber-line); border-radius: var(--r-1); background: var(--c-amber-soft); color: var(--c-ink);
      font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
    }
    .bg__note { font-size: var(--fs-sm); color: var(--c-steel); line-height: 1.45; }
    .bg__back { align-self: flex-start; }
    @media (max-width: 760px) { .bg { padding: var(--s-3) var(--s-3) var(--s-4) var(--s-4); } }
    @media (forced-colors: active) {
      .bg { border-left: var(--s-1) solid CanvasText; }
      .bglink__btn:focus-visible { outline: var(--line-2) solid CanvasText; }
    }
  `,
})
export class BreakGlass {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly open = model(false);

  /** The panel opened: the page puts the focus in its form. */
  readonly opened = output();

  protected show(): void {
    this.open.set(true);
    this.opened.emit();
  }

  protected close(): void {
    this.open.set(false);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLButtonElement>('.bglink__btn')?.focus(), { injector: this.injector });
  }
}
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
import { DOCUMENT } from '@angular/common';
import {
~~~~

with:

~~~~ts
import { DOCUMENT, NgTemplateOutlet } from '@angular/common';
import {
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
  Injector,
  afterNextRender,
~~~~

with:

~~~~ts
  Injector,
  PendingTasks,
  afterNextRender,
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
import { Router } from '@angular/router';
import { appVersion } from '../app-info';
import { safeReturnUrl } from '../auth/auth.guard';
import { AuthService } from '../auth/auth.service';
import { signInReasons } from '../auth/sign-in-reason';
import { DevTape } from '../dev-tape/dev-tape';
import { OrganizationService } from '../shared/organization.service';
import { screenName } from './screen-name';
~~~~

with:

~~~~ts
import { Router } from '@angular/router';
import type { SignInOptions } from '../api/types';
import { appVersion } from '../app-info';
import { safeReturnUrl } from '../auth/auth.guard';
import { AuthService } from '../auth/auth.service';
import { type MicrosoftOutcome, accountRefusals, microsoftOutcomes, signInReasons } from '../auth/sign-in-reason';
import { DevTape } from '../dev-tape/dev-tape';
import { MicrosoftMark } from '../shared/microsoft-mark';
import { OrganizationService } from '../shared/organization.service';
import { BreakGlass } from './break-glass';
import { MicrosoftNote } from './microsoft-note';
import { screenName } from './screen-name';
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
interface Failure {
  /** Refused credentials, an empty field, or anything else (lockout, rate limit, network): the API's own words. */
  readonly kind: 'incorrect' | 'empty' | 'other';
  readonly message: string;
~~~~

with:

~~~~ts
interface Failure {
  /**
   * Refused credentials, a password refused while sign-in is SSO only (one answer for every account), an empty field, or
   * anything else (lockout, rate limit, network): the API's own words.
   */
  readonly kind: 'incorrect' | 'refused' | 'empty' | 'other';
  readonly message: string;
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
const incorrectTitle = 'The user name or password is incorrect.';

/** VITALS spelled out, one word per letter. */
~~~~

with:

~~~~ts
const incorrectTitle = 'The user name or password is incorrect.';

/** The API's title for every refused password while sign-in is SSO only (AuthEndpoints.PasswordRefusedTitle). */
const passwordRefusedTitle = 'VITALS couldn’t sign you in with a password.';

/** VITALS spelled out, one word per letter. */
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
 * The sign-in page, as the Legend plate design sample (docs/design-samples/sign-in/legend-plate.html): VITALS spelled
 * out on a dark plate beside a quiet form for a local account's user name and password.
 */
@Component({
  selector: 'app-sign-in',
  imports: [DevTape],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
~~~~

with:

~~~~ts
 * The sign-in page, as the Legend plate design sample (docs/design-samples/sign-in/legend-plate.html): VITALS spelled
 * out on a dark plate beside a quiet form, in the sign-in mode the server says (the SSO samples, sign-in.html). Local:
 * a local account's user name and password. Hybrid: "Sign in with Microsoft" and the password form as peers. SSO only:
 * Microsoft is the way in, and the password form is behind a small break-glass link, for Administrators. Coming back from
 * Microsoft, the page says why (cancelled, Microsoft not answering, or refused, with the Microsoft account it was).
 */
@Component({
  selector: 'app-sign-in',
  imports: [BreakGlass, DevTape, MicrosoftMark, MicrosoftNote, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:pageshow)': 'going.set(false)' },
  template: `
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
            <h1>Sign in</h1>
            <p class="sub">Use your VITALS account, not your Windows sign‑in.</p>
          </div>

          <div class="msg">
            @for (failure of failures(); track failure.attempt) {
              <div class="note note--err" role="alert">
                <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3.5L2.5 20h19z"/><path d="M12 10v4.5M12 17.3v.2"/></svg>
                <p id="signin-message">
                  <strong>{{ failure.message }}</strong>
                  @if (failure.kind === 'incorrect') {
                    Check both and try again.<span class="note__sub">If it still fails, wait 15 minutes, then ask a VITALS administrator.</span>
                  }
                </p>
              </div>
            } @empty {
              @switch (reasonShown()) {
                @case ('expired') {
                  <div class="note note--info">
                    <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="8.5"/><path d="M12 7.5V12l3 2"/></svg>
                    <p>
                      <strong>Your session ended.</strong> Sign in to go back to
                      @if (returnScreen(); as screen) {<span class="trail">{{ screen }}</span>} @else {where you were}.<span class="note__sub">VITALS signs you out after 8 hours without activity.</span>
                    </p>
                  </div>
                }
                @case ('signed-out') {
                  <div class="note note--ok">
                    <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12.5l4.5 4.5L19 7.5"/></svg>
                    <p><strong>You’re signed out.</strong><span class="note__sub">On a shared computer, close the browser too.</span></p>
                  </div>
                }
              }
            }
          </div>
          <p class="sr-only" role="status">{{ busy() ? 'Signing in…' : '' }}</p>

          <!-- Single sign-on goes here when Auth:Mode allows it, as in the sample: a "Sign in with Microsoft" button,
               then "or use a VITALS account" above the form. Only local accounts exist for now (Auth:Mode Local). -->

          <form class="form" (submit)="submit($event)" novalidate [attr.aria-busy]="busy()">
~~~~

with:

~~~~ts
            <h1>Sign in</h1>
            <p class="sub">{{ sub() }}</p>
          </div>

          <div class="msg">
            @for (failure of failuresAbove(); track failure.attempt) {
              <ng-container *ngTemplateOutlet="failureNote; context: { $implicit: failure }" />
            } @empty {
              @if (outcomeShown(); as outcome) {
                <app-microsoft-note [outcome]="outcome" [account]="options()?.microsoftAccount ?? null" [mode]="mode()" [tenantName]="options()?.tenantName ?? null" [organization]="organization.name()" />
              } @else {
                @switch (reasonShown()) {
                  @case ('expired') {
                    <div class="note note--info">
                      <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="8.5"/><path d="M12 7.5V12l3 2"/></svg>
                      <p>
                        <strong>Your session ended.</strong> Sign in to go back to
                        @if (returnScreen(); as screen) {<span class="trail">{{ screen }}</span>} @else {where you were}.<span class="note__sub">VITALS signs you out after 8 hours without activity.@if (mode() !== 'local') { If you’re still signed in to Microsoft, Sign in with Microsoft takes you straight back.}</span>
                      </p>
                    </div>
                  }
                  @case ('signed-out') {
                    <div class="note note--ok">
                      <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12.5l4.5 4.5L19 7.5"/></svg>
                      @if (mode() === 'local') {
                        <p><strong>You’re signed out.</strong><span class="note__sub">On a shared computer, close the browser too.</span></p>
                      } @else {
                        <p><strong>You’re signed out of VITALS.</strong><span class="note__sub">You may still be signed in to Microsoft, so Sign in with Microsoft might not ask for your password. On a shared computer, close the browser to end that too.</span></p>
                      }
                    </div>
                  }
                }
              }
            }
          </div>
          <p class="sr-only" role="status">{{ status() }}</p>

          @if (options()) {
            @if (mode() !== 'local') {
              <button class="btn btn--lg btn--block" type="button" [class.btn--primary]="mode() === 'sso'" [disabled]="busy() || going()" (click)="startMicrosoft()">
                @if (going()) {
                  <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>Going to Microsoft…</span>
                } @else {
                  <app-microsoft-mark /><span>{{ differentAccount() ? 'Use a different Microsoft account' : 'Sign in with Microsoft' }}</span>
                }
              </button>
            }
            @if (mode() === 'hybrid') {
              <p class="or">or use a VITALS password</p>
            }
            @if (mode() === 'sso') {
              <app-break-glass [(open)]="breakGlass" (opened)="focusUserName()">
                <div class="msg">
                  @for (failure of failuresInPanel(); track failure.attempt) {
                    <ng-container *ngTemplateOutlet="failureNote; context: { $implicit: failure }" />
                  }
                </div>
                <ng-container *ngTemplateOutlet="passwordForm" />
              </app-break-glass>
            } @else {
              <ng-container *ngTemplateOutlet="passwordForm" />
            }

            <p class="need">{{ mode() === 'sso' ? 'Need an account? Ask a VITALS administrator to add your work email.' : 'Need an account? Ask a VITALS administrator.' }}</p>
          }
        </div>
      </main>
    </div>

    <ng-template #failureNote let-failure>
      <div class="note note--err" role="alert">
        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3.5L2.5 20h19z"/><path d="M12 10v4.5M12 17.3v.2"/></svg>
        <p id="signin-message">
          <strong>{{ failure.message }}</strong>
          @if (failure.kind === 'incorrect') {
            Check both and try again.<span class="note__sub">If it still fails, wait 15 minutes, then ask a VITALS administrator.</span>
          } @else if (failure.kind === 'refused') {
            Check the user name and password.<span class="note__sub">While Microsoft sign-in is required, only VITALS administrators can use a password. Everyone else: Sign in with Microsoft.</span>
          }
        </p>
      </div>
    </ng-template>

    <ng-template #passwordForm>
          <form class="form" (submit)="submit($event)" novalidate [attr.aria-busy]="busy()">
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
                required
                [disabled]="busy()"
                [attr.aria-invalid]="isInvalid('userName')"
~~~~

with:

~~~~ts
                required
                [disabled]="busy() || going()"
                [attr.aria-invalid]="isInvalid('userName')"
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
                  required
                  [disabled]="busy()"
                  [attr.aria-invalid]="isInvalid('password')"
~~~~

with:

~~~~ts
                  required
                  [disabled]="busy() || going()"
                  [attr.aria-invalid]="isInvalid('password')"
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
                  [attr.aria-label]="revealed() ? 'Hide password' : 'Show password'"
                  [disabled]="busy()"
                  (click)="revealed.set(!revealed())"
~~~~

with:

~~~~ts
                  [attr.aria-label]="revealed() ? 'Hide password' : 'Show password'"
                  [disabled]="busy() || going()"
                  (click)="revealed.set(!revealed())"
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
            </div>
            <button class="btn btn--primary btn--lg btn--block" type="submit" [attr.aria-disabled]="busy() ? 'true' : null">
              <span>{{ busy() ? 'Signing in…' : 'Sign in' }}</span>
            </button>
          </form>

          <p class="need">Need an account? Ask a VITALS administrator.</p>
        </div>
      </main>
    </div>
  `,
~~~~

with:

~~~~ts
            </div>
            <button class="btn btn--lg btn--block" type="submit" [class.btn--primary]="mode() !== 'sso'" [attr.aria-disabled]="busy() ? 'true' : null">
              <span>{{ busy() ? 'Signing in…' : mode() === 'sso' ? 'Sign in with password' : 'Sign in' }}</span>
            </button>
          </form>
    </ng-template>
  `,
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
    .form { display: flex; flex-direction: column; gap: var(--s-5); }
    .need { font-size: var(--fs-sm); color: var(--c-steel); padding-top: var(--s-4); border-top: var(--line) solid var(--c-hairline); }
~~~~

with:

~~~~ts
    .form { display: flex; flex-direction: column; gap: var(--s-5); }
    app-break-glass .form { gap: var(--s-4); }
    .or {
      display: flex; align-items: center; gap: var(--s-3);
      font: 600 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel);
    }
    .or::before, .or::after { content: ""; flex: 1 1 0; border-top: var(--line) solid var(--c-hairline-strong); }
    .btn:disabled { cursor: progress; opacity: 0.85; }
    .need { font-size: var(--fs-sm); color: var(--c-steel); padding-top: var(--s-4); border-top: var(--line) solid var(--c-hairline); }
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
  readonly reason = input<string | undefined, unknown>(undefined, { transform: onlyAString });

  protected readonly legend = legendWords;
~~~~

with:

~~~~ts
  readonly reason = input<string | undefined, unknown>(undefined, { transform: onlyAString });

  /** How a Microsoft sign-in ended, when the API sent the browser back here (`microsoftOutcomes`); any other value is ignored. */
  readonly microsoft = input<string | undefined, unknown>(undefined, { transform: onlyAString });

  /** What the server offers: until it answers, only the head and any message show. */
  protected readonly options = signal<SignInOptions | null>(null);
  protected readonly mode = computed(() => this.options()?.mode ?? 'local');

  /** The browser is on its way to Microsoft. */
  protected readonly going = signal(false);

  /** SSO only: the break-glass panel with the password form is open. */
  protected readonly breakGlass = signal(false);

  /** Under the heading: which account to use, in this mode. */
  protected readonly sub = computed(() => {
    const tenant = this.options()?.tenantName ?? 'work';
    switch (this.mode()) {
      case 'hybrid':
        return `Use your ${tenant} Microsoft account, or a VITALS user name and password.`;
      case 'sso':
        return `Use your ${tenant} Microsoft account: the one you use for email and Teams.`;
      default:
        return 'Use your VITALS account, not your Windows sign‑in.';
    }
  });

  protected readonly legend = legendWords;
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
  });

  /** The name of the screen the user goes back to ("Systems"), if the return URL is a known screen inside the app. */
~~~~

with:

~~~~ts
  });

  /** How the Microsoft sign-in ended, until the next attempt; only while Microsoft sign-in is on. */
  protected readonly outcomeShown = computed(() => {
    const outcome = microsoftOutcomes.find((o) => o === this.microsoft());
    return !this.attempted() && this.mode() !== 'local' && outcome ? outcome : null;
  });

  /** After a refusal tied to the Microsoft account, the button offers another account (the same one would be refused again). */
  protected readonly differentAccount = computed(() => {
    const outcome: MicrosoftOutcome | null = this.outcomeShown();
    return outcome !== null && accountRefusals.includes(outcome);
  });

  /** In SSO only, the password's messages are in the break-glass panel, beside its form. */
  protected readonly failuresAbove = computed(() => (this.mode() === 'sso' ? [] : this.failures()));
  protected readonly failuresInPanel = computed(() => (this.mode() === 'sso' ? this.failures() : []));

  protected readonly status = computed(() => (this.busy() ? 'Signing in…' : this.going() ? 'Taking you to Microsoft to sign in…' : ''));

  /** The name of the screen the user goes back to ("Systems"), if the return URL is a known screen inside the app. */
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
  });

  protected readonly userNameDescribedBy = computed(() => (this.error()?.fields.includes('userName') ? 'signin-message' : null));
  protected readonly passwordDescribedBy = computed(
    () => [this.capsLock() ? 'caps-lock' : '', this.error()?.fields.includes('password') ? 'signin-message' : ''].filter(Boolean).join(' ') || null,
  );

  private readonly userNameInput = viewChild.required<ElementRef<HTMLInputElement>>('userNameInput');
  private readonly passwordInput = viewChild.required<ElementRef<HTMLInputElement>>('passwordInput');
  private attempts = 0;

  protected isInvalid(field: Field): 'true' | null {
~~~~

with:

~~~~ts
  });

  /** In SSO only, the fields are described by the panel's note too: it says who the form is for. */
  protected readonly userNameDescribedBy = computed(
    () => [this.mode() === 'sso' ? 'bg-note' : '', this.error()?.fields.includes('userName') ? 'signin-message' : ''].filter(Boolean).join(' ') || null,
  );
  protected readonly passwordDescribedBy = computed(
    () =>
      [this.mode() === 'sso' ? 'bg-note' : '', this.capsLock() ? 'caps-lock' : '', this.error()?.fields.includes('password') ? 'signin-message' : '']
        .filter(Boolean)
        .join(' ') || null,
  );

  private readonly userNameInput = viewChild<ElementRef<HTMLInputElement>>('userNameInput');
  private readonly passwordInput = viewChild<ElementRef<HTMLInputElement>>('passwordInput');
  private attempts = 0;

  constructor() {
    void inject(PendingTasks).run(async () => this.options.set(await this.auth.signInOptions()));
  }

  /** To Microsoft, coming back where the user was going; after a refusal tied to the account, Microsoft offers another. */
  protected startMicrosoft(): void {
    if (this.going() || this.busy()) {
      return;
    }

    const differentAccount = this.differentAccount();
    this.attempted.set(true);
    this.error.set(null);
    this.going.set(true);
    this.auth.startMicrosoft(safeReturnUrl(this.returnUrl()), differentAccount);
  }

  /** The break-glass panel opened: the cursor goes to the user name. */
  protected focusUserName(): void {
    afterNextRender(() => this.userNameInput()?.nativeElement.focus(), { injector: this.injector });
  }

  protected isInvalid(field: Field): 'true' | null {
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
      this.password.set('');
      this.passwordInput().nativeElement.value = '';
      signedIn = true;
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Sign-in failed. Try again.';
      if (message === incorrectTitle) {
        // As in the sample: the password is cleared and marked, the user name kept. The field is cleared directly too:
        // the [value] binding can't see a change when the page didn't render between typing and submitting.
        this.password.set('');
        this.passwordInput().nativeElement.value = '';
        this.fail({ kind: 'incorrect', message, fields: ['password'] }, ['password'], this.passwordInput());
      } else {
~~~~

with:

~~~~ts
      this.password.set('');
      this.clearPassword();
      signedIn = true;
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Sign-in failed. Try again.';
      if (message === incorrectTitle || message === passwordRefusedTitle) {
        // As in the sample: the password is cleared and marked, the user name kept. The field is cleared directly too:
        // the [value] binding can't see a change when the page didn't render between typing and submitting.
        this.password.set('');
        this.clearPassword();
        this.fail({ kind: message === incorrectTitle ? 'incorrect' : 'refused', message, fields: ['password'] }, ['password'], this.passwordInput());
      } else {
~~~~

In `client/src/app/sign-in/sign-in.ts`, replace:

~~~~ts
  }

  /** Shows why, and puts the cursor where the user can fix it, once the fields are enabled again. */
  private fail(failure: Omit<Failure, 'attempt'>, invalid: readonly Field[], field: ElementRef<HTMLInputElement>): void {
    this.error.set({ ...failure, attempt: ++this.attempts });
    this.invalid.set(invalid);
    afterNextRender(() => field.nativeElement.focus(), { injector: this.injector });
  }
~~~~

with:

~~~~ts
  }

  private clearPassword(): void {
    const input = this.passwordInput();
    if (input) {
      input.nativeElement.value = '';
    }
  }

  /** Shows why, and puts the cursor where the user can fix it, once the fields are enabled again. */
  private fail(failure: Omit<Failure, 'attempt'>, invalid: readonly Field[], field: ElementRef<HTMLInputElement> | undefined): void {
    this.error.set({ ...failure, attempt: ++this.attempts });
    this.invalid.set(invalid);
    afterNextRender(() => field?.nativeElement.focus(), { injector: this.injector });
  }
~~~~


- [ ] **Step 4: Run the client's tests, lint and build**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
      Tests  1048 passed (1048)
All files pass linting.
                    | Initial total          | 536.41 kB
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/shared/microsoft-mark.ts client/src/app/sign-in/microsoft-note.ts client/src/app/sign-in/break-glass.ts client/src/app/sign-in/sign-in.ts client/src/app/sign-in/sign-in.spec.ts
git commit -q -F - <<'EOF'
feat(client): the sign-in page in Hybrid and SSO only: Sign in with Microsoft, break-glass, and every Microsoft outcome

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

Plan 3, `2026-10-09-sso-3-admin-and-users.md`: the Admin Sign-in page, the Users additions, the end-to-end tests and the documents.
