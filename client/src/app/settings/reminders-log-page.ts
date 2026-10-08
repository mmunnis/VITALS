import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { type ReminderLog, type ReminderSettings, apiBase } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { FILTER_DELAY_MS, debounced } from '../shared/debounced';
import { Icon } from '../shared/icon';
import { PAGE_SIZES, Pager } from '../shared/pager';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { LOG_DAYS, LOG_STATES, type LogState, logDays } from './reminder-log-view';
import { statusMoment } from './reminder-status';

function stateOf(value: string | null): LogState {
  return LOG_STATES.some((s) => s.value === value) ? (value as LogState) : '';
}

function daysOf(value: string | null): number {
  return LOG_DAYS.some((d) => String(d.value) === value) ? Number(value) : 7;
}

/**
 * The Reminders log (sub-project 5 spec 3 "5b"; the approved sample reminders-admin.html), for Administrators: every
 * digest sent (to whom, delivered or not, and when it is tried again), every acknowledgement with its note, and every
 * reminder that closed, newest first, by day with what that day's run did. Filtered by record, recipient or person,
 * state and how far back, as a register is; paged, its size remembered. When the last run couldn't reach the relay,
 * it says so first.
 */
@Component({
  selector: 'app-reminders-log-page',
  imports: [Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './reminders-log-page.html',
  styles: `
    .reg__filters--log { grid-template-columns: minmax(0, 1.4fr) minmax(0, 1.3fr) minmax(0, 1fr) minmax(0, 1fr); }
    .chips { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-2); align-items: center; padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); color: var(--c-steel); }
    .lchip { display: inline-flex; align-items: center; gap: var(--s-1); height: var(--control-h-sm); padding: 0 var(--s-1) 0 var(--s-2); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); font-size: var(--fs-sm); }
    .logtbl td { vertical-align: top; }
    .logtbl .col-when { width: var(--col-when); }
    .logtbl .col-ev { width: var(--col-ev); }
    .logtbl .col-state { width: var(--col-state); }
    .logtbl .grp th { font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink); background: var(--c-panel); padding-top: var(--s-2); padding-bottom: var(--s-2); }
    .logtbl .grp th span { font: 400 var(--fs-xs)/1.2 var(--f-body); text-transform: none; letter-spacing: 0; color: var(--c-steel); margin-left: var(--s-2); }
    .lrec { display: block; font-weight: 600; }
    .lrec a { color: var(--c-ink); text-decoration: none; }
    .lrec a:hover { color: var(--c-link); text-decoration: underline; }
    .cell-sub.mono { font: 400 var(--fs-mono)/1.4 var(--f-mono); }
    .ltext { font-size: var(--fs-sm); color: var(--c-steel); margin-top: var(--s-1); }
    .lerr { color: var(--c-red); margin-top: var(--s-1); }
    .lnote { margin-top: var(--s-1); max-width: var(--prose-w); white-space: pre-line; }
    .lnote::before { content: '“'; }
    .lnote::after { content: '”'; }
    .dsum > summary { display: inline-flex; align-items: center; gap: var(--s-1); cursor: pointer; color: var(--c-link); font-size: var(--fs-sm); font-weight: 600; list-style: none; }
    .dsum > summary::-webkit-details-marker { display: none; }
    .dsum[open] > summary app-icon { transform: rotate(90deg); }
    .items { display: flex; flex-direction: column; gap: var(--s-1); margin: var(--s-1) 0 0; padding: 0; list-style: none; font-size: var(--fs-sm); }
    .state { display: inline-flex; flex-direction: column; align-items: flex-start; gap: var(--s-0); }
    .state small { font-size: var(--fs-xs); color: var(--c-steel); }
    .stag--ack { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--ack > span:first-child::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .addr-chip { padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font: 400 var(--fs-mono-sm)/1.6 var(--f-mono); overflow-wrap: anywhere; display: inline-block; }
    .addr-chip.is-fail { border-color: var(--c-red); background: var(--c-red-soft); }
    .ev { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; white-space: nowrap; }
    .ev::before { content: ''; flex: none; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-ink); background: var(--c-ink); }
    .ev--fail { color: var(--c-red); }
    .ev--fail::before { border-color: var(--c-red); background: var(--c-red); }
    .ev--ack::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    .ev--closed { color: var(--c-go); }
    .ev--closed::before { background: var(--c-go); border-color: var(--c-go); }
    .lfoot { display: flex; justify-content: space-between; align-items: center; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-2) var(--s-4); border-top: var(--line-2) solid var(--c-plate-edge); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
    @media (max-width: 1100px) { .reg__filters--log { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
    @media (max-width: 700px) {
      .reg__filters--log { grid-template-columns: minmax(0, 1fr); }
      .tbl--stack .grp { display: block; }
      .tbl--stack .grp th { display: block; padding: var(--s-2) var(--s-4); white-space: normal; }
      .logtbl .grp th span { display: block; margin: var(--s-0) 0 0; }
      .logtbl td.col-when, .logtbl td.col-ev, .logtbl td.col-state { width: 100%; }
    }
    @media (forced-colors: active) { .ev::before { forced-color-adjust: none; } }
  `,
})
export class RemindersLogPage {
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);
  private readonly params = inject(ActivatedRoute).snapshot.queryParamMap;

  protected readonly states = LOG_STATES;
  protected readonly dayChoices = LOG_DAYS;
  protected readonly sizes = PAGE_SIZES;

  protected readonly record = signal(this.params.get('record') ?? '');
  protected readonly person = signal(this.params.get('person') ?? '');
  protected readonly state = signal<LogState>(stateOf(this.params.get('state')));
  protected readonly days = signal(daysOf(this.params.get('days')));
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('reminders.log'));

  private readonly settledRecord = debounced(this.record, FILTER_DELAY_MS);
  private readonly settledPerson = debounced(this.person, FILTER_DELAY_MS);

  /** The page asked for: any change to what is asked starts again at page 1. */
  protected readonly page = linkedSignal({
    source: () => [this.settledRecord(), this.settledPerson(), this.state(), this.days(), this.pageSize()],
    computation: () => 1,
  });

  protected readonly settings = httpResource<ReminderSettings>(() => `${apiBase}/settings/reminders`);

  protected readonly log = httpResource<ReminderLog>(() => {
    const params: Record<string, string | number> = { days: this.days(), page: this.page(), pageSize: this.pageSize() };
    const record = this.settledRecord().trim();
    const person = this.settledPerson().trim();
    if (record) {
      params['record'] = record;
    }

    if (person) {
      params['person'] = person;
    }

    if (this.state()) {
      params['state'] = this.state();
    }

    return { url: `${apiBase}/reminders`, params };
  });

  /** The page on screen: the last one that arrived, so the lines stay while the next page loads. */
  protected readonly shown = linkedSignal<ReminderLog | undefined, ReminderLog | undefined>({
    source: () => (this.log.hasValue() ? this.log.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  protected readonly failure = computed(() => (this.log.error() ? loadFailure(this.log.error()) : null));

  protected readonly dayList = computed(() => {
    const log = this.shown();
    const settings = this.settings.hasValue() ? this.settings.value() : undefined;
    return log ? logDays(log.entries, log.runs, settings?.status.nextRunAt ?? null, this.now()) : [];
  });

  protected readonly daysLabel = computed(() => (LOG_DAYS.find((d) => d.value === this.days())?.label ?? '').toLowerCase());

  /** The strip's right end: when the run goes, in the server's zone. */
  protected readonly runLine = computed(() => {
    const settings = this.settings.hasValue() ? this.settings.value() : undefined;
    return !settings ? '' : settings.enabled ? `Daily run ${settings.runAt} ${settings.timeZone}` : 'Reminders are off';
  });

  /** The filters in use, as chips that each remove theirs. */
  protected readonly chips = computed(() => {
    const chips: { key: 'record' | 'person' | 'state'; label: string }[] = [];
    if (this.record().trim()) {
      chips.push({ key: 'record', label: `Record: ${this.record().trim()}` });
    }

    if (this.person().trim()) {
      chips.push({ key: 'person', label: `Recipient: ${this.person().trim()}` });
    }

    if (this.state()) {
      chips.push({ key: 'state', label: `State: ${LOG_STATES.find((s) => s.value === this.state())!.label}` });
    }

    return chips;
  });

  /** The last run couldn't send through the relay: its digests wait for the next. */
  protected readonly relayDown = computed(() => {
    const settings = this.settings.hasValue() ? this.settings.value() : undefined;
    const run = settings?.status.lastRun;
    if (!settings || !run?.problem || run.state !== 'finished' || settings.status.waiting === 0) {
      return null;
    }

    const day = new Date(run.startedAt).toDateString() === this.now().toDateString() ? 'Today’s' : 'The last';
    const moment = settings.status.nextRunAt ? statusMoment(settings.status.nextRunAt, this.now()) : null;
    const soon = moment?.match(/^(Today|Tomorrow), .* at (.*)$/);
    const next = !moment ? 'once reminders are on again' : `at the next run, ${soon ? `${soon[1]!.toLowerCase()} at ${soon[2]}` : moment}`;
    const waiting = settings.status.waiting;
    return {
      waiting,
      title: `${day} run couldn’t send through the mail relay`,
      text: `${run.problem}. ${waiting === 1 ? '1 digest wasn’t' : `${waiting} digests weren’t`} sent. ${waiting === 1 ? 'It’ll' : 'They’ll'} be tried again ${next}. Nothing is lost, and nobody gets a digest twice.`,
    };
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

  protected text(event: Event): string {
    return (event.target as HTMLInputElement | HTMLSelectElement).value;
  }

  protected setState(event: Event): void {
    this.state.set(stateOf(this.text(event)));
  }

  protected setDays(event: Event): void {
    this.days.set(daysOf(this.text(event)));
  }

  protected clear(key: 'record' | 'person' | 'state' | 'all', focus: HTMLInputElement): void {
    if (key === 'record' || key === 'all') {
      this.record.set('');
    }

    if (key === 'person' || key === 'all') {
      this.person.set('');
    }

    if (key === 'state' || key === 'all') {
      this.state.set('');
    }

    focus.focus();
  }

  protected setPageSize(event: Event): void {
    const size = Number(this.text(event));
    this.pageSize.set(size);
    this.preferences.setPageSize('reminders.log', size);
    this.toasts.show(`Showing up to ${size} entries. Saved as your preference.`);
  }
}
