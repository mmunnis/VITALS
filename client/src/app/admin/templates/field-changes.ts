import type { TemplateDefinition } from '../../api/types';
import { DEFAULT_SERVER_COLUMNS, SERVER_COLUMNS, kindOf } from './field-kinds';
import { rangeWords } from './settings-words';

type FieldDefinition = TemplateDefinition['fields'][number];
type Settings = Readonly<Record<string, unknown>> | null | undefined;

/** One piece of an attribute's new value; `fresh` marks what the change adds ("DNS aliases" in the columns). */
export interface ValuePart {
  readonly text: string;
  readonly fresh: boolean;
}

/** An attribute a change makes to a field: "Label: Escalation notes → Escalation path". */
export interface AttributeChange {
  readonly name: string;
  readonly before: string;
  readonly after: readonly ValuePart[];
}

/** The longest text a field holds when it doesn't say (TextFieldType.DefaultMaxLength). */
const TEXT_LONGEST = 4000;

/** A link type's label by its code, from the Link types list. */
export type LinkLabel = (code: string) => string;

const n = (value: number) => value.toLocaleString('en-US');
const plain = (text: string): ValuePart[] => [{ text, fresh: false }];
const asNumber = (value: unknown) => (typeof value === 'number' ? value : null);
const asList = (value: unknown): unknown[] => (Array.isArray(value) ? value : []);

function sameJson(a: unknown, b: unknown): boolean {
  return JSON.stringify(a ?? null) === JSON.stringify(b ?? null);
}

/** "Host name, DNS aliases, IP addresses, role": a list of names in a sentence, each after the first lower-cased unless it starts with an acronym. */
function sentenceOf(names: readonly string[]): string {
  return names.map((name, i) => (i === 0 || /^.[A-Z]/.test(name) ? name : name.charAt(0).toLowerCase() + name.slice(1))).join(', ');
}

/** A list of names, before and after, with the ones the change adds marked. */
function namesChange(name: string, before: readonly string[], after: readonly string[], empty: string): AttributeChange {
  const sentence = sentenceOf(after);
  const words = sentence ? sentence.split(', ') : [];
  return {
    name,
    before: sentenceOf(before) || empty,
    after: words.length === 0 ? plain(empty) : words.flatMap((word, i) => [...(i > 0 ? [{ text: ', ', fresh: false }] : []), { text: word, fresh: !before.includes(after[i]!) }]),
  };
}

function serverColumns(settings: Settings): string[] {
  const keys = asList(settings?.['columns']).filter((c): c is string => typeof c === 'string');
  return (keys.length > 0 ? keys : DEFAULT_SERVER_COLUMNS).map((key) => SERVER_COLUMNS.find((c) => c.key === key)?.name ?? key);
}

function columnLabels(settings: Settings): string[] {
  return asList(settings?.['columns']).map((c) => {
    const column = (c ?? {}) as Record<string, unknown>;
    return typeof column['label'] === 'string' && column['label'] ? column['label'] : String(column['key'] ?? '');
  });
}

function linkTypes(settings: Settings, label: LinkLabel): string[] | null {
  const codes = settings?.['linkTypes'];
  return Array.isArray(codes) ? codes.filter((c): c is string => typeof c === 'string').map(label) : null;
}

/** "Depends on or Integrates with", "any link type". */
export function linkTypeWords(settings: Settings, label: LinkLabel): string {
  const labels = linkTypes(settings, label);
  if (!labels) {
    return 'any link type';
  }

  return labels.length <= 1 ? (labels[0] ?? 'no link type') : `${labels.slice(0, -1).join(', ')} or ${labels.at(-1)}`;
}

/**
 * What a type's settings change between two definitions of a field, in the review's words ("Longest: 4,000 → 500
 * characters", "Range: 0 or more → 0 to 50,000", "Columns: … → Host name, DNS aliases, …"). A list compares its items'
 * settings; a setting the review has no words for is "Settings: changed".
 */
export function settingChanges(type: string, before: Settings, after: Settings, label: LinkLabel): AttributeChange[] {
  if (sameJson(before, after)) {
    return [];
  }

  const changes: AttributeChange[] = [];
  const said = new Set<string>();
  const changed = (name: string) => !sameJson(before?.[name], after?.[name]);
  const say = (...names: string[]) => names.forEach((name) => said.add(name));

  switch (type) {
    case 'text':
      if (changed('maxLength')) {
        changes.push({ name: 'Longest', before: n(asNumber(before?.['maxLength']) ?? TEXT_LONGEST), after: plain(`${n(asNumber(after?.['maxLength']) ?? TEXT_LONGEST)} characters`) });
      }

      if (changed('multiline')) {
        changes.push({ name: 'Lines', before: before?.['multiline'] ? 'Several' : 'One', after: plain(after?.['multiline'] ? 'Several' : 'One') });
      }

      say('maxLength', 'multiline');
      break;
    case 'number':
      if (changed('min') || changed('max')) {
        changes.push({ name: 'Range', before: rangeWords(before?.['min'], before?.['max']) || 'Any number', after: plain(rangeWords(after?.['min'], after?.['max']) || 'Any number') });
      }

      say('min', 'max');
      break;
    case 'date':
      if (changed('watch')) {
        changes.push({ name: 'Watched', before: before?.['watch'] ? 'Yes' : 'No', after: plain(after?.['watch'] ? 'Yes' : 'No') });
      }

      say('watch');
      break;
    case 'externalReference':
      if (changed('source')) {
        changes.push({ name: 'The other system', before: String(before?.['source'] ?? 'None'), after: plain(String(after?.['source'] ?? 'None')) });
      }

      say('source');
      break;
    case 'server':
      if (changed('columns')) {
        changes.push(namesChange('Columns', serverColumns(before), serverColumns(after), 'None'));
      }

      say('columns');
      break;
    case 'table':
      if (changed('columns')) {
        changes.push(namesChange('Columns', columnLabels(before), columnLabels(after), 'None'));
      }

      say('columns');
      break;
    case 'recordLink':
      if (changed('linkTypes')) {
        const was = linkTypes(before, label);
        const now = linkTypes(after, label);
        changes.push(was && now ? namesChange('Link types', was, now, 'None') : { name: 'Link types', before: was ? sentenceOf(was) : 'All', after: plain(now ? sentenceOf(now) : 'All') });
      }

      say('linkTypes');
      break;
    case 'list': {
      const item = String(after?.['itemType'] ?? before?.['itemType'] ?? '');
      if (changed('itemType')) {
        changes.push({ name: 'Each item is', before: kindOf(String(before?.['itemType'] ?? '')).name, after: plain(kindOf(item).name) });
      }

      changes.push(...settingChanges(item, before?.['itemSettings'] as Settings, after?.['itemSettings'] as Settings, label));
      say('itemType', 'itemSettings');
      break;
    }
  }

  const names = new Set([...Object.keys(before ?? {}), ...Object.keys(after ?? {})]);
  if ([...names].some((name) => !said.has(name) && changed(name))) {
    changes.push({ name: 'Settings', before: 'As they were', after: plain('Changed') });
  }

  return changes;
}

/** "list of contacts", "Module, Seats, Renews", "up to 120 characters", "Depends on or Integrates with", "watched": what a field's type and settings make of it. */
export function shapeWords(field: FieldDefinition, label: LinkLabel): string[] {
  const settings = field.settings;
  switch (field.type) {
    case 'text': {
      const words: string[] = [];
      if (settings?.['multiline']) {
        words.push('several lines');
      }

      const longest = asNumber(settings?.['maxLength']);
      if (longest !== null) {
        words.push(`up to ${n(longest)} characters`);
      }

      return words;
    }
    case 'number':
      return [rangeWords(settings?.['min'], settings?.['max'])].filter(Boolean);
    case 'date':
      return settings?.['watch'] ? ['watched'] : [];
    case 'externalReference':
      return typeof settings?.['source'] === 'string' ? [settings['source']] : [];
    case 'list':
      return [`list of ${kindOf(String(settings?.['itemType'] ?? '')).plural}`];
    case 'table':
      return [columnLabels(settings).join(', ')].filter(Boolean);
    case 'recordLink':
      return [linkTypeWords(settings, label)];
    default:
      return [];
  }
}

/**
 * Every attribute that differs between two definitions of a field, in the order the review lists them: label, section,
 * help, required, pinned, type, then the type's settings.
 */
export function fieldChanges(before: FieldDefinition, after: FieldDefinition, sections: { readonly before: TemplateDefinition | null; readonly after: TemplateDefinition }, label: LinkLabel): AttributeChange[] {
  const changes: AttributeChange[] = [];
  const titleIn = (definition: TemplateDefinition | null, key: string) => definition?.sections.find((s) => s.key === key)?.title ?? key;
  if (before.label !== after.label) {
    changes.push({ name: 'Label', before: before.label, after: plain(after.label) });
  }

  if (before.section !== after.section) {
    changes.push({ name: 'Section', before: titleIn(sections.before, before.section), after: plain(titleIn(sections.after, after.section)) });
  }

  if ((before.help ?? '') !== (after.help ?? '')) {
    changes.push({ name: 'Help', before: before.help || 'None', after: plain(after.help || 'None') });
  }

  if (before.required !== after.required) {
    changes.push({ name: 'Required', before: before.required ? 'Yes' : 'No', after: plain(after.required ? 'Yes' : 'No') });
  }

  if (before.pinned !== after.pinned) {
    changes.push({ name: 'Pinned', before: before.pinned ? 'Yes' : 'No', after: plain(after.pinned ? 'Yes' : 'No') });
  }

  if (before.type !== after.type) {
    changes.push({ name: 'Type', before: kindOf(before.type).name, after: plain(kindOf(after.type).name) });
    return changes;
  }

  changes.push(...settingChanges(after.type, before.settings, after.settings, label));
  return changes;
}

/** The columns a change adds to a table or to a list of servers ("Seats", "DNS aliases"), which start empty. */
export function newColumns(before: FieldDefinition, after: FieldDefinition): string[] {
  if (after.type === 'table' && before.type === 'table') {
    const had = new Set(asList(before.settings?.['columns']).map((c) => (c as Record<string, unknown>)['key']));
    return asList(after.settings?.['columns']).filter((c) => !had.has((c as Record<string, unknown>)['key'])).map((c) => String((c as Record<string, unknown>)['label'] ?? (c as Record<string, unknown>)['key']));
  }

  if (after.type === 'list' && after.settings?.['itemType'] === 'server') {
    const had = serverColumns(before.settings?.['itemSettings'] as Settings);
    return serverColumns(after.settings?.['itemSettings'] as Settings).filter((name) => !had.includes(name));
  }

  return [];
}
