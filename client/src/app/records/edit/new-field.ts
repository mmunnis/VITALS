import type { FieldDefinition, SectionDefinition } from './edit-model';

/** The longest key the API accepts (spec 1, 4.4: `^[a-z][A-Za-z0-9]{0,63}$`). */
const KEY_MAX = 64;

/**
 * A key made from a label, as the API wants keys: "Maintenance window" → "maintenanceWindow"; a label with no letters
 * or digits gives "field". Taken keys get a number: "maintenanceWindow2".
 */
export function keyFor(label: string, taken: ReadonlySet<string>, fallback = 'field'): string {
  const words = label
    .normalize('NFKD')
    .replace(/[^A-Za-z0-9]+/g, ' ')
    .trim()
    .split(' ')
    .filter((word) => word.length > 0);
  let base = words.map((word, i) => (i === 0 ? word.toLowerCase() : word.charAt(0).toUpperCase() + word.slice(1).toLowerCase())).join('');
  base = base.replace(/^[^a-z]+/, '');
  if (!base) {
    base = fallback;
  }

  base = base.slice(0, KEY_MAX);
  let key = base;
  for (let n = 2; taken.has(key); n++) {
    key = `${base.slice(0, KEY_MAX - String(n).length)}${n}`;
  }

  return key;
}

/** What "Add field to this record" asks for. */
export interface NewField {
  readonly type: string;
  readonly label: string;
  readonly help: string;
  /** An existing section's key, or '' for a new section titled `sectionTitle`. */
  readonly section: string;
  readonly sectionTitle: string;
  /** A list's item type. */
  readonly itemType: string;
  /** A table's columns. */
  readonly columns: readonly { readonly label: string; readonly type: string }[];
}

/**
 * The record-only field (and section, when a new one was asked for) that "Add field to this record" adds: keys made
 * from the labels and unique on the record, the field last in its section, a new section last on the page.
 */
export function newFieldDefinition(
  input: NewField,
  existing: {
    readonly fieldKeys: ReadonlySet<string>;
    /** Every section key the record has, the ones the page doesn't show (with no fields) included. */
    readonly sectionKeys: ReadonlySet<string>;
    readonly sections: readonly { readonly key: string; readonly order: number; readonly fieldOrders: readonly number[] }[];
  },
): { readonly field: FieldDefinition; readonly section: SectionDefinition | null } {
  let section: SectionDefinition | null = null;
  let sectionKey = input.section;
  let order = 10;
  if (!sectionKey) {
    sectionKey = keyFor(input.sectionTitle, new Set([...existing.sectionKeys, ...existing.sections.map((s) => s.key)]), 'section');
    section = { key: sectionKey, title: input.sectionTitle.trim(), order: Math.max(0, ...existing.sections.map((s) => s.order)) + 10 };
  } else {
    order = Math.max(0, ...(existing.sections.find((s) => s.key === sectionKey)?.fieldOrders ?? [])) + 10;
  }

  const settings =
    input.type === 'list'
      ? { itemType: input.itemType }
      : input.type === 'table'
        ? {
            columns: input.columns.reduce<{ key: string; label: string; type: string }[]>(
              (columns, column) => [...columns, { key: keyFor(column.label, new Set([...columns.map((c) => c.key), 'id']), 'column'), label: column.label.trim(), type: column.type }],
              [],
            ),
          }
        : null;
  return {
    field: {
      key: keyFor(input.label, existing.fieldKeys),
      section: sectionKey,
      label: input.label.trim(),
      type: input.type,
      settings,
      help: input.help.trim() || null,
      required: false,
      order,
      pinned: false,
    },
    section,
  };
}
