import type { ReminderLogEntry, ReminderLogItem, ReminderRun } from '../api/types';
import { formatShortDay } from '../shared/dates';
import { clockTime, kindLabel, ordinal, sentenceList, windowLabel } from '../reminders/reminder-view';
import { statusMoment } from './reminder-status';

/** The log's states, as its State filter offers them and the API takes them. */
export const LOG_STATES = [
  { value: '', label: 'Any state' },
  { value: 'delivered', label: 'Delivered' },
  { value: 'notDelivered', label: 'Not delivered' },
  { value: 'acknowledged', label: 'Acknowledged' },
  { value: 'closed', label: 'Closed' },
] as const;

export type LogState = (typeof LOG_STATES)[number]['value'];

/** How far back the log goes, as its Date filter offers it. */
export const LOG_DAYS = [
  { value: 7, label: 'Last 7 days' },
  { value: 30, label: 'Last 30 days' },
  { value: 90, label: 'Last 90 days' },
  { value: 365, label: 'Last year' },
] as const;

/** A reminder in a log line: its record (a component after its system), what it is, and where to open it. */
export interface LogItem {
  readonly record: string;
  readonly link: readonly string[];
  readonly what: string;
  readonly mono: boolean;
}

/** A line of the log as the page shows it. */
export interface LogRow {
  readonly key: string;
  readonly time: string;
  readonly event: string;
  readonly tone: '' | 'fail' | 'ack' | 'closed';
  readonly title: string;
  readonly link: readonly string[] | null;
  readonly items: readonly LogItem[];
  readonly sub: string | null;
  readonly mono: boolean;
  readonly note: string | null;
  readonly error: string | null;
  readonly text: string | null;
  readonly email: string | null;
  readonly person: string | null;
  readonly tag: { readonly label: string; readonly tone: 'go' | 'crit' | 'ack' | 'quiet' };
  readonly small: string | null;
}

/** A day of the log: its heading, what its run did, and its lines. */
export interface LogDay {
  readonly day: string;
  readonly heading: string;
  readonly run: string | null;
  readonly rows: readonly LogRow[];
}

const headingFormat = new Intl.DateTimeFormat('en-US', { weekday: 'long', month: 'long', day: 'numeric' });

/** The reader's own day of a moment: "2026-10-03". */
export function localDay(moment: string): string {
  const at = new Date(moment);
  return `${at.getFullYear()}-${String(at.getMonth() + 1).padStart(2, '0')}-${String(at.getDate()).padStart(2, '0')}`;
}

function count(n: number, one: string, many: string): string {
  return `${n} ${n === 1 ? one : many}`;
}

/** What a day's run did: "Run at 07:00 on vitals-app-02 · 3 digests · 1 not delivered". */
export function runWords(run: ReminderRun): string {
  const parts = [`Run at ${clockTime(run.startedAt)} on ${run.server}`];
  if (run.state === 'running') {
    parts.push('still running');
  } else if (run.state === 'failed') {
    parts.push(`stopped: ${run.problem ?? 'see the server’s log'}`);
  } else {
    if (run.problem) {
      parts.push('couldn’t reach the relay', `${count(run.failed, 'digest', 'digests')} waiting`);
    } else {
      parts.push(run.digests === 0 ? 'nothing new was due' : count(run.digests, 'digest', 'digests'));
      if (run.retried > 0) {
        parts.push(count(run.retried, 'retry', 'retries'));
      }

      if (run.failed > 0) {
        parts.push(`${run.failed} not delivered`);
      }
    }
  }

  return parts.join(' · ');
}

function recordOf(item: ReminderLogItem): Pick<LogItem, 'record' | 'link'> {
  return item.recordKind === 'component'
    ? { record: `${item.systemName} › ${item.recordName}`, link: ['/components', item.recordId] }
    : { record: item.recordName, link: ['/systems', item.recordId] };
}

/** What a reminder in a digest was: "svc_harbor_sftp · Secret · 30 days", "Review overdue (3rd reminder)". */
function whatOf(item: ReminderLogItem, digest: boolean): string {
  if (item.subject === 'review') {
    return digest && item.ordinal && item.ordinal > 1 ? `Review overdue (${ordinal(item.ordinal)} reminder)` : 'Review overdue';
  }

  const parts = [item.name, kindLabel(item)];
  if (digest && item.window !== null) {
    parts.push(windowLabel(item.window));
  }

  return parts.join(' · ');
}

/** A digest about several records, by their systems: "Harbor HR and Permit Portal", "Harbor HR, Permit Portal and 2 more". */
function titleOf(systems: readonly string[]): string {
  return systems.length <= 3 ? sentenceList(systems) : `${systems[0]}, ${systems[1]} and ${systems.length - 2} more`;
}

const CLOSED: Record<string, string> = {
  renewed: 'Renewed',
  removed: 'Removed from the record',
  reviewed: 'Reviewed',
  rescheduled: 'Review date moved',
  archived: 'The record was archived',
};

function closedText(entry: ReminderLogEntry, item: ReminderLogItem | undefined): string {
  const reason = entry.reason ?? 'removed';
  if (reason === 'renewed' && entry.changedTo && item) {
    return `Renewed: its expiry date changed from ${formatShortDay(item.dueOn)}, ${item.dueOn.slice(0, 4)} to ${formatShortDay(entry.changedTo)}, ${entry.changedTo.slice(0, 4)}.`;
  }

  if (reason === 'rescheduled' && entry.changedTo) {
    return `Review date moved to ${formatShortDay(entry.changedTo)}, ${entry.changedTo.slice(0, 4)}.`;
  }

  return `${CLOSED[reason] ?? 'Closed'}.`;
}

/** Each digest, acknowledgement and closing as a line, with what its State column says. */
export function logRow(entry: ReminderLogEntry, index: number, nextRunAt: string | null, now: Date): LogRow {
  const items = entry.items.map((item) => ({ ...recordOf(item), what: whatOf(item, entry.kind === 'digest'), mono: false }));
  const first = entry.items[0];
  const records = [...new Set(items.map((i) => i.record))];
  const one = items.length === 1;
  const base = {
    key: `${entry.at}-${index}`,
    time: clockTime(entry.at),
    title: records.length <= 1 ? (records[0] ?? 'A reminder since removed') : titleOf([...new Set(entry.items.map((i) => i.systemName))]),
    link: records.length === 1 ? (items[0]?.link ?? null) : null,
    items: one ? [] : items,
    sub: one ? items[0]!.what : null,
    mono: false,
    note: null,
    error: null,
    text: null,
    email: null,
    person: null,
    small: null,
  };

  if (entry.kind === 'acknowledged') {
    const until = entry.quietUntil;
    const small = !first || !until ? 'Quiet until it changes' : first.subject === 'review' ? `Quiet until ${formatShortDay(until)}` : until >= first.dueOn ? `Quiet until it expires on ${formatShortDay(first.dueOn)}` : `Quiet until ${formatShortDay(until)}`;
    return {
      ...base,
      event: 'Acknowledged',
      tone: 'ack',
      sub: first ? (first.subject === 'review' ? 'Review overdue' : first.name) : null,
      mono: first?.kind === 'certificate' || first?.kind === 'secret',
      items: [],
      note: entry.note,
      person: entry.by ?? 'Someone',
      tag: { label: 'Quiet', tone: 'ack' },
      small,
    };
  }

  if (entry.kind === 'closed') {
    return {
      ...base,
      event: 'Closed',
      tone: 'closed',
      items: [],
      sub: first ? whatOf(first, false) : null,
      text: closedText(entry, first),
      person: entry.by ?? 'VITALS',
      tag: { label: 'Closed', tone: 'quiet' },
    };
  }

  const state = entry.deliveryState;
  const next = nextRunAt ? `Next try ${statusMoment(nextRunAt, now).replace(/^(Today|Tomorrow|Yesterday), /, '')}.` : 'Tried again when reminders are on.';
  const tries = entry.attempts > 1 ? ` Tried ${entry.attempts} times.` : '';
  const digest = { ...base, email: entry.email };
  switch (state) {
    case 'delivered':
      return { ...digest, event: 'Digest sent', tone: '', tag: { label: 'Delivered', tone: 'go' }, small: entry.attempts > 1 ? `On the ${ordinal(entry.attempts)} try.` : null };
    case 'gaveUp':
      return { ...digest, event: 'Not delivered', tone: 'fail', error: `${entry.problem ?? 'The relay didn’t take it.'}${tries}`, tag: { label: 'Gave up', tone: 'crit' }, small: 'Not tried again.' };
    case 'unconfirmed':
      return { ...digest, event: 'Digest sent', tone: '', text: entry.problem, tag: { label: 'Unconfirmed', tone: 'quiet' } };
    case 'withdrawn':
      return { ...digest, event: 'Not sent', tone: '', text: entry.problem, tag: { label: 'Withdrawn', tone: 'quiet' } };
    case 'sending':
      return { ...digest, event: 'Digest', tone: '', tag: { label: 'Sending', tone: 'quiet' } };
    default: {
      if (state === 'pending' && !entry.problem) {
        return { ...digest, event: 'Digest', tone: '', tag: { label: 'Waiting', tone: 'quiet' }, small: 'Goes at the next run.' };
      }

      const fix = entry.email && entry.problem?.includes(entry.email) && first ? ` If the address is wrong, fix ${first.recordName}’s contacts.` : '';
      return { ...digest, event: 'Not delivered', tone: 'fail', error: `${entry.problem ?? 'The relay didn’t take it.'}${tries}`, tag: { label: 'Will retry', tone: 'crit' }, small: `${next}${fix}` };
    }
  }
}

/** The page's lines by the reader's day, newest first, each day with what its run did. */
export function logDays(entries: readonly ReminderLogEntry[], runs: readonly ReminderRun[], nextRunAt: string | null, now: Date): LogDay[] {
  const days: { day: string; rows: LogRow[] }[] = [];
  entries.forEach((entry, i) => {
    const day = localDay(entry.at);
    const row = logRow(entry, i, nextRunAt, now);
    const last = days.at(-1);
    if (last?.day === day) {
      last.rows.push(row);
    } else {
      days.push({ day, rows: [row] });
    }
  });

  return days.map(({ day, rows }) => {
    const run = runs.find((r) => localDay(r.startedAt) === day);
    return { day, heading: headingFormat.format(new Date(`${day}T12:00:00`)), run: run ? runWords(run) : null, rows };
  });
}
