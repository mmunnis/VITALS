import { HttpClient, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { forkJoin, map } from 'rxjs';
import { apiBase, type SystemListItem, type SystemListPage } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService } from '../preferences/preferences.service';
import { CreateDialog } from '../records/create-dialog';
import { CLOCK, daysFrom, daysAgo, formatDay, severityOf } from '../shared/dates';
import { FILTER_DELAY_MS, debounced } from '../shared/debounced';
import { type Segment, highlight } from '../shared/highlight';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { Pager } from '../shared/pager';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';

/** How the last-review cell reads for one system. */
interface ReviewCell {
  readonly date: string;
  readonly tag: { readonly kind: 'overdue' | 'due'; readonly days: number } | null;
  readonly sub: string | null;
}

/** One row of the register, ready to show. */
interface Row {
  readonly system: SystemListItem;
  readonly cycle: string;
  readonly name: Segment[];
  readonly alias: Segment[] | null;
  readonly type: string;
  readonly review: ReviewCell;
  readonly expiring: { readonly count: number; readonly critical: boolean } | null;
}

/**
 * The Systems list (/systems), the start page until the dashboard exists: the approved sample systems-list.html. A
 * register plate with filter cells (part of the name or an alias, type, class, owner, archived), one row per system with
 * its class letter on a dark spine, its review state and how many certificates and secrets expire within 30 days, and
 * a pager whose page size is remembered in the user's preferences.
 */
@Component({
  selector: 'app-systems-list',
  imports: [CreateDialog, Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './systems-list.html',
})
export class SystemsList {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly lookups = inject(LookupsService);
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);

  protected readonly query = signal(inject(ActivatedRoute).snapshot.queryParamMap.get('q') ?? '');

  /** Editors and Administrators may create systems (the API decides each request). */
  protected readonly canEdit = computed(() => {
    const roles = this.auth.user()?.roles ?? [];
    return roles.includes('Editor') || roles.includes('Administrator');
  });
  protected readonly type = signal('');
  protected readonly systemClass = signal<string | null>(null);
  protected readonly owner = signal('');
  protected readonly archived = signal(false);
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('systems'));
  protected readonly filtersOpen = signal(false);

  private readonly settledQuery = debounced(this.query, FILTER_DELAY_MS);
  private readonly settledOwner = debounced(this.owner, FILTER_DELAY_MS);

  /** The page asked for. Any change to what is asked (a filter as it settles, the page size) starts again at page 1. */
  protected readonly page = linkedSignal({
    source: () => [this.settledQuery(), this.settledOwner(), this.type(), this.systemClass(), this.archived(), this.pageSize()],
    computation: () => 1,
  });

  protected readonly list = httpResource<SystemListPage>(() => ({
    url: `${apiBase}/systems`,
    params: {
      page: this.page(),
      pageSize: this.pageSize(),
      archived: this.archived(),
      ...(this.settledQuery().trim() ? { q: this.settledQuery().trim() } : {}),
      ...(this.type() ? { type: this.type() } : {}),
      ...(this.systemClass() ? { class: this.systemClass()! } : {}),
      ...(this.settledOwner().trim() ? { owner: this.settledOwner().trim() } : {}),
    },
  }));

  /** The page on screen: the last one that arrived, so the rows stay while the next page loads. */
  protected readonly shown = linkedSignal<SystemListPage | undefined, SystemListPage | undefined>({
    source: () => (this.list.hasValue() ? this.list.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  constructor() {
    // The pager doesn't keep the page in range when the total shrinks (records archived or deleted meanwhile).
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

  protected readonly classes = computed(() => this.lookups.values('SystemClass'));
  protected readonly types = computed(() => this.lookups.values('SystemType'));

  /** How many systems are active and archived, and how many active ones each class has, for the strip and the class cells. */
  protected readonly counts = rxResource({
    params: () => (this.classes().length > 0 ? this.classes().map((c) => c.code) : undefined),
    stream: ({ params }) =>
      forkJoin({
        active: this.total({}),
        archived: this.total({ archived: true }),
        classes: forkJoin(params.map((code) => this.total({ class: code }))),
      }).pipe(map((counts) => ({ ...counts, classes: Object.fromEntries(params.map((code, i) => [code, counts.classes[i]!])) }))),
  });

  /** "A 90 d · B 180 d · C and D 365 d". */
  protected readonly cycles = computed(() => {
    const groups = new Map<number, string[]>();
    for (const c of this.classes()) {
      if (c.reviewCycleDays !== null) {
        groups.set(c.reviewCycleDays, [...(groups.get(c.reviewCycleDays) ?? []), c.code]);
      }
    }

    return [...groups].map(([days, codes]) => `${codes.length > 1 ? `${codes.slice(0, -1).join(', ')} and ${codes.at(-1)}` : codes[0]} ${days} d`).join(' · ');
  });

  /** Filters in use besides the name, for the phone's Filters button. */
  protected readonly otherFilters = computed(() => (this.type() ? 1 : 0) + (this.systemClass() ? 1 : 0) + (this.owner().trim() ? 1 : 0) + (this.archived() ? 1 : 0));
  protected readonly filtered = computed(() => this.query().trim().length > 0 || this.otherFilters() > 0);

  protected readonly rows = computed<Row[]>(() => (this.shown()?.items ?? []).map((system) => this.row(system)));

  protected readonly failure = computed(() => (this.list.error() ? loadFailure(this.list.error()) : null));

  protected setQuery(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  protected setOwner(event: Event): void {
    this.owner.set((event.target as HTMLInputElement).value);
  }

  protected setType(event: Event): void {
    this.type.set((event.target as HTMLSelectElement).value);
  }

  protected toggleClass(code: string): void {
    this.systemClass.update((current) => (current === code ? null : code));
  }

  protected toggleArchived(): void {
    this.archived.update((on) => !on);
  }

  protected clearFilters(focus?: HTMLInputElement): void {
    this.query.set('');
    this.type.set('');
    this.systemClass.set(null);
    this.owner.set('');
    this.archived.set(false);
    focus?.focus();
  }

  protected setPageSize(size: number): void {
    this.pageSize.set(size);
    this.preferences.setPageSize('systems', size);
    this.toasts.show(`Showing up to ${size} rows. Saved as your preference.`);
  }

  protected classLabel(code: string, count: number | undefined): string {
    return count === undefined ? `Class ${code}` : `Class ${code}, ${count === 0 ? 'no systems' : count === 1 ? '1 system' : `${count} systems`}`;
  }

  private total(params: Record<string, string | boolean>) {
    return this.http.get<SystemListPage>(`${apiBase}/systems`, { params: { ...params, pageSize: 1 } }).pipe(map((page) => page.total));
  }

  private row(system: SystemListItem): Row {
    const q = this.settledQuery().trim();
    const nameMatches = !q || system.name.toLowerCase().includes(q.toLowerCase());
    const alias = nameMatches ? undefined : system.aliases.find((a) => a.toLowerCase().includes(q.toLowerCase()));
    const cycleDays = this.lookups.find('SystemClass', system.classCode)?.reviewCycleDays;
    const soonest = system.soonestExpiry;
    return {
      system,
      cycle: system.isArchived ? 'Archived' : cycleDays ? `${cycleDays} d` : '',
      name: highlight(system.name, alias ? '' : q),
      alias: alias ? highlight(alias, q) : null,
      type: system.typeCode ? this.lookups.label('SystemType', system.typeCode) : '',
      review: this.review(system),
      expiring: system.expiringSoon > 0 && soonest ? { count: system.expiringSoon, critical: severityOf(daysFrom(this.now(), soonest)) === 'crit' } : null,
    };
  }

  private review(system: SystemListItem): ReviewCell {
    const date = system.lastReviewedAt ? formatDay(system.lastReviewedAt.slice(0, 10)) : '';
    if (system.isArchived) {
      return { date, tag: null, sub: 'Archived' };
    }

    const due = daysFrom(this.now(), system.nextReviewDue);
    if (due < 0) {
      return { date, tag: { kind: 'overdue', days: -due }, sub: null };
    }

    if (due <= 14) {
      return { date, tag: { kind: 'due', days: due }, sub: null };
    }

    return { date, tag: null, sub: system.lastReviewedAt ? daysAgo(-daysFrom(this.now(), system.lastReviewedAt)) : null };
  }
}
