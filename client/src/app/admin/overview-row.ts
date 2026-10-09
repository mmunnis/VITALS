import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon, type IconName } from '../shared/icon';
import { AdminIcon, type AdminIconName } from './admin-icon';

/** One fact on a row: a small data tag, as a panel shows its meters. */
export interface Fact {
  readonly label: string;
  readonly value: string;
  readonly small?: string;
  /** `txt` for words, `mono` for a code. */
  readonly kind?: 'txt' | 'mono';
  /** `warn` (amber), `crit` (red), `on` (a green lamp). */
  readonly tone?: 'warn' | 'crit' | 'on';
  readonly swatch?: string;
}

/** One admin page in the directory. */
export interface Row {
  readonly title: string;
  /** Null for a page that isn't there yet (the templates list arrives with 6b). */
  readonly link: string | null;
  readonly icon: { readonly shared: IconName } | { readonly admin: AdminIconName };
  readonly purpose: string;
  readonly changed: string;
  readonly facts: readonly Fact[];
  readonly tag?: string;
}

/**
 * A row of the Administration overview (the sample's `.dir__row`): the page's icon on a dark spine, its name (the whole
 * row is its link), what it is for and its last change, and its readouts as data tags.
 */
@Component({
  selector: 'app-overview-row',
  imports: [AdminIcon, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'dir__row', '[class.is-off]': '!row().link' },
  template: `
    @let r = row();
    <span class="dir__spine" aria-hidden="true">
      @if ('shared' in r.icon) {
        <app-icon [name]="r.icon.shared" />
      } @else {
        <app-admin-icon [name]="r.icon.admin" />
      }
    </span>
    <div class="dir__main">
      <h3 class="dir__title">
        @if (r.link) {
          <a [routerLink]="r.link">{{ r.title }}</a>
        } @else {
          <span>{{ r.title }}</span>
        }
        @if (r.tag) {
          <span class="viewonly"><app-icon name="eye" size="xs" />{{ r.tag }}</span>
        }
      </h3>
      <p class="dir__purpose">{{ r.purpose }}</p>
      <p class="dir__changed">{{ r.changed }}</p>
    </div>
    <div class="dir__facts">
      @for (fact of r.facts; track fact.label) {
        <span class="dtag" [class.dtag--owarn]="fact.tone === 'warn'" [class.dtag--ocrit]="fact.tone === 'crit'" [class.dtag--on]="fact.tone === 'on'">
          <span class="dtag__k">{{ fact.label }}</span>
          <span class="dtag__v" [class.dtag__v--txt]="fact.kind === 'txt'" [class.dtag__v--mono]="fact.kind === 'mono'">
            @if (fact.swatch) {
              <span class="swatch" aria-hidden="true" [style.background]="fact.swatch"></span>
            }
            {{ fact.value }}@if (fact.small) {<small>{{ fact.small }}</small>}
          </span>
        </span>
      }
    </div>
    <span class="dir__go" aria-hidden="true">
      @if (r.link) {
        <app-icon name="chev" />
      }
    </span>
  `,
  styles: `
    :host { --dir-facts-w: 460px; position: relative; display: grid; grid-template-columns: var(--spine-w) minmax(0, 1fr) minmax(0, var(--dir-facts-w)) var(--control-h); border-bottom: var(--line) solid var(--c-hairline); }
    .dir__spine { display: grid; place-items: center; background: var(--c-rail); color: var(--c-rail-ink-strong); border-right: var(--line-2) solid var(--c-plate-edge); transition: box-shadow var(--dur) var(--ease); }
    .dir__spine .ico { width: var(--icon-md); height: var(--icon-md); }
    .dir__main { padding: var(--s-3) var(--s-4); min-width: 0; display: flex; flex-direction: column; gap: var(--s-1); justify-content: center; }
    .dir__title { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; font: 700 var(--fs-xl)/1.1 var(--f-label); letter-spacing: 0.005em; }
    a { color: var(--c-ink); text-decoration: none; }
    a::after { content: ''; position: absolute; inset: 0; z-index: 1; }
    a:focus-visible { outline: none; }
    :host(:has(a:focus-visible)) { outline: var(--line-2) solid var(--c-focus); outline-offset: calc(-1 * var(--line-2)); }
    .dir__purpose { font-size: var(--fs-md); max-width: var(--prose-w); }
    .dir__changed { font-size: var(--fs-xs); color: var(--c-steel); }
    .dir__facts { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; padding: var(--s-3) var(--s-2) var(--s-3) 0; }
    .dir__go { display: grid; place-items: center; color: var(--c-steel); }
    :host(:not(.is-off):hover) { background: var(--c-row-hover); }
    :host(:not(.is-off):is(:hover, :focus-within)) .dir__spine { box-shadow: inset var(--s-1) 0 0 var(--c-amber); }
    :host(:hover) a { color: var(--c-link); text-decoration: underline; text-decoration-thickness: var(--line-2); }
    :host(:hover) .dir__go { color: var(--c-link); }
    .dtag { min-width: 76px; }
    .dtag__v small { font: 600 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; margin-left: var(--s-1); }
    .dtag__v--txt { font: 600 var(--fs-md)/1.6 var(--f-body); white-space: nowrap; }
    .dtag__v--mono { font: 500 var(--fs-mono)/1.9 var(--f-mono); white-space: nowrap; }
    .dtag--owarn { background: var(--c-amber-soft); border-color: var(--c-amber-line); }
    .dtag--owarn .dtag__k { color: var(--c-ink); }
    .dtag--ocrit { background: var(--c-red-soft); border-color: var(--c-red); }
    .dtag--ocrit .dtag__k { color: var(--c-red); }
    :is(.dtag--owarn, .dtag--ocrit, .dtag--on) .dtag__k::before { content: ''; display: inline-block; vertical-align: middle; width: var(--lamp); height: var(--lamp); margin: 0 var(--s-1) var(--s-0) 0; border-radius: var(--r-1); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .dtag--ocrit .dtag__k::before { background: var(--c-red); border-color: var(--c-red); }
    .dtag--on .dtag__k::before { background: var(--c-go); border-color: var(--c-go); }
    .swatch { display: inline-block; width: var(--s-3); height: var(--s-3); vertical-align: middle; margin-right: var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    .viewonly { display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-1); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); color: var(--c-steel); font: 600 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    @media (max-width: 1280px) { :host { --dir-facts-w: 400px; } }
    @media (max-width: 1180px) {
      :host { grid-template-columns: var(--spine-w) minmax(0, 1fr) var(--control-h); }
      .dir__facts { grid-column: 2; grid-row: 2; padding: 0 var(--s-4) var(--s-3); }
      .dir__go { grid-column: 3; grid-row: 1 / span 2; }
      .dir__spine { grid-row: 1 / span 2; }
    }
    @media (max-width: 700px) {
      :host { grid-template-columns: var(--spine-w-sm) minmax(0, 1fr); }
      .dir__go { display: none; }
      .dir__facts { padding: 0 var(--s-3) var(--s-3); }
      .dir__main { padding: var(--s-3); }
      .dir__purpose { font-size: var(--fs-sm); }
      .dtag { min-width: 0; }
    }
    @media (forced-colors: active) {
      .dir__spine { border-right: var(--line-2) solid; }
      :host(:has(a:focus-visible)) { outline: var(--line-3) solid CanvasText; }
      .dtag__k::before { forced-color-adjust: none; background: CanvasText !important; border-color: CanvasText !important; }
    }
  `,
})
export class OverviewRow {
  readonly row = input.required<Row>();
}
