import type { DashboardExpiringItem, DashboardGap, DashboardRecentItem, DashboardRecordSummary, DashboardReviewItem, LookupValue } from '../api/types';
import { ago, daysAgo, daysFrom, formatDay, formatMoment } from '../shared/dates';
import type { IconName } from '../shared/icon';

/**
 * How the dashboard (sub-project 5 spec 3 "5a"; the approved sample dashboard.html) says what the API gives it: each
 * row's tag, words and links, the panels' feet and empty states. Pure functions, so the panels only lay them out.
 */

/** Rows per page each panel offers; 5 unless the person chose another (saved as `pageSizes.dashboard.*`). */
export const PANEL_SIZES: readonly number[] = [5, 10, 25, 50];
export const DEFAULT_PANEL_SIZE = 5;

/** The largest page GET dashboard serves; a larger size remembered (preferences allow 200) is cut to it. */
export const MAX_PANEL_SIZE = 100;

/** "Also show records not reviewed in": off, or one of these numbers of days or more. */
export const THRESHOLDS: readonly number[] = [0, 30, 60, 90, 180, 365];

/** What a panel's rows are called in its foot and pager. */
export interface Noun {
  readonly one: string;
  readonly many: string;
}

export const ITEMS: Noun = { one: 'item', many: 'items' };
export const RECORDS: Noun = { one: 'record', many: 'records' };
export const CHANGES: Noun = { one: 'change', many: 'changes' };

/** A dark days tag: its word above the number of days ("CRITICAL 6d"), and what a screen reader hears after the row's start. */
export interface DaysTag {
  readonly key: string;
  readonly days: number;
  readonly tone: 'crit' | 'warn' | '';
  readonly spoken: string;
}

/** A record's page: `/systems/{id}` or `/components/{id}`. */
export function recordLink(record: { readonly id: string; readonly kind: DashboardRecordSummary['kind'] }): string[] {
  return [record.kind === 'system' ? '/systems' : '/components', record.id];
}

/** A record's edit page. */
export function editLink(record: DashboardRecordSummary): string[] {
  return [...recordLink(record), 'edit'];
}

/** A record's system's page. */
export function systemLink(record: DashboardRecordSummary): string[] {
  return ['/systems', record.systemId];
}

/** "1 day", "6 days". */
export function days(n: number): string {
  return n === 1 ? '1 day' : `${n} days`;
}

/** The page head's date line: "Saturday, October 3, 2026", for the API's UTC day. */
export function longDay(day: string): string {
  return new Intl.DateTimeFormat('en-US', { weekday: 'long', month: 'long', day: 'numeric', year: 'numeric', timeZone: 'UTC' }).format(new Date(`${day}T00:00:00Z`));
}

/** The line under the title: what the panels cover. */
export function pageSub(systems: number, mine: boolean, nothing: boolean): string {
  if (nothing) {
    return 'Nothing needs attention right now.';
  }

  const count = systems === 1 ? '1 system' : `${systems.toLocaleString('en-US')} systems`;
  return mine ? `What needs attention on the ${count} you own or support, most urgent first.` : `What needs attention across ${count}, most urgent first.`;
}

/** "Review cycle by class: A 90 days · B 180 · C and D 365", from the classes' cycles (none without any). */
export function cycleText(classes: readonly LookupValue[]): string {
  const groups = new Map<number, string[]>();
  for (const c of classes) {
    if (c.isActive && c.reviewCycleDays !== null) {
      groups.set(c.reviewCycleDays, [...(groups.get(c.reviewCycleDays) ?? []), c.code]);
    }
  }

  const parts = [...groups].map(([n, codes], i) => `${codes.length > 1 ? `${codes.slice(0, -1).join(', ')} and ${codes.at(-1)}` : codes[0]} ${i === 0 ? days(n) : n}`);
  return parts.length > 0 ? `Review cycle by class: ${parts.join(' · ')}` : '';
}

/** A foot's position: "1–5 of 8 items" when there are pages, otherwise "3 items", "1 item". */
export function position(total: number, page: number, pageSize: number, noun: Noun): string {
  if (total <= pageSize) {
    return `${total.toLocaleString('en-US')} ${total === 1 ? noun.one : noun.many}`;
  }

  const from = (page - 1) * pageSize + 1;
  const to = Math.min(total, page * pageSize);
  return `${from.toLocaleString('en-US')}–${to.toLocaleString('en-US')} of ${total.toLocaleString('en-US')} ${noun.many}`;
}

/** The page buttons to show: every page up to 7, otherwise the first, the last and those around this one, null for a gap. */
export function pageItems(page: number, pages: number): (number | null)[] {
  if (pages <= 7) {
    return Array.from({ length: pages }, (_, i) => i + 1);
  }

  const shown = [...new Set([1, pages, page - 1, page, page + 1])].filter((n) => n >= 1 && n <= pages).sort((a, b) => a - b);
  return shown.flatMap((n, i) => (i > 0 && n - shown[i - 1]! > 1 ? [null, n] : [n]));
}

/** An expiring row as the panel shows it. */
export interface ExpiringView {
  readonly tag: DaysTag;
  readonly kind: string;
  readonly icon: IconName;
  /** A watched date's name is its field's label, so it isn't set in the monospaced face. */
  readonly plain: boolean;
  readonly dateLabel: string;
  readonly date: string;
  /** "3 days ago" under the date of something already past. */
  readonly ago: string | null;
}

export function expiringView(item: DashboardExpiringItem): ExpiringView {
  const past = item.daysLeft < 0;
  const key = past ? 'Expired' : { critical: 'Critical', warning: 'Warning', upcoming: 'Upcoming' }[item.severity];
  const spoken = past ? `expired ${daysAgo(-item.daysLeft)}` : item.daysLeft === 0 ? 'expires today' : `${days(item.daysLeft)} left`;
  return {
    tag: { key, days: Math.abs(item.daysLeft), tone: item.severity === 'critical' ? 'crit' : item.severity === 'warning' ? 'warn' : '', spoken },
    kind: { certificate: 'Certificate', secret: 'Secret', date: 'Watched date' }[item.kind],
    icon: ({ certificate: 'cert', secret: 'key', date: 'cal' } as const)[item.kind],
    plain: item.kind === 'date',
    dateLabel: past ? 'Expired' : item.kind === 'date' ? 'Date' : 'Expires',
    date: formatDay(item.expiresOn),
    ago: past ? daysAgo(-item.daysLeft) : null,
  };
}

/** A review row as the panel shows it, with its age drawn against its cycle. */
export interface ReviewView {
  readonly tag: DaysTag;
  readonly sub: string;
  readonly reviewed: string;
  readonly never: boolean;
  /** The gauge: how full (percent of the longer of age and cycle), where the cycle's tick is, and whether it's past. */
  readonly fill: number;
  readonly cycle: number;
  readonly over: boolean;
}

export function reviewView(item: DashboardReviewItem): ReviewView {
  const overdue = item.overdueDays !== null;
  const tag: DaysTag = overdue
    ? { key: 'Overdue', days: item.overdueDays!, tone: 'crit', spoken: `${days(item.overdueDays!)} overdue` }
    : { key: 'Age', days: item.ageDays, tone: '', spoken: `not reviewed in ${days(item.ageDays)}` };
  const due = overdue
    ? `${days(item.overdueDays!)} overdue`
    : item.dueInDays === 0
      ? 'Due today'
      : `Due ${formatDay(item.nextReviewDue)} · ${item.dueInDays === 1 ? 'tomorrow' : `in ${days(item.dueInDays!)}`}`;
  const longer = Math.max(item.ageDays, item.cycleDays, 1);
  return {
    tag,
    sub: item.record.kind === 'component' ? `Component of ${item.record.systemName} · ${due}` : due,
    reviewed: item.lastReviewedAt ? formatDay(item.countedFrom) : `Never · added ${formatDay(item.countedFrom)}`,
    never: item.lastReviewedAt === null,
    fill: (item.ageDays / longer) * 100,
    cycle: (item.cycleDays / longer) * 100,
    over: item.ageDays > item.cycleDays,
  };
}

/** One gap of an Incomplete row: its tag, what it says, and the editor's way to fix it. */
export interface GapView {
  readonly tag: string;
  readonly tone: 'stag--outline-crit' | 'stag--outline-warn' | 'stag--quiet';
  /** What is missing: the field's name in quotes for a required field, "No owner email," (bold, before why it matters). */
  readonly lead: string;
  readonly strong: boolean;
  readonly rest: string;
  readonly action: string;
  readonly link: string[];
  readonly fragment: string | null;
}

export function gapView(gap: DashboardGap, record: DashboardRecordSummary): GapView {
  switch (gap.kind) {
    case 'required':
      return {
        tag: 'Required',
        tone: 'stag--outline-crit',
        lead: `“${gap.label ?? gap.fieldKey}”`,
        strong: false,
        rest: 'is empty.',
        action: `Add ${lowerFirst(gap.label ?? gap.fieldKey ?? 'it')}`,
        link: editLink(record),
        fragment: null,
      };
    case 'ownerEmail':
      return { tag: 'Owner email', tone: 'stag--outline-warn', lead: 'No owner email,', strong: true, rest: 'so its owner gets no reminders.', action: 'Add an owner', link: editLink(record), fragment: null };
    default:
      return {
        tag: 'Knowledge',
        tone: 'stag--quiet',
        lead: 'No knowledge entries.',
        strong: false,
        rest: '',
        action: 'Add the first entry',
        link: recordLink(record),
        fragment: 'sec-panel-knowledge',
      };
  }
}

/** "1 gap", "3 gaps". */
export function gaps(n: number): string {
  return n === 1 ? '1 gap' : `${n} gaps`;
}

/**
 * A recent change as the panel shows it: what changed (under its system, for a component) and how long ago, in UTC days
 * as the rest of the dashboard counts them (the day line is the API's UTC day).
 */
export function recentView(item: DashboardRecentItem, now: Date): { readonly what: string; readonly when: string; readonly title: string } {
  return {
    what: item.record.kind === 'component' ? `${item.record.systemName} › ${item.change}` : item.change,
    when: ago(Math.max(0, -daysFrom(now, item.at))),
    title: formatMoment(item.at),
  };
}

/** "Support contacts" → "support contacts"; a label with other capitals ("ServiceNow CI") is kept as it is. */
function lowerFirst(label: string): string {
  return /^.[^A-Z]*$/.test(label) ? label.charAt(0).toLowerCase() + label.slice(1) : label;
}
