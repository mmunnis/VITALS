import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { ReminderSettings } from '../api/types';
import { CLOCK } from '../shared/dates';

const dayFormat = new Intl.DateTimeFormat('en-US', { weekday: 'short', month: 'short', day: 'numeric' });
const timeFormat = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });

/** A moment as the status plate says it, in the reader's time: "Today, Sat Oct 3 at 07:00", "Tomorrow, Sun Oct 4 at 07:00". */
export function statusMoment(moment: string, now: Date): string {
  const at = new Date(moment);
  const day = (d: Date) => Math.floor((d.getTime() - d.getTimezoneOffset() * 60_000) / 86_400_000);
  const away = day(at) - day(now);
  const word = away === 0 ? 'Today, ' : away === 1 ? 'Tomorrow, ' : away === -1 ? 'Yesterday, ' : '';
  return `${word}${dayFormat.format(at).replace(',', '')} at ${timeFormat.format(at)}`;
}

/**
 * How reminders stand (the approved sample's status plate): on or off, the last run (where, what it did), the next, the
 * digests waiting to be tried again, and the last 30 days.
 */
@Component({
  selector: 'app-reminder-status',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="splate" aria-labelledby="sp-title">
      <div class="splate__head">
        <div class="splate__k" [class.is-on]="settings().enabled" aria-hidden="true">
          <span class="splate__big">{{ settings().enabled ? 'On' : 'Off' }}</span><span class="splate__small">{{ settings().enabled ? 'Sending' : 'Not sending' }}</span>
        </div>
        <div class="splate__txt">
          <h2 id="sp-title">{{ settings().enabled ? 'Reminders are on' : 'Reminders are off' }}</h2>
          <p>{{ settings().enabled ? 'Every day at ' + settings().runAt + ', from one server.' : 'No emails are sent. The dashboard and each record still show what’s due.' }}</p>
        </div>
      </div>
      <dl>
        <div>
          <dt class="label">Last run</dt>
          <dd>
            @if (settings().status.lastRun; as run) {
              {{ moment(run.startedAt) }}<small>{{ lastRun() }}</small>
            } @else {
              None yet
            }
          </dd>
        </div>
        <div>
          <dt class="label">Next run</dt>
          <dd>{{ next() }}</dd>
        </div>
        @if (settings().status.waiting > 0) {
          <div>
            <dt class="label">Waiting</dt>
            <dd>
              <span class="stag stag--outline-crit"><span>{{ settings().status.waiting }} not delivered</span></span>
              <small>{{ settings().status.firstWaiting }}{{ settings().status.waiting > 1 ? ' and others' : '' }}, tried {{ tries() }}. <a routerLink="/settings/reminders/log" [queryParams]="{ state: 'notDelivered' }">See it in the log</a></small>
            </dd>
          </div>
        }
        @if (settings().status.lastRun) {
          <div>
            <dt class="label">Last 30 days</dt>
            <dd>{{ thirty() }}</dd>
          </div>
        }
      </dl>
      <div class="splate__foot"><a routerLink="/settings/reminders/log">Open the reminders log</a></div>
    </section>
  `,
  styles: `
    .splate { background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); overflow: hidden; }
    .splate__head { display: grid; grid-template-columns: auto minmax(0, 1fr); border-bottom: var(--line-2) solid var(--c-plate-edge); }
    .splate__k { display: flex; flex-direction: column; align-items: center; justify-content: center; gap: var(--s-1); min-width: var(--plate-block); padding: var(--s-3) var(--s-4); background: var(--c-block); color: var(--c-on-block); border-right: var(--line-2) solid var(--c-plate-edge); }
    .splate__big { font: 700 var(--fs-notice)/0.85 var(--f-label); }
    .splate__small { font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-on-block-dim); }
    .splate__k.is-on { background: var(--c-go); color: var(--c-on-go); }
    .splate__k.is-on .splate__small { color: var(--c-on-go); }
    .splate__txt { padding: var(--s-3) var(--s-4); display: flex; flex-direction: column; justify-content: center; gap: var(--s-1); font-size: var(--fs-sm); color: var(--c-steel); }
    .splate__txt h2 { font: 600 var(--fs-base)/1.35 var(--f-body); color: var(--c-ink); }
    dl { display: grid; margin: 0; }
    dl > div { display: grid; grid-template-columns: var(--splate-k) minmax(0, 1fr); gap: var(--s-3); padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    dl > div:last-child { border-bottom: 0; }
    dd { margin: 0; min-width: 0; }
    dd small { display: block; color: var(--c-steel); font-size: var(--fs-xs); }
    .splate__foot { padding: var(--s-2) var(--s-4); border-top: var(--line-2) solid var(--c-plate-edge); background: var(--c-panel); font-size: var(--fs-sm); }
    @media (max-width: 520px) {
      .splate__head { grid-template-columns: minmax(0, 1fr); }
      .splate__k { flex-direction: row; justify-content: flex-start; border-right: 0; border-bottom: var(--line-2) solid var(--c-plate-edge); padding: var(--s-2) var(--s-4); gap: var(--s-3); }
    }
  `,
})
export class ReminderStatus {
  private readonly now = inject(CLOCK);

  readonly settings = input.required<ReminderSettings>();

  protected moment(at: string): string {
    return statusMoment(at, this.now());
  }

  protected readonly lastRun = computed(() => {
    const run = this.settings().status.lastRun!;
    const parts = [
      `On ${run.server}`,
      run.state === 'running' ? 'still running' : run.digests === 0 ? 'nothing new was due' : `${run.digests === 1 ? '1 digest' : `${run.digests} digests`}`,
      ...(run.retried > 0 ? [`${run.retried === 1 ? '1 delivery' : `${run.retried} deliveries`} retried`] : []),
      ...(run.failed > 0 ? [`${run.failed} not delivered`] : []),
    ];
    return run.problem ? `${parts.join(' · ')}. ${run.problem}` : parts.join(' · ');
  });

  protected readonly next = computed(() => {
    const status = this.settings().status;
    return status.nextRunAt ? statusMoment(status.nextRunAt, this.now()) : 'When you turn them on and save';
  });

  protected readonly tries = computed(() => {
    const n = this.settings().status.firstWaitingAttempts;
    return n === 0 ? 'not yet' : n === 1 ? 'once' : n === 2 ? 'twice' : `${n} times`;
  });

  protected readonly thirty = computed(() => {
    const s = this.settings().status;
    return `${s.digestsLast30Days === 1 ? '1 digest' : `${s.digestsLast30Days} digests`} to ${s.peopleLast30Days === 1 ? '1 person' : `${s.peopleLast30Days} people`} · ${s.acknowledgedLast30Days} acknowledged`;
  });
}
