import { asArray, asRecord } from './values';

/**
 * Values as the editors work on them ("drafts"). A draft has every part its editor binds to: an empty text is '', an
 * empty link is `{ id, url: '', label: '' }`, and every object value and table row carries an id. New ones get theirs
 * here (`crypto.randomUUID()`); the server keeps a valid id it is sent (spec 2, section 3), which is how the page knows a
 * new secret's id for storing its value. `cleanValue` turns a draft back into what is sent: blank parts left out, and
 * nothing at all for an empty value.
 */

/** A new id for an object value or a table row. */
export function newId(): string {
  return crypto.randomUUID();
}

/** A text as its input holds it: '' when there is none. Anything else stored there is shown as text. */
export function textDraft(value: unknown): string {
  return typeof value === 'string' ? value : value === null || value === undefined ? '' : String(value);
}

/** A number as its input holds it: null when there is none. */
export function numberDraft(value: unknown): number | null {
  if (typeof value === 'number' && Number.isFinite(value)) {
    return value;
  }

  return typeof value === 'string' && value.trim() !== '' && Number.isFinite(Number(value)) ? Number(value) : null;
}

/** A yes-or-no value: null until it is set. */
export function booleanDraft(value: unknown): boolean | null {
  return typeof value === 'boolean' ? value : null;
}

/**
 * An object value with its text parts as strings and an id. Parts the type doesn't list (such as a secret's
 * `hasStoredValue`) are kept, so nothing is lost on the way through.
 */
export function objectDraft(value: unknown, parts: readonly string[]): Record<string, unknown> {
  const source = asRecord(value) ?? {};
  const draft: Record<string, unknown> = { ...source, id: typeof source['id'] === 'string' && source['id'] !== '' ? source['id'] : newId() };
  for (const part of parts) {
    draft[part] = textDraft(source[part]);
  }

  return draft;
}

/** The text parts of each object-shaped type (spec 1, 4.4). */
export const OBJECT_PARTS = {
  url: ['url', 'label'],
  externalReference: ['source', 'externalId', 'name', 'url'],
  recordLink: ['recordId', 'linkType'],
  contact: ['name', 'role', 'phone', 'email', 'directoryUrl'],
  server: ['host', 'platform', 'role', 'environment', 'url', 'notes'],
  certificate: ['subject', 'issuer', 'thumbprint', 'expiresOn', 'installedOn', 'renewalNotes'],
  secret: ['name', 'usedBy', 'location', 'owner', 'expiresOn'],
} as const satisfies Readonly<Record<string, readonly string[]>>;

/** A server's IP addresses as one text, "10.20.4.11, 10.20.4.12" (the server splits it again on save). */
export function ipsDraft(value: unknown): string {
  return typeof value === 'string' ? value : asArray(value).filter((ip): ip is string => typeof ip === 'string').join(', ');
}

/** A server's DNS aliases (or any list of host names) as the chips editor holds them: the names, in order. */
export function namesDraft(value: unknown): string[] {
  return asArray(value).filter((name): name is string => typeof name === 'string');
}

/** Read-model parts the server works out itself and ignores on a save. */
const READ_ONLY_PARTS = new Set(['hasStoredValue']);

/**
 * What a draft sends: blank text (white space only) is left out, read-only parts are dropped, an object with nothing in
 * it but its id is no value, empty items are dropped from a list and an empty list is no value. Numbers and yes-or-no
 * values are kept as they are, false and 0 included. Null means "no value".
 */
export function cleanValue(value: unknown): unknown {
  if (typeof value === 'string') {
    return value.trim() === '' ? null : value;
  }

  if (Array.isArray(value)) {
    const items = value.map(cleanValue).filter((item) => item !== null);
    return items.length > 0 ? items : null;
  }

  if (value !== null && typeof value === 'object') {
    const clean: Record<string, unknown> = {};
    for (const [key, part] of Object.entries(value)) {
      const kept = READ_ONLY_PARTS.has(key) ? null : cleanValue(part);
      if (kept !== null) {
        clean[key] = kept;
      }
    }

    return Object.keys(clean).some((key) => key !== 'id') ? clean : null;
  }

  return value === undefined || (typeof value === 'number' && !Number.isFinite(value)) ? null : value;
}

/** Whether two drafts send the same thing (object members compared whatever their order). */
export function sameValue(a: unknown, b: unknown): boolean {
  return JSON.stringify(canonical(cleanValue(a))) === JSON.stringify(canonical(cleanValue(b)));
}

function canonical(value: unknown): unknown {
  if (Array.isArray(value)) {
    return value.map(canonical);
  }

  if (value !== null && typeof value === 'object') {
    return Object.fromEntries(Object.keys(value).sort().map((key) => [key, canonical((value as Record<string, unknown>)[key])]));
  }

  return value;
}

/** A copy of a draft that shares nothing with it, so the page's starting point never changes as people type. */
export function copyDraft<T>(draft: T): T {
  return structuredClone(draft);
}
