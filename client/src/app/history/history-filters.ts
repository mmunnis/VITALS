import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { HistoryKind, HistoryPerson } from '../api/types';
import { MarkLamp } from '../audit/mark';
import { Icon, type IconName } from '../shared/icon';

/** What a history is filtered by, as its address says it: kinds (none is every kind), a person, and days. */
export interface HistoryFilters {
  readonly kinds: readonly HistoryKind[];
  /** A user name, or `vitals` for what VITALS did on its own. */
  readonly person: string | null;
  readonly from: string | null;
  readonly to: string | null;
}

/** A kind in the filter: its name, a few words under it, how many saves it has, and its icon. */
export interface KindRow {
  readonly kind: HistoryKind;
  readonly name: string;
  readonly sub: string | null;
  readonly count: number;
  readonly icon: IconName | null;
  /** For the record itself: its class, in a small block, as the plate shows it. */
  readonly cls?: string;
}

/** A quick range of days, from today back. */
export type QuickRange = 'all' | '7' | '30' | 'year';

/**
 * The History tab's filters (the audit history spec, 3.1; choice 2): what changed, a checkbox per kind with how many saves
 * it has; who; when, as a few quick ranges and two dates; and the key to the lamps. Every change goes up as new filters.
 */
@Component({
  selector: 'app-history-filters',
  imports: [Icon, MarkLamp],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let f = filters();
    <fieldset class="hgrp">
      <legend class="hgrp__k"><span class="label">What changed</span></legend>
      <div class="krows">
        @for (row of kinds(); track row.kind) {
          <label class="krow" [class.is-zero]="row.count === 0">
            <input type="checkbox" [checked]="checked(row.kind)" (change)="toggle(row.kind, $any($event.target).checked)" />
            <span class="krow__box" aria-hidden="true"><app-icon name="check" /></span>
            <span class="krow__ico" aria-hidden="true">
              @if (row.icon) {
                <app-icon [name]="row.icon" />
              } @else {
                <span class="cls">{{ row.cls }}</span>
              }
            </span>
            <span class="krow__name">{{ row.name }}@if (row.sub) {<small>{{ row.sub }}</small>}</span>
            <span class="krow__n"><span class="sr-only">, </span>{{ row.count.toLocaleString('en-US') }}<span class="sr-only"> {{ row.count === 1 ? 'save' : 'saves' }}</span></span>
          </label>
        }
      </div>
      <p class="hgrp__k">
        <button class="linkbtn" type="button" (click)="changed.emit({ kinds: [], person: f.person, from: f.from, to: f.to })">Every kind</button>
        <button class="linkbtn" type="button" (click)="changed.emit({ kinds: ['record'], person: f.person, from: f.from, to: f.to })">Only this {{ kind() }}</button>
      </p>
    </fieldset>
    <div class="hgrp">
      <label class="label" for="h-person">Who</label>
      <span class="select select--sm">
        <select id="h-person" [value]="f.person ?? ''" (change)="changed.emit({ kinds: f.kinds, person: $any($event.target).value || null, from: f.from, to: f.to })">
          <option value="">Anyone</option>
          @for (person of people(); track person.userId) {
            <option [value]="person.userName ?? 'vitals'" [selected]="(person.userName ?? 'vitals') === f.person">{{ person.name }}</option>
          }
        </select>
        <app-icon name="down" size="xs" />
      </span>
    </div>
    <fieldset class="hgrp">
      <legend class="label">When</legend>
      <div class="quick" role="group" aria-label="Quick ranges">
        @for (quick of ranges; track quick.range) {
          <button type="button" [attr.aria-pressed]="range() === quick.range" (click)="pick(quick.range)">{{ quick.label }}</button>
        }
      </div>
      <div class="hdates">
        <label>From<input class="input" type="date" [min]="min()" [max]="today()" [value]="f.from ?? ''" (change)="date('from', $any($event.target).value)" /></label>
        <label>To<input class="input" type="date" [min]="min()" [max]="today()" [value]="f.to ?? ''" (change)="date('to', $any($event.target).value)" /></label>
      </div>
    </fieldset>
    <ul class="mkkey" aria-label="What each mark means">
      <li><app-mark kind="create" />Added or created</li>
      <li><app-mark kind="update" />Changed</li>
      <li><app-mark kind="reveal" />Secret viewed</li>
      <li><app-mark kind="review" />Reviewed</li>
      <li><app-mark kind="archive" />Archived</li>
      <li><app-mark kind="export" />Exported</li>
    </ul>
  `,
  styles: `
    :host { display: flex; flex-direction: column; }
    .hgrp { display: flex; flex-direction: column; gap: var(--s-2); min-width: 0; margin: 0; padding: var(--s-3) var(--s-4) var(--s-4); border: 0; border-bottom: var(--line) solid var(--c-hairline); }
    .hgrp > legend { float: left; width: 100%; padding: 0; margin-bottom: var(--s-2); }
    .hgrp > legend + * { clear: both; }
    .hgrp__k { display: flex; align-items: baseline; justify-content: space-between; gap: var(--s-2); }
    .hgrp__k .linkbtn { font-size: var(--fs-xs); font-weight: 600; }
    .select, select { width: 100%; }
    .krows { display: flex; flex-direction: column; gap: var(--s-0); }
    .krow { position: relative; display: grid; grid-template-columns: auto auto minmax(0, 1fr) auto; gap: var(--s-2); align-items: center; min-height: var(--control-h-sm); padding: 0 var(--s-2); margin: 0 calc(-1 * var(--s-2)); border-radius: var(--r-1); cursor: pointer; font-size: var(--fs-md); }
    .krow input { position: absolute; inset: 0; width: 100%; height: 100%; margin: 0; opacity: 0; cursor: pointer; }
    .krow__box { display: grid; place-items: center; width: var(--icon-sm); height: var(--icon-sm); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); color: transparent; }
    .krow input:checked + .krow__box { background: var(--c-block); border-color: var(--c-block); color: var(--c-on-block); }
    .krow input:focus-visible + .krow__box { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
    .krow__ico { color: var(--c-steel); display: inline-flex; }
    .krow__ico .cls { width: var(--icon-sm); height: var(--icon-sm); font-size: var(--fs-2xs); }
    .krow__n { font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); font-variant-numeric: tabular-nums; }
    .krow:hover { background: var(--c-row-hover); }
    .krow:has(input:not(:checked)) .krow__name, .krow.is-zero .krow__name { color: var(--c-steel); }
    .krow small { display: block; font-size: var(--fs-2xs); color: var(--c-steel); line-height: 1.2; }
    .hdates { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-2); }
    .hdates label { display: flex; flex-direction: column; gap: var(--s-1); font-size: var(--fs-xs); color: var(--c-steel); min-width: 0; }
    .hdates .input { height: var(--control-h-sm); padding: 0 var(--s-2); font-size: var(--fs-sm); }
    .quick { display: flex; flex-wrap: wrap; gap: var(--s-1); }
    .quick button { height: calc(var(--control-h-sm) - var(--s-1)); padding: 0 var(--s-2); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-ink); font-size: var(--fs-xs); font-weight: 600; }
    .quick button:hover { border-color: var(--c-ink); }
    .quick button[aria-pressed="true"] { background: var(--c-block); border-color: var(--c-block); color: var(--c-on-block); }
    .mkkey { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-1) var(--s-3); padding: var(--s-3) var(--s-4); font-size: var(--fs-xs); color: var(--c-steel); }
    .mkkey li { display: flex; align-items: center; gap: var(--s-2); }
    @media (forced-colors: active) {
      .krow input:checked + .krow__box { forced-color-adjust: none; background: Highlight; border-color: Highlight; color: HighlightText; }
      .quick button[aria-pressed="true"] { outline: var(--line-2) solid Highlight; }
    }
  `,
})
export class HistoryFiltersPanel {
  readonly kinds = input.required<readonly KindRow[]>();
  readonly people = input.required<readonly HistoryPerson[]>();
  readonly filters = input.required<HistoryFilters>();
  /** "system" or "component", for "Only this system". */
  readonly kind = input.required<string>();
  /** Today, and the first day the history has, as the date fields' bounds. */
  readonly today = input.required<string>();
  readonly min = input<string | null>(null);

  readonly changed = output<HistoryFilters>();

  protected readonly ranges: readonly { range: QuickRange; label: string }[] = [
    { range: 'all', label: 'Any time' },
    { range: '7', label: '7 days' },
    { range: '30', label: '30 days' },
    { range: 'year', label: 'This year' },
  ];

  /** The quick range the dates are, if they are one. */
  readonly range = computed<QuickRange | null>(() => rangeOf(this.filters(), this.today()));

  protected checked(kind: HistoryKind): boolean {
    const kinds = this.filters().kinds;
    return kinds.length === 0 || kinds.includes(kind);
  }

  protected toggle(kind: HistoryKind, on: boolean): void {
    const all = this.kinds().map((k) => k.kind);
    const current = this.filters().kinds.length === 0 ? all : this.filters().kinds;
    const kinds = on ? [...current, kind] : current.filter((k) => k !== kind);
    const ordered = all.filter((k) => kinds.includes(k));
    this.changed.emit({ ...this.filters(), kinds: ordered.length === all.length ? [] : ordered });
  }

  protected pick(range: QuickRange): void {
    this.changed.emit({ ...this.filters(), ...rangeDays(range, this.today()) });
  }

  protected date(which: 'from' | 'to', value: string): void {
    this.changed.emit({ ...this.filters(), [which]: value || null });
  }
}

/** A local day ("2026-10-10") moved by some days. */
export function addDays(day: string, days: number): string {
  const [y, m, d] = day.split('-').map(Number);
  const date = new Date(y!, m! - 1, d! + days);
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

/** The days of a quick range: the last 7 or 30 days with today, this year, or any time. */
export function rangeDays(range: QuickRange, today: string): { from: string | null; to: string | null } {
  switch (range) {
    case '7':
      return { from: addDays(today, -6), to: today };
    case '30':
      return { from: addDays(today, -29), to: today };
    case 'year':
      return { from: `${today.slice(0, 4)}-01-01`, to: today };
    default:
      return { from: null, to: null };
  }
}

/** Which quick range some dates are, if any. */
export function rangeOf(filters: { readonly from: string | null; readonly to: string | null }, today: string): QuickRange | null {
  for (const range of ['all', '7', '30', 'year'] as const) {
    const days = rangeDays(range, today);
    if (days.from === filters.from && days.to === filters.to) {
      return range;
    }
  }

  return null;
}
