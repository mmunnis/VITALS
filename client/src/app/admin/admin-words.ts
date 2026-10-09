import type { OverviewChange, UserChange } from '../api/types';

/** The roles, lowest first: each includes the ones before it. */
export const ROLES = ['Reader', 'Editor', 'Administrator'] as const;
export type Role = (typeof ROLES)[number];

const localDay = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric' });
const localDayYear = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
const localTime = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });

/** A moment's day in the reader's time zone, as "2026-10-03", to compare days. */
export function dayOf(moment: Date): string {
  return `${moment.getFullYear()}-${String(moment.getMonth() + 1).padStart(2, '0')}-${String(moment.getDate()).padStart(2, '0')}`;
}

/** Whole days from one moment's local day to another's (yesterday is 1). */
export function daysBefore(moment: Date, now: Date): number {
  const day = (d: Date) => Date.UTC(d.getFullYear(), d.getMonth(), d.getDate());
  return Math.round((day(now) - day(moment)) / 86_400_000);
}

/** The reader's own time of a moment, as the samples write it: "07:00", "16:38". */
export function timeOf(moment: Date): string {
  return localTime.format(moment);
}

/** A moment's day as the admin screens say it: "today", "yesterday", "Oct 1" this year, "Jan 14, 2025" before. */
export function dayWords(moment: Date, now: Date): string {
  const days = daysBefore(moment, now);
  if (days === 0) {
    return 'today';
  }

  if (days === 1) {
    return 'yesterday';
  }

  return moment.getFullYear() === now.getFullYear() ? localDay.format(moment) : localDayYear.format(moment);
}

/** A moment's day with its year, as a record of when: "Aug 14, 2026". */
export function longDate(moment: Date): string {
  return localDayYear.format(moment);
}

/** Who did something: "you", the person's name, or VITALS itself (no one, at installation or startup). */
export function who(change: Pick<UserChange, 'byId' | 'byName'>, meId: string | undefined): string {
  return change.byId === null ? 'VITALS' : change.byId === meId ? 'you' : change.byName;
}

/** An admin page's last change: "Last change Oct 1 by you: Grace Liu’s account was created". */
export function changeLine(change: OverviewChange | null, meId: string | undefined, now: Date): string {
  if (!change) {
    return 'No changes yet';
  }

  const at = new Date(change.at);
  const day = dayWords(at, now);
  return `Last change ${day === 'today' ? `today at ${timeOf(at)}` : day} by ${who(change, meId)}: ${change.what}`;
}

/** When the next reminders go: "Today 07:00", "Tomorrow 07:00", "Oct 5, 07:00". */
export function nextRunWords(next: string, now: Date): string {
  const at = new Date(next);
  const days = -daysBefore(at, now);
  const day = days <= 0 ? 'Today' : days === 1 ? 'Tomorrow' : `${localDay.format(at)},`;
  return `${day} ${timeOf(at)}`;
}

/** "a Reader", "an Editor", "an Administrator". */
export function withArticle(role: string): string {
  return /^[AEIOU]/.test(role) ? `an ${role}` : `a ${role}`;
}

/** "Marcus Lee" → "ML". */
export function initials(name: string): string {
  return name
    .split(/\s+/)
    .filter((part) => part.length > 0)
    .slice(0, 2)
    .map((part) => part[0]!.toUpperCase())
    .join('');
}

/** The highest of the roles held, or null for none. */
export function highestRole(roles: readonly string[]): Role | null {
  return [...ROLES].reverse().find((role) => roles.includes(role)) ?? null;
}

/** The role ladder: three cells, R E A, filled up to the role. */
export function ladder(role: Role | null): readonly { readonly letter: string; readonly on: boolean }[] {
  const held = role ? ROLES.indexOf(role) + 1 : 0;
  return ROLES.map((r, i) => ({ letter: r[0]!, on: i < held }));
}

/** "1 account", "12 accounts". */
export function count(n: number, one: string, many = `${one}s`): string {
  return `${n.toLocaleString('en-US')} ${n === 1 ? one : many}`;
}

/** "A", "A and B", "A, B and C". */
export function listed(names: readonly string[]): string {
  return names.length <= 1 ? (names[0] ?? '') : `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`;
}
