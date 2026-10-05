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
