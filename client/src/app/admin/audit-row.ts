import type { AdminOverview } from '../api/types';
import { contextOf, viewOf } from '../audit/save-view';
import { dayWords, timeOf } from './admin-words';
import type { Row } from './overview-row';

/**
 * The Administration overview's Audit log row (the admin-additions sample; choice 8): its newest change in a sentence
 * ("Newest today at 14:26: Sam Whitaker changed Grace Liu’s role to Editor"), the changes of the last 7 days, today's
 * sign-ins, the failures of the last 7 days with the lockouts among them, and how long sign-in activity is kept.
 */
export function auditRow(audit: AdminOverview['audit'] | null, now: Date): Row {
  const newest = audit?.newest ? viewOf(audit.newest, contextOf(audit, null)) : null;
  const sentence = newest ? newest.summary.map((p) => p.text).join('') : '';
  const lockouts = audit?.lockoutsLast7Days ?? 0;
  return {
    title: 'Audit log',
    link: '/admin/audit',
    icon: { admin: 'ledger' },
    purpose: 'Every change to records, templates, accounts, lookups and settings, with what each field was before, and every sign-in. Filter it, open any save, and download what you see as CSV.',
    changed: !audit
      ? ''
      : newest
        ? `Newest ${dayWords(new Date(newest.at), now)} at ${timeOf(new Date(newest.at))}: ${newest.who.name} ${sentence.charAt(0).toLowerCase()}${sentence.slice(1)}`
        : 'Nothing in the log yet',
    facts: audit
      ? [
          { label: 'Changes · 7 days', value: audit.changesLast7Days.toLocaleString('en-US') },
          { label: 'Sign-ins today', value: audit.signInsToday.toLocaleString('en-US') },
          {
            label: 'Failed · 7 days',
            value: audit.failedLast7Days.toLocaleString('en-US'),
            small: lockouts > 0 ? `${lockouts} ${lockouts === 1 ? 'lockout' : 'lockouts'}` : undefined,
            tone: audit.failedLast7Days > 0 ? 'warn' : undefined,
          },
          { label: 'Sign-ins kept', value: audit.keptDays.toLocaleString('en-US'), small: 'days' },
        ]
      : [],
  };
}
