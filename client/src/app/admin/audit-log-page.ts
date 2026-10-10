import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, linkedSignal, resource, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import type { Subscription } from 'rxjs';
import { type AuditSave, type AuditSaves, type UserList, apiBase } from '../api/types';
import { AuditService } from '../audit/audit.service';
import { SaveDays } from '../audit/save-days';
import { contextOf, formatDayOf, localDay, viewOf } from '../audit/save-view';
import { zoneName } from '../history/record-history';
import { CLOCK } from '../shared/dates';
import { debounced } from '../shared/debounced';
import { Icon } from '../shared/icon';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { AdminIcon } from './admin-icon';
import { ACTIONS, AREAS, AUTOMATIC, type AuditLogFilters, NO_ACCOUNT, NO_FILTERS, actionName, areaName, auditRequest, filterWords, shortDay } from './audit-log-words';
import { CsvStatus, type CsvState } from './csv-status';

/** How many saves a page brings. */
const PAGE = 15;

/**
 * The Audit log (`/admin/audit`, the audit history spec 3.2 and the audit-log sample; choices 10 to 14): every save in
 * VITALS, newest first, with filters for the area, the action, the person, the dates and a name, user name or email,
 * all kept in the address; each save opens to its detail; Show more pages back; Download CSV downloads what the filters
 * show, whole or not at all.
 */
@Component({
  selector: 'app-audit-log-page',
  imports: [AdminIcon, CsvStatus, Icon, RouterLink, SaveDays],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './audit-log-page.html',
  styles: `
    .alreg .reg__filters { grid-template-columns: minmax(var(--q-min), 1.7fr) repeat(3, minmax(0, 1fr)) repeat(2, minmax(0, 0.85fr)); }
    .alreg .fcell .input[type="date"] { padding: 0 var(--s-2); font-size: var(--fs-sm); }
    .fmore--al { display: none; }
    .backline { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; font-size: var(--fs-sm); margin-top: var(--s-2); }
    .backline a { display: inline-flex; align-items: center; gap: var(--s-1); font-weight: 600; }
    .backline app-icon { display: inline-flex; transform: rotate(180deg); }
    .tlog .reg__status { gap: var(--s-2) var(--s-3); }
    .tlog__chips { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-2); align-items: center; }
    .tlog__chips .fchip b { font-weight: 600; }
    .tlog__pos { font-variant-numeric: tabular-nums; }
    .tlog .regmsg { padding: var(--s-7) var(--s-6); }
    .dlslot:not(:empty) { margin-bottom: var(--s-4); }
    @media (max-width: 1280px) { .alreg .reg__filters { grid-template-columns: repeat(3, minmax(0, 1fr)); } .alreg .fcell--q { grid-column: 1 / -1; } }
    @media (max-width: 760px) {
      .alreg .reg__filters { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); }
      .alreg .fcell--q, .alreg .fcell:nth-child(4) { grid-column: 1 / -1; }
      .alreg .fcell--q .qrow { display: flex; gap: var(--s-2); }
      .alreg .fcell--q .qbox { flex: 1 1 auto; min-width: 0; }
      .fmore--al { display: inline-flex; }
      .alreg .reg__filters:not(.is-open) .fcell:not(.fcell--q) { display: none; }
      .tlog .regmsg { padding: var(--s-6) var(--s-4); }
    }
    @media (max-width: 520px) { .tlog .reg__foot { flex-direction: column; align-items: stretch; } }
  `,
})
export class AuditLogPage {
  private readonly audit = inject(AuditService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly now = inject(CLOCK);

  protected readonly areas = AREAS;
  protected readonly actions = ACTIONS;
  protected readonly automatic = AUTOMATIC;
  protected readonly noAccount = NO_ACCOUNT;
  protected readonly zone = zoneName(this.now());
  protected readonly today = computed(() => localDay(this.now()));

  private readonly query = toSignal(this.route.queryParamMap, { requireSync: true });

  /** The filters, from the address. */
  protected readonly filters = computed<AuditLogFilters>(() => {
    const q = this.query();
    const day = (value: string | null) => (value && /^\d{4}-\d{2}-\d{2}$/.test(value) ? value : '');
    const area = q.get('area') ?? '';
    return {
      q: q.get('q') ?? '',
      area: AREAS.some((a) => a.area === area) ? (area as AuditLogFilters['area']) : '',
      action: ACTIONS.some((a) => a.key === q.get('action')) ? q.get('action')! : '',
      person: q.get('person') ?? '',
      from: day(q.get('from')),
      to: day(q.get('to')),
    };
  });

  /** Opened from an account's "See all": a way back to it. */
  protected readonly fromAccount = computed(() => this.query().get('via') === 'account' && !!this.filters().person);

  /** The text as typed; it goes in the address once typing pauses. */
  protected readonly text = linkedSignal(() => this.filters().q);
  private readonly settledText = debounced(this.text, 250);

  protected readonly filtered = computed(() => Object.values(this.filters()).some((v) => !!v));
  protected readonly filterCount = computed(() => {
    const f = this.filters();
    return [f.area, f.action, f.person, f.from || f.to].filter(Boolean).length;
  });

  protected readonly filtersOpen = signal(false);

  protected readonly page = resource({
    params: () => ({ filters: this.filters() }),
    loader: ({ params }) => this.audit.saves({ ...auditRequest(params.filters), take: PAGE }),
  });

  protected readonly first = computed<AuditSaves | null>(() => (this.page.hasValue() ? (this.page.value() ?? null) : null));
  protected readonly failure = computed(() => (this.page.error() ? loadFailure(this.page.error()) : null));
  private readonly older = linkedSignal<AuditSaves | null, readonly AuditSaves[]>({ source: () => this.first(), computation: () => [] });
  protected readonly loadingMore = signal(false);

  protected readonly saves = computed<readonly AuditSave[]>(() => [...(this.first()?.saves ?? []), ...this.older().flatMap((p) => p.saves)]);
  protected readonly next = computed(() => (this.older().at(-1) ?? this.first())?.next ?? null);
  protected readonly ctx = computed(() => {
    const pages = [this.first(), ...this.older()].filter((p): p is AuditSaves => p !== null);
    return contextOf({ records: pages.flatMap((p) => p.records), accounts: pages.flatMap((p) => p.accounts) }, null);
  });

  protected readonly views = computed(() => this.saves().map((save) => viewOf(save, this.ctx())));

  /** The saves opened; the newest is open when a page arrives. */
  protected readonly open = linkedSignal<readonly AuditSave[], ReadonlySet<string>>({
    source: () => this.first()?.saves ?? [],
    computation: (saves) => new Set(saves.slice(0, 1).map((save) => viewOf(save, this.ctx()).key)),
  });

  /** Everyone who can be chosen as the Person: every account, by name. */
  private readonly accounts = httpResource<UserList>(() => ({ url: `${apiBase}/users`, params: { pageSize: 100 } }));
  protected readonly people = computed(() =>
    (this.accounts.hasValue() ? this.accounts.value().items : []).map((u) => ({ userName: u.userName, name: u.displayName })).sort((a, b) => a.name.localeCompare(b.name)),
  );

  /** How long sign-in activity is kept, for the page's words. */
  private readonly retention = resource({ loader: () => this.audit.retention() });
  protected readonly keptDays = computed(() => (this.retention.hasValue() ? this.retention.value().keptDays : null));

  protected readonly csvState = signal<CsvState | null>(null);
  private download: Subscription | null = null;

  constructor() {
    // Typing in the text box filters once it pauses.
    effect(() => {
      const text = this.settledText();
      untracked(() => {
        if (text !== this.filters().q) {
          this.apply({ ...this.filters(), q: text }, true);
        }
      });
    });
  }

  protected readonly strip = computed(() => {
    const p = this.first();
    return p ? `${p.total.toLocaleString('en-US')} ${p.total === 1 ? 'save' : 'saves'}${p.firstAt ? ` since ${this.formatDay(p.firstAt)}` : ''}` : '';
  });

  protected readonly chips = computed(() => {
    const f = this.filters();
    const chips: { key: keyof AuditLogFilters | 'dates'; label: string; value: string }[] = [];
    if (f.q) {
      chips.push({ key: 'q', label: 'Text', value: `“${f.q}”` });
    }

    if (f.area) {
      chips.push({ key: 'area', label: 'Area', value: areaName(f.area) });
    }

    if (f.action) {
      chips.push({ key: 'action', label: 'Action', value: actionName(f.action) });
    }

    if (f.person) {
      chips.push({ key: 'person', label: 'Person', value: this.personName(f.person) });
    }

    if (f.from || f.to) {
      chips.push({ key: 'dates', label: 'Dates', value: `${f.from ? shortDay(f.from, this.today()) : 'Start'} to ${f.to ? shortDay(f.to, this.today()) : 'today'}` });
    }

    return chips;
  });

  /** The filters in words, for the empty state and the CSV. */
  protected readonly words = computed(() => filterWords(this.filters(), (p) => this.personName(p), this.today()));
  protected readonly csvWhat = computed(() => (this.filtered() ? filterWords(this.filters(), (p) => this.personName(p), this.today(), ' · ') : 'everything'));

  protected formatDay(moment: string): string {
    return formatDayOf(localDay(moment));
  }

  protected personName(person: string): string {
    if (person === AUTOMATIC) {
      return 'VITALS (automatic)';
    }

    if (person === NO_ACCOUNT) {
      return 'No account (unknown names)';
    }

    return this.people().find((p) => p.userName === person)?.name ?? [...this.ctx().accounts.values()].find((a) => a.userName === person)?.displayName ?? person;
  }

  /** New filters go in the address; the page reads them from there. */
  protected apply(filters: AuditLogFilters, replace = false): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      replaceUrl: replace,
      queryParams: {
        q: filters.q.trim() || null,
        area: filters.area || null,
        action: filters.action || null,
        person: filters.person || null,
        from: filters.from || null,
        to: filters.to || null,
        via: this.fromAccount() && filters.person === this.filters().person ? 'account' : null,
      },
    });
  }

  protected set(key: keyof AuditLogFilters, event: Event): void {
    this.apply({ ...this.filters(), [key]: (event.target as HTMLInputElement | HTMLSelectElement).value });
  }

  protected clear(): void {
    this.text.set('');
    this.apply(NO_FILTERS);
  }

  protected unchip(key: keyof AuditLogFilters | 'dates'): void {
    if (key === 'q') {
      this.text.set('');
    }

    this.apply(key === 'dates' ? { ...this.filters(), from: '', to: '' } : { ...this.filters(), [key]: '' });
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('.tlog__pos')?.focus(), { injector: this.injector });
  }

  protected toggle(key: string): void {
    const open = new Set(this.open());
    if (!open.delete(key)) {
      open.add(key);
    }

    this.open.set(open);
  }

  protected async more(): Promise<void> {
    const before = this.next();
    if (!before || this.loadingMore()) {
      return;
    }

    this.loadingMore.set(true);
    try {
      const page = await this.audit.saves({ ...auditRequest(this.filters()), take: PAGE, before });
      const first = page.saves[0];
      this.older.update((pages) => [...pages, page]);
      if (first) {
        const key = viewOf(first, this.ctx()).key.replace(/[^A-Za-z0-9]+/g, '-');
        afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(`#a-${key}-s`)?.focus(), { injector: this.injector });
      }
    } finally {
      this.loadingMore.set(false);
    }
  }

  /** Download CSV: the whole file, then saved under its name; a download that breaks off is thrown away. */
  protected csv(): void {
    if (this.csvState()?.kind === 'preparing') {
      return;
    }

    this.csvState.set({ kind: 'preparing' });
    this.download = this.audit.csv(auditRequest(this.filters())).subscribe({
      next: async (response) => {
        const fileName = /filename="?([^";]+)"?/.exec(response.headers.get('Content-Disposition') ?? '')?.[1] ?? `vitals-audit-${this.today()}.csv`;
        const blob = response.body ?? new Blob([]);
        const rows = Math.max(0, (await blob.text()).split('\r\n').filter((line) => line.length > 0).length - 1);
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = fileName;
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        this.csvState.set({ kind: 'done', fileName, rows });
        this.toasts.show(`Downloaded ${fileName}.`);
      },
      error: () => this.csvState.set({ kind: 'failed' }),
    });
  }

  protected cancelCsv(): void {
    this.download?.unsubscribe();
    this.download = null;
    this.csvState.set(null);
    this.toasts.show('Stopped. Nothing was downloaded.');
    this.host.nativeElement.querySelector<HTMLElement>('#csv')?.focus();
  }

  protected dismissCsv(): void {
    this.csvState.set(null);
    this.host.nativeElement.querySelector<HTMLElement>('#csv')?.focus();
  }
}
