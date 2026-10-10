import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import type { Mark } from './save-view';

/**
 * The lamp on a save's spine (the samples' `.mk`): what kind of thing happened, as Recent activity marks it. Green for
 * something added, an outline for a change, amber for a secret viewed, ink for a review, hatched for archived, blue for
 * an export; for sign-in activity, a green ring in, a dashed box out, red for a failure, and a doubled box for the clean-up.
 */
@Component({
  selector: 'app-mark',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { 'aria-hidden': 'true', '[class]': '"mk mk--" + kind()' },
  template: '',
  styles: `
    :host { position: relative; z-index: 1; display: inline-block; flex: none; width: var(--mk); height: var(--mk); border: var(--line) solid var(--c-ink); background: var(--c-ink); }
    :host(.mk--create) { background: var(--c-go); border-color: var(--c-go); }
    :host(.mk--update) { background: var(--c-raised); border-color: var(--c-ink); }
    :host(.mk--review) { background: var(--c-ink); }
    :host(.mk--reveal) { background: var(--c-amber); border-color: var(--c-amber-line); }
    :host(.mk--archive) { background: repeating-linear-gradient(-45deg, var(--c-ink) 0 var(--line), var(--c-raised) var(--line) var(--s-1)); }
    :host(.mk--export) { background: var(--c-link); border-color: var(--c-link); }
    :host(.mk--in) { background: var(--c-go-soft); border: var(--line-2) solid var(--c-go); }
    :host(.mk--out) { background: var(--c-raised); border: var(--line) dashed var(--c-steel); }
    :host(.mk--fail) { background: var(--c-red); border-color: var(--c-red); }
    :host(.mk--prune) { background: var(--c-raised); border: var(--line) dashed var(--c-ink); box-shadow: inset 0 0 0 var(--line) var(--c-raised), inset 0 0 0 var(--s-1) var(--c-hairline-strong); }
    @media (forced-colors: active) {
      :host { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; }
      :host(.mk--update), :host(.mk--out), :host(.mk--prune) { background: Canvas; }
    }
  `,
})
export class MarkLamp {
  readonly kind = input.required<Mark>();
}
