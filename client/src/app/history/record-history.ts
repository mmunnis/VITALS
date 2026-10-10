import { ChangeDetectionStrategy, Component, ElementRef, afterNextRender, computed, inject, input, linkedSignal, resource, signal, Injector } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import type { AuditSave, HistoryKind, RecordHistory as History, RecordResponse } from '../api/types';
import { AuditService } from '../audit/audit.service';
import { SaveDays } from '../audit/save-days';
import { contextOf, formatDayOf, localDay, viewOf } from '../audit/save-view';
import { AdminIcon } from '../admin/admin-icon';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { loadFailure } from '../shared/problems';
import { HistoryFiltersPanel, type HistoryFilters, type KindRow, addDays, rangeOf } from './history-filters';
import { RecordViews } from './record-views';

/** How many saves a page brings. */
export const PAGE = 15;

const KIND_ORDER: readonly HistoryKind[] = ['record', 'components', 'knowledge', 'attachments', 'links', 'reviews', 'secrets', 'exports'];

/** The time zone the times are in, as people say it: "Central". */
export function zoneName(now: Date): string {
  const part = new Intl.DateTimeFormat('en-US', { timeZoneName: 'longGeneric' }).formatToParts(now).find((p) => p.type === 'timeZoneName');
  return (part?.value ?? 'local').replace(/ Time$/, '');
}

/**
 * A system's or component's History (the audit history spec, 3.1; choices 1, 2, 4, 13 and 14): under the plate, beside
 * the Record view. The filters (what changed, with counts; who; when) are kept in the address, so a filtered history can
 * be shared; the log is the saves by day, newest first, a page at a time with Show more; each save opens to its detail.
 */
@Component({
  selector: 'app-record-history',
  imports: [AdminIcon, HistoryFiltersPanel, Icon, RecordViews, SaveDays],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let r = record();
    <app-record-views [kind]="r.kind" [recordId]="r.id" [name]="r.name" view="history" [count]="history()?.total ?? null" [note]="scope() + ', newest first'" />
    <div class="hist">
      <aside class="panel hside" [class.is-open]="showFilters()" aria-labelledby="hs-title">
        <div class="panel__head">
          <h2 class="panel__title" id="hs-title">Filters</h2>
          @if (filtered()) {
            <button class="linkbtn" type="button" (click)="apply(none)">Clear all</button>
          }
          <button class="btn btn--sm hside__toggle" type="button" [attr.aria-expanded]="showFilters()" aria-controls="hs-body" (click)="showFilters.set(!showFilters())">
            <app-icon name="filter" size="xs" /><span>{{ showFilters() ? 'Hide filters' : 'Show filters' }}{{ filterCount() ? ' · ' + filterCount() + ' on' : '' }}</span>
          </button>
        </div>
        <app-history-filters class="hside__body" id="hs-body" [kinds]="kindRows()" [people]="history()?.people ?? []" [filters]="filters()" [kind]="r.kind" [today]="today()" [min]="since()" (changed)="apply($event)" />
      </aside>

      <section class="reg tlog" aria-labelledby="tl-title">
        <div class="reg__strip" aria-hidden="true">
          <span>VITALS · History</span><span>{{ scope() }}</span>
          @if (history(); as h) {
            <span>{{ h.total.toLocaleString('en-US') }} {{ h.total === 1 ? 'save' : 'saves' }}{{ h.firstAt ? ' since ' + formatDay(h.firstAt) : '' }}</span>
          }
        </div>
        <div class="reg__status">
          <h2 class="sr-only" id="tl-title">History of {{ r.name }}</h2>
          <span class="tlog__pos" role="status" tabindex="-1">
            @if (history(); as h) {
              @if (filtered()) {
                @if (h.matching > shown().length) {
                  Showing <strong>{{ shown().length }}</strong> of {{ h.matching.toLocaleString('en-US') }} matching saves
                } @else {
                  <strong>{{ h.matching }}</strong> {{ h.matching === 1 ? 'save matches' : 'saves match' }}
                }
              } @else {
                Showing <strong>{{ shown().length }}</strong> of {{ h.total.toLocaleString('en-US') }} {{ h.total === 1 ? 'save' : 'saves' }}
              }
            } @else if (!failure()) {
              Loading the history…
            }
          </span>
          @if (filtered()) {
            <span class="tlog__chips">
              @for (chip of chips(); track chip.key) {
                <button class="fchip" type="button" [attr.aria-label]="'Remove the filter ' + chip.label + ': ' + chip.value" (click)="unchip(chip.key)">
                  <span>{{ chip.label + ': ' }}<b>{{ chip.value }}</b></span><app-icon name="x" size="xs" />
                </button>
              }
              <button class="linkbtn" type="button" (click)="apply(none)">Clear all</button>
            </span>
          }
          <span class="rpp">Times are your own ({{ zone }})</span>
        </div>

        @if (failure(); as failure) {
          <div class="regmsg" role="alert">
            <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
            <div class="regmsg__body">
              <h3>The history didn’t load</h3>
              <p>{{ failure }}</p>
              <div class="actions"><button class="btn" type="button" (click)="page.reload()"><app-icon name="retry" />Try again</button></div>
            </div>
          </div>
        } @else if (history(); as h) {
          @if (shown().length === 0) {
            <div class="regmsg">
              <span class="slot" aria-hidden="true"><app-icon name="filter" /></span>
              <div class="regmsg__body">
                <h3>Nothing matches these filters</h3>
                <p>{{ nothing() }}</p>
                <div class="actions">
                  @if (filters().person) {
                    <button class="btn" type="button" (click)="unchip('person')"><app-admin-icon name="users" />Anyone</button>
                  }
                  <button class="btn btn--primary" type="button" (click)="apply(none)">Clear all filters</button>
                </div>
              </div>
            </div>
          } @else {
            <app-save-days [views]="views()" [ctx]="ctx()" [open]="open()" prefix="h" (toggled)="toggle($event)" />
            @if (h.total === 1 && !filtered()) {
              <p class="firstonly"><span class="pempty__slot" aria-hidden="true">0</span><span>Nothing else has happened to {{ r.name }} yet. Every change from now on appears here: who made it, when, and what each field was before.</span></p>
            }
          }
          <div class="reg__foot">
            <span>{{ footnote() }}</span>
            @if (next()) {
              <button class="btn" type="button" [disabled]="loadingMore()" (click)="more()"><app-icon name="down" />Show more</button>
            }
          </div>
        }
      </section>
    </div>
  `,
  styles: `
    :host { display: block; }
    .hist { display: grid; grid-template-columns: var(--hist-side) minmax(0, 1fr); gap: var(--s-6); align-items: start; margin-top: var(--s-4); }
    .hside { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); }
    .hside .panel__head { justify-content: space-between; padding: var(--s-2) var(--s-4); }
    .hside .panel__title { font-size: var(--fs-md); }
    .hside .panel__head .linkbtn { font-size: var(--fs-sm); }
    .hside__toggle { display: none; }
    .tlog .reg__status { gap: var(--s-2) var(--s-3); }
    .tlog__chips { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-2); align-items: center; }
    .tlog__chips .fchip b { font-weight: 600; }
    .tlog__pos { font-variant-numeric: tabular-nums; }
    .tlog .regmsg { padding: var(--s-7) var(--s-6); }
    .firstonly { display: flex; gap: var(--s-3); align-items: center; padding: var(--s-4); border-top: var(--line) dashed var(--c-hairline-strong); font-size: var(--fs-sm); color: var(--c-steel); }
    .firstonly .pempty__slot { width: var(--cls-md); height: var(--cls-md); font-size: var(--fs-md); }
    .tlog .reg__foot .btn { min-width: 0; }
    @media (max-width: 1100px) {
      .hist { grid-template-columns: minmax(0, 1fr); gap: var(--s-4); }
      .hside { position: static; }
      .hside__toggle { display: inline-flex; }
      .hside:not(.is-open) .hside__body { display: none; }
      .hside.is-open .hside__body { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); }
      .hside:not(.is-open) .panel__head { border-bottom: 0; border-radius: var(--r-2); }
    }
    @media (max-width: 760px) {
      .hside.is-open .hside__body { grid-template-columns: minmax(0, 1fr); }
      .tlog .regmsg { padding: var(--s-6) var(--s-4); }
    }
    @media (max-width: 520px) { .tlog .reg__foot { flex-direction: column; align-items: stretch; } .tlog .reg__foot .btn { width: 100%; } }
  `,
})
export class RecordHistory {
  private readonly audit = inject(AuditService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly now = inject(CLOCK);

  readonly record = input.required<RecordResponse>();

  protected readonly none: HistoryFilters = { kinds: [], person: null, from: null, to: null };
  protected readonly zone = zoneName(this.now());
  protected readonly formatDay = (moment: string) => formatDayOf(localDay(moment));
  protected readonly today = computed(() => localDay(this.now()));

  private readonly query = toSignal(this.route.queryParamMap, { requireSync: true });

  /** The filters, from the address. */
  protected readonly filters = computed<HistoryFilters>(() => {
    const q = this.query();
    const day = (value: string | null) => (value && /^\d{4}-\d{2}-\d{2}$/.test(value) ? value : null);
    return {
      kinds: (q.get('kind') ?? '').split(',').filter((k): k is HistoryKind => KIND_ORDER.includes(k as HistoryKind)),
      person: q.get('person') || null,
      from: day(q.get('from')),
      to: day(q.get('to')),
    };
  });

  protected readonly filtered = computed(() => {
    const f = this.filters();
    return f.kinds.length > 0 || !!f.person || !!f.from || !!f.to;
  });

  protected readonly filterCount = computed(() => {
    const f = this.filters();
    return (f.kinds.length > 0 ? 1 : 0) + (f.person ? 1 : 0) + (f.from || f.to ? 1 : 0);
  });

  protected readonly showFilters = signal(false);

  /** The first page for the record and its filters. */
  protected readonly page = resource({
    params: () => ({ id: this.record().id, filters: this.filters() }),
    loader: ({ params }) => this.audit.history(params.id, { ...this.request(params.filters), take: PAGE }),
  });

  protected readonly history = computed<History | null>(() => (this.page.hasValue() ? (this.page.value() ?? null) : null));
  protected readonly failure = computed(() => (this.page.error() ? loadFailure(this.page.error()) : null));

  /** Older pages, read with Show more; a new first page starts afresh. */
  private readonly older = linkedSignal<History | null, readonly History[]>({ source: () => this.history(), computation: () => [] });
  protected readonly loadingMore = signal(false);

  protected readonly saves = computed<readonly AuditSave[]>(() => [...(this.history()?.saves ?? []), ...this.older().flatMap((p) => p.saves)]);
  protected readonly next = computed(() => (this.older().at(-1) ?? this.history())?.next ?? null);
  protected readonly ctx = computed(() => {
    const pages = [this.history(), ...this.older()].filter((p): p is History => p !== null);
    return contextOf({ records: pages.flatMap((p) => p.records), accounts: pages.flatMap((p) => p.accounts) }, this.record().id);
  });

  protected readonly views = computed(() => this.saves().map((save) => viewOf(save, this.ctx())));
  protected readonly shown = this.saves;

  /** The saves opened; the newest is open when a history arrives. */
  protected readonly open = linkedSignal<readonly AuditSave[], ReadonlySet<string>>({
    source: () => this.history()?.saves ?? [],
    computation: (saves) => new Set(saves.slice(0, 1).map((save) => viewOf(save, this.ctx()).key)),
  });

  protected readonly scope = computed(() => `${this.record().name} and ${this.record().kind === 'system' ? 'everything under it' : 'what hangs off it'}`);
  protected readonly since = computed(() => (this.history()?.firstAt ? localDay(this.history()!.firstAt!) : null));

  protected readonly kindRows = computed<KindRow[]>(() => {
    const h = this.history();
    const record = this.record();
    const count = (kind: HistoryKind) => h?.kinds.find((k) => k.kind === kind)?.saves ?? 0;
    const system = record.kind === 'system';
    const archived = h?.archivedComponents ?? 0;
    const components = (h?.components ?? 0) - archived;
    return [
      { kind: 'record', name: system ? 'This system' : 'This component', sub: null, count: count('record'), icon: null, cls: record.classCode ?? '·' },
      { kind: 'components', name: system ? 'Components' : 'Its components', sub: archived > 0 ? `${components}, and ${archived} archived` : null, count: count('components'), icon: 'layers' },
      { kind: 'knowledge', name: 'Knowledge entries', sub: null, count: count('knowledge'), icon: 'book' },
      { kind: 'attachments', name: 'Attachments', sub: null, count: count('attachments'), icon: 'paper' },
      { kind: 'links', name: 'Links', sub: 'From it and to it', count: count('links'), icon: 'link' },
      { kind: 'reviews', name: 'Reviews', sub: null, count: count('reviews'), icon: 'check' },
      { kind: 'secrets', name: 'Secrets', sub: 'Set, cleared and viewed', count: count('secrets'), icon: 'key' },
      { kind: 'exports', name: 'Exports', sub: null, count: count('exports'), icon: 'export' },
    ];
  });

  /** The filters as removable chips. */
  protected readonly chips = computed(() => {
    const f = this.filters();
    const chips: { key: 'kinds' | 'person' | 'dates'; label: string; value: string }[] = [];
    if (f.kinds.length > 0) {
      chips.push({ key: 'kinds', label: 'What', value: f.kinds.map((k) => this.kindName(k)).join(', ') });
    }

    if (f.person) {
      chips.push({ key: 'person', label: 'Who', value: this.personName(f.person) });
    }

    if (f.from || f.to) {
      chips.push({ key: 'dates', label: 'When', value: this.rangeWords() });
    }

    return chips;
  });

  /** What the history says when nothing matches. */
  protected readonly nothing = computed(() => {
    const f = this.filters();
    const kinds = f.kinds.length > 0 ? `${f.kinds.map((k) => this.kindName(k)).join(' or ').toLowerCase()} ` : '';
    const person = f.person ? `by ${this.personName(f.person)} ` : '';
    const when = f.from || f.to ? this.rangeWords().toLowerCase() : 'at any time';
    const since = this.history()?.firstAt ? this.formatDay(this.history()!.firstAt!) : 'its start';
    return `No saves in ${this.record().name}’s history are ${kinds}${person}${when}. The history is complete back to ${since}, so the filters are the only thing hiding anything.`;
  });

  protected readonly footnote = computed(() => {
    const h = this.history();
    const since = h?.firstAt ? this.formatDay(h.firstAt) : '';
    if (this.filtered()) {
      return 'History is read-only. Copy any old value to put it back by hand.';
    }

    if (this.next()) {
      return `Older saves go back to ${since}.`;
    }

    return h?.total === 1 ? 'That’s everything since it was created.' : `That’s everything, back to ${since}.`;
  });

  /** New filters go in the address; the page reads them from there. */
  protected apply(filters: HistoryFilters): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        kind: filters.kinds.length > 0 ? filters.kinds.join(',') : null,
        person: filters.person,
        from: filters.from,
        to: filters.to,
      },
    });
  }

  protected unchip(key: 'kinds' | 'person' | 'dates'): void {
    const f = this.filters();
    this.apply(key === 'kinds' ? { ...f, kinds: [] } : key === 'person' ? { ...f, person: null } : { ...f, from: null, to: null });
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('.tlog__pos')?.focus(), { injector: this.injector });
  }

  protected toggle(key: string): void {
    const open = new Set(this.open());
    if (!open.delete(key)) {
      open.add(key);
    }

    this.open.set(open);
  }

  /** Show more: the next page of older saves, and the focus on the first of them. */
  protected async more(): Promise<void> {
    const before = this.next();
    if (!before || this.loadingMore()) {
      return;
    }

    this.loadingMore.set(true);
    try {
      const page = await this.audit.history(this.record().id, { ...this.request(this.filters()), take: PAGE, before });
      const first = page.saves[0];
      this.older.update((pages) => [...pages, page]);
      if (first) {
        const key = viewOf(first, this.ctx()).key.replace(/[^A-Za-z0-9]+/g, '-');
        afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(`#h-${key}-s`)?.focus(), { injector: this.injector });
      }
    } finally {
      this.loadingMore.set(false);
    }
  }

  /** The API's parameters for some filters: days in the reader's time zone, VITALS by who. */
  private request(filters: HistoryFilters): Record<string, string | readonly string[] | null> {
    const start = (day: string | null) => (day ? new Date(`${day}T00:00:00`).toISOString() : null);
    return {
      kind: filters.kinds,
      userName: filters.person && filters.person !== 'vitals' ? filters.person : null,
      who: filters.person === 'vitals' ? 'automatic' : null,
      from: start(filters.from),
      to: filters.to ? start(addDays(filters.to, 1)) : null,
    };
  }

  private kindName(kind: HistoryKind): string {
    return this.kindRows().find((k) => k.kind === kind)?.name ?? kind;
  }

  private personName(person: string): string {
    return this.history()?.people.find((p) => (p.userName ?? 'vitals') === person)?.name ?? person;
  }

  /** "Last 7 days", "Sep 11 to Oct 10", "From Sep 11", "Until Oct 10". */
  private rangeWords(): string {
    const f = this.filters();
    const range = rangeOf(f, this.today());
    if (range === '7') {
      return 'Last 7 days';
    }

    if (range === '30') {
      return 'Last 30 days';
    }

    if (range === 'year') {
      return 'This year';
    }

    const short = (day: string) => formatDayOf(day).replace(`, ${this.today().slice(0, 4)}`, '');
    return f.from && f.to ? `${short(f.from)} to ${short(f.to)}` : f.from ? `From ${short(f.from)}` : f.to ? `Until ${short(f.to)}` : '';
  }
}
