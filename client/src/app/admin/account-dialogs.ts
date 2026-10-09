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
