import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { apiBase, type KnowledgeListItem, type KnowledgeListPage } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { entryAnchor } from '../records/knowledge-entries';
import { CLOCK, ago, daysFrom, formatMoment } from '../shared/dates';
import { FILTER_DELAY_MS, debounced } from '../shared/debounced';
import { type Segment, highlight } from '../shared/highlight';
import { Icon } from '../shared/icon';
import { Pager } from '../shared/pager';
import { loadFailure } from '../shared/problems';
import { RowLink } from '../shared/row-link';
import { ToastService } from '../shared/toast.service';
import { knowledgeNumber, padNumber } from './knowledge-number';

interface Row {
  readonly entry: KnowledgeListItem;
  readonly number: string;
  readonly numberMatched: boolean;
  readonly title: Segment[];
  readonly link: readonly string[];
  readonly fragment: string;
  readonly date: string;
  readonly ago: string;
}

/**
 * The Knowledge list (/knowledge): the approved sample knowledge-list.html. Every knowledge entry on an active record,
 * newest first, as an index of KB tags, filtered by number or by part of the title, with a line that says how the
 * filter was read ("Looking for KB-0031 and titles that contain “31”"). An entry opens on its record's page.
 */
@Component({
  selector: 'app-knowledge-list',
  imports: [Icon, Pager, RouterLink, RowLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './knowledge-list.html',
})
export class KnowledgeList {
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);

  protected readonly query = signal(inject(ActivatedRoute).snapshot.queryParamMap.get('q') ?? '');
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('knowledge'));

  private readonly settledQuery = debounced(this.query, FILTER_DELAY_MS);

  /** The page asked for; back to page 1 when the filter settles on something new or the page size changes. */
  protected readonly page = linkedSignal({ source: () => [this.settledQuery(), this.pageSize()], computation: () => 1 });

  protected readonly list = httpResource<KnowledgeListPage>(() => ({
    url: `${apiBase}/knowledge-entries`,
    params: { page: this.page(), pageSize: this.pageSize(), ...(this.settledQuery().trim() ? { q: this.settledQuery().trim() } : {}) },
  }));

  /** How many entries there are in all, for the strip and "3 of 14 entries match". */
  protected readonly all = httpResource<KnowledgeListPage>(() => ({ url: `${apiBase}/knowledge-entries`, params: { pageSize: 1 } }));
  protected readonly allCount = computed(() => (this.all.hasValue() ? this.all.value().total : null));

  protected readonly shown = linkedSignal<KnowledgeListPage | undefined, KnowledgeListPage | undefined>({
    source: () => (this.list.hasValue() ? this.list.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  constructor() {
    // The pager doesn't keep the page in range when the total shrinks (entries deleted meanwhile).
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

  protected readonly number = computed(() => knowledgeNumber(this.query()));
  protected readonly padded = computed(() => (this.number() === null ? '' : padNumber(this.number()!)));
  protected readonly failure = computed(() => (this.list.error() ? loadFailure(this.list.error()) : null));

  /** No entries at all yet (not merely none that match). */
  protected readonly empty = computed(() => this.allCount() === 0);

  protected readonly rows = computed<Row[]>(() => {
    const q = this.settledQuery().trim();
    const number = knowledgeNumber(q);
    return (this.shown()?.items ?? []).map((entry) => ({
      entry,
      number: padNumber(entry.number),
      numberMatched: entry.number === number,
      title: highlight(entry.title, entry.number === number ? '' : q),
      link: [entry.recordKind === 'system' ? '/systems' : '/components', entry.recordId],
      fragment: entryAnchor(entry),
      date: formatMoment(entry.createdAt),
      ago: ago(-daysFrom(this.now(), entry.createdAt)),
    }));
  });

  protected setQuery(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  protected clear(focus: HTMLInputElement): void {
    this.query.set('');
    focus.focus();
  }

  protected setPageSize(size: number): void {
    this.pageSize.set(size);
    this.preferences.setPageSize('knowledge', size);
    this.toasts.show(`Showing up to ${size} rows. Saved as your preference.`);
  }
}
