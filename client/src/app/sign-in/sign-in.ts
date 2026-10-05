import { ChangeDetectionStrategy, Component, type ElementRef, computed, inject, input, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { safeReturnUrl } from '../auth/auth.guard';

/** The sign-in page: a local account's user name and password. */
@Component({
  selector: 'app-sign-in',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="signin">
      <div class="signin__plate">
        <div class="signin__brand">
          <span class="logo-mark" aria-hidden="true">V</span>
          <span>
            <span class="logo-word">VITALS</span>
            <span class="signin__tag">Vended and In-house Technology Asset Library System</span>
          </span>
        </div>
        <form class="signin__form" (submit)="submit($event)" novalidate>
          <h1 class="signin__title">Sign in</h1>
          @for (failure of failures(); track failure.attempt) {
            <p class="signin__error" id="signin-error" role="alert">{{ failure.message }}</p>
          }
          <label class="label" for="userName">User name</label>
          <input
            #userNameInput
            id="userName"
            name="userName"
            autocomplete="username"
            required
            [attr.aria-invalid]="invalid()"
            [attr.aria-describedby]="describedBy()"
            [value]="userName()"
            (input)="userName.set(valueOf($event))"
          />
          <label class="label" for="password">Password</label>
          <input
            #passwordInput
            id="password"
            name="password"
            type="password"
            autocomplete="current-password"
            required
            [attr.aria-invalid]="invalid()"
            [attr.aria-describedby]="describedBy()"
            [value]="password()"
            (input)="password.set(valueOf($event))"
          />
          <button class="btn btn--primary" type="submit" [disabled]="busy()">
            {{ busy() ? 'Signing in…' : 'Sign in' }}
          </button>
        </form>
      </div>
    </main>
  `,
  styles: `
    .signin { min-height: 100vh; display: grid; place-items: center; padding: var(--s-6) var(--s-4); }
    .signin__plate {
      width: 100%; max-width: 400px;
      background: var(--c-panel); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2);
      box-shadow: var(--sh-1);
    }
    .signin__brand {
      display: flex; align-items: center; gap: var(--s-3); padding: var(--s-4) var(--s-5);
      background: var(--c-block); color: var(--c-on-block); border-bottom: var(--line-3) solid var(--c-amber);
    }
    .signin__brand .logo-word { display: block; font-size: var(--fs-lg); }
    .signin__tag { display: block; color: var(--c-on-block-dim); font-size: var(--fs-xs); }
    .signin__form { display: flex; flex-direction: column; gap: var(--s-2); padding: var(--s-5); }
    .signin__title { font: 700 var(--fs-xl)/1.1 var(--f-label); letter-spacing: 0.005em; margin-bottom: var(--s-2); }
    .signin__form .label { margin-top: var(--s-2); }
    .signin__form input {
      height: var(--control-h); padding: 0 var(--s-3);
      background: var(--c-raised); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1);
    }
    .signin__form input:focus { outline: var(--line-2) solid transparent; border-color: var(--c-focus); box-shadow: var(--ring); }
    .signin__form .btn { margin-top: var(--s-4); }
    .signin__error {
      padding: var(--s-2) var(--s-3); border-left: var(--line-3) solid var(--c-red);
      background: var(--c-red-soft); font-size: var(--fs-sm);
    }
  `,
})
export class SignIn {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  /** Where to go after signing in (the query parameter the guard sets). */
  readonly returnUrl = input<string>();

  protected readonly userName = signal('');
  protected readonly password = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<{ message: string; attempt: number } | null>(null);

  /** At most one failure. The attempt number is its identity, so every refusal is a new element that a screen reader announces again, even with the same words. */
  protected readonly failures = computed(() => {
    const failure = this.error();
    return failure ? [failure] : [];
  });

  protected readonly invalid = computed(() => (this.error() ? 'true' : null));
  protected readonly describedBy = computed(() => (this.error() ? 'signin-error' : null));

  private readonly userNameInput = viewChild.required<ElementRef<HTMLInputElement>>('userNameInput');
  private readonly passwordInput = viewChild.required<ElementRef<HTMLInputElement>>('passwordInput');
  private attempts = 0;

  protected valueOf(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }

    if (!this.userName().trim() || !this.password()) {
      this.fail('Enter your user name and password.', this.userName().trim() ? this.passwordInput() : this.userNameInput());
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      await this.auth.signIn(this.userName().trim(), this.password());
      this.password.set('');
      await this.router.navigateByUrl(safeReturnUrl(this.returnUrl()));
    } catch (error) {
      this.fail(error instanceof Error ? error.message : 'Sign-in failed. Try again.', this.passwordInput());
    } finally {
      this.busy.set(false);
    }
  }

  /** Shows why, and puts the cursor where the user can fix it. */
  private fail(message: string, field: ElementRef<HTMLInputElement>): void {
    this.error.set({ message, attempt: ++this.attempts });
    field.nativeElement.focus();
  }
}
