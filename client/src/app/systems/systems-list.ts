import { NgTemplateOutlet } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, type ElementRef, computed, effect, inject, linkedSignal, signal, untracked, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom, forkJoin, map } from 'rxjs';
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
import { RowLink } from '../shared/row-link';
import { ToastService } from '../shared/toast.service';
import { BulkExportDialog, type ChosenSystem } from './bulk-export-dialog';
import { BulkExports, MAX_CHOSEN, isActive, ordinal } from './bulk-export.service';

/** The largest page the API lists, for selecting every system that matches the filters. */
const PAGE_MAX = 200;

/** "1 system", "3 systems". */
function systems(n: number): string {
  return n === 1 ? '1 system' : `${n.toLocaleString('en-US')} systems`;
}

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
 * a pager whose page size is remembered in the user's preferences. A tick on each row (and one for the page) chooses
 * systems for a bulk export (sub-project 3 spec 9): the tally bar says how many, selects every system that matches the
 * filters, clears the choice, and opens "Export N systems". The choice stays across pages and filters until it is
 * cleared. Administrators also export every system (Bulk export); everyone else's button shows their own bulk export
 * while it waits, runs or waits to be downloaded.
 */
@Component({
  selector: 'app-systems-list',
  imports: [BulkExportDialog, CreateDialog, Icon, NgTemplateOutlet, Pager, RouterLink, RowLink],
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

  /** Administrators export every system at once (Bulk export); everyone exports the systems they choose. */
  protected readonly isAdmin = computed(() => (this.auth.user()?.roles ?? []).includes('Administrator'));
  protected readonly bulk = inject(BulkExports);
  private readonly bulkDialog = viewChild(BulkExportDialog);
  private readonly pageTick = viewChild<ElementRef<HTMLInputElement>>('pageTick');
  private readonly pageTickPhone = viewChild<ElementRef<HTMLInputElement>>('pageTickPhone');

  /** The person's bulk export, shown on their button while it waits, runs or its file waits. */
  protected readonly myJob = computed(() => {
    const job = this.bulk.job();
    return isActive(job) || job?.state === 'ready' ? job : null;
  });

  /** The systems chosen for a bulk export, by id, in the order they were ticked. */
  protected readonly picked = signal<ReadonlyMap<string, ChosenSystem>>(new Map());
  protected readonly selecting = signal(false);
  protected readonly maxChosen = MAX_CHOSEN;

  /** What the live region last said about the choice. */
  protected readonly said = signal('');

  /** The filters every matching system was selected for, and those systems, so the bar knows they still are. */
  private readonly matched = signal<{ readonly key: string; readonly ids: readonly string[] } | null>(null);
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
    params: { page: this.page(), pageSize: this.pageSize(), ...this.listParams() },
  }));

  /** The page on screen: the last one that arrived, so the rows stay while the next page loads. */
  protected readonly shown = linkedSignal<SystemListPage | undefined, SystemListPage | undefined>({
    source: () => (this.list.hasValue() ? this.list.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  constructor() {
    // The person's own bulk export shows on the page's button.
    if (this.auth.user()) {
      this.bulk.refresh().catch(() => undefined);
    }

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

  /** The filters as the list asked for them: a selection of every match belongs to them. */
  private readonly filterKey = computed(() =>
    JSON.stringify([this.settledQuery().trim(), this.type(), this.systemClass(), this.settledOwner().trim(), this.archived()]),
  );

  protected readonly pickedCount = computed(() => this.picked().size);
  protected readonly pickedOnPage = computed(() => this.rows().filter((row) => this.picked().has(row.system.id)).length);
  protected readonly pageState = computed<'all' | 'some' | 'none'>(() => {
    const on = this.pickedOnPage();
    return on === 0 ? 'none' : on === this.rows().length ? 'all' : 'some';
  });

  /** Whether every system that matches the filters is chosen. */
  protected readonly allMatching = computed(() => {
    const total = this.shown()?.total ?? 0;
    const picked = this.picked();
    if (total === 0) {
      return false;
    }

    if (total <= this.rows().length) {
      return this.pageState() === 'all';
    }

    const matched = this.matched();
    return matched !== null && matched.key === this.filterKey() && matched.ids.length === total && matched.ids.every((id) => picked.has(id));
  });

  /** "Select all 11 matching these filters", "Select all 12 systems", "Select all 1 archived system". */
  protected readonly selectAllText = computed(() => {
    const total = this.shown()?.total ?? 0;
    const narrowed = this.query().trim() || this.type() || this.systemClass() || this.owner().trim();
    return narrowed
      ? `Select all ${total.toLocaleString('en-US')} matching these filters`
      : `Select all ${this.archived() ? `${total.toLocaleString('en-US')} archived ${total === 1 ? 'system' : 'systems'}` : systems(total)}`;
  });

  protected readonly pickedWhere = computed(() => {
    const away = this.pickedCount() - this.pickedOnPage();
    if (this.allMatching() && this.filtered() && away === 0 && this.pickedCount() === this.shown()?.total) {
      return 'Every system that matches these filters';
    }

    return away === 0 ? 'All on this page' : this.pickedOnPage() > 0 ? `${this.pickedOnPage()} on this page, ${away} on other pages or filtered out` : 'On other pages or filtered out';
  });

  protected systemsText(n: number): string {
    return systems(n);
  }

  protected place(job: { placeInLine: number | null }): string {
    return ordinal(job.placeInLine ?? 1);
  }

  /** A row's tick. */
  protected toggle(system: SystemListItem, event: Event): void {
    const on = (event.target as HTMLInputElement).checked;
    this.pick([system], on, event.target as HTMLInputElement);
  }

  /** The page's tick: every system on the page, or none of them. */
  protected togglePage(event: Event): void {
    this.pick(
      this.rows().map((row) => row.system),
      (event.target as HTMLInputElement).checked,
      event.target as HTMLInputElement,
    );
  }

  /** Selects every system that matches the filters (at most MAX_CHOSEN), a page of the list at a time. */
  protected async selectMatching(): Promise<void> {
    const total = this.shown()?.total ?? 0;
    if (this.selecting() || total === 0 || total > MAX_CHOSEN) {
      return;
    }

    this.selecting.set(true);
    const key = this.filterKey();
    try {
      const pages = await Promise.all(
        Array.from({ length: Math.ceil(total / PAGE_MAX) }, (_, i) =>
          firstValueFrom(this.http.get<SystemListPage>(`${apiBase}/systems`, { params: { ...this.listParams(), page: i + 1, pageSize: PAGE_MAX } })),
        ),
      );
      const found = pages.flatMap((page) => page.items);
      const next = new Map(this.picked());
      for (const system of found) {
        if (next.size >= MAX_CHOSEN && !next.has(system.id)) {
          break;
        }

        next.set(system.id, this.chosen(system));
      }

      this.picked.set(next);
      this.matched.set({ key, ids: found.map((s) => s.id) });
      this.said.set(`All ${systems(found.length).replace(' system', ' matching system')} selected: ${systems(next.size)} in all.`);
    } catch (error) {
      this.toasts.show(`The matching systems weren’t selected. ${loadFailure(error)}`);
    } finally {
      this.selecting.set(false);
    }
  }

  protected clearSelection(): void {
    this.picked.set(new Map());
    this.matched.set(null);
    this.said.set('Selection cleared. No systems selected.');
    const phone = this.pageTickPhone()?.nativeElement;
    (phone && phone.offsetParent !== null ? phone : this.pageTick()?.nativeElement)?.focus();
  }

  protected exportChosen(): void {
    void this.bulkDialog()?.open([...this.picked().values()]);
  }

  protected openBulk(): void {
    void this.bulkDialog()?.open(null);
  }

  protected openMine(): void {
    void this.bulkDialog()?.openJob();
  }

  private pick(chosen: readonly SystemListItem[], on: boolean, box: HTMLInputElement): void {
    const next = new Map(this.picked());
    let refused = false;
    for (const system of chosen) {
      if (!on) {
        next.delete(system.id);
      } else if (next.size < MAX_CHOSEN || next.has(system.id)) {
        next.set(system.id, this.chosen(system));
      } else {
        refused = true;
      }
    }

    this.picked.set(next);
    if (refused) {
      box.checked = chosen.every((system) => next.has(system.id));
      this.toasts.show(`A bulk export holds at most ${MAX_CHOSEN.toLocaleString('en-US')} systems.`);
    }

    this.said.set(next.size === 0 ? 'No systems selected.' : `${systems(next.size)} selected.`);
  }

  private chosen(system: SystemListItem): ChosenSystem {
    return { id: system.id, name: system.name, classCode: system.classCode, isArchived: system.isArchived };
  }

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

  /** The filters as the API takes them. */
  private listParams(): Record<string, string | boolean> {
    return {
      archived: this.archived(),
      ...(this.settledQuery().trim() ? { q: this.settledQuery().trim() } : {}),
      ...(this.type() ? { type: this.type() } : {}),
      ...(this.systemClass() ? { class: this.systemClass()! } : {}),
      ...(this.settledOwner().trim() ? { owner: this.settledOwner().trim() } : {}),
    };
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
