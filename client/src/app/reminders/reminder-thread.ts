import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { Reminder, ReminderPerson } from '../api/types';
import { formatDay, formatShortDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { dayCount, historyOf, kindIcon, kindLabel, ladderOf, quietUntil } from './reminder-view';
import { ReminderLadder } from './reminder-ladder';

/**
 * One reminder on a record (the approved sample's Reminders section): what it is about and where it stands (open in its
 * window, acknowledged and quiet until when, or closed and why), its ladder while it is open, and its history: what went
 * to whom (an address that didn't get it in red, with why), who acknowledged it and their note, and when the next goes.
 */
@Component({
  selector: 'app-reminder-thread',
  imports: [Icon, ReminderLadder],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="rthread" [class.is-closed]="reminder().state === 'closed'" [attr.aria-labelledby]="titleId()">
      <div class="rthread__head">
        <span class="cs__icon" aria-hidden="true"><app-icon [name]="icon()" size="md" /></span>
        <div class="rthread__title">
          <span class="kind">{{ kind() }}</span>
          <span [id]="titleId()" [class.cs-name]="mono()">{{ title() }}</span>
          <span class="stag" [class.stag--warn]="reminder().state === 'open'" [class.stag--ack]="reminder().state === 'acknowledged'" [class.stag--go]="reminder().state === 'closed'">
            <span>{{ stateLabel() }}</span><span>{{ stateDetail() }}</span>
          </span>
        </div>
        @if (canAcknowledge()) {
          <div class="rthread__act">
            <button class="btn btn--sm" type="button" (click)="acknowledge.emit(reminder())"><app-icon name="ack" size="xs" />Acknowledge<span class="sr-only"> {{ reminder().name }}</span></button>
          </div>
        }
        <p class="rthread__sub">{{ sub() }}</p>
      </div>
      @if (ladder(); as ladder) {
        <div class="rthread__ladder"><app-reminder-ladder [ladder]="ladder" [small]="true" /></div>
      }
      @if (rows().length > 0) {
        <ol class="rlog" [attr.aria-label]="'Reminders for ' + reminder().name">
          @for (row of rows(); track $index) {
            <li [class.is-next]="row.tone === 'next'">
              <span class="rlog__when">{{ row.when }}</span>
              <span class="ev" [class]="row.tone ? 'ev ev--' + row.tone : 'ev'">{{ row.event }}</span>
              <div class="rlog__body">
                @if (row.to.length > 0) {
                  <span class="rlog__to">
                    @for (chip of row.to; track chip.email) {
                      <span class="addr-chip" [class.is-fail]="chip.failed">{{ chip.email }}@if (chip.failed) {<span class="sr-only"> (not delivered)</span>}</span>
                    }
                  </span>
                }
                @if (row.who) {
                  <b>{{ row.who }}</b>
                }
                {{ row.text }}
                @if (row.note) {
                  <p class="rlog__note">{{ row.note }}</p>
                }
                @for (error of row.errors; track $index) {
                  <p class="rlog__err">{{ error }}</p>
                }
              </div>
            </li>
          }
        </ol>
      }
    </article>
  `,
  styles: `
    .rthread { border-bottom: var(--line) solid var(--c-hairline); }
    .rthread:last-child { border-bottom: 0; }
    .rthread.is-closed { background: var(--c-panel); }
    .rthread.is-closed .rthread__title > :not(.stag) { color: var(--c-steel); }
    .rthread__head { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-1) var(--s-3); align-items: center; padding: var(--s-4) var(--s-5) var(--s-2); }
    .rthread__title { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; min-width: 0; }
    .rthread__sub { grid-column: 2; font-size: var(--fs-sm); color: var(--c-steel); }
    .rthread__act { grid-row: 1 / span 2; grid-column: 3; display: flex; gap: var(--s-2); }
    .rthread__ladder { padding: 0 var(--s-5) var(--s-3); max-width: var(--ladder-max); }
    .cs-name { font: 500 var(--fs-mono)/1.4 var(--f-mono); overflow-wrap: anywhere; }
    .stag--ack { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--ack > span:first-child::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .rlog { margin: 0 var(--s-5) var(--s-4); padding: 0; list-style: none; border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-raised); }
    .rlog > li { display: grid; grid-template-columns: var(--rlog-when) var(--rlog-what) minmax(0, 1fr); gap: var(--s-1) var(--s-3); align-items: baseline; padding: var(--s-2) var(--s-3); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    .rlog > li:last-child { border-bottom: 0; }
    .rlog > li.is-next { background: var(--c-panel); }
    .rlog__when { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-steel); white-space: nowrap; }
    .rlog__body { min-width: 0; }
    .rlog__to { display: flex; flex-wrap: wrap; gap: var(--s-1); }
    .addr-chip { padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font: 400 var(--fs-mono-sm)/1.6 var(--f-mono); overflow-wrap: anywhere; }
    .addr-chip.is-fail { border-color: var(--c-red); background: var(--c-red-soft); }
    .rlog__err { color: var(--c-red); font-weight: 600; margin-top: var(--s-1); }
    .rlog__note { margin-top: var(--s-1); max-width: var(--prose-w); white-space: pre-line; }
    .rlog__note::before { content: '“'; color: var(--c-steel); }
    .rlog__note::after { content: '”'; color: var(--c-steel); }
    .ev { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; white-space: nowrap; }
    .ev::before { content: ''; flex: none; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-ink); background: var(--c-ink); }
    .ev--retry::before { background: transparent; border-style: dashed; }
    .ev--ack::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    .ev--closed { color: var(--c-go); }
    .ev--closed::before { background: var(--c-go); border-color: var(--c-go); }
    .ev--next { color: var(--c-steel); }
    .ev--next::before { background: transparent; border-style: dashed; border-color: var(--c-steel); }
    @media (max-width: 700px) {
      .rthread__head { grid-template-columns: auto minmax(0, 1fr); padding: var(--s-4) var(--s-4) var(--s-2); }
      .rthread__act { grid-row: auto; grid-column: 1 / -1; }
      .rthread__sub { grid-column: 1 / -1; }
      .rthread__ladder { padding: 0 var(--s-4) var(--s-3); }
      .rlog { margin: 0 var(--s-4) var(--s-4); }
      .rlog > li { grid-template-columns: minmax(0, 1fr) auto; }
      .rlog__body { grid-column: 1 / -1; }
    }
    @media (forced-colors: active) { .ev::before { forced-color-adjust: none; } }
  `,
})
export class ReminderThread {
  readonly reminder = input.required<Reminder>();
  readonly windows = input.required<readonly number[]>();
  readonly today = input.required<string>();
  readonly recipients = input.required<readonly ReminderPerson[]>();
  readonly runAt = input.required<string>();
  readonly enabled = input(true);
  readonly canAcknowledge = input(false);

  readonly acknowledge = output<Reminder>();

  protected readonly titleId = computed(() => `rt-${this.reminder().id ?? `${this.reminder().fieldKey}-${this.reminder().itemId ?? 'review'}`}`);
  protected readonly icon = computed(() => kindIcon(this.reminder()));
  protected readonly kind = computed(() => kindLabel(this.reminder()));
  protected readonly mono = computed(() => this.reminder().kind === 'certificate' || this.reminder().kind === 'secret');
  protected readonly title = computed(() => (this.reminder().subject === 'review' ? 'Review overdue' : this.reminder().name));

  protected readonly stateLabel = computed(() => ({ open: 'Open', acknowledged: 'Acknowledged', closed: 'Closed' })[this.reminder().state]);
  protected readonly stateDetail = computed(() => {
    const r = this.reminder();
    if (r.state === 'closed') {
      const reason = r.closed?.reason ?? 'removed';
      const when = r.closed ? formatShortDay(r.closed.at.slice(0, 10)) : '';
      return `${reason === 'rescheduled' ? 'review date moved' : reason} ${when}`.trim();
    }

    if (r.state === 'acknowledged') {
      const last = r.events.filter((e) => e.kind === 'acknowledged').at(-1);
      return last ? quietUntil(last, r).replace('Quiet until', 'quiet until') : 'quiet';
    }

    if (r.subject === 'review') {
      return `${dayCount(r.days)} overdue`;
    }

    return r.window === null ? 'not in a window yet' : r.window === 0 ? (r.days < 0 ? 'expired' : 'on the day') : `${r.window}-day window`;
  });

  protected readonly sub = computed(() => {
    const r = this.reminder();
    if (r.subject === 'review') {
      return `It was due for review on ${formatDay(r.dueOn)}${r.state === 'closed' ? '.' : `, ${dayCount(r.days)} ago.`}`;
    }

    if (r.state === 'closed' && r.closed?.reason === 'renewed' && r.closed.changedTo) {
      return `It was due to expire ${formatDay(r.dueOn)}. It now expires ${formatDay(r.closed.changedTo)}.`;
    }

    return r.days < 0 ? `Expired ${formatDay(r.dueOn)}, ${dayCount(-r.days)} ago` : r.days === 0 ? `Expires today, ${formatDay(r.dueOn)}` : `Expires ${formatDay(r.dueOn)}, in ${dayCount(r.days)}`;
  });

  protected readonly ladder = computed(() => (this.reminder().state === 'closed' ? null : ladderOf(this.reminder(), this.windows(), this.today())));
  protected readonly rows = computed(() => historyOf(this.reminder(), this.recipients(), this.runAt(), this.enabled()));
}
