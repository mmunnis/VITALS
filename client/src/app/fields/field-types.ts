import { type Provider, inject } from '@angular/core';
import { FIELD_TYPE_REGISTRY, type FieldLayout, type FieldShape, type FieldTypeEntry, type FieldTypes, UNKNOWN_FIELD_TYPE, entryOf } from './field-type';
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
import { TableDisplay } from './types/table';
import { TextDisplay } from './types/text';
import { UrlDisplay } from './types/url';
import { asArray, asRecord, member, settingsOf, text } from './values';

const blank = (value: unknown) => text(value) === null;
const inline = (): FieldLayout => 'inline';
const wide = (): FieldLayout => 'wide';
const block = (): FieldLayout => 'block';

/**
 * The client's field-type registry, keyed by the type keys of `GET field-types` (sub-project 2 spec 4). It mirrors the
 * server's: each entry shows a value, says whether a value is empty by the server's own completeness rule, and says
 * where the field sits. A type added on the server needs one entry here (and its editor in 2b).
 */
export const FIELD_TYPES: FieldTypes = {
  text: {
    display: TextDisplay,
    isEmpty: blank,
    layout: (field) => (settingsOf(field)['multiline'] === true ? 'wide' : 'inline'),
  },
  // The server counts any non-empty text as a value, white space included (RichTextFieldType.HasValue).
  richText: { display: RichTextDisplay, isEmpty: (value) => typeof value !== 'string' || value.length === 0, layout: wide },
  number: { display: NumberDisplay, isEmpty: (value) => typeof value !== 'number', layout: inline },
  // Unlike the server (which counts only a parseable date), a malformed legacy date is a value: the page shows it as it is.
  date: { display: DateDisplay, isEmpty: blank, layout: inline },
  checkbox: { display: CheckboxDisplay, isEmpty: (value) => typeof value !== 'boolean', layout: inline },
  url: { display: UrlDisplay, isEmpty: (value) => (member(value, 'url') ?? text(value)) === null, layout: inline },
  ipAddress: { display: IpAddressDisplay, isEmpty: blank, layout: inline },
  hostName: { display: HostNameDisplay, isEmpty: blank, layout: inline },
  externalReference: { display: ExternalReferenceDisplay, isEmpty: (value) => member(value, 'externalId') === null, layout: inline },
  recordLink: { display: RecordLinkDisplay, isEmpty: (value) => member(value, 'recordId') === null, layout: inline },
  attachment: { display: AttachmentDisplay, isEmpty: (value) => asArray(asRecord(value)?.['attachmentIds']).length === 0, layout: wide },
  contact: { display: ContactDisplay, isEmpty: (value) => member(value, 'name') === null, layout: block },
  server: { display: ServerDisplay, isEmpty: (value) => member(value, 'host') === null, layout: block },
  certificate: { display: CertificateDisplay, isEmpty: (value) => member(value, 'subject') === null, layout: block },
  secret: { display: SecretDisplay, isEmpty: (value) => member(value, 'name') === null, layout: block },
  list: {
    display: ListDisplay,
    isEmpty: (value) => asArray(value).length === 0,
    layout: (field, types) => (entryOf(types, itemShape(field).type).layout(itemShape(field), types) === 'block' ? 'block' : 'wide'),
  },
  table: { display: TableDisplay, isEmpty: (value) => asArray(value).length === 0, layout: block },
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
