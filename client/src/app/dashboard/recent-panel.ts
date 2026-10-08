import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardRecentItem } from '../api/types';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { CHANGES, recentView, recordLink } from './dashboard-view';
import type { PanelPage } from './expiring-panel';
import { PanelEmpty } from './panel-empty';
import { PanelFoot } from './panel-foot';

/**
 * Recently updated by you (sub-project 5 spec 3 "5a"; the sample's last panel): the records the person changed, latest
 * first, with what the change was and how long ago. Only mine leaves it as it is: it is the person's already.
 */
@Component({
  selector: 'app-recent-panel',
  imports: [Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-recent" [attr.aria-busy]="busy()">
      <div class="panel__head">
        <h2 class="panel__title" id="q-recent">Recently updated by you</h2>
      </div>
      @if (panel(); as p) {
        @if (p.total === 0) {
          <app-panel-empty icon="history" title="You haven’t changed anything yet." text="Records you create or edit appear here, newest first." />
        } @else {
          <ul class="recent">
            @for (row of rows(); track row.item.record.id) {
              <li>
                @if (row.item.record.kind === 'system') {
                  <span class="cls" [attr.aria-label]="'Class ' + row.item.record.classCode">{{ row.item.record.classCode }}</span>
                } @else {
                  <span class="comp" aria-label="Component"><app-icon name="layers" size="xs" /></span>
                }
                <span>
                  <a [routerLink]="recordLink(row.item.record)">{{ row.item.record.name }}</a>
                  <span class="cell-sub">{{ row.view.what }}</span>
                </span>
                <span class="when" [title]="row.view.title">{{ row.view.when }}</span>
              </li>
            }
          </ul>
          <app-panel-foot [total]="p.total" [page]="p.page" [pageSize]="p.pageSize" [noun]="noun" (pageChange)="pageChange.emit($event)" (pageSizeChange)="pageSizeChange.emit($event)" />
        }
      } @else {
        <p class="loading">Loading…</p>
      }
    </section>
  `,
  styles: `
    .recent > li { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-3); align-items: center; padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
    .recent > li:last-child { border-bottom: 0; }
    .recent a { font-weight: 600; color: var(--c-ink); text-decoration: none; }
    .recent a:hover { color: var(--c-link); text-decoration: underline; }
    .cell-sub { font-size: var(--fs-xs); }
    .when { font-size: var(--fs-sm); color: var(--c-steel); white-space: nowrap; }
    .comp { display: inline-grid; place-items: center; width: var(--icon-md); height: var(--icon-md); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); color: var(--c-ink); }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
  `,
})
export class RecentPanel {
  private readonly now = inject(CLOCK);

  readonly panel = input.required<PanelPage<DashboardRecentItem> | undefined>();
  readonly busy = input(false);

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly noun = CHANGES;
  protected readonly recordLink = recordLink;
  protected readonly rows = computed(() => (this.panel()?.items ?? []).map((item) => ({ item, view: recentView(item, this.now()) })));
}
