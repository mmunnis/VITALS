import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * Microsoft's mark, in one colour (the text's), as the sign-in samples draw it: four squares. Decoration only, hidden from
 * screen readers; the control or label around it says "Microsoft".
 */
@Component({
  selector: 'app-microsoft-mark',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg class="ms" [class.ms--xs]="size() === 'xs'" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <rect x="2" y="2" width="9.5" height="9.5" /><rect x="12.5" y="2" width="9.5" height="9.5" /><rect x="2" y="12.5" width="9.5" height="9.5" /><rect x="12.5" y="12.5" width="9.5" height="9.5" />
    </svg>
  `,
  styles: `
    :host { display: contents; }
    .ms { flex: none; width: var(--icon-sm); height: var(--icon-sm); fill: currentColor; }
    .ms--xs { width: var(--icon-xs); height: var(--icon-xs); }
  `,
})
export class MicrosoftMark {
  readonly size = input<'sm' | 'xs'>('sm');
}
