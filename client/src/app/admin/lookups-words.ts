import type { LookupClassReview, LookupUsageValue, LookupValue, UserChange } from '../api/types';
import type { LookupCategory } from '../shared/lookups.service';
import type { Change } from '../records/edit/edit-model';
import { dayWords, longDate, timeOf, who } from './admin-words';

/** A lookup list as the Lookups page shows it. */
export interface LookupListInfo {
  readonly slug: string;
  readonly category: LookupCategory;
  readonly name: string;
  /** One value: "type", "class", "environment", "link type". */
  readonly one: string;
  /** What the plate says under the name. */
  readonly about: string;
  /** What a use is: systems, servers, links. */
  readonly unit: readonly [string, string];
  readonly intro: string;
  /** The Search filter its uses open, if any. */
  readonly filter: string | null;
}

/** The four lists, in the plates' order (the lookups sample). */
export const LOOKUP_LISTS: readonly LookupListInfo[] = [
  {
    slug: 'system-types',
    category: 'SystemType',
    name: 'System types',
    one: 'type',
    about: 'Vended, developed or infrastructure',
    unit: ['system', 'systems'],
    intro: 'Every system has a type. It shows on the record plate and is a filter in the Systems list and Search.',
    filter: 'type',
  },
  {
    slug: 'system-classes',
    category: 'SystemClass',
    name: 'System classes',
    one: 'class',
    about: 'Each with its review cycle in days',
    unit: ['system', 'systems'],
    intro: 'Every system has a class. Its review cycle sets when each record is next due for review, so changing it moves those dates as soon as you save.',
    filter: 'class',
  },
  {
    slug: 'environments',
    category: 'Environment',
    name: 'Environments',
    one: 'environment',
    about: 'Named on each server row',
    unit: ['server', 'servers'],
    intro: 'Each server on a record names its environment. The on-call summary lists Production first, whatever the order here.',
    filter: 'environment',
  },
  {
    slug: 'link-types',
    category: 'LinkType',
    name: 'Link types',
    one: 'link type',
    about: 'Each with the label its other end shows',
    unit: ['link', 'links'],
    intro: 'A link reads one way from each end: the label on the record that has it, the inverse label on the record it points to.',
    filter: null,
  },
];

/** A value as the page edits it. Days are kept as typed. */
export interface LookupRow {
  /** Tells rows apart while codes are typed. */
  readonly key: number;
  readonly code: string;
  readonly label: string;
  readonly days: string;
  readonly inverse: string;
  readonly active: boolean;
  readonly isNew: boolean;
  /** Moved by the person (not just shifted by another's move). */
  readonly moved: boolean;
}

/** "4 systems", "1 link". */
export function plural(n: number, unit: readonly [string, string]): string {
  return `${n} ${n === 1 ? unit[0] : unit[1]}`;
}

/** The saved values as rows, in their order. */
export function rowsOf(values: readonly LookupValue[], firstKey = 0): LookupRow[] {
  return [...values]
    .sort((a, b) => a.sortOrder - b.sortOrder)
    .map((value, i) => ({
      key: firstKey + i,
      code: value.code,
      label: value.label,
      days: value.reviewCycleDays === null ? '' : String(value.reviewCycleDays),
      inverse: value.inverseLabel ?? '',
      active: value.isActive,
      isNew: false,
      moved: false,
    }));
}

/** The strip's "Saved Sep 28 at 10:14 by Sam Whitaker", or "Saved Jan 14, 2025, when VITALS was installed". */
export function savedWords(change: UserChange | null, meId: string | undefined, now: Date): string {
  if (!change) {
    return '';
  }

  const at = new Date(change.at);
  if (change.byId === null) {
    return `Saved ${longDate(at)}, when VITALS was installed`;
  }

  const day = dayWords(at, now);
  return `Saved ${day} at ${timeOf(at)} by ${who(change, meId)}`;
}

/** How a value is used: "4 systems", "14 servers on 7 records"; null when it isn't. */
export function useWords(usage: LookupUsageValue | undefined, list: LookupListInfo): string | null {
  if (!usage || usage.uses === 0) {
    return null;
  }

  const main = plural(usage.uses, list.unit);
  return list.category === 'Environment' ? `${main} on ${plural(usage.records, ['record', 'records'])}` : main;
}

/** What a changed review cycle does to a class's active systems: which reviews move, and which start or stop being overdue. */
export interface CycleImpact {
  readonly moves: string;
  readonly overdue: string | null;
  readonly overdueNames: string | null;
  readonly back: string | null;
  readonly backVerb: string;
}

function joined(names: readonly string[]): string {
  return names.length <= 2 ? names.join(' and ') : `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`;
}

/** The days between two dates written "2026-10-03". */
function daysBetween(from: string, to: string): number {
  return Math.round((Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000);
}

/** Null when the cycle didn't change (or isn't a number yet). */
export function cycleImpact(code: string, days: string, saved: number | null, reviews: readonly LookupClassReview[], today: string): CycleImpact | null {
  const cycle = Number(days);
  if (!days || !Number.isInteger(cycle) || cycle <= 0 || saved === null || cycle === saved) {
    return null;
  }

  const ofClass = reviews.filter((review) => review.classCode.toLowerCase() === code.toLowerCase());
  if (ofClass.length === 0) {
    return { moves: `No systems are class ${code}, so no review dates move.`, overdue: null, overdueNames: null, back: null, backVerb: '' };
  }

  const ages = ofClass.map((review) => ({ name: review.name, age: daysBetween(review.basedOn, today) }));
  const newly = ages.filter((a) => a.age > cycle && a.age <= saved).map((a) => a.name);
  const back = ages.filter((a) => a.age <= cycle && a.age > saved).map((a) => a.name);
  const systems = plural(ofClass.length, [`class ${code} system`, `class ${code} systems`]);
  return {
    moves: `Moves the next review of ${systems} ${Math.abs(cycle - saved)} days ${cycle < saved ? 'earlier' : 'later'}.`,
    overdue: newly.length > 0 ? `${newly.length} ${newly.length === 1 ? 'becomes' : 'become'} overdue:` : null,
    overdueNames: newly.length > 0 ? `${joined(newly)}.` : null,
    back: back.length > 0 ? joined(back) : null,
    backVerb: back.length === 1 ? 'stops being overdue.' : 'stop being overdue.',
  };
}

/** What differs from what is saved, as the save bar and the leave dialog list it. */
export function lookupChanges(saved: readonly LookupRow[], rows: readonly LookupRow[], list: LookupListInfo): Change[] {
  const out: Change[] = [];
  rows.forEach((row, i) => {
    if (row.isNew) {
      const name = row.label || row.code || `a new ${list.one}`;
      out.push({ key: `new-${row.key}`, section: 'Added', label: row.code && row.label ? `${name} (code ${row.code})` : name });
      return;
    }

    const was = saved.find((s) => s.code === row.code);
    if (!was) {
      return;
    }

    if (was.label !== row.label) {
      out.push({ key: `label-${row.code}`, section: row.code, label: `Label “${was.label}” → “${row.label}”` });
    }

    if (list.category === 'SystemClass' && was.days !== row.days) {
      out.push({ key: `days-${row.code}`, section: `Class ${row.code}`, label: `Review cycle ${was.days || 'none'} → ${row.days || 'none'} days` });
    }

    if (list.category === 'LinkType' && was.inverse !== row.inverse) {
      out.push({ key: `inverse-${row.code}`, section: row.code, label: `Inverse “${was.inverse}” → “${row.inverse}”` });
    }

    if (was.active !== row.active) {
      out.push({ key: `active-${row.code}`, section: row.label, label: row.active ? 'Offered again' : 'No longer offered' });
    }

    const from = saved.indexOf(was);
    if (row.moved && from !== i) {
      out.push({ key: `moved-${row.code}`, section: row.label, label: `Moved from ${from + 1} to ${i + 1}` });
    }
  });

  for (const was of saved) {
    if (!rows.some((row) => !row.isNew && row.code === was.code)) {
      out.push({ key: `deleted-${was.code}`, section: 'Deleted', label: was.label });
    }
  }

  return out;
}
