import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { Schemas } from '../../api/types';
import { Icon } from '../../shared/icon';
import { kindOf } from './field-kinds';

/**
 * A field the draft removed (the admin screens spec 4.6, choice 5): it stays in its place, hatched and struck through,
 * until the draft is published, with Put back.
 */
@Component({
  selector: 'app-gone-row',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="gonehatch" aria-hidden="true"></span>
    <span class="type__code" aria-hidden="true">{{ code() }}</span>
    <span class="gone__txt">
      <span class="gone__label">{{ field().label }}</span>
      <span class="gone__sub"><span class="draft">Removed in this draft</span><span>Records keep their values, as fields of their own</span></span>
    </span>
    @if (editable()) {
      <button class="btn btn--sm" type="button" (click)="putBack.emit()"><app-icon name="retry" size="xs" />Put back<span class="sr-only"> {{ field().label }}</span></button>
    }
  `,
  styles: `
    :host { position: relative; display: grid; grid-template-columns: var(--tp-order) var(--tp-code) minmax(0, 1fr) auto; align-items: center; min-height: calc(var(--cls-md) + var(--s-5)); background-color: var(--c-panel); }
    .type__code { grid-column: 2; justify-self: center; display: grid; place-items: center; width: calc(var(--cls-md) + var(--s-2)); height: var(--cls-md); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-steel); border: var(--line) dashed var(--c-steel); font: 700 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); }
    .gone__txt { padding: var(--s-2) var(--s-1); display: flex; flex-direction: column; gap: var(--s-0); }
    .gone__label { color: var(--c-steel); text-decoration: line-through; text-decoration-thickness: var(--line); font-weight: 600; }
    .gone__sub { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-1) var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    .btn { margin-right: var(--s-4); }
    .gonehatch { position: absolute; left: 0; top: 0; bottom: 0; width: var(--s-1); background-image: repeating-linear-gradient(-45deg, var(--c-steel) 0 var(--line-2), transparent var(--line-2) var(--hatch)); }
    .draft { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink); }
    .draft::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    @media (max-width: 760px) {
      :host { grid-template-columns: var(--tp-order) minmax(0, 1fr); }
      .type__code { display: none; }
      .gone__txt { grid-column: 2; }
      .btn { grid-column: 2; justify-self: start; margin: 0 0 var(--s-2); }
    }
    @media (forced-colors: active) {
      .gonehatch { forced-color-adjust: none; background: repeating-linear-gradient(-45deg, GrayText 0 var(--line-2), Canvas var(--line-2) var(--hatch)); }
      .draft::before { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; }
    }
  `,
})
export class GoneRow {
  readonly field = input.required<Schemas['FieldDefinitionResponse']>();
  readonly editable = input(true);
  readonly putBack = output();

  protected readonly code = computed(() => kindOf(this.field().type).code);
}
