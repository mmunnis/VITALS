import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardExpiringItem } from '../api/types';
import type { AcknowledgeTarget } from '../reminders/acknowledge-dialog';
import { AcknowledgedNote } from '../reminders/acknowledged-note';
import { Icon } from '../shared/icon';
import { ITEMS, expiringView, systemLink } from './dashboard-view';
import { PanelEmpty } from './panel-empty';
import { PanelFoot } from './panel-foot';

/** A page of the Expiring soon panel, as GET dashboard sends it. */
export interface PanelPage<T> {
  readonly items: readonly T[];
  readonly total: number;
  readonly page: number;
  readonly pageSize: number;
}

/**
 * Expiring soon (sub-project 5 spec 3 "5a"; the sample's first panel): certificates, secrets and watched dates that
 * expire within 90 days or have expired, soonest first, each with its days tag, what and where it is (its system, and
 * its component), its date and who to contact. Editors acknowledge an item from its row (sub-project 5b), and an
 * acknowledged item shows who acknowledged it, when, and their note, under its row.
 */
@Component({
  selector: 'app-expiring-panel',
  imports: [AcknowledgedNote, Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-expiring" [attr.aria-busy]="busy()">
      <div class="panel__head">
        <h2 class="panel__title" id="q-expiring">Expiring soon</h2>
        @if (panel(); as p) {
          <span class="count">{{ p.total }}</span>
        }
        <span class="panel__meta">{{ mine() ? 'Yours: certificates, secrets and watched dates, next 90 days' : 'Certificates, secrets and watched dates, next 90 days' }}</span>
        <div class="panel__end sevkey" role="group" aria-label="Severity key">
          <span><i class="sw sw--crit"></i>Critical ≤ 7 days or expired</span>
          <span><i class="sw sw--warn"></i>Warning ≤ 30</span>
          <span><i class="sw"></i>Upcoming ≤ 90</span>
        </div>
      </div>
      @if (panel(); as p) {
        @if (p.total === 0) {
          <app-panel-empty
            slot="90"
            [title]="mine() ? 'Nothing of yours expires in the next 90 days.' : 'Nothing expires in the next 90 days.'"
            text="Certificates, secrets and watched dates such as contract renewals appear here 90 days ahead, and stay until they’re renewed."
          />
        } @else {
          <table class="tbl tbl--stack">
            <thead>
              <tr>
                <th scope="col" class="col-days">Days left</th><th scope="col">What and where</th><th scope="col">Date</th><th scope="col">Contact</th>
                @if (canEdit()) {
                  <th scope="col" class="col-act"><span class="sr-only">Acknowledge</span></th>
                }
              </tr>
            </thead>
            <tbody>
              @for (row of rows(); track $index) {
                <tr [class.has-ack]="row.item.reminder?.acknowledgement">
                  <td class="col-days">
                    <span class="dtag" [class.dtag--crit]="row.view.tag.tone === 'crit'" [class.dtag--warn]="row.view.tag.tone === 'warn'">
                      <span class="dtag__k">{{ row.view.tag.key }}</span><span class="dtag__v">{{ row.view.tag.days }}<small>d</small></span>
                    </span>
                    <span class="sr-only">, {{ row.view.tag.spoken }}</span>
                  </td>
                  <td data-label="What">
                    <div>
                      <span class="kind q-kind"><app-icon [name]="row.view.icon" size="xs" />{{ row.view.kind }}</span>
                      <span class="q-name" [class.q-name--plain]="row.view.plain">{{ row.item.name }}</span>
                      <span class="q-where">
                        <a [routerLink]="systemLink(row.item.record)">{{ row.item.record.systemName }}</a>
                        @if (row.item.record.kind === 'component') {
                          › {{ row.item.record.name }}
                        }
                      </span>
                    </div>
                  </td>
                  <td [attr.data-label]="row.view.dateLabel">
                    <div>
                      <span class="date">{{ row.view.date }}</span>
                      @if (row.view.ago) {
                        <span class="cell-sub">{{ row.view.ago }}</span>
                      }
                    </div>
                  </td>
                  <td data-label="Contact">
                    <div>
                      @if (row.item.owner || row.item.contact) {
                        {{ row.item.owner ?? row.item.contact }}
                        @if (row.item.owner && row.item.contact) {
                          <span class="cell-sub">{{ row.item.contact }}</span>
                        }
                      } @else {
                        <span class="noowner">No contact</span>
                      }
                    </div>
                  </td>
                  @if (canEdit()) {
                    <td class="col-act">
                      @if (!row.item.reminder?.acknowledgement) {
                        <button class="btn btn--sm" type="button" (click)="acknowledge.emit(target(row.item))">
                          <app-icon name="ack" size="xs" />Acknowledge<span class="sr-only"> {{ row.item.name }}</span>
                        </button>
                      }
                    </td>
                  }
                </tr>
                @if (row.item.reminder?.acknowledgement; as acknowledgement) {
                  <tr class="ackrow">
                    <td class="ackrow__pad"></td>
                    <td [attr.colspan]="canEdit() ? 4 : 3"><app-acknowledged-note [acknowledgement]="acknowledgement" [reminder]="{ subject: 'expiry', dueOn: row.item.expiresOn }" /></td>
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
    .panel__end { margin-left: auto; display: flex; gap: var(--s-3); align-items: center; flex-wrap: wrap; }
    .sevkey { font-size: var(--fs-xs); color: var(--c-steel); }
    .sevkey span { display: inline-flex; align-items: center; gap: var(--s-1); }
    .sw { width: var(--s-3); height: var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); }
    .sw--crit { background: var(--c-red); border-color: var(--c-red); }
    .sw--warn { background: var(--c-amber); border-color: var(--c-amber-line); }
    .col-days { width: calc(var(--dtag-w) + var(--s-6)); }
    .q-kind { display: flex; margin-bottom: var(--s-0); }
    .q-name { display: block; font-family: var(--f-mono); font-size: var(--fs-mono); font-weight: 500; overflow-wrap: anywhere; }
    .q-name--plain { font-family: var(--f-body); font-size: var(--fs-md); font-weight: 600; }
    .q-where { display: block; font-size: var(--fs-sm); color: var(--c-steel); margin-top: var(--s-0); }
    .q-where a { color: var(--c-steel); }
    .q-where a:hover { color: var(--c-link); }
    .noowner { color: var(--c-steel); font-style: italic; }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
    .col-act { width: var(--col-act); text-align: right; white-space: nowrap; }
    tr.has-ack td { border-bottom: 0; }
    .ackrow td { padding-top: 0; }
    .ackrow td.ackrow__pad { padding: 0; }
    @media (max-width: 700px) {
      .col-days { width: 100%; }
      tr.has-ack { border-bottom: 0; padding-bottom: 0; }
      tr.ackrow { padding-top: var(--s-2); }
      td.ackrow__pad { display: none; }
      td.col-act { width: 100%; text-align: left; padding-top: var(--s-2); }
    }
    @media (forced-colors: active) { .sw, .sw--crit, .sw--warn { forced-color-adjust: none; } }
  `,
})
export class ExpiringPanel {
  /** The panel's page, or undefined until the first answer. */
  readonly panel = input.required<PanelPage<DashboardExpiringItem> | undefined>();
  readonly mine = input(false);

  /** A newer page is on its way. */
  readonly busy = input(false);

  /** Editors acknowledge items from their rows; everyone sees an acknowledged item's note. */
  readonly canEdit = input(false);

  readonly acknowledge = output<AcknowledgeTarget>();
  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly noun = ITEMS;
  protected readonly systemLink = systemLink;
  protected readonly rows = computed(() => (this.panel()?.items ?? []).map((item) => ({ item, view: expiringView(item) })));

  protected target(item: DashboardExpiringItem): AcknowledgeTarget {
    return {
      recordId: item.record.id,
      recordName: item.record.name,
      systemName: item.record.systemName,
      component: item.record.kind === 'component',
      subject: 'expiry',
      fieldKey: item.fieldKey,
      itemId: item.itemId,
      dueOn: item.expiresOn,
      reminderId: item.reminder?.id ?? null,
    };
  }
}
