/** Reading the loosely typed JSON of a record's values. Nothing here trusts the shape: every reader checks. */

export type JsonRecord = Readonly<Record<string, unknown>>;

/** The value as an object, or null. */
export function asRecord(value: unknown): JsonRecord | null {
  return value !== null && typeof value === 'object' && !Array.isArray(value) ? (value as JsonRecord) : null;
}

/** The value as an array (an empty one when it isn't). */
export function asArray(value: unknown): readonly unknown[] {
  return Array.isArray(value) ? value : [];
}

/** A non-blank string, trimmed, or null. */
export function text(value: unknown): string | null {
  return typeof value === 'string' && value.trim().length > 0 ? value.trim() : null;
}

/** A non-blank string member of an object, or null. */
export function member(value: unknown, key: string): string | null {
  return text(asRecord(value)?.[key]);
}

/** The settings of a field as an object (never null). */
export function settingsOf(field: { settings?: Readonly<Record<string, unknown>> | null }): JsonRecord {
  return field.settings ?? {};
}

let lastId = 0;

/** A new element id for aria-labelledby and the like ("cs-name-3"), unique for the life of the page. */
export function uniqueId(prefix: string): string {
  return `${prefix}-${++lastId}`;
}
