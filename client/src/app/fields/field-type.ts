import { InjectionToken, type Type } from '@angular/core';
import { UnknownDisplay } from './types/unknown';

/**
 * A field as the displays need it: a template or record-only field from the record's layout, a list's item (its
 * `itemType` and `itemSettings`) or a table's column.
 */
export interface FieldShape {
  readonly key: string;
  readonly label: string;
  readonly type: string;
  readonly settings?: Readonly<Record<string, unknown>> | null;
}

/**
 * Where a field sits on the record page: `inline` in the two-column grid of labelled values, `wide` across both
 * columns with its label, or `block` on its own without the grid (servers, contacts, certificates and secrets, which
 * bring their own table or plates).
 */
export type FieldLayout = 'inline' | 'wide' | 'block';

/**
 * A field type as the client knows it, mirroring the server's registry (`GET field-types`): the component that shows a
 * value, the same "has a value" rule the server's completeness check uses, and where the field sits. The editor
 * component joins it in 2b.
 */
export interface FieldTypeEntry {
  readonly display: Type<unknown>;
  readonly isEmpty: (value: unknown, field: FieldShape) => boolean;
  /** Where the field sits; a list also needs the registry, to ask its item type. */
  readonly layout: (field: FieldShape, types: FieldTypes) => FieldLayout;
}

/** The registry: field types by their key. */
export type FieldTypes = Readonly<Record<string, FieldTypeEntry>>;

/**
 * The registry as the app provides it (provideFieldTypes, in field-types.ts). FieldValue, lists and tables read it
 * from here rather than importing it, because the registry lists them: a static import would be circular.
 */
export const FIELD_TYPE_REGISTRY = new InjectionToken<FieldTypes>('FIELD_TYPE_REGISTRY');

/** A type this build doesn't know: its stored JSON, read-only, across the grid. */
export const UNKNOWN_FIELD_TYPE: FieldTypeEntry = {
  display: UnknownDisplay,
  isEmpty: (value) => value === null || value === undefined,
  layout: () => 'wide',
};

/** The entry for a type key; the unknown-type entry for a key the registry doesn't have, whatever it is called. */
export function entryOf(types: FieldTypes, type: string): FieldTypeEntry {
  return Object.hasOwn(types, type) ? types[type]! : UNKNOWN_FIELD_TYPE;
}
