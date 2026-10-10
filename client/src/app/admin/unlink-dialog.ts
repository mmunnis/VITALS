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
