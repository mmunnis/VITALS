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
        const account: UserSummary = { ...summary, created: null, deactivated: null, microsoft: null, lastSignInWith: null, unlinked: null };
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
