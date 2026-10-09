import type { FieldImpact, NewerVersion, TemplateDefinition, TemplateReview } from '../../api/types';
import type { FieldTypes } from '../../fields/field-type';
import { summaryLines } from '../../records/edit/summaries';
import { count, listed } from '../admin-words';
import { firstName } from '../users-words';
import { isCoreField } from './draft-model';
import { type AttributeChange, type LinkLabel, fieldChanges, newColumns, shapeWords } from './field-changes';
import { kindOf } from './field-kinds';
import { unitOf } from './template-words';

type FieldDefinition = TemplateDefinition['fields'][number];

/** What a change does to the records, as the change notice labels it: starts empty, stays, moves to the record only, to fix afterwards. */
export interface ReviewEffect {
  readonly kind: 'fill' | 'keep' | 'move' | 'fix';
  readonly label: string;
  readonly text: string;
  /** A value the effect shows, in one line. */
  readonly value: string | null;
}

/** One row of the review's tables: a field added, removed or changed, and what that does. */
export interface ReviewRow {
  /** Added, removed or changed: the row's mark (+, −, Δ). */
  readonly mark: 'add' | 'del' | 'chg';
  readonly key: string;
  readonly label: string;
  /** The type's code ("TXT"). */
  readonly code: string;
  /** "Vendor · list of contacts", "Environments · core field". */
  readonly meta: readonly string[];
  /** The field was renamed: its line says its key stays. */
  readonly keyStays: boolean;
  readonly attributes: readonly AttributeChange[];
  readonly effects: readonly ReviewEffect[];
}

/** One cell of the notice's head: "Fields added 4 · 2 in a new section, Operations". */
export interface ReviewCell {
  readonly label: string;
  readonly count: number;
  readonly note: string;
}

/** Everything the draft changes, compared with the version it starts from. */
export interface ReviewChanges {
  readonly added: readonly ReviewRow[];
  readonly removed: readonly ReviewRow[];
  readonly changed: readonly ReviewRow[];
  /** The new section the added fields go into, and where: "Operations, after License and contract". */
  readonly newSection: string | null;
  readonly cells: readonly ReviewCell[];
}

/** What the review needs besides the review: link types' labels and the field types (to show a value). */
export interface ReviewContext {
  readonly linkLabel: LinkLabel;
  readonly types: FieldTypes;
}

const meta = (...texts: (string | null | undefined | false)[]): string[] => texts.filter((t): t is string => !!t);
const possessive = (name: string) => `${name}’s`;

/** "Harbor HR and Keystone Access", "A, B and 3 others": the records a list names, and how many it doesn't. */
function namesOf(records: readonly { readonly name: string }[], total: number): string {
  const names = records.map((r) => r.name);
  const others = total - names.length;
  return others > 0 ? listed([...names, count(others, 'other')]) : listed(names);
}

function titleIn(definition: TemplateDefinition | null, key: string): string {
  return definition?.sections.find((s) => s.key === key)?.title ?? key;
}

function fieldsOf(definition: TemplateDefinition | null): Map<string, FieldDefinition> {
  return new Map((definition?.fields ?? []).map((f) => [f.key, f]));
}

/** The records whose values break a field's new rules: kept, and their edit pages ask for them to be fixed. */
function fixEffect(impact: FieldImpact | undefined): ReviewEffect[] {
  if (!impact || impact.problemCount === 0) {
    return [];
  }

  const label = `${count(impact.problemCount, 'value')} to fix afterwards`;
  if (impact.problemCount === 1) {
    const only = impact.problems[0]!;
    return [{ kind: 'fix', label, text: `${possessive(only.record.name)} breaks a new rule: ${only.message} It’s kept as it is, and after the update its edit page asks for it to be fixed.`, value: null }];
  }

  return [{ kind: 'fix', label, text: `${namesOf(impact.problems.map((p) => p.record), impact.problemCount)}: each value is kept as it is, and after the update its edit page asks for it to be fixed.`, value: null }];
}

/** What a new field starts as on a record that has nothing for it. */
function emptyWords(field: FieldDefinition, unit: readonly [string, string]): string {
  const required = field.required ? ` Until then, each ${unit[0]} counts as incomplete.` : '';
  switch (field.type) {
    case 'table':
      return `A table with no rows.${required}`;
    case 'list':
      return `An empty list, until each ${unit[0]}’s editor adds ${kindOf(String(field.settings?.['itemType'] ?? '')).plural}.${required}`;
    case 'recordLink':
      return `It doesn’t read the ${unit[1]}’ existing links; editors choose the ${unit[0]}.${required}`;
    default:
      return `Each ${unit[0]}’s editor fills it in when they next edit it.${required}`;
  }
}

function addedRow(field: FieldDefinition, review: TemplateReview, impact: FieldImpact | undefined, total: number, context: ReviewContext): ReviewRow {
  const unit = unitOf(review.template.appliesTo);
  const effects: ReviewEffect[] = [];
  const own = impact?.ownFields ?? [];
  const taking = own.filter((o) => o.sameShape);
  const apart = own.filter((o) => !o.sameShape);
  if (taking.length === 1) {
    const name = taking[0]!.record.name;
    const value = summaryLines(field, taking[0]!.value, context.types).join(' · ') || null;
    effects.push({ kind: 'keep', label: `Takes over ${possessive(name)} own field`, text: `${name} already has a field of its own with this key. When ${name} takes the update, it becomes this field and keeps its value${value ? ':' : '.'}`, value });
  } else if (taking.length > 1) {
    effects.push({ kind: 'keep', label: `Takes over ${taking.length} ${unit[1]}’ own fields`, text: `${namesOf(taking.map((o) => o.record), taking.length)} already have fields of their own with this key. When each takes the update, its field becomes this one and keeps its value.`, value: null });
  }

  for (const o of apart) {
    effects.push({ kind: 'move', label: `Stays apart on ${o.record.name}`, text: `${o.record.name} has a field of its own with this key, of another type. When ${o.record.name} takes the update, its value moves to a field added to ${o.record.name} only, and this one starts empty.`, value: null });
  }

  effects.push(...fixEffect(impact));
  const rest = total - (impact?.ownFieldCount ?? 0);
  if (review.fromVersion === 0) {
    effects.push({ kind: 'fill', label: 'Starts empty', text: field.help || emptyWords(field, unit), value: null });
  } else if (own.length > 0) {
    if (rest > 0) {
      effects.push({ kind: 'fill', label: `Starts empty on the other ${rest}`, text: '', value: null });
    }
  } else {
    effects.push({ kind: 'fill', label: 'Starts empty', text: emptyWords(field, unit), value: null });
  }

  return {
    mark: 'add',
    key: field.key,
    label: field.label,
    code: kindOf(field.type).code,
    meta: meta(titleIn(review.draft, field.section), field.pinned && 'pinned', field.required && 'required', ...shapeWords(field, context.linkLabel)),
    attributes: [],
    keyStays: false,
    effects,
  };
}

function removedRow(field: FieldDefinition, review: TemplateReview, impact: FieldImpact | undefined, total: number): ReviewRow {
  const unit = unitOf(review.template.appliesTo);
  const section = titleIn(review.base, field.section);
  const kept = impact?.withValueCount ?? 0;
  const effects: ReviewEffect[] = [];
  if (kept > 0) {
    const names = namesOf(impact!.withValue, kept);
    effects.push({
      kind: 'move',
      label: 'Moves to those records only',
      text: kept === 1 ? `${names} has a value. It keeps it, in ${section}, as a field of its own.` : `${names} have a value. Each keeps it, in ${section}, as a field of its own.`,
      value: null,
    });
    if (total > kept) {
      effects.push({ kind: 'fill', label: `Nothing to keep on the other ${total - kept}`, text: '', value: null });
    }
  } else {
    effects.push({ kind: 'fill', label: 'Nothing to keep', text: `No ${unit[0]} has a value in it, so the field simply goes.`, value: null });
  }

  return { mark: 'del', key: field.key, label: field.label, code: kindOf(field.type).code, meta: meta(section), attributes: [], keyStays: false, effects };
}

function changedRow(before: FieldDefinition, after: FieldDefinition, attributes: AttributeChange[], review: TemplateReview, impact: FieldImpact | undefined): ReviewRow {
  const unit = unitOf(review.template.appliesTo);
  const names = new Set(attributes.map((a) => a.name));
  const renamed = names.has('Label');
  const moved = names.has('Section');
  const fresh = newColumns(before, after);
  const settings = attributes.some((a) => !['Label', 'Section', 'Help', 'Required', 'Pinned'].includes(a.name));
  const effects: ReviewEffect[] = [];
  const fixes = fixEffect(impact);
  const onlyColumns = fresh.length > 0 && attributes.length === 1;
  if (!onlyColumns) {
    let text = '';
    if (moved) {
      text = `They show under ${titleIn(review.draft, after.section)} instead${after.type === 'date' && after.settings?.['watch'] ? ', and reminders carry on' : ''}.`;
    } else if (after.required && !before.required) {
      text = `Any ${unit[0]} without a value counts as incomplete until one is filled in.`;
    } else if (settings && fixes.length === 0 && fresh.length === 0) {
      text = 'Every value fits the new settings.';
    }

    effects.push({ kind: 'keep', label: renamed ? 'Values stay, under the new label' : 'Values stay', text, value: null });
  }

  effects.push(...fixes);
  if (fresh.length > 0) {
    const what = after.type === 'table' ? 'row' : 'server';
    effects.push({
      kind: 'fill',
      label: fresh.length === 1 ? 'New column starts empty' : 'New columns start empty',
      text: `Each ${what} gets ${fresh.length === 1 ? `an empty ${fresh[0]} cell` : `empty ${listed(fresh)} cells`}. Nothing moves.`,
      value: null,
    });
  }

  const watched = after.type === 'date' && !!after.settings?.['watch'] && !names.has('Watched');
  return {
    mark: 'chg',
    key: after.key,
    label: after.label,
    code: kindOf(after.type).code,
    meta: meta(!moved && titleIn(review.draft, after.section), isCoreField(after.key) && 'core field', watched && 'Watched'),
    keyStays: renamed,
    attributes,
    effects,
  };
}

/** "5 on v3, 2 on v2", "None yet". */
function byVersion(review: TemplateReview): string {
  return review.template.records.length === 0 ? 'None yet' : review.template.records.map((r) => `${r.records} on v${r.version}`).join(', ');
}

/**
 * The publish review (the admin screens spec 4.4, "review first"; the approved sample publish.html): every field the
 * draft adds, removes and changes compared with the version it starts from, what each does to the records that use the
 * template (from the API's impacts: values kept as fields of their own, fields of their own taken over, values to fix
 * afterwards), and the notice's head cells.
 */
export function reviewChanges(review: TemplateReview, context: ReviewContext): ReviewChanges {
  const unit = unitOf(review.template.appliesTo);
  const before = fieldsOf(review.base);
  const after = fieldsOf(review.draft);
  const impacts = new Map(review.fields.map((f) => [f.key, f]));
  const total = review.template.records.reduce((sum, r) => sum + r.records, 0);
  const newSections = new Set(review.draft.sections.filter((s) => !review.base?.sections.some((b) => b.key === s.key)).map((s) => s.key));

  const added = review.draft.fields.filter((f) => !before.has(f.key));
  const removed = (review.base?.fields ?? []).filter((f) => !after.has(f.key));
  const changed = review.draft.fields
    .filter((f) => before.has(f.key))
    .map((f) => ({ before: before.get(f.key)!, after: f, attributes: fieldChanges(before.get(f.key)!, f, { before: review.base, after: review.draft }, context.linkLabel) }))
    .filter((c) => c.attributes.length > 0);

  const inNew = review.fromVersion === 0 ? [] : added.filter((f) => newSections.has(f.section));
  const newKeys = [...new Set(inNew.map((f) => f.section))];
  let newSection: string | null = null;
  if (newKeys.length === 1) {
    const ordered = [...review.draft.sections].sort((a, b) => a.order - b.order);
    const previous = ordered[ordered.findIndex((s) => s.key === newKeys[0]) - 1];
    newSection = `${titleIn(review.draft, newKeys[0]!)}${previous ? `, after ${previous.title}` : ', first'}`;
  } else if (newKeys.length > 1) {
    newSection = listed(newKeys.map((k) => titleIn(review.draft, k)));
  }

  const values = removed.reduce((sum, f) => sum + (impacts.get(f.key)?.withValueCount ?? 0), 0);
  const renamed = changed.filter((c) => c.attributes.some((a) => a.name === 'Label')).length;
  const moved = changed.filter((c) => c.attributes.some((a) => a.name === 'Section')).length;
  const settings = changed.filter((c) => c.attributes.some((a) => !['Label', 'Section', 'Help', 'Required', 'Pinned'].includes(a.name))).length;
  const changedNote = [renamed && `${renamed} renamed`, moved && `${moved} moved`, settings && `${settings} with new settings`].filter(Boolean).join(', ');

  const cells: ReviewCell[] = [
    {
      label: 'Fields added',
      count: added.length,
      note:
        added.length === 0
          ? 'None'
          : review.fromVersion === 0
            ? `In ${count(review.draft.sections.length, 'section')}`
            : newKeys.length === 1
              ? `${inNew.length} in a new section, ${titleIn(review.draft, newKeys[0]!)}`
              : newKeys.length > 1
                ? `${inNew.length} in ${newKeys.length} new sections`
                : 'All in sections it already has',
    },
    {
      label: 'Fields removed',
      count: removed.length,
      note:
        removed.length === 0
          ? 'None'
          : values === 0
            ? `No ${unit[0]} has a value in ${removed.length === 1 ? 'it' : 'them'}`
            : removed.length === 1
              ? `${count(values, unit[0], unit[1])} ${values === 1 ? 'has a value; it keeps it' : 'have a value; they keep it'}`
              : `${count(values, 'value')} on ${unit[1]}; ${values === 1 ? 'it stays' : 'they stay'}`,
    },
    { label: 'Fields changed', count: changed.length, note: changed.length === 0 ? 'None' : changedNote || 'Help and flags only' },
    { label: `${unit[1].charAt(0).toUpperCase()}${unit[1].slice(1)} offered it`, count: total, note: byVersion(review) },
  ];

  return {
    added: added.map((f) => addedRow(f, review, impacts.get(f.key), total, context)),
    removed: removed.map((f) => removedRow(f, review, impacts.get(f.key), total)),
    changed: changed.map((c) => changedRow(c.before, c.after, c.attributes, review, impacts.get(c.after.key))),
    newSection,
    cells,
  };
}

const MARKS = { added: 'add', removed: 'del', changed: 'chg' } as const;

/** A merge note's part in words: "label", "help text", "range". */
function partWords(part: string): string {
  const setting = part.startsWith('settings.') ? part.slice('settings.'.length).split('.')[0]! : null;
  const names: Readonly<Record<string, string>> = {
    label: 'label',
    help: 'help text',
    section: 'section',
    required: 'required setting',
    pinned: 'pinned setting',
    type: 'type',
    order: 'place',
    title: 'title',
    min: 'range',
    max: 'range',
    maxLength: 'longest',
    multiline: 'lines',
    columns: 'columns',
    itemSettings: 'item settings',
    itemType: 'item type',
    linkTypes: 'link types',
    watch: 'watch setting',
    source: 'other system',
  };
  return names[setting ?? part] ?? 'settings';
}

/** An attribute change's name as a part in words ("Range" → "range"). */
function attributeWords(name: string): string {
  const names: Readonly<Record<string, string>> = { Help: 'help text', Required: 'required setting', Pinned: 'pinned setting', Watched: 'watch setting', 'The other system': 'other system', 'Each item is': 'item type' };
  return names[name] ?? name.toLowerCase();
}

/** "label and help text": parts in words, once each. */
function partsWords(words: readonly string[]): string {
  return listed([...new Set(words)]);
}

/**
 * "What Sam's version 4 changed" (the publish sample's conflict state): each field and section the version published
 * since the draft was started changed, with what changed, and what bringing it into the draft does to the draft (the
 * draft's changes win where both changed the same part). `who` is the publisher as the page names them ("Sam", "you").
 */
export function mergeRows(review: TemplateReview, newer: NewerVersion, context: ReviewContext, who = firstName(newer.publishedBy)): ReviewRow[] {
  const base = fieldsOf(review.base);
  const theirs = fieldsOf(newer.definition);
  const mine = fieldsOf(review.draft);
  return newer.notes
    .filter((note) => !(note.change === 'changed' && note.theirParts.every((p) => p === 'order')))
    .map((note): ReviewRow => {
      if (note.isSection) {
        const was = review.base?.sections.find((s) => s.key === note.key);
        const now = newer.definition.sections.find((s) => s.key === note.key);
        const draft = review.draft.sections.find((s) => s.key === note.key);
        return {
          mark: MARKS[note.change],
          key: `section:${note.key}`,
          label: now?.title ?? was?.title ?? note.key,
          code: 'SEC',
          meta: meta('Section'),
          attributes: was && now && was.title !== now.title ? [{ name: 'Title', before: was.title, after: [{ text: now.title, fresh: false }] }] : [],
          keyStays: false,
          effects: [mergeEffect(note, who, newer.version, was && draft && was.title !== draft.title ? ['title'] : [])],
        };
      }

      const old = base.get(note.key);
      const field = theirs.get(note.key) ?? old!;
      const draft = mine.get(note.key);
      const own = old && draft ? fieldChanges(old, draft, { before: review.base, after: review.draft }, context.linkLabel).map((a) => attributeWords(a.name)) : [];
      return {
        mark: MARKS[note.change],
        key: note.key,
        label: field.label,
        code: kindOf(field.type).code,
        meta: meta(titleIn(theirs.has(note.key) ? newer.definition : review.base, field.section)),
        keyStays: false,
        attributes: note.change === 'changed' && old && theirs.has(note.key) ? fieldChanges(old, theirs.get(note.key)!, { before: review.base, after: newer.definition }, context.linkLabel) : [],
        effects: [mergeEffect(note, who, newer.version, own)],
      };
    });
}

/** What bringing a newer version's change into the draft does, given what the draft itself changed (`mine`, in words). */
function mergeEffect(note: NewerVersion['notes'][number], who: string, version: number, mine: readonly string[]): ReviewEffect {
  const what = note.isSection ? 'section' : 'field';
  switch (note.change) {
    case 'added':
      return note.keptAll
        ? { kind: 'keep', label: 'Yours kept', text: `Your draft has a ${what} with this key too, and keeps yours.`, value: null }
        : { kind: 'fix', label: 'Not in your draft', text: `Publishing your draft as it is would remove it again. Bringing version ${version} in adds it to your draft.`, value: null };
    case 'removed':
      return note.keptAll
        ? { kind: 'keep', label: 'Kept in your draft', text: 'You changed it, so your draft keeps it. Remove it yourself if it should go.', value: null }
        : { kind: 'move', label: `Removed in version ${version}`, text: `Publishing your draft as it is would bring it back. Bringing version ${version} in removes it from your draft too${what === 'field' ? '; records keep their values' : ''}.`, value: null };
    default: {
      if (note.keptAll) {
        return { kind: 'keep', label: 'Stays removed', text: `You removed it from your draft, so ${possessive(who)} change doesn’t come in.`, value: null };
      }

      const theirs = note.theirParts.filter((p) => p !== 'order').map(partWords);
      const taken = note.theirParts.filter((p) => p !== 'order' && !note.kept.includes(p)).map(partWords);
      if (mine.length === 0) {
        return { kind: 'fix', label: 'Not in your draft', text: `Publishing your draft as it is would undo it. Bringing version ${version} in takes ${possessive(who)} ${partsWords(theirs)}.`, value: null };
      }

      if (taken.length === 0) {
        return { kind: 'keep', label: 'Yours kept', text: `You changed its ${partsWords(note.kept.map(partWords))} too. Your draft keeps yours.`, value: null };
      }

      return {
        kind: 'keep',
        label: 'Both kept',
        text: `You changed its ${partsWords(mine)} and ${who} its ${partsWords(theirs)}. Your draft takes ${possessive(who)} ${partsWords(taken)} and keeps your ${partsWords(mine)}.`,
        value: null,
      };
    }
  }
}
