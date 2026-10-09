import type { DraftProblem, PublishedField, SaveTemplateDraftRequest, Schemas, TemplateDefinition } from '../../api/types';
import { keyFor } from '../../records/edit/new-field';
import { kindOf } from './field-kinds';

type FieldDefinition = Schemas['FieldDefinitionResponse'];

/** Settings as the editor changes them. */
export type Settings = Readonly<Record<string, unknown>>;

/**
 * A field as the editor works on it: its definition, and an id of the editor's own that stays while its key follows its
 * label (a field not yet published) or changes.
 */
export interface DraftField {
  readonly id: string;
  readonly key: string;
  readonly label: string;
  readonly type: string;
  readonly settings: Settings | null;
  readonly help: string;
  readonly required: boolean;
  readonly pinned: boolean;
}

/** A section with its fields, in the order the edit page shows them. A section's key never changes, so it is its id. */
export interface DraftSection {
  readonly key: string;
  readonly title: string;
  readonly fields: readonly DraftField[];
}

/** The draft as the editor works on it: the sections, in order, each with its fields in order. */
export interface DraftModel {
  readonly sections: readonly DraftSection[];
}

/** The sections and fields every template has (Vitals.Core's CoreFields): they can't be removed, retyped or moved out. */
export const CORE_SECTIONS: readonly string[] = ['overview', 'environments', 'supportContacts'];
export const CORE_FIELDS: Readonly<Record<string, string>> = { longDescription: 'overview', environments: 'environments', supportContacts: 'supportContacts' };

export function isCoreSection(key: string): boolean {
  return CORE_SECTIONS.includes(key);
}

export function isCoreField(key: string): boolean {
  return Object.hasOwn(CORE_FIELDS, key);
}

/**
 * The model of a definition: sections by their order, each field under its section by its order. A field whose section
 * the definition doesn't have keeps it, under a section of that key (the draft's problems say so).
 */
export function toModel(definition: Pick<TemplateDefinition, 'sections' | 'fields'>): DraftModel {
  const sections = [...definition.sections].sort((a, b) => a.order - b.order).map((s) => ({ key: s.key, title: s.title, fields: [] as DraftField[] }));
  const taken = new Set<string>();
  for (const field of [...definition.fields].sort((a, b) => a.order - b.order)) {
    let section = sections.find((s) => s.key === field.section);
    if (!section) {
      section = { key: field.section, title: '', fields: [] };
      sections.push(section);
    }

    let id = `f:${field.key}`;
    for (let n = 2; taken.has(id); n++) {
      id = `f:${field.key}#${n}`;
    }

    taken.add(id);
    section.fields.push({ id, key: field.key, label: field.label, type: field.type, settings: field.settings ?? null, help: field.help ?? '', required: field.required, pinned: field.pinned });
  }

  return { sections };
}

/** Where each section and field of a saved definition was, so the draft's problems (by index) find their way back. */
export interface SentOrder {
  readonly sections: readonly string[];
  readonly fields: readonly string[];
}

/** The definition of a model, as a draft saves it (orders 10, 20, …), and where each section and field went. */
export function toDefinition(model: DraftModel): { readonly sections: SaveTemplateDraftRequest['sections']; readonly fields: SaveTemplateDraftRequest['fields']; readonly sent: SentOrder } {
  const sections = model.sections.map((s, i) => ({ key: s.key, title: s.title, order: (i + 1) * 10 }));
  const fields = model.sections.flatMap((s) =>
    s.fields.map((f, i) => ({ key: f.key, section: s.key, label: f.label, type: f.type, settings: f.settings ?? null, help: f.help.trim() || null, required: f.required, order: (i + 1) * 10, pinned: f.pinned })),
  );
  return { sections, fields, sent: { sections: model.sections.map((s) => s.key), fields: model.sections.flatMap((s) => s.fields.map((f) => f.id)) } };
}

/** Every field, with its section. */
export function allFields(model: DraftModel): { readonly field: DraftField; readonly section: DraftSection }[] {
  return model.sections.flatMap((section) => section.fields.map((field) => ({ field, section })));
}

export function findField(model: DraftModel, id: string | null): { readonly field: DraftField; readonly section: DraftSection } | null {
  return id === null ? null : (allFields(model).find((f) => f.field.id === id) ?? null);
}

function replaceSections(model: DraftModel, sections: readonly DraftSection[]): DraftModel {
  return { ...model, sections };
}

function mapSection(model: DraftModel, key: string, change: (section: DraftSection) => DraftSection): DraftModel {
  return replaceSections(model, model.sections.map((s) => (s.key === key ? change(s) : s)));
}

/** A section moved up (-1) or down (1). */
export function moveSection(model: DraftModel, key: string, by: -1 | 1): DraftModel {
  const sections = [...model.sections];
  const from = sections.findIndex((s) => s.key === key);
  const to = from + by;
  if (from < 0 || to < 0 || to >= sections.length) {
    return model;
  }

  sections.splice(to, 0, ...sections.splice(from, 1));
  return replaceSections(model, sections);
}

/** A field moved up (-1) or down (1) in its section, or to another place there (dragging). */
export function moveField(model: DraftModel, id: string, by: number): DraftModel {
  const found = findField(model, id);
  if (!found) {
    return model;
  }

  const fields = [...found.section.fields];
  const from = fields.findIndex((f) => f.id === id);
  const to = Math.max(0, Math.min(fields.length - 1, from + by));
  if (to === from) {
    return model;
  }

  fields.splice(to, 0, ...fields.splice(from, 1));
  return mapSection(model, found.section.key, (s) => ({ ...s, fields }));
}

/** A field moved to the end of another section. */
export function moveFieldTo(model: DraftModel, id: string, sectionKey: string): DraftModel {
  const found = findField(model, id);
  if (!found || found.section.key === sectionKey || !model.sections.some((s) => s.key === sectionKey)) {
    return model;
  }

  return replaceSections(
    model,
    model.sections.map((s) =>
      s.key === found.section.key ? { ...s, fields: s.fields.filter((f) => f.id !== id) } : s.key === sectionKey ? { ...s, fields: [...s.fields, found.field] } : s,
    ),
  );
}

/** A new section, last, untitled until it is given a title; its key is made once, from its title or "section", and never shown. */
export function addSection(model: DraftModel, title = ''): { readonly model: DraftModel; readonly key: string } {
  const key = keyFor(title, new Set(model.sections.map((s) => s.key)), 'section');
  return { model: replaceSections(model, [...model.sections, { key, title, fields: [] }]), key };
}

export function renameSection(model: DraftModel, key: string, title: string): DraftModel {
  return mapSection(model, key, (s) => ({ ...s, title }));
}

/** An empty section that isn't a core one goes. */
export function removeSection(model: DraftModel, key: string): DraftModel {
  const section = model.sections.find((s) => s.key === key);
  return section && section.fields.length === 0 && !isCoreSection(key) ? replaceSections(model, model.sections.filter((s) => s.key !== key)) : model;
}

let lastNew = 0;

/** A new field's id. */
export function newFieldId(): string {
  return `n${++lastNew}`;
}

/** A field added last in its section. */
export function addField(model: DraftModel, sectionKey: string, field: DraftField): DraftModel {
  return mapSection(model, sectionKey, (s) => ({ ...s, fields: [...s.fields, field] }));
}

export function updateField(model: DraftModel, id: string, change: Partial<Omit<DraftField, 'id'>>): DraftModel {
  return replaceSections(
    model,
    model.sections.map((s) => (s.fields.some((f) => f.id === id) ? { ...s, fields: s.fields.map((f) => (f.id === id ? { ...f, ...change } : f)) } : s)),
  );
}

export function removeField(model: DraftModel, id: string): DraftModel {
  return replaceSections(model, model.sections.map((s) => ({ ...s, fields: s.fields.filter((f) => f.id !== id) })));
}

/**
 * The keys a new field can't have: every other field's, and every key a published version has (a removed field's
 * included: its records still have values under it).
 */
export function keysBut(model: DraftModel, id: string | null, published: readonly PublishedField[] = []): Set<string> {
  return new Set([...allFields(model).filter((f) => f.field.id !== id).map((f) => f.field.key), ...published.map((p) => p.key)]);
}

/** The key a new field gets from its label: unique, "field" when the label has no letters. */
export function keyFromLabel(model: DraftModel, id: string | null, label: string, published: readonly PublishedField[] = []): string {
  return keyFor(label, keysBut(model, id, published));
}

/** A field published in some version: its key and type (and a list's item type) are fixed from then. */
export function publishedField(published: readonly PublishedField[], key: string): PublishedField | null {
  return published.find((p) => p.key === key) ?? null;
}

/**
 * The published field a draft's field is, if it is one: its key and type are then fixed. A field the draft added is
 * never one, whatever key it is given (its editor id isn't the key's).
 */
export function fixedField(field: DraftField, published: readonly PublishedField[]): PublishedField | null {
  return field.id === `f:${field.key}` ? publishedField(published, field.key) : null;
}

/** A base version's field, by key. */
export function baseField(base: TemplateDefinition | null, key: string): FieldDefinition | null {
  return base?.fields.find((f) => f.key === key) ?? null;
}

/**
 * The fields the draft removed: in the version it started from, not in the draft. Each stays in its section, hatched,
 * with Put back, until the draft is published or discarded.
 */
export function goneFields(model: DraftModel, base: TemplateDefinition | null): FieldDefinition[] {
  const keys = new Set(allFields(model).map((f) => f.field.key));
  return (base?.fields ?? []).filter((f) => !keys.has(f.key)).sort((a, b) => a.order - b.order);
}

/** A removed field put back as it was in the version the draft started from, last in its section (or the first one). */
export function putBack(model: DraftModel, field: FieldDefinition): DraftModel {
  const section = model.sections.find((s) => s.key === field.section) ?? model.sections[0];
  if (!section) {
    return model;
  }

  return addField(model, section.key, {
    id: `f:${field.key}`,
    key: field.key,
    label: field.label,
    type: field.type,
    settings: field.settings ?? null,
    help: field.help ?? '',
    required: field.required,
    pinned: field.pinned,
  });
}

/** Settings with what doesn't count left out: empty strings, nulls and false (so `{}` and `{"watch":false}` are the same). */
function canon(value: unknown): string {
  if (Array.isArray(value)) {
    return `[${value.map(canon).join(',')}]`;
  }

  if (value !== null && typeof value === 'object') {
    const record = value as Record<string, unknown>;
    return `{${Object.keys(record)
      .sort()
      .filter((k) => record[k] !== '' && record[k] !== null && record[k] !== undefined && record[k] !== false)
      .map((k) => `${k}:${canon(record[k])}`)
      .join(',')}}`;
  }

  return JSON.stringify(value);
}

/** Whether two settings say the same. */
export function sameSettings(a: Settings | null | undefined, b: Settings | null | undefined): boolean {
  return canon(a ?? {}) === canon(b ?? {});
}

/** What changed in a field since the version the draft started from: "renamed from …", "moved from …", "help text", … */
export function aspects(field: DraftField, sectionKey: string, base: TemplateDefinition | null): string[] {
  const was = baseField(base, field.key);
  if (!was) {
    return [];
  }

  const changed: string[] = [];
  if (was.label !== field.label) {
    changed.push(`renamed from “${was.label}”`);
  }

  if (was.section !== sectionKey) {
    changed.push(`moved from ${base?.sections.find((s) => s.key === was.section)?.title ?? was.section}`);
  }

  if ((was.help ?? '') !== field.help) {
    changed.push('help text');
  }

  if (was.required !== field.required) {
    changed.push(field.required ? 'now required' : 'no longer required');
  }

  if (was.pinned !== field.pinned) {
    changed.push(field.pinned ? 'now pinned' : 'no longer pinned');
  }

  if (was.type !== field.type || !sameSettings(was.settings, field.settings)) {
    changed.push(`${kindOf(field.type).name.toLowerCase()} settings`);
  }

  return changed;
}

/** A field's mark against the version the draft started from: new, changed, or neither. Nothing is new in a template not yet published. */
export function fieldMark(field: DraftField, sectionKey: string, base: TemplateDefinition | null): 'new' | 'changed' | null {
  if (!base) {
    return null;
  }

  return !baseField(base, field.key) ? 'new' : aspects(field, sectionKey, base).length > 0 ? 'changed' : null;
}

/** A section's mark: new, renamed, or neither. */
export function sectionMark(section: DraftSection, base: TemplateDefinition | null): 'new' | 'renamed' | null {
  if (!base) {
    return null;
  }

  const was = base.sections.find((s) => s.key === section.key);
  return !was ? 'new' : was.title !== section.title ? 'renamed' : null;
}

/** One change since the version the draft started from: where (a section's title) and what. */
export interface DraftChange {
  readonly where: string;
  readonly what: string;
}

/** Everything the draft changes since the version it started from, section by section. */
export function changesSince(model: DraftModel, base: TemplateDefinition | null): DraftChange[] {
  if (!base) {
    return [];
  }

  const changes: DraftChange[] = [];
  const gone = goneFields(model, base);
  for (const section of model.sections) {
    const where = section.title || 'Untitled section';
    const mark = sectionMark(section, base);
    if (mark === 'new') {
      changes.push({ where, what: 'Section added' });
    } else if (mark === 'renamed') {
      changes.push({ where, what: `Section renamed from “${base.sections.find((s) => s.key === section.key)!.title}”` });
    }

    for (const field of section.fields) {
      if (!baseField(base, field.key)) {
        changes.push({ where, what: `${field.label || 'A new field'}: added` });
      } else {
        const changed = aspects(field, section.key, base);
        if (changed.length > 0) {
          changes.push({ where, what: `${field.label}: ${changed.join(', ')}` });
        }
      }
    }

    for (const field of gone.filter((f) => f.section === section.key)) {
      changes.push({ where, what: `${field.label}: removed` });
    }
  }

  for (const field of gone.filter((f) => !model.sections.some((s) => s.key === f.section))) {
    changes.push({ where: base.sections.find((s) => s.key === field.section)?.title ?? field.section, what: `${field.label}: removed` });
  }

  for (const section of base.sections.filter((s) => !model.sections.some((m) => m.key === s.key))) {
    changes.push({ where: section.title, what: 'Section removed' });
  }

  return changes;
}

/** A problem of the draft, found again: on a section or a field (by the editor's ids), at the rest of its path. */
export interface PlacedProblem {
  readonly section: string | null;
  readonly field: string | null;
  /** The rest of the path: "title", "label", "settings.min", "settings.columns[2].label". */
  readonly at: string;
  readonly message: string;
}

/** The draft's problems (paths into the definition saved) placed on the sections and fields they are about. */
export function placeProblems(problems: readonly DraftProblem[], sent: SentOrder): PlacedProblem[] {
  return problems.map((problem) => {
    const match = /^(sections|fields)\[(\d+)\]\.?(.*)$/.exec(problem.path);
    if (!match) {
      return { section: null, field: null, at: problem.path, message: problem.message };
    }

    const index = Number(match[2]);
    return match[1] === 'sections'
      ? { section: sent.sections[index] ?? null, field: null, at: match[3]!, message: problem.message }
      : { section: null, field: sent.fields[index] ?? null, at: match[3]!, message: problem.message };
  });
}

/** What part of a field a problem's path is about, in the panel's words. */
export function partName(at: string): string {
  const column = /^settings\.columns\[(\d+)\]/.exec(at);
  if (column) {
    return `Column ${Number(column[1]) + 1}`;
  }

  const names: Readonly<Record<string, string>> = {
    label: 'Label',
    key: 'Key',
    type: 'Type',
    section: 'Section',
    'settings.maxLength': 'Longest',
    'settings.min': 'Smallest',
    'settings.max': 'Largest',
    'settings.itemType': 'Each item is',
    'settings.columns': 'Columns',
    'settings.source': 'The other system',
    'settings.watch': 'Watched',
    'settings.itemSettings.columns': 'Columns its servers show',
    'settings.itemSettings.maxLength': 'Longest',
  };
  const exact = names[at];
  if (exact) {
    return exact;
  }

  if (at.startsWith('settings.linkTypes') || at.startsWith('settings.itemSettings.linkTypes')) {
    return 'Link types';
  }

  return at.startsWith('settings') ? 'Settings' : at || 'Field';
}

/** Where a problem is, as the problems notice links to it: "License and contract › License count › Smallest". */
export function problemWhere(problem: PlacedProblem, model: DraftModel): string {
  if (problem.section !== null) {
    const index = model.sections.findIndex((s) => s.key === problem.section);
    const section = model.sections[index];
    return `${section?.title || `Section ${index + 1}`} › ${problem.at === 'title' ? 'Title' : partName(problem.at)}`;
  }

  const found = findField(model, problem.field);
  if (!found) {
    return problem.at || 'The draft';
  }

  return `${found.section.title || 'Untitled section'} › ${found.field.label || 'New field'} › ${partName(problem.at)}`;
}
