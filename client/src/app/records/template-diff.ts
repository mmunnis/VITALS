import type { RecordResponse, Schemas, TemplateVersion } from '../api/types';
import { cleanValue } from '../fields/drafts';
import type { FieldTypes } from '../fields/field-type';
import { columnsOf } from '../fields/types/table';
import { summaryLines } from './edit/summaries';

type FieldDefinition = Schemas['FieldDefinitionResponse'];
type SectionDefinition = Schemas['SectionDefinitionResponse'];

/**
 * The sections and fields every template has (spec 1, 4.2; CoreFields.cs). A version's definition lists them only when
 * it changes their label, help, order, required or pinned flag, so two versions are compared with them filled in.
 */
const CORE_SECTIONS: readonly SectionDefinition[] = [
  { key: 'overview', title: 'Overview', order: 10 },
  { key: 'environments', title: 'Environments', order: 20 },
  { key: 'supportContacts', title: 'Support contacts', order: 30 },
];

const CORE_FIELDS: readonly FieldDefinition[] = [
  { key: 'longDescription', section: 'overview', label: 'Long description', type: 'richText', settings: null, help: null, required: false, order: 10, pinned: false },
  { key: 'environments', section: 'environments', label: 'Servers', type: 'list', settings: { itemType: 'server' }, help: null, required: false, order: 10, pinned: false },
  { key: 'supportContacts', section: 'supportContacts', label: 'Support contacts', type: 'list', settings: { itemType: 'contact' }, help: null, required: false, order: 10, pinned: false },
];

/** A version's sections and fields with the core ones filled in (as the server's CoreFields.WithCore does). */
function effective(version: Pick<TemplateVersion, 'sections' | 'fields'>): { sections: Map<string, SectionDefinition>; fields: Map<string, FieldDefinition> } {
  const sections = new Map(version.sections.map((s) => [s.key, s]));
  for (const core of CORE_SECTIONS) {
    if (!sections.has(core.key)) {
      sections.set(core.key, core);
    }
  }

  const fields = new Map<string, FieldDefinition>();
  for (const field of version.fields) {
    const core = CORE_FIELDS.find((c) => c.key === field.key);
    fields.set(field.key, core ? { ...core, label: field.label, help: field.help, order: field.order, required: field.required, pinned: field.pinned } : field);
  }

  for (const core of CORE_FIELDS) {
    if (!fields.has(core.key)) {
      fields.set(core.key, core);
    }
  }

  return { sections, fields };
}

/** The kinds of effect a change has on the record's value, as the template change notice labels them. */
export type EffectKind = 'fill' | 'keep' | 'move';

/** What the update does to the record's value of one field. */
export interface Effect {
  readonly kind: EffectKind;
  /** "Starts empty", "Value stays", "Moves to this record only", "Takes over Harbor HR’s own field", "Nothing to keep". */
  readonly label: string;
  readonly text: string;
  /** The value, in one line, when the effect shows it. */
  readonly value: string | null;
}

/** An attribute that changed between the versions ("Label: Vendor name → Vendor"). */
export interface AttributeChange {
  readonly name: string;
  readonly before: string;
  readonly after: string;
}

/** One row of the change notice. */
export interface FieldChange {
  readonly key: string;
  readonly label: string;
  readonly type: string;
  /** Where the field is: its section in the new version (added, changed) or the old one (removed). */
  readonly section: string;
  /** Added with a section of its own: "Operations, a new section". */
  readonly newSection: boolean;
  readonly attributes: readonly AttributeChange[];
  readonly effect: Effect;
}

/** The template change notice: every field the new version adds, removes or changes, and what each does to the record. */
export interface TemplateChanges {
  readonly added: readonly FieldChange[];
  readonly removed: readonly FieldChange[];
  readonly changed: readonly FieldChange[];
  /** How many of the record's values move to fields added to it only (none are lost). */
  readonly moving: number;
}

const TYPE_NAMES: Readonly<Record<string, string>> = {
  text: 'Text', richText: 'Rich text', number: 'Number', date: 'Date', checkbox: 'Checkbox', url: 'URL', ipAddress: 'IP address',
  hostName: 'Host name', externalReference: 'Reference', recordLink: 'Link to a system', attachment: 'Attachment', contact: 'Contact',
  server: 'Server', certificate: 'Certificate', secret: 'Secret', list: 'List', table: 'Table',
};

/** A type as the notice names it: "Rich text", "Reference". */
export function typeName(type: string): string {
  return TYPE_NAMES[type] ?? type;
}

/** The short code of a type on the notice ("TEXT", "URL", "REFERENCE"), as the sample prints them. */
export function typeCode(type: string): string {
  return typeName(type).toUpperCase();
}

const yesNo = (value: boolean) => (value ? 'Yes' : 'No');

/**
 * Whether a value of one field fits another, as the server decides when it updates a record (`FieldShape.SameShape`):
 * the same type, a list of the same item type, or a table that keeps every column with its type. When it doesn't, the
 * value moves to a field of the record's own.
 */
export function sameShape(a: FieldDefinition, b: FieldDefinition): boolean {
  if (a.type !== b.type) {
    return false;
  }

  if (a.type === 'list') {
    return (a.settings?.['itemType'] ?? null) === (b.settings?.['itemType'] ?? null);
  }

  if (a.type === 'table') {
    const later = new Map(columnsOf(b).map((column) => [column.key, column.type]));
    return columnsOf(a).every((column) => later.get(column.key) === column.type);
  }

  return true;
}

/** "List · Server", "Table", "URL": a field's type as the notice names it, a list with its items' type. */
function shapeName(field: FieldDefinition): string {
  const item = field.type === 'list' ? field.settings?.['itemType'] : undefined;
  return typeof item === 'string' ? `List · ${typeName(item)}` : typeName(field.type);
}

/**
 * Compares the record's template version with the newest one (both from `GET templates/{id}/versions/{v}`; spec 2,
 * section 3, "Template upgrade") and says, field by field, what accepting does to this record: added fields start empty
 * or take over a field the record already has of its own; removed fields with a value move to fields added to the
 * record only (spec 1, 4.3: no data is lost); changed labels, sections, help and required flags keep the value, and a
 * field whose type differs (a key removed and added again) moves its value to a field of the record's own.
 */
export function templateChanges(record: Pick<RecordResponse, 'name' | 'values' | 'extraFields'>, from: TemplateVersion, to: TemplateVersion, types: FieldTypes): TemplateChanges {
  const before = effective(from);
  const after = effective(to);
  const name = record.name;
  const valueOf = (field: FieldDefinition) => summaryLines(field, record.values[field.key], types).join(' · ') || null;
  const has = (field: FieldDefinition) => cleanValue(record.values[field.key]) !== null;
  const titleIn = (map: Map<string, SectionDefinition>, key: string) => map.get(key)?.title ?? key;

  const added: FieldChange[] = [];
  const removed: FieldChange[] = [];
  const changed: FieldChange[] = [];
  let moving = 0;

  for (const field of after.fields.values()) {
    if (before.fields.has(field.key)) {
      continue;
    }

    const own = record.extraFields.find((f) => f.key === field.key);
    let effect: Effect;
    if (own && sameShape(own, field)) {
      effect = { kind: 'keep', label: `Takes over ${name}’s own field`, text: `${name} already has a ${own.label} field of its own. It becomes this template field, and its value stays:`, value: valueOf(own) };
    } else if (own && has(own)) {
      moving++;
      effect = { kind: 'move', label: 'Moves to this record only', text: `${name} has a field of its own with this key, of another type. Its value moves to a field added to ${name} only, and this one starts empty:`, value: valueOf(own) };
    } else {
      effect = { kind: 'fill', label: 'Starts empty', text: field.help ?? 'Fill it in after the update.', value: null };
    }

    added.push({ key: field.key, label: field.label, type: field.type, section: titleIn(after.sections, field.section), newSection: !before.sections.has(field.section), attributes: [], effect });
  }

  for (const field of before.fields.values()) {
    if (after.fields.has(field.key)) {
      continue;
    }

    const effect: Effect = has(field)
      ? { kind: 'move', label: 'Moves to this record only', text: `Its value stays in ${titleIn(before.sections, field.section)}, as a field added to ${name} only:`, value: valueOf(field) }
      : { kind: 'fill', label: 'Nothing to keep', text: `Empty on ${name}, so the field simply goes.`, value: null };
    if (effect.kind === 'move') {
      moving++;
    }

    removed.push({ key: field.key, label: field.label, type: field.type, section: titleIn(before.sections, field.section), newSection: false, attributes: [], effect });
  }

  for (const field of after.fields.values()) {
    const old = before.fields.get(field.key);
    if (!old) {
      continue;
    }

    const attributes: AttributeChange[] = [];
    if (old.label !== field.label) {
      attributes.push({ name: 'Label', before: old.label, after: field.label });
    }

    if (old.section !== field.section) {
      attributes.push({ name: 'Section', before: titleIn(before.sections, old.section), after: titleIn(after.sections, field.section) });
    }

    if ((old.help ?? '') !== (field.help ?? '')) {
      attributes.push({ name: 'Help', before: old.help ?? 'None', after: field.help ?? 'None' });
    }

    if (old.required !== field.required) {
      attributes.push({ name: 'Required', before: yesNo(old.required), after: yesNo(field.required) });
    }

    const retyped = !sameShape(old, field);
    if (retyped) {
      attributes.push({ name: 'Type', before: shapeName(old), after: shapeName(field) });
    }

    if (attributes.length === 0) {
      continue;
    }

    let effect: Effect;
    if (retyped && has(old)) {
      moving++;
      effect = { kind: 'move', label: 'Moves to this record only', text: `The new type can’t hold the current value, so it moves to a field added to ${name} only, and the template field starts empty:`, value: valueOf(old) };
    } else if (!field.required || old.required || !has(field)) {
      const section = attributes.find((a) => a.name === 'Section');
      effect =
        field.required && !old.required
          ? { kind: 'fill', label: 'Starts empty', text: `${name} has no value yet, so it counts as incomplete until one is filled in.`, value: null }
          : section
            ? { kind: 'keep', label: 'Value stays', text: `It shows under ${section.after} instead${has(field) ? ':' : '.'}`, value: has(field) ? valueOf(field) : null }
            : { kind: 'keep', label: 'Value stays', text: attributes.some((a) => a.name === 'Label') ? `${name}’s value keeps its place under the new label.` : `${name}’s value stays as it is.`, value: null };
    } else {
      effect = { kind: 'keep', label: 'Value stays', text: `${name} has a value, so the new requirement is already met:`, value: valueOf(field) };
    }

    changed.push({ key: field.key, label: field.label, type: field.type, section: titleIn(after.sections, field.section), newSection: false, attributes, effect });
  }

  return { added, removed, changed, moving };
}
