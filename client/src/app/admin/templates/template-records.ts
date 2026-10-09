import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, linkedSignal, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { type TemplateRecord, type TemplateRecords as RecordsPage, type TemplateRegisterItem, apiBase } from '../../api/types';
import { PreferencesService } from '../../preferences/preferences.service';
import { Icon } from '../../shared/icon';
import { Pager } from '../../shared/pager';
import { loadFailure } from '../../shared/problems';
import { templateCode } from '../../shared/template-codes';
import { ToastService } from '../../shared/toast.service';
import { longDate } from '../admin-words';
import { unitOf } from './template-words';

/** Records per page on a template's Records view. */
export const RECORD_PAGE_SIZES: readonly number[] = [10, 25, 50];

/** Which records the view lists. */
export type RecordsFilter = 'older' | 'all';

interface Row {
  readonly record: TemplateRecord;
  readonly link: readonly string[];
  readonly behind: number;
  readonly sub: string;
  readonly when: string;
}

/**
 * A template's Records view (the admin screens spec 4.4 and 4.6, choice 6; the editor sample's "Records by version"):
 * the records made with it, oldest version first, filtered to those on older versions until All is chosen. Each links
 * to its "Review template update" page when it is behind, or to itself when it is current. There's no bulk upgrade.
 * Records per page are remembered (`pageSizes.templates.records`).
 */
@Component({
  selector: 'app-template-records',
  imports: [Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './template-records.html',
  styleUrl: './template-records.css',
})
export class TemplateRecords {
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);

  readonly template = input.required<TemplateRegisterItem>();

  protected readonly sizes = RECORD_PAGE_SIZES;
  protected readonly filter = signal<RecordsFilter>('older');
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('templates.records', 25));
  protected readonly page = linkedSignal({ source: () => [this.filter(), this.pageSize(), this.template().currentVersion], computation: () => 1 });

  protected readonly unit = computed(() => unitOf(this.template().appliesTo));
  protected readonly components = computed(() => this.template().appliesTo === 'component');
  protected readonly code = computed(() => templateCode(this.template().id, this.template().name));

  protected readonly list = httpResource<RecordsPage>(() =>
    this.template().currentVersion > 0
      ? {
          url: `${apiBase}/templates/${this.template().id}/records`,
          params: { page: this.page(), pageSize: this.pageSize(), ...(this.filter() === 'older' ? { olderThan: this.template().currentVersion } : {}) },
        }
      : undefined,
  );

  /** The page on screen: the last that arrived, so the rows stay while the next one loads. */
  protected readonly shown = linkedSignal<RecordsPage | undefined, RecordsPage | undefined>({
    source: () => (this.list.hasValue() ? this.list.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  protected readonly failure = computed(() => (this.list.error() ? loadFailure(this.list.error()) : null));

  protected readonly rows = computed<Row[]>(() => {
    const page = this.shown();
    if (!page) {
      return [];
    }

    return page.items.map((record) => {
      const base = record.kind === 'system' ? '/systems' : '/components';
      const behind = page.currentVersion - record.templateVersion;
      return {
        record,
        behind,
        link: behind > 0 ? [base, record.id, 'template-update'] : [base, record.id],
        sub: record.kind === 'system' ? [`Class ${record.classCode ?? '–'}`, record.ownerName].filter(Boolean).join(' · ') : this.template().name,
        when: longDate(new Date(record.updatedAt)),
      };
    });
  });

  /** "2 on older versions · oldest first", "7 systems · oldest version first". */
  protected readonly status = computed(() => {
    const page = this.shown();
    if (!page) {
      return null;
    }

    return this.filter() === 'older'
      ? { count: `${page.onOlderVersions} on older ${page.onOlderVersions === 1 ? 'version' : 'versions'}`, rest: 'oldest first' }
      : { count: `${page.allRecords} ${page.allRecords === 1 ? this.unit()[0] : this.unit()[1]}`, rest: 'oldest version first' };
  });

  /** "1–25 of 40". */
  protected readonly position = computed(() => {
    const total = this.shown()?.total ?? 0;
    const from = (this.page() - 1) * this.pageSize() + 1;
    return total === 0 ? '' : `${from}–${Math.min(total, this.page() * this.pageSize())} of ${total}`;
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

  protected show(filter: RecordsFilter): void {
    this.filter.set(filter);
  }

  protected setPageSize(event: Event): void {
    const size = Number((event.target as HTMLSelectElement).value);
    this.pageSize.set(size);
    this.preferences.setPageSize('templates.records', size);
    this.toasts.show(`Showing ${size} records a page. VITALS remembers this for you.`);
  }
}
