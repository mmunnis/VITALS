import { copyDraft, sameValue } from '../../fields/drafts';
import type { FieldShape, FieldTypes } from '../../fields/field-type';
import { COLUMN_LABELS, type EditSection, IDENTITY, type RecordDraft, aliasList, columnKey } from './edit-model';
import { summaryLines } from './summaries';

/** Whose value a field keeps: the person's own (their form) or the one someone else saved. */
export type Side = 'mine' | 'theirs';

/** Who changed a field since the person started editing: both of them (differently), only the other person, or only them. */
export type ChangedBy = 'both' | 'theirs' | 'mine';

/** A field whose value differs between the person's form and the record someone else saved. */
export interface Difference {
  /** The field key, or `column-{column}` for a column ("column-name", "column-owner"): `columnKey`. */
  readonly key: string;
  readonly label: string;
  readonly section: string;
  readonly changedBy: ChangedBy;
  readonly base: readonly string[];
  readonly mine: readonly string[];
  readonly theirs: readonly string[];
}

const COLUMN_KEYS = ['name', 'aliases', 'shortDescription', 'typeCode', 'classCode', 'owner'] as const;

function columnValue(draft: RecordDraft, key: (typeof COLUMN_KEYS)[number]): unknown {
  return key === 'owner' ? { name: draft.ownerName, email: draft.ownerEmail } : key === 'aliases' ? aliasList(draft.aliases) : draft[key];
}

function columnLines(draft: RecordDraft, key: (typeof COLUMN_KEYS)[number]): string[] {
  const line = key === 'owner' ? [draft.ownerName.trim(), draft.ownerEmail.trim()].filter((p) => p).join(' · ') : key === 'aliases' ? aliasList(draft.aliases).join(', ') : draft[key].trim();
  return line ? [line] : [];
}

/**
 * What differs between the person's form (`mine`), the record someone else saved (`theirs`) and the record as the
 * person first read it (`base`), field by field (spec 2, section 3, "Conflicts"): fields both changed differently, which
 * need a choice; fields only the other person changed; and fields only the person changed. A field both changed the
 * same way isn't listed. Values are compared as a save sends them.
 */
export function differences(
  base: RecordDraft,
  mine: RecordDraft,
  theirs: RecordDraft,
  sections: { readonly mine: readonly EditSection[]; readonly theirs: readonly EditSection[] },
  types: FieldTypes,
): Difference[] {
  const found: Difference[] = [];
  const add = (key: string, label: string, section: string, b: unknown, m: unknown, t: unknown, lines: (draft: 'base' | 'mine' | 'theirs') => string[]) => {
    const mineChanged = !sameValue(b, m);
    const theirsChanged = !sameValue(b, t);
    if ((mineChanged || theirsChanged) && !sameValue(m, t)) {
      found.push({ key, label, section, changedBy: mineChanged && theirsChanged ? 'both' : theirsChanged ? 'theirs' : 'mine', base: lines('base'), mine: lines('mine'), theirs: lines('theirs') });
    }
  };

  const drafts = { base, mine, theirs };
  for (const key of COLUMN_KEYS) {
    const label = key === 'owner' ? COLUMN_LABELS.ownerName : COLUMN_LABELS[key];
    add(columnKey(key), label, IDENTITY.title, columnValue(base, key), columnValue(mine, key), columnValue(theirs, key), (side) => columnLines(drafts[side], key));
  }

  const fields = new Map<string, { readonly field: FieldShape; readonly section: string }>();
  for (const section of [...sections.mine, ...sections.theirs]) {
    for (const item of section.items) {
      if (!fields.has(item.field.key)) {
        fields.set(item.field.key, { field: item.field, section: section.title });
      }
    }
  }

  for (const [key, { field, section }] of fields) {
    add(key, field.label, section, base.values[key], mine.values[key], theirs.values[key], (side) => summaryLines(field, drafts[side].values[key], types));
  }

  return found;
}

/**
 * The record to save after the review: the one someone else saved, with the person's value for each field they chose
 * to keep, and the fields the person added to the record on this page (or took off it) as they left them.
 */
export function merge(base: RecordDraft, mine: RecordDraft, theirs: RecordDraft, choices: ReadonlyMap<string, Side>): RecordDraft {
  const result = copyDraft(theirs);
  for (const [key, side] of choices) {
    if (side !== 'mine') {
      continue;
    }

    const column = COLUMN_KEYS.find((c) => columnKey(c) === key);
    if (column === 'owner') {
      result.ownerName = mine.ownerName;
      result.ownerEmail = mine.ownerEmail;
    } else if (column) {
      result[column] = mine[column];
    } else {
      result.values[key] = copyDraft(mine.values[key]);
    }
  }

  const known = new Set(base.extraFields.map((field) => field.key));
  for (const field of mine.extraFields.filter((f) => !known.has(f.key) && !result.extraFields.some((r) => r.key === f.key))) {
    result.extraFields.push({ ...field });
    const section = mine.extraSections.find((s) => s.key === field.section);
    if (section && !result.extraSections.some((s) => s.key === section.key)) {
      result.extraSections.push({ ...section });
    }

    result.values[field.key] ??= copyDraft(mine.values[field.key]);
  }

  const removed = new Set(base.extraFields.filter((field) => !mine.extraFields.some((f) => f.key === field.key)).map((field) => field.key));
  result.extraFields = result.extraFields.filter((field) => !removed.has(field.key));
  for (const key of removed) {
    delete result.values[key];
  }

  return result;
}
