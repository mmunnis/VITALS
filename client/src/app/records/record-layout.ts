import type { LayoutField, LayoutSection, RecordResponse } from '../api/types';
import type { FieldLayout, FieldTypes } from '../fields/field-type';
import { isEmptyValue, layoutOf } from '../fields/field-types';
import { asArray, settingsOf } from '../fields/values';

/** The core field shown as a section's lead prose, without a label (the sample's Overview). */
export const LEAD_FIELD = 'longDescription';

/** A field on the reading page, with where it sits. */
export interface ShownField {
  readonly field: LayoutField;
  readonly value: unknown;
  readonly layout: FieldLayout;
  readonly local: boolean;
}

/** A run of fields shown the same way: lead prose, a grid of labelled values, or one block (a table, plates). */
export type FieldGroup =
  | { readonly kind: 'lead'; readonly field: ShownField }
  | { readonly kind: 'grid'; readonly fields: readonly ShownField[] }
  | { readonly kind: 'block'; readonly field: ShownField; readonly heading: string | null };

/** A section of the reading page. */
export interface ShownSection {
  readonly key: string;
  readonly title: string;
  readonly local: boolean;
  readonly groups: readonly FieldGroup[];
  readonly empty: readonly ShownField[];
  /** The outline's count: how many servers, contacts, certificates and so on the section's lists hold. */
  readonly count: number;
}

/**
 * Lays a record out for reading (sub-project 2 spec 3): the template's sections and fields and the record's own, in
 * the layout's order, each field shown by its type. Pinned fields are left out (the header shows them); empty fields
 * are set aside (the section offers to show them), and a section with nothing to show is left out, so readers never
 * scroll past blanks. Consecutive grid fields share a grid; a lead prose or a block stands alone. The field-type registry
 * is passed in (the page reads it from `FIELD_TYPE_REGISTRY`).
 */
export function readingLayout(record: Pick<RecordResponse, 'layout' | 'values'>, types: FieldTypes): ShownSection[] {
  return record.layout
    .map((section) => shownSection(section, record.values, types))
    .filter((section) => section.groups.length > 0);
}

function shownSection(section: LayoutSection, values: Readonly<Record<string, unknown>>, types: FieldTypes): ShownSection {
  const shown: ShownField[] = [];
  const empty: ShownField[] = [];
  for (const field of section.fields) {
    if (field.pinned) {
      continue;
    }

    const value = values[field.key];
    const item: ShownField = { field, value, layout: layoutOf(field, types), local: field.source === 'record' };
    (isEmptyValue(field, value, types) ? empty : shown).push(item);
  }

  const blocks = shown.filter((f) => f.layout === 'block').length;
  const groups: FieldGroup[] = [];
  for (const item of shown) {
    const last = groups.at(-1);
    // The core long description, and a section's only rich text when it is named as the section is (a database's
    // restore procedure), lead their section as prose, without a label.
    if (item.field.type === 'richText' && (item.field.key === LEAD_FIELD || (shown.length === 1 && item.field.label === section.title))) {
      groups.push({ kind: 'lead', field: item });
    } else if (item.layout === 'block') {
      // A block names itself when the section holds more than it, or when the section's title says something else.
      const heading = shown.length > 1 && (blocks > 1 || item.field.label !== section.title) ? item.field.label : null;
      groups.push({ kind: 'block', field: item, heading });
    } else if (last?.kind === 'grid') {
      groups[groups.length - 1] = { kind: 'grid', fields: [...last.fields, item] };
    } else {
      groups.push({ kind: 'grid', fields: [item] });
    }
  }

  return {
    key: section.key,
    title: section.title,
    local: section.source === 'record',
    groups,
    empty,
    count: shown
      .filter((f) => f.field.type === 'list' || f.field.type === 'table')
      .reduce((total, f) => total + asArray(f.value).length, 0),
  };
}

/** Whether a list field's items are of this type ("server", "contact"). */
export function listOf(field: Pick<LayoutField, 'type' | 'settings'>, itemType: string): boolean {
  return field.type === 'list' && settingsOf(field)['itemType'] === itemType;
}
