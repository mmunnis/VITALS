import type { FieldTree, ReadonlyFieldTree, ValidationError } from '@angular/forms/signals';
import { cleanValue } from '../../fields/drafts';
import { partLabel } from '../../fields/part-labels';
import { columnsOf } from '../../fields/types/table';
import { itemShape } from '../../fields/types/list';
import { asArray, asRecord } from '../../fields/values';
import { COLUMN_LABELS, type Column, type EditSection, IDENTITY, type RecordDraft } from './edit-model';

/**
 * Where the API says a problem is (spec 1, 10): `name`, `values.vendorName`, `values.supportPortal.url`,
 * `values.environments[<id>].ips[1]`, `values.ports[<row id>].port`, `extraFields[0].key`. Object values and table rows
 * are addressed by their id, so a path still finds its item after people reorder the list; plain lists by index.
 */
export type PathStep = { readonly prop: string } | { readonly id: string } | { readonly index: number };

const STEP = /([^.[\]]+)|\[([^\]]+)\]/g;

export function parsePath(path: string): PathStep[] {
  const steps: PathStep[] = [];
  for (const [, prop, bracket] of path.matchAll(STEP)) {
    if (prop !== undefined) {
      steps.push({ prop });
    } else if (bracket !== undefined) {
      steps.push(/^\d+$/.test(bracket) ? { index: Number(bracket) } : { id: bracket });
    }
  }

  return steps;
}

/** The index of the item with this id (compared ignoring case, as the API writes GUIDs in lower case). */
function indexOfId(items: readonly unknown[], id: string): number {
  return items.findIndex((item) => {
    const own = asRecord(item)?.['id'];
    return typeof own === 'string' && own.toLowerCase() === id.toLowerCase();
  });
}

type Tree = ReadonlyFieldTree<unknown>;

/**
 * One step down from a node, when the draft has what the step names: the child and the step in the draft's terms. The
 * API counts a plain list's items after the blank ones were left out (`cleanValue`), so `fromApi` turns its index into
 * the draft's.
 */
function stepInto(node: Tree, step: PathStep, fromApi: boolean): { readonly node: Tree; readonly step: PathStep } | null {
  const value = node().value();
  const children = node as unknown as Record<string | number, Tree | undefined>;
  if ('prop' in step) {
    const record = asRecord(value);
    const child = record && Object.hasOwn(record, step.prop) ? children[step.prop] : undefined;
    return child ? { node: child, step } : null;
  }

  if (!Array.isArray(value)) {
    return null;
  }

  const index = 'id' in step ? indexOfId(value, step.id) : fromApi ? value.flatMap((item, i) => (cleanValue(item) === null ? [] : [i]))[step.index] : step.index;
  const child = index !== undefined && index >= 0 && index < value.length ? children[index] : undefined;
  return child ? { node: child, step: 'id' in step ? step : { index: index! } } : null;
}

/** Follows the API's path as far as the draft goes: the node it reaches and the steps taken, in the draft's terms. */
function resolve(tree: Tree, path: string): { readonly node: Tree; readonly trail: readonly PathStep[] } {
  let node = tree;
  const trail: PathStep[] = [];
  for (const step of parsePath(path)) {
    const next = stepInto(node, step, true);
    if (!next) {
      break;
    }

    node = next.node;
    trail.push(next.step);
  }

  return { node, trail };
}

/**
 * The node of the form a path points at, or the nearest one above it that the draft has: a server's `ips[1]` is the
 * server's one IP input, and a path to something the page doesn't show lands on the form itself.
 */
export function nodeAt(tree: FieldTree<unknown>, path: string): FieldTree<unknown> {
  return resolve(tree, path).node as FieldTree<unknown>;
}

/** The node at the end of a trail, or null once something on the way is gone (an item removed, a field taken off). */
function follow(tree: Tree, trail: readonly PathStep[]): Tree | null {
  let node = tree;
  for (const step of trail) {
    const next = stepInto(node, step, false);
    if (!next) {
      return null;
    }

    node = next.node;
  }

  return node;
}

function pathOf(steps: readonly PathStep[]): string {
  return steps.map((step) => ('prop' in step ? `.${step.prop}` : 'id' in step ? `[${step.id}]` : `[${step.index}]`)).join('').replace(/^\./, '');
}

/**
 * A problem the API reported: the path it is at in the draft's terms (a plain list's index counts the blank items too),
 * the steps to the node it is placed on, and the value that node had then. It stands until that value changes (then
 * it is the person's new value, which the API hasn't judged yet) or the node goes (its item removed).
 */
export interface PlacedError {
  readonly path: string;
  readonly message: string;
  readonly trail: readonly PathStep[];
  readonly snapshot: string | undefined;
}

/** A placed problem as signal forms shows it on its node (`errors()`) and in the form's `errorSummary()`. */
export interface ServerError extends ValidationError.WithFieldTree {
  readonly kind: 'server';
  readonly message: string;
  readonly path: string;
}

export function isServerError(error: ValidationError): error is ServerError {
  return error.kind === 'server' && typeof (error as Partial<ServerError>).path === 'string';
}

/** The API's errors (a 400's `errors`, or an upgrade's), each message placed on its node. */
export function placeErrors(tree: Tree, errors: Readonly<Record<string, readonly string[]>>): PlacedError[] {
  return Object.entries(errors).flatMap(([path, messages]) => {
    const { node, trail } = resolve(tree, path);
    const steps = parsePath(path);
    const at = pathOf([...trail, ...steps.slice(trail.length)]);
    return messages.map((message) => ({ path: at, message, trail, snapshot: JSON.stringify(node().value()) }));
  });
}

/** The placed problems whose nodes are still there with the values the API refused, as signal forms errors. */
export function standing(tree: Tree, placed: readonly PlacedError[]): ServerError[] {
  return placed.flatMap((error) => {
    const node = follow(tree, error.trail);
    return node && JSON.stringify(node().value()) === error.snapshot ? [{ kind: 'server' as const, message: error.message, path: error.path, fieldTree: node }] : [];
  });
}

/** How the edit page names the place a problem is: "Environments · row 1" and "IP address". */
export interface PathName {
  /** The section, then the field (unless it is alone in its section), then the row. */
  readonly where: readonly string[];
  readonly label: string;
  /** The section the problem is in (its outline entry counts it), or null when it is in none. */
  readonly section: string | null;
}

/** Names the place a path points at, in the words of the edit page. */
export function describePath(path: string, sections: readonly EditSection[], draft: RecordDraft): PathName {
  const steps = parsePath(path);
  const first = steps[0];
  if (first && 'prop' in first && (Object.hasOwn(COLUMN_LABELS, first.prop) as boolean)) {
    return { where: [IDENTITY.title], label: COLUMN_LABELS[first.prop as Column], section: IDENTITY.key };
  }

  if (first && 'prop' in first && (first.prop === 'extraFields' || first.prop === 'extraSections')) {
    const index = steps[1] && 'index' in steps[1] ? steps[1].index : -1;
    const own = first.prop === 'extraFields' ? draft.extraFields[index]?.label : draft.extraSections[index]?.title;
    return { where: ['Added to this record'], label: own ?? (first.prop === 'extraFields' ? 'A field' : 'A section'), section: null };
  }

  const key = first && 'prop' in first && first.prop === 'values' && steps[1] && 'prop' in steps[1] ? steps[1].prop : null;
  const section = key ? sections.find((s) => s.items.some((item) => item.field.key === key)) : undefined;
  const field = section?.items.find((item) => item.field.key === key)?.field;
  if (!section || !field) {
    return { where: [], label: path, section: null };
  }

  const rest = steps.slice(2);
  const named = field.alone ? [section.title] : [section.title, field.label];
  if (rest.length === 0) {
    return { where: [section.title], label: field.label, section: section.key };
  }

  const next = rest[0]!;
  if ('prop' in next) {
    return { where: named, label: partLabel(field.type, next.prop), section: section.key };
  }

  const items = asArray(draft.values[field.key]);
  const index = 'id' in next ? indexOfId(items, next.id) : next.index;
  const isTable = field.type === 'table';
  const isPlain = !isTable && !['contact', 'server', 'certificate', 'secret'].includes(itemShape(field).type);
  const row = `${isPlain ? 'item' : 'row'} ${index >= 0 ? index + 1 : '?'}`;
  const part = rest[1] && 'prop' in rest[1] ? rest[1].prop : null;
  if (!part) {
    return { where: named, label: row.charAt(0).toUpperCase() + row.slice(1), section: section.key };
  }

  const label = isTable ? (columnsOf(field).find((column) => column.key === part)?.label ?? part) : partLabel(itemShape(field).type, part);
  return { where: [...named, row], label, section: section.key };
}
