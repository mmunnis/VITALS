import type { AuditAccountRef, AuditRecordRef, AuditSave, AuditSaveEvent } from '../api/types';

/**
 * One save as both logs list it (the audit history spec, 3.1 and 3.2; the samples' shape): its time, the lamp on the
 * spine, what happened in a sentence, what it was about, and who. Worked out from the save's events and the records and
 * accounts the page of saves names. Both logs show names, never "you" (choice 14).
 */

/** The lamp on the spine: what kind of thing happened. */
export type Mark = 'create' | 'update' | 'reveal' | 'review' | 'archive' | 'export' | 'in' | 'out' | 'fail' | 'prune';

/** A run of words; names of things that are codes (a file, a secret, a host) are in the mono face. */
export interface Part {
  readonly text: string;
  readonly mono?: boolean;
}

/** What a save was about, under its sentence: a kind or an area, a name (a link while it exists), a few words. */
export interface MetaPart {
  readonly kind: 'tag' | 'area' | 'text' | 'link' | 'sep' | 'archived' | 'typed';
  readonly text: string;
  readonly link?: readonly string[];
}

/** Who made a save: a person, VITALS on its own, or nobody (a user name no account has). */
export interface Who {
  readonly kind: 'person' | 'vitals' | 'nobody';
  readonly initials: string;
  readonly name: string;
  readonly sub: string | null;
}

/** What a page of saves knows: whose history it is (none for the Audit log), and the records and accounts it names. */
export interface SaveContext {
  readonly mode: 'history' | 'log';
  readonly recordId: string | null;
  readonly records: ReadonlyMap<string, AuditRecordRef>;
  readonly accounts: ReadonlyMap<string, AuditAccountRef>;
}

export interface SaveView {
  /** Unique on the page: the moment and the author. */
  readonly key: string;
  readonly at: string;
  /** The local day ("2026-10-10") and time ("14:07"). */
  readonly day: string;
  readonly time: string;
  readonly mark: Mark;
  readonly summary: readonly Part[];
  readonly meta: readonly MetaPart[];
  readonly who: Who;
  readonly save: AuditSave;
}

export const SIGN_IN_ACTIONS: readonly string[] = ['signIn', 'signOut', 'wrongPassword', 'lockout', 'signInRefused'];

/** A context from a page of saves. */
export function contextOf(page: { readonly records: readonly AuditRecordRef[]; readonly accounts: readonly AuditAccountRef[] }, recordId: string | null): SaveContext {
  return {
    mode: recordId ? 'history' : 'log',
    recordId,
    records: new Map(page.records.map((r) => [r.id, r])),
    accounts: new Map(page.accounts.map((a) => [a.id, a])),
  };
}

/** A recorded value: a pair's new value (its old one, for something removed), or the value itself. */
export function valueOf(changes: Readonly<Record<string, unknown>>, key: string): unknown {
  const value = changes[key];
  if (value !== null && typeof value === 'object' && !Array.isArray(value) && ('new' in value || 'old' in value)) {
    const pair = value as { new?: unknown; old?: unknown };
    return pair.new ?? pair.old;
  }

  return value;
}

/** A recorded value as text, or null. */
export function textOf(changes: Readonly<Record<string, unknown>>, key: string): string | null {
  const value = valueOf(changes, key);
  return typeof value === 'string' && value.length > 0 ? value : typeof value === 'number' ? String(value) : null;
}

/** "Long description and Servers"; "Long description, Servers and 4 more" past three. */
export function listed(names: readonly string[], noun = 'more'): string {
  if (names.length <= 1) {
    return names[0] ?? '';
  }

  if (names.length <= 3) {
    return `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`;
  }

  return `${names.slice(0, 2).join(', ')} and ${names.length - 2} ${noun}`;
}

/** "the 4th". */
export function ordinal(n: number): string {
  const tens = n % 100;
  const suffix = tens >= 11 && tens <= 13 ? 'th' : n % 10 === 1 ? 'st' : n % 10 === 2 ? 'nd' : n % 10 === 3 ? 'rd' : 'th';
  return `${n}${suffix}`;
}

export function plural(n: number, one: string, many = `${one}s`): string {
  return `${n.toLocaleString('en-US')} ${n === 1 ? one : many}`;
}

/** Up to two initials of a name: "Dana Whitfield" → "DW". */
export function initials(name: string): string {
  const words = name.split(/\s+/).filter((w) => /[\p{L}\p{N}]/u.test(w));
  return ((words[0]?.[0] ?? '?') + (words.length > 1 ? (words.at(-1)?.[0] ?? '') : '')).toUpperCase();
}

const pad = (n: number) => String(n).padStart(2, '0');

/** The local day of a moment: "2026-10-10". */
export function localDay(moment: string | Date): string {
  const d = typeof moment === 'string' ? new Date(moment) : moment;
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

/** The local time of a moment, 24-hour: "14:07", or with seconds "14:07:22". */
export function localTime(moment: string, seconds = false): string {
  const d = new Date(moment);
  return `${pad(d.getHours())}:${pad(d.getMinutes())}${seconds ? `:${pad(d.getSeconds())}` : ''}`;
}

/** The record's page: a system's or a component's. */
export function recordLink(record: AuditRecordRef, history = false): readonly string[] {
  return [record.kind === 'system' ? '/systems' : '/components', record.id, ...(history ? ['history'] : [])];
}

/** Each event's record, as the page names it. */
function recordOf(ctx: SaveContext, id: string | null | undefined): AuditRecordRef | null {
  return id ? (ctx.records.get(id) ?? null) : null;
}

/** "Rich text", "List of servers": what a field holds, in a word or two. */
const TYPE_WORDS: Readonly<Record<string, string>> = {
  text: 'Text',
  richText: 'Rich text',
  number: 'Number',
  date: 'Date',
  checkbox: 'Yes or no',
  url: 'Web address',
  hostName: 'Host name',
  ipAddress: 'IP address',
  recordLink: 'Link to a record',
  externalReference: 'Reference',
  attachment: 'File',
  secret: 'Secret',
  certificate: 'Certificate',
  contact: 'Contact',
  server: 'Server',
  table: 'Table',
};

const ITEM_WORDS: Readonly<Record<string, string>> = {
  server: 'servers',
  contact: 'contacts',
  secret: 'secrets',
  certificate: 'certificates',
  hostName: 'host names',
  ipAddress: 'IP addresses',
  text: 'entries',
  url: 'addresses',
  attachment: 'files',
  recordLink: 'links',
};

export function typeWords(type: string, settings?: Readonly<Record<string, unknown>> | null): string {
  if (type === 'list') {
    const item = typeof settings?.['itemType'] === 'string' ? (settings['itemType'] as string) : '';
    return `List of ${ITEM_WORDS[item] ?? 'items'}`;
  }

  return TYPE_WORDS[type] ?? 'Value';
}

/** What a system's or component's own columns are called on its page. */
export const RECORD_COLUMNS: Readonly<Record<string, string>> = {
  name: 'Name',
  shortDescription: 'Description',
  aliases: 'Also known as',
  typeCode: 'Type',
  classCode: 'Class',
  ownerName: 'Owner',
  ownerEmail: 'Owner’s email',
  parentComponentId: 'Part of',
  sortOrder: 'Position',
  nextReviewDue: 'Next review due',
  lastReviewedAt: 'Last reviewed',
};

/** Why a sign-in was refused, after "refused:". */
export const REFUSALS: Readonly<Record<string, string>> = {
  noAccount: 'no account has this email',
  deactivated: 'the account is deactivated',
  linkedElsewhere: 'linked to a different Microsoft account',
  notInGroup: 'not in an allowed group',
  tooManyGroups: 'in too many groups to check',
  otherTenant: 'an account from another organization',
  passwordsOff: 'only Administrators keep a password while sign-in is SSO only',
};

const EXPORT_FORMATS: Readonly<Record<string, string>> = { pdf: 'a PDF', docx: 'a Word document', word: 'a Word document', md: 'Markdown', markdown: 'Markdown', html: 'a web page', json: 'JSON' };

export function exportFormat(format: string | null): string {
  return (format && EXPORT_FORMATS[format.toLowerCase()]) ?? format ?? 'a file';
}

/** The record's own field labels and section, from the event (the server reads them from the template version in force). */
export function fieldNames(event: AuditSaveEvent): string[] {
  const changes = event.changes as Readonly<Record<string, unknown>>;
  const columns = Object.keys(changes).filter((key) => key in RECORD_COLUMNS && key !== 'sortOrder' && key !== 'lastReviewedAt' && key !== 'nextReviewDue').map((key) => RECORD_COLUMNS[key]!);
  return [...columns, ...event.fields.map((f) => f.label)];
}

/** Who made a save. */
export function whoOf(save: AuditSave, ctx: SaveContext): Who {
  const first = save.events[0];
  if (!save.userId) {
    if (first?.entityType === 'SignIn') {
      return { kind: 'nobody', initials: '?', name: 'No account', sub: null };
    }

    return { kind: 'vitals', initials: 'V', name: 'VITALS', sub: first?.action === 'prune' ? 'daily clean-up' : null };
  }

  const account = ctx.accounts.get(save.userId);
  const name = account?.displayName ?? save.userName;
  return { kind: 'person', initials: initials(name), name, sub: account?.userName ?? null };
}

/** The lamp for a save. */
export function markOf(save: AuditSave): Mark {
  const e = save.events[0]!;
  switch (e.action) {
    case 'signIn':
      return 'in';
    case 'signOut':
      return 'out';
    case 'wrongPassword':
    case 'lockout':
    case 'signInRefused':
      return 'fail';
    case 'prune':
      return 'prune';
    case 'reveal':
      return 'reveal';
    case 'review':
      return 'review';
    case 'archive':
      return 'archive';
    case 'export':
      return 'export';
    case 'create':
      return 'create';
    case 'publish':
      return 'create';
    default:
      return e.entityType === 'LookupValue' && save.events.every((x) => x.action === 'create') ? 'create' : 'update';
  }
}

/** A save, as both logs list it. */
export function viewOf(save: AuditSave, ctx: SaveContext): SaveView {
  const { summary, meta } = describe(save, ctx);
  return {
    key: `${save.at}|${save.userId ?? ''}|${save.userName}`,
    at: save.at,
    day: localDay(save.at),
    time: localTime(save.at),
    mark: markOf(save),
    summary,
    meta,
    who: whoOf(save, ctx),
    save,
  };
}

function describe(save: AuditSave, ctx: SaveContext): { summary: Part[]; meta: MetaPart[] } {
  const e = save.events[0]!;
  const changes = e.changes as Readonly<Record<string, unknown>>;
  if (SIGN_IN_ACTIONS.includes(e.action) || e.action === 'prune') {
    return signIn(e, changes, ctx);
  }

  if (e.entityType === 'AuditLog') {
    return { summary: [{ text: 'Downloaded the audit log as CSV' }], meta: [{ kind: 'area', text: 'Exports' }, { kind: 'text', text: 'Audit log' }] };
  }

  if (e.entityType === 'BulkExport') {
    const format = textOf(changes, 'format');
    return {
      summary: [{ text: e.action === 'export' ? `Downloaded the bulk export of every system${format ? ` as ${exportFormat(format)}` : ''}` : `Asked for a bulk export of every system${format ? ` as ${exportFormat(format)}` : ''}` }],
      meta: [{ kind: 'area', text: 'Exports' }, { kind: 'text', text: 'Every system' }],
    };
  }

  switch (e.area) {
    case 'users':
      return users(save, e, changes, ctx);
    case 'settings':
      return settings(save);
    case 'lookups':
      return lookups(save, e);
    case 'templates':
      return templates(save, e, changes);
    default:
      return record(save, e, changes, ctx);
  }
}

/** Sign-in activity and the clean-up. */
function signIn(e: AuditSaveEvent, changes: Readonly<Record<string, unknown>>, ctx: SaveContext): { summary: Part[]; meta: MetaPart[] } {
  const area: MetaPart = { kind: 'area', text: 'Sign-in' };
  const account = e.entityType === 'User' ? ctx.accounts.get(e.entityId) : undefined;
  const who: MetaPart[] = account
    ? [{ kind: 'link', text: account.displayName, link: ['/admin/users', account.userName] }]
    : e.entityType === 'User'
      ? [{ kind: 'text', text: e.what }]
      : [];
  const microsoft = changes['with'] === 'microsoft';
  switch (e.action) {
    case 'signIn':
      return {
        summary: [{ text: microsoft ? 'Signed in with Microsoft' : changes['mode'] === 'sso' ? 'Signed in with a password while sign-in is SSO only' : 'Signed in with a password' }],
        meta: [area, ...who],
      };
    case 'signOut':
      return { summary: [{ text: 'Signed out' }], meta: [area, ...who] };
    case 'wrongPassword': {
      if (typeof changes['typed'] === 'string') {
        return { summary: [{ text: 'Wrong password for an unknown user name' }], meta: [area, { kind: 'text', text: 'Typed' }, { kind: 'typed', text: e.what.replace(/ \(.*$/, '') }] };
      }

      const failures = typeof changes['failures'] === 'number' ? changes['failures'] : null;
      return {
        summary: [{ text: changes['empty'] ? 'Sign-in without a password' : 'Wrong password' }],
        meta: [area, ...who, ...(failures && failures > 1 ? [{ kind: 'text' as const, text: `the ${ordinal(failures)} in a row` }] : [])],
      };
    }

    case 'lockout':
      return {
        summary: [{ text: changes['already'] ? 'Tried to sign in while locked out' : `Locked out after ${changes['failures'] ?? 5} wrong passwords` }],
        meta: [area, ...who],
      };
    case 'signInRefused': {
      const reason = REFUSALS[String(changes['reason'])] ?? 'refused';
      const email = typeof changes['email'] === 'string' ? changes['email'] : null;
      return {
        summary: [{ text: `${microsoft ? 'Microsoft' : 'Password'} sign-in refused: ${reason}` }],
        meta: [area, ...(who.length > 0 ? who : email ? [{ kind: 'text' as const, text: email }] : [{ kind: 'text' as const, text: 'No account' }])],
      };
    }

    default: {
      const removed = typeof changes['removed'] === 'number' ? changes['removed'] : 0;
      const days = typeof changes['days'] === 'number' ? changes['days'] : null;
      return {
        summary: [{ text: `Removed ${plural(removed, 'sign-in event')}${days ? ` older than ${plural(days, 'day')}` : ''}` }],
        meta: [area, { kind: 'text', text: 'Daily clean-up' }],
      };
    }
  }
}

/** An account and its roles. */
function users(save: AuditSave, e: AuditSaveEvent, changes: Readonly<Record<string, unknown>>, ctx: SaveContext): { summary: Part[]; meta: MetaPart[] } {
  const accountId = e.entityId.split('/')[0]!;
  const account = ctx.accounts.get(accountId);
  const name = account?.displayName ?? e.what;
  const meta: MetaPart[] = [{ kind: 'area', text: 'Users and roles' }, account ? { kind: 'link', text: name, link: ['/admin/users', account.userName] } : { kind: 'text', text: name }];
  const roles = save.events.filter((x) => x.entityType === 'UserRole');
  const added = roles.filter((x) => x.action === 'create').map((x) => textOf(x.changes as Record<string, unknown>, 'role')).filter((r): r is string => !!r);
  let text: string;
  if (e.action === 'create' && e.entityType === 'User') {
    text = `Created ${name}’s account`;
  } else if (e.action === 'passwordReset') {
    text = `Reset ${name}’s password`;
  } else if (e.action === 'link') {
    text = `Linked ${name}’s account to Microsoft`;
  } else if (e.action === 'unlink') {
    text = `Unlinked ${name}’s account from Microsoft`;
  } else if (e.entityType === 'User' && changes['isActive'] && typeof changes['isActive'] === 'object') {
    text = (changes['isActive'] as { new?: unknown }).new ? `Reactivated ${name}’s account` : `Deactivated ${name}’s account`;
  } else if (added.length > 0) {
    text = `Changed ${name}’s role to ${highest(added)}`;
  } else if (roles.length > 0) {
    text = `Changed ${name}’s roles`;
  } else if (changes['password']) {
    text = `Changed ${name}’s password`;
  } else {
    text = `Changed ${name}’s account`;
  }

  return { summary: [{ text }], meta };
}

const ROLES = ['Reader', 'Editor', 'Administrator'];

export function highest(roles: readonly string[]): string {
  return [...roles].sort((a, b) => ROLES.indexOf(b) - ROLES.indexOf(a))[0] ?? 'no role';
}

/** Settings pages: the general Settings, the export theme, reminders, sign-in. */
export function settingsPage(key: string): { readonly name: string; readonly link: string } {
  if (key.startsWith('ExportTheme')) {
    return { name: 'Export theme', link: '/admin/export-theme' };
  }

  if (key.startsWith('Reminders')) {
    return { name: 'Reminder settings', link: '/admin/reminders' };
  }

  if (key.startsWith('SignIn') && key !== 'SignInRetentionDays') {
    return { name: 'Sign-in', link: '/admin/sign-in' };
  }

  return { name: 'Settings', link: '/admin/settings' };
}

function settings(save: AuditSave): { summary: Part[]; meta: MetaPart[] } {
  const names = [...new Set(save.events.map((x) => x.what))];
  const page = settingsPage(save.events[0]!.entityId);
  return { summary: [{ text: `Changed ${listed(names)}` }], meta: [{ kind: 'area', text: 'Settings' }, { kind: 'link', text: page.name, link: [page.link] }] };
}

/** Lookup lists by their category: the name and the Lookups page's slug. */
export const LOOKUP_LISTS: Readonly<Record<string, { readonly name: string; readonly slug: string }>> = {
  SystemType: { name: 'System types', slug: 'system-types' },
  SystemClass: { name: 'System classes', slug: 'system-classes' },
  Environment: { name: 'Environments', slug: 'environments' },
  LinkType: { name: 'Link types', slug: 'link-types' },
};

function lookups(save: AuditSave, e: AuditSaveEvent): { summary: Part[]; meta: MetaPart[] } {
  const [category, label] = e.what.includes(': ') ? [e.what.slice(0, e.what.indexOf(': ')), e.what.slice(e.what.indexOf(': ') + 2)] : [e.what, ''];
  const list = Object.values(LOOKUP_LISTS).find((l) => l.name === category);
  const code = textOf(e.changes as Record<string, unknown>, 'code');
  const meta: MetaPart[] = [{ kind: 'area', text: 'Lookups' }, list ? { kind: 'link', text: list.name, link: ['/admin/lookups', list.slug] } : { kind: 'text', text: category }];
  if (save.events.length > 1) {
    return { summary: [{ text: `Changed ${plural(save.events.length, 'value')} in ${category}` }], meta };
  }

  const changes = e.changes as Readonly<Record<string, unknown>>;
  const text =
    e.action === 'create' ? `Added ${label} to ${category}`
    : e.action === 'delete' ? `Removed ${label} from ${category}`
    : Object.keys(changes).filter((key) => key !== 'code').join() === 'label' ? `Renamed a value in ${category}`
    : `Changed ${label} in ${category}`;
  return { summary: [{ text }], meta: [...meta, ...(code ? [{ kind: 'text' as const, text: code }] : [])] };
}

function templates(save: AuditSave, e: AuditSaveEvent, changes: Readonly<Record<string, unknown>>): { summary: Part[]; meta: MetaPart[] } {
  const name = e.what.replace(/ v\d+$/, '');
  const id = e.entityId.split('/')[0]!;
  const meta: MetaPart[] = [{ kind: 'area', text: 'Templates' }, { kind: 'link', text: name, link: ['/admin/templates', id] }];
  const published = save.events.find((x) => x.entityType === 'Template' && x.action === 'publish');
  if (published) {
    const version = (published.changes as Record<string, { new?: unknown }>)['currentVersion']?.new;
    return { summary: [{ text: `Published ${name}${typeof version === 'number' ? ` v${version}` : ''}` }], meta };
  }

  const text =
    e.entityType === 'TemplateDraft' ? `Discarded the draft of ${name}`
    : e.action === 'create' ? `Created the template ${name}`
    : e.action === 'archive' ? `Archived the template ${name}`
    : e.action === 'restore' ? `Restored the template ${name}`
    : 'name' in changes ? `Renamed the template ${name}`
    : `Changed the template ${name}`;
  return { summary: [{ text }], meta };
}

/** A system, a component, or what hangs off one. */
function record(save: AuditSave, e: AuditSaveEvent, changes: Readonly<Record<string, unknown>>, ctx: SaveContext): { summary: Part[]; meta: MetaPart[] } {
  const subject = recordOf(ctx, e.recordId);
  const own = ctx.mode === 'history' && e.recordId === ctx.recordId;
  const name = subject?.name ?? e.what;
  // Where the record is said: its name in its own history, a link anywhere else; in the Audit log, after the area.
  const place: MetaPart[] =
    ctx.mode === 'log'
      ? [{ kind: 'area', text: 'Records' }, subject ? { kind: 'link', text: subject.name, link: recordLink(subject, true) } : { kind: 'text', text: name }]
      : [];
  const kindTag = (text: string): MetaPart[] => (ctx.mode === 'history' ? [{ kind: 'tag', text }] : []);
  const on = (): MetaPart[] => {
    if (ctx.mode === 'log' || own || !subject) {
      return [];
    }

    return [{ kind: 'text', text: 'on' }, { kind: 'link', text: subject.name, link: recordLink(subject) }];
  };

  switch (e.entityType) {
    case 'System':
    case 'Component': {
      const kind = e.entityType === 'System' ? 'System' : 'Component';
      const nameMeta: MetaPart[] =
        ctx.mode === 'log' ? place
        : own ? (subject?.kind === 'component' && subject.systemName ? [{ kind: 'text', text: `of ${subject.systemName}` }] : [{ kind: 'text', text: name }])
        : subject ? [{ kind: 'link', text: subject.name, link: recordLink(subject) }]
        : [{ kind: 'text', text: name }];
      const tags = (...more: MetaPart[]): MetaPart[] => [...kindTag(kind), ...nameMeta, ...more];
      const template = e.template;
      switch (e.action) {
        case 'create':
          return { summary: [{ text: `Created ${name}` }], meta: tags(...(template ? [sep(), { kind: 'text' as const, text: `${template.name} v${template.version}` }] : [])) };
        case 'upgradeTemplate':
          return {
            summary: [{ text: `Upgraded the template to ${template?.name ?? 'its newest version'}${template ? ` v${template.version}` : ''}` }],
            meta: tags(...(template?.fromVersion ? [sep(), { kind: 'text' as const, text: `from v${template.fromVersion}` }] : [])),
          };
        case 'archive':
          return { summary: [{ text: `Archived ${name}` }], meta: tags(...(subject?.isArchived ? [{ kind: 'archived' as const, text: 'Archived' }] : [])) };
        case 'restore':
          return { summary: [{ text: `Restored ${name}` }], meta: tags() };
        case 'review': {
          const due = textOf(changes, 'nextReviewDue');
          return { summary: [{ text: `Marked ${name} reviewed` }], meta: [...(ctx.mode === 'history' ? [{ kind: 'tag' as const, text: 'Review' }] : place), ...(due ? [{ kind: 'text' as const, text: `next due ${formatDayOf(due)}` }] : [])] };
        }

        case 'export': {
          const onCall = changes['summary'] === 'on-call';
          const format = exportFormat(textOf(changes, 'format'));
          return {
            summary: [{ text: onCall ? `Exported ${ctx.mode === 'log' ? `${name}’s` : 'the'} on-call summary as ${format}` : `Exported ${name} as ${format}` }],
            meta: ctx.mode === 'log' ? [{ kind: 'area', text: 'Exports' }, ...(subject ? [{ kind: 'link' as const, text: subject.name, link: recordLink(subject, true) }] : [{ kind: 'text' as const, text: name }])] : [{ kind: 'tag', text: 'Export' }, ...nameMeta],
          };
        }

        default: {
          const names = fieldNames(e);
          const moved = names.length === 0 && ('parentComponentId' in changes || 'sortOrder' in changes);
          const count = names.length;
          return {
            summary: [{ text: moved ? `Moved ${name}` : count === 0 ? `Changed ${name}` : `Changed ${listed(names)}` }],
            meta: tags(...(count > 0 ? [sep(), { kind: 'text' as const, text: plural(count, 'field') }] : [])),
          };
        }
      }
    }

    case 'KnowledgeEntry': {
      const verb = e.action === 'create' ? 'Added' : e.action === 'delete' ? 'Deleted' : 'Changed';
      return { summary: [{ text: `${verb} ${e.what}` }], meta: [...kindTag('Knowledge entry'), ...on(), ...place, ...(ctx.mode === 'log' ? [{ kind: 'text' as const, text: 'Knowledge entry' }] : [])] };
    }

    case 'Attachment': {
      const verb = e.action === 'create' ? 'Added' : e.action === 'delete' ? 'Deleted' : 'Changed';
      const where: MetaPart[] = ctx.mode === 'history' ? (own ? [{ kind: 'text', text: 'Attachments' }] : on()) : [...place, { kind: 'text', text: 'Attachment' }];
      return { summary: [{ text: `${verb} ` }, { text: e.what, mono: true }], meta: [...kindTag('Attachment'), ...where] };
    }

    case 'Link': {
      const from = recordOf(ctx, textOf(changes, 'fromRecordId'));
      const to = recordOf(ctx, textOf(changes, 'toRecordId'));
      const fromName = from?.name ?? 'a record';
      const toName = to?.name ?? 'a record';
      const verb = e.action === 'create' ? `Linked ${fromName} to ${toName}` : e.action === 'delete' ? `Removed the link from ${fromName} to ${toName}` : `Changed the link from ${fromName} to ${toName}`;
      const ends: MetaPart[] = [];
      if (ctx.mode === 'history') {
        if (to && to.id === ctx.recordId) {
          ends.push({ kind: 'text', text: `to ${to.name}, from` }, ...(from ? [{ kind: 'link' as const, text: from.name, link: recordLink(from) }] : [{ kind: 'text' as const, text: fromName }]));
        } else {
          ends.push({ kind: 'text', text: 'from' }, ...(from ? (from.id === ctx.recordId ? [{ kind: 'text' as const, text: from.name }] : [{ kind: 'link' as const, text: from.name, link: recordLink(from) }]) : [{ kind: 'text' as const, text: fromName }]));
        }
      }

      return { summary: [{ text: verb }], meta: [...kindTag('Link'), ...ends, ...place, ...(ctx.mode === 'log' ? [{ kind: 'text' as const, text: 'Link' }] : [])] };
    }

    case 'Review':
      return { summary: [{ text: `Marked ${name} reviewed` }], meta: [...kindTag('Review'), ...on(), ...place] };
    case 'SecretValue': {
      const verb = e.action === 'reveal' ? 'Viewed' : e.action === 'create' ? 'Set' : e.action === 'delete' ? 'Cleared' : 'Replaced';
      const field = e.fields[0];
      const path = field ? [field.section, field.label].filter(Boolean).join(' › ') : '';
      return {
        summary: [{ text: `${verb} the value of ` }, { text: e.what, mono: !/\s/.test(e.what) }],
        meta: ctx.mode === 'history' ? [{ kind: 'tag', text: 'Secret' }, ...(path ? [{ kind: 'text' as const, text: path }] : []), ...on()] : [...place, { kind: 'text', text: 'Secret' }],
      };
    }

    case 'ReminderAcknowledgement':
      return { summary: [{ text: `Acknowledged a reminder on ${name}` }], meta: [...kindTag('Reminder'), ...on(), ...place] };
    default:
      return { summary: [{ text: `Changed ${e.what}` }], meta: place };
  }
}

function sep(): MetaPart {
  return { kind: 'sep', text: '·' };
}

const dayFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric', timeZone: 'UTC' });

/** A calendar day ("2027-01-06") as "Jan 6, 2027". */
export function formatDayOf(day: string): string {
  const [y, m, d] = day.slice(0, 10).split('-').map(Number);
  return y && m && d ? dayFormat.format(new Date(Date.UTC(y, m - 1, d))) : day;
}
