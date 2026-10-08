import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, linkedSignal, resource, signal, untracked, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { apiBase, type SearchCount, type SearchResponse } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { Icon } from '../shared/icon';
import { Pager } from '../shared/pager';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { type HitView, hitView } from './search-hits';
import {
  FILTER_KEYS,
  type FilterKey,
  type Filters,
  MAX_PAGE_SIZE,
  MAX_RESULTS,
  NO_FILTERS,
  type SearchState,
  type SortKey,
  appliedCount,
  lastPage,
  pagedTotal,
  queryParamsOf,
  replaced,
  requestParams,
  stateFrom,
  toggled,
} from './search-state';
import { MAX_QUERY, type Run, closeSpellings, parseQuery } from './search-text';
import { SearchService } from './search.service';

/** A filter's group on the left: check boxes, class plates, or a select ("Any template"). */
interface FilterGroup {
  readonly key: FilterKey;
  readonly title: string;
  readonly kind: 'checks' | 'plates' | 'select';
  readonly any: string;
  readonly values: readonly SearchCount[];
  readonly selected: readonly string[];
}

/** An applied filter, as a chip that removes itself. */
interface Chip {
  readonly key: FilterKey;
  readonly title: string;
  readonly value: string;
  readonly label: string;
}

/** A piece of the line that says how the search was read: text, or a word in bold (monospaced for a term). */
export interface SaidPart {
  readonly text: string;
  readonly strong: boolean;
  readonly mono: boolean;
}

/** How the search was read: the line's parts, and for close spellings the search for exactly what was typed. */
export interface Said {
  readonly parts: readonly SaidPart[];
  readonly exactly: string | null;
}

const plain = (text: string): SaidPart => ({ text, strong: false, mono: false });
const strong = (text: string, mono = false): SaidPart => ({ text, strong: true, mono });

/** "a and b", "a, b and c", each in bold. */
function listed(items: readonly string[]): SaidPart[] {
  return items.flatMap((item, i) => [...(i === 0 ? [] : [plain(i === items.length - 1 ? ' and ' : ', ')]), strong(item)]);
}

/**
 * The line under the box (the sample's): close spellings ("No exact match for harbr. Showing close spellings: harbor."),
 * an exact term ("kb31 is a knowledge entry number, so KB-0031 comes first."), phrases and exclusions ("Showing results
 * for the phrase session expired, leaving out sftp."), or the words ("Showing results for payroll.").
 */
export function saidOf(q: string, views: readonly HitView[], archived: boolean, ignored: number, sort: SortKey = 'best'): Said {
  const parsed = parseQuery(q);
  const typed = [...parsed.words, ...parsed.phrases].join(' ');
  let parts: SaidPart[];
  let exactly: string | null = null;
  // Best match first, an exact match is the first hit; in another order, any hit may be one.
  const first = sort === 'best' ? views[0]?.hit : views.find((view) => view.hit.exact)?.hit;
  if (views.length > 0 && views.every((view) => view.close)) {
    const words = closeSpellings(views.flatMap((view): Run[] => [...view.title, ...view.snippet])).slice(0, 3);
    parts = [plain('No exact match for '), strong(typed), plain('. Showing close spellings'), ...(words.length > 0 ? [plain(': '), strong(words.join(', '))] : []), plain('.')];
    exactly = typed;
  } else if (first?.exact && EXACT_WHAT[first.reason]) {
    parts =
      parsed.words.length === 1 && parsed.phrases.length === 0
        ? [
            strong(parsed.words[0]!, true),
            plain(` is ${EXACT_WHAT[first.reason]}${sort !== 'best' ? '.' : `, so ${first.knowledge ? `${first.knowledge.displayNumber} comes` : 'exact matches come'} first.`}`),
          ]
        : [plain(sort !== 'best' ? 'Exact matches are marked “Exact”.' : 'Exact matches come first.')];
  } else if (parsed.phrases.length > 0 || parsed.excluded.length > 0) {
    parts = [
      plain('Showing results for '),
      ...(parsed.phrases.length > 0 ? [plain(parsed.phrases.length === 1 ? 'the phrase ' : 'the phrases '), ...listed(parsed.phrases)] : []),
      ...(parsed.words.length > 0 ? [plain(parsed.phrases.length > 0 ? ' with ' : ''), strong(parsed.words.join(' '))] : []),
      ...(parsed.excluded.length > 0 ? [plain(', leaving out '), ...listed(parsed.excluded)] : []),
      plain('.'),
    ];
  } else {
    parts = [plain('Showing results for '), strong(q), plain(archived ? ', archived records included.' : '.')];
  }

  if (ignored > 0) {
    parts = [...parts, plain(` ${ignored === 1 ? 'One word was' : `${ignored} words were`} left out: a search uses the first 16.`)];
  }

  return { parts, exactly };
}

/** An answer, and the search it answers (the page may already show another while the next answer comes). */
interface Answer {
  readonly response: SearchResponse;
  readonly state: SearchState;
}

/** When filters leave nothing: the results without any filter, and without each of the first few. */
interface Helps {
  readonly all: number | null;
  readonly each: readonly { readonly chip: Chip; readonly total: number | null }[];
  /** Every applied filter was counted (not only the first few). */
  readonly every: boolean;
}

/** A result: the hit, and other pages of the same file found on this page of results ("Also on page 3"). */
interface Row {
  readonly view: HitView;
  readonly also: string | null;
}

const TITLES: Readonly<Record<FilterKey, string>> = {
  kind: 'Kind',
  type: 'System type',
  class: 'Class',
  template: 'Template',
  owner: 'Owner',
  environment: 'Environment',
};

/** What an exact term is, by the reason the API gives a hit on one. */
const EXACT_WHAT: Readonly<Record<string, string>> = {
  'Host name': 'a host name',
  'IP address': 'an IP address',
  'KB number': 'a knowledge entry number',
  Thumbprint: 'a certificate thumbprint',
  'External ID': 'an external ID',
};

/** The Sort menu's choices (Direction A's Search screen). */
const SORT_CHOICES: readonly { key: SortKey; label: string }[] = [
  { key: 'best', label: 'Best match' },
  { key: 'newest', label: 'Newest' },
  { key: 'system', label: 'System name' },
];

/** The most "N results without it" counts asked for when filters leave nothing. */
const MAX_HELPS = 8;

/**
 * The Search page (/search; sub-project 4 spec 4b and the approved sample search-page.html): a query box, then the
 * results best first with their source, snippet and why each ranked, filters with counts on the left (kind, system
 * type, class, template, owner, environment, archived), the applied filters as chips, and pages of results with the
 * size saved per user (`pageSizes.search`). The query, filters and page live in the URL, so a search can be shared and
 * bookmarked. With no query it says what search understands; with no results, what to try; while the server's index is
 * rebuilt, that results may be incomplete. Snippets are shown as text runs, never as HTML.
 */
@Component({
  selector: 'app-search-page',
  imports: [Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './search-page.html',
})
export class SearchPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);
  private readonly service = inject(SearchService);
  private readonly injector = inject(Injector);
  private readonly box = viewChild<ElementRef<HTMLInputElement>>('box');
  private readonly resultsHeading = viewChild<ElementRef<HTMLElement>>('resultsHeading');

  protected readonly maxQuery = MAX_QUERY;
  protected readonly maxResults = MAX_RESULTS;

  private readonly params = toSignal(this.route.queryParamMap, { initialValue: this.route.snapshot.queryParamMap });

  /** The search the URL holds. */
  protected readonly state = computed(() => stateFrom(this.params()));
  protected readonly q = computed(() => this.state().q.trim());

  /** What is in the box: the URL's query until it is edited (a filter changed meanwhile keeps the edit). */
  private readonly urlQuery = computed(() => this.state().q);
  protected readonly draft = linkedSignal(() => this.urlQuery());

  /** A phone's box has a shorter placeholder (the sample's 520 px). */
  private readonly tiny = signal(typeof matchMedia === 'function' && matchMedia('(max-width: 520px)').matches);
  protected readonly placeholder = computed(() => (this.tiny() ? 'Name, host, IP, KB number or words' : 'A name, host name, IP address, KB number, or words from a problem'));

  protected readonly pageSize = linkedSignal(() => Math.min(MAX_PAGE_SIZE, this.preferences.pageSize('search')));

  protected readonly results = httpResource<SearchResponse>(() =>
    this.q() ? { url: `${apiBase}/search`, params: requestParams(this.state(), this.pageSize()) } : undefined,
  );

  /** The last answer with the search it was for, kept while the next one loads. */
  private readonly answer = linkedSignal<Answer | undefined, Answer | undefined>({
    source: () => (this.results.hasValue() ? { response: this.results.value(), state: untracked(this.state) } : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  protected readonly shown = computed(() => this.answer()?.response);
  /** The query the results shown are for: the marks and the line under the box follow it, not the URL's newer one. */
  private readonly shownQuery = computed(() => this.answer()?.state.q.trim() ?? '');
  /** The order the results shown are in. */
  protected readonly shownSort = computed(() => this.answer()?.state.sort ?? 'best');

  protected readonly failure = computed(() => (this.results.error() ? loadFailure(this.results.error()) : null));
  protected readonly total = computed(() => this.shown()?.total ?? 0);
  protected readonly applied = computed(() => appliedCount(this.state().filters));

  protected readonly rows = computed<Row[]>(() => {
    const q = this.shownQuery();
    const rows: { view: HitView; also: string[]; key: string }[] = [];
    for (const hit of this.shown()?.hits ?? []) {
      const view = hitView(hit, q);
      const file = hit.attachment?.page != null ? hit.attachment.id : null;
      const first = file ? rows.find((row) => row.view.hit.attachment?.id === file && row.view.part) : undefined;
      if (first && view.part) {
        first.also.push(view.part.value);
        continue;
      }

      rows.push({ view, also: [], key: view.part?.key ?? '' });
    }

    return rows.map(({ view, also, key }) => ({
      view,
      also: also.length === 0 ? null : `Also on ${(key || 'page').toLowerCase()}${also.length > 1 ? 's' : ''} ${also.length > 1 ? `${also.slice(0, -1).join(', ')} and ${also.at(-1)}` : also[0]}`,
    }));
  });

  /** Every hit on this page matched only close spellings of what was typed. */
  protected readonly closeOnly = computed(() => this.rows().length > 0 && this.rows().every((row) => row.view.close));
  protected readonly anyExact = computed(() => this.rows().some((row) => row.view.hit.exact));

  /** How the search was read, under the box (spec 4b; the sample). */
  protected readonly said = computed<Said | null>(() =>
    this.answer() && this.total() > 0
      ? saidOf(this.shownQuery(), this.rows().map((row) => row.view), this.answer()!.state.archived, this.answer()!.response.ignoredWords, this.shownSort())
      : null,
  );

  /** Filters: kinds, types, classes and environments with every value, templates and owners with a select. */
  protected readonly groups = computed<FilterGroup[]>(() => {
    const counts = this.shown()?.counts;
    const filters = this.state().filters;
    return FILTER_KEYS.map((key) => {
      const known = counts?.[key] ?? [];
      const unknown = filters[key].filter((value) => !known.some((count) => count.value.toLowerCase() === value.toLowerCase()));
      return {
        key,
        title: TITLES[key],
        kind: key === 'class' ? 'plates' : key === 'template' || key === 'owner' ? 'select' : 'checks',
        any: key === 'template' ? 'Any template' : 'Any owner',
        values: [...known, ...unknown.map((value) => ({ value, label: value, count: 0 }))],
        selected: filters[key],
      };
    });
  });

  protected readonly chips = computed<Chip[]>(() => this.chipsOf(this.state().filters));

  /** Archived hits, counted whether they are shown or not: "1 more result". */
  protected readonly archivedCount = computed(() => this.shown()?.counts.archived.find((count) => count.value === 'archived')?.count ?? 0);

  /** Filters show once a search has results, or filters to take off. */
  protected readonly showFilters = computed(() => this.total() > 0 || this.applied() > 0);

  /** The filters fold into a panel on a narrow screen (the sample's 900 px). */
  protected readonly filtersOpen = signal(typeof matchMedia !== 'function' || !matchMedia('(max-width: 900px)').matches);

  /**
   * When filters leave nothing: how many results there are without any filter, and without each of the first 8 (one
   * one-hit search each, only in this state). A count that fails (a 429) is unknown, never 0.
   */
  private readonly helps = resource({
    params: () => {
      const answer = this.results.hasValue() ? this.results.value() : undefined;
      return answer && answer.total === 0 && this.applied() > 0 ? this.state() : undefined;
    },
    loader: async ({ params }): Promise<Helps> => {
      const count = (filters: Filters) => this.service.total({ ...params, filters }).catch(() => null);
      const chips = this.chipsOf(params.filters);
      const checked = chips.slice(0, MAX_HELPS);
      const [all, ...each] = await Promise.all([count(NO_FILTERS), ...checked.map((chip) => count(toggled(params.filters, chip.key, chip.value)))]);
      return { all: all ?? null, each: checked.map((chip, i) => ({ chip, total: each[i] ?? null })), every: chips.length === checked.length };
    },
  });

  protected readonly helped = computed<Helps | null>(() => (this.helps.hasValue() ? (this.helps.value() ?? null) : null));
  protected readonly removable = computed(() => (this.helped()?.each ?? []).filter((help): help is { chip: Chip; total: number } => (help.total ?? 0) > 0));
  protected readonly uncounted = computed(() => (this.helped()?.each ?? []).some((help) => help.total === null));

  /**
   * "Use fewer words", for a query of three words or more, where a hit needs at least half of them (one of one or two
   * is enough, so fewer can't find more there): its first three words, each a search to try.
   */
  protected readonly fewerWords = computed(() => {
    const words = parseQuery(this.q()).words;
    return words.length > 2 ? words.slice(0, 3) : [];
  });

  constructor() {
    const destroyRef = inject(DestroyRef);
    for (const [query, set] of [
      ['(max-width: 900px)', (matches: boolean) => this.filtersOpen.set(!matches)],
      ['(max-width: 520px)', (matches: boolean) => this.tiny.set(matches)],
    ] as const) {
      const list = typeof matchMedia === 'function' ? matchMedia(query) : null;
      if (list) {
        const changed = (event: MediaQueryListEvent) => set(event.matches);
        list.addEventListener('change', changed);
        destroyRef.onDestroy(() => list.removeEventListener('change', changed));
      }
    }

    // A page past the end (a bookmark from when there were more results, or past the first 1,000) goes to the last
    // page there is.
    effect(() => {
      const answer = this.answer();
      if (answer && answer.response.total > 0) {
        const last = lastPage(answer.response.total, untracked(this.pageSize));
        if (answer.state.page > last) {
          untracked(() => this.go({ ...answer.state, page: last }, true));
        }
      }
    });
  }

  protected typed(event: Event): void {
    this.draft.set((event.target as HTMLInputElement).value);
  }

  /** Enter in the box: searches for it, with the filters kept, from the first page. */
  protected submit(event: Event): void {
    event.preventDefault();
    this.go({ ...this.state(), q: this.draft(), page: 1 });
  }

  protected clear(): void {
    this.draft.set('');
    this.go({ q: '', filters: NO_FILTERS, archived: false, sort: 'best', page: 1 });
    this.box()?.nativeElement.focus();
  }

  /** A search to try ("Use fewer words", "Search for exactly"): only that, no filters, best match first. */
  protected tryQuery(q: string): void {
    this.draft.set(q);
    this.go({ q, filters: NO_FILTERS, archived: false, sort: 'best', page: 1 });
    this.box()?.nativeElement.focus();
  }

  protected toggle(key: FilterKey, value: string): void {
    this.go({ ...this.state(), filters: toggled(this.state().filters, key, value), page: 1 });
  }

  protected choose(key: FilterKey, event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.go({ ...this.state(), filters: replaced(this.state().filters, key, value ? [value] : []), page: 1 });
  }

  protected remove(chip: Chip, focusNext: boolean): void {
    const index = this.chips().findIndex((c) => c.key === chip.key && c.value === chip.value);
    this.go({ ...this.state(), filters: toggled(this.state().filters, chip.key, chip.value), page: 1 });
    if (focusNext) {
      afterNextRender(
        () => {
          const chips = document.querySelectorAll<HTMLElement>('.search-main > .applied .fchip');
          (chips[Math.min(index, chips.length - 1)] ?? this.box()?.nativeElement)?.focus();
        },
        { injector: this.injector },
      );
    }
  }

  protected clearFilters(): void {
    this.go({ ...this.state(), filters: NO_FILTERS, page: 1 });
    this.box()?.nativeElement.focus();
  }

  protected setArchived(archived: boolean, focusResults = false): void {
    this.go({ ...this.state(), archived, page: 1 });
    if (focusResults) {
      this.focusResults();
    }
  }

  protected goToPage(page: number): void {
    this.go({ ...this.state(), page });
    this.focusResults();
  }

  protected setPageSize(size: number): void {
    const pageSize = Math.min(MAX_PAGE_SIZE, size);
    this.pageSize.set(pageSize);
    this.preferences.setPageSize('search', pageSize);
    this.toasts.show(`Showing up to ${pageSize} results a page. Saved as your preference.`);
    if (this.state().page > 1) {
      this.go({ ...this.state(), page: 1 });
    }
  }

  /** The Sort menu: the same search in another order, from the first page. */
  protected changeSort(event: Event): void {
    const sort = SORT_CHOICES.find((choice) => choice.key === (event.target as HTMLSelectElement).value)?.key ?? 'best';
    this.go({ ...this.state(), sort, page: 1 });
  }

  protected changeSize(event: Event): void {
    this.setPageSize(Number((event.target as HTMLSelectElement).value));
  }

  protected toggleFilters(event: Event): void {
    this.filtersOpen.set((event.target as HTMLDetailsElement).open);
  }

  protected doneWithFilters(summary: HTMLElement): void {
    this.filtersOpen.set(false);
    summary.focus();
    this.resultsHeading()?.nativeElement.closest('.panel')?.scrollIntoView?.({ block: 'start' });
  }

  protected readonly lastPage = computed(() => lastPage(this.total(), this.pageSize()));
  protected readonly pagedTotal = computed(() => pagedTotal(this.total(), this.pageSize()));

  protected readonly sizes = [10, 25, 50, 100];
  protected readonly sorts = SORT_CHOICES;
  protected readonly sizeChoices = computed(() => [...new Set([...this.sizes, this.pageSize()])].sort((a, b) => a - b));

  protected isOn(group: FilterGroup, value: string): boolean {
    return group.selected.some((selected) => selected.toLowerCase() === value.toLowerCase());
  }

  private chipsOf(filters: Filters): Chip[] {
    const counts = this.shown()?.counts;
    return FILTER_KEYS.flatMap((key) =>
      filters[key].map((value) => {
        const label = counts?.[key].find((count) => count.value.toLowerCase() === value.toLowerCase())?.label ?? value;
        return { key, title: TITLES[key], value, label: key === 'class' ? `Class ${label}` : label };
      }),
    );
  }

  private go(state: SearchState, replaceUrl = false): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: queryParamsOf(state), replaceUrl });
  }

  private focusResults(): void {
    afterNextRender(() => this.resultsHeading()?.nativeElement.focus({ preventScroll: false }), { injector: this.injector });
  }
}
