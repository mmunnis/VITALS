import type { AuditAction, AuditArea } from '../api/types';
import { formatDayOf } from '../audit/save-view';

/** The Audit log's filters, as its address says them (the audit-log sample). */
export interface AuditLogFilters {
  readonly q: string;
  readonly area: AuditArea | '';
  /** An action of the Action filter: a group of the API's actions. */
  readonly action: string;
  /** A user name, `sys` for VITALS on its own, or `none` for no account. */
  readonly person: string;
  readonly from: string;
  readonly to: string;
}

export const NO_FILTERS: AuditLogFilters = { q: '', area: '', action: '', person: '', from: '', to: '' };

/** The Area filter, as the sample lists it. */
export const AREAS: readonly { readonly area: AuditArea; readonly name: string }[] = [
  { area: 'records', name: 'Records' },
  { area: 'templates', name: 'Templates' },
  { area: 'users', name: 'Users and roles' },
  { area: 'lookups', name: 'Lookups' },
  { area: 'settings', name: 'Settings' },
  { area: 'signIn', name: 'Sign-in' },
  { area: 'exports', name: 'Exports' },
];

/** The Action filter: each choice, and the API's actions it covers. */
export const ACTIONS: readonly { readonly key: string; readonly name: string; readonly actions: readonly AuditAction[] }[] = [
  { key: 'created', name: 'Created or added', actions: ['create'] },
  { key: 'changed', name: 'Changed', actions: ['update', 'upgradeTemplate', 'link', 'unlink'] },
  { key: 'deleted', name: 'Deleted or removed', actions: ['delete'] },
  { key: 'archived', name: 'Archived or restored', actions: ['archive', 'restore'] },
  { key: 'reviewed', name: 'Marked reviewed', actions: ['review'] },
  { key: 'viewed', name: 'Viewed a secret', actions: ['reveal'] },
  { key: 'published', name: 'Published', actions: ['publish'] },
  { key: 'reset', name: 'Reset a password', actions: ['passwordReset'] },
  { key: 'exported', name: 'Exported or downloaded', actions: ['export'] },
  { key: 'signin', name: 'Signed in', actions: ['signIn'] },
  { key: 'signout', name: 'Signed out', actions: ['signOut'] },
  { key: 'wrongpw', name: 'Wrong password', actions: ['wrongPassword'] },
  { key: 'lockout', name: 'Locked out', actions: ['lockout'] },
  { key: 'refused', name: 'Sign-in refused', actions: ['signInRefused'] },
  { key: 'prune', name: 'Removed old sign-in activity', actions: ['prune'] },
];

/** The Person filter's two that aren't accounts. */
export const AUTOMATIC = 'sys';
export const NO_ACCOUNT = 'none';

export function areaName(area: string): string {
  return AREAS.find((a) => a.area === area)?.name ?? area;
}

export function actionName(key: string): string {
  return ACTIONS.find((a) => a.key === key)?.name ?? key;
}

/** The filters as the API takes them: days in the reader's time zone, a person by user name or who. */
export function auditRequest(filters: AuditLogFilters): Record<string, string | readonly string[] | null> {
  const start = (day: string) => (day ? new Date(`${day}T00:00:00`).toISOString() : null);
  const next = (day: string) => {
    if (!day) {
      return null;
    }

    const [y, m, d] = day.split('-').map(Number);
    return new Date(y!, m! - 1, d! + 1).toISOString();
  };
  return {
    q: filters.q.trim() || null,
    area: filters.area || null,
    action: ACTIONS.find((a) => a.key === filters.action)?.actions ?? [],
    userName: filters.person && filters.person !== AUTOMATIC && filters.person !== NO_ACCOUNT ? filters.person : null,
    who: filters.person === AUTOMATIC ? 'automatic' : filters.person === NO_ACCOUNT ? 'noAccount' : null,
    from: start(filters.from),
    to: next(filters.to),
  };
}

/** "Sep 11", or "Sep 11, 2025" in another year. */
export function shortDay(day: string, today: string): string {
  return formatDayOf(day).replace(`, ${today.slice(0, 4)}`, '');
}

/** The filters in words: "text “payroll”, area Users and roles, Sep 11 to today". */
export function filterWords(filters: AuditLogFilters, person: (key: string) => string, today: string, separator = ', '): string {
  const words: string[] = [];
  if (filters.q.trim()) {
    words.push(`text “${filters.q.trim()}”`);
  }

  if (filters.area) {
    words.push(`area ${areaName(filters.area)}`);
  }

  if (filters.action) {
    words.push(`action ${actionName(filters.action)}`);
  }

  if (filters.person) {
    words.push(`person ${person(filters.person)}`);
  }

  if (filters.from || filters.to) {
    words.push(`${filters.from ? shortDay(filters.from, today) : 'the start'} to ${filters.to ? shortDay(filters.to, today) : 'today'}`);
  }

  return words.join(separator);
}
