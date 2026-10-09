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
 * A field as its editor needs it: the shape, its help text, whether the template requires it, and whether it is alone
 * in its section, so that the section's title names it and the editor shows no label of its own (the sample's servers
 * and support contacts).
 */
export interface EditField extends FieldShape {
  readonly help?: string | null;
  readonly required?: boolean;
  readonly alone?: boolean;
}

/**
 * The marks next to a field's label on the edit page: required, added to this record only, changed since it was
 * loaded, and required but still empty (on a record that was just created); and, in the template editor's preview,
 * whether the draft adds or changes it.
 */
export interface FieldMarks {
  readonly required: boolean;
  readonly local: boolean;
  readonly edited: boolean;
  readonly todo: boolean;
  /** The template editor's preview: the field is new in the draft ("New in v4") or changed in it. */
  readonly draft?: { readonly kind: 'new' | 'changed'; readonly text: string } | null;
}

/**
 * Where a field sits on the record page: `inline` in the two-column grid of labelled values, `wide` across both
 * columns with its label, or `block` on its own without the grid (servers, contacts, certificates and secrets, which
 * bring their own table or plates).
 */
export type FieldLayout = 'inline' | 'wide' | 'block';

/** Loads a type's editor the first time the edit page shows one, so the rich-text editor stays out of the main bundle. */
export type EditorLoader = () => Promise<Type<unknown>>;

/**
 * A field type as the client knows it, mirroring the server's registry (`GET field-types`): the component that shows a
 * value, the same "has a value" rule the server's completeness check uses, where the field sits, the editor that
 * changes it (loaded when needed), and the value as that editor works on it (fields/drafts.ts).
 */
export interface FieldTypeEntry {
  readonly display: Type<unknown>;
  readonly isEmpty: (value: unknown, field: FieldShape) => boolean;
  /** Where the field sits; a list also needs the registry, to ask its item type. */
  readonly layout: (field: FieldShape, types: FieldTypes) => FieldLayout;
  readonly editor: EditorLoader;
  /** The stored value as the editor works on it; lists and tables ask the registry about their items and cells. */
  readonly toDraft: (value: unknown, field: FieldShape, types: FieldTypes) => unknown;
}

/** The registry: field types by their key. */
export type FieldTypes = Readonly<Record<string, FieldTypeEntry>>;

/**
 * The registry as the app provides it (provideFieldTypes, in field-types.ts). FieldValue, lists and tables read it
 * from here rather than importing it, because the registry lists them: a static import would be circular.
 */
export const FIELD_TYPE_REGISTRY = new InjectionToken<FieldTypes>('FIELD_TYPE_REGISTRY');

/** The read-only editor: a value whose type can't be edited here is kept exactly as it is stored. */
export const readOnlyEditor: EditorLoader = () => import('./editors/unknown').then((m) => m.UnknownEditor);

/** A type this build doesn't know: its stored JSON, read-only, across the grid, and sent back untouched. */
export const UNKNOWN_FIELD_TYPE: FieldTypeEntry = {
  display: UnknownDisplay,
  isEmpty: (value) => value === null || value === undefined,
  layout: () => 'wide',
  editor: readOnlyEditor,
  toDraft: (value) => value ?? null,
};

/** The entry for a type key; the unknown-type entry for a key the registry doesn't have, whatever it is called. */
export function entryOf(types: FieldTypes, type: string): FieldTypeEntry {
  return Object.hasOwn(types, type) ? types[type]! : UNKNOWN_FIELD_TYPE;
}

/** Whether the registry knows a type (an unknown one is kept as it is stored). */
export function isKnownType(types: FieldTypes, type: string): boolean {
  return Object.hasOwn(types, type);
}
