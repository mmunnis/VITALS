import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import { type Administrator, type SuggestedEmail, type UserActivity, type UserDetail, apiBase } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { OrganizationService } from '../shared/organization.service';
import { isNotFound, loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { ChangePasswordDialog } from '../shell/change-password-dialog';
import { AccountActivity } from './account-activity';
import { type AccountDialogKind, AccountDialogs } from './account-dialogs';
import { AdminIcon } from './admin-icon';
import { initials, ladder, listed, longDate, timeOf } from './admin-words';
import { MicrosoftPanel } from './microsoft-panel';
import { MicrosoftTag } from './microsoft-tag';
import { UnlinkDialog } from './unlink-dialog';
import { UserDialog } from './user-dialog';
import { createdWords, firstName, roleOf, roleText, seenWords, statusWords, suggestionWords } from './users-words';

/**
 * An account's page (`/admin/users/{userName}`, the admin screens spec 3.2 and 3.7, and the users sample): a record plate
 * with the role in its class block (letter and ladder, hatched when deactivated), who it is and how it signs in, its
 * email (and what it is used for), status, last sign-in, the records with its email, its password's last change and
 * when it was created; notices for a deactivated account, one without an email (with the address its records suggest)
 * and your own; then its Recent activity. The plate's foot opens Edit, Reset password (Change your password, on your
 * own) and Deactivate or Reactivate; `?edit=email` opens Edit at the email.
 */
@Component({
  selector: 'app-user-page',
  imports: [AccountActivity, AccountDialogs, AdminIcon, ChangePasswordDialog, Icon, MicrosoftPanel, MicrosoftTag, RouterLink, UnlinkDialog, UserDialog],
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
    .btn--locked[aria-disabled='true'] { cursor: not-allowed; opacity: 0.6; }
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

  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** The account's user name, from the address. */
  readonly userName = input.required<string>();
  /** `?edit=email`: open Edit at the email (the users list's "Add …’s email"). */
  readonly edit = input<string>();

  /** The dialog open over the page, if any. */
  protected readonly open = signal<{ readonly kind: 'edit'; readonly focus: 'name' | 'email' } | { readonly kind: AccountDialogKind | 'password' | 'unlink' } | null>(null);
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

  /** The Microsoft sign-in panel: while Microsoft sign-in is on, or when the account has a link or a history with Microsoft. */
  protected readonly showMicrosoft = computed(() => {
    const account = this.account();
    return !!account && (account.microsoft.mode !== 'local' || !!account.user.microsoft || account.microsoft.history.length > 0);
  });
  protected readonly listed = listed;

  constructor() {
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
      if (name) {
        this.title.setTitle(`${name} · Users · VITALS`);
      }
    });
  }

  /** The account changed: read it, and its activity, again. */
  protected changed(): void {
    this.detail.reload();
    this.activity.reload();
  }

  /** Unlinked: the account reads again, and the focus goes to the panel's heading once the dialog is gone. */
  protected unlinked(): void {
    this.changed();
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#ms-t')?.focus(), { injector: this.injector });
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
