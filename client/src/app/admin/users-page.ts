import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, linkedSignal, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { type SuggestedEmail, type UserList, type UserSummary, apiBase } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { FILTER_DELAY_MS, debounced } from '../shared/debounced';
import { Icon } from '../shared/icon';
import { Pager } from '../shared/pager';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { AdminIcon } from './admin-icon';
import { type Role, ROLES, count, ladder } from './admin-words';
import { MicrosoftTag } from './microsoft-tag';
import { MODE_NAMES } from './sign-in-words';
import { UserDialog } from './user-dialog';
import { firstName, microsoftWords, roleOf, roleText, seenWords, statusWords, suggestionWords } from './users-words';

/** The page sizes the register offers (the sample's Show). */
export const USER_PAGE_SIZES: readonly number[] = [10, 25, 50];

type Status = '' | 'active' | 'lockedOut' | 'deactivated';
type EmailFilter = '' | 'with' | 'without';
type MicrosoftFilter = '' | 'linked' | 'notLinked';

/** One account, ready to show. */
interface Row {
  readonly user: UserSummary;
  readonly role: Role | null;
  readonly ladder: ReturnType<typeof ladder>;
  readonly roleText: string;
  readonly you: boolean;
  readonly first: string;
  readonly status: ReturnType<typeof statusWords>;
  readonly seen: ReturnType<typeof seenWords>;
  readonly microsoft: ReturnType<typeof microsoftWords>;
}

/**
 * Users (`/admin/users`, the admin screens spec 3.2 and the approved sample users.html): the accounts register. Each
 * account's role letter and ladder on its dark spine (hatched when deactivated), its name (linking to its page) and user
 * name, its email (or that Only mine is off for it), its status and its last sign-in. Filters by name, user name or
 * email, by role (the cells count every account), by status and by email; paged, the page size remembered
 * (`pageSizes.users`). An active account without an email gets a notice above, with the address its records suggest.
 */
@Component({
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
    .rtab col.c-email { width: var(--col-uemail); }
    .rtab col.c-status { width: var(--col-ustatus); }
    .rtab col.c-seen { width: var(--col-useen); }
    .spine { padding: var(--s-2) 0 !important; }
    .spine .rl { margin-top: var(--s-1); }
    .spine .rl i { border-color: var(--c-rail-ink); color: var(--c-rail-ink); }
    .spine .rl i.on { border-color: var(--c-rail-ink-strong); background: var(--c-rail-ink-strong); color: var(--c-rail); }
    .spine.hatch .rl i { border-color: var(--c-steel); color: var(--c-steel); }
    .spine.hatch .rl i.on { background: var(--c-steel); color: var(--c-raised); }
    .rrow__name > span:first-child { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; }
    .rrow.is-off .rrow__name a { color: var(--c-steel); }
    .uname { display: block; margin-top: var(--s-0); font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); }
    .uname span { font-family: var(--f-body); font-size: var(--fs-sm); }
    .youtag { display: inline-flex; padding: 0 var(--s-1); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); background: var(--c-panel); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
    .uemail { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); overflow-wrap: anywhere; }
    .ucol { display: flex; flex-direction: column; align-items: flex-start; gap: var(--s-1); }
    .ucol small, .seen small { display: block; font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; }
    .stag--nomail { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--nomail > span::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .live { display: inline-flex; align-items: center; gap: var(--s-2); font-weight: 500; }
    .seen { font-variant-numeric: tabular-nums; }
    .saved { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .saved::before, .live::before { content: ''; width: var(--lamp); height: var(--lamp); border-radius: var(--r-1); background: var(--c-go); }
    .notice .mono { overflow-wrap: anywhere; }
    @media (max-width: 1280px) { :host { --col-uemail: 240px; --col-ums: 168px; } }
    @media (max-width: 1180px) {
      .ureg .reg__filters { grid-template-columns: minmax(0, 1fr) auto minmax(0, 1fr); }
      .ureg.ureg--ms .reg__filters { grid-template-columns: repeat(4, minmax(0, 1fr)); }
      .ureg .fcell--name { grid-column: 1 / -1; }
      .rtab .col-seen { display: none; }
    }
    @media (max-width: 700px) {
      .ureg .reg__filters { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); }
      .ureg .fcell--name .qrow { display: flex; gap: var(--s-2); }
      .ureg .fcell--name .qbox { flex: 1 1 auto; min-width: 0; }
      .ureg .fmore { display: inline-flex; }
      .ureg .reg__filters:not(.is-open) .fcell:not(.fcell--name) { display: none; }
      .ureg .fcell--role { grid-column: 1 / -1; }
      .spine .rl { flex-direction: column; }
      .rrow { grid-template-columns: var(--spine-w-sm) minmax(0, 1fr) minmax(0, 1fr); }
      .rrow__name { grid-column: 2 / 4; padding-left: var(--s-3) !important; }
      .rrow .col-email { grid-column: 2 / 4; }
      .rrow .col-status { grid-column: 2; padding-bottom: var(--s-3) !important; }
      .rtab .col-seen { display: block; grid-column: 3; padding-bottom: var(--s-3) !important; }
      .rrow .col-email::before { display: none !important; }
      .rrow .col-ms { grid-column: 2 / 4; }
      .rrow .col-ms::before { display: none !important; }
    }
    @media (forced-colors: active) { .live::before, .stag--nomail > span::before { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; } }
  `,
})
export class UsersPage {
  private readonly auth = inject(AuthService);
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);

  /** `?microsoft=linked` or `notLinked`: the list starts filtered so (the Sign-in page's "See who isn’t linked"). */
  readonly microsoft = input<string | undefined>();

  protected readonly roles = ROLES;
  protected readonly sizes = USER_PAGE_SIZES;
  protected readonly query = signal('');
  protected readonly roleFilter = signal<readonly Role[]>([]);
  protected readonly status = signal<Status>('');
  protected readonly email = signal<EmailFilter>('');
  protected readonly linkFilter = linkedSignal<MicrosoftFilter>(() => (this.microsoft() === 'linked' || this.microsoft() === 'notLinked' ? (this.microsoft() as MicrosoftFilter) : ''));
  protected readonly filtersOpen = signal(false);
  /** The New user dialog is open. */
  protected readonly creating = signal(false);
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('users', 10));

  private readonly settledQuery = debounced(this.query, FILTER_DELAY_MS);

  /** The page asked for: any change to the filters or the page size starts again at page 1. */
  protected readonly page = linkedSignal({
    source: () => [this.settledQuery(), this.roleFilter(), this.status(), this.email(), this.linkFilter(), this.pageSize()],
    computation: () => 1,
  });

  protected readonly list = httpResource<UserList>(() => ({
    url: `${apiBase}/users`,
    params: {
      page: this.page(),
      pageSize: this.pageSize(),
      ...(this.settledQuery().trim() ? { q: this.settledQuery().trim() } : {}),
      ...(this.roleFilter().length > 0 ? { role: [...this.roleFilter()] } : {}),
      ...(this.status() ? { status: this.status() } : {}),
      ...(this.email() ? { email: this.email() } : {}),
      ...(this.linkFilter() ? { microsoft: this.linkFilter() } : {}),
    },
  }));

  /** The page on screen: the last that arrived, so the rows stay while the next one loads. */
  protected readonly shown = linkedSignal<UserList | undefined, UserList | undefined>({
    source: () => (this.list.hasValue() ? this.list.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  /** Whether any account has no email (a value of its own, so a new page doesn't ask again). */
  private readonly anyWithoutEmail = computed(() => (this.shown()?.counts.withoutEmail ?? 0) > 0);

  /** The active accounts without an email, for the notice (two at most: one is named, more are counted). */
  protected readonly withoutEmail = httpResource<UserList>(() =>
    this.anyWithoutEmail() ? { url: `${apiBase}/users`, params: { email: 'without', status: 'active', pageSize: 2 } } : undefined,
  );

  /** The one active account without an email, when there is exactly one. */
  protected readonly lonely = computed(() => (this.withoutEmail.hasValue() && this.withoutEmail.value().total === 1 ? this.withoutEmail.value().items[0]! : null));
  protected readonly suggestion = httpResource<SuggestedEmail>(() => (this.lonely() ? `${apiBase}/users/${this.lonely()!.id}/suggested-email` : undefined));
  protected readonly suggested = computed(() => (this.lonely() && this.suggestion.hasValue() ? suggestionWords(this.suggestion.value(), this.lonely()!.displayName) : null));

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

  protected readonly rows = computed<Row[]>(() => {
    const me = this.auth.user()?.id;
    const now = this.now();
    return (this.shown()?.items ?? []).map((user) => {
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
  });

  /** "1–10 of 12". */
  protected readonly position = computed(() => {
    const total = this.shown()?.total ?? 0;
    const from = (this.page() - 1) * this.pageSize() + 1;
    return total === 0 ? '' : `${from}–${Math.min(total, this.page() * this.pageSize())} of ${total}`;
  });

  /** "11 active · 1 deactivated", or with Microsoft sign-in "7 of 11 active accounts linked to Microsoft". */
  protected readonly strip = computed(() => {
    const counts = this.shown()?.counts;
    if (!counts) {
      return '';
    }

    return this.showMicrosoft() ? `${counts.linked} of ${counts.active} active accounts linked to Microsoft` : `${counts.active} active · ${counts.deactivated} deactivated`;
  });

  /** "12 accounts, sorted by name." or "2 accounts match these filters." */
  protected readonly said = computed(() => {
    const total = this.shown()?.total;
    if (total === undefined) {
      return null;
    }

    const linking = this.linkFilter() === 'notLinked' ? ' Each links at its first Microsoft sign-in, if its email matches.' : '';
    return { count: total, rest: `${total === 1 ? 'account' : 'accounts'}${this.filtered() ? ` match${total === 1 ? 'es' : ''} these filters` : ', sorted by name'}.${linking}` };
  });

  constructor() {
    // The pager doesn't keep the page in range when the total shrinks.
    effect(() => {
      const total = this.shown()?.total;
      if (total !== undefined) {
        const last = Math.max(1, Math.ceil(total / this.pageSize()));
        if (untracked(this.page) > last) {
          this.page.set(last);
        }
      }
    });
  }

  /** A new account: the register (and its counts) as they are now. */
  protected added(): void {
    this.list.reload();
    this.withoutEmail.reload();
  }

  protected roleCount(role: Role): number | undefined {
    const counts = this.shown()?.counts;
    return counts ? { Reader: counts.readers, Editor: counts.editors, Administrator: counts.administrators }[role] : undefined;
  }

  protected roleLabel(role: Role): string {
    const n = this.roleCount(role);
    return n === undefined ? `${role}s` : `${role}s, ${count(n, 'account')}`;
  }

  protected toggleRole(role: Role): void {
    this.roleFilter.update((roles) => (roles.includes(role) ? roles.filter((r) => r !== role) : ROLES.filter((r) => r === role || roles.includes(r))));
  }

  protected setQuery(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  protected setStatus(event: Event): void {
    this.status.set((event.target as HTMLSelectElement).value as Status);
  }

  protected setEmail(event: Event): void {
    this.email.set((event.target as HTMLSelectElement).value as EmailFilter);
  }

  protected setMicrosoft(event: Event): void {
    this.linkFilter.set((event.target as HTMLSelectElement).value as MicrosoftFilter);
  }

  protected clearFilters(focus: HTMLInputElement): void {
    this.query.set('');
    this.roleFilter.set([]);
    this.status.set('');
    this.email.set('');
    this.linkFilter.set('');
    focus.focus();
  }

  protected showWithoutEmail(): void {
    this.query.set('');
    this.roleFilter.set([]);
    this.status.set('active');
    this.email.set('without');
  }

  protected setPageSize(event: Event): void {
    const size = Number((event.target as HTMLSelectElement).value);
    this.pageSize.set(size);
    this.preferences.setPageSize('users', size);
    this.toasts.show(`Showing ${size} accounts a page. VITALS remembers this for you.`);
  }

  protected withoutEmailCount(): number {
    return this.withoutEmail.hasValue() ? this.withoutEmail.value().total : 0;
  }

  protected first(user: UserSummary): string {
    return firstName(user.displayName);
  }
}
