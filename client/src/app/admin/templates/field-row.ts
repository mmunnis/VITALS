import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { PublishedField, TemplateDefinition } from '../../api/types';
import { Icon } from '../../shared/icon';
import { type DraftField, type PlacedProblem, baseField, fieldMark, isCoreField } from './draft-model';
import { kindOf, typeWords } from './field-kinds';

/**
 * A field's row in its section (the editor sample's): Move up and Move down (and its left edge to drag it by), its type's
 * code, its label, type and key, and its marks (core, new or changed, required, pinned, what it was called) and its
 * first problem. Choosing it opens its settings.
 */
@Component({
  selector: 'app-field-row',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let f = field();
    @if (editable()) {
      <span class="frow__grip" aria-hidden="true" title="Drag to move" (pointerdown)="grab.emit($event)"></span>
    }
    <span class="frow__mv">
      <button class="btn btn--sm btn--icon" type="button" data-mv="-1" [attr.aria-label]="'Move ' + name() + ' up'" [disabled]="first() || !editable()" (click)="move.emit(-1)"><app-icon name="up" size="xs" /></button>
      <button class="btn btn--sm btn--icon" type="button" data-mv="1" [attr.aria-label]="'Move ' + name() + ' down'" [disabled]="last() || !editable()" (click)="move.emit(1)"><app-icon name="dn" size="xs" /></button>
    </span>
    <span class="frow__code"><span class="type__code" aria-hidden="true" [title]="type()">{{ code() }}</span></span>
    <button class="frow__btn" type="button" [attr.aria-current]="selected() ? 'true' : null" aria-controls="fpanel" (click)="choose.emit()">
      <span class="frow__label" [class.is-empty]="!f.label.trim()">{{ f.label || 'No label yet' }}</span>
      <span class="frow__end"><app-icon name="chev" /></span>
      <span class="frow__sub">
        <span class="frow__type">{{ type() }}</span><span class="sr-only">, key </span><span class="frow__key">{{ f.key }}</span>
        @if (was(); as was) {
          <span class="frow__was">was “{{ was }}”</span>
        }
        @if (core()) {
          <span class="coretag"><app-icon name="lock" />Core</span>
        }
        @if (mark() === 'new') {
          <span class="addmark">New</span>
        } @else if (mark() === 'changed') {
          <span class="edited">Changed</span>
        }
        @if (f.required) {
          <span class="flag flag--req">Required</span>
        }
        @if (f.pinned) {
          <span class="flag">Pinned</span>
        }
        @if (problems()[0]; as problem) {
          <span class="ferror"><app-icon name="alert" size="xs" /><span>{{ problem.message }}{{ problems().length > 1 ? ' And ' + (problems().length - 1) + ' more.' : '' }}</span></span>
        }
      </span>
    </button>
  `,
  styles: `
    :host { position: relative; display: grid; grid-template-columns: var(--tp-order) var(--tp-code) minmax(0, 1fr); align-items: center; min-height: calc(var(--cls-md) + var(--s-5)); transition: background var(--dur) var(--ease); }
    :host(:hover) { background: var(--c-row-hover); }
    :host(.is-sel) { background: var(--c-link-soft); box-shadow: inset var(--s-1) 0 0 var(--c-link); }
    :host(.is-err) { box-shadow: inset var(--line-3) 0 0 var(--c-red); }
    :host(.is-sel.is-err) { box-shadow: inset var(--s-1) 0 0 var(--c-red); }
    :host(.is-moved) { background: var(--c-amber-soft); }
    :host(.is-drag) { background: var(--c-link-soft); }
    .frow__mv { display: flex; gap: var(--s-0); padding-left: var(--s-2); }
    .frow__mv .btn { border-color: var(--c-hairline-strong); }
    .frow__mv .btn:hover { border-color: var(--c-ink); }
    .frow__mv .btn[disabled] { opacity: 0.35; }
    .frow__code { display: grid; place-items: center; }
    .type__code { display: grid; place-items: center; width: calc(var(--cls-md) + var(--s-2)); height: var(--cls-md); background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1); font: 700 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); }
    .frow__btn { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-0) var(--s-3); align-items: center; width: 100%; min-height: calc(var(--cls-md) + var(--s-5)); padding: var(--s-2) var(--s-4) var(--s-2) var(--s-1); border: 0; background: transparent; color: var(--c-ink); text-align: left; }
    .frow__btn:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
    .frow__label { font-size: var(--fs-md); font-weight: 600; line-height: 1.3; overflow-wrap: anywhere; }
    .frow__label.is-empty { color: var(--c-red); font-style: italic; font-weight: 500; }
    .frow__sub { grid-column: 1; display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-1) var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    .frow__key { font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); }
    .frow__type { color: var(--c-ink); }
    .frow__end { grid-column: 2; grid-row: 1 / span 2; display: inline-flex; color: var(--c-steel); }
    :host(.is-sel) .frow__end { color: var(--c-link); }
    .coretag { display: inline-flex; align-items: center; gap: var(--s-1); padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-steel); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
    .coretag .ico, .flag .ico { width: var(--fs-2xs); height: var(--fs-2xs); }
    .flag { display: inline-flex; align-items: center; padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); color: var(--c-ink); font: 600 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .flag--req { border-color: var(--c-red); color: var(--c-red); background: var(--c-raised); }
    .ferror { font-size: var(--fs-xs); }
    .frow__grip { position: absolute; left: 0; top: 0; bottom: 0; width: var(--s-2); cursor: grab; touch-action: none; }
    .frow__grip::before { content: ''; position: absolute; left: var(--s-0); top: 50%; height: var(--s-4); margin-top: calc(-1 * var(--s-2)); border-left: var(--line-2) dotted var(--c-hairline-strong); }
    :host(:hover) .frow__grip::before { border-color: var(--c-steel); }
    @media (max-width: 760px) {
      :host { grid-template-columns: var(--tp-order) minmax(0, 1fr); }
      .frow__code { display: none; }
      .frow__btn { padding-left: var(--s-2); }
      .frow__grip { display: none; }
    }
    @media (forced-colors: active) {
      .type__code { border: var(--line) solid; }
      :host(.is-sel) { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
      :host(.is-err) { border-left: var(--line-3) solid CanvasText; }
    }
    @media (prefers-reduced-motion: reduce) { :host { transition: none; } }
  `,
  host: { class: 'frow', '[class.is-sel]': 'selected()', '[class.is-err]': 'problems().length > 0', '[attr.data-id]': 'field().id' },
})
export class FieldRow {
  readonly field = input.required<DraftField>();
  readonly sectionKey = input.required<string>();
  readonly base = input<TemplateDefinition | null>(null);
  readonly published = input<readonly PublishedField[]>([]);
  readonly first = input(false);
  readonly last = input(false);
  readonly selected = input(false);
  readonly editable = input(true);
  readonly problems = input<readonly PlacedProblem[]>([]);

  readonly choose = output();
  readonly move = output<-1 | 1>();
  readonly grab = output<PointerEvent>();

  protected readonly name = computed(() => this.field().label || 'the new field');
  protected readonly code = computed(() => kindOf(this.field().type).code);
  protected readonly type = computed(() => typeWords(this.field().type, this.field().settings));
  protected readonly core = computed(() => isCoreField(this.field().key));
  protected readonly mark = computed(() => fieldMark(this.field(), this.sectionKey(), this.base()));
  protected readonly was = computed(() => {
    const was = baseField(this.base(), this.field().key);
    return was && was.label !== this.field().label ? was.label : null;
  });
}
