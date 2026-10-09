import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Icon } from '../shared/icon';
import { AdminIcon } from './admin-icon';

/**
 * A lookup value's place in its list (the lookups sample's Order column): the grip to drag it by, its position, and
 * Move up and Move down, which the keyboard reaches. The buttons sit side by side, each at least 24 px square (WCAG
 * 2.2's target size; the sample stacked them at half the height). Phones get no grip.
 */
@Component({
  selector: 'app-lookup-order',
  imports: [AdminIcon, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button class="grip" type="button" tabindex="-1" aria-hidden="true" title="Drag to move" (pointerdown)="grab.emit($event)"><app-admin-icon name="grip" size="xs" /></button>
    <span class="pos" aria-hidden="true">{{ position() }}</span>
    <span class="mv">
      <button class="btn btn--sm" type="button" data-mv="-1" [attr.aria-label]="'Move ' + name() + ' up'" [disabled]="first()" (click)="move.emit(-1)"><app-icon name="up" size="xs" /></button>
      <button class="btn btn--sm" type="button" data-mv="1" [attr.aria-label]="'Move ' + name() + ' down'" [disabled]="last()" (click)="move.emit(1)"><app-icon name="dn" size="xs" /></button>
    </span>
  `,
  styles: `
    :host { display: flex; align-items: center; gap: var(--s-1); height: var(--control-h); }
    .grip { display: grid; place-items: center; width: var(--s-5); height: var(--control-h); border: 0; background: none; color: var(--c-steel); cursor: grab; padding: 0; touch-action: none; }
    .grip:hover { color: var(--c-ink); }
    .pos { width: var(--s-5); font: 500 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); text-align: right; font-variant-numeric: tabular-nums; }
    .mv { display: inline-flex; gap: var(--s-0); }
    .mv .btn { width: var(--control-h-sm); height: var(--control-h-sm); padding: 0; border-color: var(--c-hairline-strong); }
    .mv .btn:hover { border-color: var(--c-ink); }
    .mv .btn[disabled] { opacity: 0.35; }
    @media (max-width: 760px) { .grip { display: none; } .mv .btn { width: var(--control-h); } }
    @media (forced-colors: active) { .mv .btn:focus-visible { outline: var(--line-2) solid CanvasText; } }
  `,
})
export class LookupOrder {
  /** From 1. */
  readonly position = input.required<number>();
  /** The value's name, for the buttons. */
  readonly name = input.required<string>();
  readonly first = input(false);
  readonly last = input(false);

  readonly move = output<-1 | 1>();
  /** The grip was pressed: the page drags the row. */
  readonly grab = output<PointerEvent>();
}
