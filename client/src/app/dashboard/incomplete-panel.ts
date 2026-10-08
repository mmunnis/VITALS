import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardIncompleteItem } from '../api/types';
import { Icon } from '../shared/icon';
import { RECORDS, gapView, gaps, recordLink } from './dashboard-view';
import type { PanelPage } from './expiring-panel';
import { PanelEmpty } from './panel-empty';
import { PanelFoot } from './panel-foot';

/**
 * Incomplete (sub-project 5 spec 3 "5a"; the sample's third panel): records with something missing, most gaps first,
 * a line for each gap: a required field left empty (which one), a system without an owner email, a system with no
 * knowledge entries. Editors get the way to fill each.
 */
@Component({
  selector: 'app-incomplete-panel',
  imports: [Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-incomplete" [attr.aria-busy]="busy()">
      <div class="panel__head">
        <h2 class="panel__title" id="q-incomplete">Incomplete</h2>
        @if (panel(); as p) {
          <span class="count">{{ p.total }}</span>
        }
        <span class="panel__meta">Most gaps first</span>
      </div>
      @if (panel(); as p) {
        @if (p.total === 0) {
          <app-panel-empty
            icon="check"
            title="Nothing is missing."
            [text]="'Every ' + (mine() ? 'one of your records' : 'record') + ' has its required fields, an owner email and, for systems, at least one knowledge entry.'"
          />
        } @else {
          <ul class="ilist">
            @for (row of rows(); track row.item.record.id) {
              <li>
                <p class="ilist__sys">
                  @if (row.item.record.kind === 'system') {
                    <span class="cls" [attr.aria-label]="'Class ' + row.item.record.classCode">{{ row.item.record.classCode }}</span>
                  } @else {
                    <span class="comp" aria-label="Component"><app-icon name="layers" size="xs" /></span>
                  }
                  <a [routerLink]="recordLink(row.item.record)">{{ row.item.record.name }}</a>
                  @if (row.item.record.kind === 'component') {
                    <span class="ilist__of">in {{ row.item.record.systemName }}</span>
                  }
                  <span class="ilist__n">{{ row.count }}</span>
                </p>
                <ul class="gaps">
                  @for (gap of row.gaps; track $index) {
                    <li class="gap">
                      <span class="stag" [class]="gap.tone"><span>{{ gap.tag }}</span></span>
                      <span class="gap__txt">
                        @if (gap.strong) {
                          <b>{{ gap.lead }}</b>{{ ' ' }}<span class="gap__why">{{ gap.rest }}</span>
                        } @else {
                          {{ gap.lead }}{{ gap.rest ? ' ' + gap.rest : '' }}
                        }
                        @if (canEdit()) {
                          {{ ' ' }}<a [routerLink]="gap.link" [fragment]="gap.fragment ?? undefined">{{ gap.action }}</a>
                        }
                      </span>
                    </li>
                  }
                </ul>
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
    .panel__meta { color: var(--c-steel); font-size: var(--fs-sm); }
    .ilist > li { display: grid; grid-template-columns: minmax(0, 1fr); gap: var(--s-2); padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
    .ilist > li:last-child { border-bottom: 0; }
    .ilist__sys { display: flex; align-items: center; gap: var(--s-2); font-weight: 600; flex-wrap: wrap; }
    .ilist__sys .cls { width: var(--icon-md); height: var(--icon-md); font-size: var(--fs-sm); }
    .ilist__sys a { color: var(--c-ink); text-decoration: none; }
    .ilist__sys a:hover { color: var(--c-link); text-decoration: underline; }
    .ilist__of { font-weight: 400; font-size: var(--fs-sm); color: var(--c-steel); }
    .ilist__n { margin-left: auto; font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); }
    .comp { display: inline-grid; place-items: center; width: var(--icon-md); height: var(--icon-md); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); color: var(--c-ink); }
    .gaps { display: flex; flex-direction: column; gap: var(--s-1); }
    .gap { display: grid; grid-template-columns: var(--gap-k) minmax(0, 1fr); gap: var(--s-2); align-items: baseline; font-size: var(--fs-sm); }
    .gap .stag { justify-self: start; }
    .gap__txt { color: var(--c-ink); }
    .gap__txt b { font-weight: 600; }
    .gap__txt a { white-space: nowrap; }
    .gap__why { color: var(--c-steel); }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
    @media (max-width: 520px) { .gap { grid-template-columns: minmax(0, 1fr); gap: var(--s-0); } }
  `,
})
export class IncompletePanel {
  readonly panel = input.required<PanelPage<DashboardIncompleteItem> | undefined>();
  readonly mine = input(false);
  readonly busy = input(false);
  readonly canEdit = input(false);

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly noun = RECORDS;
  protected readonly recordLink = recordLink;
  protected readonly rows = computed(() =>
    (this.panel()?.items ?? []).map((item) => ({ item, count: gaps(item.gaps.length), gaps: item.gaps.map((gap) => gapView(gap, item.record)) })),
  );
}
