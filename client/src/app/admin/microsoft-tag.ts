import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { MicrosoftMark } from '../shared/microsoft-mark';

/**
 * The Microsoft tag (the SSO samples): a dark key with Microsoft's mark and a word. `on` is linked; `off` is the same
 * shape as an empty dashed slot (not linked yet); `no` is amber (can't link: no email to match).
 */
@Component({
  selector: 'app-ms-tag',
  imports: [MicrosoftMark],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="mstag" [class.mstag--off]="kind() === 'off'" [class.mstag--no]="kind() === 'no'"><span class="mstag__k"><app-microsoft-mark size="xs" /></span><span class="mstag__v">{{ label() }}</span></span>`,
  styles: `
    :host { display: inline-flex; vertical-align: middle; }
    .mstag { display: inline-flex; align-items: stretch; white-space: nowrap; border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); overflow: hidden; background: var(--c-raised); }
    .mstag__k { display: grid; place-items: center; padding: 0 var(--s-1); background: var(--c-block); color: var(--c-on-block); }
    .mstag__v { padding: var(--s-0) var(--s-2); font: 700 var(--fs-2xs)/1.6 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink); }
    .mstag--off { border-style: dashed; border-color: var(--c-steel); background: transparent; }
    .mstag--off .mstag__k { background: transparent; color: var(--c-steel); border-right: var(--line) dashed var(--c-steel); }
    .mstag--off .mstag__v { color: var(--c-steel); }
    .mstag--no { border-style: dashed; border-color: var(--c-amber-line); background: var(--c-amber-soft); }
    .mstag--no .mstag__k { background: transparent; color: var(--c-ink); border-right: var(--line) dashed var(--c-amber-line); }
    @media (forced-colors: active) { .mstag__k { border-right: var(--line) solid; } }
  `,
})
export class MicrosoftTag {
  readonly kind = input<'on' | 'off' | 'no'>('on');
  readonly label = input.required<string>();
}
