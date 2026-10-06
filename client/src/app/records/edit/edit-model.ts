import type { LayoutField, RecordResponse, Schemas } from '../../api/types';
import { cleanValue, copyDraft, sameValue } from '../../fields/drafts';
import { type EditField, type FieldLayout, type FieldTypes, entryOf, isKnownType } from '../../fields/field-type';
import { columnsOf } from '../../fields/types/table';
import { itemShape } from '../../fields/types/list';
import { LEAD_FIELD } from '../record-layout';

export type SectionDefinition = Schemas['SectionDefinitionResponse'];
export type FieldDefinition = Schemas['FieldDefinitionResponse'];
export type UpdateSystemRequest = Schemas['UpdateSystemRequest'];
export type UpdateComponentRequest = Schemas['UpdateComponentRequest'];

/**
 * The record as the edit page edits it (spec 2, section 3): its columns as their inputs hold them, every field's value
 * as a draft (fields/drafts.ts) and its own sections and fields. Angular signal forms' `form()` runs over this.
 */
export interface RecordDraft {
  name: string;
  shortDescription: string;
  /** "HRIS, Harbor, the HR system": typed with commas, as in the sample. */
  aliases: string;
  typeCode: string;
  classCode: string;
  ownerName: string;
  ownerEmail: string;
  values: Record<string, unknown>;
  extraSections: SectionDefinition[];
  extraFields: FieldDefinition[];
}

/** The record's columns, which the edit page's first section ("Identity") edits. */
export const COLUMNS = ['name', 'aliases', 'shortDescription', 'typeCode', 'classCode', 'ownerName', 'ownerEmail'] as const;
export type Column = (typeof COLUMNS)[number];

/** How the edit page names the columns (in changes, and when the API refuses one). */
export const COLUMN_LABELS: Readonly<Record<Column, string>> = {
  name: 'Name',
  aliases: 'Aliases',
  shortDescription: 'Short description',
  typeCode: 'Type',
  classCode: 'Class',
  ownerName: 'Owner',
  ownerEmail: 'Owner',
};

/** The first section's key and title: the record's columns. No section key can be this (keys are letters and digits). */
export const IDENTITY = { key: 'id-section', title: 'Identity' } as const;

/** A column's key among the changes and differences (`column-name`): no field key can be one (keys are letters and digits). */
export function columnKey(column: string): string {
  return `column-${column}`;
}

/** The longest short description the API keeps. */
export const SHORT_DESCRIPTION_MAX = 500;

/** "HRIS, Harbor, the HR system". */
export function aliasesText(aliases: readonly string[]): string {
  return aliases.join(', ');
}

/** The aliases typed, trimmed, without blanks. */
export function aliasList(text: string): string[] {
  return text
    .split(',')
    .map((alias) => alias.trim())
    .filter((alias) => alias.length > 0);
}

/** A field on the edit page, with where it sits and what marks it gets. */
export interface EditItem {
  readonly field: EditField & Pick<LayoutField, 'order' | 'pinned' | 'source'>;
  readonly layout: FieldLayout;
  /** Added to this record only. */
  readonly local: boolean;
}

/** A section of the edit page. */
export interface EditSection {
  readonly key: string;
  readonly title: string;
  readonly order: number;
  readonly local: boolean;
  readonly items: readonly EditItem[];
}

/** The record's fields, read from its layout, with the record's own fields as the draft now has them. */
function fieldsOf(record: Pick<RecordResponse, 'layout'>, draft: Pick<RecordDraft, 'extraFields'>): (LayoutField & { readonly order: number })[] {
  const own = new Map(draft.extraFields.map((field) => [field.key, field]));
  const fields: LayoutField[] = record.layout
    .flatMap((section) => section.fields)
    .filter((field) => field.source === 'template' || own.has(field.key));
  for (const field of draft.extraFields) {
    if (!fields.some((f) => f.key === field.key)) {
      fields.push({ ...field, source: 'record' });
    }
  }

  return fields;
}

/**
 * The sections of the edit page after Identity: the template's and the record's own, in the layout's order, each with
 * its fields in order. Unlike the reading page, empty fields are shown (they are what people fill in), pinned fields
 * sit in their sections, and a field the template requires is marked. Fields and sections added on this page (Add
 * field) join the layout at once; a record-only section left with no fields is not shown.
 */
export function editSections(record: Pick<RecordResponse, 'layout'>, draft: Pick<RecordDraft, 'extraFields' | 'extraSections'>, types: FieldTypes): EditSection[] {
  const sections = new Map<string, { key: string; title: string; order: number; local: boolean }>();
  for (const section of record.layout) {
    if (section.source === 'template' || draft.extraSections.some((s) => s.key === section.key)) {
      sections.set(section.key, { key: section.key, title: section.title, order: section.order, local: section.source === 'record' });
    }
  }

  for (const section of draft.extraSections) {
    if (!sections.has(section.key)) {
      sections.set(section.key, { key: section.key, title: section.title, order: section.order, local: true });
    }
  }

  const fields = fieldsOf(record, draft);
  return [...sections.values()]
    .sort((a, b) => a.order - b.order)
    .map((section) => {
      const own = fields.filter((field) => field.section === section.key).sort((a, b) => a.order - b.order);
      const alone = own.length === 1 && entryOf(types, own[0]!.type).layout(own[0]!, types) === 'block';
      return {
        key: section.key,
        title: section.title,
        order: section.order,
        local: section.local,
        items: own.map((field) => ({
          field: { ...field, alone },
          layout: field.key === LEAD_FIELD && field.type === 'richText' ? 'wide' : entryOf(types, field.type).layout(field, types),
          local: field.source === 'record',
        })),
      };
    })
    .filter((section) => section.items.length > 0 || !section.local);
}

/** The draft of a record as it was read: every field of its layout has its editor's value. */
export function recordDraft(record: RecordResponse, types: FieldTypes): RecordDraft {
  const draft: RecordDraft = {
    name: record.name,
    shortDescription: record.shortDescription ?? '',
    aliases: aliasesText(record.aliases),
    typeCode: record.typeCode ?? '',
    classCode: record.classCode ?? '',
    ownerName: record.ownerName ?? '',
    ownerEmail: record.ownerEmail ?? '',
    values: {},
    extraSections: record.extraSections.map((section) => ({ ...section })),
    extraFields: record.extraFields.map((field) => ({ ...field })),
  };
  for (const field of record.layout.flatMap((section) => section.fields)) {
    draft.values[field.key] = entryOf(types, field.type).toDraft(copyDraft(record.values[field.key]), field, types);
  }

  return draft;
}

/** A field's draft value for a field added on the page: empty. */
export function emptyValue(field: FieldDefinition, types: FieldTypes): unknown {
  return entryOf(types, field.type).toDraft(null, field, types);
}

/** One unsaved change, as the edit page lists it: where it is and what it is. */
export interface Change {
  /** The field key, `column-{column}` for a column (`columnKey`), or `secret:{fieldKey}/{id}` for a secret's new value. */
  readonly key: string;
  readonly section: string;
  readonly label: string;
}

/**
 * What differs between the record as it was read and the draft: each column (the owner's name and email count as one
 * change), each field whose value would send something different, each field added on the page, and each secret value
 * typed. A field whose type can't be edited never counts.
 */
export function changesOf(
  before: RecordDraft,
  after: RecordDraft,
  sections: readonly EditSection[],
  secrets: readonly { readonly fieldKey: string; readonly valueId: string; readonly name: string }[] = [],
): Change[] {
  const changes: Change[] = [];
  for (const column of ['name', 'aliases', 'shortDescription', 'typeCode', 'classCode'] as const) {
    const same = column === 'aliases' ? sameValue(aliasList(before.aliases), aliasList(after.aliases)) : sameValue(before[column], after[column]);
    if (!same) {
      changes.push({ key: columnKey(column), section: IDENTITY.title, label: COLUMN_LABELS[column] });
    }
  }

  if (!sameValue(before.ownerName, after.ownerName) || !sameValue(before.ownerEmail, after.ownerEmail)) {
    changes.push({ key: columnKey('ownerName'), section: IDENTITY.title, label: COLUMN_LABELS.ownerName });
  }

  const added = new Set(after.extraFields.filter((field) => !before.extraFields.some((f) => f.key === field.key)).map((field) => field.key));
  for (const section of sections) {
    for (const { field } of section.items) {
      if (added.has(field.key) || !sameValue(before.values[field.key], after.values[field.key])) {
        changes.push({ key: field.key, section: section.title, label: field.label });
      }
    }
  }

  for (const removed of before.extraFields.filter((field) => !after.extraFields.some((f) => f.key === field.key))) {
    changes.push({ key: removed.key, section: 'Removed', label: removed.label });
  }

  for (const secret of secrets) {
    const section = sections.find((s) => s.items.some((item) => item.field.key === secret.fieldKey));
    changes.push({ key: `secret:${secret.fieldKey}/${secret.valueId}`, section: section?.title ?? '', label: `Value of ${secret.name || 'a secret'}` });
  }

  return changes;
}

/** A value as the save sends it: what the draft holds, cleaned; a value this version can't edit, exactly as stored. */
function sentValue(field: LayoutField | FieldDefinition, value: unknown, types: FieldTypes): unknown {
  const editable =
    field.type === 'list'
      ? isKnownType(types, itemShape(field).type) && !['list', 'table'].includes(itemShape(field).type)
      : field.type === 'table'
        ? columnsOf(field).length > 0 && columnsOf(field).every((column) => isKnownType(types, column.type))
        : isKnownType(types, field.type);
  return editable ? cleanValue(value) : (value ?? null);
}

/** The whole-record save (PUT): every member is sent; values the draft leaves empty are sent as null. */
export function updateRequest(
  kind: 'system' | 'component',
  record: Pick<RecordResponse, 'layout' | 'concurrencyStamp'>,
  draft: RecordDraft,
  types: FieldTypes,
): UpdateSystemRequest | UpdateComponentRequest {
  const values: Record<string, unknown> = {};
  for (const field of fieldsOf(record, draft)) {
    values[field.key] = sentValue(field, draft.values[field.key], types);
  }

  const common = {
    name: draft.name,
    shortDescription: blankToNull(draft.shortDescription),
    aliases: aliasList(draft.aliases),
    typeCode: blankToNull(draft.typeCode),
    ownerName: blankToNull(draft.ownerName),
    ownerEmail: blankToNull(draft.ownerEmail),
    values,
    extraSections: draft.extraSections,
    extraFields: draft.extraFields,
    concurrencyStamp: record.concurrencyStamp,
  };
  return kind === 'system' ? { ...common, classCode: blankToNull(draft.classCode) } : common;
}

function blankToNull(text: string): string | null {
  return text.trim() === '' ? null : text;
}
