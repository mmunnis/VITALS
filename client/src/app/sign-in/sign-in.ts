import { DOCUMENT, NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  Injector,
  PendingTasks,
  afterNextRender,
  computed,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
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

type Field = 'userName' | 'password';

/** Why the last attempt failed. The attempt number is its identity (see `failures`). */
interface Failure {
  /**
   * Refused credentials, a password refused while sign-in is SSO only (one answer for every account), an empty field, or
   * anything else (lockout, rate limit, network): the API's own words.
   */
  readonly kind: 'incorrect' | 'refused' | 'empty' | 'other';
  readonly message: string;
  readonly attempt: number;
  /** The fields the message describes, for aria-describedby. */
  readonly fields: readonly Field[];
}

/** The API's title for a wrong user name or password (AuthEndpoints.IncorrectTitle). Lockouts and the rest say more. */
const incorrectTitle = 'The user name or password is incorrect.';

/** The API's title for every refused password while sign-in is SSO only (AuthEndpoints.PasswordRefusedTitle). */
const passwordRefusedTitle = 'VITALS couldn’t sign you in with a password.';

/** VITALS spelled out, one word per letter. */
const legendWords = ['Vended', 'In-house', 'Technology', 'Asset', 'Library', 'System'];

/** A repeated query parameter (`?returnUrl=/a&returnUrl=/b`) arrives as an array: only a single string is a value. */
function onlyAString(value: unknown): string | undefined {
  return typeof value === 'string' ? value : undefined;
}

/**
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
    <app-dev-tape />
    <div class="page">
      <aside class="legend" aria-labelledby="legend-title">
        <div class="legend__strip">
          <h2 id="legend-title" class="legend__title">VITALS</h2>
          <span class="mono">{{ instance }}</span>
        </div>
        <div class="legend__head" aria-hidden="true"><span>Letter</span><span>Stands for</span></div>
        <ol class="legend__rows">
          @for (word of legend; track word) {
            <li class="legend__row">
              <span class="legend__g" aria-hidden="true">{{ word[0] }}</span>
              <span class="legend__w">
                <span class="legend__word" aria-hidden="true"><b>{{ word[0] }}</b>{{ word.slice(1) }}</span>
                <span class="sr-only">{{ word }}</span>
              </span>
            </li>
          }
        </ol>
      </aside>

      <main class="side">
        <div class="side__inner">
          <div class="head">
            <p class="eyebrow">{{ organization.name() ?? 'VITALS' }}</p>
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
            <div class="fld">
              <label class="flabel" for="userName">User name</label>
              <input
                #userNameInput
                class="input"
                id="userName"
                name="userName"
                autocomplete="username"
                autocapitalize="none"
                spellcheck="false"
                required
                [disabled]="busy() || going()"
                [attr.aria-invalid]="isInvalid('userName')"
                [attr.aria-describedby]="userNameDescribedBy()"
                [value]="userName()"
                (input)="edit('userName', $event)"
              />
            </div>
            <div class="fld">
              <label class="flabel" for="password">Password</label>
              <div class="pw">
                <input
                  #passwordInput
                  class="input"
                  id="password"
                  name="password"
                  [type]="revealed() ? 'text' : 'password'"
                  autocomplete="current-password"
                  autocapitalize="none"
                  autocorrect="off"
                  spellcheck="false"
                  required
                  [disabled]="busy() || going()"
                  [attr.aria-invalid]="isInvalid('password')"
                  [attr.aria-describedby]="passwordDescribedBy()"
                  [value]="password()"
                  (input)="edit('password', $event)"
                  (keydown)="checkCapsLock($event)"
                  (keyup)="checkCapsLock($event)"
                  (blur)="capsLock.set(false)"
                />
                <button
                  class="pw__toggle"
                  type="button"
                  aria-controls="password"
                  [attr.aria-label]="revealed() ? 'Hide password' : 'Show password'"
                  [disabled]="busy() || going()"
                  (click)="revealed.set(!revealed())"
                >
                  @if (revealed()) {
                    <svg class="ico ico--xs" viewBox="0 0 24 24" aria-hidden="true"><path d="M3 3l18 18"/><path d="M10.6 5.1A10 10 0 0 1 12 5c6.4 0 10 7 10 7a17 17 0 0 1-3 3.8M6.5 6.6A17 17 0 0 0 2 12s3.6 7 10 7a9.6 9.6 0 0 0 4.4-1.1"/></svg>
                  } @else {
                    <svg class="ico ico--xs" viewBox="0 0 24 24" aria-hidden="true"><path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/></svg>
                  }
                  <span>{{ revealed() ? 'Hide' : 'Show' }}</span>
                </button>
              </div>
              @if (capsLock()) {
                <p class="caps" id="caps-lock">
                  <svg class="ico ico--xs" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 4l-7 7h4v4h6v-4h4z"/><path d="M9 19h6"/></svg>Caps Lock is on.
                </p>
              }
            </div>
            <button class="btn btn--lg btn--block" type="submit" [class.btn--primary]="mode() !== 'sso'" [attr.aria-disabled]="busy() ? 'true' : null">
              <span>{{ busy() ? 'Signing in…' : mode() === 'sso' ? 'Sign in with password' : 'Sign in' }}</span>
            </button>
          </form>
    </ng-template>
  `,
  styles: `
    :host { display: flex; flex-direction: column; min-height: 100vh; }

    .page { flex: 1 1 auto; display: grid; grid-template-columns: minmax(var(--legend-w-min), var(--legend-w)) minmax(0, 1fr); }

    /* The legend: VITALS spelled out, one stencil letter per row */
    .legend {
      display: flex; flex-direction: column;
      background: var(--c-rail); color: var(--c-rail-ink-strong);
      border-right: var(--line-3) solid var(--c-amber);
    }
    .legend__strip, .legend__head {
      display: flex; justify-content: space-between; gap: var(--s-4);
      font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
      color: var(--c-rail-ink);
    }
    .legend__strip { padding: var(--s-3) var(--s-5); border-bottom: var(--line) solid var(--c-rail-line); }
    .legend__head { display: grid; grid-template-columns: var(--plate-block) minmax(0, 1fr); padding: 0; border-bottom: var(--line-2) solid var(--c-rail-ink); }
    .legend__head span { padding: var(--s-2) var(--s-5); }
    .legend__head span:first-child { text-align: center; border-right: var(--line) solid var(--c-rail-line); }
    .legend__rows { flex: 1 1 auto; display: grid; grid-template-rows: repeat(6, minmax(0, 1fr)); }
    .legend__row { display: grid; grid-template-columns: var(--plate-block) minmax(0, 1fr); border-bottom: var(--line) solid var(--c-rail-line); min-height: 0; }
    .legend__row:last-child { border-bottom: 0; }
    .legend__g {
      display: grid; place-items: center; border-right: var(--line) solid var(--c-rail-line);
      font: 700 var(--fs-legend)/0.82 var(--f-label); color: var(--c-rail-ink-strong);
    }
    .legend__w { display: flex; flex-direction: column; justify-content: center; gap: var(--s-1); padding: 0 var(--s-5); min-width: 0; }
    .legend__word {
      font: 600 var(--fs-3xl)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase;
      color: var(--c-rail-ink);
    }
    .legend__word b { font-weight: 700; color: var(--c-rail-ink-strong); }
    .legend__title { font: inherit; }
    .legend__strip .mono { font: 400 var(--fs-mono-sm)/1.2 var(--f-mono); letter-spacing: 0; text-transform: none; }

    /* The form side: quiet */
    .side { display: flex; flex-direction: column; background: var(--c-panel); min-width: 0; }
    .side__inner {
      flex: 1 1 auto; width: 100%; max-width: calc(var(--signin-form-w) + var(--s-8) * 2);
      margin: 0 auto; padding: var(--s-9) var(--s-8);
      display: flex; flex-direction: column; justify-content: center; gap: var(--s-6);
    }
    .eyebrow { font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .head { display: flex; flex-direction: column; gap: var(--s-2); }
    .head h1 { font: 700 var(--fs-3xl)/0.95 var(--f-label); letter-spacing: 0.005em; }
    .head .sub { color: var(--c-steel); font-size: var(--fs-md); }
    .form { display: flex; flex-direction: column; gap: var(--s-5); }
    app-break-glass .form { gap: var(--s-4); }
    .or {
      display: flex; align-items: center; gap: var(--s-3);
      font: 600 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel);
    }
    .or::before, .or::after { content: ""; flex: 1 1 0; border-top: var(--line) solid var(--c-hairline-strong); }
    .btn:disabled { cursor: progress; opacity: 0.85; }
    .need { font-size: var(--fs-sm); color: var(--c-steel); padding-top: var(--s-4); border-top: var(--line) solid var(--c-hairline); }

    /* Tablet */
    @media (max-width: 1080px) {
      :host { --legend-w-min: 340px; --plate-block: 120px; }
      .legend__word { font-size: var(--fs-2xl); }
      .side__inner { padding: var(--s-8) var(--s-6); }
    }
    /* Phone: the legend folds into a strip of six cells */
    @media (max-width: 760px) {
      .page { grid-template-columns: minmax(0, 1fr); grid-template-rows: auto 1fr; }
      .legend { border-right: 0; border-bottom: var(--line-3) solid var(--c-amber); }
      .legend__strip { padding: var(--s-2) var(--s-3); }
      .legend__head { display: none; }
      .legend__rows { grid-template-rows: none; grid-template-columns: repeat(6, minmax(0, 1fr)); }
      .legend__row { grid-template-columns: minmax(0, 1fr); border-bottom: 0; border-right: var(--line) solid var(--c-rail-line); }
      .legend__row:last-child { border-right: 0; }
      .legend__g { font-size: var(--fs-legend-sm); border-right: 0; padding: var(--s-2) 0 var(--s-1); }
      .legend__w { padding: 0 0 var(--s-2); align-items: center; }
      .legend__word { font-size: var(--fs-3xs); font-weight: 600; letter-spacing: 0.02em; }
      .legend__word b { font-weight: 600; }
      .side__inner { padding: var(--s-6) var(--s-4) var(--s-7); justify-content: flex-start; gap: var(--s-5); }
      .head h1 { font-size: var(--fs-2xl); }
    }
  `,
})
export class SignIn {
  private readonly auth = inject(AuthService);
  protected readonly organization = inject(OrganizationService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);

  /** Where to go after signing in (the query parameter the guard and the 401 handler set). */
  readonly returnUrl = input<string | undefined, unknown>(undefined, { transform: onlyAString });

  /** Why the page opened (`signInReasons`); any other value is ignored. */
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

  /** This server and the client's version, as on the sample's legend. */
  protected readonly instance = [inject(DOCUMENT).location.host, appVersion].filter(Boolean).join(' · ');

  protected readonly userName = signal('');
  protected readonly password = signal('');
  protected readonly busy = signal(false);
  protected readonly revealed = signal(false);
  protected readonly capsLock = signal(false);
  protected readonly error = signal<Failure | null>(null);
  private readonly invalid = signal<readonly Field[]>([]);

  /** Once the user tries to sign in, the reason the page opened gives way to the outcome. */
  private readonly attempted = signal(false);

  /** At most one failure. The attempt number is its identity, so every refusal is a new element that a screen reader announces again, even with the same words. */
  protected readonly failures = computed(() => {
    const failure = this.error();
    return failure ? [failure] : [];
  });

  protected readonly reasonShown = computed(() => {
    const reason = this.reason();
    return !this.attempted() && (reason === signInReasons.expired || reason === signInReasons.signedOut) ? reason : null;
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
  protected readonly returnScreen = computed(() => {
    const returnUrl = this.returnUrl();
    const path = safeReturnUrl(returnUrl);
    return path === returnUrl ? screenName(this.router, path) : null;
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
    return this.invalid().includes(field) ? 'true' : null;
  }

  /** Keeps the value; a field the user fills in is no longer called invalid (the message stays until the next attempt). */
  protected edit(field: Field, event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    (field === 'userName' ? this.userName : this.password).set(value);
    if (value) {
      this.invalid.update((fields) => fields.filter((f) => f !== field));
    }
  }

  /** The real keyboard state, on every key in the password field. */
  protected checkCapsLock(event: KeyboardEvent): void {
    if (typeof event.getModifierState === 'function') {
      this.capsLock.set(event.getModifierState('CapsLock'));
    }
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }

    this.attempted.set(true);
    const userName = this.userName().trim();
    if (!userName || !this.password()) {
      const empty = (['userName', 'password'] as const).filter((field) => (field === 'userName' ? !userName : !this.password()));
      this.fail({ kind: 'empty', message: 'Enter your user name and password.', fields: empty }, empty, empty[0] === 'userName' ? this.userNameInput() : this.passwordInput());
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    this.invalid.set([]);
    let signedIn = false;
    try {
      await this.auth.signIn(userName, this.password());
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
        // Lockout, rate limit, no connection: nothing the user typed is known to be wrong.
        this.fail({ kind: 'other', message, fields: ['password'] }, [], this.passwordInput());
      }
    }

    // Still busy while the app opens the next screen, so a second submit can't sign in twice.
    if (signedIn) {
      await this.leave();
    }

    this.busy.set(false);
  }

  /**
   * Goes where the user was going. The session is live by now, so a navigation that fails is never a refused sign-in:
   * it falls back to the start page, and if that fails too the user stays here, signed in.
   */
  private async leave(): Promise<void> {
    const returnUrl = safeReturnUrl(this.returnUrl());
    for (const url of returnUrl === '/' ? ['/'] : [returnUrl, '/']) {
      try {
        await this.router.navigateByUrl(url);
        return;
      } catch {
        // Try the next one.
      }
    }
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
}
