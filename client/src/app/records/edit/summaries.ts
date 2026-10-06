import { cleanValue } from '../../fields/drafts';
import { type FieldShape, type FieldTypes, isKnownType } from '../../fields/field-type';
import { itemShape } from '../../fields/types/list';
import { columnsOf } from '../../fields/types/table';
import { asArray, asRecord, member, text } from '../../fields/values';
import { formatDay } from '../../shared/dates';

/** A day as people read it when it is one ("Jun 30, 2027"); anything else as it is. */
function day(value: string | null): string | null {
  return value && /^\d{4}-\d{2}-\d{2}$/.test(value) ? formatDay(value) : value;
}

function joined(...parts: (string | null)[]): string | null {
  const present = parts.filter((part): part is string => part !== null && part !== '');
  return present.length > 0 ? present.join(' · ') : null;
}

/** The paragraphs of rich text as plain text, one line each. */
function richTextLines(html: string): string[] {
  const template = document.createElement('template');
  template.innerHTML = html;
  return [...template.content.childNodes].map((node) => (node.textContent ?? '').replace(/\s+/g, ' ').trim()).filter((line) => line.length > 0);
}

/**
 * A value in a few lines of plain text, for setting two values side by side (the review of someone else's changes) and
 * for the template update's notes: "Dana Whitfield · System owner · x4412" for a contact, one line per item of a list
 * or row of a table, a paragraph per line of rich text. Empty values have no lines.
 */
export function summaryLines(field: FieldShape, value: unknown, types: FieldTypes): string[] {
  const clean = cleanValue(value);
  if (clean === null) {
    return [];
  }

  if (!isKnownType(types, field.type)) {
    return [JSON.stringify(clean)];
  }

  switch (field.type) {
    case 'richText':
      return typeof clean === 'string' ? richTextLines(clean) : [];
    case 'checkbox':
      return [clean === true ? 'Yes' : 'No'];
    case 'number':
      return [String(clean)];
    case 'date':
      return [day(text(clean)) ?? String(clean)];
    case 'list': {
      const item = itemShape(field);
      return asArray(clean).flatMap((element) => summaryLines(item, element, types).slice(0, 1));
    }

    case 'table': {
      const columns = columnsOf(field);
      return asArray(clean).map((row) => columns.map((column) => summaryLines(column, asRecord(row)?.[column.key], types)[0] ?? '—').join(' · '));
    }

    default: {
      const line = oneLine(field.type, clean);
      return line ? [line] : [];
    }
  }
}

function oneLine(type: string, value: unknown): string | null {
  switch (type) {
    case 'url':
      return member(value, 'label') && member(value, 'url') ? `${member(value, 'label')} (${member(value, 'url')})` : (member(value, 'url') ?? member(value, 'label'));
    case 'externalReference':
      return joined(member(value, 'externalId'), member(value, 'name'));
    case 'recordLink':
      return joined(member(value, 'recordId'), member(value, 'linkType'));
    case 'attachment': {
      const count = asArray(asRecord(value)?.['attachmentIds']).length;
      return count === 1 ? '1 file' : `${count} files`;
    }

    case 'contact':
      return joined(member(value, 'name'), member(value, 'role'), member(value, 'phone'));
    case 'server':
      return joined(member(value, 'host'), member(value, 'ips') ?? asArray(asRecord(value)?.['ips']).join(', '), member(value, 'environment'));
    case 'certificate':
      return joined(member(value, 'subject'), day(member(value, 'expiresOn')));
    case 'secret':
      return joined(member(value, 'name'), member(value, 'location'));
    default:
      return text(value) ?? (typeof value === 'object' ? JSON.stringify(value) : String(value));
  }
}

/** A run of a text, marked when the other side doesn't have it. */
export interface DiffPart {
  readonly text: string;
  readonly changed: boolean;
}

/** Words, runs of white space, and each other character on its own (so "06:00" differs from "04:00" in "06"). */
const TOKENS = /\s+|[\p{L}\p{N}]+|[^\s\p{L}\p{N}]/gu;

/** The most words two texts are compared by; longer ones are marked whole when they differ. */
const MOST_WORDS = 400;

/**
 * One side of two texts with the words the other side doesn't have marked (a longest common subsequence of words),
 * as the sample's review highlights "06:00" and ", extended through December".
 */
export function wordDiff(side: string, other: string): DiffPart[] {
  if (side === other) {
    return [{ text: side, changed: false }];
  }

  const a = side.match(TOKENS) ?? [];
  const b = other.match(TOKENS) ?? [];
  if (a.length > MOST_WORDS || b.length > MOST_WORDS) {
    return [{ text: side, changed: true }];
  }

  // lengths[i][j]: the longest common run of a[i..] and b[j..].
  const lengths = Array.from({ length: a.length + 1 }, () => new Array<number>(b.length + 1).fill(0));
  for (let i = a.length - 1; i >= 0; i--) {
    for (let j = b.length - 1; j >= 0; j--) {
      lengths[i]![j] = a[i] === b[j] ? lengths[i + 1]![j + 1]! + 1 : Math.max(lengths[i + 1]![j]!, lengths[i]![j + 1]!);
    }
  }

  const parts: DiffPart[] = [];
  const push = (word: string, changed: boolean) => {
    const last = parts.at(-1);
    if (last && last.changed === changed) {
      parts[parts.length - 1] = { text: last.text + word, changed };
    } else {
      parts.push({ text: word, changed });
    }
  };
  let i = 0;
  let j = 0;
  while (i < a.length) {
    if (j < b.length && a[i] === b[j]) {
      push(a[i]!, false);
      i++;
      j++;
    } else if (j < b.length && lengths[i]![j + 1]! >= lengths[i + 1]![j]!) {
      j++;
    } else {
      push(a[i]!, true);
      i++;
    }
  }

  return parts;
}
