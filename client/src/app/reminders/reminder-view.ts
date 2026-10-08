import type { Reminder, ReminderAcknowledgement, ReminderDelivery, ReminderEvent, ReminderPerson } from '../api/types';
import { daysBetween, formatShortDay } from '../shared/dates';
import type { IconName } from '../shared/icon';

/** A calendar day moved by some days ("2026-10-15", -7 → "2026-10-08"). */
export function addDays(day: string, days: number): string {
  const [y, m, d] = day.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10);
}

const dayFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric' });
const timeFormat = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });

/** When something happened, as the history and the log show it: "Sep 3 · 07:00", in the reader's own time. */
export function when(moment: string): string {
  const at = new Date(moment);
  return `${dayFormat.format(at)} · ${timeFormat.format(at)}`;
}

/** The time of a moment, in the reader's own time: "07:00". */
export function clockTime(moment: string): string {
  return timeFormat.format(new Date(moment));
}

/** "1st", "2nd", "3rd", "11th". */
export function ordinal(n: number): string {
  const tens = n % 100;
  const suffix = tens >= 11 && tens <= 13 ? 'th' : ({ 1: 'st', 2: 'nd', 3: 'rd' } as Record<number, string>)[n % 10] ?? 'th';
  return `${n}${suffix}`;
}

/** "1 day", "12 days". */
export function dayCount(days: number): string {
  return days === 1 ? '1 day' : `${days} days`;
}

/** A list as a sentence says it: "A", "A and B", "A, B and C". */
export function sentenceList(items: readonly string[]): string {
  return items.length <= 1 ? (items[0] ?? '') : `${items.slice(0, -1).join(', ')} and ${items.at(-1)}`;
}

type Subject = Pick<Reminder, 'subject' | 'kind'>;

/** What a reminder is about, as its kind line says it. */
export function kindLabel(reminder: Subject): string {
  if (reminder.subject === 'review') {
    return 'Review overdue';
  }

  return reminder.kind === 'certificate' ? 'Certificate' : reminder.kind === 'secret' ? 'Secret' : 'Watched date';
}

/** The short word the record plate's tag uses: "cert", "secret", "date", "review". */
export function shortKind(reminder: Subject): string {
  return reminder.subject === 'review' ? 'review' : reminder.kind === 'certificate' ? 'cert' : reminder.kind === 'secret' ? 'secret' : 'date';
}

export function kindIcon(reminder: Subject): IconName {
  return reminder.subject === 'review' ? 'clock' : reminder.kind === 'certificate' ? 'cert' : reminder.kind === 'secret' ? 'key' : 'cal';
}

/** A window as people say it: "30 days", "on the day" (or "expired", once the date has passed). */
export function windowLabel(window: number, expired = false): string {
  return window > 0 ? `${window} days` : expired ? 'expired' : 'on the day';
}

/** The windows, longest first, then the day itself (0). */
export function ladderWindows(windows: readonly number[]): number[] {
  return [...new Set(windows.filter((w) => w > 0))].sort((a, b) => b - a).concat(0);
}

/** One step of the ladder: its window ("90", or "Expires"), its lamp, and what happened there or will. */
export interface LadderStop {
  readonly label: string;
  /** The label is a number of days (drawn with a small "d"). */
  readonly days: boolean;
  readonly state: '' | 'sent' | 'ack' | 'next' | 'skip' | 'end' | 'end sent';
  readonly sub: string;
}

/** Where today is on the ladder (0 to 1), and what the needle says. */
export interface LadderNeedle {
  readonly pos: number;
  readonly key: string;
  readonly value: string;
  readonly side: '' | 'left' | 'right';
}

export interface Ladder {
  readonly stops: readonly LadderStop[];
  readonly needle: LadderNeedle | null;
  /** The whole ladder in words, for screen readers. */
  readonly spoken: string;
}

function sentAt(events: readonly ReminderEvent[], window: number): ReminderEvent | undefined {
  return events.find((e) => e.kind === 'sent' && e.window === window);
}

/**
 * A reminder's window ladder (the 5 samples' new shape): for a date, a stop for each window and one for the day itself,
 * each lit solid once its reminder went, amber where someone acknowledged it, marked as the next one, as not sent (a
 * window that passed before the item had a reminder), or with its day; for a review, its due date, its first and latest
 * reminders and the next. The needle marks today, inside its step.
 */
export function ladderOf(reminder: Reminder, windows: readonly number[], today: string): Ladder {
  const stops = reminder.subject === 'review' ? reviewStops(reminder) : expiryStops(reminder, windows, today);
  const needle = reminder.state === 'closed' ? null : needleOf(reminder, windows, today, stops.length);
  const said = stops.map((s) => `${s.label}${s.days ? ' days' : ''}, ${s.sub}`).join('; ');
  const spoken = `${reminder.subject === 'review' ? 'Overdue review reminders' : 'Reminder windows'}: ${said}.${needle ? ` ${needle.key}, ${needle.value}.` : ''}`;
  return { stops, needle, spoken };
}

function expiryStops(reminder: Reminder, windows: readonly number[], today: string): LadderStop[] {
  const expired = reminder.days < 0;
  return ladderWindows(windows).map((window): LadderStop => {
    const day = addDays(reminder.dueOn, -window);
    const sent = sentAt(reminder.events, window);
    if (window === 0) {
      const label = expired ? 'Expired' : reminder.kind === 'date' ? 'Date' : 'Expires';
      return { label, days: false, state: sent ? 'end sent' : 'end', sub: sent ? `Sent ${formatShortDay(sent.at.slice(0, 10))}` : formatShortDay(reminder.dueOn) };
    }

    const acknowledged = reminder.events.find((e) => e.kind === 'acknowledged' && e.window === window);
    const next = reminder.state !== 'closed' && reminder.next?.window === window;
    if (sent) {
      return { label: String(window), days: true, state: 'sent', sub: `Sent ${formatShortDay(sent.at.slice(0, 10))}` };
    }

    if (acknowledged) {
      return { label: String(window), days: true, state: 'ack', sub: `Acknowledged ${formatShortDay(acknowledged.at.slice(0, 10))}` };
    }

    if (next) {
      return { label: String(window), days: true, state: 'next', sub: `Next · ${formatShortDay(reminder.next!.on)}` };
    }

    return day < today ? { label: String(window), days: true, state: 'skip', sub: 'Not sent' } : { label: String(window), days: true, state: '', sub: formatShortDay(day) };
  });
}

function reviewStops(reminder: Reminder): LadderStop[] {
  const sent = reminder.events.filter((e) => e.kind === 'sent');
  const stops: LadderStop[] = [{ label: 'Due', days: false, state: 'end', sub: formatShortDay(reminder.dueOn) }];
  if (sent.length > 0) {
    stops.push({ label: '1st', days: false, state: 'sent', sub: `Sent ${formatShortDay(sent[0].at.slice(0, 10))}` });
  }

  if (sent.length > 1) {
    const last = sent.at(-1)!;
    stops.push({ label: ordinal(last.ordinal ?? sent.length), days: false, state: 'sent', sub: `Sent ${formatShortDay(last.at.slice(0, 10))}` });
  }

  if (reminder.next && reminder.state !== 'closed') {
    stops.push({ label: 'Next', days: false, state: 'next', sub: formatShortDay(reminder.next.on) });
  }

  return stops;
}

function needleOf(reminder: Reminder, windows: readonly number[], today: string, count: number): LadderNeedle | null {
  if (count < 2) {
    return null;
  }

  let days: string[];
  if (reminder.subject === 'review') {
    days = [reminder.dueOn, ...reminder.events.filter((e) => e.kind === 'sent').map((e) => e.at.slice(0, 10))];
    days = [days[0], ...(days.length > 1 ? [days[1]] : []), ...(days.length > 2 ? [days.at(-1)!] : []), ...(reminder.next ? [reminder.next.on] : [])];
  } else {
    days = ladderWindows(windows).map((w) => addDays(reminder.dueOn, -w));
  }

  let pos = 1;
  if (today <= days[0]) {
    pos = 0;
  } else {
    for (let i = 0; i < days.length - 1; i++) {
      if (today >= days[i] && today < days[i + 1]) {
        pos = (i + daysBetween(days[i], today) / Math.max(1, daysBetween(days[i], days[i + 1]))) / (days.length - 1);
        break;
      }
    }
  }

  const value =
    reminder.subject === 'review'
      ? `${dayCount(reminder.days)} overdue`
      : reminder.days < 0
        ? `${dayCount(-reminder.days)} ago`
        : reminder.days === 0
          ? 'the day'
          : dayCount(reminder.days);
  return { pos, key: reminder.subject === 'expiry' && reminder.days < 0 ? 'Expired' : 'Today', value, side: pos > 0.84 ? 'right' : pos < 0.1 ? 'left' : '' };
}

/** The window an acknowledgement made today would quiet a date until: the next one after the window it is in and any sent. */
export function windowAfterAcknowledging(reminder: Reminder, windows: readonly number[]): number | null {
  const sent = reminder.events.filter((e) => e.kind === 'sent' && e.window !== null).map((e) => e.window!);
  const below = Math.min(reminder.window ?? Infinity, ...sent);
  return ladderWindows(windows).find((w) => w < below) ?? null;
}

/** What acknowledging does, as the dialog says it: a first sentence, and what closes it and who gets its reminders. */
export function acknowledgeWords(reminder: Reminder, windows: readonly number[], repeatDays: number, today: string, recipients: readonly ReminderPerson[], yourEmail: string | null): { lead: string; more: string } {
  if (reminder.subject === 'review') {
    return {
      lead: `Acknowledging quiets this for ${dayCount(repeatDays)}, until ${formatShortDay(addDays(today, repeatDays))}.`,
      more: `Marking ${reminder.name} as reviewed closes it.`,
    };
  }

  const next = windowAfterAcknowledging(reminder, windows);
  if (next === null) {
    return { lead: 'This was its last reminder.', more: 'Acknowledging records what was done; the item closes when its expiry date changes.' };
  }

  const names = recipients.map((p) => (yourEmail && p.email?.toLowerCase() === yourEmail.toLowerCase() ? 'you' : (p.name ?? p.email ?? '')));
  const ordered = [...names.filter((n) => n !== 'you'), ...names.filter((n) => n === 'you')];
  const day = formatShortDay(addDays(reminder.dueOn, -next));
  return {
    lead: next === 0 ? `Acknowledging quiets this until the day it expires, ${day}.` : `Acknowledging quiets this until the ${next}-day reminder on ${day}.`,
    more: `Renewing it (changing its expiry date) closes it.${ordered.length > 0 ? ` Reminders for it go to ${sentenceList(ordered)}.` : ''}`,
  };
}

/** How long an acknowledgement quiets its reminder: "Quiet until the 7-day reminder on Oct 8", "Quiet until it expires on Oct 9". */
export function quietUntil(acknowledgement: Pick<ReminderAcknowledgement, 'quietUntil'>, reminder: Pick<Reminder, 'subject' | 'dueOn'>): string {
  const until = acknowledgement.quietUntil;
  if (!until) {
    return reminder.subject === 'review' ? 'Quiet until it is reviewed' : 'Quiet until its expiry date changes';
  }

  if (reminder.subject === 'review') {
    return `Quiet until ${formatShortDay(until)}`;
  }

  const window = daysBetween(until, reminder.dueOn);
  return window <= 0 ? `Quiet until it expires on ${formatShortDay(reminder.dueOn)}` : `Quiet until the ${window}-day reminder on ${formatShortDay(until)}`;
}

/** An address in a history row, and whether it didn't get the reminder. */
export interface AddressChip {
  readonly email: string;
  readonly failed: boolean;
}

/** One row of a reminder's history: when, what happened, and what it says. */
export interface HistoryRow {
  readonly when: string;
  readonly event: string;
  readonly tone: '' | 'fail' | 'retry' | 'ack' | 'closed' | 'next';
  readonly to: readonly AddressChip[];
  readonly who: string | null;
  readonly text: string;
  readonly note: string | null;
  readonly errors: readonly string[];
}

const failed = new Set(['failed', 'gaveUp', 'unconfirmed', 'withdrawn']);

function deliveryError(delivery: ReminderDelivery): string | null {
  switch (delivery.state) {
    case 'failed':
      return `Not delivered to ${delivery.email}: ${delivery.problem ?? 'the relay refused it'}. It will be tried again at the next run.`;
    case 'gaveUp':
      return `Not delivered to ${delivery.email}: ${delivery.problem ?? 'the relay refused it'}. Tried ${delivery.attempts} times; it won’t be tried again.`;
    case 'unconfirmed':
      return `Not confirmed for ${delivery.email}: the server sending it stopped before the relay answered, so it may have arrived.`;
    case 'withdrawn':
      return `Not sent again to ${delivery.email}: everything in it closed first.`;
    case 'pending':
      return delivery.problem ? `Waiting for ${delivery.email}: ${delivery.problem}` : null;
    default:
      return delivery.state === 'delivered' && delivery.attempts > 1 && delivery.problem ? `Not delivered to ${delivery.email} at first: ${delivery.problem}. Tried again at the next run.` : null;
  }
}

/** A reminder's history, oldest first, and (while it is open) when its next reminder goes, or that reminders are off. */
export function historyOf(reminder: Reminder, recipients: readonly ReminderPerson[], runAt: string, enabled = true): HistoryRow[] {
  const rows: { at: string; row: HistoryRow }[] = [];
  const expired = reminder.days < 0;
  for (const event of reminder.events) {
    if (event.kind === 'sent') {
      const label = reminder.subject === 'review' ? `${ordinal(event.ordinal ?? 1)} reminder` : windowLabel(event.window ?? 0, expired && event.window === 0);
      rows.push({
        at: event.at,
        row: {
          when: when(event.at),
          event: `Sent · ${label}`,
          tone: '',
          to: event.deliveries.map((d) => ({ email: d.email, failed: failed.has(d.state) || (d.state === 'delivered' && d.attempts > 1) })),
          who: null,
          text: event.deliveries.length === 0 ? 'Nobody to send it to.' : '',
          note: null,
          errors: event.deliveries.map(deliveryError).filter((e): e is string => e !== null),
        },
      });
      for (const again of event.deliveries.filter((d) => d.state === 'delivered' && d.attempts > 1 && d.deliveredAt)) {
        rows.push({
          at: again.deliveredAt!,
          row: { when: when(again.deliveredAt!), event: 'Sent again', tone: 'retry', to: [{ email: again.email, failed: false }], who: null, text: `Delivered on the ${ordinal(again.attempts)} try.`, note: null, errors: [] },
        });
      }
    } else if (event.kind === 'acknowledged') {
      const until = quietUntil({ quietUntil: event.quietUntil }, reminder);
      rows.push({ at: event.at, row: { when: when(event.at), event: 'Acknowledged', tone: 'ack', to: [], who: event.by, text: ` · ${until.charAt(0).toLowerCase()}${until.slice(1)}`, note: event.note, errors: [] } });
    } else {
      rows.push({ at: event.at, row: { when: when(event.at), event: 'Closed', tone: 'closed', to: [], who: event.by, text: closedWords(reminder, event.by), note: null, errors: [] } });
    }
  }

  rows.sort((a, b) => a.at.localeCompare(b.at));
  const result = rows.map((r) => r.row);
  if (reminder.state !== 'closed' && reminder.next) {
    const n = recipients.length;
    const what = reminder.subject === 'review' ? 'it is reviewed' : `the ${kindLabel(reminder).toLowerCase()} is renewed`;
    result.push({
      when: `${formatShortDay(reminder.next.on)} · ${runAt}`,
      event: `Next · ${reminder.subject === 'review' ? 'repeat' : windowLabel(reminder.next.window ?? 0, expired)}`,
      tone: 'next',
      to: [],
      who: null,
      text: !enabled
        ? 'Reminders are off, so nothing goes until an Administrator turns them on.'
        : n === 0
          ? 'Nobody gets it: the record has no owner email or internal support contact with an address.'
          : `Goes to ${n === 1 ? 'the 1 address' : `the same ${n} addresses`}, unless ${what} first.`,
      note: null,
      errors: [],
    });
  }

  return result;
}

/** Why a reminder closed, after the person's name when a person's change closed it. */
function closedWords(reminder: Reminder, by: string | null): string {
  const closed = reminder.closed;
  const who = by ? '' : 'VITALS saw that ';
  switch (closed?.reason) {
    case 'renewed':
      return `${by ? ' changed' : `${who}someone changed`} its expiry date from ${formatShortDay(reminder.dueOn)} to ${closed.changedTo ? formatShortDay(closed.changedTo) : 'another day'}.`;
    case 'reviewed':
      return `${by ? ' marked' : `${who}someone marked`} it as reviewed.`;
    case 'removed':
      return `${by ? ' removed' : `${who}someone removed`} its date from the record.`;
    case 'archived':
      return 'The record was archived.';
    default:
      return 'Its review date moved.';
  }
}

/** The record plate's reminder tag: the soonest open reminder, or the soonest acknowledged one when every open one is. */
export function plateTag(items: readonly Reminder[]): { readonly acknowledged: boolean; readonly text: string } | null {
  const live = items.filter((i) => i.state !== 'closed').sort((a, b) => a.dueOn.localeCompare(b.dueOn));
  const open = live.find((i) => i.state === 'open');
  const shown = open ?? live[0];
  if (!shown) {
    return null;
  }

  const days = shown.subject === 'review' ? `${shown.days} d over` : `${shown.days} d`;
  return { acknowledged: !open, text: `${shortKind(shown)} · ${days}` };
}

/**
 * What a certificate or secret on the record page says of its reminder (the samples' "Reminders" line): the last one
 * sent, or who acknowledged it, and when the next goes; or that a renewal closed it. Null when it has none.
 */
export function fieldReminderLine(items: readonly Reminder[], itemId: string | null, today: string): string | null {
  const mine = itemId ? items.filter((i) => i.itemId === itemId) : [];
  const live = mine.find((i) => i.state !== 'closed');
  if (live) {
    const sentEvent = live.events.filter((e) => e.kind === 'sent').at(-1);
    const acknowledged = live.state === 'acknowledged' ? live.events.filter((e) => e.kind === 'acknowledged').at(-1) : undefined;
    const first = acknowledged
      ? `Acknowledged by ${acknowledged.by}, ${formatShortDay(acknowledged.at.slice(0, 10))} at ${new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date(acknowledged.at))}`
      : sentEvent
        ? `${sentEvent.window ? `${sentEvent.window}-day reminder` : 'Reminder on the day'} sent ${formatShortDay(sentEvent.at.slice(0, 10))}`
        : null;
    const next = live.next
      ? `${live.next.window ? `the ${live.next.window}-day reminder` : 'the reminder on the day'} goes ${live.next.on === today ? 'today' : formatShortDay(live.next.on)}`
      : 'its last reminder has gone';
    const line = [first, next].filter((part): part is string => part !== null).join(' · ');
    return line.charAt(0).toUpperCase() + line.slice(1);
  }

  const renewed = mine.filter((i) => i.closed?.reason === 'renewed').sort((a, b) => b.closed!.at.localeCompare(a.closed!.at))[0];
  return renewed ? `Renewed ${formatShortDay(renewed.closed!.at.slice(0, 10))}, which closed its reminder.` : null;
}
