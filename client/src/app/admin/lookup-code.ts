import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../shared/icon';

/**
 * A saved lookup value's code, which can't change (the lookups sample): locked, in a dashed box, or as the class
 * letter for system classes; hatched when the value isn't offered.
 */
@Component({
  selector: 'app-lookup-code',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="codev" [class.is-off]="off()" title="Codes can’t change">
      @if (letter()) {
        <span class="cls" aria-hidden="true">{{ code() }}</span><span class="sr-only">{{ code() }}</span>
      } @else {
        <app-icon name="lock" size="xs" /><span class="v">{{ code() }}</span>
      }
    </span>
  `,
  styles: `
    .codev { display: inline-flex; align-items: center; gap: var(--s-1); height: var(--control-h); max-width: 100%; padding: 0 var(--s-2); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-ink); overflow: hidden; }
    .codev app-icon { color: var(--c-steel); }
    .cls { width: var(--cls-sm); height: var(--cls-sm); margin-left: calc(-1 * var(--s-1)); }
    .v { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; line-height: 1.5; }
    .is-off { padding-left: var(--s-4); background: repeating-linear-gradient(-45deg, var(--c-steel) 0 var(--line-2), transparent var(--line-2) var(--hatch)) 0 0 / var(--s-2) 100% no-repeat, var(--c-raised); color: var(--c-steel); }
  `,
})
export class LookupCode {
  readonly code = input.required<string>();
  /** A system class: its code shows as the class letter. */
  readonly letter = input(false);
  /** Not offered for new records. */
  readonly off = input(false);
}
