import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardReviewItem } from '../api/types';
import type { AcknowledgeTarget } from '../reminders/acknowledge-dialog';
import { AcknowledgedNote } from '../reminders/acknowledged-note';
import { Icon } from '../shared/icon';
import { RECORDS, THRESHOLDS, recordLink, reviewView } from './dashboard-view';
import type { PanelPage } from './expiring-panel';
import { PanelEmpty } from './panel-empty';
import { PanelFoot } from './panel-foot';

/**
 * Needs review (sub-project 5 spec 3 "5a"; the sample's second panel): records past their review date, most overdue
 * first, then, with the person's threshold ("Also show records not reviewed in 180+ days", saved for them), records not
 * reviewed in that many days, oldest first. Each row shows its age drawn against its class's cycle. Editors acknowledge
 * an overdue review from its row (sub-project 5b), and an acknowledged one shows its note under its row.
 */
@Component({
  selector: 'app-review-panel',
  imports: [AcknowledgedNote, Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-review" [attr.aria-busy]="busy()">
      <div class="panel__head">
        <h2 class="panel__title" id="q-review">Needs review</h2>
        @if (panel(); as p) {
          <span class="count">{{ p.total }}</span>
        }
        @if (cycles()) {
          <span class="panel__meta">{{ cycles() }}</span>
        }
        <div class="panel__end thr">
          <label for="thr">Also show records not reviewed in</label>
          <span class="select select--sm">
            <select id="thr" aria-describedby="thr-saved" (change)="choose($event)">
              @for (days of choices(); track days) {
                <option [value]="days" [selected]="days === threshold()">{{ days === 0 ? 'Off' : days + '+ days' }}</option>
              }
            </select>
            <app-icon name="down" size="xs" />
          </span>
          <span class="saved" id="thr-saved" role="status" [class.is-fresh]="fresh()">{{ fresh() ? 'Saved' : 'Saved for you' }}</span>
        </div>
      </div>
      @if (panel(); as p) {
        @if (p.total === 0) {
          <app-panel-empty
            icon="check"
            [title]="mine() ? 'Your records are all inside their review cycle.' : 'Every record is inside its review cycle.'"
            [text]="threshold() > 0 ? 'Records not reviewed in ' + threshold() + '+ days would also appear here, as you asked.' : 'Records appear here once they pass their review date.'"
          />
        } @else {
          <table class="tbl tbl--stack">
            <thead>
              <tr>
                <th scope="col" class="col-days">Status</th><th scope="col">Record</th><th scope="col">Owner</th><th scope="col">Last reviewed</th>
                @if (canEdit()) {
                  <th scope="col" class="col-act"><span class="sr-only">Acknowledge</span></th>
                }
              </tr>
            </thead>
            <tbody>
              @for (row of rows(); track row.item.record.id) {
                <tr [class.has-ack]="row.item.reminder?.acknowledgement">
                  <td class="col-days">
                    <span class="dtag" [class.dtag--crit]="row.view.tag.tone === 'crit'">
                      <span class="dtag__k">{{ row.view.tag.key }}</span><span class="dtag__v">{{ row.view.tag.days }}<small>d</small></span>
                    </span>
                    <span class="sr-only">, {{ row.view.tag.spoken }}</span>
                  </td>
                  <td data-label="Record">
                    <span class="sys">
                      @if (row.item.record.classCode) {
                        <span class="cls" [attr.aria-label]="'Class ' + row.item.record.classCode">{{ row.item.record.classCode }}</span>
                      }
                      <span><a [routerLink]="recordLink(row.item.record)">{{ row.item.record.name }}</a><span class="cell-sub">{{ row.view.sub }}</span></span>
                    </span>
                  </td>
                  <td data-label="Owner">
                    @if (row.item.owner) {
                      {{ row.item.owner }}
                    } @else {
                      <span class="noowner">No owner</span>
                    }
                  </td>
                  <td data-label="Reviewed">
                    <div>
                      <span class="date" [class.date--never]="row.view.never">{{ row.view.reviewed }}</span>
                      <span class="gauge">
                        <span class="gauge__bar" aria-hidden="true">
                          <span class="gauge__fill" [style.--fill.%]="row.view.fill"></span>
                          @if (row.view.over) {
                            <span class="gauge__over" [style.--cyc.%]="row.view.cycle" [style.--fill.%]="100"></span>
                          }
                          <span class="gauge__tick" [style.--cyc.%]="row.view.cycle"></span>
                        </span>
                        <span class="gauge__txt"><b>{{ row.item.ageDays }}</b> days · cycle {{ row.item.cycleDays }}</span>
                      </span>
                    </div>
                  </td>
                  @if (canEdit()) {
                    <td class="col-act">
                      @if (row.item.overdueDays !== null && !row.item.reminder?.acknowledgement) {
                        <button class="btn btn--sm" type="button" (click)="acknowledge.emit(target(row.item))">
                          <app-icon name="ack" size="xs" />Acknowledge<span class="sr-only"> {{ row.item.record.name }}’s review</span>
                        </button>
                      }
                    </td>
                  }
                </tr>
                @if (row.item.reminder?.acknowledgement; as acknowledgement) {
                  <tr class="ackrow">
                    <td class="ackrow__pad"></td>
                    <td [attr.colspan]="canEdit() ? 4 : 3"><app-acknowledged-note [acknowledgement]="acknowledgement" [reminder]="{ subject: 'review', dueOn: row.item.nextReviewDue }" /></td>
                  </tr>
                }
              }
            </tbody>
          </table>
          <app-panel-foot [total]="p.total" [page]="p.page" [pageSize]="p.pageSize" [noun]="noun" (pageChange)="pageChange.emit($event)" (pageSizeChange)="pageSizeChange.emit($event)" />
        }
      } @else {
        <p class="loading">Loading…</p>
      }
    </section>
  `,
  styles: `
    .panel__meta { color: var(--c-steel); font-size: var(--fs-sm); }
    .panel__end { margin-left: auto; }
    .thr { display: inline-flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; font-size: var(--fs-sm); color: var(--c-steel); }
    .thr label { color: var(--c-ink); font-weight: 500; }
    .saved { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .saved::before { content: ''; width: var(--lamp); height: var(--lamp); border-radius: var(--r-1); background: var(--c-go); }
    .saved.is-fresh { color: var(--c-ink); }
    .col-days { width: calc(var(--dtag-w) + var(--s-6)); }
    .sys { display: flex; align-items: center; gap: var(--s-3); }
    .sys a { font-weight: 600; color: var(--c-ink); text-decoration: none; }
    .sys a:hover { color: var(--c-link); text-decoration: underline; }
    .noowner, .date--never { color: var(--c-steel); font-style: italic; }
    .date { display: block; margin-bottom: var(--s-1); }
    .gauge { display: flex; flex-direction: column; gap: var(--s-1); min-width: var(--gauge-w); }
    .gauge__bar { position: relative; width: var(--gauge-w); max-width: 100%; height: var(--gauge-h); background: var(--c-panel); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); overflow: hidden; }
    .gauge__fill { position: absolute; left: 0; top: 0; bottom: 0; width: var(--fill, 0%); background: var(--c-steel); }
    .gauge__over { position: absolute; top: 0; bottom: 0; left: var(--cyc, 100%); right: calc(100% - var(--fill, 0%)); background: var(--c-red); }
    .gauge__tick { position: absolute; top: calc(-1 * var(--line)); bottom: calc(-1 * var(--line)); left: var(--cyc, 100%); width: var(--line-2); margin-left: calc(-1 * var(--line)); background: var(--c-ink); }
    .gauge__txt { font: 400 var(--fs-mono-sm)/1.2 var(--f-mono); color: var(--c-steel); white-space: nowrap; }
    .gauge__txt b { color: var(--c-ink); font-weight: 500; }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
    .col-act { width: var(--col-act); text-align: right; white-space: nowrap; }
    tr.has-ack td { border-bottom: 0; }
    .ackrow td { padding-top: 0; }
    .ackrow td.ackrow__pad { padding: 0; }
    @media (max-width: 700px) {
      .col-days { width: 100%; }
      tr.has-ack { border-bottom: 0; padding-bottom: 0; }
      td.ackrow__pad { display: none; }
      td.col-act { width: 100%; text-align: left; padding-top: var(--s-2); }
    }
    @media (forced-colors: active) {
      .gauge__fill { forced-color-adjust: none; background: GrayText; }
      .gauge__over, .gauge__tick { forced-color-adjust: none; background: CanvasText; }
    }
  `,
})
export class ReviewPanel {
  readonly panel = input.required<PanelPage<DashboardReviewItem> | undefined>();
  readonly mine = input(false);
  readonly busy = input(false);

  /** The person's review threshold in days (0: off). */
  readonly threshold = input(0);

  /** "Review cycle by class: A 90 days · B 180 · C and D 365". */
  readonly cycles = input('');

  /** Editors acknowledge overdue reviews from their rows; everyone sees an acknowledged one's note. */
  readonly canEdit = input(false);

  readonly acknowledge = output<AcknowledgeTarget>();
  readonly thresholdChange = output<number>();
  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  /** "Saved" for a moment after a change, then "Saved for you" again. */
  protected readonly fresh = signal(false);
  private freshTimer: ReturnType<typeof setTimeout> | undefined;

  protected readonly noun = RECORDS;
  protected readonly recordLink = recordLink;
  protected readonly rows = computed(() => (this.panel()?.items ?? []).map((item) => ({ item, view: reviewView(item) })));
  protected readonly choices = computed(() => [...new Set([...THRESHOLDS, this.threshold()])].sort((a, b) => a - b));

  protected target(item: DashboardReviewItem): AcknowledgeTarget {
    return {
      recordId: item.record.id,
      recordName: item.record.name,
      systemName: item.record.systemName,
      component: item.record.kind === 'component',
      subject: 'review',
      fieldKey: null,
      itemId: null,
      dueOn: item.nextReviewDue,
      reminderId: item.reminder?.id ?? null,
    };
  }

  protected choose(event: Event): void {
    this.thresholdChange.emit(Number((event.target as HTMLSelectElement).value));
    this.fresh.set(true);
    clearTimeout(this.freshTimer);
    this.freshTimer = setTimeout(() => this.fresh.set(false), 2400);
  }
}
