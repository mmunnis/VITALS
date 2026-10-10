import type { AuditField, AuditSave, AuditSaveEvent } from '../api/types';
import { type Piece, diffWords, sharesWords } from './word-diff';
import {
  type Part,
  REFUSALS,
  RECORD_COLUMNS,
  type SaveContext,
  formatDayOf,
  highest,
  listed,
  localTime,
  ordinal,
  plural,
  recordLink,
  settingsPage,
  textOf,
  typeWords,
  valueOf,
  whoOf,
} from './save-view';

/**
 * What an opened save shows (the audit history spec, 3.1 and 3.2): a head line, then a ledger of each changed field by
 * its label, before and after; a sentence for an action (archive, review, a file, a link, a reveal); or a few facts
 * (sign-in activity, an export, the clean-up). Values are plain text here; the components mark words and copy them.
 */

/** A value in the ledger: its text (what Copy copies), how it reads, and words marked against the other side. */
export interface LedgerValue {
  readonly text: string;
  readonly shown?: string;
  readonly pieces?: readonly Piece[];
  readonly mono?: boolean;
  readonly html?: string;
  readonly sub?: string;
  /** A role, drawn as its ladder: 1 Reader, 2 Editor, 3 Administrator. */
  readonly ladder?: number;
}

export interface RowsCell {
  readonly text: string;
  readonly old?: string;
  readonly mono?: boolean;
  readonly same?: boolean;
}

export interface RowsLine {
  readonly change: 'add' | 'chg' | 'del';
  readonly cells: readonly RowsCell[];
  readonly copy: string;
}

/** A list or table: the rows added, changed and removed, and the ones that didn't change. */
export interface RowsChange {
  readonly columns: readonly { readonly key: string; readonly label: string }[];
  readonly lines: readonly RowsLine[];
  readonly unchanged: readonly string[];
  readonly noun: string;
  readonly nouns: string;
}

export type LedgerRow =
  | { readonly kind: 'short'; readonly path: string | null; readonly name: readonly Part[]; readonly type: string; readonly old: LedgerValue | string; readonly new: LedgerValue | string }
  | { readonly kind: 'given'; readonly path: string | null; readonly name: readonly Part[]; readonly type: string; readonly value: LedgerValue }
  | { readonly kind: 'rich'; readonly path: string | null; readonly name: readonly Part[]; readonly type: string; readonly old: string; readonly new: string; readonly html: boolean; readonly id: string }
  | { readonly kind: 'rows'; readonly path: string | null; readonly name: readonly Part[]; readonly type: string; readonly rows: RowsChange }
  | { readonly kind: 'sealed'; readonly path: string | null; readonly name: readonly Part[]; readonly type: string; readonly chip: 'add' | 'mod' | 'del'; readonly chipText: string; readonly note: string }
  | { readonly kind: 'version'; readonly template: string; readonly from: number; readonly to: number };

export interface Fact {
  readonly label: string;
  readonly value: readonly Part[];
  readonly small?: string;
  readonly bad?: boolean;
  readonly span?: 2 | 3;
  readonly copy?: string;
  readonly method?: 'microsoft' | 'password';
  readonly link?: readonly string[];
  readonly typed?: boolean;
  readonly userAgent?: string;
}

/** A sentence: words, some bold (a name), some links. */
export interface SayPart {
  readonly text: string;
  readonly bold?: boolean;
  readonly mono?: boolean;
  readonly link?: readonly string[];
}

export type DetailBlock =
  | { readonly kind: 'ledger'; readonly created: boolean; readonly caption: string; readonly rows: readonly LedgerRow[] }
  | { readonly kind: 'say'; readonly lines: readonly (readonly SayPart[])[]; readonly note: string | null }
  | { readonly kind: 'facts'; readonly facts: readonly Fact[] }
  | { readonly kind: 'help'; readonly text: string };

export interface DetailModel {
  readonly head: readonly string[];
  readonly end: { readonly text: string; readonly link: readonly string[] } | null;
  readonly blocks: readonly DetailBlock[];
}

/** Looks up a lookup's label by its list and code (the record page's lookups), or says the code. */
export type LookupLabel = (category: string, code: string) => string;

type Json = Readonly<Record<string, unknown>>;

const BOOKKEEPING = new Set(['id', 'templateId', 'templateVersion', 'isArchived', 'archiveBatchId', 'lastReviewedBy', 'systemId', 'document', 'kind', 'discriminator']);

function asObject(value: unknown): Json | null {
  return value !== null && typeof value === 'object' && !Array.isArray(value) ? (value as Json) : null;
}

function pairOf(changes: Json, key: string): { readonly old: unknown; readonly new: unknown; readonly hasOld: boolean; readonly hasNew: boolean } {
  const pair = asObject(changes[key]) ?? {};
  return { old: pair['old'], new: pair['new'], hasOld: 'old' in pair, hasNew: 'new' in pair };
}

const MONO = /^[^\s]*[\d_./:@-][^\s]*$/;

/** A value of a field type as text. */
export function plainOf(value: unknown, type: string, label: LookupLabel): string {
  if (value === null || value === undefined || value === '') {
    return '';
  }

  if (typeof value === 'string') {
    if (type === 'date' && /^\d{4}-\d{2}-\d{2}/.test(value)) {
      return formatDayOf(value);
    }

    if (type === 'richText') {
      return textOfHtml(value);
    }

    return value;
  }

  if (typeof value === 'number') {
    return value.toLocaleString('en-US');
  }

  if (typeof value === 'boolean') {
    return value ? 'Yes' : 'No';
  }

  if (Array.isArray(value)) {
    return value.map((item) => plainOf(item, type === 'list' ? 'text' : type, label)).filter(Boolean).join(', ');
  }

  const object = value as Json;
  for (const key of ['name', 'subject', 'host', 'id', 'title', 'label']) {
    if (typeof object[key] === 'string' && object[key]) {
      return object[key] as string;
    }
  }

  if (typeof object['environment'] === 'string') {
    return label('Environment', object['environment']);
  }

  return JSON.stringify(value);
}

/** Rich text as plain text: paragraphs on their own lines. */
export function textOfHtml(html: string): string {
  const doc = new DOMParser().parseFromString(html.replace(/<\/(p|li|h[1-6]|div|pre|blockquote)>|<br\s*\/?>/gi, '$&\n'), 'text/html');
  return (doc.body.textContent ?? '').replace(/\n{3,}/g, '\n\n').trim();
}

/** A short value, marked against the other side when they share words (choice 3). */
function ledgerValue(value: unknown, other: unknown, type: string, label: LookupLabel, side: 'old' | 'new'): LedgerValue {
  const text = plainOf(value, type, label);
  const otherText = plainOf(other, type, label);
  const mono = ['hostName', 'ipAddress', 'url'].includes(type) || (type === 'text' && MONO.test(text));
  if (type === 'text' && !mono && text && otherText && text !== otherText) {
    const pieces = diffWords(side === 'old' ? text : otherText, side === 'old' ? otherText : text);
    if (sharesWords(pieces)) {
      return { text, pieces: pieces.filter((p) => p.kind === 'same' || (side === 'old' ? p.kind === 'del' : p.kind === 'add')) };
    }
  }

  return { text: typeof value === 'number' ? String(value) : typeof value === 'string' ? value : text, shown: text, mono };
}

/** The item types of lists, by the columns a change of rows shows. */
const ITEM_COLUMNS: Readonly<Record<string, readonly { key: string; label: string; mono?: boolean }[]>> = {
  server: [
    { key: 'host', label: 'Host', mono: true },
    { key: 'ips', label: 'IP addresses', mono: true },
    { key: 'role', label: 'Role' },
    { key: 'environment', label: 'Environment' },
  ],
  contact: [
    { key: 'name', label: 'Name' },
    { key: 'role', label: 'Role' },
    { key: 'phone', label: 'Phone', mono: true },
    { key: 'isInternal', label: 'Internal or external' },
  ],
  secret: [
    { key: 'name', label: 'Name', mono: true },
    { key: 'usedBy', label: 'Used by' },
    { key: 'location', label: 'Location' },
    { key: 'owner', label: 'Owner' },
    { key: 'expiresOn', label: 'Expires' },
  ],
  certificate: [
    { key: 'subject', label: 'Subject', mono: true },
    { key: 'issuer', label: 'Issuer' },
    { key: 'thumbprint', label: 'Thumbprint', mono: true },
    { key: 'expiresOn', label: 'Expires' },
  ],
};

const ITEM_NOUNS: Readonly<Record<string, [string, string]>> = {
  server: ['server', 'servers'],
  contact: ['contact', 'contacts'],
  secret: ['secret', 'secrets'],
  certificate: ['certificate', 'certificates'],
};

function cellText(key: string, value: unknown, label: LookupLabel): string {
  if (key === 'environment' && typeof value === 'string') {
    return label('Environment', value);
  }

  if (key === 'isInternal') {
    return value === true ? 'Internal' : value === false ? 'External' : '';
  }

  if (key === 'expiresOn' && typeof value === 'string') {
    return formatDayOf(value);
  }

  if (Array.isArray(value)) {
    return value.map((v) => (typeof v === 'string' ? v : JSON.stringify(v))).join(', ');
  }

  return value === null || value === undefined ? '' : typeof value === 'string' ? value : typeof value === 'boolean' ? (value ? 'Yes' : 'No') : String(value);
}

/** The rows of a list or table, matched by their ids (or their place when they have none). */
export function rowsChange(field: AuditField, before: unknown, after: unknown, label: LookupLabel): RowsChange {
  const settings = (field.settings ?? {}) as Json;
  const single = field.type !== 'list' && field.type !== 'table';
  const itemType = single ? field.type : typeof settings['itemType'] === 'string' ? (settings['itemType'] as string) : 'text';
  const tableColumns = Array.isArray(settings['columns'])
    ? (settings['columns'] as Json[]).filter((c) => typeof c?.['key'] === 'string').map((c) => ({ key: c['key'] as string, label: (c['label'] as string) ?? (c['key'] as string) }))
    : [];
  const columns = field.type === 'table' ? tableColumns : (ITEM_COLUMNS[itemType] ?? [{ key: '', label: 'Value' }]);
  const items = (value: unknown): unknown[] => (single ? (value === null || value === undefined ? [] : [value]) : Array.isArray(value) ? value : []);
  const idOf = (item: unknown, index: number) => (asObject(item) && typeof asObject(item)!['id'] === 'string' ? (asObject(item)!['id'] as string) : typeof item === 'string' ? `v:${item}` : `i:${index}`);
  const old = new Map(items(before).map((item, i) => [idOf(item, i), item]));
  const now = new Map(items(after).map((item, i) => [idOf(item, i), item]));
  const cell = (item: unknown, key: string) => cellText(key, key ? asObject(item)?.[key] : item, label);
  const first = (item: unknown) => cell(item, columns[0]?.key ?? '');
  const copy = (item: unknown) => columns.map((c) => cell(item, c.key)).join('\t');
  const lines: RowsLine[] = [];
  const unchanged: string[] = [];
  for (const [id, item] of now) {
    const was = old.get(id);
    if (was === undefined) {
      lines.push({ change: 'add', cells: columns.map((c) => ({ text: cell(item, c.key), mono: 'mono' in c ? !!c.mono : false })), copy: copy(item) });
    } else if (JSON.stringify(was) !== JSON.stringify(item)) {
      lines.push({
        change: 'chg',
        cells: columns.map((c, i) => {
          const a = cell(was, c.key);
          const b = cell(item, c.key);
          return a === b ? { text: b, same: i > 0, mono: 'mono' in c ? !!c.mono : false } : { text: b, old: a, mono: 'mono' in c ? !!c.mono : false };
        }),
        copy: copy(item),
      });
    } else {
      // A server by its host's first name ("hrapp-p01"), as people say it.
      unchanged.push(itemType === 'server' ? first(item).split('.')[0]! : first(item));
    }
  }

  for (const [id, item] of old) {
    if (!now.has(id)) {
      lines.push({ change: 'del', cells: columns.map((c) => ({ text: cell(item, c.key), mono: 'mono' in c ? !!c.mono : false })), copy: copy(item) });
    }
  }

  // Added first, then changed, then removed, as the sample lists them.
  const order = { add: 0, chg: 1, del: 2 };
  lines.sort((a, b) => order[a.change] - order[b.change]);
  const [noun, nouns] = ITEM_NOUNS[itemType] ?? (field.type === 'table' ? ['row', 'rows'] : ['entry', 'entries']);
  return { columns, lines, unchanged, noun, nouns };
}

/** "1 added, 1 changed, 1 removed". */
export function rowsSummary(rows: RowsChange): string {
  const count = (change: RowsLine['change']) => rows.lines.filter((l) => l.change === change).length;
  return [count('add') ? `${count('add')} added` : '', count('chg') ? `${count('chg')} changed` : '', count('del') ? `${count('del')} removed` : ''].filter(Boolean).join(', ');
}

const COMPOSITE = new Set(['list', 'table', 'secret', 'certificate', 'contact', 'server']);

/** A document field's row in the ledger, by its type. */
function fieldRow(field: AuditField, pair: Json, label: LookupLabel, id: string, created: boolean, versions?: { from: number; to: number }): LedgerRow | null {
  const path = field.section ?? null;
  const name: Part[] = [{ text: field.label }];
  const before = pair['old'];
  const after = pair['new'];
  let type = typeWords(field.type, field.settings as Json | null);
  if (versions) {
    type = !field.inBefore ? `${type} · new in v${versions.to}` : !field.inAfter ? `${type} in v${versions.from} · not in v${versions.to}` : type;
  }

  if (created) {
    if (after === null || after === undefined || after === '' || (Array.isArray(after) && after.length === 0)) {
      return null;
    }

    return field.type === 'richText'
      ? { kind: 'given', path, name, type, value: { text: textOfHtml(after as string), html: after as string } }
      : { kind: 'given', path, name, type, value: { text: plainOf(after, field.type, label), mono: ['hostName', 'ipAddress', 'url'].includes(field.type) } };
  }

  if (field.type === 'richText' || (field.type === 'text' && /\n/.test(`${before ?? ''}${after ?? ''}`))) {
    if (typeof before === 'string' && typeof after === 'string' && before && after) {
      return { kind: 'rich', path, name, type, old: before, new: after, html: field.type === 'richText', id };
    }
  }

  if (COMPOSITE.has(field.type)) {
    const rows = rowsChange(field, before, after, label);
    // One property of one item changed: said as a short row ("svc_harbor_sftp · Expires").
    const changed = rows.lines.filter((l) => l.change === 'chg');
    if (rows.lines.length === 1 && changed.length === 1 && changed[0]!.cells.filter((c) => c.old !== undefined).length === 1 && field.type !== 'table') {
      const index = changed[0]!.cells.findIndex((c) => c.old !== undefined);
      const cell = changed[0]!.cells[index]!;
      const itemName = changed[0]!.cells[0]!.text;
      return {
        kind: 'short',
        path: [path, field.label].filter(Boolean).join(' › '),
        name: [{ text: itemName, mono: true }, { text: ` · ${rows.columns[index]!.label}` }],
        type: rows.columns[index]!.key === 'expiresOn' ? 'Date' : 'Text',
        old: { text: cell.old ?? '' },
        new: { text: cell.text },
      };
    }

    const summary = rowsSummary(rows);
    return { kind: 'rows', path, name, type: summary ? `${type} · ${summary}` : type, rows };
  }

  const absentBefore = versions && !field.inBefore ? `Not in version ${versions.from}` : 'Empty';
  const absentAfter = versions && !field.inAfter ? `Not in version ${versions.to}` : 'Empty';
  const has = (v: unknown) => v !== null && v !== undefined && v !== '';
  return {
    kind: 'short',
    path,
    name,
    type,
    old: has(before) ? ledgerValue(before, after, field.type, label, 'old') : absentBefore,
    new: has(after) ? ledgerValue(after, before, field.type, label, 'new') : absentAfter,
  };
}

/** A record's own column (name, description, type, class, owner) as a row. */
function columnRow(key: string, pair: Json, label: LookupLabel, ctx: SaveContext, created: boolean): LedgerRow | null {
  const name: Part[] = [{ text: RECORD_COLUMNS[key] ?? key }];
  const show = (value: unknown): unknown =>
    key === 'typeCode' && typeof value === 'string' ? label('SystemType', value)
    : key === 'classCode' && typeof value === 'string' ? label('SystemClass', value)
    : key === 'parentComponentId' && typeof value === 'string' ? (ctx.records.get(value)?.name ?? 'Another component')
    : key === 'aliases' && Array.isArray(value) ? value.join(', ')
    : value;
  const type = key === 'nextReviewDue' ? 'date' : 'text';
  const before = show(pair['old']);
  const after = show(pair['new']);
  if (created) {
    return after === null || after === undefined || after === '' ? null : { kind: 'given', path: null, name, type: 'Text', value: { text: plainOf(after, type, label) } };
  }

  const has = (v: unknown) => v !== null && v !== undefined && v !== '';
  return {
    kind: 'short',
    path: null,
    name,
    type: type === 'date' ? 'Date' : 'Text',
    old: has(before) ? ledgerValue(before, after, type, label, 'old') : 'Empty',
    new: has(after) ? ledgerValue(after, before, type, label, 'new') : 'Empty',
  };
}

const SETTING_PATHS: Readonly<Record<string, string>> = {
  OrganizationName: 'Organization',
  DefaultReviewCycleDays: 'Reviews',
  PublicAddress: 'Email links',
  ExpiryReminderWindows: 'Reminders',
  SignInRetentionDays: 'Audit log',
};

function settingValue(key: string, json: unknown): string {
  if (typeof json !== 'string') {
    return '';
  }

  let value: unknown;
  try {
    value = JSON.parse(json);
  } catch {
    return json;
  }

  if (typeof value === 'number' && /Days$/.test(key)) {
    return plural(value, 'day');
  }

  if (Array.isArray(value) && key === 'ExpiryReminderWindows') {
    return `${listed(value.map(String)).replace(/ and \d+ more$/, '')} days`;
  }

  return typeof value === 'string' ? value : typeof value === 'number' ? value.toLocaleString('en-US') : JSON.stringify(value);
}

/** The detail of a save. */
export function detailOf(save: AuditSave, ctx: SaveContext, label: LookupLabel): DetailModel {
  const e = save.events[0]!;
  const changes = e.changes as Json;
  const saved = `Saved at ${localTime(save.at, true)}`;
  const at = `At ${localTime(save.at, true)}`;
  const who = whoOf(save, ctx).name;
  const subject = e.recordId ? (ctx.records.get(e.recordId) ?? null) : null;
  const historyLink = (): DetailModel['end'] =>
    ctx.mode === 'log' && subject ? { text: `See it in ${subject.name}’s history`, link: recordLink(subject, true) } : null;

  if (['signIn', 'signOut', 'wrongPassword', 'lockout', 'signInRefused', 'prune'].includes(e.action)) {
    return { head: [at], end: null, blocks: [{ kind: 'facts', facts: signInFacts(e, changes, ctx) }] };
  }

  if (e.entityType === 'AuditLog') {
    const filters = asObject(changes['filters']) ?? {};
    const words = Object.entries(filters).map(([k, v]) => `${k}: ${Array.isArray(v) ? v.join(', ') : String(v)}`);
    return {
      head: [at],
      end: null,
      blocks: [
        {
          kind: 'facts',
          facts: [
            { label: 'Filters', value: [{ text: words.length > 0 ? words.join(' · ') : 'Everything' }] },
            { label: 'Rows', value: [{ text: typeof changes['rows'] === 'number' ? changes['rows'].toLocaleString('en-US') : '0' }], small: 'One per changed field' },
            { label: 'File name', value: [{ text: textOf(changes, 'fileName') ?? '', mono: true }], copy: textOf(changes, 'fileName') ?? '', small: 'The file itself isn’t kept' },
          ],
        },
      ],
    };
  }

  switch (e.area) {
    case 'users':
      return usersDetail(save, ctx, saved);
    case 'settings':
      return settingsDetail(save, saved);
    case 'lookups':
      return lookupsDetail(save, saved);
    case 'templates':
      return templatesDetail(save, saved);
    default:
      break;
  }

  switch (e.entityType) {
    case 'System':
    case 'Component':
      return recordDetail(save, e, changes, ctx, label, saved, at, who, historyLink());
    case 'SecretValue': {
      const field = e.fields[0];
      const name: Part[] = [{ text: e.what, mono: !/\s/.test(e.what) }];
      const path = field ? [field.section, field.label].filter(Boolean).join(' › ') : null;
      if (e.action === 'reveal') {
        return {
          head: [at],
          end: historyLink(),
          blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ' revealed the value of ' }, { text: e.what, mono: true }, { text: ` on ${subject?.name ?? 'the record'}’s page. ${ctx.mode === 'log' ? 'The log' : 'History'} records who viewed a secret and when, never the value.` }]], note: null }],
        };
      }

      const cleared = e.action === 'delete';
      const note = cleared
        ? `The value is no longer stored in VITALS. ${ctx.mode === 'log' ? 'The log' : 'History'} never held it.`
        : ctx.mode === 'log'
          ? 'Secret values are encrypted. The log records only that one was set, replaced, cleared or viewed: never the value, here or in the CSV.'
          : 'Secret values are encrypted. History records only that one was set, replaced, cleared or viewed, and by whom: there is no old or new value to show or copy.';
      return {
        head: [saved, 'Secret value'],
        end: historyLink(),
        blocks: [
          {
            kind: 'ledger',
            created: false,
            caption: 'The secret value that changed',
            rows: [{ kind: 'sealed', path, name, type: 'Secret value', chip: e.action === 'create' ? 'add' : cleared ? 'del' : 'mod', chipText: e.action === 'create' ? 'Set' : cleared ? 'Cleared' : 'Replaced', note }],
          },
        ],
      };
    }

    case 'KnowledgeEntry': {
      const end = ctx.mode === 'history' ? { text: `Open ${e.what.split(' ')[0]}`, link: ['/knowledge', e.entityId] } : historyLink();
      if (e.action === 'delete') {
        return { head: [at], end: historyLink(), blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ` deleted the knowledge entry ${e.what}${subject ? ` from ${subject.name}` : ''}.` }]], note: null }] };
      }

      const rows = (['title', 'symptoms', 'cause', 'solution', 'tags'] as const)
        .filter((key) => key in changes)
        .map((key) => {
          const field: AuditField = { key, label: key[0]!.toUpperCase() + key.slice(1), section: null, type: key === 'solution' ? 'richText' : key === 'tags' ? 'list' : key === 'title' ? 'text' : 'text', settings: key === 'tags' ? { itemType: 'text' } : null, inBefore: true, inAfter: true };
          return fieldRow(field, asObject(changes[key]) ?? {}, label, `${e.id}-${key}`, e.action === 'create');
        })
        .filter((row): row is LedgerRow => row !== null);
      return {
        head: [saved, e.action === 'create' ? `Created with ${plural(rows.length, 'field')}` : plural(rows.length, 'field'), ...(subject && ctx.mode === 'history' && subject.id !== ctx.recordId ? [`on ${subject.name}`] : [])],
        end,
        blocks: [{ kind: 'ledger', created: e.action === 'create', caption: e.action === 'create' ? `${e.what.split(' ')[0]} as it was created` : 'The fields this save changed, before and after', rows }],
      };
    }

    case 'Attachment': {
      const type = textOf(changes, 'contentType');
      const size = valueOf(changes, 'sizeBytes');
      const facts = [type ? type.split('/').at(-1)!.toUpperCase().replace('PLAIN', 'TEXT') : null, typeof size === 'number' ? size < 1024 ? `${size} bytes` : size < 1024 * 1024 ? `${Math.round(size / 1024)} KB` : `${(size / 1024 / 1024).toFixed(1)} MB` : null].filter(Boolean).join(', ');
      const verb = e.action === 'create' ? 'added' : e.action === 'delete' ? 'deleted' : 'changed';
      return {
        head: [at],
        end: historyLink(),
        blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ` ${verb} ` }, { text: e.what, mono: true }, { text: `${facts ? ` (${facts})` : ''} ${e.action === 'delete' ? 'from' : 'to'} ${subject?.name ?? 'the record'}’s attachments.` }]], note: null }],
      };
    }

    case 'Link': {
      const from = ctx.records.get(textOf(changes, 'fromRecordId') ?? '') ?? null;
      const to = ctx.records.get(textOf(changes, 'toRecordId') ?? '') ?? null;
      const linkType = textOf(changes, 'linkTypeCode');
      const words = linkType ? label('LinkType', linkType).toLowerCase() : 'links to';
      const name = (r: typeof from, fallback: string): SayPart => (r ? { text: r.name, link: recordLink(r) } : { text: fallback });
      const verb = e.action === 'create' ? 'added a link on' : e.action === 'delete' ? 'removed a link from' : 'changed a link on';
      const note = textOf(changes, 'note');
      return {
        head: [saved],
        end: historyLink(),
        blocks: [
          {
            kind: 'say',
            lines: [
              [{ text: who, bold: true }, { text: ` ${verb} ` }, name(from, 'a record'), { text: ': ' }, { text: from?.name ?? 'A record' }, { text: ` ${words}`, bold: true }, { text: ' ' }, name(to, 'a record'), { text: '.' }, ...(ctx.mode === 'history' && e.action === 'create' ? [{ text: ' A link shows under Links on both records, so it is in both histories.' }] : [])],
            ],
            note,
          },
        ],
      };
    }

    case 'Review': {
      const note = textOf(changes, 'note');
      return { head: [at], end: historyLink(), blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ` marked ${subject?.name ?? 'the record'} reviewed.` }]], note }] };
    }

    case 'ReminderAcknowledgement': {
      const quiet = textOf(changes, 'quietUntil');
      return {
        head: [at],
        end: historyLink(),
        blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ` acknowledged a reminder on ${subject?.name ?? 'the record'}${quiet ? `: it stays quiet until ${formatDayOf(quiet)}` : ''}.` }]], note: textOf(changes, 'note') }],
      };
    }

    default:
      return { head: [at], end: historyLink(), blocks: [] };
  }
}

/** A system's or component's own event: created, changed, upgraded, archived, reviewed or exported. */
function recordDetail(
  save: AuditSave,
  e: AuditSaveEvent,
  changes: Json,
  ctx: SaveContext,
  label: LookupLabel,
  saved: string,
  at: string,
  who: string,
  history: DetailModel['end'],
): DetailModel {
  const subject = e.recordId ? (ctx.records.get(e.recordId) ?? null) : null;
  const name = subject?.name ?? e.what;
  const template = e.template;
  const own = ctx.mode === 'history' && e.recordId === ctx.recordId;
  const end: DetailModel['end'] = history ?? (!own && subject && ctx.mode === 'history' ? { text: `Open ${subject.name}`, link: recordLink(subject) } : null);

  if (e.action === 'archive' || e.action === 'restore') {
    const kind = e.entityType === 'System' ? 'system' : 'component';
    const words = e.action === 'archive' ? ' archived the ' : ' restored the ';
    const after = e.action === 'archive' ? (own ? ' It can be restored from its own page.' : ctx.mode === 'history' ? ` Its events stay in this history, and it can be restored from its own page.` : ' It can be restored from its own page.') : '';
    return { head: [at], end, blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: `${words}${kind} ` }, subject ? { text: subject.name, link: recordLink(subject) } : { text: name }, { text: `.${after}` }]], note: null }] };
  }

  if (e.action === 'review') {
    const due = textOf(changes, 'nextReviewDue');
    const review = save.events.find((x) => x.entityType === 'Review');
    return {
      head: [at],
      end,
      blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ` marked ${name} reviewed.${due ? ` The next review is due ${formatDayOf(due)}.` : ''}` }]], note: review ? textOf(review.changes as Json, 'note') : null }],
    };
  }

  if (e.action === 'export') {
    const onCall = changes['summary'] === 'on-call';
    const components = changes['includeComponents'] === true;
    const format = textOf(changes, 'format');
    const file = textOf(changes, 'fileName') ?? '';
    return {
      head: [at],
      end,
      blocks: [
        {
          kind: 'facts',
          facts: [
            { label: 'What', value: [{ text: onCall ? 'On-call summary' : 'The record' }], small: components || onCall ? `${name} and its components` : name },
            { label: 'Format', value: [{ text: (format ?? '').toUpperCase().replace('DOCX', 'Word').replace('MD', 'Markdown') }] },
            { label: 'File name', value: [{ text: file, mono: true }], copy: file, small: 'The file itself isn’t kept' },
          ],
        },
      ],
    };
  }

  const created = e.action === 'create';
  const upgrade = e.action === 'upgradeTemplate' && template?.fromVersion ? { from: template.fromVersion, to: template.version } : undefined;
  const document = asObject(changes['document']);
  const values = asObject(document?.['values']) ?? {};
  const rows: LedgerRow[] = [];
  if (upgrade && template) {
    rows.push({ kind: 'version', template: template.name, from: upgrade.from, to: upgrade.to });
  }

  for (const key of Object.keys(changes).filter((k) => !BOOKKEEPING.has(k) && k in RECORD_COLUMNS)) {
    if ((created && !['name', 'shortDescription', 'aliases', 'typeCode', 'classCode', 'ownerName', 'ownerEmail'].includes(key)) || (upgrade && key === 'templateVersion')) {
      continue;
    }

    const row = columnRow(key, asObject(changes[key]) ?? {}, label, ctx, created);
    if (row) {
      rows.push(row);
    }
  }

  for (const field of e.fields) {
    const row = fieldRow(field, asObject(values[field.key]) ?? {}, label, `${e.id}-${field.key}`, created, upgrade);
    if (row) {
      rows.push(row);
    }
  }

  const changed = rows.filter((r) => r.kind !== 'version').length;
  const head = [
    saved,
    created ? `Created with ${plural(changed, 'field')}` : upgrade ? 'Template upgrade' : changed >= 3 ? `${changed} fields in one save` : plural(changed, 'field'),
    ...(template ? [upgrade ? `Labels from ${template.name} v${upgrade.from} and v${upgrade.to}` : `Labels from ${template.name} v${template.version}`] : []),
  ];
  return {
    head,
    end,
    blocks: [
      {
        kind: 'ledger',
        created,
        caption: created ? `${name} as it was created` : upgrade ? 'What the template upgrade changed' : changed === 1 ? 'The field this save changed' : 'The fields this save changed, before and after',
        rows,
      },
    ],
  };
}

/** Sign-in activity and the clean-up, as a few facts. */
function signInFacts(e: AuditSaveEvent, changes: Json, ctx: SaveContext): Fact[] {
  const microsoft = changes['with'] === 'microsoft';
  const method: Fact = { label: 'Method', value: [{ text: microsoft ? 'Microsoft' : 'Password' }], method: microsoft ? 'microsoft' : 'password' };
  const account = e.entityType === 'User' ? ctx.accounts.get(e.entityId) : undefined;
  const accountFact: Fact[] =
    e.entityType === 'User'
      ? [{ label: 'Account', value: [{ text: account?.displayName ?? e.what }], link: account ? ['/admin/users', account.userName] : undefined, small: account ? [account.userName, account.role].filter(Boolean).join(' · ') : undefined }]
      : [];
  const ip = textOf(changes, 'ip');
  const agent = textOf(changes, 'userAgent');
  const where: Fact[] = [
    ...(ip ? [{ label: 'IP address', value: [{ text: ip, mono: true }], copy: ip }] : []),
    ...(agent ? [{ label: 'Browser', value: [{ text: browserName(agent) }], userAgent: agent, span: 2 as const }] : []),
  ];
  const until = textOf(changes, 'until');
  switch (e.action) {
    case 'signIn':
      return [
        method,
        ...accountFact,
        microsoft
          ? { label: 'Microsoft account', value: [{ text: textOf(changes, 'email') ?? 'Not given', mono: true }] }
          : { label: 'Outcome', value: [{ text: 'Signed in' }], small: changes['mode'] === 'sso' ? 'With a password while sign-in is SSO only' : undefined },
        ...where,
      ];
    case 'signOut':
      return [...accountFact, ...(ip ? [where[0]!] : []), { label: 'How', value: [{ text: 'Chose Sign out' }], small: 'Sessions that time out aren’t logged' }, ...where.filter((f) => f.label === 'Browser')];
    case 'wrongPassword': {
      if (typeof changes['typed'] === 'string') {
        return [
          { label: 'Name typed', value: [{ text: e.what.replace(/ \(.*$/, '') }], typed: true, small: `${e.what.replace(/^.*\(/, '').replace(')', '')}, no account has this user name` },
          method,
          { label: 'Outcome', value: [{ text: 'Refused' }], small: 'Wrong user name or password', bad: true },
          ...where,
        ];
      }

      const failures = typeof changes['failures'] === 'number' ? changes['failures'] : null;
      return [method, { label: 'Outcome', value: [{ text: 'Refused' }], small: changes['empty'] ? 'No password typed' : failures ? `Wrong password, the ${ordinal(failures)} in a row` : 'Wrong password', bad: true }, ...accountFact, ...where];
    }

    case 'lockout':
      return [
        method,
        changes['already']
          ? { label: 'Outcome', value: [{ text: 'Refused' }], small: `The account was locked out${until ? ` until ${localTime(until)}` : ''}`, bad: true }
          : { label: 'Outcome', value: [{ text: until ? `Locked until ${localTime(until)}` : 'Locked out' }], small: `15 minutes, after ${changes['failures'] ?? 5} wrong passwords in a row`, bad: true },
        ...accountFact,
        ...where,
      ];
    case 'signInRefused': {
      const objectId = textOf(changes, 'objectId');
      const linked = textOf(changes, 'linkedObjectId');
      const reason = REFUSALS[String(changes['reason'])] ?? 'refused';
      return [
        method,
        { label: 'Outcome', value: [{ text: 'Refused' }], small: reason[0]!.toUpperCase() + reason.slice(1), bad: true },
        ...accountFact,
        ...(microsoft && textOf(changes, 'email')
          ? [{ label: 'Microsoft account', value: [{ text: textOf(changes, 'email')!, mono: true }], small: objectId ? `Object ID ${objectId.slice(0, 8)}…${linked ? `, not the linked ${linked.slice(0, 8)}…` : ''}` : undefined }]
          : []),
        ...where,
      ];
    }

    default: {
      const removed = typeof changes['removed'] === 'number' ? changes['removed'] : 0;
      const days = typeof changes['days'] === 'number' ? changes['days'] : 365;
      return [
        { label: 'Removed', value: [{ text: plural(removed, 'sign-in event') }], small: 'Sign-ins, sign-outs, wrong passwords, lockouts and refusals' },
        { label: 'Cut-off', value: [{ text: `Before ${formatDayOf(localDayOfMoment(textOf(changes, 'before') ?? ''))}` }], small: `“Keep sign-in activity for” is ${plural(days, 'day')}` },
        { label: 'Ran on', value: [{ text: textOf(changes, 'server') ?? 'A server', mono: true }], small: 'One server a day, under the clean-up lease' },
        { label: 'Not touched', value: [{ text: 'Changes' }], small: 'Changes to records, templates, accounts, lookups and settings are kept forever', span: 3 },
      ];
    }
  }
}

function localDayOfMoment(moment: string): string {
  const d = new Date(moment);
  return Number.isNaN(d.getTime()) ? moment : `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

/** The browser's name from its user agent (choice 5): "Edge 129 on Windows", "Safari 18 on iPhone". */
export function browserName(agent: string): string {
  const version = (pattern: RegExp) => agent.match(pattern)?.[1]?.split('.')[0];
  const browser =
    version(/Edg(?:e|A|iOS)?\/([\d.]+)/) ? `Edge ${version(/Edg(?:e|A|iOS)?\/([\d.]+)/)}`
    : version(/OPR\/([\d.]+)/) ? `Opera ${version(/OPR\/([\d.]+)/)}`
    : version(/Firefox\/([\d.]+)/) ? `Firefox ${version(/Firefox\/([\d.]+)/)}`
    : version(/FxiOS\/([\d.]+)/) ? `Firefox ${version(/FxiOS\/([\d.]+)/)}`
    : version(/CriOS\/([\d.]+)/) ? `Chrome ${version(/CriOS\/([\d.]+)/)}`
    : version(/Chrome\/([\d.]+)/) ? `Chrome ${version(/Chrome\/([\d.]+)/)}`
    : version(/Version\/([\d.]+).*Safari/) ? `Safari ${version(/Version\/([\d.]+).*Safari/)}`
    : null;
  const system =
    /iPhone/.test(agent) ? 'iPhone'
    : /iPad/.test(agent) ? 'iPad'
    : /Android/.test(agent) ? 'Android'
    : /Windows/.test(agent) ? 'Windows'
    : /Mac OS X|Macintosh/.test(agent) ? 'macOS'
    : /CrOS/.test(agent) ? 'ChromeOS'
    : /Linux/.test(agent) ? 'Linux'
    : null;
  return browser && system ? `${browser} on ${system}` : browser ?? (system ? `A browser on ${system}` : 'A browser or program');
}

/** An account and its roles. */
function usersDetail(save: AuditSave, ctx: SaveContext, saved: string): DetailModel {
  const e = save.events[0]!;
  const accountId = e.entityId.split('/')[0]!;
  const account = ctx.accounts.get(accountId);
  const name = account?.displayName ?? e.what;
  const end = account ? { text: `Open ${name}’s account`, link: ['/admin/users', account.userName] } : null;
  const rows: LedgerRow[] = [];
  const roles = save.events.filter((x) => x.entityType === 'UserRole');
  if (roles.length > 0) {
    const removed = roles.filter((x) => x.action === 'delete').map((x) => textOf(x.changes as Json, 'role')).filter((r): r is string => !!r);
    const added = roles.filter((x) => x.action === 'create').map((x) => textOf(x.changes as Json, 'role')).filter((r): r is string => !!r);
    const ladder = (role: string) => ['Reader', 'Editor', 'Administrator'].indexOf(role) + 1;
    const before = removed.length > 0 ? highest(removed) : null;
    const after = added.length > 0 ? highest(added) : null;
    rows.push({
      kind: 'short',
      path: 'Account',
      name: [{ text: 'Role' }],
      type: 'Roles nest: an Editor is also a Reader',
      old: before ? { text: before, ladder: ladder(before) } : e.action === 'create' ? 'None' : 'Unchanged',
      new: after ? { text: after, ladder: ladder(after) } : 'None',
    });
  }

  const account0 = save.events.find((x) => x.entityType === 'User');
  if (account0) {
    const changes = account0.changes as Json;
    for (const [key, word] of [['displayName', 'Name'], ['userName', 'User name'], ['email', 'Email'], ['isActive', 'Status'], ['lockoutEnd', 'Locked out until']] as const) {
      if (!(key in changes)) {
        continue;
      }

      const pair = pairOf(changes, key);
      const show = (v: unknown) =>
        key === 'isActive' ? (v ? 'Active' : 'Deactivated') : key === 'lockoutEnd' ? (typeof v === 'string' ? `${formatDayOf(localDayOfMoment(v))} ${localTime(v)}` : 'Not locked') : typeof v === 'string' ? v : '';
      rows.push({
        kind: 'short',
        path: 'Account',
        name: [{ text: word }],
        type: key === 'lockoutEnd' ? 'Date and time' : 'Text',
        old: pair.hasOld && (pair.old !== null || key === 'lockoutEnd') ? { text: show(pair.old) } : 'Empty',
        new: pair.hasNew && (pair.new !== null || key === 'lockoutEnd' || key === 'isActive') ? { text: show(pair.new) } : 'Empty',
      });
    }

    if (changes['password']) {
      rows.unshift({
        kind: 'sealed',
        path: 'Account',
        name: [{ text: 'Password' }],
        type: 'Stored only as a hash',
        chip: 'mod',
        chipText: account0.action === 'passwordReset' ? 'Reset' : account0.action === 'create' ? 'Set' : 'Changed',
        note: account0.action === 'passwordReset' ? `Shown once to ${whoOf(save, ctx).name}, then never again. The log records only that it changed.` : 'The log records only that it changed, never the password.',
      });
    }

    if (account0.action === 'link' || account0.action === 'unlink') {
      return {
        head: [`At ${localTime(save.at, true)}`],
        end,
        blocks: [{ kind: 'say', lines: [[{ text: name, bold: true }, { text: `’s account was ${account0.action === 'link' ? 'linked to' : 'unlinked from'} the Microsoft account ` }, { text: textOf(changes, 'email') ?? 'it had', mono: true }, { text: '.' }]], note: null }],
      };
    }
  }

  return {
    head: [saved, ...(roles.length > 0 && account0 ? ['The account and its roles in one save'] : [])],
    end,
    blocks: [{ kind: 'ledger', created: false, caption: 'What this save changed, before and after', rows }],
  };
}

function settingsDetail(save: AuditSave, saved: string): DetailModel {
  const page = settingsPage(save.events[0]!.entityId);
  const rows: LedgerRow[] = save.events.map((x) => {
    const changes = x.changes as Json;
    if (Object.values(changes).some((v) => asObject(v)?.['redacted'] === true)) {
      return { kind: 'sealed', path: SETTING_PATHS[x.entityId] ?? page.name, name: [{ text: x.what }], type: 'Stored encrypted', chip: 'mod', chipText: 'Changed', note: 'Recorded only as changed, never its value.' };
    }

    const pair = pairOf(changes, 'value');
    return {
      kind: 'short',
      path: SETTING_PATHS[x.entityId] ?? page.name,
      name: [{ text: x.what }],
      type: /Days$/.test(x.entityId) ? 'Days' : 'Setting',
      old: pair.hasOld && pair.old !== null ? { text: settingValue(x.entityId, pair.old) } : 'Not set',
      new: pair.hasNew && pair.new !== null ? { text: settingValue(x.entityId, pair.new) } : 'Not set',
    };
  });
  return { head: [saved], end: { text: `Open ${page.name}`, link: [page.link] }, blocks: [{ kind: 'ledger', created: false, caption: 'The setting before and after', rows }] };
}

const LOOKUP_PROPERTIES: Readonly<Record<string, string>> = {
  label: 'Label',
  isActive: 'Offered for new records',
  reviewCycleDays: 'Review cycle',
  inverseLabel: 'Inverse label',
  sortOrder: 'Order',
  code: 'Code',
};

function lookupsDetail(save: AuditSave, saved: string): DetailModel {
  const rows: LedgerRow[] = [];
  for (const x of save.events) {
    const changes = x.changes as Json;
    const code = textOf(changes, 'code') ?? '';
    const category = x.what.includes(': ') ? x.what.slice(0, x.what.indexOf(': ')) : x.what;
    for (const key of Object.keys(LOOKUP_PROPERTIES).filter((k) => k in changes && k !== 'code')) {
      const pair = pairOf(changes, key);
      const show = (v: unknown) => (key === 'isActive' ? (v ? 'Yes' : 'No') : key === 'reviewCycleDays' && typeof v === 'number' ? plural(v, 'day') : v === null || v === undefined ? '' : String(v));
      rows.push({
        kind: 'short',
        path: `${category} · ${code}`,
        name: [{ text: LOOKUP_PROPERTIES[key]! }],
        type: 'Text',
        old: pair.hasOld && pair.old !== null ? ledgerValue(show(pair.old), show(pair.new), 'text', (_, c) => c, 'old') : x.action === 'create' ? 'New value' : 'Empty',
        new: pair.hasNew && pair.new !== null ? ledgerValue(show(pair.new), show(pair.old), 'text', (_, c) => c, 'new') : x.action === 'delete' ? 'Removed' : 'Empty',
      });
    }
  }

  const first = save.events[0]!;
  const category = first.what.includes(': ') ? first.what.slice(0, first.what.indexOf(': ')) : first.what;
  return {
    head: [saved, ...(save.events.length === 1 && first.action === 'update' && !('code' in (first.changes as Json)) ? [`The code ${textOf(first.changes as Json, 'code') ?? ''} is unchanged, so records keep it`.replace('  ', ' ')] : [])],
    end: { text: `Open ${category}`, link: ['/admin/lookups'] },
    blocks: [{ kind: 'ledger', created: false, caption: 'The values before and after', rows }],
  };
}

function templatesDetail(save: AuditSave, saved: string): DetailModel {
  const e = save.events[0]!;
  const id = e.entityId.split('/')[0]!;
  const name = e.what.replace(/ v\d+$/, '');
  const published = save.events.find((x) => x.entityType === 'Template' && x.action === 'publish');
  const end = { text: `Open ${name}`, link: ['/admin/templates', id] };
  if (published) {
    const pair = pairOf(published.changes as Json, 'currentVersion');
    const from = typeof pair.old === 'number' ? pair.old : 0;
    const to = typeof pair.new === 'number' ? pair.new : from + 1;
    return {
      head: [saved, 'The template and its draft in one save'],
      end,
      blocks: [
        { kind: 'ledger', created: false, caption: 'What publishing changed', rows: [{ kind: 'version', template: name, from, to }] },
        { kind: 'help', text: `Records on an older version move to v${to} from their own pages.` },
      ],
    };
  }

  const changes = e.changes as Json;
  const rows: LedgerRow[] = ['name', 'description']
    .filter((key) => key in changes)
    .map((key) => {
      const pair = pairOf(changes, key);
      return {
        kind: 'short' as const,
        path: 'Template',
        name: [{ text: key === 'name' ? 'Name' : 'Description' }],
        type: 'Text',
        old: pair.hasOld && pair.old ? ledgerValue(pair.old, pair.new, 'text', (_, c) => c, 'old') : 'Empty',
        new: pair.hasNew && pair.new ? ledgerValue(pair.new, pair.old, 'text', (_, c) => c, 'new') : 'Empty',
      };
    });
  return rows.length > 0
    ? { head: [saved], end, blocks: [{ kind: 'ledger', created: e.action === 'create', caption: 'The template before and after', rows }] }
    : { head: [`At ${localTime(save.at, true)}`], end, blocks: [] };
}

