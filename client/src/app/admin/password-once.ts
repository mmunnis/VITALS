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
