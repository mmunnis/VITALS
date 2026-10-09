import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** A lookup list's introduction under its strip (the lookups sample), with the key to the rows' marks. */
@Component({
  selector: 'app-lookup-intro',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <p>{{ text() }}</p>
    <span class="lkleg" aria-hidden="true"><span><i class="sw sw--off"></i>Not offered</span><span><i class="sw sw--warn"></i>Changed</span><span><i class="sw sw--new"></i>New</span></span>
  `,
  styles: `
    :host { display: flex; gap: var(--s-2) var(--s-5); flex-wrap: wrap; align-items: baseline; padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); color: var(--c-steel); }
    .lkleg { display: inline-flex; gap: var(--s-3); flex-wrap: wrap; }
    .lkleg span { display: inline-flex; align-items: center; gap: var(--s-1); }
    .sw { width: var(--s-3); height: var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    .sw--off { background: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line-2), var(--c-raised) var(--line-2) var(--hatch)); }
    .sw--warn { background: var(--c-amber); border-color: var(--c-amber-line); }
    .sw--new { background: var(--c-go-soft); border-color: var(--c-go); }
    @media (forced-colors: active) { .sw { forced-color-adjust: none; } }
  `,
})
export class LookupIntro {
  readonly text = input.required<string>();
}
