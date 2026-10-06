import { type Provider, inject } from '@angular/core';
import { booleanDraft, ipsDraft, namesDraft, newId, numberDraft, OBJECT_PARTS, objectDraft, textDraft } from './drafts';
import { FIELD_TYPE_REGISTRY, type FieldLayout, type FieldShape, type FieldTypeEntry, type FieldTypes, UNKNOWN_FIELD_TYPE, entryOf, isKnownType } from './field-type';
import { AttachmentDisplay } from './types/attachment';
import { CertificateDisplay } from './types/certificate';
import { CheckboxDisplay } from './types/checkbox';
import { ContactDisplay } from './types/contact';
import { DateDisplay } from './types/date';
import { ExternalReferenceDisplay } from './types/external-reference';
import { HostNameDisplay } from './types/host-name';
import { IpAddressDisplay } from './types/ip-address';
import { ListDisplay, itemShape } from './types/list';
import { NumberDisplay } from './types/number';
import { RecordLinkDisplay } from './types/record-link';
import { RichTextDisplay } from './types/rich-text';
import { SecretDisplay } from './types/secret';
import { ServerDisplay } from './types/server';
import { TableDisplay, columnsOf } from './types/table';
import { TextDisplay } from './types/text';
import { UrlDisplay } from './types/url';
import { asArray, asRecord, member, settingsOf, text } from './values';

const blank = (value: unknown) => text(value) === null;
const inline = (): FieldLayout => 'inline';
const wide = (): FieldLayout => 'wide';
const block = (): FieldLayout => 'block';

const asText = (value: unknown) => textDraft(value);
const asObject = (parts: readonly string[]) => (value: unknown) => objectDraft(value, parts);

/** A list's items as their editors work on them; a list whose item type can't be edited is kept as it is. */
function listDraft(value: unknown, field: FieldShape, types: FieldTypes): unknown {
  const item = itemShape(field);
  if (!isKnownType(types, item.type) || item.type === 'list' || item.type === 'table') {
    return value ?? null;
  }

  return asArray(value).map((element) => entryOf(types, item.type).toDraft(element, item, types));
}

/** A table's rows, each with an id and every column's cell; a table with a column it doesn't know is kept as it is. */
function tableDraft(value: unknown, field: FieldShape, types: FieldTypes): unknown {
  const columns = columnsOf(field);
  if (columns.length === 0 || columns.some((column) => !isKnownType(types, column.type))) {
    return value ?? null;
  }

  return asArray(value).map((row) => {
    const source = asRecord(row) ?? {};
    const draft: Record<string, unknown> = { ...source, id: typeof source['id'] === 'string' && source['id'] !== '' ? source['id'] : newId() };
    for (const column of columns) {
      draft[column.key] = entryOf(types, column.type).toDraft(source[column.key], column, types);
    }

    return draft;
  });
}

/**
 * The client's field-type registry, keyed by the type keys of `GET field-types` (sub-project 2 spec 4). It mirrors the
 * server's: each entry shows a value, says whether a value is empty by the server's own completeness rule, says where
 * the field sits, loads the editor that changes it and gives the value as that editor works on it. A type added on the
 * server needs one entry here, with its display and its editor.
 */
export const FIELD_TYPES: FieldTypes = {
  text: {
    display: TextDisplay,
    editor: () => import('./editors/text').then((m) => m.TextEditor),
    isEmpty: blank,
    layout: (field) => (settingsOf(field)['multiline'] === true ? 'wide' : 'inline'),
    toDraft: asText,
  },
  // The server counts any non-empty text as a value, white space included (RichTextFieldType.HasValue).
  richText: {
    display: RichTextDisplay,
    // Tiptap is loaded with this editor only, so it stays out of the main bundle.
    editor: () => import('./editors/rich-text').then((m) => m.RichTextEditor),
    isEmpty: (value) => typeof value !== 'string' || value.length === 0,
    layout: wide,
    toDraft: asText,
  },
  number: {
    display: NumberDisplay,
    editor: () => import('./editors/number').then((m) => m.NumberEditor),
    isEmpty: (value) => typeof value !== 'number',
    layout: inline,
    toDraft: numberDraft,
  },
  // Unlike the server (which counts only a parseable date), a malformed legacy date is a value: the page shows it as it is.
  date: {
    display: DateDisplay,
    editor: () => import('./editors/date').then((m) => m.DateEditor),
    isEmpty: blank,
    layout: inline,
    toDraft: asText,
  },
  checkbox: {
    display: CheckboxDisplay,
    editor: () => import('./editors/checkbox').then((m) => m.CheckboxEditor),
    isEmpty: (value) => typeof value !== 'boolean',
    layout: inline,
    toDraft: booleanDraft,
  },
  url: {
    display: UrlDisplay,
    editor: () => import('./editors/url').then((m) => m.UrlEditor),
    isEmpty: (value) => (member(value, 'url') ?? text(value)) === null,
    layout: inline,
    // A plain string is the address (the server accepts one too).
    toDraft: (value) => objectDraft(typeof value === 'string' ? { url: value } : value, OBJECT_PARTS.url),
  },
  ipAddress: {
    display: IpAddressDisplay,
    editor: () => import('./editors/text').then((m) => m.TextEditor),
    isEmpty: blank,
    layout: inline,
    toDraft: asText,
  },
  hostName: {
    display: HostNameDisplay,
    editor: () => import('./editors/text').then((m) => m.TextEditor),
    isEmpty: blank,
    layout: inline,
    toDraft: asText,
  },
  externalReference: {
    display: ExternalReferenceDisplay,
    editor: () => import('./editors/external-reference').then((m) => m.ExternalReferenceEditor),
    isEmpty: (value) => member(value, 'externalId') === null,
    layout: inline,
    toDraft: asObject(OBJECT_PARTS.externalReference),
  },
  recordLink: {
    display: RecordLinkDisplay,
    editor: () => import('./editors/record-link').then((m) => m.RecordLinkEditor),
    isEmpty: (value) => member(value, 'recordId') === null,
    layout: inline,
    toDraft: asObject(OBJECT_PARTS.recordLink),
  },
  attachment: {
    display: AttachmentDisplay,
    editor: () => import('./editors/attachment').then((m) => m.AttachmentEditor),
    isEmpty: (value) => asArray(asRecord(value)?.['attachmentIds']).length === 0,
    layout: wide,
    toDraft: (value) => ({ ...asRecord(value), attachmentIds: asArray(asRecord(value)?.['attachmentIds']).filter((id): id is string => typeof id === 'string') }),
  },
  contact: {
    display: ContactDisplay,
    editor: () => import('./editors/contact').then((m) => m.ContactEditor),
    isEmpty: (value) => member(value, 'name') === null,
    layout: block,
    toDraft: (value) => ({ ...objectDraft(value, OBJECT_PARTS.contact), isInternal: booleanDraft(asRecord(value)?.['isInternal']) }),
  },
  server: {
    display: ServerDisplay,
    editor: () => import('./editors/server').then((m) => m.ServerEditor),
    isEmpty: (value) => member(value, 'host') === null,
    layout: block,
    toDraft: (value) => ({ ...objectDraft(value, OBJECT_PARTS.server), ips: ipsDraft(asRecord(value)?.['ips']), aliases: namesDraft(asRecord(value)?.['aliases']) }),
  },
  certificate: {
    display: CertificateDisplay,
    editor: () => import('./editors/certificate').then((m) => m.CertificateEditor),
    isEmpty: (value) => member(value, 'subject') === null,
    layout: block,
    toDraft: asObject(OBJECT_PARTS.certificate),
  },
  secret: {
    display: SecretDisplay,
    editor: () => import('./editors/secret').then((m) => m.SecretEditor),
    isEmpty: (value) => member(value, 'name') === null,
    layout: block,
    toDraft: asObject(OBJECT_PARTS.secret),
  },
  list: {
    display: ListDisplay,
    editor: () => import('./editors/list').then((m) => m.ListEditor),
    isEmpty: (value) => asArray(value).length === 0,
    layout: (field, types) => (entryOf(types, itemShape(field).type).layout(itemShape(field), types) === 'block' ? 'block' : 'wide'),
    toDraft: listDraft,
  },
  table: {
    display: TableDisplay,
    editor: () => import('./editors/table').then((m) => m.TableEditor),
    isEmpty: (value) => asArray(value).length === 0,
    layout: block,
    toDraft: tableDraft,
  },
};

export { UNKNOWN_FIELD_TYPE };

/** Provides the registry to FieldValue, lists and tables (in the app's config, and in tests that show fields). */
export function provideFieldTypes(): Provider {
  return { provide: FIELD_TYPE_REGISTRY, useValue: FIELD_TYPES };
}

/**
 * The entry for a type key in the registry the components use (the `FIELD_TYPE_REGISTRY` token), the unknown-type entry
 * for a key it doesn't have. Call it where `inject` works, or pass the registry; overriding the token changes this, the
 * displays, lists and tables together.
 */
export function fieldType(type: string, types: FieldTypes = inject(FIELD_TYPE_REGISTRY)): FieldTypeEntry {
  return entryOf(types, type);
}

/** True when a field's value counts as empty (the reading page hides it). */
export function isEmptyValue(field: FieldShape, value: unknown, types: FieldTypes = inject(FIELD_TYPE_REGISTRY)): boolean {
  return fieldType(field.type, types).isEmpty(value, field);
}

/** Where a field sits on the record page: `inline`, `wide` or `block`. */
export function layoutOf(field: FieldShape, types: FieldTypes = inject(FIELD_TYPE_REGISTRY)): FieldLayout {
  return fieldType(field.type, types).layout(field, types);
}
