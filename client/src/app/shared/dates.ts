import { InjectionToken } from '@angular/core';

/** The current moment. A token, so tests can fix "today". */
export const CLOCK = new InjectionToken<() => Date>('CLOCK', { providedIn: 'root', factory: () => () => new Date() });

/**
 * How close a date is, as the dashboard and the record page colour it (sub-project 2 spec 4): up to 7 days (or already
 * past) is critical, up to 30 is a warning, up to 90 is upcoming, anything later is fine.
 */
export type Severity = 'crit' | 'warn' | 'upcoming' | 'ok';

const dayFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric', timeZone: 'UTC' });
const momentFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
const shortDayFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', timeZone: 'UTC' });
const timeFormat = new Intl.DateTimeFormat('en-US', { hour: 'numeric', minute: '2-digit' });

/** Today as the API counts it: the UTC day ("2026-10-03"), as review and expiry dates are. */
export function isoDay(now: Date): string {
  return now.toISOString().slice(0, 10);
}

/** Days from one calendar day to another ("2026-10-03" → "2026-10-09" is 6); negative when `to` is earlier. */
export function daysBetween(from: string, to: string): number {
  return Math.round((Date.UTC(...parts(to)) - Date.UTC(...parts(from))) / 86_400_000);
}

/** Days from today to a calendar day or a moment ("2026-10-09" or "2026-10-09T15:00:00Z"). */
export function daysFrom(now: Date, date: string): number {
  return daysBetween(isoDay(now), date.slice(0, 10));
}

/** A calendar day as people read it: "Oct 15, 2026". */
export function formatDay(day: string): string {
  return dayFormat.format(new Date(Date.UTC(...parts(day))));
}

/** A calendar day without its year: "Oct 15". */
export function formatShortDay(day: string): string {
  return shortDayFormat.format(new Date(Date.UTC(...parts(day))));
}

/** The local date of a moment: "Sep 12, 2026". */
export function formatMoment(moment: string): string {
  return momentFormat.format(new Date(moment));
}

/** The local time of a moment: "3:05 PM". */
export function formatTime(moment: Date): string {
  return timeFormat.format(moment);
}

/** How long ago, in days: "today", "yesterday", "41 days ago". */
export function daysAgo(days: number): string {
  return days <= 0 ? 'today' : days === 1 ? 'yesterday' : `${days} days ago`;
}

/** How long ago, roughly: "2 days ago", "3 weeks ago", "5 months ago", "2 years ago". */
export function ago(days: number): string {
  if (days < 14) {
    return daysAgo(days);
  }

  if (days < 60) {
    return `${Math.floor(days / 7)} weeks ago`;
  }

  if (days < 365) {
    return `${Math.round(days / 30.44)} months ago`;
  }

  const years = Math.floor(days / 365);
  return years === 1 ? 'a year ago' : `${years} years ago`;
}

/** A date relative to today: "today", "tomorrow", "in 6 days", "yesterday", "3 days ago". */
export function relativeDays(days: number): string {
  return days === 0 ? 'today' : days === 1 ? 'tomorrow' : days > 1 ? `in ${days} days` : daysAgo(-days);
}

export function severityOf(days: number): Severity {
  return days <= 7 ? 'crit' : days <= 30 ? 'warn' : days <= 90 ? 'upcoming' : 'ok';
}

function parts(day: string): [number, number, number] {
  const [year, month, date] = day.slice(0, 10).split('-').map(Number);
  return [year!, month! - 1, date!];
}
