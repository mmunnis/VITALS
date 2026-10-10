import type { UserActivity } from '../api/types';
import { dayOf, daysBefore, timeOf } from './admin-words';

/** How a change reads in Recent activity: when, what (with its mark), the kind, what it was about and where. */
export interface ActivityRow {
  readonly time: string;
  readonly event: string;
  /** The mark beside the event: create, update, review, reveal, archive or export. */
  readonly tone: 'create' | 'update' | 'review' | 'reveal' | 'archive' | 'export';
  readonly kind: string;
  readonly subject: string;
  /** Where the subject links, or null. */
  readonly link: readonly string[] | null;
  /** "on Harbor HR › Payroll export feed". */
  readonly path: string | null;
  readonly note: string | null;
}

export interface ActivityDay {
  readonly day: string;
  readonly heading: string;
  readonly rows: readonly ActivityRow[];
}

const headingFormat = new Intl.DateTimeFormat('en-US', { weekday: 'long', month: 'long', day: 'numeric' });

const KINDS: Readonly<Record<string, string>> = {
  System: 'System',
  Component: 'Component',
  KnowledgeEntry: 'Knowledge entry',
  Attachment: 'Attachment',
  Link: 'Link',
  User: 'Account',
  LookupValue: 'Lookups',
  Template: 'Template',
  BulkExport: 'Export',
  ReminderAcknowledgement: 'Reminder',
};

/** The Settings rows each have their page. */
const SETTING_PAGES: Readonly<Record<string, { readonly kind: string; readonly link: string }>> = {
  ExportTheme: { kind: 'Export theme', link: '/admin/export-theme' },
  Reminders: { kind: 'Reminder settings', link: '/admin/reminders' },
  'Reminders:SmtpPassword': { kind: 'Reminder settings', link: '/admin/reminders' },
  SignIn: { kind: 'Sign-in settings', link: '/admin/sign-in' },
  'SignIn:ClientSecret': { kind: 'Sign-in settings', link: '/admin/sign-in' },
};

/** Lookup categories as the Lookups page's addresses name them. */
export const LIST_SLUGS: Readonly<Record<string, string>> = {
  SystemType: 'system-types',
  SystemClass: 'system-classes',
  Environment: 'environments',
  LinkType: 'link-types',
};

function event(item: UserActivity): { readonly event: string; readonly tone: ActivityRow['tone'] } {
  const added = item.entityType === 'Attachment' || item.entityType === 'Link';
  switch (item.action) {
    case 'create':
      return { event: added ? 'Added' : 'Created', tone: 'create' };
    case 'delete':
      return { event: added ? 'Removed' : 'Deleted', tone: 'update' };
    case 'reveal':
      return { event: 'Viewed a secret', tone: 'reveal' };
    case 'review':
      return { event: 'Marked reviewed', tone: 'review' };
    case 'upgradeTemplate':
      return { event: 'Upgraded template', tone: 'update' };
    case 'archive':
      return { event: 'Archived', tone: 'archive' };
    case 'restore':
      return { event: 'Restored', tone: 'create' };
    case 'passwordReset':
      return { event: 'Reset password', tone: 'update' };
    case 'export':
      return { event: 'Exported', tone: 'export' };
    case 'publish':
      return { event: 'Published', tone: 'create' };
    case 'link':
      return { event: 'Linked to Microsoft', tone: 'create' };
    case 'unlink':
      return { event: 'Unlinked from Microsoft', tone: 'update' };
    case 'signIn':
      return { event: 'Signed in with a password', tone: 'reveal' };
    default:
      return { event: item.entityType === 'ReminderAcknowledgement' ? 'Acknowledged' : 'Changed', tone: 'update' };
  }
}

/** One change as Recent activity shows it. */
export function activityRow(item: UserActivity): ActivityRow {
  const { event: said, tone } = event(item);
  const record = item.record;
  const recordLink = record ? [record.kind === 'system' ? '/systems' : '/components', record.id] : null;
  const recordPath = record && record.kind === 'component' ? `on ${record.systemName}` : null;
  const where = record ? `on ${record.kind === 'component' ? `${record.systemName} › ${record.name}` : record.name}` : null;
  const base = { time: timeOf(new Date(item.at)), event: said, tone, note: item.detail };
  switch (item.entityType) {
    case 'System':
    case 'Component':
      return { ...base, kind: KINDS[item.entityType]!, subject: record?.name ?? 'A record', link: recordLink, path: recordPath };
    case 'KnowledgeEntry':
      return { ...base, kind: KINDS[item.entityType]!, subject: item.subject ?? 'A knowledge entry', link: item.subjectKey ? ['/knowledge', item.subjectKey] : recordLink, path: where };
    case 'SecretValue':
    case 'Review':
      return { ...base, kind: record?.kind === 'component' ? 'Component' : 'System', subject: item.subject ?? record?.name ?? 'A record', link: recordLink, path: item.subject ? where : recordPath };
    case 'User':
      return { ...base, kind: KINDS['User']!, subject: item.subject ?? 'An account', link: item.subjectKey ? ['/admin/users', item.subjectKey] : null, path: null };
    case 'Setting': {
      const page = SETTING_PAGES[item.subjectKey ?? ''] ?? { kind: 'Settings', link: '/admin/settings' };
      return { ...base, kind: page.kind, subject: item.subject ?? page.kind, link: [page.link], path: null };
    }
    case 'Template':
      return { ...base, kind: KINDS['Template']!, subject: item.subject ?? 'A template', link: item.subjectKey ? ['/admin/templates', item.subjectKey] : null, path: null };
    case 'TemplateDraft':
      return { ...base, event: 'Discarded the draft', kind: KINDS['Template']!, subject: item.subject ?? 'A template', link: item.subjectKey ? ['/admin/templates', item.subjectKey] : null, path: null };
    case 'LookupValue':
      return { ...base, kind: KINDS['LookupValue']!, subject: item.subject ?? 'A lookup list', link: item.subjectKey && LIST_SLUGS[item.subjectKey] ? ['/admin/lookups', LIST_SLUGS[item.subjectKey]!] : null, path: null };
    default:
      return { ...base, kind: KINDS[item.entityType] ?? item.entityType, subject: item.subject ?? record?.name ?? '', link: record ? recordLink : null, path: record && item.subject ? where : null };
  }
}

/** The changes under the reader's days, newest first: "Today", "Yesterday", then "Friday, October 2". */
export function activityDays(items: readonly UserActivity[], now: Date): ActivityDay[] {
  const days: ActivityDay[] = [];
  for (const item of items) {
    const at = new Date(item.at);
    const day = dayOf(at);
    const before = daysBefore(at, now);
    if (days.at(-1)?.day !== day) {
      days.push({ day, heading: before === 0 ? 'Today' : before === 1 ? 'Yesterday' : headingFormat.format(at), rows: [] });
    }

    (days.at(-1)!.rows as ActivityRow[]).push(activityRow(item));
  }

  return days;
}

/** The reader's time zone as the panel's foot says it: "Central", from "Central Time". */
export function zoneWords(): string {
  const zone = new Intl.DateTimeFormat('en-US', { timeZoneName: 'longGeneric' }).formatToParts(new Date()).find((part) => part.type === 'timeZoneName')?.value ?? '';
  return zone.replace(/ Time$/, '');
}
